using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class ListRow
    {
        public object Tag;
        public string Title;
        public string Subtitle;
        public string Col1;
        public string Col2;
        public string Col3;
        public Color Col3Color;

        public ListRow()
        {
            Title = "";
            Subtitle = "";
            Col1 = "";
            Col2 = "";
            Col3 = "";
            Col3Color = Theme.Fg3;
        }
    }

    public sealed class ListRowActivatedEventArgs : EventArgs
    {
        public ListRow Row { get; private set; }

        public ListRowActivatedEventArgs(ListRow row)
        {
            Row = row;
        }
    }

    public sealed class ItemList : Control
    {
        private const int HeaderHeight = 36;
        private const int RowHeight = 54;
        private const int TopPad = 2;
        private const int BottomPad = 8;
        private const int ScrollReserve = 14;
        private const int CheckLeft = 16;
        private const int NameLeft = 48;
        private const int Radius = 10;

        private List<ListRow> _rows = new List<ListRow>();
        private readonly HashSet<int> _selected = new HashSet<int>();
        private int _offset;
        private int _anchor = -1;
        private int _focus = -1;
        private int _hover = -1;
        private bool _dragScroll;
        private bool _pendingActivate;
        private int _dragStartY;
        private int _dragStartOffset;
        private bool _thumbHover;
        private string _emptyTitle = "暂无内容";
        private string _emptySubtitle = "";

        private string _head1 = "";
        private string _head2 = "";
        private string _head3 = "";
        private int _width1 = 72;
        private int _width2 = 88;
        private int _width3 = 64;

        public string EmptyTitle
        {
            get { return _emptyTitle; }
            set { _emptyTitle = value ?? ""; Invalidate(); }
        }

        public string EmptySubtitle
        {
            get { return _emptySubtitle; }
            set { _emptySubtitle = value ?? ""; Invalidate(); }
        }

        public bool ActivateOnClick { get; set; }

        public IList<ListRow> Items { get { return _rows; } }

        public int SelectedCount { get { return _selected.Count; } }

        public event EventHandler SelectionChanged;
        public event EventHandler<ListRowActivatedEventArgs> ItemActivated;

        public ItemList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
            BackColor = Theme.Canvas;
            TabStop = true;
        }

        public IList<ListRow> SelectedItems
        {
            get
            {
                List<ListRow> list = new List<ListRow>();
                for (int i = 0; i < _rows.Count; i++)
                    if (_selected.Contains(i)) list.Add(_rows[i]);
                return list;
            }
        }

        public void SetColumns(string head1, string head2, string head3,
            int width1, int width2, int width3)
        {
            _head1 = head1 ?? "";
            _head2 = head2 ?? "";
            _head3 = head3 ?? "";
            _width1 = width1;
            _width2 = width2;
            _width3 = width3;
            Invalidate();
        }

        public void SetRows(IList<ListRow> rows)
        {
            _rows = rows == null ? new List<ListRow>() : new List<ListRow>(rows);
            _selected.Clear();
            _anchor = -1;
            _focus = -1;
            _hover = -1;
            _offset = 0;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void SelectAll()
        {
            if (_rows.Count == 0) return;
            _selected.Clear();
            for (int i = 0; i < _rows.Count; i++) _selected.Add(i);
            _anchor = 0;
            _focus = _rows.Count - 1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ClearSelection()
        {
            if (_selected.Count == 0)
            {
                _anchor = -1;
                _focus = -1;
                return;
            }
            _selected.Clear();
            _anchor = -1;
            _focus = -1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ScrollToTop()
        {
            SetOffset(0);
        }

        public void ScrollByWheel(int delta)
        {
            if (delta == 0) return;
            SetOffset(_offset - (int)Math.Round(delta / 120.0 * 108));
        }

        private int ViewportHeight { get { return Math.Max(1, Height - HeaderHeight); } }

        private int ContentHeight
        {
            get { return _rows.Count == 0 ? 0 : TopPad + _rows.Count * RowHeight + BottomPad; }
        }

        private int MaxOffset { get { return Math.Max(0, ContentHeight - ViewportHeight); } }

        private bool NeedScroll { get { return ContentHeight > ViewportHeight + 1; } }

        private Rectangle ScrollTrack
        {
            get
            {
                return new Rectangle(Width - 10, HeaderHeight + 6, 6,
                    Math.Max(1, Height - HeaderHeight - 12));
            }
        }

        private Rectangle ThumbRect()
        {
            Rectangle track = ScrollTrack;
            int content = Math.Max(1, ContentHeight);
            int view = Math.Max(1, ViewportHeight);
            int thumbHeight = Math.Max(32, (int)((double)track.Height * view / content));
            if (thumbHeight > track.Height) thumbHeight = track.Height;
            int y = track.Top;
            if (MaxOffset > 0)
                y += (int)((double)(track.Height - thumbHeight) * _offset / MaxOffset);
            return new Rectangle(track.Left, y, track.Width, thumbHeight);
        }

        private Rectangle RowBounds(int index)
        {
            int top = HeaderHeight + TopPad + index * RowHeight - _offset;
            return new Rectangle(0, top, Width, RowHeight);
        }

        private int IndexAt(Point point)
        {
            if (point.Y < HeaderHeight) return -1;
            int index = (point.Y - HeaderHeight - TopPad + _offset) / RowHeight;
            return index >= 0 && index < _rows.Count ? index : -1;
        }

        private void ColumnLayout(out int nameWidth, out Rectangle col1, out Rectangle col2,
            out Rectangle col3, int top, int height)
        {
            int right = Width - ScrollReserve - 16;
            int left3 = right - _width3;
            int left2 = left3 - 12 - _width2;
            int left1 = left2 - 12 - _width1;
            col1 = new Rectangle(left1, top, _width1, height);
            col2 = new Rectangle(left2, top, _width2, height);
            col3 = new Rectangle(left3, top, _width3, height);
            nameWidth = Math.Max(80, left1 - NameLeft - 16);
        }

        private void SetOffset(int value)
        {
            int clamped = Math.Max(0, Math.Min(MaxOffset, value));
            if (clamped == _offset) return;
            _offset = clamped;
            Invalidate();
        }

        private void InvalidateRow(int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            Rectangle rect = RowBounds(index);
            rect.Inflate(0, 2);
            Invalidate(rect);
        }

        private void EnsureVisible(int index)
        {
            int top = HeaderHeight + TopPad + index * RowHeight - _offset;
            int bottom = top + RowHeight;
            int viewportTop = HeaderHeight;
            int viewportBottom = Height - BottomPad;
            if (top < viewportTop) SetOffset(_offset - (viewportTop - top));
            else if (bottom > viewportBottom) SetOffset(_offset + (bottom - viewportBottom));
        }

        private void RaiseSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _offset = Math.Max(0, Math.Min(MaxOffset, _offset));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Canvas);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(outer, Radius))
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                using (SolidBrush surface = new SolidBrush(Theme.Surface))
                    g.FillRectangle(surface, outer);

                if (_rows.Count > 0) DrawRows(g);
                else DrawEmptyState(g);

                DrawHeader(g);
                if (NeedScroll) DrawScrollbar(g);
                g.Restore(state);
            }
            Theme.DrawRound(g, outer, Radius, Theme.Border, 1f);
        }

        private void DrawHeader(Graphics g)
        {
            Rectangle header = new Rectangle(0, 0, Width, HeaderHeight);
            using (SolidBrush brush = new SolidBrush(Theme.Subtle))
                g.FillRectangle(brush, header);
            using (Pen line = new Pen(Theme.Border))
                g.DrawLine(line, 0, HeaderHeight - 1, Width, HeaderHeight - 1);

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, "名称", Theme.MicroBold,
                new Rectangle(NameLeft, 0, 100, HeaderHeight), Theme.Fg4,
                flags | TextFormatFlags.Left);

            int nameWidth;
            Rectangle col1, col2, col3;
            ColumnLayout(out nameWidth, out col1, out col2, out col3, 0, HeaderHeight);
            DrawHeaderCell(g, _head1, col1);
            DrawHeaderCell(g, _head2, col2);
            DrawHeaderCell(g, _head3, col3);
        }

        private static void DrawHeaderCell(Graphics g, string text, Rectangle rect)
        {
            TextRenderer.DrawText(g, text, Theme.MicroBold, rect, Theme.Fg4,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawRows(Graphics g)
        {
            int first = Math.Max(0, (_offset - TopPad) / RowHeight - 1);
            int last = Math.Min(_rows.Count - 1,
                (_offset + ViewportHeight - TopPad) / RowHeight + 1);
            for (int i = first; i <= last; i++)
            {
                Rectangle row = RowBounds(i);
                if (row.Bottom < HeaderHeight || row.Top > Height) continue;
                DrawRow(g, i, row);
            }
        }

        private void DrawRow(Graphics g, int index, Rectangle row)
        {
            ListRow item = _rows[index];
            bool selected = _selected.Contains(index);
            bool hover = index == _hover;

            if (selected)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Selection))
                    g.FillRectangle(brush, row);
                using (SolidBrush accent = new SolidBrush(Theme.Accent))
                    g.FillRectangle(accent, row.Left, row.Top + 10, 3, row.Height - 20);
            }
            else if (hover)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Hover))
                    g.FillRectangle(brush, row);
            }

            Rectangle check = new Rectangle(CheckLeft, row.Top + (RowHeight - 16) / 2, 16, 16);
            DrawCheck(g, check, selected, hover);

            int nameWidth;
            Rectangle col1, col2, col3;
            ColumnLayout(out nameWidth, out col1, out col2, out col3,
                row.Top, row.Height);

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, item.Title, Theme.BodyBold,
                new Rectangle(NameLeft, row.Top + 6, nameWidth, 21), Theme.Text,
                flags | TextFormatFlags.Left);
            TextRenderer.DrawText(g, item.Subtitle, Theme.Small,
                new Rectangle(NameLeft, row.Top + 27, nameWidth, 17), Theme.Fg3,
                flags | TextFormatFlags.Left);

            TextRenderer.DrawText(g, item.Col1, Theme.Small, col1, Theme.Fg3,
                flags | TextFormatFlags.Right);
            TextRenderer.DrawText(g, item.Col2, Theme.Small, col2, Theme.Fg3,
                flags | TextFormatFlags.Right);
            TextRenderer.DrawText(g, item.Col3, Theme.Small, col3, item.Col3Color,
                flags | TextFormatFlags.Right);

            int right = Width - ScrollReserve - 16;
            using (Pen line = new Pen(Theme.BorderSoft))
                g.DrawLine(line, 16, row.Bottom - 1, right, row.Bottom - 1);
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

        private void DrawEmptyState(Graphics g)
        {
            int top = HeaderHeight;
            int centerX = Width / 2;
            int iconSize = 54;
            int iconTop = top + Math.Max(20, (Height - top) / 2 - 80);
            Rectangle icon = new Rectangle(centerX - iconSize / 2, iconTop, iconSize, iconSize);
            using (GraphicsPath path = Theme.Round(icon, 12))
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                CoverArt.DrawPlaceholder(g, icon, "");
                g.Restore(state);
            }
            Theme.DrawRound(g, icon, 12, Theme.Border, 1f);

            TextRenderer.DrawText(g, _emptyTitle, Theme.Title,
                new Rectangle(24, iconTop + iconSize + 16, Width - 48, 24), Theme.Fg2,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(_emptySubtitle))
                TextRenderer.DrawText(g, _emptySubtitle, Theme.Small,
                    new Rectangle(24, iconTop + iconSize + 42, Width - 48, 20), Theme.Fg4,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawScrollbar(Graphics g)
        {
            Rectangle thumb = ThumbRect();
            Color color = (_thumbHover || _dragScroll) ? Theme.Fg3 : Theme.BorderStrong;
            Theme.FillRound(g, thumb, 3, color);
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
                _pendingActivate = false;
                _dragScroll = true;
                _dragStartY = e.Y;
                _dragStartOffset = _offset;
                Capture = true;
                Invalidate();
                return;
            }
            Rectangle trackHit = ScrollTrack;
            trackHit.Inflate(2, 0);
            if (NeedScroll && trackHit.Contains(e.Location))
            {
                _pendingActivate = false;
                Rectangle track = ScrollTrack;
                int thumbHeight = Math.Max(32, track.Height * ViewportHeight
                    / Math.Max(1, ContentHeight));
                int span = Math.Max(1, track.Height - thumbHeight);
                double ratio = (double)(e.Y - track.Top - thumbHeight / 2) / span;
                SetOffset((int)Math.Round(ratio * MaxOffset));
                return;
            }

            int index = IndexAt(e.Location);
            if (index < 0)
            {
                _pendingActivate = false;
                ClearSelection();
                return;
            }

            Keys modifiers = ModifierKeys;
            bool shift = (modifiers & Keys.Shift) == Keys.Shift;
            bool control = (modifiers & Keys.Control) == Keys.Control;
            bool onCheck = e.X >= CheckLeft - 2 && e.X <= CheckLeft + 20;

            if (onCheck)
            {
                if (shift)
                {
                    int from = _anchor >= 0 ? _anchor : index;
                    if (!control) _selected.Clear();
                    int low = Math.Min(from, index);
                    int high = Math.Max(from, index);
                    for (int i = low; i <= high; i++) _selected.Add(i);
                    _focus = index;
                    if (_anchor < 0) _anchor = index;
                }
                else
                {
                    if (_selected.Contains(index)) _selected.Remove(index);
                    else _selected.Add(index);
                    _anchor = index;
                    _focus = index;
                }
                _pendingActivate = false;
                Invalidate();
                RaiseSelectionChanged();
                return;
            }

            if (shift)
            {
                int from = _anchor >= 0 ? _anchor : index;
                if (!control) _selected.Clear();
                int low = Math.Min(from, index);
                int high = Math.Max(from, index);
                for (int i = low; i <= high; i++) _selected.Add(i);
                _focus = index;
                if (_anchor < 0) _anchor = index;
            }
            else if (control)
            {
                if (_selected.Contains(index)) _selected.Remove(index);
                else _selected.Add(index);
                _anchor = index;
                _focus = index;
            }
            else
            {
                _selected.Clear();
                _selected.Add(index);
                _anchor = index;
                _focus = index;
            }

            _pendingActivate = ActivateOnClick && !shift && !control;
            Invalidate();
            RaiseSelectionChanged();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            int index = IndexAt(e.Location);
            if (index < 0) return;
            ActivateRow(_rows[index]);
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

            int index = IndexAt(e.Location);
            if (index != _hover)
            {
                InvalidateRow(_hover);
                _hover = index;
                InvalidateRow(_hover);
            }
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;

            Rectangle thumbHit = ThumbRect();
            thumbHit.Inflate(4, 2);
            bool thumb = NeedScroll && thumbHit.Contains(e.Location);
            if (thumb != _thumbHover)
            {
                _thumbHover = thumb;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragScroll) return;
            int old = _hover;
            _hover = -1;
            InvalidateRow(old);
            if (_thumbHover)
            {
                _thumbHover = false;
                Invalidate();
            }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragScroll)
            {
                _dragScroll = false;
                Capture = false;
                Invalidate();
                _pendingActivate = false;
                return;
            }
            if (_pendingActivate)
            {
                _pendingActivate = false;
                int index = IndexAt(e.Location);
                if (e.Button == MouseButtons.Left && index >= 0 && index == _focus)
                    ActivateRow(_rows[index]);
            }
        }

        private void ActivateRow(ListRow row)
        {
            EventHandler<ListRowActivatedEventArgs> handler = ItemActivated;
            if (handler != null) handler(this, new ListRowActivatedEventArgs(row));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollByWheel(e.Delta);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right
                || key == Keys.Home || key == Keys.End || key == Keys.PageUp || key == Keys.PageDown
                || key == Keys.Enter || key == Keys.Space)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.A)
            {
                SelectAll();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                ClearSelection();
                e.Handled = true;
                return;
            }
            if (_rows.Count == 0) return;
            if (e.KeyCode == Keys.Enter)
            {
                int activate = _focus >= 0 ? _focus : (_selected.Count > 0 ? FirstSelected() : -1);
                if (activate >= 0)
                {
                    EventHandler<ListRowActivatedEventArgs> handler = ItemActivated;
                    if (handler != null) handler(this, new ListRowActivatedEventArgs(_rows[activate]));
                }
                e.Handled = true;
                return;
            }

            int current = _focus >= 0 ? _focus : 0;
            int next = current;
            switch (e.KeyCode)
            {
                case Keys.Up:
                case Keys.Left: next = current - 1; break;
                case Keys.Down:
                case Keys.Right: next = current + 1; break;
                case Keys.Home: next = 0; break;
                case Keys.End: next = _rows.Count - 1; break;
                case Keys.PageUp:
                    next = current - Math.Max(1, (Height - HeaderHeight - BottomPad) / RowHeight);
                    break;
                case Keys.PageDown:
                    next = current + Math.Max(1, (Height - HeaderHeight - BottomPad) / RowHeight);
                    break;
                case Keys.Space:
                    if (_focus >= 0)
                    {
                        if (_selected.Contains(_focus)) _selected.Remove(_focus);
                        else _selected.Add(_focus);
                        _anchor = _focus;
                        Invalidate();
                        RaiseSelectionChanged();
                    }
                    e.Handled = true;
                    return;
                default:
                    return;
            }

            next = Math.Max(0, Math.Min(_rows.Count - 1, next));
            if (e.Shift)
            {
                int from = _anchor >= 0 ? _anchor : current;
                int low = Math.Min(from, next);
                int high = Math.Max(from, next);
                for (int i = low; i <= high; i++) _selected.Add(i);
            }
            else
            {
                _selected.Clear();
                _selected.Add(next);
                _anchor = next;
            }
            _focus = next;
            EnsureVisible(next);
            Invalidate();
            RaiseSelectionChanged();
            e.Handled = true;
        }

        private int FirstSelected()
        {
            for (int i = 0; i < _rows.Count; i++)
                if (_selected.Contains(i)) return i;
            return -1;
        }
    }
}
