using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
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
        public int EnumerateCalls;
        public readonly HashSet<string> FailDeletes = new HashSet<string>();
        public readonly HashSet<string> DeleteThenFail = new HashSet<string>();
        public readonly HashSet<string> FailWrites = new HashSet<string>();
        public byte[] LastWrittenBytes;
        public Guid LastWriteContentType;

        public void Open(string pnpDeviceId) { }

        public IList<WpdEntry> EnumerateAll() { EnumerateCalls++; return _entries; }

        public IList<WpdEntry> EnumerateAll(Action<int> progress)
        {
            return EnumerateAll(progress, CancellationToken.None);
        }

        public IList<WpdEntry> EnumerateAll(Action<int> progress, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            EnumerateCalls++;
            if (progress != null) progress(_entries.Count);
            return _entries;
        }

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

        public string CreateFolder(string parentObjectId, string name)
        {
            WpdEntry parent = Find(parentObjectId);
            if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
            if (!parent.IsFolder) throw new InvalidOperationException("parent is not a folder: " + parentObjectId);
            string id = "W" + (_next++).ToString();
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = parentObjectId;
            entry.Name = name;
            entry.OriginalFileName = name;
            entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
            entry.IsFolder = true;
            _entries.Add(entry);
            return id;
        }

        public string WriteFileStream(string parentObjectId, string name, Stream source,
            long length, Guid contentType, Action<long, long> progress)
        {
            if (FailWrites.Contains(name)) throw new COMException("simulated write failure: " + name);
            WpdEntry parent = Find(parentObjectId);
            if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
            if (!parent.IsFolder) throw new InvalidOperationException("parent is not a folder: " + parentObjectId);
            byte[] data = new byte[(int)length];
            int offset = 0;
            while (offset < data.Length)
            {
                int read = source.Read(data, offset, data.Length - offset);
                if (read <= 0) break;
                offset += read;
                if (progress != null) progress(offset, length);
            }
            if (offset != data.Length)
                throw new InvalidOperationException("short read: expected " + length + " got " + offset);
            string id = "G" + (_next++).ToString();
            _files[id] = data;
            LastWrittenBytes = data;
            LastWriteContentType = contentType;
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = parentObjectId;
            entry.Name = name;
            entry.OriginalFileName = name;
            entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
            entry.Size = (ulong)data.Length;
            entry.ContentType = contentType.ToString();
            _entries.Add(entry);
            return id;
        }

        private WpdEntry Find(string objectId)
        {
            foreach (WpdEntry entry in _entries)
                if (entry.ObjectId == objectId) return entry;
            return null;
        }

        public ulong GetFreeSpace() { return 1024UL * 1024UL * 1024UL; }

        public void Dispose() { }
    }
}
