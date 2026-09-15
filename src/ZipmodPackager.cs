using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace YuyeCardImporter
{
    public static class ZipmodPackager
    {
        public static bool IsUnpackedZipmodDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return false;
            return File.Exists(Path.Combine(directory, "manifest.xml")) &&
                   Directory.Exists(Path.Combine(directory, "abdata"));
        }

        public static bool IsZipmodArchive(string path)
        {
            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(path))
                {
                    bool manifest = false;
                    bool abdata = false;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/');
                        if (string.Equals(name, "manifest.xml", StringComparison.OrdinalIgnoreCase))
                            manifest = true;
                        if (name.StartsWith("abdata/", StringComparison.OrdinalIgnoreCase) &&
                            !name.EndsWith("/", StringComparison.Ordinal)) abdata = true;
                        if (manifest && abdata) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static long CalculateInputBytes(string sourceDirectory, Action<string> warning)
        {
            long total = 0;
            foreach (string file in EnumerateFiles(sourceDirectory, warning, false))
            {
                try { total += new FileInfo(file).Length; }
                catch (Exception ex)
                {
                    if (warning != null)
                        warning("无法读取已解包 Mod 文件大小：" + file + "（" + ex.Message + "）");
                }
            }
            return total;
        }

        public static void Create(string sourceDirectory, string destinationPath,
            Action<long> progress, Func<bool> cancellationRequested)
        {
            if (!IsUnpackedZipmodDirectory(sourceDirectory))
                throw new InvalidDataException("已解包 Mod 缺少直属 manifest.xml 或 abdata：" + sourceDirectory);

            List<string> files = new List<string>(EnumerateFiles(sourceDirectory, null, true));
            files.Sort(StringComparer.CurrentCultureIgnoreCase);
            bool hasAbdataFile = false;
            foreach (string file in files)
            {
                string relative = SourceScanner.GetRelativePath(sourceDirectory, file);
                if (relative.StartsWith("abdata" + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                    hasAbdataFile = true;
            }
            if (!hasAbdataFile)
                throw new InvalidDataException("已解包 Mod 的 abdata 中没有可打包文件：" + sourceDirectory);

            long completed = 0;
            const int bufferSize = 1024 * 1024;
            byte[] buffer = new byte[bufferSize];
            using (FileStream output = new FileStream(destinationPath, FileMode.CreateNew,
                FileAccess.ReadWrite, FileShare.None, bufferSize, FileOptions.SequentialScan))
            using (ZipArchive archive = new ZipArchive(output, ZipArchiveMode.Create, false))
            {
                foreach (string file in files)
                {
                    ThrowIfCancelled(cancellationRequested);
                    string relative = SourceScanner.GetRelativePath(sourceDirectory, file);
                    string entryName = relative.Replace(Path.DirectorySeparatorChar, '/');
                    ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
                    using (FileStream input = new FileStream(file, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, bufferSize, FileOptions.SequentialScan))
                    using (Stream entryStream = entry.Open())
                    {
                        while (true)
                        {
                            ThrowIfCancelled(cancellationRequested);
                            int count = input.Read(buffer, 0, buffer.Length);
                            if (count <= 0) break;
                            entryStream.Write(buffer, 0, count);
                            completed += count;
                            if (progress != null) progress(completed);
                        }
                    }
                }
            }
        }

        private static IEnumerable<string> EnumerateFiles(string root, Action<string> warning,
            bool strict)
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
                    files = Directory.GetFiles(directory);
                    directories = Directory.GetDirectories(directory);
                }
                catch (Exception ex)
                {
                    if (strict) throw new IOException("无法读取已解包 Mod 目录：" + directory, ex);
                    if (warning != null)
                        warning("跳过无法访问的 Mod 目录：" + directory + "（" + ex.Message + "）");
                    continue;
                }

                Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
                foreach (string file in files)
                {
                    try
                    {
                        if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        {
                            if (warning != null) warning("已跳过 Mod 中的链接文件：" + file);
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (strict) throw new IOException("无法读取 Mod 文件属性：" + file, ex);
                        if (warning != null)
                            warning("已跳过无法读取属性的 Mod 文件：" + file + "（" + ex.Message + "）");
                        continue;
                    }
                    yield return file;
                }

                Array.Sort(directories, StringComparer.CurrentCultureIgnoreCase);
                for (int i = directories.Length - 1; i >= 0; i--)
                {
                    try
                    {
                        if ((File.GetAttributes(directories[i]) & FileAttributes.ReparsePoint) != 0)
                        {
                            if (warning != null) warning("已跳过 Mod 中的链接目录：" + directories[i]);
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (strict) throw new IOException("无法读取 Mod 目录属性：" + directories[i], ex);
                        if (warning != null)
                            warning("已跳过无法读取属性的 Mod 目录：" + directories[i] +
                                "（" + ex.Message + "）");
                        continue;
                    }
                    pending.Push(directories[i]);
                }
            }
        }

        private static void ThrowIfCancelled(Func<bool> cancellationRequested)
        {
            if (cancellationRequested != null && cancellationRequested())
                throw new OperationCanceledException();
        }
    }
}
