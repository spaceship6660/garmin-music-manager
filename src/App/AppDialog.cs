using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public static class AppDialog
    {
        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            using (MessageDialog dialog = new MessageDialog(text ?? "", caption ?? "",
                buttons, icon, defaultButton))
            {
                return owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            }
        }

        private sealed class MessageDialog : AppForm
        {
            private const int DialogWidth = 560;
            private const int Pad = 24;
            private const int IconSize = 38;
            private const int TitleBarHeight = 52;
            private const int BodyTop = 74;
            private const int ButtonHeight = 32;
            private const int BottomPad = 20;
            private const int MaxBodyHeight = 320;

            private readonly MessageBoxButtons _buttons;
            private readonly MessageBoxDefaultButton _defaultButton;
            private DialogButton _enterButton;

            [DllImport("user32.dll")]
            private static extern bool ReleaseCapture();

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

            public MessageDialog(string text, string caption, MessageBoxButtons buttons,
                MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
            {
                text = NormalizeNewlines(text);
                _buttons = buttons;
                _defaultButton = defaultButton;
                Text = caption;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                AutoScaleMode = AutoScaleMode.None;
                DoubleBuffered = true;
                KeyPreview = true;
                Padding = new Padding(2);
                BackColor = Theme.Surface;
                ForeColor = Theme.Text;
                Font = Theme.Body;

                int textLeft = icon == MessageBoxIcon.None ? Pad : Pad + IconSize + 16;
                int textWidth = DialogWidth - textLeft - Pad;
                Size measured = TextRenderer.MeasureText(text, Theme.Body,
                    new Size(textWidth, 10000),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl
                    | TextFormatFlags.NoPrefix);
                int bodyHeight = Math.Max(34, measured.Height + 12);
                bool scroll = bodyHeight > MaxBodyHeight;
                if (scroll) bodyHeight = MaxBodyHeight;
                int buttonsTop = BodyTop + bodyHeight + 22;
                ClientSize = new Size(DialogWidth, buttonsTop + ButtonHeight + BottomPad);

                Controls.Add(BuildTitleBar(caption));

                if (icon != MessageBoxIcon.None)
                {
                    IconBadge badge = new IconBadge();
                    badge.Kind = icon;
                    badge.Location = new Point(Pad, BodyTop + 2);
                    badge.Size = new Size(IconSize, IconSize);
                    Controls.Add(badge);
                }

                TextBox body = new TextBox();
                body.Multiline = true;
                body.ReadOnly = true;
                body.WordWrap = true;
                body.BorderStyle = BorderStyle.None;
                body.BackColor = Theme.Surface;
                body.ForeColor = Theme.Text;
                body.Font = Theme.Body;
                body.Text = text;
                body.TabStop = false;
                body.ScrollBars = scroll ? ScrollBars.Vertical : ScrollBars.None;
                body.Location = new Point(textLeft, BodyTop);
                body.Size = new Size(textWidth, bodyHeight);
                body.Select(0, 0);
                Controls.Add(body);

                BuildButtons(buttonsTop);

                Load += delegate
                {
                    UpdateRegion();
                    body.Select(0, 0);
                };
                Resize += delegate { UpdateRegion(); };
                KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape)
                    {
                        CloseWith(EscapeResult());
                        e.Handled = true;
                    }
                    else if (e.KeyCode == Keys.Enter)
                    {
                        if (_enterButton != null) CloseWith(ResultOf(_enterButton));
                        e.Handled = true;
                    }
                    else if (HasButton(MessageBoxButtons.YesNo)
                        || HasButton(MessageBoxButtons.YesNoCancel))
                    {
                        if (e.KeyCode == Keys.Y) { CloseWith(DialogResult.Yes); e.Handled = true; }
                        else if (e.KeyCode == Keys.N) { CloseWith(DialogResult.No); e.Handled = true; }
                    }
                };
                FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (DialogResult == DialogResult.None) DialogResult = EscapeResult();
                };
                Paint += delegate(object sender, PaintEventArgs e)
                {
                    Theme.DrawDialogFrame(e.Graphics, Width, Height, 12);
                };
            }

            private Panel BuildTitleBar(string caption)
            {
                Panel top = new Panel();
                top.Dock = DockStyle.Top;
                top.Height = TitleBarHeight;
                top.BackColor = Theme.Surface;
                top.MouseDown += DragWindow;
                top.Resize += delegate { Theme.ClipRoundTop(top, 10); };

                Label label = new Label();
                label.Text = caption;
                label.Font = Theme.SmallBold;
                label.ForeColor = Theme.Fg4;
                label.AutoSize = false;
                label.AutoEllipsis = true;
                label.BackColor = Theme.Surface;
                label.Location = new Point(24, 18);
                label.Size = new Size(DialogWidth - 100, 20);
                label.MouseDown += DragWindow;
                top.Controls.Add(label);

                UiButton close = new UiButton();
                close.Text = "×";
                close.Width = 36;
                close.Height = 30;
                close.Ghost = true;
                close.ForeColor = Theme.Fg3;
                close.HoverColor = Theme.AccentSoft;
                close.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
                close.Location = new Point(DialogWidth - 48, 11);
                close.Click += delegate { CloseWith(EscapeResult()); };
                top.Controls.Add(close);
                top.Resize += delegate
                {
                    close.Location = new Point(top.Width - 48, 11);
                };

                Panel line = new Panel();
                line.Dock = DockStyle.Bottom;
                line.Height = 1;
                line.BackColor = Theme.Border;
                top.Controls.Add(line);
                return top;
            }

            private void BuildButtons(int top)
            {
                List<DialogButton> buttons = new List<DialogButton>();
                if (_buttons == MessageBoxButtons.YesNo || _buttons == MessageBoxButtons.YesNoCancel)
                {
                    buttons.Add(MakeButton("是", DialogResult.Yes,
                        _defaultButton == MessageBoxDefaultButton.Button1, true));
                    buttons.Add(MakeButton("否", DialogResult.No,
                        _defaultButton == MessageBoxDefaultButton.Button2, false));
                }
                if (_buttons == MessageBoxButtons.OK || _buttons == MessageBoxButtons.OKCancel)
                    buttons.Add(MakeButton("确定", DialogResult.OK, true, false));
                if (_buttons == MessageBoxButtons.OKCancel
                    || _buttons == MessageBoxButtons.YesNoCancel)
                    buttons.Add(MakeButton("取消", DialogResult.Cancel, false, false));

                int total = 0;
                foreach (DialogButton button in buttons) total += button.Control.Width;
                total += (buttons.Count - 1) * 8;
                int x = ClientSize.Width - Pad - total;
                foreach (DialogButton button in buttons)
                {
                    button.Control.Location = new Point(x, top);
                    Controls.Add(button.Control);
                    x += button.Control.Width + 8;
                }

                DialogButton enter = FindEnterButton(buttons);
                if (enter != null) _enterButton = enter;
            }

            private DialogButton FindEnterButton(IList<DialogButton> buttons)
            {
                DialogResult wanted;
                if (_buttons == MessageBoxButtons.YesNo || _buttons == MessageBoxButtons.YesNoCancel)
                    wanted = _defaultButton == MessageBoxDefaultButton.Button1
                        ? DialogResult.Yes
                        : (_defaultButton == MessageBoxDefaultButton.Button2
                            ? DialogResult.No : DialogResult.Cancel);
                else if (_buttons == MessageBoxButtons.OKCancel)
                    wanted = _defaultButton == MessageBoxDefaultButton.Button2
                        ? DialogResult.Cancel : DialogResult.OK;
                else
                    wanted = DialogResult.OK;
                foreach (DialogButton button in buttons)
                    if (button.Result == wanted) return button;
                return buttons.Count > 0 ? buttons[buttons.Count - 1] : null;
            }

            private DialogButton MakeButton(string text, DialogResult result, bool isDefault,
                bool danger)
            {
                UiButton control = new UiButton();
                control.Text = text;
                control.Height = ButtonHeight;
                control.Width = Math.Max(80,
                    TextRenderer.MeasureText(text, Theme.Small).Width + 30);
                control.Ghost = !isDefault;
                control.ForeColor = danger ? Theme.Danger : Theme.Fg2;
                control.HoverColor = isDefault ? Theme.Hover
                    : (danger ? Theme.AccentSoft : Theme.Selection);
                control.Font = Theme.Small;
                control.Click += delegate { CloseWith(result); };
                DialogButton button = new DialogButton();
                button.Control = control;
                button.Result = result;
                return button;
            }

            private static DialogResult ResultOf(DialogButton button)
            {
                return button.Result;
            }

            private static string NormalizeNewlines(string value)
            {
                if (value == null) return "";
                return value.Replace("\r\n", "\n").Replace('\r', '\n')
                    .Replace("\n", "\r\n");
            }

            private bool HasButton(MessageBoxButtons value)
            {
                return _buttons == value;
            }

            private DialogResult EscapeResult()
            {
                if (_buttons == MessageBoxButtons.YesNo) return DialogResult.No;
                if (_buttons == MessageBoxButtons.OKCancel) return DialogResult.Cancel;
                if (_buttons == MessageBoxButtons.YesNoCancel) return DialogResult.Cancel;
                return DialogResult.OK;
            }

            private void CloseWith(DialogResult result)
            {
                DialogResult = result;
                Close();
            }

            private void UpdateRegion()
            {
                if (Width <= 0 || Height <= 0) return;
                using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                    Region = new Region(path);
            }

            private void DragWindow(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, 0x2, 0);
            }

            private sealed class DialogButton
            {
                public UiButton Control;
                public DialogResult Result;
            }

            private sealed class IconBadge : Control
            {
                private static readonly Font GlyphFont =
                    new Font("Microsoft YaHei UI", 17f, FontStyle.Bold);

                public MessageBoxIcon Kind;

                public IconBadge()
                {
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                        | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                    BackColor = Theme.Surface;
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.Clear(Theme.Surface);
                    Color color = Kind == MessageBoxIcon.Warning ? Theme.Amber
                        : Kind == MessageBoxIcon.Error ? Theme.Danger : Theme.Blue;
                    Rectangle circle = new Rectangle(0, 0, Width - 1, Height - 1);
                    using (SolidBrush brush = new SolidBrush(color))
                        e.Graphics.FillEllipse(brush, circle);
                    string glyph = Kind == MessageBoxIcon.Question ? "?"
                        : Kind == MessageBoxIcon.Information ? "i" : "!";
                    TextRenderer.DrawText(e.Graphics, glyph, GlyphFont, circle, Theme.OnAccent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
