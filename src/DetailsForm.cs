using System.Drawing;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal sealed class DetailsForm : Form
    {
        public DetailsForm(ImportPlan plan)
        {
            Text = "导入明细 - " + plan.EffectiveCategory;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(980, 620);
            MinimumSize = new Size(760, 440);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;

            Label header = UiTheme.MakeLabel(
                "将导入 " + plan.Mappings.Count + " 个文件，目标分类：" + plan.EffectiveCategory,
                UiTheme.Text);
            header.Dock = DockStyle.Top;
            header.Height = 46;
            header.Padding = new Padding(14, 0, 0, 0);
            header.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);

            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.BackgroundColor = UiTheme.Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.GridColor = Color.FromArgb(48, 50, 78);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.Surface2;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Text;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            grid.DefaultCellStyle.BackColor = UiTheme.Surface;
            grid.DefaultCellStyle.ForeColor = UiTheme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(70, 60, 118);
            grid.DefaultCellStyle.SelectionForeColor = UiTheme.Text;

            grid.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "类型", Width = 100, SortMode = DataGridViewColumnSortMode.Automatic });
            grid.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "来源相对路径", Width = 340, SortMode = DataGridViewColumnSortMode.Automatic });
            grid.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "游戏内目标", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                  SortMode = DataGridViewColumnSortMode.Automatic });

            foreach (ImportMapping mapping in plan.Mappings)
                grid.Rows.Add(KindName(mapping.Item.Kind), mapping.Item.RelativePath,
                    mapping.DestinationRelativePath);

            Button close = UiTheme.MakeButton("关闭", false);
            close.Width = 100;
            close.Dock = DockStyle.Right;
            close.Click += delegate { Close(); };
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 54;
            footer.Padding = new Padding(0, 10, 14, 10);
            footer.Controls.Add(close);

            Controls.Add(grid);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private static string KindName(ImportFileKind kind)
        {
            switch (kind)
            {
                case ImportFileKind.CharacterCard: return "角色卡";
                case ImportFileKind.SceneCard: return "场景卡";
                case ImportFileKind.Zipmod: return "Zipmod";
                case ImportFileKind.UnpackedZipmod: return "已解包 Mod → Zipmod";
                case ImportFileKind.EyeTexture: return "眼睛贴图";
                case ImportFileKind.FaceTexture: return "脸部贴图";
                case ImportFileKind.BodyTexture: return "身体贴图";
                case ImportFileKind.Archive: return "压缩包";
                default: return "其他贴图";
            }
        }
    }
}
