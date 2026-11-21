# Garmin 手表音乐管理器——设计说明（v1）

日期：2026-11-21
仓库：`F:\GARIN-MUSIC-MANGER\garmin-music-manager`
状态：设计已定，待实现

## 1. 背景与目标

Garmin Express 7.29.1.0 的设备侧音乐管理存在三类已确认的问题：

1. 连接状态机有竞态：MTP 管理器只创建一次、失败不重试；读设备时 `GetDevice` 返回 null 会触发 `GetManager(null)`；音乐管理器初始化任务一旦失败会一直缓存 fault，直到重插。
2. 曲目身份只按文件名/大小/设备路径判断，没有内容级去重，同一首歌的不同本地副本会被复制多份。
3. 删除歌单只删除 `.m3u8` 文件，不询问、也不处理歌单内曲目。

本工具的目标是做一个**独立于 Garmin Express** 的 Windows 设备侧音乐管理器，直接通过标准 MTP/WPD 操作手表存储，不依赖 Garmin 的私有 opcode、不修改 Express 安装目录。

## 2. v1 范围

包含：

- 只读扫描：设备、存储、`GarminDevice.xml`、曲目、歌单、歌单引用关系、重复组、孤儿曲目。
- 单文件写入验证：在 `Music` 根下创建测试 `.m3u8`，读回校验，再删除。
- 歌单管理：删除歌单时四选一——仅歌单 / 歌单+独占曲目 / 歌单+全部曲目 / 取消。
- 清理：删除“未被任何歌单引用”的重复副本；孤儿曲目单独列出，由用户选择是否删除。
- CLI（设备选择、扫描、报告、备份、写操作）。WinForms GUI 作为 Phase 2，在 CLI 通过设备验证后单独规划；Phase 2 不引入新的设备逻辑。

不包含（后续阶段）：

- 从本地音乐库导入/同步曲目、编辑标签、封面管理。
- 固件、地图、Connect IQ、手表设置。
- 音乐播放。
- 自动重写/合并“被多条歌单引用的重复副本”（v1 只报告，不自动改歌单）。

## 3. 安全模型

- **默认只读**。CLI 的写操作必须带 `--confirm`；GUI 的写操作必须先切换“写入模式”并在对话框中确认。
- **白名单根目录**：只允许操作 `GarminDevice.xml` 中 `MEDIA_TRACK`、`MEDIA_PLAYLIST` 声明的目录。解析失败时回退到 `Music`。任何 `..`、绝对路径、`Garmin\`、固件区一律拒绝。
- **不删目录**，只删文件对象。
- **删除按对象 ID**，删前重新核对父目录与文件名；不按字符串路径直接删。
- **写前备份**：导出全部歌单原文到 `backups/<时间戳>/playlists/`，并写 `plan.json`（计划操作、计数、字节数）。写后写 `result.json`。
- **独占访问**：单实例 Mutex；检测到 `express.exe` 运行时拒绝写操作；提示关闭资源管理器的手表窗口。
- **写入校验**：写完重新枚举并读回，内容/大小一致才算成功；失败时报告备份路径。
- **空间检查**：写文件前查询 `WPD_STORAGE_FREE_SPACE_IN_BYTES`，不足则整体中止。
- **重试**：对 `0x800700AA`（忙）、`0x8007001F`（设备未连接）做 3 次指数退避重试（1s/2s/4s），仍失败就报错退出，不硬来。
- **不碰 Express 缓存**：不读不写 `mediacache.db`；Express 下次连接时自行重扫对账。

## 4. 技术架构

```
CLI (CliApp)  /  WinForms UI (MainForm, dialogs)
        │
Core 服务层
  DeviceScanner  ── 枚举、属性、曲目、歌单解析
  PlaylistIndex  ── 路径 → 歌单引用计数、独占曲目、重写
  DuplicateFinder ── 大小+时长分组，内容哈希复核
  Cleanup/Delete services ── 生成计划、备份、执行、校验
  PathGuard / BackupService / OperationLog / Preflight
        │
WPD 访问层
  IWpdSession  ←  WpdSession（COM：PortableDeviceApiLib + PortableDeviceTypesLib）
  FakeWpdSession（离线测试）
        │
Windows WPD / MTP  →  Garmin 手表存储
```

- 运行时：.NET Framework 4.7.2，C# 5，**x86**。原因：Garmin 安装目录里的 Microsoft WPD interop 程序集是 32 位（x64 进程加载会 `BadImageFormatException`，已实测）。
- 编译器：系统自带 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5），不使用 .NET SDK / NuGet 运行时依赖。
- WPD 互操作：构建时从本机 Garmin Express 安装目录复制 `Interop.PortableDeviceApiLib.dll`、`Interop.PortableDeviceTypesLib.dll` 到 `lib/`（git 忽略）。这两个是微软类型库生成的互操作程序集，不是 Garmin 业务代码。
- 数组型 COM 方法（`GetDevices`、`IEnumPortableDeviceObjectIDs.Next`）用自定义 raw 接口 + `IntPtr` 编组；其余用 interop 接口。
- JSON：`System.Web.Extensions` 的 `JavaScriptSerializer`；无 Newtonsoft 依赖。
- GUI：WinForms，纯代码构建，不用设计器。

## 5. 数据模型

- `WpdEntry`：对象 ID、父 ID、名称、相对路径、是否文件夹、大小、内容类型。
- `TrackInfo`：路径、标题、艺人、专辑、流派、大小、时长（100ns）。
- `PlaylistInfo`：文件对象、名称、解析后的条目。
- `PlaylistEntry`：原始行、规范化路径、解析到的曲目、是否断链。
- `DuplicateGroup`：同大小+同时长的曲目组、保留者、删除候选。
- `ScanReport`：设备、路径、计数、重复组、孤儿、断链统计。

## 6. 关键策略

### 6.1 曲目身份与重复

- 分组键：`Size + DurationTicks`（WPD 属性）。
- 只有组内 ≥2 才进入候选；删除前对保留者与候选逐字节计算 SHA-256，哈希不一致的不删。
- 保留者优先级：被歌单引用次数多者 → 路径较短者 → 路径字典序。v1 不重写歌单，因此**只删除引用计数为 0 的候选**；被引用的重复副本只报告。
- 这样可以安全处理当前缓存里 99/110 个孤儿副本，不破坏任何歌单。

### 6.2 删除歌单

- `playlist`：只删 `.m3u8`。
- `exclusive`：删歌单 + 仅被它引用的曲目（引用计数 == 1）。
- `all`：删歌单 + 它引用的全部曲目。若存在被其他歌单共享的曲目，先备份并把共享曲目从其他歌单中移除（重写），再删曲目；任一重写失败则整体中止，不删任何曲目。
- 执行顺序：备份 → 计算计划 → （all 模式）重写其他歌单并校验 → 删曲目 → 删歌单 → 重新扫描校验。
- 任何一步失败都保留 `plan.json` 和备份，并明确报告已完成的步骤。

### 6.3 手工验证门槛

- 只读扫描可在任意时刻执行；写操作必须先通过 `test-write`：在歌单根目录创建 `_gmm_write_test.m3u8`，读回比对，再删除。失败则禁止批量写。
- 设备未就绪（WPD `GetDevices` 返回 0）时，所有设备命令以 `WATCH_NOT_READY` 退出，不猜测、不重试到死。

## 7. 测试策略

- 离线单元测试：M3U 解析/写入、路径规范化、白名单、引用计数、重复分组/保留者、删除计划、备份清单、FakeWpdSession 全流程。
- 设备人工测试（连表后执行）：设备发现 → 只读报告 → 写测试 → 删除测试歌单 → 重复清理 dry-run。
- 不做自动化 MTP 集成测试；设备状态不可控。

## 8. 已知限制

- Windows MTP 栈本身会返回忙/超时；工具只能重试和报错，不能修复系统栈。
- 写完歌单/曲目后，手表可能需要断开重连或重启才会刷新音乐索引；工具会提示。
- `all` 模式重写其他歌单采用“备份 → 删除旧对象 → 写新对象”，中途失败会留下备份而不是旧文件；这是 WPD 不支持原子替换的取舍。
- 仅支持通过 WPD 暴露为 MTP 的 Garmin 设备；老式 UMS/大容量存储设备不在 v1。
- 不处理 DRM 曲目。
