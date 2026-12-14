using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core
{
    public sealed class WpdDeviceInfo
    {
        public string PnpId { get; set; }
        public string FriendlyName { get; set; }
        public string Manufacturer { get; set; }

        public WpdDeviceInfo()
        {
            PnpId = "";
            FriendlyName = "";
            Manufacturer = "";
        }
    }

    public sealed class WpdEntry
    {
        public string ObjectId { get; set; }
        public string ParentId { get; set; }
        public string Name { get; set; }
        public string OriginalFileName { get; set; }
        public string Path { get; set; }
        public bool IsFolder { get; set; }
        public bool IsStorage { get; set; }
        public ulong Size { get; set; }
        public ulong DurationTicks { get; set; }
        public string MediaTitle { get; set; }
        public string MediaArtist { get; set; }
        public string MediaAlbum { get; set; }
        public string MediaGenre { get; set; }
        public string ContentType { get; set; }

        public WpdEntry()
        {
            ObjectId = "";
            ParentId = "";
            Name = "";
            OriginalFileName = "";
            Path = "";
            MediaTitle = "";
            MediaArtist = "";
            MediaAlbum = "";
            MediaGenre = "";
            ContentType = "";
        }
    }

    public sealed class TrackInfo
    {
        public string ObjectId { get; set; }
        public string Path { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string Genre { get; set; }
        public ulong Size { get; set; }
        public long DurationTicks { get; set; }

        public TrackInfo()
        {
            ObjectId = "";
            Path = "";
            Title = "";
            Artist = "";
            Album = "";
            Genre = "";
        }
    }

    public sealed class PlaylistEntry
    {
        public string RawLine { get; set; }
        public string RawPath { get; set; }
        public string Path { get; set; }
        public TrackInfo Track { get; set; }
        public bool IsDangling { get; set; }
        public bool IsAmbiguous { get; set; }

        public PlaylistEntry()
        {
            RawLine = "";
            RawPath = "";
            Path = "";
        }
    }

    public sealed class PlaylistInfo
    {
        public WpdEntry File { get; set; }
        public string Name { get; set; }
        public string OriginalText { get; set; }
        public List<PlaylistEntry> Entries { get; set; }

        public PlaylistInfo()
        {
            Name = "";
            OriginalText = "";
            Entries = new List<PlaylistEntry>();
        }
    }

    public sealed class DuplicateGroup
    {
        public List<TrackInfo> Tracks { get; set; }
        public TrackInfo Keeper { get; set; }
        public List<TrackInfo> Candidates { get; set; }
        public bool Verified { get; set; }

        public DuplicateGroup()
        {
            Tracks = new List<TrackInfo>();
            Candidates = new List<TrackInfo>();
            Verified = false;
        }
    }

    public sealed class ScanReport
    {
        public string DeviceName { get; set; }
        public string StorageName { get; set; }
        public string TrackRoot { get; set; }
        public string PlaylistRoot { get; set; }
        public int TrackCount { get; set; }
        // 枚举到的 WPD 对象总数（含目录/封面等），用于下次读取时估算进度。
        public int ObjectCount { get; set; }
        public int PlaylistCount { get; set; }
        public int PlaylistEntryCount { get; set; }
        public int DanglingEntryCount { get; set; }
        public int OrphanTrackCount { get; set; }
        public int DuplicateGroupCount { get; set; }
        public int DuplicateExtraCount { get; set; }
        public int SuspectedDuplicateGroupCount { get; set; }
        public int VerifiedDuplicateGroupCount { get; set; }
        public int AmbiguousReferenceCount { get; set; }
        public int UnresolvedReferenceCount { get; set; }
        public bool ReferenceResolutionComplete { get; set; }
        public long TotalTrackBytes { get; set; }
        public List<TrackInfo> Tracks { get; set; }
        public List<PlaylistInfo> Playlists { get; set; }
        public List<DuplicateGroup> Duplicates { get; set; }
        public List<TrackInfo> Orphans { get; set; }

        public ScanReport()
        {
            DeviceName = "";
            StorageName = "";
            TrackRoot = "";
            PlaylistRoot = "";
            Tracks = new List<TrackInfo>();
            Playlists = new List<PlaylistInfo>();
            Duplicates = new List<DuplicateGroup>();
            Orphans = new List<TrackInfo>();
        }
    }
}
