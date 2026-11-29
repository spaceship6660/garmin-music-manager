using System;
using System.Collections.Generic;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Core.Import
{
    public enum ImportItemStatus
    {
        New,
        AlreadyOnDevice,
        SuspectedAlready,
        Conflict,
        Unsupported,
        Unavailable,
        Suspicious,
        Duplicate,
        NoSpace
    }

    public sealed class ImportOptions
    {
        public string ConflictPolicy { get; set; }
        public bool CreatePlaylist { get; set; }
        public string PlaylistName { get; set; }
        public bool IncludeSuspected { get; set; }

        public ImportOptions()
        {
            ConflictPolicy = "skip";
            PlaylistName = "";
        }
    }

    public sealed class ImportItem
    {
        public LocalTrack Local { get; set; }
        public ImportItemStatus Status { get; set; }
        public string TargetPath { get; set; }
        public string ExistingPath { get; set; }
        public string Reason { get; set; }
        public long Size { get; set; }

        public ImportItem()
        {
            TargetPath = "";
            ExistingPath = "";
            Reason = "";
        }
    }

    public sealed class ImportPlaylistGroup
    {
        public string Name { get; set; }
        public string Root { get; set; }
        public List<LocalTrack> Tracks { get; set; }

        public ImportPlaylistGroup()
        {
            Name = "";
            Root = "";
            Tracks = new List<LocalTrack>();
        }
    }

    public sealed class ImportPlaylistPlan
    {
        public string Name { get; set; }
        public List<ImportItem> Items { get; set; }
        public List<string> ReplaceObjectIds { get; set; }

        public ImportPlaylistPlan()
        {
            Name = "";
            Items = new List<ImportItem>();
            ReplaceObjectIds = new List<string>();
        }
    }

    public sealed class ImportPlaylistOutcome
    {
        public string Name { get; set; }
        public int Entries { get; set; }
        public string Error { get; set; }

        public ImportPlaylistOutcome()
        {
            Name = "";
            Error = "";
        }
    }

    public sealed class ImportPlan
    {
        public List<ImportItem> Items { get; set; }
        public ImportOptions Options { get; set; }
        public List<ImportPlaylistPlan> Playlists { get; set; }
        public ulong FreeSpace { get; set; }
        public long NewBytes { get; set; }
        public bool HasSpace { get; set; }

        public ImportPlan()
        {
            Items = new List<ImportItem>();
            Options = new ImportOptions();
            Playlists = new List<ImportPlaylistPlan>();
            HasSpace = true;
        }

        public int Count(ImportItemStatus status)
        {
            int count = 0;
            foreach (ImportItem item in Items)
                if (item.Status == status) count++;
            return count;
        }

        public IList<ImportItem> Importable
        {
            get
            {
                List<ImportItem> list = new List<ImportItem>();
                foreach (ImportItem item in Items)
                    if (item.Status == ImportItemStatus.New) list.Add(item);
                return list;
            }
        }

        public int PlaylistEligibleCount
        {
            get
            {
                int count = 0;
                foreach (ImportItem item in Items)
                    if (item.Status == ImportItemStatus.New
                        || item.Status == ImportItemStatus.AlreadyOnDevice
                        || item.Status == ImportItemStatus.Conflict
                        || item.Status == ImportItemStatus.SuspectedAlready
                        || item.Status == ImportItemStatus.Duplicate)
                        count++;
                return count;
            }
        }
    }

    public sealed class ImportProgress
    {
        public string Stage { get; set; }
        public int Current { get; set; }
        public int Total { get; set; }
        public string Detail { get; set; }

        public ImportProgress()
        {
            Stage = "";
            Detail = "";
        }
    }

    public sealed class ImportOutcome
    {
        public ImportItem Item { get; set; }
        public bool Success { get; set; }
        public string DevicePath { get; set; }
        public string Error { get; set; }

        public ImportOutcome()
        {
            DevicePath = "";
            Error = "";
        }
    }

    public sealed class ImportResult
    {
        public List<ImportOutcome> Outcomes { get; set; }
        public int Succeeded { get; set; }
        public int Failed { get; set; }
        public int Skipped { get; set; }
        public long BytesWritten { get; set; }
        public bool Cancelled { get; set; }
        public string PlaylistName { get; set; }
        public string PlaylistError { get; set; }
        public List<ImportPlaylistOutcome> Playlists { get; set; }
        public string Error { get; set; }

        public ImportResult()
        {
            Outcomes = new List<ImportOutcome>();
            PlaylistName = "";
            PlaylistError = "";
            Playlists = new List<ImportPlaylistOutcome>();
            Error = "";
        }
    }
}
