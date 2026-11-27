using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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

        private readonly LibraryStore _store;
        private LibraryIndex _index;
        private readonly AlbumArtCache _artCache;
        private LibraryList _list;
        private MainForm _watchForm;

        private LocalView _view = LocalView.Songs;
        private string _detailType;
        private string _detailName;
        private string _detailArtist;
        private string _detailFolder;
        private string _search = "";
        private string _filter = "all";
        private string _group = "none";
        private bool _busy;

        private Panel _topBar;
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
        private Label _selectionLabel;
        private Label _statusLabel;
        private Label _summaryLabel;
        private Label _countLabel;
        private FlowLayoutPanel _chips;
        private ComboBox _groupBox;
        private Panel _headerPanel;
        private Panel _searchPanel;

        private NavButton _navRecent;
        private NavButton _navSongs;
        private NavButton _navAlbums;
        private NavButton _navArtists;
        private NavButton _navPlaylists;
        private NavButton _navFolders;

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
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;

            _store = new LibraryStore();
            _index = _store.Load();
            _artCache = new AlbumArtCache();

            BuildUi();
            UpdateWindowRegion();

            Load += delegate
            {
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
                UpdateWindowRegion();
                ShowLocalView(LocalView.Songs);
                UpdateSummary();
                BeginInvoke(new Action(UpdateWindowRegion));
            };
            Shown += delegate { UpdateWindowRegion(); };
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
            actions.Width = 118;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.BackColor = Theme.Surface;
            actions.Padding = new Padding(0, 12, 12, 0);
            bar.Controls.Add(actions);

            UiButton close = MakeWindowButton("×", Theme.Danger);
            close.Click += delegate { Close(); };
            actions.Controls.Add(close);
            UiButton maximize = MakeWindowButton("□", Theme.Fg3);
            maximize.Click += delegate { ToggleMaximize(); };
            actions.Controls.Add(maximize);
            UiButton minimize = MakeWindowButton("–", Theme.Fg3);
            minimize.Click += delegate { WindowState = FormWindowState.Minimized; };
            actions.Controls.Add(minimize);

            Panel line = new Panel();
            line.Dock = DockStyle.Bottom;
            line.Height = 1;
            line.BackColor = Theme.Border;
            bar.Controls.Add(line);
            return bar;
        }

        private static UiButton MakeWindowButton(string text, Color hoverForeground)
        {
            UiButton button = new UiButton();
            button.Text = text;
            button.Ghost = true;
            button.Width = 30;
            button.Height = 28;
            button.Font = Theme.Small;
            button.ForeColor = Theme.Fg3;
            button.HoverColor = Theme.Selection;
            button.Margin = new Padding(3, 0, 0, 0);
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
            NavButton watchNav = new NavButton();
            watchNav.Title = "手表管理";
            watchNav.Icon = NavIcon.Tracks;
            watchNav.Width = 192;
            watchNav.Height = 38;
            watchNav.Margin = new Padding(0, 0, 0, 2);
            watchNav.Click += delegate { OpenWatchManager(); };
            flow.Controls.Add(watchNav);

            NavButton diagNav = new NavButton();
            diagNav.Title = "连接诊断";
            diagNav.Icon = NavIcon.None;
            diagNav.Width = 192;
            diagNav.Height = 38;
            diagNav.Margin = new Padding(0, 0, 0, 2);
            diagNav.Click += async delegate { await RunDiagnosticsAsync(); };
            flow.Controls.Add(diagNav);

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
            _backButton.Click += delegate { ShowLocalView(_view); };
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
            _searchPanel.BackColor = Theme.Surface;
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

        private LibraryList BuildList()
        {
            _list = new LibraryList(_artCache);
            _list.Dock = DockStyle.Fill;
            _list.BackColor = Theme.Canvas;
            _list.EmptyTitle = "还没有音乐";
            _list.EmptySubtitle = "添加一个音乐文件夹开始";
            _list.SelectionChanged += delegate { UpdateFooter(); };
            _list.ItemActivated += OnItemActivated;
            return _list;
        }

        private Panel BuildFooter()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.BackColor = Theme.Surface;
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

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.Width = 260;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.BackColor = Theme.Surface;
            actions.Padding = new Padding(0, 7, 12, 0);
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
            actions.Controls.Add(_addPlaylistButton);

            return footer;
        }

        private void ShowLocalView(LocalView view)
        {
            _view = view;
            _detailType = null;
            _detailName = "";
            _detailArtist = "";
            _detailFolder = "";
            _search = "";
            if (_searchBox != null) _searchBox.Text = "";
            _filter = "all";
            _group = "none";
            if (_groupBox != null) _groupBox.SelectedIndex = 0;
            SetNavSelected(view);
            BuildChips();
            RenderList();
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

        private void OnItemActivated(object sender, LibraryListRowEventArgs e)
        {
            LibraryListRow row = e.Row;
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
            if (_list == null) return;
            _backButton.Visible = !string.IsNullOrEmpty(_detailType);
            _removeFolderButton.Visible = _detailType == "folder";
            if (_importPlaylistButton != null)
                _importPlaylistButton.Visible = string.IsNullOrEmpty(_detailType)
                    && _view == LocalView.Playlists;
            _groupBox.Visible = _detailType == null && _view == LocalView.Songs;
            _list.ActivateOnClick = string.IsNullOrEmpty(_detailType)
                && (_view == LocalView.Albums || _view == LocalView.Artists
                    || _view == LocalView.Folders || _view == LocalView.Playlists);
            int titleLeft = _backButton.Visible ? 34 : 0;
            _title.Location = new Point(titleLeft, 0);
            _subtitle.Location = new Point(titleLeft + 1, 32);
            _title.Text = DetailTitle();
            _subtitle.Text = DetailSubtitle();

            if (!string.IsNullOrEmpty(_detailType))
            {
                RenderDetail();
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
                RenderPlaylistsPlaceholder();
            }
            UpdateSelectionSummary();
        }

        private string DetailTitle()
        {
            if (_detailType == "album") return "专辑 · " + _detailName;
            if (_detailType == "artist") return "歌手 · " + _detailName;
            if (_detailType == "folder") return "文件夹";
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
            if (_detailType == "folder") return _detailName;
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
                tracks.Sort(CompareTracks);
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

        private void RenderPlaylistsPlaceholder()
        {
            _list.SetColumns(PlaylistColumns());
            _list.EmptyTitle = "本地歌单";
            _list.EmptySubtitle = "用上方「导入 M3U/M3U8…」把手里的歌单导入手表；本地歌单编辑待后续";
            _list.SetRows(new List<LibraryListRow>());
            _countLabel.Text = "0 个歌单";
            _subtitle.Text = "本地歌单";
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
            int count = _list.SelectedCount;
            _selectionLabel.Text = count == 0 ? "未选择歌曲" : "已选 " + count + " 首";
            _importButton.Enabled = count > 0 && !_busy;
            _addPlaylistButton.Enabled = false;
        }

        private void UpdateFooter()
        {
            UpdateSelectionSummary();
        }

        private void SetStatus(string text)
        {
            if (_statusLabel != null) _statusLabel.Text = text;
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

        private void AddFolder()
        {
            if (_busy) return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择音乐文件夹（只索引，不改动文件）";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _index.AddFolder(dialog.SelectedPath, true);
                _store.Save(_index);
                UpdateSummary();
                Task ignored = ScanLibraryAsync();
            }
        }

        private async Task ScanLibraryAsync()
        {
            if (_busy) return;
            if (_index.Folders.Count == 0)
            {
                MessageBox.Show(this, "请先添加一个音乐文件夹。", "Garmin Music",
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
                        dialog.Finish();
                        SetStatus("扫描完成");
                        UpdateSummary();
                        MessageBox.Show(this,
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
                        MessageBox.Show(this, "扫描失败：" + ex.Message, "Garmin Music",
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
            if (_detailType != "folder") return;
            if (MessageBox.Show(this, "从库中移出这个文件夹？不会删除磁盘文件。",
                "Garmin Music", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            int removed = _index.RemoveFolder(_detailFolder);
            _store.Save(_index);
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

        private void OpenWatchManager()
        {
            if (_watchForm == null || _watchForm.IsDisposed) _watchForm = new MainForm();
            _watchForm.Show();
            _watchForm.BringToFront();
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
                MessageBox.Show(this, text, "连接诊断", MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                SetStatus("诊断失败");
                MessageBox.Show(this, ex.Message, "连接诊断", MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async Task ImportSelectedAsync()
        {
            IList<LocalTrack> tracks = GetSelectedTracks();
            if (tracks.Count == 0)
            {
                MessageBox.Show(this, "先在列表里勾选歌曲、专辑、歌手或文件夹。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            await ImportTracksAsync(tracks, SuggestedPlaylistName(), false);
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
                    foreach (LocalTrack item in _index.Tracks)
                        if (LibraryIndex.IsUnder(item.Path, folder.Root)) AddTrack(tracks, ids, item);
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

        private string SuggestedPlaylistName()
        {
            if (_list.SelectedItems.Count == 1)
            {
                LibraryListRow row = _list.SelectedItems[0];
                AlbumEntry album = row.Tag as AlbumEntry;
                if (album != null) return album.Name;
                ArtistEntry artist = row.Tag as ArtistEntry;
                if (artist != null) return artist.Name;
                LibraryFolder folder = row.Tag as LibraryFolder;
                if (folder != null)
                {
                    string name = Path.GetFileName(folder.Root.TrimEnd('\\', '/'));
                    return string.IsNullOrEmpty(name) ? folder.Root : name;
                }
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

        private async Task ImportTracksAsync(IList<LocalTrack> tracks, string suggestedPlaylist,
            bool createPlaylist)
        {
            if (_busy) return;
            if (tracks == null || tracks.Count == 0)
            {
                MessageBox.Show(this, "没有可导入的曲目。", "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _busy = true;
            UpdateSelectionSummary();
            if (_importPlaylistButton != null) _importPlaylistButton.Enabled = false;
            try
            {
                DeviceSnapshot snapshot = await ScanDeviceAsync();
                if (snapshot == null) return;
                if (!snapshot.HasApproval)
                {
                    DialogResult answer = MessageBox.Show(this,
                        "还没有写入许可。需要创建并删除一个临时歌单来验证写入，继续？",
                        "写入验证", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                    if (!await VerifyWriteAsync(snapshot)) return;
                }
                using (ImportDialog dialog = new ImportDialog(tracks, snapshot.Index,
                    snapshot.Ledger, snapshot.Paths, suggestedPlaylist, createPlaylist))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    await ExecuteImportAsync(dialog.Plan, snapshot);
                }
            }
            finally
            {
                _busy = false;
                if (_importPlaylistButton != null) _importPlaylistButton.Enabled = true;
                UpdateSelectionSummary();
            }
        }

        private async Task<DeviceSnapshot> ScanDeviceAsync()
        {
            DeviceSnapshot snapshot = null;
            string error = null;
            using (BusyDialog dialog = new BusyDialog("正在读取手表", "只读扫描，不会修改手表"))
            {
                dialog.Shown += async delegate
                {
                    dialog.Report("正在读取手表音乐…", 0, 0);
                    try
                    {
                        snapshot = await Task.Run(delegate
                        {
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
                                ScanReport report = DeviceScanner.Scan(session, paths);
                                ulong free = session.GetFreeSpace();
                                DeviceLedger ledger = DeviceLedger.Load(target.PnpId);
                                ledger.StorageObjectId = session.StorageObjectId;
                                bool approved = true;
                                try
                                {
                                    WriteApprovalStore.Require(target.PnpId,
                                        session.StorageObjectId);
                                }
                                catch { approved = false; }
                                DeviceSnapshot value = new DeviceSnapshot();
                                value.PnpId = target.PnpId;
                                value.StorageObjectId = session.StorageObjectId;
                                value.Name = target.FriendlyName;
                                value.Paths = paths;
                                value.Index = DeviceIndex.FromReport(report, target.PnpId,
                                    session.StorageObjectId, free);
                                value.Ledger = ledger;
                                value.HasApproval = approved;
                                return value;
                            }
                        });
                    }
                    catch (Exception ex) { error = ex.Message; }
                    finally { dialog.Finish(); }
                };
                dialog.ShowDialog(this);
            }
            if (!string.IsNullOrEmpty(error))
            {
                MessageBox.Show(this, error, "读取手表失败", MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return null;
            }
            return snapshot;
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
                MessageBox.Show(this, "写入验证失败：" + error, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            if (result == null || !result.Success)
            {
                MessageBox.Show(this,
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
                    catch (Exception ex) { error = ex.Message; }
                    finally { dialog.Finish(); }
                };
                dialog.ShowDialog(this);
            }
            if (!string.IsNullOrEmpty(error))
            {
                MessageBox.Show(this, "导入失败：" + error, "Garmin Music",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (result == null) return;
            System.Text.StringBuilder message = new System.Text.StringBuilder();
            message.AppendLine(result.Cancelled ? "导入已取消。" : "导入完成。");
            message.AppendLine("成功 " + result.Succeeded + " · 失败 " + result.Failed
                + " · 跳过 " + result.Skipped);
            message.AppendLine("写入 " + Theme.FormatBytes(result.BytesWritten));
            if (!string.IsNullOrEmpty(result.PlaylistName))
                message.AppendLine("歌单：" + result.PlaylistName);
            if (!string.IsNullOrEmpty(result.PlaylistError))
                message.AppendLine("歌单写入失败：" + result.PlaylistError);
            if (!string.IsNullOrEmpty(result.Error))
                message.AppendLine("错误：" + result.Error);
            message.AppendLine();
            message.AppendLine("请断开重连手表以刷新音乐索引。");
            MessageBox.Show(this, message.ToString(), "Garmin Music",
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
                    MessageBox.Show(this, "读取歌单失败：" + ex.Message, "Garmin Music",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (parsed.Tracks.Count == 0)
                {
                    MessageBox.Show(this, "歌单里没有找到库内曲目。先把对应文件夹加入本地库并扫描。",
                        "Garmin Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (parsed.Missing > 0)
                {
                    DialogResult answer = MessageBox.Show(this,
                        "找到 " + parsed.Tracks.Count + " 首，缺失 " + parsed.Missing
                        + " 条。只导入找到的曲目？", "Garmin Music",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                }
                string name = Path.GetFileNameWithoutExtension(dialog.FileName);
                Task ignored = ImportTracksAsync(parsed.Tracks, name, true);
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
                else if (_list.SelectedCount > 0) _list.ClearSelection();
                else if (!string.IsNullOrEmpty(_detailType)) ShowLocalView(_view);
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
            if (WindowState == FormWindowState.Normal
                && ClientSize.Width >= 400 && ClientSize.Height >= 300)
            {
                using (GraphicsPath path = Theme.Round(ClientRectangle, 10))
                    Region = new Region(path);
            }
            else Region = null;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWindowRegion();
        }

        protected override void WndProc(ref Message m)
        {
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
            public DeviceLedger Ledger;
            public bool HasApproval;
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
