using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KksCardManager
{
    public static class Importer
    {
        public static ImportResult Execute(ImportPlan plan, Action<ImportProgress> progress,
            Func<bool> cancellationRequested)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            EnsureEnoughFreeSpace(plan);
            EnsureCategoryStillAvailable(plan);

            string stagingRoot = Path.Combine(plan.GameRoot,
                ".KksCardManager-Staging-" + Guid.NewGuid().ToString("N"));
            ImportResult result = new ImportResult();
            result.EffectiveCategory = plan.EffectiveCategory;

            try
            {
                Directory.CreateDirectory(stagingRoot);
                int completedFiles = 0;
                long completedBytes = 0;

                foreach (ImportMapping mapping in plan.Mappings)
                {
                    ThrowIfCancelled(cancellationRequested);
                    string stagedPath = Path.Combine(stagingRoot, mapping.DestinationRelativePath);
                    string directory = Path.GetDirectoryName(stagedPath);
                    if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

                    Action<long> itemProgress = delegate(long fileBytes)
                    {
                        if (progress != null)
                        {
                            ImportProgress state = new ImportProgress();
                            state.CompletedFiles = completedFiles;
                            state.TotalFiles = plan.Mappings.Count;
                            state.CompletedBytes = completedBytes + fileBytes;
                            state.TotalBytes = plan.TotalBytes;
                            state.CurrentRelativePath = mapping.Item.RelativePath;
                            progress(state);
                        }
                    };

                    if (mapping.Item.Kind == ImportFileKind.UnpackedZipmod)
                    {
                        ZipmodPackager.Create(mapping.Item.SourcePath, stagedPath, itemProgress,
                            cancellationRequested);
                        result.PackedZipmods++;
                    }
                    else
                    {
                        CopyFile(mapping.Item.SourcePath, stagedPath, itemProgress,
                            cancellationRequested);
                    }

                    File.SetLastWriteTimeUtc(stagedPath,
                        mapping.Item.Kind == ImportFileKind.UnpackedZipmod
                            ? Directory.GetLastWriteTimeUtc(mapping.Item.SourcePath)
                            : File.GetLastWriteTimeUtc(mapping.Item.SourcePath));
                    completedFiles++;
                    completedBytes += mapping.Item.Length;
                    result.CopiedFiles = completedFiles;
                    result.CopiedBytes = completedBytes;
                }

                ThrowIfCancelled(cancellationRequested);
                string stagedManifest = WriteManifest(stagingRoot, plan);
                Commit(stagingRoot, plan);
                result.ManifestPath = Path.Combine(plan.GameRoot,
                    SourceScanner.GetRelativePath(stagingRoot, stagedManifest));

                if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true);
                if (progress != null)
                {
                    ImportProgress done = new ImportProgress();
                    done.CompletedFiles = plan.Mappings.Count;
                    done.TotalFiles = plan.Mappings.Count;
                    done.CompletedBytes = plan.TotalBytes;
                    done.TotalBytes = plan.TotalBytes;
                    done.CurrentRelativePath = "导入完成";
                    progress(done);
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                SafeDeleteStaging(stagingRoot, plan.GameRoot);
                result.Cancelled = true;
                return result;
            }
            catch
            {
                SafeDeleteStaging(stagingRoot, plan.GameRoot);
                throw;
            }
        }

        private static void CopyFile(string source, string destination, Action<long> progress,
            Func<bool> cancellationRequested)
        {
            const int bufferSize = 1024 * 1024;
            byte[] buffer = new byte[bufferSize];
            long copied = 0;
            using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize, FileOptions.SequentialScan))
            using (FileStream output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize, FileOptions.SequentialScan))
            {
                while (true)
                {
                    ThrowIfCancelled(cancellationRequested);
                    int count = input.Read(buffer, 0, buffer.Length);
                    if (count <= 0) break;
                    output.Write(buffer, 0, count);
                    copied += count;
                    if (progress != null) progress(copied);
                }
                output.Flush(true);
            }
        }

        private static string WriteManifest(string stagingRoot, ImportPlan plan)
        {
            string relative = Path.Combine("UserData", "CardImportAssets", plan.EffectiveCategory,
                "导入记录.txt");
            string path = Path.Combine(stagingRoot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (StreamWriter writer = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                writer.WriteLine("KKS Card & Preset Manager - 导入记录");
                writer.WriteLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                writer.WriteLine("来源：" + plan.SourceRoot);
                writer.WriteLine("游戏：" + plan.GameRoot);
                writer.WriteLine("分类：" + plan.EffectiveCategory);
                writer.WriteLine("文件：" + plan.Mappings.Count);
                writer.WriteLine();
                foreach (ImportMapping mapping in plan.Mappings)
                    writer.WriteLine(mapping.Item.Kind + "\t" + mapping.Item.RelativePath +
                        "\t=>\t" + mapping.DestinationRelativePath);
            }
            return path;
        }

        private static void Commit(string stagingRoot, ImportPlan plan)
        {
            List<string[]> moved = new List<string[]>();
            string[] relatives =
            {
                Path.Combine("UserData", "chara", "female", plan.EffectiveCategory),
                Path.Combine("UserData", "Studio", "scene", plan.EffectiveCategory),
                Path.Combine("mods", plan.EffectiveCategory),
                Path.Combine("Mod仓库", plan.EffectiveCategory),
                Path.Combine("UserData", "CardImportAssets", plan.EffectiveCategory)
            };

            try
            {
                foreach (string relative in relatives)
                {
                    string staged = Path.Combine(stagingRoot, relative);
                    if (!Directory.Exists(staged)) continue;
                    string final = Path.Combine(plan.GameRoot, relative);
                    if (Directory.Exists(final) || File.Exists(final))
                        throw new IOException("导入期间目标分类被占用：" + final);
                    Directory.CreateDirectory(Path.GetDirectoryName(final));
                    Directory.Move(staged, final);
                    moved.Add(new[] { staged, final });
                }
            }
            catch
            {
                for (int i = moved.Count - 1; i >= 0; i--)
                {
                    string staged = moved[i][0];
                    string final = moved[i][1];
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(staged));
                        if (Directory.Exists(final) && !Directory.Exists(staged))
                            Directory.Move(final, staged);
                    }
                    catch { }
                }
                throw;
            }
        }

        private static void EnsureCategoryStillAvailable(ImportPlan plan)
        {
            string available = ImportPlanBuilder.FindAvailableCategory(plan.GameRoot,
                plan.EffectiveCategory);
            if (!string.Equals(available, plan.EffectiveCategory, StringComparison.OrdinalIgnoreCase))
                throw new IOException("目标分类刚刚被其他程序创建，请重新预览后再导入。");
        }

        private static void EnsureEnoughFreeSpace(ImportPlan plan)
        {
            string root = Path.GetPathRoot(Path.GetFullPath(plan.GameRoot));
            DriveInfo drive = new DriveInfo(root);
            long required = plan.TotalBytes + 64L * 1024L * 1024L;
            if (drive.AvailableFreeSpace < required)
                throw new IOException("磁盘空间不足。至少还需要 " + FormatBytes(required) + "。");
        }

        private static void ThrowIfCancelled(Func<bool> cancellationRequested)
        {
            if (cancellationRequested != null && cancellationRequested())
                throw new OperationCanceledException();
        }

        private static void SafeDeleteStaging(string stagingRoot, string gameRoot)
        {
            try
            {
                string fullStage = Path.GetFullPath(stagingRoot);
                string fullRoot = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar) +
                                  Path.DirectorySeparatorChar;
                if (fullStage.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(fullStage).StartsWith(".KksCardManager-Staging-",
                        StringComparison.OrdinalIgnoreCase) && Directory.Exists(fullStage))
                    Directory.Delete(fullStage, true);
            }
            catch { }
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 ? "0" : "0.0") + " " + units[unit];
        }
    }
}
