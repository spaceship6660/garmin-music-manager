// PortableDeviceApiLib — 自动生成，勿手改
//
// 由 Windows 自带类型库 PortableDeviceApi.dll 转写而来（%WINDIR%\SysWOW64）。原先引用的是 tlbimp 生成的 interop 程序集：那只是微软类型库的生成物，不是 Garmin 业务代码，却要求构建机装有 Garmin Express。改为源码内联后，构建不再需要任何外部二进制。
//
// 内容为 COM 接口/Coclass 声明，签名必须与类型库一致（vtable 顺序错位会导致运行期崩溃）：
// 修改前先跑 build.cmd test，改完用 diagnose 在真机复验读取。生成方式见 tools/README-interop.md。

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("10ECE955-CF41-4728-BFA0-41EEDF1BBF19")]
public interface IEnumPortableDeviceObjectIDs
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Next([In] uint cObjects, [MarshalAs(UnmanagedType.LPWStr)] out string pObjIDs, [In][Out] ref uint pcFetched);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Skip([In] uint cObjects);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Reset();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clone([MarshalAs(UnmanagedType.Interface)] out IEnumPortableDeviceObjectIDs ppenum);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("0000000D-0000-0000-C000-000000000046")]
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("625E2DF8-6392-4CF0-9AD1-3CFA5F17775C")]
public interface IPortableDevice
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetPnPDeviceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPDeviceID);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("2C8C6DBF-E3DC-4061-BECC-8542E810D126")]
public interface IPortableDeviceCapabilities
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedCommands([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppCommands);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCommandOptions([In] ref _tagpropertykey Command, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppOptions);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFunctionalCategories([MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppCategories);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFunctionalObjects([In] ref Guid Category, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppObjectIDs);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedContentTypes([In] ref Guid Category, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppContentTypes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedFormats([In] ref Guid ContentType, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppFormats);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedFormatProperties([In] ref Guid Format, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFixedPropertyAttributes([In] ref Guid Format, [In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedEvents([MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppEvents);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetEventOptions([In] ref Guid Event, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppOptions);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("6A96ED84-7C73-4480-9938-BF5AF477D426")]
[InterfaceType(1)]
public interface IPortableDeviceContent
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void EnumObjects([In] uint dwFlags, [In][MarshalAs(UnmanagedType.LPWStr)] string pszParentObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pFilter, [MarshalAs(UnmanagedType.Interface)] out IEnumPortableDeviceObjectIDs ppenum);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Properties([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceProperties ppProperties);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Transfer([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceResources ppResources);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateObjectWithPropertiesOnly([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues, [In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string ppszObjectID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateObjectWithPropertiesAndData([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues, [MarshalAs(UnmanagedType.Interface)] out IStream ppData, [In][Out] ref uint pdwOptimalWriteBufferSize, [In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Delete([In] uint dwOptions, [In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetObjectIDsFromPersistentUniqueIDs([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pPersistentUniqueIDs, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppObjectIDs);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Move([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDestinationFolderObjectID, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Copy([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDestinationFolderObjectID, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("9B4ADD96-F6BF-4034-8708-ECA72BF10554")]
[InterfaceType(1)]
public interface IPortableDeviceContent2 : IPortableDeviceContent
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void EnumObjects([In] uint dwFlags, [In][MarshalAs(UnmanagedType.LPWStr)] string pszParentObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pFilter, [MarshalAs(UnmanagedType.Interface)] out IEnumPortableDeviceObjectIDs ppenum);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Properties([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceProperties ppProperties);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Transfer([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceResources ppResources);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void CreateObjectWithPropertiesOnly([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues, [In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string ppszObjectID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void CreateObjectWithPropertiesAndData([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues, [MarshalAs(UnmanagedType.Interface)] out IStream ppData, [In][Out] ref uint pdwOptimalWriteBufferSize, [In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Delete([In] uint dwOptions, [In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void GetObjectIDsFromPersistentUniqueIDs([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pPersistentUniqueIDs, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppObjectIDs);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Move([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDestinationFolderObjectID, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	new void Copy([In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pObjectIDs, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDestinationFolderObjectID, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDevicePropVariantCollection ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void UpdateObjectWithPropertiesAndData([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pProperties, [MarshalAs(UnmanagedType.Interface)] out IStream ppData, [In][Out] ref uint pdwOptimalWriteBufferSize);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("5E1EAFC3-E3D7-4132-96FA-759C0F9D1E0F")]
public interface IPortableDeviceDispatchFactory
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDeviceDispatch([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [MarshalAs(UnmanagedType.IDispatch)] out object ppDeviceDispatch);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("A8792A31-F385-493C-A893-40F64EB45F6E")]
public interface IPortableDeviceEventCallback
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void OnEvent([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pEventParameters);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("A1567595-4C2F-4574-A6FA-ECEF917B9A40")]
[InterfaceType(1)]
public interface IPortableDeviceManager
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDevices([In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string pPnPDeviceIDs, [In][Out] ref uint pcPnPDeviceIDs);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RefreshDeviceList();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDeviceFriendlyName([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceFriendlyName, [In][Out] ref uint pcchDeviceFriendlyName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDeviceDescription([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceDescription, [In][Out] ref uint pcchDeviceDescription);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDeviceManufacturer([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceManufacturer, [In][Out] ref uint pcchDeviceManufacturer);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetDeviceProperty([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDevicePropertyName, [In][Out] ref byte pData, [In][Out] ref uint pcbData, [In][Out] ref uint pdwType);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetPrivateDevices([In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string pPnPDeviceIDs, [In][Out] ref uint pcPnPDeviceIDs);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("89B2E422-4F1B-4316-BCEF-A44AFEA83EB3")]
[InterfaceType(1)]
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("7F6D695C-03DF-4439-A809-59266BEEE3A6")]
[InterfaceType(1)]
public interface IPortableDeviceProperties
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedProperties([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetPropertyAttributes([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetValues([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceKeyCollection pKeys, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetValues([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Delete([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceKeyCollection pKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("FD8878AC-D841-4D17-891C-E6829CDB6934")]
public interface IPortableDeviceResources
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedResources([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetResourceAttributes([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResourceAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetStream([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In] ref _tagpropertykey key, [In] uint dwMode, [In][Out] ref uint pdwOptimalBufferSize, [MarshalAs(UnmanagedType.Interface)] out IStream ppStream);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Delete([In][MarshalAs(UnmanagedType.LPWStr)] string pszObjectID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceKeyCollection pKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateResource([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pResourceAttributes, [MarshalAs(UnmanagedType.Interface)] out IStream ppData, [In][Out] ref uint pdwOptimalWriteBufferSize, [In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string ppszCookie);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("D3BD3A44-D7B5-40A9-98B7-2FA4D01DEC08")]
[InterfaceType(1)]
public interface IPortableDeviceService
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPServiceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent2 ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Methods([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceMethods ppMethods);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetServiceObjectID([MarshalAs(UnmanagedType.LPWStr)] out string ppszServiceObjectID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetPnPServiceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPServiceID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("24DBD89D-413E-43E0-BD5B-197F3C56C886")]
public interface IPortableDeviceServiceCapabilities
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedMethods([MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppMethods);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedMethodsByFormat([In] ref Guid Format, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppMethods);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetMethodAttributes([In] ref Guid Method, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetMethodParameterAttributes([In] ref Guid Method, [In] ref _tagpropertykey Parameter, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedFormats([MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppFormats);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFormatAttributes([In] ref Guid Format, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedFormatProperties([In] ref Guid Format, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppKeys);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFormatPropertyAttributes([In] ref Guid Format, [In] ref _tagpropertykey Property, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedEvents([MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppEvents);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetEventAttributes([In] ref Guid Event, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetEventParameterAttributes([In] ref Guid Event, [In] ref _tagpropertykey Parameter, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppAttributes);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetInheritedServices([In] uint dwInheritanceType, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppServices);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetFormatRenderingProfiles([In] ref Guid Format, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValuesCollection ppRenderingProfiles);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetSupportedCommands([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppCommands);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCommandOptions([In] ref _tagpropertykey Command, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppOptions);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel();
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("C424233C-AFCE-4828-A756-7ED7A2350083")]
public interface IPortableDeviceServiceMethodCallback
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void OnComplete([In][MarshalAs(UnmanagedType.Error)] int hrStatus, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pResults);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("E20333C9-FD34-412D-A381-CC6F2D820DF7")]
[InterfaceType(1)]
public interface IPortableDeviceServiceMethods
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Invoke([In] ref Guid Method, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [In][Out][MarshalAs(UnmanagedType.Interface)] ref IPortableDeviceValues ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void InvokeAsync([In] ref Guid Method, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceServiceMethodCallback pCallback);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Cancel([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceServiceMethodCallback pCallback);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("6848F6F2-3155-4F86-B6F5-263EEEAB3143")]
[InterfaceType(1)]
[ComConversionLoss]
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
	void SetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceValuesValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] IPortableDevicePropVariantCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDevicePropVariantCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDevicePropVariantCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceKeyCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceKeyCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceKeyCollection ppValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void SetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValuesCollection pValue);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetIPortableDeviceValuesCollectionValue([In] ref _tagpropertykey key, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValuesCollection ppValue);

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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("6E3F2D79-4E07-48C4-8208-D8C2E5AF4A99")]
[InterfaceType(1)]
public interface IPortableDeviceValuesCollection
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetCount([In] ref uint pcElems);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetAt([In] uint dwIndex, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Add([In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pValues);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void Clear();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoveAt([In] uint dwIndex);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[TypeLibType(4288)]
[Guid("94FC7953-5CA1-483A-8AEE-DF52E7747D00")]
public interface IPortableDeviceWebControl
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	[DispId(1)]
	[return: MarshalAs(UnmanagedType.IDispatch)]
	object GetDeviceFromId([In][MarshalAs(UnmanagedType.BStr)] string deviceId);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	[DispId(2)]
	void GetDeviceFromIdAsync([In][MarshalAs(UnmanagedType.BStr)] string deviceId, [In][MarshalAs(UnmanagedType.IDispatch)] object pCompletionHandler, [In][MarshalAs(UnmanagedType.IDispatch)] object pErrorHandler);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("0000002F-0000-0000-C000-000000000046")]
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("0000000B-0000-0000-C000-000000000046")]
public interface IStorage
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateStream([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint grfMode, [In] uint reserved1, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStream ppstm);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteOpenStream([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint cbReserved1, [In] ref byte reserved1, [In] uint grfMode, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStream ppstm);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void CreateStorage([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In] uint grfMode, [In] uint reserved1, [In] uint reserved2, [MarshalAs(UnmanagedType.Interface)] out IStorage ppstg);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void OpenStorage([In][MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [In][MarshalAs(UnmanagedType.Interface)] IStorage pstgPriority, [In] uint grfMode, [In][ComAliasName("PortableDeviceApiLib.wireSNB")] ref tagRemSNB snbExclude, [In] uint reserved, [MarshalAs(UnmanagedType.Interface)] out IStorage ppstg);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteCopyTo([In] uint ciidExclude, [In] ref Guid rgiidExclude, [In][ComAliasName("PortableDeviceApiLib.wireSNB")] ref tagRemSNB snbExclude, [In][MarshalAs(UnmanagedType.Interface)] IStorage pstgDest);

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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("00020403-0000-0000-C000-000000000046")]
[InterfaceType(1)]
[ComConversionLoss]
public interface ITypeComp
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteBind([In][MarshalAs(UnmanagedType.LPWStr)] string szName, [In] uint lHashVal, [In] ushort wFlags, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo, out tagDESCKIND pDescKind, [Out] IntPtr ppFuncDesc, [Out] IntPtr ppVarDesc, [MarshalAs(UnmanagedType.Interface)] out ITypeComp ppTypeComp, [ComAliasName("PortableDeviceApiLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteBindType([In][MarshalAs(UnmanagedType.LPWStr)] string szName, [In] uint lHashVal, [MarshalAs(UnmanagedType.CustomMarshaler, MarshalType = "System.Runtime.InteropServices.CustomMarshalers.TypeToTypeInfoMarshaler, CustomMarshalers, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")] out Type ppTInfo);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[Guid("00020401-0000-0000-C000-000000000046")]
[ComConversionLoss]
public interface ITypeInfo
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetTypeAttr([Out] IntPtr ppTypeAttr, [ComAliasName("PortableDeviceApiLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void GetTypeComp([MarshalAs(UnmanagedType.Interface)] out ITypeComp ppTComp);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetFuncDesc([In] uint index, [Out] IntPtr ppFuncDesc, [ComAliasName("PortableDeviceApiLib.DWORD")] out uint pDummy);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	void RemoteGetVarDesc([In] uint index, [Out] IntPtr ppVarDesc, [ComAliasName("PortableDeviceApiLib.DWORD")] out uint pDummy);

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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[InterfaceType(1)]
[ComConversionLoss]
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
	void RemoteGetLibAttr([Out] IntPtr ppTLibAttr, [ComAliasName("PortableDeviceApiLib.DWORD")] out uint pDummy);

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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("625E2DF8-6392-4CF0-9AD1-3CFA5F17775C")]
[CoClass(typeof(PortableDeviceClass))]
public interface PortableDevice : IPortableDevice
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[ClassInterface(ClassInterfaceType.None)]
[TypeLibType(2)]
[Guid("728A21C5-3D9E-48D7-9810-864848F0F404")]
public class PortableDeviceClass : IPortableDevice, PortableDevice
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetPnPDeviceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPDeviceID);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[CoClass(typeof(PortableDeviceDispatchFactoryClass))]
[Guid("5E1EAFC3-E3D7-4132-96FA-759C0F9D1E0F")]
public interface PortableDeviceDispatchFactory : IPortableDeviceDispatchFactory
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[ClassInterface(ClassInterfaceType.None)]
[Guid("43232233-8338-4658-AE01-0B4AE830B6B0")]
[TypeLibType(2)]
public class PortableDeviceDispatchFactoryClass : IPortableDeviceDispatchFactory, PortableDeviceDispatchFactory
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDeviceDispatch([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [MarshalAs(UnmanagedType.IDispatch)] out object ppDeviceDispatch);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("625E2DF8-6392-4CF0-9AD1-3CFA5F17775C")]
[CoClass(typeof(PortableDeviceFTMClass))]
public interface PortableDeviceFTM : IPortableDevice
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("F7C0039A-4762-488A-B4B3-760EF9A1BA9B")]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
public class PortableDeviceFTMClass : IPortableDevice, PortableDeviceFTM
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetPnPDeviceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPDeviceID);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[CoClass(typeof(PortableDeviceManagerClass))]
[Guid("A1567595-4C2F-4574-A6FA-ECEF917B9A40")]
public interface PortableDeviceManager : IPortableDeviceManager
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[ClassInterface(ClassInterfaceType.None)]
[TypeLibType(2)]
[Guid("0AF10CEC-2ECD-4B92-9581-34F6AE0637F3")]
public class PortableDeviceManagerClass : IPortableDeviceManager, PortableDeviceManager
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDevices([In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string pPnPDeviceIDs, [In][Out] ref uint pcPnPDeviceIDs);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void RefreshDeviceList();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDeviceFriendlyName([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceFriendlyName, [In][Out] ref uint pcchDeviceFriendlyName);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDeviceDescription([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceDescription, [In][Out] ref uint pcchDeviceDescription);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDeviceManufacturer([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][Out] ref ushort pDeviceManufacturer, [In][Out] ref uint pcchDeviceManufacturer);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetDeviceProperty([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPDeviceID, [In][MarshalAs(UnmanagedType.LPWStr)] string pszDevicePropertyName, [In][Out] ref byte pData, [In][Out] ref uint pcbData, [In][Out] ref uint pdwType);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetPrivateDevices([In][Out][MarshalAs(UnmanagedType.LPWStr)] ref string pPnPDeviceIDs, [In][Out] ref uint pcPnPDeviceIDs);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[CoClass(typeof(PortableDeviceServiceClass))]
[Guid("D3BD3A44-D7B5-40A9-98B7-2FA4D01DEC08")]
public interface PortableDeviceService : IPortableDeviceService
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[ClassInterface(ClassInterfaceType.None)]
[TypeLibType(2)]
[Guid("EF5DB4C2-9312-422C-9152-411CD9C4DD84")]
public class PortableDeviceServiceClass : IPortableDeviceService, PortableDeviceService
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPServiceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent2 ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Methods([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceMethods ppMethods);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetServiceObjectID([MarshalAs(UnmanagedType.LPWStr)] out string ppszServiceObjectID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetPnPServiceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPServiceID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("D3BD3A44-D7B5-40A9-98B7-2FA4D01DEC08")]
[CoClass(typeof(PortableDeviceServiceFTMClass))]
public interface PortableDeviceServiceFTM : IPortableDeviceService
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
[Guid("1649B154-C794-497A-9B03-F3F0121302F3")]
public class PortableDeviceServiceFTMClass : IPortableDeviceService, PortableDeviceServiceFTM
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Open([In][MarshalAs(UnmanagedType.LPWStr)] string pszPnPServiceID, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pClientInfo);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Capabilities([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceCapabilities ppCapabilities);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Content([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceContent2 ppContent);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Methods([MarshalAs(UnmanagedType.Interface)] out IPortableDeviceServiceMethods ppMethods);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Cancel();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Close();

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetServiceObjectID([MarshalAs(UnmanagedType.LPWStr)] out string ppszServiceObjectID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void GetPnPServiceID([MarshalAs(UnmanagedType.LPWStr)] out string ppszPnPServiceID);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Advise([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceEventCallback pCallback, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.LPWStr)] out string ppszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void Unadvise([In][MarshalAs(UnmanagedType.LPWStr)] string pszCookie);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	public virtual extern void SendCommand([In] uint dwFlags, [In][MarshalAs(UnmanagedType.Interface)] IPortableDeviceValues pParameters, [MarshalAs(UnmanagedType.Interface)] out IPortableDeviceValues ppResults);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("94FC7953-5CA1-483A-8AEE-DF52E7747D00")]
[CoClass(typeof(PortableDeviceWebControlClass))]
public interface PortableDeviceWebControl : IPortableDeviceWebControl
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[ComImport]
[Guid("186DD02C-2DEC-41B5-A7D4-B59056FADE51")]
[TypeLibType(2)]
[ClassInterface(ClassInterfaceType.None)]
public class PortableDeviceWebControlClass : IPortableDeviceWebControl, PortableDeviceWebControl
{
	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	[DispId(1)]
	[return: MarshalAs(UnmanagedType.IDispatch)]
	public virtual extern object GetDeviceFromId([In][MarshalAs(UnmanagedType.BStr)] string deviceId);

	[MethodImpl(MethodImplOptions.InternalCall, MethodCodeType = MethodCodeType.Runtime)]
	[DispId(2)]
	public virtual extern void GetDeviceFromIdAsync([In][MarshalAs(UnmanagedType.BStr)] string deviceId, [In][MarshalAs(UnmanagedType.IDispatch)] object pCompletionHandler, [In][MarshalAs(UnmanagedType.IDispatch)] object pErrorHandler);
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _FILETIME
{
	public uint dwLowDateTime;

	public uint dwHighDateTime;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct _LARGE_INTEGER
{
	public long QuadPart;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct _ULARGE_INTEGER
{
	public ulong QuadPart;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 24)]
public struct __MIDL_IOleAutomationTypes_0001
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Explicit, Pack = 8, Size = 16)]
public struct __MIDL_IOleAutomationTypes_0004
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 4)]
public struct __MIDL_IOleAutomationTypes_0005
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 4)]
public struct __MIDL_IOleAutomationTypes_0006
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Explicit, Pack = 8, Size = 8)]
public struct __MIDL___MIDL_itf_PortableDeviceApi_0001_0000_0001
{
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _tagpropertykey
{
	public Guid fmtid;

	public uint pid;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct _wireSAFEARRAY_UNION
{
	public uint sfType;

	public __MIDL_IOleAutomationTypes_0001 u;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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

namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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

namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagELEMDESC
{
	public tagTYPEDESC tdesc;

	public tagPARAMDESC paramdesc;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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

namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagIDLDESC
{
	[ComAliasName("PortableDeviceApiLib.ULONG_PTR")]
	public uint dwReserved;

	public ushort wIDLFlags;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Api
{

public enum tagINVOKEKIND
{
	INVOKE_FUNC = 1,
	INVOKE_PROPERTYGET = 2,
	INVOKE_PROPERTYPUT = 4,
	INVOKE_PROPERTYPUTREF = 8
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct tagPARAMDESCEX
{
	public uint cBytes;

	[MarshalAs(UnmanagedType.Struct)]
	public object varDefaultValue;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagSAFEARRAYBOUND
{
	public uint cElements;

	public int lLbound;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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

namespace GarminMusicManager.Core.Wpd.Interop.Api
{

public enum tagSYSKIND
{
	SYS_WIN16,
	SYS_WIN32,
	SYS_MAC,
	SYS_WIN64
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagTYPEDESC
{
	public __MIDL_IOleAutomationTypes_0005 DUMMYUNIONNAME;

	public ushort vt;
}
}

namespace GarminMusicManager.Core.Wpd.Interop.Api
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


namespace GarminMusicManager.Core.Wpd.Interop.Api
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

namespace GarminMusicManager.Core.Wpd.Interop.Api
{

public enum tagVARKIND
{
	VAR_PERINSTANCE,
	VAR_STATIC,
	VAR_CONST,
	VAR_DISPATCH
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct tagVersionedStream
{
	public Guid guidVersion;

	[MarshalAs(UnmanagedType.Interface)]
	public IStream pStream;
}
}


namespace GarminMusicManager.Core.Wpd.Interop.Api
{

[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct tag_inner_PROPVARIANT
{
	public ushort vt;

	public byte wReserved1;

	public byte wReserved2;

	public uint wReserved3;

	public __MIDL___MIDL_itf_PortableDeviceApi_0001_0000_0001 __MIDL____MIDL_itf_PortableDeviceApi_0001_00000001;
}
}

