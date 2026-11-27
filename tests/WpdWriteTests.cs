using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class WpdWriteTests
    {
        private static FakeWpdSession Session()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry root = new WpdEntry();
            root.ObjectId = "D";
            root.Path = "Music";
            root.Name = "Music";
            root.IsFolder = true;
            fake.AddEntry(root);
            return fake;
        }

        [Test]
        public static void CreateFolderAddsChild()
        {
            FakeWpdSession fake = Session();
            string id = fake.CreateFolder("D", "Album");
            WpdEntry created = null;
            foreach (WpdEntry e in fake.EnumerateAll())
                if (e.ObjectId == id) created = e;
            Check.True(created != null, "created entry");
            Check.Equal("Music\\Album", created.Path, "path");
            Check.True(created.IsFolder, "folder");
        }

        [Test]
        public static void WriteFileStreamWritesBytesAndProgress()
        {
            FakeWpdSession fake = Session();
            byte[] data = new byte[] { 1, 2, 3, 4, 5 };
            List<long> progress = new List<long>();
            string id = fake.WriteFileStream("D", "x.mp3", new MemoryStream(data), data.Length,
                Guid.NewGuid(), delegate(long done, long total) { progress.Add(done); });
            Check.Equal(5, fake.LastWrittenBytes.Length, "bytes");
            Check.Equal(5L, progress[progress.Count - 1], "progress");
            Check.True(fake.ReadFile(id) != null, "file exists");
        }

        [Test]
        public static void WriteFileStreamMissingParentThrows()
        {
            FakeWpdSession fake = Session();
            bool threw = false;
            try
            {
                fake.WriteFileStream("NOPE", "x.mp3", new MemoryStream(new byte[1]), 1,
                    Guid.Empty, null);
            }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "missing parent must throw");
        }

        [Test]
        public static void WriteFileStreamFailureHookThrows()
        {
            FakeWpdSession fake = Session();
            fake.FailWrites.Add("x.mp3");
            bool threw = false;
            try
            {
                fake.WriteFileStream("D", "x.mp3", new MemoryStream(new byte[1]), 1,
                    Guid.Empty, null);
            }
            catch (COMException) { threw = true; }
            Check.True(threw, "failure hook must throw");
        }

        [Test]
        public static void ContentTypeGuidsAreDistinct()
        {
            Check.True(WpdContentTypes.Folder != WpdContentTypes.Audio, "folder/audio");
            Check.True(WpdContentTypes.Audio != WpdContentTypes.Playlist, "audio/playlist");
            Check.Equal("4ad2c85e-5e2e-4435-8866-47d9a1e4e2f6",
                WpdContentTypes.Audio.ToString(), "audio guid");
        }
    }
}
