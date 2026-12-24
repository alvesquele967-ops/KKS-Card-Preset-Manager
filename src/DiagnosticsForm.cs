using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace KksCardManager
{
    internal sealed class DiagnosticsForm : Form
    {
        private readonly string gameRoot;
        private readonly DataGridView grid;
        private readonly Label summary;
        private readonly Button exportButton;
        private readonly Button copyButton;
        private Map result;
        private bool busy;

        public DiagnosticsForm(string gameRoot)
        {
            this.gameRoot = gameRoot;
            Text = "环境自检";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1080, 680);
            MinimumSize = new Size(880, 540);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;

            Label header = UiTheme.MakeLabel("环境自检", UiTheme.Text);
            header.Dock = DockStyle.Top; header.Height = 42; header.Padding = new Padding(14, 0, 0, 0);
            header.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            summary = UiTheme.MakeLabel("正在检查…", UiTheme.Muted);
            summary.Dock = DockStyle.Top; summary.Height = 34; summary.Padding = new Padding(14, 0, 0, 0);

            grid = MakeGrid();
            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(12, 8, 12, 8) };
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
            Button recheck = UiTheme.MakeButton("重新检查", true); recheck.Width = 98; recheck.Click += delegate { RunChecks(); };
            exportButton = UiTheme.MakeButton("导出诊断包", false); exportButton.Width = 108; exportButton.Enabled = false; exportButton.Click += delegate { ExportPack(); };
            copyButton = UiTheme.MakeButton("复制摘要", false); copyButton.Width = 90; copyButton.Enabled = false; copyButton.Click += delegate { CopySummary(); };
            Button openData = UiTheme.MakeButton("打开数据目录", false); openData.Width = 110; openData.Click += delegate { Workspace.Open(); };
            Button close = UiTheme.MakeButton("关闭", false); close.Width = 80; close.Click += delegate { Close(); };
            buttons.Controls.AddRange(new Control[] { recheck, exportButton, copyButton, openData, close });
            footer.Controls.Add(buttons);

            Controls.Add(grid);
            Controls.Add(footer);
            Controls.Add(summary);
            Controls.Add(header);
            Shown += delegate { RunChecks(); };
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
            g.RowTemplate.Height = 32;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(234, 240, 248);
            g.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Muted;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 236, 255);
            g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(12, 72, 145);
            g.DefaultCellStyle.Padding = new Padding(3, 0, 0, 0);
            g.Columns.Add("level", "状态"); g.Columns.Add("label", "检查项");
            g.Columns.Add("detail", "说明"); g.Columns.Add("advice", "建议");
            g.Columns[0].Width = 72; g.Columns[1].Width = 146;
            g.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; g.Columns[2].MinimumWidth = 220;
            g.Columns[3].Width = 280;
            foreach (DataGridViewColumn column in g.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
            return g;
        }

        private async void RunChecks()
        {
            if (busy) return;
            busy = true;
            UseWaitCursor = true;
            grid.Rows.Clear();
            summary.Text = "正在检查游戏目录、插件、桥接和资源…";
            exportButton.Enabled = copyButton.Enabled = false;
            try
            {
                result = await Engine.Run(new { op = "diagnose", version = Application.ProductVersion, game = gameRoot }, gameRoot);
                grid.Rows.Clear();
                foreach (Map check in result.Rows("checks"))
                {
                    int index = grid.Rows.Add(LevelText(check.Str("level")), check.Str("label"),
                        check.Str("detail"), check.Str("advice"));
                    grid.Rows[index].Tag = check;
                    Color color = check.Str("level") == "error" ? UiTheme.Error :
                        check.Str("level") == "warn" ? UiTheme.Warning :
                        check.Str("level") == "ok" ? UiTheme.Accent2 : UiTheme.Muted;
                    grid.Rows[index].Cells[0].Style.ForeColor = color;
                    if (check.Str("advice").Length == 0)
                        grid.Rows[index].Cells[3].Style.ForeColor = UiTheme.Muted;
                }
                summary.Text = "错误 " + result.Str("errors") + " 项    ·    警告 " + result.Str("warnings") +
                    " 项    ·    " + (result.Str("ok") == "True" ? "未发现阻断性问题" : "请先处理错误项") +
                    "    ·    诊断包可能包含本机路径和日志，分享前请检查";
                exportButton.Enabled = copyButton.Enabled = true;
            }
            catch (Exception ex)
            {
                summary.Text = "检查失败：" + ex.Message;
                MessageBox.Show(this, ex.Message, "环境自检失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                busy = false;
                UseWaitCursor = false;
            }
        }

        private async void ExportPack()
        {
            if (busy) return;
            if (MessageBox.Show(this,
                "诊断包会包含程序日志、插件清单、配置文件，可能包含本机路径和用户名。\n\n继续生成吗？",
                "导出诊断包", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            busy = true;
            UseWaitCursor = true;
            exportButton.Enabled = copyButton.Enabled = false;
            try
            {
                Map pack = await Engine.Run(new { op = "diagnosticPack", version = Application.ProductVersion, game = gameRoot }, gameRoot);
                MessageBox.Show(this, pack.Str("message"), "诊断包", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                busy = false;
                UseWaitCursor = false;
                exportButton.Enabled = copyButton.Enabled = true;
            }
        }

        private void CopySummary()
        {
            if (result == null) return;
            try
            {
                Clipboard.SetText(result.Str("message"));
                summary.Text = "已复制检查摘要";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "复制失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string LevelText(string level)
        {
            switch (level)
            {
                case "ok": return "通过";
                case "warn": return "警告";
                case "error": return "错误";
                default: return "信息";
            }
        }
    }
}
