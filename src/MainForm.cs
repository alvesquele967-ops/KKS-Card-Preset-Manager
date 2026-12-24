using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace KksCardManager
{
    internal sealed partial class MainForm : Form
    {
        private TextBox sourceBox;
        private TextBox gameBox;
        private TextBox categoryBox;
        private CheckBox archiveCheck;
        private CheckBox disableImportedModsCheck;
        private CheckBox preserveCardFoldersCheck;
        private CheckBox preserveModFoldersCheck;
        private CheckBox preserveSceneFoldersCheck;
        private ListView groupList;
        private TextBox logBox;
        private Label cardsValue;
        private Label modsValue;
        private Label scenesValue;
        private Label texturesValue;
        private Label archivesValue;
        private Label sizeValue;
        private Label gameStateLabel;
        private Label destinationLabel;
        private Label statusLabel;
        private ProgressBar progressBar;
        private Button scanButton;
        private Button previewButton;
        private Button importButton;
        private Button cancelButton;
        private Button manageModsButton;
        private Button searchCardsButton;
        private Button searchModsButton;
        private BackgroundWorker scanWorker;
        private BackgroundWorker importWorker;
        private ScanResult currentScan;
        private GameRootInfo currentGameInfo;
        private AppSettings settings;
        private Timer historyTimer;

        public MainForm()
        {
            Text = "KKS Card & Preset Manager";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1290, 825);
            MinimumSize = new Size(940, 600);
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.Text;
            Font = UiTheme.NormalFont;
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;

            SuspendLayout();
            InitializeLayout();
            InitializeWorkers();
            LoadSettings(AppSettings.Load());
            Shown += delegate { RunStartupMaintenance(); };
            historyTimer = new Timer { Interval = 30 * 60 * 1000 };
            historyTimer.Tick += delegate
            {
                if (Application.OpenForms.Count == 1 && !presets.IsBusy) RunStartupMaintenance();
            };
            historyTimer.Start();
            ResumeLayout(true);
        }

        private void LoadSettings(AppSettings loaded)
        {
            settings = loaded;
            sourceBox.Text = settings.SourceRoot;
            gameBox.Text = settings.GameRoot;
            categoryBox.Text = settings.Category;
            archiveCheck.Checked = settings.IncludeArchives;
            disableImportedModsCheck.Checked = settings.ImportModsDisabled;
            preserveCardFoldersCheck.Checked = settings.PreserveCardFolders;
            preserveModFoldersCheck.Checked = settings.PreserveModFolders;
            preserveSceneFoldersCheck.Checked = settings.PreserveSceneFolders;
            AnalyzeGameRoot();
            RefreshActionState();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (historyTimer != null) historyTimer.Stop();
            if (importWorker != null && importWorker.IsBusy)
            {
                DialogResult answer = MessageBox.Show(this,
                    "导入仍在进行。要取消导入吗？\n取消完成后再关闭窗口。",
                    "正在导入", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer == DialogResult.Yes) importWorker.CancelAsync();
                e.Cancel = true;
                return;
            }

            if (!presets.CanLeave()) { e.Cancel = true; return; }
            SaveCurrentSettings();
            base.OnFormClosing(e);
        }

        private void SaveCurrentSettings()
        {
            if (settings == null) settings = new AppSettings();
            settings.SourceRoot = sourceBox.Text.Trim();
            settings.GameRoot = gameBox.Text.Trim();
            settings.Category = categoryBox.Text.Trim();
            settings.IncludeArchives = archiveCheck.Checked;
            settings.ImportModsDisabled = disableImportedModsCheck.Checked;
            settings.PreserveCardFolders = preserveCardFoldersCheck.Checked;
            settings.PreserveModFolders = preserveModFoldersCheck.Checked;
            settings.PreserveSceneFolders = preserveSceneFoldersCheck.Checked;
            settings.Save();
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 ? "0" : "0.0") + " " + units[unit];
        }
    }
}
