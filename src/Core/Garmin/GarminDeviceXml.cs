using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace GarminMusicManager.Core.Garmin
{
    public sealed class GarminPaths
    {
        public string TrackRoot { get; set; }
        public string PlaylistRoot { get; set; }
        public List<string> AudioExtensions { get; set; }
        public List<string> PlaylistExtensions { get; set; }
        public PathGuard Guard { get; set; }
        public PathGuard WriteGuard { get; set; }
        public bool RootTrusted { get; set; }

        public GarminPaths()
        {
            TrackRoot = "Music";
            PlaylistRoot = "Music";
            AudioExtensions = new List<string>();
            PlaylistExtensions = new List<string>();
            RootTrusted = false;
        }
    }

    public static class GarminDeviceXml
    {
        public static GarminPaths Parse(string xml)
        {
            GarminPaths result = new GarminPaths();
            List<string> tracks = new List<string>();
            List<string> lists = new List<string>();
            if (!string.IsNullOrEmpty(xml))
            {
                try
                {
                    XDocument doc = XDocument.Parse(xml);
                    foreach (XElement dt in Descendants(doc.Root, "DataType"))
                    {
                        string name = ChildValue(dt, "Name");
                        if (name != "MEDIA_TRACK" && name != "MEDIA_PLAYLIST") continue;
                        foreach (XElement file in Descendants(dt, "File"))
                        {
                            XElement location = Child(file, "Location");
                            if (location == null) continue;
                            string path = ChildValue(location, "Path");
                            string ext = ChildValue(location, "FileExtension");
                            if (!string.IsNullOrEmpty(path))
                            {
                                if (name == "MEDIA_TRACK") tracks.Add(path);
                                else lists.Add(path);
                            }
                            if (!string.IsNullOrEmpty(ext))
                            {
                                string dotted = ext.StartsWith(".", StringComparison.Ordinal) ? ext : "." + ext;
                                dotted = dotted.ToLowerInvariant();
                                if (name == "MEDIA_TRACK")
                                {
                                    if (!result.AudioExtensions.Contains(dotted)) result.AudioExtensions.Add(dotted);
                                }
                                else
                                {
                                    if (!result.PlaylistExtensions.Contains(dotted)) result.PlaylistExtensions.Add(dotted);
                                }
                            }
                        }
                    }
                }
                catch (Exception) { }
            }

            if (tracks.Count > 0) result.TrackRoot = DevicePaths.Normalize(tracks[0]);
            if (lists.Count > 0) result.PlaylistRoot = DevicePaths.Normalize(lists[0]);
            result.RootTrusted = (tracks.Count > 0 || lists.Count > 0)
                && IsSafeMediaRoot(result.TrackRoot) && IsSafeMediaRoot(result.PlaylistRoot);
            if (!result.RootTrusted)
            {
                result.TrackRoot = "Music";
                result.PlaylistRoot = "Music";
            }
            if (result.AudioExtensions.Count == 0)
                result.AudioExtensions.AddRange(new string[] { ".mp3", ".m4a", ".aac", ".flac", ".ogg", ".wav" });
            if (result.PlaylistExtensions.Count == 0)
                result.PlaylistExtensions.AddRange(new string[] { ".m3u", ".m3u8" });

            List<string> roots = new List<string>();
            if (!string.IsNullOrEmpty(result.TrackRoot)) roots.Add(result.TrackRoot);
            if (!string.IsNullOrEmpty(result.PlaylistRoot) && !roots.Contains(result.PlaylistRoot)) roots.Add(result.PlaylistRoot);
            result.Guard = new PathGuard(roots);
            result.WriteGuard = new PathGuard(roots, true);
            return result;
        }

        private static bool IsSafeMediaRoot(string root)
        {
            if (string.IsNullOrEmpty(root)) return false;
            if (root.StartsWith("\\", StringComparison.Ordinal) || root.StartsWith("/", StringComparison.Ordinal)) return false;
            if (root.IndexOf(':') >= 0) return false;
            if (root.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (root.IndexOf('\\') >= 0 || root.IndexOf('/') >= 0) return false;
            string[] reserved = { "Garmin", "System", "Primary", "Internal", "Apps", "Settings" };
            foreach (string r in reserved)
                if (string.Equals(root, r, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private static IEnumerable<XElement> Descendants(XElement element, string localName)
        {
            foreach (XElement e in element.Descendants())
                if (e.Name.LocalName == localName) yield return e;
        }

        private static XElement Child(XElement element, string localName)
        {
            foreach (XElement e in element.Elements())
                if (e.Name.LocalName == localName) return e;
            return null;
        }

        private static string ChildValue(XElement element, string localName)
        {
            XElement e = Child(element, localName);
            return e == null ? "" : e.Value;
        }
    }
}
