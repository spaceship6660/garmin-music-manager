using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class WindowButton : Control
    {
        public enum GlyphKind { Minimize, Maximize, Close }

        private bool _hover;
        private bool _down;

        public GlyphKind Glyph { get; set; }
        public bool DangerHover { get; set; }

        public WindowButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(46, 34);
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
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _down = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool danger = DangerHover && _hover;
            Color glyphColor = danger ? Theme.OnAccent : (_hover || _down ? Theme.Text : Theme.Fg2);
            Color back = danger ? Theme.Danger : (_hover ? Theme.Selection : Color.Transparent);
            if (back != Color.Transparent)
                Theme.FillRound(g, new Rectangle(0, 0, Width - 1, Height - 1), 6, back);

            float cx = Width / 2f;
            float cy = Height / 2f;
            float half = 6f;
            using (Pen pen = new Pen(glyphColor, 1.5f))
            {
                if (Glyph == GlyphKind.Minimize)
                {
                    g.DrawLine(pen, cx - half, cy + 0.5f, cx + half, cy + 0.5f);
                }
                else if (Glyph == GlyphKind.Maximize)
                {
                    float side = 11f;
                    float x = (float)Math.Round(cx - side / 2f);
                    float y = (float)Math.Round(cy - side / 2f);
                    g.DrawRectangle(pen, x, y, side, side);
                }
                else
                {
                    g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                    g.DrawLine(pen, cx - half, cy + half, cx + half, cy - half);
                }
            }
        }
    }
}