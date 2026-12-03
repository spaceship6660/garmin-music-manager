using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace GarminMusicManager.Core.Library
{
    public sealed class ScanProgress
    {
        public string Stage { get; set; }
        public int Current { get; set; }
        public int Total { get; set; }
        public string Detail { get; set; }

        public ScanProgress()
        {
            Stage = "";
            Detail = "";
        }
    }

    public sealed class LibraryScanResult
    {
        public int Total { get; set; }
        public int Added { get; set; }
        public int Updated { get; set; }
        public int Missing { get; set; }
        public int Relinked { get; set; }
        public int Offline { get; set; }
        public int CloudOnly { get; set; }
        public int Unreadable { get; set; }
        public int Suspicious { get; set; }
    }

    public static class LibraryScanner
    {
        private static readonly HashSet<string> Extensions = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".m4a", ".mp4", ".m4b", ".aac", ".adts", ".wav", ".flac", ".ogg", ".wma"
        };

        private const int RecallOnDataAccess = 0x400000;

        public static LibraryScanResult Scan(LibraryIndex index, AlbumArtCache artCache,
            Action<ScanProgress> progress)
        {
            if (index == null) throw new ArgumentNullException("index");
            long now = DateTime.UtcNow.Ticks;
            LibraryScanResult result = new LibraryScanResult();

            Dictionary<string, LocalTrack> byPath =
                new Dictionary<string, LocalTrack>(StringComparer.OrdinalIgnoreCase);
            List<LocalTrack> mergedDuplicates = new List<LocalTrack>();
            foreach (LocalTrack track in index.Tracks)
            {
                string key = LibraryIndex.NormalizePath(track.Path);
                if (key.Length == 0) continue;
                LocalTrack known;
                if (byPath.TryGetValue(key, out known))
                {
                    LocalTrack keep = PreferredRecord(known, track);
                    byPath[key] = keep;
                    mergedDuplicates.Add(ReferenceEquals(keep, known) ? track : known);
                }
                else
                {
                    byPath[key] = track;
                }
            }
            if (mergedDuplicates.Count > 0)
                index.Tracks.RemoveAll(mergedDuplicates.Contains);

            HashSet<string> offlineRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LibraryFolder folder in index.Folders)
            {
                bool online = IsOnline(folder.Root);
                folder.Status = online ? LibraryFolderStatus.Online : LibraryFolderStatus.Offline;
                folder.LastScanAtUtcTicks = now;
                if (!online) offlineRoots.Add(LibraryIndex.NormalizeRoot(folder.Root));
            }

            List<FileCandidate> files = new List<FileCandidate>();
            bool partial = false;
            foreach (LibraryFolder folder in index.Folders)
            {
                if (folder.Status != LibraryFolderStatus.Online) continue;
                try { Enumerate(folder.Root, folder.Recursive, folder.Root, files, ref partial); }
                catch { partial = true; }
            }
            if (partial)
            {
                foreach (LibraryFolder folder in index.Folders)
                    if (folder.Status == LibraryFolderStatus.Online)
                        folder.Status = LibraryFolderStatus.Partial;
            }
            files = DedupeCandidates(files);
            Report(progress, "枚举文件", 0, files.Count, "");

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<RefreshItem> refresh = new List<RefreshItem>();
            int scanned = 0;
            foreach (FileCandidate file in files)
            {
                scanned++;
                string key = LibraryIndex.NormalizePath(file.Path);
                LocalTrack existing;
                byPath.TryGetValue(key, out existing);
                if (existing != null)
                {
                    existing.LastSeenAtUtcTicks = now;
                    seen.Add(existing.TrackId);
                    bool unchanged = existing.Size == file.Size
                        && existing.MTimeUtcTicks == file.MTimeTicks
                        && existing.Status != LocalTrackStatus.Offline
                        && existing.Status != LocalTrackStatus.CloudOnly;
                    if (unchanged) continue;
                    refresh.Add(new RefreshItem { Candidate = file, Existing = existing });
                }
                else
                {
                    refresh.Add(new RefreshItem { Candidate = file, Existing = null });
                }
                if (scanned % 25 == 0)
                    Report(progress, "扫描文件", scanned, files.Count, file.Path);
            }
            Report(progress, "扫描文件", files.Count, files.Count, "");

            List<LocalTrack> added = new List<LocalTrack>();
            int processed = 0;
            foreach (RefreshItem item in refresh)
            {
                processed++;
                Report(progress, "读取标签与哈希", processed, refresh.Count, item.Candidate.Path);
                LocalTrack record = item.Existing;
                if (record == null)
                {
                    record = new LocalTrack();
                    record.TrackId = Guid.NewGuid().ToString("N");
                    record.AddedAtUtcTicks = now;
                }
                record.Path = item.Candidate.Path;
                record.FolderRoot = item.Candidate.FolderRoot;
                record.Size = item.Candidate.Size;
                record.MTimeUtcTicks = item.Candidate.MTimeTicks;
                record.LastSeenAtUtcTicks = now;

                FileAttributes attributes = GetAttributes(item.Candidate.Path);
                if (IsCloudOnly(attributes))
                {
                    record.Status = LocalTrackStatus.CloudOnly;
                    record.ContentHash = "";
                    record.Title = Path.GetFileNameWithoutExtension(item.Candidate.Path);
                    if (item.Existing == null)
                    {
                        index.Tracks.Add(record);
                        added.Add(record);
                    }
                    seen.Add(record.TrackId);
                    result.CloudOnly++;
                    continue;
                }

                TagData tags = TagReader.Read(item.Candidate.Path);
                bool sniff = AudioSniffer.LooksLikeAudio(item.Candidate.Path);
                string hash = ComputeHash(item.Candidate.Path);
                record.ContentHash = hash ?? "";
                ApplyTags(record, tags, item.Candidate.Path, item.Candidate.FolderRoot);

                if (!sniff)
                {
                    record.Status = LocalTrackStatus.Suspicious;
                    record.Error = "文件头不像音频";
                    result.Suspicious++;
                }
                else if (tags == null)
                {
                    record.Status = LocalTrackStatus.Unreadable;
                    record.Error = "标签读取失败";
                    result.Unreadable++;
                }
                else
                {
                    record.Status = LocalTrackStatus.Ok;
                    record.Error = "";
                }

                if (tags != null && tags.Art != null && tags.Art.Length > 0 && artCache != null)
                {
                    string artKey = artCache.Save(tags.Art);
                    if (!string.IsNullOrEmpty(artKey)) record.ArtKey = artKey;
                }

                if (item.Existing == null)
                {
                    index.Tracks.Add(record);
                    added.Add(record);
                    result.Added++;
                }
                else
                {
                    result.Updated++;
                }
                seen.Add(record.TrackId);
            }

            Dictionary<string, Queue<LocalTrack>> addedByHash =
                new Dictionary<string, Queue<LocalTrack>>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in added)
            {
                if (string.IsNullOrEmpty(track.ContentHash)) continue;
                Queue<LocalTrack> queue;
                if (!addedByHash.TryGetValue(track.ContentHash, out queue))
                {
                    queue = new Queue<LocalTrack>();
                    addedByHash[track.ContentHash] = queue;
                }
                queue.Enqueue(track);
            }

            HashSet<string> claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<LocalTrack> remove = new List<LocalTrack>();
            foreach (LocalTrack existing in index.Tracks)
            {
                if (seen.Contains(existing.TrackId)) continue;
                LibraryFolder folder = index.FolderForPath(existing.Path);
                string root = folder != null ? folder.Root : existing.FolderRoot;
                if (offlineRoots.Contains(LibraryIndex.NormalizeRoot(root)))
                {
                    existing.Status = LocalTrackStatus.Offline;
                    result.Offline++;
                    continue;
                }

                bool relinked = false;
                Queue<LocalTrack> candidates;
                if (!string.IsNullOrEmpty(existing.ContentHash)
                    && addedByHash.TryGetValue(existing.ContentHash, out candidates))
                {
                    while (candidates.Count > 0)
                    {
                        LocalTrack replacement = candidates.Dequeue();
                        if (claimed.Contains(replacement.TrackId)) continue;
                        CopyMetadata(existing, replacement);
                        existing.Path = replacement.Path;
                        existing.FolderRoot = replacement.FolderRoot;
                        existing.Size = replacement.Size;
                        existing.MTimeUtcTicks = replacement.MTimeUtcTicks;
                        existing.LastSeenAtUtcTicks = now;
                        claimed.Add(replacement.TrackId);
                        remove.Add(replacement);
                        seen.Add(existing.TrackId);
                        result.Relinked++;
                        result.Added--;
                        relinked = true;
                        break;
                    }
                }
                if (relinked) continue;
                existing.Status = LocalTrackStatus.Missing;
                result.Missing++;
            }
            foreach (LocalTrack track in remove) index.Tracks.Remove(track);

            AssignAlbumArt(index);
            index.LastScanAtUtcTicks = now;
            result.Total = index.Tracks.Count;
            return result;
        }

        private static List<FileCandidate> DedupeCandidates(List<FileCandidate> files)
        {
            Dictionary<string, FileCandidate> unique =
                new Dictionary<string, FileCandidate>(StringComparer.OrdinalIgnoreCase);
            foreach (FileCandidate file in files)
            {
                FileCandidate known;
                if (!unique.TryGetValue(file.Path, out known)
                    || LibraryIndex.NormalizeRoot(file.FolderRoot).Length
                        > LibraryIndex.NormalizeRoot(known.FolderRoot).Length)
                    unique[file.Path] = file;
            }
            return new List<FileCandidate>(unique.Values);
        }

        private static LocalTrack PreferredRecord(LocalTrack a, LocalTrack b)
        {
            bool aOk = a.Status == LocalTrackStatus.Ok;
            bool bOk = b.Status == LocalTrackStatus.Ok;
            if (aOk != bOk) return aOk ? a : b;
            if (a.LastSeenAtUtcTicks != b.LastSeenAtUtcTicks)
                return a.LastSeenAtUtcTicks > b.LastSeenAtUtcTicks ? a : b;
            return a.AddedAtUtcTicks >= b.AddedAtUtcTicks ? a : b;
        }

        private static void Enumerate(string root, bool recursive, string folderRoot,
            List<FileCandidate> files, ref bool partial)
        {
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFiles(root); }
            catch
            {
                partial = true;
                return;
            }
            foreach (string file in entries)
            {
                try
                {
                    if (!Extensions.Contains(Path.GetExtension(file))) continue;
                    FileInfo info = new FileInfo(file);
                    FileAttributes attributes = info.Attributes;
                    if ((attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                    if ((attributes & FileAttributes.System) == FileAttributes.System) continue;
                    FileCandidate candidate = new FileCandidate();
                    candidate.Path = LibraryIndex.NormalizePath(file);
                    candidate.FolderRoot = folderRoot;
                    candidate.Size = info.Length;
                    candidate.MTimeTicks = info.LastWriteTimeUtc.Ticks;
                    files.Add(candidate);
                }
                catch { partial = true; }
            }
            if (!recursive) return;
            IEnumerable<string> directories;
            try { directories = Directory.EnumerateDirectories(root); }
            catch
            {
                partial = true;
                return;
            }
            foreach (string directory in directories)
            {
                string name = Path.GetFileName(directory);
                if (string.Equals(name, "$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "System Volume Information", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    FileAttributes attributes = File.GetAttributes(directory);
                    if ((attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                    if ((attributes & FileAttributes.System) == FileAttributes.System) continue;
                }
                catch { partial = true; continue; }
                Enumerate(directory, true, folderRoot, files, ref partial);
            }
        }

        private static void ApplyTags(LocalTrack record, TagData tags, string path, string folderRoot)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            string nameTitle = name;
            string nameArtist = "";
            int split = name.LastIndexOf(" - ", StringComparison.Ordinal);
            if (split > 0 && split + 3 < name.Length)
            {
                nameTitle = name.Substring(0, split).Trim();
                nameArtist = name.Substring(split + 3).Trim();
            }

            if (tags != null)
            {
                if (!string.IsNullOrEmpty(tags.Title)) record.Title = tags.Title;
                if (!string.IsNullOrEmpty(tags.Artist)) record.Artist = tags.Artist;
                if (!string.IsNullOrEmpty(tags.Album)) record.Album = tags.Album;
                if (!string.IsNullOrEmpty(tags.AlbumArtist)) record.AlbumArtist = tags.AlbumArtist;
                if (!string.IsNullOrEmpty(tags.Genre)) record.Genre = tags.Genre;
                if (tags.TrackNo > 0) record.TrackNo = tags.TrackNo;
                if (tags.DiscNo > 0) record.DiscNo = tags.DiscNo;
                if (tags.Year > 0) record.Year = tags.Year;
                if (tags.DurationTicks > 0) record.DurationTicks = tags.DurationTicks;
                if (tags.Bitrate > 0) record.Bitrate = tags.Bitrate;
                if (!string.IsNullOrEmpty(tags.Codec)) record.Codec = tags.Codec;
            }

            if (string.IsNullOrEmpty(record.Title)) record.Title = nameTitle;
            if (string.IsNullOrEmpty(record.Artist)) record.Artist = nameArtist;
            if (string.IsNullOrEmpty(record.Album))
            {
                string parent = Path.GetDirectoryName(path);
                string root = LibraryIndex.NormalizeRoot(folderRoot);
                if (!string.IsNullOrEmpty(parent)
                    && !string.Equals(LibraryIndex.NormalizeRoot(parent), root,
                        StringComparison.OrdinalIgnoreCase))
                    record.Album = Path.GetFileName(parent);
            }
            if (string.IsNullOrEmpty(record.AlbumArtist)) record.AlbumArtist = record.Artist;
            if (string.IsNullOrEmpty(record.Codec))
                record.Codec = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        }

        private static void CopyMetadata(LocalTrack target, LocalTrack source)
        {
            target.ContentHash = source.ContentHash;
            target.Title = source.Title;
            target.Artist = source.Artist;
            target.Album = source.Album;
            target.AlbumArtist = source.AlbumArtist;
            target.Genre = source.Genre;
            target.TrackNo = source.TrackNo;
            target.DiscNo = source.DiscNo;
            target.Year = source.Year;
            target.DurationTicks = source.DurationTicks;
            target.Codec = source.Codec;
            target.Bitrate = source.Bitrate;
            target.ArtKey = source.ArtKey;
            target.Status = source.Status;
            target.Error = source.Error;
        }

        private static void AssignAlbumArt(LibraryIndex index)
        {
            Dictionary<string, string> albumArt =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in index.Tracks)
            {
                if (string.IsNullOrEmpty(track.ArtKey)) continue;
                string key = track.AlbumKey();
                if (key.Length == 0) continue;
                if (!albumArt.ContainsKey(key)) albumArt[key] = track.ArtKey;
            }
            foreach (LocalTrack track in index.Tracks)
            {
                if (!string.IsNullOrEmpty(track.ArtKey)) continue;
                string key = track.AlbumKey();
                if (key.Length == 0) continue;
                string artKey;
                if (albumArt.TryGetValue(key, out artKey)) track.ArtKey = artKey;
            }
        }

        private static bool IsOnline(string root)
        {
            try
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return false;
                string pathRoot = Path.GetPathRoot(root);
                if (!string.IsNullOrEmpty(pathRoot) && pathRoot.Length >= 2 && pathRoot[1] == ':')
                {
                    DriveInfo drive = new DriveInfo(pathRoot);
                    return drive.IsReady;
                }
                return true;
            }
            catch { return false; }
        }

        private static FileAttributes GetAttributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch { return FileAttributes.Normal; }
        }

        private static bool IsCloudOnly(FileAttributes attributes)
        {
            if ((attributes & FileAttributes.Offline) == FileAttributes.Offline) return true;
            return ((int)attributes & RecallOnDataAccess) != 0;
        }

        private static string ComputeHash(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
            catch { return null; }
        }

        private static void Report(Action<ScanProgress> progress, string stage,
            int current, int total, string detail)
        {
            if (progress == null) return;
            ScanProgress value = new ScanProgress();
            value.Stage = stage;
            value.Current = current;
            value.Total = total;
            value.Detail = detail;
            progress(value);
        }

        private sealed class FileCandidate
        {
            public string Path;
            public string FolderRoot;
            public long Size;
            public long MTimeTicks;
        }

        private sealed class RefreshItem
        {
            public FileCandidate Candidate;
            public LocalTrack Existing;
        }
    }
}
