using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Import
{
    public sealed class DeviceCopy
    {
        public string ContentHash { get; set; }
        public string TrackId { get; set; }
        public string DevicePath { get; set; }
        public long Size { get; set; }
        public long DurationTicks { get; set; }
        public long ImportedAtUtcTicks { get; set; }
        public long LastVerifiedAtUtcTicks { get; set; }

        public DeviceCopy()
        {
            ContentHash = "";
            TrackId = "";
            DevicePath = "";
        }
    }

    public sealed class DeviceLedger
    {
        public string PnpId { get; set; }
        public string StorageObjectId { get; set; }
        public List<DeviceCopy> Entries { get; set; }

        public DeviceLedger()
        {
            PnpId = "";
            StorageObjectId = "";
            Entries = new List<DeviceCopy>();
        }

        public static string PathFor(string pnpId)
        {
            string dir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager", "devices");
            Directory.CreateDirectory(dir);
            string key = Hash(pnpId ?? "");
            return System.IO.Path.Combine(dir, key.Substring(0, 16) + ".json");
        }

        public static DeviceLedger Load(string pnpId)
        {
            string path = PathFor(pnpId);
            try
            {
                if (!File.Exists(path)) return new DeviceLedger { PnpId = pnpId ?? "" };
                DeviceLedger ledger = new JavaScriptSerializer().Deserialize<DeviceLedger>(
                    File.ReadAllText(path, Encoding.UTF8));
                if (ledger == null) return new DeviceLedger { PnpId = pnpId ?? "" };
                if (ledger.Entries == null) ledger.Entries = new List<DeviceCopy>();
                ledger.PnpId = pnpId ?? "";
                return ledger;
            }
            catch
            {
                return new DeviceLedger { PnpId = pnpId ?? "" };
            }
        }

        public void Save()
        {
            string path = PathFor(PnpId);
            File.WriteAllText(path, new JavaScriptSerializer().Serialize(this),
                new UTF8Encoding(false));
        }

        public DeviceCopy FindByHash(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return null;
            foreach (DeviceCopy copy in Entries)
                if (string.Equals(copy.ContentHash, hash, StringComparison.OrdinalIgnoreCase))
                    return copy;
            return null;
        }

        public void Upsert(DeviceCopy copy)
        {
            if (copy == null || string.IsNullOrEmpty(copy.ContentHash)) return;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (string.Equals(Entries[i].ContentHash, copy.ContentHash,
                    StringComparison.OrdinalIgnoreCase))
                {
                    Entries[i] = copy;
                    return;
                }
            }
            Entries.Add(copy);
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
