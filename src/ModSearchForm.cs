using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal sealed class ModSearchForm : Form
    {
        private readonly string gameRoot;
        private readonly BackgroundWorker worker;
        private List<ModArchiveItem> allMods = new List<ModArchiveItem>();
        private TextBox searchBox;
        private ComboBox scopeBox;
        private ComboBox stateBox;
        private ListView list;
        private Label statusLabel;
        private Button refreshButton;

        public ModSearchForm(string gameRoot)
        {
            this.gameRoot = gameRoot;
            Text = "搜索与开关 Zipmod";
            StartPosition = FormStartPosition.CenterParent;
            Size = new System.Drawing.Size(1120, 700);
            MinimumSize = new System.Drawing.Size(800, 520);
            BackColor = UiTheme.Background; ForeColor = UiTheme.Text; Font = UiTheme.NormalFont;
            BuildLayout();
            worker = new BackgroundWorker { WorkerReportsProgress = true,
                WorkerSupportsCancellation = true };
            worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                try
                {
                    e.Result = ModArchiveIndex.Build(gameRoot, delegate(int count, string path)
                    { worker.ReportProgress(0, "已读取 " + count + " 个包：" + path); },
                    delegate { return worker.CancellationPending; });
                }
                catch (OperationCanceledException) { e.Cancel = true; }
            };
            worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            { if (!IsDisposed && !Disposing) statusLabel.Text = Convert.ToString(e.UserState); };
            worker.RunWorkerCompleted += WorkerCompleted;
            Shown += delegate { StartIndex(); };
        }

        private void BuildLayout()
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 102, BackColor = UiTheme.Surface };
            Label title = new Label { Text = "Zipmod 索引与开关", ForeColor = UiTheme.Text,
                Font = new System.Drawing.Font("Microsoft YaHei UI", 15F, System.Drawing.FontStyle.Bold),
                Location = new System.Drawing.Point(18, 10), AutoSize = true };
            Label hint = new Label { Text = "搜索清单名称、文件名、目录、GUID、作者和版本；单包开关下次启动生效。",
                ForeColor = UiTheme.Muted, Location = new System.Drawing.Point(20, 42), AutoSize = true };
            searchBox = UiTheme.MakeTextBox(); searchBox.SetBounds(20, 67, 430, 28);
            searchBox.TextChanged += delegate { ApplyFilter(); };
            scopeBox = MakeCombo(new[] { "完全查找（全部字段）", "仅名称", "仅文件夹/分类", "仅完整路径", "仅 GUID/作者/版本" });
            scopeBox.SetBounds(460, 67, 170, 28); scopeBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            stateBox = MakeCombo(new[] { "全部状态", "启用", "停用", "清单损坏" });
            stateBox.SetBounds(640, 67, 120, 28); stateBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            refreshButton = UiTheme.MakeButton("重新索引", false); refreshButton.SetBounds(770, 64, 110, 34);
            refreshButton.Click += delegate { StartIndex(); };
            header.Controls.Add(title); header.Controls.Add(hint); header.Controls.Add(searchBox);
            header.Controls.Add(scopeBox); header.Controls.Add(stateBox); header.Controls.Add(refreshButton);

            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
                HideSelection = false, BorderStyle = BorderStyle.None, BackColor = UiTheme.Surface,
                ForeColor = UiTheme.Text };
            list.Columns.Add("Mod 名称", 250); list.Columns.Add("状态", 90);
            list.Columns.Add("分类", 180); list.Columns.Add("GUID", 260);
            list.Columns.Add("作者", 130); list.Columns.Add("版本", 80); list.Columns.Add("文件路径", 420);
            list.DoubleClick += ToggleSelected;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("启用/停用所选 Mod", null, ToggleSelected);
            menu.Items.Add("复制 GUID", null, CopyGuid);
            menu.Items.Add("在资源管理器中定位", null, LocateSelected);
            list.ContextMenuStrip = menu;

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 50, BackColor = UiTheme.Background,
                Padding = new Padding(12, 8, 12, 8) };
            statusLabel = UiTheme.MakeLabel("等待建立 Mod 索引", UiTheme.Muted); statusLabel.Dock = DockStyle.Fill;
            Button close = UiTheme.MakeButton("关闭", false); close.Dock = DockStyle.Right; close.Width = 90;
            close.Click += delegate { Close(); };
            footer.Controls.Add(statusLabel); footer.Controls.Add(close);
            Controls.Add(list); Controls.Add(footer); Controls.Add(header);
        }

        private static ComboBox MakeCombo(string[] items)
        {
            ComboBox box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiTheme.Surface2, ForeColor = UiTheme.Text };
            box.Items.AddRange(items); box.SelectedIndex = 0; return box;
        }

        private void StartIndex()
        {
            if (worker.IsBusy) return;
            list.Items.Clear(); searchBox.Enabled = false; refreshButton.Enabled = false;
            statusLabel.Text = "正在读取 mods 与 Mod仓库 的 manifest.xml…";
            worker.RunWorkerAsync();
        }

        private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (IsDisposed || Disposing) return;
            searchBox.Enabled = true; refreshButton.Enabled = true;
            if (e.Cancelled) { statusLabel.Text = "Mod 索引已取消"; return; }
            if (e.Error != null)
            {
                MessageBox.Show(this, e.Error.Message, "Mod 索引失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            allMods = (List<ModArchiveItem>)e.Result;
            ApplyFilter(); searchBox.Focus();
        }

        private void ApplyFilter()
        {
            if (worker.IsBusy) return;
            List<ModArchiveItem> matches = ModArchiveIndex.Filter(allMods, searchBox.Text,
                Convert.ToString(scopeBox.SelectedItem), Convert.ToString(stateBox.SelectedItem));
            list.BeginUpdate(); list.Items.Clear(); int shown = 0;
            foreach (ModArchiveItem mod in matches)
            {
                if (shown >= 5000) break;
                ListViewItem row = new ListViewItem(mod.DisplayName);
                row.SubItems.Add(mod.StateText); row.SubItems.Add(mod.Category); row.SubItems.Add(mod.Guid);
                row.SubItems.Add(mod.Author); row.SubItems.Add(mod.Version); row.SubItems.Add(mod.RelativePath);
                row.Tag = mod;
                if (!mod.IsEnabled) row.ForeColor = mod.HasValidManifest ? UiTheme.Muted : UiTheme.Error;
                list.Items.Add(row); shown++;
            }
            list.EndUpdate();
            statusLabel.Text = "共索引 " + allMods.Count + " 个包；匹配 " + matches.Count + "，显示 " + shown +
                (matches.Count > shown ? "（请继续输入关键词）" : string.Empty);
        }

        private ModArchiveItem SelectedMod()
        {
            return list.SelectedItems.Count == 0 ? null : (ModArchiveItem)list.SelectedItems[0].Tag;
        }

        private void ToggleSelected(object sender, EventArgs e)
        {
            ModArchiveItem mod = SelectedMod(); if (mod == null) return;
            if (!WarnIfGameRunning()) return;
            try
            {
                if (mod.IsWarehouse)
                {
                    DialogResult answer = MessageBox.Show(this,
                        "该包位于停用分类“" + mod.Category + "”。\n启用它会同时启用这个分类中的其他 Mod。继续吗？",
                        "启用所属分类", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (answer != DialogResult.Yes) return;
                    ModArchiveIndex.EnableWarehouseCategory(gameRoot, mod.Category);
                    StartIndex();
                }
                else
                {
                    string newPath = ModArchiveIndex.ToggleIndividual(mod);
                    mod.FullPath = newPath;
                    mod.IsIndividuallyDisabled = !mod.IsIndividuallyDisabled;
                    mod.RelativePath = SourceScanner.GetRelativePath(Path.Combine(gameRoot, "mods"), newPath);
                    ApplyFilter();
                }
            }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "Mod 切换失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private bool WarnIfGameRunning()
        {
            string[] running = ModProfileManager.GetRunningGameProcesses();
            if (running.Length == 0) return true;
            return MessageBox.Show(this, "检测到可能正在运行的 KKS / Studio：\n" +
                string.Join("\n", running) + "\n\n仍要修改 Mod 状态吗？修改只会在重启后生效。",
                "运行状态警告", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void CopyGuid(object sender, EventArgs e)
        {
            ModArchiveItem mod = SelectedMod();
            if (mod != null && !string.IsNullOrWhiteSpace(mod.Guid)) Clipboard.SetText(mod.Guid);
        }

        private void LocateSelected(object sender, EventArgs e)
        {
            ModArchiveItem mod = SelectedMod(); if (mod == null || !File.Exists(mod.FullPath)) return;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + mod.FullPath + "\"")
                { UseShellExecute = true }); }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "无法定位文件", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (worker != null && worker.IsBusy)
            { worker.CancelAsync(); statusLabel.Text = "正在中断 Mod 索引…"; }
            base.OnFormClosing(e);
        }
    }
}
