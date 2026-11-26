using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Scan;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.App
{
    public sealed class MainForm : Form
    {
        private enum ViewMode { Tracks, Playlists, Duplicates, Orphans }

        private ScanReport _report;
        private PlaylistIndex _index;
        private ViewMode _mode = ViewMode.Tracks;
        private string _search = "";
        private ulong _freeSpace;
        private bool _busy;

        private Panel _topBar;
        private ItemList _list;
        private TextBox _searchBox;
        private UiButton _rescan;
        private UiButton _selectAll;
        private UiButton _clearAll;
        private UiButton _detailButton;
        private UiButton _clearSelection;
        private NavButton _navTracks;
        private NavButton _navPlaylists;
        private NavButton _navDuplicates;
        private NavButton _navOrphans;

        private Label _viewTitle;
        private Label _viewSubtitle;
        private Label _countLabel;
        private Label _status;
        private Label _statusDot;
        private Label _footerSelection;
        private Label _deviceName;
        private Label _deviceStatus;
        private Label _freeSpaceLabel;
        private StorageBar _storageBar;

        private WheelRouter _wheelRouter;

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

        public MainForm()
        {
            Text = "Garmin Music Manager";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1280, 840);
            MinimumSize = new Size(1080, 720);
            BackColor = Theme.Canvas;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            BuildUi();
            UpdateWindowRegion();
            Load += async delegate { await ScanAsync(); };
            FormClosed += delegate
            {
                if (_wheelRouter != null) Application.RemoveMessageFilter(_wheelRouter);
            };
            KeyDown += OnFormKeyDown;
        }

        private void BuildUi()
        {
            _topBar = BuildTopBar();
            Panel footer = BuildFooter();

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Canvas;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Panel sidebar = BuildSidebar();
            Panel content = BuildContent();
            sidebar.Dock = DockStyle.Fill;
            content.Dock = DockStyle.Fill;
            body.Controls.Add(sidebar, 0, 0);
            body.Controls.Add(content, 1, 0);

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(_topBar);
            footer.Dock = DockStyle.Bottom;
            _topBar.Dock = DockStyle.Top;

            _wheelRouter = new WheelRouter(_list);
            Application.AddMessageFilter(_wheelRouter);
        }

        private Panel BuildTopBar()
        {
            Panel bar = new Panel();
            bar.Height = 58;
            bar.BackColor = Theme.Surface;
            bar.MouseDown += DragWindow;
            bar.DoubleClick += delegate { ToggleMaximize(); };

            LogoBadge logo = new LogoBadge();
            logo.Location = new Point(20, 15);
            logo.Size = new Size(28, 28);
            logo.MouseDown += DragWindow;
            logo.DoubleClick += delegate { ToggleMaximize(); };
            bar.Controls.Add(logo);

            Label title = new Label();
            title.Text = "Garmin Music";
            title.ForeColor = Theme.Text;
            title.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            title.AutoSize = true;
            title.BackColor = Theme.Surface;
            title.Location = new Point(58, 8);
            title.MouseDown += DragWindow;
            title.DoubleClick += delegate { ToggleMaximize(); };
            bar.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "手表音乐管理器";
            sub.ForeColor = Theme.Fg4;
            sub.Font = Theme.Micro;
            sub.AutoSize = true;
            sub.BackColor = Theme.Surface;
            sub.Location = new Point(58, 30);
            sub.MouseDown += DragWindow;
            bar.Controls.Add(sub);

            Panel line = new Panel();
            line.Dock = DockStyle.Bottom;
            line.Height = 1;
            line.BackColor = Theme.Border;
            bar.Controls.Add(line);

            FlowLayoutPanel win = new FlowLayoutPanel();
            win.Dock = DockStyle.Right;
            win.Width = 156;
            win.FlowDirection = FlowDirection.RightToLeft;
            win.WrapContents = false;
            win.BackColor = Theme.Surface;
            win.Padding = new Padding(0, 14, 10, 0);

            UiButton close = new UiButton();
            close.Text = "×";
            close.Width = 38;
            close.Height = 30;
            close.Ghost = true;
            close.ForeColor = Theme.Fg3;
            close.HoverColor = Theme.AccentSoft;
            close.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            close.Click += delegate { Close(); };
            win.Controls.Add(close);

            UiButton max = new UiButton();
            max.Text = "□";
            max.Width = 38;
            max.Height = 30;
            max.Ghost = true;
            max.ForeColor = Theme.Fg3;
            max.Click += delegate { ToggleMaximize(); };
            win.Controls.Add(max);

            UiButton min = new UiButton();
            min.Text = "—";
            min.Width = 38;
            min.Height = 30;
            min.Ghost = true;
            min.ForeColor = Theme.Fg3;
            min.Click += delegate { WindowState = FormWindowState.Minimized; };
            win.Controls.Add(min);

            bar.Controls.Add(win);
            return bar;
        }

        private Panel BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.BackColor = Theme.Surface;
            sidebar.Padding = new Padding(16, 18, 16, 16);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = false;
            flow.BackColor = Theme.Surface;

            CardPanel device = new CardPanel();
            device.Width = 192;
            device.Height = 104;
            device.Margin = new Padding(0, 0, 0, 20);
            device.CardColor = Theme.Subtle;
            device.Radius = 10;

            WatchGlyph watch = new WatchGlyph();
            watch.Location = new Point(14, 14);
            watch.Size = new Size(30, 30);
            watch.BackColor = Theme.Subtle;
            device.Controls.Add(watch);

            _deviceName = new Label();
            _deviceName.Text = "等待手表";
            _deviceName.ForeColor = Theme.Text;
            _deviceName.Font = Theme.BodyBold;
            _deviceName.AutoSize = false;
            _deviceName.AutoEllipsis = true;
            _deviceName.BackColor = Theme.Subtle;
            _deviceName.Location = new Point(52, 11);
            _deviceName.Size = new Size(126, 22);
            device.Controls.Add(_deviceName);

            _deviceStatus = new Label();
            _deviceStatus.Text = "○ 未连接";
            _deviceStatus.ForeColor = Theme.Fg4;
            _deviceStatus.Font = Theme.Small;
            _deviceStatus.AutoSize = false;
            _deviceStatus.BackColor = Theme.Subtle;
            _deviceStatus.Location = new Point(52, 33);
            _deviceStatus.Size = new Size(126, 18);
            device.Controls.Add(_deviceStatus);

            _freeSpaceLabel = new Label();
            _freeSpaceLabel.Text = "— 可用";
            _freeSpaceLabel.ForeColor = Theme.Fg3;
            _freeSpaceLabel.Font = Theme.Micro;
            _freeSpaceLabel.AutoSize = false;
            _freeSpaceLabel.BackColor = Theme.Subtle;
            _freeSpaceLabel.Location = new Point(52, 58);
            _freeSpaceLabel.Size = new Size(126, 16);
            device.Controls.Add(_freeSpaceLabel);

            Label transport = new Label();
            transport.Text = "USB · MTP · 只读访问";
            transport.ForeColor = Theme.Fg4;
            transport.Font = Theme.Micro;
            transport.AutoSize = false;
            transport.BackColor = Theme.Subtle;
            transport.Location = new Point(14, 80);
            transport.Size = new Size(164, 16);
            device.Controls.Add(transport);
            flow.Controls.Add(device);

            Label lib = new Label();
            lib.Text = "资料库";
            lib.ForeColor = Theme.Fg4;
            lib.Font = Theme.MicroBold;
            lib.AutoSize = false;
            lib.BackColor = Theme.Surface;
            lib.Width = 184;
            lib.Height = 18;
            lib.TextAlign = ContentAlignment.MiddleLeft;
            lib.Margin = new Padding(4, 0, 0, 6);
            flow.Controls.Add(lib);

            _navTracks = MakeNav("全部曲目", ViewMode.Tracks, NavIcon.Tracks);
            _navPlaylists = MakeNav("歌单", ViewMode.Playlists, NavIcon.Playlists);
            _navDuplicates = MakeNav("重复曲目", ViewMode.Duplicates, NavIcon.Duplicates);
            _navOrphans = MakeNav("孤儿曲目", ViewMode.Orphans, NavIcon.Orphans);
            _navTracks.Selected = true;
            flow.Controls.Add(_navTracks);
            flow.Controls.Add(_navPlaylists);
            flow.Controls.Add(_navDuplicates);
            flow.Controls.Add(_navOrphans);

            Label note = new Label();
            note.Text = "只读预览，不会写入设备。\n写入功能会在后续版本单独开放。";
            note.ForeColor = Theme.Fg4;
            note.Font = Theme.Micro;
            note.AutoSize = false;
            note.BackColor = Theme.Surface;
            note.Width = 184;
            note.Height = 38;
            note.Margin = new Padding(4, 22, 0, 0);
            flow.Controls.Add(note);

            sidebar.Controls.Add(flow);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 66;
            bottom.BackColor = Theme.Surface;

            _rescan = new UiButton();
            _rescan.Text = "重新扫描";
            _rescan.Primary = true;
            _rescan.Dock = DockStyle.Top;
            _rescan.Height = 38;
            _rescan.Font = Theme.Body;
            _rescan.Click += async delegate { await ScanAsync(); };
            bottom.Controls.Add(_rescan);

            Label readOnly = new Label();
            readOnly.Text = "只读模式 · 不写入设备";
            readOnly.ForeColor = Theme.Fg4;
            readOnly.Font = Theme.Micro;
            readOnly.AutoSize = false;
            readOnly.TextAlign = ContentAlignment.MiddleCenter;
            readOnly.BackColor = Theme.Surface;
            readOnly.Dock = DockStyle.Bottom;
            readOnly.Height = 20;
            bottom.Controls.Add(readOnly);
            sidebar.Controls.Add(bottom);

            Panel rightLine = new Panel();
            rightLine.Dock = DockStyle.Right;
            rightLine.Width = 1;
            rightLine.BackColor = Theme.Border;
            sidebar.Controls.Add(rightLine);
            return sidebar;
        }

        private NavButton MakeNav(string title, ViewMode mode, NavIcon icon)
        {
            NavButton button = new NavButton();
            button.Title = title;
            button.Icon = icon;
            button.Width = 192;
            button.Height = 38;
            button.Margin = new Padding(0, 0, 0, 2);
            button.Click += delegate { SwitchView(mode); };
            return button;
        }

        private Panel BuildContent()
        {
            Panel content = new Panel();
            content.BackColor = Theme.Canvas;
            content.Padding = new Padding(26, 16, 26, 14);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.BackColor = Theme.Canvas;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            layout.Controls.Add(BuildHeader(), 0, 0);
            layout.Controls.Add(BuildToolbar(), 0, 1);
            layout.Controls.Add(BuildList(), 0, 2);
            content.Controls.Add(layout);
            return content;
        }

        private Panel BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Theme.Canvas;

            _viewTitle = new Label();
            _viewTitle.Text = "全部曲目";
            _viewTitle.ForeColor = Theme.Text;
            _viewTitle.Font = Theme.Heading;
            _viewTitle.AutoSize = true;
            _viewTitle.BackColor = Theme.Canvas;
            _viewTitle.Location = new Point(0, 0);
            header.Controls.Add(_viewTitle);

            _viewSubtitle = new Label();
            _viewSubtitle.Text = "连接手表后开始扫描";
            _viewSubtitle.ForeColor = Theme.Fg3;
            _viewSubtitle.Font = Theme.Small;
            _viewSubtitle.AutoSize = true;
            _viewSubtitle.BackColor = Theme.Canvas;
            _viewSubtitle.Location = new Point(1, 36);
            header.Controls.Add(_viewSubtitle);

            CardPanel search = new CardPanel();
            search.Width = 300;
            search.Height = 38;
            search.Radius = 8;
            search.CardColor = Theme.Surface;
            search.BackColor = Color.Transparent;
            search.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            search.Location = new Point(Math.Max(0, header.Width - 300), 4);
            header.Resize += delegate { search.Location = new Point(Math.Max(0, header.Width - 300), 4); };

            _searchBox = new TextBox();
            _searchBox.BorderStyle = BorderStyle.None;
            _searchBox.BackColor = Theme.Surface;
            _searchBox.ForeColor = Theme.Text;
            _searchBox.Font = Theme.Body;
            _searchBox.Location = new Point(14, 8);
            _searchBox.Width = 270;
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
                if (_report != null) ShowView(_mode);
            };
            search.Controls.Add(_searchBox);
            header.Controls.Add(search);
            return header;
        }

        private Panel BuildToolbar()
        {
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.BackColor = Theme.Canvas;

            _countLabel = new Label();
            _countLabel.Text = "正在准备…";
            _countLabel.ForeColor = Theme.Fg3;
            _countLabel.Font = Theme.Small;
            _countLabel.AutoSize = false;
            _countLabel.BackColor = Theme.Canvas;
            _countLabel.Location = new Point(1, 6);
            _countLabel.Size = new Size(420, 20);
            toolbar.Controls.Add(_countLabel);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.AutoSize = true;
            actions.BackColor = Theme.Canvas;
            actions.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            actions.Location = new Point(Math.Max(0, toolbar.Width - 124), 0);
            toolbar.Resize += delegate
            {
                actions.Location = new Point(Math.Max(0, toolbar.Width - actions.Width), 0);
            };

            _clearAll = new UiButton();
            _clearAll.Text = "清空";
            _clearAll.Width = 52;
            _clearAll.Height = 26;
            _clearAll.Ghost = true;
            _clearAll.Font = Theme.Small;
            _clearAll.ForeColor = Theme.Fg3;
            _clearAll.HoverColor = Theme.Selection;
            _clearAll.Margin = new Padding(4, 3, 0, 0);
            _clearAll.Click += delegate { _list.ClearSelection(); };
            actions.Controls.Add(_clearAll);

            _selectAll = new UiButton();
            _selectAll.Text = "全选";
            _selectAll.Width = 52;
            _selectAll.Height = 26;
            _selectAll.Ghost = true;
            _selectAll.Font = Theme.Small;
            _selectAll.ForeColor = Theme.Fg3;
            _selectAll.HoverColor = Theme.Selection;
            _selectAll.Margin = new Padding(4, 3, 0, 0);
            _selectAll.Click += delegate { _list.SelectAll(); };
            actions.Controls.Add(_selectAll);

            toolbar.Controls.Add(actions);
            return toolbar;
        }

        private ItemList BuildList()
        {
            _list = new ItemList();
            _list.Dock = DockStyle.Fill;
            _list.BackColor = Theme.Canvas;
            _list.EmptyTitle = "正在连接手表…";
            _list.EmptySubtitle = "请保持手表解锁并连接 USB";
            _list.SelectionChanged += delegate { UpdateFooter(); };
            _list.ItemActivated += delegate(object sender, ListRowActivatedEventArgs e)
            {
                OpenDetail(e.Row.Tag);
            };
            return _list;
        }

        private Panel BuildFooter()
        {
            Panel footer = new Panel();
            footer.Height = 62;
            footer.BackColor = Theme.Surface;

            Panel left = new Panel();
            left.Dock = DockStyle.Fill;
            left.BackColor = Theme.Surface;
            footer.Controls.Add(left);

            _statusDot = new Label();
            _statusDot.Text = "●";
            _statusDot.ForeColor = Theme.Fg4;
            _statusDot.Font = new Font("Microsoft YaHei UI", 8f);
            _statusDot.AutoSize = false;
            _statusDot.BackColor = Theme.Surface;
            _statusDot.TextAlign = ContentAlignment.MiddleLeft;
            _statusDot.Location = new Point(22, 21);
            _statusDot.Size = new Size(14, 20);
            left.Controls.Add(_statusDot);

            _status = new Label();
            _status.Text = "正在准备…";
            _status.ForeColor = Theme.Fg3;
            _status.Font = Theme.Small;
            _status.AutoSize = false;
            _status.AutoEllipsis = true;
            _status.BackColor = Theme.Surface;
            _status.Location = new Point(38, 21);
            _status.Size = new Size(240, 20);
            left.Controls.Add(_status);

            _footerSelection = new Label();
            _footerSelection.Text = "";
            _footerSelection.ForeColor = Theme.Fg2;
            _footerSelection.Font = Theme.Small;
            _footerSelection.AutoSize = false;
            _footerSelection.AutoEllipsis = true;
            _footerSelection.BackColor = Theme.Surface;
            _footerSelection.Location = new Point(286, 21);
            _footerSelection.Size = new Size(240, 20);
            _footerSelection.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            left.Controls.Add(_footerSelection);
            left.Resize += delegate
            {
                _footerSelection.Width = Math.Max(80, left.Width - 294);
            };

            _storageBar = new StorageBar();
            _storageBar.Dock = DockStyle.Right;
            _storageBar.Width = 330;
            _storageBar.SetMessage("等待手表");
            footer.Controls.Add(_storageBar);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.Width = 224;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.BackColor = Theme.Surface;
            actions.Padding = new Padding(0, 15, 20, 0);
            footer.Controls.Add(actions);

            _detailButton = new UiButton();
            _detailButton.Text = "查看详情";
            _detailButton.Primary = true;
            _detailButton.Width = 96;
            _detailButton.Height = 32;
            _detailButton.Enabled = false;
            _detailButton.Click += delegate
            {
                IList<ListRow> selected = _list.SelectedItems;
                if (selected.Count == 1) OpenDetail(selected[0].Tag);
            };
            actions.Controls.Add(_detailButton);

            _clearSelection = new UiButton();
            _clearSelection.Text = "取消选择";
            _clearSelection.Width = 88;
            _clearSelection.Height = 32;
            _clearSelection.Ghost = true;
            _clearSelection.ForeColor = Theme.Fg2;
            _clearSelection.HoverColor = Theme.Selection;
            _clearSelection.Enabled = false;
            _clearSelection.Click += delegate { _list.ClearSelection(); };
            actions.Controls.Add(_clearSelection);

            Panel line = new Panel();
            line.Dock = DockStyle.Top;
            line.Height = 1;
            line.BackColor = Theme.Border;
            footer.Controls.Add(line);

            return footer;
        }

        private async Task ScanAsync()
        {
            if (_busy) return;
            _busy = true;
            _rescan.Enabled = false;
            _rescan.Text = "正在扫描…";
            _storageBar.SetMessage("正在读取存储…");
            SetStatus("正在寻找手表…", Theme.Amber);
            _deviceStatus.Text = "◌ 正在连接";
            _deviceStatus.ForeColor = Theme.Amber;
            if (_report == null)
            {
                _list.EmptyTitle = "正在连接手表…";
                _list.EmptySubtitle = "请保持手表解锁并连接 USB";
                _list.SetRows(null);
                _viewSubtitle.Text = "正在读取手表音乐…";
                _countLabel.Text = "正在准备…";
            }

            try
            {
                WpdDeviceInfo device = await Task.Run((Func<WpdDeviceInfo>)WaitForDevice);
                if (device == null)
                {
                    SetStatus("未检测到手表 · 解锁后重新插拔 USB", Theme.Fg4);
                    _deviceName.Text = "未连接";
                    _deviceStatus.Text = "○ 等待手表";
                    _deviceStatus.ForeColor = Theme.Fg4;
                    _freeSpaceLabel.Text = "— 可用";
                    _report = null;
                    _index = null;
                    _storageBar.SetMessage("未连接");
                    UpdateNavBadges();
                    _list.EmptyTitle = "未检测到手表";
                    _list.EmptySubtitle = "解锁手表后重新插拔 USB，再点击重新扫描";
                    _list.SetRows(null);
                    _viewSubtitle.Text = "连接手表后开始扫描";
                    _countLabel.Text = "未连接设备";
                    return;
                }

                _deviceName.Text = string.IsNullOrEmpty(device.FriendlyName) ? "Garmin 手表" : device.FriendlyName;
                _deviceStatus.Text = "● 已连接";
                _deviceStatus.ForeColor = Theme.Green;
                _storageBar.SetMessage("正在读取存储…");
                SetStatus("正在读取手表音乐…", Theme.Blue);
                _viewSubtitle.Text = "正在读取曲目与歌单…";
                _list.EmptyTitle = "正在读取手表音乐…";
                _list.EmptySubtitle = "曲目较多时可能需要十几秒";
                _list.SetRows(null);

                ScanResult result = await Task.Run((Func<ScanResult>)delegate
                {
                    return RunScan(device);
                });

                _report = result.Report;
                _freeSpace = result.FreeSpace;
                _index = PlaylistIndex.Build(_report.Playlists);
                _freeSpaceLabel.Text = Theme.FormatBytes((long)_freeSpace) + " 可用";
                _storageBar.SetData(result.Capacity, _freeSpace, _report.TotalTrackBytes);
                UpdateNavBadges();
                SetStatus(string.Format("就绪 · {0:N0} 首曲目 · {1:N0} 个歌单",
                    _report.TrackCount, _report.PlaylistCount), Theme.Green);
                ShowView(_mode);
            }
            catch (Exception ex)
            {
                SetStatus("扫描失败：" + ex.Message, Theme.Danger);
                _deviceStatus.Text = "○ 连接异常";
                _deviceStatus.ForeColor = Theme.Danger;
                _storageBar.SetMessage("存储不可用");
                _report = null;
                _index = null;
                _freeSpaceLabel.Text = "— 可用";
                UpdateNavBadges();
                _list.EmptyTitle = "扫描失败";
                _list.EmptySubtitle = ex.Message;
                _list.SetRows(null);
            }
            finally
            {
                _busy = false;
                _rescan.Enabled = true;
                _rescan.Text = "重新扫描";
            }
        }

        private static WpdDeviceInfo WaitForDevice()
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < deadline)
            {
                foreach (WpdDeviceInfo device in WpdSessionFactory.FindDevices())
                    if (LooksLikeGarmin(device)) return device;
                System.Threading.Thread.Sleep(500);
            }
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

        private static ScanResult RunScan(WpdDeviceInfo device)
        {
            ScanResult result = new ScanResult();
            using (WpdSession session = new WpdSession())
            {
                session.Open(device.PnpId);
                GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                result.Report = DeviceScanner.Scan(session, paths);
                ulong capacity;
                session.GetStorageSpace(out capacity, out result.FreeSpace);
                result.Capacity = capacity;
            }
            return result;
        }

        private void SwitchView(ViewMode mode)
        {
            if (_mode == mode && _report != null) return;
            _mode = mode;
            ShowView(mode);
        }

        private void ShowView(ViewMode mode)
        {
            _mode = mode;
            _navTracks.Selected = mode == ViewMode.Tracks;
            _navPlaylists.Selected = mode == ViewMode.Playlists;
            _navDuplicates.Selected = mode == ViewMode.Duplicates;
            _navOrphans.Selected = mode == ViewMode.Orphans;
            _viewTitle.Text = TitleFor(mode);

            if (_report == null)
            {
                if (!_busy)
                {
                    _list.EmptyTitle = "等待手表连接";
                    _list.EmptySubtitle = "连接手表后自动读取音乐库";
                    _list.SetRows(null);
                }
                return;
            }

            List<ListRow> rows = BuildRows(mode);
            _viewSubtitle.Text = SubtitleFor(mode);
            _list.EmptyTitle = EmptyTitleFor(mode);
            _list.EmptySubtitle = _search.Length > 0 ? "换个关键词再试试" : EmptySubtitleFor(mode);
            SetColumnsForMode(mode);
            _list.SetRows(rows);
            _list.ScrollToTop();
            UpdateFooter();
            UpdateCountLabel();
        }

        private void SetColumnsForMode(ViewMode mode)
        {
            if (mode == ViewMode.Playlists)
                _list.SetColumns("曲目", "总时长", "缺失", 72, 90, 64);
            else if (mode == ViewMode.Duplicates)
                _list.SetColumns("组内", "可省", "状态", 68, 88, 84);
            else
                _list.SetColumns("时长", "大小", "引用", 72, 84, 64);
            _list.ActivateOnClick = mode == ViewMode.Duplicates
                || mode == ViewMode.Playlists || mode == ViewMode.Orphans;
        }

        private List<ListRow> BuildRows(ViewMode mode)
        {
            List<ListRow> rows = new List<ListRow>();
            if (mode == ViewMode.Tracks)
            {
                foreach (TrackInfo track in _report.Tracks)
                    if (MatchTrack(track)) rows.Add(MakeTrackRow(track));
            }
            else if (mode == ViewMode.Orphans)
            {
                foreach (TrackInfo track in _report.Orphans)
                    if (MatchTrack(track)) rows.Add(MakeTrackRow(track));
            }
            else if (mode == ViewMode.Playlists)
            {
                foreach (PlaylistInfo playlist in _report.Playlists)
                    if (MatchPlaylist(playlist)) rows.Add(MakePlaylistRow(playlist));
            }
            else
            {
                foreach (DuplicateGroup group in _report.Duplicates)
                    if (MatchDuplicate(group)) rows.Add(MakeDuplicateRow(group));
            }
            return rows;
        }

        private ListRow MakeTrackRow(TrackInfo track)
        {
            ListRow row = new ListRow();
            row.Tag = track;
            row.Title = string.IsNullOrEmpty(track.Title) ? Path.GetFileName(track.Path) : track.Title;
            string artist = string.IsNullOrEmpty(track.Artist) ? "未知艺人" : track.Artist;
            row.Subtitle = string.IsNullOrEmpty(track.Album) ? artist : artist + " · " + track.Album;
            row.Col1 = Theme.FormatDuration(track.DurationTicks);
            row.Col2 = Theme.FormatBytes((long)track.Size);
            int references = _index == null ? 0 : _index.GetReferenceCount(track.Path);
            row.Col3 = references.ToString();
            row.Col3Color = references > 0 ? Theme.Fg3 : Theme.Fg4;
            return row;
        }

        private ListRow MakePlaylistRow(PlaylistInfo playlist)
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

        private ListRow MakeDuplicateRow(DuplicateGroup group)
        {
            ListRow row = new ListRow();
            row.Tag = group;
            row.Title = group.Keeper.Title;
            string artist = string.IsNullOrEmpty(group.Keeper.Artist) ? "未知艺人" : group.Keeper.Artist;
            row.Subtitle = artist + " · " + group.Tracks.Count + " 首一致";
            long savings = 0;
            foreach (TrackInfo candidate in group.Candidates) savings += (long)candidate.Size;
            row.Col1 = group.Tracks.Count + " 首";
            row.Col2 = Theme.FormatBytes(savings);
            row.Col3 = group.Verified ? "已确认" : "疑似重复";
            row.Col3Color = group.Verified ? Theme.Green : Theme.Amber;
            return row;
        }

        private void OpenDetail(object tag)
        {
            TrackInfo track = tag as TrackInfo;
            PlaylistInfo playlist = tag as PlaylistInfo;
            DuplicateGroup group = tag as DuplicateGroup;

            if (track != null)
            {
                int references = _index == null ? 0 : _index.GetReferenceCount(track.Path);
                List<InfoRow> rows = new List<InfoRow>();
                if (_index != null)
                {
                    foreach (string playlistPath in _index.GetPlaylistsReferencing(track.Path))
                    {
                        PlaylistInfo owner = FindPlaylist(playlistPath);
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
                DetailDialog dialog = new DetailDialog("曲目详情", track.Title,
                    string.IsNullOrEmpty(track.Artist) ? "未知艺人" : track.Artist,
                    meta, "路径   " + track.Path, CoverLabelFor(track),
                    "引用此曲目的歌单（" + rows.Count + "）", rows);
                dialog.ShowDialog(this);
                return;
            }

            if (playlist != null)
            {
                long ticks = 0;
                List<InfoRow> rows = new List<InfoRow>();
                foreach (PlaylistEntry entry in playlist.Entries)
                {
                    InfoRow row = new InfoRow();
                    if (entry.Track != null)
                    {
                        ticks += entry.Track.DurationTicks;
                        row.Title = entry.Track.Title;
                        row.Subtitle = entry.Path;
                        row.Meta = Theme.FormatDuration(entry.Track.DurationTicks);
                    }
                    else
                    {
                        row.Title = "（未解析）" + entry.RawPath;
                        row.Subtitle = entry.Path.Length > 0 ? entry.Path : entry.RawPath;
                    }
                    if (entry.IsDangling)
                    {
                        row.Badge = "缺失";
                        row.BadgeColor = Theme.Danger;
                        row.Subtitle = entry.RawPath + " · 文件不存在";
                    }
                    else if (entry.IsAmbiguous)
                    {
                        row.Badge = "歧义";
                        row.BadgeColor = Theme.Amber;
                        row.Subtitle = entry.Path + " · 路径存在多个匹配";
                    }
                    rows.Add(row);
                }
                string meta = "曲目   " + playlist.Entries.Count + " 首"
                    + "\n总时长   " + Theme.FormatDuration(ticks)
                    + "\n缺失   " + CountDangling(playlist) + " 条";
                DetailDialog dialog = new DetailDialog("歌单详情", playlist.Name,
                    playlist.Entries.Count + " 首曲目", meta, "文件   " + playlist.File.Path,
                    InitialOf(playlist.Name), "曲目（" + playlist.Entries.Count + "）", rows);
                dialog.ShowDialog(this);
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
                    InfoRow row = new InfoRow();
                    row.Title = member.Title;
                    row.Subtitle = member.Path;
                    row.Meta = Theme.FormatBytes((long)member.Size);
                    row.Badge = keeper ? "保留" : "候选删除";
                    row.BadgeColor = keeper ? Theme.Green : Theme.Fg3;
                    rows.Add(row);
                }
                string meta = "相同   " + group.Tracks.Count + " 首 · 大小与时长一致"
                    + "\n可省   " + Theme.FormatBytes(savings)
                    + "\n校验   " + (group.Verified ? "已通过 SHA-256" : "删除前会做 SHA-256");
                DetailDialog dialog = new DetailDialog("重复组详情", group.Keeper.Title,
                    string.IsNullOrEmpty(group.Keeper.Artist) ? "未知艺人" : group.Keeper.Artist,
                    meta, "保留曲目   " + group.Keeper.Path, CoverLabelFor(group.Keeper),
                    "组内曲目（" + group.Tracks.Count + "）", rows);
                dialog.ShowDialog(this);
            }
        }

        private PlaylistInfo FindPlaylist(string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (PlaylistInfo playlist in _report.Playlists)
                if (string.Equals(DevicePaths.Normalize(playlist.File.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return playlist;
            return null;
        }

        private static string CoverLabelFor(TrackInfo track)
        {
            if (track == null) return "";
            if (!string.IsNullOrEmpty(track.Album)) return InitialOf(track.Album);
            if (!string.IsNullOrEmpty(track.Title)) return InitialOf(track.Title);
            return "";
        }

        private static string InitialOf(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string trimmed = value.Trim();
            if (trimmed.Length == 0) return "";
            if (char.IsHighSurrogate(trimmed[0]) && trimmed.Length > 1)
                return trimmed.Substring(0, 2).ToUpperInvariant();
            return trimmed.Substring(0, 1).ToUpperInvariant();
        }

        private static int CountDangling(PlaylistInfo playlist)
        {
            int count = 0;
            foreach (PlaylistEntry entry in playlist.Entries)
                if (entry.IsDangling) count++;
            return count;
        }

        private void UpdateNavBadges()
        {
            _navTracks.Badge = _report == null ? "" : _report.TrackCount.ToString("N0");
            _navPlaylists.Badge = _report == null ? "" : _report.PlaylistCount.ToString("N0");
            _navDuplicates.Badge = _report == null ? "" : _report.Duplicates.Count.ToString("N0");
            _navOrphans.Badge = _report == null ? "" : _report.OrphanTrackCount.ToString("N0");
        }

        private void UpdateFooter()
        {
            int count = _list.SelectedCount;
            _detailButton.Enabled = count == 1;
            _clearSelection.Enabled = count > 0;
            _footerSelection.Text = count == 0 ? "" : BuildSelectionText();
            UpdateCountLabel();
        }

        private string BuildSelectionText()
        {
            IList<ListRow> selected = _list.SelectedItems;
            if (_mode == ViewMode.Playlists)
            {
                int tracks = 0;
                foreach (ListRow item in selected)
                {
                    PlaylistInfo playlist = item.Tag as PlaylistInfo;
                    if (playlist != null) tracks += playlist.Entries.Count;
                }
                return string.Format("已选 {0} 个歌单 · {1} 首曲目", selected.Count, tracks);
            }
            if (_mode == ViewMode.Duplicates)
            {
                int extras = 0;
                long savings = 0;
                foreach (ListRow item in selected)
                {
                    DuplicateGroup group = item.Tag as DuplicateGroup;
                    if (group == null) continue;
                    extras += group.Candidates.Count;
                    foreach (TrackInfo candidate in group.Candidates) savings += (long)candidate.Size;
                }
                return string.Format("已选 {0} 组 · 可清理 {1} 首 · {2}",
                    selected.Count, extras, Theme.FormatBytes(savings));
            }
            long bytes = 0;
            foreach (ListRow item in selected)
            {
                TrackInfo track = item.Tag as TrackInfo;
                if (track != null) bytes += (long)track.Size;
            }
            return string.Format("已选 {0} 首 · {1}", selected.Count, Theme.FormatBytes(bytes));
        }

        private void UpdateCountLabel()
        {
            int selected = _list != null ? _list.SelectedCount : 0;
            int shown = _list != null ? _list.Items.Count : 0;
            if (_report == null)
            {
                _countLabel.Text = _busy ? "正在读取…" : "未连接设备";
                return;
            }
            string unit = _mode == ViewMode.Playlists ? "个" : _mode == ViewMode.Duplicates ? "组" : "首";
            int total = _mode == ViewMode.Tracks ? _report.TrackCount
                : _mode == ViewMode.Playlists ? _report.PlaylistCount
                : _mode == ViewMode.Duplicates ? _report.Duplicates.Count
                : _report.OrphanTrackCount;
            string prefix = _search.Length > 0
                ? string.Format("匹配 {0:N0} {1}", shown, unit)
                : string.Format("共 {0:N0} {1}", total, unit);
            _countLabel.Text = string.Format("{0}，已选 {1:N0} {2}", prefix, selected, unit);
            _selectAll.Enabled = shown > 0;
            _clearAll.Enabled = selected > 0;
        }

        private void SetStatus(string text, Color dotColor)
        {
            _status.Text = text;
            _statusDot.ForeColor = dotColor;
        }

        private string TitleFor(ViewMode mode)
        {
            if (mode == ViewMode.Tracks) return "全部曲目";
            if (mode == ViewMode.Playlists) return "歌单";
            if (mode == ViewMode.Duplicates) return "重复曲目";
            return "孤儿曲目";
        }

        private string SubtitleFor(ViewMode mode)
        {
            if (mode == ViewMode.Tracks)
                return string.Format("{0:N0} 首 · {1} · {2:N0} 个歌单",
                    _report.TrackCount, Theme.FormatBytes(_report.TotalTrackBytes), _report.PlaylistCount);
            if (mode == ViewMode.Playlists)
                return string.Format("{0:N0} 个歌单 · {1:N0} 条引用 · 点击行查看曲目",
                    _report.PlaylistCount, _report.PlaylistEntryCount);
            if (mode == ViewMode.Duplicates)
                return string.Format("{0:N0} 组疑似重复 · {1:N0} 首多余 · 点击行查看组内曲目",
                    _report.Duplicates.Count, _report.DuplicateExtraCount);
            long bytes = 0;
            foreach (TrackInfo track in _report.Orphans) bytes += (long)track.Size;
            return string.Format("{0:N0} 首未加入歌单 · 约 {1} · 点击行查看详情",
                _report.OrphanTrackCount, Theme.FormatBytes(bytes));
        }

        private string EmptyTitleFor(ViewMode mode)
        {
            if (_search.Length > 0) return "没有匹配的项目";
            if (mode == ViewMode.Playlists) return "手表里还没有歌单";
            if (mode == ViewMode.Duplicates) return "没有发现重复曲目";
            if (mode == ViewMode.Orphans) return "每个曲目都至少加入了一个歌单";
            return "手表里还没有音乐";
        }

        private string EmptySubtitleFor(ViewMode mode)
        {
            if (mode == ViewMode.Playlists) return "在手表上创建歌单后重新扫描";
            if (mode == ViewMode.Duplicates) return "当前按文件大小与时长比对，结果会做哈希复核";
            if (mode == ViewMode.Orphans) return "所有曲目都已被歌单引用";
            return "把音乐拖到手表 Music 文件夹后重新扫描";
        }

        private bool MatchTrack(TrackInfo track)
        {
            if (_search.Length == 0) return true;
            return Contains(track.Title, _search) || Contains(track.Artist, _search)
                || Contains(track.Album, _search) || Contains(track.Path, _search);
        }

        private bool MatchPlaylist(PlaylistInfo playlist)
        {
            if (_search.Length == 0) return true;
            return Contains(playlist.Name, _search) || Contains(playlist.File.Path, _search);
        }

        private bool MatchDuplicate(DuplicateGroup group)
        {
            if (_search.Length == 0) return true;
            foreach (TrackInfo track in group.Tracks)
                if (Contains(track.Title, _search) || Contains(track.Artist, _search)
                    || Contains(track.Album, _search) || Contains(track.Path, _search)) return true;
            return false;
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F5 && !_busy)
            {
                Task ignored = ScanAsync();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (_searchBox.TextLength > 0)
                {
                    _searchBox.Clear();
                    e.Handled = true;
                }
                else if (_list.SelectedCount > 0)
                {
                    _list.ClearSelection();
                    e.Handled = true;
                }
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
            WindowState = WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            if (WindowState == FormWindowState.Normal && Width > 0 && Height > 0)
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
                Point point = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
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

        private sealed class ScanResult
        {
            public ScanReport Report;
            public ulong Capacity;
            public ulong FreeSpace;
        }

        private sealed class WheelRouter : IMessageFilter
        {
            private readonly ItemList _list;

            public WheelRouter(ItemList grid)
            {
                _list = grid;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != 0x20A) return false;
                if (_list == null || _list.IsDisposed || !_list.Visible) return false;
                Form owner = _list.FindForm();
                if (owner == null || Form.ActiveForm != owner) return false;
                if (!_list.RectangleToScreen(_list.ClientRectangle).Contains(Cursor.Position)) return false;
                int delta = (short)((long)m.WParam >> 16);
                _list.ScrollByWheel(delta);
                return true;
            }
        }

        private sealed class WatchGlyph : Control
        {
            public WatchGlyph()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Subtle;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Parent != null ? Parent.BackColor : Theme.Subtle);
                using (Pen pen = new Pen(Theme.Fg3, 1.4f))
                using (Pen screen = new Pen(Theme.Fg4, 1.2f))
                using (SolidBrush fill = new SolidBrush(Theme.Surface))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, 11, 8, 11, 3);
                    g.DrawLine(pen, 19, 8, 19, 3);
                    g.DrawLine(pen, 11, 23, 11, 28);
                    g.DrawLine(pen, 19, 23, 19, 28);
                    g.DrawLine(pen, 11, 3, 19, 3);
                    g.DrawLine(pen, 11, 28, 19, 28);
                    using (GraphicsPath body = Theme.Round(new Rectangle(7, 8, 16, 15), 4))
                    {
                        g.FillPath(fill, body);
                        g.DrawPath(pen, body);
                    }
                    using (GraphicsPath face = Theme.Round(new Rectangle(10, 11, 10, 9), 2))
                        g.DrawPath(screen, face);
                    g.DrawLine(pen, 23, 14, 25, 14);
                }
            }
        }
    }
}
