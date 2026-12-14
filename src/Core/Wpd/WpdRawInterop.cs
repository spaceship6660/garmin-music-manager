using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Api = GarminMusicManager.Core.Wpd.Interop.Api;

namespace GarminMusicManager.Core.Wpd
{
    [ComImport]
    [Guid("A1567595-4C2F-4574-A6FA-ECEF917B9A40")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPortableDeviceManagerRaw
    {
        void GetDevices(IntPtr pPnPDeviceIDs, ref uint pcPnPDeviceIDs);
        void RefreshDeviceList();
        void GetDeviceFriendlyName([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, IntPtr pDeviceFriendlyName, ref uint pcchDeviceFriendlyName);
        void GetDeviceDescription([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, IntPtr pDeviceDescription, ref uint pcchDeviceDescription);
        void GetDeviceManufacturer([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, IntPtr pDeviceManufacturer, ref uint pcchDeviceManufacturer);
        void GetDeviceProperty([MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [MarshalAs(UnmanagedType.LPWStr)] string pszDevicePropertyName, IntPtr pData, ref uint pcbData, ref uint pdwType);
        void GetPrivateDevices(IntPtr pPnPDeviceIDs, ref uint pcPnPDeviceIDs);
    }

    [ComImport]
    [Guid("10ECE955-CF41-4728-BFA0-41EEDF1BBF19")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumPortableDeviceObjectIDsRaw
    {
        void Next(uint cObjects, IntPtr pObjIDs, ref uint pcFetched);
        void Skip(uint cObjects);
        void Reset();
        void Clone(out IEnumPortableDeviceObjectIDsRaw ppenum);
        void Cancel();
    }

    [ComImport]
    [Guid("89B2E422-4F1B-4316-BCEF-A44AFEA83EB3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPortableDevicePropVariantCollectionRaw
    {
        void GetCount(ref uint pcElems);
        void GetAt(uint dwIndex, IntPtr pValue);
        void Add(IntPtr pValue);
        void GetType(out ushort pvt);
        void ChangeType(ushort vt);
        void Clear();
        void RemoveAt(uint dwIndex);
    }

    internal static class WpdRawInterop
    {
        public static IList<WpdDeviceInfo> FindDevices()
        {
            return WpdRetry.RetryRead<IList<WpdDeviceInfo>>(delegate
            {
                List<WpdDeviceInfo> result = new List<WpdDeviceInfo>();
                IPortableDeviceManagerRaw manager = null;
                try
                {
                    manager = (IPortableDeviceManagerRaw)(object)new Api.PortableDeviceManagerClass();
                    uint count = 0;
                    manager.GetDevices(IntPtr.Zero, ref count);
                    if (count == 0) return result;
                    IntPtr array = Marshal.AllocCoTaskMem((int)count * IntPtr.Size);
                    try
                    {
                        manager.GetDevices(array, ref count);
                        for (int i = 0; i < count; i++)
                        {
                            IntPtr p = Marshal.ReadIntPtr(array, i * IntPtr.Size);
                            if (p == IntPtr.Zero) continue;
                            try
                            {
                                string id = Marshal.PtrToStringUni(p);
                                WpdDeviceInfo info = new WpdDeviceInfo();
                                info.PnpId = id;
                                info.FriendlyName = ReadString(delegate(IntPtr buf, ref uint len) { manager.GetDeviceFriendlyName(id, buf, ref len); });
                                info.Manufacturer = ReadString(delegate(IntPtr buf, ref uint len) { manager.GetDeviceManufacturer(id, buf, ref len); });
                                result.Add(info);
                            }
                            finally { Marshal.FreeCoTaskMem(p); }
                        }
                    }
                    finally { Marshal.FreeCoTaskMem(array); }
                }
                finally
                {
                    if (manager != null)
                    {
                        try { Marshal.ReleaseComObject(manager); }
                        catch { }
                    }
                }
                return result;
            }, 3);
        }

        public static IEnumerable<string> EnumerateChildIds(Api.IPortableDeviceContent content, string parentId, int batchSize)
        {
            Api.IEnumPortableDeviceObjectIDs enumApi;
            content.EnumObjects(0, parentId, null, out enumApi);
            IEnumPortableDeviceObjectIDsRaw raw = (IEnumPortableDeviceObjectIDsRaw)enumApi;
            IntPtr array = Marshal.AllocCoTaskMem(batchSize * IntPtr.Size);
            try
            {
                while (true)
                {
                    for (int i = 0; i < batchSize; i++) Marshal.WriteIntPtr(array, i * IntPtr.Size, IntPtr.Zero);
                    uint fetched = 0;
                    raw.Next((uint)batchSize, array, ref fetched);
                    if (fetched == 0) break;
                    for (int i = 0; i < fetched; i++)
                    {
                        IntPtr p = Marshal.ReadIntPtr(array, i * IntPtr.Size);
                        if (p == IntPtr.Zero) continue;
                        string id = Marshal.PtrToStringUni(p);
                        Marshal.FreeCoTaskMem(p);
                        yield return id;
                    }
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(array);
                Marshal.ReleaseComObject(enumApi);
            }
        }

        private static string ReadString(StringCall call)
        {
            uint len = 0;
            call(IntPtr.Zero, ref len);
            if (len == 0) return string.Empty;
            IntPtr buf = Marshal.AllocCoTaskMem((int)len * 2);
            try { call(buf, ref len); return Marshal.PtrToStringUni(buf); }
            finally { Marshal.FreeCoTaskMem(buf); }
        }

        private delegate void StringCall(IntPtr buf, ref uint len);
    }

    public static class WpdSessionFactory
    {
        public static IList<WpdDeviceInfo> FindDevices()
        {
            return WpdRawInterop.FindDevices();
        }
    }
}
