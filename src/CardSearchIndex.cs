using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace YuyeCardImporter
{
    public sealed class CardSearchItem
    {
        public string FullPath { get; set; }
        public string RelativePath { get; set; }
        public string FileName { get; set; }
        public string Category { get; set; }
        public string CardFormat { get; set; }
        public string AssetType { get; set; }
        public long Length { get; set; }
        public DateTime LastWriteTime { get; set; }

        internal string SearchText
        {
            get
            {
                return (FileName + " " + Category + " " + RelativePath + " " + CardFormat + " " + AssetType + " " +
                    LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")).ToLowerInvariant();
            }
        }
    }

    public static class CardSearchIndex
    {
        public static List<CardSearchItem> Build(string gameRoot, Action<int, string> progress)
        {
            string root = Path.GetFullPath(gameRoot.Trim());
            string cardRoot = Path.Combine(root, "UserData", "chara", "female");
            if (!Directory.Exists(cardRoot))
                throw new DirectoryNotFoundException("找不到女性角色卡目录：" + cardRoot);

            List<CardSearchItem> cards = new List<CardSearchItem>();
            int checkedFiles = 0;
            AddRoot(cards, cardRoot, "角色卡", ref checkedFiles, progress);
            Sort(cards);
            if (progress != null) progress(checkedFiles, "索引完成");
            return cards;
        }

        public static List<CardSearchItem> BuildAll(string gameRoot, Action<int, string> progress)
        {
            return BuildAllCore(gameRoot, progress, null);
        }

        public static List<CardSearchItem> BuildAllCached(string gameRoot, bool forceRefresh,
            Action<int, string> progress)
        {
            return BuildAllCached(gameRoot, forceRefresh, progress, null);
        }

        public static List<CardSearchItem> BuildAllCached(string gameRoot, bool forceRefresh,
            Action<int, string> progress, Func<bool> cancellationRequested)
        {
            Dictionary<string, CardSearchItem> cache = forceRefresh ? null : LoadCache(gameRoot);
            List<CardSearchItem> result = BuildAllCore(gameRoot, progress, cache, cancellationRequested);
            ThrowIfCancelled(cancellationRequested);
            SaveCache(gameRoot, result);
            return result;
        }

        private static List<CardSearchItem> BuildAllCore(string gameRoot, Action<int, string> progress,
            Dictionary<string, CardSearchItem> cache, Func<bool> cancellationRequested = null)
        {
            string root = Path.GetFullPath(gameRoot.Trim());
            List<CardSearchItem> cards = new List<CardSearchItem>();
            int checkedFiles = 0;
            string characterRoot = Path.Combine(root, "UserData", "chara", "female");
            string sceneRoot = Path.Combine(root, "UserData", "Studio", "scene");
            if (Directory.Exists(characterRoot))
                AddRoot(cards, characterRoot, "角色卡", ref checkedFiles, progress, cache,
                    cancellationRequested);
            if (Directory.Exists(sceneRoot))
                AddRoot(cards, sceneRoot, "场景卡", ref checkedFiles, progress, cache,
                    cancellationRequested);
            if (!Directory.Exists(characterRoot) && !Directory.Exists(sceneRoot))
                throw new DirectoryNotFoundException("找不到角色卡或场景卡目录。");
            Sort(cards);
            if (progress != null) progress(checkedFiles, "索引完成");
            return cards;
        }

        private static void AddRoot(List<CardSearchItem> cards, string cardRoot, string assetType,
            ref int checkedFiles, Action<int, string> progress,
            Dictionary<string, CardSearchItem> cache = null, Func<bool> cancellationRequested = null)
        {
            foreach (string file in EnumeratePngFiles(cardRoot))
            {
                ThrowIfCancelled(cancellationRequested);
                checkedFiles++;
                if (progress != null && (checkedFiles == 1 || checkedFiles % 100 == 0))
                    progress(checkedFiles, SourceScanner.GetRelativePath(cardRoot, file));
                try
                {
                    FileInfo info = new FileInfo(file);
                    CardSearchItem cached;
                    if (cache != null && cache.TryGetValue(file, out cached) &&
                        cached.AssetType == assetType && cached.Length == info.Length &&
                        cached.LastWriteTime.ToUniversalTime().Ticks == info.LastWriteTimeUtc.Ticks)
                    {
                        cards.Add(cached);
                        continue;
                    }
                    PngInspection inspection = PngCardInspector.Inspect(file);
                    if (assetType == "角色卡" && !inspection.IsCharacterCard) continue;
                    if (assetType == "场景卡" && !inspection.IsSceneCard) continue;
                    string relative = SourceScanner.GetRelativePath(cardRoot, file);
                    CardSearchItem item = new CardSearchItem();
                    item.FullPath = file;
                    item.RelativePath = relative;
                    item.FileName = Path.GetFileNameWithoutExtension(file);
                    item.Category = GetCategory(relative);
                    item.CardFormat = inspection.CardFormat;
                    item.AssetType = assetType;
                    item.Length = info.Length;
                    item.LastWriteTime = info.LastWriteTime;
                    cards.Add(item);
                }
                catch { }
            }
        }

        private static Dictionary<string, CardSearchItem> LoadCache(string gameRoot)
        {
            Dictionary<string, CardSearchItem> cache = new Dictionary<string, CardSearchItem>(
                StringComparer.OrdinalIgnoreCase);
            string path = GetCachePath(gameRoot);
            if (!File.Exists(path)) return cache;
            try
            {
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] p = line.Split('\t');
                    if (p.Length != 8) continue;
                    CardSearchItem item = new CardSearchItem();
                    item.FullPath = Decode(p[0]); item.RelativePath = Decode(p[1]);
                    item.FileName = Decode(p[2]); item.Category = Decode(p[3]);
                    item.CardFormat = Decode(p[4]); item.AssetType = Decode(p[5]);
                    long length; long ticks;
                    if (!long.TryParse(p[6], out length) || !long.TryParse(p[7], out ticks)) continue;
                    item.Length = length; item.LastWriteTime = new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
                    cache[item.FullPath] = item;
                }
            }
            catch { cache.Clear(); }
            return cache;
        }

        private static void SaveCache(string gameRoot, IEnumerable<CardSearchItem> cards)
        {
            try
            {
                string path = GetCachePath(gameRoot);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (StreamWriter writer = new StreamWriter(path, false, new UTF8Encoding(false)))
                {
                    foreach (CardSearchItem item in cards)
                        writer.WriteLine(string.Join("\t", new[] { Encode(item.FullPath),
                            Encode(item.RelativePath), Encode(item.FileName), Encode(item.Category),
                            Encode(item.CardFormat), Encode(item.AssetType), item.Length.ToString(),
                            item.LastWriteTime.ToUniversalTime().Ticks.ToString() }));
                }
            }
            catch { }
        }

        private static string GetCachePath(string gameRoot)
        {
            byte[] hash;
            using (SHA1 sha = SHA1.Create())
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(gameRoot).ToLowerInvariant()));
            string id = BitConverter.ToString(hash).Replace("-", string.Empty).Substring(0, 16);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "YuyeCardImporter", "cache", "cards-scenes-" + id + ".tsv");
        }

        private static string Encode(string value)
        { return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty)); }

        private static string Decode(string value)
        { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }

        private static void ThrowIfCancelled(Func<bool> cancellationRequested)
        {
            if (cancellationRequested != null && cancellationRequested())
                throw new OperationCanceledException();
        }

        private static void Sort(List<CardSearchItem> cards)
        {
            cards.Sort(delegate(CardSearchItem a, CardSearchItem b)
            {
                int byName = StringComparer.CurrentCultureIgnoreCase.Compare(a.FileName, b.FileName);
                return byName != 0 ? byName :
                    StringComparer.CurrentCultureIgnoreCase.Compare(a.RelativePath, b.RelativePath);
            });
        }

        public static List<CardSearchItem> Filter(IEnumerable<CardSearchItem> cards, string query)
        {
            return Filter(cards, query, "全部字段", "全部类型");
        }

        public static List<CardSearchItem> Filter(IEnumerable<CardSearchItem> cards, string query,
            string scope, string assetType)
        {
            string[] terms = (query ?? string.Empty).Split((char[])null,
                StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<CardSearchItem> filtered = cards;
            if (assetType == "角色卡" || assetType == "场景卡")
                filtered = filtered.Where(c => c.AssetType == assetType);
            if (terms.Length == 0) return filtered.ToList();
            string[] lowered = terms.Select(t => t.ToLowerInvariant()).ToArray();
            return filtered.Where(card =>
            {
                string text;
                switch (scope)
                {
                    case "仅名称": text = card.FileName; break;
                    case "仅文件夹/分类": text = card.Category + " " +
                        (Path.GetDirectoryName(card.RelativePath) ?? string.Empty); break;
                    case "仅完整路径": text = card.RelativePath; break;
                    case "仅格式/日期": text = card.CardFormat + " " +
                        card.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"); break;
                    default: text = card.SearchText; break;
                }
                text = text.ToLowerInvariant();
                return lowered.All(text.Contains);
            }).ToList();
        }

        private static string GetCategory(string relative)
        {
            int split = relative.IndexOf(Path.DirectorySeparatorChar);
            return split < 0 ? "_根目录" : relative.Substring(0, split);
        }

        private static IEnumerable<string> EnumeratePngFiles(string root)
        {
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                string[] files;
                string[] directories;
                try
                {
                    files = Directory.GetFiles(directory, "*.png", SearchOption.TopDirectoryOnly);
                    directories = Directory.GetDirectories(directory);
                }
                catch { continue; }
                Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
                foreach (string file in files) yield return file;
                Array.Sort(directories, StringComparer.CurrentCultureIgnoreCase);
                for (int i = directories.Length - 1; i >= 0; i--)
                {
                    try
                    {
                        if ((File.GetAttributes(directories[i]) & FileAttributes.ReparsePoint) != 0) continue;
                    }
                    catch { continue; }
                    pending.Push(directories[i]);
                }
            }
        }
    }
}
