using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal sealed class CardSearchForm : Form
    {
        private readonly string gameRoot;
        private readonly BackgroundWorker indexWorker;
        private List<CardSearchItem> allCards = new List<CardSearchItem>();
        private TextBox searchBox;
        private ComboBox typeBox;
        private ComboBox scopeBox;
        private ListView resultList;
        private PictureBox previewBox;
        private Label previewName;
        private Label previewPath;
        private Label statusLabel;
        private Button refreshButton;
        private Button locateButton;

        public CardSearchForm(string gameRoot)
        {
            this.gameRoot = gameRoot;
            Text = "搜索角色卡与场景卡";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1050, 720);
            MinimumSize = new Size(780, 520);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildLayout();

            indexWorker = new BackgroundWorker { WorkerReportsProgress = true,
                WorkerSupportsCancellation = true };
            indexWorker.DoWork += IndexWorkerDoWork;
            indexWorker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            { if (!IsDisposed && !Disposing) statusLabel.Text = Convert.ToString(e.UserState); };
            indexWorker.RunWorkerCompleted += IndexWorkerCompleted;
            Shown += delegate { StartIndex(false); };
        }

        private void BuildLayout()
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = UiTheme.Surface,
                Padding = new Padding(18, 12, 18, 12) };
            Label title = new Label { Text = "搜索角色卡与场景卡", ForeColor = UiTheme.Text,
                Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold),
                Location = new Point(18, 10), AutoSize = true };
            Label hint = new Label { Text = "按文件名、分类、路径、KK/KKS 或日期搜索；多个关键词用空格分开。",
                ForeColor = UiTheme.Muted, Location = new Point(20, 43), AutoSize = true };
            searchBox = UiTheme.MakeTextBox(); searchBox.SetBounds(20, 68, 430, 28);
            searchBox.TextChanged += delegate { ApplyFilter(); };
            typeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiTheme.Surface2, ForeColor = UiTheme.Text };
            typeBox.Items.AddRange(new object[] { "角色卡", "场景卡", "全部类型" });
            typeBox.SelectedIndex = 0; typeBox.SetBounds(460, 68, 110, 28);
            typeBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            scopeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiTheme.Surface2, ForeColor = UiTheme.Text };
            scopeBox.Items.AddRange(new object[] { "完全查找（全部字段）", "仅名称", "仅文件夹/分类", "仅完整路径", "仅格式/日期" });
            scopeBox.SelectedIndex = 0; scopeBox.SetBounds(580, 68, 150, 28);
            scopeBox.SelectedIndexChanged += delegate { ApplyFilter(); };
            refreshButton = UiTheme.MakeButton("重新索引", false); refreshButton.SetBounds(740, 65, 110, 34);
            refreshButton.Click += delegate { StartIndex(true); };
            header.Controls.Add(title); header.Controls.Add(hint); header.Controls.Add(searchBox);
            header.Controls.Add(typeBox); header.Controls.Add(scopeBox); header.Controls.Add(refreshButton);

            SplitContainer split = new SplitContainer { Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical, SplitterDistance = 700, SplitterWidth = 8,
                BackColor = UiTheme.Background };
            resultList = new ListView { Dock = DockStyle.Fill, View = View.Details,
                FullRowSelect = true, HideSelection = false, BorderStyle = BorderStyle.None,
                BackColor = UiTheme.Surface, ForeColor = UiTheme.Text };
            resultList.Columns.Add("卡片名称", 260);
            resultList.Columns.Add("类型", 70);
            resultList.Columns.Add("分类", 170);
            resultList.Columns.Add("格式", 80);
            resultList.Columns.Add("修改时间", 140);
            resultList.Columns.Add("相对路径", 340);
            resultList.SelectedIndexChanged += ShowSelectedPreview;
            resultList.DoubleClick += LocateSelected;
            ContextMenuStrip cardMenu = new ContextMenuStrip();
            cardMenu.Items.Add("查看所需 Zipmod", null, ShowDependencies);
            cardMenu.Items.Add("在资源管理器中定位", null, LocateSelected);
            resultList.ContextMenuStrip = cardMenu;
            split.Panel1.Controls.Add(resultList);

            Panel preview = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            previewBox = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = UiTheme.Surface2, Margin = new Padding(12) };
            Panel previewText = new Panel { Dock = DockStyle.Bottom, Height = 126,
                BackColor = UiTheme.Surface2, Padding = new Padding(12, 8, 12, 8) };
            previewName = UiTheme.MakeLabel("选择一个卡片文件查看预览", UiTheme.Text);
            previewName.Dock = DockStyle.Top; previewName.Height = 30;
            previewName.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            previewPath = UiTheme.MakeLabel(string.Empty, UiTheme.Muted);
            previewPath.Dock = DockStyle.Fill; previewPath.AutoEllipsis = true;
            locateButton = UiTheme.MakeButton("在资源管理器中定位", false);
            locateButton.Dock = DockStyle.Bottom; locateButton.Enabled = false;
            locateButton.Click += LocateSelected;
            previewText.Controls.Add(previewPath); previewText.Controls.Add(previewName);
            previewText.Controls.Add(locateButton);
            preview.Controls.Add(previewBox); preview.Controls.Add(previewText);
            split.Panel2.Controls.Add(preview);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 48,
                BackColor = UiTheme.Background, Padding = new Padding(12, 7, 12, 7) };
            statusLabel = UiTheme.MakeLabel("等待索引", UiTheme.Muted); statusLabel.Dock = DockStyle.Fill;
            Button close = UiTheme.MakeButton("关闭", false); close.Dock = DockStyle.Right;
            close.Width = 90; close.Click += delegate { Close(); };
            footer.Controls.Add(statusLabel); footer.Controls.Add(close);

            Controls.Add(split); Controls.Add(footer); Controls.Add(header);
        }

        private void StartIndex(bool forceRefresh)
        {
            if (indexWorker.IsBusy) return;
            refreshButton.Enabled = false;
            searchBox.Enabled = false;
            resultList.Items.Clear();
            ClearPreview();
            statusLabel.Text = "正在递归读取角色卡并验证 PNG 签名…";
            indexWorker.RunWorkerAsync(forceRefresh);
        }

        private void IndexWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            bool forceRefresh = e.Argument is bool && (bool)e.Argument;
            try
            {
                e.Result = CardSearchIndex.BuildAllCached(gameRoot, forceRefresh,
                    delegate(int count, string path)
                    { indexWorker.ReportProgress(0, "已检查 " + count + " 个 PNG：" + path); },
                    delegate { return indexWorker.CancellationPending; });
            }
            catch (OperationCanceledException) { e.Cancel = true; }
        }

        private void IndexWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (IsDisposed || Disposing) return;
            refreshButton.Enabled = true;
            searchBox.Enabled = true;
            if (e.Cancelled) { statusLabel.Text = "索引已取消"; return; }
            if (e.Error != null)
            {
                statusLabel.Text = "索引失败：" + e.Error.Message;
                MessageBox.Show(this, e.Error.Message, "角色卡索引失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            allCards = (List<CardSearchItem>)e.Result;
            ApplyFilter();
            searchBox.Focus();
        }

        private void ApplyFilter()
        {
            if (indexWorker.IsBusy) return;
            List<CardSearchItem> matches = CardSearchIndex.Filter(allCards, searchBox.Text,
                Convert.ToString(scopeBox.SelectedItem), Convert.ToString(typeBox.SelectedItem));
            resultList.BeginUpdate(); resultList.Items.Clear();
            int shown = 0;
            foreach (CardSearchItem card in matches)
            {
                if (shown >= 5000) break;
                ListViewItem row = new ListViewItem(card.FileName);
                row.SubItems.Add(card.AssetType);
                row.SubItems.Add(card.Category);
                row.SubItems.Add(card.CardFormat);
                row.SubItems.Add(card.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                row.SubItems.Add(card.RelativePath);
                row.Tag = card;
                resultList.Items.Add(row);
                shown++;
            }
            resultList.EndUpdate();
            statusLabel.Text = "共索引 " + allCards.Count + " 个卡片文件；匹配 " + matches.Count +
                "，当前显示 " + shown + (matches.Count > shown ? "（请继续输入关键词缩小范围）" : string.Empty);
            if (matches.Count == 0) ClearPreview();
        }

        private void ShowSelectedPreview(object sender, EventArgs e)
        {
            if (resultList.SelectedItems.Count == 0)
            { locateButton.Enabled = false; return; }
            CardSearchItem card = (CardSearchItem)resultList.SelectedItems[0].Tag;
            previewName.Text = card.FileName;
            previewPath.Text = card.Category + "\n" + card.RelativePath;
            locateButton.Enabled = true;
            Image old = previewBox.Image;
            previewBox.Image = null;
            if (old != null) old.Dispose();
            try
            {
                using (FileStream stream = new FileStream(card.FullPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (Image image = Image.FromStream(stream, true, false))
                    previewBox.Image = new Bitmap(image);
            }
            catch { previewPath.Text += "\n预览读取失败，但角色卡文件仍可定位。"; }
        }

        private void LocateSelected(object sender, EventArgs e)
        {
            if (resultList.SelectedItems.Count == 0) return;
            CardSearchItem card = (CardSearchItem)resultList.SelectedItems[0].Tag;
            if (!File.Exists(card.FullPath))
            {
                MessageBox.Show(this, "文件已被移动或删除，请重新索引。", "找不到角色卡",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + card.FullPath + "\"")
                    { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "无法打开资源管理器",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowDependencies(object sender, EventArgs e)
        {
            if (resultList.SelectedItems.Count == 0) return;
            CardSearchItem card = (CardSearchItem)resultList.SelectedItems[0].Tag;
            using (DependencyForm form = new DependencyForm(gameRoot, card))
                form.ShowDialog(this);
        }

        private void ClearPreview()
        {
            Image old = previewBox.Image;
            previewBox.Image = null;
            if (old != null) old.Dispose();
            previewName.Text = "选择一个卡片文件查看预览";
            previewPath.Text = string.Empty;
            locateButton.Enabled = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && previewBox != null && previewBox.Image != null)
                previewBox.Image.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (indexWorker != null && indexWorker.IsBusy)
            {
                indexWorker.CancelAsync();
                statusLabel.Text = "正在中断索引…";
            }
            base.OnFormClosing(e);
        }
    }
}
