using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class DeleteResultDialog : Form
    {
        public bool UndoRequested { get; private set; }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public DeleteResultDialog(string heading, string detail, string backupPath, bool canUndo)
        {
            Text = "删除结果";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 380);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Surface;
            top.MouseDown += DragWindow;
            Controls.Add(top);

            Label kind = new Label();
            kind.Text = "删除结果";
            kind.Font = Theme.SmallBold;
            kind.ForeColor = Theme.Fg4;
            kind.AutoSize = true;
            kind.BackColor = Theme.Surface;
            kind.Location = new Point(24, 18);
            kind.MouseDown += DragWindow;
            top.Controls.Add(kind);

            UiButton close = new UiButton();
            close.Text = "×";
            close.Width = 36;
            close.Height = 30;
            close.Ghost = true;
            close.ForeColor = Theme.Fg3;
            close.HoverColor = Theme.AccentSoft;
            close.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Location = new Point(top.Width - 48, 11);
            close.Click += delegate { Close(); };
            top.Resize += delegate { close.Location = new Point(top.Width - 48, 11); };
            top.Controls.Add(close);

            Panel topLine = new Panel();
            topLine.Dock = DockStyle.Bottom;
            topLine.Height = 1;
            topLine.BackColor = Theme.Border;
            top.Controls.Add(topLine);

            Label headingLabel = new Label();
            headingLabel.Text = heading;
            headingLabel.Font = Theme.Title;
            headingLabel.ForeColor = Theme.Text;
            headingLabel.AutoSize = false;
            headingLabel.BackColor = Theme.Surface;
            headingLabel.Location = new Point(24, 74);
            headingLabel.Size = new Size(572, 28);
            Controls.Add(headingLabel);

            Label detailLabel = new Label();
            detailLabel.Text = detail;
            detailLabel.Font = Theme.Body;
            detailLabel.ForeColor = Theme.Fg2;
            detailLabel.AutoSize = false;
            detailLabel.BackColor = Theme.Surface;
            detailLabel.Location = new Point(24, 112);
            detailLabel.Size = new Size(572, 84);
            Controls.Add(detailLabel);

            CardPanel noteCard = new CardPanel();
            noteCard.CardColor = Theme.Subtle;
            noteCard.Radius = 8;
            noteCard.Location = new Point(24, 206);
            noteCard.Size = new Size(572, canUndo ? 58 : 76);
            Controls.Add(noteCard);

            Label note = new Label();
            note.Text = canUndo
                ? "歌单文件已保留在备份中。撤销会把这张歌单调回手表。\r\n撤销同样需要有效写许可。"
                : "音频没有纳入备份，已删除的曲目无法从备份恢复。";
            note.Font = Theme.Small;
            note.ForeColor = canUndo ? Theme.Fg2 : Theme.AccentDark;
            note.AutoSize = false;
            note.BackColor = Theme.Subtle;
            note.Location = new Point(14, 10);
            note.Size = new Size(544, canUndo ? 40 : 58);
            noteCard.Controls.Add(note);

            Label backup = new Label();
            backup.Text = string.IsNullOrEmpty(backupPath) ? "备份：—" : "备份：" + backupPath;
            backup.Font = Theme.Micro;
            backup.ForeColor = Theme.Fg4;
            backup.AutoSize = false;
            backup.AutoEllipsis = true;
            backup.BackColor = Theme.Surface;
            backup.Location = new Point(24, 292);
            backup.Size = new Size(572, 18);
            Controls.Add(backup);

            UiButton closeButton = new UiButton();
            closeButton.Text = "关闭";
            closeButton.Width = 76;
            closeButton.Height = 32;
            closeButton.Ghost = true;
            closeButton.ForeColor = Theme.Fg2;
            closeButton.HoverColor = Theme.Selection;
            closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            closeButton.Location = new Point(ClientSize.Width - 100, ClientSize.Height - 48);
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            if (canUndo)
            {
                UiButton undo = new UiButton();
                undo.Text = "撤销删除";
                undo.Primary = true;
                undo.Width = 96;
                undo.Height = 32;
                undo.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                undo.Location = new Point(ClientSize.Width - 204, ClientSize.Height - 48);
                undo.Click += delegate
                {
                    UndoRequested = true;
                    Close();
                };
                Controls.Add(undo);
            }

            Load += delegate
            {
                UpdateRegion();
                Focus();
            };
            Resize += delegate { UpdateRegion(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
        }

        private void UpdateRegion()
        {
            if (Width > 0 && Height > 0)
            {
                using (GraphicsPath path = Theme.Round(ClientRectangle, 12))
                    Region = new Region(path);
            }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }
    }
}
