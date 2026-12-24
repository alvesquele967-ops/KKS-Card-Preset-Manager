using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;
using ME = KK_Plugins.MaterialEditor.MaterialEditorCharaController;
using Kind = KK_Plugins.MaterialEditor.MaterialEditorCharaController.ObjectType;

[BepInPlugin("kks.cardmanager.studio", "KKS Card & Preset Manager", "2.0.0")]
[BepInProcess("CharaStudio.exe")]
[BepInDependency("com.deathweasel.bepinex.materialeditor")]
public sealed partial class AzHairBridge : BaseUnityPlugin
{
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    private static readonly Regex HairName = new Regex(
        @"hair|髪|头发|頭髮|发丝|髮絲|前发|后发|刘海|瀏海|马尾|ポニテ|ツインテ",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Ornament = new Regex(
        @"ribbon|clip|pin|ornament|accessor|flower|band|bow|jewel|deco|metal|glass|chain|earring|crown|hat|mask|eye|face|skin|lash|brow|发饰|髪飾|发夹|髮夾|发带|发卡|リボン",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Absolute settings are idempotent, including after saving and reopening a scene.
    private static readonly Dictionary<string, float> Values = new Dictionary<string, float> {
        { "SpecularPower", .13f }, { "SpeclarHeight", .73f }, { "rimpower", .70f },
        { "rimV", .04f }, { "notusetexspecular", 1f }, { "ShadowExtend", .82f },
        { "Glossiness", .57f }, { "IndirectSpecularIntensity", .60f },
        { "ShadowIntensity", .48f }
    };

    private sealed class Entry
    {
        internal GameObject Root;
        internal float Value;
        internal float? Override;
        internal Color ColorValue;
        internal Color? ColorOverride;
    }

    private readonly Dictionary<string, Entry> originals = new Dictionary<string, Entry>();
    private string folder;
    private float nextCheck;

    private void Awake()
    {
        folder = Path.Combine(Path.GetDirectoryName(Info.Location), "Requests");
        Directory.CreateDirectory(folder);
        SkinAssets = Path.Combine(folder, "Assets") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(SkinAssets);
        KKAPI.Studio.SaveLoad.StudioSaveLoadApi.SceneLoad += OnSceneLoad;
        Logger.LogInfo("Hair interface ready: " + folder);
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup < nextCheck) return;
        nextCheck = Time.realtimeSinceStartup + .25f;
        try {
            foreach (var path in Directory.GetFiles(folder, "*.request.txt")) {
                var file = Path.GetFileName(path);
                if (!Regex.IsMatch(file, @"^[A-Za-z0-9_-]{1,96}\.request\.txt$")) continue;
                var prefix = path.Substring(0, path.Length - ".request.txt".Length);
                string working = prefix + ".working";
                File.Move(path, working);
                string result;
                try {
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(working) > TimeSpan.FromMinutes(1))
                        throw new InvalidOperationException("请求已过期，请重新套用。");
                    result = "OK\n" + Handle(File.ReadAllText(working, Utf8).Trim());
                } catch (Exception e) {
                    result = "ERROR\n" + e.Message;
                    Logger.LogWarning(e);
                }
                File.WriteAllText(prefix + ".replying", result, Utf8);
                File.Move(prefix + ".replying", prefix + ".response.txt");
                File.Delete(working);
                break;
            }
        } catch (Exception e) {
            Logger.LogWarning(e.Message);
            nextCheck = Time.realtimeSinceStartup + 2;
        }
    }

    private string Handle(string request)
    {
        string[] rows = request.Replace("\r", "").Split('\n');
        string[] fields = rows[0].Split('\t');
        int id;
        if (fields.Length != 2 || !int.TryParse(fields[1], out id) || id < 0 ||
            !(fields[0] == "capture" || fields[0] == "write" || fields[0] == "check" || fields[0] == "skin" || (rows.Length == 1 && (fields[0] == "inspect" || fields[0] == "apply" || fields[0] == "restore"))))
            throw new ArgumentException("请求格式无效。");
        Studio.ObjectCtrlInfo obj;
        var studio = Studio.Studio.Instance;
        if (studio == null || !studio.dicObjectCtrl.TryGetValue(id, out obj) || !(obj is Studio.OCIChar))
            throw new InvalidOperationException("未找到 Studio 角色 " + id);
        var cha = ((Studio.OCIChar)obj).charInfo;
        var me = cha.GetComponent<ME>();
        if (me == null) throw new InvalidOperationException("角色没有可用的 Material Editor 控制器。");
        if (fields[0] == "capture" || fields[0] == "write" || fields[0] == "check") return Live(cha, me, fields[0], rows);
        if (fields[0] == "skin") return RecordSkin(id, cha, me, rows);
        foreach (string stale in originals.Where(kv => !kv.Value.Root).Select(kv => kv.Key).ToArray())
            originals.Remove(stale);
        foreach (string stale in textureEdits.Where(kv => !kv.Value.Root).Select(kv => kv.Key).ToArray())
            textureEdits.Remove(stale);
        textureCount = 0;
        textureAttempts = 0;
        var lines = new List<string>();
        int count = Visit(cha.objHair, Kind.Hair, me, fields[0], lines)
                  + Visit(cha.objAccessory, Kind.Accessory, me, fields[0], lines);
        if (count == 0)
            throw new InvalidOperationException(fields[0] == "restore" ?
                "本次会话的当前造型没有可还原的发丝参数。" : "未找到兼容的独立发丝材质，已保留原发型。");
        return "角色 [" + id + "] 发丝 " + fields[0] + "，精修贴图 " + textureCount + " 张，记录 " + count + " 项。\n"
             + string.Join("\n", lines.ToArray());
    }

    private int Visit(GameObject[] roots, Kind kind, ME me, string mode, List<string> lines)
    {
        int count = 0;
        if (roots == null) return count;
        for (int slot = 0; slot < roots.Length; slot++) {
            var root = roots[slot];
            if (root == null) continue;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) {
                // MaterialEditor matches names within this one hair/accessory root.
                // A similarly named entry on another accessory or on clothing is unrelated.
                var shared = renderer.sharedMaterials;
                for (int n = 0; n < shared.Length; n++) {
                    var candidate = shared[n];
                    if (candidate == null || candidate.shader == null) continue;
                    string name = candidate.name.Replace("(Instance)", "").Trim();
                    if (Ornament.IsMatch(name) || !(HairName.IsMatch(name) ||
                        (kind == Kind.Hair && (HairName.IsMatch(candidate.shader.name) || HairName.IsMatch(renderer.name)))))
                        continue;
                    if (!seen.Add(name)) continue;
                    Material mat = mode == "inspect" ? candidate : renderer.materials[n];
                    var report = new List<string>();
                    string scope = root.GetInstanceID() + ":" + kind + ":" + slot + ":" + name + ":";
                    foreach (var setting in Values) {
                        string prop = setting.Key;
                        if (!mat.HasProperty("_" + prop)) continue;
                        if (prop == "notusetexspecular" && !mat.HasProperty("_SpecularColor")) continue;
                        float current = mat.GetFloat("_" + prop);
                        string key = scope + prop;
                        Entry entry;
                        if (mode == "apply") {
                            if (!originals.ContainsKey(key))
                                originals[key] = new Entry { Root = root, Value = current,
                                    Override = me.GetMaterialFloatPropertyValue(slot, kind, mat, prop, root) };
                            if (!Mathf.Approximately(current, setting.Value))
                                me.SetMaterialFloatProperty(slot, kind, mat, prop, setting.Value, root, true);
                            Verify(mat, prop, setting.Value);
                        } else if (mode == "restore") {
                            if (!originals.TryGetValue(key, out entry) || entry.Root != root) continue;
                            if (entry.Override.HasValue)
                                me.SetMaterialFloatProperty(slot, kind, mat, prop, entry.Override.Value, root, true);
                            else {
                                me.RemoveMaterialFloatProperty(slot, kind, mat, prop, root, true);
                                if (!Mathf.Approximately(mat.GetFloat("_" + prop), entry.Value))
                                    me.SetMaterialFloatProperty(slot, kind, mat, prop, entry.Value, root, true);
                            }
                            Verify(mat, prop, entry.Override ?? entry.Value);
                            originals.Remove(key);
                        }
                        string value = current.ToString("0.###", CultureInfo.InvariantCulture);
                        if (mode != "inspect")
                            value += "→" + mat.GetFloat("_" + prop).ToString("0.###", CultureInfo.InvariantCulture);
                        report.Add(prop + "=" + value);
                    }
                    if (mat.HasProperty("_SpecularColor") && mat.HasProperty("_SpecularPower"))
                        UpdateColor(me, slot, kind, mat, root, mode, scope, "SpecularColor", report);
                    if (mat.HasProperty("_ShadowColor"))
                        UpdateColor(me, slot, kind, mat, root, mode, scope, "ShadowColor", report);
                    if (kind == Kind.Accessory && mat.HasProperty("_MainTex") &&
                        (mat.shader.name == "Shader Forge/main_opaque" || mat.shader.name == "Shader Forge/main_alpha"))
                        RefineTexture(me, slot, root, mat, name, mode, scope, report);
                    count += report.Count;
                    if (report.Count > 0)
                        lines.Add(kind + ":" + slot + " / " + renderer.name + " / " + name +
                                  " [" + mat.shader.name + "] " + string.Join(", ", report.ToArray()));
                }
            }
        }
        return count;
    }

    private void UpdateColor(ME me, int slot, Kind kind, Material mat, GameObject root,
                             string mode, string scope, string prop, List<string> report)
    {
        Color current = mat.GetColor("_" + prop);
        Color target = current;
        string key = scope + prop;
        Entry entry;
        if (mode == "apply") {
            if (prop == "SpecularColor") {
                // Enable highlights on baked hair with a black, transparent specular tint.
                if (current.maxColorComponent < .05f || current.a < .01f)
                    target = new Color(.96f, .89f, .84f, .18f);
            } else if (current.maxColorComponent > .83f) {
                target = current * (.83f / current.maxColorComponent);
                target.a = current.a;
            }
            if (current != target) {
                if (!originals.ContainsKey(key))
                    originals[key] = new Entry { Root = root, ColorValue = current,
                        ColorOverride = me.GetMaterialColorPropertyValue(slot, kind, mat, prop, root) };
                me.SetMaterialColorProperty(slot, kind, mat, prop, target, root, true);
            }
        } else if (mode == "restore") {
            if (!originals.TryGetValue(key, out entry) || entry.Root != root) return;
            target = entry.ColorOverride ?? entry.ColorValue;
            if (!entry.ColorOverride.HasValue)
                me.RemoveMaterialColorProperty(slot, kind, mat, prop, root, true);
            if (entry.ColorOverride.HasValue || mat.GetColor("_" + prop) != target)
                me.SetMaterialColorProperty(slot, kind, mat, prop, target, root, true);
        }
        Color after = mat.GetColor("_" + prop);
        if (after != target) throw new InvalidOperationException("发丝颜色写入未生效：" + mat.name + " / " + prop);
        if (mode == "restore") originals.Remove(key);
        report.Add(prop + "=" + current + (mode == "inspect" ? "" : "→" + after));
    }

    private static void Verify(Material material, string prop, float expected)
    {
        if (!Mathf.Approximately(material.GetFloat("_" + prop), expected))
            throw new InvalidOperationException("发丝写入未生效：" + material.name + " / " + prop);
    }
}
