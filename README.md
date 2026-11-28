# Garmin Music Manager

独立的 Garmin MTP 手表音乐管理器，不依赖 Garmin Express 的私有接口，直接通过标准 WPD/MTP 读写手表 `Music` 目录。当前已验证 Forerunner 965（2026-11-26）。

正常生产流程 UI 直接处于写入模式：扫描后自动检查/申请设备写许可，歌单详情里可直接删除。只读仅保留为开发调试开关（环境变量 `GMM_READONLY=1`）。写入仍经过 Express 检查、重新扫描、歌单备份和二次确认。

v2 起，双击 exe 默认打开「本地音乐库」：管理电脑上的音乐文件夹，只索引、不改文件。本机音乐和手表视图在同一个侧栏/窗口。

## 功能

- 本地音乐库（v2B）：添加文件夹、增量扫描、TagLib 标签与内嵌封面、歌曲/专辑/歌手/文件夹视图、搜索/筛选/分组、移动/改名自愈；只索引，不改名/搬动/删除本地文件。
- 导入到手表（v2C）：勾选歌曲/专辑/歌手/文件夹后预览新增/已在表/冲突/不支持/空间，再流式写入；可同时创建手表歌单；M3U/M3U8 可直接导入并在手表生成歌单。整批写完后只做一次整表复核，不再每首枚举一次（导入日志带 `ms=`）。
- 文件夹导入：勾选文件夹会递归读取磁盘上的音频文件（未进索引的自动补进本地库），默认按文件修改时间（下载顺序）排序；文件名全部带曲目编号前缀（如 `01 Song`）时按文件名排序。默认为该文件夹创建同名手表歌单。多选文件夹时可选择「合并为一个歌单」或「每个文件夹一个歌单」。
- 歌单引用已有曲目：跳过的同名冲突、`已在表` 和跳过导入的 `疑似已在表` 曲目都会按手表上的现有文件写进歌单；即使全部曲目都已在表，也能只创建歌单而不传输文件。
- 新文件自动录入：每个监视文件夹用 `FileSystemWatcher` 实时监听，2.5 秒防抖后增量扫描；启动、回到窗口时补扫，每 5 分钟兜底；后台静默更新，不弹窗。
- 只读扫描：设备、存储、`GarminDevice.xml`、曲目、歌单、歌单引用、重复组、孤儿曲目。
- WinForms 浅色列表 UI：搜索、Ctrl/Shift 多选、存储占用条（音乐/其他/可用）、歌单/重复组/孤儿单击看详情。
- 手表歌单删除/撤销：在侧栏「手表 → 歌单」选中一个歌单，底栏出现「删除歌单…」；选择删除范围、复核、备份后执行，未删除曲目时结果页可「撤销删除」。CLI 仍保留。
- CLI 写操作（需 `--confirm` 与写许可）：
  - 写路径验证 `test-write`。
  - 歌单删除：只删歌单、歌单 + 独占曲目、歌单 + 全部引用曲目。
  - 重复/孤儿清理：只清理 SHA-256 验证一致的重复候选；孤儿需显式 `--orphans`。
- 写前预检：单实例锁、拒绝 Express、路径白名单、设备/存储绑定 approval、剩余空间检查。
- 每次删除都重新枚举确认；WPD 删除结果集合不可信。未知结果会先对账，不会盲目重放写/删。
- 备份原始歌单字节；日志记录写命令、设备、计划摘要和结果。

## 构建

要求：

- Windows 10/11。
- .NET Framework 4.7.2（系统自带 `csc.exe`，不需要 .NET SDK）。
- **x86** 进程：Garmin 安装目录中的 WPD interop 程序集是 32 位。
- 需要 Garmin Express 提供 `Interop.PortableDeviceApiLib.dll` / `Interop.PortableDeviceTypesLib.dll` / `TagLibSharp.dll`（构建时复制，git 忽略）。若不在默认安装位置，设置：

```bat
set GARMIN_EXPRESS_DIR=D:\apps\Garmin\Express
build.cmd
```

构建与测试：

```bat
build.cmd
build.cmd test
```

产物：`bin\GarminMusicManager.exe`。UI 为 `winexe`；带 CLI 参数时自动附加到父控制台。

## 运行 UI

双击 `bin\GarminMusicManager.exe` 打开「本地音乐库」，不需要连接手表。

- 左下角「添加文件夹」选择音乐目录；「重新扫描音乐库」增量扫描。
- 左侧分类：最近添加 / 歌曲 / 专辑 / 歌手 / 歌单 / 文件夹；歌曲页可切换按专辑/歌手/文件夹分组；Ctrl+1..6 快速切换。
- 文件夹列表单击选中、双击进入；文件夹内按“子文件夹 → 音频文件”逐级浏览；根文件夹选中后底栏「移出选中文件夹」可移出库（不删磁盘文件）。
- 监视文件夹里的新增/修改会在几秒内自动进库；启动和回到窗口补扫，每 5 分钟兜底；也可手动「重新扫描音乐库」。
- 点击专辑/歌手/文件夹进入详情，左上角返回；歌曲双击在资源管理器中定位。
- 勾选歌曲/专辑/歌手/文件夹后点底部「导入到手表」：先只读扫描手表，预览新增/已在表/冲突/不支持/空间，再流式写入；可同时创建手表歌单。首次导入若没有写许可，会询问是否创建/删除临时歌单来验证写入。
- 「歌单」页可用「导入 M3U/M3U8…」把手里的歌单导入，并在手表生成对应歌单。
- 侧栏「手表」：全部曲目/歌单/重复曲目/孤儿曲目，和本机音乐在同一个窗口；点任意一项只读扫描手表，点「扫描手表」可重扫；「连接诊断」检查 Express、WPD/MTP、服务、存储和写许可。
- 本地库只索引，不改动原文件；导入不删除手表内容、不做镜像。本地歌单编辑（新建/排序/同步状态）尚未实现。
- 本地库数据在 `%LOCALAPPDATA%\GarminMusicManager\library.json`，导入账本在 `devices\`，封面缓存在 `artcache\`；首次使用请添加自己的音乐文件夹。

### 手表视图

手表的「全部曲目/歌单/重复曲目/孤儿曲目」和本机音乐在同一个侧栏。点任意一项会只读扫描手表（需要解锁、连接 USB、关闭 Express），列表显示在右侧；点「扫描手表」可重扫，点行可看详情。

在「歌单」页选中一个歌单，底栏会出现「删除歌单…」。流程与 v1 一致：选择删除范围 → 重新扫描并复核计划 → 备份全部歌单 → 批量删除并复核；只删歌单（不连带删曲目）时，结果页和底栏都有撤销入口。删除音频不可撤销。

## CLI

所有命令在连接手表、解锁并关闭 Garmin Express 后执行。直接从终端运行以便看到输出。

```bat
bin\GarminMusicManager.exe devices
bin\GarminMusicManager.exe report --out reports\scan.json
bin\GarminMusicManager.exe diagnose
```

`diagnose` 只读检查 Express、WPD/MTP、PnP、WPD 服务、存储读取和写许可，输出 PASS/WARN/FAIL 与修复建议；发现连接故障时退出码为 18。

本地音乐库命令（不需要手表；与 UI 共用 `%LOCALAPPDATA%\GarminMusicManager\library.json`）：

```bat
bin\GarminMusicManager.exe library-add --path <folder> [--flat]
bin\GarminMusicManager.exe library-scan
bin\GarminMusicManager.exe library-list [--status Ok] [--limit 50]
bin\GarminMusicManager.exe library-remove --path <folder>
```

`library-add` 默认递归；`--flat` 只扫描当前层。`library-scan` 会读标签并计算 SHA-256（用于移动/改名自愈），首次扫描可能需要等待；`--status` 接受 `Ok` / `Missing` / `Offline` / `CloudOnly` / `Unreadable` / `Suspicious`。

写路径验证（必须先成功，签发 2 小时写许可）：

```bat
bin\GarminMusicManager.exe test-write --confirm
```

M0 写入验证（临时对象；验证后**必须**清理）：

```bat
bin\GarminMusicManager.exe spike-write --confirm
bin\GarminMusicManager.exe spike-cleanup --confirm
```

`spike-write` 在 `Music` 下创建 `_gmm_import_spike_<id>` 目录，写入带/不带 Audio 内容类型的两个 WAV，并写 `0:/MUSIC/...` 与 `Music\...` 两种歌单；它只新建自己的对象，不碰现有音乐。`spike-cleanup` 删除所有带这些前缀的对象。

临时测试歌单（创建后**不会**自动删除，供删除流程验证）：

```bat
bin\GarminMusicManager.exe create-test-playlist --confirm
```

删除歌单。省略 `--confirm` 只做计划展示（DRY_RUN），不写设备：

```bat
bin\GarminMusicManager.exe delete-playlist --name <歌单名> --mode playlist
bin\GarminMusicManager.exe delete-playlist --name <歌单名> --mode playlist --confirm
```

`--mode`：

- `playlist`：只删 `.m3u8`。
- `exclusive`：删歌单 + 只被它引用的曲目。
- `all`：删歌单 + 它引用的全部曲目；被其他歌单共享的曲目会先从那些歌单重写移除，重写读回校验失败则整体中止。若重写会让另一个歌单变空，拒绝执行。
- 引用解析不完整（存在未解析/歧义条目）时，`exclusive`/`all`/`clean` 拒绝执行。

重复/孤儿清理：

```bat
bin\GarminMusicManager.exe clean
bin\GarminMusicManager.exe clean --unreferenced-duplicates --dry-run
bin\GarminMusicManager.exe clean --orphans
bin\GarminMusicManager.exe clean --orphans --confirm
```

`clean` 默认只做 dry-run；只有 `--confirm` 才删除。默认计划只包含 SHA-256 验证一致的、引用计数为 0 的重复候选；`--orphans` 再包含未加入任何歌单且不在任何重复组里的曲目。`--unreferenced-duplicates` 是兼容别名，无额外含义。

## 安全规则

- 默认只读；写操作必须 `--confirm`，并且先通过 `test-write` 拿到 approval。
- approval 位于 `%LOCALAPPDATA%\GarminMusicManager\write-approval.json`，绑定 PnP ID + storage object ID，2 小时过期；换设备/存储或过期必须重跑 `test-write`。
- 写命令打开设备前检查单实例锁并拒绝 Garmin Express；Express 运行时不写入。
- 所有写入路径经过严格白名单：只允许 `GarminDevice.xml` 声明的媒体根（通常为 `Music`）；拒绝绝对路径、盘符/URI、`..`、保留目录。
- 每个计划对象都校验当前 objectId 与路径；陈旧对象不会被删除。
- 歌单重写先删除旧对象、再写新对象、再读回比对；写入抛错会报 `OUTCOME_UNKNOWN` 并停止，不会盲目重试。
- 删除用“删除 → 重新枚举不存在”确认；WPD 结果集合不作为成功依据。
- 备份只包含歌单原始字节。**被删除的音频无法从备份恢复。**
- `clean` 的备份只有歌单 + 计划/结果，不包含音频。
- 不触碰 `Garmin\`、固件、地图、Express 缓存 `mediacache.db`。
- 报告中的重复组在 SHA-256 验证前都是“疑似”；`clean` 只删除验证一致的候选。
- 引用解析不完整时，依赖引用计数的删除全部拒绝。

## 备份与日志

- CLI 写命令的备份在**当前工作目录**的 `backups\<yyyyMMdd-HHmmss>-<id>\`：
  - `delete-playlist`：`playlists/` 原始歌单字节 + `playlists.json` + `plan.json` + `result.json`。
  - `clean`：同样的歌单备份 + `plan.json` + `result.json`。
- UI 删除的备份在 `%LOCALAPPDATA%\GarminMusicManager\backups\<timestamp>-<id>\`，内容与 `delete-playlist` 相同。该目录最多保留最近一次操作；启动时清掉更早的 UI 备份。
- 日志在 exe 同目录的 `logs\gmm-yyyyMMdd.log`，一行一条：UTC 时间、命令、设备、计划摘要、结果。写日志失败不影响命令。
- `backups/`、`logs/`、`bin/`、`reports/` 已在 `.gitignore` 中忽略。

## 手动验证顺序

按设计 §3A.7，每次都先离线测试，再真机只读，再测试对象，最后才考虑真实数据：

1. `build.cmd test` 全绿。
2. 真机只读 `report`，核对基线（当前 637 曲目 / 9 歌单 / 361 条 / 0 未解析）。
3. FakeWpdSession 的状态化失败用例（包含非法模式、哈希不匹配、陈旧对象、重写为空、删除失败）通过。
4. `test-write --confirm` → `WRITE_TEST_OK`。
5. `create-test-playlist --confirm` → `delete-playlist --mode playlist` 干跑 → `--confirm`。
6. `exclusive` / `all` 只在一次性测试数据上验证；**不要在重要歌单上试**。
7. `clean` 默认干跑；确认候选与备份策略后才能 `--confirm`。`all` 放最后。

写完后手表可能需要断开重连（必要时重启）才刷新音乐索引。

## 已验证 / 未验证

2026-11-26，Forerunner 965：

- 44 个离线测试通过，覆盖读取重试、删除对账、approval 拒绝、三种歌单删除模式、批量删除/复核、清理计划与失败保护。
- `test-write` 成功，创建/读回/删除探测歌单并重新枚举确认，approval 已签发。
- 创建 `_gmm_delete_test_<guid>.m3u8`，CLI 与 UI 都成功删除了该临时歌单；删除后报告回到 637/9/361/0，未改动任何已有音乐/歌单；备份含全部歌单原始字节。
- UI 撤销删除实测成功：删除临时歌单 → 结果页「撤销删除」→ 日志 `UNDO_OK`，歌单恢复；随后再次删除并清理，报告最终回到 637/9/361/0。
- 缺少 approval、错绑 storage、过期 approval 三种情况都在打开写路径前被拒绝（`WRITE_NOT_APPROVED`，退出码 16），设备未发生写入。
- `clean --unreferenced-duplicates --dry-run` 只读跑通：98 组哈希确认、1 组疑似、102 个重复候选、0 个孤儿候选；未删除任何文件。
- `exclusive` / `all` / `clean --confirm` 的删除逻辑只有 FakeWpdSession 离线测试覆盖；**没有在真表删除现有音频**。`clean --confirm` 需要另行明确授权。
- 操作日志已写入 `bin\logs\gmm-20261126.log`。
- 存储条实测：音乐 5.5 GB / 其他 10.4 GB / 可用 13.0 GB。
- 2026-11-26 后续：用户通过 UI `all` 模式手动删除了「网易云26-11-20日推30首」（30 首），这是用户主动操作，不是异常；当前设备基线为 **607 曲目 / 8 歌单 / 331 条 / 0 未解析**。该次删除约 2 分钟，促成批量删除/一次复核优化与新进度窗。
- **2026-11-27 M0 写入验证**：`spike-write` 成功创建目录、两个 WAV（带 Audio 内容类型与不设置内容类型）和两个歌单；两种 WAV 读回字节一致，均可播放。`0:/MUSIC/...` 与 `Music\...` 两种歌单写法都被手表规范化为大写 `0:/MUSIC/...`；拔插后手表可见。`spike-cleanup` 删除 2 文件 / 1 目录 / 2 歌单，基线恢复 **608 曲目 / 8 歌单 / 332 条 / 0 未解析**。本轮只完成写入能力与 spike；本地库、导入、歌单 UI 尚未实现。
- **2026-11-27 v2B 本地库**：61 个离线测试通过；扫描、移动/改名自愈、文件名回退、存储/损坏 JSON 恢复有覆盖。UI 用临时 WAV 演示库验证了歌曲宽列表、44px 封面、专辑/歌手/文件夹分类、专辑详情、搜索/筛选/分组和 Ctrl+1..6；演示数据与截图已清理，当前本地库为空，需自行添加音乐文件夹。
- **2026-11-27 v2C 导入**：78 个离线测试通过，覆盖导入计划（新增/已在表/疑似/冲突/不支持/缺失/重复/空间）、目标路径、FakeWPD 流式写入、覆盖、失败不写歌单、歌单语义校验和 M3U 解析。真机导入预览已跑通（手表显示 13.3 GB 可用，未实际写入）；需连接手表做一次受控导入。
- **2026-11-27 自动录入**：用临时文件夹实测，新建 WAV 数秒内自动进库并解析标题/艺人；启动补扫把之前未扫描的 `F:\Q音网易云日推缓存01` 收录了 376 首（库从 348 变 725）；测试文件夹已移出、临时文件已删除。
- **2026-11-27 文件夹导入与单窗口**：文件夹行曲目数改按磁盘音频统计；勾选文件夹导入时递归读取磁盘、自动补索引，按资源管理器文件名顺序排序，默认勾选同名手表歌单。单窗口、文件夹层级、移出文件夹和图标已完成；78 个离线测试通过。
- **2026-11-27 多文件夹歌单与删除并回**：82 个离线测试通过；新增导入服务测试覆盖跳过同名/疑似曲目进歌单、全部已在表时只创建歌单、一次写多个歌单、跨歌单重复曲目解析。手表歌单删除/撤销入口已从 v1 并回单窗口。
- **2026-11-28 真机删除与导入提速**：83 个离线测试通过；新增批量复核测试（6 首只允许 ≤6 次枚举，旧实现约 9 次）。在 Forerunner 965 上用临时歌单实测 UI「删除歌单」成功（仅删歌单），临时歌单已清理，真实歌单未动；UI 撤销尚未在真机完整跑一遍。用户一次 111 首真机导入成功但耗时数分钟，确认瓶颈是逐首全表枚举；已改为整批写入后一次复核，待下次真机导入复测耗时。
- **2026-11-28 文件夹顺序**：文件夹导入排序从「文件名 A-Z」改为「文件修改时间（下载顺序）」，仅当文件夹内全部文件都带曲目编号前缀时才按文件名。Q音下载文件夹的时间戳是 2 秒递增的下载顺序，与歌名 A-Z 不同；旧实现会写成 A-Z，新实现写成下载顺序。已构建通过，待真机重导一个文件夹确认手表端显示顺序。

## 退出码

| 码 | 含义 |
|----|------|
| 0 | 成功 |
| 1 | 未处理异常 |
| 2 | 用法错误 / 非法 `--mode` |
| 3 | `WATCH_NOT_READY`（等待超时） |
| 4 | 缺少 `--confirm` |
| 5 | 找不到歌单根目录 |
| 6 | 写入/读回校验失败 |
| 7 | 歌单名歧义 |
| 8 | 找不到歌单 |
| 9 | 媒体根不可信 |
| 10 | 剩余空间不足 |
| 11 | 删除未生效（test-write） |
| 12 | 引用解析不完整，拒绝按引用计数删除 |
| 13 | 部分曲目删除失败（保留目标歌单） |
| 14 | 删除/清理失败 |
| 15 | 写入结果未知（`OUTCOME_UNKNOWN`） |
| 16 | 无有效写许可（缺失/过期/设备不匹配） |
| 17 | 备份失败，未执行删除 |
| 18 | 诊断发现连接故障 |

## 已知限制

- MTP 栈会返回忙/超时；读操作对 `ERROR_BUSY`/`ERROR_GEN_FAILURE`/`ERROR_NOT_READY` 做指数退避重试，但无法修复系统栈。
- 手表的媒体索引刷新可能需要断连/重连或重启。
- `all` 模式的歌单重写是“删旧对象 → 写新对象”；不支持原子替换，中途失败依备份恢复。
- 逐曲目删除/验证会重新枚举，歌曲量大时较慢。
- 备份不含音频，删除音轨不可恢复；UI 的「撤销上次删除」只对没有删除任何曲目的操作有效。
- 封面不读取：637 首歌分布在 451 个目录，逐目录读 WPD 缩略图会让首屏等待数分钟。
- 不处理 DRM；WMA 不在支持列表内；只写 MP3/M4A/AAC/WAV 与 M3U/M3U8 到 `Music`。
- 本地库只索引：不播放、不编辑标签/封面、不转码；本地歌单编辑尚未实现，M3U 导入已可用。
- 本地库首次扫描会对新增/变化文件计算 SHA-256，曲目多时需要等待；封面只读内嵌图，不联网抓取。
- 本地库的歌手/专辑按标签聚合；标签读不出时按文件名和父文件夹回退，结果可能不准确。
- 文件夹浏览的曲目数按磁盘音频文件统计；勾选文件夹导入时会自动补齐未索引文件（读标签/哈希），首次可能稍慢。
- 自动录入依赖 `FileSystemWatcher`；网络盘/OneDrive 可能漏事件，靠启动、窗口激活和 5 分钟兜底扫描；程序关闭期间的新文件在下次启动补扫。
- 启动补扫会扫描所有已添加文件夹；首次补齐未扫描的大文件夹可能耗时。后台扫描时若列表有选中项，不会强制刷新列表，侧栏会提示已更新。
- 导入默认跳过同名/疑似已在表的曲目；覆盖同名会删除旧文件（预览中会显示）。跳过的项仍会按手表现有文件写入歌单。导入完成后手表可能需要断开重连才刷新索引。
- v2C 的导入只有 FakeWpdSession 离线测试；真机导入尚未验证，需要连接手表做一次受控测试。
- UI 的手表删除/撤销已并回单窗口，离线测试覆盖删除计划/执行；真机 UI 删除/撤销需要再做一次临时歌单验证。
- UI 目前只接了歌单删除；重复/孤儿清理仍通过 CLI。生产默认写入模式，开发只读需 `GMM_READONLY=1`。
- 需要写入时若没有有效写许可（导入、删除、撤销），会询问是否创建/删除一个临时探测歌单来验证；探测不触碰已有文件。
