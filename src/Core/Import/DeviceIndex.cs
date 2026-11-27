using System;
using System.Collections.Generic;
using GarminMusicManager.Core.Scan;

namespace GarminMusicManager.Core.Import
{
    public sealed class DeviceIndex
    {
        public string PnpId { get; set; }
        public string StorageObjectId { get; set; }
        public ulong FreeSpace { get; set; }
        public List<TrackInfo> Tracks { get; set; }
        public List<PlaylistInfo> Playlists { get; set; }

        public DeviceIndex()
        {
            PnpId = "";
            StorageObjectId = "";
            Tracks = new List<TrackInfo>();
            Playlists = new List<PlaylistInfo>();
        }

        public static DeviceIndex FromReport(ScanReport report, string pnpId,
            string storageObjectId, ulong freeSpace)
        {
            DeviceIndex index = new DeviceIndex();
            index.PnpId = pnpId ?? "";
            index.StorageObjectId = storageObjectId ?? "";
            index.FreeSpace = freeSpace;
            if (report != null)
            {
                if (report.Tracks != null) index.Tracks.AddRange(report.Tracks);
                if (report.Playlists != null) index.Playlists.AddRange(report.Playlists);
            }
            return index;
        }

        public TrackInfo FindByPath(string path)
        {
            string key = Normalize(path);
            foreach (TrackInfo track in Tracks)
                if (string.Equals(Normalize(track.Path), key, StringComparison.OrdinalIgnoreCase))
                    return track;
            return null;
        }

        public TrackInfo FindBySizeDuration(long size, long durationTicks)
        {
            foreach (TrackInfo track in Tracks)
                if ((long)track.Size == size && track.DurationTicks == durationTicks)
                    return track;
            return null;
        }

        private static string Normalize(string path)
        {
            try { return DevicePaths.Normalize(path); }
            catch (ArgumentException) { return path ?? ""; }
        }
    }
}
