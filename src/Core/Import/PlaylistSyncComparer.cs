using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Core.Import
{
    // 一次渲染内复用：按路径/大小/内容哈希索引手表曲目，避免逐条线性扫描。
    public sealed class PlaylistSyncContext
    {
        private DeviceIndex _device;
        private DeviceLedger _ledger;
        private GarminPaths _paths;
        private Dictionary<string, TrackInfo> _byPath;
        private Dictionary<string, TrackInfo> _bySizeDuration;
        private Dictionary<string, DeviceCopy> _ledgerByHash;

        public PlaylistSyncContext(DeviceIndex device, DeviceLedger ledger, GarminPaths paths)
        {
            _device = device;
            _ledger = ledger;
            _paths = paths;
            _byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            _bySizeDuration = new Dictionary<string, TrackInfo>(StringComparer.Ordinal);
            _ledgerByHash = new Dictionary<string, DeviceCopy>(StringComparer.OrdinalIgnoreCase);
            if (device != null)
            {
                foreach (TrackInfo track in device.Tracks)
                {
                    string path = NormalizeSafe(track.Path);
                    if (path.Length > 0 && !_byPath.ContainsKey(path)) _byPath[path] = track;
                    string key = SizeDurationKey((long)track.Size, track.DurationTicks);
                    if (!_bySizeDuration.ContainsKey(key)) _bySizeDuration[key] = track;
                }
            }
            if (ledger != null)
            {
                foreach (DeviceCopy copy in ledger.Entries)
                    if (!string.IsNullOrEmpty(copy.ContentHash)
                        && !_ledgerByHash.ContainsKey(copy.ContentHash))
                        _ledgerByHash[copy.ContentHash] = copy;
            }
        }

        public GarminPaths Paths { get { return _paths; } }
        public DeviceIndex Device { get { return _device; } }

        public TrackInfo FindByPath(string path)
        {
            string key = NormalizeSafe(path);
            TrackInfo track;
            return key.Length > 0 && _byPath.TryGetValue(key, out track) ? track : null;
        }

        public TrackInfo FindBySizeDuration(long size, long durationTicks)
        {
            TrackInfo track;
            return _bySizeDuration.TryGetValue(SizeDurationKey(size, durationTicks), out track)
                ? track : null;
        }

        public DeviceCopy FindLedgerCopy(string contentHash)
        {
            DeviceCopy copy;
            if (string.IsNullOrEmpty(contentHash)) return null;
            return _ledgerByHash.TryGetValue(contentHash, out copy) ? copy : null;
        }

        public static string NormalizeSafe(string path)
        {
            try { return DevicePaths.Normalize(path); }
            catch (ArgumentException) { return ""; }
        }

        private static string SizeDurationKey(long size, long durationTicks)
        {
            return size.ToString() + "|" + durationTicks.ToString();
        }
    }

    // 判定口径：现在再同步一次，手表上的歌单不会发生任何变化。
    public static class PlaylistSyncComparer
    {
        public static bool IsInSync(WplPlaylist local, IList<LocalTrack> tracks,
            DeviceIndex device, DeviceLedger ledger, GarminPaths paths, bool orderSensitive)
        {
            return IsInSync(local, tracks,
                new PlaylistSyncContext(device, ledger, paths), orderSensitive);
        }

        public static bool IsInSync(WplPlaylist local, IList<LocalTrack> tracks,
            PlaylistSyncContext context, bool orderSensitive)
        {
            if (local == null || tracks == null || context == null) return false;
            List<string> expected = ExpectedDevicePaths(tracks, context);
            if (expected == null || expected.Count == 0) return false;
            List<string> actual = WatchEntries(context, local.Name);
            if (actual == null || actual.Count != expected.Count) return false;
            if (!orderSensitive)
            {
                expected.Sort(StringComparer.OrdinalIgnoreCase);
                actual.Sort(StringComparer.OrdinalIgnoreCase);
            }
            for (int i = 0; i < expected.Count; i++)
                if (!string.Equals(expected[i], actual[i], StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        }

        public static List<string> ExpectedDevicePaths(IList<LocalTrack> tracks,
            PlaylistSyncContext context)
        {
            if (tracks == null || context == null) return null;
            List<string> expected = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in tracks)
            {
                string path = ResolveDevicePath(track, context);
                if (string.IsNullOrEmpty(path)) return null;
                if (seen.Add(path)) expected.Add(path);
            }
            return expected;
        }

        public static string ResolveDevicePath(LocalTrack track, PlaylistSyncContext context)
        {
            if (track == null || context == null) return "";
            if (!ImportPlanner.IsWatchSupported(track.Path)) return "";
            if (track.Status == LocalTrackStatus.Missing
                || track.Status == LocalTrackStatus.Offline
                || track.Status == LocalTrackStatus.CloudOnly
                || track.Status == LocalTrackStatus.Suspicious) return "";
            DeviceCopy copy = context.FindLedgerCopy(track.ContentHash);
            if (copy != null)
            {
                TrackInfo atLedger = context.FindByPath(copy.DevicePath);
                if (atLedger != null && (long)atLedger.Size == track.Size)
                    return PlaylistSyncContext.NormalizeSafe(atLedger.Path);
            }
            TrackInfo atTarget = context.FindByPath(
                ImportPlanner.BuildTargetPath(track, context.Paths));
            if (atTarget != null && (long)atTarget.Size == track.Size)
                return PlaylistSyncContext.NormalizeSafe(atTarget.Path);
            TrackInfo suspected = context.FindBySizeDuration(track.Size, track.DurationTicks);
            if (suspected != null && SameIdentity(track, suspected))
                return PlaylistSyncContext.NormalizeSafe(suspected.Path);
            return "";
        }

        // 返回手表上同名歌单的曲目路径（>200 首时按分片顺序拼接）；
        // 没有同名歌单、分片不连续或存在无法解析的条目时返回 null。
        public static List<string> WatchEntries(PlaylistSyncContext context, string playlistName)
        {
            if (context.Device == null || string.IsNullOrEmpty(playlistName)) return null;
            string safe = SafePlaylistName(playlistName);
            if (safe.Length == 0) return null;
            SortedDictionary<int, PlaylistInfo> chunks = new SortedDictionary<int, PlaylistInfo>();
            Regex extra = new Regex("^" + Regex.Escape(safe) + " \\(([0-9]+)\\)$",
                RegexOptions.IgnoreCase);
            foreach (PlaylistInfo playlist in context.Device.Playlists)
            {
                if (playlist == null || string.IsNullOrEmpty(playlist.Name)) continue;
                if (string.Equals(playlist.Name, safe, StringComparison.OrdinalIgnoreCase))
                {
                    chunks[1] = playlist;
                    continue;
                }
                Match match = extra.Match(playlist.Name);
                int index;
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out index)) continue;
                if (index >= 2) chunks[index] = playlist;
            }
            if (!chunks.ContainsKey(1)) return null;
            int expectedIndex = 1;
            foreach (int index in chunks.Keys)
            {
                if (index != expectedIndex) return null;
                expectedIndex++;
            }
            List<string> result = new List<string>();
            foreach (PlaylistInfo chunk in chunks.Values)
            {
                foreach (PlaylistEntry entry in chunk.Entries)
                {
                    if (entry.Track == null) return null;
                    string path = PlaylistSyncContext.NormalizeSafe(entry.Track.Path);
                    if (path.Length == 0) return null;
                    result.Add(path);
                }
            }
            return result;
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
    }
}
