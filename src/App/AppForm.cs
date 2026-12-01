using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public class AppForm : Form
    {
        private Control _backdrop;
        private Bitmap _backdropImage;

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ShowBackdrop();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            HideBackdrop();
            base.OnFormClosed(e);
        }

        private void ShowBackdrop()
        {
            Form owner = Owner as Form;
            if (owner == null || owner.IsDisposed) return;
            Size size = owner.ClientSize;
            if (size.Width <= 0 || size.Height <= 0) return;
            try
            {
                Bitmap shot = CaptureOwner(owner);
                Bitmap blurred = Blur(shot);
                shot.Dispose();
                BackdropControl overlay = new BackdropControl();
                overlay.Snapshot = blurred;
                overlay.Bounds = new Rectangle(0, 0, size.Width, size.Height);
                overlay.Anchor = AnchorStyles.Top | AnchorStyles.Bottom
                    | AnchorStyles.Left | AnchorStyles.Right;
                owner.Controls.Add(overlay);
                overlay.BringToFront();
                _backdrop = overlay;
                _backdropImage = blurred;
            }
            catch { }
        }

        private void HideBackdrop()
        {
            Control overlay = _backdrop;
            _backdrop = null;
            if (overlay != null)
            {
                try
                {
                    if (overlay.Parent != null) overlay.Parent.Controls.Remove(overlay);
                }
                catch { }
                overlay.Dispose();
            }
            if (_backdropImage != null)
            {
                _backdropImage.Dispose();
                _backdropImage = null;
            }
        }

        private static Bitmap CaptureOwner(Form owner)
        {
            Size size = owner.ClientSize;
            Bitmap bitmap = new Bitmap(size.Width, size.Height,
                PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(bitmap))
                graphics.Clear(Theme.Canvas);
            bool captured = false;
            try
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    try { captured = PrintWindow(owner.Handle, hdc, 2); }
                    finally { graphics.ReleaseHdc(hdc); }
                }
            }
            catch { captured = false; }
            if (!captured)
            {
                try { owner.DrawToBitmap(bitmap, new Rectangle(0, 0, size.Width, size.Height)); }
                catch { }
            }
            return bitmap;
        }

        private static Bitmap Blur(Bitmap source)
        {
            int factor = 8;
            int smallWidth = Math.Max(1, source.Width / factor);
            int smallHeight = Math.Max(1, source.Height / factor);
            Bitmap result = new Bitmap(source.Width, source.Height,
                PixelFormat.Format32bppArgb);
            using (Bitmap small = new Bitmap(smallWidth, smallHeight,
                PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(small))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, smallWidth, smallHeight));
                }
                using (Graphics graphics = Graphics.FromImage(result))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(small, new Rectangle(0, 0, source.Width, source.Height));
                }
            }
            return result;
        }

        private sealed class BackdropControl : Control
        {
            public Image Snapshot;

            public BackdropControl()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Canvas;
                TabStop = false;
                Cursor = Cursors.Default;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Snapshot != null)
                {
                    e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    e.Graphics.DrawImage(Snapshot, ClientRectangle);
                }
                using (SolidBrush dim = new SolidBrush(Color.FromArgb(112, 0, 0, 0)))
                    e.Graphics.FillRectangle(dim, ClientRectangle);
            }
        }
    }
}
