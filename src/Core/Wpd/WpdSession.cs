using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Api = GarminMusicManager.Core.Wpd.Interop.Api;
using Types = GarminMusicManager.Core.Wpd.Interop.Types;

namespace GarminMusicManager.Core.Wpd
{
    public sealed class WpdSession : IWpdSession
    {
        private Api.PortableDeviceClass _device;
        private Api.IPortableDeviceContent _content;
        private Api.IPortableDeviceProperties _properties;
        private Api.IPortableDeviceResources _resources;
        private string _deviceName;

        public string DeviceName { get { return _deviceName; } }
        public string StorageObjectId { get; private set; }
        public string StorageName { get; private set; }

        public WpdSession()
        {
            _deviceName = "";
            StorageObjectId = "";
            StorageName = "";
        }

        public void Open(string pnpDeviceId)
        {
            WpdRetry.RetryRead<bool>(delegate
            {
                CloseDevice();
                OpenOnce(pnpDeviceId);
                return true;
            }, 3);
        }

        private void OpenOnce(string pnpDeviceId)
        {
            _device = new Api.PortableDeviceClass();
            Api.IPortableDeviceValues clientInfo =
                (Api.IPortableDeviceValues)(object)new Types.PortableDeviceValuesClass();
            _device.Open(pnpDeviceId, clientInfo);
            _device.Content(out _content);
            _content.Properties(out _properties);
            _content.Transfer(out _resources);
            _deviceName = pnpDeviceId;
            SelectStorage();
        }

        private void CloseDevice()
        {
            if (_device != null)
            {
                try { _device.Close(); }
                catch { }
                try { Marshal.ReleaseComObject(_device); }
                catch { }
                _device = null;
            }
            _content = null;
            _properties = null;
            _resources = null;
        }

        private void SelectStorage()
        {
            List<string> storages = new List<string>();
            foreach (string id in WpdRawInterop.EnumerateChildIds(_content, "DEVICE", 16))
            {
                WpdEntry e = ReadEntry(id, new WpdEntry());
                if (e.IsStorage) storages.Add(id);
            }
            if (storages.Count == 0) throw new InvalidOperationException("No WPD storage found");
            foreach (string id in storages)
            {
                if (FindChildByName(id, "Music") != null)
                {
                    StorageObjectId = id;
                    StorageName = ReadEntry(id, new WpdEntry()).Name;
                    return;
                }
            }
            StorageObjectId = storages[0];
            StorageName = ReadEntry(storages[0], new WpdEntry()).Name;
        }

        public IList<WpdEntry> EnumerateAll()
        {
            return EnumerateAll(null, CancellationToken.None);
        }

        public IList<WpdEntry> EnumerateAll(Action<int> progress)
        {
            return EnumerateAll(progress, CancellationToken.None);
        }

        public IList<WpdEntry> EnumerateAll(Action<int> progress, CancellationToken token)
        {
            return WpdRetry.RetryRead<IList<WpdEntry>>(delegate
            {
                return EnumerateAllCore(progress, token);
            }, 3);
        }

        private IList<WpdEntry> EnumerateAllCore(Action<int> progress, CancellationToken token)
        {
            // 每一轮 WPD 往返前都检查一次取消，保证取消后能在一次对象读取内退出。
            token.ThrowIfCancellationRequested();
            List<WpdEntry> all = new List<WpdEntry>();
            WpdEntry root = ReadEntry(StorageObjectId, new WpdEntry());
            root.Path = "";
            root.IsFolder = true;
            all.Add(root);
            Queue<WpdEntry> queue = new Queue<WpdEntry>();
            queue.Enqueue(root);
            int reported = 0;
            while (queue.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                WpdEntry parent = queue.Dequeue();
                foreach (string childId in WpdRawInterop.EnumerateChildIds(_content, parent.ObjectId, 16))
                {
                    token.ThrowIfCancellationRequested();
                    WpdEntry child = ReadEntry(childId, parent);
                    all.Add(child);
                    if (progress != null && all.Count - reported >= 32)
                    {
                        reported = all.Count;
                        progress(all.Count);
                    }
                    if (child.IsFolder) queue.Enqueue(child);
                }
            }
            if (progress != null) progress(all.Count);
            return all;
        }

        private WpdEntry ReadEntry(string objectId, WpdEntry parent)
        {
            Api.IPortableDeviceValues values = GetValues(objectId,
                WpdKeys.ObjectName, WpdKeys.ObjectOriginalFileName, WpdKeys.ObjectContentType,
                WpdKeys.ObjectSize);
            string name = TryGetString(values, WpdKeys.ObjectName);
            string original = TryGetString(values, WpdKeys.ObjectOriginalFileName);
            string filePart = string.IsNullOrEmpty(original) ? name : original;
            string effectiveName = string.IsNullOrEmpty(name) ? filePart : name;
            Guid contentType = TryGetGuid(values, WpdKeys.ObjectContentType);
            Guid category = Guid.Empty;
            if (contentType == WpdGuids.FunctionalObject)
            {
                try
                {
                    Api.IPortableDeviceValues extra = GetValues(objectId, WpdKeys.FunctionalObjectCategory);
                    category = TryGetGuid(extra, WpdKeys.FunctionalObjectCategory);
                }
                catch (COMException) { }
            }

            WpdEntry e = new WpdEntry();
            e.ObjectId = objectId;
            e.ParentId = parent.ObjectId;
            e.Name = effectiveName ?? "";
            e.OriginalFileName = original ?? "";
            e.Path = parent.Path.Length == 0 ? (filePart ?? "") : parent.Path + "\\" + (filePart ?? "");
            e.ContentType = contentType.ToString();
            e.Size = TryGetULong(values, WpdKeys.ObjectSize);
            e.IsFolder = contentType == WpdGuids.Folder
                || (contentType == WpdGuids.FunctionalObject && category == WpdGuids.FunctionalCategoryStorage);
            e.IsStorage = contentType == WpdGuids.FunctionalObject && category == WpdGuids.FunctionalCategoryStorage;
            if (!e.IsFolder)
            {
                try
                {
                    Api.IPortableDeviceValues media = GetValues(objectId,
                        WpdKeys.MediaTitle, WpdKeys.MediaDuration, WpdKeys.MediaArtist,
                        WpdKeys.MediaAlbum, WpdKeys.MediaGenre);
                    e.MediaTitle = TryGetString(media, WpdKeys.MediaTitle);
                    e.MediaArtist = TryGetString(media, WpdKeys.MediaArtist);
                    e.MediaAlbum = TryGetString(media, WpdKeys.MediaAlbum);
                    e.MediaGenre = TryGetString(media, WpdKeys.MediaGenre);
                    e.DurationTicks = TryGetULong(media, WpdKeys.MediaDuration);
                }
                catch (COMException) { }
            }
            return e;
        }

        public string ReadDeviceXml()
        {
            WpdEntry garmin = FindChildByName(StorageObjectId, "Garmin");
            if (garmin == null) return "";
            WpdEntry xml = FindChildByName(garmin.ObjectId, "GarminDevice.xml");
            return xml == null ? "" : ReadTextFile(xml.ObjectId);
        }

        private Api.IPortableDeviceValues GetValues(string objectId, params Api._tagpropertykey[] keys)
        {
            return WpdRetry.RetryRead<Api.IPortableDeviceValues>(delegate
            {
                Api.IPortableDeviceKeyCollection keyCollection =
                    (Api.IPortableDeviceKeyCollection)(object)new Types.PortableDeviceKeyCollectionClass();
                foreach (Api._tagpropertykey key in keys)
                {
                    Api._tagpropertykey copy = key;
                    keyCollection.Add(ref copy);
                }
                Api.IPortableDeviceValues values;
                _properties.GetValues(objectId, keyCollection, out values);
                return values;
            }, 3);
        }

        private static string TryGetString(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try
            {
                Api._tagpropertykey local = key;
                string value;
                values.GetStringValue(ref local, out value);
                return value;
            }
            catch (COMException) { return null; }
        }

        private static Guid TryGetGuid(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try
            {
                Api._tagpropertykey local = key;
                Guid value;
                values.GetGuidValue(ref local, out value);
                return value;
            }
            catch (COMException) { return Guid.Empty; }
        }

        private static ulong TryGetULong(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try
            {
                Api._tagpropertykey local = key;
                ulong value;
                values.GetUnsignedLargeIntegerValue(ref local, out value);
                return value;
            }
            catch (COMException) { return 0; }
        }

        private WpdEntry FindChildByName(string parentId, string name)
        {
            return WpdRetry.RetryRead<WpdEntry>(delegate
            {
                foreach (string id in WpdRawInterop.EnumerateChildIds(_content, parentId, 16))
                {
                    WpdEntry e = ReadEntry(id, new WpdEntry());
                    if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(e.OriginalFileName, name, StringComparison.OrdinalIgnoreCase))
                        return e;
                }
                return null;
            }, 3);
        }

        public byte[] ReadFile(string objectId)
        {
            return ReadResource(objectId, WpdKeys.ResourceDefault);
        }

        private byte[] ReadResource(string objectId, Api._tagpropertykey resourceKey)
        {
            return WpdRetry.RetryRead<byte[]>(delegate
            {
                Api._tagpropertykey key = resourceKey;
                uint bufferSize = 0;
                Api.IStream apiStream;
                _resources.GetStream(objectId, ref key, 0, ref bufferSize, out apiStream);
                System.Runtime.InteropServices.ComTypes.IStream stream =
                    (System.Runtime.InteropServices.ComTypes.IStream)apiStream;
                try
                {
                    MemoryStream memory = new MemoryStream();
                    byte[] buffer = new byte[bufferSize == 0 ? 65536 : bufferSize];
                    IntPtr readPtr = Marshal.AllocCoTaskMem(4);
                    try
                    {
                        while (true)
                        {
                            stream.Read(buffer, buffer.Length, readPtr);
                            int read = Marshal.ReadInt32(readPtr);
                            if (read <= 0) break;
                            memory.Write(buffer, 0, read);
                        }
                    }
                    finally { Marshal.FreeCoTaskMem(readPtr); }
                    return memory.ToArray();
                }
                finally { Marshal.ReleaseComObject(apiStream); }
            }, 3);
        }

        public string ReadTextFile(string objectId)
        {
            return Encoding.UTF8.GetString(ReadFile(objectId));
        }

        public string WriteTextFile(string parentObjectId, string name, string text)
        {
            byte[] data = new UTF8Encoding(false).GetBytes(text);
            Api.IPortableDeviceValues values =
                (Api.IPortableDeviceValues)(object)new Types.PortableDeviceValuesClass();
            SetString(values, WpdKeys.ObjectParentId, parentObjectId);
            SetString(values, WpdKeys.ObjectName, name);
            SetString(values, WpdKeys.ObjectOriginalFileName, name);
            SetULong(values, WpdKeys.ObjectSize, (ulong)data.Length);
            uint optimal = 0;
            string cookie = null;
            Api.IStream apiStream;
            _content.CreateObjectWithPropertiesAndData(values, out apiStream, ref optimal, ref cookie);
            System.Runtime.InteropServices.ComTypes.IStream stream =
                (System.Runtime.InteropServices.ComTypes.IStream)apiStream;
            try
            {
                stream.Write(data, data.Length, IntPtr.Zero);
                stream.Commit(0);
            }
            finally { Marshal.ReleaseComObject(apiStream); }
            WpdEntry created = FindChildByName(parentObjectId, name);
            if (created == null) throw new InvalidOperationException("Created file not found: " + name);
            return created.ObjectId;
        }

        public string CreateFolder(string parentObjectId, string name)
        {
            Api.IPortableDeviceValues values = NewValues();
            SetString(values, WpdKeys.ObjectParentId, parentObjectId);
            SetString(values, WpdKeys.ObjectName, name);
            SetString(values, WpdKeys.ObjectOriginalFileName, name);
            SetGuid(values, WpdKeys.ObjectContentType, WpdContentTypes.Folder);
            string created = null;
            _content.CreateObjectWithPropertiesOnly(values, ref created);
            WpdEntry found = FindChildByName(parentObjectId, name);
            if (found == null) throw new InvalidOperationException("Created folder not found: " + name);
            return found.ObjectId;
        }

        public string WriteFileStream(string parentObjectId, string name, Stream source,
            long length, Guid contentType, Action<long, long> progress)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            Api.IPortableDeviceValues values = NewValues();
            SetString(values, WpdKeys.ObjectParentId, parentObjectId);
            SetString(values, WpdKeys.ObjectName, name);
            SetString(values, WpdKeys.ObjectOriginalFileName, name);
            SetULong(values, WpdKeys.ObjectSize, (ulong)length);
            if (contentType != Guid.Empty) SetGuid(values, WpdKeys.ObjectContentType, contentType);

            uint optimal = 0;
            string cookie = null;
            Api.IStream apiStream;
            _content.CreateObjectWithPropertiesAndData(values, out apiStream, ref optimal, ref cookie);
            System.Runtime.InteropServices.ComTypes.IStream stream =
                (System.Runtime.InteropServices.ComTypes.IStream)apiStream;
            long written = 0;
            byte[] buffer = new byte[256 * 1024];
            try
            {
                while (written < length)
                {
                    int want = (int)Math.Min((long)buffer.Length, length - written);
                    int read = source.Read(buffer, 0, want);
                    if (read <= 0)
                        throw new EndOfStreamException(
                            "Source ended after " + written + " of " + length + " bytes");
                    stream.Write(buffer, read, IntPtr.Zero);
                    written += read;
                    if (progress != null) progress(written, length);
                }
                stream.Commit(0);
            }
            finally { Marshal.ReleaseComObject(apiStream); }

            WpdEntry created = FindChildByName(parentObjectId, name);
            if (created == null) throw new InvalidOperationException("Created file not found: " + name);
            if (created.Size != (ulong)length)
                throw new InvalidOperationException(
                    "Created size mismatch: expected " + length + " actual " + created.Size);
            return created.ObjectId;
        }

        public void DeleteObject(string objectId)
        {
            IPortableDevicePropVariantCollectionRaw collection =
                (IPortableDevicePropVariantCollectionRaw)(object)new Types.PortableDevicePropVariantCollectionClass();
            IntPtr str = Marshal.StringToCoTaskMemUni(objectId);
            int size = Marshal.SizeOf(typeof(Api.tag_inner_PROPVARIANT));
            IntPtr buf = Marshal.AllocCoTaskMem(size);
            try
            {
                for (int i = 0; i < size; i++) Marshal.WriteByte(buf, i, 0);
                Marshal.WriteInt16(buf, 0, 31); // VT_LPWSTR
                Marshal.WriteIntPtr(buf, 8, str);
                collection.Add(buf);
                Api.IPortableDevicePropVariantCollection apiCollection =
                    (Api.IPortableDevicePropVariantCollection)(object)collection;
                Api.IPortableDevicePropVariantCollection results = null;
                _content.Delete(0, apiCollection, ref results);
            }
            finally
            {
                Marshal.FreeCoTaskMem(buf);
                Marshal.FreeCoTaskMem(str);
            }
        }

        public ulong GetFreeSpace()
        {
            ulong capacity;
            ulong free;
            GetStorageSpace(out capacity, out free);
            return free;
        }

        public void GetStorageSpace(out ulong capacity, out ulong free)
        {
            Api.IPortableDeviceValues values = GetValues(StorageObjectId,
                WpdKeys.StorageCapacity, WpdKeys.StorageFreeSpace);
            capacity = TryGetULong(values, WpdKeys.StorageCapacity);
            free = TryGetULong(values, WpdKeys.StorageFreeSpace);
        }

        private static Api.IPortableDeviceValues NewValues()
        {
            return (Api.IPortableDeviceValues)(object)new Types.PortableDeviceValuesClass();
        }

        private static void SetString(Api.IPortableDeviceValues values, Api._tagpropertykey key, string value)
        {
            Api._tagpropertykey local = key;
            values.SetStringValue(ref local, value);
        }

        private static void SetGuid(Api.IPortableDeviceValues values, Api._tagpropertykey key, Guid value)
        {
            Api._tagpropertykey local = key;
            Guid copy = value;
            values.SetGuidValue(ref local, ref copy);
        }

        private static void SetULong(Api.IPortableDeviceValues values, Api._tagpropertykey key, ulong value)
        {
            Api._tagpropertykey local = key;
            values.SetUnsignedLargeIntegerValue(ref local, value);
        }

        public void Dispose()
        {
            CloseDevice();
        }
    }
}
