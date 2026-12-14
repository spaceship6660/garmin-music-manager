# WPD interop 源码的来历与再生方式

`src/Core/Wpd/Interop/PortableDeviceApiInterop.cs` 与 `PortableDeviceTypesInterop.cs` 是
Windows 自带 WPD 组件（`%WINDIR%\SysWOW64\PortableDeviceApi.dll`、`PortableDeviceTypes.dll`）
类型库的 C# 声明。它们替代了原先从 Garmin Express 安装目录复制的
`Interop.PortableDeviceApiLib.dll` / `Interop.PortableDeviceTypesLib.dll`——那两个 DLL 只是
tlbimp 生成的互操作程序集，内容为微软类型库的公开接口定义，不含 Garmin 业务代码。

换成源码内联后，构建机不再需要安装 Garmin Express，发布包也不再包含任何来自 Garmin 的文件。

## 为什么不能随手重写

这些是 COM 接口声明，方法顺序即 vtable 槽位顺序。删方法、调顺序、改 `MarshalAs`
都会导致运行期崩溃或数据错乱，而不是编译错误。修改后必须：

1. `build.cmd test`：152 项离线测试全绿（静态检查之外的回归网）。
2. 真机 `diagnose`：WPD 设备枚举与存储读取必须 PASS。
3. 真机 `report`：曲目/歌单/歌单条目数与上次基线一致，0 未解析。

## 再生步骤

来源二选一，产出内容一致：

- **A. 从 Garmin 自带的互操作程序集反编译**（本仓库采用的方式，无需 Windows SDK）：
  ```bat
  dotnet <path>\ilspycmd.dll <Garmin Express>\Interop.PortableDeviceApiLib.dll -p -o reports\_interop_check
  dotnet <path>\ilspycmd.dll <Garmin Express>\Interop.PortableDeviceTypesLib.dll -p -o reports\_interop_check_types
  ```
- **B. 用 Windows SDK 的 tlbimp 从系统类型库生成**（需装 SDK 的 .NET Framework 工具）：
  ```bat
  tlbimp "%WINDIR%\SysWOW64\PortableDeviceApi.dll"   /out:Interop.PortableDeviceApiLib.dll
  tlbimp "%WINDIR%\SysWOW64\PortableDeviceTypes.dll" /out:Interop.PortableDeviceTypesLib.dll
  ```
  然后用 A 的方法反编译即可得到同样的源码。

拼接时的机械处理（三步，缺一不可）：

1. 每个文件去掉 BOM、去掉本文件自己的 `using` 行；把所有 `using` 提到文件顶部统一一份
   （否则同一文件内后出现的 `using` 会报 CS1529）。
2. 把 `namespace PortableDeviceApiLib;`（文件级命名空间，C# 10 语法）改写为块级
   `namespace GarminMusicManager.Core.Wpd.Interop.Api { ... }`——本项目用 C# 5 编译。
3. `[ClassInterface(0)]` 改写为 `[ClassInterface(ClassInterfaceType.None)]`：C# 5 下
   `0` 同时匹配枚举重载与 `short` 重载，会报 CS0121 歧义。语义相同（`None == 0`）。

## 位数

构建仍为 `-platform:x86`。原先必须 x86 是因为 Garmin 提供的是 32 位互操作程序集；
现在声明是源码，位数由 WPD 的 COM 注册（32/64 位都有）决定，理论上可以切 x64，
但这属于另一轮改动，需重新做真机读写验证，不在本次范围内。

## 不做的事

- 不裁剪"用不到"的类型：`IPortableDevice*` 之间存在隐式契约，运行期按 GUID 查询，
  删掉看似无用的声明只会在真机特定路径上炸。保留全量，代价只是几十 KB IL。
- 不从 Express 目录复制任何文件，包括 `TagLibSharp.dll`（见下）。

## TagLib 的来源

`lib\TagLibSharp.dll` 已随仓库分发（`.gitignore` 里为该文件开了白名单），
来自 NuGet 包 `TagLibSharp 2.2.0` 的 `lib\net45\` 构建，与原先从 Express 目录复制的
文件 **SHA-256 完全一致**（`3a842e84…c5c16e`），因此行为零变化。
许可为 LGPL-2.1-only，许可证全文与来源说明见根目录 `THIRD-PARTY-NOTICES.txt`，
打包脚本会把它一起放进压缩包。
