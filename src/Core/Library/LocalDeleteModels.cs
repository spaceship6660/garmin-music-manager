using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core.Library
{
    public enum LocalDeleteTargetKind { File, Folder, WatchedRoot }

    public sealed class LocalDeleteSelection
    {
        public List<LocalTrack> Tracks { get; set; }
        public List<string> Folders { get; set; }
        public List<LibraryFolder> WatchedRoots { get; set; }

        public LocalDeleteSelection()
        {
            Tracks = new List<LocalTrack>();
            Folders = new List<string>();
            WatchedRoots = new List<LibraryFolder>();
        }
    }

    public sealed class LocalDeleteTarget
    {
        public LocalDeleteTargetKind Kind { get; set; }
        public string Path { get; set; }
        public int TrackCount { get; set; }
        public long Bytes { get; set; }
        public bool Exists { get; set; }

        public LocalDeleteTarget()
        {
            Path = "";
        }
    }

    public sealed class LocalDeletePlan
    {
        public List<LocalTrack> Tracks { get; set; }
        public List<string> Files { get; set; }
        public List<string> Folders { get; set; }
        public List<LibraryFolder> WatchedRoots { get; set; }
        public List<LocalDeleteTarget> Targets { get; set; }
        public long Bytes { get; set; }
        public int Missing { get; set; }
        public int TrackCount { get; set; }
        public bool HasFolderTargets { get; set; }
        public bool CanRecycle { get; set; }
        public string BlockedReason { get; set; }

        public LocalDeletePlan()
        {
            Tracks = new List<LocalTrack>();
            Files = new List<string>();
            Folders = new List<string>();
            WatchedRoots = new List<LibraryFolder>();
            Targets = new List<LocalDeleteTarget>();
            CanRecycle = true;
            BlockedReason = "";
        }

        public bool IsEmpty
        {
            get
            {
                return Tracks.Count == 0 && Files.Count == 0 && Folders.Count == 0
                    && WatchedRoots.Count == 0;
            }
        }

        public bool HasDiskTargets
        {
            get { return Files.Count > 0 || Folders.Count > 0; }
        }
    }

    public sealed class LocalDeleteFailure
    {
        public string Path { get; set; }
        public string Error { get; set; }
        public bool IsFolder { get; set; }

        public LocalDeleteFailure()
        {
            Path = "";
            Error = "";
        }
    }

    public sealed class LocalDeleteResult
    {
        public List<string> DeletedFiles { get; set; }
        public List<string> DeletedFolders { get; set; }
        public List<LocalDeleteFailure> Failed { get; set; }
        public bool Cancelled { get; set; }

        public LocalDeleteResult()
        {
            DeletedFiles = new List<string>();
            DeletedFolders = new List<string>();
            Failed = new List<LocalDeleteFailure>();
        }
    }

    public sealed class LocalDeleteProgress
    {
        public string Stage { get; set; }
        public int Current { get; set; }
        public int Total { get; set; }
        public string Detail { get; set; }

        public LocalDeleteProgress()
        {
            Stage = "";
            Detail = "";
        }
    }
}