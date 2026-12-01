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
        public object Tag;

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
        private const int CheckLeft = 8;
        private const int CheckSize = 16;

        private List<InfoRow> _rows = new List<InfoRow>();
        private readonly HashSet<int> _selected = new HashSet<int>();
        private int _offset;
        private int _anchor = -1;
        private int _hover = -1;
        private bool _selectable;
        private bool _dragScroll;
        private int _dragStartY;
        private int _dragStartOffset;
        private bool _thumbHover;
        private string _emptyText = "暂无记录";

        public bool Selectable
        {
            get { return _selectable; }
            set
            {
                if (_selectable == value) return;
                _selectable = value;
                if (!value) _selected.Clear();
                Invalidate();
            }
        }

        public int SelectedCount { get { return _selected.Count; } }

        public event EventHandler SelectionChanged;

        public IList<object> SelectedTags
        {
            get
            {
                List<object> tags = new List<object>();
                for (int i = 0; i < _rows.Count; i++)
                    if (_selected.Contains(i)) tags.Add(_rows[i].Tag);
                return tags;
            }
        }

        public void SelectAll()
        {
            if (!_selectable || _rows.Count == 0) return;
            for (int i = 0; i < _rows.Count; i++) _selected.Add(i);
            RaiseSelectionChanged();
        }

        public void ClearSelection()
        {
            if (_selected.Count == 0) return;
            _selected.Clear();
            _anchor = -1;
            RaiseSelectionChanged();
        }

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
            _selected.Clear();
            _anchor = -1;
            _hover = -1;
            _offset = 0;
            RaiseSelectionChanged();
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
                DrawRow(g, i, row);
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

        private void DrawRow(Graphics g, int index, Rectangle row)
        {
            InfoRow info = _rows[index];
            bool selected = _selected.Contains(index);
            bool hover = index == _hover;
            if (selected)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Selection))
                    g.FillRectangle(brush, row);
            }
            else if (hover)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Hover))
                    g.FillRectangle(brush, row);
            }

            int left = row.Left;
            if (_selectable)
            {
                Rectangle check = new Rectangle(left + CheckLeft,
                    row.Top + (RowHeight - CheckSize) / 2, CheckSize, CheckSize);
                DrawCheck(g, check, selected, hover);
                left += CheckLeft + CheckSize + 10;
            }

            int right = row.Width - 8;
            int metaWidth = info.Meta.Length == 0 ? 0 : TextRenderer.MeasureText(info.Meta, Theme.Micro).Width;
            int badgeWidth = info.Badge.Length == 0 ? 0 : TextRenderer.MeasureText(info.Badge, Theme.Micro).Width + 12;
            int textWidth = Math.Max(0, right - badgeWidth - metaWidth - 16 - (left - row.Left));

            TextRenderer.DrawText(g, info.Title, Theme.Body,
                new Rectangle(left, row.Top + 7, textWidth, 20), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, info.Subtitle, Theme.Small,
                new Rectangle(left, row.Top + 28, textWidth, 18), Theme.Fg3,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (badgeWidth > 0)
            {
                Rectangle pill = new Rectangle(left + textWidth + 8, row.Top + 7, badgeWidth, 18);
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

        private static void DrawCheck(Graphics g, Rectangle bounds, bool selected, bool hover)
        {
            if (selected)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Accent))
                    g.FillEllipse(brush, bounds);
                using (Pen check = new Pen(Color.White, 1.8f))
                {
                    check.StartCap = LineCap.Round;
                    check.EndCap = LineCap.Round;
                    g.DrawLine(check, bounds.Left + 4, bounds.Top + 8,
                        bounds.Left + 7, bounds.Top + 11);
                    g.DrawLine(check, bounds.Left + 7, bounds.Top + 11,
                        bounds.Left + 12, bounds.Top + 5);
                }
            }
            else
            {
                using (SolidBrush brush = new SolidBrush(Theme.Surface))
                    g.FillEllipse(brush, bounds);
                using (Pen ring = new Pen(hover ? Theme.Fg4 : Theme.BorderStrong, 1.2f))
                    g.DrawEllipse(ring, bounds.Left + 0.5f, bounds.Top + 0.5f,
                        bounds.Width - 1, bounds.Height - 1);
            }
        }

        private void RaiseSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
            Invalidate();
        }

        private int RowIndexAt(int y)
        {
            int index = (y + _offset - TopPad) / RowHeight;
            if (index < 0 || index >= _rows.Count) return -1;
            return index;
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
            bool changed = _thumbHover;
            _thumbHover = false;
            if (_hover >= 0)
            {
                _hover = -1;
                changed = true;
            }
            if (changed) Invalidate();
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
                return;
            }
            if (!_selectable) return;
            int index = RowIndexAt(e.Y);
            if (index < 0) return;
            bool control = (ModifierKeys & Keys.Control) == Keys.Control;
            bool shift = (ModifierKeys & Keys.Shift) == Keys.Shift;
            if (shift && _anchor >= 0)
            {
                int low = Math.Min(_anchor, index);
                int high = Math.Max(_anchor, index);
                if (!control) _selected.Clear();
                for (int i = low; i <= high; i++) _selected.Add(i);
            }
            else if (_selected.Contains(index))
            {
                _selected.Remove(index);
                _anchor = index;
            }
            else
            {
                _selected.Add(index);
                _anchor = index;
            }
            RaiseSelectionChanged();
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
            int hover = _selectable && !thumb ? RowIndexAt(e.Y) : -1;
            if (thumb != _thumbHover || hover != _hover)
            {
                _thumbHover = thumb;
                _hover = hover;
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
                || key == Keys.PageDown || key == Keys.Home || key == Keys.End
                || key == Keys.Space)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_selectable && e.Control && e.KeyCode == Keys.A)
            {
                SelectAll();
                e.Handled = true;
                return;
            }
            if (_selectable && e.KeyCode == Keys.Space && _hover >= 0)
            {
                if (!_selected.Remove(_hover)) _selected.Add(_hover);
                _anchor = _hover;
                RaiseSelectionChanged();
                e.Handled = true;
                return;
            }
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
