using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class LogoBadge : Control
    {
        public LogoBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(30, 30);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Sidebar);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(rect, 7))
            using (SolidBrush brush = new SolidBrush(Theme.Accent))
                e.Graphics.FillPath(brush, path);
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                using (Font font = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Point))
                using (SolidBrush brush = new SolidBrush(Theme.OnAccent))
                    e.Graphics.DrawString("G", font, brush, new RectangleF(0, -1, Width, Height), format);
            }
        }
    }
}
