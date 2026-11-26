using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class InfoRow
    {
        public string Title;
        public string Subtitle;
        public string Meta;
        public string Badge;
        public Color BadgeColor;

        public InfoRow()
        {
            Title = "";
            Subtitle = "";
            Meta = "";
            Badge = "";
            BadgeColor = Theme.Fg3;
        }
    }

    public sealed class InfoList : Control
    {
        private const int RowHeight = 54;
        private const int TopPad = 2;
        private const int ScrollReserve = 14;

        private List<InfoRow> _rows = new List<InfoRow>();
        private int _offset;
        private bool _dragScroll;
        private int _dragStartY;
        private int _dragStartOffset;
        private bool _thumbHover;
        private string _emptyText = "暂无记录";

        public string EmptyText
        {
            get { return _emptyText; }
            set { _emptyText = value ?? ""; Invalidate(); }
        }

        public InfoList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            TabStop = true;
        }

        public void SetRows(IList<InfoRow> rows)
        {
            _rows = rows == null ? new List<InfoRow>() : new List<InfoRow>(rows);
            _offset = 0;
            Invalidate();
        }

        public void ScrollByWheel(int delta)
        {
            if (delta == 0) return;
            SetOffset(_offset - (int)Math.Round(delta / 120.0 * 108));
        }

        private int ContentHeight
        {
            get { return _rows.Count == 0 ? 0 : TopPad + _rows.Count * RowHeight + 8; }
        }

        private int MaxOffset { get { return Math.Max(0, ContentHeight - ClientSize.Height); } }

        private bool NeedScroll { get { return ContentHeight > ClientSize.Height + 1; } }

        private Rectangle ScrollTrack
        {
            get { return new Rectangle(Width - 9, 6, 6, Math.Max(1, Height - 12)); }
        }

        private Rectangle ThumbRect()
        {
            Rectangle track = ScrollTrack;
            int content = Math.Max(1, ContentHeight);
            int view = Math.Max(1, ClientSize.Height);
            int thumbHeight = Math.Max(32, (int)((double)track.Height * view / content));
            if (thumbHeight > track.Height) thumbHeight = track.Height;
            int y = track.Top;
            if (MaxOffset > 0)
                y += (int)((double)(track.Height - thumbHeight) * _offset / MaxOffset);
            return new Rectangle(track.Left, y, track.Width, thumbHeight);
        }

        private void SetOffset(int value)
        {
            int clamped = Math.Max(0, Math.Min(MaxOffset, value));
            if (clamped == _offset) return;
            _offset = clamped;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Surface);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_rows.Count == 0)
            {
                TextRenderer.DrawText(g, _emptyText, Theme.Small,
                    new Rectangle(0, 0, Width, Height), Theme.Fg4,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPrefix);
                return;
            }

            int first = Math.Max(0, _offset / RowHeight - 1);
            int last = Math.Min(_rows.Count - 1, (_offset + Height) / RowHeight + 1);
            for (int i = first; i <= last; i++)
            {
                int top = TopPad + i * RowHeight - _offset;
                Rectangle row = new Rectangle(0, top, Width - ScrollReserve, RowHeight);
                DrawRow(g, row, _rows[i]);
                using (Pen line = new Pen(Theme.BorderSoft))
                    g.DrawLine(line, 0, row.Bottom - 1, Width - ScrollReserve, row.Bottom - 1);
            }

            if (NeedScroll)
            {
                Rectangle thumb = ThumbRect();
                Color color = (_thumbHover || _dragScroll) ? Theme.Fg3 : Theme.BorderStrong;
                Theme.FillRound(g, thumb, 3, color);
            }
        }

        private void DrawRow(Graphics g, Rectangle row, InfoRow info)
        {
            int right = row.Width - 8;
            int metaWidth = info.Meta.Length == 0 ? 0 : TextRenderer.MeasureText(info.Meta, Theme.Micro).Width;
            int badgeWidth = info.Badge.Length == 0 ? 0 : TextRenderer.MeasureText(info.Badge, Theme.Micro).Width + 12;
            int textWidth = Math.Max(0, right - badgeWidth - metaWidth - 16);

            TextRenderer.DrawText(g, info.Title, Theme.Body,
                new Rectangle(row.Left, row.Top + 7, textWidth, 20), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, info.Subtitle, Theme.Small,
                new Rectangle(row.Left, row.Top + 28, textWidth, 18), Theme.Fg3,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (badgeWidth > 0)
            {
                Rectangle pill = new Rectangle(row.Left + textWidth + 8, row.Top + 7, badgeWidth, 18);
                Theme.FillRound(g, pill, 9, Theme.Subtle);
                Theme.DrawRound(g, pill, 9, Theme.Border, 1f);
                TextRenderer.DrawText(g, info.Badge, Theme.Micro,
                    new Rectangle(pill.Left, pill.Top, pill.Width, pill.Height), info.BadgeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPrefix);
            }
            if (metaWidth > 0)
                TextRenderer.DrawText(g, info.Meta, Theme.Micro,
                    new Rectangle(row.Left + row.Width - metaWidth - 8, row.Top + 30, metaWidth, 16),
                    Theme.Fg4, TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPrefix);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _offset = Math.Max(0, Math.Min(MaxOffset, _offset));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_thumbHover)
            {
                _thumbHover = false;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            Rectangle thumbHit = ThumbRect();
            thumbHit.Inflate(6, 4);
            if (NeedScroll && thumbHit.Contains(e.Location))
            {
                _dragScroll = true;
                _dragStartY = e.Y;
                _dragStartOffset = _offset;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragScroll)
            {
                Rectangle track = ScrollTrack;
                int thumbHeight = ThumbRect().Height;
                int span = Math.Max(1, track.Height - thumbHeight);
                SetOffset(_dragStartOffset + (e.Y - _dragStartY) * MaxOffset / span);
                return;
            }
            Rectangle thumbHit = ThumbRect();
            thumbHit.Inflate(4, 2);
            bool thumb = NeedScroll && thumbHit.Contains(e.Location);
            if (thumb != _thumbHover)
            {
                _thumbHover = thumb;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragScroll)
            {
                _dragScroll = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollByWheel(e.Delta);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.PageUp
                || key == Keys.PageDown || key == Keys.Home || key == Keys.End)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Up: SetOffset(_offset - RowHeight); break;
                case Keys.Down: SetOffset(_offset + RowHeight); break;
                case Keys.PageUp: SetOffset(_offset - Height + RowHeight); break;
                case Keys.PageDown: SetOffset(_offset + Height - RowHeight); break;
                case Keys.Home: SetOffset(0); break;
                case Keys.End: SetOffset(MaxOffset); break;
                default: return;
            }
            e.Handled = true;
        }
    }
}
