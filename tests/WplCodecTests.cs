using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class WplCodecTests
    {
        [Test]
        public static void RoundTripPreservesEntriesAndTitle()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-wpl-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "list.wpl");
                List<string> sources = new List<string>();
                sources.Add(@"F:\Music\a & b.mp3");
                sources.Add(@"F:\Music\中文歌.mp3");
                WplCodec.Write(file, "我的歌单", sources);
                WplPlaylist playlist = WplCodec.Read(file);
                Check.Equal("我的歌单", playlist.Name, "title");
                Check.Equal(2, playlist.Entries.Count, "count");
                Check.Equal(Path.GetFullPath(@"F:\Music\a & b.mp3"), playlist.Entries[0].Path, "entry0");
                Check.Equal(Path.GetFullPath(@"F:\Music\中文歌.mp3"), playlist.Entries[1].Path, "entry1");
                string text = File.ReadAllText(file);
                Check.True(text.StartsWith("<?wpl", StringComparison.Ordinal), "header");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void ReadsRelativeAndFileUriSources()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-wpl-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "list.wpl");
                File.WriteAllText(file,
                    "<?wpl version=\"1.0\"?><smil><head><title>T</title></head><body><seq>"
                    + "<media src=\"sub\\a.mp3\"/>"
                    + "<media src=\"file:///C:/Music/b.mp3\"/>"
                    + "</seq></body></smil>", new System.Text.UTF8Encoding(false));
                WplPlaylist playlist = WplCodec.Read(file);
                Check.Equal("T", playlist.Name, "title");
                Check.Equal(Path.GetFullPath(Path.Combine(dir, "sub\\a.mp3")),
                    playlist.Entries[0].Path, "relative");
                Check.Equal(@"C:\Music\b.mp3", playlist.Entries[1].Path, "uri");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void AllocateFileAvoidsOverwrite()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-wpl-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string first = WplCodec.AllocateFile(dir, "歌单");
                Check.Equal(Path.Combine(dir, "歌单.wpl"), first, "first");
                WplCodec.Write(first, "歌单", new string[0]);
                string second = WplCodec.AllocateFile(dir, "歌单");
                Check.Equal(Path.Combine(dir, "歌单 (2).wpl"), second, "second");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }
    }
}