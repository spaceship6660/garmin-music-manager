using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Scan
{
    public static class DeviceScanner
    {
        public static ScanReport Scan(IWpdSession session, GarminPaths paths)
        {
            return Scan(session, paths, null, CancellationToken.None);
        }

        public static ScanReport Scan(IWpdSession session, GarminPaths paths, Action<int> onObject)
        {
            return Scan(session, paths, onObject, CancellationToken.None);
        }

        public static ScanReport Scan(IWpdSession session, GarminPaths paths, Action<int> onObject,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            IList<WpdEntry> all = session.EnumerateAll(onObject, token);
            Dictionary<string, TrackInfo> tracksByPath =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            List<PlaylistInfo> playlists = new List<PlaylistInfo>();
            List<TrackInfo> tracks = new List<TrackInfo>();

            foreach (WpdEntry e in all)
            {
                // 歌单内容需要逐个读设备文件，这一步同样要能被取消打断。
                token.ThrowIfCancellationRequested();
                if (e.IsFolder || e.ObjectId == session.StorageObjectId) continue;
                string fileName = string.IsNullOrEmpty(e.OriginalFileName) ? e.Name : e.OriginalFileName;
                string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
                if (IsUnder(e.Path, paths.TrackRoot) && paths.AudioExtensions.Contains(ext))
                {
                    TrackInfo t = new TrackInfo();
                    t.ObjectId = e.ObjectId;
                    t.Path = e.Path;
                    t.Size = e.Size;
                    // WPD_MEDIA_DURATION is reported in milliseconds.
                    t.DurationTicks = e.DurationTicks > 0
                        ? (long)e.DurationTicks * TimeSpan.TicksPerMillisecond
                        : 0;
                    t.Title = string.IsNullOrEmpty(e.MediaTitle)
                        ? Path.GetFileNameWithoutExtension(e.Path)
                        : e.MediaTitle;
                    t.Artist = e.MediaArtist ?? "";
                    t.Album = e.MediaAlbum ?? "";
                    t.Genre = e.MediaGenre ?? "";
                    tracks.Add(t);
                    tracksByPath[t.Path] = t;
                }
                else if (IsUnder(e.Path, paths.PlaylistRoot) && paths.PlaylistExtensions.Contains(ext))
                {
                    PlaylistInfo p = new PlaylistInfo();
                    p.File = e;
                    p.Name = Path.GetFileNameWithoutExtension(e.Path);
                    string text = session.ReadTextFile(e.ObjectId);
                    p.OriginalText = text;
                    string folder = Path.GetDirectoryName(e.Path.Replace('/', '\\'));
                    IList<PlaylistEntry> entries = M3uCodec.Parse(text, folder);
                    p.Entries.AddRange(entries);
                    playlists.Add(p);
                }
            }

            int ambiguous = 0, unresolved = 0;
            foreach (PlaylistInfo p in playlists)
            {
                string folder = Path.GetDirectoryName(p.File.Path.Replace('/', '\\'));
                foreach (PlaylistEntry entry in p.Entries)
                {
                    if (entry.IsDangling) { unresolved++; continue; }
                    TrackInfo rootTrack, relativeTrack;
                    bool rootHit = tracksByPath.TryGetValue(entry.Path, out rootTrack);
                    bool relativeHit = false;
                    string relativePath = null;
                    try
                    {
                        relativePath = DevicePaths.Normalize(folder + "\\" + entry.RawPath);
                        relativeHit = tracksByPath.TryGetValue(relativePath, out relativeTrack);
                    }
                    catch (ArgumentException) { relativeTrack = null; }
                    if (rootHit && relativeHit && !ReferenceEquals(rootTrack, relativeTrack))
                    {
                        entry.IsAmbiguous = true;
                        ambiguous++;
                    }
                    else if (rootHit) entry.Track = rootTrack;
                    else if (relativeHit) { entry.Track = relativeTrack; entry.Path = relativePath; }
                    else { entry.IsDangling = true; unresolved++; }
                }
            }

            PlaylistIndex index = PlaylistIndex.Build(playlists);
            List<TrackInfo> orphans = new List<TrackInfo>();
            foreach (TrackInfo t in tracks)
                if (index.GetReferenceCount(t.Path) == 0) orphans.Add(t);
            IList<DuplicateGroup> duplicates = DuplicateFinder.Find(tracks, index);

            ScanReport report = new ScanReport();
            report.DeviceName = session.DeviceName;
            report.StorageName = session.StorageName;
            report.TrackRoot = paths.TrackRoot;
            report.PlaylistRoot = paths.PlaylistRoot;
            report.TrackCount = tracks.Count;
            report.ObjectCount = all.Count;
            report.Tracks = tracks;
            report.PlaylistCount = playlists.Count;
            report.Playlists = playlists;
            report.Orphans = orphans;
            report.OrphanTrackCount = orphans.Count;
            report.Duplicates = new List<DuplicateGroup>(duplicates);
            report.DuplicateGroupCount = duplicates.Count;
            foreach (DuplicateGroup g in duplicates)
            {
                report.DuplicateExtraCount += g.Tracks.Count - 1;
                if (g.Verified) report.VerifiedDuplicateGroupCount++;
                else report.SuspectedDuplicateGroupCount++;
            }
            report.AmbiguousReferenceCount = ambiguous;
            report.UnresolvedReferenceCount = unresolved;
            report.ReferenceResolutionComplete = (ambiguous == 0 && unresolved == 0);
            foreach (PlaylistInfo p in playlists)
            {
                report.PlaylistEntryCount += p.Entries.Count;
                foreach (PlaylistEntry e in p.Entries)
                    if (e.IsDangling) report.DanglingEntryCount++;
            }
            foreach (TrackInfo t in tracks) report.TotalTrackBytes += (long)t.Size;
            return report;
        }

        private static bool IsUnder(string path, string root)
        {
            return DevicePaths.IsUnder(path, root);
        }
    }
}
