using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.App
{
    public sealed class DeleteLocalDialog : AppForm
    {
        private readonly LocalDeletePlan _plan;
        private readonly RadioButton _recycle;
        private readonly RadioButton _permanent;
        private readonly CheckBox _confirm;
        private readonly UiButton _delete;
        private readonly Label _modeNote;

        public bool Permanent { get { return _permanent.Checked; } }

        public DeleteLocalDialog(LocalDeletePlan plan)
        {
            _plan = plan;
            Text = "删除本地文件";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 600);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            Label title = new Label();
            title.Text = "删除本地文件";
            title.Font = Theme.Heading;
            title.ForeColor = Theme.Text;
            title.AutoSize = true;
            title.Location = new Point(22, 16);
            Controls.Add(title);

            Label summary = new Label();
            summary.Text = SummaryText();
            summary.Font = Theme.SmallBold;
            summary.ForeColor = Theme.Fg2;
            summary.AutoSize = false;
            summary.Location = new Point(24, 50);
            summary.Size = new Size(772, 20);
            Controls.Add(summary);

            CardPanel warning = new CardPanel();
            warning.CardColor = Theme.AccentSoft;
            warning.Radius = 8;
            warning.Location = new Point(24, 78);
            warning.Size = new Size(772, 86);
            Controls.Add(warning);

            Label warningText = new Label();
            warningText.Text = WarningText();
            warningText.Font = Theme.Small;
            warningText.ForeColor = Theme.Fg2;
            warningText.AutoSize = false;
            warningText.BackColor = Theme.AccentSoft;
            warningText.Location = new Point(14, 8);
            warningText.Size = new Size(744, 70);
            warning.Controls.Add(warningText);

            ListView list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = false;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Location = new Point(24, 176);
            list.Size = new Size(772, 274);
            list.Columns.Add("类型", 76);
            list.Columns.Add("路径", 500);
            list.Columns.Add("曲目", 60);
            list.Columns.Add("大小", 90);
            AddRows(list);
            Controls.Add(list);

            Panel options = new Panel();
            options.BackColor = Theme.Subtle;
            options.Location = new Point(24, 460);
            options.Size = new Size(772, 84);
            Controls.Add(options);

            _recycle = new RadioButton();
            _recycle.Text = "移到回收站（可恢复）";
            _recycle.Font = Theme.Small;
            _recycle.ForeColor = Theme.Fg2;
            _recycle.AutoSize = true;
            _recycle.Location = new Point(14, 10);
            _recycle.Checked = _plan.CanRecycle && _plan.HasDiskTargets;
            _recycle.Enabled = _plan.CanRecycle && _plan.HasDiskTargets;
            _recycle.CheckedChanged += delegate { UpdateOptions(); };
            options.Controls.Add(_recycle);

            _permanent = new RadioButton();
            _permanent.Text = "永久删除（无法恢复）";
            _permanent.Font = Theme.Small;
            _permanent.ForeColor = Theme.Danger;
            _permanent.AutoSize = true;
            _permanent.Location = new Point(230, 10);
            _permanent.Checked = _plan.HasDiskTargets && !_plan.CanRecycle;
            _permanent.Enabled = _plan.HasDiskTargets;
            _permanent.CheckedChanged += delegate { UpdateOptions(); };
            options.Controls.Add(_permanent);

            _confirm = new CheckBox();
            _confirm.Text = "我确认永久删除，文件无法恢复";
            _confirm.Font = Theme.Small;
            _confirm.ForeColor = Theme.Danger;
            _confirm.AutoSize = true;
            _confirm.Location = new Point(14, 42);
            _confirm.CheckedChanged += delegate { UpdateOptions(); };
            options.Controls.Add(_confirm);

            _modeNote = new Label();
            _modeNote.Text = !_plan.HasDiskTargets
                ? "没有可删除的磁盘文件，只移出本地库记录。"
                : _plan.CanRecycle
                    ? "回收站中的文件可由系统恢复，但本地库记录不会自动回来。"
                    : "当前路径没有可靠回收站，只能永久删除。";
            _modeNote.Font = Theme.Micro;
            _modeNote.ForeColor = _plan.CanRecycle ? Theme.Fg4 : Theme.Danger;
            _modeNote.AutoSize = false;
            _modeNote.Location = new Point(14, 64);
            _modeNote.Size = new Size(744, 16);
            options.Controls.Add(_modeNote);

            _delete = new UiButton();
            _delete.Text = "删除";
            _delete.Primary = true;
            _delete.Width = 96;
            _delete.Height = 32;
            _delete.Location = new Point(600, 556);
            _delete.Click += delegate
            {
                if (_permanent.Checked && !_confirm.Checked) return;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_delete);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Ghost = true;
            cancel.Width = 80;
            cancel.Height = 32;
            cancel.Location = new Point(704, 556);
            cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancel);

            UpdateOptions();
        }

        private string SummaryText()
        {
            string text = "本地记录 " + _plan.TrackCount + " 首"
                + " · 文件 " + _plan.Files.Count
                + " · 文件夹 " + _plan.Folders.Count
                + " · 约 " + Theme.FormatBytes(_plan.Bytes);
            if (_plan.Missing > 0)
                text += " · 其中 " + _plan.Missing + " 首已不存在（只移出记录）";
            return text;
        }

        private string WarningText()
        {
            string text = "只删除电脑上的文件；手表上的曲目和歌单不会删除。\r\n";
            if (!_plan.HasDiskTargets)
            {
                text += "没有可删除的磁盘文件，只移出本地库记录。\r\n";
            }
            else if (_plan.HasFolderTargets)
            {
                text += "文件夹会连同封面、歌词等所有内容一起删除。\r\n";
                if (_plan.WatchedRoots.Count > 0)
                    text += "监视文件夹记录会一并移出本地库。\r\n";
            }
            else
            {
                text += "只删除音频文件，封面、歌词和空文件夹会保留。\r\n";
            }
            text += "删除成功后，本地库记录会被移除。";
            return text;
        }

        private void AddRows(ListView list)
        {
            List<LocalDeleteTarget> targets = new List<LocalDeleteTarget>(_plan.Targets);
            targets.Sort(delegate(LocalDeleteTarget a, LocalDeleteTarget b)
            {
                int kind = b.Kind.CompareTo(a.Kind);
                if (kind != 0) return kind;
                return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
            });
            foreach (LocalDeleteTarget target in targets)
            {
                string kind = target.Kind == LocalDeleteTargetKind.WatchedRoot
                    ? "监视根" : target.Kind == LocalDeleteTargetKind.Folder ? "文件夹" : "文件";
                ListViewItem row = new ListViewItem(kind);
                row.SubItems.Add(target.Path);
                row.SubItems.Add(target.TrackCount + " 首");
                row.SubItems.Add(target.Bytes > 0 ? Theme.FormatBytes(target.Bytes) : "—");
                if (!target.Exists)
                {
                    row.ForeColor = Theme.Fg4;
                    row.SubItems[0].Text = kind + "（已不存在）";
                }
                list.Items.Add(row);
            }
        }

        private void UpdateOptions()
        {
            if (!_plan.HasDiskTargets)
            {
                _confirm.Visible = false;
                _confirm.Checked = false;
                _delete.Enabled = true;
                _modeNote.Text = "没有可删除的磁盘文件，只移出本地库记录。";
                _modeNote.ForeColor = Theme.Fg4;
                return;
            }
            bool permanent = _permanent.Checked;
            _confirm.Visible = permanent;
            _confirm.Enabled = permanent;
            if (!permanent) _confirm.Checked = false;
            _delete.Enabled = !permanent || _confirm.Checked;
            _modeNote.Text = permanent
                ? "永久删除不可恢复，请确认已选中正确的内容。"
                : "回收站中的文件可由系统恢复，但本地库记录不会自动回来。";
            _modeNote.ForeColor = permanent ? Theme.Danger : Theme.Fg4;
        }
    }
}