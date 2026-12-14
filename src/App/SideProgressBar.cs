using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    // 侧栏用细进度条。已知总量时显示已读比例，未知总量时显示往返滑块。
    internal sealed class SideProgressBar : Control
    {
        private int _value;
        private int _maximum = 100;
        private bool _indeterminate;
        private int _offset;
        private readonly Timer _timer;

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(1, value); Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set { _value = Math.Max(0, Math.Min(_maximum, value)); Invalidate(); }
        }

        public double Ratio
        {
            get { return (double)_value / Math.Max(1, _maximum); }
        }

        public bool Indeterminate
        {
            get { return _indeterminate; }
            set
            {
                if (_indeterminate == value) return;
                _indeterminate = value;
                if (value) _timer.Start();
                else _timer.Stop();
                Invalidate();
            }
        }

        public SideProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Height = 5;
            Width = 176;
            _timer = new Timer();
            _timer.Interval = 33;
            _timer.Tick += delegate
            {
                _offset = (_offset + 7) % Math.Max(1, Width + Width / 2);
                Invalidate();
            };
        }

        // 已有总量估算：从 0 开始按比例填充。
        public void Begin(int maximum)
        {
            _maximum = Math.Max(1, maximum);
            _value = 0;
            Indeterminate = false;
            Visible = true;
        }

        // 没有总量估算（首次读取）：只显示往返滑块。
        public void BeginIndeterminate()
        {
            _value = 0;
            _maximum = 100;
            Indeterminate = true;
            Visible = true;
        }

        public void Stop()
        {
            Indeterminate = false;
            _value = 0;
            Visible = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent != null) e.Graphics.Clear(Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(0, 0, Width, Height);
            Theme.FillRound(g, track, Height / 2, Theme.BorderSoft);
            GraphicsState state = g.Save();
            using (GraphicsPath clip = Theme.Round(track, Height / 2))
            {
                g.SetClip(clip);
                using (SolidBrush brush = new SolidBrush(Theme.Accent))
                {
                    if (_indeterminate)
                    {
                        int seg = Math.Max(36, Width / 3);
                        g.FillRectangle(brush, _offset - seg, 0, seg, Height);
                    }
                    else
                    {
                        int fill = (int)((double)Width * _value / Math.Max(1, _maximum));
                        if (fill > 0) g.FillRectangle(brush, 0, 0, Math.Max(2, fill), Height);
                    }
                }
                g.Restore(state);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
