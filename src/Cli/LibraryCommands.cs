using System;
using System.Collections.Generic;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Cli
{
    internal static class LibraryCommands
    {
        public static int AddFolder(string[] args)
        {
            string path = GetArg(args, "--path");
            if (string.IsNullOrEmpty(path))
            {
                Console.WriteLine("Usage: library-add --path <folder> [--flat]");
                return 2;
            }
            if (!System.IO.Directory.Exists(path))
            {
                Console.WriteLine("FOLDER_NOT_FOUND: " + path);
                return 5;
            }
            LibraryStore store = new LibraryStore();
            LibraryIndex index = store.Load();
            bool recursive = Array.IndexOf(args, "--flat") < 0;
            LibraryFolder folder = index.AddFolder(path, recursive);
            if (folder == null)
            {
                LibraryFolder overlap = index.FindOverlap(path, recursive);
                Console.WriteLine("FOLDER_OVERLAPS " + (overlap != null ? overlap.Root : ""));
                return 3;
            }
            store.Save(index);
            Console.WriteLine("LIBRARY_FOLDER_ADDED " + folder.Root + " recursive=" + folder.Recursive);
            return 0;
        }

        public static int RemoveFolder(string[] args)
        {
            string path = GetArg(args, "--path");
            if (string.IsNullOrEmpty(path))
            {
                Console.WriteLine("Usage: library-remove --path <folder>");
                return 2;
            }
            LibraryStore store = new LibraryStore();
            LibraryIndex index = store.Load();
            int removed = index.RemoveFolder(path);
            store.Save(index);
            Console.WriteLine("LIBRARY_FOLDER_REMOVED tracks=" + removed);
            return 0;
        }

        public static int Scan(string[] args)
        {
            LibraryStore store = new LibraryStore();
            LibraryIndex index = store.Load();
            if (index.Folders.Count == 0)
            {
                Console.WriteLine("LIBRARY_EMPTY: add a folder with library-add --path <folder>");
                return 0;
            }
            string last = "";
            LibraryScanResult result = LibraryScanner.Scan(index, new AlbumArtCache(),
                delegate(ScanProgress progress)
                {
                    if (progress.Stage != last || progress.Current == progress.Total
                        || progress.Current % 100 == 0)
                    {
                        last = progress.Stage;
                        Console.WriteLine(progress.Stage + " " + progress.Current + "/" + progress.Total);
                    }
                });
            store.Save(index);
            Console.WriteLine("LIBRARY_SCAN_OK total=" + result.Total
                + " added=" + result.Added + " updated=" + result.Updated
                + " relinked=" + result.Relinked + " missing=" + result.Missing
                + " offline=" + result.Offline + " cloudOnly=" + result.CloudOnly
                + " unreadable=" + result.Unreadable + " suspicious=" + result.Suspicious);
            Console.WriteLine("library=" + store.Path);
            return 0;
        }

        public static int List(string[] args)
        {
            LibraryStore store = new LibraryStore();
            LibraryIndex index = store.Load();
            string status = GetArg(args, "--status");
            int limit = 100;
            string limitText = GetArg(args, "--limit");
            if (!string.IsNullOrEmpty(limitText))
            {
                int parsed;
                if (int.TryParse(limitText, out parsed) && parsed > 0) limit = parsed;
            }
            int printed = 0;
            foreach (LocalTrack track in index.Tracks)
            {
                if (!string.IsNullOrEmpty(status)
                    && !string.Equals(track.Status.ToString(), status, StringComparison.OrdinalIgnoreCase))
                    continue;
                Console.WriteLine(track.Status + " | " + track.DisplayTitle()
                    + " | " + track.DisplayArtist() + " | " + track.DisplayAlbum()
                    + " | " + track.Path);
                printed++;
                if (printed >= limit) break;
            }
            Console.WriteLine("LIBRARY_LIST total=" + index.Tracks.Count + " printed=" + printed
                + " folders=" + index.Folders.Count);
            return 0;
        }

        private static string GetArg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
