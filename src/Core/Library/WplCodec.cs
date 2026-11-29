using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace GarminMusicManager.Core.Library
{
    public sealed class WplEntry
    {
        public string Source { get; set; }
        public string Path { get; set; }

        public WplEntry()
        {
            Source = "";
            Path = "";
        }
    }

    public sealed class WplPlaylist
    {
        public string FilePath { get; set; }
        public string Name { get; set; }
        public List<WplEntry> Entries { get; set; }

        public WplPlaylist()
        {
            FilePath = "";
            Name = "";
            Entries = new List<WplEntry>();
        }
    }

    public static class WplCodec
    {
        public static string PlaylistsFolder()
        {
            string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (string.IsNullOrEmpty(music)) return "";
            return System.IO.Path.Combine(music, "Playlists");
        }

        public static WplPlaylist Read(string path)
        {
            WplPlaylist playlist = new WplPlaylist();
            playlist.FilePath = System.IO.Path.GetFullPath(path);
            XmlDocument document = new XmlDocument();
            document.Load(path);
            XmlNode title = document.SelectSingleNode("/smil/head/title");
            playlist.Name = title != null && !string.IsNullOrEmpty(title.InnerText)
                ? title.InnerText.Trim()
                : System.IO.Path.GetFileNameWithoutExtension(path);
            string dir = System.IO.Path.GetDirectoryName(path);
            XmlNodeList media = document.SelectNodes("/smil/body/seq/media");
            if (media != null)
            {
                foreach (XmlNode node in media)
                {
                    if (node.Attributes == null) continue;
                    XmlAttribute src = node.Attributes["src"];
                    if (src == null || string.IsNullOrEmpty(src.Value)) continue;
                    WplEntry entry = new WplEntry();
                    entry.Source = src.Value;
                    entry.Path = Resolve(src.Value, dir);
                    playlist.Entries.Add(entry);
                }
            }
            return playlist;
        }

        public static void Write(string path, string title, IEnumerable<string> sources)
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            List<string> items = new List<string>();
            foreach (string source in sources)
                if (!string.IsNullOrEmpty(source)) items.Add(source);

            XmlWriterSettings settings = new XmlWriterSettings();
            settings.Encoding = new UTF8Encoding(false);
            settings.OmitXmlDeclaration = true;
            settings.Indent = true;
            settings.IndentChars = "    ";
            using (XmlWriter writer = XmlWriter.Create(path, settings))
            {
                writer.WriteProcessingInstruction("wpl", "version=\"1.0\"");
                writer.WriteStartElement("smil");
                writer.WriteStartElement("head");
                WriteMeta(writer, "Generator", "Garmin Music Manager");
                WriteMeta(writer, "ItemCount", items.Count.ToString());
                if (!string.IsNullOrEmpty(title))
                {
                    writer.WriteStartElement("title");
                    writer.WriteString(title);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
                writer.WriteStartElement("body");
                writer.WriteStartElement("seq");
                foreach (string source in items)
                {
                    writer.WriteStartElement("media");
                    writer.WriteAttributeString("src", source);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.Flush();
            }
        }

        public static string AllocateFile(string folder, string name)
        {
            Directory.CreateDirectory(folder);
            string baseName = SafeFileName(name);
            string file = System.IO.Path.Combine(folder, baseName + ".wpl");
            int suffix = 2;
            while (File.Exists(file))
            {
                file = System.IO.Path.Combine(folder, baseName + " (" + suffix + ").wpl");
                suffix++;
            }
            return file;
        }

        private static void WriteMeta(XmlWriter writer, string name, string content)
        {
            writer.WriteStartElement("meta");
            writer.WriteAttributeString("name", name);
            writer.WriteAttributeString("content", content);
            writer.WriteEndElement();
        }

        private static string SafeFileName(string name)
        {
            string value = string.IsNullOrEmpty(name) ? "新建歌单" : name.Trim();
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                value = value.Replace(c, '_');
            if (value.Length == 0) value = "新建歌单";
            if (value.Length > 120) value = value.Substring(0, 120);
            return value;
        }

        private static string Resolve(string source, string dir)
        {
            try
            {
                if (source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                    return new Uri(source).LocalPath;
                if (System.IO.Path.IsPathRooted(source))
                    return System.IO.Path.GetFullPath(source);
                return System.IO.Path.GetFullPath(System.IO.Path.Combine(dir ?? "", source));
            }
            catch
            {
                return source;
            }
        }
    }
}