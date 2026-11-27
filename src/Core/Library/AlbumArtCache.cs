using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;

namespace GarminMusicManager.Core.Library
{
    public sealed class AlbumArtCache
    {
        private readonly string _root;
        private readonly object _sync = new object();

        public string Root { get { return _root; } }

        public AlbumArtCache() : this(null) { }

        public AlbumArtCache(string root)
        {
            _root = string.IsNullOrEmpty(root)
                ? System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GarminMusicManager", "artcache")
                : root;
            Directory.CreateDirectory(_root);
        }

        public string Save(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            string key = Hash(data);
            string target = System.IO.Path.Combine(_root, key + ".jpg");
            lock (_sync)
            {
                if (File.Exists(target)) return key;
                string temp = target + ".tmp";
                try
                {
                    using (MemoryStream memory = new MemoryStream(data))
                    using (Image source = Image.FromStream(memory))
                    {
                        if (source.Width <= 0 || source.Height <= 0) return "";
                        int side = Math.Min(source.Width, source.Height);
                        int sx = (source.Width - side) / 2;
                        int sy = (source.Height - side) / 2;
                        using (Bitmap bitmap = new Bitmap(300, 300))
                        {
                            using (Graphics graphics = Graphics.FromImage(bitmap))
                            {
                                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                graphics.DrawImage(source, new Rectangle(0, 0, 300, 300),
                                    sx, sy, side, side, GraphicsUnit.Pixel);
                            }
                            bitmap.Save(temp, ImageFormat.Jpeg);
                        }
                    }
                    if (File.Exists(target)) File.Delete(temp);
                    else File.Move(temp, target);
                    return key;
                }
                catch
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch { }
                    return "";
                }
            }
        }

        public string GetPath(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            string path = System.IO.Path.Combine(_root, key + ".jpg");
            return File.Exists(path) ? path : "";
        }

        private static string Hash(byte[] data)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
