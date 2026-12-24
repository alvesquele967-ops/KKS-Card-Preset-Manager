using System.Drawing;
using System.Windows.Forms;

namespace KksCardManager
{
    internal sealed partial class MainForm
    {
        private PresetPanel presets;
        private void InitializeLayout()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.FromArgb(21,39,64) };
            var title = UiTheme.MakeLabel("KKS Card && Preset Manager", Color.White);
            title.Dock=DockStyle.Left; title.Width=318; title.Padding=new Padding(20,0,0,0); title.AutoEllipsis=true;
            title.Font=new Font("Segoe UI",15F,FontStyle.Bold);
            var cards=Nav("卡片与 Mod", 0);
            var skins=Nav("预设库", 1);
            var settingsLink=Nav("迁入旧设置", 2);
            var folder=Nav("数据目录", 3);
            var historyLink=Nav("历史与回收站", 4);
            var diagLink=Nav("环境自检", 5);
            historyLink.Width=102; diagLink.Width=88;
            folder.Width=82; settingsLink.Width=96;
            historyLink.Dock=diagLink.Dock=settingsLink.Dock=folder.Dock=DockStyle.Right;
            historyLink.Click+=delegate { OpenHistory(); };
            diagLink.Click+=delegate { OpenDiagnostics(); };
            header.Controls.AddRange(new Control[]{skins,cards,title,historyLink,diagLink,settingsLink,folder});
            var host=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
            presets=new PresetPanel(()=>gameBox.Text.Trim()) {Dock=DockStyle.Fill,Visible=false};
            Controls.Add(host); Controls.Add(header);
            host.Controls.Add(presets);
            cards.Click+=delegate { presets.Visible=false; cards.BackColor=UiTheme.Accent; skins.BackColor=header.BackColor; };
            skins.Click+=delegate { presets.Visible=true; presets.BringToFront(); skins.BackColor=UiTheme.Accent; cards.BackColor=header.BackColor; presets.OpenLibrary(); };
            folder.Click+=delegate { Workspace.Open(); };
            settingsLink.Click+=delegate {
                using(var dlg=new OpenFileDialog {Filter="旧版设置|settings.ini"}) {
                    if(dlg.ShowDialog()==DialogResult.OK) LoadSettings(AppSettings.Load(dlg.FileName));
                }
            };
            cards.BackColor=UiTheme.Accent;
            Shown+=delegate { if(!string.IsNullOrWhiteSpace(gameBox.Text)) skins.PerformClick(); };
            TableLayoutPanel page = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 14),
                ColumnCount = 1, RowCount = 4, BackColor = UiTheme.Background };
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 276));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));

            page.Controls.Add(BuildInputPanel(), 0, 0);
            page.Controls.Add(BuildSummaryPanel(), 0, 1);
            page.Controls.Add(BuildCenterPanel(), 0, 2);
            page.Controls.Add(BuildFooter(), 0, 3);
            page.MinimumSize=new Size(980,680);
            host.Controls.Add(page);
            System.Action adjust=delegate {
                var min=presets.Visible ? presets.MinimumSize : page.MinimumSize;
                if(host.AutoScrollMinSize!=min) host.AutoScrollMinSize=min;
            };
            presets.VisibleChanged+=delegate {adjust();};
            Shown+=delegate {
                var screen=Screen.FromControl(this).WorkingArea;
                if(Width>screen.Width || Height>screen.Height)WindowState=FormWindowState.Maximized;
                adjust();
            };
            SizeChanged+=delegate {adjust();};
        }

        private Button Nav(string text,int pos)
        {
            var b=UiTheme.MakeButton(text,false);
            b.Name="Nav"+pos;
            b.ForeColor=Color.White;
            b.BackColor=Color.FromArgb(21,39,64);
            b.FlatAppearance.BorderSize=0;
            b.Width=pos==0?126:100;
            b.Dock=DockStyle.Left;
            return b;
        }

        private Control BuildInputPanel()
        {
            TableLayoutPanel box = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface,
                Padding = new Padding(14, 8, 14, 8), ColumnCount = 3, RowCount = 8, Margin = new Padding(0, 0, 0, 10) };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            box.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            sourceBox = AddPathRow(box, 0, "卡片与 Mod 来源文件夹", "选择…", BrowseSource);
            gameBox = AddPathRow(box, 1, "恋活2游戏根目录", "选择…", BrowseGame);
            categoryBox = AddPathRow(box, 2, "新分类文件夹名称", "扫描来源", StartScan);

            gameStateLabel = UiTheme.MakeLabel("尚未验证游戏目录", UiTheme.Muted);
            gameStateLabel.Dock = DockStyle.Fill;
            gameStateLabel.Margin = new Padding(0);
            archiveCheck = new CheckBox { Text = "同时归档 7z/rar/zip", ForeColor = UiTheme.Muted,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, CheckAlign = ContentAlignment.MiddleLeft };
            disableImportedModsCheck = new CheckBox { Text = "新 Mod 默认停用（推荐）", ForeColor = UiTheme.Accent2,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, CheckAlign = ContentAlignment.MiddleLeft,
                Checked = true };
            box.Controls.Add(gameStateLabel, 1, 3); box.SetRowSpan(gameStateLabel, 2);
            box.Controls.Add(archiveCheck, 2, 3); box.Controls.Add(disableImportedModsCheck, 2, 4);
            preserveCardFoldersCheck = new CheckBox { Text = "角色卡保留原文件夹", ForeColor = UiTheme.Muted,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, CheckAlign = ContentAlignment.MiddleLeft };
            preserveModFoldersCheck = new CheckBox { Text = "Mod 保留原文件夹", ForeColor = UiTheme.Muted,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, CheckAlign = ContentAlignment.MiddleLeft,
                Checked = true };
            box.Controls.Add(preserveCardFoldersCheck, 2, 5);
            box.Controls.Add(preserveModFoldersCheck, 2, 6);
            preserveSceneFoldersCheck = new CheckBox { Text = "场景卡保留原文件夹", ForeColor = UiTheme.Muted,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, CheckAlign = ContentAlignment.MiddleLeft };
            box.Controls.Add(preserveSceneFoldersCheck, 2, 7);
            scanButton = (Button)box.GetControlFromPosition(2, 2);
            return box;
        }

        private TextBox AddPathRow(TableLayoutPanel table, int row, string labelText, string buttonText,
            System.EventHandler click)
        {
            Label label = UiTheme.MakeLabel(labelText, UiTheme.Text); label.Dock = DockStyle.Fill;
            TextBox text = UiTheme.MakeTextBox(); text.Dock = DockStyle.Fill; text.Margin = new Padding(0, 8, 10, 7);
            Button button = UiTheme.MakeButton(buttonText, false); button.Dock = DockStyle.Fill;
            button.Margin = new Padding(0, 4, 0, 4); button.Click += click;
            table.Controls.Add(label, 0, row); table.Controls.Add(text, 1, row); table.Controls.Add(button, 2, row);
            return text;
        }

        private Control BuildSummaryPanel()
        {
            TableLayoutPanel row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1,
                Margin = new Padding(0, 0, 0, 10) };
            for (int i = 0; i < 6; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.666F));
            row.Controls.Add(SummaryCard("角色卡", out cardsValue), 0, 0);
            row.Controls.Add(SummaryCard("场景卡", out scenesValue), 1, 0);
            row.Controls.Add(SummaryCard("MOD / 自动打包", out modsValue), 2, 0);
            row.Controls.Add(SummaryCard("独立贴图", out texturesValue), 3, 0);
            row.Controls.Add(SummaryCard("压缩备份", out archivesValue), 4, 0);
            row.Controls.Add(SummaryCard("可导入大小", out sizeValue), 5, 0);
            return row;
        }

        private Panel SummaryCard(string caption, out Label value)
        {
            Panel panel = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Margin = new Padding(0, 0, 1, 0) };
            value = new Label { Text = "0", ForeColor = UiTheme.Accent2,
                Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold), Location = new Point(12, 8), AutoSize = true };
            Label label = new Label { Text = caption, ForeColor = UiTheme.Muted, Location = new Point(14, 42), AutoSize = true };
            panel.Controls.Add(value); panel.Controls.Add(label); return panel;
        }

        private Control BuildCenterPanel()
        {
            SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
                BackColor = UiTheme.Background, SplitterWidth = 8, Size=new Size(950,300), SplitterDistance = 170 };

            Panel top = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            Panel listHeader = new Panel { Dock = DockStyle.Top, Height = 42 };
            Label listTitle = UiTheme.MakeLabel("识别结果（角色卡、场景卡和 Mod 可分别保留层级；取消勾选可排除整个分组）", UiTheme.Text);
            listTitle.Dock = DockStyle.Fill; listTitle.Padding = new Padding(12, 0, 0, 0);
            previewButton = UiTheme.MakeButton("查看导入明细", false); previewButton.Dock = DockStyle.Right;
            previewButton.Width = 130; previewButton.Margin = new Padding(0, 4, 8, 4); previewButton.Click += ShowPreview;
            listHeader.Controls.Add(listTitle); listHeader.Controls.Add(previewButton);

            groupList = new ListView { Dock = DockStyle.Fill, CheckBoxes = true, FullRowSelect = true,
                View = View.Details, BorderStyle = BorderStyle.None, BackColor = UiTheme.Surface,
                ForeColor = UiTheme.Text, HideSelection = false };
            groupList.Columns.Add("原始分组", 260); groupList.Columns.Add("角色卡", 85);
            groupList.Columns.Add("场景卡", 85); groupList.Columns.Add("Zipmod", 85); groupList.Columns.Add("贴图", 85);
            groupList.Columns.Add("压缩包", 85); groupList.Columns.Add("状态", 180);
            groupList.ItemChecked += delegate { BeginInvoke((MethodInvoker)RefreshActionState); };
            top.Controls.Add(groupList); top.Controls.Add(listHeader);

            Panel bottom = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface };
            destinationLabel = UiTheme.MakeLabel("选择游戏目录后显示目标位置", UiTheme.Accent2);
            destinationLabel.Dock = DockStyle.Top; destinationLabel.Height = 34;
            destinationLabel.Padding = new Padding(12, 0, 0, 0);
            logBox = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = UiTheme.Surface2,
                ForeColor = UiTheme.Muted, Font = new Font("Consolas", 9F), WordWrap = false };
            bottom.Controls.Add(logBox); bottom.Controls.Add(destinationLabel);
            split.Panel1.Controls.Add(top); split.Panel2.Controls.Add(bottom);
            return split;
        }

        private Control BuildFooter()
        {
            Panel footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background,
                Padding = new Padding(0, 10, 0, 0) };
            importButton = UiTheme.MakeButton("开始安全导入", true); importButton.Dock = DockStyle.Right;
            importButton.Width = 150; importButton.Click += StartImport;
            cancelButton = UiTheme.MakeButton("取消", false); cancelButton.Dock = DockStyle.Right;
            cancelButton.Width = 90; cancelButton.Visible = false; cancelButton.Click += CancelImport;
            manageModsButton = UiTheme.MakeButton("管理 Mod 配置档", false); manageModsButton.Dock = DockStyle.Left;
            manageModsButton.Width = 160; manageModsButton.Click += OpenModManager;
            searchCardsButton = UiTheme.MakeButton("搜索卡片", false); searchCardsButton.Dock = DockStyle.Left;
            searchCardsButton.Width = 130; searchCardsButton.Click += OpenCardSearch;
            searchModsButton = UiTheme.MakeButton("搜索/开关 Mod", false); searchModsButton.Dock = DockStyle.Left;
            searchModsButton.Width = 145; searchModsButton.Click += OpenModSearch;
            progressBar = new ProgressBar { Dock = DockStyle.Bottom, Height = 8, Style = ProgressBarStyle.Continuous };
            statusLabel = UiTheme.MakeLabel("等待扫描", UiTheme.Muted); statusLabel.Dock = DockStyle.Fill;
            footer.Controls.Add(statusLabel); footer.Controls.Add(manageModsButton); footer.Controls.Add(searchCardsButton);
            footer.Controls.Add(searchModsButton);
            footer.Controls.Add(cancelButton);
            footer.Controls.Add(importButton); footer.Controls.Add(progressBar);
            return footer;
        }
    }
}
