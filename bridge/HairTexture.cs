using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;
using ME = KK_Plugins.MaterialEditor.MaterialEditorCharaController;
using Kind = KK_Plugins.MaterialEditor.MaterialEditorCharaController.ObjectType;

public sealed partial class AzHairBridge
{
    private class TextureEdit {
        public GameObject Root;
        public Texture Original, Installed;
        public byte[] OriginalData;
    }
    private readonly Dictionary<string, TextureEdit> textureEdits = new Dictionary<string, TextureEdit>();
    private int textureCount, textureAttempts;
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    // A PNG tEXt chunk, including its length and CRC. No changes to image or alpha data.
    private static readonly byte[] Marker = Convert.FromBase64String("AAAAEXRFWHRBekhhaXJCcmlkZ2UAdjEuMjIXWxM=");

    private static byte[] SourceBytes(ME me, int slot, string name, Texture saved)
    {
        // Resolve the active edit before reading the dictionary, avoiding a decode of
        // every unrelated texture when the user has a large card.
        var records = (IEnumerable)typeof(ME).GetField("MaterialTexturePropertyList", Members).GetValue(me);
        var textures = (IDictionary)typeof(ME).GetField("TextureDictionary", Members).GetValue(me);
        int coord = (int)typeof(ME).GetMethod("GetCoordinateIndex", Members).Invoke(me, new object[] { Kind.Accessory });
        foreach (var rec in records) {
            var t = rec.GetType();
            if ((Kind)t.GetField("ObjectType", Members).GetValue(rec) != Kind.Accessory ||
                (int)t.GetField("Slot", Members).GetValue(rec) != slot ||
                (int)t.GetField("CoordinateIndex", Members).GetValue(rec) != coord ||
                (string)t.GetField("MaterialName", Members).GetValue(rec) != name ||
                (string)t.GetField("Property", Members).GetValue(rec) != "MainTex") continue;
            if (t.GetField("TexAnimationDef", Members).GetValue(rec) != null) return null;
            object id = t.GetField("TexID", Members).GetValue(rec);
            if (id == null || !textures.Contains(id)) return null;
            var container = textures[id];
            var ty = container.GetType();
            if ((Texture)ty.GetProperty("Texture", Members).GetValue(container, null) != saved) return null;
            byte[] data = (byte[])ty.GetProperty("Data", Members).GetValue(container, null);
            if (data == null || data.Length < 40) return null;
            if (data[0] == 255 && data[1] == 216 && data[2] == 255) return data;
            if (data[0] != 137 || Encoding.ASCII.GetString(data, 1, 3) != "PNG") return null;
            for (int p = 8; p <= data.Length - 12;) {
                int n = (data[p] << 24) | (data[p + 1] << 16) | (data[p + 2] << 8) | data[p + 3];
                if (n < 0 || n > data.Length - p - 12) return null;
                string tag = Encoding.ASCII.GetString(data, p + 4, 4);
                if (tag == "acTL" || (tag == "tEXt" && n >= 13 &&
                    Encoding.ASCII.GetString(data, p + 8, 13) == "AzHairBridge\0")) return null;
                if (tag == "IEND") return data;
                p += n + 12;
            }
        }
        return null;
    }

    private static byte[] Mark(byte[] png)
    {
        byte[] output = new byte[png.Length + Marker.Length];
        Buffer.BlockCopy(png, 0, output, 0, 33);
        Buffer.BlockCopy(Marker, 0, output, 33, Marker.Length);
        Buffer.BlockCopy(png, 33, output, 33 + Marker.Length, png.Length - 33);
        return output;
    }

    private static void Revert(ME me, int slot, GameObject root, Material mat, Material[] targets,
                               byte[] bytes, Texture original)
    {
        if (bytes != null) {
            me.SetMaterialTexture(slot, Kind.Accessory, mat, "MainTex", bytes, root);
            original = me.GetMaterialTexture(slot, Kind.Accessory, mat, "MainTex", root);
            if (!original) throw new InvalidOperationException("ME 原图恢复失败");
        } else me.RemoveMaterialTexture(slot, Kind.Accessory, mat, "MainTex", root, false);
        foreach (var target in targets) target.SetTexture("_MainTex", original);
    }

    private void RefineTexture(ME me, int slot, GameObject root, Material mat, string name,
                               string mode, string scope, List<string> report)
    {
        const Kind kind = Kind.Accessory;
        const string prop = "MainTex";
        try {
            var current = mat.GetTexture("_MainTex");
            var saved = me.GetMaterialTexture(slot, kind, mat, prop, root);
            TextureEdit edit;
            textureEdits.TryGetValue(scope, out edit);
            if (mode == "inspect") {
                report.Add("MainTex=" + (current ? current.width + "×" + current.height : "无") +
                           (saved ? " ME覆盖" : " 原图"));
                return;
            }
            if (mode == "restore" && (edit == null || (!edit.Original && edit.OriginalData == null) || edit.Root != root)) return;
            if (mode == "restore" && (saved != edit.Installed || current != edit.Installed)) {
                report.Add("MainTex 已改变，保留当前覆盖");
                return;
            }
            if (mode == "apply" && (edit != null || (saved && saved != current))) {
                report.Add("MainTex 已处理或当前图已改变，保留");
                return;
            }
            bool large = current && (current.width > 2048 || current.height > 2048);
            // Material Editor can hold still images in a GPU RenderTexture.
            // RefinedPng already blits them, no CPU-readable source is needed.
            if (!current || current.dimension != UnityEngine.Rendering.TextureDimension.Tex2D ||
                current.width > 4096 || current.height > 4096 ||
                current.width < 32 || current.height < 32 || (mode == "apply" && textureAttempts + (large ? 3 : 1) > 3)) {
                report.Add("MainTex 尺寸或数量限制，保留原图 " +
                    (current ? current.GetType().Name + " " + current.width + "×" + current.height : "空"));
                return;
            }
            // ME groups identically named submeshes within the same accessory slot.
            var targets = root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.materials)
                .Where(m => m && m.name.Replace("(Instance)", "").Trim() == name).Distinct().ToArray();
            if (targets.Length == 0 || targets.Any(m => !m.HasProperty("_MainTex") ||
                m.shader != mat.shader || m.GetTexture("_MainTex") != current)) {
                report.Add("MainTex 同槽多种原图，已跳过");
                return;
            }
            if (mode == "restore") {
                Revert(me, slot, root, mat, targets, edit.OriginalData, edit.Original);
                textureEdits.Remove(scope);
                report.Add("MainTex 已还原");
            } else {
                byte[] original = saved ? SourceBytes(me, slot, name, saved) : null;
                if (saved && original == null) {
                    report.Add("MainTex 为动画、已精修或原始数据不可用，已保留");
                    return;
                }
                textureAttempts += large ? 3 : 1;
                byte[] png = RefinedPng(current);
                if (png == null) { report.Add("MainTex 纯色，保留"); return; }
                if (png.Length < 64) throw new InvalidOperationException("PNG 生成失败");
                png = Mark(png);
                if (original != null) original = (byte[])original.Clone();
                try {
                    me.SetMaterialTexture(slot, kind, mat, prop, png, root);
                    var installed = me.GetMaterialTexture(slot, kind, mat, prop, root);
                    if (!installed || installed == current || targets.Any(m => m.GetTexture("_MainTex") != installed))
                        throw new InvalidOperationException("ME 未完成贴图回读");
                    textureEdits[scope] = new TextureEdit { Root = root, Original = current,
                        OriginalData = original, Installed = installed };
                } catch {
                    Revert(me, slot, root, mat, targets, original, current);
                    throw;
                }
                report.Add("MainTex 已精修 " + (original == null ? "原图 " : "ME副本 ") + current.width + "×" + current.height);
            }
            textureCount++;
        } catch (Exception e) {
            report.Add("MainTex 处理失败：" + e.Message);
        }
    }

    private static byte ClampByte(int x) { return (byte)(x < 0 ? 0 : x > 255 ? 255 : x); }

    private static byte[] RefinedPng(Texture source)
    {
        int w = source.width, h = source.height;
        var oldTarget = RenderTexture.active;
        bool oldWrite = GL.sRGBWrite;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D image = null;
        try {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            image = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            image.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            Color32[] pixels = image.GetPixels32();
            byte[] luma = new byte[pixels.Length];
            int lo = 255, hi = 0;
            for (int i = 0; i < pixels.Length; i++) {
                luma[i] = (byte)((54 * pixels[i].r + 183 * pixels[i].g + 19 * pixels[i].b) >> 8);
                if (pixels[i].a > 32) { if (luma[i] < lo) lo = luma[i]; if (luma[i] > hi) hi = luma[i]; }
            }
            if (hi - lo < 5) return null;
            // Smooth shadow separation and a restrained warm roll-off in the original sRGB range.
            int[] curve = new int[256], violet = new int[256], warm = new int[256];
            for (int v = 0; v < 256; v++) {
                float shadow = Mathf.SmoothStep(0, 1, v / 110f) * (1 - Mathf.SmoothStep(0, 1, (v - 128) / 76f));
                float shine = Mathf.SmoothStep(0, 1, (v - 165) / 58f) * (1 - Mathf.SmoothStep(0, 1, (v - 226) / 29f));
                curve[v] = Mathf.RoundToInt(-19 * shadow + 12 * shine);
                violet[v] = Mathf.RoundToInt(4 * shadow);
                warm[v] = Mathf.RoundToInt(3 * shine);
            }
            int k = Math.Max(1, w / 400), gap = k * w;
            for (int i = 0; i < pixels.Length; i++) {
                int l = luma[i], edge = 0;
                if (i >= gap && i < pixels.Length - gap && i % w >= k && i % w < w - k) {
                    int local = (luma[i-gap] + luma[i+gap] + luma[i-k] + luma[i+k]) >> 2;
                    edge = Math.Max(-8, Math.Min(9, (l - local) / 3));
                }
                int offset = curve[l] + edge;
                pixels[i].r = ClampByte(pixels[i].r + offset + warm[l]);
                pixels[i].g = ClampByte(pixels[i].g + offset - violet[l] / 2);
                pixels[i].b = ClampByte(pixels[i].b + offset + violet[l] - warm[l]);
            }
            image.SetPixels32(pixels);
            image.Apply(false, false);
            return image.EncodeToPNG();
        } finally {
            RenderTexture.active = oldTarget;
            GL.sRGBWrite = oldWrite;
            RenderTexture.ReleaseTemporary(rt);
            if (image) Destroy(image);
        }
    }
}
