using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Core.Import
{
    public static class ImportPlanner
    {
        private const long SpaceReserve = 50L * 1024L * 1024L;

        private static readonly HashSet<string> Supported = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".mp4", ".m4a", ".m4b", ".aac", ".adts", ".wav"
        };

        public static bool IsWatchSupported(string path)
        {
            return Supported.Contains(Path.GetExtension(path) ?? "");
        }

        public static ImportPlan Build(IList<LocalTrack> tracks, DeviceIndex device,
            DeviceLedger ledger, GarminPaths paths, ImportOptions options)
        {
            if (tracks == null) throw new ArgumentNullException("tracks");
            if (device == null) throw new ArgumentNullException("device");
            if (paths == null) throw new ArgumentNullException("paths");
            if (options == null) options = new ImportOptions();

            ImportPlan plan = new ImportPlan();
            plan.Options = options;
            plan.FreeSpace = device.FreeSpace;
            HashSet<string> seenContent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> plannedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (LocalTrack track in tracks)
            {
                ImportItem item = new ImportItem();
                item.Local = track;
                item.Size = track.Size;

                string dedupe = !string.IsNullOrEmpty(track.ContentHash)
                    ? "H:" + track.ContentHash : "P:" + LibraryIndex.NormalizePath(track.Path);
                if (seenContent.Contains(dedupe))
                {
                    item.Status = ImportItemStatus.Duplicate;
                    item.Reason = "同一内容在本次选择中重复";
                    plan.Items.Add(item);
                    continue;
                }
                seenContent.Add(dedupe);

                if (!IsWatchSupported(track.Path))
                {
                    item.Status = ImportItemStatus.Unsupported;
                    item.Reason = "手表不支持 " + (Path.GetExtension(track.Path) ?? "该格式");
                    plan.Items.Add(item);
                    continue;
                }
                if (track.Status == LocalTrackStatus.Missing
                    || track.Status == LocalTrackStatus.Offline
                    || track.Status == LocalTrackStatus.CloudOnly)
                {
                    item.Status = ImportItemStatus.Unavailable;
                    item.Reason = "本地文件不可用：" + track.Status;
                    plan.Items.Add(item);
                    continue;
                }
                if (track.Status == LocalTrackStatus.Suspicious)
                {
                    item.Status = ImportItemStatus.Suspicious;
                    item.Reason = "文件头不像音频";
                    plan.Items.Add(item);
                    continue;
                }

                string target = BuildTargetPath(track, paths);
                if (!paths.WriteGuard.IsAllowed(target))
                {
                    item.Status = ImportItemStatus.Unsupported;
                    item.Reason = "目标路径不在允许的媒体根内";
                    plan.Items.Add(item);
                    continue;
                }
                item.TargetPath = target;

                TrackInfo existing = null;
                DeviceCopy copy = ledger == null ? null : ledger.FindByHash(track.ContentHash);
                if (copy != null)
                {
                    existing = device.FindByPath(copy.DevicePath);
                    if (existing != null && (long)existing.Size == track.Size)
                    {
                        item.Status = ImportItemStatus.AlreadyOnDevice;
                        item.ExistingPath = existing.Path;
                        item.Size = track.Size;
                        plan.Items.Add(item);
                        continue;
                    }
                }

                TrackInfo atTarget = device.FindByPath(target);
                if (atTarget != null)
                {
                    if ((long)atTarget.Size == track.Size)
                    {
                        item.Status = ImportItemStatus.AlreadyOnDevice;
                        item.ExistingPath = atTarget.Path;
                        plan.Items.Add(item);
                        continue;
                    }
                    string policy = NormalizePolicy(options.ConflictPolicy);
                    if (policy == "overwrite")
                    {
                        item.Status = ImportItemStatus.New;
                        item.ExistingPath = atTarget.Path;
                        item.Reason = "覆盖同名文件";
                        item.TargetPath = target;
                    }
                    else if (policy == "keepboth")
                    {
                        item.Status = ImportItemStatus.New;
                        item.ExistingPath = atTarget.Path;
                        item.TargetPath = UniqueTarget(target, device, plannedTargets);
                        item.Reason = "保留两份";
                    }
                    else
                    {
                        item.Status = ImportItemStatus.Conflict;
                        item.ExistingPath = atTarget.Path;
                        item.Reason = "目标文件已存在且内容不同";
                    }
                    plan.Items.Add(item);
                    if (item.Status == ImportItemStatus.New)
                        plannedTargets.Add(LibraryIndex.NormalizePath(item.TargetPath));
                    continue;
                }

                TrackInfo suspected = device.FindBySizeDuration(track.Size, track.DurationTicks);
                if (suspected != null && SameIdentity(track, suspected))
                {
                    if (!options.IncludeSuspected)
                    {
                        item.Status = ImportItemStatus.SuspectedAlready;
                        item.ExistingPath = suspected.Path;
                        item.Reason = "大小/时长一致且标题匹配，默认跳过";
                        plan.Items.Add(item);
                        continue;
                    }
                    item.Status = ImportItemStatus.New;
                    item.ExistingPath = suspected.Path;
                    string suspectedTarget = target;
                    if (device.FindByPath(suspectedTarget) != null
                        || plannedTargets.Contains(LibraryIndex.NormalizePath(suspectedTarget)))
                        suspectedTarget = UniqueTarget(target, device, plannedTargets);
                    item.TargetPath = suspectedTarget;
                    item.Reason = "疑似已在表，按选择导入";
                    plan.Items.Add(item);
                    plannedTargets.Add(LibraryIndex.NormalizePath(item.TargetPath));
                    continue;
                }

                item.Status = ImportItemStatus.New;
                plan.Items.Add(item);
                plannedTargets.Add(LibraryIndex.NormalizePath(item.TargetPath));
            }

            plan.NewBytes = SumNewBytes(plan);
            if (plan.NewBytes > 0
                && device.FreeSpace <= (ulong)plan.NewBytes + (ulong)SpaceReserve)
            {
                plan.HasSpace = false;
                foreach (ImportItem item in plan.Items)
                    if (item.Status == ImportItemStatus.New)
                        item.Status = ImportItemStatus.NoSpace;
            }
            return plan;
        }

        public static string BuildTargetPath(LocalTrack track, GarminPaths paths)
        {
            string artist = !string.IsNullOrEmpty(track.AlbumArtist)
                ? track.AlbumArtist : (!string.IsNullOrEmpty(track.Artist)
                    ? track.Artist : "Unknown Artist");
            string album = string.IsNullOrEmpty(track.Album) ? "Unknown Album" : track.Album;
            string file = Path.GetFileName(track.Path);
            if (string.IsNullOrEmpty(file)) file = "track" + Path.GetExtension(track.Path);
            return paths.TrackRoot + "\\" + SafeSegment(artist) + "\\"
                + SafeSegment(album) + "\\" + SafeFileName(file);
        }

        private static string SafeSegment(string value)
        {
            string result = Sanitize(value);
            if (result.Length == 0) result = "Unknown";
            if (result.Length > 80) result = result.Substring(0, 80).Trim();
            return result;
        }

        private static string SafeFileName(string value)
        {
            string name = Path.GetFileName(value);
            string ext = Path.GetExtension(name);
            string stem = Path.GetFileNameWithoutExtension(name);
            string safeStem = Sanitize(stem);
            if (safeStem.Length == 0) safeStem = "track";
            if (safeStem.Length > 100) safeStem = safeStem.Substring(0, 100).Trim();
            string safeExt = Sanitize(ext);
            if (safeExt.Length == 0 || safeExt == ".") safeExt = ".mp3";
            return safeStem + safeExt;
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            char[] invalid = Path.GetInvalidFileNameChars();
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char c in value)
            {
                bool bad = c < 32;
                if (!bad)
                    for (int i = 0; i < invalid.Length; i++)
                        if (c == invalid[i]) { bad = true; break; }
                sb.Append(bad ? '_' : c);
            }
            return sb.ToString().Trim().TrimEnd('.');
        }

        private static string UniqueTarget(string target, DeviceIndex device,
            HashSet<string> planned)
        {
            string dir = Path.GetDirectoryName(target);
            string ext = Path.GetExtension(target);
            string stem = Path.GetFileNameWithoutExtension(target);
            for (int i = 2; i < 1000; i++)
            {
                string candidate = Path.Combine(dir, stem + " (" + i + ")" + ext);
                if (device.FindByPath(candidate) == null
                    && !planned.Contains(LibraryIndex.NormalizePath(candidate)))
                    return candidate;
            }
            return Path.Combine(dir, stem + " (999)" + ext);
        }

        private static bool SameIdentity(LocalTrack local, TrackInfo device)
        {
            string localTitle = NormalizeText(local.DisplayTitle());
            string deviceTitle = NormalizeText(device.Title);
            string localArtist = NormalizeText(local.DisplayArtist());
            string deviceArtist = NormalizeText(device.Artist);
            if (localTitle.Length > 0 && localTitle == deviceTitle
                && (deviceArtist.Length == 0 || localArtist == deviceArtist))
                return true;
            string localFile = NormalizeText(Path.GetFileName(local.Path));
            string deviceFile = NormalizeText(Path.GetFileName(device.Path));
            return localFile.Length > 0 && localFile == deviceFile;
        }

        private static string NormalizeText(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Trim().ToLowerInvariant();
        }

        private static string NormalizePolicy(string policy)
        {
            if (string.Equals(policy, "overwrite", StringComparison.OrdinalIgnoreCase))
                return "overwrite";
            if (string.Equals(policy, "keepboth", StringComparison.OrdinalIgnoreCase))
                return "keepboth";
            return "skip";
        }

        private static long SumNewBytes(ImportPlan plan)
        {
            long bytes = 0;
            foreach (ImportItem item in plan.Items)
                if (item.Status == ImportItemStatus.New) bytes += item.Size;
            return bytes;
        }
    }
}
