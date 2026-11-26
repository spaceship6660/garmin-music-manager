using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core.Wpd
{
    public interface IWpdSession : IDisposable
    {
        string DeviceName { get; }
        string StorageObjectId { get; }
        string StorageName { get; }
        void Open(string pnpDeviceId);
        IList<WpdEntry> EnumerateAll();
        byte[] ReadFile(string objectId);
        string ReadTextFile(string objectId);
        string WriteTextFile(string parentObjectId, string name, string text);
        void DeleteObject(string objectId);
        ulong GetFreeSpace();
    }
}
