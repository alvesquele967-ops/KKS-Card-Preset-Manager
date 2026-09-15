using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YuyeCardImporter
{
    public sealed class ModCategoryState
    {
        public string Name { get; set; }
        public bool IsEnabled { get; set; }
        public int ArchiveCount { get; set; }
        public long Bytes { get; set; }
        public string DirectoryPath { get; set; }
    }

    public sealed class ModSwitchResult
    {
        public int Enabled { get; set; }
        public int Disabled { get; set; }
    }

    public sealed class ModConflictReport
    {
        public ModConflictReport()
        {
            Examples = new List<string>();
        }

        public int ConflictGroups { get; set; }
        public int DuplicateArchives { get; set; }
        public int InvalidSelectedArchives { get; set; }
        public List<string> Examples { get; private set; }
    }

    public static class ModProfileManager
    {
        public const string LastProfileName = "上次切换前";
        private const string RegistryName = ".managed-categories.txt";
        private const string ProfilesDirectoryName = ".profiles";

        public static List<ModCategoryState> GetCategories(string gameRoot)
        {
            string root = NormalizeGameRoot(gameRoot);
            string modsRoot = Path.Combine(root, "mods");
            string warehouseRoot = Path.Combine(root, "Mod仓库");
            HashSet<string> names = DiscoverManagedNames(root);
            List<ModCategoryState> result = new List<ModCategoryState>();

            foreach (string name in names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase))
            {
                string active = Path.Combine(modsRoot, name);
                string disabled = Path.Combine(warehouseRoot, name);
                bool hasActive = Directory.Exists(active);
                bool hasDisabled = Directory.Exists(disabled);
                if (hasActive && hasDisabled)
                    throw new IOException("同一 Mod 分类同时存在于启用区和仓库，请先人工合并：" + name);
                if (!hasActive && !hasDisabled) continue;

                string path = hasActive ? active : disabled;
                ModCategoryState state = new ModCategoryState();
                state.Name = name;
                state.IsEnabled = hasActive;
                state.DirectoryPath = path;
                int count;
                long bytes;
                CountArchives(path, out count, out bytes);
                state.ArchiveCount = count;
                state.Bytes = bytes;
                result.Add(state);
            }
            return result;
        }

        public static string[] GetRunningGameProcesses()
        {
            string[] relevant = { "KoikatsuSunshine", "KoikatsuSunshine_VR", "CharaStudio", "VRTheater" };
            List<string> running = new List<string>();
            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    if (relevant.Any(n => string.Equals(n, process.ProcessName,
                        StringComparison.OrdinalIgnoreCase)))
                    {
                        // Windows 偶尔会短暂保留一个已退出进程的空壳条目：0 句柄、
                        // 只有几十 KB 工作集。它不应永久阻止配置档切换。
                        try
                        {
                            if (process.HasExited || (process.HandleCount == 0 &&
                                process.WorkingSet64 < 1024L * 1024L)) continue;
                        }
                        catch { }
                        running.Add(process.ProcessName + " (PID " + process.Id + ")");
                    }
                }
                catch { }
                finally { process.Dispose(); }
            }
            return running.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static ModSwitchResult Apply(string gameRoot, IEnumerable<string> enabledNames)
        {
            return ApplyCore(gameRoot, enabledNames);
        }

        public static void SaveProfile(string gameRoot, string profileName,
            IEnumerable<string> enabledNames)
        {
            string root = NormalizeGameRoot(gameRoot);
            ValidateProfileName(profileName);
            string directory = Path.Combine(root, "Mod仓库", ProfilesDirectoryName);
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, profileName.Trim() + ".txt");
            string[] names = enabledNames.Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim()).Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
            File.WriteAllLines(path, names, new UTF8Encoding(true));
        }

        public static string[] LoadProfile(string gameRoot, string profileName)
        {
            string root = NormalizeGameRoot(gameRoot);
            ValidateProfileName(profileName);
            string path = Path.Combine(root, "Mod仓库", ProfilesDirectoryName,
                profileName.Trim() + ".txt");
            if (!File.Exists(path)) throw new FileNotFoundException("找不到 Mod 配置档。", path);
            return File.ReadAllLines(path, Encoding.UTF8)
                .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim())
                .Distinct(StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        public static string[] GetProfileNames(string gameRoot)
        {
            string root = NormalizeGameRoot(gameRoot);
            string directory = Path.Combine(root, "Mod仓库", ProfilesDirectoryName);
            if (!Directory.Exists(directory)) return new string[0];
            return Directory.GetFiles(directory, "*.txt", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        public static ModConflictReport AnalyzeConflicts(string gameRoot,
            IEnumerable<string> desiredEnabledNames)
        {
            string root = NormalizeGameRoot(gameRoot);
            HashSet<string> desired = new HashSet<string>(desiredEnabledNames,
                StringComparer.CurrentCultureIgnoreCase);
            List<ModCategoryState> categories = GetCategories(root);
            HashSet<string> managed = new HashSet<string>(categories.Select(c => c.Name),
                StringComparer.CurrentCultureIgnoreCase);
            List<string> archives = new List<string>();
            HashSet<string> selectedManagedArchives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string modsRoot = Path.Combine(root, "mods");

            if (Directory.Exists(modsRoot))
            {
                archives.AddRange(GetArchives(modsRoot, SearchOption.TopDirectoryOnly, false));
                foreach (string directory in Directory.GetDirectories(modsRoot))
                {
                    string name = Path.GetFileName(directory);
                    if (managed.Contains(name) && !desired.Contains(name)) continue;
                    List<string> found = GetArchives(directory, SearchOption.AllDirectories, false);
                    archives.AddRange(found);
                    if (managed.Contains(name))
                        foreach (string file in found) selectedManagedArchives.Add(file);
                }
            }

            string warehouseRoot = Path.Combine(root, "Mod仓库");
            foreach (ModCategoryState category in categories)
            {
                if (category.IsEnabled || !desired.Contains(category.Name)) continue;
                List<string> found = GetArchives(category.DirectoryPath, SearchOption.AllDirectories, false);
                archives.AddRange(found);
                foreach (string file in found) selectedManagedArchives.Add(file);
            }

            Dictionary<string, List<string>> byGuid = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase);
            ModConflictReport report = new ModConflictReport();
            foreach (string archive in archives.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string guid;
                if (!TryReadGuid(archive, out guid))
                {
                    if (selectedManagedArchives.Contains(archive)) report.InvalidSelectedArchives++;
                    continue;
                }
                List<string> list;
                if (!byGuid.TryGetValue(guid, out list))
                {
                    list = new List<string>();
                    byGuid.Add(guid, list);
                }
                list.Add(archive);
            }

            foreach (KeyValuePair<string, List<string>> pair in byGuid)
            {
                if (pair.Value.Count < 2 || !pair.Value.Any(selectedManagedArchives.Contains)) continue;
                report.ConflictGroups++;
                report.DuplicateArchives += pair.Value.Count - 1;
                if (report.Examples.Count < 12)
                {
                    string names = string.Join(" | ", pair.Value.Take(3).Select(Path.GetFileName).ToArray());
                    report.Examples.Add(pair.Key + "：" + names);
                }
            }
            return report;
        }

        private static ModSwitchResult ApplyCore(string gameRoot, IEnumerable<string> enabledNames)
        {
            string root = NormalizeGameRoot(gameRoot);
            List<ModCategoryState> categories = GetCategories(root);
            HashSet<string> desired = new HashSet<string>(enabledNames,
                StringComparer.CurrentCultureIgnoreCase);
            HashSet<string> known = new HashSet<string>(categories.Select(c => c.Name),
                StringComparer.CurrentCultureIgnoreCase);
            string unknown = desired.FirstOrDefault(n => !known.Contains(n));
            if (unknown != null) throw new InvalidOperationException("配置档包含不存在的分类：" + unknown);

            SaveProfile(root, LastProfileName, categories.Where(c => c.IsEnabled).Select(c => c.Name));
            string modsRoot = Path.Combine(root, "mods");
            string warehouseRoot = Path.Combine(root, "Mod仓库");
            Directory.CreateDirectory(modsRoot);
            Directory.CreateDirectory(warehouseRoot);
            List<string[]> moved = new List<string[]>();
            ModSwitchResult result = new ModSwitchResult();
            try
            {
                foreach (ModCategoryState category in categories)
                {
                    bool shouldEnable = desired.Contains(category.Name);
                    if (shouldEnable == category.IsEnabled) continue;
                    string source = category.DirectoryPath;
                    string destination = Path.Combine(shouldEnable ? modsRoot : warehouseRoot, category.Name);
                    EnsureExactChild(shouldEnable ? warehouseRoot : modsRoot, source);
                    EnsureExactChild(shouldEnable ? modsRoot : warehouseRoot, destination);
                    if (Directory.Exists(destination) || File.Exists(destination))
                        throw new IOException("目标分类已存在：" + destination);
                    Directory.Move(source, destination);
                    moved.Add(new[] { source, destination });
                    if (shouldEnable) result.Enabled++; else result.Disabled++;
                }
                WriteRegistry(root, known);
                return result;
            }
            catch
            {
                for (int i = moved.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        if (Directory.Exists(moved[i][1]) && !Directory.Exists(moved[i][0]))
                            Directory.Move(moved[i][1], moved[i][0]);
                    }
                    catch { }
                }
                throw;
            }
        }

        private static HashSet<string> DiscoverManagedNames(string root)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            string modsRoot = Path.Combine(root, "mods");
            if (Directory.Exists(modsRoot))
                foreach (string directory in Directory.GetDirectories(modsRoot))
                    if (!Path.GetFileName(directory).StartsWith(".", StringComparison.Ordinal))
                        names.Add(Path.GetFileName(directory));

            string warehouseRoot = Path.Combine(root, "Mod仓库");
            if (Directory.Exists(warehouseRoot))
                foreach (string directory in Directory.GetDirectories(warehouseRoot))
                    if (!Path.GetFileName(directory).StartsWith(".", StringComparison.Ordinal))
                        names.Add(Path.GetFileName(directory));

            string registry = Path.Combine(warehouseRoot, RegistryName);
            if (File.Exists(registry))
                foreach (string line in File.ReadAllLines(registry, Encoding.UTF8))
                    if (!string.IsNullOrWhiteSpace(line)) names.Add(line.Trim());

            string recordsRoot = Path.Combine(root, "UserData", "CardImportAssets");
            if (Directory.Exists(recordsRoot))
            {
                foreach (string directory in Directory.GetDirectories(recordsRoot))
                {
                    string name = Path.GetFileName(directory);
                    if (File.Exists(Path.Combine(directory, "导入记录.txt")) &&
                        (Directory.Exists(Path.Combine(root, "mods", name)) ||
                         Directory.Exists(Path.Combine(warehouseRoot, name))))
                        names.Add(name);
                }
            }
            return names;
        }

        private static void WriteRegistry(string root, IEnumerable<string> names)
        {
            string warehouseRoot = Path.Combine(root, "Mod仓库");
            Directory.CreateDirectory(warehouseRoot);
            File.WriteAllLines(Path.Combine(warehouseRoot, RegistryName),
                names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray(),
                new UTF8Encoding(true));
        }

        private static List<string> GetArchives(string root, SearchOption option,
            bool includeDisabled = true)
        {
            if (!Directory.Exists(root)) return new List<string>();
            return Directory.GetFiles(root, "*", option).Where(f =>
            {
                string extension = Path.GetExtension(f);
                bool archive = string.Equals(extension, ".zipmod", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(extension, ".zi_mod", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(extension, ".zi_", StringComparison.OrdinalIgnoreCase) ||
                       f.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                if (!archive) return false;
                if (includeDisabled) return true;
                return !string.Equals(extension, ".zi_mod", StringComparison.OrdinalIgnoreCase) &&
                       !string.Equals(extension, ".zi_", StringComparison.OrdinalIgnoreCase) &&
                       !f.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
            }).ToList();
        }

        private static void CountArchives(string root, out int count, out long bytes)
        {
            count = 0; bytes = 0;
            foreach (string file in GetArchives(root, SearchOption.AllDirectories))
            {
                count++;
                try { bytes += new FileInfo(file).Length; } catch { }
            }
        }

        private static bool TryReadGuid(string path, out string guid)
        {
            guid = null;
            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(path))
                {
                    ZipArchiveEntry manifest = archive.Entries.FirstOrDefault(e =>
                        string.Equals(e.FullName.Replace('\\', '/'), "manifest.xml",
                            StringComparison.OrdinalIgnoreCase));
                    if (manifest == null) return false;
                    string xml;
                    using (StreamReader reader = new StreamReader(manifest.Open(), Encoding.UTF8, true))
                        xml = reader.ReadToEnd();
                    Match match = Regex.Match(xml, "<guid\\s*>(.*?)</guid\\s*>",
                        RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    if (!match.Success || string.IsNullOrWhiteSpace(match.Groups[1].Value)) return false;
                    guid = match.Groups[1].Value.Trim();
                    return true;
                }
            }
            catch { return false; }
        }

        private static string NormalizeGameRoot(string gameRoot)
        {
            if (string.IsNullOrWhiteSpace(gameRoot)) throw new ArgumentException("游戏根目录不能为空。");
            string root = Path.GetFullPath(gameRoot.Trim()).TrimEnd(Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException("游戏根目录不存在：" + root);
            return root;
        }

        private static void EnsureExactChild(string parent, string child)
        {
            string expected = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar) +
                              Path.DirectorySeparatorChar;
            string actual = Path.GetFullPath(child);
            if (!actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase) ||
                actual.Substring(expected.Length).IndexOf(Path.DirectorySeparatorChar) >= 0)
                throw new InvalidOperationException("Mod 分类路径越界，已停止切换：" + actual);
        }

        private static void ValidateProfileName(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName)) throw new ArgumentException("请输入配置档名称。");
            string value = profileName.Trim();
            if (value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || value == "." || value == "..")
                throw new ArgumentException("配置档名称包含 Windows 不允许的字符。");
        }
    }
}
