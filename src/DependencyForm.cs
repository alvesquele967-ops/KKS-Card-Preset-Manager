using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal sealed class DependencyForm : Form
    {
        private readonly string gameRoot;
        private readonly CardSearchItem card;
        private readonly BackgroundWorker worker;
        private ListView list;
        private TextBox missingBox;
        private Label statusLabel;
        private Button toggleButton;

        private sealed class Result
        {
            public List<ModArchiveItem> Mods { get; set; }
            public CardDependencyReport Dependencies { get; set; }
        }

        public DependencyForm(string gameRoot, CardSearchItem card)
        {
            this.gameRoot = gameRoot; this.card = card;
            Text = "所需 Zipmod - " + card.FileName;
            StartPosition = FormStartPosition.CenterParent;
            Size = new System.Drawing.Size(980, 620);
            MinimumSize = new System.Drawing.Size(720, 460);
            BackColor = UiTheme.Background; ForeColor = UiTheme.Text; Font = UiTheme.NormalFont;
            BuildLayout();
            worker = new BackgroundWorker { WorkerReportsProgress = true,
                WorkerSupportsCancellation = true };
            worker.DoWork += WorkerDoWork;
            worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            { if (!IsDisposed && !Disposing) statusLabel.Text = Convert.ToString(e.UserState); };
            worker.RunWorkerCompleted += WorkerCompleted;
            Shown += delegate { StartResolve(); };
        }

        private void BuildLayout()
        {
            Label header = UiTheme.MakeLabel(card.AssetType + "：“" + card.FileName + "” 所记录的 Sideloader 依赖",
                UiTheme.Text); header.Dock = DockStyle.Top; header.Height = 48;
            header.Padding = new Padding(14, 0, 0, 0);
            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
                HideSelection = false, BorderStyle = BorderStyle.None, BackColor = UiTheme.Surface,
                ForeColor = UiTheme.Text };
            list.Columns.Add("Mod 名称", 250); list.Columns.Add("状态", 90); list.Columns.Add("GUID", 280);
            list.Columns.Add("分类", 180); list.Columns.Add("版本", 80); list.Columns.Add("文件", 300);
            list.DoubleClick += ToggleSelected;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("启用/停用所选 Mod", null, ToggleSelected);
            menu.Items.Add("在资源管理器中定位", null, LocateSelected);
            list.ContextMenuStrip = menu;
            missingBox = new TextBox { Dock = DockStyle.Bottom, Height = 76, Multiline = true,
                ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = UiTheme.Surface2,
                ForeColor = UiTheme.Warning, BorderStyle = BorderStyle.None };
            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = UiTheme.Background,
                Padding = new Padding(12, 8, 12, 8) };
            statusLabel = UiTheme.MakeLabel("准备解析依赖", UiTheme.Muted); statusLabel.Dock = DockStyle.Fill;
            toggleButton = UiTheme.MakeButton("启用/停用所选", false); toggleButton.Dock = DockStyle.Right;
            toggleButton.Width = 140; toggleButton.Enabled = false; toggleButton.Click += ToggleSelected;
            Button close = UiTheme.MakeButton("关闭", false); close.Dock = DockStyle.Right; close.Width = 90;
            close.Click += delegate { Close(); };
            footer.Controls.Add(statusLabel); footer.Controls.Add(close); footer.Controls.Add(toggleButton);
            Controls.Add(list); Controls.Add(missingBox); Controls.Add(footer); Controls.Add(header);
        }

        private void StartResolve()
        {
            if (worker.IsBusy) return;
            list.Items.Clear(); missingBox.Clear(); toggleButton.Enabled = false;
            statusLabel.Text = "正在建立 Zipmod 索引并读取卡片依赖…";
            worker.RunWorkerAsync();
        }

        private void WorkerDoWork(object sender, DoWorkEventArgs e)
        {
            try
            {
                List<ModArchiveItem> mods = ModArchiveIndex.Build(gameRoot,
                    delegate(int count, string path)
                    { worker.ReportProgress(0, "正在索引 Zipmod：" + count + " / " + path); },
                    delegate { return worker.CancellationPending; });
                CardDependencyReport dependencies = CardDependencyResolver.Resolve(card.FullPath, mods,
                    delegate { return worker.CancellationPending; });
                e.Result = new Result { Mods = mods, Dependencies = dependencies };
            }
            catch (OperationCanceledException) { e.Cancel = true; }
        }

        private void WorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (IsDisposed || Disposing) return;
            if (e.Cancelled) { statusLabel.Text = "依赖解析已取消"; return; }
            if (e.Error != null)
            { statusLabel.Text = "解析失败"; MessageBox.Show(this, e.Error.Message, "依赖解析失败",
                MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            Result result = (Result)e.Result;
            foreach (ModArchiveItem mod in result.Dependencies.Found)
            {
                ListViewItem row = new ListViewItem(mod.DisplayName);
                row.SubItems.Add(mod.StateText); row.SubItems.Add(mod.Guid); row.SubItems.Add(mod.Category);
                row.SubItems.Add(mod.Version); row.SubItems.Add(mod.FileName); row.Tag = mod;
                if (!mod.IsEnabled) row.ForeColor = UiTheme.Warning;
                list.Items.Add(row);
            }
            missingBox.Text = result.Dependencies.MissingGuids.Count == 0 ?
                "未解析出明确的缺失 GUID。注意：旧卡或未写入 UAR 数据的资源无法仅靠卡片文件判断。" :
                "卡片记录了但本地索引未找到：" + Environment.NewLine +
                string.Join(Environment.NewLine, result.Dependencies.MissingGuids.ToArray());
            int enabled = result.Dependencies.Found.FindAll(m => m.IsEnabled).Count;
            statusLabel.Text = "匹配到 " + result.Dependencies.Found.Count + " 个本地 Zipmod；已启用 " + enabled +
                "，未启用 " + (result.Dependencies.Found.Count - enabled);
            toggleButton.Enabled = list.Items.Count > 0;
        }

        private ModArchiveItem SelectedMod()
        { return list.SelectedItems.Count == 0 ? null : (ModArchiveItem)list.SelectedItems[0].Tag; }

        private void ToggleSelected(object sender, EventArgs e)
        {
            ModArchiveItem mod = SelectedMod(); if (mod == null) return;
            string[] running = ModProfileManager.GetRunningGameProcesses();
            if (running.Length > 0 && MessageBox.Show(this,
                "检测到可能正在运行的 KKS / Studio：\n" + string.Join("\n", running) +
                "\n\n仍要修改 Mod 状态吗？修改只会在重启后生效。",
                "运行状态警告", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try
            {
                if (mod.IsWarehouse)
                {
                    DialogResult answer = MessageBox.Show(this, "启用该包会同时启用分类“" + mod.Category +
                        "”中的其他 Mod。继续吗？", "启用所属分类", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);
                    if (answer != DialogResult.Yes) return;
                    ModArchiveIndex.EnableWarehouseCategory(gameRoot, mod.Category);
                }
                else ModArchiveIndex.ToggleIndividual(mod);
                StartResolve();
            }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "Mod 切换失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void LocateSelected(object sender, EventArgs e)
        {
            ModArchiveItem mod = SelectedMod(); if (mod == null || !File.Exists(mod.FullPath)) return;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + mod.FullPath + "\"")
                { UseShellExecute = true }); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (worker != null && worker.IsBusy)
            { worker.CancelAsync(); statusLabel.Text = "正在中断依赖解析…"; }
            base.OnFormClosing(e);
        }
    }
}
