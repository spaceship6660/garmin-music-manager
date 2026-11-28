using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public static class LocalDeleteGuard
    {
        public static bool TryValidate(LibraryIndex index, string path, bool isFolder,
            out string reason)
        {
            reason = "";
            string full;
            try { full = LibraryIndex.NormalizePath(path); }
            catch { reason = "路径无效"; return false; }
            if (full.Length == 0)
            {
                reason = "路径为空";
                return false;
            }

            LibraryFolder root = index.FolderForPath(full);
            if (root == null)
            {
                reason = "不在监视文件夹内";
                return false;
            }
            string rootPath = LibraryIndex.NormalizeRoot(root.Root);
            if (rootPath.Length == 0 || !LibraryIndex.IsUnder(full, rootPath))
            {
                reason = "不在监视文件夹内";
                return false;
            }

            string forbidden = ForbiddenReason(full);
            if (forbidden != null)
            {
                reason = forbidden;
                return false;
            }

            if (isFolder)
            {
                if (File.Exists(full))
                {
                    reason = "路径是文件，不是文件夹";
                    return false;
                }
            }
            else if (Directory.Exists(full))
            {
                reason = "路径是文件夹，不是文件";
                return false;
            }

            if (HasReparsePoint(rootPath, full))
            {
                reason = "路径包含 junction/symlink，拒绝删除";
                return false;
            }
            return true;
        }

        public static bool CanRecycle(string path)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(root)) return false;
                DriveInfo drive = new DriveInfo(root);
                return drive.DriveType == DriveType.Fixed;
            }
            catch { return false; }
        }

        private static string ForbiddenReason(string full)
        {
            if (IsDriveRoot(full)) return "不能删除盘符根目录";

            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            if (UnderOrEqual(full, appDir) || UnderOrEqual(appDir, full))
                return "不能删除程序目录";

            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager");
            if (UnderOrEqual(full, appData) || UnderOrEqual(appData, full))
                return "不能删除应用数据目录";

            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (UnderOrEqual(full, windows)) return "不能删除系统目录";

            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (UnderOrEqual(full, programFiles)) return "不能删除程序目录";
            string programFilesX86 = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFilesX86);
            if (UnderOrEqual(full, programFilesX86)) return "不能删除程序目录";

            string programData = Environment.GetFolderPath(
                Environment.SpecialFolder.CommonApplicationData);
            if (UnderOrEqual(full, programData) || UnderOrEqual(programData, full))
                return "不能删除公共应用数据目录";

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (UnderOrEqual(full, profile) && string.Equals(
                LibraryIndex.NormalizePath(full), LibraryIndex.NormalizePath(profile),
                StringComparison.OrdinalIgnoreCase))
                return "不能删除用户目录本身";
            if (UnderOrEqual(profile, full))
                return "不能删除用户目录的上级目录";
            return null;
        }

        private static bool IsDriveRoot(string full)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(full));
                if (string.IsNullOrEmpty(root)) return false;
                return string.Equals(Path.GetFullPath(root).TrimEnd('\\', '/'),
                    Path.GetFullPath(full).TrimEnd('\\', '/'),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static bool UnderOrEqual(string path, string ancestor)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(ancestor)) return false;
            try
            {
                string p = Path.GetFullPath(path).TrimEnd('\\', '/');
                string a = Path.GetFullPath(ancestor).TrimEnd('\\', '/');
                if (a.Length == 0) return false;
                return string.Equals(p, a, StringComparison.OrdinalIgnoreCase)
                    || p.StartsWith(a + "\\", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static bool HasReparsePoint(string root, string target)
        {
            try
            {
                string rootFull = Path.GetFullPath(root).TrimEnd('\\', '/');
                string targetFull = Path.GetFullPath(target).TrimEnd('\\', '/');
                if (!targetFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                    return true;
                string relative = targetFull.Substring(rootFull.Length).TrimStart('\\', '/');
                string current = rootFull;
                if (IsReparse(current)) return true;
                foreach (string part in relative.Split('\\', '/'))
                {
                    if (string.IsNullOrEmpty(part)) continue;
                    current = current + "\\" + part;
                    if (IsReparse(current)) return true;
                }
                return false;
            }
            catch { return true; }
        }

        private static bool IsReparse(string path)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(path);
                return (attributes & FileAttributes.ReparsePoint) != 0;
            }
            catch { return false; }
        }
    }
}