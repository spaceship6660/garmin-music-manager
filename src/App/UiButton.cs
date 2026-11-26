using System;
using System.Drawing;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class UiButton : Control
    {
        private bool _hover;
        private bool _down;

        public bool Primary { get; set; }
        public bool Ghost { get; set; }
        public Color HoverColor { get; set; }

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.Body;
            ForeColor = Theme.Text;
            HoverColor = Theme.Hover;
            Height = 34;
            Width = 110;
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color back = Theme.PanelAlt;
            Color border = Theme.Border;
            Color text = ForeColor;
            if (!Enabled)
            {
                back = Theme.Panel;
                border = Theme.Border;
                text = Theme.Muted;
            }
            else if (Primary)
            {
                back = _down ? Theme.AccentDark : Theme.Accent;
                border = back;
                text = Theme.OnAccent;
            }
            else if (Ghost)
            {
                back = _hover ? HoverColor : Color.Transparent;
                border = _hover ? Theme.Border : Color.Transparent;
            }
            else if (_hover)
            {
                back = Theme.Hover;
                border = Theme.Border;
            }

            if (back != Color.Transparent) Theme.FillRound(e.Graphics, rect, 8, back);
            if (border != Color.Transparent) Theme.DrawRound(e.Graphics, rect, 8, border, 1f);
            string label = string.IsNullOrEmpty(Text) ? "" : Text;
            TextRenderer.DrawText(e.Graphics, label, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
