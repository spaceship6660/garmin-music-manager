using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.App
{
    public sealed class PlaylistPickerDialog : AppForm
    {
        private readonly ListBox _list;
        private readonly UiButton _ok;

        public WplPlaylist SelectedPlaylist { get; private set; }
        public bool NewPlaylistRequested { get; private set; }

        public PlaylistPickerDialog(IList<WplPlaylist> playlists, int trackCount)
        {
            Text = "添加到歌单";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 356);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;

            Label heading = new Label();
            heading.Text = "添加到歌单";
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.AutoSize = true;
            heading.BackColor = Theme.Surface;
            heading.Location = new Point(24, 18);
            Controls.Add(heading);

            Label hint = new Label();
            hint.Text = "已选 " + trackCount + " 首，选择目标歌单";
            hint.Font = Theme.Small;
            hint.ForeColor = Theme.Fg3;
            hint.AutoSize = true;
            hint.BackColor = Theme.Surface;
            hint.Location = new Point(24, 50);
            Controls.Add(hint);

            _list = new ListBox();
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.Surface;
            _list.ForeColor = Theme.Text;
            _list.Font = Theme.Body;
            _list.ItemHeight = 34;
            _list.IntegralHeight = false;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.Location = new Point(24, 78);
            _list.Size = new Size(372, 200);
            _list.DrawItem += DrawItem;
            _list.DoubleClick += delegate { Accept(); };
            foreach (WplPlaylist playlist in playlists)
                _list.Items.Add(new PlaylistItem(playlist));
            Controls.Add(_list);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Ghost = true;
            cancel.Width = 84;
            cancel.Height = 30;
            cancel.Location = new Point(24, 300);
            cancel.ForeColor = Theme.Fg2;
            cancel.HoverColor = Theme.Selection;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            UiButton create = new UiButton();
            create.Text = "新建歌单并添加…";
            create.Ghost = true;
            create.Width = 140;
            create.Height = 30;
            create.Location = new Point(116, 300);
            create.ForeColor = Theme.AccentDark;
            create.HoverColor = Theme.AccentSoft;
            create.Click += delegate
            {
                NewPlaylistRequested = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(create);

            _ok = new UiButton();
            _ok.Text = "添加";
            _ok.Primary = true;
            _ok.Width = 84;
            _ok.Height = 30;
            _ok.Location = new Point(312, 300);
            _ok.Enabled = _list.Items.Count > 0;
            _ok.Click += delegate { Accept(); };
            Controls.Add(_ok);

            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            _list.SelectedIndexChanged += delegate
            {
                _ok.Enabled = _list.SelectedIndex >= 0;
            };

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter && _list.SelectedIndex >= 0)
                {
                    e.SuppressKeyPress = true;
                    Accept();
                }
            };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                Theme.DrawDialogFrame(e.Graphics, Width, Height, 12);
            };
            Load += delegate
            {
                if (Width > 0 && Height > 0)
                {
                    using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                        Region = new Region(path);
                }
                _list.Focus();
            };
        }

        private void Accept()
        {
            PlaylistItem item = _list.SelectedItem as PlaylistItem;
            if (item == null) return;
            SelectedPlaylist = item.Playlist;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            PlaylistItem item = _list.Items[e.Index] as PlaylistItem;
            if (item == null) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush back = new SolidBrush(selected ? Theme.Selection : Theme.Surface))
                e.Graphics.FillRectangle(back, e.Bounds);
            if (selected)
            {
                using (SolidBrush accent = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top + 7, 3,
                        e.Bounds.Height - 14);
            }
            string count = item.Playlist.Entries.Count + " 首";
            Size countSize = TextRenderer.MeasureText(count, Theme.Small);
            TextRenderer.DrawText(e.Graphics, item.Playlist.Name,
                selected ? Theme.BodyBold : Theme.Body,
                new Rectangle(e.Bounds.Left + 12, e.Bounds.Top,
                    e.Bounds.Width - countSize.Width - 36, e.Bounds.Height),
                Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, count, Theme.Small,
                new Rectangle(e.Bounds.Right - countSize.Width - 12, e.Bounds.Top,
                    countSize.Width, e.Bounds.Height),
                Theme.Fg4, TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPrefix);
        }

        private sealed class PlaylistItem
        {
            public WplPlaylist Playlist { get; private set; }

            public PlaylistItem(WplPlaylist playlist)
            {
                Playlist = playlist;
            }

            public override string ToString()
            {
                return Playlist.Name;
            }
        }
    }
}