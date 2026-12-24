using System.Drawing;
using System.Windows.Forms;

namespace KksCardManager
{
    internal static class UiTheme
    {
        public static readonly Color Background = Color.FromArgb(242, 245, 248);
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color Surface2 = Color.FromArgb(246, 248, 251);
        public static readonly Color Accent = Color.FromArgb(20, 97, 189);
        public static readonly Color Accent2 = Color.FromArgb(17, 108, 104);
        public static readonly Color Text = Color.FromArgb(24, 40, 61);
        public static readonly Color Muted = Color.FromArgb(82, 101, 122);
        public static readonly Color Warning = Color.FromArgb(150, 80, 12);
        public static readonly Color Error = Color.FromArgb(177, 47, 57);
        public static readonly Font NormalFont = new Font("Microsoft YaHei UI", 9F);

        public static Button MakeButton(string text, bool primary)
        {
            Button button = new Button();
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(204,214,227);
            button.BackColor = primary ? Accent : Surface2;
            button.ForeColor = primary ? Color.White : Text;
            button.Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular);
            button.Cursor = Cursors.Hand;
            if(primary)button.EnabledChanged+=delegate {button.BackColor=button.Enabled?Accent:Color.FromArgb(220,228,238);};
            button.Height = 34;
            button.UseVisualStyleBackColor = false;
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
