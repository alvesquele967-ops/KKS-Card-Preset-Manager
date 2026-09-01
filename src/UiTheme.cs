using System.Drawing;
using System.Windows.Forms;

namespace YuyeCardImporter
{
    internal static class UiTheme
    {
        public static readonly Color Background = Color.FromArgb(15, 16, 32);
        public static readonly Color Surface = Color.FromArgb(24, 25, 45);
        public static readonly Color Surface2 = Color.FromArgb(31, 33, 57);
        public static readonly Color Accent = Color.FromArgb(142, 108, 255);
        public static readonly Color Accent2 = Color.FromArgb(92, 210, 196);
        public static readonly Color Text = Color.FromArgb(240, 241, 250);
        public static readonly Color Muted = Color.FromArgb(159, 164, 190);
        public static readonly Color Warning = Color.FromArgb(255, 190, 92);
        public static readonly Color Error = Color.FromArgb(255, 112, 132);
        public static readonly Font NormalFont = new Font("Microsoft YaHei UI", 9F);

        public static Button MakeButton(string text, bool primary)
        {
            Button button = new Button();
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Accent;
            button.BackColor = primary ? Accent : Surface2;
            button.ForeColor = Text;
            button.Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular);
            button.Cursor = Cursors.Hand;
            button.Height = 34;
            return button;
        }

        public static TextBox MakeTextBox()
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Surface2;
            box.ForeColor = Text;
            box.Font = NormalFont;
            return box;
        }

        public static Label MakeLabel(string text, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = color;
            label.Font = NormalFont;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }
    }
}
