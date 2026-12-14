using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Scan
{
    // 上一次成功读取手表时枚举到的对象数，用于下次读取时估算进度与剩余时间。
    // 只做估算，不参与任何写入判定；文件缺失或损坏时返回空基线。
    public sealed class ScanBaseline
    {
        public string PnpId { get; set; }
        public int ObjectCount { get; set; }
        public int TrackCount { get; set; }
        public int PlaylistCount { get; set; }
        public string RecordedAt { get; set; }

        public ScanBaseline()
        {
            PnpId = "";
            RecordedAt = "";
        }

        public static string PathFor(string pnpId)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager", "devices");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, Hash(pnpId).Substring(0, 16) + ".scan.json");
        }

        public static ScanBaseline Load(string pnpId)
        {
            return LoadFrom(PathFor(pnpId), pnpId);
        }

        public static ScanBaseline LoadFrom(string path, string pnpId)
        {
            ScanBaseline empty = new ScanBaseline();
            empty.PnpId = pnpId ?? "";
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return empty;
                ScanBaseline baseline = new JavaScriptSerializer()
                    .Deserialize<ScanBaseline>(File.ReadAllText(path, Encoding.UTF8));
                if (baseline == null) return empty;
                if (baseline.ObjectCount < 0) baseline.ObjectCount = 0;
                if (baseline.TrackCount < 0) baseline.TrackCount = 0;
                baseline.PnpId = pnpId ?? "";
                return baseline;
            }
            catch
            {
                return empty;
            }
        }

        public static void Save(ScanBaseline baseline)
        {
            if (baseline == null || string.IsNullOrEmpty(baseline.PnpId)) return;
            SaveTo(PathFor(baseline.PnpId), baseline);
        }

        public static void SaveTo(string path, ScanBaseline baseline)
        {
            if (baseline == null || string.IsNullOrEmpty(path)) return;
            try
            {
                baseline.RecordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, new JavaScriptSerializer().Serialize(baseline),
                    new UTF8Encoding(false));
            }
            catch
            {
                // 进度估算失败不影响读取本身。
            }
        }

        private static string Hash(string value)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
