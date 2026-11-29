using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Wpd
{
    public interface IWpdSession : IDisposable
    {
        string DeviceName { get; }
        string StorageObjectId { get; }
        string StorageName { get; }
        void Open(string pnpDeviceId);
        IList<WpdEntry> EnumerateAll();
        IList<WpdEntry> EnumerateAll(Action<int> progress);
        byte[] ReadFile(string objectId);
        string ReadTextFile(string objectId);
        string WriteTextFile(string parentObjectId, string name, string text);
        string CreateFolder(string parentObjectId, string name);
        string WriteFileStream(string parentObjectId, string name, Stream source,
            long length, Guid contentType, Action<long, long> progress);
        void DeleteObject(string objectId);
        ulong GetFreeSpace();
    }
}
