# Garmin Music Manager v2A — 设备写入与连接诊断 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在不改 UI 的前提下，证明并实现手表的建目录、流式写入音频、读回校验和歌单写入，并交付可执行的连接诊断 CLI；为 v2 的导入功能铺路。

**Architecture:** 扩展 `IWpdSession`/`WpdSession` 的写能力；用 CLI spike 在真机创建临时目录、WAV 和两种格式的 `.m3u8` 验证；诊断服务用可替换探针（Express/WPD/存储/服务）输出结构化检查结果。所有写操作复用 v1 的 approval、单实例和路径白名单。

**Tech Stack:** .NET Framework 4.7.2, C# 5, x86, WPD COM interop, custom test runner (`build.cmd test`), `System.Management`/`System.ServiceProcess` for diagnostics.

**Spec:** [2026-11-27-garmin-music-manager-v2-design.md](../specs/2026-11-27-garmin-music-manager-v2-design.md)

## Global Constraints

- C# 5 / .NET Framework 4.7.2 / x86；使用 `build.cmd`（系统 `csc.exe`），不引入 .NET SDK 或 NuGet 运行时依赖。
- 只允许写入 `GarminDevice.xml` 声明的媒体根；写路径必须过 `PathGuard` 严格模式。
- 所有设备写操作必须有有效的 `write-approval.json`；先拿单实例锁；`express.exe` 运行时拒绝写入。
- 不删除任何现有用户数据。spike 只能创建/删除带 `_gmm_import_spike_`、`_gmm_fmt_vol_`、`_gmm_fmt_rel_` 前缀的对象。
- 测试是静态 `[Test]` 方法，使用 `Check` 断言；`build.cmd test` 会编译 `src/Core` + `tests` 并运行全部。UI 不在本计划的测试编译范围内。
- 本计划只做 CLI 与 Core；本地库、宽列表 UI、导入对话框、歌单管理 UI 留给后续计划。

## 范围拆分

v2 规范覆盖多个子系统。按 writing-plans 的规则拆开，本计划是 **v2A**：

| 计划 | 内容 | 依赖 |
|---|---|---|
| **v2A（本文件）** | M0 真机 spike、WPD 建目录/流式写/校验、诊断核心与 CLI | v1 写路径与 approval |
| v2B | M2 本地库、宽列表 UI、封面、移动自愈、诊断面板 | v2A 的写入/诊断结果 |
| v2C | M3 导入（歌曲/专辑/文件夹）、M4 歌单同步、M5 打磨 | v2A + v2B |

v2B/v2C 在 v2A 的真机结果出来后编写，避免在未验证的写入能力上铺 UI。

---

## Task 1: 扩展 WPD 抽象与 Fake

**Files:**
- Modify: `src/Core/Wpd/IWpdSession.cs`
- Modify: `src/Core/Wpd/WpdSession.cs`（先加临时 stub，Task 2 替换为真实实现）
- Modify: `tests/FakeWpdSession.cs`
- Create: `tests/WpdWriteTests.cs`

**Interfaces:**
- Consumes: 现有 `WpdEntry`、`WpdRetry`、`FakeWpdSession`。
- Produces:
  - `string IWpdSession.CreateFolder(string parentObjectId, string name)`
  - `string IWpdSession.WriteFileStream(string parentObjectId, string name, Stream source, long length, Guid contentType, Action<long, long> progress)`
  - `FakeWpdSession.LastWrittenBytes`（`byte[]`）
  - `FakeWpdSession.LastWriteContentType`（`Guid`）
  - `FakeWpdSession.FailWrites`（`HashSet<string>`，按文件名模拟失败）

- [ ] **Step 1: 写失败测试**

Create `tests/WpdWriteTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class WpdWriteTests
    {
        private static FakeWpdSession Session()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry root = new WpdEntry();
            root.ObjectId = "D";
            root.Path = "Music";
            root.Name = "Music";
            root.IsFolder = true;
            fake.AddEntry(root);
            return fake;
        }

        [Test]
        public static void CreateFolderAddsChild()
        {
            FakeWpdSession fake = Session();
            string id = fake.CreateFolder("D", "Album");
            WpdEntry created = null;
            foreach (WpdEntry e in fake.EnumerateAll())
                if (e.ObjectId == id) created = e;
            Check.True(created != null, "created entry");
            Check.Equal("Music\\Album", created.Path, "path");
            Check.True(created.IsFolder, "folder");
        }

        [Test]
        public static void WriteFileStreamWritesBytesAndProgress()
        {
            FakeWpdSession fake = Session();
            byte[] data = new byte[] { 1, 2, 3, 4, 5 };
            List<long> progress = new List<long>();
            string id = fake.WriteFileStream("D", "x.mp3", new MemoryStream(data), data.Length,
                Guid.NewGuid(), delegate(long done, long total) { progress.Add(done); });
            Check.Equal(5, fake.LastWrittenBytes.Length, "bytes");
            Check.Equal(5L, progress[progress.Count - 1], "progress");
            Check.True(fake.ReadFile(id) != null, "file exists");
        }

        [Test]
        public static void WriteFileStreamMissingParentThrows()
        {
            FakeWpdSession fake = Session();
            bool threw = false;
            try
            {
                fake.WriteFileStream("NOPE", "x.mp3", new MemoryStream(new byte[1]), 1,
                    Guid.Empty, null);
            }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "missing parent must throw");
        }

        [Test]
        public static void WriteFileStreamFailureHookThrows()
        {
            FakeWpdSession fake = Session();
            fake.FailWrites.Add("x.mp3");
            bool threw = false;
            try
            {
                fake.WriteFileStream("D", "x.mp3", new MemoryStream(new byte[1]), 1,
                    Guid.Empty, null);
            }
            catch (COMException) { threw = true; }
            Check.True(threw, "failure hook must throw");
        }
    }
}
```

- [ ] **Step 2: 运行测试，确认因接口/方法缺失而失败**

Run: `build.cmd test`
Expected: 编译失败，提示 `IWpdSession` 没有 `CreateFolder` / `WriteFileStream`，或 `FakeWpdSession` 未实现接口。

- [ ] **Step 3: 扩展接口与 Fake**

Modify `src/Core/Wpd/IWpdSession.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;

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
        string CreateFolder(string parentObjectId, string name);
        string WriteFileStream(string parentObjectId, string name, Stream source,
            long length, Guid contentType, Action<long, long> progress);
        void DeleteObject(string objectId);
        ulong GetFreeSpace();
    }
}
```

Modify `tests/FakeWpdSession.cs`：在文件顶部加入 `using System.IO;`；在 `FailDeletes` 声明附近加入：

```csharp
public readonly HashSet<string> FailWrites = new HashSet<string>();
public byte[] LastWrittenBytes;
public Guid LastWriteContentType;
```

在 `WriteTextFile` 之后加入：

```csharp
public string CreateFolder(string parentObjectId, string name)
{
    WpdEntry parent = Find(parentObjectId);
    if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
    if (!parent.IsFolder) throw new InvalidOperationException("parent is not a folder: " + parentObjectId);
    string id = "W" + (_next++).ToString();
    WpdEntry entry = new WpdEntry();
    entry.ObjectId = id;
    entry.ParentId = parentObjectId;
    entry.Name = name;
    entry.OriginalFileName = name;
    entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
    entry.IsFolder = true;
    _entries.Add(entry);
    return id;
}

public string WriteFileStream(string parentObjectId, string name, Stream source,
    long length, Guid contentType, Action<long, long> progress)
{
    if (FailWrites.Contains(name)) throw new COMException("simulated write failure: " + name);
    WpdEntry parent = Find(parentObjectId);
    if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
    if (!parent.IsFolder) throw new InvalidOperationException("parent is not a folder: " + parentObjectId);
    byte[] data = new byte[(int)length];
    int offset = 0;
    while (offset < data.Length)
    {
        int read = source.Read(data, offset, data.Length - offset);
        if (read <= 0) break;
        offset += read;
        if (progress != null) progress(offset, length);
    }
    if (offset != data.Length)
        throw new InvalidOperationException("short read: expected " + length + " got " + offset);
    string id = "G" + (_next++).ToString();
    _files[id] = data;
    LastWrittenBytes = data;
    LastWriteContentType = contentType;
    WpdEntry entry = new WpdEntry();
    entry.ObjectId = id;
    entry.ParentId = parentObjectId;
    entry.Name = name;
    entry.OriginalFileName = name;
    entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
    entry.Size = (ulong)data.Length;
    entry.ContentType = contentType.ToString();
    _entries.Add(entry);
    return id;
}

private WpdEntry Find(string objectId)
{
    foreach (WpdEntry entry in _entries)
        if (entry.ObjectId == objectId) return entry;
    return null;
}
```

Modify `src/Core/Wpd/WpdSession.cs`，先加临时 stub，保证真实类满足新接口（Task 2 替换为真实实现）：

```csharp
public string CreateFolder(string parentObjectId, string name)
{
    throw new NotSupportedException("CreateFolder is implemented in Task 2");
}

public string WriteFileStream(string parentObjectId, string name, Stream source,
    long length, Guid contentType, Action<long, long> progress)
{
    throw new NotSupportedException("WriteFileStream is implemented in Task 2");
}
```

- [ ] **Step 4: 运行测试，确认通过**

Run: `build.cmd test`
Expected: 所有现有测试 + 4 个新测试通过（总数比 v1 多 4）。

- [ ] **Step 5: 提交**

```bash
git add src/Core/Wpd/IWpdSession.cs src/Core/Wpd/WpdSession.cs tests/FakeWpdSession.cs tests/WpdWriteTests.cs
git commit -m "feat: add folder and streamed file primitives to WPD abstraction"
```

---

## Task 2: 实现真实 WpdSession 的建目录与流式写入

**Files:**
- Create: `src/Core/Wpd/WpdContentTypes.cs`
- Modify: `src/Core/Wpd/WpdSession.cs`

**Interfaces:**
- Consumes: Task 1 的 `CreateFolder` / `WriteFileStream` 契约；现有 `WpdKeys`、`WpdGuids`、`FindChildByName`。
- Produces:
  - `WpdContentTypes.Folder` / `Audio` / `Playlist`
  - 真实 `WpdSession.CreateFolder`
  - 真实 `WpdSession.WriteFileStream`

- [ ] **Step 1: 先写失败测试（常量 + 契约）**

在 `tests/WpdWriteTests.cs` 增加：

```csharp
[Test]
public static void ContentTypeGuidsAreDistinct()
{
    Check.True(WpdContentTypes.Folder != WpdContentTypes.Audio, "folder/audio");
    Check.True(WpdContentTypes.Audio != WpdContentTypes.Playlist, "audio/playlist");
    Check.Equal("4ad2c85e-5e2e-4435-8866-47d9a1e4e2f6",
        WpdContentTypes.Audio.ToString(), "audio guid");
}
```

Run: `build.cmd test`
Expected: 编译失败，`WpdContentTypes` 不存在。

- [ ] **Step 2: 添加内容类型常量**

Create `src/Core/Wpd/WpdContentTypes.cs`:

```csharp
using System;

namespace GarminMusicManager.Core.Wpd
{
    public static class WpdContentTypes
    {
        public static readonly Guid Folder = new Guid("27e2e392-a111-48e0-ab0c-e17705a05f85");
        public static readonly Guid Audio = new Guid("4ad2c85e-5e2e-4435-8866-47d9a1e4e2f6");
        public static readonly Guid Playlist = new Guid("1a33f7e4-af13-48f5-994e-77369dfe04a3");
    }
}
```

Run: `build.cmd test`
Expected: 新测试通过；其余测试仍通过。

- [ ] **Step 3: 实现 `WpdSession` 写方法**

用以下实现替换 Task 1 加的两个 stub（`CreateFolder` / `WriteFileStream`），放在 `src/Core/Wpd/WpdSession.cs` 的 `WriteTextFile` 之后：

```csharp
public string CreateFolder(string parentObjectId, string name)
{
    Api.IPortableDeviceValues values = NewValues();
    SetString(values, WpdKeys.ObjectParentId, parentObjectId);
    SetString(values, WpdKeys.ObjectName, name);
    SetString(values, WpdKeys.ObjectOriginalFileName, name);
    SetGuid(values, WpdKeys.ObjectContentType, WpdContentTypes.Folder);
    string created = null;
    _content.CreateObjectWithPropertiesOnly(values, out created);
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

private static Api.IPortableDeviceValues NewValues()
{
    return (Api.IPortableDeviceValues)(object)new Types.PortableDeviceValuesClass();
}

private static void SetGuid(Api.IPortableDeviceValues values,
    Api._tagpropertykey key, Guid value)
{
    Api._tagpropertykey local = key;
    Guid copy = value;
    values.SetGuidValue(ref local, ref copy);
}
```

- [ ] **Step 4: 运行测试与编译**

Run: `build.cmd test`
Expected: 全绿；`WpdSession` 实现接口；App 也能编译（`build.cmd` 的 winexe 编译通过）。

- [ ] **Step 5: 提交**

```bash
git add src/Core/Wpd/WpdContentTypes.cs src/Core/Wpd/WpdSession.cs tests/WpdWriteTests.cs
git commit -m "feat: implement WPD folder creation and streamed audio writes"
```

---

## Task 3: WAV 测试文件与 M0 真机 spike 命令

**Files:**
- Create: `src/Core/Import/ToneWav.cs`
- Create: `src/Cli/SpikeCommands.cs`
- Create: `tests/ToneWavTests.cs`
- Modify: `src/Cli/CliApp.cs`（命令分发、usage、helper 可见性）

**Interfaces:**
- Consumes: Task 1/2 的写方法；`WriteApprovalStore`；`Preflight`；`GarminPaths`；`CliApp` 的 `FindForerunner` / `LoadPaths` / `FindEntryByPath` / `FindFolderByPath`。
- Produces:
  - `byte[] ToneWav.CreateSilence(int sampleRate, int seconds)`
  - CLI `spike-write --confirm`
  - CLI `spike-cleanup --confirm`

- [ ] **Step 1: 写 WAV 失败测试**

Create `tests/ToneWavTests.cs`:

```csharp
using System.Text;
using GarminMusicManager.Core.Import;

namespace GarminMusicManager.Tests
{
    public static class ToneWavTests
    {
        [Test]
        public static void CreatesValidPcmSilence()
        {
            byte[] wav = ToneWav.CreateSilence(44100, 1);
            Check.Equal(44 + 44100 * 2, wav.Length, "wav length");
            Check.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4), "riff");
            Check.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4), "wave");
            Check.Equal("fmt ", Encoding.ASCII.GetString(wav, 12, 4), "fmt");
            Check.Equal("data", Encoding.ASCII.GetString(wav, 36, 4), "data");
            Check.Equal(88200, wav.Length - 44, "data bytes");
        }
    }
}
```

Run: `build.cmd test`
Expected: 编译失败，`ToneWav` 不存在。

- [ ] **Step 2: 实现 WAV 生成**

Create `src/Core/Import/ToneWav.cs`:

```csharp
using System.IO;
using System.Text;

namespace GarminMusicManager.Core.Import
{
    public static class ToneWav
    {
        public static byte[] CreateSilence(int sampleRate, int seconds)
        {
            int dataSize = sampleRate * seconds * 2; // mono, 16-bit
            using (MemoryStream memory = new MemoryStream(44 + dataSize))
            using (BinaryWriter writer = new BinaryWriter(memory, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);            // PCM
                writer.Write((short)1);            // mono
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);      // byte rate
                writer.Write((short)2);            // block align
                writer.Write((short)16);           // bits per sample
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                writer.Write(new byte[dataSize]);
                writer.Flush();
                return memory.ToArray();
            }
        }
    }
}
```

Run: `build.cmd test`
Expected: `ToneWavTests` 通过。

- [ ] **Step 3: 让 CliApp 的辅助方法可复用**

Modify `src/Cli/CliApp.cs`：
- 把 `LoadPaths`、`FindEntryByPath`、`FindFolderByPath`、`FindForerunner` 的 `private static` 改为 `internal static`。
- 在 `Run` 的分发里加入：

```csharp
if (args[0] == "spike-write") return SpikeCommands.Write(args);
if (args[0] == "spike-cleanup") return SpikeCommands.Cleanup(args);
```

（`diagnose` 分发和 `Diagnose` 方法在 Task 5 添加；本任务不提前引入，避免编译失败。）

- [ ] **Step 4: 实现 spike 命令**

Create `src/Cli/SpikeCommands.cs`：

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Cli
{
    internal static class SpikeCommands
    {
        private const string FolderPrefix = "_gmm_import_spike_";
        private const string VolPrefix = "_gmm_fmt_vol_";
        private const string RelPrefix = "_gmm_fmt_rel_";

        public static int Write(string[] args)
        {
            if (Array.IndexOf(args, "--confirm") < 0)
            {
                Console.WriteLine("Refusing to write without --confirm");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            try
            {
                Preflight.RefuseIfExpressRunning();
                WpdDeviceInfo target = CliApp.FindForerunner();
                if (target == null)
                {
                    Console.WriteLine("WATCH_NOT_READY");
                    return 3;
                }
                using (WpdSession session = new WpdSession())
                {
                    session.Open(target.PnpId);
                    GarminPaths paths = CliApp.LoadPaths(session);
                    if (!paths.RootTrusted)
                    {
                        Console.WriteLine("ROOT_UNTRUSTED");
                        return 9;
                    }
                    try { WriteApprovalStore.Require(target.PnpId, session.StorageObjectId); }
                    catch (Exception ex)
                    {
                        Console.WriteLine("WRITE_NOT_APPROVED: " + ex.Message);
                        return 16;
                    }
                    WpdEntry trackRoot = CliApp.FindFolderByPath(session, paths.TrackRoot);
                    WpdEntry playlistRoot = CliApp.FindFolderByPath(session, paths.PlaylistRoot);
                    if (trackRoot == null || playlistRoot == null)
                    {
                        Console.WriteLine("MEDIA_ROOT_NOT_FOUND");
                        return 5;
                    }

                    string id = Guid.NewGuid().ToString("N").Substring(0, 8);
                    string folderName = FolderPrefix + id;
                    string dirPath = DevicePaths.Normalize(paths.TrackRoot + "\\" + folderName);
                    string volName = VolPrefix + id + ".m3u8";
                    string relName = RelPrefix + id + ".m3u8";
                    string audioName = "track_audio.wav";
                    string plainName = "track_plain.wav";
                    try
                    {
                        paths.WriteGuard.ThrowIfNotAllowed(dirPath);
                        paths.WriteGuard.ThrowIfNotAllowed(paths.PlaylistRoot + "\\" + volName);
                        paths.WriteGuard.ThrowIfNotAllowed(paths.PlaylistRoot + "\\" + relName);

                        string folderId = session.CreateFolder(trackRoot.ObjectId, folderName);
                        byte[] wav = ToneWav.CreateSilence(44100, 1);
                        bool audioOk = TryWriteVariant(session, folderId, audioName, wav,
                            WpdContentTypes.Audio);
                        bool plainOk = TryWriteVariant(session, folderId, plainName, wav,
                            Guid.Empty);
                        if (!audioOk && !plainOk)
                        {
                            Console.WriteLine("SPIKE_WRITE_FAILED: both WAV variants failed");
                            return 6;
                        }
                        string wavName = audioOk ? audioName : plainName;

                        string volLine = "0:/" + paths.TrackRoot.ToUpperInvariant()
                            + "/" + folderName + "/" + wavName;
                        string relLine = paths.TrackRoot + "\\" + folderName + "\\" + wavName;
                        string volId = session.WriteTextFile(playlistRoot.ObjectId, volName,
                            volLine + "\r\n");
                        string relId = session.WriteTextFile(playlistRoot.ObjectId, relName,
                            relLine + "\r\n");
                        if (session.ReadTextFile(volId) != volLine + "\r\n"
                            || session.ReadTextFile(relId) != relLine + "\r\n")
                        {
                            Console.WriteLine("SPIKE_WRITE_FAILED: playlist read-back mismatch");
                            return 6;
                        }

                        string summary = "folder=" + dirPath + " file=" + wavName
                            + " audioContentType=" + (audioOk ? "ok" : "failed")
                            + " plainContentType=" + (plainOk ? "ok" : "failed")
                            + " playlists=" + volName + "," + relName;
                        Console.WriteLine("SPIKE_WRITE_OK " + summary);
                        Console.WriteLine("下一步：拔插手表，检查音乐/歌单是否可见；确认后运行 spike-cleanup --confirm");
                        OperationLog.Write("spike-write", target.FriendlyName, summary, "SPIKE_WRITE_OK");
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("SPIKE_WRITE_FAILED: " + Describe(ex));
                        OperationLog.Write("spike-write", target.FriendlyName, "-",
                            "SPIKE_WRITE_FAILED: " + Describe(ex));
                        return 6;
                    }
                }
            }
            finally { Preflight.ReleaseSingleInstance(); }
        }

        public static int Cleanup(string[] args)
        {
            if (Array.IndexOf(args, "--confirm") < 0)
            {
                Console.WriteLine("Refusing to clean without --confirm");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            try
            {
                Preflight.RefuseIfExpressRunning();
                WpdDeviceInfo target = CliApp.FindForerunner();
                if (target == null)
                {
                    Console.WriteLine("WATCH_NOT_READY");
                    return 3;
                }
                using (WpdSession session = new WpdSession())
                {
                    session.Open(target.PnpId);
                    GarminPaths paths = CliApp.LoadPaths(session);
                    int folders = 0, files = 0, playlists = 0;

                    List<WpdEntry> all = new List<WpdEntry>(session.EnumerateAll());
                    foreach (WpdEntry entry in all)
                    {
                        if (entry.IsFolder) continue;
                        string name = string.IsNullOrEmpty(entry.OriginalFileName)
                            ? entry.Name : entry.OriginalFileName;
                        if (!name.StartsWith(VolPrefix, StringComparison.OrdinalIgnoreCase)
                            && !name.StartsWith(RelPrefix, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (!WpdRetry.DeleteWithReconcile(session, entry.ObjectId, entry.Path))
                        {
                            Console.WriteLine("SPIKE_CLEANUP_FAILED: " + entry.Path);
                            return 14;
                        }
                        playlists++;
                    }

                    all = new List<WpdEntry>(session.EnumerateAll());
                    foreach (WpdEntry folder in all)
                    {
                        if (!folder.IsFolder) continue;
                        string name = string.IsNullOrEmpty(folder.OriginalFileName)
                            ? folder.Name : folder.OriginalFileName;
                        if (!name.StartsWith(FolderPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                        List<WpdEntry> children = new List<WpdEntry>();
                        foreach (WpdEntry child in all)
                            if (child.ParentId == folder.ObjectId) children.Add(child);
                        foreach (WpdEntry child in children)
                        {
                            if (!WpdRetry.DeleteWithReconcile(session, child.ObjectId, child.Path))
                            {
                                Console.WriteLine("SPIKE_CLEANUP_FAILED: " + child.Path);
                                return 14;
                            }
                            files++;
                        }
                        if (!WpdRetry.DeleteWithReconcile(session, folder.ObjectId, folder.Path))
                        {
                            Console.WriteLine("SPIKE_CLEANUP_FAILED: " + folder.Path);
                            return 14;
                        }
                        folders++;
                    }

                    all = new List<WpdEntry>(session.EnumerateAll());
                    foreach (WpdEntry entry in all)
                    {
                        string name = string.IsNullOrEmpty(entry.OriginalFileName)
                            ? entry.Name : entry.OriginalFileName;
                        if (name.StartsWith(FolderPrefix, StringComparison.OrdinalIgnoreCase)
                            || name.StartsWith(VolPrefix, StringComparison.OrdinalIgnoreCase)
                            || name.StartsWith(RelPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine("SPIKE_CLEANUP_FAILED: left behind " + entry.Path);
                            return 14;
                        }
                    }

                    Console.WriteLine("SPIKE_CLEANUP_OK files=" + files
                        + " folders=" + folders + " playlists=" + playlists);
                    OperationLog.Write("spike-cleanup", target.FriendlyName,
                        "files=" + files + " folders=" + folders + " playlists=" + playlists,
                        "SPIKE_CLEANUP_OK");
                    return 0;
                }
            }
            finally { Preflight.ReleaseSingleInstance(); }
        }

        private static bool TryWriteVariant(IWpdSession session, string parentId, string name,
            byte[] data, Guid contentType)
        {
            try
            {
                using (MemoryStream source = new MemoryStream(data))
                {
                    string id = session.WriteFileStream(parentId, name, source, data.Length,
                        contentType, null);
                    bool ok = BytesEqual(data, session.ReadFile(id));
                    Console.WriteLine((ok ? "SPIKE_VARIANT_OK " : "SPIKE_VARIANT_MISMATCH ")
                        + name + " contentType="
                        + (contentType == Guid.Empty ? "none" : contentType.ToString()));
                    return ok;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("SPIKE_VARIANT_FAILED " + name + ": " + Describe(ex));
                return false;
            }
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        private static string Describe(Exception ex)
        {
            return ex.GetType().Name + " 0x" + ex.HResult.ToString("X8") + ": " + ex.Message;
        }
    }
}
```

- [ ] **Step 5: 更新 usage 并运行测试/编译**

Modify `PrintUsage()` in `src/Cli/CliApp.cs`，加入：

```csharp
Console.WriteLine("GarminMusicManager spike-write --confirm");
Console.WriteLine("GarminMusicManager spike-cleanup --confirm");
```

Run: `build.cmd test`
Expected: 全绿；`bin\GarminMusicManager.exe` 重新生成。

- [ ] **Step 6: 提交**

```bash
git add src/Core/Import/ToneWav.cs src/Cli/SpikeCommands.cs src/Cli/CliApp.cs tests/ToneWavTests.cs
git commit -m "feat: add M0 device write spike and cleanup commands"
```

---

## Task 4: 连接诊断核心

**Files:**
- Create: `src/Core/Diagnostics/DiagnosticsModels.cs`
- Create: `src/Core/Diagnostics/DiagnosticsService.cs`
- Create: `src/Core/Diagnostics/DefaultDiagnosticProbe.cs`
- Create: `tests/DiagnosticsTests.cs`
- Modify: `build.cmd`（加入 `System.Management.dll`、`System.ServiceProcess.dll` 引用）
- Modify: `src/Core/Safety/Preflight.cs`（`WriteApprovalStore.Exists()`）

**Interfaces:**
- Consumes: `WpdSessionFactory`、`WpdSession`、`Preflight`、`WriteApprovalStore`。
- Produces:
  - `DiagnosticStatus { Pass, Warn, Fail }`
  - `DiagnosticCheck { Name, Status, Message, Fix }`
  - `DiagnosticReport { Checks, Conclusion, HasFailure, HasWarning }`
  - `IDiagnosticProbe`
  - `DiagnosticReport DiagnosticsService.Run(IDiagnosticProbe probe)`
  - `string DiagnosticsService.DescribeException(Exception ex)`
  - `string DiagnosticsService.WpdErrorText(int hresult)`
  - `class DefaultDiagnosticProbe : IDiagnosticProbe`

- [ ] **Step 1: 写失败测试**

Create `tests/DiagnosticsTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Diagnostics;

namespace GarminMusicManager.Tests
{
    public static class DiagnosticsTests
    {
        private sealed class FakeProbe : IDiagnosticProbe
        {
            public bool Express;
            public List<PnpDeviceInfo> Pnp = new List<PnpDeviceInfo>();
            public List<WpdDeviceInfo> Wpd = new List<WpdDeviceInfo>();
            public StorageProbeResult Storage = new StorageProbeResult
            {
                Success = true, Message = "ok", FreeSpace = 1024
            };
            public string ServiceStatus = "Running";
            public bool Approval = true;

            public bool IsExpressRunning() { return Express; }
            public IList<PnpDeviceInfo> FindGarminPnpDevices() { return Pnp; }
            public IList<WpdDeviceInfo> FindWpdDevices() { return Wpd; }
            public StorageProbeResult ProbeStorage() { return Storage; }
            public ServiceProbeResult ProbeService(string name)
            {
                return new ServiceProbeResult { Name = name, Status = ServiceStatus };
            }
            public bool HasWriteApproval() { return Approval; }
        }

        private static FakeProbe Green()
        {
            FakeProbe probe = new FakeProbe();
            probe.Pnp.Add(new PnpDeviceInfo
            {
                Name = "Forerunner 965",
                PnpId = "USB\\VID_091E&PID_50DB",
                ProblemCode = 0
            });
            probe.Wpd.Add(new WpdDeviceInfo
            {
                FriendlyName = "Forerunner 965",
                Manufacturer = "Garmin",
                PnpId = "USB\\VID_091E&PID_50DB"
            });
            return probe;
        }

        [Test]
        public static void AllGreenHasNoFailure()
        {
            DiagnosticReport report = DiagnosticsService.Run(Green());
            Check.True(!report.HasFailure, "no failure");
            Check.True(!report.HasWarning, "no warning");
            Check.Equal("连接正常。", report.Conclusion, "conclusion");
        }

        [Test]
        public static void ExpressRunningIsFailure()
        {
            FakeProbe probe = Green();
            probe.Express = true;
            DiagnosticReport report = DiagnosticsService.Run(probe);
            Check.True(report.HasFailure, "express failure");
        }

        [Test]
        public static void PnpWithoutWpdIsFailure()
        {
            FakeProbe probe = Green();
            probe.Wpd.Clear();
            DiagnosticReport report = DiagnosticsService.Run(probe);
            Check.True(report.HasFailure, "wpd missing");
            bool mentionsMtp = false;
            foreach (DiagnosticCheck check in report.Checks)
                if (check.Message.IndexOf("MTP", StringComparison.OrdinalIgnoreCase) >= 0)
                    mentionsMtp = true;
            Check.True(mentionsMtp, "MTP guidance");
        }

        [Test]
        public static void StorageFailureIsReported()
        {
            FakeProbe probe = Green();
            probe.Storage = new StorageProbeResult
            {
                Success = false,
                Message = DiagnosticsService.WpdErrorText(unchecked((int)0x800700AA))
            };
            DiagnosticReport report = DiagnosticsService.Run(probe);
            Check.True(report.HasFailure, "storage failure");
            bool mentionsBusy = false;
            foreach (DiagnosticCheck check in report.Checks)
                if (check.Message.IndexOf("忙", StringComparison.Ordinal) >= 0)
                    mentionsBusy = true;
            Check.True(mentionsBusy, "busy guidance");
        }

        [Test]
        public static void StoppedServiceIsWarningOnly()
        {
            FakeProbe probe = Green();
            probe.ServiceStatus = "Stopped";
            DiagnosticReport report = DiagnosticsService.Run(probe);
            Check.True(!report.HasFailure, "no failure");
            Check.True(report.HasWarning, "warning");
        }
    }
}
```

Run: `build.cmd test`
Expected: 编译失败，`Diagnostics` 命名空间/类型不存在。

- [ ] **Step 2: 实现模型与服务**

Create `src/Core/Diagnostics/DiagnosticsModels.cs`:

```csharp
using System.Collections.Generic;

namespace GarminMusicManager.Core.Diagnostics
{
    public enum DiagnosticStatus { Pass, Warn, Fail }

    public sealed class DiagnosticCheck
    {
        public string Name { get; set; }
        public DiagnosticStatus Status { get; set; }
        public string Message { get; set; }
        public string Fix { get; set; }

        public DiagnosticCheck()
        {
            Name = "";
            Message = "";
            Fix = "";
        }
    }

    public sealed class DiagnosticReport
    {
        public List<DiagnosticCheck> Checks { get; set; }
        public string Conclusion { get; set; }

        public DiagnosticReport()
        {
            Checks = new List<DiagnosticCheck>();
            Conclusion = "";
        }

        public bool HasFailure
        {
            get
            {
                foreach (DiagnosticCheck check in Checks)
                    if (check.Status == DiagnosticStatus.Fail) return true;
                return false;
            }
        }

        public bool HasWarning
        {
            get
            {
                foreach (DiagnosticCheck check in Checks)
                    if (check.Status == DiagnosticStatus.Warn) return true;
                return false;
            }
        }
    }

    public sealed class PnpDeviceInfo
    {
        public string Name { get; set; }
        public string PnpId { get; set; }
        public int ProblemCode { get; set; }

        public PnpDeviceInfo()
        {
            Name = "";
            PnpId = "";
        }
    }

    public sealed class StorageProbeResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public ulong FreeSpace { get; set; }

        public StorageProbeResult() { Message = ""; }
    }

    public sealed class ServiceProbeResult
    {
        public string Name { get; set; }
        public string Status { get; set; }

        public ServiceProbeResult()
        {
            Name = "";
            Status = "";
        }
    }
}
```

Create `src/Core/Diagnostics/DiagnosticsService.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GarminMusicManager.Core.Diagnostics
{
    public interface IDiagnosticProbe
    {
        bool IsExpressRunning();
        IList<PnpDeviceInfo> FindGarminPnpDevices();
        IList<WpdDeviceInfo> FindWpdDevices();
        StorageProbeResult ProbeStorage();
        ServiceProbeResult ProbeService(string name);
        bool HasWriteApproval();
    }

    public static class DiagnosticsService
    {
        public static DiagnosticReport Run(IDiagnosticProbe probe)
        {
            if (probe == null) throw new ArgumentNullException("probe");
            DiagnosticReport report = new DiagnosticReport();

            DiagnosticCheck express = new DiagnosticCheck();
            express.Name = "Garmin Express";
            if (probe.IsExpressRunning())
            {
                express.Status = DiagnosticStatus.Fail;
                express.Message = "Garmin Express 正在运行，会占用设备。";
                express.Fix = "关闭 Garmin Express 后点击重新检测。";
            }
            else
            {
                express.Status = DiagnosticStatus.Pass;
                express.Message = "Express 未运行。";
            }
            report.Checks.Add(express);

            string[] services = new string[] { "WPDBusEnum", "ShellHWDetection" };
            foreach (string name in services)
            {
                ServiceProbeResult service = probe.ProbeService(name);
                DiagnosticCheck check = new DiagnosticCheck();
                check.Name = "服务 " + name;
                if (string.Equals(service.Status, "Running", StringComparison.OrdinalIgnoreCase))
                {
                    check.Status = DiagnosticStatus.Pass;
                    check.Message = "正在运行。";
                }
                else
                {
                    check.Status = DiagnosticStatus.Warn;
                    check.Message = "状态：" + service.Status;
                    check.Fix = "如连接异常，以管理员身份启动该服务后重试。";
                }
                report.Checks.Add(check);
            }

            IList<WpdDeviceInfo> wpd = probe.FindWpdDevices();

            IList<PnpDeviceInfo> pnp = probe.FindGarminPnpDevices();
            DiagnosticCheck pnpCheck = new DiagnosticCheck();
            pnpCheck.Name = "Garmin 设备";
            if (pnp.Count == 0)
            {
                if (wpd.Count > 0)
                {
                    pnpCheck.Status = DiagnosticStatus.Warn;
                    pnpCheck.Message = "PnP 查询未返回 Garmin 设备，但 WPD 可用。";
                }
                else
                {
                    pnpCheck.Status = DiagnosticStatus.Fail;
                    pnpCheck.Message = "系统没有枚举到 Garmin 设备。";
                    pnpCheck.Fix = "解锁手表，确认 USB 是 MTP/媒体传输模式，换直连端口后重插。";
                }
            }
            else
            {
                bool problem = false;
                string detail = "";
                foreach (PnpDeviceInfo device in pnp)
                {
                    if (device.ProblemCode != 0)
                    {
                        problem = true;
                        detail = device.Name + " 错误码 " + device.ProblemCode;
                    }
                }
                if (problem)
                {
                    pnpCheck.Status = DiagnosticStatus.Fail;
                    pnpCheck.Message = detail;
                    pnpCheck.Fix = "在设备管理器中卸载带黄色感叹号的设备，重新插拔。";
                }
                else
                {
                    pnpCheck.Status = DiagnosticStatus.Pass;
                    pnpCheck.Message = "检测到 " + pnp.Count + " 个 Garmin 设备。";
                }
            }
            report.Checks.Add(pnpCheck);

            DiagnosticCheck wpdCheck = new DiagnosticCheck();
            wpdCheck.Name = "WPD/MTP 设备";
            if (wpd.Count == 0)
            {
                wpdCheck.Status = DiagnosticStatus.Fail;
                wpdCheck.Message = "系统有设备，但 WPD 没有暴露 MTP 设备。";
                wpdCheck.Fix = "确认手表已解锁、USB 模式为 MTP；关闭资源管理器中的手表窗口、Express 或其他 MTP 程序后重试。";
            }
            else
            {
                wpdCheck.Status = DiagnosticStatus.Pass;
                wpdCheck.Message = "检测到 " + wpd.Count + " 个 WPD 设备。";
            }
            report.Checks.Add(wpdCheck);

            StorageProbeResult storage = probe.ProbeStorage();
            DiagnosticCheck storageCheck = new DiagnosticCheck();
            storageCheck.Name = "存储读取";
            if (storage.Success)
            {
                storageCheck.Status = DiagnosticStatus.Pass;
                storageCheck.Message = "存储可读，可用 " + FormatBytes(storage.FreeSpace) + "。";
            }
            else
            {
                storageCheck.Status = DiagnosticStatus.Fail;
                storageCheck.Message = string.IsNullOrEmpty(storage.Message)
                    ? "无法读取存储。" : storage.Message;
                storageCheck.Fix = "按提示解锁/重插；若仍失败，重启手表后再试。";
            }
            report.Checks.Add(storageCheck);

            DiagnosticCheck approval = new DiagnosticCheck();
            approval.Name = "写许可";
            if (probe.HasWriteApproval())
            {
                approval.Status = DiagnosticStatus.Pass;
                approval.Message = "写许可存在（2 小时内有效）。";
            }
            else
            {
                approval.Status = DiagnosticStatus.Warn;
                approval.Message = "没有写许可；浏览可用，写入前需要验证。";
                approval.Fix = "运行 test-write --confirm 获取写许可。";
            }
            report.Checks.Add(approval);

            string firstFix = null;
            foreach (DiagnosticCheck check in report.Checks)
            {
                if (check.Status == DiagnosticStatus.Fail
                    && firstFix == null && !string.IsNullOrEmpty(check.Fix))
                    firstFix = check.Fix;
            }
            if (report.HasFailure)
                report.Conclusion = "连接异常：" + (firstFix ?? "请按检查项处理。");
            else if (report.HasWarning)
                report.Conclusion = "基本可用，但仍有警告。";
            else
                report.Conclusion = "连接正常。";
            return report;
        }

        public static string DescribeException(Exception ex)
        {
            if (ex == null) return "未知错误";
            COMException com = ex as COMException;
            if (com != null) return WpdErrorText(com.HResult);
            return ex.Message;
        }

        public static string WpdErrorText(int hresult)
        {
            if (hresult == unchecked((int)0x800700AA))
                return "设备忙：关闭 Garmin Express、资源管理器窗口或其他 MTP 程序，等待几秒后重试。";
            if (hresult == unchecked((int)0x8007001F))
                return "设备无响应：拔下 USB，解锁手表，换直连端口后重插。";
            if (hresult == unchecked((int)0x80070015))
                return "设备未就绪：等待手表进入 MTP 模式，或重新插拔。";
            if (hresult == unchecked((int)0x80070005))
                return "访问被拒绝：解锁手表，确认已信任此电脑。";
            if (hresult == unchecked((int)0x80070490))
                return "设备已断开：重新连接 USB。";
            return "WPD 错误 0x" + hresult.ToString("X8") + "。";
        }

        private static string FormatBytes(ulong bytes)
        {
            if (bytes >= 1024UL * 1024UL * 1024UL)
                return ((double)bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.0") + " GB";
            if (bytes >= 1024UL * 1024UL)
                return ((double)bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            return bytes + " B";
        }
    }
}
```

Create `src/Core/Diagnostics/DefaultDiagnosticProbe.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.ServiceProcess;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Diagnostics
{
    public sealed class DefaultDiagnosticProbe : IDiagnosticProbe
    {
        public bool IsExpressRunning()
        {
            Process[] processes = Process.GetProcessesByName("express");
            try { return processes.Length > 0; }
            finally
            {
                foreach (Process process in processes) process.Dispose();
            }
        }

        public IList<PnpDeviceInfo> FindGarminPnpDevices()
        {
            List<PnpDeviceInfo> result = new List<PnpDeviceInfo>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, PNPDeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementObject row in rows)
                    {
                        try
                        {
                            string pnp = Convert.ToString(row["PNPDeviceID"]);
                            string name = Convert.ToString(row["Name"]);
                            if (!LooksLikeGarmin(pnp, name)) continue;
                            PnpDeviceInfo info = new PnpDeviceInfo();
                            info.PnpId = pnp ?? "";
                            info.Name = name ?? "";
                            info.ProblemCode = ToInt(row["ConfigManagerErrorCode"]);
                            result.Add(info);
                        }
                        finally { row.Dispose(); }
                    }
                }
            }
            catch (Exception)
            {
                // WMI may be unavailable; return empty and let the WPD check speak for itself.
            }
            return result;
        }

        public IList<WpdDeviceInfo> FindWpdDevices()
        {
            return WpdSessionFactory.FindDevices();
        }

        public StorageProbeResult ProbeStorage()
        {
            WpdDeviceInfo target = FindTarget();
            if (target == null)
            {
                return new StorageProbeResult
                {
                    Success = false,
                    Message = "没有可打开的 Garmin WPD 设备。"
                };
            }
            try
            {
                using (WpdSession session = new WpdSession())
                {
                    session.Open(target.PnpId);
                    ulong capacity;
                    ulong free;
                    session.GetStorageSpace(out capacity, out free);
                    return new StorageProbeResult
                    {
                        Success = true,
                        Message = "存储可读。",
                        FreeSpace = free
                    };
                }
            }
            catch (Exception ex)
            {
                return new StorageProbeResult
                {
                    Success = false,
                    Message = DiagnosticsService.DescribeException(ex)
                };
            }
        }

        public ServiceProbeResult ProbeService(string name)
        {
            try
            {
                using (ServiceController controller = new ServiceController(name))
                {
                    return new ServiceProbeResult
                    {
                        Name = name,
                        Status = controller.Status.ToString()
                    };
                }
            }
            catch (Exception ex)
            {
                return new ServiceProbeResult
                {
                    Name = name,
                    Status = "Unavailable: " + ex.Message
                };
            }
        }

        public bool HasWriteApproval()
        {
            return WriteApprovalStore.Exists();
        }

        private static WpdDeviceInfo FindTarget()
        {
            foreach (WpdDeviceInfo device in WpdSessionFactory.FindDevices())
            {
                if (LooksLikeGarmin(device.PnpId, device.FriendlyName)) return device;
            }
            return null;
        }

        private static bool LooksLikeGarmin(string pnpId, string name)
        {
            if (!string.IsNullOrEmpty(pnpId)
                && pnpId.IndexOf("VID_091E", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            string value = name ?? "";
            return value.IndexOf("Garmin", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("Venu", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("Fenix", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("Epix", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int ToInt(object value)
        {
            if (value == null) return 0;
            try { return Convert.ToInt32(value); }
            catch { return 0; }
        }
    }
}
```

Modify `src/Core/Safety/Preflight.cs`，在 `WriteApprovalStore` 中加入：

```csharp
public static bool Exists()
{
    return File.Exists(ApprovalPath());
}
```

Modify `build.cmd` 的 `REFS`，加入：

```bat
-r:System.Management.dll -r:System.ServiceProcess.dll
```

- [ ] **Step 3: 运行测试，确认通过**

Run: `build.cmd test`
Expected: `DiagnosticsTests` 全部通过；现有测试仍全绿。

- [ ] **Step 4: 提交**

```bash
git add src/Core/Diagnostics src/Core/Safety/Preflight.cs build.cmd tests/DiagnosticsTests.cs
git commit -m "feat: add connection diagnostics core with probes"
```

---

## Task 5: 诊断 CLI、usage 与 README

**Files:**
- Modify: `src/Cli/CliApp.cs`
- Modify: `README.md`

**Interfaces:**
- Consumes: `DiagnosticsService`、`DefaultDiagnosticProbe`。
- Produces: CLI `diagnose`，退出码 18 表示存在连接故障。

- [ ] **Step 1: 加入命令分发**

在 `src/Cli/CliApp.cs` 的 `Run` 中加入：

```csharp
if (args[0] == "diagnose") return Diagnose();
```

在 `PrintUsage()` 中加入：

```csharp
Console.WriteLine("GarminMusicManager diagnose");
```

- [ ] **Step 2: 实现 `Diagnose`**

在 `CliApp` 中 `Clean` 之后加入：

```csharp
private static int Diagnose()
{
    DiagnosticReport report = DiagnosticsService.Run(new DefaultDiagnosticProbe());
    foreach (DiagnosticCheck check in report.Checks)
    {
        string tag = check.Status == DiagnosticStatus.Pass ? "PASS"
            : check.Status == DiagnosticStatus.Warn ? "WARN" : "FAIL";
        Console.WriteLine("[" + tag + "] " + check.Name + ": " + check.Message);
        if (!string.IsNullOrEmpty(check.Fix))
            Console.WriteLine("       -> " + check.Fix);
    }
    Console.WriteLine("CONCLUSION: " + report.Conclusion);
    return report.HasFailure ? 18 : 0;
}
```

在文件顶部加入：

```csharp
using GarminMusicManager.Core.Diagnostics;
```

- [ ] **Step 3: 更新 README**

在 CLI 命令列表中加入：

```markdown
bin\GarminMusicManager.exe diagnose
bin\GarminMusicManager.exe spike-write --confirm
bin\GarminMusicManager.exe spike-cleanup --confirm
```

在退出码表末尾加入：

| 码 | 含义 |
|----|------|
| 18 | 诊断发现连接故障 |

在「已验证 / 未验证」附近加入 M0 说明：spike 只创建/删除自己的临时对象；`spike-write` 需要先 `test-write --confirm` 获取写许可；检查完手表 UI 后必须运行 `spike-cleanup --confirm`。

- [ ] **Step 4: 运行构建与测试**

Run: `build.cmd test`
Expected: 全绿；`bin\GarminMusicManager.exe diagnose` 可执行（无手表时输出失败检查并以 18 退出）。

- [ ] **Step 5: 提交**

```bash
git add src/Cli/CliApp.cs README.md
git commit -m "feat: add diagnose CLI and M0 usage docs"
```

---

## Task 6: M0 真机验证（人工步骤）

**Files:**
- Modify: `docs/superpowers/specs/2026-11-27-garmin-music-manager-v2-design.md`（§15 记录结果）
- Modify: `README.md`（已验证/未验证）

**Interfaces:**
- Consumes: Task 3/5 的 CLI。
- Produces: 真机结论：建目录是否可用、音频内容类型是否需要、歌单行格式、索引刷新行为。

- [ ] **Step 1: 构建与离线测试**

Run:

```bat
build.cmd test
```

Expected: 全绿，0 failed。

- [ ] **Step 2: 连接手表并取得写许可**

关闭 Garmin Express，解锁手表，连接 USB。Run:

```bat
bin\GarminMusicManager.exe test-write --confirm
```

Expected: `WRITE_TEST_OK`。

- [ ] **Step 3: 创建 spike 对象**

Run:

```bat
bin\GarminMusicManager.exe spike-write --confirm
```

Expected: 先出现 `SPIKE_VARIANT_OK track_audio.wav contentType=...` 与 `SPIKE_VARIANT_OK track_plain.wav contentType=none`，然后 `SPIKE_WRITE_OK folder=Music\_gmm_import_spike_<id> ... file=track_audio.wav ... playlists=_gmm_fmt_vol_<id>.m3u8,_gmm_fmt_rel_<id>.m3u8`。若 Audio 变体失败但 plain 变体成功，仍算写入路径可用；记录「音频内容类型不是必需」。

如果失败，记录完整输出与 HRESULT，停止后续步骤；不要在失败状态下继续铺导入 UI。

- [ ] **Step 4: 手表 UI 可见性检查**

拔下并重新连接手表（必要时重启手表），打开手表的音乐/歌单界面，记录：

1. `_gmm_import_spike_<id>` 目录是否出现；`track_audio.wav` / `track_plain.wav` 是否出现在音乐列表（分别对应内容类型 Audio / 无内容类型）。
2. `_gmm_fmt_vol_<id>`（`0:/MUSIC/...` 格式）是否出现在歌单列表。
3. `_gmm_fmt_rel_<id>`（`Music\...` 格式）是否出现在歌单列表。
4. 两个 WAV 是否可播放（可选）；如果只有一个可见，记录哪一个。

如果两个歌单都不可见，但 `report` 能看到文件，记录「需要断连/重启刷新索引」；如果目录/文件不可见但歌单可见，记录「文件夹结构不影响索引，歌单路径格式以实际为准」。

- [ ] **Step 5: 清理 spike 对象并核对基线**

Run:

```bat
bin\GarminMusicManager.exe spike-cleanup --confirm
bin\GarminMusicManager.exe report --out reports\scan-after-spike.json
```

Expected: `SPIKE_CLEANUP_OK`；report 的曲目/歌单数量回到 spike 前基线（当前为 607/8/331/0，如用户期间有改动以实际为准）。

- [ ] **Step 6: 记录结论**

在 `docs/superpowers/specs/2026-11-27-garmin-music-manager-v2-design.md` §15 的「M0 真机结果」下写入：

- 建目录：成功/失败；是否需要额外属性。
- 音频写入：内容类型 `Audio` 是否可用；读回校验是否一致。
- 歌单格式：`0:/MUSIC/...` 与 `Music\...` 哪个在手表 UI 可见；如果都可见，后续默认使用 `0:/` 格式。
- 索引刷新：是否需要拔插/重启。
- 清理后基线。

- [ ] **Step 7: 提交文档**

```bash
git add README.md docs/superpowers/specs/2026-11-27-garmin-music-manager-v2-design.md
git commit -m "docs: record M0 device write spike results"
```

---

## Task 7: 收尾验证

**Files:**
- Modify: `README.md`（如 Task 6 未完成）
- 无新增代码

- [ ] **Step 1: 全量构建与测试**

Run:

```bat
build.cmd test
```

Expected: 全绿。

- [ ] **Step 2: 诊断命令冒烟**

在没有手表的情况下 Run:

```bat
bin\GarminMusicManager.exe diagnose
```

Expected: 输出至少一个 `[FAIL]` 检查（未检测到设备），退出码 18；不崩溃。

- [ ] **Step 3: 确认没有遗留 spike 对象**

Run:

```bat
bin\GarminMusicManager.exe report --out reports\scan-final.json
```

Expected: 曲目/歌单计数与基线一致；没有 `_gmm_import_spike_` / `_gmm_fmt_` 对象。

- [ ] **Step 4: 提交**

```bash
git add README.md docs
git commit -m "chore: verify v2A write and diagnostics foundation"
```

---

## 后续计划（不在本文件执行）

### v2B：本地库 + 宽列表 UI

- `Core/Library/LibraryModels.cs`、`LibraryStore`、`FileFingerprint`、`AudioSniffer`、`TagReader`、`LibraryScanner`、`AlbumArtCache`。
- `App/Library/LibraryList`（64px 行高、44px 方形封面、宽列）、`AddFolderDialog`、`DiagnosticsDialog`、`Toast`。
- MainForm 新增左侧「本机音乐」分区和详情钻取；本地/手表分区；移动/改名自愈的离线测试。
- 依赖 v2A 的写入/诊断结果；不依赖 M0 的歌单格式。

### v2C：导入 + 歌单

- `Core/Import/ImportPlanner`、`ImportService`（建目录/流式写/进度/取消/校验/账本）。
- `Core/Playlists/LocalPlaylistStore`、`PlaylistSyncService`。
- 导入预览/进度/结果对话框；歌曲/专辑/文件夹导入；歌单同步与断链清理。
- 使用 M0 确定的歌单行格式和内容类型；只写成功曲目；默认不覆盖、不删除、不镜像。
