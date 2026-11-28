using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class FolderTrackOrderTests
    {
        private static LocalTrack Track(string name, long mtime)
        {
            LocalTrack track = new LocalTrack();
            track.Path = "F:\\Music\\" + name;
            track.MTimeUtcTicks = mtime;
            return track;
        }

        private static string NameAt(IList<LocalTrack> tracks, int index)
        {
            return Path.GetFileName(tracks[index].Path);
        }

        [Test]
        public static void UsesFileTimeWhenNamesAreNotNumbered()
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            tracks.Add(Track("B.mp3", 300));
            tracks.Add(Track("A.mp3", 100));
            tracks.Add(Track("C.mp3", 200));
            FolderTrackOrder.Sort(tracks);
            Check.Equal("A.mp3", NameAt(tracks, 0), "first");
            Check.Equal("C.mp3", NameAt(tracks, 1), "second");
            Check.Equal("B.mp3", NameAt(tracks, 2), "third");
        }

        [Test]
        public static void UsesFileNameWhenAllTracksAreNumbered()
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            tracks.Add(Track("02 B.mp3", 100));
            tracks.Add(Track("01 A.mp3", 300));
            FolderTrackOrder.Sort(tracks);
            Check.Equal("01 A.mp3", NameAt(tracks, 0), "first");
            Check.Equal("02 B.mp3", NameAt(tracks, 1), "second");
        }

        [Test]
        public static void NumericTitlesAreNotTrackNumbers()
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            tracks.Add(Track("17.mp3", 300));
            tracks.Add(Track("1989.mp3", 100));
            FolderTrackOrder.Sort(tracks);
            Check.Equal("1989.mp3", NameAt(tracks, 0), "early download first");
            Check.Equal("17.mp3", NameAt(tracks, 1), "late download last");
        }

        [Test]
        public static void EqualTimesFallBackToFileName()
        {
            List<LocalTrack> tracks = new List<LocalTrack>();
            tracks.Add(Track("B.mp3", 100));
            tracks.Add(Track("A.mp3", 100));
            FolderTrackOrder.Sort(tracks);
            Check.Equal("A.mp3", NameAt(tracks, 0), "first");
            Check.Equal("B.mp3", NameAt(tracks, 1), "second");
        }
    }
}