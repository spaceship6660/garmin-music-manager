using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class LibraryIndexTests
    {
        [Test]
        public static void AddFolderIsIdempotentForSameRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "gmm-index", "music");
            LibraryIndex index = new LibraryIndex();
            LibraryFolder first = index.AddFolder(root, true);
            LibraryFolder again = index.AddFolder(root.ToUpperInvariant(), true);
            Check.True(first != null && again != null, "same root returns folder");
            Check.Equal(1, index.Folders.Count, "folder count");
        }

        [Test]
        public static void AddFolderRejectsChildOfRecursiveRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "gmm-index", "music");
            LibraryIndex index = new LibraryIndex();
            Check.True(index.AddFolder(root, true) != null, "parent added");
            Check.True(index.AddFolder(Path.Combine(root, "sub"), true) == null,
                "child of recursive root rejected");
            Check.Equal(1, index.Folders.Count, "folder count");
        }

        [Test]
        public static void AddFolderRejectsParentOfExistingRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "gmm-index", "music");
            LibraryIndex index = new LibraryIndex();
            Check.True(index.AddFolder(Path.Combine(root, "sub"), true) != null, "child added");
            Check.True(index.AddFolder(root, true) == null,
                "parent of existing root rejected");
            Check.Equal(1, index.Folders.Count, "folder count");
        }

        [Test]
        public static void AddFolderAllowsChildOfFlatRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "gmm-index", "music");
            LibraryIndex index = new LibraryIndex();
            Check.True(index.AddFolder(root, false) != null, "flat root added");
            Check.True(index.AddFolder(Path.Combine(root, "sub"), true) != null,
                "child of flat root allowed");
            Check.Equal(2, index.Folders.Count, "folder count");
        }
    }
}
