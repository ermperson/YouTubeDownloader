using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YouTubeDownloader
{
    internal sealed class MainForm : Form
    {
        private enum StatusKind { Muted, Busy, Success, Error }

        private static readonly Color PageBack = Color.FromArgb(244, 245, 247);
        private static readonly Color Ink = Color.FromArgb(23, 25, 30);
        private static readonly Color Muted = Color.FromArgb(107, 114, 128);
        private static readonly Color Accent = Color.FromArgb(229, 57, 53);
        private static readonly Color AccentHover = Color.FromArgb(211, 47, 47);
        private static readonly Color Border = Color.FromArgb(228, 230, 235);
        private static readonly Color FocusBorder = Color.FromArgb(55, 65, 81);
        private static readonly Color Dark = Color.FromArgb(20, 21, 26);
        private static readonly Color Success = Color.FromArgb(21, 128, 61);

        private readonly string _baseDirectory;
        private readonly string _ytDlpPath;
        private readonly string _ffmpegPath;
        private readonly string _denoPath;
        private readonly string _ffmpegDirectory;
        private readonly string _settingsPath;
        private readonly string _historyPath;
        private YtDlpService _service;
        private readonly ToolTip _toolTip = new ToolTip();
        private readonly CultureInfo _ru = CultureInfo.GetCultureInfo("ru-RU");

        private readonly Font _font = new Font("Segoe UI", 9.5f);
        private readonly Font _fontSmall = new Font("Segoe UI", 8.5f);
        private readonly Font _fontMedium = new Font("Segoe UI Semibold", 10f);
        private readonly Font _fontTitle = new Font("Segoe UI Semibold", 13.5f);
        private readonly Font _fontHeader = new Font("Segoe UI Semibold", 18f);
        private readonly Font _fontButton = new Font("Segoe UI Semibold", 10f);
        private readonly Font _fontBigButton = new Font("Segoe UI Semibold", 11f);
        private readonly Font _fontLog = new Font("Consolas", 8.25f);
        private readonly Font _fontInput = new Font("Segoe UI", 10.5f);

        private Panel _scrollPanel;
        private Panel _content;
        private CardPanel _urlCard;
        private TextBox _urlBox;
        private Button _checkButton;
        private Button _pasteButton;
        private ThumbnailPanel _thumb;
        private Label _titleLabel;
        private Label _metaLabel;
        private Label _hintLabel;
        private ComboBox _qualityCombo;
        private ComboBox _containerCombo;
        private ComboBox _audioCombo;
        private Label _audioLabel;
        private CardPanel _folderCard;
        private TextBox _folderBox;
        private Button _browseButton;
        private Button _downloadButton;
        private Button _cancelButton;
        private Button _openFolderButton;
        private Label _statusLabel;
        private Label _speedLabel;
        private ModernProgressBar _progress;
        private LinkLabel _resultLink;
        private LinkLabel _showInFolderLink;
        private TextBox _logBox;
        private Label _versionLabel;
        private LinkLabel _updateLink;
        private LinkLabel _loginLink;
        private ContextMenuStrip _cookieMenu;
        private string _cookieMode = "none";

        private Panel _header;
        private Panel _accentMark;
        private Label _headerTitle;
        private Label _headerSubtitle;
        private Label _languageLabel;
        private LinkLabel _languageLink;
        private LinkLabel _aboutLink;
        private Label _appVersionLabel;
        private ContextMenuStrip _languageMenu;
        private string _pendingLanguage = "";
        private Label _urlLabel;
        private CardPanel _infoCard;
        private CardPanel _optionsCard;
        private Label _qualityLabel;
        private Label _modeLabel;
        private ComboBox _modeCombo;
        private Label _containerLabel;
        private Label _folderLabel;
        private Panel _rule;

        private CardPanel _logTabs;
        private Label _tabLog;
        private Label _tabHistory;
        private Panel _tabIndicator;
        private Panel _logContent;
        private Panel _historyPanel;
        private ListView _historyList;
        private Label _historyCountLabel;
        private Button _clearHistoryButton;
        private Button _historyOpenFileButton;
        private Button _historyOpenFolderButton;
        private ContextMenuStrip _historyMenu;
        private ToolStripMenuItem _historyMenuOpenFile;
        private ToolStripMenuItem _historyMenuOpenFolder;
        private ToolStripMenuItem _historyMenuOpenUrl;
        private ToolStripMenuItem _historyMenuCopyUrl;
        private ToolStripMenuItem _historyMenuCopyPath;
        private DownloadHistory _history;
        private bool _historyTabActive;

        private VideoInfo _info;
        private string _currentUrl = "";
        private CancellationTokenSource _cts;
        private bool _busy;
        private bool _depsOk;
        private bool _closing;
        private string _lastOutputFile = "";
        private string _defaultFolder;
        private int _downloadStage;
        private double _lastPercent = -1;
        private int _lastProgressTick;
        private bool _downloadHasAudio;
        private double _videoWeight = 0.87;
        private string _language = "ru";
        private string _mode = DownloadModes.VideoAudio;
        private int _selectedQualityHeight;
        private int _containerVideoIndex;
        private int _containerAudioIndex;
        private bool _updatingOptions;
        private bool _rebuildingInterface;
        private readonly List<AudioOption> _audioOptions = new List<AudioOption>();
        private string _settingsLanguage = "ru";

        // Резиновая раскладка: минимальные размеры страницы в «логических» единицах (96 dpi).
        private const int LayoutMinWidth = 690;
        private const int LayoutMinHeight = 638;
        private float _dpiScale = 1f;
        private bool _layingOut;
        private int _savedWidth;
        private int _savedHeight;
        private bool _savedMaximized;
        private Size _lastNormalSize;

        public MainForm()
        {
            Loc.Language = _language;
            _baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            _ytDlpPath = Path.Combine(_baseDirectory, "bin", "yt-dlp.exe");
            _ffmpegPath = Path.Combine(_baseDirectory, "bin", "ffmpeg.exe");
            _denoPath = Path.Combine(_baseDirectory, "bin", "deno.exe");
            _ffmpegDirectory = Path.Combine(_baseDirectory, "bin");
            _settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "YouTubeDownloader", "settings.ini");
            _historyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "YouTubeDownloader", "history.json");
            _history = new DownloadHistory(_historyPath);

            BuildInterface();
            LoadSettings();
            CheckDependencies();
            if (_settingsLanguage != _language) SwitchLanguage(_settingsLanguage);
            CreateService();
            Shown += MainForm_Shown;
            FormClosing += MainForm_FormClosing;
        }

        private void BuildInterface()
        {
            SuspendLayout();
            Text = "YouTube Downloader";
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(940, 728);
            MinimumSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = PageBack;
            Font = _font;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            _scrollPanel = new Panel();
            _scrollPanel.Left = 0;
            _scrollPanel.Top = 64;
            _scrollPanel.Width = 940;
            _scrollPanel.Height = 664;
            _scrollPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _scrollPanel.AutoScroll = true;
            _scrollPanel.BackColor = PageBack;
            _scrollPanel.Resize += delegate { LayoutContent(); };
            _scrollPanel.ClientSizeChanged += delegate { LayoutContent(); };
            Controls.Add(_scrollPanel);

            _header = new Panel();
            _header.Dock = DockStyle.Top;
            _header.Height = 64;
            _header.BackColor = Dark;
            Controls.Add(_header);
            _header.BringToFront();

            _accentMark = new Panel();
            _accentMark.Left = 24;
            _accentMark.Top = 17;
            _accentMark.Width = 4;
            _accentMark.Height = 30;
            _accentMark.BackColor = Accent;
            _header.Controls.Add(_accentMark);

            _headerTitle = new Label();
            _headerTitle.Text = "YouTube Downloader";
            _headerTitle.Font = _fontHeader;
            _headerTitle.ForeColor = Color.White;
            _headerTitle.AutoSize = true;
            _headerTitle.Left = 38;
            _headerTitle.Top = 9;
            _header.Controls.Add(_headerTitle);

            _headerSubtitle = new Label();
            _headerSubtitle.Text = Loc.T("Скачивание видео в выбранном качестве", "Download video in the quality you choose");
            _headerSubtitle.Font = _fontSmall;
            _headerSubtitle.ForeColor = Color.FromArgb(164, 170, 181);
            _headerSubtitle.AutoSize = true;
            _headerSubtitle.Left = 40;
            _headerSubtitle.Top = 39;
            _header.Controls.Add(_headerSubtitle);

            _languageLabel = new Label();
            _languageLabel.Text = "Language";
            _languageLabel.Font = _fontSmall;
            _languageLabel.ForeColor = Color.FromArgb(126, 133, 145);
            _languageLabel.BackColor = Color.Transparent;
            _languageLabel.AutoSize = true;
            _header.Controls.Add(_languageLabel);

            _languageLink = new LinkLabel();
            _languageLink.Text = Loc.T("Русский ▾", "English ▾");
            _languageLink.Font = _fontSmall;
            _languageLink.LinkColor = Color.FromArgb(162, 168, 180);
            _languageLink.ActiveLinkColor = Color.FromArgb(232, 235, 240);
            _languageLink.VisitedLinkColor = Color.FromArgb(162, 168, 180);
            _languageLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _languageLink.BackColor = Color.Transparent;
            _languageLink.AutoSize = true;
            _languageLink.LinkClicked += delegate { ShowLanguageMenu(); };
            _header.Controls.Add(_languageLink);
            _toolTip.SetToolTip(_languageLink, Loc.T("Выбрать язык интерфейса", "Choose interface language"));

            _aboutLink = new LinkLabel();
            _aboutLink.Text = "About";
            _aboutLink.Font = _fontSmall;
            _aboutLink.LinkColor = Color.FromArgb(148, 155, 168);
            _aboutLink.ActiveLinkColor = Color.FromArgb(232, 235, 240);
            _aboutLink.VisitedLinkColor = Color.FromArgb(148, 155, 168);
            _aboutLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _aboutLink.BackColor = Color.Transparent;
            _aboutLink.AutoSize = true;
            _aboutLink.LinkClicked += delegate { ShowAboutChoice(); };
            _header.Controls.Add(_aboutLink);
            _toolTip.SetToolTip(_aboutLink, Loc.T("О программе: Telegram и GitHub", "About: Telegram and GitHub"));

            _appVersionLabel = new Label();
            _appVersionLabel.Text = "Version: " + AppInfo.Version;
            _appVersionLabel.Font = _fontSmall;
            _appVersionLabel.ForeColor = Color.FromArgb(111, 119, 133);
            _appVersionLabel.BackColor = Color.Transparent;
            _appVersionLabel.AutoSize = true;
            _header.Controls.Add(_appVersionLabel);

            _header.Resize += delegate { LayoutHeader(); };
            LayoutHeader();

            _content = new Panel();
            _content.Width = 940;
            _content.Height = 664;
            _content.BackColor = PageBack;
            _scrollPanel.Controls.Add(_content);

            _urlLabel = MakeLabel(Loc.T("Ссылка на видео", "Video link"), 24, 13, 300, _fontMedium, Ink);
            _content.Controls.Add(_urlLabel);

            _urlCard = new CardPanel();
            _urlCard.Left = 24;
            _urlCard.Top = 35;
            _urlCard.Width = 580;
            _urlCard.Height = 38;
            _urlCard.CornerRadius = 8;
            _urlCard.BorderColor = Color.FromArgb(215, 218, 224);
            _content.Controls.Add(_urlCard);

            _urlBox = new TextBox();
            _urlBox.BorderStyle = BorderStyle.None;
            _urlBox.Left = 12;
            _urlBox.Top = 9;
            _urlBox.Width = 554;
            _urlBox.Font = _fontInput;
            _urlBox.BackColor = Color.White;
            _urlBox.TextChanged += UrlBox_TextChanged;
            _urlBox.Enter += delegate { _urlCard.BorderColor = FocusBorder; _urlCard.Invalidate(); };
            _urlBox.Leave += delegate { _urlCard.BorderColor = Color.FromArgb(215, 218, 224); _urlCard.Invalidate(); };
            _urlCard.Controls.Add(_urlBox);
            SetCueBanner(_urlBox, "https://www.youtube.com/watch?v=…");

            _pasteButton = MakeButton(Loc.T("Вставить", "Paste"), 614, 35, 112, 38, false);
            _pasteButton.Font = _fontButton;
            _pasteButton.Click += PasteButton_Click;
            _content.Controls.Add(_pasteButton);
            _toolTip.SetToolTip(_pasteButton, Loc.T("Вставить ссылку из буфера обмена (Ctrl+V)", "Paste a link from the clipboard (Ctrl+V)"));

            _checkButton = MakeButton(Loc.T("Проверить", "Check"), 736, 35, 180, 38, true);
            _checkButton.Font = _fontButton;
            _checkButton.Click += CheckButton_Click;
            _content.Controls.Add(_checkButton);
            _toolTip.SetToolTip(_checkButton, Loc.T("Получить название видео и доступные разрешения", "Get the video title and available qualities"));

            _infoCard = new CardPanel();
            _infoCard.Left = 24;
            _infoCard.Top = 92;
            _infoCard.Width = 892;
            _infoCard.Height = 94;
            _content.Controls.Add(_infoCard);

            _thumb = new ThumbnailPanel();
            _thumb.Left = 12;
            _thumb.Top = 10;
            _thumb.Width = 128;
            _thumb.Height = 74;
            _infoCard.Controls.Add(_thumb);

            _titleLabel = new Label();
            _titleLabel.Text = Loc.T("Видео не выбрано", "No video selected");
            _titleLabel.Left = 156;
            _titleLabel.Top = 8;
            _titleLabel.Width = 700;
            _titleLabel.Height = 28;
            _titleLabel.Font = _fontTitle;
            _titleLabel.ForeColor = Ink;
            _titleLabel.AutoEllipsis = true;
            _infoCard.Controls.Add(_titleLabel);

            _metaLabel = new Label();
            _metaLabel.Text = Loc.T("Здесь появятся название, канал и длительность.", "The title, channel and duration will appear here.");
            _metaLabel.Left = 156;
            _metaLabel.Top = 37;
            _metaLabel.Width = 700;
            _metaLabel.Height = 20;
            _metaLabel.Font = _font;
            _metaLabel.ForeColor = Muted;
            _metaLabel.AutoEllipsis = true;
            _infoCard.Controls.Add(_metaLabel);

            _hintLabel = new Label();
            _hintLabel.Text = Loc.T("Вставьте ссылку и нажмите «Проверить».", "Paste a link and click “Check”.");
            _hintLabel.Left = 156;
            _hintLabel.Top = 60;
            _hintLabel.Width = 700;
            _hintLabel.Height = 22;
            _hintLabel.Font = _fontSmall;
            _hintLabel.ForeColor = Color.FromArgb(126, 133, 145);
            _hintLabel.AutoEllipsis = true;
            _infoCard.Controls.Add(_hintLabel);

            _optionsCard = new CardPanel();
            _optionsCard.Left = 24;
            _optionsCard.Top = 200;
            _optionsCard.Width = 892;
            _optionsCard.Height = 142;
            _content.Controls.Add(_optionsCard);

            _modeLabel = MakeLabel(Loc.T("Режим", "Mode"), 16, 12, 140, _fontSmall, Muted);
            _optionsCard.Controls.Add(_modeLabel);

            _modeCombo = MakeCombo(16, 33, 140);
            _modeCombo.DropDownWidth = 210;
            _modeCombo.Items.Add(Loc.T("Видео+Аудио", "Video+audio"));
            _modeCombo.Items.Add(Loc.T("Видео", "Video"));
            _modeCombo.Items.Add(Loc.T("Аудио", "Audio"));
            _modeCombo.SelectedIndex = 0;
            _modeCombo.SelectedIndexChanged += ModeCombo_SelectedIndexChanged;
            _optionsCard.Controls.Add(_modeCombo);
            _toolTip.SetToolTip(_modeCombo, Loc.T("Что скачивать: видео со звуком, только видео или только аудио.",
                "What to download: video with sound, video only, or audio only."));

            _qualityLabel = MakeLabel(Loc.T("Качество видео", "Video quality"), 168, 12, 280, _fontSmall, Muted);
            _optionsCard.Controls.Add(_qualityLabel);

            _qualityCombo = MakeCombo(168, 33, 280);
            _qualityCombo.DropDownWidth = 470;
            _qualityCombo.Enabled = false;
            _qualityCombo.Items.Add(Loc.T("Сначала проверьте ссылку", "Check a link first"));
            _qualityCombo.SelectedIndex = 0;
            _qualityCombo.SelectedIndexChanged += QualityCombo_SelectedIndexChanged;
            _optionsCard.Controls.Add(_qualityCombo);

            _containerLabel = MakeLabel(Loc.T("Формат файла", "File format"), 466, 12, 170, _fontSmall, Muted);
            _optionsCard.Controls.Add(_containerLabel);

            _containerCombo = MakeCombo(466, 33, 170);
            _containerCombo.Items.Add(Loc.T("Авто (рекомендуется)", "Auto (recommended)"));
            _containerCombo.Items.Add("MP4");
            _containerCombo.Items.Add("MKV");
            _containerCombo.SelectedIndex = 0;
            _containerCombo.SelectedIndexChanged += ContainerCombo_SelectedIndexChanged;
            _optionsCard.Controls.Add(_containerCombo);
            _toolTip.SetToolTip(_containerCombo,
                Loc.T("Авто: MP4 для H.264, MKV для VP9/AV1. MP4 — максимальная совместимость.",
                    "Auto: MP4 for H.264, MKV for VP9/AV1. MP4 offers the widest compatibility."));

            _audioLabel = MakeLabel(Loc.T("Язык озвучки", "Audio language"), 648, 12, 220, _fontSmall, Muted);
            _audioLabel.Visible = false;
            _optionsCard.Controls.Add(_audioLabel);

            _audioCombo = MakeCombo(648, 33, 220);
            _audioCombo.DropDownWidth = 300;
            _audioCombo.Enabled = false;
            _audioCombo.Visible = false;
            _audioCombo.SelectedIndexChanged += AudioCombo_SelectedIndexChanged;
            _optionsCard.Controls.Add(_audioCombo);
            _toolTip.SetToolTip(_audioCombo,
                Loc.T("Появляется, когда у видео несколько языковых аудиодорожек. «(оригинал)» — исходная озвучка.",
                    "Appears when the video has several audio tracks. “(original)” is the source track."));

            _folderLabel = MakeLabel(Loc.T("Папка для сохранения", "Save to folder"), 16, 71, 300, _fontSmall, Muted);
            _optionsCard.Controls.Add(_folderLabel);

            _folderCard = new CardPanel();
            _folderCard.Left = 16;
            _folderCard.Top = 91;
            _folderCard.Width = 530;
            _folderCard.Height = 32;
            _folderCard.CornerRadius = 8;
            _folderCard.BorderColor = Color.FromArgb(215, 218, 224);
            _optionsCard.Controls.Add(_folderCard);

            _folderBox = new TextBox();
            _folderBox.BorderStyle = BorderStyle.None;
            _folderBox.Left = 12;
            _folderBox.Top = 7;
            _folderBox.Width = 504;
            _folderBox.Font = _font;
            _folderBox.BackColor = Color.White;
            _folderCard.Controls.Add(_folderBox);
            _folderBox.Enter += delegate { _folderCard.BorderColor = FocusBorder; _folderCard.Invalidate(); };
            _folderBox.Leave += delegate { _folderCard.BorderColor = Color.FromArgb(215, 218, 224); _folderCard.Invalidate(); };

            _browseButton = MakeButton(Loc.T("Обзор…", "Browse…"), 724, 90, 152, 34, false);
            _browseButton.Click += BrowseButton_Click;
            _optionsCard.Controls.Add(_browseButton);

            _openFolderButton = MakeButton(Loc.T("Открыть папку", "Open folder"), 558, 90, 150, 34, false);
            _openFolderButton.Click += OpenFolderButton_Click;
            _optionsCard.Controls.Add(_openFolderButton);
            _toolTip.SetToolTip(_openFolderButton, Loc.T("Открыть папку сохранения в Проводнике", "Open the save folder in Explorer"));

            _downloadButton = MakeButton(Loc.T("Скачать видео", "Download video"), 24, 358, 260, 46, true);
            _downloadButton.Font = _fontBigButton;
            _downloadButton.Enabled = false;
            _downloadButton.Click += DownloadButton_Click;
            _content.Controls.Add(_downloadButton);
            UpdateModeDependentUi();

            _cancelButton = MakeButton(Loc.T("Отмена", "Cancel"), 300, 358, 140, 46, false);
            _cancelButton.Enabled = false;
            _cancelButton.Click += CancelButton_Click;
            _content.Controls.Add(_cancelButton);

            _statusLabel = new Label();
            _statusLabel.Text = Loc.T("Вставьте ссылку на видео и нажмите «Проверить».", "Paste a video link and click “Check”.");
            _statusLabel.Left = 24;
            _statusLabel.Top = 416;
            _statusLabel.Width = 650;
            _statusLabel.Height = 20;
            _statusLabel.Font = _font;
            _statusLabel.ForeColor = Muted;
            _statusLabel.AutoEllipsis = true;
            _content.Controls.Add(_statusLabel);

            _speedLabel = new Label();
            _speedLabel.Text = "";
            _speedLabel.Left = 680;
            _speedLabel.Top = 416;
            _speedLabel.Width = 236;
            _speedLabel.Height = 20;
            _speedLabel.Font = _fontSmall;
            _speedLabel.ForeColor = Muted;
            _speedLabel.TextAlign = ContentAlignment.TopRight;
            _content.Controls.Add(_speedLabel);

            _progress = new ModernProgressBar();
            _progress.Left = 24;
            _progress.Top = 442;
            _progress.Width = 892;
            _progress.Height = 10;
            _content.Controls.Add(_progress);

            _resultLink = new LinkLabel();
            _resultLink.Left = 24;
            _resultLink.Top = 458;
            _resultLink.Width = 190;
            _resultLink.Height = 20;
            _resultLink.Font = _fontSmall;
            _resultLink.LinkColor = Color.FromArgb(185, 28, 28);
            _resultLink.ActiveLinkColor = AccentHover;
            _resultLink.VisitedLinkColor = Color.FromArgb(185, 28, 28);
            _resultLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _resultLink.Text = Loc.T("Открыть видеофайл", "Open video file");
            _resultLink.Visible = false;
            _resultLink.LinkClicked += delegate
            {
                if (!string.IsNullOrEmpty(_lastOutputFile)) OpenPath(_lastOutputFile);
            };
            _content.Controls.Add(_resultLink);

            _showInFolderLink = new LinkLabel();
            _showInFolderLink.Left = 224;
            _showInFolderLink.Top = 458;
            _showInFolderLink.Width = 200;
            _showInFolderLink.Height = 20;
            _showInFolderLink.Font = _fontSmall;
            _showInFolderLink.LinkColor = Muted;
            _showInFolderLink.ActiveLinkColor = Ink;
            _showInFolderLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _showInFolderLink.Text = Loc.T("Показать в папке", "Show in folder");
            _showInFolderLink.Visible = false;
            _showInFolderLink.LinkClicked += delegate { ShowInFolder(_lastOutputFile); };
            _content.Controls.Add(_showInFolderLink);

            _logTabs = new CardPanel();
            _logTabs.Left = 24;
            _logTabs.Top = 492;
            _logTabs.Width = 892;
            _logTabs.Height = 136;
            _logTabs.CornerRadius = 10;
            _logTabs.BorderColor = Border;
            _logTabs.BackColor = Color.White;
            _content.Controls.Add(_logTabs);

            _tabLog = MakeTab(Loc.T("Журнал", "Log"), 14);
            _tabLog.Click += delegate { ShowLogTab(false); };
            _logTabs.Controls.Add(_tabLog);

            _tabHistory = MakeTab(Loc.T("История", "History"), 118);
            _tabHistory.Click += delegate { ShowLogTab(true); };
            _logTabs.Controls.Add(_tabHistory);

            _tabIndicator = new Panel();
            _tabIndicator.Left = _tabLog.Left;
            _tabIndicator.Top = 24;
            _tabIndicator.Width = _tabLog.Width;
            _tabIndicator.Height = 2;
            _tabIndicator.BackColor = Accent;
            _logTabs.Controls.Add(_tabIndicator);

            _logContent = new Panel();
            _logContent.Left = 0;
            _logContent.Top = 26;
            _logContent.Width = 892;
            _logContent.Height = 110;
            _logContent.BackColor = Color.White;
            _logTabs.Controls.Add(_logContent);

            _logBox = new TextBox();
            _logBox.Left = 12;
            _logBox.Top = 4;
            _logBox.Width = 868;
            _logBox.Height = 100;
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.WordWrap = true;
            _logBox.BorderStyle = BorderStyle.None;
            _logBox.BackColor = Color.FromArgb(247, 248, 250);
            _logBox.ForeColor = Color.FromArgb(55, 63, 74);
            _logBox.Font = _fontLog;
            _logBox.HideSelection = false;
            _logContent.Controls.Add(_logBox);

            _historyPanel = new Panel();
            _historyPanel.Left = 0;
            _historyPanel.Top = 0;
            _historyPanel.Width = 892;
            _historyPanel.Height = 110;
            _historyPanel.BackColor = Color.White;
            _historyPanel.Visible = false;
            _logContent.Controls.Add(_historyPanel);

            _historyList = new ListView();
            _historyList.Left = 8;
            _historyList.Top = 0;
            _historyList.Width = 876;
            _historyList.Height = 84;
            _historyList.View = View.Details;
            _historyList.FullRowSelect = true;
            _historyList.GridLines = false;
            _historyList.MultiSelect = false;
            _historyList.HideSelection = false;
            _historyList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _historyList.BorderStyle = BorderStyle.None;
            _historyList.BackColor = Color.White;
            _historyList.ForeColor = Ink;
            _historyList.Font = _fontSmall;
            float dpiScale = 1f;
            try
            {
                using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                    dpiScale = screen.DpiX / 96f;
            }
            catch { }
            if (dpiScale < 1f) dpiScale = 1f;
            _historyList.Columns.Add(Loc.T("Название", "Title"), (int)(200 * dpiScale));
            _historyList.Columns.Add(Loc.T("Дата", "Date"), (int)(98 * dpiScale));
            _historyList.Columns.Add(Loc.T("Качество", "Quality"), (int)(90 * dpiScale));
            _historyList.Columns.Add(Loc.T("Формат", "Format"), (int)(58 * dpiScale));
            _historyList.Columns.Add(Loc.T("Аудио", "Audio"), (int)(103 * dpiScale));
            _historyList.Columns.Add(Loc.T("Ссылка", "Link"), (int)(125 * dpiScale));
            _historyList.Columns.Add(Loc.T("Путь к файлу", "File path"), (int)(188 * dpiScale));
            _historyList.DoubleClick += HistoryList_DoubleClick;
            _historyList.SelectedIndexChanged += delegate { UpdateHistoryActions(); };
            _historyList.MouseDown += HistoryList_MouseDown;
            _historyPanel.Controls.Add(_historyList);

            _historyMenu = BuildHistoryMenu();
            _historyList.ContextMenuStrip = _historyMenu;

            _historyCountLabel = new Label();
            _historyCountLabel.Left = 12;
            _historyCountLabel.Top = 86;
            _historyCountLabel.Width = 336;
            _historyCountLabel.Height = 20;
            _historyCountLabel.Font = _fontSmall;
            _historyCountLabel.ForeColor = Muted;
            _historyCountLabel.BackColor = Color.White;
            _historyCountLabel.Text = "";
            _historyPanel.Controls.Add(_historyCountLabel);

            _historyOpenFileButton = MakeButton(Loc.T("Открыть файл", "Open file"), 356, 85, 142, 22, false);
            _historyOpenFileButton.Font = _fontSmall;
            _historyOpenFileButton.Enabled = false;
            _historyOpenFileButton.Click += delegate { OpenSelectedHistoryFile(); };
            _toolTip.SetToolTip(_historyOpenFileButton, Loc.T("Открыть файл выбранной записи", "Open the file for the selected entry"));
            _historyPanel.Controls.Add(_historyOpenFileButton);

            _historyOpenFolderButton = MakeButton(Loc.T("Показать в папке", "Show in folder"), 506, 85, 160, 22, false);
            _historyOpenFolderButton.Font = _fontSmall;
            _historyOpenFolderButton.Enabled = false;
            _historyOpenFolderButton.Click += delegate { ShowSelectedHistoryFolder(); };
            _toolTip.SetToolTip(_historyOpenFolderButton, Loc.T("Открыть папку с файлом выбранной записи", "Open the folder containing the selected file"));
            _historyPanel.Controls.Add(_historyOpenFolderButton);

            _clearHistoryButton = MakeButton(Loc.T("Очистить историю", "Clear history"), 676, 85, 204, 22, false);
            _clearHistoryButton.Font = _fontSmall;
            _clearHistoryButton.Click += ClearHistoryButton_Click;
            _historyPanel.Controls.Add(_clearHistoryButton);

            _rule = new Panel();
            _rule.Left = 24;
            _rule.Top = 638;
            _rule.Width = 892;
            _rule.Height = 1;
            _rule.BackColor = Border;
            _content.Controls.Add(_rule);

            _versionLabel = new Label();
            _versionLabel.Text = Loc.T("yt-dlp: проверяю…", "yt-dlp: checking…");
            _versionLabel.Left = 24;
            _versionLabel.Top = 641;
            _versionLabel.Width = 650;
            _versionLabel.Height = 17;
            _versionLabel.Font = new Font("Segoe UI", 8.2f);
            _versionLabel.ForeColor = Muted;
            _versionLabel.AutoEllipsis = true;
            _content.Controls.Add(_versionLabel);

            _updateLink = new LinkLabel();
            _updateLink.Text = Loc.T("Обновить yt-dlp", "Update yt-dlp");
            _updateLink.Left = 716;
            _updateLink.Top = 641;
            _updateLink.Width = 200;
            _updateLink.Height = 17;
            _updateLink.Font = new Font("Segoe UI", 8.2f);
            _updateLink.LinkColor = Color.FromArgb(75, 85, 99);
            _updateLink.ActiveLinkColor = Accent;
            _updateLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _updateLink.TextAlign = ContentAlignment.TopRight;
            _updateLink.LinkClicked += UpdateLink_LinkClicked;
            _content.Controls.Add(_updateLink);

            _loginLink = new LinkLabel();
            _loginLink.Text = Loc.T("Вход: авто ▾", "Sign-in: auto ▾");
            _loginLink.Left = 470;
            _loginLink.Top = 641;
            _loginLink.Width = 130;
            _loginLink.Height = 17;
            _loginLink.Font = new Font("Segoe UI", 8.2f);
            _loginLink.LinkColor = Color.FromArgb(75, 85, 99);
            _loginLink.ActiveLinkColor = Accent;
            _loginLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _loginLink.TextAlign = ContentAlignment.TopRight;
            _loginLink.LinkClicked += delegate { ShowCookieMenu(); };
            _content.Controls.Add(_loginLink);
            UpdateCookieLink();

            AcceptButton = _checkButton;
            CancelButton = _cancelButton;
            ShowLogTab(false);
            UpdateModeDependentUi();
            LayoutContent();
            ResumeLayout(false);
        }

        private void LayoutHeader()
        {
            if (_header == null || _languageLabel == null || _appVersionLabel == null) return;
            float scale = _header.Height / 64f;
            if (scale < 0.75f) scale = 0.75f;
            if (scale > 4f) scale = 4f;

            _accentMark.Bounds = new Rectangle((int)Math.Round(24 * scale), (int)Math.Round(17 * scale),
                Math.Max(2, (int)Math.Round(4 * scale)), (int)Math.Round(30 * scale));
            _headerTitle.Location = new Point((int)Math.Round(38 * scale), (int)Math.Round(9 * scale));
            _headerSubtitle.Location = new Point((int)Math.Round(40 * scale), (int)Math.Round(39 * scale));

            int top = (int)Math.Round(22 * scale);
            int gap = (int)Math.Round(14 * scale);
            int right = _header.ClientSize.Width - (int)Math.Round(20 * scale);

            int versionWidth = _appVersionLabel.PreferredSize.Width;
            _appVersionLabel.Location = new Point(right - versionWidth, top);
            int aboutRight = _appVersionLabel.Left - gap;
            _aboutLink.Location = new Point(aboutRight - _aboutLink.PreferredSize.Width, top);
            int languageRight = _aboutLink.Left - gap;
            _languageLink.Location = new Point(languageRight - _languageLink.PreferredSize.Width, top);
            int labelRight = _languageLink.Left - (int)Math.Round(7 * scale);
            _languageLabel.Location = new Point(labelRight - _languageLabel.PreferredSize.Width, top);
        }

        private void ShowLanguageMenu()
        {
            if (_busy) return;
            if (_languageMenu != null)
            {
                _languageMenu.Dispose();
                _languageMenu = null;
            }

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = _fontSmall;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;

            ToolStripMenuItem russian = new ToolStripMenuItem("Русский");
            russian.Checked = _language == "ru";
            russian.Click += delegate { ChooseLanguage("ru", menu); };
            menu.Items.Add(russian);

            ToolStripMenuItem english = new ToolStripMenuItem("English");
            english.Checked = _language == "en";
            english.Click += delegate { ChooseLanguage("en", menu); };
            menu.Items.Add(english);

            _languageMenu = menu;
            menu.Show(_languageLink, new Point(0, _languageLink.Height));
        }

        private void ShowAboutChoice()
        {
            string url = AboutDialog.ShowChoice(this);
            if (!string.IsNullOrEmpty(url)) OpenUrl(url);
        }

        private void ChooseLanguage(string language, ContextMenuStrip menu)
        {
            if (menu != null) menu.Close();
            if (language == _language) return;
            _pendingLanguage = language;
            BeginInvoke(new MethodInvoker(ApplyPendingLanguage));
        }

        private void ApplyPendingLanguage()
        {
            string language = _pendingLanguage;
            _pendingLanguage = "";
            if (language.Length == 0 || language == _language || _busy || IsDisposed) return;
            SwitchLanguage(language);
        }

        private void SwitchLanguage(string language)
        {
            if (language == _language || _busy) return;

            string savedUrl = _urlBox.Text;
            string savedFolder = _folderBox.Text;
            string savedCurrentUrl = _currentUrl;
            string savedMode = _mode;
            string savedLog = _logBox.Text;
            int savedHeight = _selectedQualityHeight;
            QualityOption selectedQuality = _qualityCombo.SelectedItem as QualityOption;
            if (selectedQuality != null) savedHeight = selectedQuality.Height;
            string savedAudioKey = SelectedAudioKey();
            int savedVideoContainer = _containerVideoIndex;
            int savedAudioContainer = _containerAudioIndex;
            VideoInfo savedInfo = _info;
            bool savedHistoryTab = _historyTabActive;
            string savedResultFile = _lastOutputFile;
            bool savedResultVisible = _resultLink.Visible;
            bool savedFolderLinkVisible = _showInFolderLink.Visible;

            _language = language;
            Loc.Language = language;
            _rebuildingInterface = true;
            SuspendLayout();
            try
            {
                if (_languageMenu != null)
                {
                    _languageMenu.Dispose();
                    _languageMenu = null;
                }
                if (_cookieMenu != null)
                {
                    _cookieMenu.Dispose();
                    _cookieMenu = null;
                }
                if (_historyMenu != null)
                {
                    _historyMenu.Dispose();
                    _historyMenu = null;
                }
                _header.Dispose();
                _scrollPanel.Dispose();
                _info = null;

                BuildInterface();

                _mode = savedMode;
                _containerVideoIndex = savedVideoContainer;
                _containerAudioIndex = savedAudioContainer;
                _selectedQualityHeight = savedHeight;
                _urlBox.Text = savedUrl;
                _folderBox.Text = savedFolder;
                _currentUrl = savedCurrentUrl;

                bool oldUpdating = _updatingOptions;
                _updatingOptions = true;
                try
                {
                    _modeCombo.SelectedIndex = DownloadModes.Index(_mode);
                    RefreshContainerCombo();
                }
                finally { _updatingOptions = oldUpdating; }

                if (savedInfo != null)
                {
                    _info = savedInfo;
                    ApplyVideoInfo(savedInfo, savedCurrentUrl);
                    SelectQualityByHeight(savedHeight);
                    SelectAudioByKey(savedAudioKey);
                    UpdateSelectionHint();
                }
                else
                {
                    ApplyModeSelection();
                    _currentUrl = savedCurrentUrl;
                }

                _logBox.Text = savedLog;
                _logBox.SelectionStart = _logBox.TextLength;
                _logBox.ScrollToCaret();

                _lastOutputFile = savedResultFile;
                if (savedResultVisible && !string.IsNullOrEmpty(savedResultFile) && File.Exists(savedResultFile))
                {
                    _resultLink.Text = ResultLinkTextForMode();
                    _resultLink.Visible = true;
                    _showInFolderLink.Visible = savedFolderLinkVisible;
                    _progress.Value = 100;
                    UpdateStatus(Loc.T("Готово: ", "Done: ") + Path.GetFileName(savedResultFile), StatusKind.Success);
                }
                else if (savedInfo != null)
                {
                    UpdateStatus(AfterCheckStatusText(), StatusKind.Success);
                }
                else
                {
                    UpdateStatus(InitialStatusText(), StatusKind.Muted);
                }

                ShowLogTab(savedHistoryTab);
                SetBusy(false, null);
            }
            finally
            {
                _rebuildingInterface = false;
                ResumeLayout(true);
            }
            LayoutContent();
            SaveSettings();
        }

        private string InitialStatusText()
        {
            return Loc.T("Вставьте ссылку на видео и нажмите «Проверить».",
                "Paste a video link and click “Check”.");
        }

        private string AfterCheckStatusText()
        {
            if (_mode == DownloadModes.Audio)
                return Loc.T("Видео найдено. Выберите параметры и нажмите «Скачать аудио».",
                    "Video found. Choose the options and click “Download audio”.");
            return Loc.T("Видео найдено. Выберите качество и нажмите «Скачать видео».",
                "Video found. Choose the quality and click “Download video”.");
        }

        private string ResultLinkTextForMode()
        {
            if (_mode == DownloadModes.Audio) return Loc.T("Открыть аудиофайл", "Open audio file");
            if (_mode == DownloadModes.Video) return Loc.T("Открыть видеофайл", "Open video file");
            return Loc.T("Открыть видеофайл", "Open video file");
        }

        private void RefreshContainerCombo()
        {
            int selected = 0;
            _containerCombo.BeginUpdate();
            _containerCombo.Items.Clear();
            if (_mode == DownloadModes.Audio)
            {
                _containerCombo.Items.Add("M4A (AAC)");
                _containerCombo.Items.Add("MP3");
                selected = Math.Max(0, Math.Min(1, _containerAudioIndex));
            }
            else
            {
                _containerCombo.Items.Add(Loc.T("Авто (рекомендуется)", "Auto (recommended)"));
                _containerCombo.Items.Add("MP4");
                _containerCombo.Items.Add("MKV");
                selected = Math.Max(0, Math.Min(2, _containerVideoIndex));
            }
            _containerCombo.SelectedIndex = selected;
            _containerCombo.EndUpdate();
        }

        private void PopulateQualityCombo(int preferredHeight)
        {
            _qualityCombo.BeginUpdate();
            _qualityCombo.Items.Clear();
            if (_mode == DownloadModes.Audio)
            {
                _qualityCombo.Items.Add(Loc.T("Лучшее качество аудио", "Best audio quality"));
                _qualityCombo.SelectedIndex = 0;
                _qualityCombo.Enabled = false;
                _qualityLabel.Text = Loc.T("Качество аудио", "Audio quality");
                _qualityCombo.EndUpdate();
                return;
            }

            _qualityLabel.Text = Loc.T("Качество видео", "Video quality");
            if (_info == null || _info.Qualities.Count == 0)
            {
                _qualityCombo.Items.Add(Loc.T("Сначала проверьте ссылку", "Check a link first"));
                _qualityCombo.SelectedIndex = 0;
                _qualityCombo.Enabled = false;
                _qualityCombo.EndUpdate();
                return;
            }

            QualityOption preferred = null;
            if (preferredHeight > 0)
            {
                foreach (QualityOption option in _info.Qualities)
                    if (option.Height == preferredHeight) preferred = option;
            }
            if (preferred == null)
                preferred = _info.Qualities.FirstOrDefault(delegate(QualityOption q) { return q.Height == 1080; });
            if (preferred == null)
            {
                preferred = _info.Qualities
                    .Where(delegate(QualityOption q) { return q.Height < 1080; })
                    .OrderByDescending(delegate(QualityOption q) { return q.Height; })
                    .FirstOrDefault();
            }
            if (preferred == null) preferred = _info.Qualities[0];

            foreach (QualityOption quality in _info.Qualities)
                _qualityCombo.Items.Add(quality);
            _qualityCombo.SelectedItem = preferred;
            _qualityCombo.Enabled = !_busy;
            _qualityCombo.EndUpdate();
        }

        private void SelectQualityByHeight(int height)
        {
            if (height <= 0 || _mode == DownloadModes.Audio) return;
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                foreach (object item in _qualityCombo.Items)
                {
                    QualityOption quality = item as QualityOption;
                    if (quality != null && quality.Height == height)
                    {
                        _qualityCombo.SelectedItem = quality;
                        break;
                    }
                }
            }
            finally { _updatingOptions = oldUpdating; }
        }

        private void SelectAudioByKey(string key)
        {
            if (_audioOptions.Count == 0) return;
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                int found = -1;
                for (int i = 0; i < _audioOptions.Count; i++)
                    if (_audioOptions[i].Key == key) found = i;
                _audioCombo.SelectedIndex = found >= 0 ? found : 0;
            }
            finally { _updatingOptions = oldUpdating; }
        }

        private void ApplyModeSelection()
        {
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                _modeCombo.SelectedIndex = DownloadModes.Index(_mode);
                RefreshContainerCombo();
                PopulateQualityCombo(_selectedQualityHeight);
            }
            finally { _updatingOptions = oldUpdating; }
            UpdateModeDependentUi();
            UpdateSelectionHint();
        }

        private void ModeCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingOptions || _busy || _rebuildingInterface) return;
            string nextMode = DownloadModes.FromIndex(_modeCombo.SelectedIndex);
            if (nextMode == _mode) return;

            QualityOption selected = _qualityCombo.SelectedItem as QualityOption;
            if (selected != null) _selectedQualityHeight = selected.Height;
            if (_mode == DownloadModes.Audio) _containerAudioIndex = Math.Max(0, _containerCombo.SelectedIndex);
            else _containerVideoIndex = Math.Max(0, _containerCombo.SelectedIndex);

            _mode = nextMode;
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                RefreshContainerCombo();
                PopulateQualityCombo(_selectedQualityHeight);
            }
            finally { _updatingOptions = oldUpdating; }

            UpdateModeDependentUi();
            UpdateSelectionHint();
            LayoutContent();
            SaveSettings();
            if (!_busy)
            {
                if (_info != null) UpdateStatus(AfterCheckStatusText(), StatusKind.Muted);
                else UpdateStatus(InitialStatusText(), StatusKind.Muted);
            }
        }

        private void UpdateModeDependentUi()
        {
            if (_modeCombo == null || _containerCombo == null) return;
            bool audioMode = _mode == DownloadModes.Audio;
            bool videoOnly = _mode == DownloadModes.Video;
            bool audioVisible = !videoOnly && _audioOptions.Count > 0;

            _audioLabel.Visible = audioVisible;
            _audioCombo.Visible = audioVisible;
            if (_qualityLabel != null)
                _qualityLabel.Text = audioMode ? Loc.T("Качество аудио", "Audio quality") : Loc.T("Качество видео", "Video quality");
            if (_downloadButton != null)
            {
                _downloadButton.Text = audioMode ? Loc.T("Скачать аудио", "Download audio") : Loc.T("Скачать видео", "Download video");
                string tip;
                if (audioMode)
                    tip = Loc.T("Скачает лучшую аудиодорожку и сохранит её в выбранном формате.",
                        "Downloads the best audio track and saves it in the selected format.");
                else if (videoOnly)
                    tip = Loc.T("Скачает выбранное видео без звука.", "Downloads the selected video without sound.");
                else
                    tip = Loc.T("Скачает выбранное видео и лучшую аудиодорожку, затем склеит их в один файл.",
                        "Downloads the selected video and best audio track, then combines them into one file.");
                _toolTip.SetToolTip(_downloadButton, tip);
            }
            if (_containerLabel != null)
                _containerLabel.Text = audioMode ? Loc.T("Формат аудио", "Audio format") : Loc.T("Формат файла", "File format");
            if (_containerCombo != null)
            {
                _toolTip.SetToolTip(_containerCombo, audioMode
                    ? Loc.T("M4A — без потери качества для AAC. MP3 — максимальная совместимость.",
                        "M4A keeps AAC audio without quality loss. MP3 offers the widest compatibility.")
                    : Loc.T("Авто: MP4 для H.264, MKV для VP9/AV1. MP4 — максимальная совместимость.",
                        "Auto: MP4 for H.264, MKV for VP9/AV1. MP4 offers the widest compatibility."));
            }

            if (_modeCombo != null) _modeCombo.Enabled = !_busy;
            if (_containerCombo != null) _containerCombo.Enabled = !_busy;
            if (_qualityCombo != null) _qualityCombo.Enabled = !_busy && _info != null && !audioMode;
            if (_audioCombo != null) _audioCombo.Enabled = !_busy && _info != null && audioVisible;
            if (_languageLink != null) _languageLink.Enabled = !_busy;
        }

        private Label MakeTab(string text, int left)
        {
            Label tab = new Label();
            tab.Text = text;
            tab.Left = left;
            tab.Top = 0;
            tab.Width = 100;
            tab.Height = 24;
            tab.Font = _fontSmall;
            tab.TextAlign = ContentAlignment.MiddleCenter;
            tab.Cursor = Cursors.Hand;
            tab.BackColor = Color.White;
            tab.ForeColor = Muted;
            return tab;
        }

        private ContextMenuStrip BuildHistoryMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = _fontSmall;

            _historyMenuOpenFile = new ToolStripMenuItem(Loc.T("Открыть файл", "Open file"));
            _historyMenuOpenFile.Click += delegate { OpenSelectedHistoryFile(); };
            menu.Items.Add(_historyMenuOpenFile);

            _historyMenuOpenFolder = new ToolStripMenuItem(Loc.T("Показать в папке", "Show in folder"));
            _historyMenuOpenFolder.Click += delegate { ShowSelectedHistoryFolder(); };
            menu.Items.Add(_historyMenuOpenFolder);

            menu.Items.Add(new ToolStripSeparator());

            _historyMenuOpenUrl = new ToolStripMenuItem(Loc.T("Открыть ссылку в браузере", "Open link in browser"));
            _historyMenuOpenUrl.Click += delegate { OpenSelectedHistoryUrl(); };
            menu.Items.Add(_historyMenuOpenUrl);

            _historyMenuCopyUrl = new ToolStripMenuItem(Loc.T("Копировать ссылку", "Copy link"));
            _historyMenuCopyUrl.Click += delegate
            {
                HistoryEntry entry = SelectedHistoryEntry();
                if (entry != null) CopyHistoryText(entry.Url, Loc.T("Ссылка скопирована в буфер обмена.", "Link copied to the clipboard."));
            };
            menu.Items.Add(_historyMenuCopyUrl);

            _historyMenuCopyPath = new ToolStripMenuItem(Loc.T("Копировать путь к файлу", "Copy file path"));
            _historyMenuCopyPath.Click += delegate
            {
                HistoryEntry entry = SelectedHistoryEntry();
                if (entry != null) CopyHistoryText(entry.Path, Loc.T("Путь к файлу скопирован в буфер обмена.", "File path copied to the clipboard."));
            };
            menu.Items.Add(_historyMenuCopyPath);

            menu.Opening += delegate { UpdateHistoryActions(); };
            return menu;
        }

        private void ShowLogTab(bool history)
        {
            _historyTabActive = history;
            _logBox.Visible = !history;
            _historyPanel.Visible = history;

            _tabLog.ForeColor = history ? Muted : Ink;
            _tabHistory.ForeColor = history ? Ink : Muted;
            _tabIndicator.Left = history ? _tabHistory.Left : _tabLog.Left;
            _tabIndicator.Width = history ? _tabHistory.Width : _tabLog.Width;

            if (history) RefreshHistoryList();
        }

        private void RefreshHistoryList()
        {
            if (_historyList == null || _history == null) return;
            _historyList.BeginUpdate();
            _historyList.Items.Clear();
            foreach (HistoryEntry entry in _history.Entries)
            {
                ListViewItem item = new ListViewItem(entry.Title);
                item.SubItems.Add(entry.DownloadedAt);
                item.SubItems.Add(entry.Quality);
                item.SubItems.Add(entry.Format);
                item.SubItems.Add(entry.Audio);
                item.SubItems.Add(entry.Url);
                item.SubItems.Add(entry.Path);
                item.Tag = entry;
                item.ToolTipText = Loc.T("Ссылка: ", "Link: ") + entry.Url + Loc.T("\nФайл: ", "\nFile: ") + entry.Path;
                _historyList.Items.Add(item);
            }
            _historyList.EndUpdate();

            _historyCountLabel.Text = _history.Count == 0
                ? Loc.T("История пуста. Скачанные видео появятся здесь.", "History is empty. Downloads will appear here.")
                : Loc.F("Всего записей: {0} из {1}", "Entries: {0} of {1}", _history.Count, DownloadHistory.MaxEntries);
            UpdateHistoryActions();
        }

        private HistoryEntry SelectedHistoryEntry()
        {
            if (_historyList.SelectedItems.Count == 0) return null;
            return _historyList.SelectedItems[0].Tag as HistoryEntry;
        }

        private void UpdateHistoryActions()
        {
            HistoryEntry entry = SelectedHistoryEntry();
            bool hasPath = entry != null && !string.IsNullOrEmpty(entry.Path);
            bool fileExists = hasPath && File.Exists(entry.Path);
            bool hasUrl = entry != null && !string.IsNullOrEmpty(entry.Url);

            _historyOpenFileButton.Enabled = fileExists;
            _historyOpenFolderButton.Enabled = hasPath;
            if (_historyMenu != null)
            {
                _historyMenuOpenFile.Enabled = fileExists;
                _historyMenuOpenFolder.Enabled = hasPath;
                _historyMenuOpenUrl.Enabled = hasUrl;
                _historyMenuCopyUrl.Enabled = hasUrl;
                _historyMenuCopyPath.Enabled = hasPath;
            }
        }

        private void HistoryList_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            ListViewItem item = _historyList.GetItemAt(e.X, e.Y);
            if (item != null) item.Selected = true;
            else _historyList.SelectedItems.Clear();
        }

        private void HistoryList_DoubleClick(object sender, EventArgs e)
        {
            OpenSelectedHistoryFile();
        }

        private void OpenSelectedHistoryFile()
        {
            HistoryEntry entry = SelectedHistoryEntry();
            if (entry == null || string.IsNullOrEmpty(entry.Path)) return;
            if (!File.Exists(entry.Path))
            {
                UpdateStatus(Loc.T("Файл не найден: возможно, он был перемещён или удалён.",
                    "File not found: it may have been moved or deleted."), StatusKind.Error);
                return;
            }
            OpenPath(entry.Path);
        }

        private void ShowSelectedHistoryFolder()
        {
            HistoryEntry entry = SelectedHistoryEntry();
            if (entry == null || string.IsNullOrEmpty(entry.Path)) return;
            if (File.Exists(entry.Path))
            {
                ShowInFolder(entry.Path);
                return;
            }
            string folder = Path.GetDirectoryName(entry.Path);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                OpenFolder(folder);
                return;
            }
            UpdateStatus(Loc.T("Папка с файлом не найдена: возможно, её переместили или удалили.",
                "The file's folder was not found: it may have been moved or deleted."), StatusKind.Error);
        }

        private void OpenSelectedHistoryUrl()
        {
            HistoryEntry entry = SelectedHistoryEntry();
            if (entry == null || string.IsNullOrEmpty(entry.Url)) return;
            try { Process.Start(new ProcessStartInfo(entry.Url) { UseShellExecute = true }); }
            catch (Exception ex) { UpdateStatus(Loc.T("Не удалось открыть ссылку: ", "Could not open the link: ") + ex.Message, StatusKind.Error); }
        }

        private void CopyHistoryText(string text, string message)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                Clipboard.SetText(text);
                UpdateStatus(message, StatusKind.Muted);
            }
            catch (Exception)
            {
                UpdateStatus(Loc.T("Не удалось скопировать в буфер обмена.", "Could not copy to the clipboard."), StatusKind.Error);
            }
        }

        private void ClearHistoryButton_Click(object sender, EventArgs e)
        {
            if (_history == null || _history.Count == 0)
            {
                UpdateStatus(Loc.T("История уже пуста.", "History is already empty."), StatusKind.Muted);
                return;
            }
            DialogResult confirm = MessageBox.Show(this,
                Loc.T("Очистить историю скачиваний?\n\nБудут удалены только записи — сами видеофайлы останутся на месте.",
                    "Clear the download history?\n\nOnly the entries will be removed; the media files will stay on disk."),
                Loc.T("Очистка истории", "Clear history"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            _history.Clear();
            RefreshHistoryList();
            UpdateStatus(Loc.T("История скачиваний очищена.", "Download history cleared."), StatusKind.Muted);
        }

        private void AddHistoryEntry(string url, QualityOption quality, QualityOption effective,
            DownloadPlan plan, string path)
        {
            if (_history == null) return;
            HistoryEntry entry = new HistoryEntry();
            entry.Title = _info != null && !string.IsNullOrEmpty(_info.Title) ? _info.Title : Path.GetFileName(path);
            entry.Url = !string.IsNullOrEmpty(url) ? url : _currentUrl;
            entry.DownloadedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm", Loc.Culture);
            entry.Quality = plan.Mode == DownloadModes.Audio
                ? Loc.T("Аудио", "Audio")
                : (quality != null ? quality.ShortName : "");
            entry.Format = (plan.Container ?? "").ToUpperInvariant();

            if (plan.Mode == DownloadModes.Video)
                entry.Audio = Loc.T("без звука", "no audio");
            else if (effective != null && effective.IsProgressive)
                entry.Audio = Loc.T("встроенное", "built-in");
            else if (effective != null && effective.Audio != null)
            {
                string codec = string.IsNullOrEmpty(effective.Audio.AudioCodecName)
                    ? Loc.T("аудио", "audio")
                    : effective.Audio.AudioCodecName;
                string language = (effective.Audio.Language ?? "").Trim().ToUpperInvariant();
                entry.Audio = language.Length > 0 ? codec + " · " + language : codec;
            }
            else
            {
                entry.Audio = Loc.T("встроенное", "built-in");
            }

            entry.Path = path ?? "";
            _history.Add(entry);
            if (_historyTabActive) RefreshHistoryList();
        }

        private Label MakeLabel(string text, int left, int top, int width, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Left = left;
            label.Top = top;
            label.Width = width;
            label.Height = 20;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            return label;
        }

        private ComboBox MakeCombo(int left, int top, int width)
        {
            ComboBox combo = new ComboBox();
            combo.Left = left;
            combo.Top = top;
            combo.Width = width;
            combo.Height = 30;
            combo.Font = _font;
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Standard;
            combo.BackColor = Color.White;
            combo.IntegralHeight = false;
            combo.DropDownHeight = 280;
            return combo;
        }

        private Button MakeButton(string text, int left, int top, int width, int height, bool primary)
        {
            Button button = new Button();
            button.Text = text;
            button.Left = left;
            button.Top = top;
            button.Width = width;
            button.Height = height;
            button.Font = _fontButton;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(212, 216, 223);
            button.FlatAppearance.MouseOverBackColor = primary ? AccentHover : Color.FromArgb(247, 248, 250);
            button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(183, 28, 28) : Color.FromArgb(238, 240, 243);
            button.BackColor = primary ? Accent : Color.White;
            button.ForeColor = primary ? Color.White : Ink;
            button.Cursor = Cursors.Hand;
            button.UseVisualStyleBackColor = false;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.EnabledChanged += delegate
            {
                if (primary)
                {
                    button.BackColor = button.Enabled ? Accent : Color.FromArgb(235, 237, 240);
                    button.ForeColor = button.Enabled ? Color.White : Color.FromArgb(154, 160, 170);
                }
                else
                {
                    button.BackColor = button.Enabled ? Color.White : Color.FromArgb(245, 246, 248);
                    button.ForeColor = button.Enabled ? Ink : Color.FromArgb(160, 166, 176);
                }
            };
            return button;
        }

        private void FitToScreen()
        {
            if (WindowState != FormWindowState.Normal) return;
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int maxWidth = Math.Max(700, area.Width - 40);
            int maxHeight = Math.Max(560, area.Height - 40);
            if (ClientSize.Width > maxWidth || ClientSize.Height > maxHeight)
                ClientSize = new Size(Math.Min(ClientSize.Width, maxWidth), Math.Min(ClientSize.Height, maxHeight));
            if (Right > area.Right) Left = area.Right - Width - 10;
            if (Bottom > area.Bottom) Top = area.Bottom - Height - 10;
            if (Left < area.Left) Left = area.Left + 10;
            if (Top < area.Top) Top = area.Top + 10;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (_savedWidth > 400 && _savedHeight > 300)
            {
                Size target = new Size(_savedWidth, _savedHeight);
                if (ClientSize != target) ClientSize = target;
            }
            _lastNormalSize = ClientSize;
            if (_savedMaximized) WindowState = FormWindowState.Maximized;

            LayoutContent();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Normal) _lastNormalSize = ClientSize;
        }

        // Логические единицы (96 dpi) -> физические пиксели текущего экрана.
        // Масштаб берём по шапке: WinForms уже умножил её высоту на коэффициент DPI.
        private int S(int value)
        {
            return (int)Math.Round(value * _dpiScale);
        }

        private void UpdateDpiScale()
        {
            float scale = 1f;
            if (_header != null && _header.Height > 0) scale = _header.Height / 64f;
            if (scale < 0.75f) scale = 0.75f;
            if (scale > 4f) scale = 4f;
            _dpiScale = scale;
        }

        // Раскладывает страницу по текущему размеру окна: ширина тянется по горизонтали,
        // журнал и история забирают всё оставшееся место по вертикали.
        private void LayoutContent()
        {
            if (_content == null || _scrollPanel == null || _layingOut || _rebuildingInterface) return;
            _layingOut = true;
            try
            {
                UpdateDpiScale();
                LayoutHeader();
                // Появление/исчезновение полос прокрутки меняет клиентскую область,
                // поэтому раскладываем до стабильного размера (обычно хватает одного прохода).
                for (int pass = 0; pass < 4; pass++)
                {
                    int clientWidth = Math.Max(1, _scrollPanel.ClientSize.Width);
                    int clientHeight = Math.Max(1, _scrollPanel.ClientSize.Height);
                    int width = Math.Max(S(LayoutMinWidth), clientWidth);
                    int height = Math.Max(S(LayoutMinHeight), clientHeight);

                    bool sizeChanged = _content.Width != width || _content.Height != height;
                    _content.Bounds = new Rectangle(0, 0, width, height);
                    LayoutContentControls(width, height);
                    _scrollPanel.PerformLayout();
                    if (!sizeChanged) break;
                }
            }
            finally
            {
                _layingOut = false;
            }
        }

        private void LayoutContentControls(int width, int height)
        {
            int margin = S(24);
            int inner = width - margin * 2;
            int right = width - margin;

            // Строка со ссылкой и кнопками «Вставить» / «Проверить».
            int rowTop = S(35);
            int rowHeight = S(38);
            int checkWidth = S(180);
            int pasteWidth = S(112);
            int rowGap = S(10);

            _urlLabel.Bounds = new Rectangle(margin, S(13), Math.Max(S(160), inner), S(20));
            _urlCard.Bounds = new Rectangle(margin, rowTop,
                Math.Max(S(240), inner - checkWidth - pasteWidth - rowGap * 2), rowHeight);
            _urlBox.Bounds = new Rectangle(S(12), S(9),
                Math.Max(S(120), _urlCard.Width - S(26)), _urlBox.Height);
            _pasteButton.Bounds = new Rectangle(_urlCard.Right + rowGap, rowTop, pasteWidth, rowHeight);
            _checkButton.Bounds = new Rectangle(right - checkWidth, rowTop, checkWidth, rowHeight);

            // Карточка с информацией о видео.
            _infoCard.Bounds = new Rectangle(margin, S(92), inner, S(94));
            _thumb.Bounds = new Rectangle(S(12), S(10), S(128), S(74));
            int infoLeft = S(156);
            int infoWidth = Math.Max(S(160), _infoCard.Width - infoLeft - S(16));
            _titleLabel.Bounds = new Rectangle(infoLeft, S(8), infoWidth, S(28));
            _metaLabel.Bounds = new Rectangle(infoLeft, S(37), infoWidth, S(20));
            _hintLabel.Bounds = new Rectangle(infoLeft, S(60), infoWidth, S(22));

            // Карточка с параметрами: режим, качество, формат и язык озвучки в одной строке.
            _optionsCard.Bounds = new Rectangle(margin, S(200), inner, S(142));
            int fieldLeft = S(16);
            int fieldRight = _optionsCard.Width - S(16);
            int gap = S(12);
            bool audioVisible = _audioCombo.Visible;
            int modeWidth = S(140);
            int containerWidth = S(164);
            int audioWidth = audioVisible ? S(214) : 0;
            int gaps = gap * (audioVisible ? 3 : 2);
            int innerFields = Math.Max(S(300), fieldRight - fieldLeft);
            int minQuality = S(150);
            int qualityWidth = innerFields - modeWidth - containerWidth - audioWidth - gaps;

            // На узком окне сначала сжимаем три фиксированные колонки, чтобы не обрезать качество.
            if (qualityWidth < minQuality)
            {
                int fixedBudget = Math.Max(S(230), innerFields - gaps - minQuality);
                int fixedSum = modeWidth + containerWidth + audioWidth;
                if (fixedSum > 0)
                {
                    double factor = (double)fixedBudget / fixedSum;
                    modeWidth = Math.Max(S(98), (int)Math.Floor(modeWidth * factor));
                    containerWidth = Math.Max(S(110), (int)Math.Floor(containerWidth * factor));
                    if (audioVisible) audioWidth = Math.Max(S(130), (int)Math.Floor(audioWidth * factor));
                    qualityWidth = Math.Max(S(110), innerFields - modeWidth - containerWidth - audioWidth - gaps);
                }
            }

            int modeLeft = fieldLeft;
            int qualityLeft = modeLeft + modeWidth + gap;
            int containerLeft = qualityLeft + qualityWidth + gap;
            int audioLeft = containerLeft + containerWidth + gap;

            _modeLabel.Bounds = new Rectangle(modeLeft, S(12), modeWidth, S(20));
            _modeCombo.Bounds = new Rectangle(modeLeft, S(33), modeWidth, _modeCombo.Height);
            _modeCombo.DropDownWidth = Math.Max(modeWidth, S(210));

            int qualityLabelWidth = Math.Max(S(80), qualityWidth);
            _qualityLabel.Bounds = new Rectangle(qualityLeft, S(12), qualityLabelWidth, S(20));
            _qualityCombo.Bounds = new Rectangle(qualityLeft, S(33), qualityWidth, _qualityCombo.Height);
            _qualityCombo.DropDownWidth = Math.Max(qualityWidth, S(470));
            _containerLabel.Bounds = new Rectangle(containerLeft, S(12), containerWidth, S(20));
            _containerCombo.Bounds = new Rectangle(containerLeft, S(33), containerWidth, _containerCombo.Height);
            if (audioVisible)
            {
                _audioLabel.Bounds = new Rectangle(audioLeft, S(12), audioWidth, S(20));
                _audioCombo.Bounds = new Rectangle(audioLeft, S(33), audioWidth, _audioCombo.Height);
                _audioCombo.DropDownWidth = Math.Max(audioWidth, S(300));
            }

            // Папка сохранения.
            int browseWidth = S(152);
            int openWidth = S(150);
            int browseLeft = _optionsCard.Width - S(16) - browseWidth;
            int openLeft = browseLeft - S(16) - openWidth;
            _folderLabel.Bounds = new Rectangle(fieldLeft, S(71),
                Math.Max(S(160), openLeft - fieldLeft - S(8)), S(20));
            _folderCard.Bounds = new Rectangle(fieldLeft, S(91),
                Math.Max(S(200), openLeft - S(12) - fieldLeft), S(32));
            _folderBox.Bounds = new Rectangle(S(12), S(7),
                Math.Max(S(120), _folderCard.Width - S(26)), _folderBox.Height);
            _openFolderButton.Bounds = new Rectangle(openLeft, S(90), openWidth, S(34));
            _browseButton.Bounds = new Rectangle(browseLeft, S(90), browseWidth, S(34));

            // Кнопки скачивания, состояние и прогресс.
            _downloadButton.Bounds = new Rectangle(margin, S(358), S(260), S(46));
            _cancelButton.Bounds = new Rectangle(margin + S(276), S(358), S(140), S(46));

            int speedWidth = S(240);
            int speedLeft = right - speedWidth;
            _statusLabel.Bounds = new Rectangle(margin, S(416),
                Math.Max(S(160), speedLeft - margin - S(10)), S(20));
            _speedLabel.Bounds = new Rectangle(speedLeft, S(416), speedWidth, S(20));
            _progress.Bounds = new Rectangle(margin, S(442), inner, S(10));
            _resultLink.Location = new Point(margin, S(458));
            _showInFolderLink.Location = new Point(margin + S(200), S(458));

            // Нижний блок: журнал и история занимают всю оставшуюся высоту.
            int footerHeight = S(26);
            int logTop = S(492);
            int logHeight = Math.Max(S(110), height - footerHeight - S(10) - logTop);
            _logTabs.Bounds = new Rectangle(margin, logTop, inner, logHeight);

            _rule.Bounds = new Rectangle(margin, height - footerHeight, inner, 1);
            int footerTop = height - footerHeight + S(3);
            int updateWidth = S(190);
            int loginWidth = S(132);
            _updateLink.Bounds = new Rectangle(right - updateWidth, footerTop, updateWidth, S(17));
            _loginLink.Bounds = new Rectangle(_updateLink.Left - S(12) - loginWidth, footerTop, loginWidth, S(17));
            _versionLabel.Bounds = new Rectangle(margin, footerTop,
                Math.Max(S(90), _loginLink.Left - margin - S(8)), S(17));

            _tabLog.Bounds = new Rectangle(S(14), 0, S(100), S(24));
            _tabHistory.Bounds = new Rectangle(S(118), 0, S(100), S(24));
            _tabIndicator.Top = S(24);
            _tabIndicator.Height = S(2);
            _tabIndicator.Left = _historyTabActive ? _tabHistory.Left : _tabLog.Left;
            _tabIndicator.Width = _historyTabActive ? _tabHistory.Width : _tabLog.Width;

            int contentTop = S(26);
            int contentHeight = Math.Max(S(40), logHeight - contentTop);
            _logContent.Bounds = new Rectangle(0, contentTop, _logTabs.Width, contentHeight);
            _logBox.Bounds = new Rectangle(S(12), S(4),
                Math.Max(S(60), _logContent.Width - S(24)),
                Math.Max(S(30), _logContent.Height - S(10)));
            _historyPanel.Bounds = new Rectangle(0, 0, _logContent.Width, _logContent.Height);

            int historyRowTop = Math.Max(S(24), _historyPanel.Height - S(24));
            _historyList.Bounds = new Rectangle(S(8), 0,
                Math.Max(S(120), _historyPanel.Width - S(16)),
                Math.Max(S(40), historyRowTop - S(4)));

            int clearWidth = S(204);
            int folderWidth = S(160);
            int fileWidth = S(142);
            int clearLeft = _historyPanel.Width - S(12) - clearWidth;
            int folderLeft = clearLeft - S(8) - folderWidth;
            int fileLeft = folderLeft - S(8) - fileWidth;

            _historyCountLabel.Bounds = new Rectangle(S(12), historyRowTop,
                Math.Max(S(60), fileLeft - S(20)), S(22));
            _historyCountLabel.Visible = fileLeft - S(24) >= S(120);
            _historyOpenFileButton.Bounds = new Rectangle(fileLeft, historyRowTop, fileWidth, S(22));
            _historyOpenFolderButton.Bounds = new Rectangle(folderLeft, historyRowTop, folderWidth, S(22));
            _clearHistoryButton.Bounds = new Rectangle(clearLeft, historyRowTop, clearWidth, S(22));

            LayoutHistoryColumns();
        }

        // Колонки истории подстраиваются под ширину списка: «Название» и «Путь» делят прибавку,
        // а при нехватке места все колонки сжимаются пропорционально.
        private void LayoutHistoryColumns()
        {
            if (_historyList == null || _historyList.Columns.Count < 7) return;
            int[] baseWidths = new int[] { 200, 98, 90, 58, 103, 125, 188 };
            int baseTotal = 0;
            for (int i = 0; i < baseWidths.Length; i++) baseTotal += S(baseWidths[i]);

            int total = _historyList.Width - S(2);
            if (total < S(200)) total = S(200);

            int[] widths = new int[baseWidths.Length];
            if (total >= baseTotal)
            {
                int extra = total - baseTotal;
                int titleExtra = (int)Math.Round(extra * 0.6);
                for (int i = 0; i < baseWidths.Length; i++) widths[i] = S(baseWidths[i]);
                widths[0] += titleExtra;
                widths[6] += extra - titleExtra;
            }
            else
            {
                double factor = (double)total / baseTotal;
                int used = 0;
                for (int i = 0; i < baseWidths.Length; i++)
                {
                    widths[i] = (int)Math.Floor(S(baseWidths[i]) * factor);
                    if (widths[i] < S(40)) widths[i] = S(40);
                    used += widths[i];
                }
                widths[6] += total - used;
                if (widths[6] < S(40)) widths[6] = S(40);
            }

            for (int i = 0; i < baseWidths.Length; i++)
            {
                if (widths[i] < S(40)) widths[i] = S(40);
                if (_historyList.Columns[i].Width != widths[i])
                    _historyList.Columns[i].Width = widths[i];
            }
        }

        private async void MainForm_Shown(object sender, EventArgs e)
        {
            FitToScreen();
            LayoutContent();
            UpdateStatus(InitialStatusText(), StatusKind.Muted);
            _urlBox.Focus();
            if (!_depsOk)
            {
                MessageBox.Show(this,
                    Loc.T("Не найдены служебные файлы:\n\n", "Required components are missing:\n\n") +
                    (!File.Exists(_ytDlpPath) ? "• bin\\yt-dlp.exe\n" : "") +
                    (!File.Exists(_ffmpegPath) ? "• bin\\ffmpeg.exe\n" : "") +
                    (!File.Exists(_denoPath) ? "• bin\\deno.exe\n" : "") +
                    Loc.T("\nСкачайте portable-сборку приложения заново — файлы должны лежать в папке bin рядом с программой.",
                        "\nDownload the portable app again; these files must be in the bin folder next to the program."),
                    Loc.T("Не хватает компонентов", "Missing components"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            await LoadVersionAsync();
            AppendLog(CookieStatusText());
        }

        private async Task LoadVersionAsync()
        {
            if (!File.Exists(_ytDlpPath))
            {
                _versionLabel.Text = Loc.T("yt-dlp не найден", "yt-dlp not found");
                return;
            }
            try
            {
                ProcessOutput result = await ProcessRunner.RunAsync(
                    _ytDlpPath, "--version", null, null, CancellationToken.None);
                string version = (result.StandardOutput ?? "").Trim();
                if (version.Length > 40) version = version.Substring(0, 40);
                if (result.ExitCode != 0 || version.Length == 0) version = Loc.T("неизвестно", "unknown");
                string ffmpegState = File.Exists(_ffmpegPath) ? Loc.T("подключён", "connected") : Loc.T("не найден", "not found");
                string denoState = File.Exists(_denoPath) ? Loc.T("подключён", "connected") : Loc.T("не найден", "not found");
                _versionLabel.Text = "yt-dlp " + version + "   •   ffmpeg " + ffmpegState + "   •   deno " + denoState;
                AppendLog("yt-dlp " + version + "; ffmpeg " + ffmpegState + "; deno " + denoState + ".");
            }
            catch (Exception ex)
            {
                _versionLabel.Text = Loc.T("yt-dlp: не удалось определить версию", "yt-dlp: could not determine the version");
                AppendLog(Loc.T("Не удалось определить версию yt-dlp: ", "Could not determine the yt-dlp version: ") + ex.Message);
            }
        }

        private void CheckDependencies()
        {
            _depsOk = File.Exists(_ytDlpPath) && File.Exists(_ffmpegPath) && File.Exists(_denoPath);
            if (!_depsOk)
            {
                _checkButton.Enabled = false;
                _downloadButton.Enabled = false;
                UpdateStatus(Loc.T("Не найдены служебные файлы в папке bin. Переустановите приложение.",
                    "Required files are missing from the bin folder. Please reinstall the app."), StatusKind.Error);
            }
        }

        private void PasteButton_Click(object sender, EventArgs e)
        {
            if (_busy) return;
            string text = "";
            try
            {
                if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                    text = Clipboard.GetText(TextDataFormat.UnicodeText) ?? "";
                else if (Clipboard.ContainsText(TextDataFormat.Text))
                    text = Clipboard.GetText(TextDataFormat.Text) ?? "";
                text = text.Trim();
            }
            catch (Exception)
            {
                UpdateStatus(Loc.T("Не удалось прочитать буфер обмена. Вставьте ссылку через Ctrl+V.",
                    "Could not read the clipboard. Paste the link with Ctrl+V."), StatusKind.Error);
                _urlBox.Focus();
                return;
            }

            if (text.Length == 0)
            {
                UpdateStatus(Loc.T("Буфер обмена пуст. Скопируйте ссылку на видео и нажмите «Вставить».",
                    "The clipboard is empty. Copy a video link and click “Paste”."), StatusKind.Muted);
                _urlBox.Focus();
                return;
            }

            int newline = text.IndexOfAny(new char[] { '\r', '\n' });
            if (newline > 0) text = text.Substring(0, newline).Trim();
            _urlBox.Text = text;
            _urlBox.SelectionStart = _urlBox.TextLength;
            _urlBox.SelectionLength = 0;
            _urlBox.Focus();
            UpdateStatus(Loc.T("Ссылка вставлена из буфера обмена. Нажмите «Проверить».",
                "Link pasted from the clipboard. Click “Check”."), StatusKind.Muted);
        }

        private async void CheckButton_Click(object sender, EventArgs e)
        {
            if (_busy) return;
            if (!_depsOk)
            {
                UpdateStatus(Loc.T("Не хватает служебных файлов. Переустановите приложение.",
                    "Required files are missing. Please reinstall the app."), StatusKind.Error);
                return;
            }

            string url;
            string error;
            if (!TryNormalizeYouTubeUrl(_urlBox.Text, out url, out error))
            {
                UpdateStatus(error, StatusKind.Error);
                return;
            }
            _urlBox.Text = url;
            _currentUrl = url;

            _cts = new CancellationTokenSource();
            ClearVideoInfo();
            _progress.Indeterminate = true;
            _resultLink.Visible = false;
            _showInFolderLink.Visible = false;
            SetBusy(true, Loc.T("Получаю информацию о видео…", "Fetching video information…"));
            AppendLog("");
            AppendLog("=== " + DateTime.Now.ToString("HH:mm:ss") + Loc.T("  Проверка ссылки ===", "  Check link ==="));
            AppendLog("URL: " + url);

            try
            {
                ProcessOutput result = await _service.GetInfoAsync(url,
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                            AppendLog("[yt-dlp] " + line.Trim());
                    },
                    delegate(string line) { AppendLog(line); },
                    _cts.Token);

                if (result.WasCancelled)
                {
                    UpdateStatus(Loc.T("Проверка отменена.", "Check cancelled."), StatusKind.Muted);
                    return;
                }
                if (result.ExitCode != 0)
                {
                    string friendly = FriendlyError(result, true);
                    AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + friendly);
                    UpdateStatus(friendly, StatusKind.Error);
                    if (ShouldOfferBrowserLogin(result) && OfferBrowserLogin())
                    {
                        BeginInvoke((MethodInvoker)delegate { CheckButton_Click(null, EventArgs.Empty); });
                    }
                    return;
                }

                VideoInfo info = _service.ParseInfo(result.StandardOutput);
                ApplyVideoInfo(info, url);
                UpdateStatus(AfterCheckStatusText(), StatusKind.Success);
                AppendLog(Loc.T("Название: ", "Title: ") + info.Title);
                AppendLog(Loc.T("Доступные качества: ", "Available qualities: ") + string.Join(", ",
                    info.Qualities.Select(delegate(QualityOption q) { return q.ShortName; }).ToArray()));
            }
            catch (AppException ex)
            {
                AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + ex.Message);
                UpdateStatus(ex.Message, StatusKind.Error);
            }
            catch (Exception ex)
            {
                AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + ex.Message);
                UpdateStatus(Loc.T("Не удалось получить информацию о видео. Подробности в журнале.",
                    "Could not fetch video information. See the log for details."), StatusKind.Error);
            }
            finally
            {
                _progress.Indeterminate = false;
                if (_info == null) _progress.Value = 0;
                SetBusy(false, null);
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private void ApplyVideoInfo(VideoInfo info, string url)
        {
            _info = info;
            _titleLabel.Text = info.Title;
            _titleLabel.ForeColor = Ink;

            List<string> meta = new List<string>();
            if (!string.IsNullOrEmpty(info.Uploader)) meta.Add(info.Uploader);
            string duration = ValueFormat.Duration(info.DurationSeconds);
            if (!string.IsNullOrEmpty(duration)) meta.Add(duration);
            if (Loc.IsEnglish)
                meta.Add(info.Qualities.Count + (info.Qualities.Count == 1 ? " quality" : " qualities"));
            else
                meta.Add("доступно " + info.Qualities.Count + " " + Plural(info.Qualities.Count, "разрешение", "разрешения", "разрешений"));
            _metaLabel.Text = string.Join("  •  ", meta.ToArray());
            _hintLabel.Text = "";

            _audioOptions.Clear();
            _audioOptions.AddRange(YtDlpService.BuildAudioOptions(info.Formats));
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                PopulateQualityCombo(0);
                QualityOption selected = _qualityCombo.SelectedItem as QualityOption;
                _selectedQualityHeight = selected != null ? selected.Height : 0;

                _audioCombo.BeginUpdate();
                _audioCombo.Items.Clear();
                foreach (AudioOption audioOption in _audioOptions)
                    _audioCombo.Items.Add(audioOption);
                _audioCombo.EndUpdate();
                _audioCombo.SelectedIndex = _audioOptions.Count > 0 ? 0 : -1;
            }
            finally { _updatingOptions = oldUpdating; }

            UpdateModeDependentUi();
            UpdateSelectionHint();
            LayoutContent();

            if (!string.IsNullOrEmpty(info.ThumbnailUrl))
                LoadThumbnailAsync(info, info.ThumbnailUrl);
            else
                _thumb.ClearImage();
        }

        private async void LoadThumbnailAsync(VideoInfo info, string url)
        {
            try
            {
                using (WebClient client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] =
                        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124 Safari/537.36";
                    byte[] data = await client.DownloadDataTaskAsync(url);
                    if (IsDisposed || _info != info) return;
                    using (MemoryStream stream = new MemoryStream(data))
                    using (Image image = Image.FromStream(stream))
                    {
                        _thumb.SetImage(new Bitmap(image));
                    }
                }
            }
            catch
            {
                // Обложка не критична: интерфейс продолжает работать без неё.
            }
        }

        private void UrlBox_TextChanged(object sender, EventArgs e)
        {
            if (_busy) return;
            if (_info != null)
            {
                ClearVideoInfo();
                UpdateStatus(Loc.T("Ссылка изменилась. Нажмите «Проверить» ещё раз.",
                    "The link changed. Click “Check” again."), StatusKind.Muted);
            }
        }

        private void ClearVideoInfo()
        {
            _info = null;
            _currentUrl = "";
            _selectedQualityHeight = 0;
            _audioOptions.Clear();
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                PopulateQualityCombo(0);
                _audioCombo.Items.Clear();
                _audioCombo.SelectedIndex = -1;
            }
            finally { _updatingOptions = oldUpdating; }
            _audioCombo.Items.Clear();
            _audioCombo.SelectedIndex = -1;
            _audioCombo.Enabled = false;
            _downloadButton.Enabled = false;
            _titleLabel.Text = Loc.T("Видео не выбрано", "No video selected");
            _metaLabel.Text = Loc.T("Здесь появятся название, канал и длительность.",
                "The title, channel and duration will appear here.");
            _hintLabel.Text = Loc.T("Вставьте ссылку и нажмите «Проверить».",
                "Paste a link and click “Check”.");
            _thumb.ClearImage();
            _progress.Value = 0;
            _speedLabel.Text = "";
            UpdateModeDependentUi();
            LayoutContent();
        }

        private void QualityCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingOptions || _rebuildingInterface) return;
            QualityOption quality = _qualityCombo.SelectedItem as QualityOption;
            if (quality == null) return;
            _selectedQualityHeight = quality.Height;
            UpdateSelectionHint();
            if (!_busy)
                UpdateStatus(Loc.F("Выбрано {0}. Нажмите «Скачать видео».",
                    "{0} selected. Click “Download video”.", quality.ShortName), StatusKind.Muted);
        }

        private void AudioCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingOptions || _rebuildingInterface || _busy || _info == null) return;
            UpdateSelectionHint();
        }

        private string SelectedAudioKey()
        {
            AudioOption option = _audioCombo.SelectedItem as AudioOption;
            return option != null ? option.Key : "auto";
        }

        private void UpdateSelectionHint()
        {
            if (_info == null) return;
            string audioChoice = SelectedAudioKey();

            if (_mode == DownloadModes.Audio)
            {
                string format = YtDlpService.ResolveAudioFormat(AudioContainerChoice());
                _hintLabel.Text = Loc.T("Итог: ", "Result: ") + format.ToUpperInvariant() + " · " +
                                  AudioDescription(audioChoice) + ".";
                return;
            }

            QualityOption quality = _qualityCombo.SelectedItem as QualityOption;
            if (quality == null || quality.Video == null) return;

            if (_mode == DownloadModes.Video)
            {
                string videoContainer = YtDlpService.ResolveContainer(quality, VideoContainerChoice());
                _hintLabel.Text = Loc.T("Итог: ", "Result: ") + videoContainer.ToUpperInvariant() + " · " +
                                  quality.Video.VideoCodecName + Loc.T(" · без звука.", " · no audio.");
                return;
            }

            string audio;
            if (quality.IsProgressive)
            {
                audio = Loc.T("встроенное аудио", "built-in audio");
            }
            else
            {
                audio = AudioDescription(audioChoice);
            }
            QualityOption effective = YtDlpService.WithAudio(quality, _info.Formats, audioChoice);
            string container = YtDlpService.ResolveContainer(effective, VideoContainerChoice());
            _hintLabel.Text = Loc.T("Итог: ", "Result: ") + container.ToUpperInvariant() + " · " +
                              quality.Video.VideoCodecName + " + " + audio + ".";
        }

        private string AudioDescription(string audioChoice)
        {
            VideoFormat chosen = _info != null ? YtDlpService.PickAudioFor(_info.Formats, audioChoice) : null;
            if (chosen == null) return Loc.T("лучшее аудио", "best audio");
            string audio = string.IsNullOrEmpty(chosen.AudioCodecName) ? Loc.T("аудио", "audio") : chosen.AudioCodecName;
            if (chosen.Abr > 0)
                audio += " " + ValueFormat.BigNumber(Math.Round(chosen.Abr)) + Loc.T(" кбит/с", " kbps");
            if (!string.IsNullOrEmpty(chosen.Language))
                audio += " (" + chosen.Language.ToUpperInvariant() + ")";
            return audio;
        }

        private string VideoContainerChoice()
        {
            if (_containerCombo.SelectedIndex == 1) return "mp4";
            if (_containerCombo.SelectedIndex == 2) return "mkv";
            return "auto";
        }

        private string AudioContainerChoice()
        {
            return _containerCombo.SelectedIndex == 1 ? "mp3" : "m4a";
        }

        private void ContainerCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_updatingOptions || _rebuildingInterface || _busy) return;
            if (_mode == DownloadModes.Audio)
                _containerAudioIndex = Math.Max(0, _containerCombo.SelectedIndex);
            else
                _containerVideoIndex = Math.Max(0, _containerCombo.SelectedIndex);
            UpdateSelectionHint();
            SaveSettings();
        }

        private async void DownloadButton_Click(object sender, EventArgs e)
        {
            if (_busy) return;
            QualityOption quality = _qualityCombo.SelectedItem as QualityOption;
            string mode = _mode;
            if (_info == null || (mode != DownloadModes.Audio && (quality == null || quality.Video == null)))
            {
                UpdateStatus(Loc.T("Сначала проверьте ссылку и выберите качество.",
                    "Check the link and choose a quality first."), StatusKind.Error);
                return;
            }
            if (!File.Exists(_ffmpegPath))
            {
                UpdateStatus(Loc.T("Не найден bin\\ffmpeg.exe — без него нельзя обработать видео или аудио.",
                    "bin\\ffmpeg.exe is missing; without it the video or audio cannot be processed."), StatusKind.Error);
                return;
            }

            string folder = (_folderBox.Text ?? "").Trim();
            if (folder.Length == 0) folder = _defaultFolder;
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception)
            {
                UpdateStatus(Loc.T("Не удалось создать папку для сохранения. Выберите другую папку.",
                    "Could not create the save folder. Choose another folder."), StatusKind.Error);
                return;
            }
            _folderBox.Text = folder;
            SaveSettings();

            string choice = mode == DownloadModes.Audio ? AudioContainerChoice() : VideoContainerChoice();
            string audioChoice = SelectedAudioKey();
            string tempDirectory = Path.Combine(Path.GetTempPath(), "YouTubeDownloader",
                "job-" + Guid.NewGuid().ToString("N"));
            string resultFile = Path.Combine(tempDirectory, "result.txt");
            string downloadUrl = !string.IsNullOrEmpty(_info.WebpageUrl) ? _info.WebpageUrl : _currentUrl;
            DownloadPlan plan;
            try
            {
                Directory.CreateDirectory(tempDirectory);
                plan = _service.CreateDownloadPlan(downloadUrl, quality, choice, audioChoice, mode,
                    _info.Formats, folder, tempDirectory, resultFile);
            }
            catch (Exception ex)
            {
                UpdateStatus(Loc.T("Не удалось подготовить загрузку: ", "Could not prepare the download: ") + ex.Message, StatusKind.Error);
                return;
            }

            QualityOption effective = plan.Quality ?? quality;
            _cts = new CancellationTokenSource();
            _resultLink.Visible = false;
            _showInFolderLink.Visible = false;
            _lastOutputFile = "";
            _downloadStage = 0;
            _lastPercent = -1;
            _lastProgressTick = 0;
            _downloadHasAudio = mode == DownloadModes.VideoAudio && effective != null &&
                                !effective.IsProgressive && effective.Audio != null;
            _videoWeight = 0.87;
            if (_downloadHasAudio && effective.Video.FileSize > 0 && effective.Audio.FileSize > 0)
            {
                double total = effective.Video.FileSize + effective.Audio.FileSize;
                double ratio = effective.Video.FileSize / total;
                _videoWeight = Math.Max(0.55, Math.Min(0.96, ratio));
            }

            _progress.Indeterminate = false;
            _progress.Value = 0;
            _speedLabel.Text = "";
            SetBusy(true, mode == DownloadModes.Audio
                ? Loc.T("Скачивание аудио…", "Downloading audio…")
                : Loc.T("Скачивание видео…", "Downloading video…"));
            AppendLog("");
            AppendLog("=== " + DateTime.Now.ToString("HH:mm:ss") + Loc.T("  Скачивание ===", "  Download ==="));
            AppendLog(Loc.T("Режим: ", "Mode: ") + ModeDisplayName(mode));
            if (mode == DownloadModes.Audio)
                AppendLog(Loc.T("Аудио: ", "Audio: ") + AudioDescription(audioChoice));
            else
                AppendLog(Loc.T("Качество: ", "Quality: ") + quality.ShortName + " (" + quality.Video.VideoCodecName +
                          (mode == DownloadModes.Video
                              ? Loc.T(", без звука", ", no audio")
                              : ", " + (effective.Audio != null ? effective.Audio.AudioCodecName : Loc.T("встроенное аудио", "built-in audio"))) + ")");
            if (mode != DownloadModes.Video && audioChoice.StartsWith("lang:", StringComparison.OrdinalIgnoreCase) &&
                effective.Audio != null && !string.IsNullOrEmpty(effective.Audio.Language))
                AppendLog(Loc.T("Язык озвучки: ", "Audio language: ") + effective.Audio.Language.ToUpperInvariant());
            AppendLog(Loc.T("Контейнер: ", "Container: ") + plan.Container.ToUpperInvariant());
            AppendLog(Loc.T("Папка: ", "Folder: ") + folder);
            AppendLog(Loc.T("Формат: ", "Format: ") + plan.FormatSelector);

            DateTime startedAt = DateTime.Now.AddSeconds(-2);
            try
            {
                ProcessOutput result = await _service.DownloadAsync(plan,
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                            AppendLog("[yt-dlp] " + line.Trim());
                    },
                    HandleProgressLine,
                    delegate(string line) { AppendLog(line); },
                    _cts.Token);

                if (result.WasCancelled)
                {
                    UpdateStatus(Loc.T("Скачивание отменено.", "Download cancelled."), StatusKind.Muted);
                    _progress.Value = 0;
                    _speedLabel.Text = "";
                    return;
                }

                if (result.ExitCode != 0)
                {
                    string friendly = FriendlyError(result, false);
                    AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + friendly);
                    UpdateStatus(friendly, StatusKind.Error);
                    _progress.Value = 0;
                    _speedLabel.Text = "";
                    if (ShouldOfferBrowserLogin(result) && OfferBrowserLogin())
                    {
                        BeginInvoke((MethodInvoker)delegate { DownloadButton_Click(null, EventArgs.Empty); });
                    }
                    return;
                }

                string path = YtDlpService.ReadResultPath(resultFile);
                if (string.IsNullOrEmpty(path))
                    path = FindResultInOutput(result, plan, folder);
                if (string.IsNullOrEmpty(path))
                    path = FindNewFile(folder, startedAt);

                if (!string.IsNullOrEmpty(path) && File.Exists(path) && mode == DownloadModes.Video && plan.StripAudio)
                {
                    UpdateStatus(Loc.T("Убираю звуковую дорожку…", "Removing the audio track…"), StatusKind.Busy);
                    try
                    {
                        path = await RemoveAudioTrackAsync(path, tempDirectory, _cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        UpdateStatus(Loc.T("Скачивание отменено.", "Download cancelled."), StatusKind.Muted);
                        _progress.Value = 0;
                        _speedLabel.Text = "";
                        return;
                    }
                    catch (Exception ex)
                    {
                        AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + ex.Message);
                        UpdateStatus(Loc.T("Не удалось убрать звук из видео. Подробности в журнале.",
                            "Could not remove audio from the video. See the log for details."), StatusKind.Error);
                        _progress.Value = 0;
                        _speedLabel.Text = "";
                        return;
                    }
                }

                _progress.Value = 100;
                _speedLabel.Text = "";
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    _lastOutputFile = path;
                    _resultLink.Text = ResultLinkTextForMode();
                    _resultLink.Visible = true;
                    _showInFolderLink.Visible = true;
                    UpdateStatus(Loc.T("Готово: ", "Done: ") + Path.GetFileName(path), StatusKind.Success);
                    AppendLog(Loc.T("Готово. Файл сохранён: ", "Done. File saved: ") + path);
                    AddHistoryEntry(downloadUrl, quality, effective, plan, path);
                    try { SystemSounds.Asterisk.Play(); }
                    catch { }
                }
                else
                {
                    UpdateStatus(Loc.T("Скачивание завершено. Откройте папку, чтобы найти файл.",
                        "Download complete. Open the folder to find the file."), StatusKind.Success);
                    AppendLog(Loc.T("Готово. Имя итогового файла не удалось определить автоматически.",
                        "Done. The final file name could not be determined automatically."));
                    _showInFolderLink.Visible = false;
                }
            }
            catch (Exception ex)
            {
                AppendLog(Loc.T("ОШИБКА: ", "ERROR: ") + ex.Message);
                UpdateStatus(Loc.T("Ошибка загрузки. Подробности в журнале.",
                    "Download error. See the log for details."), StatusKind.Error);
                _progress.Value = 0;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, true);
                }
                catch { }
                SetBusy(false, null);
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private static string ModeDisplayName(string mode)
        {
            if (mode == DownloadModes.Audio) return Loc.T("только аудио", "audio only");
            if (mode == DownloadModes.Video) return Loc.T("только видео", "video only");
            return Loc.T("видео + аудио", "video + audio");
        }

        private async Task<string> RemoveAudioTrackAsync(string sourcePath, string tempDirectory, CancellationToken token)
        {
            string extension = Path.GetExtension(sourcePath);
            if (string.IsNullOrEmpty(extension)) extension = ".mp4";
            string outputPath = Path.Combine(tempDirectory, "video-only" + extension);
            string arguments = "-hide_banner -loglevel error -y -i " + ProcessRunner.Quote(sourcePath) +
                               " -map 0:v:0 -c copy -an " + ProcessRunner.Quote(outputPath);
            ProcessOutput result = await ProcessRunner.RunAsync(_ffmpegPath, arguments, null,
                delegate(string line)
                {
                    if (!string.IsNullOrWhiteSpace(line)) AppendLog("[ffmpeg] " + line.Trim());
                }, token);
            if (result.WasCancelled) throw new OperationCanceledException();
            if (result.ExitCode != 0 || !File.Exists(outputPath))
            {
                string detail = LastMeaningfulError(result.StandardError);
                if (detail.Length > 160) detail = detail.Substring(0, 157) + "…";
                throw new AppException(string.IsNullOrEmpty(detail)
                    ? Loc.T("ffmpeg не смог убрать звуковую дорожку.", "ffmpeg could not remove the audio track.")
                    : detail);
            }
            File.Delete(sourcePath);
            File.Move(outputPath, sourcePath);
            return sourcePath;
        }

        private void HandleProgressLine(string line)
        {
            string[] parts = line.Split('|');
            if (parts.Length < 6) return;
            string percentText = (parts[1] ?? "").Trim().Replace("%", "").Trim();
            double percent;
            if (!double.TryParse(percentText, NumberStyles.Float, CultureInfo.InvariantCulture, out percent))
                return;
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;

            string speed = CleanSpeedText(parts[2]);
            string eta = (parts[3] ?? "").Trim();
            if (eta == "NA" || eta == "N/A") eta = "";

            if (_downloadHasAudio && _downloadStage == 0 && _lastPercent >= 0 && percent < _lastPercent - 6)
                _downloadStage = 1;
            _lastPercent = percent;

            double overall;
            if (_downloadHasAudio)
            {
                if (_downloadStage == 0) overall = percent * _videoWeight;
                else overall = _videoWeight * 100.0 + percent * (1.0 - _videoWeight);
            }
            else
            {
                overall = percent;
            }
            if (overall > 99.0 && percent < 100.0) overall = 99.0;

            int percentInteger = (int)Math.Round(overall);
            string stageText = _downloadStage == 1 || _mode == DownloadModes.Audio
                ? Loc.T("Скачивание аудио", "Downloading audio")
                : Loc.T("Скачивание видео", "Downloading video");
            if (percent >= 99.5)
            {
                if (_mode == DownloadModes.Audio)
                    stageText = Loc.T("Сохраняю аудио", "Saving audio");
                else if (_mode == DownloadModes.Video)
                    stageText = Loc.T("Сохраняю видео", "Saving video");
                else
                    stageText = Loc.T("Склеиваю видео и аудио", "Combining video and audio");
            }
            string speedLine = speed;
            if (!string.IsNullOrEmpty(eta))
                speedLine += (speedLine.Length > 0 ? "  •  " : "") + Loc.T("осталось ", "remaining ") + eta;

            int now = Environment.TickCount;
            if (now - _lastProgressTick < 110 && percent < 99.5) return;
            _lastProgressTick = now;

            try
            {
                if (IsDisposed || _closing) return;
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed) return;
                    _progress.Value = percentInteger;
                    _speedLabel.Text = speedLine;
                    if (percent >= 99.5)
                        UpdateStatus(stageText + "…", StatusKind.Busy);
                    else
                        UpdateStatus(stageText + "… " + percentInteger + "%", StatusKind.Busy);
                }));
            }
            catch { }
        }

        private static string CleanSpeedText(string value)
        {
            string s = (value ?? "").Trim();
            if (s == "NA" || s == "N/A" || s == "Unknown") return "";
            if (Loc.IsEnglish)
                return s.Replace("GiB/s", "GB/s").Replace("MiB/s", "MB/s").Replace("KiB/s", "KB/s");
            s = s.Replace("GiB/s", "ГБ/с").Replace("MiB/s", "МБ/с")
                 .Replace("KiB/s", "КБ/с").Replace("B/s", "Б/с");
            return s;
        }

        private void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _checkButton.Enabled = !busy && _depsOk;
            _pasteButton.Enabled = !busy;
            _urlBox.ReadOnly = busy;
            _urlBox.BackColor = Color.White;
            _modeCombo.Enabled = !busy;
            _containerCombo.Enabled = !busy;
            _qualityCombo.Enabled = !busy && _info != null && _mode != DownloadModes.Audio;
            _audioCombo.Enabled = !busy && _info != null && _audioCombo.Visible;
            _folderBox.ReadOnly = busy;
            _folderBox.BackColor = Color.White;
            _browseButton.Enabled = !busy;
            _downloadButton.Enabled = !busy && _info != null && _depsOk;
            _cancelButton.Enabled = busy;
            _updateLink.Enabled = !busy;
            _languageLink.Enabled = !busy;
            if (status != null) UpdateStatus(status, StatusKind.Busy);
        }

        private void UpdateStatus(string text, StatusKind kind)
        {
            _statusLabel.Text = text;
            switch (kind)
            {
                case StatusKind.Error: _statusLabel.ForeColor = Color.FromArgb(185, 28, 28); break;
                case StatusKind.Success: _statusLabel.ForeColor = Success; break;
                case StatusKind.Busy: _statusLabel.ForeColor = Ink; break;
                default: _statusLabel.ForeColor = Muted; break;
            }
            _toolTip.SetToolTip(_statusLabel, text);
        }

        private void CancelButton_Click(object sender, EventArgs e)
        {
            if (_cts == null || !_busy) return;
            UpdateStatus(Loc.T("Отмена…", "Cancelling…"), StatusKind.Busy);
            _cancelButton.Enabled = false;
            try { _cts.Cancel(); }
            catch { }
        }

        private void BrowseButton_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = Loc.T("Выберите папку для сохранения", "Choose a folder to save downloads");
                dialog.ShowNewFolderButton = true;
                string current = (_folderBox.Text ?? "").Trim();
                if (Directory.Exists(current)) dialog.SelectedPath = current;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _folderBox.Text = dialog.SelectedPath;
                    SaveSettings();
                }
            }
        }

        private void OpenFolderButton_Click(object sender, EventArgs e)
        {
            string folder = (_folderBox.Text ?? "").Trim();
            if (folder.Length == 0) folder = _defaultFolder;
            if (!Directory.Exists(folder))
            {
                try { Directory.CreateDirectory(folder); }
                catch
                {
                    UpdateStatus(Loc.T("Папка не существует и не может быть создана.", "The folder does not exist and could not be created."), StatusKind.Error);
                    return;
                }
            }
            OpenFolder(folder);
        }

        private async void UpdateLink_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (_busy) return;
            DialogResult confirm = MessageBox.Show(this,
                Loc.T("Скачать последнюю версию yt-dlp? Это помогает, когда YouTube меняет защиту.\n\n" +
                    "Требуется подключение к интернету.",
                    "Download the latest yt-dlp version? This helps when YouTube changes its protection.\n\n" +
                    "An internet connection is required."),
                Loc.T("Обновление yt-dlp", "Update yt-dlp"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            _cts = new CancellationTokenSource();
            _progress.Indeterminate = true;
            _progress.Value = 0;
            SetBusy(true, Loc.T("Обновляю yt-dlp…", "Updating yt-dlp…"));
            AppendLog("");
            AppendLog("=== " + DateTime.Now.ToString("HH:mm:ss") + Loc.T("  Обновление yt-dlp ===", "  Update yt-dlp ==="));
            try
            {
                ProcessOutput result = await ProcessRunner.RunAsync(_ytDlpPath, "-U",
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line)) AppendLog("[yt-dlp] " + line.Trim());
                    },
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line)) AppendLog("[yt-dlp] " + line.Trim());
                    }, _cts.Token);

                if (result.WasCancelled)
                {
                    UpdateStatus(Loc.T("Обновление отменено.", "Update cancelled."), StatusKind.Muted);
                }
                else if (result.ExitCode == 0)
                {
                    UpdateStatus(Loc.T("yt-dlp обновлён.", "yt-dlp updated."), StatusKind.Success);
                    await LoadVersionAsync();
                }
                else
                {
                    UpdateStatus(Loc.T("Не удалось обновить yt-dlp. Подробности в журнале.",
                        "Could not update yt-dlp. See the log for details."), StatusKind.Error);
                    AppendLog(Loc.T("ОШИБКА обновления: ", "UPDATE ERROR: ") + FriendlyError(result, false));
                }
            }
            catch (Exception ex)
            {
                AppendLog(Loc.T("ОШИБКА обновления: ", "UPDATE ERROR: ") + ex.Message);
                UpdateStatus(Loc.T("Не удалось обновить yt-dlp. Подробности в журнале.",
                    "Could not update yt-dlp. See the log for details."), StatusKind.Error);
            }
            finally
            {
                _progress.Indeterminate = false;
                SetBusy(false, null);
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private string FriendlyError(ProcessOutput result, bool metadata)
        {
            string combined = ((result.StandardError ?? "") + "\n" + (result.StandardOutput ?? "")).ToLowerInvariant();
            string prefix = metadata
                ? Loc.T("Не удалось получить информацию: ", "Could not fetch information: ")
                : Loc.T("Не удалось скачать: ", "Could not download: ");

            if (combined.Contains("sign in to confirm") || combined.Contains("not a bot"))
                return Loc.T("YouTube просит подтвердить, что вы не робот. Войдите в YouTube в браузере, выберите его в «Вход» внизу окна и повторите.",
                    "YouTube is asking you to confirm that you are not a bot. Sign in to YouTube in a browser, choose it under “Sign-in” at the bottom, and try again.");
            if (combined.Contains("failed to decrypt"))
                return Loc.T("Браузер зашифровал cookies, прочитать их не получилось. Выберите Firefox в «Вход» или экспортируйте cookies.txt.",
                    "The browser encrypted its cookies and they could not be read. Choose Firefox under “Sign-in” or export cookies.txt.");
            if (combined.Contains("could not copy") && combined.Contains("cookie"))
                return Loc.T("Не удалось прочитать cookies: база занята запущенным браузером. Закройте его или выберите другой в «Вход».",
                    "Could not read cookies: the database is in use by a running browser. Close it or choose another browser under “Sign-in”.");
            if (combined.Contains("could not find") && combined.Contains("cookies"))
                return Loc.T("Не найден профиль браузера с cookies. Войдите в YouTube в браузере или выберите другой источник в «Вход».",
                    "No browser profile with cookies was found. Sign in to YouTube in a browser or choose another source under “Sign-in”.");
            if (combined.Contains("private video"))
                return Loc.T("Это приватное видео — доступ к нему закрыт.", "This is a private video; access is restricted.");
            if (combined.Contains("age-restricted") || combined.Contains("age restricted") ||
                combined.Contains("confirm your age"))
                return Loc.T("Видео с возрастным ограничением. Войдите в YouTube в браузере (ссылка «Вход» внизу окна) и повторите.",
                    "This is an age-restricted video. Sign in to YouTube in a browser (the “Sign-in” link at the bottom) and try again.");
            if (combined.Contains("not available in your country") || combined.Contains("geo restricted"))
                return Loc.T("Видео недоступно в вашем регионе.", "This video is not available in your region.");
            if (combined.Contains("video unavailable") || combined.Contains("this video is unavailable"))
                return Loc.T("Видео недоступно: удалено, скрыто или защищено.", "The video is unavailable: it was removed, hidden, or restricted.");
            if (combined.Contains("requested format is not available"))
                return Loc.T("Выбранное качество больше недоступно. Проверьте ссылку заново.",
                    "The selected quality is no longer available. Check the link again.");
            if (combined.Contains("no space left") || combined.Contains("not enough space"))
                return Loc.T("На диске недостаточно места.", "There is not enough free disk space.");
            if (combined.Contains("http error 403"))
                return Loc.T("YouTube отклонил запрос (403). Обновите yt-dlp и попробуйте снова.",
                    "YouTube rejected the request (403). Update yt-dlp and try again.");
            if (combined.Contains("ffmpeg") &&
                (combined.Contains("not found") || combined.Contains("is not installed")))
                return Loc.T("Не найден ffmpeg для обработки файлов. Проверьте папку bin.",
                    "ffmpeg was not found. Check the bin folder.");
            if (combined.Contains("unable to download") && combined.Contains("webpage"))
                return Loc.T("Не удалось открыть страницу видео. Проверьте ссылку и интернет.",
                    "Could not open the video page. Check the link and your internet connection.");

            string last = LastMeaningfulError(result.StandardError);
            if (!string.IsNullOrEmpty(last))
            {
                if (last.Length > 150) last = last.Substring(0, 147) + "…";
                return prefix + last;
            }
            return prefix + Loc.T("подробности в журнале.", "see the log for details.");
        }

        private static string LastMeaningfulError(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr)) return "";
            string[] lines = stderr.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                    line = line.Substring(6).Trim();
                if (line.Length > 0) return line;
            }
            return "";
        }

        private static string FindResultInOutput(ProcessOutput result, DownloadPlan plan, string folder)
        {
            string text = (result.StandardOutput ?? "") + "\n" + (result.StandardError ?? "");
            MatchCollection mergers = Regex.Matches(text, "\\[Merger\\] Merging formats into \"([^\"]+)\"");
            if (mergers.Count > 0)
            {
                string path = mergers[mergers.Count - 1].Groups[1].Value;
                if (File.Exists(path)) return path;
            }
            Match already = Regex.Match(text, "\\[download\\]\\s+(.+?)\\s+has already been downloaded");
            if (already.Success)
            {
                string path = already.Groups[1].Value.Trim();
                if (File.Exists(path)) return path;
            }
            if (plan.Mode == DownloadModes.Video ||
                (plan.Quality != null && (plan.Quality.IsProgressive || plan.Quality.Audio == null)))
            {
                MatchCollection destinations = Regex.Matches(text, "\\[download\\] Destination:\\s*(.+)");
                if (destinations.Count > 0)
                {
                    string path = destinations[destinations.Count - 1].Groups[1].Value.Trim();
                    if (File.Exists(path)) return path;
                }
            }
            return "";
        }

        private static string FindNewFile(string folder, DateTime since)
        {
            try
            {
                if (!Directory.Exists(folder)) return "";
                List<string> files = new List<string>();
                foreach (string path in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".mp4" && ext != ".mkv" && ext != ".webm" && ext != ".mov" &&
                        ext != ".m4a" && ext != ".mp3" && ext != ".opus" && ext != ".ogg" && ext != ".wav") continue;
                    if (File.GetLastWriteTime(path) < since) continue;
                    files.Add(path);
                }
                if (files.Count == 0) return "";
                return files.OrderByDescending(delegate(string p) { return File.GetLastWriteTime(p); }).First();
            }
            catch
            {
                return "";
            }
        }

        private static bool TryNormalizeYouTubeUrl(string input, out string url, out string error)
        {
            url = (input ?? "").Trim();
            error = "";
            if (url.Length == 0)
            {
                error = Loc.T("Вставьте ссылку на видео YouTube.", "Paste a YouTube video link.");
                return false;
            }
            int newline = url.IndexOfAny(new char[] { '\r', '\n' });
            if (newline >= 0) url = url.Substring(0, newline).Trim();
            if (!url.Contains("://")) url = "https://" + url;

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                error = Loc.T("Ссылка выглядит некорректной. Пример: https://www.youtube.com/watch?v=…",
                    "The link looks invalid. Example: https://www.youtube.com/watch?v=…");
                return false;
            }
            string host = uri.Host.ToLowerInvariant();
            bool ok = host == "youtube.com" || host.EndsWith(".youtube.com") ||
                      host == "youtu.be" || host == "youtube-nocookie.com" ||
                      host.EndsWith(".youtube-nocookie.com");
            if (!ok)
            {
                error = Loc.T("Поддерживаются только ссылки YouTube (youtube.com или youtu.be).",
                    "Only YouTube links are supported (youtube.com or youtu.be).");
                return false;
            }
            url = uri.AbsoluteUri;
            return true;
        }

        private static string Plural(int n, string one, string few, string many)
        {
            int mod100 = Math.Abs(n) % 100;
            if (mod100 >= 11 && mod100 <= 14) return many;
            int mod10 = mod100 % 10;
            if (mod10 == 1) return one;
            if (mod10 >= 2 && mod10 <= 4) return few;
            return many;
        }

        private void AppendLog(string text)
        {
            if (string.IsNullOrEmpty(text) || _logBox == null) return;
            if (text.IndexOf("Unknown codec iamf", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (IsDisposed || _closing) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(AppendLog), new object[] { text }); }
                catch { }
                return;
            }
            string line = text.Replace("\r", "").TrimEnd();
            if (line.Length == 0) return;
            try
            {
                _logBox.AppendText(line + Environment.NewLine);
                if (_logBox.TextLength > 60000)
                {
                    string all = _logBox.Text;
                    _logBox.Text = all.Substring(all.Length - 42000);
                }
                _logBox.SelectionStart = _logBox.TextLength;
                _logBox.ScrollToCaret();
            }
            catch { }
        }

        private string FindCookiesFile()
        {
            List<string> candidates = new List<string>();
            candidates.Add(Path.Combine(_baseDirectory, "cookies.txt"));
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "YouTubeDownloader", "cookies.txt"));
            foreach (string path in candidates)
                if (File.Exists(path)) return path;
            return "";
        }

        private void CreateService()
        {
            _service = new YtDlpService(_ytDlpPath, _ffmpegDirectory, BuildCookieAttempts());
        }

        /// <summary>
        /// Источники cookies в порядке попыток. В режиме «авто» сначала используется
        /// cookies.txt (если он есть), затем профили браузеров — от Firefox к Chromium.
        /// </summary>
        private List<CookieAttempt> BuildCookieAttempts()
        {
            List<CookieAttempt> attempts = new List<CookieAttempt>();
            string cookiesFile = FindCookiesFile();

            if (_cookieMode == "none") return attempts;

            if (_cookieMode == "file")
            {
                if (!string.IsNullOrEmpty(cookiesFile)) attempts.Add(CookieAttempt.FromFile(cookiesFile));
                return attempts;
            }

            if (_cookieMode == "auto")
            {
                if (!string.IsNullOrEmpty(cookiesFile)) attempts.Add(CookieAttempt.FromFile(cookiesFile));
                foreach (BrowserCookies browser in BrowserCookies.Detect())
                    attempts.Add(browser.ToAttempt());
                return attempts;
            }

            foreach (BrowserCookies browser in BrowserCookies.Detect())
                if (string.Equals(browser.Id, _cookieMode, StringComparison.OrdinalIgnoreCase))
                    attempts.Add(browser.ToAttempt());
            return attempts;
        }

        private void UpdateCookieLink()
        {
            if (_loginLink == null) return;
            string text;
            switch (_cookieMode)
            {
                case "none": text = Loc.T("выкл", "off"); break;
                case "file": text = "cookies.txt"; break;
                case "auto": text = Loc.T("авто", "auto"); break;
                default: text = BrowserCookies.DisplayName(_cookieMode); break;
            }
            _loginLink.Text = Loc.T("Вход: ", "Sign-in: ") + text + " ▾";
            _toolTip.SetToolTip(_loginLink,
                Loc.T("Откуда брать cookies. Войдите в YouTube в браузере — приложение подхватит сессию " +
                    "и снимет проверку «вы не робот» без ожидания.",
                    "Where to take cookies from. Sign in to YouTube in a browser and the app will use that session " +
                    "to pass the “not a bot” check without waiting."));
        }

        private void ShowCookieMenu()
        {
            if (_busy) return;

            if (_cookieMenu != null)
            {
                _cookieMenu.Dispose();
                _cookieMenu = null;
            }

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = _fontSmall;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;

            ToolStripMenuItem hint = new ToolStripMenuItem(Loc.T("Войдите в YouTube в браузере —", "Sign in to YouTube in a browser —"));
            hint.Enabled = false;
            menu.Items.Add(hint);
            ToolStripMenuItem hint2 = new ToolStripMenuItem(Loc.T("приложение возьмёт сессию оттуда.", "the app will use that session."));
            hint2.Enabled = false;
            menu.Items.Add(hint2);

            ToolStripMenuItem open = new ToolStripMenuItem(Loc.T("Открыть youtube.com для входа", "Open youtube.com to sign in"));
            open.Click += delegate { OpenUrl("https://www.youtube.com/"); };
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());

            AddCookieModeItem(menu, "auto", Loc.T("Авто: cookies.txt, затем браузеры", "Auto: cookies.txt, then browsers"));

            List<BrowserCookies> detected = BrowserCookies.Detect();
            foreach (string id in BrowserCookies.Order)
            {
                bool found = false;
                foreach (BrowserCookies browser in detected)
                    if (string.Equals(browser.Id, id, StringComparison.OrdinalIgnoreCase)) found = true;

                string name = BrowserCookies.DisplayName(id);
                string mode = id;
                ToolStripMenuItem item = new ToolStripMenuItem(found ? name : name + Loc.T(" (не найден)", " (not found)"));
                item.Enabled = found;
                item.Checked = string.Equals(_cookieMode, id, StringComparison.OrdinalIgnoreCase);
                item.Click += delegate { SetCookieMode(mode); };
                menu.Items.Add(item);
            }

            AddCookieModeItem(menu, "file",
                string.IsNullOrEmpty(FindCookiesFile())
                    ? Loc.T("Только cookies.txt (файл не найден)", "cookies.txt only (file not found)")
                    : Loc.T("Только cookies.txt", "cookies.txt only"));
            AddCookieModeItem(menu, "none", Loc.T("Не использовать cookies", "Do not use cookies"));
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem folder = new ToolStripMenuItem(Loc.T("Открыть папку настроек", "Open settings folder"));
            folder.Click += delegate { OpenFolder(Path.GetDirectoryName(_settingsPath)); };
            menu.Items.Add(folder);

            _cookieMenu = menu;
            menu.Show(_loginLink, new Point(0, _loginLink.Height));
        }

        private void AddCookieModeItem(ContextMenuStrip menu, string mode, string text)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Checked = string.Equals(_cookieMode, mode, StringComparison.OrdinalIgnoreCase);
            item.Click += delegate { SetCookieMode(mode); };
            menu.Items.Add(item);
        }

        private void SetCookieMode(string mode)
        {
            bool changed = !string.Equals(_cookieMode, mode, StringComparison.OrdinalIgnoreCase);
            _cookieMode = mode;
            CreateService();
            UpdateCookieLink();
            SaveSettings();
            AppendLog(CookieStatusText());
            if (_cookieMode == "file" && string.IsNullOrEmpty(FindCookiesFile()))
                UpdateStatus(Loc.T("Файл cookies.txt не найден. Положите его рядом с программой или в %APPDATA%\\YouTubeDownloader.",
                    "cookies.txt was not found. Put it next to the app or in %APPDATA%\\YouTubeDownloader."),
                    StatusKind.Muted);
            else if (changed)
                UpdateStatus(Loc.T("Источник cookies: ", "Cookie source: ") + _service.CookieSummary + ".", StatusKind.Muted);
        }

        /// <summary>
        /// Понятная запись в журнале: видно и выбранный режим, и что реально будет использовано.
        /// Иначе «Только cookies.txt» без файла и «Не использовать cookies» выглядят одинаково.
        /// </summary>
        private string CookieStatusText()
        {
            if (_service.HasCookieSources)
                return Loc.T("Вход: ", "Sign-in: ") + _service.CookieSummary + ".";

            switch (_cookieMode)
            {
                case "none":
                    return Loc.T("Вход: выкл — cookies не используются.", "Sign-in: off; cookies are not used.");
                case "file":
                    return Loc.T("Вход: без cookies — cookies.txt не найден (это необязательный файл).",
                        "Sign-in: no cookies; cookies.txt was not found (it is optional).");
                case "auto":
                    return Loc.T("Вход: без cookies — браузеры с cookies не найдены.", "Sign-in: no cookies; no browsers with cookies were found.");
                default:
                    return Loc.T("Вход: без cookies — ", "Sign-in: no cookies; ") + BrowserCookies.DisplayName(_cookieMode) +
                           Loc.T(" не найден.", " not found.");
            }
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex)
            {
                UpdateStatus(Loc.T("Не удалось открыть браузер: ", "Could not open the browser: ") + ex.Message, StatusKind.Error);
            }
        }

        /// <summary>
        /// Предлагать переход на «Авто» есть смысл, только если cookies сейчас не использовались:
        /// если «Авто» уже пробовало все источники, повторять предложение бессмысленно.
        /// </summary>
        private bool ShouldOfferBrowserLogin(ProcessOutput result)
        {
            return _cookieMode != "auto" && YtDlpService.RequiresSignIn(result);
        }

        private bool OfferBrowserLogin()
        {
            DialogResult answer = MessageBox.Show(this,
                Loc.T("YouTube просит подтвердить, что вы не робот (или требует вход в аккаунт).\n\n" +
                    "Включить вход через браузер — режим «Авто»? Приложение возьмёт cookies из браузера, " +
                    "где вы вошли в YouTube, и повторит попытку. Файл cookies.txt не нужен.",
                    "YouTube is asking you to confirm that you are not a bot (or requires an account sign-in).\n\n" +
                    "Enable browser sign-in (Auto mode)? The app will take cookies from the browser where you are " +
                    "signed in to YouTube and try again. A cookies.txt file is not needed."),
                Loc.T("YouTube требует вход", "YouTube requires sign-in"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return false;

            _cookieMode = "auto";
            CreateService();
            UpdateCookieLink();
            SaveSettings();
            AppendLog(CookieStatusText());
            return true;
        }

        private void LoadSettings()
        {
            _defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "YouTube");
            if (string.IsNullOrEmpty(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
                _defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "YouTube");

            string folder = _defaultFolder;
            int containerIndex = 0;
            int audioContainerIndex = 0;
            string mode = DownloadModes.VideoAudio;
            string language = "ru";
            try
            {
                if (File.Exists(_settingsPath))
                {
                    foreach (string raw in File.ReadAllLines(_settingsPath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string value = line.Substring(eq + 1).Trim();
                        if (key == "folder" && value.Length > 0) folder = value;
                        if (key == "container")
                        {
                            int parsed;
                            if (int.TryParse(value, out parsed) && parsed >= 0 && parsed <= 2) containerIndex = parsed;
                        }
                        if (key == "container_video")
                        {
                            int parsed;
                            if (int.TryParse(value, out parsed) && parsed >= 0 && parsed <= 2) containerIndex = parsed;
                        }
                        if (key == "container_audio")
                        {
                            int parsed;
                            if (int.TryParse(value, out parsed) && parsed >= 0 && parsed <= 1) audioContainerIndex = parsed;
                        }
                        if (key == "mode" && DownloadModes.IsValid(value)) mode = value;
                        if (key == "language" && (value == "ru" || value == "en")) language = value;
                        if (key == "width")
                        {
                            int parsed;
                            if (int.TryParse(value, out parsed) && parsed >= 640 && parsed <= 20000) _savedWidth = parsed;
                        }
                        if (key == "height")
                        {
                            int parsed;
                            if (int.TryParse(value, out parsed) && parsed >= 480 && parsed <= 20000) _savedHeight = parsed;
                        }
                        if (key == "maximized" && value == "1") _savedMaximized = true;
                        if (key == "cookies")
                        {
                            string cookieMode = value.ToLowerInvariant();
                            if (cookieMode == "auto" || cookieMode == "file" || cookieMode == "none" ||
                                cookieMode == "firefox" || cookieMode == "chrome" || cookieMode == "edge" ||
                                cookieMode == "opera" || cookieMode == "yandex")
                                _cookieMode = cookieMode;
                        }
                    }
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(folder) || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                folder = _defaultFolder;
            try { Directory.CreateDirectory(folder); }
            catch { folder = _defaultFolder; }
            _folderBox.Text = folder;
            _mode = mode;
            _containerVideoIndex = containerIndex;
            _containerAudioIndex = audioContainerIndex;
            _settingsLanguage = language;
            bool oldUpdating = _updatingOptions;
            _updatingOptions = true;
            try
            {
                _modeCombo.SelectedIndex = DownloadModes.Index(_mode);
                RefreshContainerCombo();
                PopulateQualityCombo(0);
            }
            finally { _updatingOptions = oldUpdating; }
            UpdateModeDependentUi();
            UpdateSelectionHint();
            UpdateCookieLink();
        }

        private void SaveSettings()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Size size = WindowState == FormWindowState.Normal ? ClientSize : _lastNormalSize;
                string content = "# Настройки YouTube Downloader\n" +
                                 "folder=" + (_folderBox.Text ?? "").Trim() + "\n" +
                                 "container=" + (_mode == DownloadModes.Audio ? _containerAudioIndex : _containerVideoIndex) + "\n" +
                                 "container_video=" + _containerVideoIndex + "\n" +
                                 "container_audio=" + _containerAudioIndex + "\n" +
                                 "mode=" + _mode + "\n" +
                                 "language=" + _language + "\n" +
                                 "cookies=" + _cookieMode + "\n" +
                                 "width=" + Math.Max(640, size.Width) + "\n" +
                                 "height=" + Math.Max(480, size.Height) + "\n" +
                                 "maximized=" + (WindowState == FormWindowState.Maximized ? "1" : "0") + "\n";
                File.WriteAllText(_settingsPath, content, new UTF8Encoding(false));
            }
            catch { }
        }

        private void OpenPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                UpdateStatus(Loc.T("Файл не найден. Возможно, он был перемещён.", "File not found. It may have been moved."), StatusKind.Error);
                return;
            }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex)
            {
                UpdateStatus(Loc.T("Не удалось открыть файл: ", "Could not open the file: ") + ex.Message, StatusKind.Error);
            }
        }

        private void ShowInFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                UpdateStatus(Loc.T("Файл не найден.", "File not found."), StatusKind.Error);
                return;
            }
            try { Process.Start("explorer.exe", "/select,\"" + path + "\""); }
            catch { }
        }

        private void OpenFolder(string folder)
        {
            try { Process.Start("explorer.exe", "\"" + folder + "\""); }
            catch (Exception ex)
            {
                UpdateStatus(Loc.T("Не удалось открыть папку: ", "Could not open the folder: ") + ex.Message, StatusKind.Error);
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_busy)
            {
                DialogResult result = MessageBox.Show(this,
                    Loc.T("Идёт загрузка. Отменить её и закрыть программу?", "A download is in progress. Cancel it and close the app?"),
                    Loc.T("Закрытие", "Close app"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
            _closing = true;
            if (_cts != null)
            {
                try { _cts.Cancel(); }
                catch { }
            }
            SaveSettings();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            try
            {
                IntPtr handle = box.Handle;
                SendMessage(handle, 0x1501, (IntPtr)1, text);
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_historyMenu != null) _historyMenu.Dispose();
                if (_cookieMenu != null) _cookieMenu.Dispose();
                _toolTip.Dispose();
                _font.Dispose();
                _fontSmall.Dispose();
                _fontMedium.Dispose();
                _fontTitle.Dispose();
                _fontHeader.Dispose();
                _fontButton.Dispose();
                _fontBigButton.Dispose();
                _fontLog.Dispose();
                _fontInput.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
