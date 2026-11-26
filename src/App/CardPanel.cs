using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class CardPanel : Panel
    {
        private int _radius;
        private bool _drawBorder;
        private Color _cardColor;

        public int Radius
        {
            get { return _radius; }
            set { _radius = value; Invalidate(); }
        }

        public bool DrawBorder
        {
            get { return _drawBorder; }
            set { _drawBorder = value; Invalidate(); }
        }

        public Color CardColor
        {
            get { return _cardColor; }
            set { _cardColor = value; Invalidate(); }
        }

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            _radius = 10;
            _drawBorder = true;
            _cardColor = Theme.Surface;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Canvas);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width > 0 && rect.Height > 0)
            {
                Theme.FillRound(e.Graphics, rect, _radius, _cardColor);
                if (_drawBorder) Theme.DrawRound(e.Graphics, rect, _radius, Theme.Border, 1f);
            }
            base.OnPaint(e);
        }
    }
}
