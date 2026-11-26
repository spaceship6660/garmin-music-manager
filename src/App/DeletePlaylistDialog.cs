using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.App
{
    public sealed class DeletePlaylistDialog : Form
    {
        private DeleteMode _selectedMode = DeleteMode.PlaylistOnly;
        private readonly ModeOption _optionPlaylist;
        private readonly ModeOption _optionExclusive;
        private readonly ModeOption _optionAll;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public DeleteMode SelectedMode { get { return _selectedMode; } }

        public DeletePlaylistDialog(string playlistName, string playlistPath,
            int entryCount, int exclusiveCount, int allCount, int sharedCount, int rewriteCount,
            bool exclusiveAvailable, bool allAvailable, string cascadeBlockedReason)
        {
            Text = "删除歌单";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(640, 540);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Surface;
            top.MouseDown += DragWindow;
            Controls.Add(top);

            Label kind = new Label();
            kind.Text = "删除歌单";
            kind.Font = Theme.SmallBold;
            kind.ForeColor = Theme.Fg4;
            kind.AutoSize = true;
            kind.BackColor = Theme.Surface;
            kind.Location = new Point(24, 18);
            kind.MouseDown += DragWindow;
            top.Controls.Add(kind);

            UiButton close = new UiButton();
            close.Text = "×";
            close.Width = 36;
            close.Height = 30;
            close.Ghost = true;
            close.ForeColor = Theme.Fg3;
            close.HoverColor = Theme.AccentSoft;
            close.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Location = new Point(top.Width - 48, 11);
            close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            top.Resize += delegate { close.Location = new Point(top.Width - 48, 11); };
            top.Controls.Add(close);

            Panel topLine = new Panel();
            topLine.Dock = DockStyle.Bottom;
            topLine.Height = 1;
            topLine.BackColor = Theme.Border;
            top.Controls.Add(topLine);

            Label name = new Label();
            name.Text = playlistName;
            name.Font = Theme.Title;
            name.ForeColor = Theme.Text;
            name.AutoSize = false;
            name.AutoEllipsis = true;
            name.BackColor = Theme.Surface;
            name.Location = new Point(24, 70);
            name.Size = new Size(592, 28);
            Controls.Add(name);

            Label path = new Label();
            path.Text = playlistPath + " · " + entryCount + " 条引用";
            path.Font = Theme.Small;
            path.ForeColor = Theme.Fg3;
            path.AutoSize = false;
            path.AutoEllipsis = true;
            path.BackColor = Theme.Surface;
            path.Location = new Point(24, 102);
            path.Size = new Size(592, 20);
            Controls.Add(path);

            CardPanel warning = new CardPanel();
            warning.CardColor = Theme.AccentSoft;
            warning.Radius = 8;
            warning.Location = new Point(24, 136);
            warning.Size = new Size(592, 56);
            Controls.Add(warning);

            Label warningText = new Label();
            warningText.Text = "备份只包含歌单文件；被删除的音频无法恢复。\r\n删除前会重新扫描，歌单或引用关系变化时会中止。";
            warningText.Font = Theme.Small;
            warningText.ForeColor = Theme.Fg2;
            warningText.AutoSize = false;
            warningText.BackColor = Theme.AccentSoft;
            warningText.Location = new Point(14, 9);
            warningText.Size = new Size(564, 38);
            warning.Controls.Add(warningText);

            _optionPlaylist = new ModeOption();
            _optionPlaylist.Mode = DeleteMode.PlaylistOnly;
            _optionPlaylist.Title = "只删除歌单";
            _optionPlaylist.Description = "保留全部曲目，只删除 .m3u8 文件。";
            _optionPlaylist.Location = new Point(24, 208);
            _optionPlaylist.Size = new Size(592, 82);
            _optionPlaylist.Selected = true;
            _optionPlaylist.Click += delegate { SelectMode(DeleteMode.PlaylistOnly); };
            Controls.Add(_optionPlaylist);

            _optionExclusive = new ModeOption();
            _optionExclusive.Mode = DeleteMode.ExclusiveTracks;
            _optionExclusive.Title = "删除歌单和独占曲目";
            _optionExclusive.Description = exclusiveAvailable
                ? "同时删除仅被此歌单引用的 " + exclusiveCount + " 首曲目。"
                : "引用解析不完整，此模式暂不可用。";
            _optionExclusive.Location = new Point(24, 300);
            _optionExclusive.Size = new Size(592, 82);
            _optionExclusive.Enabled = exclusiveAvailable;
            _optionExclusive.Click += delegate { SelectMode(DeleteMode.ExclusiveTracks); };
            Controls.Add(_optionExclusive);

            _optionAll = new ModeOption();
            _optionAll.Mode = DeleteMode.AllTracks;
            _optionAll.Title = "删除歌单和全部曲目";
            _optionAll.Description = allAvailable
                ? "同时删除 " + allCount + " 首；其中 " + sharedCount + " 首被其他歌单共享，会从 "
                    + rewriteCount + " 个歌单移除。"
                : (string.IsNullOrEmpty(cascadeBlockedReason)
                    ? "引用解析不完整，此模式暂不可用。" : cascadeBlockedReason);
            _optionAll.Location = new Point(24, 392);
            _optionAll.Size = new Size(592, 82);
            _optionAll.Enabled = allAvailable;
            _optionAll.Click += delegate { SelectMode(DeleteMode.AllTracks); };
            Controls.Add(_optionAll);

            Label note = new Label();
            note.Text = "继续后将重新扫描并生成备份，再按所选范围删除。";
            note.Font = Theme.Micro;
            note.ForeColor = Theme.Fg4;
            note.AutoSize = false;
            note.BackColor = Theme.Surface;
            note.Location = new Point(24, 500);
            note.Size = new Size(360, 18);
            Controls.Add(note);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Width = 88;
            cancel.Height = 32;
            cancel.Ghost = true;
            cancel.ForeColor = Theme.Fg2;
            cancel.HoverColor = Theme.Selection;
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.Location = new Point(ClientSize.Width - 216, ClientSize.Height - 48);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            UiButton proceed = new UiButton();
            proceed.Text = "继续…";
            proceed.Primary = true;
            proceed.Width = 96;
            proceed.Height = 32;
            proceed.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            proceed.Location = new Point(ClientSize.Width - 120, ClientSize.Height - 48);
            proceed.Click += delegate
            {
                if (!_optionPlaylist.Enabled && !_optionExclusive.Enabled && !_optionAll.Enabled)
                    return;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(proceed);

            Load += delegate
            {
                UpdateRegion();
                Focus();
            };
            Resize += delegate { UpdateRegion(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
        }

        private void SelectMode(DeleteMode mode)
        {
            _selectedMode = mode;
            _optionPlaylist.Selected = mode == DeleteMode.PlaylistOnly;
            _optionExclusive.Selected = mode == DeleteMode.ExclusiveTracks;
            _optionAll.Selected = mode == DeleteMode.AllTracks;
        }

        private void UpdateRegion()
        {
            if (Width > 0 && Height > 0)
            {
                using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                    Region = new Region(path);
            }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private sealed class ModeOption : Control
        {
            private bool _selected;
            private bool _hover;

            public DeleteMode Mode { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }

            public bool Selected
            {
                get { return _selected; }
                set { _selected = value; Invalidate(); }
            }

            public ModeOption()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                    | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Title = "";
                Description = "";
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                _hover = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                _hover = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnEnabledChanged(EventArgs e)
            {
                Cursor = Enabled ? Cursors.Hand : Cursors.Default;
                Invalidate();
                base.OnEnabledChanged(e);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Parent != null) e.Graphics.Clear(Parent.BackColor);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                Color fill = !Enabled ? Theme.Subtle : Selected ? Theme.AccentSoft : _hover ? Theme.Hover : Theme.Surface;
                Color border = !Enabled ? Theme.BorderSoft : Selected ? Theme.Accent : _hover ? Theme.BorderStrong : Theme.Border;
                Theme.FillRound(g, rect, 8, fill);
                Theme.DrawRound(g, rect, 8, border, Selected ? 1.5f : 1f);

                Rectangle radio = new Rectangle(18, Height / 2 - 9, 18, 18);
                if (Selected)
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Accent))
                        g.FillEllipse(brush, radio);
                    using (SolidBrush dot = new SolidBrush(Color.White))
                        g.FillEllipse(dot, radio.Left + 6, radio.Top + 6, 6, 6);
                }
                else
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Surface))
                        g.FillEllipse(brush, radio);
                    using (Pen pen = new Pen(Enabled ? Theme.BorderStrong : Theme.BorderSoft, 1.2f))
                        g.DrawEllipse(pen, radio);
                }

                Color titleColor = Enabled ? Theme.Text : Theme.Fg4;
                Color descColor = Enabled ? Theme.Fg3 : Theme.Fg4;
                TextRenderer.DrawText(g, Title, Theme.BodyBold,
                    new Rectangle(48, 12, Width - 62, 22), titleColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, Description, Theme.Small,
                    new Rectangle(48, 36, Width - 62, 36), descColor,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
