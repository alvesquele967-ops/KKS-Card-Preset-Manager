using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace YuyeCardImporter
{
    public static class SourceScanner
    {
        private static readonly string[] EyeWords =
            { "eye", "iris", "pupil", "eyeball", "瞳", "眼" };
        private static readonly string[] FaceWords =
            { "face", "cheek", "mouth", "lip", "brow", "眉", "脸", "面部" };
        private static readonly string[] BodyWords =
            { "body", "skin", "torso", "tattoo", "身体", "肌肤", "皮肤" };

        public static ScanResult Scan(string sourceRoot, Action<int, string> progress)
        {
            if (string.IsNullOrWhiteSpace(sourceRoot))
                throw new ArgumentException("请选择角色卡来源文件夹。");

            string root = Path.GetFullPath(sourceRoot.Trim());
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException("来源文件夹不存在：" + root);

            ScanResult result = new ScanResult();
            result.SourceRoot = root;
            int visited = 0;

            foreach (string file in EnumerateFilesSafely(root, result.Warnings))
            {
                visited++;
                if (progress != null && (visited == 1 || visited % 20 == 0))
                    progress(visited, GetRelativePath(root, file));

                ScanItem item = Classify(root, file, result.Warnings);
                result.Items.Add(item);
            }

            result.Items.Sort(delegate(ScanItem a, ScanItem b)
            {
                return StringComparer.CurrentCultureIgnoreCase.Compare(a.RelativePath, b.RelativePath);
            });
            if (progress != null) progress(visited, "扫描完成");
            return result;
        }

        public static List<GroupSummary> Summarize(ScanResult result)
        {
            Dictionary<string, GroupSummary> groups =
                new Dictionary<string, GroupSummary>(StringComparer.CurrentCultureIgnoreCase);

            foreach (ScanItem item in result.Items)
            {
                GroupSummary summary;
                if (!groups.TryGetValue(item.GroupName, out summary))
                {
                    summary = new GroupSummary();
                    summary.Name = item.GroupName;
                    groups.Add(item.GroupName, summary);
                }

                switch (item.Kind)
                {
                    case ImportFileKind.CharacterCard: summary.Cards++; break;
                    case ImportFileKind.Zipmod: summary.Mods++; break;
                    case ImportFileKind.Archive: summary.Archives++; break;
                    case ImportFileKind.Ignored: summary.Ignored++; break;
                    default:
                        if (item.IsTexture) summary.Textures++;
                        else summary.Ignored++;
                        break;
                }
                if (item.Kind != ImportFileKind.Ignored && item.Kind != ImportFileKind.Archive)
                    summary.ImportableBytes += item.Length;
            }

            return groups.Values.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static ScanItem Classify(string root, string file, List<string> warnings)
        {
            FileInfo info = new FileInfo(file);
            string relative = GetRelativePath(root, file);
            ScanItem item = new ScanItem();
            item.SourcePath = file;
            item.RelativePath = relative;
            item.GroupName = GetGroupName(relative);
            item.Length = info.Length;
            item.CardFormat = string.Empty;

            string extension = info.Extension.ToLowerInvariant();
            if (extension == ".zipmod")
            {
                item.Kind = ImportFileKind.Zipmod;
                return item;
            }
            if (extension == ".7z" || extension == ".rar" || extension == ".zip")
            {
                item.Kind = ImportFileKind.Archive;
                return item;
            }
            if (extension != ".png")
            {
                item.Kind = ImportFileKind.Ignored;
                return item;
            }

            try
            {
                PngInspection inspection = PngCardInspector.Inspect(file);
                if (inspection.IsCharacterCard)
                {
                    item.Kind = ImportFileKind.CharacterCard;
                    item.CardFormat = inspection.CardFormat;
                    return item;
                }
                if (!inspection.IsValidPng)
                    warnings.Add("无法作为有效 PNG 读取：" + relative);
            }
            catch (Exception ex)
            {
                warnings.Add("读取 PNG 失败：" + relative + "（" + ex.Message + "）");
                item.Kind = ImportFileKind.Ignored;
                return item;
            }

            string name = info.Name.ToLowerInvariant();
            if (ContainsAny(name, EyeWords)) item.Kind = ImportFileKind.EyeTexture;
            else if (ContainsAny(name, FaceWords)) item.Kind = ImportFileKind.FaceTexture;
            else if (ContainsAny(name, BodyWords)) item.Kind = ImportFileKind.BodyTexture;
            else item.Kind = ImportFileKind.OtherTexture;
            return item;
        }

        private static IEnumerable<string> EnumerateFilesSafely(string root, List<string> warnings)
        {
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                string[] files = new string[0];
                string[] directories = new string[0];
                try
                {
                    files = Directory.GetFiles(directory);
                    directories = Directory.GetDirectories(directory);
                }
                catch (Exception ex)
                {
                    warnings.Add("跳过无法访问的目录：" + directory + "（" + ex.Message + "）");
                }

                Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
                foreach (string file in files) yield return file;

                Array.Sort(directories, StringComparer.CurrentCultureIgnoreCase);
                for (int i = directories.Length - 1; i >= 0; i--)
                {
                    try
                    {
                        if ((File.GetAttributes(directories[i]) & FileAttributes.ReparsePoint) != 0)
                        {
                            warnings.Add("为避免循环，已跳过链接目录：" + directories[i]);
                            continue;
                        }
                    }
                    catch { continue; }
                    pending.Push(directories[i]);
                }
            }
        }

        internal static string GetRelativePath(string root, string path)
        {
            string rootWithSlash = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                   + Path.DirectorySeparatorChar;
            Uri rootUri = new Uri(rootWithSlash);
            Uri pathUri = new Uri(path);
            string relative = Uri.UnescapeDataString(rootUri.MakeRelativeUri(pathUri).ToString());
            return relative.Replace('/', Path.DirectorySeparatorChar);
        }

        private static string GetGroupName(string relative)
        {
            int index = relative.IndexOf(Path.DirectorySeparatorChar);
            return index < 0 ? "_根目录" : relative.Substring(0, index);
        }

        private static bool ContainsAny(string value, string[] words)
        {
            foreach (string word in words)
                if (value.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
