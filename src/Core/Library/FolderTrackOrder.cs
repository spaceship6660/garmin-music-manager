using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace GarminMusicManager.Core.Library
{
    public static class FolderTrackOrder
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int StrCmpLogicalW(string x, string y);

        public static void Sort(IList<LocalTrack> tracks)
        {
            if (tracks == null || tracks.Count < 2) return;
            bool timeOrder = !AllNumbered(tracks);
            List<LocalTrack> list = new List<LocalTrack>(tracks);
            list.Sort(delegate(LocalTrack a, LocalTrack b)
            {
                return Compare(a, b, timeOrder);
            });
            for (int i = 0; i < list.Count; i++) tracks[i] = list[i];
        }

        private static bool AllNumbered(IList<LocalTrack> tracks)
        {
            foreach (LocalTrack track in tracks)
                if (!HasTrackNumberPrefix(
                    Path.GetFileNameWithoutExtension(track.Path).TrimStart()))
                    return false;
            return true;
        }

        private static bool HasTrackNumberPrefix(string name)
        {
            int digits = 0;
            while (digits < name.Length && char.IsDigit(name[digits])) digits++;
            if (digits == 0 || digits >= name.Length) return false;
            char next = name[digits];
            return next == ' ' || next == '-' || next == '.' || next == '_'
                || next == ')' || next == '、' || next == ']';
        }

        private static int Compare(LocalTrack a, LocalTrack b, bool timeOrder)
        {
            if (timeOrder && a.MTimeUtcTicks > 0 && b.MTimeUtcTicks > 0
                && a.MTimeUtcTicks != b.MTimeUtcTicks)
                return a.MTimeUtcTicks.CompareTo(b.MTimeUtcTicks);
            int cmp;
            try
            {
                cmp = StrCmpLogicalW(Path.GetFileName(a.Path) ?? "",
                    Path.GetFileName(b.Path) ?? "");
            }
            catch { cmp = 0; }
            if (cmp != 0) return cmp;
            return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
        }
    }
}