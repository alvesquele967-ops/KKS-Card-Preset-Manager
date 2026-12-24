using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using ME = KK_Plugins.MaterialEditor.MaterialEditorCharaController;
using Kind = KK_Plugins.MaterialEditor.MaterialEditorCharaController.ObjectType;

public sealed partial class AzHairBridge
{
    private static string SkinAssets;

    private static byte[] SkinPng(string file)
    {
        file = file.Replace('/', '\\');
        string full = Path.GetFullPath(file);
        if (!file.StartsWith(SkinAssets, StringComparison.OrdinalIgnoreCase) ||
            !full.StartsWith(SkinAssets, StringComparison.OrdinalIgnoreCase) ||
            full.IndexOf(':', 2) != -1 || !full.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("仅接受预设 assets 目录下的 PNG 绝对路径。");
        for (FileSystemInfo f = new FileInfo(full); f != null; f = f is FileInfo ?
            ((FileInfo)f).Directory : ((DirectoryInfo)f).Parent)
            if ((f.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("不接受链接路径。");
        var info = new FileInfo(full);
        if (!info.Exists || info.Length < 45 || info.Length > 64 * 1024 * 1024)
            throw new ArgumentException("PNG 不存在或大小异常。");
        byte[] data = File.ReadAllBytes(full);
        if (BitConverter.ToUInt64(data, 0) != 0x0a1a0a0d474e5089UL)
            throw new ArgumentException("PNG 文件头无效。");
        return data;
    }

    // Match the bytes stored in the controller, not a temporary texture bound by Studio.
    private static bool SkinTextureMatches(ME me, string name, string prop, byte[] bytes)
    {
        var rows = (IEnumerable)typeof(ME).GetField("MaterialTexturePropertyList", Members).GetValue(me);
        var dict = (IDictionary)typeof(ME).GetField("TextureDictionary", Members).GetValue(me);
        foreach (var row in rows) {
            var t = row.GetType();
            if ((Kind)t.GetField("ObjectType", Members).GetValue(row) != Kind.Character ||
                (int)t.GetField("Slot", Members).GetValue(row) != 0 ||
                (int)t.GetField("CoordinateIndex", Members).GetValue(row) != 0 ||
                (string)t.GetField("MaterialName", Members).GetValue(row) != name ||
                (string)t.GetField("Property", Members).GetValue(row) != prop) continue;
            object id = t.GetField("TexID", Members).GetValue(row);
            if (id == null || !dict.Contains(id)) return false;
            var container = dict[id];
            var data = (byte[])container.GetType().GetProperty("Data", Members).GetValue(container, null);
            if (data == null || data.Length != bytes.Length) return false;
            for (int i = 0; i < data.Length; i++) if (data[i] != bytes[i]) return false;
            return true;
        }
        return false;
    }

    private static string SkinName(Material m) { return m.name.Replace("(Instance)", "").Trim(); }

    private static string RecordSkin(int id, ChaControl cha, ME me, string[] rows)
    {
        const Kind k = Kind.Character;
        var renderers = new Dictionary<string, Renderer>();
        var materials = new Dictionary<string, Material>();
        var commands = new List<Action>();
        var unique = new HashSet<string>();
        int added = 0;
        string current = "";
        try {
            // Validate the entire batch before touching the ME lists.
            if (rows.Length < 2 || rows.Length > 513) throw new ArgumentException("皮肤请求行数无效。");
            foreach (var row in rows.Skip(1).OrderBy(s => s.StartsWith("M\t") ? 0 : 1)) {
                current = row;
                var a = row.Split('\t');
                string op = a[0];
                if (op.Length != 1 || !"MFCSOT".Contains(op) || a.Length != (op == "T" || op == "M" ? 4 : 3))
                    throw new ArgumentException("皮肤请求格式无效。");
                string name = a[1];
                if (!Regex.IsMatch(name, @"^c[fm]_m_(body(_[0-9]+)?|face(_[A-Za-z0-9_]+)?)$",RegexOptions.IgnoreCase))
                    throw new ArgumentException("仅支持角色原生身体和面部材质。");
                if (op == "M") {
                    Renderer r = name.ToLowerInvariant().Contains("_face") ? cha.rendFace : cha.rendBody;
                    if (!r || r.name != a[2]) throw new ArgumentException("未匹配角色本体渲染器，实际为 " + (r ? r.name : "空"));
                    Material live = r.sharedMaterials.SingleOrDefault(x => x && SkinName(x) == name);
                    if (!live || !live.shader) throw new ArgumentException("缺少目标材质或 Shader。");
                    if (live.shader.name.IndexOf("skin",StringComparison.OrdinalIgnoreCase) < 0)
                        throw new ArgumentException("目标不是皮肤材质。");
                    renderers.Add(name, r);
                    materials.Add(name, live);
                }
                if (!materials.ContainsKey(name)) throw new ArgumentException("缺少对应 M 行。");
                Material mat = materials[name];
                Renderer renderer = renderers[name];
                GameObject go = renderer.gameObject;
                string prop = a[2].TrimStart('_');
                string key = "_" + prop;
                if (op != "M" && (prop.Length == 0 || !mat.HasProperty(key)))
                    throw new ArgumentException("材质不存在该属性。");
                if (!unique.Add(op + ":" + name + ":" + prop)) throw new ArgumentException("重复属性。");
                Func<bool> matches;
                Action write;
                if (op == "M") {
                    string shader = mat.shader.name;
                    matches = () => shader == a[3] && shader != "Az/StandardSkin" ||
                        me.GetMaterialShader(0, k, mat, go) == shader;
                    write = () => {
                        Shader old = string.IsNullOrEmpty(a[3]) ? null : Shader.Find(a[3]);
                        Material temp = old && old != mat.shader ? new Material(old) { name = mat.name } : null;
                        try { me.SetMaterialShader(0, k, temp ? temp : mat, shader, go, false); }
                        finally { if (temp) UnityEngine.Object.Destroy(temp); }
                    };
                } else if (op == "F") {
                    float v = mat.GetFloat(key);
                    matches = () => {
                        // ME stores single-precision values as strings, rounding to seven digits.
                        float? saved = me.GetMaterialFloatPropertyValue(0, k, mat, prop, go);
                        return saved.HasValue && Mathf.Approximately(saved.Value, v);
                    };
                    write = () => me.SetMaterialFloatProperty(0, k, mat, prop, v, go, false);
                } else if (op == "C") {
                    Color v = mat.GetColor(key);
                    matches = () => me.GetMaterialColorPropertyValue(0, k, mat, prop, go) == v;
                    write = () => me.SetMaterialColorProperty(0, k, mat, prop, v, go, false);
                } else if (op == "S") {
                    Vector2 v = mat.GetTextureScale(key);
                    matches = () => me.GetMaterialTextureScale(0, k, mat, prop, go) == v;
                    write = () => me.SetMaterialTextureScale(0, k, mat, prop, v, go, false);
                } else if (op == "O") {
                    Vector2 v = mat.GetTextureOffset(key);
                    matches = () => me.GetMaterialTextureOffset(0, k, mat, prop, go) == v;
                    write = () => me.SetMaterialTextureOffset(0, k, mat, prop, v, go, false);
                } else {
                    if (prop == "MainTex" || prop == "AlphaMask" ||
                        go.GetComponentsInChildren<Renderer>(true).Any(r => r != renderer &&
                            r.sharedMaterials.Any(m => m && SkinName(m) == name)))
                        throw new ArgumentException("拒绝替换角色原生图或同名子物件材质。");
                    byte[] bytes = SkinPng(a[3]);
                    matches = () => SkinTextureMatches(me, name, prop, bytes);
                    write = () => me.SetMaterialTexture(0, k, mat, prop, bytes, go);
                }
                string label = row;
                commands.Add(() => {
                    current = label;
                    if (matches()) return;
                    write();
                    // If target matched Original, ME just removed the previous edit.
                    if (op != "T" && !matches()) write();
                    if (!matches()) throw new InvalidOperationException("ME 记录未生效。");
                    added++;
                });
            }
            foreach (var command in commands) command();
            return "已保存角色 [" + id + "] 的 " + materials.Count + " 个皮肤材质至 ME，写入 " + added +
                " 项，相同跳过 " + (commands.Count - added) + " 项。请保存场景。";
        } catch (Exception e) {
            throw new InvalidOperationException("皮肤记录失败，已写入 " + added + " 项，行 " + current + "，" + e.Message, e);
        }
    }
}
