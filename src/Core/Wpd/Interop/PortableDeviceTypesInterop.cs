// PortableDeviceTypesLib — 自动生成，勿手改
//
// 由 Windows 自带类型库 PortableDeviceTypes.dll 转写而来（%WINDIR%\SysWOW64）。原先引用的是 tlbimp 生成的 interop 程序集：那只是微软类型库的生成物，不是 Garmin 业务代码，却要求构建机装有 Garmin Express。改为源码内联后，构建不再需要任何外部二进制。
//
// 内容为 COM 接口/Coclass 声明，签名必须与类型库一致（vtable 顺序错位会导致运行期崩溃）：
// 修改前先跑 build.cmd test，改完用 diagnose 在真机复验读取。生成方式见 tools/README-interop.md。

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("0000000D-0000-0000-C000-000000000046")]
[InterfaceType(1)]
public interface IEnumSTATSTG
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteNext([In] uint celt, out tagSTATSTG rgelt, out uint pceltFetched);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Skip([In] uint celt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Reset();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clone([MarshalAs(UnmanagedType.Interface)] out IEnumSTATSTG ppenum);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[Guid("DADA2357-E0AD-492E-98DB-DD61C53BA353")]
public interface IPortableDeviceKeyCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint dwIndex, [In] ref _tagpropertykey pKey);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Add([In] ref _tagpropertykey key);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[Guid("89B2E422-4F1B-4316-BCEF-A44AFEA83EB3")]
public interface IPortableDevicePropVariantCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint dwIndex, [In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Add([In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetType(out ushort pvt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void ChangeType([In] ushort vt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[ComConversionLoss]
[Guid("6848F6F2-3155-4F86-B6F5-263EEEAB3143")]
public interface IPortableDeviceValues
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount([In] ref uint pcelt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint index, [In][Out] ref _tagpropertykey pKey, [In][Out] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetValue([In] ref _tagpropertykey key, [In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetValue([In] ref _tagpropertykey key, out tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetStringValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.LPWStr)] string Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetStringValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.LPWStr)] out string pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetUnsignedIntegerValue([In] ref _tagpropertykey key, [In] uint Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetUnsignedIntegerValue([In] ref _tagpropertykey key, out uint pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetSignedIntegerValue([In] ref _tagpropertykey key, [In] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSignedIntegerValue([In] ref _tagpropertykey key, out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetUnsignedLargeIntegerValue([In] ref _tagpropertykey key, [In] ulong Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetUnsignedLargeIntegerValue([In] ref _tagpropertykey key, out ulong pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetSignedLargeIntegerValue([In] ref _tagpropertykey key, [In] long Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSignedLargeIntegerValue([In] ref _tagpropertykey key, out long pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetFloatValue([In] ref _tagpropertykey key, [In] float Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFloatValue([In] ref _tagpropertykey key, out float pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetErrorValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Error)] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetErrorValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Error)] out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetKeyValue([In] ref _tagpropertykey key, [In] ref _tagpropertykey Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetKeyValue([In] ref _tagpropertykey key, out _tagpropertykey pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetBoolValue([In] ref _tagpropertykey key, [In] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetBoolValue([In] ref _tagpropertykey key, out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIUnknownValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.IUnknown)] object pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIUnknownValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.IUnknown)] out object ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetGuidValue([In] ref _tagpropertykey key, [In] ref Guid Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetGuidValue([In] ref _tagpropertykey key, out Guid pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetBufferValue([In] ref _tagpropertykey key, [In] ref byte pValue, [In] uint cbValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetBufferValue([In] ref _tagpropertykey key, [Out] IntPtr ppValue, out uint pcbValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDevicePropVariantCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDevicePropVariantCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceKeyCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceKeyCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValuesCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValuesCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoveValue([In] ref _tagpropertykey key);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CopyValuesFromPropertyStore([In][MarshalAs(UnmanagedType.Interface)] IPropertyStore pStore);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CopyValuesToPropertyStore([In][MarshalAs(UnmanagedType.Interface)] IPropertyStore pStore);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clear();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("6E3F2D79-4E07-48C4-8208-D8C2E5AF4A99")]
[InterfaceType(1)]
public interface IPortableDeviceValuesCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint dwIndex, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Add([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
[InterfaceType(1)]
public interface IPropertyStore
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount(out uint cProps);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint iProp, out _tagpropertykey pKey);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetValue([In] ref _tagpropertykey key, out tag_inner_PROPVARIANT pv);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetValue([In] ref _tagpropertykey key, [In] ref tag_inner_PROPVARIANT propvar);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Commit();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("0000002F-0000-0000-C000-000000000046")]
[InterfaceType(1)]
public interface IRecordInfo
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RecordInit([Out] IntPtr pvNew);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RecordClear([In] IntPtr pvExisting);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RecordCopy([In] IntPtr pvExisting, [Out] IntPtr pvNew);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetGuid(out Guid pguid);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetName([MarshalAs(UnmanagedType.BStr)] out string pbstrName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSize(out uint pcbSize);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeInfo([MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTypeInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetField([In] IntPtr pvData, [In][MarshalAs(UnmanagedType.LPWStr)] string szFieldName, [MarshalAs(UnmanagedType.Struct)] out object pvarField);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFieldNoCopy([In] IntPtr pvData, [In][MarshalAs(UnmanagedType.LPWStr)] string szFieldName, [MarshalAs(UnmanagedType.Struct)] out object pvarField, out IntPtr ppvDataCArray);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void PutField([In] uint wFlags, [In][Out] IntPtr pvData, [In][MarshalAs(UnmanagedType.LPWStr)] string szFieldName, [In][MarshalAs(UnmanagedType.Struct)] ref object pvarField);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void PutFieldNoCopy([In] uint wFlags, [In][Out] IntPtr pvData, [In][MarshalAs(UnmanagedType.LPWStr)] string szFieldName, [In][MarshalAs(UnmanagedType.Struct)] ref object pvarField);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFieldNames([In][Out] ref uint pcNames, [MarshalAs(UnmanagedType.BStr)] out string rgBstrNames);

	[MethodImpl(MethodImplOptions.PreserveSig | MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	int IsMatchingType([In][MarshalAs(UnmanagedType.Interface)] IRecordInfo pRecordInfo);

	[MethodImpl(MethodImplOptions.PreserveSig | MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	IntPtr RecordCreate();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RecordCreateCopy([In] IntPtr pvSource, out IntPtr ppvDest);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RecordDestroy([In] IntPtr pvRecord);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[Guid("0C733A30-2A1C-11CE-ADE5-00AA0044773D")]
public interface ISequentialStream
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteRead(out byte pv, [In] uint cb, out uint pcbRead);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteWrite([In] ref byte pv, [In] uint cb, out uint pcbWritten);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("0000000B-0000-0000-C000-000000000046")]
[InterfaceType(1)]
public interface IStorage
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateStream([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint grfMode, [In] uint reserved1, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStream ppstm);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteOpenStream([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint cbReserved1, [In] ref byte reserved1, [In] uint grfMode, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStream ppstm);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateStorage([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint grfMode, [In] uint reserved1, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStorage ppstg);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void OpenStorage([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In][MarshalAs(UnmanagedType.Interface)] IStorage pstgPriority, [In] uint grfMode, [In][ComAliasName("PortableDeviceTypesLib.wireSNB")] ref tagRemSNB snbExclude, [In] uint reserved, [MarshalAs(UnmanagedType.Interface)] out IStorage ppstg);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteCopyTo([In] uint ciidExclude, [In] ref Guid rgiidExclude, [In][ComAliasName("PortableDeviceTypesLib.wireSNB")] ref tagRemSNB snbExclude, [In][MarshalAs(UnmanagedType.Interface)] IStorage pstgDest);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void MoveElementTo([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In][MarshalAs(UnmanagedType.Interface)] IStorage pstgDest, [In][MarshalAs(UnmanagedType.LPWStr)] string pwcsNewName, [In] uint grfFlags);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Commit([In] uint grfCommitFlags);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Revert();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteEnumElements([In] uint reserved1, [In] uint cbReserved2, [In] ref byte reserved2, [In] uint reserved3, [MarshalAs(UnmanagedType.Interface)] out IEnumSTATSTG ppenum);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void DestroyElement([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RenameElement([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsOldName, [In][MarshalAs(UnmanagedType.LPWStr)] string pwcsNewName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetElementTimes([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] ref _FILETIME pctime, [In] ref _FILETIME patime, [In] ref _FILETIME pmtime);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetClass([In] ref Guid clsid);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetStateBits([In] uint grfStateBits, [In] uint grfMask);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Stat(out tagSTATSTG pstatstg, [In] uint grfStatFlag);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[Guid("0000000C-0000-0000-C000-000000000046")]
public interface IStream : ISequentialStream
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void RemoteRead(out byte pv, [In] uint cb, out uint pcbRead);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void RemoteWrite([In] ref byte pv, [In] uint cb, out uint pcbWritten);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteSeek([In] _LARGE_INTEGER dlibMove, [In] uint dwOrigin, out _ULARGE_INTEGER plibNewPosition);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetSize([In] _ULARGE_INTEGER libNewSize);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteCopyTo([In][MarshalAs(UnmanagedType.Interface)] IStream pstm, [In] _ULARGE_INTEGER cb, out _ULARGE_INTEGER pcbRead, out _ULARGE_INTEGER pcbWritten);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Commit([In] uint grfCommitFlags);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Revert();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LockRegion([In] _ULARGE_INTEGER libOffset, [In] _ULARGE_INTEGER cb, [In] uint dwLockType);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void UnlockRegion([In] _ULARGE_INTEGER libOffset, [In] _ULARGE_INTEGER cb, [In] uint dwLockType);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Stat(out tagSTATSTG pstatstg, [In] uint grfStatFlag);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clone([MarshalAs(UnmanagedType.Interface)] out IStream ppstm);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[InterfaceType(1)]
[ComConversionLoss]
[Guid("00020403-0000-0000-C000-000000000046")]
public interface ITypeComp
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteBind([In][MarshalAs(UnmanagedType.LPWStr)] string szName, [In] uint lHashVal, [In] ushort wFlags, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo, out tagDESCKIND pDescKind, [Out] IntPtr ppFuncDesc, [Out] IntPtr ppVarDesc, [MarshalAs(UnmanagedType.Interface)] out ITypeComp ppTypeComp, [ComAliasName("PortableDeviceTypesLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteBindType([In][MarshalAs(UnmanagedType.LPWStr)] string szName, [In] uint lHashVal, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[ComConversionLoss]
[InterfaceType(1)]
[Guid("00020401-0000-0000-C000-000000000046")]
public interface ITypeInfo
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetTypeAttr([Out] IntPtr ppTypeAttr, [ComAliasName("PortableDeviceTypesLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeComp([MarshalAs(UnmanagedType.Interface)] out ITypeComp ppTComp);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetFuncDesc([In] uint index, [Out] IntPtr ppFuncDesc, [ComAliasName("PortableDeviceTypesLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetVarDesc([In] uint index, [Out] IntPtr ppVarDesc, [ComAliasName("PortableDeviceTypesLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetNames([In] int memid, [MarshalAs(UnmanagedType.BStr)] out string rgBstrNames, [In] uint cMaxNames, out uint pcNames);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetRefTypeOfImplType([In] uint index, out uint pRefType);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetImplTypeFlags([In] uint index, out int pImplTypeFlags);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalGetIDsOfNames();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalInvoke();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetDocumentation([In] int memid, [In] uint refPtrFlags, [MarshalAs(UnmanagedType.BStr)] out string pbstrName, [MarshalAs(UnmanagedType.BStr)] out string pBstrDocString, out uint pdwHelpContext, [MarshalAs(UnmanagedType.BStr)] out string pBstrHelpFile);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetDllEntry([In] int memid, [In] tagINVOKEKIND invkind, [In] uint refPtrFlags, [MarshalAs(UnmanagedType.BStr)] out string pBstrDllName, [MarshalAs(UnmanagedType.BStr)] out string pbstrName, out ushort pwOrdinal);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetRefTypeInfo([In] uint hreftype, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalAddressOfMember();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteCreateInstance([In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObj);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetMops([In] int memid, [MarshalAs(UnmanagedType.BStr)] out string pBstrMops);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetContainingTypeLib([MarshalAs(UnmanagedType.Interface)] out ITypeLib ppTLib, out uint pIndex);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalReleaseTypeAttr();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalReleaseFuncDesc();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalReleaseVarDesc();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[ComConversionLoss]
[InterfaceType(1)]
[Guid("00020402-0000-0000-C000-000000000046")]
public interface ITypeLib
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetTypeInfoCount(out uint pcTInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeInfo([In] uint index, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeInfoType([In] uint index, out tagTYPEKIND pTKind);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeInfoOfGuid([In] ref Guid guid, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetLibAttr([Out] IntPtr ppTLibAttr, [ComAliasName("PortableDeviceTypesLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeComp([MarshalAs(UnmanagedType.Interface)] out ITypeComp ppTComp);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetDocumentation([In] int index, [In] uint refPtrFlags, [MarshalAs(UnmanagedType.BStr)] out string pbstrName, [MarshalAs(UnmanagedType.BStr)] out string pBstrDocString, out uint pdwHelpContext, [MarshalAs(UnmanagedType.BStr)] out string pBstrHelpFile);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteIsName([In][MarshalAs(UnmanagedType.LPWStr)] string szNameBuf, [In] uint lHashVal, out int pfName, [MarshalAs(UnmanagedType.BStr)] out string pBstrLibName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteFindName([In][MarshalAs(UnmanagedType.LPWStr)] string szNameBuf, [In] uint lHashVal, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo, out int rgMemId, [In][Out] ref ushort pcFound, [MarshalAs(UnmanagedType.BStr)] out string pBstrLibName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void LocalReleaseTLibAttr();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[ComConversionLoss]
[InterfaceType(1)]
[Guid("B32F4002-BB27-45FF-AF4F-06631C1E8DAD")]
public interface IWpdSerializer
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceValuesFromBuffer([In] ref byte pBuffer, [In] uint dwInputBufferLength, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppParams);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void WriteIPortableDeviceValuesToBuffer([In] uint dwOutputBufferLength, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pResults, out byte pBuffer, out uint pdwBytesWritten);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetBufferFromIPortableDeviceValues([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pSource, [Out] IntPtr ppBuffer, out uint pdwBufferSize);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSerializedSize([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pSource, out uint pdwSize);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[CoClass(typeof(PortableDeviceKeyCollectionClass))]
[Guid("DADA2357-E0AD-492E-98DB-DD61C53BA353")]
public interface PortableDeviceKeyCollection : IPortableDeviceKeyCollection
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[ClassInterface(ClassInterfaceType.None)]
[Guid("DE2D022D-2480-43BE-97F0-D1FA2CF98F4F")]
[TypeLibType(2)]
public class PortableDeviceKeyCollectionClass : IPortableDeviceKeyCollection, PortableDeviceKeyCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetAt([In] uint dwIndex, [In] ref _tagpropertykey pKey);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Add([In] ref _tagpropertykey key);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("89B2E422-4F1B-4316-BCEF-A44AFEA83EB3")]
[CoClass(typeof(PortableDevicePropVariantCollectionClass))]
public interface PortableDevicePropVariantCollection : IPortableDevicePropVariantCollection
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
[Guid("08A99E2F-6D6D-4B80-AF5A-BAF2BCBE4CB9")]
public class PortableDevicePropVariantCollectionClass : IPortableDevicePropVariantCollection, PortableDevicePropVariantCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetAt([In] uint dwIndex, [In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Add([In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetType(out ushort pvt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void ChangeType([In] ushort vt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("6848F6F2-3155-4F86-B6F5-263EEEAB3143")]
[CoClass(typeof(PortableDeviceValuesClass))]
public interface PortableDeviceValues : IPortableDeviceValues
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[ComConversionLoss]
[Guid("0C15D503-D017-47CE-9016-7B3F978721CC")]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
public class PortableDeviceValuesClass : IPortableDeviceValues, PortableDeviceValues
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetCount([In] ref uint pcelt);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetAt([In] uint index, [In][Out] ref _tagpropertykey pKey, [In][Out] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetValue([In] ref _tagpropertykey key, [In] ref tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetValue([In] ref _tagpropertykey key, out tag_inner_PROPVARIANT pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetStringValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.LPWStr)] string Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetStringValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.LPWStr)] out string pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetUnsignedIntegerValue([In] ref _tagpropertykey key, [In] uint Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetUnsignedIntegerValue([In] ref _tagpropertykey key, out uint pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetSignedIntegerValue([In] ref _tagpropertykey key, [In] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetSignedIntegerValue([In] ref _tagpropertykey key, out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetUnsignedLargeIntegerValue([In] ref _tagpropertykey key, [In] ulong Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetUnsignedLargeIntegerValue([In] ref _tagpropertykey key, out ulong pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetSignedLargeIntegerValue([In] ref _tagpropertykey key, [In] long Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetSignedLargeIntegerValue([In] ref _tagpropertykey key, out long pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetFloatValue([In] ref _tagpropertykey key, [In] float Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetFloatValue([In] ref _tagpropertykey key, out float pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetErrorValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Error)] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetErrorValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Error)] out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetKeyValue([In] ref _tagpropertykey key, [In] ref _tagpropertykey Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetKeyValue([In] ref _tagpropertykey key, out _tagpropertykey pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetBoolValue([In] ref _tagpropertykey key, [In] int Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetBoolValue([In] ref _tagpropertykey key, out int pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetIUnknownValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.IUnknown)] object pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIUnknownValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.IUnknown)] out object ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetGuidValue([In] ref _tagpropertykey key, [In] ref Guid Value);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetGuidValue([In] ref _tagpropertykey key, out Guid pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetBufferValue([In] ref _tagpropertykey key, [In] ref byte pValue, [In] uint cbValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetBufferValue([In] ref _tagpropertykey key, [Out] IntPtr ppValue, out uint pcbValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDevicePropVariantCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDevicePropVariantCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceKeyCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceKeyCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValuesCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValuesCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void RemoveValue([In] ref _tagpropertykey key);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void CopyValuesFromPropertyStore([In][MarshalAs(UnmanagedType.Interface)] IPropertyStore pStore);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void CopyValuesToPropertyStore([In][MarshalAs(UnmanagedType.Interface)] IPropertyStore pStore);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Clear();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("6E3F2D79-4E07-48C4-8208-D8C2E5AF4A99")]
[CoClass(typeof(PortableDeviceValuesCollectionClass))]
public interface PortableDeviceValuesCollection : IPortableDeviceValuesCollection
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("3882134D-14CF-4220-9CB4-435F86D83F60")]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
public class PortableDeviceValuesCollectionClass : IPortableDeviceValuesCollection, PortableDeviceValuesCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetAt([In] uint dwIndex, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Add([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("B32F4002-BB27-45FF-AF4F-06631C1E8DAD")]
[CoClass(typeof(WpdSerializerClass))]
public interface WpdSerializer : IWpdSerializer
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[ComImport]
[Guid("0B91A74B-AD7C-4A9D-B563-29EEF9167172")]
[ClassInterface(ClassInterfaceType.None)]
[TypeLibType(2)]
[ComConversionLoss]
public class WpdSerializerClass : IWpdSerializer, WpdSerializer
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetIPortableDeviceValuesFromBuffer([In] ref byte pBuffer, [In] uint dwInputBufferLength, [MarshalAs(UnmanagedType.Interface)] out PortableDeviceValues ppParams);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void WriteIPortableDeviceValuesToBuffer([In] uint dwOutputBufferLength, [In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pResults, out byte pBuffer, out uint pdwBytesWritten);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetBufferFromIPortableDeviceValues([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pSource, [Out] IntPtr ppBuffer, out uint pdwBufferSize);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetSerializedSize([In][MarshalAs(UnmanagedType.Interface)] PortableDeviceValues pSource, out uint pdwSize);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _BYTE_SIZEDARR
{
	public uint clSize;

	[ComConversionLoss]
	public IntPtr pData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _FILETIME
{
	public uint dwLowDateTime;

	public uint dwHighDateTime;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _FLAGGED_WORD_BLOB
{
	public uint fFlags;

	public uint clSize;

	[ComConversionLoss]
	public IntPtr asData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _HYPER_SIZEDARR
{
	public uint clSize;

	[ComConversionLoss]
	public IntPtr pData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct _LARGE_INTEGER
{
	public long QuadPart;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _LONG_SIZEDARR
{
	public uint clSize;

	[ComConversionLoss]
	public IntPtr pData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _SHORT_SIZEDARR
{
	public uint clSize;

	[ComConversionLoss]
	public IntPtr pData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct _ULARGE_INTEGER
{
	public ulong QuadPart;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 24)]
public struct __MIDL_IOleAutomationTypes_0001
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Explicit, Pack = 8, Size = 16)]
public struct __MIDL_IOleAutomationTypes_0004
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 4)]
public struct __MIDL_IOleAutomationTypes_0005
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 4)]
public struct __MIDL_IOleAutomationTypes_0006
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Explicit, Pack = 8, Size = 8)]
public struct __MIDL___MIDL_itf_PortableDeviceTypes_0003_0017_0001
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _tagpropertykey
{
	public Guid fmtid;

	public uint pid;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireBRECORD
{
	public uint fFlags;

	public uint clSize;

	[MarshalAs(UnmanagedType.Interface)]
	public IRecordInfo pRecInfo;

	[ComConversionLoss]
	public IntPtr pRecord;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARRAY
{
	public ushort cDims;

	public ushort fFeatures;

	public uint cbElements;

	public uint cLocks;

	public _wireSAFEARRAY_UNION uArrayStructs;

	[ComConversionLoss]
	public IntPtr rgsabound;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _wireSAFEARRAY_UNION
{
	public uint sfType;

	public __MIDL_IOleAutomationTypes_0001 u;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_BRECORD
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr aRecord;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_BSTR
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr aBstr;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_DISPATCH
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr apDispatch;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_HAVEIID
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr apUnknown;

	public Guid iid;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_UNKNOWN
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr apUnknown;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct _wireSAFEARR_VARIANT
{
	public uint Size;

	[ComConversionLoss]
	public IntPtr aVariant;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct _wireVARIANT
{
	public uint clSize;

	public uint rpcReserved;

	public ushort vt;

	public ushort wReserved1;

	public ushort wReserved2;

	public ushort wReserved3;

	public __MIDL_IOleAutomationTypes_0004 DUMMYUNIONNAME;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagARRAYDESC
{
	public tagTYPEDESC tdescElem;

	public ushort cDims;

	[ComConversionLoss]
	public IntPtr rgbounds;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagBLOB
{
	public uint cbSize;

	[ComConversionLoss]
	public IntPtr pBlobData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagBSTRBLOB
{
	public uint cbSize;

	[ComConversionLoss]
	public IntPtr pData;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCABOOL
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCABSTR
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCABSTRBLOB
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAC
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCACLIPDATA
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCACLSID
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCACY
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCADATE
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCADBL
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAFILETIME
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAFLT
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAH
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAI
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAL
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagCALLCONV
{
	CC_FASTCALL = 0,
	CC_CDECL = 1,
	CC_MSCPASCAL = 2,
	CC_PASCAL = 2,
	CC_MACPASCAL = 3,
	CC_STDCALL = 4,
	CC_FPFASTCALL = 5,
	CC_SYSCALL = 6,
	CC_MPWCDECL = 7,
	CC_MPWPASCAL = 8,
	CC_MAX = 9
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCALPSTR
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCALPWSTR
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAPROPVARIANT
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCASCODE
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAUB
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAUH
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAUI
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCAUL
{
	public uint cElems;

	[ComConversionLoss]
	public IntPtr pElems;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagCLIPDATA
{
	public uint cbSize;

	public int ulClipFmt;

	[ComConversionLoss]
	public IntPtr pClipData;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagDESCKIND
{
	DESCKIND_NONE,
	DESCKIND_FUNCDESC,
	DESCKIND_VARDESC,
	DESCKIND_TYPECOMP,
	DESCKIND_IMPLICITAPPOBJ,
	DESCKIND_MAX
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagELEMDESC
{
	public tagTYPEDESC tdesc;

	public tagPARAMDESC paramdesc;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagFUNCDESC
{
	public int memid;

	[ComConversionLoss]
	public IntPtr lprgscode;

	[ComConversionLoss]
	public IntPtr lprgelemdescParam;

	public tagFUNCKIND funckind;

	public tagINVOKEKIND invkind;

	public tagCALLCONV callconv;

	public short cParams;

	public short cParamsOpt;

	public short oVft;

	public short cScodes;

	public tagELEMDESC elemdescFunc;

	public ushort wFuncFlags;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagFUNCKIND
{
	FUNC_VIRTUAL,
	FUNC_PUREVIRTUAL,
	FUNC_NONVIRTUAL,
	FUNC_STATIC,
	FUNC_DISPATCH
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagIDLDESC
{
	[ComAliasName("PortableDeviceTypesLib.ULONG_PTR")]
	public uint dwReserved;

	public ushort wIDLFlags;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagINVOKEKIND
{
	INVOKE_FUNC = 1,
	INVOKE_PROPERTYGET = 2,
	INVOKE_PROPERTYPUT = 4,
	INVOKE_PROPERTYPUTREF = 8
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagPARAMDESC
{
	[ComConversionLoss]
	public IntPtr pparamdescex;

	public ushort wParamFlags;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct tagPARAMDESCEX
{
	public uint cBytes;

	[MarshalAs(UnmanagedType.Struct)]
	public object varDefaultValue;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
[ComConversionLoss]
public struct tagRemSNB
{
	public uint ulCntStr;

	public uint ulCntChar;

	[ComConversionLoss]
	public IntPtr rgString;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagSAFEARRAYBOUND
{
	public uint cElements;

	public int lLbound;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct tagSTATSTG
{
	[MarshalAs(UnmanagedType.LPWStr)]
	public string pwcsName;

	public uint type;

	public _ULARGE_INTEGER cbSize;

	public _FILETIME mtime;

	public _FILETIME ctime;

	public _FILETIME atime;

	public uint grfMode;

	public uint grfLocksSupported;

	public Guid clsid;

	public uint grfStateBits;

	public uint reserved;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagSYSKIND
{
	SYS_WIN16,
	SYS_WIN32,
	SYS_MAC,
	SYS_WIN64
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagTLIBATTR
{
	public Guid guid;

	public uint lcid;

	public tagSYSKIND syskind;

	public ushort wMajorVerNum;

	public ushort wMinorVerNum;

	public ushort wLibFlags;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagTYPEATTR
{
	public Guid guid;

	public uint lcid;

	public uint dwReserved;

	public int memidConstructor;

	public int memidDestructor;

	[MarshalAs(UnmanagedType.LPWStr)]
	public string lpstrSchema;

	public uint cbSizeInstance;

	public tagTYPEKIND typekind;

	public ushort cFuncs;

	public ushort cVars;

	public ushort cImplTypes;

	public ushort cbSizeVft;

	public ushort cbAlignment;

	public ushort wTypeFlags;

	public ushort wMajorVerNum;

	public ushort wMinorVerNum;

	public tagTYPEDESC tdescAlias;

	public tagIDLDESC idldescType;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagTYPEDESC
{
	public __MIDL_IOleAutomationTypes_0005 DUMMYUNIONNAME;

	public ushort vt;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagTYPEKIND
{
	TKIND_ENUM,
	TKIND_RECORD,
	TKIND_MODULE,
	TKIND_INTERFACE,
	TKIND_DISPATCH,
	TKIND_COCLASS,
	TKIND_ALIAS,
	TKIND_UNION,
	TKIND_MAX
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagVARDESC
{
	public int memid;

	[MarshalAs(UnmanagedType.LPWStr)]
	public string lpstrSchema;

	public __MIDL_IOleAutomationTypes_0006 DUMMYUNIONNAME;

	public tagELEMDESC elemdescVar;

	public ushort wVarFlags;

	public tagVARKIND varkind;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Types
{

public enum tagVARKIND
{
	VAR_PERINSTANCE,
	VAR_STATIC,
	VAR_CONST,
	VAR_DISPATCH
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagVersionedStream
{
	public Guid guidVersion;

	[MarshalAs(UnmanagedType.Interface)]
	public IStream pStream;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Types
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct tag_inner_PROPVARIANT
{
	public ushort vt;

	public byte wReserved1;

	public byte wReserved2;

	public uint wReserved3;

	public __MIDL___MIDL_itf_PortableDeviceTypes_0003_0017_0001 __MIDL____MIDL_itf_PortableDeviceTypes_0003_00170001;
}
}

