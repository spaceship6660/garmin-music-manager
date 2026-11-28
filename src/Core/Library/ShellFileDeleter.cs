using System;
using System.IO;
using System.Runtime.InteropServices;

namespace GarminMusicManager.Core.Library
{
    public sealed class ShellFileDeleter : ILocalFileDeleter
    {
        private const uint FO_DELETE = 3;
        private const ushort FOF_SILENT = 0x0004;
        private const ushort FOF_NOCONFIRMATION = 0x0010;
        private const ushort FOF_ALLOWUNDO = 0x0040;
        private const ushort FOF_NOERRORUI = 0x0400;
        private const ushort FOF_WANTNUKEWARNING = 0x4000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

        public void DeleteFile(string path, bool permanent)
        {
            Delete(path, permanent, false);
        }

        public void DeleteFolder(string path, bool permanent)
        {
            Delete(path, permanent, true);
        }

        private static void Delete(string path, bool permanent, bool folder)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("path");
            string full = Path.GetFullPath(path);
            if (folder)
            {
                if (!Directory.Exists(full)) return;
            }
            else if (!File.Exists(full))
            {
                return;
            }

            SHFILEOPSTRUCT op = new SHFILEOPSTRUCT();
            op.wFunc = FO_DELETE;
            op.pFrom = full + "\0";
            ushort flags = (ushort)(FOF_SILENT | FOF_NOCONFIRMATION | FOF_NOERRORUI);
            if (!permanent) flags |= (ushort)(FOF_ALLOWUNDO | FOF_WANTNUKEWARNING);
            op.fFlags = flags;
            int code = SHFileOperation(ref op);
            if (code != 0)
                throw new IOException("删除失败（0x" + code.ToString("X") + "）：" + full);
            if (op.fAnyOperationsAborted)
                throw new IOException("删除被取消：" + full);
        }
    }
}