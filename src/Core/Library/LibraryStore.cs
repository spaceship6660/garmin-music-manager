using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Library
{
    public sealed class LibraryStore
    {
        private readonly string _path;

        public string Path { get { return _path; } }

        public static string DefaultPath
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GarminMusicManager", "library.json");
            }
        }

        public LibraryStore() : this(null) { }

        public LibraryStore(string path)
        {
            _path = string.IsNullOrEmpty(path) ? DefaultPath : path;
        }

        public LibraryIndex Load()
        {
            try
            {
                if (!File.Exists(_path)) return new LibraryIndex();
                string json = File.ReadAllText(_path, Encoding.UTF8);
                LibraryIndex index = new JavaScriptSerializer().Deserialize<LibraryIndex>(json);
                if (index == null) return new LibraryIndex();
                if (index.Folders == null) index.Folders = new System.Collections.Generic.List<LibraryFolder>();
                if (index.Tracks == null) index.Tracks = new System.Collections.Generic.List<LocalTrack>();
                if (index.Settings == null) index.Settings = new LibrarySettings();
                return index;
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(_path))
                        File.Copy(_path, _path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                            true);
                }
                catch { }
                return new LibraryIndex();
            }
        }

        public void Save(LibraryIndex index)
        {
            if (index == null) throw new ArgumentNullException("index");
            string dir = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = new JavaScriptSerializer().Serialize(index);
            string temp = _path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(_path))
            {
                try { File.Copy(_path, _path + ".bak", true); }
                catch { }
                try { File.Replace(temp, _path, null); }
                catch
                {
                    File.Copy(temp, _path, true);
                    File.Delete(temp);
                }
            }
            else
            {
                File.Move(temp, _path);
            }
        }
    }
}
