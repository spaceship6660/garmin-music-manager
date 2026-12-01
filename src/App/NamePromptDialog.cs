using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class NamePromptDialog : AppForm
    {
        private readonly TextBox _box;
        private readonly UiButton _ok;

        public string Value
        {
            get { return _box.Text.Trim(); }
        }

        public NamePromptDialog(string title, string label)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 176);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;

            Label heading = new Label();
            heading.Text = title;
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.AutoSize = true;
            heading.BackColor = Theme.Surface;
            heading.Location = new Point(24, 18);
            Controls.Add(heading);

            Label hint = new Label();
            hint.Text = label;
            hint.Font = Theme.Small;
            hint.ForeColor = Theme.Fg3;
            hint.AutoSize = true;
            hint.BackColor = Theme.Surface;
            hint.Location = new Point(24, 50);
            Controls.Add(hint);

            _box = new TextBox();
            _box.BorderStyle = BorderStyle.FixedSingle;
            _box.Font = Theme.Body;
            _box.ForeColor = Theme.Text;
            _box.BackColor = Theme.Surface;
            _box.Location = new Point(24, 76);
            _box.Width = 332;
            _box.MaxLength = 120;
            Controls.Add(_box);

            _ok = new UiButton();
            _ok.Text = "确定";
            _ok.Primary = true;
            _ok.Width = 84;
            _ok.Height = 30;
            _ok.Location = new Point(272, 126);
            _ok.Enabled = false;
            _ok.Click += delegate { Accept(); };
            Controls.Add(_ok);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Ghost = true;
            cancel.Width = 84;
            cancel.Height = 30;
            cancel.Location = new Point(180, 126);
            cancel.ForeColor = Theme.Fg2;
            cancel.HoverColor = Theme.Selection;
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            _box.TextChanged += delegate { _ok.Enabled = Value.Length > 0; };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && Value.Length > 0)
                {
                    e.SuppressKeyPress = true;
                    Accept();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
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
                _box.Focus();
            };
        }

        private void Accept()
        {
            if (Value.Length == 0) return;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}