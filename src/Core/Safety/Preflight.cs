using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Safety
{
    public static class Preflight
    {
        private static Mutex _mutex;

        public static void AcquireSingleInstance()
        {
            bool created;
            try
            {
                _mutex = new Mutex(true, "Global\\GarminMusicManagerWrite", out created);
            }
            catch (UnauthorizedAccessException)
            {
                // Global objects may require privileges unavailable to interactive users.
                _mutex = new Mutex(true, "GarminMusicManagerWrite", out created);
            }
            if (!created)
            {
                try { _mutex.Dispose(); }
                catch { }
                _mutex = null;
                throw new InvalidOperationException("Another GarminMusicManager write operation is running.");
            }
        }

        public static void ReleaseSingleInstance()
        {
            if (_mutex == null) return;
            try { _mutex.ReleaseMutex(); }
            catch { }
            try { _mutex.Dispose(); }
            catch { }
            _mutex = null;
        }

        public static void RefuseIfExpressRunning()
        {
            Process[] processes = Process.GetProcessesByName("express");
            try
            {
                if (processes.Length > 0)
                    throw new InvalidOperationException("Garmin Express is running. Close it before writing to the watch.");
            }
            finally
            {
                foreach (Process process in processes) process.Dispose();
            }
        }
    }

    public sealed class WriteApproval
    {
        public string PnpId { get; set; }
        public string StorageObjectId { get; set; }
        public string IssuedUtc { get; set; }
        public string Nonce { get; set; }

        public WriteApproval()
        {
            PnpId = "";
            StorageObjectId = "";
            IssuedUtc = "";
            Nonce = "";
        }
    }

    public static class WriteApprovalStore
    {
        public static void Issue(string pnpId, string storageObjectId)
        {
            WriteApproval approval = new WriteApproval();
            approval.PnpId = pnpId;
            approval.StorageObjectId = storageObjectId;
            approval.IssuedUtc = DateTime.UtcNow.ToString("o");
            approval.Nonce = Guid.NewGuid().ToString("N");
            File.WriteAllText(ApprovalPath(), new JavaScriptSerializer().Serialize(approval),
                new UTF8Encoding(false));
        }

        public static void Require(string pnpId, string storageObjectId)
        {
            if (!File.Exists(ApprovalPath()))
                throw new InvalidOperationException("No write approval. Run test-write --confirm first.");
            WriteApproval approval = new JavaScriptSerializer()
                .Deserialize<WriteApproval>(File.ReadAllText(ApprovalPath()));
            if (approval.PnpId != pnpId || approval.StorageObjectId != storageObjectId)
                throw new InvalidOperationException(
                    "Write approval belongs to a different device or storage. Re-run test-write.");
            DateTime issued = DateTime.Parse(approval.IssuedUtc, null,
                System.Globalization.DateTimeStyles.RoundtripKind);
            if (DateTime.UtcNow - issued > TimeSpan.FromHours(2))
                throw new InvalidOperationException("Write approval expired. Re-run test-write.");
        }

        public static bool Exists()
        {
            return File.Exists(ApprovalPath());
        }

        private static string ApprovalPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GarminMusicManager");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "write-approval.json");
        }
    }
}
