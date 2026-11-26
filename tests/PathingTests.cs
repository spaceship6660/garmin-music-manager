using System;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class PathingTests
    {
        [Test]
        public static void NormalizeSlashesAndRelativeSegments()
        {
            Check.Equal("Music\\a\\b.mp3", DevicePaths.Normalize("./Music//a/./b.mp3"), "normalize");
            Check.Equal("Music\\b.mp3", DevicePaths.Normalize("Music\\a\\..\\b.mp3"), "dotdot");
        }

        [Test]
        public static void NormalizeRejectsEscape()
        {
            bool threw = false;
            try { DevicePaths.Normalize("..\\Garmin\\x"); }
            catch (ArgumentException) { threw = true; }
            Check.True(threw, "must reject ..");
        }

        [Test]
        public static void NormalizeVolumePrefix()
        {
            Check.Equal("MUSIC\\A\\x.MP3", DevicePaths.Normalize("0:/MUSIC/A/x.MP3"), "volume prefix");
        }

        [Test]
        public static void GuardAllowsOnlyRoots()
        {
            PathGuard guard = new PathGuard(new string[] { "Music" });
            Check.True(guard.IsAllowed("Music\\a.mp3"), "inside");
            Check.True(guard.IsAllowed("music\\a.mp3"), "case-insensitive");
            Check.True(!guard.IsAllowed("Garmin\\a.bin"), "outside");
            Check.True(!guard.IsAllowed("Music2\\a.mp3"), "prefix trap");
        }

        [Test]
        public static void WriteGuardRejectsAbsoluteAndParentSegments()
        {
            PathGuard guard = new PathGuard(new string[] { "Music" }, true);
            Check.True(!guard.IsAllowed("\\Garmin\\x"), "absolute");
            Check.True(!guard.IsAllowed("C:\\Garmin\\x"), "drive");
            Check.True(!guard.IsAllowed("Music\\..\\Garmin\\x"), "parent");
            Check.True(guard.IsAllowed("Music\\a.mp3"), "inside");
        }
    }
}
