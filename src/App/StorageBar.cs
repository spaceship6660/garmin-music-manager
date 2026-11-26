using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class StorageBar : Control
    {
        private ulong _capacity;
        private ulong _free;
        private long _music;
        private string _message = "等待手表";

        public StorageBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void SetData(ulong capacity, ulong free, long music)
        {
            _capacity = capacity;
            _free = free;
            _music = music;
            _message = null;
            Invalidate();
        }

        public void SetMessage(string message)
        {
            _message = message ?? "";
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent != null) e.Graphics.Clear(Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_capacity == 0)
            {
                DrawUnavailable(g);
                return;
            }

            long capacity = (long)Math.Min(_capacity, (ulong)long.MaxValue);
            long free = (long)Math.Min(_free, (ulong)capacity);
            long used = Math.Max(0, capacity - free);
            long music = Math.Max(0, Math.Min(_music, used));
            long other = Math.Max(0, used - music);

            int contentHeight = 30;
            int top = Math.Max(6, (Height - contentHeight) / 2);
            Rectangle bar = new Rectangle(0, top, Width - 8, 6);

            Theme.FillRound(g, bar, 3, Color.FromArgb(241, 241, 244));
            using (GraphicsPath clip = Theme.Round(bar, 3))
            {
                GraphicsState state = g.Save();
                g.SetClip(clip);
                int x = bar.Left;
                int musicWidth = (int)Math.Round((double)bar.Width * music / capacity);
                int otherWidth = (int)Math.Round((double)bar.Width * other / capacity);
                if (music > 0 && musicWidth < 2) musicWidth = 2;
                if (other > 0 && otherWidth < 2) otherWidth = 2;
                if (musicWidth > 0)
                {
                    using (SolidBrush brush = new SolidBrush(Theme.Accent))
                        g.FillRectangle(brush, bar.Left, bar.Top, musicWidth, bar.Height);
                    x += musicWidth;
                }
                if (otherWidth > 0)
                {
                    if (musicWidth > 0)
                    {
                        using (Pen gap = new Pen(Theme.Surface, 1f))
                            g.DrawLine(gap, x, bar.Top, x, bar.Bottom);
                    }
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(203, 203, 209)))
                        g.FillRectangle(brush, x, bar.Top, otherWidth, bar.Height);
                }
                g.Restore(state);
            }
            Theme.DrawRound(g, bar, 3, Theme.Border, 1f);

            int legendTop = bar.Bottom + 6;
            int left = 0;
            DrawLegend(g, ref left, legendTop, Theme.Accent, "音乐", Theme.Fg2, music, false);
            DrawLegend(g, ref left, legendTop, Color.FromArgb(203, 203, 209), "其他", Theme.Fg4, other, false);
            DrawLegend(g, ref left, legendTop, Color.FromArgb(226, 226, 231), "可用", Theme.Fg4, free, true);
        }

        private void DrawUnavailable(Graphics g)
        {
            int contentHeight = 30;
            int top = Math.Max(6, (Height - contentHeight) / 2);
            Rectangle bar = new Rectangle(0, top, Width - 8, 6);
            Theme.FillRound(g, bar, 3, Color.FromArgb(241, 241, 244));
            Theme.DrawRound(g, bar, 3, Theme.Border, 1f);

            string text;
            if (_free > 0)
                text = "可用 " + Theme.FormatBytes((long)_free) + " · 容量未知";
            else
                text = _message ?? "";
            if (text.Length == 0) return;
            TextRenderer.DrawText(g, text, Theme.Micro,
                new Rectangle(0, bar.Bottom + 6, Width - 8, 16), Theme.Fg4,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawLegend(Graphics g, ref int left, int top, Color dotColor,
            string label, Color labelColor, long bytes, bool outlineDot)
        {
            string value = Theme.FormatBytes(bytes);
            Size valueSize = TextRenderer.MeasureText(value, Theme.Micro);
            Size labelSize = TextRenderer.MeasureText(label, Theme.Micro);
            int itemWidth = 8 + 4 + labelSize.Width + 3 + valueSize.Width;
            if (left + itemWidth > Width - 8) return;

            using (SolidBrush brush = new SolidBrush(dotColor))
                g.FillEllipse(brush, left, top + 5, 6, 6);
            if (outlineDot)
            {
                using (Pen outline = new Pen(Theme.BorderStrong, 1f))
                    g.DrawEllipse(outline, left + 0.5f, top + 5.5f, 5, 5);
            }
            TextRenderer.DrawText(g, label, Theme.Micro,
                new Rectangle(left + 12, top, labelSize.Width, 16), Theme.Fg4,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, value, Theme.Micro,
                new Rectangle(left + 12 + labelSize.Width + 3, top, valueSize.Width, 16),
                labelColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPrefix);
            left += itemWidth + 12;
        }
    }
}
