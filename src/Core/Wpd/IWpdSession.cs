using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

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

        // 可中断枚举。取消时抛 OperationCanceledException，让调用方真正停止遍历，
        // 而不是只放弃等待、留下一个仍占用设备的后台线程。
        IList<WpdEntry> EnumerateAll(Action<int> progress, CancellationToken token);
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
