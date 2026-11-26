using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public sealed class FakeWpdSession : IWpdSession
    {
        public string DeviceName { get { return "Fake"; } }
        public string StorageObjectId { get { return "STORAGE"; } }
        public string StorageName { get { return "Internal"; } }

        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();
        private readonly List<WpdEntry> _entries = new List<WpdEntry>();
        private int _next = 1;
        public readonly HashSet<string> FailDeletes = new HashSet<string>();
        public readonly HashSet<string> DeleteThenFail = new HashSet<string>();

        public void Open(string pnpDeviceId) { }

        public IList<WpdEntry> EnumerateAll() { return _entries; }

        public void AddEntry(WpdEntry e)
        {
            if (string.IsNullOrEmpty(e.OriginalFileName)) e.OriginalFileName = e.Name;
            _entries.Add(e);
        }

        public void AddFile(string objectId, byte[] data) { _files[objectId] = data; }

        public byte[] ReadFile(string objectId) { return _files[objectId]; }

        public string ReadTextFile(string objectId) { return Encoding.UTF8.GetString(_files[objectId]); }

        public string WriteTextFile(string parentObjectId, string name, string text)
        {
            WpdEntry parent = null;
            foreach (WpdEntry e in _entries)
                if (e.ObjectId == parentObjectId) parent = e;
            if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
            string id = "G" + (_next++).ToString();
            byte[] data = Encoding.UTF8.GetBytes(text);
            _files[id] = data;
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = parentObjectId;
            entry.Name = name;
            entry.OriginalFileName = name;
            entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
            entry.Size = (ulong)data.Length;
            _entries.Add(entry);
            return id;
        }

        public void DeleteObject(string objectId)
        {
            if (FailDeletes.Contains(objectId))
                throw new COMException("simulated delete failure: " + objectId);
            _files.Remove(objectId);
            _entries.RemoveAll(delegate(WpdEntry e) { return e.ObjectId == objectId; });
            if (DeleteThenFail.Contains(objectId))
                throw new COMException("simulated delete result: " + objectId);
        }

        public ulong GetFreeSpace() { return 1024UL * 1024UL * 1024UL; }

        public void Dispose() { }
    }
}
