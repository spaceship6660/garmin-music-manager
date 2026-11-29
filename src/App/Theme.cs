using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GarminMusicManager.App
{
    internal static class Theme
    {
        public static readonly Color Canvas = Color.FromArgb(244, 244, 245);
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color Subtle = Color.FromArgb(250, 250, 250);

        public static readonly Color Bg = Canvas;
        public static readonly Color Sidebar = Surface;
        public static readonly Color Panel = Surface;
        public static readonly Color PanelAlt = Subtle;
        public static readonly Color Hover = Color.FromArgb(247, 247, 248);
        public static readonly Color Selection = Color.FromArgb(244, 244, 245);

        public static readonly Color Border = Color.FromArgb(233, 233, 236);
        public static readonly Color BorderSoft = Color.FromArgb(240, 240, 242);
        public static readonly Color BorderStrong = Color.FromArgb(212, 212, 216);
        public static readonly Color WindowBorder = Color.FromArgb(148, 148, 158);

        public const int WindowCornerRadius = 10;

        public static readonly Color Text = Color.FromArgb(24, 24, 27);
        public static readonly Color Fg2 = Color.FromArgb(82, 82, 91);
        public static readonly Color Fg3 = Color.FromArgb(113, 113, 122);
        public static readonly Color Fg4 = Color.FromArgb(161, 161, 170);
        public static readonly Color Muted = Fg3;
        public static readonly Color MutedLight = Fg4;

        public static readonly Color Accent = Color.FromArgb(192, 15, 40);
        public static readonly Color AccentDark = Color.FromArgb(161, 13, 34);
        public static readonly Color AccentSoft = Color.FromArgb(252, 243, 244);
        public static readonly Color AccentBorder = Color.FromArgb(241, 194, 201);
        public static readonly Color OnAccent = Color.FromArgb(255, 255, 255);

        public static readonly Color Blue = Color.FromArgb(37, 99, 235);
        public static readonly Color Green = Color.FromArgb(22, 163, 74);
        public static readonly Color Amber = Color.FromArgb(217, 119, 6);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);

        public static readonly Font Body = new Font("Microsoft YaHei UI", 10.5f);
        public static readonly Font BodyBold = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font Small = new Font("Microsoft YaHei UI", 9f);
        public static readonly Font SmallBold = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        public static readonly Font Micro = new Font("Microsoft YaHei UI", 8.25f);
        public static readonly Font MicroBold = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Bold);
        public static readonly Font Title = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
        public static readonly Font Heading = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold);

        public static GraphicsPath Round(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            int d = radius * 2;
            path.AddArc(rect.Left, rect.Top, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Top, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.Left, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundTop(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            int d = radius * 2;
            path.AddArc(rect.Left, rect.Top, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Top, d, d, 270f, 90f);
            path.AddLine(rect.Right, rect.Top + radius, rect.Right, rect.Bottom);
            path.AddLine(rect.Right, rect.Bottom, rect.Left, rect.Bottom);
            path.AddLine(rect.Left, rect.Bottom, rect.Left, rect.Top + radius);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundBottom(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            int d = radius * 2;
            path.AddLine(rect.Left, rect.Top, rect.Right, rect.Top);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.Left, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle rect, int radius, Color color)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void DrawDialogFrame(Graphics g, int width, int height, int radius)
        {
            if (width < 4 || height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath outer = Round(new Rectangle(0, 0, width, height), radius))
            using (SolidBrush border = new SolidBrush(WindowBorder))
                g.FillPath(border, outer);
            using (GraphicsPath inner = Round(
                new Rectangle(2, 2, width - 4, height - 4), Math.Max(1, radius - 2)))
            using (SolidBrush fill = new SolidBrush(Surface))
                g.FillPath(fill, inner);
        }

        public static void ClipRoundTop(System.Windows.Forms.Control control, int radius)
        {
            if (control == null || control.Width <= 0 || control.Height <= 0) return;
            System.Drawing.Region previous = control.Region;
            using (GraphicsPath path = RoundTop(control.ClientRectangle, radius))
                control.Region = new System.Drawing.Region(path);
            if (previous != null) previous.Dispose();
        }

        public static void DrawRound(Graphics g, Rectangle rect, int radius, Color color, float width)
        {
            using (GraphicsPath path = Round(rect, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L)
                return string.Format("{0:0.0} GB", bytes / (1024.0 * 1024.0 * 1024.0));
            if (bytes >= 1024L * 1024L)
                return string.Format("{0:0.0} MB", bytes / (1024.0 * 1024.0));
            if (bytes >= 1024L)
                return string.Format("{0:0} KB", bytes / 1024.0);
            return string.Format("{0} B", bytes);
        }

        public static string FormatDuration(long ticks)
        {
            if (ticks <= 0) return "--:--";
            TimeSpan ts = TimeSpan.FromTicks(ticks);
            if (ts.TotalHours >= 1)
                return string.Format("{0}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            return string.Format("{0}:{1:00}", ts.Minutes, ts.Seconds);
        }
    }
}
