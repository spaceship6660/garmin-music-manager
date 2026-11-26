using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Safety
{
    public sealed class BackupService
    {
        public string Root { get; private set; }

        public BackupService(string root)
        {
            Root = root;
            Directory.CreateDirectory(root);
        }

        public void BackupPlaylists(IWpdSession session, IEnumerable<PlaylistInfo> playlists)
        {
            string dir = Path.Combine(Root, "playlists");
            Directory.CreateDirectory(dir);
            List<Dictionary<string, string>> manifest = new List<Dictionary<string, string>>();
            foreach (PlaylistInfo playlist in playlists)
            {
                byte[] data = session.ReadFile(playlist.File.ObjectId);
                string safe = PathHash(playlist.File.Path) + ".m3u8";
                string target = Path.Combine(dir, safe);
                File.WriteAllBytes(target, data);
                byte[] check = File.ReadAllBytes(target);
                if (!BytesEqual(data, check))
                    throw new InvalidOperationException("Backup verification failed: " + playlist.File.Path);
                Dictionary<string, string> row = new Dictionary<string, string>();
                row["path"] = playlist.File.Path;
                row["objectId"] = playlist.File.ObjectId;
                row["backupFile"] = safe;
                manifest.Add(row);
            }
            File.WriteAllText(Path.Combine(Root, "playlists.json"),
                new JavaScriptSerializer().Serialize(manifest), new UTF8Encoding(false));
        }

        public void WritePlan(object plan)
        {
            File.WriteAllText(Path.Combine(Root, "plan.json"),
                new JavaScriptSerializer().Serialize(plan), new UTF8Encoding(false));
        }

        public void WriteResult(object result)
        {
            File.WriteAllText(Path.Combine(Root, "result.json"),
                new JavaScriptSerializer().Serialize(result), new UTF8Encoding(false));
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        private static string PathHash(string path)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(path));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
