using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class BusyDialog : AppForm
    {
        private readonly Label _stage;
        private readonly Label _detail;
        private readonly BusyBar _bar;
        private readonly DateTime _started = DateTime.Now;
        private DateTime _stageStarted = DateTime.Now;
        private bool _finish;
        private bool _cancelRequested;
        private readonly bool _allowCancel;
        private readonly Timer _tick;
        private UiButton _cancelButton;
        private int _lastTotal = -1;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public BusyDialog(string title, string note) : this(title, note, false) { }

        public BusyDialog(string title, string note, bool allowCancel)
        {
            _allowCancel = allowCancel;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, allowCancel ? 330 : 292);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Padding = new Padding(2);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Surface;
            top.MouseDown += DragWindow;
            top.Resize += delegate { Theme.ClipRoundTop(top, 10); };
            Controls.Add(top);

            Label kind = new Label();
            kind.Text = title;
            kind.Font = Theme.Title;
            kind.ForeColor = Theme.Text;
            kind.AutoSize = true;
            kind.BackColor = Theme.Surface;
            kind.Location = new Point(28, 22);
            kind.MouseDown += DragWindow;
            top.Controls.Add(kind);

            Label warning = new Label();
            warning.Text = string.IsNullOrEmpty(note) ? "请勿操作其他文件或拔出手表" : note;
            warning.Font = Theme.Small;
            warning.ForeColor = Theme.Amber;
            warning.AutoSize = true;
            warning.BackColor = Theme.Surface;
            warning.Location = new Point(28, 70);
            Controls.Add(warning);

            _stage = new Label();
            _stage.Text = "正在准备…";
            _stage.Font = Theme.Body;
            _stage.ForeColor = Theme.Fg2;
            _stage.AutoSize = false;
            _stage.BackColor = Theme.Surface;
            _stage.Location = new Point(28, 108);
            _stage.Size = new Size(464, 24);
            Controls.Add(_stage);

            _detail = new Label();
            _detail.Text = "请稍候";
            _detail.Font = Theme.Small;
            _detail.ForeColor = Theme.Fg4;
            _detail.AutoSize = false;
            _detail.BackColor = Theme.Surface;
            _detail.Location = new Point(28, 136);
            _detail.Size = new Size(464, 20);
            Controls.Add(_detail);

            _bar = new BusyBar();
            _bar.Location = new Point(28, 172);
            _bar.Size = new Size(464, 8);
            Controls.Add(_bar);

            Label footer = new Label();
            footer.Text = allowCancel
                ? "可随时取消本次读取；请勿拔出手表。"
                : "完成前此窗口不会关闭；请勿拔出手表。";
            footer.Font = Theme.Micro;
            footer.ForeColor = Theme.Fg4;
            footer.AutoSize = false;
            footer.BackColor = Theme.Surface;
            footer.Location = new Point(28, 240);
            footer.Size = new Size(380, 18);
            Controls.Add(footer);

            if (allowCancel)
            {
                _cancelButton = new UiButton();
                _cancelButton.Text = "取消";
                _cancelButton.Ghost = true;
                _cancelButton.Width = 72;
                _cancelButton.Height = 30;
                _cancelButton.Font = Theme.Small;
                _cancelButton.ForeColor = Theme.Fg2;
                _cancelButton.HoverColor = Theme.Selection;
                _cancelButton.Location = new Point(420, 244);
                _cancelButton.Click += delegate { RequestCancel(); };
                Controls.Add(_cancelButton);
            }

            _tick = new Timer();
            _tick.Interval = 1000;
            _tick.Tick += delegate
            {
                if (_finish || _lastTotal > 0) return;
                double elapsed = (DateTime.Now - _started).TotalSeconds;
                string suffix = _allowCancel && elapsed >= 60
                    ? " · 设备响应较慢，可取消"
                    : " · 预计剩余 计算中…";
                _detail.Text = "已用 " + FormatSeconds(elapsed) + suffix;
            };

            Paint += delegate(object sender, PaintEventArgs e)
            {
                Theme.DrawDialogFrame(e.Graphics, Width, Height, 12);
            };
            Load += delegate
            {
                if (Width > 0 && Height > 0)
                {
                    using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                        Region = new Region(path);
                }
                _tick.Start();
                Focus();
            };
            FormClosed += delegate { _tick.Stop(); };
            Resize += delegate
            {
                if (Width > 0 && Height > 0)
                {
                    using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                        Region = new Region(path);
                }
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!_finish) e.Cancel = true;
            };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true;
                if (_allowCancel) RequestCancel();
            };
        }

        private void RequestCancel()
        {
            if (_cancelRequested) return;
            _cancelRequested = true;
            if (_cancelButton != null)
            {
                _cancelButton.Enabled = false;
                _cancelButton.Text = "正在取消…";
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _tick != null) _tick.Dispose();
            base.Dispose(disposing);
        }

        public bool CancelRequested
        {
            get { return _cancelRequested; }
        }

        public void Report(string stage, int current, int total)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string, int, int>(Report), stage, current, total); }
                catch (InvalidOperationException) { }
                return;
            }
            if (string.IsNullOrEmpty(stage)) stage = "正在处理…";
            _stage.Text = stage;
            if (total != _lastTotal)
            {
                _lastTotal = total;
                _stageStarted = DateTime.Now;
            }
            if (total > 0)
            {
                _bar.Indeterminate = false;
                _bar.Maximum = total;
                _bar.Value = Math.Max(0, Math.Min(current, total));
                int percent = (int)(100.0 * Math.Min(current, total) / total);
                string eta;
                if (current <= 0) eta = "计算中…";
                else
                {
                    double seconds = (DateTime.Now - _stageStarted).TotalSeconds / current * (total - current);
                    eta = seconds <= 0 ? "0 秒" : FormatSeconds(seconds);
                }
                _detail.Text = current + " / " + total + " · " + percent + "% · 预计剩余 " + eta;
            }
            else
            {
                _bar.Indeterminate = true;
                double elapsed = (DateTime.Now - _started).TotalSeconds;
                _detail.Text = "已用 " + FormatSeconds(elapsed) + " · 预计剩余 计算中…";
            }
        }

        public void Finish()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(Finish)); }
                catch (InvalidOperationException) { }
                return;
            }
            _finish = true;
            _tick.Stop();
            _bar.Indeterminate = false;
            _bar.Value = _bar.Maximum;
            Close();
        }

        private static string FormatSeconds(double seconds)
        {
            if (seconds < 1) return "0 秒";
            TimeSpan span = TimeSpan.FromSeconds(Math.Ceiling(seconds));
            if (span.TotalHours >= 1)
                return string.Format("{0}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds);
            return string.Format("{0}:{1:00}", span.Minutes, span.Seconds);
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private sealed class BusyBar : Control
        {
            private bool _indeterminate;
            private int _value;
            private int _maximum = 100;
            private int _offset;
            private readonly Timer _timer;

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

            public BusyBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Surface;
                _timer = new Timer();
                _timer.Interval = 30;
                _timer.Tick += delegate
                {
                    _offset = (_offset + 6) % Math.Max(1, Width + Width / 3);
                    Invalidate();
                };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle track = new Rectangle(0, 0, Width, Height);
                Theme.FillRound(g, track, Height / 2, Color.FromArgb(241, 241, 244));
                GraphicsState state = g.Save();
                using (GraphicsPath clip = Theme.Round(track, Height / 2))
                {
                    g.SetClip(clip);
                    if (_indeterminate)
                    {
                        int seg = Math.Max(48, Width / 4);
                        int left = _offset - seg;
                        using (SolidBrush brush = new SolidBrush(Theme.Accent))
                            g.FillRectangle(brush, left, 0, seg, Height);
                    }
                    else
                    {
                        int fill = (int)((double)Width * _value / _maximum);
                        using (SolidBrush brush = new SolidBrush(Theme.Accent))
                            g.FillRectangle(brush, 0, 0, fill, Height);
                    }
                    g.Restore(state);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _timer.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
