using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public enum LocalTrackStatus { Ok, Missing, Offline, CloudOnly, Unreadable, Suspicious }
    public enum LibraryFolderStatus { Online, Offline, Partial }

    public sealed class LibraryFolder
    {
        public string Root { get; set; }
        public bool Recursive { get; set; }
        public long AddedAtUtcTicks { get; set; }
        public long LastScanAtUtcTicks { get; set; }
        public LibraryFolderStatus Status { get; set; }

        public LibraryFolder()
        {
            Root = "";
            Recursive = true;
            Status = LibraryFolderStatus.Offline;
        }
    }

    public sealed class LocalTrack
    {
        public string TrackId { get; set; }
        public string FolderRoot { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public long MTimeUtcTicks { get; set; }
        public string ContentHash { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string AlbumArtist { get; set; }
        public string Genre { get; set; }
        public int TrackNo { get; set; }
        public int DiscNo { get; set; }
        public int Year { get; set; }
        public long DurationTicks { get; set; }
        public string Codec { get; set; }
        public int Bitrate { get; set; }
        public string ArtKey { get; set; }
        public LocalTrackStatus Status { get; set; }
        public string Error { get; set; }
        public long AddedAtUtcTicks { get; set; }
        public long LastSeenAtUtcTicks { get; set; }

        public LocalTrack()
        {
            TrackId = "";
            FolderRoot = "";
            Path = "";
            ContentHash = "";
            Title = "";
            Artist = "";
            Album = "";
            AlbumArtist = "";
            Genre = "";
            Codec = "";
            ArtKey = "";
            Error = "";
            Status = LocalTrackStatus.Missing;
        }

        public string DisplayTitle()
        {
            return string.IsNullOrEmpty(Title) ? System.IO.Path.GetFileNameWithoutExtension(Path) : Title;
        }

        public string DisplayArtist()
        {
            return string.IsNullOrEmpty(Artist) ? "未知艺人" : Artist;
        }

        public string DisplayAlbum()
        {
            return string.IsNullOrEmpty(Album) ? "未知专辑" : Album;
        }

        public string AlbumKey()
        {
            if (string.IsNullOrEmpty(Album)) return "";
            string artist = string.IsNullOrEmpty(AlbumArtist) ? Artist : AlbumArtist;
            return (artist ?? "") + "\u0001" + Album;
        }
    }

    public sealed class LibrarySettings
    {
        public string ImportPathTemplate { get; set; }
        public string ConflictPolicy { get; set; }
        public bool SkipExistingOnDevice { get; set; }

        public LibrarySettings()
        {
            ImportPathTemplate = "AlbumArtist\\Album\\FileName";
            ConflictPolicy = "Skip";
            SkipExistingOnDevice = true;
        }
    }

    public sealed class LibraryIndex
    {
        public int Version { get; set; }
        public List<LibraryFolder> Folders { get; set; }
        public List<LocalTrack> Tracks { get; set; }
        public LibrarySettings Settings { get; set; }
        public long LastScanAtUtcTicks { get; set; }

        public LibraryIndex()
        {
            Version = 1;
            Folders = new List<LibraryFolder>();
            Tracks = new List<LocalTrack>();
            Settings = new LibrarySettings();
        }

        public LibraryFolder FindFolder(string root)
        {
            string key = NormalizeRoot(root);
            foreach (LibraryFolder folder in Folders)
                if (string.Equals(NormalizeRoot(folder.Root), key, StringComparison.OrdinalIgnoreCase))
                    return folder;
            return null;
        }

        public LibraryFolder AddFolder(string root, bool recursive)
        {
            LibraryFolder existing = FindFolder(root);
            if (existing != null)
            {
                existing.Recursive = recursive;
                return existing;
            }
            if (FindOverlap(root, recursive) != null) return null;
            LibraryFolder folder = new LibraryFolder();
            folder.Root = NormalizeRoot(root);
            folder.Recursive = recursive;
            folder.AddedAtUtcTicks = DateTime.UtcNow.Ticks;
            folder.Status = LibraryFolderStatus.Online;
            Folders.Add(folder);
            return folder;
        }

        public LibraryFolder FindOverlap(string root, bool recursive)
        {
            string key = NormalizeRoot(root);
            if (key.Length == 0) return null;
            foreach (LibraryFolder folder in Folders)
            {
                string other = NormalizeRoot(folder.Root);
                if (other.Length == 0) continue;
                if (string.Equals(other, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (IsUnder(key, other) && folder.Recursive) return folder;
                if (recursive && IsUnder(other, key)) return folder;
            }
            return null;
        }

        public int RemoveFolder(string root)
        {
            string key = NormalizeRoot(root);
            LibraryFolder folder = FindFolder(root);
            if (folder != null) Folders.Remove(folder);
            int removed = 0;
            for (int i = Tracks.Count - 1; i >= 0; i--)
            {
                LocalTrack track = Tracks[i];
                if (string.Equals(NormalizeRoot(track.FolderRoot), key, StringComparison.OrdinalIgnoreCase)
                    || IsUnder(track.Path, key))
                {
                    Tracks.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }

        public LocalTrack FindTrack(string path)
        {
            string key = NormalizePath(path);
            foreach (LocalTrack track in Tracks)
                if (string.Equals(NormalizePath(track.Path), key, StringComparison.OrdinalIgnoreCase))
                    return track;
            return null;
        }

        public LibraryFolder FolderForPath(string path)
        {
            string normalized = NormalizePath(path);
            LibraryFolder best = null;
            int bestLength = -1;
            foreach (LibraryFolder folder in Folders)
            {
                string root = NormalizeRoot(folder.Root);
                if (IsUnder(normalized, root) && root.Length > bestLength)
                {
                    best = folder;
                    bestLength = root.Length;
                }
            }
            return best;
        }

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try { return Path.GetFullPath(path).TrimEnd('\\', '/'); }
            catch { return path.TrimEnd('\\', '/'); }
        }

        public static string NormalizeRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try { return Path.GetFullPath(path).TrimEnd('\\', '/'); }
            catch { return path.TrimEnd('\\', '/'); }
        }

        public static bool IsUnder(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            string p = NormalizePath(path);
            string r = NormalizeRoot(root);
            if (r.Length == 0) return false;
            return string.Equals(p, r, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
