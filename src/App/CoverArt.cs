using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    internal static class CoverArt
    {
        private static readonly Font LetterFont =
            new Font("Microsoft YaHei UI", 56f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Color PlaceholderBackground = Color.FromArgb(244, 244, 245);
        private static readonly Color LetterColor = Color.FromArgb(201, 201, 208);

        public static void Draw(Graphics g, Rectangle bounds, string label, int radius, bool topOnly)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (GraphicsPath path = topOnly ? Theme.RoundTop(bounds, radius) : Theme.Round(bounds, radius))
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                DrawPlaceholder(g, bounds, label);
                g.Restore(state);
            }
        }

        public static void DrawPlaceholder(Graphics g, Rectangle bounds, string label)
        {
            using (SolidBrush background = new SolidBrush(PlaceholderBackground))
                g.FillRectangle(background, bounds);

            if (string.IsNullOrEmpty(label))
            {
                DrawVinyl(g, bounds);
                return;
            }

            float scale = Math.Min(bounds.Width, bounds.Height) / 184f;
            GraphicsState state = g.Save();
            g.TranslateTransform(bounds.Left + bounds.Width / 2f, bounds.Top + bounds.Height / 2f);
            g.ScaleTransform(scale, scale);
            using (StringFormat format = new StringFormat())
            using (SolidBrush brush = new SolidBrush(LetterColor))
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString(label, LetterFont, brush, new RectangleF(-92, -92, 184, 184), format);
            }
            g.Restore(state);
        }

        private static void DrawVinyl(Graphics g, Rectangle bounds)
        {
            int size = Math.Min(bounds.Width, bounds.Height);
            int cx = bounds.Left + bounds.Width / 2;
            int cy = bounds.Top + bounds.Height / 2;
            int outer = (int)(size * 0.28);
            int inner = (int)(size * 0.185);
            using (SolidBrush disc = new SolidBrush(Color.FromArgb(232, 232, 235)))
                g.FillEllipse(disc, cx - outer, cy - outer, outer * 2, outer * 2);
            using (SolidBrush label = new SolidBrush(Color.FromArgb(247, 247, 248)))
                g.FillEllipse(label, cx - inner, cy - inner, inner * 2, inner * 2);
            using (SolidBrush hole = new SolidBrush(Color.FromArgb(209, 209, 214)))
                g.FillEllipse(hole, cx - 3, cy - 3, 6, 6);

            float unit = size / 14f;
            float penWidth = Math.Max(1f, size / 90f);
            using (Pen pen = new Pen(Color.FromArgb(161, 161, 170), penWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, cx - unit * 2.1f, cy + unit * 0.7f, unit * 1.7f, unit * 1.3f);
                g.DrawLine(pen, cx - unit * 0.45f, cy + unit * 1.25f, cx - unit * 0.45f, cy - unit * 1.9f);
                g.DrawLine(pen, cx - unit * 0.45f, cy - unit * 1.9f, cx + unit * 1.5f, cy - unit * 1.35f);
            }
        }

        public static void DrawBadge(Graphics g, Point location, string text, Color foreground)
        {
            if (string.IsNullOrEmpty(text)) return;
            Size size = TextRenderer.MeasureText(text, Theme.Micro);
            Rectangle pill = new Rectangle(location.X, location.Y, size.Width + 12, 18);
            Theme.FillRound(g, pill, 9, Theme.Surface);
            Theme.DrawRound(g, pill, 9, Theme.Border, 1f);
            TextRenderer.DrawText(g, text, Theme.Micro,
                new Rectangle(pill.Left, pill.Top, pill.Width, pill.Height), foreground,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPrefix);
        }
    }
}
