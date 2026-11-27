using System;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public sealed class TagData
    {
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string AlbumArtist { get; set; }
        public string Genre { get; set; }
        public int TrackNo { get; set; }
        public int DiscNo { get; set; }
        public int Year { get; set; }
        public long DurationTicks { get; set; }
        public int Bitrate { get; set; }
        public string Codec { get; set; }
        public byte[] Art { get; set; }

        public TagData()
        {
            Title = "";
            Artist = "";
            Album = "";
            AlbumArtist = "";
            Genre = "";
            Codec = "";
        }
    }

    public static class TagReader
    {
        public static TagData Read(string path)
        {
            TagLib.File file = null;
            try
            {
                file = TagLib.File.Create(path);
                TagData data = new TagData();
                data.Title = Clean(file.Tag.Title);
                data.Artist = Clean(file.Tag.FirstPerformer);
                data.Album = Clean(file.Tag.Album);
                string[] albumArtists = file.Tag.AlbumArtists;
                data.AlbumArtist = albumArtists != null && albumArtists.Length > 0
                    ? Clean(albumArtists[0]) : "";
                data.Genre = Clean(file.Tag.FirstGenre);
                data.TrackNo = (int)file.Tag.Track;
                data.DiscNo = (int)file.Tag.Disc;
                data.Year = (int)file.Tag.Year;
                if (file.Properties != null)
                {
                    data.DurationTicks = file.Properties.Duration.Ticks;
                    data.Bitrate = file.Properties.AudioBitrate;
                }
                data.Codec = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
                TagLib.IPicture[] pictures = file.Tag.Pictures;
                if (pictures != null && pictures.Length > 0
                    && pictures[0] != null && pictures[0].Data != null)
                    data.Art = pictures[0].Data.Data;
                return data;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (file != null)
                {
                    try { file.Dispose(); }
                    catch { }
                }
            }
        }

        private static string Clean(string value)
        {
            return value == null ? "" : value.Trim();
        }
    }
}
