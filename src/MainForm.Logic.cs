using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KksCardManager
{
    internal sealed partial class MainForm
    {
        private void InitializeWorkers()
        {
            scanWorker = new BackgroundWorker { WorkerReportsProgress = true };
            scanWorker.DoWork += ScanWorkerDoWork;
            scanWorker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            { statusLabel.Text = Convert.ToString(e.UserState); };
            scanWorker.RunWorkerCompleted += ScanWorkerCompleted;

            importWorker = new BackgroundWorker { WorkerReportsProgress = true, WorkerSupportsCancellation = true };
            importWorker.DoWork += ImportWorkerDoWork;
            importWorker.ProgressChanged += ImportWorkerProgressChanged;
            importWorker.RunWorkerCompleted += ImportWorkerCompleted;

            sourceBox.TextChanged += delegate { currentScan = null; RefreshActionState(); };
            gameBox.TextChanged += delegate { AnalyzeGameRoot(); };
            categoryBox.TextChanged += delegate { UpdateDestinationText(); RefreshActionState(); };
            archiveCheck.CheckedChanged += delegate { RefreshActionState(); };
            disableImportedModsCheck.CheckedChanged += delegate
            { UpdateDestinationText(); RefreshActionState(); };
            preserveCardFoldersCheck.CheckedChanged += delegate { RefreshActionState(); };
            preserveModFoldersCheck.CheckedChanged += delegate { RefreshActionState(); };
            preserveSceneFoldersCheck.CheckedChanged += delegate { RefreshActionState(); };
        }

        private void BrowseSource(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择包含角色卡、场景卡与 Mod 的来源文件夹";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(sourceBox.Text)) dialog.SelectedPath = sourceBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                { sourceBox.Text = dialog.SelectedPath; StartScan(sender, e); }
            }
        }

        private void BrowseGame(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择恋活2根目录（应包含 UserData / mods / BepInEx）";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(gameBox.Text)) dialog.SelectedPath = gameBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) gameBox.Text = dialog.SelectedPath;
            }
        }

        private void StartScan(object sender, EventArgs e)
        {
            if (scanWorker.IsBusy || importWorker.IsBusy) return;
            if (!Directory.Exists(sourceBox.Text.Trim()))
            { MessageBox.Show(this, "请选择有效的卡片与 Mod 来源文件夹。", "无法扫描",
                MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            currentScan = null; groupList.Items.Clear(); logBox.Clear();
            scanButton.Enabled = false; progressBar.Style = ProgressBarStyle.Marquee;
            statusLabel.Text = "正在递归扫描，不依赖固定目录层级…";
            scanWorker.RunWorkerAsync(sourceBox.Text.Trim());
            RefreshActionState();
        }

        private void ScanWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            e.Result = SourceScanner.Scan(Convert.ToString(e.Argument), delegate(int count, string path)
            { scanWorker.ReportProgress(0, "已检查 " + count + " 个文件：" + path); });
        }

        private void ScanWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            progressBar.Style = ProgressBarStyle.Continuous; progressBar.Value = 0;
            scanButton.Enabled = true;
            if (e.Error != null)
            { statusLabel.Text = "扫描失败"; Log("错误：" + e.Error.Message); RefreshActionState(); return; }

            currentScan = (ScanResult)e.Result;
            PopulateScanResult();
            SaveCurrentSettings();
            RefreshActionState();
        }

        private void PopulateScanResult()
        {
            groupList.BeginUpdate(); groupList.Items.Clear();
            List<GroupSummary> groups = SourceScanner.Summarize(currentScan);
            foreach (GroupSummary group in groups)
            {
                bool useful = group.Cards + group.Scenes + group.Mods + group.Textures > 0;
                string state = useful ? "可导入" : (group.Archives > 0 ? "仅有压缩备份" : "未识别内容");
                ListViewItem row = new ListViewItem(group.Name);
                row.SubItems.Add(group.Cards.ToString()); row.SubItems.Add(group.Scenes.ToString());
                row.SubItems.Add(group.Mods.ToString());
                row.SubItems.Add(group.Textures.ToString()); row.SubItems.Add(group.Archives.ToString());
                row.SubItems.Add(state); row.Tag = group; row.Checked = useful;
                if (!useful) row.ForeColor = UiTheme.Muted;
                groupList.Items.Add(row);
            }
            groupList.EndUpdate();

            cardsValue.Text = currentScan.Items.Count(i => i.Kind == ImportFileKind.CharacterCard).ToString();
            scenesValue.Text = currentScan.Items.Count(i => i.Kind == ImportFileKind.SceneCard).ToString();
            modsValue.Text = currentScan.Items.Count(i => i.IsMod).ToString();
            texturesValue.Text = currentScan.Items.Count(i => i.IsTexture).ToString();
            archivesValue.Text = currentScan.Items.Count(i => i.Kind == ImportFileKind.Archive).ToString();
            sizeValue.Text = FormatBytes(currentScan.Items.Where(i => i.Kind != ImportFileKind.Ignored &&
                i.Kind != ImportFileKind.Archive).Sum(i => i.Length));

            int kk = currentScan.Items.Count(i => i.Kind == ImportFileKind.CharacterCard && i.CardFormat == "KK");
            int kks = currentScan.Items.Count(i => i.Kind == ImportFileKind.CharacterCard && i.CardFormat == "KKS");
            int packed = currentScan.Items.Count(i => i.Kind == ImportFileKind.Zipmod);
            int unpacked = currentScan.Items.Count(i => i.Kind == ImportFileKind.UnpackedZipmod);
            Log("扫描完成：" + groups.Count + " 个原始分组。角色卡 " + cardsValue.Text +
                "（KK " + kk + " / KKS " + kks + "），场景卡 " + scenesValue.Text +
                "，Mod " + modsValue.Text +
                "（现成 Zipmod " + packed + " / 待自动打包 " + unpacked + "）" +
                "，独立贴图 " + texturesValue.Text + "。");
            Log("直属包含 manifest.xml + abdata 的目录会作为一个 Mod 自动封装，不会再把其中缩略图误判为独立贴图。");
            Log("识别依据是 PNG 内部卡片签名与文件类型；角色卡、场景卡与 Mod 的目录层级由上方三个选项分别控制，同名文件会自动编号。");
            foreach (string warning in currentScan.Warnings.Take(20)) Log("提示：" + warning);
            statusLabel.Text = "扫描完成，可预览目标后导入";
        }

        private void AnalyzeGameRoot()
        {
            try { currentGameInfo = GameRootAnalyzer.Analyze(gameBox.Text); }
            catch { currentGameInfo = new GameRootInfo(); }
            if (currentGameInfo.IsRecognized)
            {
                gameStateLabel.Text = currentGameInfo.HasBrowserFolders ?
                    "✓ 已识别游戏目录；支持角色卡分类文件夹" :
                    "⚠ 已识别游戏目录；未检测到 BrowserFolders";
                gameStateLabel.ForeColor = currentGameInfo.HasBrowserFolders ? UiTheme.Accent2 : UiTheme.Warning;
            }
            else if(string.IsNullOrWhiteSpace(gameBox.Text))
            { gameStateLabel.Text = "请先选择包含 CharaStudio.exe 的游戏目录。";
              gameStateLabel.ForeColor = UiTheme.Muted; }
            else
            { gameStateLabel.Text = "未识别：请选择含游戏 EXE 或 UserData+BepInEx 的根目录";
                gameStateLabel.ForeColor = UiTheme.Error; }
            UpdateDestinationText(); RefreshActionState();
        }

        private void UpdateDestinationText()
        {
            if (currentGameInfo == null || !currentGameInfo.IsRecognized)
            { destinationLabel.Text = "选择并验证游戏根目录后显示目标位置"; return; }
            string category = string.IsNullOrWhiteSpace(categoryBox.Text) ? "<新分类>" : categoryBox.Text.Trim();
            string modRoot = disableImportedModsCheck.Checked ? "Mod仓库（停用）" : "mods（启用）";
            destinationLabel.Text = "卡：UserData\\chara\\female\\" + category +
                "   |   场景：UserData\\Studio\\scene\\" + category +
                "   |   Mod：" + modRoot + "\\" + category +
                "   |   贴图：UserData\\CardImportAssets\\" + category;
        }

        private void Log(string message)
        {
            if (logBox.TextLength > 0) logBox.AppendText(Environment.NewLine);
            logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message);
        }

        private ImportPlan BuildCurrentPlan()
        {
            if (currentScan == null) throw new InvalidOperationException("请先扫描来源文件夹。");
            if (currentGameInfo == null || !currentGameInfo.IsRecognized)
                throw new InvalidOperationException("请选择正确的恋活2游戏根目录。");
            List<string> groups = new List<string>();
            foreach (ListViewItem row in groupList.Items)
                if (row.Checked) groups.Add(((GroupSummary)row.Tag).Name);
            return ImportPlanBuilder.Build(currentScan, groups, gameBox.Text,
                categoryBox.Text, archiveCheck.Checked, disableImportedModsCheck.Checked,
                preserveCardFoldersCheck.Checked, preserveModFoldersCheck.Checked,
                preserveSceneFoldersCheck.Checked);
        }

        private void ShowPreview(object sender, EventArgs e)
        {
            try
            {
                ImportPlan plan = BuildCurrentPlan();
                using (DetailsForm form = new DetailsForm(plan)) form.ShowDialog(this);
            }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "无法生成预览", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void StartImport(object sender, EventArgs e)
        {
            if (importWorker.IsBusy || scanWorker.IsBusy) return;
            ImportPlan plan;
            try { plan = BuildCurrentPlan(); }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "无法导入", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            string notes = string.Empty;
            if (!currentGameInfo.HasBrowserFolders)
                notes += "\n\n注意：未检测到 BrowserFolders；分类子文件夹可能不会在游戏浏览器中显示。";
            if (!currentGameInfo.HasSideloader)
                notes += "\n注意：未检测到 Sideloader；Zipmod 可能不会加载。";
            string renamed = plan.EffectiveCategory == plan.RequestedCategory ? string.Empty :
                "\n同名分类已存在，将自动使用：" + plan.EffectiveCategory;
            DialogResult answer = MessageBox.Show(this,
                "准备导入 " + plan.Mappings.Count + " 个文件（" + FormatBytes(plan.TotalBytes) + "）" +
                "\n其中自动打包 Zipmod：" + plan.Mappings.Count(m =>
                    m.Item.Kind == ImportFileKind.UnpackedZipmod) +
                (plan.ImportModsDisabled ? "\nMod 将先进入停用仓库，不会被 KKS/Studio 扫描。" :
                    "\nMod 将立即启用，下次启动会被扫描。") +
                "\n新分类：" + plan.EffectiveCategory + renamed +
                "\n\n所有文件会先复制到临时区，完整成功后才落位。" + notes,
                "确认安全导入", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if (answer != DialogResult.OK) return;

            SaveCurrentSettings(); SetBusy(true); progressBar.Value = 0;
            statusLabel.Text = "正在复制到安全临时区…";
            Log("开始导入到新分类：" + plan.EffectiveCategory);
            importWorker.RunWorkerAsync(plan);
        }

        private void CancelImport(object sender, EventArgs e)
        {
            if (importWorker.IsBusy)
            { importWorker.CancelAsync(); cancelButton.Enabled = false; statusLabel.Text = "正在安全取消并清理临时文件…"; }
        }

        private void ImportWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            ImportPlan plan = (ImportPlan)e.Argument;
            e.Result = Importer.Execute(plan, delegate(ImportProgress state)
            {
                int percent = state.TotalBytes <= 0 ? 0 :
                    (int)Math.Min(100L, state.CompletedBytes * 100L / state.TotalBytes);
                importWorker.ReportProgress(percent, state);
            }, delegate { return importWorker.CancellationPending; });
        }

        private void ImportWorkerProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            progressBar.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
            ImportProgress state = e.UserState as ImportProgress;
            if (state != null) statusLabel.Text = "[" + state.CompletedFiles + "/" + state.TotalFiles +
                "] " + state.CurrentRelativePath;
        }

        private void ImportWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            SetBusy(false);
            if (e.Error != null)
            {
                statusLabel.Text = "导入失败，临时文件已清理"; Log("导入失败：" + e.Error.Message);
                MessageBox.Show(this, e.Error.Message, "导入失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            ImportResult result = (ImportResult)e.Result;
            if (result.Cancelled)
            { progressBar.Value = 0; statusLabel.Text = "已取消，未改动正式分类"; Log("用户取消导入，临时文件已清理。"); return; }

            progressBar.Value = 100; statusLabel.Text = "导入完成";
            Log("导入完成：" + result.CopiedFiles + " 个文件，" + FormatBytes(result.CopiedBytes) +
                "，自动打包 Zipmod " + result.PackedZipmods + " 个。记录：" + result.ManifestPath);
            string cardFolder = Path.Combine(gameBox.Text, "UserData", "chara", "female", result.EffectiveCategory);
            DialogResult open = MessageBox.Show(this,
                "导入完成。\n分类：" + result.EffectiveCategory +
                "\n文件：" + result.CopiedFiles +
                "\n自动打包 Zipmod：" + result.PackedZipmods +
                "\n\n是否打开角色卡分类文件夹？",
                "完成", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (open == DialogResult.Yes && Directory.Exists(cardFolder))
                System.Diagnostics.Process.Start("explorer.exe", "\"" + cardFolder + "\"");
            AnalyzeGameRoot();
        }

        private void SetBusy(bool busy)
        {
            sourceBox.Enabled = !busy; gameBox.Enabled = !busy; categoryBox.Enabled = !busy;
            archiveCheck.Enabled = !busy; disableImportedModsCheck.Enabled = !busy;
            preserveCardFoldersCheck.Enabled = !busy; preserveModFoldersCheck.Enabled = !busy;
            preserveSceneFoldersCheck.Enabled = !busy;
            groupList.Enabled = !busy; scanButton.Enabled = !busy; manageModsButton.Enabled = !busy;
            searchCardsButton.Enabled = !busy;
            searchModsButton.Enabled = !busy;
            previewButton.Enabled = !busy; importButton.Visible = !busy; cancelButton.Visible = busy;
            cancelButton.Enabled = busy;
        }

        private void RefreshActionState()
        {
            bool hasChecked = false;
            if (groupList != null)
                foreach (ListViewItem row in groupList.Items) if (row.Checked) { hasChecked = true; break; }
            bool ready = currentScan != null && currentGameInfo != null && currentGameInfo.IsRecognized &&
                         hasChecked && !string.IsNullOrWhiteSpace(categoryBox.Text) &&
                         !scanWorker.IsBusy && !importWorker.IsBusy;
            previewButton.Enabled = ready; importButton.Enabled = ready;
            if (!scanWorker.IsBusy && !importWorker.IsBusy) scanButton.Enabled = true;
        }

        private void OpenHistory()
        {
            using (HistoryForm form = new HistoryForm(gameBox.Text.Trim()))
            {
                form.ShowDialog(this);
                if (presets != null)
                    presets.RefreshAfterHistory(form.LibraryChanged, form.SceneRestored);
            }
        }

        private void OpenDiagnostics()
        {
            using (DiagnosticsForm form = new DiagnosticsForm(gameBox.Text.Trim()))
                form.ShowDialog(this);
        }

        private async void RunStartupMaintenance()
        {
            try { await Engine.Run(new { op = "historyAuto" }, gameBox.Text.Trim()); }
            catch { }
        }

        private void OpenModManager(object sender, EventArgs e)
        {
            if (currentGameInfo == null || !currentGameInfo.IsRecognized)
            {
                MessageBox.Show(this, "请先选择正确的恋活2游戏根目录。", "无法管理 Mod",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (ModManagerForm form = new ModManagerForm(currentGameInfo.Root))
                form.ShowDialog(this);
            AnalyzeGameRoot();
        }

        private void OpenCardSearch(object sender, EventArgs e)
        {
            if (currentGameInfo == null || !currentGameInfo.IsRecognized)
            {
                MessageBox.Show(this, "请先选择正确的恋活2游戏根目录。", "无法搜索角色卡",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (CardSearchForm form = new CardSearchForm(currentGameInfo.Root))
                form.ShowDialog(this);
        }

        private void OpenModSearch(object sender, EventArgs e)
        {
            if (currentGameInfo == null || !currentGameInfo.IsRecognized)
            {
                MessageBox.Show(this, "请先选择正确的恋活2游戏根目录。", "无法搜索 Mod",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (ModSearchForm form = new ModSearchForm(currentGameInfo.Root))
                form.ShowDialog(this);
        }
    }
}
