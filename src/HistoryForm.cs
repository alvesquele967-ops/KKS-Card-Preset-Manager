using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace KksCardManager
{
    internal sealed class HistoryForm : Form
    {
        private readonly string gameRoot;
        private readonly DataGridView grid;
        private readonly Label summary;
        private readonly Label settingsInfo;
        private readonly CheckBox autoClean;
        private readonly NumericUpDown interval;
        private readonly Button actionButton;
        private readonly Button locateButton;
        private readonly Button deleteButton;
        private readonly Button clearButton;
        private readonly Button saveSettingsButton;
        private List<Map> entries = new List<Map>();
        private bool busy;
        public bool LibraryChanged { get; private set; }
        public bool SceneRestored { get; private set; }

        public HistoryForm(string gameRoot)
        {
            this.gameRoot = gameRoot;
            Text = "历史与回收站";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1040, 690);
            MinimumSize = new Size(860, 580);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;

            summary = UiTheme.MakeLabel("正在读取历史…", UiTheme.Muted);
            summary.Dock = DockStyle.Fill;
            Label title = UiTheme.MakeLabel("历史与回收站", UiTheme.Text);
            title.AutoSize = true;
            title.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            title.Dock = DockStyle.Left;
            Panel header = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(14, 0, 14, 0) };
            header.Controls.Add(summary); header.Controls.Add(title);

            grid = MakeGrid();
            grid.SelectionChanged += delegate { UpdateSelection(); };
            grid.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) PrimaryAction(); };

            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 150, BackColor = UiTheme.Background };
            Panel actionPanel = new Panel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 8, 12, 6) };
            FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Margin = Padding.Empty };
            actionButton = UiTheme.MakeButton("回滚/恢复", true); actionButton.Width = 132; actionButton.Click += delegate { PrimaryAction(); };
            locateButton = UiTheme.MakeButton("定位文件", false); locateButton.Width = 90; locateButton.Click += delegate { LocateSelected(); };
            deleteButton = UiTheme.MakeButton("永久删除", false); deleteButton.Width = 96; deleteButton.Click += delegate { DeleteSelected(); };
            clearButton = UiTheme.MakeButton("清空全部", false); clearButton.Width = 96; clearButton.Click += delegate { ClearAll(); };
            Button closeButton = UiTheme.MakeButton("关闭", false); closeButton.Width = 82; closeButton.Click += delegate { Close(); };
            actions.Controls.AddRange(new Control[] { actionButton, locateButton, deleteButton, clearButton, closeButton });
            actionPanel.Controls.Add(actions);

            Panel settingsPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 8), BackColor = UiTheme.Surface };
            FlowLayoutPanel settingsRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false, Margin = Padding.Empty };
            autoClean = new CheckBox { Text = "自动清空全部历史", AutoSize = true, ForeColor = UiTheme.Text, Margin = new Padding(0, 5, 10, 3) };
            Label every = UiTheme.MakeLabel("每", UiTheme.Text); every.AutoSize = true; every.Margin = new Padding(0, 7, 4, 3);
            interval = new NumericUpDown { Minimum = 1, Maximum = 365, Width = 58, Margin = new Padding(0, 4, 4, 3), Value = 1 };
            Label days = UiTheme.MakeLabel("天", UiTheme.Text); days.AutoSize = true; days.Margin = new Padding(0, 7, 12, 3);
            saveSettingsButton = UiTheme.MakeButton("保存清理设置", false); saveSettingsButton.Width = 118;
            saveSettingsButton.Click += delegate { SaveSettings(); };
            settingsRow.Controls.AddRange(new Control[] { autoClean, every, interval, days, saveSettingsButton });
            settingsInfo = UiTheme.MakeLabel("", UiTheme.Muted);
            settingsInfo.Dock = DockStyle.Fill;
            settingsPanel.Controls.Add(settingsInfo);
            settingsPanel.Controls.Add(settingsRow);
            bottom.Controls.Add(settingsPanel); bottom.Controls.Add(actionPanel);

            Controls.Add(grid);
            Controls.Add(bottom);
            Controls.Add(header);
            Shown += delegate { Reload(); };
            UpdateSelection();
        }

        private static DataGridView MakeGrid()
        {
            DataGridView g = new DataGridView {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, AutoGenerateColumns = false, MultiSelect = false,
                RowHeadersVisible = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = UiTheme.Surface, GridColor = Color.FromArgb(228, 233, 241),
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 36, BorderStyle = BorderStyle.None
            };
            g.RowTemplate.Height = 31;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(234, 240, 248);
            g.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 236, 255);
            g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(12, 72, 145);
            g.DefaultCellStyle.Padding = new Padding(3, 0, 0, 0);
            g.Columns.Add("time", "时间"); g.Columns.Add("kind", "类型"); g.Columns.Add("reason", "操作");
            g.Columns.Add("title", "内容"); g.Columns.Add("preset", "关联预设"); g.Columns.Add("size", "大小");
            g.Columns[0].Width = 146; g.Columns[1].Width = 92; g.Columns[2].Width = 92;
            g.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; g.Columns[3].MinimumWidth = 170;
            g.Columns[4].Width = 150; g.Columns[5].Width = 82;
            foreach (DataGridViewColumn column in g.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
            return g;
        }

        private async Task<Map> Call(object request)
        {
            if (busy) return null;
            busy = true;
            UseWaitCursor = true;
            grid.Enabled = false;
            actionButton.Enabled = false;
            locateButton.Enabled = false;
            deleteButton.Enabled = false;
            clearButton.Enabled = false;
            autoClean.Enabled = false;
            interval.Enabled = false;
            saveSettingsButton.Enabled = false;
            try { return await Engine.Run(request, gameRoot); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "历史操作未完成", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            finally
            {
                busy = false;
                UseWaitCursor = false;
                grid.Enabled = true;
                autoClean.Enabled = true;
                interval.Enabled = true;
                saveSettingsButton.Enabled = true;
                UpdateSelection();
            }
        }

        private async void Reload()
        {
            Map result = await Call(new { op = "history" });
            if (result == null) return;
            entries = result.Rows("entries").ToList();
            Map settings = result.ContainsKey("settings") ? result["settings"] as Map : null;
            grid.Rows.Clear();
            foreach (Map entry in entries)
            {
                int index = grid.Rows.Add(entry.Str("time"), entry.Str("kindLabel"), entry.Str("reasonLabel"),
                    entry.Str("title"), entry.Str("presetName"), FormatSize(entry.ContainsKey("size") ? entry["size"] : 0));
                grid.Rows[index].Tag = entry;
                if (entry.Str("kind") == "deleted-preset") grid.Rows[index].Cells[1].Style.ForeColor = UiTheme.Warning;
                else if (entry.Str("kind") == "scene") grid.Rows[index].Cells[1].Style.ForeColor = UiTheme.Accent2;
                else if (entry.Str("kind") == "preset-version") grid.Rows[index].Cells[1].Style.ForeColor = UiTheme.Accent;
            }
            if (settings != null) ShowSettings(settings);
            grid.ClearSelection();
            int scenes = entries.Count(x => x.Str("kind") == "scene");
            int versions = entries.Count(x => x.Str("kind") == "preset-version");
            int deleted = entries.Count(x => x.Str("kind") == "deleted-preset");
            summary.Text = "共 " + entries.Count + " 条    ·    场景备份 " + scenes + "    ·    编辑前版本 " + versions +
                           "    ·    已删除预设 " + deleted;
            if (entries.Count == 0) summary.Text += "    ·    暂无历史记录";
            UpdateSelection();
        }

        private void ShowSettings(Map settings)
        {
            autoClean.Checked = settings.Str("enabled") == "True";
            int days = 1;
            if (settings.ContainsKey("intervalDays"))
            {
                try { days = Convert.ToInt32(settings["intervalDays"]); } catch { days = 1; }
            }
            interval.Value = Math.Max(interval.Minimum, Math.Min(interval.Maximum, days));
            string last = settings.Str("lastCleanupText");
            string next = settings.Str("nextCleanupText");
            settingsInfo.Text = (autoClean.Checked ? "已启用：每 " + interval.Value + " 天清空全部历史。" : "自动清理未启用。") +
                "    上次清理：" + (last.Length > 0 ? last : "无") +
                "    下次清理：" + (next.Length > 0 ? next : "启用后重新计时") +
                Environment.NewLine + "注意：触发清理会删除全部场景备份、编辑前版本和已删除预设，且无法恢复。";
        }

        private async void SaveSettings()
        {
            Map result = await Call(new { op = "historySet", enabled = autoClean.Checked, intervalDays = (int)interval.Value });
            if (result == null) return;
            Map settings = result["settings"] as Map;
            if (settings != null) ShowSettings(settings);
            summary.Text = "自动清理设置已保存";
        }

        private Map Selected()
        {
            if (grid.SelectedRows.Count == 0) return null;
            return grid.SelectedRows[0].Tag as Map;
        }

        private void UpdateSelection()
        {
            Map entry = Selected();
            bool has = entry != null && !busy;
            locateButton.Enabled = has;
            deleteButton.Enabled = has;
            clearButton.Enabled = entries.Count > 0 && !busy;
            actionButton.Enabled = false;
            actionButton.Text = "回滚/恢复";
            if (!has) return;
            string kind = entry.Str("kind");
            if (kind == "scene") { actionButton.Text = "回滚到此场景"; actionButton.Enabled = true; }
            else if (kind == "preset-version" || kind == "deleted-preset" || kind == "unknown")
            { actionButton.Text = "恢复到预设库"; actionButton.Enabled = true; }
        }

        private void PrimaryAction()
        {
            Map entry = Selected();
            if (entry == null) return;
            if (entry.Str("kind") == "scene") Rollback(entry);
            else if (entry.Str("kind") == "preset-version" || entry.Str("kind") == "deleted-preset" || entry.Str("kind") == "unknown")
                RestorePreset(entry);
        }

        private async void Rollback(Map entry)
        {
            if (!Confirm("将场景回滚到这条历史备份？\n\n当前场景会先创建新的安全备份，然后载入历史场景。")) return;
            Map result = await Call(new { op = "rollback", id = entry.Str("id") });
            if (result == null) return;
            SceneRestored = true;
            MessageBox.Show(this, result.Str("message"), "回滚完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }

        private async void RestorePreset(Map entry)
        {
            if (!Confirm("将这条历史记录恢复到预设库？\n\n如果原预设仍然存在，会恢复为新的副本。")) return;
            Map result = await Call(new { op = "historyRestore", id = entry.Str("id") });
            if (result == null) return;
            LibraryChanged = true;
            MessageBox.Show(this, result.Str("message"), "恢复完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }

        private async void DeleteSelected()
        {
            Map entry = Selected();
            if (entry == null) return;
            if (!Confirm("永久删除这条历史记录？\n\n删除后无法再回滚或恢复。")) return;
            Map result = await Call(new { op = "historyDelete", id = entry.Str("id") });
            if (result != null) Reload();
        }

        private async void ClearAll()
        {
            if (entries.Count == 0) return;
            if (!Confirm("清空全部历史？\n\n将删除所有场景备份、编辑前版本和已删除预设，且无法恢复。")) return;
            Map result = await Call(new { op = "historyClear" });
            if (result != null) Reload();
        }

        private void LocateSelected()
        {
            Map entry = Selected();
            if (entry == null) return;
            string path = entry.Str("path");
            if (!File.Exists(path)) { MessageBox.Show(this, "文件已不存在。", "历史文件", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); }
            catch { }
        }

        private bool Confirm(string text)
        {
            return MessageBox.Show(this, text, "历史与回收站", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        private static string FormatSize(object value)
        {
            long bytes;
            try { bytes = Convert.ToInt64(value); } catch { return ""; }
            if (bytes >= 1024 * 1024) return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return bytes + " B";
        }
    }
}
