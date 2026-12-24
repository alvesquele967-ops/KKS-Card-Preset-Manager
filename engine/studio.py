"""KKMCP transport and guarded Shader conversion."""


import os
import filecmp
import json
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
SETTINGS = json.loads((HERE / "profiles.json").read_text(encoding="utf-8"))
ENDPOINT = os.environ.get("KKS_MCP_ENDPOINT", "http://127.0.0.1:8765/mcp")
AX_MAPS = {
    "body": {
        "NormalMap": "body_normalmap_preset.png",
        "NormalMapDetail": "body_normalmapdetail_preset.png",
        "DetailMask": "body_detailmask_preset.png",
    },
    "face": {
        "NormalMap": "face_normalmap_preset.png",
        "NormalMapDetail": "face_normalmapdetail_preset.png",
        "NormalMapDetail2": "face_normalmapdetail2_ax.png",
        "DetailMask": "face_detailmask_preset.png",
    },
}
MATERIALS = {
    "OCICharFemale": {"body": "cf_m_body", "face": "cf_m_face_00"},
    "OCICharMale": {"body": "cm_m_body", "face": "cm_m_face_00"},
}


def rpc(name, args=None):
    payload = json.dumps({"jsonrpc": "2.0", "id": time.time_ns(),
                          "method": "tools/call",
                          "params": {"name": name, "arguments": args or {}}},
                         ensure_ascii=False).encode("utf-8")
    request = urllib.request.Request(ENDPOINT, data=payload,
                                     headers={"Content-Type": "application/json",
                                              "Accept": "application/json, text/event-stream"})
    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(request, timeout=120) as response:
        reply = response.read().decode("utf-8")
    if reply.startswith("data:") or reply.startswith("event:"):
        reply = "\n".join(line[6:] for line in reply.splitlines()
                          if line.startswith("data: "))
    result = json.loads(reply)
    if result.get("error") or result.get("result", {}).get("isError"):
        raise RuntimeError(f"{name}: {json.dumps(result, ensure_ascii=False)}")
    text = "\n".join(part.get("text", "") for part in
                     result.get("result", {}).get("content", [])
                     if part.get("type") == "text")
    return json.loads(text) if text.startswith("{") else {"message": text}


# Keep a transport for optional texture probes, which commonly report an
# absent slot as an RPC error. The batch logger treats only actual failures as
# errors; the caller still logs every required mutation through `rpc`.
raw_rpc = rpc


def characters():
    result = []
    def walk(nodes):
        for node in nodes:
            info = node.get("objectInfo") or {}
            if info.get("type") in MATERIALS:
                result.append({"id": info["id"], "name": node["name"],
                               "type": info["type"]})
            walk(node.get("children") or [])
    walk(rpc("tree")["nodes"])
    return result


ORIGINAL_INPUTS = ("MainTex", "overtex1", "overtex2", "overtex3", "AlphaMask",
                   "NormalMap", "NormalMapDetail", "NormalMapDetail2", "DetailMask")


def export_texture(oid, material, prop, path):
    """Only a missing slot is optional. A failed request is never an empty map."""
    try:
        raw_rpc("studio_export_chara_material_texture", {
            "objectId": oid, "materialName": material, "propertyName": prop, "path": str(path)})
    except RuntimeError as exc:
        if "has no texture bound to" in str(exc) or "has no shader property" in str(exc):
            return False
        raise
    if not path.is_file() or path.stat().st_size < 33:
        raise RuntimeError(f"{material}/{prop} 贴图导出不完整")
    return True


def capture_inputs(oid, material, directory, props=ORIGINAL_INPUTS):
    directory.mkdir(parents=True, exist_ok=True)
    result = {}
    for prop in props:
        path = directory / f"{prop}.png"
        if export_texture(oid, material, prop, path):
            result[prop] = path
        elif prop == "MainTex":
            raise RuntimeError(f"{material} 缺少原始 MainTex，转换已停止")
    return result


def matching_texture(left, right, prop):
    if filecmp.cmp(left, right, shallow=False):
        return True
    # The same pixels may be re-encoded with a different PNG compressor.
    from PIL import Image, ImageChops
    with Image.open(left) as a, Image.open(right) as b:
        if a.size != b.size:
            return False
        delta = ImageChops.difference(a.convert("RGBA"), b.convert("RGBA"))
        limits = delta.getextrema()
        # Unity imports the AX face normal with a small RGB transfer curve.
        # Its packed X component in alpha must still be preserved exactly.
        if prop.startswith("NormalMap"):
            return limits[3][1] <= 1 and max(hi for _, hi in limits[:3]) <= 12
        return all(hi <= 1 for _, hi in limits)


def ensure_inputs(oid, material, expected, directory):
    """Repair each changed texture once, then confirm the restored pixels."""
    restored = []
    for index, (prop, source) in enumerate(expected.items()):
        check = directory / f"check-{index}.png"
        if export_texture(oid, material, prop, check) and matching_texture(source, check, prop):
            continue
        rpc("studio_set_chara_material_texture", {
            "objectId": oid, "materialName": material, "propertyName": prop, "path": str(source)})
        retry = directory / f"repair-{index}.png"
        if not export_texture(oid, material, prop, retry) or not matching_texture(source, retry, prop):
            raise RuntimeError(f"{material}/{prop} 补写后贴图仍不匹配")
        restored.append(prop)
    return restored


def set_skin_shader_preserving_albedo(oid, material, before=None):
    """Convert once. Pre-captured inputs remain available throughout the batch."""
    work = Path(os.environ["KKS_DATA"]) / "Temp"
    work.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="az-albedo-", dir=work) as folder:
        if before is None:
            inventory = rpc("studio_list_chara_materials", {"objectId": oid, "nameFilter": material})
            shaders = {m["shader"] for r in inventory["renderers"] for m in r["materials"]
                       if m["material"] == material}
            if shaders == {"Az/StandardSkin"}:
                return []
            if len(shaders) != 1:
                raise RuntimeError(f"{material} 的 Shader 缺失或同名冲突：{shaders}")
            before = capture_inputs(oid, material, Path(folder))
        rpc("studio_set_chara_material_shader", {
            "objectId": oid, "materialName": material,
            "shaderName": "Az/StandardSkin", "preserveRenderQueue": True,
        })
        return ensure_inputs(oid, material, before, Path(folder))
