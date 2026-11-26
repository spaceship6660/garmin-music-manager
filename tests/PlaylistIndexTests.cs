using System;
using System.Collections.Generic;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class PlaylistIndexTests
    {
        private static PlaylistInfo Pl(string name, params string[] paths)
        {
            PlaylistInfo p = new PlaylistInfo();
            p.Name = name;
            p.File = new WpdEntry();
            p.File.Path = "Music\\" + name + ".m3u8";
            foreach (string path in paths)
            {
                PlaylistEntry e = new PlaylistEntry();
                e.Path = path;
                e.RawPath = path;
                e.RawLine = path;
                p.Entries.Add(e);
            }
            p.OriginalText = string.Join("\r\n", paths) + "\r\n";
            return p;
        }

        [Test]
        public static void CountsSharedReferences()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3", "Music\\y.mp3"),
                Pl("B", "Music\\y.mp3")
            });
            Check.Equal(1, idx.GetReferenceCount("music\\x.mp3"), "x");
            Check.Equal(2, idx.GetReferenceCount("Music\\y.mp3"), "y");
        }

        [Test]
        public static void ExclusiveTracksOnlyRefCountOne()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3", "Music\\y.mp3"),
                Pl("B", "Music\\y.mp3")
            });
            IList<string> exclusive = idx.GetExclusiveTracks("Music\\A.m3u8");
            Check.Equal(1, exclusive.Count, "count");
            Check.Equal("Music\\x.mp3", exclusive[0], "x");
        }

        [Test]
        public static void ReportsPlaylistsReferencingTrack()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3"),
                Pl("B", "Music\\x.mp3")
            });
            IList<string> refs = idx.GetPlaylistsReferencing("Music\\x.mp3");
            Check.Equal(2, refs.Count, "refs");
        }

        [Test]
        public static void RewriteRemovesSelectedEntriesButKeepsComments()
        {
            PlaylistInfo a = Pl("A", "Music\\x.mp3", "Music\\y.mp3");
            a.OriginalText = "#EXTM3U\r\n#EXTINF:1,x\r\nMusic\\x.mp3\r\n# keep\r\nMusic\\y.mp3\r\n";
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] { a });
            HashSet<string> remove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            remove.Add("Music\\y.mp3");
            string text = idx.BuildRewrittenContent("Music\\A.m3u8", remove);
            Check.Equal("#EXTM3U\r\n#EXTINF:1,x\r\nMusic\\x.mp3\r\n# keep\r\n", text, "rewrite");
        }
    }
}
