using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.App
{
    public sealed class LibraryListColumn
    {
        public string Header;
        public int Width;
        public bool RightAlign;
        public bool IsStatus;

        public LibraryListColumn(string header, int width, bool rightAlign, bool isStatus)
        {
            Header = header ?? "";
            Width = width;
            RightAlign = rightAlign;
            IsStatus = isStatus;
        }
    }

    public sealed class LibraryListRow
    {
        public object Tag;
        public bool IsGroupHeader;
        public bool ActivateOnClick;
        public string GroupTitle;
        public int GroupCount;
        public string ArtKey;
        public string Title;
        public string Subtitle;
        public string Initial;
        public Color CoverColor;
        public string[] Cells;
        public string Status;
        public Color StatusColor;
        public bool SyncBar;

        public LibraryListRow()
        {
            GroupTitle = "";
            ArtKey = "";
            Title = "";
            Subtitle = "";
            Initial = "";
            CoverColor = Theme.Fg4;
            Cells = new string[0];
            Status = "";
            StatusColor = Theme.Fg3;
        }
    }

    public sealed class LibraryListRowEventArgs : EventArgs
    {
        public LibraryListRow Row { get; private set; }
        public LibraryListRowEventArgs(LibraryListRow row) { Row = row; }
    }

    public sealed class LibraryList : Control
    {
        private const int HeaderHeight = 36;
        private const int RowHeight = 64;
        private const int GroupHeight = 30;
        private const int TopPad = 4;
        private const int BottomPad = 8;
        private const int ScrollReserve = 12;
        private const int CheckLeft = 14;
        private const int CoverLeft = 40;
        private const int NameLeft = 96;
        private const int Radius = 10;
        private const int Gap = 10;

        private List<LibraryListRow> _rows = new List<LibraryListRow>();
        private List<LibraryListColumn> _columns = new List<LibraryListColumn>();
        private readonly HashSet<int> _selected = new HashSet<int>();
        private int[] _tops = new int[0];
        private int[] _heights = new int[0];
        private int _contentHeight;
        private int _offset;
        private int _anchor = -1;
        private int _focus = -1;
        private int _hover = -1;
        private bool _dragScroll;
        private int _dragStartY;
        private int _dragStartOffset;
        private bool _pendingActivate;
        private bool _thumbHover;
        private string _emptyTitle = "还没有音乐";
        private string _emptySubtitle = "添加一个音乐文件夹开始";
        private readonly AlbumArtCache _artCache;
        private readonly Dictionary<string, Image> _images = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(192, 15, 40), Color.FromArgb(15, 118, 110),
            Color.FromArgb(180, 83, 9), Color.FromArgb(29, 78, 216),
            Color.FromArgb(107, 114, 128), Color.FromArgb(124, 58, 237)
        };

        public bool ActivateOnClick { get; set; }
        public string EmptyTitle { get { return _emptyTitle; } set { _emptyTitle = value ?? ""; Invalidate(); } }
        public string EmptySubtitle { get { return _emptySubtitle; } set { _emptySubtitle = value ?? ""; Invalidate(); } }
        public IList<LibraryListRow> Items { get { return _rows; } }
        public int SelectedCount { get { return _selected.Count; } }

        public event EventHandler SelectionChanged;
        public event EventHandler<LibraryListRowEventArgs> ItemActivated;

        public LibraryList() : this(null) { }

        public LibraryList(AlbumArtCache artCache)
        {
            _artCache = artCache;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
            BackColor = Theme.Canvas;
            TabStop = true;
        }

        public void SetColumns(IList<LibraryListColumn> columns)
        {
            _columns = columns == null ? new List<LibraryListColumn>() : new List<LibraryListColumn>(columns);
            Invalidate();
        }

        public void SetRows(IList<LibraryListRow> rows)
        {
            _rows = rows == null ? new List<LibraryListRow>() : new List<LibraryListRow>(rows);
            BuildPositions();
            _selected.Clear();
            _anchor = -1;
            _focus = -1;
            _hover = -1;
            _offset = 0;
            Invalidate();
            RaiseSelectionChanged();
        }

        public IList<LibraryListRow> SelectedItems
        {
            get
            {
                List<LibraryListRow> result = new List<LibraryListRow>();
                for (int i = 0; i < _rows.Count; i++)
                    if (_selected.Contains(i)) result.Add(_rows[i]);
                return result;
            }
        }

        public void SelectAll()
        {
            _selected.Clear();
            for (int i = 0; i < _rows.Count; i++)
                if (!_rows[i].IsGroupHeader) _selected.Add(i);
            _anchor = -1;
            _focus = -1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ClearSelection()
        {
            if (_selected.Count == 0) return;
            _selected.Clear();
            _anchor = -1;
            _focus = -1;
            Invalidate();
            RaiseSelectionChanged();
        }

        public void ScrollToTop() { SetOffset(0); }

        private void BuildPositions()
        {
            _tops = new int[_rows.Count];
            _heights = new int[_rows.Count];
            int y = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                _tops[i] = y;
                _heights[i] = _rows[i].IsGroupHeader ? GroupHeight : RowHeight;
                y += _heights[i];
            }
            _contentHeight = y;
        }

        private int ViewportHeight { get { return Math.Max(1, Height - HeaderHeight); } }
        private int MaxOffset { get { return Math.Max(0, _contentHeight + TopPad + BottomPad - ViewportHeight); } }
        private bool NeedScroll { get { return _contentHeight + TopPad + BottomPad > ViewportHeight + 1; } }

        private Rectangle RowBounds(int index)
        {
            return new Rectangle(0, HeaderHeight + TopPad + _tops[index] - _offset, Width, _heights[index]);
        }

        private int IndexAt(Point point)
        {
            if (point.Y < HeaderHeight) return -1;
            int y = point.Y - HeaderHeight - TopPad + _offset;
            if (y < 0 || y >= _contentHeight) return -1;
            int low = 0, high = _rows.Count - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (y < _tops[mid]) high = mid - 1;
                else if (y >= _tops[mid] + _heights[mid]) low = mid + 1;
                else return mid;
            }
            return -1;
        }

        private void SetOffset(int value)
        {
            int clamped = Math.Max(0, Math.Min(MaxOffset, value));
            if (clamped == _offset) return;
            _offset = clamped;
            Invalidate();
        }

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
            int content = Math.Max(1, _contentHeight + TopPad + BottomPad);
            int view = Math.Max(1, ViewportHeight);
            int thumbHeight = Math.Max(32, (int)((double)track.Height * view / content));
            if (thumbHeight > track.Height) thumbHeight = track.Height;
            int y = track.Top;
            if (MaxOffset > 0)
                y += (int)((double)(track.Height - thumbHeight) * _offset / MaxOffset);
            return new Rectangle(track.Left, y, track.Width, thumbHeight);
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
                if (_rows.Count == 0) DrawEmpty(g);
                else
                {
                    DrawRows(g);
                    DrawHeader(g);
                    if (NeedScroll) DrawScrollbar(g);
                }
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
            if (_columns.Count == 0) return;
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, _columns[0].Header, Theme.MicroBold,
                new Rectangle(NameLeft, 0, Math.Max(40, Width - NameLeft - 40), HeaderHeight),
                Theme.Fg4, flags | TextFormatFlags.Left);
            int[] rects = ColumnRects(0, HeaderHeight);
            int[] widths = ColumnWidths();
            for (int i = 1; i < _columns.Count; i++)
            {
                TextRenderer.DrawText(g, _columns[i].Header, Theme.MicroBold,
                    new Rectangle(rects[i], 0, widths[i], HeaderHeight), Theme.Fg4,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private int[] ColumnRects(int top, int height)
        {
            int[] rects = new int[_columns.Count];
            int x = Width - ScrollReserve - 16;
            for (int i = _columns.Count - 1; i >= 1; i--)
            {
                x -= _columns[i].Width;
                rects[i] = x;
                x -= Gap;
            }
            rects[0] = NameLeft;
            return rects;
        }

        private int[] ColumnWidths()
        {
            int[] widths = new int[_columns.Count];
            if (_columns.Count == 0) return widths;
            int right = Width - ScrollReserve - 16;
            int fixedWidth = 0;
            for (int i = 1; i < _columns.Count; i++) fixedWidth += _columns[i].Width + Gap;
            widths[0] = Math.Max(80, right - NameLeft - fixedWidth);
            for (int i = 1; i < _columns.Count; i++) widths[i] = _columns[i].Width;
            return widths;
        }

        private void DrawRows(Graphics g)
        {
            int first = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                Rectangle bounds = RowBounds(i);
                if (bounds.Bottom < HeaderHeight) continue;
                first = i;
                break;
            }
            for (int i = first; i < _rows.Count; i++)
            {
                Rectangle bounds = RowBounds(i);
                if (bounds.Top > Height) break;
                if (bounds.Bottom < HeaderHeight) continue;
                DrawRow(g, i, bounds);
            }
        }

        private void DrawRow(Graphics g, int index, Rectangle row)
        {
            LibraryListRow item = _rows[index];
            if (item.IsGroupHeader)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Subtle))
                    g.FillRectangle(brush, row.Left, row.Top, row.Width, row.Height);
                TextRenderer.DrawText(g, item.GroupTitle, Theme.SmallBold,
                    new Rectangle(16, row.Top, Math.Max(40, Width - 120), row.Height),
                    Theme.Fg2, TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (item.GroupCount > 0)
                    TextRenderer.DrawText(g, item.GroupCount + " 首", Theme.Micro,
                        new Rectangle(Width - 90, row.Top, 70, row.Height), Theme.Fg4,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPrefix);
                return;
            }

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

            if (item.SyncBar)
            {
                Rectangle bar = new Rectangle(6, row.Top + (RowHeight - 30) / 2, 3, 30);
                Theme.FillRound(g, bar, 2, Theme.Green);
            }

            Rectangle check = new Rectangle(CheckLeft, row.Top + (RowHeight - 16) / 2, 16, 16);
            DrawCheck(g, check, selected, hover);
            Rectangle cover = new Rectangle(CoverLeft, row.Top + (RowHeight - 44) / 2, 44, 44);
            DrawCover(g, cover, item);

            int nameWidth = ColumnWidths()[0];
            TextRenderer.DrawText(g, item.Title, Theme.BodyBold,
                new Rectangle(NameLeft, row.Top + 10, nameWidth, 20), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, item.Subtitle, Theme.Small,
                new Rectangle(NameLeft, row.Top + 31, nameWidth, 17), Theme.Fg4,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int[] rects = ColumnRects(0, RowHeight);
            int[] widths = ColumnWidths();
            for (int i = 1; i < _columns.Count && i < item.Cells.Length; i++)
            {
                Rectangle cell = new Rectangle(rects[i], row.Top, widths[i], RowHeight);
                if (_columns[i].IsStatus)
                    DrawStatus(g, cell, item.Status, item.StatusColor);
                else
                    TextRenderer.DrawText(g, item.Cells[i], Theme.Small, cell, Theme.Fg3,
                        (_columns[i].RightAlign ? TextFormatFlags.Right : TextFormatFlags.Left)
                        | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                        | TextFormatFlags.NoPrefix);
            }

            using (Pen line = new Pen(Theme.BorderSoft))
                g.DrawLine(line, 16, row.Bottom - 1, Width - ScrollReserve - 16, row.Bottom - 1);
        }

        private void DrawCover(Graphics g, Rectangle bounds, LibraryListRow item)
        {
            Image image = GetArt(item.ArtKey);
            using (GraphicsPath path = Theme.Round(bounds, 7))
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                if (image != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(image, bounds);
                }
                else
                {
                    using (SolidBrush brush = new SolidBrush(item.CoverColor))
                        g.FillRectangle(brush, bounds);
                    string initial = string.IsNullOrEmpty(item.Initial) ? "♪" : item.Initial;
                    TextRenderer.DrawText(g, initial, Theme.BodyBold,
                        new Rectangle(bounds.Left, bounds.Top, bounds.Width, bounds.Height),
                        Color.White, TextFormatFlags.HorizontalCenter
                        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                g.Restore(state);
            }
            Theme.DrawRound(g, bounds, 7, Color.FromArgb(24, 0, 0, 0), 1f);
        }

        private Image GetArt(string key)
        {
            if (string.IsNullOrEmpty(key) || _artCache == null) return null;
            Image cached;
            if (_images.TryGetValue(key, out cached)) return cached;
            string path = _artCache.GetPath(key);
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                using (FileStream stream = File.OpenRead(path))
                using (Image source = Image.FromStream(stream))
                    cached = new Bitmap(source);
                if (_images.Count > 120)
                {
                    foreach (Image value in _images.Values) value.Dispose();
                    _images.Clear();
                }
                _images[key] = cached;
                return cached;
            }
            catch { return null; }
        }

        private static void DrawStatus(Graphics g, Rectangle cell, string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            Size size = TextRenderer.MeasureText(text, Theme.Micro);
            int width = Math.Min(cell.Width, size.Width + 14);
            Rectangle pill = new Rectangle(cell.Left, cell.Top + (cell.Height - 18) / 2, width, 18);
            Theme.FillRound(g, pill, 9, Color.FromArgb(20, color.R, color.G, color.B));
            TextRenderer.DrawText(g, text, Theme.Micro, pill, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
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

        private void DrawEmpty(Graphics g)
        {
            int centerX = Width / 2;
            int top = HeaderHeight + Math.Max(20, (Height - HeaderHeight) / 2 - 80);
            Rectangle icon = new Rectangle(centerX - 27, top, 54, 54);
            using (GraphicsPath path = Theme.Round(icon, 12))
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                CoverArt.DrawPlaceholder(g, icon, "");
                g.Restore(state);
            }
            Theme.DrawRound(g, icon, 12, Theme.Border, 1f);
            TextRenderer.DrawText(g, _emptyTitle, Theme.Title,
                new Rectangle(24, top + 70, Width - 48, 24), Theme.Fg2,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _emptySubtitle, Theme.Small,
                new Rectangle(24, top + 96, Width - 48, 20), Theme.Fg4,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawScrollbar(Graphics g)
        {
            Rectangle thumb = ThumbRect();
            Theme.FillRound(g, thumb, 3, (_thumbHover || _dragScroll)
                ? Theme.Fg3 : Theme.BorderStrong);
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
            int index = IndexAt(e.Location);
            if (index < 0 || _rows[index].IsGroupHeader)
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
                    for (int i = low; i <= high; i++)
                        if (!_rows[i].IsGroupHeader) _selected.Add(i);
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
                for (int i = low; i <= high; i++)
                    if (!_rows[i].IsGroupHeader) _selected.Add(i);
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
            _pendingActivate = (ActivateOnClick || _rows[index].ActivateOnClick)
                && !shift && !control && !onCheck;
            Invalidate();
            RaiseSelectionChanged();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            int index = IndexAt(e.Location);
            if (index >= 0 && !_rows[index].IsGroupHeader) Activate(_rows[index]);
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
                _hover = index;
                Invalidate();
            }
            Cursor = index >= 0 && !_rows[index].IsGroupHeader ? Cursors.Hand : Cursors.Default;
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
            _hover = -1;
            _thumbHover = false;
            Invalidate();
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
                    Activate(_rows[index]);
            }
        }

        private void Activate(LibraryListRow row)
        {
            EventHandler<LibraryListRowEventArgs> handler = ItemActivated;
            if (handler != null) handler(this, new LibraryListRowEventArgs(row));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SetOffset(_offset - (int)Math.Round(e.Delta / 120.0 * 108));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.Home || key == Keys.End
                || key == Keys.PageUp || key == Keys.PageDown || key == Keys.Enter
                || key == Keys.Space)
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
                int activate = _focus;
                if (activate >= 0 && !_rows[activate].IsGroupHeader) Activate(_rows[activate]);
                e.Handled = true;
                return;
            }
            int current = _focus >= 0 ? _focus : -1;
            int next = current;
            switch (e.KeyCode)
            {
                case Keys.Up: next = current <= 0 ? 0 : current - 1; break;
                case Keys.Down: next = current + 1; break;
                case Keys.Home: next = 0; break;
                case Keys.End: next = _rows.Count - 1; break;
                case Keys.PageUp: next = current - Math.Max(1, (Height - HeaderHeight) / RowHeight); break;
                case Keys.PageDown: next = current + Math.Max(1, (Height - HeaderHeight) / RowHeight); break;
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
                default: return;
            }
            next = Math.Max(0, Math.Min(_rows.Count - 1, next));
            while (next >= 0 && next < _rows.Count && _rows[next].IsGroupHeader) next += (e.KeyCode == Keys.Up ? -1 : 1);
            if (next < 0) next = 0;
            if (next >= _rows.Count) next = _rows.Count - 1;
            if (_rows[next].IsGroupHeader) return;
            if (e.Shift && _anchor >= 0)
            {
                int low = Math.Min(_anchor, next);
                int high = Math.Max(_anchor, next);
                for (int i = low; i <= high; i++)
                    if (!_rows[i].IsGroupHeader) _selected.Add(i);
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

        private void EnsureVisible(int index)
        {
            int top = _tops[index];
            int bottom = top + _heights[index];
            if (top < _offset) SetOffset(top);
            else if (bottom > _offset + ViewportHeight) SetOffset(bottom - ViewportHeight);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image image in _images.Values) image.Dispose();
                _images.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
