using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace YuyeCardImporter
{
    public static class GameRootAnalyzer
    {
        public static GameRootInfo Analyze(string gameRoot)
        {
            GameRootInfo info = new GameRootInfo();
            info.Root = string.IsNullOrWhiteSpace(gameRoot) ? string.Empty : Path.GetFullPath(gameRoot.Trim());
            info.DirectoryExists = Directory.Exists(info.Root);
            if (!info.DirectoryExists) return info;

            info.HasUserData = Directory.Exists(Path.Combine(info.Root, "UserData"));
            info.HasMods = Directory.Exists(Path.Combine(info.Root, "mods"));
            info.HasBepInEx = Directory.Exists(Path.Combine(info.Root, "BepInEx"));
            info.HasGameExecutable = HasGameExecutable(info.Root);

            string pluginRoot = Path.Combine(info.Root, "BepInEx");
            if (Directory.Exists(pluginRoot))
            {
                info.HasBrowserFolders = ContainsDll(pluginRoot, "BrowserFolders");
                info.HasSideloader = ContainsDll(pluginRoot, "Sideloader");
            }
            return info;
        }

        private static bool HasGameExecutable(string root)
        {
            try
            {
                foreach (string file in Directory.GetFiles(root, "*.exe", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    if ((name.Contains("koikatu") || name.Contains("koikatsu") ||
                         name.Contains("sunshine") || name == "kks") &&
                        !name.Contains("studio") && !name.Contains("manager") &&
                        !name.Contains("setting") && !name.Contains("update"))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static bool ContainsDll(string root, string fragment)
        {
            try
            {
                foreach (string file in Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories))
                    if (Path.GetFileName(file).IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
            }
            catch { }
            return false;
        }
    }

    public static class ImportPlanBuilder
    {
        public static ImportPlan Build(ScanResult scan, IEnumerable<string> selectedGroups,
            string gameRoot, string category, bool includeArchives, bool importModsDisabled = false,
            bool preserveCardFolders = false, bool preserveModFolders = true,
            bool preserveSceneFolders = false)
        {
            if (scan == null) throw new ArgumentNullException("scan");
            string root = Path.GetFullPath(gameRoot.Trim());
            ValidateCategory(category);

            HashSet<string> selected = new HashSet<string>(selectedGroups,
                StringComparer.CurrentCultureIgnoreCase);
            if (selected.Count == 0) throw new InvalidOperationException("请至少选择一个来源分组。");

            string requested = category.Trim();
            string effective = FindAvailableCategory(root, requested);
            ImportPlan plan = new ImportPlan();
            plan.SourceRoot = scan.SourceRoot;
            plan.GameRoot = root;
            plan.RequestedCategory = requested;
            plan.EffectiveCategory = effective;
            plan.IncludeArchives = includeArchives;
            plan.ImportModsDisabled = importModsDisabled;
            plan.PreserveCardFolders = preserveCardFolders;
            plan.PreserveModFolders = preserveModFolders;
            plan.PreserveSceneFolders = preserveSceneFolders;
            HashSet<string> usedDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (ScanItem item in scan.Items)
            {
                if (!selected.Contains(item.GroupName)) continue;
                if (item.Kind == ImportFileKind.Ignored) continue;
                if (item.Kind == ImportFileKind.Archive && !includeArchives) continue;

                string destination = GetDestination(root, effective, item, importModsDisabled,
                    preserveCardFolders, preserveModFolders, preserveSceneFolders);
                if (destination == null) continue;
                if (item.IsCard || item.IsMod)
                    destination = MakeUniqueFilePath(destination, usedDestinations);
                EnsureInsideRoot(root, destination);
                usedDestinations.Add(destination);

                ImportMapping mapping = new ImportMapping();
                mapping.Item = item;
                mapping.DestinationPath = destination;
                mapping.DestinationRelativePath = SourceScanner.GetRelativePath(root, destination);
                plan.Mappings.Add(mapping);
                plan.TotalBytes += item.Length;
            }

            if (plan.Mappings.Count == 0)
                throw new InvalidOperationException("所选分组中没有可导入的角色卡、场景卡、Mod 或贴图。");
            return plan;
        }

        public static string FindAvailableCategory(string gameRoot, string requested)
        {
            for (int i = 1; i <= 999; i++)
            {
                string candidate = i == 1 ? requested : requested + " (" + i + ")";
                if (!CategoryExists(gameRoot, candidate)) return candidate;
            }
            throw new IOException("无法为分类生成不重复的文件夹名称。");
        }

        private static bool CategoryExists(string root, string category)
        {
            return Directory.Exists(Path.Combine(root, "UserData", "chara", "female", category)) ||
                   Directory.Exists(Path.Combine(root, "UserData", "Studio", "scene", category)) ||
                   Directory.Exists(Path.Combine(root, "mods", category)) ||
                   Directory.Exists(Path.Combine(root, "Mod仓库", category)) ||
                   Directory.Exists(Path.Combine(root, "UserData", "CardImportAssets", category));
        }

        private static string GetDestination(string root, string category, ScanItem item,
            bool importModsDisabled, bool preserveCardFolders, bool preserveModFolders,
            bool preserveSceneFolders)
        {
            if (item.Kind == ImportFileKind.CharacterCard)
            {
                string cardRelative = preserveCardFolders
                    ? StripThroughDirectory(item.RelativePath, "female")
                    : Path.GetFileName(item.RelativePath);
                return Path.Combine(root, "UserData", "chara", "female", category, cardRelative);
            }
            if (item.Kind == ImportFileKind.SceneCard)
            {
                string sceneRelative = preserveSceneFolders
                    ? StripThroughDirectory(item.RelativePath, "scene")
                    : Path.GetFileName(item.RelativePath);
                return Path.Combine(root, "UserData", "Studio", "scene", category, sceneRelative);
            }
            if (item.Kind == ImportFileKind.Zipmod)
            {
                string modRelative = preserveModFolders
                    ? StripThroughDirectory(item.RelativePath, "mods")
                    : Path.GetFileName(item.RelativePath);
                return Path.Combine(root, importModsDisabled ? "Mod仓库" : "mods", category,
                    modRelative);
            }
            if (item.Kind == ImportFileKind.UnpackedZipmod)
            {
                string relative = item.RelativePath;
                if (string.IsNullOrEmpty(relative)) relative = Path.GetFileName(item.SourcePath);
                if (preserveModFolders) relative = StripThroughDirectory(relative, "mods");
                else relative = Path.GetFileName(relative);
                return Path.Combine(root, importModsDisabled ? "Mod仓库" : "mods", category,
                    relative + ".zipmod");
            }

            if (item.IsTexture || item.Kind == ImportFileKind.Archive)
            {
                string relativeDirectory = Path.GetDirectoryName(item.RelativePath);
                if (string.IsNullOrEmpty(relativeDirectory)) relativeDirectory = "_根目录";
                string bucket = GetBucket(item.Kind);
                return Path.Combine(root, "UserData", "CardImportAssets", category,
                    relativeDirectory, bucket, Path.GetFileName(item.RelativePath));
            }
            return null;
        }

        private static string StripThroughDirectory(string relativePath, string marker)
        {
            string[] parts = relativePath.Split(new[] { Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = parts.Length - 2; i >= 0; i--)
            {
                if (string.Equals(parts[i], marker, StringComparison.OrdinalIgnoreCase))
                    return string.Join(Path.DirectorySeparatorChar.ToString(), parts.Skip(i + 1).ToArray());
            }
            return relativePath;
        }

        private static string MakeUniqueFilePath(string path, HashSet<string> used)
        {
            if (!used.Contains(path)) return path;
            string directory = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            for (int i = 2; i <= 9999; i++)
            {
                string candidate = Path.Combine(directory, name + " (" + i + ")" + extension);
                if (!used.Contains(candidate)) return candidate;
            }
            throw new IOException("同名导入文件过多，无法生成唯一文件名：" + Path.GetFileName(path));
        }

        private static string GetBucket(ImportFileKind kind)
        {
            switch (kind)
            {
                case ImportFileKind.EyeTexture: return "眼睛贴图";
                case ImportFileKind.FaceTexture: return "脸部贴图";
                case ImportFileKind.BodyTexture: return "身体贴图";
                case ImportFileKind.Archive: return "原始压缩包";
                default: return "其他贴图";
            }
        }

        private static void ValidateCategory(string category)
        {
            if (string.IsNullOrWhiteSpace(category))
                throw new ArgumentException("请输入新分类文件夹名称。");
            string value = category.Trim();
            if (value == "." || value == ".." || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                value.Contains("\\") || value.Contains("/"))
                throw new ArgumentException("分类名称不能包含路径符号或 Windows 不允许的字符。");
            string upper = value.ToUpperInvariant();
            string[] reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4",
                "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4",
                "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
            if (reserved.Contains(upper)) throw new ArgumentException("该分类名称是 Windows 保留名称。");
        }

        private static void EnsureInsideRoot(string root, string destination)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
                              Path.DirectorySeparatorChar;
            string fullDestination = Path.GetFullPath(destination);
            if (!fullDestination.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("检测到目标路径越界，已停止导入。");
        }
    }
}
