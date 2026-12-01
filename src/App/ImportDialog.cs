using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.App
{
    public sealed class ImportDialog : AppForm
    {
        private readonly IList<LocalTrack> _tracks;
        private readonly DeviceIndex _device;
        private readonly DeviceLedger _ledger;
        private readonly GarminPaths _paths;
        private readonly ListView _list;
        private readonly Label _summary;
        private readonly Label _space;
        private readonly ComboBox _conflict;
        private readonly CheckBox _suspected;
        private readonly CheckBox _createPlaylist;
        private readonly TextBox _playlistName;
        private readonly ComboBox _playlistMode;
        private readonly Label _playlistModeLabel;
        private readonly Label _playlistHint;
        private readonly IList<ImportPlaylistGroup> _groups;
        private readonly bool _multipleFolders;
        private readonly UiButton _start;
        private ImportPlan _plan;

        public ImportPlan Plan { get; private set; }

        public ImportDialog(IList<LocalTrack> tracks, DeviceIndex device, DeviceLedger ledger,
            GarminPaths paths, string suggestedPlaylist, bool createPlaylist,
            IList<ImportPlaylistGroup> groups)
        {
            _tracks = tracks;
            _device = device;
            _ledger = ledger;
            _paths = paths;
            _groups = groups;
            _multipleFolders = groups != null && groups.Count > 1;
            Text = "导入到手表";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 660);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            Label title = new Label();
            title.Text = "导入到手表";
            title.Font = Theme.Heading;
            title.ForeColor = Theme.Text;
            title.AutoSize = true;
            title.Location = new Point(22, 16);
            Controls.Add(title);

            Label note = new Label();
            note.Text = "已在表、跳过的同名/疑似曲目不会传输；歌单仍会引用手表上已有的文件。";
            note.Font = Theme.Small;
            note.ForeColor = Theme.Fg3;
            note.AutoSize = true;
            note.Location = new Point(24, 48);
            Controls.Add(note);

            _summary = new Label();
            _summary.Font = Theme.SmallBold;
            _summary.ForeColor = Theme.Fg2;
            _summary.AutoSize = false;
            _summary.Location = new Point(24, 76);
            _summary.Size = new Size(810, 20);
            Controls.Add(_summary);

            _space = new Label();
            _space.Font = Theme.Small;
            _space.ForeColor = Theme.Fg3;
            _space.AutoSize = false;
            _space.Location = new Point(24, 98);
            _space.Size = new Size(810, 18);
            Controls.Add(_space);

            _list = new ListView();
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = false;
            _list.HideSelection = false;
            _list.MultiSelect = false;
            _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _list.Location = new Point(24, 122);
            _list.Size = new Size(810, 330);
            _list.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                | AnchorStyles.Bottom;
            _list.Columns.Add("状态", 80);
            _list.Columns.Add("标题", 180);
            _list.Columns.Add("歌手", 100);
            _list.Columns.Add("专辑", 120);
            _list.Columns.Add("大小", 60);
            _list.Columns.Add("目标 / 原因", 250);
            Controls.Add(_list);

            Panel options = new Panel();
            options.Location = new Point(24, 462);
            options.Size = new Size(810, 128);
            options.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            options.BackColor = Theme.Subtle;
            Controls.Add(options);

            Label conflictLabel = new Label();
            conflictLabel.Text = "同名冲突";
            conflictLabel.Font = Theme.Small;
            conflictLabel.ForeColor = Theme.Fg3;
            conflictLabel.AutoSize = true;
            conflictLabel.Location = new Point(14, 14);
            options.Controls.Add(conflictLabel);

            _conflict = new ComboBox();
            _conflict.DropDownStyle = ComboBoxStyle.DropDownList;
            _conflict.Font = Theme.Small;
            _conflict.Width = 140;
            _conflict.Location = new Point(78, 10);
            _conflict.Items.Add("跳过同名");
            _conflict.Items.Add("覆盖同名");
            _conflict.Items.Add("保留两份");
            _conflict.SelectedIndex = 0;
            _conflict.SelectedIndexChanged += delegate { RebuildPlan(); };
            options.Controls.Add(_conflict);

            _suspected = new CheckBox();
            _suspected.Text = "导入疑似已在表的曲目";
            _suspected.Font = Theme.Small;
            _suspected.ForeColor = Theme.Fg2;
            _suspected.AutoSize = true;
            _suspected.Location = new Point(240, 12);
            _suspected.CheckedChanged += delegate { RebuildPlan(); };
            options.Controls.Add(_suspected);

            _createPlaylist = new CheckBox();
            _createPlaylist.Text = "同时创建手表歌单";
            _createPlaylist.Font = Theme.Small;
            _createPlaylist.ForeColor = Theme.Fg2;
            _createPlaylist.AutoSize = true;
            _createPlaylist.Location = new Point(14, 50);
            _createPlaylist.CheckedChanged += delegate
            {
                ApplyPlaylistMode();
                RebuildPlan();
            };
            options.Controls.Add(_createPlaylist);

            _playlistName = new TextBox();
            _playlistName.Font = Theme.Small;
            _playlistName.Width = _multipleFolders ? 200 : 300;
            _playlistName.Location = new Point(170, 48);
            _playlistName.Enabled = false;
            _playlistName.Text = suggestedPlaylist ?? "";
            _playlistName.TextChanged += delegate { RebuildPlan(); };
            options.Controls.Add(_playlistName);

            _playlistModeLabel = new Label();
            _playlistModeLabel.Text = "歌单方式";
            _playlistModeLabel.Font = Theme.Small;
            _playlistModeLabel.ForeColor = Theme.Fg3;
            _playlistModeLabel.AutoSize = true;
            _playlistModeLabel.Location = new Point(380, 52);
            _playlistModeLabel.Visible = _multipleFolders;
            options.Controls.Add(_playlistModeLabel);

            _playlistMode = new ComboBox();
            _playlistMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _playlistMode.Font = Theme.Small;
            _playlistMode.Width = 180;
            _playlistMode.Location = new Point(440, 48);
            _playlistMode.Items.Add("合并为一个歌单");
            _playlistMode.Items.Add("每个文件夹一个歌单");
            _playlistMode.SelectedIndex = _multipleFolders ? 1 : 0;
            _playlistMode.Visible = _multipleFolders;
            _playlistMode.SelectedIndexChanged += delegate
            {
                ApplyPlaylistMode();
                RebuildPlan();
            };
            options.Controls.Add(_playlistMode);

            _playlistHint = new Label();
            _playlistHint.Text = "目标目录：Music\\专辑艺人\\专辑\\原文件名";
            _playlistHint.Font = Theme.Micro;
            _playlistHint.ForeColor = Theme.Fg4;
            _playlistHint.AutoSize = false;
            _playlistHint.AutoEllipsis = true;
            _playlistHint.Location = new Point(14, 86);
            _playlistHint.Size = new Size(780, 18);
            options.Controls.Add(_playlistHint);

            _start = new UiButton();
            _start.Text = "开始导入";
            _start.Primary = true;
            _start.Width = 108;
            _start.Height = 32;
            _start.Location = new Point(616, 612);
            _start.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _start.Click += delegate
            {
                if (_plan == null) return;
                if (_plan.Importable.Count == 0
                    && (!_plan.Options.CreatePlaylist || _plan.PlaylistEligibleCount == 0))
                    return;
                Plan = _plan;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_start);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Ghost = true;
            cancel.Width = 80;
            cancel.Height = 32;
            cancel.Location = new Point(734, 612);
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancel);

            if (!string.IsNullOrEmpty(suggestedPlaylist))
                _playlistName.Text = suggestedPlaylist;
            _createPlaylist.Checked = createPlaylist;
            ApplyPlaylistMode();
            RebuildPlan();
        }

        private void RebuildPlan()
        {
            ImportOptions options = new ImportOptions();
            options.ConflictPolicy = _conflict.SelectedIndex == 1 ? "overwrite"
                : _conflict.SelectedIndex == 2 ? "keepboth" : "skip";
            options.IncludeSuspected = _suspected.Checked;
            options.CreatePlaylist = _createPlaylist.Checked;
            options.PlaylistName = _playlistName.Text.Trim();
            _plan = ImportPlanner.Build(_tracks, _device, _ledger, _paths, options);
            _plan.Playlists = BuildPlaylists(options);

            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (ImportItem item in _plan.Items)
            {
                string status = StatusText(item.Status);
                string detail = item.Status == ImportItemStatus.New
                    ? item.TargetPath : (string.IsNullOrEmpty(item.Reason)
                        ? item.ExistingPath : item.Reason);
                ListViewItem row = new ListViewItem(status);
                row.SubItems.Add(item.Local.DisplayTitle());
                row.SubItems.Add(item.Local.DisplayArtist());
                row.SubItems.Add(item.Local.DisplayAlbum());
                row.SubItems.Add(Theme.FormatBytes(item.Size));
                row.SubItems.Add(detail ?? "");
                row.ForeColor = StatusColor(item.Status);
                _list.Items.Add(row);
            }
            _list.EndUpdate();

            int newCount = _plan.Count(ImportItemStatus.New);
            _summary.Text = "新增 " + newCount
                + " · 已在表 " + _plan.Count(ImportItemStatus.AlreadyOnDevice)
                + " · 疑似 " + _plan.Count(ImportItemStatus.SuspectedAlready)
                + " · 冲突 " + _plan.Count(ImportItemStatus.Conflict)
                + " · 不支持 " + _plan.Count(ImportItemStatus.Unsupported)
                + " · 不可用 " + _plan.Count(ImportItemStatus.Unavailable)
                + " · 重复 " + _plan.Count(ImportItemStatus.Duplicate)
                + " · 空间不足 " + _plan.Count(ImportItemStatus.NoSpace);
            _space.Text = "新增 " + Theme.FormatBytes(_plan.NewBytes)
                + " / 手表可用 " + Theme.FormatBytes((long)_plan.FreeSpace)
                + (_plan.HasSpace ? "" : " · 空间不足");
            _space.ForeColor = _plan.HasSpace ? Theme.Fg3 : Theme.Danger;
            ApplyPlaylistMode();
            UpdatePlaylistHint();
            bool playlistOk = !_createPlaylist.Checked
                || (IsSeparateMode()
                    ? HasPlaylistEntries()
                    : _playlistName.Text.Trim().Length > 0);
            bool hasWork = _plan.Importable.Count > 0
                || (_createPlaylist.Checked && _plan.PlaylistEligibleCount > 0);
            _start.Enabled = hasWork && _plan.HasSpace && playlistOk;
            _start.Text = _plan.Importable.Count > 0 ? "开始导入" : "创建歌单";
        }

        private void ApplyPlaylistMode()
        {
            bool enabled = _createPlaylist.Checked;
            bool separate = _multipleFolders && enabled && _playlistMode.SelectedIndex == 1;
            _playlistName.Enabled = enabled && !separate;
            if (_playlistMode.Visible) _playlistMode.Enabled = enabled;
        }

        private bool IsSeparateMode()
        {
            return _multipleFolders && _createPlaylist.Checked
                && _playlistMode.SelectedIndex == 1;
        }

        private bool HasPlaylistEntries()
        {
            foreach (ImportPlaylistPlan playlist in BuildPlaylists(_plan.Options))
                foreach (ImportItem item in playlist.Items)
                    if (item.Status == ImportItemStatus.New
                        || item.Status == ImportItemStatus.AlreadyOnDevice
                        || item.Status == ImportItemStatus.Conflict
                        || item.Status == ImportItemStatus.SuspectedAlready
                        || item.Status == ImportItemStatus.Duplicate)
                        return true;
            return false;
        }

        private void UpdatePlaylistHint()
        {
            if (_playlistHint == null) return;
            if (!_createPlaylist.Checked)
            {
                _playlistHint.Text = "目标目录：Music\\专辑艺人\\专辑\\原文件名";
                _playlistHint.ForeColor = Theme.Fg4;
                return;
            }
            int newCount = _plan.Count(ImportItemStatus.New);
            int existing = _plan.Count(ImportItemStatus.AlreadyOnDevice)
                + _plan.Count(ImportItemStatus.Conflict)
                + _plan.Count(ImportItemStatus.SuspectedAlready);
            if (IsSeparateMode())
            {
                int count = 0;
                bool split = false;
                foreach (ImportPlaylistPlan playlist in BuildPlaylists(_plan.Options))
                {
                    count += playlist.Items.Count;
                    if (playlist.Items.Count > ImportService.MaxPlaylistEntriesPerFile) split = true;
                }
                _playlistHint.Text = "将按文件夹创建歌单：" + FolderNames(4)
                    + "，共 " + count + " 首"
                    + (split ? "；单个文件夹超过 " + ImportService.MaxPlaylistEntriesPerFile + " 首时会拆成多个歌单" : "");
                _playlistHint.ForeColor = Theme.Fg3;
                return;
            }
            string name = _playlistName.Text.Trim();
            if (name.Length == 0)
            {
                _playlistHint.Text = "输入歌单名后可开始；歌单会引用手表上已有的同名/疑似文件";
                _playlistHint.ForeColor = Theme.Amber;
            }
            else
            {
                int eligible = _plan.PlaylistEligibleCount;
                _playlistHint.Text = "歌单《" + name + "》将包含 "
                    + eligible + " 首：新增 " + newCount
                    + " · 已在表/跳过 " + existing
                    + (eligible > ImportService.MaxPlaylistEntriesPerFile
                        ? "；超过 " + ImportService.MaxPlaylistEntriesPerFile + " 首，会拆成 "
                            + ((eligible + ImportService.MaxPlaylistEntriesPerFile - 1)
                                / ImportService.MaxPlaylistEntriesPerFile) + " 个歌单"
                        : "");
                _playlistHint.ForeColor = Theme.Fg3;
            }
        }

        private string FolderNames(int max)
        {
            StringBuilder text = new StringBuilder();
            int shown = 0;
            foreach (ImportPlaylistGroup group in _groups)
            {
                if (shown >= max)
                {
                    text.Append(" 等 " + _groups.Count + " 个文件夹");
                    break;
                }
                if (shown > 0) text.Append("、");
                text.Append(string.IsNullOrEmpty(group.Name) ? "未命名文件夹" : group.Name);
                shown++;
            }
            return text.ToString();
        }

        private List<ImportPlaylistPlan> BuildPlaylists(ImportOptions options)
        {
            List<ImportPlaylistPlan> result = new List<ImportPlaylistPlan>();
            if (_plan == null || !_createPlaylist.Checked) return result;
            if (IsSeparateMode())
            {
                foreach (ImportPlaylistGroup group in _groups)
                {
                    ImportPlaylistPlan playlist = new ImportPlaylistPlan();
                    playlist.Name = group.Name;
                    HashSet<string> ids = new HashSet<string>(
                        StringComparer.OrdinalIgnoreCase);
                    foreach (LocalTrack track in group.Tracks)
                    {
                        ImportItem item = FindPlanItem(track);
                        if (item == null) continue;
                        string key = string.IsNullOrEmpty(track.TrackId)
                            ? track.Path : track.TrackId;
                        if (ids.Add(key)) playlist.Items.Add(item);
                    }
                    if (playlist.Items.Count > 0) result.Add(playlist);
                }
            }
            else
            {
                ImportPlaylistPlan playlist = new ImportPlaylistPlan();
                playlist.Name = options.PlaylistName;
                playlist.Items.AddRange(_plan.Items);
                result.Add(playlist);
            }
            return result;
        }

        private ImportItem FindPlanItem(LocalTrack track)
        {
            if (_plan == null) return null;
            foreach (ImportItem item in _plan.Items)
                if (ReferenceEquals(item.Local, track)) return item;
            return null;
        }

        private static string StatusText(ImportItemStatus status)
        {
            switch (status)
            {
                case ImportItemStatus.New: return "新增";
                case ImportItemStatus.AlreadyOnDevice: return "已在表";
                case ImportItemStatus.SuspectedAlready: return "疑似已在表";
                case ImportItemStatus.Conflict: return "冲突";
                case ImportItemStatus.Unsupported: return "不支持";
                case ImportItemStatus.Unavailable: return "不可用";
                case ImportItemStatus.Suspicious: return "疑似损坏";
                case ImportItemStatus.Duplicate: return "重复";
                case ImportItemStatus.NoSpace: return "空间不足";
                default: return status.ToString();
            }
        }

        private static Color StatusColor(ImportItemStatus status)
        {
            if (status == ImportItemStatus.New) return Theme.Text;
            if (status == ImportItemStatus.AlreadyOnDevice) return Theme.Green;
            if (status == ImportItemStatus.SuspectedAlready) return Theme.Amber;
            if (status == ImportItemStatus.Conflict || status == ImportItemStatus.NoSpace
                || status == ImportItemStatus.Suspicious) return Theme.Danger;
            return Theme.Fg3;
        }
    }
}
