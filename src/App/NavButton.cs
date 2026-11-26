using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public enum NavIcon
    {
        None,
        Tracks,
        Playlists,
        Duplicates,
        Orphans
    }

    public sealed class NavButton : Control
    {
        private bool _hover;
        private bool _selected;

        private string _title;
        private string _badge;
        private NavIcon _icon;

        public string Title
        {
            get { return _title; }
            set { _title = value ?? ""; Invalidate(); }
        }

        public string Badge
        {
            get { return _badge; }
            set { _badge = value ?? ""; Invalidate(); }
        }

        public NavIcon Icon
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            Font = Theme.Body;
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
            Height = 38;
            Width = 192;
            Cursor = Cursors.Hand;
            Title = "";
            Badge = "";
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

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent != null) e.Graphics.Clear(Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            if (_selected)
                Theme.FillRound(e.Graphics, rect, 8, Theme.Selection);
            else if (_hover)
                Theme.FillRound(e.Graphics, rect, 8, Theme.Hover);

            if (_selected)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(brush, 0, 11, 3, Height - 22);
            }

            Color iconColor = _selected ? Theme.Text : Theme.Fg3;
            Color textColor = _selected ? Theme.Text : Theme.Fg3;
            if (_hover && !_selected) textColor = Theme.Fg2;

            if (Icon != NavIcon.None)
                DrawIcon(e.Graphics, new Rectangle(14, (Height - 16) / 2, 16, 16), iconColor, Icon);

            int textLeft = Icon == NavIcon.None ? 14 : 40;
            int badgeWidth = Badge.Length == 0 ? 0 : TextRenderer.MeasureText(Badge, Theme.Micro).Width + 14;
            int textRight = Width - 12 - badgeWidth;
            TextRenderer.DrawText(e.Graphics, Title, _selected ? Theme.BodyBold : Theme.Body,
                new Rectangle(textLeft, 0, Math.Max(0, textRight - textLeft), Height), textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (Badge.Length > 0)
            {
                Rectangle pill = new Rectangle(Width - 12 - badgeWidth, (Height - 18) / 2, badgeWidth, 18);
                Theme.FillRound(e.Graphics, pill, 9, _selected ? Theme.Surface : Theme.Selection);
                TextRenderer.DrawText(e.Graphics, Badge, Theme.Micro,
                    new Rectangle(pill.Left, pill.Top, pill.Width, pill.Height), Theme.Fg4,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPrefix);
            }
        }

        private static void DrawIcon(Graphics g, Rectangle r, Color color, NavIcon icon)
        {
            using (Pen pen = new Pen(color, 1.5f))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (icon)
                {
                    case NavIcon.Tracks:
                        g.FillEllipse(brush, r.Left + 1, r.Top + 9, 6, 6);
                        g.DrawLine(pen, r.Left + 6.5f, r.Top + 11.5f, r.Left + 6.5f, r.Top + 3f);
                        g.DrawLine(pen, r.Left + 6.5f, r.Top + 3f, r.Left + 13f, r.Top + 4.8f);
                        break;
                    case NavIcon.Playlists:
                        for (int i = 0; i < 3; i++)
                        {
                            int y = r.Top + 4 + i * 4;
                            g.FillEllipse(brush, r.Left + 1, y - 1, 2.5f, 2.5f);
                            g.DrawLine(pen, r.Left + 6, y, r.Right - 1, y);
                        }
                        break;
                    case NavIcon.Duplicates:
                        using (GraphicsPath p1 = Theme.Round(new Rectangle(r.Left + 1, r.Top + 4, 9, 9), 2))
                        using (GraphicsPath p2 = Theme.Round(new Rectangle(r.Left + 6, r.Top + 1, 9, 9), 2))
                        {
                            g.DrawPath(pen, p1);
                            g.DrawPath(pen, p2);
                        }
                        break;
                    case NavIcon.Orphans:
                        for (int i = 0; i < 3; i++)
                        {
                            int y = r.Top + 4 + i * 4;
                            g.FillEllipse(brush, r.Left + 1, y - 1, 2.5f, 2.5f);
                            g.DrawLine(pen, r.Left + 6, y, r.Right - 2, y);
                        }
                        g.DrawLine(pen, r.Left + 3, r.Top + 13, r.Right - 3, r.Top + 3);
                        break;
                }
            }
        }
    }
}
