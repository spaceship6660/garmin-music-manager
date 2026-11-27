using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Import
{
    public static class ImportService
    {
        public static ImportResult Execute(ImportPlan plan, IWpdSession session,
            GarminPaths paths, DeviceLedger ledger, Action<ImportProgress> progress,
            Func<bool> cancelled)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            if (session == null) throw new ArgumentNullException("session");
            if (paths == null) throw new ArgumentNullException("paths");

            ImportResult result = new ImportResult();
            IList<ImportItem> importable = plan.Importable;
            result.Skipped = plan.Items.Count - importable.Count;

            Dictionary<string, WpdEntry> snapshot = Snapshot(session);
            WpdEntry root = Find(snapshot, paths.TrackRoot);
            if (root == null || !root.IsFolder)
                throw new InvalidOperationException("Media root not found: " + paths.TrackRoot);

            int index = 0;
            foreach (ImportItem item in importable)
            {
                index++;
                if (cancelled != null && cancelled())
                {
                    result.Cancelled = true;
                    result.Skipped += importable.Count - index + 1;
                    break;
                }
                Report(progress, "写入文件", index, importable.Count, item.Local.DisplayTitle());
                ImportOutcome outcome = new ImportOutcome();
                outcome.Item = item;
                try
                {
                    FileInfo local = new FileInfo(item.Local.Path);
                    if (!local.Exists) throw new FileNotFoundException("Local file missing", item.Local.Path);
                    paths.WriteGuard.ThrowIfNotAllowed(item.TargetPath);

                    if (!string.IsNullOrEmpty(item.ExistingPath)
                        && string.Equals(DevicePaths.Normalize(item.ExistingPath),
                            DevicePaths.Normalize(item.TargetPath), StringComparison.OrdinalIgnoreCase))
                    {
                        WpdEntry old = Find(snapshot, item.ExistingPath);
                        if (old != null)
                        {
                            if (!WpdRetry.DeleteWithReconcile(session, old.ObjectId, old.Path))
                                throw new InvalidOperationException("Overwrite delete failed: " + item.ExistingPath);
                            snapshot.Remove(Normalize(item.ExistingPath));
                        }
                    }

                    WpdEntry parent = EnsureFolder(session, snapshot, root, item.TargetPath, paths);
                    string name = Path.GetFileName(item.TargetPath);
                    string writtenId;
                    using (FileStream stream = new FileStream(item.Local.Path, FileMode.Open,
                        FileAccess.Read, FileShare.ReadWrite))
                    {
                        writtenId = session.WriteFileStream(parent.ObjectId, name, stream,
                            local.Length, WpdContentTypes.Audio,
                            delegate(long done, long total)
                            {
                                string stage = "写入 " + FormatMb(done) + " / " + FormatMb(total);
                                Report(progress, stage, index, importable.Count,
                                    item.Local.DisplayTitle());
                            });
                    }
                    WpdEntry created = Find(snapshot, item.TargetPath);
                    if (created == null) created = WpdLookup.Find(session, item.TargetPath);
                    if (created == null || created.Size != (ulong)local.Length)
                        throw new InvalidOperationException(
                            "Write verification failed: " + item.TargetPath);
                    if (string.IsNullOrEmpty(created.ObjectId)) created.ObjectId = writtenId;
                    snapshot[Normalize(item.TargetPath)] = created;

                    outcome.Success = true;
                    outcome.DevicePath = item.TargetPath;
                    result.Succeeded++;
                    result.BytesWritten += local.Length;
                    if (ledger != null)
                    {
                        DeviceCopy copy = new DeviceCopy();
                        copy.ContentHash = item.Local.ContentHash;
                        copy.TrackId = item.Local.TrackId;
                        copy.DevicePath = item.TargetPath;
                        copy.Size = local.Length;
                        copy.DurationTicks = item.Local.DurationTicks;
                        copy.ImportedAtUtcTicks = DateTime.UtcNow.Ticks;
                        copy.LastVerifiedAtUtcTicks = DateTime.UtcNow.Ticks;
                        ledger.Upsert(copy);
                    }
                }
                catch (Exception ex)
                {
                    outcome.Success = false;
                    outcome.Error = Describe(ex);
                    result.Failed++;
                    TryCleanup(session, item.TargetPath);
                    result.Outcomes.Add(outcome);
                    if (IsDeviceError(ex))
                    {
                        result.Error = "设备断开或不可用：" + ex.Message;
                        result.Skipped += importable.Count - index;
                        break;
                    }
                    continue;
                }
                result.Outcomes.Add(outcome);
            }

            if (!result.Cancelled && string.IsNullOrEmpty(result.Error)
                && plan.Options != null && plan.Options.CreatePlaylist)
            {
                try { result.PlaylistName = WritePlaylist(session, paths, plan, result); }
                catch (Exception ex) { result.PlaylistError = ex.Message; }
            }

            if (ledger != null)
            {
                try { ledger.Save(); }
                catch { }
            }
            OperationLog.Write("import", session.DeviceName,
                "files=" + importable.Count + " ok=" + result.Succeeded
                + " failed=" + result.Failed + " playlist=" + result.PlaylistName,
                result.Error ?? "OK");
            return result;
        }

        private static WpdEntry EnsureFolder(IWpdSession session,
            Dictionary<string, WpdEntry> snapshot, WpdEntry root, string targetPath,
            GarminPaths paths)
        {
            string rootPath = Normalize(paths.TrackRoot);
            string target = Normalize(targetPath);
            if (!target.StartsWith(rootPath + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Target outside media root: " + targetPath);
            string relative = target.Substring(rootPath.Length).TrimStart('\\');
            string[] parts = relative.Split('\\');
            WpdEntry parent = root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string segment = parts[i];
                if (string.IsNullOrEmpty(segment)) continue;
                string path = parent.Path + "\\" + segment;
                WpdEntry folder = Find(snapshot, path);
                if (folder != null)
                {
                    if (!folder.IsFolder)
                        throw new InvalidOperationException("Path component is not a folder: " + path);
                    parent = folder;
                    continue;
                }
                string id = session.CreateFolder(parent.ObjectId, segment);
                folder = new WpdEntry();
                folder.ObjectId = id;
                folder.ParentId = parent.ObjectId;
                folder.Name = segment;
                folder.OriginalFileName = segment;
                folder.Path = path;
                folder.IsFolder = true;
                snapshot[Normalize(path)] = folder;
                parent = folder;
            }
            return parent;
        }

        private static string WritePlaylist(IWpdSession session, GarminPaths paths,
            ImportPlan plan, ImportResult result)
        {
            string baseName = SafePlaylistName(plan.Options.PlaylistName);
            if (string.IsNullOrEmpty(baseName)) return "";
            WpdEntry root = WpdLookup.Find(session, paths.PlaylistRoot);
            if (root == null || !root.IsFolder)
                throw new InvalidOperationException("Playlist root not found: " + paths.PlaylistRoot);

            List<string> devicePaths = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ImportItem item in plan.Items)
            {
                string path = null;
                if (item.Status == ImportItemStatus.AlreadyOnDevice)
                {
                    path = item.ExistingPath;
                }
                else if (item.Status == ImportItemStatus.New)
                {
                    foreach (ImportOutcome outcome in result.Outcomes)
                        if (ReferenceEquals(outcome.Item, item) && outcome.Success)
                        {
                            path = outcome.DevicePath;
                            break;
                        }
                }
                if (string.IsNullOrEmpty(path)) continue;
                string key = Normalize(path);
                if (seen.Add(key)) devicePaths.Add(path);
            }
            if (devicePaths.Count == 0) return "";

            string fileName = baseName + ".m3u8";
            int suffix = 2;
            while (WpdLookup.Find(session, paths.PlaylistRoot + "\\" + fileName) != null)
            {
                fileName = baseName + " (" + suffix + ").m3u8";
                suffix++;
                if (suffix > 999) throw new InvalidOperationException("Too many playlists with that name");
            }
            StringBuilder text = new StringBuilder();
            foreach (string path in devicePaths)
                text.Append("0:/").Append(path.Replace('\\', '/')).Append("\r\n");
            string content = text.ToString();
            string objectId = session.WriteTextFile(root.ObjectId, fileName, content);
            string readBack = session.ReadTextFile(objectId);
            HashSet<string> expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in devicePaths) expected.Add(Normalize(path));
            HashSet<string> actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlaylistEntry entry in M3uCodec.Parse(readBack, ""))
                actual.Add(Normalize(entry.Path));
            if (!expected.IsSubsetOf(actual))
                throw new InvalidOperationException("Playlist verification failed: " + fileName);
            return fileName;
        }

        private static void TryCleanup(IWpdSession session, string path)
        {
            try
            {
                WpdEntry entry = WpdLookup.Find(session, path);
                if (entry != null) WpdRetry.DeleteWithReconcile(session, entry.ObjectId, entry.Path);
            }
            catch { }
        }

        private static Dictionary<string, WpdEntry> Snapshot(IWpdSession session)
        {
            Dictionary<string, WpdEntry> map =
                new Dictionary<string, WpdEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (WpdEntry entry in session.EnumerateAll())
            {
                string key = Normalize(entry.Path);
                if (key.Length > 0) map[key] = entry;
            }
            return map;
        }

        private static WpdEntry Find(Dictionary<string, WpdEntry> map, string path)
        {
            WpdEntry entry;
            return map.TryGetValue(Normalize(path), out entry) ? entry : null;
        }

        private static string Normalize(string path)
        {
            try { return DevicePaths.Normalize(path); }
            catch (ArgumentException) { return path ?? ""; }
        }

        private static string SafePlaylistName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (name.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 5);
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
            {
                bool bad = c < 32;
                if (!bad)
                    for (int i = 0; i < invalid.Length; i++)
                        if (c == invalid[i]) { bad = true; break; }
                sb.Append(bad ? '_' : c);
            }
            string result = sb.ToString().Trim().TrimEnd('.');
            if (result.Length > 80) result = result.Substring(0, 80).Trim();
            return result;
        }

        private static string FormatMb(long bytes)
        {
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }

        private static void Report(Action<ImportProgress> progress, string stage,
            int current, int total, string detail)
        {
            if (progress == null) return;
            ImportProgress value = new ImportProgress();
            value.Stage = stage;
            value.Current = current;
            value.Total = total;
            value.Detail = detail;
            progress(value);
        }

        private static bool IsDeviceError(Exception ex)
        {
            COMException com = ex as COMException;
            if (com == null) return false;
            int hr = com.HResult;
            return hr == unchecked((int)0x8007001F)
                || hr == unchecked((int)0x80070015)
                || hr == unchecked((int)0x80070490)
                || hr == unchecked((int)0x80070005);
        }

        private static string Describe(Exception ex)
        {
            COMException com = ex as COMException;
            if (com != null)
                return ex.Message + " (0x" + com.HResult.ToString("X8") + ")";
            return ex.Message;
        }
    }
}
