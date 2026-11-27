using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.App
{
    public sealed class ImportDialog : Form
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
        private readonly UiButton _start;
        private ImportPlan _plan;

        public ImportPlan Plan { get; private set; }

        public ImportDialog(IList<LocalTrack> tracks, DeviceIndex device, DeviceLedger ledger,
            GarminPaths paths, string suggestedPlaylist, bool createPlaylist)
        {
            _tracks = tracks;
            _device = device;
            _ledger = ledger;
            _paths = paths;
            Text = "导入到手表";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 640);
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
            note.Text = "已在表/重复/不支持的曲目不会传输；歌单只包含确认在表的曲目。";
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
            options.Size = new Size(810, 108);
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
                _playlistName.Enabled = _createPlaylist.Checked;
                RebuildPlan();
            };
            options.Controls.Add(_createPlaylist);

            _playlistName = new TextBox();
            _playlistName.Font = Theme.Small;
            _playlistName.Width = 240;
            _playlistName.Location = new Point(180, 48);
            _playlistName.Enabled = false;
            _playlistName.Text = suggestedPlaylist ?? "";
            _playlistName.TextChanged += delegate { RebuildPlan(); };
            options.Controls.Add(_playlistName);

            Label formula = new Label();
            formula.Text = "目标目录：Music\\专辑艺人\\专辑\\原文件名";
            formula.Font = Theme.Micro;
            formula.ForeColor = Theme.Fg4;
            formula.AutoSize = true;
            formula.Location = new Point(14, 82);
            options.Controls.Add(formula);

            _start = new UiButton();
            _start.Text = "开始导入";
            _start.Primary = true;
            _start.Width = 108;
            _start.Height = 32;
            _start.Location = new Point(616, 592);
            _start.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _start.Click += delegate
            {
                if (_plan == null || _plan.Importable.Count == 0) return;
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
            cancel.Location = new Point(734, 592);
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
            _playlistName.Enabled = createPlaylist;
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
            bool playlistOk = !_createPlaylist.Checked || _playlistName.Text.Trim().Length > 0;
            _start.Enabled = _plan.Importable.Count > 0 && _plan.HasSpace && playlistOk;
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
