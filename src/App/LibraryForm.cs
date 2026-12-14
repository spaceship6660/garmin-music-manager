using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Diagnostics;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Scan;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.App
{
    public sealed class LibraryForm : Form
    {
        private enum LocalView { Recent, Songs, Albums, Artists, Playlists, Folders }
        private enum DeviceView { Tracks, Playlists, Duplicates, Orphans }

        private readonly LibraryStore _store;
        private LibraryIndex _index;
        private readonly AlbumArtCache _artCache;
        private LibraryList _list;
        private ItemList _deviceList;
        private Panel _listHost;

        private LocalView _view = LocalView.Songs;
        private DeviceView _deviceView = DeviceView.Tracks;
        private bool _watchMode;
        private DeviceSnapshot _deviceSnapshot;
        private bool _deviceBusy;
        private Task _staleDeviceScan;
        private DateTime _staleDeviceScanAt;
        private const int DeviceScanTimeoutSeconds = 180;
        // 取消/超时后给后台扫描的宽限时间：超过这个时间仍未停止，才认为是卡在 WPD COM 调用里。
        private const int ScanStopGraceSeconds = 6;
        // 遗留任务超过「扫描上限 + 该余量」仍未结束，视为僵尸线程，不再阻塞后续扫描。
        private const int StaleScanZombieGraceSeconds = 90;
        private PlaylistIndex _deviceIndex;
        private PlaylistInfo _devicePlaylistDetail;
        private string _detailType;
        private string _detailName;
        private string _detailArtist;
        private string _detailFolder;
        private string _search = "";
        private string _filter = "all";
        private string _group = "none";
        private bool _busy;
        private bool _deviceWriteOccurred;

        private Panel _topBar;
        private Panel _bodyPanel;
        private Label _title;
        private Label _subtitle;
        private TextBox _searchBox;
        private UiButton _backButton;
        private UiButton _addFolderButton;
        private UiButton _scanButton;
        private UiButton _removeFolderButton;
        private UiButton _importButton;
        private UiButton _importPlaylistButton;
        private UiButton _addPlaylistButton;
        private UiButton _deleteLocalButton;
        private UiButton _deviceDetailButton;
        private UiButton _deletePlaylistButton;
        private UiButton _undoDeleteButton;
        private UiButton _deviceTracksDeleteButton;
        private UiButton _ignoreDuplicatesButton;
        private UiButton _ignoredDuplicatesButton;
        private bool _showIgnoredDuplicates;
        private UiButton _folderRemoveButton;
        private UiButton _clearSelectionButton;
        private Label _selectionLabel;
        private StorageBar _deviceStorageBar;
        private Label _statusLabel;
        private Label _summaryLabel;
        private Label _countLabel;
        private FlowLayoutPanel _chips;
        private ComboBox _groupBox;
        private Panel _headerPanel;
        private Panel _searchPanel;
        private NavButton _watchTracks;
        private NavButton _watchPlaylists;
        private NavButton _watchDuplicates;
        private NavButton _watchOrphans;
        private UiButton _watchScanButton;
        private Label _watchStatusLabel;
        private SideProgressBar _watchProgressBar;
        private int _watchReadExpected;
        private int _watchReadCount;
        private DateTime _watchReadStarted;
        private bool _watchReadProgressActive;
        private UiButton _newPlaylistButton;
        private UiButton _syncPlaylistButton;
        private UiButton _playlistRemoveButton;
        private UiButton _playlistIndexButton;
        private UiButton _playlistDeleteButton;
        private LocalPlaylistSummary _playlistSummary;
        private string _detailPlaylistPath = "";
        private List<WplPlaylist> _wmpPlaylists = new List<WplPlaylist>();
        private Dictionary<string, string> _fallbackNames;
        private DateTime _fallbackNamesAt = DateTime.MinValue;
        private FileSystemWatcher _playlistWatcher;
        private System.Threading.Timer _playlistDebounce;
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private System.Threading.Timer _watchDebounce;
        private System.Windows.Forms.Timer _periodicScan;
        private bool _autoScanRunning;
        private DateTime _lastAutoScanUtc;
        private int _indexVersion;
        private UndoRecord _lastUndo;

        private NavButton _navRecent;
        private NavButton _navSongs;
        private NavButton _navAlbums;
        private NavButton _navArtists;
        private NavButton _navPlaylists;
        private NavButton _navFolders;

        private AppSettings _appSettings;
        private bool _settingsMode;
        private Panel _settingsPanel;
        private Panel _footerPanel;
        private NavButton _navSettings;
        private CheckBox _compareOrderCheck;
        private UiButton _compareButton;
        private string _watchCompareNote = "";
        private DateTime? _watchDataAt;
        private bool _deviceAutoReadRunning;
        private System.Windows.Forms.Timer _deviceChangeTimer;

        private const int WM_NCHITTEST = 0x84;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;
        private const int EM_SETCUEBANNER = 0x1501;
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVNODES_CHANGED = 0x0007;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

        private static readonly HashSet<string> AudioFileExtensions = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".m4a", ".mp4", ".m4b", ".aac", ".adts", ".wav", ".flac", ".ogg", ".wma"
        };

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessageCue(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public LibraryForm()
        {
            Text = "Garmin Music Library";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1360, 860);
            MinimumSize = new Size(1100, 700);
            BackColor = Theme.Canvas;
            ForeColor = Theme.Text;
            Padding = new Padding(2);
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            try { this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            _store = new LibraryStore();
            _index = _store.Load();
            _artCache = new AlbumArtCache();
            _appSettings = AppSettingsStore.Load();
            ReloadWmpPlaylists();
            StartPlaylistWatching();

            _deviceChangeTimer = new System.Windows.Forms.Timer();
            _deviceChangeTimer.Interval = 2500;
            _deviceChangeTimer.Tick += delegate
            {
                _deviceChangeTimer.Stop();
                Task ignored = CheckDevicePresenceAsync();
            };

            BuildUi();
            UpdateWindowRegion();

            Load += delegate
            {
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
                UpdateWindowRegion();
                ShowLocalView(LocalView.Songs);
                UpdateSummary();
                StartWatching();
                StartPeriodicScan();
                ScheduleAutoScan(1500);
                BeginInvoke(new Action(UpdateWindowRegion));
                Task startupCheck = CheckDevicePresenceAsync();
            };
            Shown += delegate { UpdateWindowRegion(); };
            Activated += delegate
            {
                if (DateTime.UtcNow - _lastAutoScanUtc > TimeSpan.FromSeconds(30))
                {
                    StartWatching();
                    ScheduleAutoScan(800);
                }
            };
            FormClosed += delegate
            {
                StopWatching();
                if (_playlistWatcher != null)
                {
                    _playlistWatcher.EnableRaisingEvents = false;
                    _playlistWatcher.Dispose();
                    _playlistWatcher = null;
                }
                if (_playlistDebounce != null)
                {
                    _playlistDebounce.Dispose();
                    _playlistDebounce = null;
                }
                if (_watchDebounce != null) { _watchDebounce.Dispose(); _watchDebounce = null; }
                if (_periodicScan != null) { _periodicScan.Stop(); _periodicScan.Dispose(); _periodicScan = null; }
                if (_deviceChangeTimer != null) { _deviceChangeTimer.Stop(); _deviceChangeTimer.Dispose(); _deviceChangeTimer = null; }
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (_busy)
                {
                    e.Cancel = true;
                    SetStatus("正在扫描音乐库，请稍候…");
                }
            };
            KeyDown += OnFormKeyDown;
            Resize += delegate { UpdateWindowRegion(); };
        }

        private void BuildUi()
        {
            _topBar = BuildTopBar();
            Panel body = new Panel();
            _bodyPanel = body;
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Canvas;

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 2;
            layout.RowCount = 1;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Panel sidebar = BuildSidebar();
            Panel content = BuildContent();
            sidebar.Dock = DockStyle.Fill;
            content.Dock = DockStyle.Fill;
            layout.Controls.Add(sidebar, 0, 0);
            layout.Controls.Add(content, 1, 0);
            body.Controls.Add(layout);

            Controls.Add(body);
            Controls.Add(_topBar);
            _topBar.Dock = DockStyle.Top;
        }

        private Panel BuildTopBar()
        {
            Panel bar = new Panel();
            bar.Height = 56;
            bar.BackColor = Theme.Surface;
            bar.MouseDown += DragWindow;
            bar.DoubleClick += delegate { ToggleMaximize(); };

            Panel mark = new Panel();
            mark.BackColor = Theme.Accent;
            mark.Location = new Point(20, 14);
            mark.Size = new Size(28, 28);
            if (Icon != null)
            {
                mark.BackgroundImage = Icon.ToBitmap();
                mark.BackgroundImageLayout = ImageLayout.Zoom;
                mark.BackColor = Color.Transparent;
            }
            bar.Controls.Add(mark);

            Label title = new Label();
            title.Text = "Garmin Music";
            title.ForeColor = Theme.Text;
            title.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            title.AutoSize = true;
            title.BackColor = Theme.Surface;
            title.Location = new Point(58, 7);
            title.MouseDown += DragWindow;
            title.DoubleClick += delegate { ToggleMaximize(); };
            bar.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "本地音乐库";
            sub.ForeColor = Theme.Fg4;
            sub.Font = Theme.Micro;
            sub.AutoSize = true;
            sub.BackColor = Theme.Surface;
            sub.Location = new Point(58, 29);
            sub.MouseDown += DragWindow;
            bar.Controls.Add(sub);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.Width = 158;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.BackColor = Theme.Surface;
            actions.Padding = new Padding(0, 11, 8, 0);
            bar.Controls.Add(actions);

            WindowButton close = MakeWindowButton(WindowButton.GlyphKind.Close);
            close.DangerHover = true;
            close.Click += delegate { Close(); };
            actions.Controls.Add(close);
            WindowButton maximize = MakeWindowButton(WindowButton.GlyphKind.Maximize);
            maximize.Click += delegate { ToggleMaximize(); };
            actions.Controls.Add(maximize);
            WindowButton minimize = MakeWindowButton(WindowButton.GlyphKind.Minimize);
            minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            actions.Controls.Add(minimize);

            Panel line = new Panel();
            line.Dock = DockStyle.Bottom;
            line.Height = 1;
            line.BackColor = Theme.Border;
            bar.Controls.Add(line);
            return bar;
        }

        private static WindowButton MakeWindowButton(WindowButton.GlyphKind glyph)
        {
            WindowButton button = new WindowButton();
            button.Glyph = glyph;
            button.Size = new Size(46, 34);
            button.Margin = new Padding(2, 0, 2, 0);
            return button;
        }

        private Panel BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.BackColor = Theme.Surface;
            sidebar.Padding = new Padding(16, 16, 16, 12);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = false;
            flow.BackColor = Theme.Surface;

            Label local = SectionLabel("本机音乐");
            flow.Controls.Add(local);
            _navRecent = MakeNav("最近添加", LocalView.Recent);
            _navSongs = MakeNav("歌曲", LocalView.Songs);
            _navAlbums = MakeNav("专辑", LocalView.Albums);
            _navArtists = MakeNav("艺人", LocalView.Artists);
            _navPlaylists = MakeNav("歌单", LocalView.Playlists);
            _navFolders = MakeNav("文件夹", LocalView.Folders);
            flow.Controls.Add(_navRecent);
            flow.Controls.Add(_navSongs);
            flow.Controls.Add(_navAlbums);
            flow.Controls.Add(_navArtists);
            flow.Controls.Add(_navPlaylists);
            flow.Controls.Add(_navFolders);

            Label watch = SectionLabel("手表");
            flow.Controls.Add(watch);
            _watchTracks = MakeWatchNav("全部曲目", DeviceView.Tracks);
            _watchPlaylists = MakeWatchNav("歌单", DeviceView.Playlists);
            _watchDuplicates = MakeWatchNav("重复曲目", DeviceView.Duplicates);
            _watchOrphans = MakeWatchNav("孤儿曲目", DeviceView.Orphans);
            flow.Controls.Add(_watchTracks);
            flow.Controls.Add(_watchPlaylists);
            flow.Controls.Add(_watchDuplicates);
            flow.Controls.Add(_watchOrphans);

            _watchScanButton = new UiButton();
            _watchScanButton.Text = "扫描手表";
            _watchScanButton.Ghost = true;
            _watchScanButton.Width = 176;
            _watchScanButton.Height = 26;
            _watchScanButton.Font = Theme.Small;
            _watchScanButton.ForeColor = Theme.Fg2;
            _watchScanButton.HoverColor = Theme.Selection;
            _watchScanButton.Margin = new Padding(4, 2, 0, 4);
            _watchScanButton.Click += async delegate
            {
                _deviceSnapshot = null;
                await ShowDeviceViewAsync(_deviceView);
            };
            flow.Controls.Add(_watchScanButton);

            _watchStatusLabel = new Label();
            _watchStatusLabel.Text = "手表未连接";
            _watchStatusLabel.ForeColor = Theme.Fg4;
            _watchStatusLabel.Font = Theme.Micro;
            _watchStatusLabel.AutoSize = false;
            _watchStatusLabel.BackColor = Theme.Surface;
            _watchStatusLabel.Width = 184;
            _watchStatusLabel.Height = 18;
            _watchStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _watchStatusLabel.Margin = new Padding(4, 0, 0, 4);
            flow.Controls.Add(_watchStatusLabel);

            _watchProgressBar = new SideProgressBar();
            _watchProgressBar.Width = 184;
            _watchProgressBar.Height = 6;
            _watchProgressBar.Margin = new Padding(4, 0, 0, 6);
            _watchProgressBar.Visible = false;
            flow.Controls.Add(_watchProgressBar);

            NavButton diagNav = new NavButton();
            diagNav.Title = "连接诊断";
            diagNav.Icon = NavIcon.None;
            diagNav.Width = 192;
            diagNav.Height = 38;
            diagNav.Margin = new Padding(0, 0, 0, 2);
            diagNav.Click += async delegate { await RunDiagnosticsAsync(); };
            flow.Controls.Add(diagNav);

            _navSettings = new NavButton();
            _navSettings.Title = "设置";
            _navSettings.Icon = NavIcon.None;
            _navSettings.Width = 192;
            _navSettings.Height = 38;
            _navSettings.Margin = new Padding(0, 2, 0, 2);
            _navSettings.Click += delegate { ShowSettingsView(); };
            flow.Controls.Add(_navSettings);

            sidebar.Controls.Add(flow);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 128;
            bottom.BackColor = Theme.Surface;

            _addFolderButton = new UiButton();
            _addFolderButton.Text = "＋ 添加文件夹";
            _addFolderButton.Primary = true;
            _addFolderButton.Width = 176;
            _addFolderButton.Height = 34;
            _addFolderButton.Location = new Point(8, 0);
            _addFolderButton.Click += delegate { AddFolder(); };
            bottom.Controls.Add(_addFolderButton);

            _scanButton = new UiButton();
            _scanButton.Text = "重新扫描音乐库";
            _scanButton.Ghost = true;
            _scanButton.Width = 176;
            _scanButton.Height = 32;
            _scanButton.Location = new Point(8, 40);
            _scanButton.Click += async delegate { await ScanLibraryAsync(); };
            bottom.Controls.Add(_scanButton);

            _summaryLabel = new Label();
            _summaryLabel.Text = "尚未扫描";
            _summaryLabel.ForeColor = Theme.Fg4;
            _summaryLabel.Font = Theme.Micro;
            _summaryLabel.AutoSize = false;
            _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            _summaryLabel.BackColor = Theme.Surface;
            _summaryLabel.Location = new Point(8, 82);
            _summaryLabel.Size = new Size(176, 18);
            bottom.Controls.Add(_summaryLabel);

            _statusLabel = new Label();
            _statusLabel.Text = "就绪";
            _statusLabel.ForeColor = Theme.Fg3;
            _statusLabel.Font = Theme.Micro;
            _statusLabel.AutoSize = false;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.BackColor = Theme.Surface;
            _statusLabel.Location = new Point(8, 102);
            _statusLabel.Size = new Size(176, 18);
            bottom.Controls.Add(_statusLabel);

            sidebar.Controls.Add(bottom);

            sidebar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border))
                {
                    e.Graphics.DrawLine(pen, 0, 0, 0, sidebar.Height - 1);
                    e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1,
                        sidebar.Height - 1);
                }
            };
            return sidebar;
        }

        private static Label SectionLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = Theme.Fg4;
            label.Font = Theme.MicroBold;
            label.AutoSize = false;
            label.BackColor = Theme.Surface;
            label.Width = 184;
            label.Height = 18;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Margin = new Padding(4, 10, 0, 6);
            return label;
        }

        private NavButton MakeNav(string title, LocalView view)
        {
            NavButton button = new NavButton();
            button.Title = title;
            button.Icon = NavIcon.None;
            button.Width = 192;
            button.Height = 38;
            button.Margin = new Padding(0, 0, 0, 2);
            button.Click += delegate { ShowLocalView(view); };
            return button;
        }

        private NavButton MakeWatchNav(string title, DeviceView view)
        {
            NavButton button = new NavButton();
            button.Title = title;
            button.Icon = NavIcon.None;
            button.Width = 192;
            button.Height = 38;
            button.Margin = new Padding(0, 0, 0, 2);
            button.Click += async delegate { await ShowDeviceViewAsync(view); };
            return button;
        }

        private void SetWatchNavSelected(DeviceView? view)
        {
            if (_watchTracks != null) _watchTracks.Selected = view == DeviceView.Tracks;
            if (_watchPlaylists != null) _watchPlaylists.Selected = view == DeviceView.Playlists;
            if (_watchDuplicates != null) _watchDuplicates.Selected = view == DeviceView.Duplicates;
            if (_watchOrphans != null) _watchOrphans.Selected = view == DeviceView.Orphans;
        }

        private void SetLocalNavSelected(bool selected)
        {
            if (!selected)
            {
                if (_navRecent != null) _navRecent.Selected = false;
                if (_navSongs != null) _navSongs.Selected = false;
                if (_navAlbums != null) _navAlbums.Selected = false;
                if (_navArtists != null) _navArtists.Selected = false;
                if (_navPlaylists != null) _navPlaylists.Selected = false;
                if (_navFolders != null) _navFolders.Selected = false;
            }
        }

        private Panel BuildContent()
        {
            Panel content = new Panel();
            content.BackColor = Theme.Canvas;
            content.Padding = new Padding(22, 14, 22, 12);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.BackColor = Theme.Canvas;
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));

            layout.Controls.Add(BuildHeader(), 0, 0);
            layout.Controls.Add(BuildToolbar(), 0, 1);
            layout.Controls.Add(BuildList(), 0, 2);
            layout.Controls.Add(BuildFooter(), 0, 3);
            content.Controls.Add(layout);
            return content;
        }

        private Panel BuildHeader()
        {
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Fill;
            _headerPanel.BackColor = Theme.Canvas;

            _backButton = new UiButton();
            _backButton.Text = "‹";
            _backButton.Ghost = true;
            _backButton.Width = 28;
            _backButton.Height = 26;
            _backButton.Font = Theme.Title;
            _backButton.ForeColor = Theme.Fg2;
            _backButton.HoverColor = Theme.Selection;
            _backButton.Location = new Point(0, 4);
            _backButton.Visible = false;
            _backButton.Click += delegate { GoBack(); };
            _headerPanel.Controls.Add(_backButton);

            _title = new Label();
            _title.Text = "歌曲";
            _title.ForeColor = Theme.Text;
            _title.Font = Theme.Heading;
            _title.AutoSize = true;
            _title.BackColor = Theme.Canvas;
            _title.Location = new Point(0, 0);
            _headerPanel.Controls.Add(_title);

            _subtitle = new Label();
            _subtitle.Text = "";
            _subtitle.ForeColor = Theme.Fg3;
            _subtitle.Font = Theme.Small;
            _subtitle.AutoSize = true;
            _subtitle.BackColor = Theme.Canvas;
            _subtitle.Location = new Point(1, 32);
            _headerPanel.Controls.Add(_subtitle);

            _searchPanel = new Panel();
            _searchPanel.Width = 320;
            _searchPanel.Height = 36;
            _searchPanel.BackColor = Theme.Canvas;
            _searchPanel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _searchPanel.Location = new Point(Math.Max(0, _headerPanel.Width - 320), 4);
            _searchPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, _searchPanel.Width - 1, _searchPanel.Height - 1);
                Theme.FillRound(e.Graphics, rect, 8, Theme.Surface);
                Theme.DrawRound(e.Graphics, rect, 8, Theme.Border, 1f);
            };
            _headerPanel.Resize += delegate
            {
                _searchPanel.Location = new Point(Math.Max(0, _headerPanel.Width - 320), 4);
            };

            _searchBox = new TextBox();
            _searchBox.BorderStyle = BorderStyle.None;
            _searchBox.BackColor = Theme.Surface;
            _searchBox.ForeColor = Theme.Text;
            _searchBox.Font = Theme.Body;
            _searchBox.Location = new Point(14, 8);
            _searchBox.Width = 290;
            _searchBox.HandleCreated += delegate
            {
                SendMessageCue(_searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1,
                    "搜索歌名、歌手、专辑、路径");
            };
            _searchBox.TextChanged += delegate
            {
                string value = _searchBox.Text.Trim();
                if (value == _search) return;
                _search = value;
                RenderList();
            };
            _searchPanel.Controls.Add(_searchBox);
            _headerPanel.Controls.Add(_searchPanel);
            return _headerPanel;
        }

        private Panel BuildToolbar()
        {
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = Theme.Canvas;

            _chips = new FlowLayoutPanel();
            _chips.Dock = DockStyle.Left;
            _chips.Width = 470;
            _chips.FlowDirection = FlowDirection.LeftToRight;
            _chips.WrapContents = false;
            _chips.BackColor = Theme.Canvas;
            toolbar.Controls.Add(_chips);

            _groupBox = new ComboBox();
            _groupBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _groupBox.Font = Theme.Small;
            _groupBox.Width = 130;
            _groupBox.Height = 24;
            _groupBox.Items.Add("不分组");
            _groupBox.Items.Add("按专辑分组");
            _groupBox.Items.Add("按艺人分组");
            _groupBox.Items.Add("按文件夹分组");
            _groupBox.SelectedIndex = 0;
            _groupBox.SelectedIndexChanged += delegate
            {
                _group = _groupBox.SelectedIndex == 1 ? "album"
                    : _groupBox.SelectedIndex == 2 ? "artist"
                    : _groupBox.SelectedIndex == 3 ? "folder" : "none";
                RenderList();
            };
            _groupBox.Location = new Point(476, 1);
            toolbar.Controls.Add(_groupBox);

            _removeFolderButton = new UiButton();
            _removeFolderButton.Text = "移出库";
            _removeFolderButton.Ghost = true;
            _removeFolderButton.Width = 70;
            _removeFolderButton.Height = 24;
            _removeFolderButton.Font = Theme.Small;
            _removeFolderButton.ForeColor = Theme.Danger;
            _removeFolderButton.HoverColor = Theme.AccentSoft;
            _removeFolderButton.Visible = false;
            _removeFolderButton.Click += delegate { RemoveCurrentFolder(); };
            toolbar.Controls.Add(_removeFolderButton);

            _importPlaylistButton = new UiButton();
            _importPlaylistButton.Text = "导入 M3U/M3U8…";
            _importPlaylistButton.Ghost = true;
            _importPlaylistButton.Width = 132;
            _importPlaylistButton.Height = 24;
            _importPlaylistButton.Font = Theme.Small;
            _importPlaylistButton.ForeColor = Theme.Fg2;
            _importPlaylistButton.HoverColor = Theme.Selection;
            _importPlaylistButton.Visible = false;
            _importPlaylistButton.Location = new Point(556, 1);
            _importPlaylistButton.Click += delegate { ImportPlaylistFile(); };
            toolbar.Controls.Add(_importPlaylistButton);

            _newPlaylistButton = new UiButton();
            _newPlaylistButton.Text = "新建歌单…";
            _newPlaylistButton.Ghost = true;
            _newPlaylistButton.Width = 96;
            _newPlaylistButton.Height = 24;
            _newPlaylistButton.Font = Theme.Small;
            _newPlaylistButton.ForeColor = Theme.Fg2;
            _newPlaylistButton.HoverColor = Theme.Selection;
            _newPlaylistButton.Visible = false;
            _newPlaylistButton.Location = new Point(694, 1);
            _newPlaylistButton.Click += delegate { CreatePlaylistFlow(); };
            toolbar.Controls.Add(_newPlaylistButton);

            _compareButton = new UiButton();
            _compareButton.Text = "对比手表";
            _compareButton.Ghost = true;
            _compareButton.Width = 96;
            _compareButton.Height = 24;
            _compareButton.Font = Theme.Small;
            _compareButton.ForeColor = Theme.Fg2;
            _compareButton.HoverColor = Theme.Selection;
            _compareButton.Visible = false;
            _compareButton.Location = new Point(448, 1);
            _compareButton.Click += delegate { RestartWatchCompare(); };
            toolbar.Controls.Add(_compareButton);

            _countLabel = new Label();
            _countLabel.Text = "";
            _countLabel.ForeColor = Theme.Fg3;
            _countLabel.Font = Theme.Small;
            _countLabel.AutoSize = false;
            _countLabel.TextAlign = ContentAlignment.MiddleRight;
            _countLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _countLabel.Location = new Point(Math.Max(0, toolbar.Width - 220), 3);
            _countLabel.Size = new Size(220, 22);
            toolbar.Resize += delegate
            {
                _countLabel.Location = new Point(Math.Max(0, toolbar.Width - 220), 3);
            };
            toolbar.Controls.Add(_countLabel);

            _ignoredDuplicatesButton = new UiButton();
            _ignoredDuplicatesButton.Text = "显示已忽略";
            _ignoredDuplicatesButton.Ghost = true;
            _ignoredDuplicatesButton.Width = 124;
            _ignoredDuplicatesButton.Height = 24;
            _ignoredDuplicatesButton.Font = Theme.Small;
            _ignoredDuplicatesButton.ForeColor = Theme.Fg2;
            _ignoredDuplicatesButton.HoverColor = Theme.Selection;
            _ignoredDuplicatesButton.Visible = false;
            _ignoredDuplicatesButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _ignoredDuplicatesButton.Location = new Point(
                Math.Max(0, toolbar.Width - 354), 1);
            _ignoredDuplicatesButton.Click += delegate
            {
                _showIgnoredDuplicates = !_showIgnoredDuplicates;
                RenderDeviceView();
            };
            toolbar.Controls.Add(_ignoredDuplicatesButton);
            toolbar.Resize += delegate
            {
                _ignoredDuplicatesButton.Location = new Point(
                    Math.Max(0, toolbar.Width - 354), 1);
            };

            BuildChips();
            return toolbar;
        }

        private void BuildChips()
        {
            _chips.Controls.Clear();
            AddChip("全部", "all");
            AddChip("正常", "ok");
            AddChip("缺失", "missing");
            AddChip("离线", "offline");
            AddChip("异常", "problem");
        }

        private void AddChip(string text, string filter)
        {
            UiButton chip = new UiButton();
            chip.Text = text;
            chip.Ghost = _filter != filter;
            chip.Primary = _filter == filter;
            chip.Width = 62;
            chip.Height = 24;
            chip.Font = Theme.Small;
            chip.Margin = new Padding(0, 1, 4, 0);
            chip.HoverColor = Theme.Selection;
            chip.Click += delegate
            {
                _filter = filter;
                BuildChips();
                RenderList();
            };
            _chips.Controls.Add(chip);
        }

        private Control BuildList()
        {
            _listHost = new Panel();
            _listHost.Dock = DockStyle.Fill;
            _listHost.BackColor = Theme.Canvas;

            _list = new LibraryList(_artCache);
            _list.Dock = DockStyle.Fill;
            _list.BackColor = Theme.Canvas;
            _list.EmptyTitle = "还没有音乐";
            _list.EmptySubtitle = "添加一个音乐文件夹开始";
            _list.SelectionChanged += delegate { UpdateFooter(); };
            _list.ItemActivated += OnItemActivated;

            _deviceList = new ItemList();
            _deviceList.Dock = DockStyle.Fill;
            _deviceList.BackColor = Theme.Canvas;
            _deviceList.Visible = false;
            _deviceList.EmptyTitle = "连接手表后开始扫描";
            _deviceList.EmptySubtitle = "保持手表解锁并连接 USB";
            _deviceList.SelectionChanged += delegate { UpdateFooter(); };
            _deviceList.ItemActivated += delegate(object sender, ListRowActivatedEventArgs e)
            {
                OpenDeviceDetail(e.Row.Tag);
            };

            _listHost.Controls.Add(_deviceList);
            _listHost.Controls.Add(_list);
            _settingsPanel = BuildSettingsPanel();
            _settingsPanel.Visible = false;
            _listHost.Controls.Add(_settingsPanel);
            return _listHost;
        }

        private Panel BuildSettingsPanel()
        {
            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Canvas;

            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Top;
            card.Height = 160;
            host.Controls.Add(card);

            Label heading = new Label();
            heading.Text = "歌单同步对比";
            heading.Font = Theme.BodyBold;
            heading.ForeColor = Theme.Text;
            heading.AutoSize = true;
            heading.BackColor = Theme.Surface;
            heading.Location = new Point(20, 16);
            card.Controls.Add(heading);

            _compareOrderCheck = new CheckBox();
            _compareOrderCheck.Text = "对比时忽略曲目顺序";
            _compareOrderCheck.Font = Theme.Body;
            _compareOrderCheck.ForeColor = Theme.Text;
            _compareOrderCheck.BackColor = Theme.Surface;
            _compareOrderCheck.AutoSize = true;
            _compareOrderCheck.Checked = _appSettings == null
                || !_appSettings.PlaylistCompareOrderSensitive;
            _compareOrderCheck.Location = new Point(20, 50);
            _compareOrderCheck.CheckedChanged += delegate
            {
                if (_appSettings == null) return;
                _appSettings.PlaylistCompareOrderSensitive = !_compareOrderCheck.Checked;
                try { AppSettingsStore.Save(_appSettings); }
                catch (Exception) { }
                if (!_watchMode && !_settingsMode && _view == LocalView.Playlists)
                    RenderList();
            };
            card.Controls.Add(_compareOrderCheck);

            Label desc = new Label();
            desc.Text = "勾选：只要曲目相同就显示绿条；取消：顺序也必须一致。";
            desc.Font = Theme.Small;
            desc.ForeColor = Theme.Fg4;
            desc.AutoSize = true;
            desc.BackColor = Theme.Surface;
            desc.Location = new Point(40, 76);
            card.Controls.Add(desc);

            Label legend = new Label();
            legend.Text = "绿条表示手表上的同名歌单与本地一致：再同步一次不会有任何变化。";
            legend.Font = Theme.Small;
            legend.ForeColor = Theme.Fg4;
            legend.AutoSize = true;
            legend.BackColor = Theme.Surface;
            legend.Location = new Point(20, 116);
            card.Controls.Add(legend);

            return host;
        }

        private Panel BuildFooter()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.Margin = new Padding(0);
            footer.BackColor = Theme.Surface;
            _footerPanel = footer;
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            _selectionLabel = new Label();
            _selectionLabel.Text = "未选择歌曲";
            _selectionLabel.ForeColor = Theme.Fg3;
            _selectionLabel.Font = Theme.Small;
            _selectionLabel.AutoSize = false;
            _selectionLabel.BackColor = Theme.Surface;
            _selectionLabel.Location = new Point(14, 13);
            _selectionLabel.Size = new Size(220, 20);
            footer.Controls.Add(_selectionLabel);

            _deviceStorageBar = new StorageBar();
            _deviceStorageBar.Dock = DockStyle.Right;
            _deviceStorageBar.Width = 330;
            _deviceStorageBar.SetMessage("等待手表");
            footer.Controls.Add(_deviceStorageBar);
            footer.Resize += delegate
            {
                _deviceStorageBar.Visible = footer.Width >= 1020;
            };

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.Width = 440;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.BackColor = Theme.Surface;
            actions.Padding = new Padding(0, 4, 12, 0);
            footer.Controls.Add(actions);

            _importButton = new UiButton();
            _importButton.Text = "导入到手表";
            _importButton.Primary = true;
            _importButton.Width = 110;
            _importButton.Height = 32;
            _importButton.Enabled = false;
            _importButton.Click += async delegate { await ImportSelectedAsync(); };
            actions.Controls.Add(_importButton);

            _addPlaylistButton = new UiButton();
            _addPlaylistButton.Text = "添加到歌单";
            _addPlaylistButton.Ghost = true;
            _addPlaylistButton.Width = 100;
            _addPlaylistButton.Height = 32;
            _addPlaylistButton.Enabled = false;
            _addPlaylistButton.ForeColor = Theme.Fg3;
            _addPlaylistButton.HoverColor = Theme.Selection;
            _addPlaylistButton.Click += delegate { AddSelectionToPlaylist(); };
            actions.Controls.Add(_addPlaylistButton);

            _deleteLocalButton = new UiButton();
            _deleteLocalButton.Text = "删除本地…";
            _deleteLocalButton.Ghost = true;
            _deleteLocalButton.Width = 100;
            _deleteLocalButton.Height = 32;
            _deleteLocalButton.Enabled = false;
            _deleteLocalButton.Visible = false;
            _deleteLocalButton.ForeColor = Theme.Danger;
            _deleteLocalButton.HoverColor = Theme.AccentSoft;
            _deleteLocalButton.Click += async delegate { await DeleteLocalSelectedAsync(); };
            actions.Controls.Add(_deleteLocalButton);

            _deviceDetailButton = new UiButton();
            _deviceDetailButton.Text = "查看详情";
            _deviceDetailButton.Ghost = true;
            _deviceDetailButton.Width = 96;
            _deviceDetailButton.Height = 32;
            _deviceDetailButton.Enabled = false;
            _deviceDetailButton.Visible = false;
            _deviceDetailButton.ForeColor = Theme.Fg2;
            _deviceDetailButton.HoverColor = Theme.Selection;
            _deviceDetailButton.Click += delegate
            {
                IList<ListRow> selected = _deviceList.SelectedItems;
                if (selected.Count == 1) OpenDeviceDetail(selected[0].Tag);
            };
            actions.Controls.Add(_deviceDetailButton);

            _ignoreDuplicatesButton = new UiButton();
            _ignoreDuplicatesButton.Text = "忽略选中";
            _ignoreDuplicatesButton.Ghost = true;
            _ignoreDuplicatesButton.Width = 96;
            _ignoreDuplicatesButton.Height = 32;
            _ignoreDuplicatesButton.Visible = false;
            _ignoreDuplicatesButton.ForeColor = Theme.Fg2;
            _ignoreDuplicatesButton.HoverColor = Theme.Selection;
            _ignoreDuplicatesButton.Click += delegate { IgnoreSelectedDuplicateGroups(); };
            actions.Controls.Add(_ignoreDuplicatesButton);

            _deletePlaylistButton = new UiButton();
            _deletePlaylistButton.Text = "删除歌单…";
            _deletePlaylistButton.Ghost = true;
            _deletePlaylistButton.Width = 100;
            _deletePlaylistButton.Height = 32;
            _deletePlaylistButton.Enabled = false;
            _deletePlaylistButton.Visible = false;
            _deletePlaylistButton.ForeColor = Theme.Danger;
            _deletePlaylistButton.HoverColor = Theme.AccentSoft;
            _deletePlaylistButton.Click += async delegate { await DeleteSelectedPlaylistAsync(); };
            actions.Controls.Add(_deletePlaylistButton);

            _undoDeleteButton = new UiButton();
            _undoDeleteButton.Text = "撤销上次删除";
            _undoDeleteButton.Ghost = true;
            _undoDeleteButton.Width = 110;
            _undoDeleteButton.Height = 32;
            _undoDeleteButton.Enabled = false;
            _undoDeleteButton.Visible = false;
            _undoDeleteButton.ForeColor = Theme.AccentDark;
            _undoDeleteButton.HoverColor = Theme.AccentSoft;
            _undoDeleteButton.Click += async delegate { await UndoLastDeleteAsync(_lastUndo); };
            actions.Controls.Add(_undoDeleteButton);

            _deviceTracksDeleteButton = new UiButton();
            _deviceTracksDeleteButton.Text = "删除曲目…";
            _deviceTracksDeleteButton.Ghost = true;
            _deviceTracksDeleteButton.Width = 100;
            _deviceTracksDeleteButton.Height = 32;
            _deviceTracksDeleteButton.Visible = false;
            _deviceTracksDeleteButton.ForeColor = Theme.Danger;
            _deviceTracksDeleteButton.HoverColor = Theme.AccentSoft;
            _deviceTracksDeleteButton.Click += async delegate { await DeleteDeviceTracksAsync(); };
            actions.Controls.Add(_deviceTracksDeleteButton);

            _folderRemoveButton = new UiButton();
            _folderRemoveButton.Text = "移出选中文件夹";
            _folderRemoveButton.Ghost = true;
            _folderRemoveButton.Width = 120;
            _folderRemoveButton.Height = 32;
            _folderRemoveButton.Enabled = false;
            _folderRemoveButton.Visible = false;
            _folderRemoveButton.ForeColor = Theme.Danger;
            _folderRemoveButton.HoverColor = Theme.AccentSoft;
            _folderRemoveButton.Click += delegate { RemoveCurrentFolder(); };
            actions.Controls.Add(_folderRemoveButton);

            _playlistDeleteButton = new UiButton();
            _playlistDeleteButton.Text = "删除歌单…";
            _playlistDeleteButton.Ghost = true;
            _playlistDeleteButton.Width = 100;
            _playlistDeleteButton.Height = 32;
            _playlistDeleteButton.Visible = false;
            _playlistDeleteButton.ForeColor = Theme.Danger;
            _playlistDeleteButton.HoverColor = Theme.AccentSoft;
            _playlistDeleteButton.Click += delegate { DeleteSelectedLocalPlaylist(); };
            actions.Controls.Add(_playlistDeleteButton);

            _syncPlaylistButton = new UiButton();
            _syncPlaylistButton.Text = "同步到手表";
            _syncPlaylistButton.Primary = true;
            _syncPlaylistButton.Width = 110;
            _syncPlaylistButton.Height = 32;
            _syncPlaylistButton.Visible = false;
            _syncPlaylistButton.Click += async delegate { await SyncPlaylistToDeviceAsync(); };
            actions.Controls.Add(_syncPlaylistButton);

            _playlistIndexButton = new UiButton();
            _playlistIndexButton.Text = "全部入库";
            _playlistIndexButton.Ghost = true;
            _playlistIndexButton.Width = 92;
            _playlistIndexButton.Height = 32;
            _playlistIndexButton.Visible = false;
            _playlistIndexButton.ForeColor = Theme.Fg2;
            _playlistIndexButton.HoverColor = Theme.Selection;
            _playlistIndexButton.Click += async delegate { await IndexPlaylistFoldersAsync(); };
            actions.Controls.Add(_playlistIndexButton);

            _playlistRemoveButton = new UiButton();
            _playlistRemoveButton.Text = "从歌单移除";
            _playlistRemoveButton.Ghost = true;
            _playlistRemoveButton.Width = 104;
            _playlistRemoveButton.Height = 32;
            _playlistRemoveButton.Visible = false;
            _playlistRemoveButton.ForeColor = Theme.Danger;
            _playlistRemoveButton.HoverColor = Theme.AccentSoft;
            _playlistRemoveButton.Click += delegate { RemoveSelectedFromPlaylist(); };
            actions.Controls.Add(_playlistRemoveButton);

            _clearSelectionButton = new UiButton();
            _clearSelectionButton.Text = "取消选择";
            _clearSelectionButton.Ghost = true;
            _clearSelectionButton.Width = 76;
            _clearSelectionButton.Height = 32;
            _clearSelectionButton.Visible = false;
            _clearSelectionButton.ForeColor = Theme.Fg3;
            _clearSelectionButton.HoverColor = Theme.Selection;
            _clearSelectionButton.Click += delegate
            {
                if (_watchMode)
                {
                    if (_deviceList != null) _deviceList.ClearSelection();
                }
                else
                {
                    if (_list != null) _list.ClearSelection();
                }
            };
            actions.Controls.Add(_clearSelectionButton);

            return footer;
        }

        private void ShowLocalView(LocalView view)
        {
            _watchMode = false;
            _settingsMode = false;
            _view = view;
            _detailType = null;
            _detailName = "";
            _detailArtist = "";
            _detailFolder = "";
            _detailPlaylistPath = "";
            _search = "";
            if (_searchBox != null) _searchBox.Text = "";
            _filter = "all";
            _group = "none";
            if (_groupBox != null) _groupBox.SelectedIndex = 0;
            if (_deviceList != null) _deviceList.Visible = false;
            if (_list != null) _list.Visible = true;
            if (_settingsPanel != null) _settingsPanel.Visible = false;
            if (_chips != null) _chips.Visible = true;
            if (_searchPanel != null) _searchPanel.Visible = true;
            if (_footerPanel != null) _footerPanel.Visible = true;
            if (_importButton != null) _importButton.Visible = true;
            if (_addPlaylistButton != null) _addPlaylistButton.Visible = true;
            if (_deviceDetailButton != null) _deviceDetailButton.Visible = false;
            if (_ignoreDuplicatesButton != null) _ignoreDuplicatesButton.Visible = false;
            if (_ignoredDuplicatesButton != null) _ignoredDuplicatesButton.Visible = false;
            if (_navSettings != null) _navSettings.Selected = false;
            SetWatchNavSelected(null);
            SetNavSelected(view);
            if (view == LocalView.Playlists) ReloadWmpPlaylists();
            BuildChips();
            RenderList();
        }

        private void ShowSettingsView()
        {
            _watchMode = false;
            _settingsMode = true;
            _detailType = null;
            _detailName = "";
            _detailArtist = "";
            _detailFolder = "";
            _detailPlaylistPath = "";
            _search = "";
            if (_searchBox != null) _searchBox.Text = "";
            if (_deviceList != null) _deviceList.Visible = false;
            if (_list != null) _list.Visible = false;
            if (_settingsPanel != null) _settingsPanel.Visible = true;
            if (_chips != null) _chips.Visible = false;
            if (_groupBox != null) _groupBox.Visible = false;
            if (_searchPanel != null) _searchPanel.Visible = false;
            if (_footerPanel != null) _footerPanel.Visible = false;
            if (_backButton != null) _backButton.Visible = false;
            if (_importPlaylistButton != null) _importPlaylistButton.Visible = false;
            if (_newPlaylistButton != null) _newPlaylistButton.Visible = false;
            if (_compareButton != null) _compareButton.Visible = false;
            if (_removeFolderButton != null) _removeFolderButton.Visible = false;
            if (_ignoreDuplicatesButton != null) _ignoreDuplicatesButton.Visible = false;
            if (_ignoredDuplicatesButton != null) _ignoredDuplicatesButton.Visible = false;
            SetLocalNavSelected(false);
            SetWatchNavSelected(null);
            if (_navSettings != null) _navSettings.Selected = true;
            if (_compareOrderCheck != null)
                _compareOrderCheck.Checked = _appSettings == null
                    || !_appSettings.PlaylistCompareOrderSensitive;
            _title.Location = new Point(0, 0);
            _subtitle.Location = new Point(1, 32);
            _title.Text = "设置";
            _subtitle.Text = "歌单对比与同步选项";
            _countLabel.Text = "";
        }

        private void SetNavSelected(LocalView view)
        {
            if (_navRecent != null) _navRecent.Selected = view == LocalView.Recent;
            if (_navSongs != null) _navSongs.Selected = view == LocalView.Songs;
            if (_navAlbums != null) _navAlbums.Selected = view == LocalView.Albums;
            if (_navArtists != null) _navArtists.Selected = view == LocalView.Artists;
            if (_navPlaylists != null) _navPlaylists.Selected = view == LocalView.Playlists;
            if (_navFolders != null) _navFolders.Selected = view == LocalView.Folders;
        }

        private async Task ShowDeviceViewAsync(DeviceView view)
        {
            if (_deviceBusy && !_deviceAutoReadRunning) return;
            _watchMode = true;
            _settingsMode = false;
            _deviceView = view;
            _devicePlaylistDetail = null;
            if (_deviceList != null) _deviceList.Visible = true;
            if (_list != null) _list.Visible = false;
            if (_settingsPanel != null) _settingsPanel.Visible = false;
            if (_chips != null) _chips.Visible = false;
            if (_groupBox != null) _groupBox.Visible = false;
            if (_removeFolderButton != null) _removeFolderButton.Visible = false;
            if (_importPlaylistButton != null) _importPlaylistButton.Visible = false;
            if (_newPlaylistButton != null) _newPlaylistButton.Visible = false;
            if (_compareButton != null) _compareButton.Visible = false;
            if (_importButton != null) _importButton.Visible = false;
            if (_addPlaylistButton != null) _addPlaylistButton.Visible = false;
            if (_deleteLocalButton != null) _deleteLocalButton.Visible = false;
            if (_deviceDetailButton != null) _deviceDetailButton.Visible = true;
            if (_ignoreDuplicatesButton != null) _ignoreDuplicatesButton.Visible = false;
            if (_ignoredDuplicatesButton != null) _ignoredDuplicatesButton.Visible = false;
            if (_backButton != null) _backButton.Visible = false;
            if (_searchPanel != null) _searchPanel.Visible = true;
            if (_footerPanel != null) _footerPanel.Visible = true;
            if (_navSettings != null) _navSettings.Selected = false;
            SetLocalNavSelected(false);
            SetWatchNavSelected(view);

            if (_deviceSnapshot == null && !_deviceAutoReadRunning)
            {
                _deviceBusy = true;
                try
                {
                    if (_deviceList != null)
                    {
                        _deviceList.EmptyTitle = "正在读取手表…";
                        _deviceList.EmptySubtitle = "曲目较多时可能需要十几秒";
                        _deviceList.SetRows(null);
                    }
                    _title.Text = "正在读取手表…";
                    _subtitle.Text = "只读扫描，不会修改手表";
                    _countLabel.Text = "";
                    DeviceSnapshot snapshot = await ScanDeviceAsync();
                    if (snapshot != null)
                    {
                        _deviceSnapshot = snapshot;
                        _deviceIndex = PlaylistIndex.Build(snapshot.Report.Playlists);
                        _watchDataAt = DateTime.Now;
                        _watchCompareNote = "";
                        _watchStatusLabel.Text = (string.IsNullOrEmpty(snapshot.Name)
                            ? "手表" : snapshot.Name) + " · 已连接";
                        _watchStatusLabel.ForeColor = Theme.Green;
                        if (_deviceStorageBar != null)
                            _deviceStorageBar.SetData(snapshot.Capacity, snapshot.FreeSpace,
                                snapshot.Report.TotalTrackBytes);
                    }
                    else
                    {
                        _watchStatusLabel.Text = "手表未连接";
                        _watchStatusLabel.ForeColor = Theme.Fg4;
                        if (_deviceStorageBar != null)
                            _deviceStorageBar.SetMessage("手表未连接");
                    }
                }
                finally { _deviceBusy = false; }
            }
            RenderDeviceView();
        }

        private void RenderDevicePlaylistDetail()
        {
            PlaylistInfo current = FindDevicePlaylist(_devicePlaylistDetail.File.Path);
            if (current == null)
            {
                _devicePlaylistDetail = null;
                RenderDeviceView();
                return;
            }
            _devicePlaylistDetail = current;
            _backButton.Visible = true;
            _title.Location = new Point(34, 0);
            _subtitle.Location = new Point(35, 32);
            _deviceList.SetColumns("专辑", "时长", "大小", 120, 78, 84);
            _deviceList.ActivateOnClick = false;
            List<ListRow> rows = new List<ListRow>();
            int missing = 0;
            foreach (PlaylistEntry entry in current.Entries)
            {
                TrackInfo track = entry.Track;
                if (track != null)
                {
                    if (!MatchDeviceTrack(track)) continue;
                    ListRow row = new ListRow();
                    row.Tag = track;
                    row.Title = track.Title;
                    row.Subtitle = string.IsNullOrEmpty(track.Artist)
                        ? "未知艺人" : track.Artist;
                    row.Col1 = string.IsNullOrEmpty(track.Album) ? "—" : track.Album;
                    row.Col2 = Theme.FormatDuration(track.DurationTicks);
                    row.Col3 = Theme.FormatBytes((long)track.Size);
                    rows.Add(row);
                    continue;
                }
                missing++;
                if (_search.Length > 0) continue;
                ListRow gap = new ListRow();
                string raw = entry.RawPath.Length > 0 ? entry.RawPath : entry.Path;
                gap.Title = "（缺失）" + Path.GetFileName(raw);
                gap.Subtitle = entry.Path.Length > 0 ? entry.Path : raw;
                gap.Col1 = "—";
                gap.Col2 = "—";
                gap.Col3 = "缺失";
                gap.Col3Color = Theme.Danger;
                rows.Add(gap);
            }
            _deviceList.EmptyTitle = "歌单里没有曲目";
            _deviceList.EmptySubtitle = "导入歌曲时可同时创建歌单";
            _deviceList.SetRows(rows);
            _title.Text = "歌单 · " + current.Name;
            _subtitle.Text = _deviceSnapshot.Name + " · " + current.File.Path;
            _countLabel.Text = current.Entries.Count + " 首"
                + (missing > 0 ? " · 缺 " + missing + " 条" : "");
            SetWatchNavSelected(_deviceView);
            SetLocalNavSelected(false);
            UpdateSelectionSummary();
        }

        private void RenderDeviceView()
        {
            if (_deviceList == null) return;
            _deviceList.Visible = true;
            if (_list != null) _list.Visible = false;
            if (_backButton != null) _backButton.Visible = false;
            _title.Location = new Point(0, 0);
            _subtitle.Location = new Point(1, 32);
            if (_ignoredDuplicatesButton != null) _ignoredDuplicatesButton.Visible = false;
            if (_deviceSnapshot == null || _deviceSnapshot.Report == null)
            {
                _deviceList.SetColumns("时长", "大小", "引用", 72, 84, 64);
                _deviceList.ActivateOnClick = false;
                _deviceList.EmptyTitle = _deviceAutoReadRunning ? "正在读取手表…" : "手表未连接";
                _deviceList.EmptySubtitle = _deviceAutoReadRunning
                    ? "读取完成后自动显示"
                    : "插上手表、解锁并关闭 Express 后点「扫描手表」";
                _deviceList.SetRows(null);
                _title.Text = _deviceAutoReadRunning ? "正在读取手表…" : "手表";
                _subtitle.Text = _deviceAutoReadRunning ? "只读扫描，不会修改手表" : "未连接";
                _countLabel.Text = "";
                SetWatchNavSelected(_deviceView);
                UpdateSelectionSummary();
                return;
            }

            ScanReport report = _deviceSnapshot.Report;
            if (_deviceIndex == null) _deviceIndex = PlaylistIndex.Build(report.Playlists);
            if (_devicePlaylistDetail != null)
            {
                RenderDevicePlaylistDetail();
                return;
            }
            List<ListRow> rows = new List<ListRow>();
            if (_deviceView == DeviceView.Tracks)
            {
                _deviceList.SetColumns("时长", "大小", "引用", 72, 84, 64);
                _deviceList.ActivateOnClick = false;
                foreach (TrackInfo track in report.Tracks)
                    if (MatchDeviceTrack(track)) rows.Add(MakeDeviceTrackRow(track));
                _title.Text = "全部曲目";
                _subtitle.Text = string.IsNullOrEmpty(_deviceSnapshot.Name)
                    ? "手表 · " + report.TrackCount + " 首"
                    : _deviceSnapshot.Name + " · " + report.TrackCount + " 首";
                _deviceList.EmptyTitle = "手表里还没有曲目";
                _deviceList.EmptySubtitle = "可在本机音乐里选中歌曲导入";
                _countLabel.Text = rows.Count + " 首";
            }
            else if (_deviceView == DeviceView.Orphans)
            {
                _deviceList.SetColumns("时长", "大小", "引用", 72, 84, 64);
                _deviceList.ActivateOnClick = false;
                foreach (TrackInfo track in report.Orphans)
                    if (MatchDeviceTrack(track)) rows.Add(MakeDeviceTrackRow(track));
                _title.Text = "孤儿曲目";
                _subtitle.Text = "手表上未被任何歌单引用的曲目";
                _deviceList.EmptyTitle = "没有孤儿曲目";
                _deviceList.EmptySubtitle = "所有曲目都被歌单引用";
                _countLabel.Text = rows.Count + " 首";
            }
            else if (_deviceView == DeviceView.Playlists)
            {
                _deviceList.SetColumns("曲目", "总时长", "缺失", 72, 90, 64);
                _deviceList.ActivateOnClick = false;
                foreach (PlaylistInfo playlist in report.Playlists)
                    if (MatchDevicePlaylist(playlist)) rows.Add(MakeDevicePlaylistRow(playlist));
                _title.Text = "手表歌单";
                _subtitle.Text = "手表 · " + report.PlaylistCount + " 个歌单";
                _deviceList.EmptyTitle = "手表里还没有歌单";
                _deviceList.EmptySubtitle = "导入歌曲时可同时创建歌单";
                _countLabel.Text = rows.Count + " 个";
            }
            else
            {
                _deviceList.SetColumns("组内", "可省", "状态", 68, 88, 84);
                _deviceList.ActivateOnClick = false;
                HashSet<string> ignoredSet = IgnoredSignatureSet();
                int ignoredCount = 0;
                foreach (DuplicateGroup group in report.Duplicates)
                {
                    bool ignored = ignoredSet.Contains(DuplicateFinder.Signature(group));
                    if (ignored) ignoredCount++;
                    if (ignored && !_showIgnoredDuplicates) continue;
                    if (MatchDeviceDuplicate(group))
                        rows.Add(MakeDeviceDuplicateRow(group, ignored));
                }
                if (ignoredCount == 0) _showIgnoredDuplicates = false;
                _title.Text = "重复曲目";
                _subtitle.Text = "手表 · 按大小/时长匹配，勾选后可删除或忽略";
                if (ignoredCount > 0 && rows.Count == 0 && _search.Length == 0)
                {
                    _deviceList.EmptyTitle = "重复组都已忽略";
                    _deviceList.EmptySubtitle = "点右上角「显示已忽略」查看并恢复";
                }
                else
                {
                    _deviceList.EmptyTitle = "没有重复组";
                    _deviceList.EmptySubtitle = _search.Length > 0
                        ? "换个关键词再试试" : "当前手表没有疑似重复";
                }
                _countLabel.Text = _showIgnoredDuplicates
                    ? rows.Count + " 组 · 含 " + ignoredCount + " 已忽略"
                    : rows.Count + " 组";
                if (_ignoredDuplicatesButton != null)
                {
                    _ignoredDuplicatesButton.Visible = ignoredCount > 0;
                    _ignoredDuplicatesButton.Text = _showIgnoredDuplicates
                        ? "隐藏已忽略" : "显示已忽略 (" + ignoredCount + ")";
                }
            }
            _deviceList.SetRows(rows);
            _deviceList.ScrollToTop();
            SetWatchNavSelected(_deviceView);
            SetLocalNavSelected(false);
            UpdateSelectionSummary();
        }

        private bool MatchDeviceTrack(TrackInfo track)
        {
            if (_search.Length == 0) return true;
            return Contains(track.Title, _search) || Contains(track.Artist, _search)
                || Contains(track.Album, _search) || Contains(track.Path, _search);
        }

        private bool MatchDevicePlaylist(PlaylistInfo playlist)
        {
            return _search.Length == 0 || Contains(playlist.Name, _search)
                || Contains(playlist.File.Path, _search);
        }

        private bool MatchDeviceDuplicate(DuplicateGroup group)
        {
            return _search.Length == 0 || Contains(group.Keeper.Title, _search)
                || Contains(group.Keeper.Artist, _search)
                || Contains(group.Keeper.Path, _search);
        }

        private ListRow MakeDeviceTrackRow(TrackInfo track)
        {
            ListRow row = new ListRow();
            row.Tag = track;
            row.Title = string.IsNullOrEmpty(track.Title)
                ? Path.GetFileName(track.Path) : track.Title;
            string artist = string.IsNullOrEmpty(track.Artist) ? "未知艺人" : track.Artist;
            row.Subtitle = string.IsNullOrEmpty(track.Album) ? artist : artist + " · " + track.Album;
            row.Col1 = Theme.FormatDuration(track.DurationTicks);
            row.Col2 = Theme.FormatBytes((long)track.Size);
            int references = _deviceIndex == null ? 0 : _deviceIndex.GetReferenceCount(track.Path);
            row.Col3 = references.ToString();
            row.Col3Color = references > 0 ? Theme.Fg3 : Theme.Fg4;
            return row;
        }

        private ListRow MakeDevicePlaylistRow(PlaylistInfo playlist)
        {
            ListRow row = new ListRow();
            row.Tag = playlist;
            row.Title = playlist.Name;
            row.Subtitle = playlist.File.Path;
            long ticks = 0;
            int dangling = 0;
            foreach (PlaylistEntry entry in playlist.Entries)
            {
                if (entry.IsDangling) dangling++;
                if (entry.Track != null) ticks += entry.Track.DurationTicks;
            }
            row.Col1 = playlist.Entries.Count + " 首";
            row.Col2 = Theme.FormatDuration(ticks);
            if (dangling > 0)
            {
                row.Col3 = dangling + " 条";
                row.Col3Color = Theme.Danger;
            }
            else
            {
                row.Col3 = "—";
                row.Col3Color = Theme.Fg4;
            }
            return row;
        }

        private ListRow MakeDeviceDuplicateRow(DuplicateGroup group, bool ignored)
        {
            ListRow row = new ListRow();
            row.Tag = group;
            row.Title = group.Keeper.Title;
            string artist = string.IsNullOrEmpty(group.Keeper.Artist)
                ? "未知艺人" : group.Keeper.Artist;
            row.Subtitle = artist + " · " + group.Tracks.Count + " 首一致";
            long savings = 0;
            foreach (TrackInfo candidate in group.Candidates) savings += (long)candidate.Size;
            row.Col1 = group.Tracks.Count + " 首";
            row.Col2 = Theme.FormatBytes(savings);
            if (ignored)
            {
                row.Col3 = "已忽略";
                row.Col3Color = Theme.Fg4;
            }
            else
            {
                row.Col3 = group.Verified ? "已确认" : "疑似重复";
                row.Col3Color = group.Verified ? Theme.Green : Theme.Amber;
            }
            return row;
        }

        private HashSet<string> IgnoredSignatureSet()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_appSettings == null || _appSettings.IgnoredDuplicateGroups == null)
                return set;
            foreach (string signature in _appSettings.IgnoredDuplicateGroups)
                if (!string.IsNullOrEmpty(signature)) set.Add(signature);
            return set;
        }

        private bool AllSelectedDuplicateGroupsIgnored()
        {
            if (_deviceList == null || _deviceSnapshot == null
                || _deviceSnapshot.Report == null) return false;
            HashSet<string> ignored = IgnoredSignatureSet();
            bool any = false;
            foreach (ListRow row in _deviceList.SelectedItems)
            {
                DuplicateGroup group = row.Tag as DuplicateGroup;
                if (group == null) continue;
                any = true;
                if (!ignored.Contains(DuplicateFinder.Signature(group))) return false;
            }
            return any;
        }

        private void IgnoreSelectedDuplicateGroups()
        {
            if (_busy || _deviceBusy || _deviceList == null
                || _deviceSnapshot == null || _deviceSnapshot.Report == null) return;
            List<DuplicateGroup> selected = new List<DuplicateGroup>();
            foreach (ListRow row in _deviceList.SelectedItems)
            {
                DuplicateGroup group = row.Tag as DuplicateGroup;
                if (group != null) selected.Add(group);
            }
            if (selected.Count == 0) return;
            if (_appSettings.IgnoredDuplicateGroups == null)
                _appSettings.IgnoredDuplicateGroups = new List<string>();
            List<string> previous = new List<string>(_appSettings.IgnoredDuplicateGroups);
            HashSet<string> current = new HashSet<string>(previous,
                StringComparer.OrdinalIgnoreCase);
            bool allIgnored = true;
            foreach (DuplicateGroup group in selected)
            {
                if (!current.Contains(DuplicateFinder.Signature(group)))
                {
                    allIgnored = false;
                    break;
                }
            }

            List<string> next = new List<string>(previous);
            int changed = 0;
            if (allIgnored)
            {
                foreach (DuplicateGroup group in selected)
                {
                    string signature = DuplicateFinder.Signature(group);
                    for (int i = next.Count - 1; i >= 0; i--)
                    {
                        if (string.Equals(next[i], signature,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            next.RemoveAt(i);
                            changed++;
                        }
                    }
                }
            }
            else
            {
                HashSet<string> existing = new HashSet<string>(next,
                    StringComparer.OrdinalIgnoreCase);
                foreach (DuplicateGroup group in selected)
                {
                    string signature = DuplicateFinder.Signature(group);
                    if (string.IsNullOrEmpty(signature) || !existing.Add(signature))
                        continue;
                    next.Add(signature);
                    changed++;
                }
            }
            if (changed == 0)
            {
                RenderDeviceView();
                return;
            }

            _appSettings.IgnoredDuplicateGroups = next;
            try
            {
                AppSettingsStore.Save(_appSettings);
            }
            catch (Exception ex)
            {
                _appSettings.IgnoredDuplicateGroups = previous;
                AppDialog.Show(this, "保存忽略列表失败：\n" + ex.Message, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            SetStatus(allIgnored
                ? "已取消忽略 " + changed + " 组重复曲目"
                : "已忽略 " + changed + " 组重复曲目", Theme.Fg3);
            RenderDeviceView();
        }

        private async void OpenDeviceDetail(object tag)
        {
            TrackInfo track = tag as TrackInfo;
            PlaylistInfo playlist = tag as PlaylistInfo;
            DuplicateGroup group = tag as DuplicateGroup;

            if (track != null)
            {
                int references = _deviceIndex == null
                    ? 0 : _deviceIndex.GetReferenceCount(track.Path);
                List<InfoRow> rows = new List<InfoRow>();
                if (_deviceIndex != null)
                {
                    foreach (string playlistPath in _deviceIndex.GetPlaylistsReferencing(track.Path))
                    {
                        PlaylistInfo owner = FindDevicePlaylist(playlistPath);
                        InfoRow row = new InfoRow();
                        row.Title = owner != null ? owner.Name : Path.GetFileName(playlistPath);
                        row.Subtitle = playlistPath;
                        row.Badge = "引用";
                        row.BadgeColor = Theme.Fg3;
                        rows.Add(row);
                    }
                }
                string meta = "专辑   " + (string.IsNullOrEmpty(track.Album) ? "—" : track.Album)
                    + "\n时长   " + Theme.FormatDuration(track.DurationTicks)
                    + "     大小   " + Theme.FormatBytes((long)track.Size)
                    + "\n流派   " + (string.IsNullOrEmpty(track.Genre) ? "—" : track.Genre)
                    + "\n引用   " + references + " 个歌单";
                using (DetailDialog dialog = new DetailDialog("曲目详情", track.Title,
                    string.IsNullOrEmpty(track.Artist) ? "未知艺人" : track.Artist,
                    meta, "路径   " + track.Path, InitialOf(track.Album, track.Title),
                    "引用此曲目的歌单（" + rows.Count + "）", rows))
                    dialog.ShowDialog(this);
                return;
            }

            if (playlist != null)
            {
                _devicePlaylistDetail = playlist;
                RenderDeviceView();
                return;
            }

            if (group != null)
            {
                long savings = 0;
                List<InfoRow> rows = new List<InfoRow>();
                foreach (TrackInfo member in group.Tracks)
                {
                    bool keeper = ReferenceEquals(member, group.Keeper);
                    if (!keeper) savings += (long)member.Size;
                    List<string> references = new List<string>();
                    if (_deviceIndex != null)
                    {
                        foreach (string playlistPath in
                            _deviceIndex.GetPlaylistsReferencing(member.Path))
                        {
                            PlaylistInfo owner = FindDevicePlaylist(playlistPath);
                            references.Add(owner != null ? owner.Name
                                : Path.GetFileName(playlistPath));
                        }
                    }
                    string referenced = references.Count == 0
                        ? "未被歌单引用"
                        : "引用歌单：" + string.Join("、", references.ToArray());
                    InfoRow row = new InfoRow();
                    row.Tag = member;
                    row.Title = member.Title;
                    row.Subtitle = referenced + " · " + member.Path;
                    row.Meta = Theme.FormatBytes((long)member.Size);
                    if (keeper)
                    {
                        row.Badge = "建议保留";
                        row.BadgeColor = Theme.Green;
                    }
                    else if (references.Count > 0)
                    {
                        row.Badge = "引用 " + references.Count;
                        row.BadgeColor = Theme.Fg3;
                    }
                    else
                    {
                        row.Badge = "未引用";
                        row.BadgeColor = Theme.Fg4;
                    }
                    rows.Add(row);
                }
                string meta = "相同   " + group.Tracks.Count + " 首 · 大小与时长一致"
                    + "\n可省   " + Theme.FormatBytes(savings)
                    + "\n校验   " + (group.Verified
                        ? "已通过 SHA-256"
                        : "尚未校验，仅按大小/时长匹配");
                bool deleteRequested = false;
                IList<object> selectedTags = null;
                using (DetailDialog dialog = new DetailDialog("重复组详情", group.Keeper.Title,
                    string.IsNullOrEmpty(group.Keeper.Artist) ? "未知艺人" : group.Keeper.Artist,
                    meta, "建议保留曲目   " + group.Keeper.Path,
                    InitialOf(group.Keeper.Album, group.Keeper.Title),
                    "组内曲目（" + group.Tracks.Count + "）", rows))
                {
                    dialog.EnableTrackSelection("删除选中曲目…",
                        group.Verified
                            ? "可勾选任意曲目，包括建议保留的一首；删除前会重新扫描并备份歌单"
                            : "该组尚未通过 SHA-256 校验，内容可能不同；确认时会再次提示");
                    dialog.ShowDialog(this);
                    deleteRequested = dialog.DeleteRequested;
                    selectedTags = dialog.SelectedTags;
                }
                if (deleteRequested && selectedTags != null)
                {
                    List<TrackInfo> tracks = new List<TrackInfo>();
                    foreach (object selectedTag in selectedTags)
                    {
                        TrackInfo selectedTrack = selectedTag as TrackInfo;
                        if (selectedTrack != null) tracks.Add(selectedTrack);
                    }
                    if (tracks.Count > 0)
                        await DeleteDeviceTracksAsync(tracks);
                }
            }
        }

        private PlaylistInfo FindDevicePlaylist(string path)
        {
            if (_deviceSnapshot == null || _deviceSnapshot.Report == null) return null;
            string key = DevicePaths.Normalize(path);
            foreach (PlaylistInfo playlist in _deviceSnapshot.Report.Playlists)
                if (string.Equals(DevicePaths.Normalize(playlist.File.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return playlist;
            return null;
        }

        private List<PlaylistInfo> SelectedDevicePlaylists()
        {
            List<PlaylistInfo> playlists = new List<PlaylistInfo>();
            if (_deviceList == null) return playlists;
            foreach (ListRow row in _deviceList.SelectedItems)
            {
                PlaylistInfo playlist = row.Tag as PlaylistInfo;
                if (playlist != null) playlists.Add(playlist);
            }
            return playlists;
        }

        private async Task DeleteSelectedPlaylistAsync()
        {
            if (_busy || _deviceBusy) return;
            PlaylistInfo playlist = _devicePlaylistDetail;
            if (playlist == null)
            {
                List<PlaylistInfo> selected = SelectedDevicePlaylists();
                if (selected.Count > 1)
                {
                    await DeleteSelectedPlaylistsBatchAsync(selected);
                    return;
                }
                if (selected.Count != 1) return;
                playlist = selected[0];
            }
            if (playlist == null) return;
            DeviceSnapshot snapshot = _deviceSnapshot;
            if (snapshot == null || snapshot.Report == null || snapshot.Paths == null) return;
            if (!snapshot.HasApproval)
            {
                DialogResult answer = AppDialog.Show(this,
                    "还没有写入许可。需要创建并删除一个临时歌单来验证写入，继续？",
                    "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
                if (!await VerifyWriteAsync(snapshot)) return;
            }

            PlaylistIndex index = _deviceIndex ?? PlaylistIndex.Build(snapshot.Report.Playlists);
            int exclusiveCount = 0;
            int allCount = 0;
            int sharedCount = 0;
            int rewriteCount = 0;
            bool exclusiveAvailable = snapshot.Report.ReferenceResolutionComplete;
            bool allAvailable = exclusiveAvailable;
            string allBlocked = "";
            try
            {
                exclusiveCount = index.GetExclusiveTracks(playlist.File.Path).Count;
                allCount = index.GetReferencedTracks(playlist.File.Path).Count;
                if (allAvailable)
                {
                    DeletePlan allPlan = PlaylistDeleteService.BuildPlan(snapshot.Report, index,
                        snapshot.Paths, playlist.File.Path, DeleteMode.AllTracks);
                    sharedCount = allPlan.SharedTrackPaths.Count;
                    rewriteCount = allPlan.Rewrites.Count;
                }
            }
            catch (Exception ex)
            {
                allAvailable = false;
                allBlocked = "当前歌单不能使用此模式：" + ex.Message;
            }

            DeleteMode mode;
            using (DeletePlaylistDialog dialog = new DeletePlaylistDialog(playlist.Name,
                playlist.File.Path, playlist.Entries.Count, exclusiveCount, allCount,
                sharedCount, rewriteCount, exclusiveAvailable, allAvailable, allBlocked))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                mode = dialog.SelectedMode;
            }

            DeletePlan preview;
            try
            {
                preview = PlaylistDeleteService.BuildPlan(snapshot.Report, index, snapshot.Paths,
                    playlist.File.Path, mode);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "无法生成删除计划：\n" + ex.Message, "未执行删除",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            await ExecuteDeletePlaylistAsync(playlist, mode, preview, snapshot);
        }

        // 多选歌单批量删除：只删歌单文件，曲目保留。逐项展示 + 必须勾选确认 + 再确认一次。
        private async Task DeleteSelectedPlaylistsBatchAsync(List<PlaylistInfo> playlists)
        {
            DeviceSnapshot snapshot = _deviceSnapshot;
            if (snapshot == null || snapshot.Report == null || snapshot.Paths == null) return;
            if (!snapshot.HasApproval)
            {
                DialogResult answer = AppDialog.Show(this,
                    "还没有写入许可。需要创建并删除一个临时歌单来验证写入，继续？",
                    "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
                if (!await VerifyWriteAsync(snapshot)) return;
            }

            PlaylistIndex index = _deviceIndex ?? PlaylistIndex.Build(snapshot.Report.Playlists);
            List<DeletePlan> plans = new List<DeletePlan>();
            List<PlaylistBatchItem> items = new List<PlaylistBatchItem>();
            try
            {
                foreach (PlaylistInfo playlist in playlists)
                {
                    plans.Add(PlaylistDeleteService.BuildPlan(snapshot.Report, index,
                        snapshot.Paths, playlist.File.Path, DeleteMode.PlaylistOnly));
                    PlaylistBatchItem item = new PlaylistBatchItem();
                    item.Name = playlist.Name;
                    item.Path = playlist.File.Path;
                    item.EntryCount = playlist.Entries.Count;
                    items.Add(item);
                }
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "无法生成删除计划：\n" + ex.Message, "未执行删除",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (DeletePlaylistBatchDialog dialog = new DeletePlaylistBatchDialog(items))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }

            // 格外确认：批量删除前再问一次，默认「否」。
            StringBuilder names = new StringBuilder();
            int shown = 0;
            foreach (PlaylistBatchItem item in items)
            {
                if (shown >= 8)
                {
                    names.Append("\r\n… 另有 ").Append(items.Count - shown).Append(" 个歌单");
                    break;
                }
                if (shown > 0) names.Append("\r\n");
                names.Append("· ").Append(item.Name);
                shown++;
            }
            DialogResult final = AppDialog.Show(this,
                "即将删除 " + items.Count + " 个手表歌单：\r\n" + names
                + "\r\n\r\n曲目全部保留；歌单原始内容会先备份，删除后可「撤销上次删除」。",
                "确认删除 " + items.Count + " 个歌单", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (final != DialogResult.Yes) return;

            await ExecuteBatchDeletePlaylistsAsync(plans, snapshot);
        }

        private async Task ExecuteBatchDeletePlaylistsAsync(List<DeletePlan> plans,
            DeviceSnapshot snapshot)
        {
            if (_busy || _deviceBusy) return;
            _busy = true;
            UpdateSelectionSummary();
            DeleteWorkerResult result = null;
            try
            {
                using (BusyDialog busy = new BusyDialog("正在删除歌单", "请勿操作其他文件或拔出手表"))
                {
                    busy.Shown += async delegate
                    {
                        try
                        {
                            result = await Task.Run((Func<DeleteWorkerResult>)delegate
                            {
                                return ExecuteBatchDeleteWorker(plans, snapshot, busy.Report);
                            });
                        }
                        catch (Exception ex)
                        {
                            result = DeleteWorkerResult.Failure("删除失败：" + ex.Message, null);
                        }
                        finally { busy.Finish(); }
                    };
                    busy.ShowDialog(this);
                }
            }
            finally
            {
                _busy = false;
                UpdateSelectionSummary();
            }
            if (result == null) result = DeleteWorkerResult.Failure("删除未完成。", null);
            if (!string.IsNullOrEmpty(result.BackupPath))
            {
                PruneUiBackups(result.BackupPath);
                _lastUndo = result.Success && result.Undo != null ? result.Undo : null;
            }
            SetStatus(result.StatusText, result.Success ? Theme.Green : Theme.Danger);
            string heading = result.Success
                ? "已删除 " + result.PlaylistCount + " 个歌单"
                : "删除未完成";
            string detail = result.Success
                ? "曲目未删除；歌单原始内容已备份，可以撤销。"
                : result.StatusText;
            bool canUndo = result.Success && result.Undo != null;
            bool undoRequested = false;
            using (DeleteResultDialog dialog = new DeleteResultDialog(heading, detail,
                result.BackupPath, canUndo))
            {
                dialog.ShowDialog(this);
                undoRequested = dialog.UndoRequested && canUndo;
            }
            if (undoRequested) await UndoLastDeleteAsync(result.Undo);
            else await RefreshDeviceAsync();
            UpdateSelectionSummary();
        }

        private DeleteWorkerResult ExecuteBatchDeleteWorker(List<DeletePlan> plans,
            DeviceSnapshot snapshot, Action<string, int, int> progress)
        {
            string backupPath = null;
            bool locked = false;
            try
            {
                Preflight.AcquireSingleInstance();
                locked = true;
                Preflight.RefuseIfExpressRunning();
                if (progress != null) progress("正在扫描手表并复核删除范围…", 0, 0);

                using (WpdSession session = new WpdSession())
                {
                    session.Open(snapshot.PnpId);
                    if (!string.Equals(session.StorageObjectId, snapshot.StorageObjectId,
                        StringComparison.OrdinalIgnoreCase))
                        return DeleteWorkerResult.Failure(
                            "存储对象已变化，请重新扫描后再试。未执行删除。", null);
                    GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                    if (!paths.RootTrusted)
                        return DeleteWorkerResult.Failure("媒体根不可信，未执行删除。", null);
                    ScanReport report = DeviceScanner.Scan(session, paths, delegate(int count)
                    {
                        if (progress != null)
                            progress("正在扫描手表并复核删除范围… 已发现 " + count + " 个对象", 0, 0);
                    });

                    PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
                    List<DeletePlan> verified = new List<DeletePlan>();
                    StringBuilder missing = new StringBuilder();
                    foreach (DeletePlan plan in plans)
                    {
                        PlaylistInfo target = FindPlaylistByPath(report, plan.PlaylistPath);
                        if (target == null || !string.Equals(target.File.ObjectId,
                            plan.PlaylistObjectId, StringComparison.Ordinal))
                        {
                            if (missing.Length > 0) missing.Append("、");
                            missing.Append(plan.PlaylistName);
                            continue;
                        }
                        verified.Add(PlaylistDeleteService.BuildPlan(report, index, paths,
                            target.File.Path, DeleteMode.PlaylistOnly));
                    }
                    if (missing.Length > 0 || verified.Count == 0)
                        return DeleteWorkerResult.Failure(
                            "这些歌单已被改动，未执行删除：" + missing
                            + (missing.Length > 0 ? "。请重新扫描后再试。" : "没有可删除的歌单。"), null);

                    WriteApprovalStore.Require(snapshot.PnpId, session.StorageObjectId);
                    if (progress != null) progress("正在备份全部歌单…", 0, 0);
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-"
                        + Guid.NewGuid().ToString("N").Substring(0, 6);
                    backupPath = Path.Combine(UiBackupRoot(), stamp);
                    BackupService backup = new BackupService(backupPath);
                    backup.BackupPlaylists(session, report.Playlists);
                    backup.WritePlan(verified);

                    BatchDeleteResult outcome;
                    try
                    {
                        outcome = PlaylistDeleteService.ExecuteBatchPlaylistOnly(verified,
                            session, paths, delegate(int current, int total)
                            {
                                if (progress != null) progress("正在删除歌单…", current, total);
                            });
                    }
                    catch (Exception ex)
                    {
                        backup.WriteResult("BATCH_DELETE_FAILED: " + ex.Message);
                        OperationLog.Write("ui-delete-playlists", snapshot.Name,
                            "count=" + verified.Count, "DELETE_FAILED: " + ex.Message);
                        return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
                    }
                    backup.WriteResult(outcome);

                    bool partial = outcome.SurvivedPlaylists.Count > 0;
                    OperationLog.Write("ui-delete-playlists", snapshot.Name,
                        "count=" + verified.Count + " deleted=" + outcome.DeletedPlaylists.Count
                        + " survived=" + outcome.SurvivedPlaylists.Count,
                        partial ? "PARTIAL" : "DELETED");

                    DeleteWorkerResult result = new DeleteWorkerResult();
                    result.Success = !partial;
                    result.PlaylistCount = outcome.DeletedPlaylists.Count;
                    result.BackupPath = backupPath;
                    if (partial)
                    {
                        result.StatusText = "已删除 " + outcome.DeletedPlaylists.Count
                            + " 个歌单，" + outcome.SurvivedPlaylists.Count
                            + " 个未能删除：" + string.Join("、", outcome.SurvivedPlaylists.ToArray());
                    }
                    else
                    {
                        result.StatusText = "已删除 " + outcome.DeletedPlaylists.Count
                            + " 个歌单（曲目保留）。歌单原始内容已备份，可以撤销。";
                    }
                    UndoRecord undo = new UndoRecord();
                    undo.PnpId = snapshot.PnpId;
                    undo.StorageObjectId = session.StorageObjectId;
                    undo.DeviceName = snapshot.Name;
                    undo.BackupPath = backupPath;
                    foreach (string path in outcome.DeletedPlaylists)
                    {
                        PlaylistInfo deleted = FindPlaylistByPath(report, path);
                        if (deleted == null) continue;
                        UndoEntry entry = new UndoEntry();
                        entry.PlaylistPath = path;
                        entry.ParentPath = Path.GetDirectoryName(path.Replace('/', '\\'));
                        entry.OriginalText = deleted.OriginalText ?? "";
                        undo.Entries.Add(entry);
                    }
                    if (undo.Entries.Count == 0) undo = null;
                    result.Undo = partial ? null : undo;
                    return result;
                }
            }
            catch (Exception ex)
            {
                return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
            }
            finally
            {
                if (locked) Preflight.ReleaseSingleInstance();
            }
        }

        private async Task ExecuteDeletePlaylistAsync(PlaylistInfo playlist, DeleteMode mode,
            DeletePlan preview, DeviceSnapshot snapshot)
        {
            if (_busy || _deviceBusy) return;
            _busy = true;
            UpdateSelectionSummary();
            DeleteWorkerResult result = null;
            try
            {
                using (BusyDialog busy = new BusyDialog("正在删除歌单", "请勿操作其他文件或拔出手表"))
                {
                    busy.Shown += async delegate
                    {
                        try
                        {
                            result = await Task.Run((Func<DeleteWorkerResult>)delegate
                            {
                                return ExecuteDeleteWorker(playlist, mode, preview, snapshot,
                                    busy.Report);
                            });
                        }
                        catch (Exception ex)
                        {
                            result = DeleteWorkerResult.Failure("删除失败：" + ex.Message, null);
                        }
                        finally { busy.Finish(); }
                    };
                    busy.ShowDialog(this);
                }
            }
            finally
            {
                _busy = false;
                UpdateSelectionSummary();
            }
            if (result == null) result = DeleteWorkerResult.Failure("删除未完成。", null);
            if (!string.IsNullOrEmpty(result.BackupPath))
            {
                PruneUiBackups(result.BackupPath);
                _lastUndo = result.Success && result.Undo != null ? result.Undo : null;
            }
            SetStatus(result.StatusText, result.Success ? Theme.Green : Theme.Danger);
            string heading = result.Success
                ? (result.DeletedTracks > 0 ? "已删除歌单和曲目" : "歌单已删除")
                : "删除未完成";
            string detail;
            if (result.Success)
            {
                detail = result.DeletedTracks > 0
                    ? "已删除 " + result.DeletedTracks + " 首曲目。音频未纳入备份，无法撤销。"
                    : "曲目未删除，歌单原始内容已备份，可以撤销。";
                if (result.Rewrites > 0)
                    detail += "\n已重写 " + result.Rewrites + " 个共享歌单。";
            }
            else
            {
                detail = result.StatusText;
            }
            bool canUndo = result.Success && result.Undo != null;
            bool undoRequested = false;
            using (DeleteResultDialog dialog = new DeleteResultDialog(heading, detail,
                result.BackupPath, canUndo))
            {
                dialog.ShowDialog(this);
                undoRequested = dialog.UndoRequested && canUndo;
            }
            if (undoRequested) await UndoLastDeleteAsync(result.Undo);
            else await RefreshDeviceAsync();
            UpdateSelectionSummary();
        }

        private DeleteWorkerResult ExecuteDeleteWorker(PlaylistInfo playlist, DeleteMode mode,
            DeletePlan preview, DeviceSnapshot snapshot, Action<string, int, int> progress)
        {
            string backupPath = null;
            bool locked = false;
            try
            {
                Preflight.AcquireSingleInstance();
                locked = true;
                Preflight.RefuseIfExpressRunning();
                if (progress != null) progress("正在扫描手表并复核删除范围…", 0, 0);

                using (WpdSession session = new WpdSession())
                {
                    session.Open(snapshot.PnpId);
                    if (!string.Equals(session.StorageObjectId, snapshot.StorageObjectId,
                        StringComparison.OrdinalIgnoreCase))
                        return DeleteWorkerResult.Failure(
                            "存储对象已变化，请重新扫描后再试。未执行删除。", null);
                    GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                    if (!paths.RootTrusted)
                        return DeleteWorkerResult.Failure("媒体根不可信，未执行删除。", null);
                    ScanReport report = DeviceScanner.Scan(session, paths);
                    PlaylistInfo target = FindPlaylistByPath(report, playlist.File.Path);
                    if (target == null)
                        return DeleteWorkerResult.Failure("歌单已不存在，未执行删除。", null);
                    if (mode != DeleteMode.PlaylistOnly && !report.ReferenceResolutionComplete)
                        return DeleteWorkerResult.Failure("引用解析不完整，未执行删除。", null);
                    PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
                    DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, paths,
                        target.File.Path, mode);
                    if (!PlansMatch(preview, plan))
                        return DeleteWorkerResult.Failure(
                            "歌单或引用关系已变化，请重新扫描后再试。未执行删除。", null);

                    WriteApprovalStore.Require(snapshot.PnpId, session.StorageObjectId);
                    if (progress != null) progress("正在备份全部歌单…", 0, 0);
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-"
                        + Guid.NewGuid().ToString("N").Substring(0, 6);
                    backupPath = Path.Combine(UiBackupRoot(), stamp);
                    BackupService backup = new BackupService(backupPath);
                    backup.BackupPlaylists(session, report.Playlists);
                    backup.WritePlan(plan);

                    DeleteResult result;
                    try
                    {
                        result = PlaylistDeleteService.Execute(plan, report, session, paths, progress);
                    }
                    catch (Exception ex)
                    {
                        backup.WriteResult("DELETE_FAILED: " + ex.Message);
                        OperationLog.Write("ui-delete-playlist", snapshot.Name,
                            "playlist=" + plan.PlaylistPath + " mode=" + mode,
                            "DELETE_FAILED: " + ex.Message);
                        return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
                    }
                    backup.WriteResult(result);
                    string outcome = "playlist=" + plan.PlaylistPath
                        + " tracks=" + result.DeletedTracks
                        + " failed=" + result.FailedTracks.Count;
                    OperationLog.Write("ui-delete-playlist", snapshot.Name, outcome,
                        result.FailedTracks.Count > 0 ? "PARTIAL" : "DELETED");
                    if (result.FailedTracks.Count > 0)
                        return DeleteWorkerResult.Failure(
                            "部分曲目删除失败，目标歌单已保留。失败 "
                            + result.FailedTracks.Count + " 首。", backupPath);

                    UndoRecord undo = null;
                    if (result.DeletedTracks == 0)
                    {
                        undo = new UndoRecord();
                        UndoEntry undoEntry = new UndoEntry();
                        undoEntry.PlaylistPath = plan.PlaylistPath;
                        undoEntry.ParentPath = Path.GetDirectoryName(
                            plan.PlaylistPath.Replace('/', '\\'));
                        undoEntry.OriginalText = target.OriginalText ?? "";
                        undo.Entries.Add(undoEntry);
                        undo.PnpId = snapshot.PnpId;
                        undo.StorageObjectId = session.StorageObjectId;
                        undo.DeviceName = snapshot.Name;
                        undo.BackupPath = backupPath;
                    }
                    DeleteWorkerResult success = new DeleteWorkerResult();
                    success.Success = true;
                    success.PlaylistPath = plan.PlaylistPath;
                    success.DeletedTracks = result.DeletedTracks;
                    success.Rewrites = plan.Rewrites.Count;
                    success.BackupPath = backupPath;
                    success.Undo = undo;
                    success.StatusText = result.DeletedTracks > 0
                        ? "已删除歌单和 " + result.DeletedTracks + " 首曲目"
                        : "歌单已删除（曲目保留）";
                    return success;
                }
            }
            catch (Exception ex)
            {
                return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
            }
            finally
            {
                if (locked) Preflight.ReleaseSingleInstance();
            }
        }

        private async Task UndoLastDeleteAsync(UndoRecord undo)
        {
            if (undo == null || _busy || _deviceBusy) return;
            if (_deviceSnapshot == null
                || !string.Equals(undo.PnpId, _deviceSnapshot.PnpId,
                    StringComparison.OrdinalIgnoreCase)
                || !string.Equals(undo.StorageObjectId, _deviceSnapshot.StorageObjectId,
                    StringComparison.OrdinalIgnoreCase))
            {
                AppDialog.Show(this, "请先连接并扫描原手表后再撤销。", "无法撤销",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!_deviceSnapshot.HasApproval)
            {
                DialogResult answer = AppDialog.Show(this,
                    "撤销需要写入许可。创建并删除一个临时歌单来验证写入，继续？",
                    "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
                if (!await VerifyWriteAsync(_deviceSnapshot)) return;
            }

            _busy = true;
            UpdateSelectionSummary();
            string error = null;
            int restoredTotal = 0;
            using (BusyDialog busy = new BusyDialog("正在撤销删除", "请勿操作其他文件或拔出手表"))
            {
                busy.Shown += async delegate
                {
                    try
                    {
                        await Task.Run((Action)delegate
                        {
                            bool locked = false;
                            try
                            {
                                busy.Report("正在打开手表…", 0, 0);
                                Preflight.AcquireSingleInstance();
                                locked = true;
                                Preflight.RefuseIfExpressRunning();
                                using (WpdSession session = new WpdSession())
                                {
                                    session.Open(undo.PnpId);
                                    if (!string.Equals(session.StorageObjectId,
                                        undo.StorageObjectId, StringComparison.OrdinalIgnoreCase))
                                        throw new InvalidOperationException(
                                            "设备存储已变化，无法撤销。");
                                    WriteApprovalStore.Require(undo.PnpId,
                                        session.StorageObjectId);
                                    GarminPaths paths = GarminDeviceXml.Parse(
                                        session.ReadDeviceXml());
                                    if (!paths.RootTrusted)
                                        throw new InvalidOperationException(
                                            "媒体根不可信，无法撤销。");
                                    int restoredCount = 0;
                                    int total = undo.Entries.Count;
                                    foreach (UndoEntry entry in undo.Entries)
                                    {
                                        if (total > 1)
                                            busy.Report("正在写回歌单…", restoredCount, total);
                                        paths.WriteGuard.ThrowIfNotAllowed(entry.PlaylistPath);
                                        WpdEntry existing = FindDeviceEntry(session,
                                            entry.PlaylistPath);
                                        if (existing != null)
                                            throw new InvalidOperationException(
                                                "同名歌单已存在，未覆盖：" + entry.PlaylistPath);
                                        string parentPath = entry.ParentPath;
                                        if (string.IsNullOrEmpty(parentPath))
                                            parentPath = paths.PlaylistRoot;
                                        WpdEntry parent = FindDeviceFolder(session, parentPath);
                                        if (parent == null)
                                            throw new InvalidOperationException(
                                                "歌单目录不存在，无法撤销。");
                                        string name = Path.GetFileName(
                                            entry.PlaylistPath.Replace('/', '\\'));

                                        session.WriteTextFile(parent.ObjectId, name,
                                            entry.OriginalText);
                                        WpdEntry restored = FindDeviceEntry(session,
                                            entry.PlaylistPath);
                                        if (restored == null || !PlaylistMatches(
                                            entry.OriginalText,
                                            session.ReadTextFile(restored.ObjectId)))
                                            throw new InvalidOperationException(
                                                "撤销写入校验失败：" + entry.PlaylistPath);
                                        restoredCount++;
                                        OperationLog.Write("ui-undo-delete", undo.DeviceName,
                                            "restore=" + entry.PlaylistPath, "UNDO_OK");
                                    }
                                    restoredTotal = restoredCount;
                                }
                            }
                            finally
                            {
                                if (locked) Preflight.ReleaseSingleInstance();
                            }
                        });
                        PruneUiBackups(null);
                        _lastUndo = null;
                        SetStatus("已撤销删除 · 已恢复 " + restoredTotal + " 个歌单", Theme.Green);
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        SetStatus("撤销失败：" + ex.Message, Theme.Danger);
                        OperationLog.Write("ui-undo-delete", undo.DeviceName,
                            "restore=" + undo.FirstPlaylistPath, "UNDO_FAILED: " + ex.Message);
                    }
                    finally { busy.Finish(); }
                };
                busy.ShowDialog(this);
            }
            _busy = false;
            await RefreshDeviceAsync();
            UpdateSelectionSummary();
            if (error != null)
                AppDialog.Show(this, "撤销失败：\n" + error, "未恢复歌单",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private async Task RefreshDeviceAsync(string keepPlaylistPath = null)
        {
            if (_deviceBusy) return;
            _deviceSnapshot = null;
            _deviceIndex = null;
            await ShowDeviceViewAsync(_deviceView);
            if (!string.IsNullOrEmpty(keepPlaylistPath) && _watchMode)
            {
                PlaylistInfo playlist = FindDevicePlaylist(keepPlaylistPath);
                if (playlist != null)
                {
                    _devicePlaylistDetail = playlist;
                    RenderDeviceView();
                }
            }
        }

        private bool IsLocalPlaylistsPage()
        {
            return !_watchMode && !_settingsMode && _view == LocalView.Playlists
                && string.IsNullOrEmpty(_detailType);
        }

        private void ScheduleDevicePresenceCheck()
        {
            if (_deviceChangeTimer == null) return;
            _deviceChangeTimer.Stop();
            _deviceChangeTimer.Start();
        }

        private void SetWatchStatus(string text, Color color)
        {
            if (_watchStatusLabel == null) return;
            _watchStatusLabel.Text = text;
            _watchStatusLabel.ForeColor = color;
        }

        // 开始一次后台读取时初始化侧栏进度条。上次成功读取的对象数用作总量估算；
        // 没有基线（首次读取该设备）时退化为不确定态，只报已发现对象数。
        private void BeginWatchReadProgress(string pnpId)
        {
            _watchReadCount = 0;
            _watchReadStarted = DateTime.Now;
            _watchReadProgressActive = true;
            _watchReadExpected = 0;
            int baseline = 0;
            try { baseline = ScanBaseline.Load(pnpId).ObjectCount; }
            catch (Exception) { baseline = 0; }
            if (_watchProgressBar == null) return;
            if (baseline >= 40)
            {
                _watchReadExpected = baseline;
                _watchProgressBar.Begin(baseline);
                SetWatchStatus("正在读取手表… 计算中…", Theme.Fg3);
            }
            else
            {
                _watchProgressBar.BeginIndeterminate();
                SetWatchStatus("正在读取手表… 首次读取，无法预估", Theme.Fg3);
            }
        }

        private void UpdateWatchReadProgress(int count)
        {
            _watchReadCount = count;
            if (!_watchReadProgressActive) return;
            double elapsed = (DateTime.Now - _watchReadStarted).TotalSeconds;
            if (_watchReadExpected > 0 && count > _watchReadExpected)
            {
                // 设备对象变多（刚导入过）：放宽估算，避免长时间停在 99%。
                _watchReadExpected = (int)Math.Ceiling(count * 1.06);
                if (_watchProgressBar != null) _watchProgressBar.Maximum = _watchReadExpected;
            }
            if (_watchProgressBar != null && _watchReadExpected > 0)
            {
                int value = Math.Min(count, _watchReadExpected);
                _watchProgressBar.Value = value;
                int percent = (int)Math.Round(100.0 * value / _watchReadExpected);
                if (percent > 99) percent = 99;
                double rate = elapsed > 1.5 && count > 0 ? count / elapsed : 0;
                string eta;
                if (rate <= 0)
                    eta = "计算中…";
                else
                {
                    double remain = (_watchReadExpected - count) / rate;
                    eta = remain <= 1 ? "即将完成" : FormatEta(remain);
                }
                SetWatchStatus("读取 " + percent + "% · 约剩 " + eta, Theme.Fg3);
            }
            else
            {
                SetWatchStatus("已发现 " + count + " 个对象 · 已用 "
                    + FormatEta(elapsed), Theme.Fg3);
            }
            if (_watchMode && _deviceSnapshot == null && _deviceList != null)
                _deviceList.EmptySubtitle = "已发现 " + count + " 个对象 · 读取完成后自动显示";
        }

        private void EndWatchReadProgress()
        {
            _watchReadProgressActive = false;
            if (_watchProgressBar != null) _watchProgressBar.Stop();
        }

        private static string FormatEta(double seconds)
        {
            if (seconds < 1) return "0 秒";
            int total = (int)Math.Ceiling(seconds);
            if (total >= 3600)
                return string.Format("{0}:{1:00}:{2:00}", total / 3600, (total % 3600) / 60, total % 60);
            if (total >= 60) return string.Format("{0}:{1:00}", total / 60, total % 60);
            return total + " 秒";
        }

        private void InvalidateDeviceSnapshot(string note)
        {
            _deviceSnapshot = null;
            _deviceIndex = null;
            _devicePlaylistDetail = null;
            _watchDataAt = null;
            _watchCompareNote = note ?? "";
        }

        private async Task CheckDevicePresenceAsync()
        {
            if (_deviceAutoReadRunning || IsDisposed) return;
            WpdDeviceInfo device = null;
            try { device = await Task.Run(new Func<WpdDeviceInfo>(FindGarminDevice)); }
            catch (Exception) { return; }
            if (IsDisposed) return;
            if (device == null)
            {
                if (_deviceSnapshot == null) return;
                await Task.Delay(1500);
                if (IsDisposed) return;
                try { device = await Task.Run(new Func<WpdDeviceInfo>(FindGarminDevice)); }
                catch (Exception) { return; }
                if (IsDisposed) return;
                if (device != null)
                {
                    SetWatchStatus((string.IsNullOrEmpty(_deviceSnapshot.Name)
                        ? "手表" : _deviceSnapshot.Name) + " · 已连接", Theme.Green);
                    return;
                }
                InvalidateDeviceSnapshot("手表已断开");
                SetWatchStatus("手表未连接", Theme.Fg4);
                if (_watchMode) RenderDeviceView();
                else if (IsLocalPlaylistsPage()) RenderList();
                return;
            }
            bool sameDevice = _deviceSnapshot != null
                && string.Equals(device.PnpId, _deviceSnapshot.PnpId,
                    StringComparison.OrdinalIgnoreCase);
            if (!sameDevice)
            {
                if (_busy || _deviceBusy)
                {
                    ScheduleDevicePresenceCheck();
                    return;
                }
                if (_deviceSnapshot != null) InvalidateDeviceSnapshot("正在读取手表…");
                await BackgroundDeviceReadAsync();
            }
            else
            {
                SetWatchStatus((string.IsNullOrEmpty(_deviceSnapshot.Name)
                    ? "手表" : _deviceSnapshot.Name) + " · 已连接", Theme.Green);
            }
        }

        private void RestartWatchCompare()
        {
            if (_deviceAutoReadRunning)
            {
                SetStatus("正在读取手表，请稍候…");
                return;
            }
            if (_busy || _deviceBusy)
            {
                SetStatus("正在处理其他任务，请稍候再对比");
                return;
            }
            if (StaleScanActive())
            {
                SetStatus("上一次手表读取仍未结束，请稍候再试");
                return;
            }
            InvalidateDeviceSnapshot("正在读取手表…");
            Task ignored = BackgroundDeviceReadAsync();
        }

        // 插表后自动读取手表并与本地歌单对比（不弹窗，侧栏显示进度）。
        private async Task BackgroundDeviceReadAsync()
        {
            if (_deviceAutoReadRunning || IsDisposed) return;
            if (_busy || _deviceBusy) return;
            if (StaleScanActive()) return;
            WpdDeviceInfo device = null;
            try { device = await Task.Run(new Func<WpdDeviceInfo>(FindGarminDevice)); }
            catch (Exception) { return; }
            if (IsDisposed) return;
            if (device == null)
            {
                _watchCompareNote = "手表未连接，未对比";
                SetWatchStatus("手表未连接", Theme.Fg4);
                if (IsLocalPlaylistsPage()) RenderList();
                return;
            }
            if (_deviceBusy) return;
            _deviceAutoReadRunning = true;
            _deviceBusy = true;
            _watchCompareNote = "正在读取手表…";
            BeginWatchReadProgress(device.PnpId);
            if (IsLocalPlaylistsPage()) RenderList();

            DeviceSnapshot snapshot = null;
            string error = null;
            bool timedOut = false;
            long lastReport = 0;
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                try
                {
                    Task<DeviceSnapshot> scan = Task.Run(delegate
                    {
                        return ScanDeviceCore(delegate(int count)
                        {
                            long now = Environment.TickCount;
                            if (now - lastReport < 250) return;
                            lastReport = now;
                            try
                            {
                                BeginInvoke(new Action(delegate
                                {
                                    if (!_deviceAutoReadRunning) return;
                                    UpdateWatchReadProgress(count);
                                }));
                            }
                            catch (Exception) { }
                        }, cts.Token);
                    });
                    DateTime deadline = DateTime.UtcNow.AddSeconds(DeviceScanTimeoutSeconds);
                    while (!scan.IsCompleted)
                    {
                        await Task.Delay(200);
                        if (IsDisposed)
                        {
                            cts.Cancel();
                            TrackStaleDeviceScan(scan);
                            return;
                        }
                        if (DateTime.UtcNow >= deadline)
                        {
                            timedOut = true;
                            break;
                        }
                    }
                    if (timedOut)
                    {
                        // 先请后台停止枚举；能停下来就不必再登记为遗留任务。
                        cts.Cancel();
                        await WaitForScanStopAsync(scan);
                        if (!scan.IsCompleted) TrackStaleDeviceScan(scan);
                    }
                    else
                    {
                        try { snapshot = await scan; }
                        catch (Exception ex) { error = ex.Message; }
                    }
                }
                finally
                {
                    _deviceAutoReadRunning = false;
                    _deviceBusy = false;
                    EndWatchReadProgress();
                }
            }
            if (IsDisposed) return;
            if (snapshot != null && snapshot.Report != null)
            {
                _deviceSnapshot = snapshot;
                _deviceIndex = PlaylistIndex.Build(snapshot.Report.Playlists);
                _watchDataAt = DateTime.Now;
                _watchCompareNote = "";
                SetWatchStatus((string.IsNullOrEmpty(snapshot.Name)
                    ? "手表" : snapshot.Name) + " · 已连接", Theme.Green);
                if (_deviceStorageBar != null && snapshot.Capacity > 0)
                    _deviceStorageBar.SetData(snapshot.Capacity, snapshot.FreeSpace,
                        snapshot.Report.TotalTrackBytes);
            }
            else
            {
                _watchCompareNote = timedOut ? "读取手表超时"
                    : "读取手表失败：" + (string.IsNullOrEmpty(error) ? "未知错误" : error);
                SetWatchStatus("手表 · 读取失败", Theme.Amber);
            }
            if (_watchMode) RenderDeviceView();
            else if (IsLocalPlaylistsPage()) RenderList();
        }

        private static bool PlansMatch(DeletePlan left, DeletePlan right)
        {
            if (left.Mode != right.Mode) return false;
            if (!string.Equals(DevicePaths.Normalize(left.PlaylistPath),
                DevicePaths.Normalize(right.PlaylistPath), StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.Equals(left.PlaylistObjectId, right.PlaylistObjectId,
                StringComparison.Ordinal)) return false;
            if (!SameSet(left.TrackPaths, right.TrackPaths)) return false;
            if (!SameSet(left.SharedTrackPaths, right.SharedTrackPaths)) return false;
            if (left.Rewrites.Count != right.Rewrites.Count) return false;
            foreach (PlaylistRewrite rewrite in left.Rewrites)
            {
                bool found = false;
                foreach (PlaylistRewrite other in right.Rewrites)
                    if (string.Equals(DevicePaths.Normalize(rewrite.PlaylistPath),
                        DevicePaths.Normalize(other.PlaylistPath),
                        StringComparison.OrdinalIgnoreCase)
                        && string.Equals(rewrite.ObjectId, other.ObjectId,
                            StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            return true;
        }

        private static bool SameSet(IList<string> left, IList<string> right)
        {
            if (left.Count != right.Count) return false;
            Dictionary<string, int> map = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            foreach (string value in left)
            {
                string key = DevicePaths.Normalize(value);
                int count;
                map.TryGetValue(key, out count);
                map[key] = count + 1;
            }
            foreach (string value in right)
            {
                string key = DevicePaths.Normalize(value);
                int count;
                if (!map.TryGetValue(key, out count) || count == 0) return false;
                map[key] = count - 1;
            }
            return true;
        }

        private static bool PlaylistMatches(string expected, string actual)
        {
            try
            {
                IList<PlaylistEntry> left = M3uCodec.Parse(expected ?? "", "");
                IList<PlaylistEntry> right = M3uCodec.Parse(actual ?? "", "");
                if (left.Count != right.Count) return false;
                for (int i = 0; i < left.Count; i++)
                    if (!string.Equals(DevicePaths.Normalize(left[i].Path),
                        DevicePaths.Normalize(right[i].Path),
                        StringComparison.OrdinalIgnoreCase))
                        return false;
                return true;
            }
            catch
            {
                return string.Equals(expected ?? "", actual ?? "", StringComparison.Ordinal);
            }
        }

        private static PlaylistInfo FindPlaylistByPath(ScanReport report, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (PlaylistInfo playlist in report.Playlists)
                if (string.Equals(DevicePaths.Normalize(playlist.File.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return playlist;
            return null;
        }

        private static WpdEntry FindDeviceEntry(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry entry in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(entry.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }

        private static WpdEntry FindDeviceFolder(IWpdSession session, string path)
        {
            WpdEntry entry = FindDeviceEntry(session, path);
            return entry != null && entry.IsFolder ? entry : null;
        }

        private static string UiBackupRoot()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager", "backups");
        }

        private static void PruneUiBackups(string keepPath)
        {
            try
            {
                string root = Path.GetFullPath(UiBackupRoot());
                if (!Directory.Exists(root)) return;
                string keep = null;
                if (!string.IsNullOrEmpty(keepPath))
                {
                    keep = Path.GetFullPath(keepPath);
                    if (!keep.StartsWith(root + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                        keep = null;
                }
                foreach (string dir in Directory.GetDirectories(root))
                {
                    if (keep != null && string.Equals(Path.GetFullPath(dir), keep,
                        StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(dir, true); }
                    catch { }
                }
            }
            catch { }
        }

        private static int CountDanglingDevice(PlaylistInfo playlist)
        {
            int count = 0;
            foreach (PlaylistEntry entry in playlist.Entries)
                if (entry.IsDangling) count++;
            return count;
        }

        private void RenderFolderBrowser()
        {
            string current = LibraryIndex.NormalizePath(_detailFolder);
            List<string> subfolders = new List<string>();
            try
            {
                foreach (string dir in Directory.GetDirectories(current))
                {
                    string name = Path.GetFileName(dir);
                    if (string.Equals(name, "$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, "System Volume Information",
                            StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        FileAttributes attributes = File.GetAttributes(dir);
                        if ((attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                        if ((attributes & FileAttributes.System) == FileAttributes.System) continue;
                    }
                    catch { }
                    subfolders.Add(LibraryIndex.NormalizePath(dir));
                }
            }
            catch { }
            subfolders.Sort(StringComparer.OrdinalIgnoreCase);

            List<LocalTrack> tracks = new List<LocalTrack>();
            foreach (LocalTrack track in _index.Tracks)
            {
                string parent = Path.GetDirectoryName(track.Path);
                if (!string.Equals(LibraryIndex.NormalizePath(parent), current,
                    StringComparison.OrdinalIgnoreCase)) continue;
                if (!MatchesTrack(track) || !MatchesFilter(track)) continue;
                tracks.Add(track);
            }
            tracks.Sort(CompareTracks);

            _list.SetColumns(FolderBrowserColumns());
            _list.ActivateOnClick = false;
            List<LibraryListRow> rows = new List<LibraryListRow>();
            List<string> shownFolders = new List<string>();
            foreach (string dir in subfolders)
                if (MatchesSearch(FolderDisplayName(dir)) || MatchesSearch(dir))
                    shownFolders.Add(dir);
            if (shownFolders.Count > 0)
            {
                LibraryListRow header = new LibraryListRow();
                header.IsGroupHeader = true;
                header.GroupTitle = "子文件夹 · " + shownFolders.Count + " 个";
                rows.Add(header);
                foreach (string dir in shownFolders) rows.Add(BuildFolderBrowserRow(dir));
            }
            if (tracks.Count > 0)
            {
                LibraryListRow header = new LibraryListRow();
                header.IsGroupHeader = true;
                header.GroupTitle = "音频文件 · " + tracks.Count + " 首";
                rows.Add(header);
                foreach (LocalTrack track in tracks) rows.Add(BuildFolderTrackRow(track));
            }
            _list.EmptyTitle = "这个文件夹是空的";
            _list.EmptySubtitle = "把音乐放进来后重新扫描音乐库";
            _list.SetRows(rows);
            _countLabel.Text = shownFolders.Count + " 个文件夹 · " + tracks.Count + " 首";
            _title.Text = "文件夹 · " + FolderDisplayName(current);
            _subtitle.Text = current + " · " + tracks.Count + " 首";
            _backButton.Visible = true;
            _groupBox.Visible = false;
            _removeFolderButton.Visible = false;
            UpdateSelectionSummary();
        }

        private LibraryListRow BuildFolderBrowserRow(string path)
        {
            int count = CountTracksUnder(path);
            LibraryListRow row = new LibraryListRow();
            row.Tag = path;
            row.Title = FolderDisplayName(path);
            row.Subtitle = path;
            row.Initial = "夹";
            row.CoverColor = Theme.Fg4;
            row.Status = "文件夹";
            row.StatusColor = Theme.Fg3;
            row.Cells = new string[] { row.Title, "文件夹", count + " 首", "", "", "文件夹" };
            return row;
        }

        private LibraryListRow BuildFolderTrackRow(LocalTrack track)
        {
            string status;
            Color color;
            TrackStatus(track, out status, out color);
            LibraryListRow row = new LibraryListRow();
            row.Tag = track;
            row.ArtKey = track.ArtKey;
            row.Title = track.DisplayTitle();
            row.Subtitle = track.Path;
            row.Initial = InitialOf(track.DisplayAlbum(), track.DisplayTitle());
            row.CoverColor = ColorFor(track.DisplayAlbum() + track.DisplayTitle());
            row.Status = status;
            row.StatusColor = color;
            row.Cells = new string[]
            {
                row.Title,
                "音频",
                "",
                Theme.FormatDuration(track.DurationTicks),
                Theme.FormatBytes(track.Size),
                status
            };
            return row;
        }

        private static IList<LibraryListColumn> FolderBrowserColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("名称", 0, false, false),
                new LibraryListColumn("类型", 70, false, false),
                new LibraryListColumn("曲目", 60, true, false),
                new LibraryListColumn("时长", 60, true, false),
                new LibraryListColumn("大小", 70, true, false),
                new LibraryListColumn("状态", 86, false, true)
            };
        }

        private static string FolderDisplayName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string trimmed = path.TrimEnd('\\', '/');
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? trimmed : name;
        }

        private int CountTracksUnder(string folder)
        {
            int count = 0;
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*",
                    SearchOption.AllDirectories))
                    if (IsAudioFile(file)) count++;
            }
            catch { }
            return count;
        }

        private bool IsWatchedRoot(string path)
        {
            return _index != null && _index.FindFolder(path) != null;
        }

        private bool IsUnderAnyWatchedRoot(string path)
        {
            if (_index == null) return false;
            foreach (LibraryFolder folder in _index.Folders)
                if (LibraryIndex.IsUnder(path, folder.Root)) return true;
            return false;
        }

        private void GoBack()
        {
            if (_watchMode)
            {
                if (_devicePlaylistDetail != null)
                {
                    _devicePlaylistDetail = null;
                    RenderDeviceView();
                }
                return;
            }
            if (_detailType == "folder" && !IsWatchedRoot(_detailFolder))
            {
                string parent = Path.GetDirectoryName(LibraryIndex.NormalizePath(_detailFolder));
                if (!string.IsNullOrEmpty(parent) && IsUnderAnyWatchedRoot(parent))
                {
                    _detailFolder = parent;
                    RenderList();
                    return;
                }
            }
            ShowLocalView(_view);
        }

        private void OnItemActivated(object sender, LibraryListRowEventArgs e)
        {
            LibraryListRow row = e.Row;
            string folderPath = row.Tag as string;
            if (folderPath != null)
            {
                _detailFolder = folderPath;
                RenderList();
                return;
            }
            AlbumEntry album = row.Tag as AlbumEntry;
            if (album != null)
            {
                OpenDetail("album", album.Name, album.Artist, null);
                return;
            }
            ArtistEntry artist = row.Tag as ArtistEntry;
            if (artist != null)
            {
                OpenDetail("artist", artist.Name, null, null);
                return;
            }
            LibraryFolder folder = row.Tag as LibraryFolder;
            if (folder != null)
            {
                OpenDetail("folder", folder.Root, null, folder.Root);
                return;
            }
            WplPlaylist playlist = row.Tag as WplPlaylist;
            if (playlist != null)
            {
                _detailPlaylistPath = playlist.FilePath;
                OpenDetail("playlist", playlist.Name, null, null);
                return;
            }
            LocalTrack track = row.Tag as LocalTrack;
            if (track != null) RevealInExplorer(track.Path);
        }

        private void OpenDetail(string type, string name, string artist, string folder)
        {
            _detailType = type;
            _detailName = name ?? "";
            _detailArtist = artist ?? "";
            _detailFolder = folder ?? "";
            RenderList();
        }

        private void RenderList()
        {
            if (_watchMode)
            {
                RenderDeviceView();
                return;
            }
            if (_settingsMode) return;
            if (_list == null) return;
            _backButton.Visible = !string.IsNullOrEmpty(_detailType);
            _removeFolderButton.Visible = false;
            if (_importPlaylistButton != null)
                _importPlaylistButton.Visible = string.IsNullOrEmpty(_detailType)
                    && _view == LocalView.Playlists;
            if (_newPlaylistButton != null)
                _newPlaylistButton.Visible = string.IsNullOrEmpty(_detailType)
                    && _view == LocalView.Playlists;
            if (_compareButton != null)
                _compareButton.Visible = string.IsNullOrEmpty(_detailType)
                    && _view == LocalView.Playlists;
            _groupBox.Visible = _detailType == null && _view == LocalView.Songs;
            if (_chips != null) _chips.Visible = _view != LocalView.Playlists;
            _list.ActivateOnClick = false;
            int titleLeft = _backButton.Visible ? 34 : 0;
            _title.Location = new Point(titleLeft, 0);
            _subtitle.Location = new Point(titleLeft + 1, 32);
            _title.Text = DetailTitle();
            _subtitle.Text = DetailSubtitle();

            if (!string.IsNullOrEmpty(_detailType))
            {
                if (_detailType == "playlist") RenderPlaylistDetail();
                else RenderDetail();
                return;
            }

            if (_view == LocalView.Songs)
            {
                RenderTracks(_index.Tracks, true);
            }
            else if (_view == LocalView.Recent)
            {
                List<LocalTrack> recent = new List<LocalTrack>(_index.Tracks);
                recent.Sort(delegate(LocalTrack a, LocalTrack b)
                {
                    return b.AddedAtUtcTicks.CompareTo(a.AddedAtUtcTicks);
                });
                RenderTracks(recent, false);
            }
            else if (_view == LocalView.Albums)
            {
                RenderAlbums();
            }
            else if (_view == LocalView.Artists)
            {
                RenderArtists();
            }
            else if (_view == LocalView.Folders)
            {
                RenderFolders();
            }
            else
            {
                RenderPlaylists();
            }
            UpdateSelectionSummary();
        }

        private string DetailTitle()
        {
            if (_detailType == "album") return "专辑 · " + _detailName;
            if (_detailType == "artist") return "歌手 · " + _detailName;
            if (_detailType == "folder") return "文件夹 · " + FolderDisplayName(_detailFolder);
            if (_view == LocalView.Recent) return "最近添加";
            if (_view == LocalView.Songs) return "歌曲";
            if (_view == LocalView.Albums) return "专辑";
            if (_view == LocalView.Artists) return "歌手";
            if (_view == LocalView.Playlists) return "歌单";
            return "文件夹";
        }

        private string DetailSubtitle()
        {
            if (_index.Folders.Count == 0) return "添加一个音乐文件夹开始";
            if (_detailType == "folder") return _detailFolder;
            if (!string.IsNullOrEmpty(_detailType)) return "";
            if (_view == LocalView.Songs) return _index.Tracks.Count + " 首曲目 · " + _index.Folders.Count + " 个文件夹";
            if (_view == LocalView.Recent) return "按添加时间排序";
            if (_view == LocalView.Albums) return "按专辑聚合";
            if (_view == LocalView.Artists) return "按歌手聚合";
            if (_view == LocalView.Playlists) return "本地歌单";
            return "只索引，不改动原文件";
        }

        private void RenderTracks(IEnumerable<LocalTrack> source, bool allowGroup)
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            foreach (LocalTrack track in source)
                if (MatchesTrack(track) && MatchesFilter(track)) tracks.Add(track);

            _list.SetColumns(TrackColumns());
            List<LibraryListRow> rows = new List<LibraryListRow>();
            if (allowGroup && _group != "none")
            {
                Dictionary<string, List<LocalTrack>> groups =
                    new Dictionary<string, List<LocalTrack>>(StringComparer.OrdinalIgnoreCase);
                foreach (LocalTrack track in tracks)
                {
                    string key = GroupKey(track);
                    List<LocalTrack> list;
                    if (!groups.TryGetValue(key, out list))
                    {
                        list = new List<LocalTrack>();
                        groups[key] = list;
                    }
                    list.Add(track);
                }
                List<string> keys = new List<string>(groups.Keys);
                keys.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string key in keys)
                {
                    LibraryListRow header = new LibraryListRow();
                    header.IsGroupHeader = true;
                    header.GroupTitle = key;
                    header.GroupCount = groups[key].Count;
                    rows.Add(header);
                    groups[key].Sort(CompareTracks);
                    foreach (LocalTrack track in groups[key]) rows.Add(BuildTrackRow(track));
                }
            }
            else
            {
                if (_view != LocalView.Recent) tracks.Sort(CompareTracks);
                foreach (LocalTrack track in tracks) rows.Add(BuildTrackRow(track));
            }
            _list.EmptyTitle = _index.Folders.Count == 0 ? "还没有音乐文件夹" : "没有匹配的歌曲";
            _list.EmptySubtitle = _index.Folders.Count == 0
                ? "点左下角「添加文件夹」开始" : "换个关键词或筛选条件";
            _list.SetRows(rows);
            _countLabel.Text = tracks.Count + " 首";
            _subtitle.Text = DetailSubtitle();
        }

        private void RenderDetail()
        {
            if (_detailType == "folder")
            {
                RenderFolderBrowser();
                return;
            }
            List<LocalTrack> source;
            if (_detailType == "album")
            {
                source = new List<LocalTrack>();
                foreach (LocalTrack track in _index.Tracks)
                    if (string.Equals(track.DisplayAlbum(), _detailName, StringComparison.OrdinalIgnoreCase)
                        && (string.IsNullOrEmpty(_detailArtist)
                            || string.Equals(DetailArtist(track), _detailArtist, StringComparison.OrdinalIgnoreCase)))
                        source.Add(track);
            }
            else if (_detailType == "artist")
            {
                source = new List<LocalTrack>();
                foreach (LocalTrack track in _index.Tracks)
                    if (string.Equals(DetailArtist(track), _detailName, StringComparison.OrdinalIgnoreCase))
                        source.Add(track);
            }
            else
            {
                source = new List<LocalTrack>();
                foreach (LocalTrack track in _index.Tracks)
                    if (LibraryIndex.IsUnder(track.Path, _detailFolder)) source.Add(track);
            }
            List<LocalTrack> filtered = new List<LocalTrack>();
            foreach (LocalTrack track in source)
                if (MatchesTrack(track) && MatchesFilter(track)) filtered.Add(track);
            filtered.Sort(CompareTracks);
            _list.SetColumns(TrackColumns());
            List<LibraryListRow> rows = new List<LibraryListRow>();
            foreach (LocalTrack track in filtered) rows.Add(BuildTrackRow(track));
            _list.EmptyTitle = "没有匹配的歌曲";
            _list.EmptySubtitle = "换个关键词或筛选条件";
            _list.SetRows(rows);
            _countLabel.Text = filtered.Count + " 首";
            _subtitle.Text = DetailSubtitleForDetail(filtered);
        }

        private string DetailSubtitleForDetail(List<LocalTrack> tracks)
        {
            if (_detailType == "album")
                return _detailArtist + " · " + tracks.Count + " 首 · " + SumDuration(tracks);
            if (_detailType == "artist")
            {
                HashSet<string> albums = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (LocalTrack track in tracks) albums.Add(track.DisplayAlbum());
                return albums.Count + " 张专辑 · " + tracks.Count + " 首";
            }
            if (_detailType == "folder") return tracks.Count + " 首 · 只索引，不改动原文件";
            return "";
        }

        private void RenderAlbums()
        {
            List<LocalTrack> filtered = new List<LocalTrack>();
            foreach (LocalTrack track in _index.Tracks)
                if (MatchesFilter(track)) filtered.Add(track);
            Dictionary<string, AlbumEntry> map =
                new Dictionary<string, AlbumEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in filtered)
            {
                string key = track.DisplayAlbum() + "\u0001" + DetailArtist(track);
                AlbumEntry entry;
                if (!map.TryGetValue(key, out entry))
                {
                    entry = new AlbumEntry();
                    entry.Name = track.DisplayAlbum();
                    entry.Artist = DetailArtist(track);
                    map[key] = entry;
                }
                entry.Tracks.Add(track);
            }
            List<AlbumEntry> albums = new List<AlbumEntry>(map.Values);
            albums.Sort(delegate(AlbumEntry a, AlbumEntry b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            _list.SetColumns(AlbumColumns());
            List<LibraryListRow> rows = new List<LibraryListRow>();
            int count = 0;
            foreach (AlbumEntry album in albums)
            {
                if (!MatchesSearch(album.Name) && !MatchesSearch(album.Artist)) continue;
                rows.Add(BuildAlbumRow(album));
                count++;
            }
            _list.EmptyTitle = "没有匹配的专辑";
            _list.EmptySubtitle = _index.Folders.Count == 0 ? "先添加音乐文件夹" : "换个关键词或筛选条件";
            _list.SetRows(rows);
            _countLabel.Text = count + " 张专辑";
            _subtitle.Text = "按专辑聚合 · " + count + " 张";
        }

        private void RenderArtists()
        {
            Dictionary<string, ArtistEntry> map =
                new Dictionary<string, ArtistEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in _index.Tracks)
            {
                if (!MatchesFilter(track)) continue;
                string name = DetailArtist(track);
                ArtistEntry entry;
                if (!map.TryGetValue(name, out entry))
                {
                    entry = new ArtistEntry();
                    entry.Name = name;
                    map[name] = entry;
                }
                entry.Tracks.Add(track);
                entry.Albums.Add(track.DisplayAlbum());
            }
            List<ArtistEntry> artists = new List<ArtistEntry>(map.Values);
            artists.Sort(delegate(ArtistEntry a, ArtistEntry b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            _list.SetColumns(ArtistColumns());
            List<LibraryListRow> rows = new List<LibraryListRow>();
            int count = 0;
            foreach (ArtistEntry artist in artists)
            {
                if (!MatchesSearch(artist.Name)) continue;
                rows.Add(BuildArtistRow(artist));
                count++;
            }
            _list.EmptyTitle = "没有匹配的歌手";
            _list.EmptySubtitle = _index.Folders.Count == 0 ? "先添加音乐文件夹" : "换个关键词或筛选条件";
            _list.SetRows(rows);
            _countLabel.Text = count + " 位歌手";
            _subtitle.Text = "按歌手聚合 · " + count + " 位";
        }

        private void RenderFolders()
        {
            _list.SetColumns(FolderColumns());
            _list.ActivateOnClick = false;
            List<LibraryListRow> rows = new List<LibraryListRow>();
            List<LibraryFolder> folders = new List<LibraryFolder>(_index.Folders);
            folders.Sort(delegate(LibraryFolder a, LibraryFolder b)
            {
                return string.Compare(a.Root, b.Root, StringComparison.OrdinalIgnoreCase);
            });
            int count = 0;
            foreach (LibraryFolder folder in folders)
            {
                if (!MatchesSearch(folder.Root)) continue;
                rows.Add(BuildFolderRow(folder));
                count++;
            }
            _list.EmptyTitle = "还没有监视文件夹";
            _list.EmptySubtitle = "点左下角「添加文件夹」开始";
            _list.SetRows(rows);
            _countLabel.Text = count + " 个文件夹";
            _subtitle.Text = "只索引，不改动原文件";
        }

        private void ReloadWmpPlaylists()
        {
            List<WplPlaylist> list = new List<WplPlaylist>();
            string folder = WplCodec.PlaylistsFolder();
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                foreach (string file in Directory.GetFiles(folder, "*.wpl"))
                {
                    try { list.Add(WplCodec.Read(file)); }
                    catch { }
                }
            }
            list.Sort(delegate(WplPlaylist a, WplPlaylist b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            _wmpPlaylists = list;
        }

        private void StartPlaylistWatching()
        {
            string folder = WplCodec.PlaylistsFolder();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            _playlistDebounce = new System.Threading.Timer(delegate
            {
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        ReloadWmpPlaylists();
                        if (!_watchMode && _view == LocalView.Playlists) RenderList();
                    }));
                }
                catch (Exception) { }
            }, null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
            _playlistWatcher = new FileSystemWatcher(folder, "*.wpl");
            _playlistWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
                | NotifyFilters.Size;
            FileSystemEventHandler changed = delegate { SchedulePlaylistReload(); };
            _playlistWatcher.Created += changed;
            _playlistWatcher.Changed += changed;
            _playlistWatcher.Deleted += changed;
            _playlistWatcher.Renamed += delegate { SchedulePlaylistReload(); };
            _playlistWatcher.EnableRaisingEvents = true;
        }

        private void SchedulePlaylistReload()
        {
            if (_playlistDebounce != null)
                _playlistDebounce.Change(400, System.Threading.Timeout.Infinite);
        }

        private Dictionary<string, LocalTrack> TrackLookup()
        {
            Dictionary<string, LocalTrack> map =
                new Dictionary<string, LocalTrack>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in _index.Tracks)
                map[LibraryIndex.NormalizePath(track.Path)] = track;
            return map;
        }

        private sealed class LocalPlaylistSummary
        {
            public WplPlaylist Playlist;
            public List<LocalTrack> Tracks = new List<LocalTrack>();
            public List<string> UnindexedFolders = new List<string>();
            public int Entries;
            public int Unindexed;
            public int Missing;
            public long DurationTicks;
            public string StatusText = "";
            public Color StatusColor;
        }

        private LocalPlaylistSummary ResolvePlaylist(WplPlaylist playlist,
            Dictionary<string, LocalTrack> byPath)
        {
            LocalPlaylistSummary summary = new LocalPlaylistSummary();
            summary.Playlist = playlist;
            summary.Entries = playlist.Entries.Count;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WplEntry entry in playlist.Entries)
            {
                LocalTrack track;
                byPath.TryGetValue(LibraryIndex.NormalizePath(entry.Path), out track);
                if (track == null)
                {
                    bool exists = false;
                    try { exists = !string.IsNullOrEmpty(entry.Path) && File.Exists(entry.Path); }
                    catch { }
                    if (!exists)
                    {
                        string moved = FindMovedFile(entry.Path);
                        if (moved != null)
                        {
                            entry.Path = moved;
                            LocalTrack movedTrack;
                            if (byPath.TryGetValue(LibraryIndex.NormalizePath(moved),
                                out movedTrack))
                            {
                                if (seen.Add(movedTrack.TrackId))
                                {
                                    summary.Tracks.Add(movedTrack);
                                    summary.DurationTicks += movedTrack.DurationTicks;
                                }
                                continue;
                            }
                            exists = true;
                        }
                    }
                    if (!exists)
                    {
                        summary.Missing++;
                        continue;
                    }
                    summary.Unindexed++;
                    string folder = Path.GetDirectoryName(entry.Path);
                    if (!string.IsNullOrEmpty(folder) && folders.Add(folder))
                        summary.UnindexedFolders.Add(folder);
                    continue;
                }
                if (seen.Add(track.TrackId))
                {
                    summary.Tracks.Add(track);
                    summary.DurationTicks += track.DurationTicks;
                }
            }
            if (summary.Entries == 0)
            {
                summary.StatusText = "空歌单";
                summary.StatusColor = Theme.Fg4;
            }
            else if (summary.Missing > 0)
            {
                summary.StatusText = "缺 " + summary.Missing + " 首";
                summary.StatusColor = Theme.Danger;
            }
            else if (summary.Unindexed > 0)
            {
                summary.StatusText = "未入库 " + summary.Unindexed + " 首";
                summary.StatusColor = Theme.Amber;
            }
            else
            {
                summary.StatusText = "就绪";
                summary.StatusColor = Theme.Green;
            }
            return summary;
        }

        private void RenderPlaylists()
        {
            _list.SetColumns(PlaylistColumns());
            Dictionary<string, LocalTrack> byPath = TrackLookup();
            List<LibraryListRow> rows = new List<LibraryListRow>();
            bool compared = _deviceSnapshot != null && _deviceSnapshot.Report != null
                && _deviceSnapshot.Index != null && _deviceSnapshot.Paths != null;
            PlaylistSyncContext syncContext = compared
                ? new PlaylistSyncContext(_deviceSnapshot.Index, _deviceSnapshot.Ledger,
                    _deviceSnapshot.Paths)
                : null;
            bool orderSensitive = _appSettings != null
                && _appSettings.PlaylistCompareOrderSensitive;
            int inSync = 0;
            int shown = 0;
            foreach (WplPlaylist playlist in _wmpPlaylists)
            {
                if (!MatchesSearch(playlist.Name)) continue;
                LocalPlaylistSummary summary = ResolvePlaylist(playlist, byPath);
                LibraryListRow row = new LibraryListRow();
                row.Tag = playlist;
                row.Title = playlist.Name;
                row.Subtitle = playlist.FilePath;
                LocalTrack cover = null;
                foreach (LocalTrack track in summary.Tracks)
                    if (!string.IsNullOrEmpty(track.ArtKey))
                    {
                        cover = track;
                        break;
                    }
                if (cover != null) row.ArtKey = cover.ArtKey;
                row.Initial = InitialOf(playlist.Name, playlist.Name);
                row.CoverColor = ColorFor(playlist.Name);
                row.Status = summary.StatusText;
                row.StatusColor = summary.StatusColor;
                if (compared && summary.Entries > 0 && summary.Missing == 0
                    && summary.Unindexed == 0 && summary.Tracks.Count > 0
                    && PlaylistSyncComparer.IsInSync(playlist, summary.Tracks, syncContext,
                        orderSensitive))
                {
                    row.SyncBar = true;
                    inSync++;
                }
                row.Cells = new string[]
                {
                    playlist.Name,
                    summary.Entries + " 首",
                    Theme.FormatDuration(summary.DurationTicks),
                    summary.StatusText
                };
                rows.Add(row);
                shown++;
            }
            _list.EmptyTitle = "还没有 Windows Media Player 歌单";
            _list.EmptySubtitle = "在 WMP 里创建歌单，或点「新建歌单…」";
            _list.SetRows(rows);
            _countLabel.Text = shown + " 个歌单";
            string note;
            if (_deviceAutoReadRunning) note = "正在读取手表以对比…";
            else if (compared)
                note = "绿条＝手表已一致 · " + inSync + " 个已同步"
                    + (_watchDataAt != null
                        ? " · 手表数据 " + _watchDataAt.Value.ToString("HH:mm") : "");
            else if (!string.IsNullOrEmpty(_watchCompareNote)) note = _watchCompareNote;
            else note = "手表未连接，未对比";
            _subtitle.Text = "Windows Media Player 歌单 · 未入库＝文件在但文件夹未加入本地库 · "
                + note;
        }

        private WplPlaylist LoadPlaylist(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try { return WplCodec.Read(path); }
            catch { return null; }
        }

        private string FindMovedFile(string missingPath)
        {
            if (string.IsNullOrEmpty(missingPath)) return null;
            string name;
            try { name = Path.GetFileName(missingPath); }
            catch { return null; }
            if (string.IsNullOrEmpty(name)) return null;
            string found;
            if (FileNameFallback().TryGetValue(name, out found) && File.Exists(found))
                return found;
            return null;
        }

        private Dictionary<string, string> FileNameFallback()
        {
            if (_fallbackNames != null
                && (DateTime.UtcNow - _fallbackNamesAt).TotalSeconds < 60)
                return _fallbackNames;
            Dictionary<string, string> map =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in _index.Tracks)
            {
                string name = Path.GetFileName(track.Path);
                if (!string.IsNullOrEmpty(name) && !map.ContainsKey(name))
                    map[name] = track.Path;
            }
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LibraryFolder folder in _index.Folders)
            {
                CollectFileNames(map, visited, folder.Root);
                string parent = null;
                try { parent = Path.GetDirectoryName(folder.Root.TrimEnd('\\', '/')); }
                catch { }
                if (!string.IsNullOrEmpty(parent) && !IsDriveRoot(parent))
                    CollectFileNames(map, visited, parent);
            }
            _fallbackNames = map;
            _fallbackNamesAt = DateTime.UtcNow;
            return map;
        }

        private static void CollectFileNames(Dictionary<string, string> map,
            HashSet<string> visited, string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            string key;
            try { key = Path.GetFullPath(root).TrimEnd('\\', '/'); }
            catch { return; }
            if (!visited.Add(key)) return;
            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*",
                    SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    if (!string.IsNullOrEmpty(name) && !map.ContainsKey(name))
                        map[name] = file;
                    if (map.Count > 50000 || watch.ElapsedMilliseconds > 2000) break;
                }
            }
            catch (Exception) { }
        }

        private static bool IsDriveRoot(string path)
        {
            try
            {
                return string.Equals(Path.GetFullPath(path).TrimEnd('\\', '/') + "\\",
                    Path.GetPathRoot(path), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private void RenderPlaylistDetail()
        {
            WplPlaylist playlist = LoadPlaylist(_detailPlaylistPath);
            if (playlist == null)
            {
                _playlistSummary = null;
                SetStatus("歌单文件不存在或无法读取");
                GoBack();
                return;
            }
            LocalPlaylistSummary summary = ResolvePlaylist(playlist, TrackLookup());
            _playlistSummary = summary;
            Dictionary<string, LocalTrack> byPath = TrackLookup();
            List<LibraryListRow> rows = new List<LibraryListRow>();
            foreach (WplEntry entry in playlist.Entries)
            {
                LocalTrack track;
                byPath.TryGetValue(LibraryIndex.NormalizePath(entry.Path), out track);
                if (track != null)
                {
                    if (MatchesTrack(track)) rows.Add(BuildTrackRow(track));
                    continue;
                }
                string title = "";
                string extension = "";
                long size = 0;
                bool exists = false;
                try
                {
                    title = Path.GetFileNameWithoutExtension(entry.Path);
                    extension = Path.GetExtension(entry.Path);
                    FileInfo info = new FileInfo(entry.Path);
                    exists = info.Exists;
                    if (exists) size = info.Length;
                }
                catch { }
                if (!MatchesSearch(entry.Path) && !MatchesSearch(title)) continue;
                LibraryListRow row = new LibraryListRow();
                row.Tag = entry;
                row.Title = string.IsNullOrEmpty(title) ? entry.Source : title;
                row.Subtitle = entry.Path;
                row.Initial = InitialOf(row.Title, row.Title);
                row.CoverColor = ColorFor(row.Title);
                row.Status = exists ? "未入库" : "缺";
                row.StatusColor = exists ? Theme.Amber : Theme.Danger;
                row.Cells = new string[]
                {
                    row.Title,
                    "—",
                    "—",
                    "--:--",
                    string.IsNullOrEmpty(extension)
                        ? "—" : extension.TrimStart('.').ToUpperInvariant(),
                    exists ? Theme.FormatBytes(size) : "—",
                    row.Status
                };
                rows.Add(row);
            }
            _list.SetColumns(TrackColumns());
            _list.EmptyTitle = "歌单里还没有本地库曲目";
            _list.EmptySubtitle = summary.Unindexed > 0
                ? "文件存在但未加入本地库，可用底栏「收录到本地库」"
                : "在歌曲视图选中曲目，用「添加到歌单」加入";
            _list.SetRows(rows);
            _title.Text = "歌单 · " + playlist.Name;
            _subtitle.Text = playlist.FilePath;
            string counts = rows.Count + " 首";
            if (summary.Unindexed > 0) counts += " · 未入库 " + summary.Unindexed + " 首";
            if (summary.Missing > 0) counts += " · 缺 " + summary.Missing + " 首";
            _countLabel.Text = counts;
        }

        private async Task IndexPlaylistFoldersAsync()
        {
            if (_busy || _deviceBusy) return;
            LocalPlaylistSummary summary = _playlistSummary;
            if (summary == null || summary.UnindexedFolders.Count == 0) return;
            StringBuilder preview = new StringBuilder();
            int shown = 0;
            foreach (string folder in summary.UnindexedFolders)
            {
                if (shown >= 6)
                {
                    preview.Append("\n…");
                    break;
                }
                preview.Append("\n").Append(folder);
                shown++;
            }
            string text = "有 " + summary.Unindexed + " 首文件存在但未加入本地库。"
                + "将把以下文件夹加入并扫描（只索引，不改动文件）：" + preview + "\n\n继续？";
            if (AppDialog.Show(this, text, "收录到本地库", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (string folder in summary.UnindexedFolders)
                _index.AddFolder(folder, true);
            _store.Save(_index);
            _indexVersion++;
            await ScanLibraryAsync();
        }

        private void CreatePlaylistFlow()
        {
            string folder = WplCodec.PlaylistsFolder();
            if (string.IsNullOrEmpty(folder))
            {
                AppDialog.Show(this, "找不到「音乐」文件夹。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (NamePromptDialog dialog = new NamePromptDialog("新建歌单", "歌单名称"))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string name = dialog.Value;
                if (string.IsNullOrEmpty(name)) return;
                try
                {
                    string file = WplCodec.AllocateFile(folder, name);
                    WplCodec.Write(file, name, new string[0]);
                    ReloadWmpPlaylists();
                    RenderList();
                    SetStatus("已创建歌单「" + name + "」");
                }
                catch (Exception ex)
                {
                    AppDialog.Show(this, "创建歌单失败：" + ex.Message, "Garmin Music",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void AddSelectionToPlaylist()
        {
            if (_list == null || _list.SelectedCount == 0) return;
            List<LocalTrack> tracks = new List<LocalTrack>();
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                LocalTrack track = row.Tag as LocalTrack;
                if (track != null) tracks.Add(track);
            }
            if (tracks.Count == 0) return;
            ReloadWmpPlaylists();
            using (PlaylistPickerDialog picker = new PlaylistPickerDialog(_wmpPlaylists, tracks.Count))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (picker.NewPlaylistRequested) CreatePlaylistWithTracks(tracks);
                else if (picker.SelectedPlaylist != null)
                    AppendTracksToPlaylist(picker.SelectedPlaylist.FilePath, tracks);
            }
        }

        private void CreatePlaylistWithTracks(IList<LocalTrack> tracks)
        {
            string folder = WplCodec.PlaylistsFolder();
            if (string.IsNullOrEmpty(folder)) return;
            using (NamePromptDialog dialog = new NamePromptDialog("新建歌单", "歌单名称"))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string name = dialog.Value;
                if (string.IsNullOrEmpty(name)) return;
                try
                {
                    string file = WplCodec.AllocateFile(folder, name);
                    List<string> sources = new List<string>();
                    foreach (LocalTrack track in tracks) sources.Add(track.Path);
                    WplCodec.Write(file, name, sources);
                    ReloadWmpPlaylists();
                    RenderList();
                    SetStatus("已新建歌单「" + name + "」并添加 " + tracks.Count + " 首");
                }
                catch (Exception ex)
                {
                    AppDialog.Show(this, "创建歌单失败：" + ex.Message, "Garmin Music",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void AppendTracksToPlaylist(string path, IList<LocalTrack> tracks)
        {
            try
            {
                WplPlaylist playlist = WplCodec.Read(path);
                HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> sources = new List<string>();
                foreach (WplEntry entry in playlist.Entries)
                {
                    existing.Add(LibraryIndex.NormalizePath(entry.Path));
                    sources.Add(entry.Source);
                }
                int added = 0;
                foreach (LocalTrack track in tracks)
                    if (existing.Add(LibraryIndex.NormalizePath(track.Path)))
                    {
                        sources.Add(track.Path);
                        added++;
                    }
                if (added == 0)
                {
                    SetStatus("所选曲目已在歌单中");
                    return;
                }
                WplCodec.Write(path, playlist.Name, sources);
                ReloadWmpPlaylists();
                if (_view == LocalView.Playlists) RenderList();
                SetStatus("已添加 " + added + " 首到「" + playlist.Name + "」");
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "写入歌单失败：" + ex.Message, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteSelectedLocalPlaylist()
        {
            if (_list == null) return;
            List<WplPlaylist> playlists = new List<WplPlaylist>();
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                WplPlaylist playlist = row.Tag as WplPlaylist;
                if (playlist != null) playlists.Add(playlist);
            }
            if (playlists.Count == 0) return;
            StringBuilder names = new StringBuilder();
            int shown = 0;
            foreach (WplPlaylist playlist in playlists)
            {
                if (shown >= 8)
                {
                    names.Append("\n…共 " + playlists.Count + " 个");
                    break;
                }
                names.Append("\n").Append(playlist.Name);
                shown++;
            }
            string question = "删除选中的 " + playlists.Count + " 个歌单？" + names + "\n\n"
                + "会从 Windows Media Player 歌单文件夹删除对应 .wpl 文件（移入回收站），"
                + "WMP 中也会消失；歌曲文件不受影响。";
            if (AppDialog.Show(this, question, "删除歌单", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string again = "再次确认：即将删除 " + playlists.Count
                + " 个歌单文件并移入回收站。确定继续？";
            if (AppDialog.Show(this, again, "再次确认", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            ShellFileDeleter deleter = new ShellFileDeleter();
            int deleted = 0;
            List<string> failed = new List<string>();
            foreach (WplPlaylist playlist in playlists)
            {
                try
                {
                    deleter.DeleteFile(playlist.FilePath, false);
                    deleted++;
                }
                catch (Exception ex)
                {
                    failed.Add(playlist.Name + "（" + ex.Message + "）");
                }
            }
            ReloadWmpPlaylists();
            RenderList();
            SetStatus("已删除 " + deleted + " 个歌单");
            if (failed.Count > 0)
            {
                StringBuilder message = new StringBuilder();
                message.AppendLine("有 " + failed.Count + " 个歌单删除失败：");
                foreach (string item in failed) message.AppendLine(item);
                AppDialog.Show(this, message.ToString(), "删除歌单",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RemoveSelectedFromPlaylist()
        {
            if (_detailType != "playlist" || string.IsNullOrEmpty(_detailPlaylistPath)) return;
            List<string> selected = new List<string>();
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                LocalTrack track = row.Tag as LocalTrack;
                if (track != null)
                {
                    selected.Add(LibraryIndex.NormalizePath(track.Path));
                    continue;
                }
                WplEntry entry = row.Tag as WplEntry;
                if (entry != null) selected.Add(LibraryIndex.NormalizePath(entry.Path));
            }
            if (selected.Count == 0) return;
            if (AppDialog.Show(this, "从歌单中移除选中的 " + selected.Count + " 首？",
                "Garmin Music", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                WplPlaylist playlist = WplCodec.Read(_detailPlaylistPath);
                HashSet<string> remove = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
                List<string> sources = new List<string>();
                int removed = 0;
                foreach (WplEntry entry in playlist.Entries)
                {
                    string effective = entry.Path;
                    bool exists = false;
                    try { exists = File.Exists(effective); }
                    catch { }
                    if (!exists)
                    {
                        string moved = FindMovedFile(effective);
                        if (moved != null) effective = moved;
                    }
                    if (remove.Contains(LibraryIndex.NormalizePath(effective)))
                    {
                        removed++;
                        continue;
                    }
                    sources.Add(entry.Source);
                }
                WplCodec.Write(_detailPlaylistPath, playlist.Name, sources);
                ReloadWmpPlaylists();
                RenderList();
                SetStatus("已从歌单移除 " + removed + " 首");
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "写入歌单失败：" + ex.Message, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private LibraryListRow BuildTrackRow(LocalTrack track)
        {
            string status;
            Color color;
            TrackStatus(track, out status, out color);
            LibraryListRow row = new LibraryListRow();
            row.Tag = track;
            row.ArtKey = track.ArtKey;
            row.Title = track.DisplayTitle();
            row.Subtitle = track.Path;
            row.Initial = InitialOf(track.DisplayAlbum(), track.DisplayTitle());
            row.CoverColor = ColorFor(track.DisplayAlbum() + track.DisplayTitle());
            row.Status = status;
            row.StatusColor = color;
            row.Cells = new string[]
            {
                row.Title,
                track.DisplayArtist(),
                track.DisplayAlbum(),
                Theme.FormatDuration(track.DurationTicks),
                string.IsNullOrEmpty(track.Codec) ? "—" : track.Codec,
                Theme.FormatBytes(track.Size),
                status
            };
            return row;
        }

        private LibraryListRow BuildAlbumRow(AlbumEntry album)
        {
            string status;
            Color color;
            AggregateStatus(album.Tracks, out status, out color);
            LibraryListRow row = new LibraryListRow();
            row.Tag = album;
            row.ArtKey = FirstArtKey(album.Tracks);
            row.Title = album.Name;
            row.Subtitle = album.Artist;
            row.Initial = InitialOf(album.Name, album.Name);
            row.CoverColor = ColorFor(album.Name + album.Artist);
            row.Status = status;
            row.StatusColor = color;
            row.Cells = new string[]
            {
                album.Name,
                album.Tracks.Count + " 首",
                SumDuration(album.Tracks),
                status
            };
            return row;
        }

        private LibraryListRow BuildArtistRow(ArtistEntry artist)
        {
            string status;
            Color color;
            AggregateStatus(artist.Tracks, out status, out color);
            LibraryListRow row = new LibraryListRow();
            row.Tag = artist;
            row.ArtKey = FirstArtKey(artist.Tracks);
            row.Title = artist.Name;
            row.Subtitle = artist.Albums.Count + " 张专辑";
            row.Initial = InitialOf(artist.Name, artist.Name);
            row.CoverColor = ColorFor(artist.Name);
            row.Status = status;
            row.StatusColor = color;
            row.Cells = new string[]
            {
                artist.Name,
                artist.Albums.Count + " 张",
                artist.Tracks.Count + " 首",
                status
            };
            return row;
        }

        private LibraryListRow BuildFolderRow(LibraryFolder folder)
        {
            int count = 0;
            foreach (LocalTrack track in _index.Tracks)
                if (LibraryIndex.IsUnder(track.Path, folder.Root)) count++;
            LibraryListRow row = new LibraryListRow();
            row.Tag = folder;
            row.ArtKey = "";
            row.Title = folder.Root;
            row.Subtitle = "只索引，不改动原文件";
            row.Initial = "夹";
            row.CoverColor = Theme.Fg4;
            row.Status = folder.Status == LibraryFolderStatus.Online ? "在线"
                : folder.Status == LibraryFolderStatus.Partial ? "部分" : "离线";
            row.StatusColor = folder.Status == LibraryFolderStatus.Online ? Theme.Green
                : folder.Status == LibraryFolderStatus.Partial ? Theme.Amber : Theme.Fg3;
            string scanned = folder.LastScanAtUtcTicks > 0
                ? new DateTime(folder.LastScanAtUtcTicks, DateTimeKind.Utc).ToLocalTime()
                    .ToString("MM-dd HH:mm") : "—";
            row.Cells = new string[] { folder.Root, count + " 首", scanned, row.Status };
            return row;
        }

        private static IList<LibraryListColumn> TrackColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("歌曲", 0, false, false),
                new LibraryListColumn("歌手", 150, false, false),
                new LibraryListColumn("专辑", 170, false, false),
                new LibraryListColumn("时长", 58, true, false),
                new LibraryListColumn("格式", 56, false, false),
                new LibraryListColumn("大小", 70, true, false),
                new LibraryListColumn("状态", 86, false, true)
            };
        }

        private static IList<LibraryListColumn> AlbumColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("专辑 / 歌手", 0, false, false),
                new LibraryListColumn("曲目", 60, true, false),
                new LibraryListColumn("时长", 70, true, false),
                new LibraryListColumn("状态", 90, false, true)
            };
        }

        private static IList<LibraryListColumn> ArtistColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("歌手", 0, false, false),
                new LibraryListColumn("专辑", 64, true, false),
                new LibraryListColumn("曲目", 64, true, false),
                new LibraryListColumn("状态", 90, false, true)
            };
        }

        private static IList<LibraryListColumn> FolderColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("文件夹", 0, false, false),
                new LibraryListColumn("曲目", 64, true, false),
                new LibraryListColumn("最近扫描", 110, false, false),
                new LibraryListColumn("状态", 90, false, true)
            };
        }

        private static IList<LibraryListColumn> PlaylistColumns()
        {
            return new LibraryListColumn[]
            {
                new LibraryListColumn("歌单", 0, false, false),
                new LibraryListColumn("曲目", 64, true, false),
                new LibraryListColumn("时长", 70, true, false),
                new LibraryListColumn("状态", 90, false, true)
            };
        }

        private bool MatchesTrack(LocalTrack track)
        {
            if (_search.Length == 0) return true;
            return Contains(track.DisplayTitle(), _search)
                || Contains(track.DisplayArtist(), _search)
                || Contains(track.DisplayAlbum(), _search)
                || Contains(track.Path, _search);
        }

        private bool MatchesSearch(string value)
        {
            return _search.Length == 0 || Contains(value, _search);
        }

        private static bool Contains(string value, string query)
        {
            return value != null && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool MatchesFilter(LocalTrack track)
        {
            if (_filter == "all") return true;
            if (_filter == "ok") return track.Status == LocalTrackStatus.Ok;
            if (_filter == "missing") return track.Status == LocalTrackStatus.Missing;
            if (_filter == "offline") return track.Status == LocalTrackStatus.Offline
                || track.Status == LocalTrackStatus.CloudOnly;
            if (_filter == "problem") return track.Status == LocalTrackStatus.Unreadable
                || track.Status == LocalTrackStatus.Suspicious;
            return true;
        }

        private string GroupKey(LocalTrack track)
        {
            if (_group == "album") return track.DisplayAlbum();
            if (_group == "artist") return track.DisplayArtist();
            if (_group == "folder")
            {
                string dir = Path.GetDirectoryName(track.Path);
                return string.IsNullOrEmpty(dir) ? "未知文件夹" : dir;
            }
            return "";
        }

        private static int CompareTracks(LocalTrack a, LocalTrack b)
        {
            int cmp = string.Compare(a.DisplayTitle(), b.DisplayTitle(), StringComparison.OrdinalIgnoreCase);
            if (cmp != 0) return cmp;
            return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
        }

        private static string DetailArtist(LocalTrack track)
        {
            return string.IsNullOrEmpty(track.AlbumArtist) ? track.DisplayArtist() : track.AlbumArtist;
        }

        private static string SumDuration(IEnumerable<LocalTrack> tracks)
        {
            long ticks = 0;
            foreach (LocalTrack track in tracks) ticks += track.DurationTicks;
            return Theme.FormatDuration(ticks);
        }

        private static string FirstArtKey(IEnumerable<LocalTrack> tracks)
        {
            foreach (LocalTrack track in tracks)
                if (!string.IsNullOrEmpty(track.ArtKey)) return track.ArtKey;
            return "";
        }

        private static void AggregateStatus(IEnumerable<LocalTrack> tracks, out string text, out Color color)
        {
            bool missing = false, unreadable = false, suspicious = false, unsupported = false, allOk = true;
            foreach (LocalTrack track in tracks)
            {
                if (track.Status == LocalTrackStatus.Missing) missing = true;
                if (track.Status == LocalTrackStatus.Unreadable) unreadable = true;
                if (track.Status == LocalTrackStatus.Suspicious) suspicious = true;
                if (track.Status != LocalTrackStatus.Ok) allOk = false;
                if (!WatchSupported(track)) unsupported = true;
            }
            if (suspicious) { text = "疑似损坏"; color = Theme.Danger; return; }
            if (missing) { text = "有缺失"; color = Theme.Danger; return; }
            if (unreadable) { text = "标签异常"; color = Theme.Amber; return; }
            if (unsupported) { text = "含不支持"; color = Theme.Fg3; return; }
            if (allOk) { text = "正常"; color = Theme.Green; return; }
            text = "异常";
            color = Theme.Amber;
        }

        private static void TrackStatus(LocalTrack track, out string text, out Color color)
        {
            switch (track.Status)
            {
                case LocalTrackStatus.Missing: text = "缺失"; color = Theme.Danger; return;
                case LocalTrackStatus.Offline: text = "离线"; color = Theme.Fg3; return;
                case LocalTrackStatus.CloudOnly: text = "云端"; color = Theme.Blue; return;
                case LocalTrackStatus.Unreadable: text = "标签异常"; color = Theme.Amber; return;
                case LocalTrackStatus.Suspicious: text = "疑似损坏"; color = Theme.Danger; return;
            }
            if (!WatchSupported(track)) { text = "不支持"; color = Theme.Fg3; return; }
            text = "正常";
            color = Theme.Green;
        }

        private static bool WatchSupported(LocalTrack track)
        {
            string ext = Path.GetExtension(track.Path);
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            return ext == ".mp3" || ext == ".mp4" || ext == ".m4a" || ext == ".m4b"
                || ext == ".aac" || ext == ".adts" || ext == ".wav";
        }

        private static string InitialOf(string primary, string fallback)
        {
            string value = string.IsNullOrEmpty(primary) ? fallback : primary;
            return string.IsNullOrEmpty(value) ? "♪" : value.Substring(0, 1).ToUpperInvariant();
        }

        private static Color ColorFor(string text)
        {
            int hash = 0;
            if (!string.IsNullOrEmpty(text))
                for (int i = 0; i < text.Length; i++) hash = (hash * 31 + text[i]) & 0x7fffffff;
            return Palette[hash % Palette.Length];
        }

        private static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(192, 15, 40), Color.FromArgb(15, 118, 110),
            Color.FromArgb(180, 83, 9), Color.FromArgb(29, 78, 216),
            Color.FromArgb(107, 114, 128), Color.FromArgb(124, 58, 237)
        };

        private void UpdateSelectionSummary()
        {
            if (_watchMode)
            {
                int deviceCount = _deviceList == null ? 0 : _deviceList.SelectedCount;
                bool playlistDetailView = _devicePlaylistDetail != null;
                int selectedTracks = 0;
                long selectedBytes = 0;
                int selectedPlaylists = 0;
                if (_deviceList != null)
                {
                    foreach (ListRow row in _deviceList.SelectedItems)
                    {
                        TrackInfo track = row.Tag as TrackInfo;
                        if (track == null)
                        {
                            if (row.Tag is PlaylistInfo) selectedPlaylists++;
                            continue;
                        }
                        selectedTracks++;
                        selectedBytes += (long)track.Size;
                    }
                }
                if (deviceCount == 0)
                    _selectionLabel.Text = "未选择设备内容";
                else if (!playlistDetailView && _deviceView == DeviceView.Duplicates)
                    _selectionLabel.Text = "已选 " + deviceCount + " 组";
                else if (selectedTracks > 0 && (playlistDetailView
                    || _deviceView == DeviceView.Tracks || _deviceView == DeviceView.Orphans))
                    _selectionLabel.Text = "已选 " + selectedTracks + " 首 · "
                        + Theme.FormatBytes(selectedBytes);
                else
                    _selectionLabel.Text = "已选 " + deviceCount + " 项";
                _importButton.Enabled = false;
                _addPlaylistButton.Enabled = false;
                if (_deleteLocalButton != null) _deleteLocalButton.Visible = false;
                if (_removeFolderButton != null) _removeFolderButton.Visible = false;
                if (_folderRemoveButton != null) _folderRemoveButton.Visible = false;
                if (_clearSelectionButton != null)
                {
                    _clearSelectionButton.Visible = deviceCount > 0;
                    _clearSelectionButton.Enabled = deviceCount > 0;
                }
                if (_deviceDetailButton != null)
                {
                    _deviceDetailButton.Enabled = deviceCount == 1;
                    _deviceDetailButton.Visible = true;
                }
                bool selectedPlaylist = playlistDetailView || selectedPlaylists > 0;
                if (_deletePlaylistButton != null)
                {
                    _deletePlaylistButton.Visible = _deviceView == DeviceView.Playlists
                        && _deviceSnapshot != null
                        && (!playlistDetailView || deviceCount == 0);
                    _deletePlaylistButton.Enabled = selectedPlaylist && !_busy && !_deviceBusy;
                    _deletePlaylistButton.Text = selectedPlaylists > 1
                        ? "删除 " + selectedPlaylists + " 个歌单…" : "删除歌单…";
                    _deletePlaylistButton.Width = selectedPlaylists > 1 ? 132 : 100;
                }
                if (_undoDeleteButton != null)
                {
                    bool canUndo = _lastUndo != null && _deviceSnapshot != null
                        && string.Equals(_lastUndo.PnpId, _deviceSnapshot.PnpId,
                            StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_lastUndo.StorageObjectId,
                            _deviceSnapshot.StorageObjectId, StringComparison.OrdinalIgnoreCase);
                    _undoDeleteButton.Visible = canUndo;
                    _undoDeleteButton.Enabled = canUndo && !_busy && !_deviceBusy;
                }
                if (_deviceTracksDeleteButton != null)
                {
                    bool canDeleteTracks = _deviceSnapshot != null && selectedTracks > 0
                        && (playlistDetailView || _deviceView == DeviceView.Tracks
                            || _deviceView == DeviceView.Orphans);
                    _deviceTracksDeleteButton.Visible = canDeleteTracks;
                    _deviceTracksDeleteButton.Enabled = canDeleteTracks && !_busy && !_deviceBusy;
                    _deviceTracksDeleteButton.Text = playlistDetailView
                        ? "删除歌曲…" : "删除曲目…";
                }
                if (_ignoreDuplicatesButton != null)
                {
                    bool duplicateView = !playlistDetailView
                        && _deviceView == DeviceView.Duplicates;
                    bool show = duplicateView && deviceCount > 0
                        && _deviceSnapshot != null;
                    _ignoreDuplicatesButton.Visible = show;
                    _ignoreDuplicatesButton.Enabled = show && !_busy && !_deviceBusy;
                    _ignoreDuplicatesButton.Text = AllSelectedDuplicateGroupsIgnored()
                        ? "取消忽略" : "忽略选中";
                }
                if (_syncPlaylistButton != null) _syncPlaylistButton.Visible = false;
                if (_playlistRemoveButton != null) _playlistRemoveButton.Visible = false;
                if (_playlistIndexButton != null) _playlistIndexButton.Visible = false;
                if (_playlistDeleteButton != null) _playlistDeleteButton.Visible = false;
                return;
            }
            if (_deviceDetailButton != null) _deviceDetailButton.Visible = false;
            if (_deletePlaylistButton != null) _deletePlaylistButton.Visible = false;
            if (_undoDeleteButton != null) _undoDeleteButton.Visible = false;
            if (_deviceTracksDeleteButton != null) _deviceTracksDeleteButton.Visible = false;
            if (_ignoreDuplicatesButton != null) _ignoreDuplicatesButton.Visible = false;
            if (_ignoredDuplicatesButton != null) _ignoredDuplicatesButton.Visible = false;
            if (_syncPlaylistButton != null) _syncPlaylistButton.Visible = false;
            if (_playlistRemoveButton != null) _playlistRemoveButton.Visible = false;
            if (_playlistIndexButton != null) _playlistIndexButton.Visible = false;
            if (_playlistDeleteButton != null) _playlistDeleteButton.Visible = false;
            bool removable = false;
            string removeText = "移出选中文件夹";
            if (_detailType == "folder" && IsWatchedRoot(_detailFolder))
            {
                removable = true;
            }
            else if (_detailType == null && _view == LocalView.Folders
                && _list.SelectedCount == 1)
            {
                LibraryFolder selectedFolder = _list.SelectedItems[0].Tag as LibraryFolder;
                if (selectedFolder != null)
                {
                    removable = true;
                    removeText = "移出选中文件夹";
                }
            }
            if (_removeFolderButton != null) _removeFolderButton.Visible = false;
            bool folderRootView = _detailType == null && _view == LocalView.Folders;
            bool folderDetailView = _detailType == "folder" && IsWatchedRoot(_detailFolder);
            if (_folderRemoveButton != null)
            {
                _folderRemoveButton.Visible = folderRootView || folderDetailView;
                _folderRemoveButton.Enabled = removable;
                _folderRemoveButton.Text = folderDetailView ? "移出监视文件夹" : removeText;
            }
            int count = _list.SelectedCount;
            if (_clearSelectionButton != null)
            {
                _clearSelectionButton.Visible = count > 0;
                _clearSelectionButton.Enabled = count > 0;
            }
            bool playlistsRoot = _detailType == null && _view == LocalView.Playlists;
            if (folderRootView)
                _selectionLabel.Text = count == 0
                    ? "选中文件夹后可移出；双击进入" : "已选 " + count + " 项";
            else if (playlistsRoot)
                _selectionLabel.Text = count == 0
                    ? "双击歌单查看曲目" : "已选 " + count + " 个歌单";
            else
                _selectionLabel.Text = count == 0 ? "未选择歌曲" : "已选 " + count + " 首";
            bool playlistDetail = _detailType == "playlist";
            if (playlistsRoot)
            {
                WplPlaylist selectedPlaylist = count == 1
                    ? _list.SelectedItems[0].Tag as WplPlaylist : null;
                _playlistSummary = selectedPlaylist != null
                    ? ResolvePlaylist(selectedPlaylist, TrackLookup())
                    : null;
            }
            _importButton.Enabled = count > 0 && !_busy && !playlistDetail && !playlistsRoot;
            _importButton.Visible = !playlistDetail && !playlistsRoot;
            if (_deleteLocalButton != null)
            {
                _deleteLocalButton.Visible = count > 0 && !playlistDetail && !playlistsRoot;
                _deleteLocalButton.Enabled = count > 0 && !_busy && !_autoScanRunning;
            }
            _addPlaylistButton.Enabled = count > 0 && !_busy && !playlistDetail && !playlistsRoot;
            _addPlaylistButton.Visible = !folderRootView && !folderDetailView
                && !playlistDetail && !playlistsRoot;
            if (_syncPlaylistButton != null)
            {
                bool canSync = playlistDetail || (playlistsRoot && count == 1);
                _syncPlaylistButton.Visible = canSync;
                _syncPlaylistButton.Enabled = canSync && !_busy && !_deviceBusy;
            }
            if (_playlistRemoveButton != null)
            {
                _playlistRemoveButton.Visible = playlistDetail && count > 0;
                _playlistRemoveButton.Enabled = playlistDetail && count > 0 && !_busy;
            }
            if (_playlistIndexButton != null)
            {
                bool canIndex = (playlistDetail || playlistsRoot)
                    && _playlistSummary != null && _playlistSummary.Unindexed > 0 && !_busy;
                _playlistIndexButton.Visible = canIndex;
                _playlistIndexButton.Enabled = canIndex;
            }
            if (_playlistDeleteButton != null)
            {
                bool canDeletePlaylist = playlistsRoot && count > 0 && !_busy;
                _playlistDeleteButton.Visible = canDeletePlaylist;
                _playlistDeleteButton.Enabled = canDeletePlaylist;
            }
        }

        private void UpdateFooter()
        {
            UpdateSelectionSummary();
        }

        private void SetStatus(string text)
        {
            if (_statusLabel != null)
            {
                _statusLabel.Text = text;
                _statusLabel.ForeColor = Theme.Fg3;
            }
        }

        private void SetStatus(string text, Color color)
        {
            if (_statusLabel != null)
            {
                _statusLabel.Text = text;
                _statusLabel.ForeColor = color;
            }
        }

        private void UpdateSummary()
        {
            if (_summaryLabel == null) return;
            int albums = 0;
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in _index.Tracks)
            {
                string key = track.AlbumKey();
                if (key.Length > 0) keys.Add(key);
            }
            albums = keys.Count;
            _summaryLabel.Text = _index.Tracks.Count + " 首 · " + albums + " 张专辑";
        }

        private void StartPeriodicScan()
        {
            if (_periodicScan == null)
            {
                _periodicScan = new System.Windows.Forms.Timer();
                _periodicScan.Interval = 5 * 60 * 1000;
                _periodicScan.Tick += delegate
                {
                    StartWatching();
                    ScheduleAutoScan(100);
                };
            }
            _periodicScan.Start();
        }

        private void StartWatching()
        {
            StopWatching();
            foreach (LibraryFolder folder in _index.Folders)
            {
                try
                {
                    if (!Directory.Exists(folder.Root)) continue;
                    FileSystemWatcher watcher = new FileSystemWatcher(folder.Root, "*.*");
                    watcher.IncludeSubdirectories = folder.Recursive;
                    watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                        | NotifyFilters.LastWrite | NotifyFilters.Size;
                    watcher.InternalBufferSize = 64 * 1024;
                    watcher.Created += WatchChanged;
                    watcher.Changed += WatchChanged;
                    watcher.Deleted += WatchChanged;
                    watcher.Renamed += WatchRenamed;
                    watcher.Error += WatchError;
                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch { }
            }
        }

        private void StopWatching()
        {
            foreach (FileSystemWatcher watcher in _watchers)
            {
                try
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Dispose();
                }
                catch { }
            }
            _watchers.Clear();
        }

        private void WatchChanged(object sender, FileSystemEventArgs e)
        {
            ScheduleAutoScan(2500);
        }

        private void WatchRenamed(object sender, RenamedEventArgs e)
        {
            ScheduleAutoScan(2500);
        }

        private void WatchError(object sender, ErrorEventArgs e)
        {
            try
            {
                BeginInvoke(new Action(delegate
                {
                    StartWatching();
                    ScheduleAutoScan(2500);
                }));
            }
            catch { }
        }

        private void ScheduleAutoScan(int delayMs)
        {
            if (IsDisposed) return;
            if (_watchDebounce == null)
                _watchDebounce = new System.Threading.Timer(WatchDebounceElapsed, null,
                    delayMs, System.Threading.Timeout.Infinite);
            else
                _watchDebounce.Change(delayMs, System.Threading.Timeout.Infinite);
        }

        private void WatchDebounceElapsed(object state)
        {
            try { BeginInvoke(new Action(RunAutoScan)); }
            catch { }
        }

        private async void RunAutoScan()
        {
            if (IsDisposed || _autoScanRunning) return;
            if (_busy)
            {
                ScheduleAutoScan(5000);
                return;
            }
            if (_index.Folders.Count == 0) return;
            _autoScanRunning = true;
            _lastAutoScanUtc = DateTime.UtcNow;
            SetStatus("正在更新本地库…");
            int version = _indexVersion;
            LibraryIndex copy = null;
            try { copy = CloneIndex(_index); }
            catch { }
            if (copy == null)
            {
                _autoScanRunning = false;
                return;
            }
            LibraryScanResult result = null;
            string error = null;
            try
            {
                result = await Task.Run(delegate
                {
                    return LibraryScanner.Scan(copy, _artCache, null);
                });
            }
            catch (Exception ex) { error = ex.Message; }
            _autoScanRunning = false;
            if (!string.IsNullOrEmpty(error))
            {
                SetStatus("本地库更新失败");
                return;
            }
            if (version != _indexVersion)
            {
                ScheduleAutoScan(1000);
                return;
            }
            _index = copy;
            _indexVersion++;
            try { _store.Save(_index); }
            catch { }
            UpdateSummary();
            if (!_watchMode) UpdateSelectionSummary();
            int changed = result == null ? 0 : result.Added + result.Updated + result.Relinked;
            SetStatus(changed > 0
                ? "本地库已更新：新增/更新 " + changed + " 首" : "本地库已是最新");
            if (!_watchMode && _list.SelectedCount == 0 && !_busy)
            {
                StartWatching();
                RenderList();
            }
        }

        private static LibraryIndex CloneIndex(LibraryIndex index)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            return serializer.Deserialize<LibraryIndex>(serializer.Serialize(index));
        }

        private void AddFolder()
        {
            if (_busy) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择音乐文件夹（只索引，不改动文件）";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                LibraryFolder folder = _index.AddFolder(dialog.SelectedPath, true);
                if (folder == null)
                {
                    LibraryFolder conflict = _index.FindOverlap(dialog.SelectedPath, true);
                    AppDialog.Show(this,
                        "「" + dialog.SelectedPath + "」与已监视的「"
                        + (conflict != null ? conflict.Root : "") + "」范围重叠，"
                        + "重复添加会让同一批歌曲出现两次。\n"
                        + "请只保留范围更大的那个文件夹，或先移出其中一个。",
                        "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _store.Save(_index);
                _indexVersion++;
                StartWatching();
                UpdateSummary();
                Task ignored = ScanLibraryAsync();
            }
        }

        private async Task ScanLibraryAsync()
        {
            if (_busy) return;
            if (_autoScanRunning)
            {
                AppDialog.Show(this, "正在自动更新本地库，请稍候。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_index.Folders.Count == 0)
            {
                AppDialog.Show(this, "请先添加一个音乐文件夹。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _busy = true;
            _addFolderButton.Enabled = false;
            _scanButton.Enabled = false;
            SetStatus("正在扫描…");
            await Task.Yield();
            using (BusyDialog dialog = new BusyDialog("正在扫描音乐库", "只读索引，不会改动文件"))
            {
                dialog.Shown += async delegate
                {
                    Task<LibraryScanResult> task = Task.Run(delegate
                    {
                        return LibraryScanner.Scan(_index, _artCache,
                            delegate(ScanProgress progress)
                            {
                                dialog.Report(progress.Stage, progress.Current, progress.Total);
                            });
                    });
                    try
                    {
                        LibraryScanResult result = await task;
                        _store.Save(_index);
                        _indexVersion++;
                        StartWatching();
                        dialog.Finish();
                        SetStatus("扫描完成");
                        UpdateSummary();
                        AppDialog.Show(this,
                            "扫描完成：共 " + result.Total + " 首\n新增 " + result.Added
                            + " · 更新 " + result.Updated + " · 重定位 " + result.Relinked
                            + "\n缺失 " + result.Missing + " · 离线 " + result.Offline
                            + " · 云端 " + result.CloudOnly,
                            "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RenderList();
                    }
                    catch (Exception ex)
                    {
                        dialog.Finish();
                        SetStatus("扫描失败");
                        AppDialog.Show(this, "扫描失败：" + ex.Message, "Garmin Music",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally
                    {
                        _busy = false;
                        _addFolderButton.Enabled = true;
                        _scanButton.Enabled = true;
                    }
                };
                dialog.ShowDialog(this);
            }
            if (!_busy)
            {
                _addFolderButton.Enabled = true;
                _scanButton.Enabled = true;
            }
        }

        private void RemoveCurrentFolder()
        {
            LibraryFolder target = null;
            if (_detailType == "folder" && IsWatchedRoot(_detailFolder))
                target = _index.FindFolder(_detailFolder);
            else if (_detailType == null && _view == LocalView.Folders
                && _list.SelectedCount == 1)
                target = _list.SelectedItems[0].Tag as LibraryFolder;
            if (target == null) return;
            if (AppDialog.Show(this, "从库中移出这个文件夹？不会删除磁盘文件。\n" + target.Root,
                "Garmin Music", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            int removed = _index.RemoveFolder(target.Root);
            _store.Save(_index);
            _indexVersion++;
            StartWatching();
            UpdateSummary();
            ShowLocalView(LocalView.Folders);
            SetStatus("已移出 " + removed + " 首");
        }

        private void RevealInExplorer(string path)
        {
            try
            {
                if (File.Exists(path))
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path))
                    Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch { }
        }

        private async Task RunDiagnosticsAsync()
        {
            try
            {
                SetStatus("正在诊断连接…");
                string text = await Task.Run(delegate
                {
                    DiagnosticReport report = DiagnosticsService.Run(new DefaultDiagnosticProbe());
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    foreach (DiagnosticCheck check in report.Checks)
                    {
                        string tag = check.Status == DiagnosticStatus.Pass ? "PASS"
                            : check.Status == DiagnosticStatus.Warn ? "WARN" : "FAIL";
                        sb.AppendLine("[" + tag + "] " + check.Name + "：" + check.Message);
                        if (!string.IsNullOrEmpty(check.Fix))
                            sb.AppendLine("    -> " + check.Fix);
                    }
                    sb.AppendLine();
                    sb.AppendLine(report.Conclusion);
                    return sb.ToString();
                });
                SetStatus("诊断完成");
                AppDialog.Show(this, text, "连接诊断", MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                SetStatus("诊断失败");
                AppDialog.Show(this, ex.Message, "连接诊断", MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async Task ImportSelectedAsync()
        {
            if (_autoScanRunning)
            {
                AppDialog.Show(this, "正在更新本地库，请稍候再导入。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            IList<LocalTrack> tracks = GetSelectedTracks();
            if (tracks.Count == 0)
            {
                AppDialog.Show(this, "先在列表里勾选歌曲、专辑、歌手或文件夹。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            List<ImportPlaylistGroup> groups = new List<ImportPlaylistGroup>();
            int folderRows = 0;
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                LibraryFolder folder = row.Tag as LibraryFolder;
                string folderPath = row.Tag as string;
                if (folder == null && folderPath == null) continue;
                folderRows++;
                string root = folder != null ? folder.Root : folderPath;
                ImportPlaylistGroup group = new ImportPlaylistGroup();
                group.Root = root;
                group.Name = FolderDisplayName(root);
                foreach (LocalTrack track in ResolveFolderTracks(root))
                    group.Tracks.Add(track);
                groups.Add(group);
            }
            bool folderSelection = folderRows > 0 && folderRows == _list.SelectedItems.Count;
            await ImportTracksAsync(tracks, SuggestedPlaylistName(groups, folderSelection),
                folderSelection, groups);
        }

        private async Task DeleteLocalSelectedAsync()
        {
            if (_busy) return;
            if (_autoScanRunning)
            {
                AppDialog.Show(this, "正在更新本地库，请稍候再删除。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            LocalDeleteSelection selection = CollectLocalDeleteSelection();
            if (selection.Tracks.Count == 0 && selection.Folders.Count == 0
                && selection.WatchedRoots.Count == 0)
            {
                AppDialog.Show(this, "先在本机列表里勾选歌曲、专辑、歌手或文件夹。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            LocalDeletePlan plan;
            try
            {
                plan = LocalDeletePlanner.Build(_index, selection);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "无法生成删除计划：\n" + ex.Message, "未执行删除",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!string.IsNullOrEmpty(plan.BlockedReason))
            {
                AppDialog.Show(this, plan.BlockedReason, "无法删除",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (plan.IsEmpty)
            {
                AppDialog.Show(this, "没有可删除的内容。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (DeleteLocalDialog dialog = new DeleteLocalDialog(plan))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                await ExecuteLocalDeleteAsync(plan, dialog.Permanent);
            }
        }

        private LocalDeleteSelection CollectLocalDeleteSelection()
        {
            LocalDeleteSelection selection = new LocalDeleteSelection();
            if (_list == null) return selection;
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                if (row.IsGroupHeader) continue;
                LocalTrack track = row.Tag as LocalTrack;
                if (track != null)
                {
                    selection.Tracks.Add(track);
                    continue;
                }
                AlbumEntry album = row.Tag as AlbumEntry;
                if (album != null)
                {
                    selection.Tracks.AddRange(album.Tracks);
                    continue;
                }
                ArtistEntry artist = row.Tag as ArtistEntry;
                if (artist != null)
                {
                    selection.Tracks.AddRange(artist.Tracks);
                    continue;
                }
                LibraryFolder folder = row.Tag as LibraryFolder;
                if (folder != null)
                {
                    selection.WatchedRoots.Add(folder);
                    continue;
                }
                string folderPath = row.Tag as string;
                if (folderPath != null) selection.Folders.Add(folderPath);
            }
            return selection;
        }

        private async Task ExecuteLocalDeleteAsync(LocalDeletePlan plan, bool permanent)
        {
            if (_busy) return;
            _busy = true;
            UpdateSelectionSummary();
            LocalDeleteResult result = null;
            string error = null;
            try
            {
                using (BusyDialog busy = new BusyDialog("正在删除本地文件",
                    permanent ? "永久删除，无法恢复" : "文件会移到回收站", true))
                {
                    busy.Shown += async delegate
                    {
                        try
                        {
                            result = await Task.Run((Func<LocalDeleteResult>)delegate
                            {
                                return LocalDeleteService.Execute(plan, permanent,
                                    new ShellFileDeleter(),
                                    delegate(LocalDeleteProgress progress)
                                    {
                                        busy.Report(progress.Stage, progress.Current,
                                            progress.Total);
                                    },
                                    delegate { return busy.CancelRequested; });
                            });
                        }
                        catch (Exception ex) { error = ex.Message; }
                        finally { busy.Finish(); }
                    };
                    busy.ShowDialog(this);
                }
            }
            finally
            {
                _busy = false;
                UpdateSelectionSummary();
            }

            if (result == null)
            {
                AppDialog.Show(this, "删除失败：" + (error ?? "未知错误"), "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int removed = 0;
            try
            {
                removed = LocalDeleteService.ApplyIndex(plan, result, _index);
                _indexVersion++;
                _store.Save(_index);
            }
            catch (Exception ex)
            {
                error = "文件已删除，但更新本地库失败：" + ex.Message;
            }
            StartWatching();

            if (_detailType == "folder" && !Directory.Exists(_detailFolder))
            {
                ShowLocalView(LocalView.Folders);
                UpdateSummary();
            }
            else
            {
                UpdateSummary();
                RenderList();
            }
            UpdateSelectionSummary();
            SetStatus("本地删除完成：移出 " + removed + " 首记录");
            ShowLocalDeleteResult(plan, result, removed, permanent, error);
        }

        private void ShowLocalDeleteResult(LocalDeletePlan plan, LocalDeleteResult result,
            int removed, bool permanent, string error)
        {
            StringBuilder message = new StringBuilder();
            message.AppendLine(result.Cancelled
                ? "删除已取消；未处理的文件保持原样。" : "本地删除完成。");
            message.AppendLine("移出本地库记录 " + removed + " 首");
            if (!plan.HasDiskTargets)
                message.AppendLine("没有可删除的磁盘文件，只移出了本地库记录。");
            else
                message.AppendLine(permanent ? "文件已永久删除。" : "文件已移到回收站。");
            if (result.Failed.Count > 0)
            {
                message.AppendLine("失败 " + result.Failed.Count + " 项：");
                int shown = 0;
                foreach (LocalDeleteFailure failure in result.Failed)
                {
                    if (shown >= 8)
                    {
                        message.AppendLine("…");
                        break;
                    }
                    message.AppendLine("· " + failure.Path);
                    message.AppendLine("  " + failure.Error);
                    shown++;
                }
            }
            if (!string.IsNullOrEmpty(error)) message.AppendLine("错误：" + error);
            message.AppendLine();
            message.AppendLine("手表上的曲目和歌单没有改变。");
            if (!permanent && plan.WatchedRoots.Count > 0)
                message.AppendLine("监视文件夹已从本地库移出；从回收站恢复后需要重新添加该文件夹。");
            AppDialog.Show(this, message.ToString(), "本地删除", MessageBoxButtons.OK,
                result.Failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private IList<LocalTrack> ResolveFolderTracks(string folder)
        {
            List<LocalTrack> result = new List<LocalTrack>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            LibraryFolder watchedRoot = _index.FolderForPath(folder);
            string folderRoot = watchedRoot != null ? watchedRoot.Root : folder;
            bool added = false;
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*",
                    SearchOption.AllDirectories))
                {
                    if (!IsAudioFile(file)) continue;
                    try
                    {
                        FileAttributes attributes = File.GetAttributes(file);
                        if ((attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                        if ((attributes & FileAttributes.System) == FileAttributes.System) continue;
                    }
                    catch { continue; }
                    string normalized = LibraryIndex.NormalizePath(file);
                    LocalTrack track = _index.FindTrack(normalized);
                    if (track == null)
                    {
                        track = BuildTrackForFile(normalized, folderRoot);
                        if (track == null) continue;
                        _index.Tracks.Add(track);
                        added = true;
                    }
                    if (seen.Add(track.TrackId)) result.Add(track);
                }
            }
            catch { }
            if (added)
            {
                try { _store.Save(_index); }
                catch { }
                _indexVersion++;
                UpdateSummary();
            }
            FolderTrackOrder.Sort(result);
            return result;
        }

        private LocalTrack BuildTrackForFile(string path, string folderRoot)
        {
            FileInfo info;
            try
            {
                info = new FileInfo(path);
                if (!info.Exists) return null;
            }
            catch { return null; }
            TagData tags = TagReader.Read(path);
            bool sniff = AudioSniffer.LooksLikeAudio(path);
            LocalTrack track = new LocalTrack();
            track.TrackId = Guid.NewGuid().ToString("N");
            track.Path = path;
            track.FolderRoot = folderRoot;
            track.Size = info.Length;
            track.MTimeUtcTicks = info.LastWriteTimeUtc.Ticks;
            track.ContentHash = ComputeFileHash(path);
            track.AddedAtUtcTicks = DateTime.UtcNow.Ticks;
            track.LastSeenAtUtcTicks = DateTime.UtcNow.Ticks;
            if (tags != null)
            {
                if (!string.IsNullOrEmpty(tags.Title)) track.Title = tags.Title;
                if (!string.IsNullOrEmpty(tags.Artist)) track.Artist = tags.Artist;
                if (!string.IsNullOrEmpty(tags.Album)) track.Album = tags.Album;
                if (!string.IsNullOrEmpty(tags.AlbumArtist)) track.AlbumArtist = tags.AlbumArtist;
                if (!string.IsNullOrEmpty(tags.Genre)) track.Genre = tags.Genre;
                if (tags.TrackNo > 0) track.TrackNo = tags.TrackNo;
                if (tags.DiscNo > 0) track.DiscNo = tags.DiscNo;
                if (tags.Year > 0) track.Year = tags.Year;
                if (tags.DurationTicks > 0) track.DurationTicks = tags.DurationTicks;
                if (tags.Bitrate > 0) track.Bitrate = tags.Bitrate;
                if (!string.IsNullOrEmpty(tags.Codec)) track.Codec = tags.Codec;
                if (tags.Art != null && tags.Art.Length > 0)
                {
                    string artKey = _artCache.Save(tags.Art);
                    if (!string.IsNullOrEmpty(artKey)) track.ArtKey = artKey;
                }
            }
            string name = Path.GetFileNameWithoutExtension(path);
            string nameTitle = name;
            string nameArtist = "";
            int split = name.LastIndexOf(" - ", StringComparison.Ordinal);
            if (split > 0 && split + 3 < name.Length)
            {
                nameTitle = name.Substring(0, split).Trim();
                nameArtist = name.Substring(split + 3).Trim();
            }
            if (string.IsNullOrEmpty(track.Title)) track.Title = nameTitle;
            if (string.IsNullOrEmpty(track.Artist)) track.Artist = nameArtist;
            if (string.IsNullOrEmpty(track.Album))
            {
                string parent = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(parent)
                    && !string.Equals(LibraryIndex.NormalizeRoot(parent),
                        LibraryIndex.NormalizeRoot(folderRoot), StringComparison.OrdinalIgnoreCase))
                    track.Album = Path.GetFileName(parent);
            }
            if (string.IsNullOrEmpty(track.AlbumArtist)) track.AlbumArtist = track.Artist;
            if (string.IsNullOrEmpty(track.Codec))
                track.Codec = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            if (!sniff)
            {
                track.Status = LocalTrackStatus.Suspicious;
                track.Error = "文件头不像音频";
            }
            else if (tags == null)
            {
                track.Status = LocalTrackStatus.Unreadable;
                track.Error = "标签读取失败";
            }
            else
            {
                track.Status = LocalTrackStatus.Ok;
            }
            return track;
        }

        private static bool IsAudioFile(string path)
        {
            return AudioFileExtensions.Contains(Path.GetExtension(path) ?? "");
        }

        private static string ComputeFileHash(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite))
                using (SHA256 sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream))
                        .Replace("-", "").ToLowerInvariant();
            }
            catch { return ""; }
        }

        private IList<LocalTrack> GetSelectedTracks()
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LibraryListRow row in _list.SelectedItems)
            {
                LocalTrack track = row.Tag as LocalTrack;
                if (track != null) { AddTrack(tracks, ids, track); continue; }
                AlbumEntry album = row.Tag as AlbumEntry;
                if (album != null)
                {
                    foreach (LocalTrack item in album.Tracks) AddTrack(tracks, ids, item);
                    continue;
                }
                ArtistEntry artist = row.Tag as ArtistEntry;
                if (artist != null)
                {
                    foreach (LocalTrack item in artist.Tracks) AddTrack(tracks, ids, item);
                    continue;
                }
                LibraryFolder folder = row.Tag as LibraryFolder;
                if (folder != null)
                {
                    foreach (LocalTrack item in ResolveFolderTracks(folder.Root))
                        AddTrack(tracks, ids, item);
                    continue;
                }
                string folderPath = row.Tag as string;
                if (folderPath != null)
                {
                    foreach (LocalTrack item in ResolveFolderTracks(folderPath))
                        AddTrack(tracks, ids, item);
                }
            }
            return tracks;
        }

        private static void AddTrack(IList<LocalTrack> tracks, HashSet<string> ids,
            LocalTrack track)
        {
            if (track == null) return;
            string key = string.IsNullOrEmpty(track.TrackId) ? track.Path : track.TrackId;
            if (ids.Add(key)) tracks.Add(track);
        }

        private string SuggestedPlaylistName(IList<ImportPlaylistGroup> groups,
            bool folderSelection)
        {
            if (folderSelection && groups != null && groups.Count > 0)
            {
                if (groups.Count == 1) return groups[0].Name;
                string common = null;
                foreach (ImportPlaylistGroup group in groups)
                {
                    string parent = null;
                    try
                    {
                        parent = Path.GetDirectoryName(
                            (group.Root ?? "").TrimEnd('\\', '/'));
                    }
                    catch { }
                    if (string.IsNullOrEmpty(parent))
                    {
                        common = null;
                        break;
                    }
                    if (common == null)
                    {
                        common = parent;
                    }
                    else if (!string.Equals(common, parent,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        common = null;
                        break;
                    }
                }
                if (!string.IsNullOrEmpty(common)) return FolderDisplayName(common);
                return "合并歌单";
            }
            if (_list.SelectedItems.Count == 1)
            {
                LibraryListRow row = _list.SelectedItems[0];
                AlbumEntry album = row.Tag as AlbumEntry;
                if (album != null) return album.Name;
                ArtistEntry artist = row.Tag as ArtistEntry;
                if (artist != null) return artist.Name;
            }
            IList<LocalTrack> tracks = GetSelectedTracks();
            if (tracks.Count > 0)
            {
                string album = tracks[0].DisplayAlbum();
                bool same = true;
                foreach (LocalTrack track in tracks)
                    if (!string.Equals(track.DisplayAlbum(), album,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        same = false;
                        break;
                    }
                if (same && album != "未知专辑") return album;
            }
            return "";
        }

        private async Task DeleteDeviceTracksAsync(IList<TrackInfo> explicitTracks = null)
        {
            if (_busy || _deviceBusy || _deviceSnapshot == null) return;
            DeviceSnapshot snapshot = _deviceSnapshot;
            if (snapshot.Report == null || snapshot.Paths == null) return;
            PlaylistIndex index = _deviceIndex ?? PlaylistIndex.Build(snapshot.Report.Playlists);

            List<TrackInfo> selected = new List<TrackInfo>();
            if (explicitTracks != null)
            {
                foreach (TrackInfo track in explicitTracks)
                    if (track != null) selected.Add(track);
            }
            else if (_deviceList != null)
            {
                foreach (ListRow row in _deviceList.SelectedItems)
                {
                    TrackInfo track = row.Tag as TrackInfo;
                    if (track != null) selected.Add(track);
                }
            }
            if (selected.Count == 0)
            {
                AppDialog.Show(this, "没有选中可删除的曲目。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!snapshot.Report.ReferenceResolutionComplete)
            {
                AppDialog.Show(this,
                    "当前歌单引用解析不完整（有缺失或歧义条目），无法确认哪些歌单引用了这些曲目，未执行删除。",
                    "无法删除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Dictionary<string, TrackInfo> known =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in snapshot.Report.Tracks)
                known[DevicePaths.Normalize(track.Path)] = track;
            List<TrackInfo> targets = new List<TrackInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in selected)
            {
                string key = DevicePaths.Normalize(track.Path);
                if (!seen.Add(key)) continue;
                TrackInfo current;
                if (!known.TryGetValue(key, out current))
                {
                    AppDialog.Show(this,
                        "部分曲目已不在手表中，请重新扫描后再试。", "Garmin Music",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                targets.Add(current);
            }

            TrackDeletePlan preview;
            try
            {
                preview = TrackDeleteService.BuildPlan(snapshot.Report, index, snapshot.Paths,
                    targets);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "无法生成删除计划：\n" + ex.Message, "未执行删除",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            StringBuilder summary = new StringBuilder();
            summary.Append("将删除手表上的 ").Append(preview.Tracks.Count).Append(" 首曲目：");
            int listed = 0;
            foreach (TrackInfo track in preview.Tracks)
            {
                if (listed >= 8)
                {
                    summary.Append("\n…");
                    break;
                }
                summary.Append("\n").Append(TrackLabel(track));
                listed++;
            }
            if (preview.Rewrites.Count > 0)
            {
                summary.Append("\n\n这些曲目仍被 ").Append(preview.Rewrites.Count)
                    .Append(" 个歌单引用，会先从歌单中移除：");
                List<string> rewritePaths = new List<string>();
                foreach (PlaylistRewrite rewrite in preview.Rewrites)
                    rewritePaths.Add(rewrite.PlaylistPath);
                AppendPlaylistNames(summary, rewritePaths, 5);
            }
            if (preview.EmptiedPlaylists.Count > 0)
            {
                summary.Append("\n\n以下歌单会变空并一并删除：");
                List<string> emptiedPaths = new List<string>();
                foreach (TrackDeleteTarget target in preview.EmptiedPlaylists)
                    emptiedPaths.Add(target.PlaylistPath);
                AppendPlaylistNames(summary, emptiedPaths, 5);
            }
            int unverified = CountUnverifiedDuplicateTracks(snapshot.Report, preview.Tracks);
            if (unverified > 0)
                summary.Append("\n\n注意：其中 ").Append(unverified)
                    .Append(" 首来自尚未通过 SHA-256 校验的重复组，文件内容可能并不相同。");
            summary.Append("\n\n删除的是手表上的音频文件，不可恢复；本操作只备份歌单，不备份音频。继续？");
            if (AppDialog.Show(this, summary.ToString(), "删除手表曲目",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (AppDialog.Show(this, "再次确认：删除后无法恢复，确定继续？", "再次确认",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            if (!snapshot.HasApproval)
            {
                DialogResult answer = AppDialog.Show(this,
                    "还没有写入许可。需要创建并删除一个临时歌单来验证写入，继续？",
                    "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
                if (!await VerifyWriteAsync(snapshot)) return;
            }

            string keepPlaylist = _devicePlaylistDetail != null
                ? _devicePlaylistDetail.File.Path : null;
            DeleteWorkerResult result = null;
            _busy = true;
            UpdateSelectionSummary();
            try
            {
                using (BusyDialog dialog = new BusyDialog("正在删除手表曲目", "删除后无法恢复"))
                {
                    dialog.Shown += async delegate
                    {
                        try
                        {
                            result = await Task.Run((Func<DeleteWorkerResult>)delegate
                            {
                                return ExecuteDeleteTracksWorker(preview, snapshot,
                                    dialog.Report);
                            });
                        }
                        catch (Exception ex)
                        {
                            result = DeleteWorkerResult.Failure("删除失败：" + ex.Message, null);
                        }
                        finally { dialog.Finish(); }
                    };
                    dialog.ShowDialog(this);
                }
            }
            finally
            {
                _busy = false;
                UpdateSelectionSummary();
            }
            if (result == null) result = DeleteWorkerResult.Failure("删除未完成。", null);
            if (!string.IsNullOrEmpty(result.BackupPath))
            {
                PruneUiBackups(result.BackupPath);
                _lastUndo = null;
                UpdateSelectionSummary();
            }
            SetStatus(result.StatusText, result.Success ? Theme.Green : Theme.Danger);
            string heading = result.Success ? "已删除曲目" : "删除未完成";
            StringBuilder detail = new StringBuilder();
            if (result.Success)
            {
                detail.Append("已删除 ").Append(result.DeletedTracks).Append(" 首手表曲目。");
                if (result.Rewrites > 0)
                    detail.Append("\n已重写 ").Append(result.Rewrites).Append(" 个引用歌单。");
                if (result.DeletedEmptyPlaylists > 0)
                    detail.Append("\n已删除 ").Append(result.DeletedEmptyPlaylists)
                        .Append(" 个变空的歌单。");
                detail.Append("\n音频未纳入备份，已删除的曲目无法恢复。");
            }
            else
            {
                detail.Append(result.StatusText);
                if (result.DeletedTracks > 0)
                    detail.Append("\n已删除 ").Append(result.DeletedTracks).Append(" 首。");
                if (result.Rewrites > 0)
                    detail.Append("\n已重写 ").Append(result.Rewrites).Append(" 个引用歌单。");
                if (result.DeletedEmptyPlaylists > 0)
                    detail.Append("\n已删除 ").Append(result.DeletedEmptyPlaylists)
                        .Append(" 个变空的歌单。");
            }
            using (DeleteResultDialog dialog = new DeleteResultDialog(heading,
                detail.ToString(), result.BackupPath, false))
                dialog.ShowDialog(this);
            await RefreshDeviceAsync(keepPlaylist);
            UpdateSelectionSummary();
        }

        private DeleteWorkerResult ExecuteDeleteTracksWorker(TrackDeletePlan preview,
            DeviceSnapshot snapshot, Action<string, int, int> progress)
        {
            string backupPath = null;
            bool locked = false;
            try
            {
                Preflight.AcquireSingleInstance();
                locked = true;
                Preflight.RefuseIfExpressRunning();
                if (progress != null) progress("正在扫描手表并复核删除范围…", 0, 0);

                using (WpdSession session = new WpdSession())
                {
                    session.Open(snapshot.PnpId);
                    if (!string.Equals(session.StorageObjectId, snapshot.StorageObjectId,
                        StringComparison.OrdinalIgnoreCase))
                        return DeleteWorkerResult.Failure(
                            "存储对象已变化，请重新扫描后再试。未执行删除。", null);
                    GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                    if (!paths.RootTrusted)
                        return DeleteWorkerResult.Failure("媒体根不可信，未执行删除。", null);
                    ScanReport report = DeviceScanner.Scan(session, paths);
                    if (!report.ReferenceResolutionComplete)
                        return DeleteWorkerResult.Failure(
                            "引用解析不完整，未执行删除。", null);
                    PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
                    List<TrackInfo> selected = new List<TrackInfo>();
                    foreach (TrackInfo track in preview.Tracks)
                    {
                        TrackInfo current = FindTrackByPath(report, track.Path);
                        if (current == null)
                            return DeleteWorkerResult.Failure(
                                "曲目已变化，请重新扫描后再试。未执行删除。", null);
                        selected.Add(current);
                    }
                    TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, paths,
                        selected);
                    if (!TrackPlansMatch(preview, plan))
                        return DeleteWorkerResult.Failure(
                            "曲目或歌单引用已变化，请重新扫描后再试。未执行删除。", null);

                    WriteApprovalStore.Require(snapshot.PnpId, session.StorageObjectId);
                    if (progress != null) progress("正在备份全部歌单…", 0, 0);
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-"
                        + Guid.NewGuid().ToString("N").Substring(0, 6);
                    backupPath = Path.Combine(UiBackupRoot(), stamp);
                    BackupService backup = new BackupService(backupPath);
                    backup.BackupPlaylists(session, report.Playlists);
                    backup.WritePlan(plan);

                    TrackDeleteResult executed;
                    try
                    {
                        executed = TrackDeleteService.Execute(plan, report, session, paths,
                            progress);
                    }
                    catch (Exception ex)
                    {
                        backup.WriteResult("DELETE_FAILED: " + ex.Message);
                        OperationLog.Write("ui-delete-tracks", snapshot.Name,
                            "tracks=" + plan.Tracks.Count,
                            "DELETE_FAILED: " + ex.Message);
                        return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
                    }
                    backup.WriteResult(executed);
                    string outcome = "tracks=" + executed.DeletedTracks
                        + " failed=" + executed.FailedTracks.Count
                        + " rewrites=" + executed.RewrittenPlaylists.Count
                        + " emptyPlaylists=" + executed.DeletedEmptyPlaylists.Count;
                    OperationLog.Write("ui-delete-tracks", snapshot.Name, outcome,
                        executed.FailedTracks.Count > 0 ? "PARTIAL" : "DELETED");

                    DeleteWorkerResult result = new DeleteWorkerResult();
                    result.DeletedTracks = executed.DeletedTracks;
                    result.FailedTracks = executed.FailedTracks.Count;
                    result.Rewrites = executed.RewrittenPlaylists.Count;
                    result.DeletedEmptyPlaylists = executed.DeletedEmptyPlaylists.Count;
                    result.BackupPath = backupPath;
                    if (executed.FailedTracks.Count > 0)
                    {
                        result.Success = false;
                        result.StatusText = executed.DeletedTracks > 0
                            ? "已删除 " + executed.DeletedTracks + " 首，另有 "
                                + executed.FailedTracks.Count + " 首删除失败"
                            : "删除失败，曲目仍保留在手表";
                        return result;
                    }
                    result.Success = true;
                    result.StatusText = "已删除 " + executed.DeletedTracks + " 首曲目";
                    if (result.Rewrites > 0)
                        result.StatusText += " · 重写 " + result.Rewrites + " 个歌单";
                    if (result.DeletedEmptyPlaylists > 0)
                        result.StatusText += " · 删除 " + result.DeletedEmptyPlaylists
                            + " 个空歌单";
                    return result;
                }
            }
            catch (Exception ex)
            {
                return DeleteWorkerResult.Failure("删除失败：" + ex.Message, backupPath);
            }
            finally
            {
                if (locked) Preflight.ReleaseSingleInstance();
            }
        }

        private static TrackInfo FindTrackByPath(ScanReport report, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (TrackInfo track in report.Tracks)
                if (string.Equals(DevicePaths.Normalize(track.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return track;
            return null;
        }

        private static bool TrackPlansMatch(TrackDeletePlan left, TrackDeletePlan right)
        {
            if (left.Tracks.Count != right.Tracks.Count) return false;
            foreach (TrackInfo track in left.Tracks)
            {
                bool found = false;
                foreach (TrackInfo other in right.Tracks)
                    if (string.Equals(DevicePaths.Normalize(track.Path),
                        DevicePaths.Normalize(other.Path), StringComparison.OrdinalIgnoreCase)
                        && track.ObjectId == other.ObjectId)
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            if (left.Rewrites.Count != right.Rewrites.Count) return false;
            foreach (PlaylistRewrite rewrite in left.Rewrites)
            {
                bool found = false;
                foreach (PlaylistRewrite other in right.Rewrites)
                    if (string.Equals(DevicePaths.Normalize(rewrite.PlaylistPath),
                        DevicePaths.Normalize(other.PlaylistPath), StringComparison.OrdinalIgnoreCase)
                        && rewrite.ObjectId == other.ObjectId
                        && rewrite.NewContent == other.NewContent)
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            if (left.EmptiedPlaylists.Count != right.EmptiedPlaylists.Count) return false;
            foreach (TrackDeleteTarget target in left.EmptiedPlaylists)
            {
                bool found = false;
                foreach (TrackDeleteTarget other in right.EmptiedPlaylists)
                    if (string.Equals(DevicePaths.Normalize(target.PlaylistPath),
                        DevicePaths.Normalize(other.PlaylistPath), StringComparison.OrdinalIgnoreCase)
                        && target.ObjectId == other.ObjectId)
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            return true;
        }

        private static int CountUnverifiedDuplicateTracks(ScanReport report,
            IList<TrackInfo> tracks)
        {
            HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in tracks) selected.Add(DevicePaths.Normalize(track.Path));
            int count = 0;
            foreach (DuplicateGroup group in report.Duplicates)
            {
                if (group.Verified) continue;
                foreach (TrackInfo member in group.Tracks)
                    if (selected.Contains(DevicePaths.Normalize(member.Path))) count++;
            }
            return count;
        }

        private static string TrackLabel(TrackInfo track)
        {
            string file = Path.GetFileName(track.Path);
            if (string.IsNullOrEmpty(track.Title)) return file;
            string stem = Path.GetFileNameWithoutExtension(track.Path);
            if (string.Equals(track.Title, stem, StringComparison.OrdinalIgnoreCase))
                return file;
            return track.Title + " · " + file;
        }

        private void AppendPlaylistNames(StringBuilder builder, IList<string> playlistPaths,
            int max)
        {
            int shown = 0;
            foreach (string path in playlistPaths)
            {
                if (shown >= max)
                {
                    builder.Append("\n…");
                    break;
                }
                PlaylistInfo playlist = FindDevicePlaylist(path);
                builder.Append("\n").Append(playlist != null
                    ? playlist.Name : Path.GetFileNameWithoutExtension(path));
                shown++;
            }
        }

        private async Task SyncPlaylistToDeviceAsync()
        {
            if (_busy || _deviceBusy)
            {
                if (_deviceBusy) SetStatus("正在读取手表，请稍候再同步");
                return;
            }
            WplPlaylist playlist = null;
            if (_detailType == "playlist")
            {
                playlist = LoadPlaylist(_detailPlaylistPath);
            }
            else if (_list != null && _list.SelectedCount == 1)
            {
                WplPlaylist selected = _list.SelectedItems[0].Tag as WplPlaylist;
                if (selected != null) playlist = LoadPlaylist(selected.FilePath);
            }
            if (playlist == null)
            {
                SetStatus("歌单文件不存在或无法读取");
                return;
            }
            LocalPlaylistSummary summary = ResolvePlaylist(playlist, TrackLookup());
            if (summary.Tracks.Count == 0)
            {
                AppDialog.Show(this, summary.Unindexed > 0
                    ? "歌单曲目都在磁盘上，但还没有加入本地库。先点底栏「全部入库」，扫描后再同步。"
                    : "歌单里的文件在本机都找不到了，无法同步。",
                    "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string question = "把「" + playlist.Name + "」同步到手表："
                + summary.Tracks.Count + " 首";
            if (summary.Unindexed > 0) question += "，跳过未入库 " + summary.Unindexed + " 首";
            if (summary.Missing > 0) question += "，跳过多缺失 " + summary.Missing + " 首";
            if (summary.Tracks.Count > ImportService.MaxPlaylistEntriesPerFile)
                question += "；超过 " + ImportService.MaxPlaylistEntriesPerFile
                    + " 首，会拆成 "
                    + ((summary.Tracks.Count + ImportService.MaxPlaylistEntriesPerFile - 1)
                        / ImportService.MaxPlaylistEntriesPerFile) + " 个歌单";
            question += "。手表上同名歌单会被替换（曲目不会被删除）。继续？";
            if (AppDialog.Show(this, question, "同步到手表", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;

            DeviceSnapshot snapshot = await ScanDeviceAsync();
            if (snapshot == null) return;
            PlaylistInfo existing = null;
            foreach (PlaylistInfo candidate in snapshot.Report.Playlists)
                if (string.Equals(candidate.Name, playlist.Name,
                    StringComparison.OrdinalIgnoreCase))
                {
                    existing = candidate;
                    break;
                }
            List<string> replaceIds = new List<string>();
            if (existing != null)
            {
                if (!await BackupWatchPlaylistsAsync(snapshot)) return;
                replaceIds.Add(existing.File.ObjectId);
            }
            await ImportTracksAsync(summary.Tracks, playlist.Name, true, null,
                replaceIds, snapshot);
        }

        private async Task<bool> BackupWatchPlaylistsAsync(DeviceSnapshot snapshot)
        {
            string error = null;
            string backupPath = "";
            bool ok = false;
            using (BusyDialog dialog = new BusyDialog("正在备份手表歌单",
                "更新前先把原歌单备份到本机"))
            {
                dialog.Shown += async delegate
                {
                    dialog.Report("正在备份歌单…", 0, 0);
                    try
                    {
                        await Task.Run(delegate
                        {
                            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                            backupPath = Path.Combine(UiBackupRoot(), stamp);
                            BackupService backup = new BackupService(backupPath);
                            using (WpdSession session = new WpdSession())
                            {
                                session.Open(snapshot.PnpId);
                                backup.BackupPlaylists(session, snapshot.Report.Playlists);
                            }
                        });
                        ok = true;
                    }
                    catch (Exception ex) { error = ex.Message; }
                    finally { dialog.Finish(); }
                };
                dialog.ShowDialog(this);
            }
            if (!ok)
            {
                AppDialog.Show(this, "备份手表歌单失败，已取消同步：" + error,
                    "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            PruneUiBackups(backupPath);
            return true;
        }

        private async Task ImportTracksAsync(IList<LocalTrack> tracks, string suggestedPlaylist,
            bool createPlaylist, IList<ImportPlaylistGroup> groups,
            IList<string> replacePlaylistObjectIds = null, DeviceSnapshot knownSnapshot = null)
        {
            if (_busy) return;
            if (_autoScanRunning)
            {
                AppDialog.Show(this, "正在更新本地库，请稍候再导入。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (tracks == null || tracks.Count == 0)
            {
                AppDialog.Show(this, "没有可导入的曲目。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _busy = true;
            UpdateSelectionSummary();
            if (_importPlaylistButton != null) _importPlaylistButton.Enabled = false;
            try
            {
                DeviceSnapshot snapshot = knownSnapshot != null
                    ? knownSnapshot
                    : await ScanDeviceAsync();
                if (snapshot == null) return;
                if (!snapshot.HasApproval)
                {
                    DialogResult answer = AppDialog.Show(this,
                        "还没有写入许可。需要创建并删除一个临时歌单来验证写入，继续？",
                        "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                    if (!await VerifyWriteAsync(snapshot)) return;
                }
                using (ImportDialog dialog = new ImportDialog(tracks, snapshot.Index,
                    snapshot.Ledger, snapshot.Paths, suggestedPlaylist, createPlaylist,
                    groups))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    if (replacePlaylistObjectIds != null && replacePlaylistObjectIds.Count > 0
                        && dialog.Plan != null && dialog.Plan.Playlists != null)
                    {
                        foreach (ImportPlaylistPlan list in dialog.Plan.Playlists)
                            list.ReplaceObjectIds.AddRange(replacePlaylistObjectIds);
                    }
                    await ExecuteImportAsync(dialog.Plan, snapshot);
                }
            }
            finally
            {
                _busy = false;
                if (_importPlaylistButton != null) _importPlaylistButton.Enabled = true;
                if (_deviceWriteOccurred)
                {
                    _deviceWriteOccurred = false;
                    InvalidateDeviceSnapshot("正在重新读取手表…");
                    Task reread = BackgroundDeviceReadAsync();
                }
                UpdateSummary();
                if (!_watchMode) RenderList();
                UpdateSelectionSummary();
            }
        }

        private async Task<DeviceSnapshot> ScanDeviceAsync()
        {
            if (_deviceAutoReadRunning)
            {
                AppDialog.Show(this, "正在读取手表，请等读取完成后再试。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            if (StaleScanActive())
            {
                AppDialog.Show(this, "上一次手表读取仍未结束，请稍候再试。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }

            DeviceSnapshot snapshot = null;
            string error = null;
            bool canceled = false;
            bool timedOut = false;
            bool alreadyBusy = _deviceBusy;
            // 手动扫描期间必须占用设备忙标记，否则 2.5 秒轮询会再起一个并发扫描，
            // 两个 WpdSession 抢同一台手表。
            _deviceBusy = true;
            using (CancellationTokenSource cts = new CancellationTokenSource())
            using (BusyDialog dialog = new BusyDialog("正在读取手表", "只读扫描，不会修改手表", true))
            {
                try
                {
                    dialog.Shown += async delegate
                    {
                        dialog.Report("正在读取手表音乐…", 0, 0);
                        Task<DeviceSnapshot> scan = Task.Run(delegate
                        {
                            return ScanDeviceCore(delegate(int count)
                            {
                                dialog.Report("正在读取手表音乐… 已发现 " + count + " 个对象", 0, 0);
                            }, cts.Token);
                        });
                        DateTime deadline = DateTime.UtcNow.AddSeconds(DeviceScanTimeoutSeconds);
                        try
                        {
                            bool abandoned = false;
                            while (!scan.IsCompleted)
                            {
                                await Task.Delay(200);
                                if (dialog.CancelRequested)
                                {
                                    canceled = true;
                                    abandoned = true;
                                    break;
                                }
                                if (DateTime.UtcNow >= deadline)
                                {
                                    timedOut = true;
                                    abandoned = true;
                                    break;
                                }
                            }
                            if (abandoned)
                            {
                                // 取消不是「放弃等待」而是「真的停下来」：先请求中断枚举，
                                // 给它几秒退出；退不掉才算遗留任务，否则会一直占着设备并吃掉结果。
                                cts.Cancel();
                                await WaitForScanStopAsync(scan);
                                if (!scan.IsCompleted)
                                {
                                    TrackStaleDeviceScan(scan);
                                    return;
                                }
                                try { await scan; }
                                catch (Exception) { }
                                return;
                            }
                            try { snapshot = await scan; }
                            catch (Exception ex) { error = ex.Message; }
                        }
                        finally
                        {
                            dialog.Finish();
                        }
                    };
                    dialog.ShowDialog(this);
                }
                finally
                {
                    _deviceBusy = alreadyBusy;
                }
            }

            if (canceled)
            {
                SetStatus("已取消读取手表");
                return null;
            }
            if (timedOut)
            {
                SetStatus("读取手表超时");
                AppDialog.Show(this, "读取手表超过 " + DeviceScanTimeoutSeconds / 60
                    + " 分钟仍未完成，已结束等待。请拔掉手表重新连接后再试。",
                    "读取超时", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            if (!string.IsNullOrEmpty(error))
            {
                AppDialog.Show(this, error, "读取手表失败", MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return null;
            }
            return snapshot;
        }

        // 等待被取消的扫描真正退出，最多等 ScanStopGraceSeconds 秒。
        private static async Task WaitForScanStopAsync(Task scan)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(ScanStopGraceSeconds);
            while (!scan.IsCompleted && DateTime.UtcNow < deadline)
                await Task.Delay(100);
        }

        // 遗留扫描是否仍然真实占用设备。超过最长扫描时长仍未结束的，判定为卡死的僵尸线程，
        // 不再永久阻塞后续扫描（否则只能重启程序）。
        private bool StaleScanActive()
        {
            if (_staleDeviceScan == null) return false;
            if (_staleDeviceScan.IsCompleted) return false;
            if ((DateTime.UtcNow - _staleDeviceScanAt).TotalSeconds
                > DeviceScanTimeoutSeconds + StaleScanZombieGraceSeconds)
            {
                _staleDeviceScan = null;
                return false;
            }
            return true;
        }

        private void TrackStaleDeviceScan(Task scan)
        {
            _staleDeviceScan = scan;
            _staleDeviceScanAt = DateTime.UtcNow;
            scan.ContinueWith(delegate(Task finished)
            {
                try { finished.Wait(); }
                catch (Exception) { }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (object.ReferenceEquals(_staleDeviceScan, finished))
                            _staleDeviceScan = null;
                    }));
                }
                catch (Exception) { }
            }, TaskScheduler.Default);
        }

        private DeviceSnapshot ScanDeviceCore(Action<int> onObject, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindGarminDevice();
            if (target == null)
                throw new InvalidOperationException(
                    "没有检测到 Garmin 手表。解锁手表、连接 USB 后重试。");
            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                if (!paths.RootTrusted)
                    throw new InvalidOperationException("手表媒体根不可信，拒绝导入");
                ScanReport report = DeviceScanner.Scan(session, paths, onObject, token);
                ScanBaseline baseline = new ScanBaseline();
                baseline.PnpId = target.PnpId;
                baseline.ObjectCount = report.ObjectCount;
                baseline.TrackCount = report.TrackCount;
                baseline.PlaylistCount = report.PlaylistCount;
                ScanBaseline.Save(baseline);
                ulong capacity = 0;
                ulong free = 0;
                session.GetStorageSpace(out capacity, out free);
                DeviceLedger ledger = DeviceLedger.Load(target.PnpId);
                ledger.StorageObjectId = session.StorageObjectId;
                bool approved = true;
                try
                {
                    WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
                }
                catch { approved = false; }
                DeviceSnapshot value = new DeviceSnapshot();
                value.PnpId = target.PnpId;
                value.StorageObjectId = session.StorageObjectId;
                value.Name = target.FriendlyName;
                value.Paths = paths;
                value.Index = DeviceIndex.FromReport(report, target.PnpId,
                    session.StorageObjectId, free);
                value.Report = report;
                value.Ledger = ledger;
                value.HasApproval = approved;
                value.Capacity = capacity;
                value.FreeSpace = free;
                return value;
            }
        }

        private async Task<bool> VerifyWriteAsync(DeviceSnapshot snapshot)
        {
            WriteVerifyResult result = null;
            string error = null;
            using (BusyDialog dialog = new BusyDialog("正在验证写入",
                "会创建并立即删除一个临时歌单"))
            {
                dialog.Shown += async delegate
                {
                    try
                    {
                        result = await Task.Run(delegate
                        {
                            Preflight.AcquireSingleInstance();
                            try
                            {
                                Preflight.RefuseIfExpressRunning();
                                using (WpdSession session = new WpdSession())
                                {
                                    session.Open(snapshot.PnpId);
                                    if (!string.Equals(session.StorageObjectId,
                                        snapshot.StorageObjectId, StringComparison.OrdinalIgnoreCase))
                                        throw new InvalidOperationException("手表存储已变化，请重新连接");
                                    GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                                    return WriteVerifier.Verify(session, paths, snapshot.PnpId);
                                }
                            }
                            finally { Preflight.ReleaseSingleInstance(); }
                        });
                    }
                    catch (Exception ex) { error = ex.Message; }
                    finally { dialog.Finish(); }
                };
                dialog.ShowDialog(this);
            }
            if (!string.IsNullOrEmpty(error))
            {
                AppDialog.Show(this, "写入验证失败：" + error, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            if (result == null || !result.Success)
            {
                AppDialog.Show(this,
                    "写入验证失败：" + (result == null ? "未知错误" : result.Message),
                    "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            snapshot.HasApproval = true;
            return true;
        }

        private async Task ExecuteImportAsync(ImportPlan plan, DeviceSnapshot snapshot)
        {
            ImportResult result = null;
            string error = null;
            using (BusyDialog dialog = new BusyDialog("正在导入到手表",
                "可以取消；当前文件完成后停止。不要拔出手表", true))
            {
                dialog.Shown += async delegate
                {
                    dialog.Report("正在准备导入…", 0, 0);
                    try
                    {
                        result = await Task.Run(delegate
                        {
                            Preflight.AcquireSingleInstance();
                            try
                            {
                                Preflight.RefuseIfExpressRunning();
                                using (WpdSession session = new WpdSession())
                                {
                                    session.Open(snapshot.PnpId);
                                    if (!string.Equals(session.StorageObjectId,
                                        snapshot.StorageObjectId, StringComparison.OrdinalIgnoreCase))
                                        throw new InvalidOperationException("手表存储已变化，请重新连接");
                                    GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                                    if (!string.Equals(paths.TrackRoot, snapshot.Paths.TrackRoot,
                                        StringComparison.OrdinalIgnoreCase))
                                        throw new InvalidOperationException("手表媒体根已变化，请重新扫描");
                                    WriteApprovalStore.Require(snapshot.PnpId,
                                        session.StorageObjectId);
                                    return ImportService.Execute(plan, session, paths,
                                        snapshot.Ledger,
                                        delegate(ImportProgress progress)
                                        {
                                            dialog.Report(progress.Stage, progress.Current,
                                                progress.Total);
                                        },
                                        delegate { return dialog.CancelRequested; });
                                }
                            }
                            finally { Preflight.ReleaseSingleInstance(); }
                        });
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        _deviceWriteOccurred = true;
                    }
                    finally { dialog.Finish(); }
                };
                dialog.ShowDialog(this);
            }
            if (!string.IsNullOrEmpty(error))
            {
                AppDialog.Show(this, "导入失败：" + error, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (result == null) return;
            _deviceWriteOccurred = true;
            System.Text.StringBuilder message = new System.Text.StringBuilder();
            message.AppendLine(result.Cancelled ? "导入已取消。" : "导入完成。");
            message.AppendLine("成功 " + result.Succeeded + " · 失败 " + result.Failed
                + " · 跳过 " + result.Skipped);
            message.AppendLine("写入 " + Theme.FormatBytes(result.BytesWritten));
            int playlistsShown = 0;
            foreach (ImportPlaylistOutcome playlist in result.Playlists)
            {
                if (playlist.Entries > 0)
                {
                    if (playlistsShown < 8)
                        message.AppendLine("歌单：" + playlist.Name + "（"
                            + playlist.Entries + " 首）");
                    playlistsShown++;
                }
                else if (!string.IsNullOrEmpty(playlist.Error))
                {
                    message.AppendLine("歌单写入失败："
                        + (string.IsNullOrEmpty(playlist.Name) ? "" : playlist.Name + " · ")
                        + playlist.Error);
                }
            }
            if (playlistsShown > 8)
                message.AppendLine("…共 " + playlistsShown + " 个歌单");
            if (playlistsShown == 0 && !string.IsNullOrEmpty(result.PlaylistError))
                message.AppendLine("歌单写入失败：" + result.PlaylistError);
            if (!string.IsNullOrEmpty(result.Error))
                message.AppendLine("错误：" + result.Error);
            message.AppendLine();
            message.AppendLine("请断开重连手表以刷新音乐索引。");
            AppDialog.Show(this, message.ToString(), "Garmin Music",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ImportPlaylistFile()
        {
            if (_busy) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择 M3U / M3U8 歌单";
                dialog.Filter = "M3U 播放列表 (*.m3u;*.m3u8)|*.m3u;*.m3u8|所有文件 (*.*)|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                LocalPlaylistImportResult parsed;
                try
                {
                    parsed = LocalPlaylistImporter.Parse(dialog.FileName, _index);
                }
                catch (Exception ex)
                {
                    AppDialog.Show(this, "读取歌单失败：" + ex.Message, "Garmin Music",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (parsed.Tracks.Count == 0)
                {
                    AppDialog.Show(this, "歌单里没有找到库内曲目。先把对应文件夹加入本地库并扫描。",
                        "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (parsed.Missing > 0)
                {
                    DialogResult answer = AppDialog.Show(this,
                        "找到 " + parsed.Tracks.Count + " 首，缺失 " + parsed.Missing
                        + " 条。只导入找到的曲目？", "Garmin Music",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                }
                string name = Path.GetFileNameWithoutExtension(dialog.FileName);
                Task ignored = ImportTracksAsync(parsed.Tracks, name, true, null);
            }
        }

        private static WpdDeviceInfo FindGarminDevice()
        {
            foreach (WpdDeviceInfo device in WpdSessionFactory.FindDevices())
                if (LooksLikeGarmin(device)) return device;
            return null;
        }

        private static bool LooksLikeGarmin(WpdDeviceInfo device)
        {
            if (!string.IsNullOrEmpty(device.Manufacturer)
                && device.Manufacturer.IndexOf("Garmin", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            string name = device.FriendlyName ?? "";
            return name.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Venu", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Fenix", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Epix", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Instinct", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Vivoactive", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.Control && e.Shift && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D5)
            {
                if (e.KeyCode == Keys.D5)
                {
                    _deviceSnapshot = null;
                    Task ignored = ShowDeviceViewAsync(_deviceView);
                }
                else
                {
                    DeviceView target = e.KeyCode == Keys.D1 ? DeviceView.Tracks
                        : e.KeyCode == Keys.D2 ? DeviceView.Playlists
                        : e.KeyCode == Keys.D3 ? DeviceView.Duplicates
                        : DeviceView.Orphans;
                    Task ignored = ShowDeviceViewAsync(target);
                }
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D6)
            {
                if (e.KeyCode == Keys.D1) ShowLocalView(LocalView.Recent);
                else if (e.KeyCode == Keys.D2) ShowLocalView(LocalView.Songs);
                else if (e.KeyCode == Keys.D3) ShowLocalView(LocalView.Albums);
                else if (e.KeyCode == Keys.D4) ShowLocalView(LocalView.Artists);
                else if (e.KeyCode == Keys.D5) ShowLocalView(LocalView.Playlists);
                else ShowLocalView(LocalView.Folders);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F5 && !_busy)
            {
                Task ignored = ScanLibraryAsync();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (_searchBox.TextLength > 0) _searchBox.Clear();
                else if (_watchMode && _deviceList != null && _deviceList.SelectedCount > 0)
                    _deviceList.ClearSelection();
                else if (!_watchMode && _list.SelectedCount > 0) _list.ClearSelection();
                else if (!_watchMode && !string.IsNullOrEmpty(_detailType)) GoBack();
                e.Handled = true;
            }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private void ToggleMaximize()
        {
            if (WindowState != FormWindowState.Maximized)
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
            WindowState = WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal : FormWindowState.Maximized;
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            bool normal = WindowState == FormWindowState.Normal;
            if (normal && ClientSize.Width >= 400 && ClientSize.Height >= 300)
            {
                using (GraphicsPath path = Theme.Round(ClientRectangle, Theme.WindowCornerRadius))
                    Region = new Region(path);
            }
            else Region = null;
            ApplyCornerClip(_topBar, normal, true);
            ApplyCornerClip(_bodyPanel, normal, false);
        }

        private static void ApplyCornerClip(Control control, bool round, bool top)
        {
            if (control == null || control.Width <= 0 || control.Height <= 0) return;
            GraphicsPath path = round
                ? (top
                    ? Theme.RoundTop(control.ClientRectangle, Theme.WindowCornerRadius - 2)
                    : Theme.RoundBottom(control.ClientRectangle, Theme.WindowCornerRadius - 2))
                : null;
            Region previous = control.Region;
            control.Region = path != null ? new Region(path) : null;
            if (path != null) path.Dispose();
            if (previous != null) previous.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (WindowState != FormWindowState.Normal || Width < 4 || Height < 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath outer = Theme.Round(new Rectangle(0, 0, Width, Height),
                Theme.WindowCornerRadius))
            using (SolidBrush border = new SolidBrush(Theme.WindowBorder))
                g.FillPath(border, outer);
            using (GraphicsPath inner = Theme.Round(new Rectangle(2, 2, Width - 4, Height - 4),
                Theme.WindowCornerRadius - 2))
            using (SolidBrush fill = new SolidBrush(BackColor))
                g.FillPath(fill, inner);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWindowRegion();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE)
            {
                int reason = m.WParam.ToInt32();
                if (reason == DBT_DEVNODES_CHANGED || reason == DBT_DEVICEARRIVAL
                    || reason == DBT_DEVICEREMOVECOMPLETE)
                    ScheduleDevicePresenceCheck();
            }
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                int lp = m.LParam.ToInt32();
                Point point = PointToClient(new Point((short)(lp & 0xFFFF),
                    (short)((lp >> 16) & 0xFFFF)));
                int grip = 7;
                bool left = point.X <= grip;
                bool right = point.X >= ClientSize.Width - grip;
                bool top = point.Y <= grip;
                bool bottom = point.Y >= ClientSize.Height - grip;
                if (left && top) { m.Result = (IntPtr)HTTOPLEFT; return; }
                if (right && top) { m.Result = (IntPtr)HTTOPRIGHT; return; }
                if (left && bottom) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                if (right && bottom) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                if (left) { m.Result = (IntPtr)HTLEFT; return; }
                if (right) { m.Result = (IntPtr)HTRIGHT; return; }
                if (top) { m.Result = (IntPtr)HTTOP; return; }
                if (bottom) { m.Result = (IntPtr)HTBOTTOM; return; }
            }
            base.WndProc(ref m);
        }

        private sealed class DeviceSnapshot
        {
            public string PnpId;
            public string StorageObjectId;
            public string Name;
            public GarminPaths Paths;
            public DeviceIndex Index;
            public ScanReport Report;
            public DeviceLedger Ledger;
            public bool HasApproval;
            public ulong Capacity;
            public ulong FreeSpace;
        }

        private sealed class DeleteWorkerResult
        {
            public bool Success;
            public string StatusText = "";
            public string PlaylistPath = "";
            public int PlaylistCount;
            public int DeletedTracks;
            public int FailedTracks;
            public int Rewrites;
            public int DeletedEmptyPlaylists;
            public string BackupPath;
            public UndoRecord Undo;

            public static DeleteWorkerResult Failure(string message, string backupPath)
            {
                DeleteWorkerResult result = new DeleteWorkerResult();
                result.Success = false;
                result.StatusText = message;
                result.BackupPath = backupPath;
                return result;
            }
        }

        private sealed class UndoEntry
        {
            public string PlaylistPath = "";
            public string ParentPath = "";
            public string OriginalText = "";
        }

        private sealed class UndoRecord
        {
            public List<UndoEntry> Entries = new List<UndoEntry>();
            public string PnpId = "";
            public string StorageObjectId = "";
            public string DeviceName = "";
            public string BackupPath = "";

            // 单歌单撤销仍只填一条；批量删除时按删除顺序放多条。
            public string FirstPlaylistPath
            {
                get { return Entries.Count == 0 ? "" : Entries[0].PlaylistPath; }
            }
        }

        private sealed class AlbumEntry
        {
            public string Name;
            public string Artist;
            public List<LocalTrack> Tracks;

            public AlbumEntry()
            {
                Name = "";
                Artist = "";
                Tracks = new List<LocalTrack>();
            }
        }

        private sealed class ArtistEntry
        {
            public string Name;
            public List<LocalTrack> Tracks;
            public HashSet<string> Albums;

            public ArtistEntry()
            {
                Name = "";
                Tracks = new List<LocalTrack>();
                Albums = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }
    }
}
