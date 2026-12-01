using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public class AppForm : Form
    {
        private static readonly Dictionary<Form, BackdropState> Backdrops =
            new Dictionary<Form, BackdropState>();

        private Form _backdropOwner;
        private bool _backdropHeld;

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
            if (owner == null || owner.IsDisposed || !owner.IsHandleCreated) return;
            BackdropState state;
            if (Backdrops.TryGetValue(owner, out state)
                && state.Overlay != null && !state.Overlay.IsDisposed
                && state.Overlay.Parent == owner)
            {
                state.Count++;
            }
            else
            {
                if (state != null)
                {
                    RemoveOverlay(owner, state);
                    Backdrops.Remove(owner);
                }
                RemoveStaleOverlays(owner);
                Size size = owner.ClientSize;
                if (size.Width <= 0 || size.Height <= 0) return;
                try
                {
                    owner.Invalidate(true);
                    owner.Update();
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
                    state = new BackdropState();
                    state.Overlay = overlay;
                    state.Image = blurred;
                    state.Count = 1;
                    Backdrops[owner] = state;
                }
                catch { return; }
            }
            _backdropOwner = owner;
            _backdropHeld = true;
        }

        private void HideBackdrop()
        {
            if (!_backdropHeld || _backdropOwner == null) return;
            Form owner = _backdropOwner;
            _backdropHeld = false;
            _backdropOwner = null;
            BackdropState state;
            if (!Backdrops.TryGetValue(owner, out state)) return;
            state.Count--;
            if (state.Count > 0) return;
            Backdrops.Remove(owner);
            RemoveOverlay(owner, state);
            if (owner.IsDisposed) return;
            try
            {
                owner.Invalidate(true);
                owner.Update();
            }
            catch { }
        }

        private static void RemoveOverlay(Form owner, BackdropState state)
        {
            BackdropControl overlay = state.Overlay;
            if (overlay != null)
            {
                try
                {
                    if (overlay.Parent != null) overlay.Parent.Controls.Remove(overlay);
                }
                catch { }
                overlay.Dispose();
            }
            if (state.Image != null)
            {
                state.Image.Dispose();
                state.Image = null;
            }
        }

        private static void RemoveStaleOverlays(Form owner)
        {
            List<Control> stale = new List<Control>();
            foreach (Control control in owner.Controls)
                if (control is BackdropControl) stale.Add(control);
            foreach (Control control in stale)
            {
                owner.Controls.Remove(control);
                control.Dispose();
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

        private sealed class BackdropState
        {
            public BackdropControl Overlay;
            public Bitmap Image;
            public int Count;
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
