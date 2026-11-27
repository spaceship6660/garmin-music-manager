using System;
using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class LibraryStoreTests
    {
        [Test]
        public static void SavesAndLoadsLibrary()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "library.json");
                LibraryStore store = new LibraryStore(path);
                LibraryIndex index = new LibraryIndex();
                index.AddFolder(Path.Combine(dir, "Music"), true);
                LocalTrack track = new LocalTrack();
                track.TrackId = "T1";
                track.Path = Path.Combine(dir, "Music", "a.mp3");
                track.FolderRoot = Path.Combine(dir, "Music");
                track.Title = "Title";
                track.ContentHash = "hash";
                track.Status = LocalTrackStatus.Ok;
                index.Tracks.Add(track);
                store.Save(index);

                LibraryIndex loaded = store.Load();
                Check.Equal(1, loaded.Folders.Count, "folders");
                Check.Equal(1, loaded.Tracks.Count, "tracks");
                Check.Equal("T1", loaded.Tracks[0].TrackId, "id");
                Check.Equal("Title", loaded.Tracks[0].Title, "title");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void CorruptFileIsBackedUpAndReplaced()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "library.json");
                File.WriteAllText(path, "not json");
                LibraryStore store = new LibraryStore(path);
                LibraryIndex index = store.Load();
                Check.Equal(0, index.Tracks.Count, "empty index");
                string[] backups = Directory.GetFiles(dir, "library.json.corrupt-*");
                Check.Equal(1, backups.Length, "corrupt backup");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }
    }
}
