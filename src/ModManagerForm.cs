using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal sealed class ModManagerForm : Form
    {
        private sealed class CategoryRow
        {
            public ModCategoryState State { get; set; }
            public override string ToString()
            {
                return (State.IsEnabled ? "[启用] " : "[停用] ") + State.Name + "    " +
                       State.ArchiveCount + " 个包 / " + FormatBytes(State.Bytes);
            }
        }

        private readonly string gameRoot;
        private CheckedListBox categoryList;
        private ComboBox profileBox;
        private TextBox profileNameBox;
        private Label summaryLabel;
        private Button applyButton;

        public ModManagerForm(string gameRoot)
        {
            this.gameRoot = gameRoot;
            Text = "Mod 配置档管理";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(850, 650);
            MinimumSize = new Size(680, 500);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildLayout();
            Shown += delegate { RefreshCategories(); };
        }

        private void BuildLayout()
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = UiTheme.Surface };
            Label title = new Label { Text = "Mod 配置档管理", ForeColor = UiTheme.Text,
                Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold),
                Location = new Point(20, 12), AutoSize = true };
            Label note = new Label { Text = "勾选＝下次启动时加载；取消＝移入 Mod仓库。切换后须重启 KKS / Studio。",
                ForeColor = UiTheme.Muted, Location = new Point(22, 49), AutoSize = true };
            header.Controls.Add(title); header.Controls.Add(note);

            Panel profiles = new Panel { Dock = DockStyle.Top, Height = 94, BackColor = UiTheme.Surface2,
                Padding = new Padding(16, 12, 16, 10) };
            Label loadLabel = UiTheme.MakeLabel("读取配置档", UiTheme.Muted);
            loadLabel.SetBounds(16, 10, 100, 28);
            profileBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiTheme.Surface, ForeColor = UiTheme.Text };
            profileBox.SetBounds(118, 10, 230, 28);
            Button load = UiTheme.MakeButton("载入勾选", false); load.SetBounds(358, 8, 110, 32);
            load.Click += LoadSelectedProfile;
            Label saveLabel = UiTheme.MakeLabel("另存为", UiTheme.Muted);
            saveLabel.SetBounds(16, 51, 100, 28);
            profileNameBox = UiTheme.MakeTextBox(); profileNameBox.SetBounds(118, 51, 230, 28);
            Button save = UiTheme.MakeButton("保存当前勾选", false); save.SetBounds(358, 49, 140, 32);
            save.Click += SaveCurrentProfile;
            profiles.Controls.Add(loadLabel); profiles.Controls.Add(profileBox); profiles.Controls.Add(load);
            profiles.Controls.Add(saveLabel); profiles.Controls.Add(profileNameBox); profiles.Controls.Add(save);

            Panel actions = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = UiTheme.Background,
                Padding = new Padding(12, 7, 12, 7) };
            Button all = UiTheme.MakeButton("全选", false); all.Dock = DockStyle.Left; all.Width = 90;
            Button none = UiTheme.MakeButton("全不选", false); none.Dock = DockStyle.Left; none.Width = 90;
            Button refresh = UiTheme.MakeButton("刷新", false); refresh.Dock = DockStyle.Right; refresh.Width = 90;
            all.Click += delegate { SetAllChecked(true); };
            none.Click += delegate { SetAllChecked(false); };
            refresh.Click += delegate { RefreshCategories(); };
            actions.Controls.Add(refresh); actions.Controls.Add(none); actions.Controls.Add(all);

            categoryList = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true,
                BackColor = UiTheme.Surface, ForeColor = UiTheme.Text, BorderStyle = BorderStyle.None,
                Font = new Font("Microsoft YaHei UI", 10F), IntegralHeight = false };

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 66, BackColor = UiTheme.Surface,
                Padding = new Padding(14, 12, 14, 12) };
            summaryLabel = UiTheme.MakeLabel("正在读取…", UiTheme.Muted); summaryLabel.Dock = DockStyle.Fill;
            Button close = UiTheme.MakeButton("关闭", false); close.Dock = DockStyle.Right; close.Width = 90;
            close.Click += delegate { Close(); };
            applyButton = UiTheme.MakeButton("应用并切换", true); applyButton.Dock = DockStyle.Right;
            applyButton.Width = 140; applyButton.Click += ApplySelection;
            footer.Controls.Add(summaryLabel); footer.Controls.Add(close); footer.Controls.Add(applyButton);

            Controls.Add(categoryList); Controls.Add(actions); Controls.Add(profiles);
            Controls.Add(footer); Controls.Add(header);
        }

        private void RefreshCategories()
        {
            try
            {
                List<ModCategoryState> categories = ModProfileManager.GetCategories(gameRoot);
                categoryList.BeginUpdate(); categoryList.Items.Clear();
                foreach (ModCategoryState category in categories)
                {
                    CategoryRow row = new CategoryRow { State = category };
                    categoryList.Items.Add(row, category.IsEnabled);
                }
                categoryList.EndUpdate();
                int enabled = categories.Count(c => c.IsEnabled);
                summaryLabel.Text = categories.Count + " 个受管分类；当前启用 " + enabled +
                    "，停用 " + (categories.Count - enabled);
                applyButton.Enabled = categories.Count > 0;
                ReloadProfileNames();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "读取失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                applyButton.Enabled = false;
            }
        }

        private void ReloadProfileNames()
        {
            string selected = Convert.ToString(profileBox.SelectedItem);
            profileBox.Items.Clear();
            foreach (string name in ModProfileManager.GetProfileNames(gameRoot)) profileBox.Items.Add(name);
            if (!string.IsNullOrEmpty(selected) && profileBox.Items.Contains(selected))
                profileBox.SelectedItem = selected;
            else if (profileBox.Items.Count > 0) profileBox.SelectedIndex = 0;
        }

        private HashSet<string> GetCheckedNames()
        {
            HashSet<string> result = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach (object item in categoryList.CheckedItems)
                result.Add(((CategoryRow)item).State.Name);
            return result;
        }

        private void SetAllChecked(bool value)
        {
            for (int i = 0; i < categoryList.Items.Count; i++) categoryList.SetItemChecked(i, value);
        }

        private void LoadSelectedProfile(object sender, EventArgs e)
        {
            if (profileBox.SelectedItem == null) return;
            try
            {
                HashSet<string> enabled = new HashSet<string>(ModProfileManager.LoadProfile(gameRoot,
                    Convert.ToString(profileBox.SelectedItem)), StringComparer.CurrentCultureIgnoreCase);
                for (int i = 0; i < categoryList.Items.Count; i++)
                    categoryList.SetItemChecked(i, enabled.Contains(((CategoryRow)categoryList.Items[i]).State.Name));
                summaryLabel.Text = "已载入配置档“" + profileBox.SelectedItem + "”，尚未应用。";
            }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "载入失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void SaveCurrentProfile(object sender, EventArgs e)
        {
            try
            {
                ModProfileManager.SaveProfile(gameRoot, profileNameBox.Text, GetCheckedNames());
                ReloadProfileNames();
                profileBox.SelectedItem = profileNameBox.Text.Trim();
                summaryLabel.Text = "配置档已保存；保存不会立即切换 Mod。";
            }
            catch (Exception ex)
            { MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ApplySelection(object sender, EventArgs e)
        {
            string[] running = ModProfileManager.GetRunningGameProcesses();
            if (running.Length > 0)
            {
                DialogResult continueAnswer = MessageBox.Show(this,
                    "检测到以下 KKS / Studio 进程：\n" + string.Join("\n", running) +
                    "\n\n这也可能是 Windows 留下的幽灵进程。如果你确认游戏和 Studio 已经关闭，可以继续切换。" +
                    "\n若它们实际仍在运行，切换后的 Mod 要到重启后才会生效。\n\n仍要继续吗？",
                    "运行状态警告", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (continueAnswer != DialogResult.Yes) return;
            }

            HashSet<string> enabled = GetCheckedNames();
            try
            {
                Cursor = Cursors.WaitCursor; applyButton.Enabled = false;
                summaryLabel.Text = "正在检查 Zipmod GUID 冲突…"; Refresh();
                ModConflictReport conflicts = ModProfileManager.AnalyzeConflicts(gameRoot, enabled);
                Cursor = Cursors.Default; applyButton.Enabled = true;
                if (conflicts.ConflictGroups > 0 || conflicts.InvalidSelectedArchives > 0)
                {
                    string examples = conflicts.Examples.Count == 0 ? string.Empty :
                        "\n\n示例：\n" + string.Join("\n", conflicts.Examples.ToArray());
                    DialogResult answer = MessageBox.Show(this,
                        "发现 " + conflicts.ConflictGroups + " 组重复 GUID（多余包 " +
                        conflicts.DuplicateArchives + " 个），另有 " +
                        conflicts.InvalidSelectedArchives + " 个所选压缩包无法读取清单。" + examples +
                        "\n\n仍要应用吗？重复版本通常只会加载其中一个。",
                        "Mod 冲突预警", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (answer != DialogResult.Yes) return;
                }

                ModSwitchResult result = ModProfileManager.Apply(gameRoot, enabled);
                MessageBox.Show(this, "切换完成：启用 " + result.Enabled + " 个分类，停用 " +
                    result.Disabled + " 个分类。\n请重新启动 KKS / Studio。",
                    "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshCategories();
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default; applyButton.Enabled = true;
                MessageBox.Show(this, ex.Message, "切换失败（已尝试回滚）",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes; int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 ? "0" : "0.0") + " " + units[unit];
        }
    }
}
