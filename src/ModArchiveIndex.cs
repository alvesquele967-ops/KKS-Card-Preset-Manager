using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YuyeCardImporter
{
    public sealed class ModArchiveItem
    {
        public string FullPath { get; set; }
        public string RelativePath { get; set; }
        public string FileName { get; set; }
        public string DisplayName { get; set; }
        public string Guid { get; set; }
        public string Version { get; set; }
        public string Author { get; set; }
        public string Category { get; set; }
        public bool IsWarehouse { get; set; }
        public bool IsIndividuallyDisabled { get; set; }
        public bool HasValidManifest { get; set; }
        public long Length { get; set; }

        public bool IsEnabled
        {
            get { return !IsWarehouse && !IsIndividuallyDisabled && HasValidManifest; }
        }

        public string StateText
        {
            get
            {
                if (!HasValidManifest) return "清单损坏";
                if (IsWarehouse) return "分类停用";
                if (IsIndividuallyDisabled) return "单包停用";
                return "启用";
            }
        }
    }

    public static class ModArchiveIndex
    {
        public static List<ModArchiveItem> Build(string gameRoot, Action<int, string> progress)
        {
            return Build(gameRoot, progress, null);
        }

        public static List<ModArchiveItem> Build(string gameRoot, Action<int, string> progress,
            Func<bool> cancellationRequested)
        {
            string root = Path.GetFullPath(gameRoot.Trim());
            List<ModArchiveItem> result = new List<ModArchiveItem>();
            AddRoot(result, Path.Combine(root, "mods"), false, progress, cancellationRequested);
            AddRoot(result, Path.Combine(root, "Mod仓库"), true, progress, cancellationRequested);
            ThrowIfCancelled(cancellationRequested);
            result.Sort(delegate(ModArchiveItem a, ModArchiveItem b)
            {
                int byName = StringComparer.CurrentCultureIgnoreCase.Compare(a.DisplayName, b.DisplayName);
                return byName != 0 ? byName :
                    StringComparer.CurrentCultureIgnoreCase.Compare(a.RelativePath, b.RelativePath);
            });
            if (progress != null) progress(result.Count, "Mod 索引完成");
            return result;
        }

        public static List<ModArchiveItem> Filter(IEnumerable<ModArchiveItem> mods, string query,
            string scope, string state)
        {
            string[] terms = (query ?? string.Empty).Split((char[])null,
                StringSplitOptions.RemoveEmptyEntries).Select(t => t.ToLowerInvariant()).ToArray();
            IEnumerable<ModArchiveItem> filtered = mods;
            if (state == "启用") filtered = filtered.Where(m => m.IsEnabled);
            else if (state == "停用") filtered = filtered.Where(m => !m.IsEnabled && m.HasValidManifest);
            else if (state == "清单损坏") filtered = filtered.Where(m => !m.HasValidManifest);

            if (terms.Length == 0) return filtered.ToList();
            return filtered.Where(mod =>
            {
                string text;
                switch (scope)
                {
                    case "仅名称": text = mod.DisplayName + " " + mod.FileName; break;
                    case "仅文件夹/分类": text = mod.Category + " " +
                        (Path.GetDirectoryName(mod.RelativePath) ?? string.Empty); break;
                    case "仅完整路径": text = mod.RelativePath; break;
                    case "仅 GUID/作者/版本": text = mod.Guid + " " + mod.Author + " " + mod.Version; break;
                    default: text = mod.DisplayName + " " + mod.FileName + " " + mod.Category + " " +
                        mod.RelativePath + " " + mod.Guid + " " + mod.Author + " " + mod.Version + " " +
                        mod.StateText; break;
                }
                text = text.ToLowerInvariant();
                return terms.All(text.Contains);
            }).ToList();
        }

        public static string ToggleIndividual(ModArchiveItem mod)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (mod.IsWarehouse)
                throw new InvalidOperationException("该 Mod 位于停用仓库，请启用它所属的整个分类。");
            string lower = mod.FullPath.ToLowerInvariant();
            string destination;
            if (lower.EndsWith(".zi_mod")) destination = mod.FullPath.Substring(0,
                mod.FullPath.Length - ".zi_mod".Length) + ".zipmod";
            else if (lower.EndsWith(".zi_")) destination = mod.FullPath.Substring(0,
                mod.FullPath.Length - ".zi_".Length) + ".zip";
            else if (lower.EndsWith(".disabled")) destination = mod.FullPath.Substring(0,
                mod.FullPath.Length - ".disabled".Length);
            else if (lower.EndsWith(".zipmod")) destination = mod.FullPath.Substring(0,
                mod.FullPath.Length - ".zipmod".Length) + ".zi_mod";
            else if (lower.EndsWith(".zip")) destination = mod.FullPath.Substring(0,
                mod.FullPath.Length - ".zip".Length) + ".zi_";
            else throw new InvalidOperationException("不支持切换该文件扩展名。");
            if (File.Exists(destination) || Directory.Exists(destination))
                throw new IOException("切换目标已存在：" + destination);
            File.Move(mod.FullPath, destination);
            return destination;
        }

        public static ModSwitchResult EnableWarehouseCategory(string gameRoot, string category)
        {
            List<ModCategoryState> categories = ModProfileManager.GetCategories(gameRoot);
            ModCategoryState target = categories.FirstOrDefault(c =>
                string.Equals(c.Name, category, StringComparison.CurrentCultureIgnoreCase));
            if (target == null) throw new InvalidOperationException("找不到所属的受管分类：" + category);
            HashSet<string> enabled = new HashSet<string>(categories.Where(c => c.IsEnabled)
                .Select(c => c.Name), StringComparer.CurrentCultureIgnoreCase);
            enabled.Add(target.Name);
            return ModProfileManager.Apply(gameRoot, enabled);
        }

        private static void AddRoot(List<ModArchiveItem> result, string root, bool warehouse,
            Action<int, string> progress, Func<bool> cancellationRequested)
        {
            if (!Directory.Exists(root)) return;
            foreach (string file in EnumerateArchives(root))
            {
                ThrowIfCancelled(cancellationRequested);
                ModArchiveItem item = ReadManifest(file);
                item.IsWarehouse = warehouse;
                item.IsIndividuallyDisabled = IsDisabledName(file);
                item.RelativePath = SourceScanner.GetRelativePath(root, file);
                item.Category = GetCategory(item.RelativePath);
                result.Add(item);
                if (progress != null && (result.Count == 1 || result.Count % 100 == 0))
                    progress(result.Count, item.RelativePath);
            }
        }

        private static ModArchiveItem ReadManifest(string path)
        {
            ModArchiveItem item = new ModArchiveItem();
            item.FullPath = path;
            item.FileName = GetVisibleFileName(path);
            item.DisplayName = Path.GetFileNameWithoutExtension(item.FileName);
            try { item.Length = new FileInfo(path).Length; } catch { }
            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(path))
                {
                    ZipArchiveEntry manifest = archive.Entries.FirstOrDefault(e =>
                        string.Equals(e.FullName.Replace('\\', '/'), "manifest.xml",
                            StringComparison.OrdinalIgnoreCase));
                    if (manifest == null) return item;
                    string xml;
                    using (StreamReader reader = new StreamReader(manifest.Open(), Encoding.UTF8, true))
                        xml = reader.ReadToEnd();
                    item.Guid = GetElement(xml, "guid");
                    item.DisplayName = GetElement(xml, "name");
                    item.Version = GetElement(xml, "version");
                    item.Author = GetElement(xml, "author");
                    if (string.IsNullOrWhiteSpace(item.DisplayName))
                        item.DisplayName = Path.GetFileNameWithoutExtension(item.FileName);
                    item.HasValidManifest = !string.IsNullOrWhiteSpace(item.Guid);
                }
            }
            catch { }
            return item;
        }

        private static string GetElement(string xml, string name)
        {
            Match match = Regex.Match(xml, "<" + name + "\\s*>(.*?)</" + name + "\\s*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success ? System.Net.WebUtility.HtmlDecode(match.Groups[1].Value.Trim()) :
                string.Empty;
        }

        private static string GetVisibleFileName(string path)
        {
            string name = Path.GetFileName(path);
            if (name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - ".disabled".Length);
            if (name.EndsWith(".zi_mod", StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - ".zi_mod".Length) + ".zipmod";
            if (name.EndsWith(".zi_", StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - ".zi_".Length) + ".zip";
            return name;
        }

        private static string GetCategory(string relative)
        {
            int split = relative.IndexOf(Path.DirectorySeparatorChar);
            return split < 0 ? "_根目录" : relative.Substring(0, split);
        }

        private static IEnumerable<string> EnumerateArchives(string root)
        {
            Stack<string> pending = new Stack<string>(); pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                string[] files; string[] directories;
                try { files = Directory.GetFiles(directory); directories = Directory.GetDirectories(directory); }
                catch { continue; }
                foreach (string file in files)
                    if (IsArchiveName(file)) yield return file;
                foreach (string child in directories)
                {
                    try
                    {
                        if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
                    }
                    catch { continue; }
                    pending.Push(child);
                }
            }
        }

        private static bool IsArchiveName(string path)
        {
            string lower = path.ToLowerInvariant();
            return lower.EndsWith(".zipmod") || lower.EndsWith(".zip") ||
                   lower.EndsWith(".zi_mod") || lower.EndsWith(".zi_") ||
                   lower.EndsWith(".zipmod.disabled") || lower.EndsWith(".zip.disabled");
        }

        private static bool IsDisabledName(string path)
        {
            string lower = path.ToLowerInvariant();
            return lower.EndsWith(".zi_mod") || lower.EndsWith(".zi_") ||
                   lower.EndsWith(".disabled");
        }

        private static void ThrowIfCancelled(Func<bool> cancellationRequested)
        {
            if (cancellationRequested != null && cancellationRequested())
                throw new OperationCanceledException();
        }
    }

    public sealed class CardDependencyReport
    {
        public CardDependencyReport()
        {
            Found = new List<ModArchiveItem>();
            MissingGuids = new List<string>();
        }
        public List<ModArchiveItem> Found { get; private set; }
        public List<string> MissingGuids { get; private set; }
    }

    public static class CardDependencyResolver
    {
        private static readonly Regex TokenRegex = new Regex(
            "[A-Za-z0-9][A-Za-z0-9._:/-]{2,240}", RegexOptions.Compiled);

        public static CardDependencyReport Resolve(string cardPath, IEnumerable<ModArchiveItem> mods)
        {
            return Resolve(cardPath, mods, null);
        }

        public static CardDependencyReport Resolve(string cardPath, IEnumerable<ModArchiveItem> mods,
            Func<bool> cancellationRequested)
        {
            PngInspection inspection = PngCardInspector.Inspect(cardPath);
            if (!inspection.IsValidPng || inspection.TrailingBytes <= 0)
                throw new InvalidDataException("该文件不是带扩展数据的有效卡片 PNG。");
            if (inspection.TrailingBytes > int.MaxValue)
                throw new InvalidDataException("卡片扩展数据过大，无法安全解析。");
            byte[] bytes = new byte[(int)inspection.TrailingBytes];
            using (FileStream stream = new FileStream(cardPath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                stream.Position = inspection.PngEndOffset;
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int read = stream.Read(bytes, offset, bytes.Length - offset);
                    if (read <= 0) break;
                    offset += read;
                }
            }
            string raw = Encoding.UTF8.GetString(bytes);
            MatchCollection tokenMatches = TokenRegex.Matches(raw);
            List<string> ordered = new List<string>();
            foreach (Match match in tokenMatches)
            {
                if ((ordered.Count & 4095) == 0 && cancellationRequested != null &&
                    cancellationRequested()) throw new OperationCanceledException();
                ordered.Add(match.Value);
            }

            CardDependencyReport report = new CardDependencyReport();
            Dictionary<string, List<ModArchiveItem>> byGuid = mods.Where(m =>
                !string.IsNullOrWhiteSpace(m.Guid)).GroupBy(m => m.Guid,
                    StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(),
                    StringComparer.OrdinalIgnoreCase);
            HashSet<string> referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < ordered.Count; i++)
            {
                if ((i & 4095) == 0 && cancellationRequested != null && cancellationRequested())
                    throw new OperationCanceledException();
                string key = ordered[i - 1];
                string value = ordered[i];
                if (!(string.Equals(key, "ModID", StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(key, "GUID", StringComparison.OrdinalIgnoreCase) ||
                      key.EndsWith("InfoGUID", StringComparison.OrdinalIgnoreCase))) continue;
                if (!IsPlausibleGuid(value)) continue;
                if (byGuid.ContainsKey(value)) { referenced.Add(value); continue; }
                if (!report.MissingGuids.Contains(value, StringComparer.OrdinalIgnoreCase))
                    report.MissingGuids.Add(value);
            }
            foreach (string guid in referenced)
                report.Found.AddRange(byGuid[guid]);
            report.Found.Sort(delegate(ModArchiveItem a, ModArchiveItem b)
            { return StringComparer.CurrentCultureIgnoreCase.Compare(a.DisplayName, b.DisplayName); });
            report.MissingGuids.Sort(StringComparer.OrdinalIgnoreCase);
            return report;
        }

        private static bool IsPlausibleGuid(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length < 4 || value.Length > 200) return false;
            if (value.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return false;
            return value.IndexOf('.') >= 0 || value.IndexOf('-') >= 0;
        }
    }
}
