using System.Collections.Generic;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class M3uTests
    {
        [Test]
        public static void ParseSkipsCommentsAndHandlesSlashes()
        {
            string text = "\uFEFF#EXTM3U\r\n\r\nMusic/a.mp3\r\n# comment\r\nMusic\\b.mp3\r\n";
            IList<PlaylistEntry> entries = M3uCodec.Parse(text, "Music");
            Check.Equal(2, entries.Count, "count");
            Check.Equal("Music\\a.mp3", entries[0].Path, "a");
            Check.Equal("Music\\b.mp3", entries[1].Path, "b");
        }

        [Test]
        public static void ParseStripsVolumePrefix()
        {
            IList<PlaylistEntry> entries = M3uCodec.Parse("0:/MUSIC/A/x.MP3\r\n", "Music");
            Check.Equal("MUSIC\\A\\x.MP3", entries[0].Path, "volume prefix");
        }

        [Test]
        public static void ParseResolvesBareFileNameToPlaylistFolder()
        {
            IList<PlaylistEntry> entries = M3uCodec.Parse("c.mp3\r\n", "Music");
            Check.Equal("Music\\c.mp3", entries[0].Path, "bare");
        }

        [Test]
        public static void ParsePreservesInvalidLineAsDangling()
        {
            IList<PlaylistEntry> entries = M3uCodec.Parse("..\\..\\Garmin\\x.bin\r\n", "Music");
            Check.Equal(1, entries.Count, "kept");
            Check.True(entries[0].IsDangling, "dangling");
        }

        [Test]
        public static void WriteUsesCrlf()
        {
            Check.Equal("Music\\a.mp3\r\nMusic\\b.mp3\r\n",
                M3uCodec.Write(new string[] { "Music\\a.mp3", "Music\\b.mp3" }), "write");
        }
    }
}
