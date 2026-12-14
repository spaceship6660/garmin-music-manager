using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    // 批量删除手表歌单时展示的条目（仅用于确认界面）。
    public sealed class PlaylistBatchItem
    {
        public string Name = "";
        public string Path = "";
        public int EntryCount;
    }

    // 多选歌单删除确认框：逐项列出将被删除的歌单，必须勾选确认后才能删除。
    // 只支持「只删歌单」——曲目一律保留，避免多选时误删音频。
    public sealed class DeletePlaylistBatchDialog : AppForm
    {
        private readonly CheckBox _confirm;
        private readonly UiButton _delete;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public DeletePlaylistBatchDialog(IList<PlaylistBatchItem> items)
        {
            int count = items == null ? 0 : items.Count;
            Text = "删除歌单";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(640, 560);
            BackColor = Theme.Surface;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            Padding = new Padding(2);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Surface;
            top.MouseDown += DragWindow;
            top.Resize += delegate { Theme.ClipRoundTop(top, 10); };
            Controls.Add(top);

            Label kind = new Label();
            kind.Text = "删除歌单";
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
            close.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            top.Resize += delegate { close.Location = new Point(top.Width - 48, 11); };
            top.Controls.Add(close);

            Panel topLine = new Panel();
            topLine.Dock = DockStyle.Bottom;
            topLine.Height = 1;
            topLine.BackColor = Theme.Border;
            top.Controls.Add(topLine);

            Label title = new Label();
            title.Text = "删除 " + count + " 个歌单";
            title.Font = Theme.Title;
            title.ForeColor = Theme.Text;
            title.AutoSize = false;
            title.AutoEllipsis = true;
            title.BackColor = Theme.Surface;
            title.Location = new Point(24, 70);
            title.Size = new Size(592, 28);
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "只删除歌单文件，曲目全部保留 · 删除后可撤销";
            subtitle.Font = Theme.Small;
            subtitle.ForeColor = Theme.Fg3;
            subtitle.AutoSize = false;
            subtitle.AutoEllipsis = true;
            subtitle.BackColor = Theme.Surface;
            subtitle.Location = new Point(24, 102);
            subtitle.Size = new Size(592, 20);
            Controls.Add(subtitle);

            CardPanel warning = new CardPanel();
            warning.CardColor = Theme.AccentSoft;
            warning.Radius = 8;
            warning.Location = new Point(24, 132);
            warning.Size = new Size(592, 58);
            Controls.Add(warning);

            Label warningText = new Label();
            warningText.Text = "批量删除只删除 .m3u8 歌单文件，不会删除任何音频。\r\n"
                + "删除前会重新扫描手表并备份全部歌单；歌单或曲目关系变化时会中止。";
            warningText.Font = Theme.Small;
            warningText.ForeColor = Theme.Fg2;
            warningText.AutoSize = false;
            warningText.BackColor = Theme.AccentSoft;
            warningText.Location = new Point(14, 9);
            warningText.Size = new Size(564, 40);
            warning.Controls.Add(warningText);

            ListView list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = false;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Location = new Point(24, 202);
            list.Size = new Size(592, 232);
            list.Columns.Add("歌单", 200);
            list.Columns.Add("路径", 300);
            list.Columns.Add("曲目", 60);
            if (items != null)
            {
                foreach (PlaylistBatchItem item in items)
                {
                    ListViewItem row = new ListViewItem(item.Name);
                    row.SubItems.Add(item.Path);
                    row.SubItems.Add(item.EntryCount + " 首");
                    list.Items.Add(row);
                }
            }
            Controls.Add(list);

            _confirm = new CheckBox();
            _confirm.Text = "我确认删除这 " + count + " 个歌单（曲目保留）";
            _confirm.Font = Theme.Small;
            _confirm.ForeColor = Theme.Danger;
            _confirm.AutoSize = true;
            _confirm.Location = new Point(24, 448);
            _confirm.CheckedChanged += delegate { UpdateButtons(); };
            Controls.Add(_confirm);

            Label note = new Label();
            note.Text = "要连同曲目一起删除，请逐个选中歌单后单独删除。";
            note.Font = Theme.Micro;
            note.ForeColor = Theme.Fg4;
            note.AutoSize = false;
            note.BackColor = Theme.Surface;
            note.Location = new Point(24, 474);
            note.Size = new Size(560, 18);
            Controls.Add(note);

            _delete = new UiButton();
            _delete.Text = "删除 " + count + " 个歌单";
            _delete.Primary = true;
            _delete.Width = 128;
            _delete.Height = 32;
            _delete.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _delete.Location = new Point(ClientSize.Width - 152, ClientSize.Height - 48);
            _delete.Click += delegate
            {
                if (!_confirm.Checked) return;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_delete);

            UiButton cancel = new UiButton();
            cancel.Text = "取消";
            cancel.Width = 88;
            cancel.Height = 32;
            cancel.Ghost = true;
            cancel.ForeColor = Theme.Fg2;
            cancel.HoverColor = Theme.Selection;
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.Location = new Point(ClientSize.Width - 248, ClientSize.Height - 48);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            Load += delegate
            {
                UpdateRegion();
                UpdateButtons();
                Focus();
            };
            Resize += delegate { UpdateRegion(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            Paint += delegate(object sender, PaintEventArgs e)
            {
                Theme.DrawDialogFrame(e.Graphics, Width, Height, 12);
            };
        }

        private void UpdateButtons()
        {
            if (_delete == null) return;
            _delete.Enabled = _confirm == null || _confirm.Checked;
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
