using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class DetailDialog : AppForm
    {
        private UiButton _deleteButton;
        private UiButton _selectAllButton;
        private Label _note;
        private InfoList _list;
        private bool _trackSelection;

        public bool DeleteRequested { get; private set; }
        public IList<object> SelectedTags { get; private set; }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public DetailDialog(string kind, string title, string subtitle, string meta, string path,
            string coverLabel, string sectionTitle, IList<InfoRow> rows)
        {
            Text = kind;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(780, 620);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            Padding = new Padding(2);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Surface;
            top.MouseDown += DragWindow;
            top.Resize += delegate { Theme.ClipRoundTop(top, 10); };
            Controls.Add(top);

            Label kindLabel = new Label();
            kindLabel.Text = kind;
            kindLabel.Font = Theme.SmallBold;
            kindLabel.ForeColor = Theme.Fg4;
            kindLabel.AutoSize = true;
            kindLabel.BackColor = Theme.Surface;
            kindLabel.Location = new Point(24, 18);
            kindLabel.MouseDown += DragWindow;
            top.Controls.Add(kindLabel);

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
            close.Click += delegate { Close(); };
            top.Resize += delegate { close.Location = new Point(top.Width - 48, 11); };
            top.Controls.Add(close);

            Panel topLine = new Panel();
            topLine.Dock = DockStyle.Bottom;
            topLine.Height = 1;
            topLine.BackColor = Theme.Border;
            top.Controls.Add(topLine);

            CoverView coverView = new CoverView();
            coverView.CoverLabel = coverLabel;
            coverView.Location = new Point(24, 76);
            coverView.Size = new Size(180, 180);
            Controls.Add(coverView);

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = Theme.Title;
            titleLabel.ForeColor = Theme.Text;
            titleLabel.AutoSize = false;
            titleLabel.AutoEllipsis = true;
            titleLabel.BackColor = Theme.Surface;
            titleLabel.Location = new Point(232, 78);
            titleLabel.Size = new Size(524, 28);
            Controls.Add(titleLabel);

            Label subtitleLabel = new Label();
            subtitleLabel.Text = subtitle;
            subtitleLabel.Font = Theme.Small;
            subtitleLabel.ForeColor = Theme.Fg3;
            subtitleLabel.AutoSize = false;
            subtitleLabel.AutoEllipsis = true;
            subtitleLabel.BackColor = Theme.Surface;
            subtitleLabel.Location = new Point(232, 110);
            subtitleLabel.Size = new Size(524, 20);
            Controls.Add(subtitleLabel);

            Label metaLabel = new Label();
            metaLabel.Text = meta;
            metaLabel.Font = Theme.Small;
            metaLabel.ForeColor = Theme.Fg2;
            metaLabel.AutoSize = false;
            metaLabel.BackColor = Theme.Surface;
            metaLabel.Location = new Point(232, 140);
            metaLabel.Size = new Size(524, 86);
            Controls.Add(metaLabel);

            Label pathLabel = new Label();
            pathLabel.Text = path;
            pathLabel.Font = Theme.Small;
            pathLabel.ForeColor = Theme.Fg4;
            pathLabel.AutoSize = false;
            pathLabel.AutoEllipsis = true;
            pathLabel.BackColor = Theme.Surface;
            pathLabel.Location = new Point(232, 230);
            pathLabel.Size = new Size(524, 40);
            Controls.Add(pathLabel);

            Label section = new Label();
            section.Text = sectionTitle;
            section.Font = Theme.SmallBold;
            section.ForeColor = Theme.Fg3;
            section.AutoSize = false;
            section.BackColor = Theme.Surface;
            section.Location = new Point(24, 284);
            section.Size = new Size(732, 20);
            Controls.Add(section);

            CardPanel listCard = new CardPanel();
            listCard.CardColor = Theme.Surface;
            listCard.Radius = 10;
            listCard.Padding = new Padding(8, 2, 8, 6);
            listCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            listCard.Location = new Point(24, 310);
            listCard.Size = new Size(732, 252);
            Controls.Add(listCard);

            InfoList list = new InfoList();
            list.Dock = DockStyle.Fill;
            list.SetRows(rows);
            list.EmptyText = "没有相关记录";
            listCard.Controls.Add(list);
            listCard.Resize += delegate { list.Invalidate(); };
            _list = list;

            Label note = new Label();
            note.Text = "只读预览 · 此窗口不会修改手表内容";
            note.Font = Theme.Micro;
            note.ForeColor = Theme.Fg4;
            note.AutoSize = true;
            note.BackColor = Theme.Surface;
            note.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            note.Location = new Point(24, ClientSize.Height - 34);
            Controls.Add(note);
            _note = note;

            _deleteButton = new UiButton();
            _deleteButton.Text = "删除歌单…";
            _deleteButton.Width = 96;
            _deleteButton.Height = 32;
            _deleteButton.Ghost = true;
            _deleteButton.ForeColor = Theme.AccentDark;
            _deleteButton.HoverColor = Theme.AccentSoft;
            _deleteButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _deleteButton.Location = new Point(ClientSize.Width - 204, ClientSize.Height - 40);
            _deleteButton.Visible = false;
            _deleteButton.Click += delegate
            {
                if (_trackSelection)
                {
                    IList<object> tags = _list.SelectedTags;
                    if (tags.Count == 0) return;
                    SelectedTags = tags;
                }
                DeleteRequested = true;
                Close();
            };
            Controls.Add(_deleteButton);

            _selectAllButton = new UiButton();
            _selectAllButton.Text = "全选";
            _selectAllButton.Width = 64;
            _selectAllButton.Height = 32;
            _selectAllButton.Ghost = true;
            _selectAllButton.ForeColor = Theme.Fg3;
            _selectAllButton.HoverColor = Theme.Selection;
            _selectAllButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _selectAllButton.Location = new Point(ClientSize.Width - 172, ClientSize.Height - 40);
            _selectAllButton.Visible = false;
            _selectAllButton.Click += delegate { _list.SelectAll(); };
            Controls.Add(_selectAllButton);

            UiButton closeButton = new UiButton();
            closeButton.Text = "关闭";
            closeButton.Width = 76;
            closeButton.Height = 32;
            closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            closeButton.Location = new Point(ClientSize.Width - 100, ClientSize.Height - 40);
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            Load += delegate
            {
                UpdateRegion();
                list.Focus();
            };
            Resize += delegate { UpdateRegion(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                Theme.DrawDialogFrame(e.Graphics, Width, Height, 12);
            };
        }

        public void EnableDelete()
        {
            EnableDelete("删除歌单…", "删除前会重新扫描；备份只包含歌单文件");
        }

        public void EnableDelete(string text, string note)
        {
            _trackSelection = false;
            _list.Selectable = false;
            if (_selectAllButton != null) _selectAllButton.Visible = false;
            _deleteButton.Enabled = true;
            _deleteButton.Text = string.IsNullOrEmpty(text) ? "删除…" : text;
            int textWidth = TextRenderer.MeasureText(_deleteButton.Text, Theme.Small).Width;
            _deleteButton.Width = Math.Max(96, textWidth + 28);
            _deleteButton.Location = new Point(
                ClientSize.Width - 108 - _deleteButton.Width, ClientSize.Height - 40);
            _deleteButton.Visible = true;
            _deleteButton.BringToFront();
            if (!string.IsNullOrEmpty(note)) _note.Text = note;
        }

        public void EnableTrackSelection(string text, string note)
        {
            _trackSelection = true;
            _list.Selectable = true;
            _deleteButton.Text = string.IsNullOrEmpty(text) ? "删除选中…" : text;
            int textWidth = TextRenderer.MeasureText(_deleteButton.Text, Theme.Small).Width;
            _deleteButton.Width = Math.Max(96, textWidth + 28);
            _deleteButton.Location = new Point(
                ClientSize.Width - 108 - _deleteButton.Width, ClientSize.Height - 40);
            _deleteButton.Visible = true;
            _deleteButton.Enabled = false;
            _deleteButton.BringToFront();
            _selectAllButton.Location = new Point(
                _deleteButton.Left - 8 - _selectAllButton.Width, ClientSize.Height - 40);
            _selectAllButton.Visible = true;
            _selectAllButton.BringToFront();
            if (!string.IsNullOrEmpty(note)) _note.Text = note;
            _list.SelectionChanged += delegate
            {
                _deleteButton.Enabled = _list.SelectedCount > 0;
            };
            _list.Focus();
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

        private sealed class CoverView : Control
        {
            public string CoverLabel = "";

            public CoverView()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Surface;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(Theme.Surface);
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                CoverArt.Draw(e.Graphics, rect, CoverLabel, 12, false);
                Theme.DrawRound(e.Graphics, rect, 12, Theme.Border, 1f);
            }
        }
    }
}
