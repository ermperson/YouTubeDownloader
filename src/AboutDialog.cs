using System;
using System.Drawing;
using System.Windows.Forms;

namespace YouTubeDownloader
{
    internal sealed class AboutDialog : Form
    {
        private static readonly Color Dark = Color.FromArgb(20, 21, 26);
        private static readonly Color Accent = Color.FromArgb(229, 57, 53);
        private static readonly Color Ink = Color.FromArgb(23, 25, 30);
        private static readonly Color Border = Color.FromArgb(214, 218, 225);

        private readonly Font _titleFont = new Font("Segoe UI Semibold", 15f);
        private readonly Font _versionFont = new Font("Segoe UI", 8.5f);
        private readonly Font _promptFont = new Font("Segoe UI Semibold", 11f);
        private readonly Font _choiceFont = new Font("Segoe UI", 9.5f);

        public string SelectedUrl { get; private set; }

        public AboutDialog()
        {
            SelectedUrl = "";
            Text = Loc.T("О программе", "About");
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480, 316);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = _choiceFont;
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 72;
            header.BackColor = Dark;
            Controls.Add(header);

            Panel mark = new Panel();
            mark.Left = 20;
            mark.Top = 18;
            mark.Width = 4;
            mark.Height = 36;
            mark.BackColor = Accent;
            header.Controls.Add(mark);

            Label title = new Label();
            title.Text = "YouTube Downloader";
            title.Font = _titleFont;
            title.ForeColor = Color.White;
            title.AutoSize = true;
            title.Left = 34;
            title.Top = 11;
            header.Controls.Add(title);

            Label version = new Label();
            version.Text = Loc.T("Версия ", "Version ") + AppInfo.Version;
            version.Font = _versionFont;
            version.ForeColor = Color.FromArgb(164, 170, 181);
            version.AutoSize = true;
            version.Left = 36;
            version.Top = 43;
            header.Controls.Add(version);

            Label prompt = new Label();
            prompt.Text = Loc.T("Куда перейти?", "Where would you like to open?");
            prompt.Font = _promptFont;
            prompt.ForeColor = Ink;
            prompt.AutoSize = true;
            prompt.Left = 24;
            prompt.Top = 92;
            Controls.Add(prompt);

            Button telegram = MakeChoiceButton(
                Loc.T("Telegram — канал автора\n", "Telegram — author's channel\n") + AppInfo.AboutUrl, 124);
            telegram.Click += delegate
            {
                SelectedUrl = AppInfo.AboutUrl;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(telegram);

            Button github = MakeChoiceButton(
                Loc.T("GitHub — репозиторий проекта\n", "GitHub — project repository\n") + AppInfo.RepositoryUrl, 194);
            github.Click += delegate
            {
                SelectedUrl = AppInfo.RepositoryUrl;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(github);

            Button cancel = new Button();
            cancel.Text = Loc.T("Отмена", "Cancel");
            cancel.Font = _choiceFont;
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderColor = Border;
            cancel.FlatAppearance.MouseOverBackColor = Color.FromArgb(247, 248, 250);
            cancel.FlatAppearance.MouseDownBackColor = Color.FromArgb(238, 240, 243);
            cancel.BackColor = Color.White;
            cancel.ForeColor = Ink;
            cancel.Cursor = Cursors.Hand;
            cancel.UseVisualStyleBackColor = false;
            cancel.Size = new Size(110, 32);
            cancel.Location = new Point(ClientSize.Width - 24 - cancel.Width, 268);
            cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancel);

            AcceptButton = telegram;
            CancelButton = cancel;
        }

        private Button MakeChoiceButton(string text, int top)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = _choiceFont;
            button.Left = 24;
            button.Top = top;
            button.Width = ClientSize.Width - 48;
            button.Height = 60;
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(14, 0, 10, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(238, 241, 246);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(226, 231, 239);
            button.BackColor = Color.FromArgb(247, 248, 250);
            button.ForeColor = Ink;
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            return button;
        }

        public static string ShowChoice(IWin32Window owner)
        {
            using (AboutDialog dialog = new AboutDialog())
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedUrl : "";
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _versionFont.Dispose();
                _promptFont.Dispose();
                _choiceFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
