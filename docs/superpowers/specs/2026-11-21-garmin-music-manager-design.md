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

## 3A. 评审修正（2026-11-21，P0）

以下规则优先于前文的简化描述；实施计划的代码片段必须与本节一致。

### 3A.1 读写路径分离，严格校验

- 读路径（解析歌单）可以兼容相对路径；写路径（删除、重写、清理）必须走严格规范化。
- 严格写入路径拒绝：以 `\` 或 `/` 开头、盘符/URI、任何 `..` 段、空路径、不在授权根内、根不是存储根的直接子目录、根命中保留名（`Garmin`、`System`、`Primary`、`Internal`、`Apps`、`Settings`）。
- `GarminDevice.xml` 声明的根若不合格，标记 `RootTrusted=false`：只读可回退 `Music` 并提示，写入一律拒绝。
- 执行删除/重写前重新枚举，按路径找到当前对象，核对父对象 ID、名称、对象类型（文件/文件夹）与内容类型；任何不一致或对象不存在都停止。不得用扫描时的旧对象 ID 直接删除。

### 3A.2 写入资格（write approval）

- `test-write` 必须先加锁、拒绝 Express、选择设备与存储、检查剩余空间，再用唯一名称创建探测文件。
- 验证创建对象的父 ID、名称、字节内容；删除后重新枚举确认不存在；全部通过后签发 `write-approval.json`（绑定 PnP ID + storage ID + 时间戳 + nonce，有效期 2 小时）。
- 所有批量写命令（`delete-playlist`、`clean`、`create-test-playlist`）在打开设备前做锁/Express 检查，在写入前验证 approval 与当前设备/存储匹配；不匹配或过期则拒绝，提示重新运行 `test-write`。
- 设备断开、存储变化、写入失败、approval 过期都会使资格失效。

### 3A.3 歌单引用解析完整性

- 每条原始行都保留；解析失败不得静默丢弃。
- 解析顺序：先按根相对路径匹配；不命中再按“歌单所在目录 + 原始相对路径”匹配；两者都命中不同对象 → 歧义；都不命中 → 未解析。
- `ScanReport` 记录 ResolvedRoot / ResolvedRelative / Ambiguous / Unresolved 计数与 `ReferenceResolutionComplete`。
- 只要存在 Ambiguous 或 Unresolved，禁止执行依赖“零引用/独占”的删除（`exclusive`/`all`/`clean` 的自动选择）；仍允许“仅删歌单”。报告必须标注不完整。

### 3A.4 all 模式执行与结果

- 顺序：备份 → 计算计划 → 重写受影响歌单（写到原父目录，保留未删除行的原始写法/注释/`#EXTINF`）→ 读回校验 → 删除曲目（逐项验证消失）→ 删除目标歌单 → 重新扫描。
- 任一重写/读回失败：停止，不删曲目，报告已完成步骤与备份路径。
- 任一曲目删除失败：停止，保留目标歌单，报告 `FailedTracks`。
- 逐项记录成功/失败；不得用计划数量冒充成功数量。
- 备份保存歌单原始字节，文件名用路径哈希避免碰撞；备份不包含音频，不能恢复被删歌曲，确认对话框和 README 必须写明。

### 3A.5 重复报告与清理

- `size+duration` 分组只标记为“疑似重复”；只有对保留者与候选逐字节 SHA-256 一致才标记“已确认重复”。
- `ScanReport` 分开统计 Suspected / Verified；CLI/README 用词一致。
- `clean` 只删除“已确认、引用计数为 0”的候选；同时选孤儿时，排除所有出现在任何重复组里的曲目（包括保留者），避免把最后一首也删掉。
- 设计文档中的 99/110 是 2026-11-20 Express 缓存的历史估算，不是真表验收标准。

### 3A.6 重试与未知结果

- 只读/枚举可自动重试。
- 写入/删除遇到超时或传输异常时，先重新枚举确认目标状态：达到预期则按成功处理；未达到且可判定未生效才重试一次；无法判定则停止并报告 `OUTCOME_UNKNOWN`，不盲目重放。
- 所有操作留下逐步日志；失败时保留 backup/plan/result。

### 3A.7 放行顺序

1. `build.cmd test` 可靠返回；离线测试全绿。
2. 真表只读 `report`，核对引用解析完整性与计数（637/9 仅作历史对照）。
3. 有状态 Fake 覆盖：非法 `--mode`、对象变化、写后断连、部分失败、重写变空。
4. 真表：`test-write` → `create-test-playlist` → `delete-playlist --mode playlist` → `exclusive` → `clean` 未引用重复 → `all` 最后。

### 3A.8 真机实验结论（2026-11-26，Forerunner 965）

- 标准 WPD 可用：设备发现、打开、枚举、读取 `GarminDevice.xml`、创建 `/Music/_gmm_spike_<guid>.m3u8`、读回、删除全部成功；实验只新建并删除了自己的测试文件，未改动任何现有音乐/歌单。
- **对象名与文件名不同**：歌单的 `WPD_OBJECT_NAME` 是显示名（如 `洛天依`，无扩展名），`WPD_OBJECT_ORIGINAL_FILE_NAME` 才是 `洛天依.m3u8`。扩展名判断、路径构建、歌单标题必须用原始文件名；显示名只用于 UI。
- **真实歌单行格式**：`0:/MUSIC/Artist/Album/xxx.MP3`（卷前缀 `0:`、正斜杠、大写扩展名）。解析时必须去掉 `^[0-9]+:` 卷前缀，再做大小写不敏感匹配；不能假设是 `Music\...`。
- **WPD 删除结果不可信**：`IPortableDeviceContent.Delete` 返回的失败集合可能包含已成功删除的对象（实测 `reported_failed=1`，重新枚举 `exists_now=False`）。删除是否成功必须以“重新枚举目标路径不存在”为准，不能按结果集合报失败。
- **写入属性**：只设置 `WPD_OBJECT_PARENT_ID`、`WPD_OBJECT_NAME`、`WPD_OBJECT_ORIGINAL_FILE_NAME`、`WPD_OBJECT_SIZE` 即可创建 `.m3u8`，读回字节一致；未设置内容类型也成功。
- **全量只读扫描基线**：744 个文件夹、646 个文件（637 曲目 + 9 歌单）；9 个歌单共 361 条，按 `OriginalFileName` + 去卷前缀规则全部解析成功（0 未解析、0 歧义）。Express 缓存的 637 曲目/9 歌单是对象数快照，歌单条目已更新为 361 条，真机扫描为准。
- **2026-11-26 实际 report**：tracks=637、playlists=9、entries=361、dangling=0、ambiguous=0、unresolved=0、orphans=282、suspectedDup=99、dupExtras=103、verifiedDup=0（report 不做哈希，clean 阶段才 SHA-256 复核）。
- 实验期间只新建并删除了自己的 `_gmm_spike_<guid>.m3u8`，未修改任何现有音乐或歌单。
- **可见性确认**：新建一条引用真实曲目的 m3u8，拔插后手表 UI 能看到；其对象 ct/fmt 与现有 9 条歌单完全一致。清理后最终基线恢复为 744 文件夹 / 646 文件 / 9 歌单 / 361 条 / 0 未解析。
- **写路径与临时歌单删除（2026-11-26）**：`test-write --confirm` 返回 `WRITE_TEST_OK`，签发绑定 PnP/存储的 2 小时 approval；随后创建 `_gmm_delete_test_<guid>.m3u8`，`delete-playlist --mode playlist --confirm` 成功并留下 10 个歌单原始字节的备份。删除后 report 恢复 637/9/361/0；未改动任何已有音乐或歌单。`exclusive`/`all` 只由 FakeWpdSession 单元测试覆盖，尚未在真表执行。
- **重复/孤儿清理（2026-11-26）**：`CleanupService`、`clean` CLI 与 5 个离线用例完成（哈希不匹配不删、keeper 不当孤儿、陈旧对象预检、部分失败拒绝）。按用户约束**未在真表执行** `clean --confirm`；任何删除现有音频的操作都必须另行获得明确授权。
- **Task 12 加固与验证（2026-11-26）**：WPD 读操作（Open/枚举/属性/文件）对 `ERROR_BUSY`/`ERROR_GEN_FAILURE`/`ERROR_NOT_READY` 做退避重试；删除统一用“删除 → 重枚举 → 仅在仍存在时重试一次”；写命令记录到 `logs\gmm-yyyyMMdd.log`。43 个离线测试通过。真机复验：`test-write` OK、临时歌单 playlist-only 删除 OK、基线 637/9/361 不变；缺失/错绑/过期 approval 均以退出码 16 拒绝且未写入；`clean --unreferenced-duplicates --dry-run` 只读得到 98 组确认 / 1 组疑似 / 102 个候选。`exclusive`/`all`/`clean --confirm` 仍未在真表执行。
- **WPD 就绪滞后**：拔插后 PnP 可能显示 OK，但 `GetDevices` 仍短暂返回 0（实测清理第一次 `NO_FORERUNNER`，数秒后才 `count=1`）。工具必须轮询等待 10–15 秒再报 `WATCH_NOT_READY`，写命令不要在拔插后立即执行。
- **WMP 上传结论**：全盘扫描 844 文件夹/1267 文件，音频只有 637 MP3 + 9 m3u8，`Music` 外 0 音频；`GarminDevice.xml` 支持扩展名不含 WMA。WMP 的“同步到 965”要么写成 WMA 等不支持格式，要么没有真正落盘；本工具只写 MP3/M4A/AAC/WAV 与 M3U8 到 `Music`。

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

- 运行时：.NET Framework 4.7.2，C# 5，**x86**（沿用已验证位数，改位数需真机复验；历史约束来自 32 位 interop 程序集，现已不适用）。
- 编译器：系统自带 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5），不使用 .NET SDK / NuGet 运行时依赖。
- WPD 互操作（2026-12-14 变更）：原先把 Garmin Express 安装目录里的 `Interop.PortableDeviceApiLib.dll` / `Interop.PortableDeviceTypesLib.dll` 复制到 `lib/`。这两个是微软类型库经 tlbimp 生成的互操作程序集（不是 Garmin 业务代码），却让构建机必须装有 Express。现改为**源码内联**：`src/Core/Wpd/Interop/*.cs` 保存同一批接口/Coclass 声明，命名空间 `GarminMusicManager.Core.Wpd.Interop.{Api,Types}`；`lib/` 与发布包不再含任何 Garmin 文件。再生步骤与修改约束见 `tools/README-interop.md`。
- 运行期驱动：手表在 Windows 上绑定系统自带的 `wpdmtp.inf` + `WUDFWpdMtp`（WPD 类），**不由 Express 提供**（注册表实测：`Enum\USB\VID_091E&PID_50DB` → `Service=WUDFWpdMtp`）。Express 只剩「运行时独占设备」这一条共存规则，由 `Preflight.RefuseIfExpressRunning` 处理。
- `TagLibSharp.dll` 改由 NuGet `TagLibSharp 2.2.0` 的 `lib/net45` 构建提供（与原先从 Express 复制的那份 SHA-256 一致），随仓库分发并附 LGPL-2.1 声明：`THIRD-PARTY-NOTICES.txt`。
- 数组型 COM 方法（`GetDevices`、`IEnumPortableDeviceObjectIDs.Next`）用自定义 raw 接口 + `IntPtr` 编组；其余用 interop 接口。
- JSON：`System.Web.Extensions` 的 `JavaScriptSerializer`；无 Newtonsoft 依赖。
- GUI：WinForms，纯代码构建，不用设计器。

## 5. 数据模型

- `WpdEntry`：对象 ID、父 ID、名称、相对路径、是否文件夹、大小、内容类型。
- `TrackInfo`：路径、标题、艺人、专辑、流派、大小、时长（100ns ticks；WPD 原值为毫秒，扫描时转换）。
- `PlaylistInfo`：文件对象、名称、解析后的条目。
- `PlaylistEntry`：原始行、规范化路径、解析到的曲目、是否断链。
- `DuplicateGroup`：同大小+同时长的曲目组、保留者、删除候选。
- `ScanReport`：设备、路径、计数、重复组、孤儿、断链统计。

## 6. 关键策略

### 6.1 曲目身份与重复

- 分组键：`Size + DurationTicks`（WPD 属性），结果先标为“疑似重复”。
- 只有组内 ≥2 才进入候选；删除前对保留者与候选逐字节计算 SHA-256，哈希全部一致才标为“已确认重复”，报告分开统计 Suspected / Verified。
- `clean` 只删“已确认、引用计数为 0”的候选；同时选孤儿时排除所有出现在任何重复组里的曲目（包括保留者），避免把最后一首也删掉。
- 保留者优先级：被歌单引用次数多者 → 路径较短者 → 路径字典序。v1 不重写歌单，因此只删除引用计数为 0 的候选；被引用的重复副本只报告。
- 这样可以安全处理当前缓存里 99/110 个孤儿副本（这是 2026-11-20 Express 缓存的历史估算，不是真表验收标准）；`clean` 只删已确认且引用为 0 的候选。

### 6.2 删除歌单

- `playlist`：只删 `.m3u8`。
- `exclusive`：删歌单 + 仅被它引用的曲目（引用计数 == 1）。
- `all`：删歌单 + 它引用的全部曲目。若存在被其他歌单共享的曲目，先备份并把共享曲目从其他歌单中移除（重写），再删曲目；任一重写失败则整体中止，不删任何曲目。
- 执行顺序：备份 → 计算计划 → （all 模式）重写其他歌单（写到原父目录，保留未删除行原文/注释/`#EXTINF`）→ 读回校验 → 删曲目（逐项验证消失）→ 删歌单 → 重新扫描校验。
- 逐项记录成功/失败，不得用计划数量冒充成功数量；任一重写/读回失败则停止，不删曲目；任一曲目删除失败则保留目标歌单并报告 `FailedTracks`。
- 任何一步失败都保留 `plan.json` 和备份，并明确报告已完成的步骤。备份只含歌单原始字节，不能恢复被删音频。

### 6.3 手工验证门槛

- 只读扫描可在任意时刻执行；写操作必须先通过 `test-write`：加锁、拒绝 Express、选择设备/存储、检查剩余空间，用唯一名称在歌单根目录创建探测文件，校验父 ID/名称/字节内容，删除后重新枚举确认不存在；全部通过后签发绑定设备与存储的 `write-approval.json`（2 小时有效）。失败则禁止批量写。详见 3A.2。
- 设备未就绪（WPD `GetDevices` 返回 0）时，所有设备命令以 `WATCH_NOT_READY` 退出，不猜测、不重试到死。

## 6.4 Phase 2 UI 实装记录（2026-11-26）

- **主题**：浅色“明澈 Clarity”（zinc 画布 + crimson `#C00F28`），WinForms 纯代码绘制，无第三方控件。
- **结构**：左侧设备/资料库侧栏，顶部标题与搜索，主体列表，底部状态、存储条与选择操作。
- **列表**：自绘虚拟列表（无原生 ListView），行高 54；支持 hover、Ctrl/Shift 多选、键盘与滚轮。原生 ListView 的 owner-draw 在 hover/滚动时会把整行刷成白色，自绘可彻底避开该渲染问题。
- **封面**：WPD 缩略图资源实测可用（1488×1488 JPEG），但 637 首歌分布在 451 个目录，逐目录读取会让首屏等待数分钟；按用户要求不读取封面。列表与详情使用专辑/曲目首字生成的单色占位图，不产生任何设备读取。
- **存储条**：读取 WPD `WPD_STORAGE_CAPACITY` / `WPD_STORAGE_FREE_SPACE_IN_BYTES`，底部展示音乐（MP3 总计，crimson）/其他/可用三段；容量不可用时退化为“可用 X · 容量未知”。
- **详情入口**：全部曲目双击或 Enter；歌单、重复组与孤儿曲目单击即打开详情（Ctrl/Shift 单击仍执行多选）。
- **时长**：`WPD_MEDIA_DURATION` 单位是毫秒，Scanner 转为 100ns ticks，否则全表显示 0:00。
- **入口**：UI 以 `winexe` 构建，无控制台窗口；带 CLI 参数时 `AttachConsole` 到父控制台，保持命令行输出。
- **写入**：生产 UI 默认写入模式。扫描后优先复用 2 小时 approval；没有有效许可时自动创建/读回/删除一个唯一临时探测歌单并签发 approval。成功显示「写入就绪」，失败显示「写入不可用 · 点击重试」；开发只读用环境变量 `GMM_READONLY=1`，不执行探测。
- **UI 删除**：歌单详情的「删除歌单…」→ 选择 `playlist`/`exclusive`/`all` → 后台重新扫描并比对计划（歌单或引用变化则中止）→ 备份全部歌单 → 执行 → 结果页/侧栏「撤销上次删除」。撤销只对未删除任何曲目的操作有效；连带删除的音频不可撤销。
- **批量删除与进度**：先取一次设备快照校验全部 objectId，再批量按 ID 删除，最后重新枚举一次统一复核；不再每首做两次全表枚举。删除/撤销时显示不可关闭的模态进度窗（阶段、进度条、预计剩余），阻止操作期间再发起其他文件操作。
- **撤销备份策略**：UI 备份只保留最近一次操作；新操作成功后删除旧备份，撤销成功后删除该次备份，启动时清理更早的 UI 备份。CLI 备份目录独立保留。
- **2026-11-26 后续**：用户通过 UI `all` 手动删除「网易云26-11-20日推30首」（30 首），当前真机基线 607/8/331/0；637/9/361 是此前基线，不是异常。
- **窗口**：最大化时把 `MaximizedBounds` 限制到工作区，避免任务栏/屏幕边缘裁切侧栏。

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
