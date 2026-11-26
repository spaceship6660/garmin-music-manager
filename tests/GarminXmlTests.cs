using GarminMusicManager.Core.Garmin;

namespace GarminMusicManager.Tests
{
    public static class GarminXmlTests
    {
        private const string Xml = @"<Device xmlns='http://www.garmin.com/xmlschemas/GarminDevice/v2'>
  <MassStorageMode>
    <DataType>
      <Name>MEDIA_TRACK</Name>
      <Files><File><Location><Path>Music</Path><FileExtension>mp3</FileExtension></Location><TransferDirection>InputToUnit</TransferDirection></File></Files>
    </DataType>
    <DataType>
      <Name>MEDIA_PLAYLIST</Name>
      <Files><File><Location><Path>Music</Path><FileExtension>m3u8</FileExtension></Location><TransferDirection>InputToUnit</TransferDirection></File></Files>
    </DataType>
  </MassStorageMode>
</Device>";

        [Test]
        public static void ParsesRootsAndExtensions()
        {
            GarminPaths paths = GarminDeviceXml.Parse(Xml);
            Check.Equal("Music", paths.TrackRoot, "track root");
            Check.Equal("Music", paths.PlaylistRoot, "playlist root");
            Check.True(paths.AudioExtensions.Contains(".mp3"), "mp3");
            Check.True(paths.PlaylistExtensions.Contains(".m3u8"), "m3u8");
            Check.True(paths.Guard.IsAllowed("Music\\a.mp3"), "guard");
            Check.True(paths.RootTrusted, "trusted root");
        }

        [Test]
        public static void FallsBackToMusicWhenMissing()
        {
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            Check.Equal("Music", paths.TrackRoot, "fallback track");
            Check.Equal("Music", paths.PlaylistRoot, "fallback playlist");
        }

        [Test]
        public static void UntrustedRootFallsBack()
        {
            string xml = "<Device><MassStorageMode><DataType><Name>MEDIA_TRACK</Name><Files><File><Location><Path>Garmin</Path></Location></File></Files></DataType></MassStorageMode></Device>";
            GarminPaths paths = GarminDeviceXml.Parse(xml);
            Check.True(!paths.RootTrusted, "Garmin root must be untrusted");
            Check.Equal("Music", paths.TrackRoot, "fallback track");
            Check.True(!paths.WriteGuard.IsAllowed("Garmin\\x.bin"), "write guard");
        }
    }
}
