# Garmin Music Manager Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the core and CLI of a standalone Windows tool that reads and safely manages music and playlists on a Garmin MTP watch, without Garmin Express. The WinForms UI is Phase 2.

**Architecture:** C# on .NET Framework 4.7.2 (C# 5, x86) with a CLI first and a device-independent Core. Core logic is tested offline; a thin WPD COM layer does device discovery, enumeration, file read/write/delete. Safety is enforced by a path whitelist, backups, dry-run plans, and read-back verification. The Phase 2 WinForms UI wraps the same Core services.

**Tech Stack:** .NET Framework 4.7.2, in-box `csc.exe` (C# 5), WinForms, Microsoft WPD COM interop assemblies (`Interop.PortableDeviceApiLib.dll`, `Interop.PortableDeviceTypesLib.dll`), `System.Web.Extensions.JavaScriptSerializer`, no third-party runtime dependencies.

**Spec:** `docs/superpowers/specs/2026-11-21-garmin-music-manager-design.md`

**Delivery split:** This plan delivers Core + CLI. The WinForms UI is a separate follow-on plan, written only after the CLI passes the manual device protocol. Do not start UI work inside this plan.

**Review corrections (2026-11-21):** A P0 review found unsafe fallthroughs and unverified execution paths. The strict rules in the spec section 3A.1–3A.7 are authoritative. The snippets below incorporate these fixes: strict `--mode` parsing, write approval, strict write paths and stale-object rejection, unresolved-reference blocking, all-mode read-back and per-item results, collision-free raw backups, verified-only duplicate deletion, and read-only retry semantics.

**Real-device findings (2026-11-26, Forerunner 965):** A read-only + single-file write spike succeeded. It found: (1) playlist `WPD_OBJECT_NAME` omits the extension; use `WPD_OBJECT_ORIGINAL_FILE_NAME` for paths/extensions/titles; (2) real playlist lines are `0:/MUSIC/Artist/Album/xxx.MP3`; strip the `^\d+:` volume prefix and match case-insensitively; (3) `IPortableDeviceContent.Delete` can report a failed object while the object is actually gone; verify by re-enumeration, not by the result collection; (4) creating an `.m3u8` with only parent/name/original-name/size works and reads back byte-equal. A full read-only scan found 744 folders, 646 files (637 tracks + 9 playlists), and 9 playlists with 361 entries; all 361 resolved with 0 unresolved/ambiguous. A WPD-created playlist with a valid track entry became visible in the watch UI after unplug/replug, with the same content type and object format as the existing playlists. After cleanup the baseline was restored (744/646/9/361/0). WPD readiness can lag several seconds after replug (PnP OK but `GetDevices=0`); poll 10–15 seconds. WMP sync left no extra audio on the device and the supported extension list excludes WMA; write MP3/M4A/AAC/WAV and M3U8 into `Music`.

## Global Constraints

- Windows 10 x64; **build and run x86** (`-platform:x86`). The Microsoft WPD interop assemblies shipped with Garmin Express are 32-bit; loading them in an x64 process throws `BadImageFormatException` (verified).
- Compile with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5). No .NET SDK, no NuGet, no new system installations.
- `lib\Interop.PortableDeviceApiLib.dll` and `lib\Interop.PortableDeviceTypesLib.dll` are copied at build time by `tools\bootstrap.cmd` from the local Garmin Express install (`GARMIN_EXPRESS_DIR`, default `D:\apps\Garmin\Express`, then `%ProgramFiles(x86)%\Garmin\Express`). `lib\*.dll` is gitignored; do not commit them.
- Read-only by default. Any write requires `--confirm` in CLI, or write mode + a confirmation dialog in the UI.
- Never write or delete outside the roots declared by `GarminDevice.xml` (`MEDIA_TRACK`, `MEDIA_PLAYLIST`); fallback root is `Music`. Reject `..`, absolute paths, `Garmin\`, firmware and any path outside the roots.
- Never delete folders. Delete files by WPD object ID after re-verifying parent and name.
- Before any write: export all playlists to `backups\<yyyyMMdd-HHmmss>\playlists\`, write `plan.json`, then execute; write `result.json` after.
- Refuse writes while `express.exe` is running. Use a single-instance mutex. Tell the user to close Explorer windows on the watch.
- Serialize all device I/O. Retry `0x800700AA` (busy) and `0x8007001F` (device not connected) 3 times with 1s/2s/4s backoff; then fail with a clear message.
- After every write: re-enumerate and read back; verify byte equality (playlists) or size (audio copy, later). If verification fails, report the backup path and stop.
- Check `WPD_STORAGE_FREE_SPACE_IN_BYTES` before writing; abort the whole batch if insufficient.
- Commit after every task. Do not push without an explicit user request.
- The watch must be unlocked and in MTP mode for any device command. If WPD `GetDevices` returns 0, exit with `WATCH_NOT_READY`; do not guess or loop forever.
- Manual device tests are gated: the watch may be disconnected. Run offline tasks first; run device tasks when the user connects the watch.

---

## Manual Device Protocol (used by gated tasks)

1. Unlock the watch, connect USB, confirm MTP/transfer mode if prompted. Wait 5–15 seconds: PnP can show OK while WPD `GetDevices` still returns 0; the CLI polls up to 15 seconds before reporting `WATCH_NOT_READY`.
2. Close Garmin Express and any Explorer window showing the watch.
3. `bin\GarminMusicManager.exe devices` → expect `Forerunner 965` in the list.
4. `bin\GarminMusicManager.exe report --out reports\scan.json` → expect the 2026-11-26 baseline: 744 folders, 646 files, 637 tracks, 9 playlists, 361 playlist entries, 0 unresolved/ambiguous, 282 orphan tracks, 99 suspected duplicate groups / 103 extra copies, 0 verified duplicates (the report does not hash). The Express cache's 637 tracks / 9 playlists is an object-count snapshot, not the playlist-entry count; the device scan is authoritative.
5. `bin\GarminMusicManager.exe test-write --confirm` → creates, reads back, deletes `Music\_gmm_write_test_<guid>.m3u8`. Must print `WRITE_TEST_OK` before any bulk write is allowed. The dummy entry is not a real track, so this probe may not appear in the watch UI; that is expected.
6. Only after step 5 passes, run delete/cleanup tests with a disposable playlist. Unplug/replug the watch after writes to refresh its media/playlist UI; a WPD-created playlist with a valid track entry was confirmed visible after replug on 2026-11-26.

If any device step fails, record the command, the error code/message, and the watch state; stop. Do not retry destructive actions blindly.

---

## File Structure

```
garmin-music-manager/
  .gitignore
  README.md
  build.cmd
  tools/
    bootstrap.cmd
  lib/                         # interop DLLs, gitignored
  src/
    Core/
      Model.cs                 # WpdDeviceInfo, WpdEntry, TrackInfo, PlaylistEntry, PlaylistInfo, DuplicateGroup, ScanReport
      Pathing.cs               # DevicePaths, PathGuard
      M3uCodec.cs              # parse/write m3u/m3u8 lines
      PlaylistIndex.cs         # track -> playlists, refcounts, rewrite
      DuplicateFinder.cs       # size+duration grouping, SHA-256 verification
      Wpd/
        IWpdSession.cs         # device-independent interface
        WpdRawInterop.cs       # raw COM shims + device discovery + PROPVARIANT
        WpdKeys.cs             # PROPERTYKEY/GUID constants
        WpdSession.cs          # real device: open, enumerate, read/write/delete
      Garmin/
        GarminDeviceXml.cs     # parse GarminDevice.xml
        GarminPaths.cs         # MEDIA_TRACK / MEDIA_PLAYLIST roots, extensions
      Scan/
        DeviceScanner.cs       # build ScanReport from IWpdSession
      Safety/
        BackupService.cs       # playlist export + plan/result json
        Preflight.cs           # express.exe check, single instance, write readiness
        OperationLog.cs        # file log
      Services/
        PlaylistDeleteService.cs
        CleanupService.cs
    Cli/
      CliApp.cs                # devices/report/test-write/delete-playlist/clean
    App/
      MainForm.cs              # WinForms UI
      DeletePlaylistDialog.cs
      CleanupPreviewForm.cs
    Program.cs                 # CLI vs UI entry
  tests/
    TestMain.cs                # reflection test runner
    Check.cs                   # assertions
    FakeWpdSession.cs          # in-memory device
    PathingTests.cs
    M3uTests.cs
    PlaylistIndexTests.cs
    DuplicateFinderTests.cs
    ScannerTests.cs
    DeleteServiceTests.cs
  docs/superpowers/specs/2026-11-21-garmin-music-manager-design.md
  docs/superpowers/plans/2026-11-21-garmin-music-manager.md
```

---

### Task 1: Scaffold, build harness, test runner, core models

**Files:**
- Create: `.gitignore`, `tools/bootstrap.cmd`, `build.cmd`, `src/Program.cs`, `src/Core/Model.cs`, `src/Core/Wpd/IWpdSession.cs`, `src/Cli/CliApp.cs` (stub), `src/App/MainForm.cs` (stub), `tests/TestMain.cs`, `tests/Check.cs`, `tests/SmokeTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `GarminMusicManager.Core` model types, `IWpdSession`, `tests.Check`, `build.cmd` targets.

- [ ] **Step 1: Write `.gitignore`**

```text
bin/
obj/
lib/*.dll
backups/
logs/
reports/
*.user
```

- [ ] **Step 2: Write `tools/bootstrap.cmd`**

```bat
@echo off
setlocal
set "DEST=%~dp0..\lib"
if not exist "%DEST%" mkdir "%DEST%"
if exist "%DEST%\Interop.PortableDeviceApiLib.dll" if exist "%DEST%\Interop.PortableDeviceTypesLib.dll" exit /b 0
set "SRC=%GARMIN_EXPRESS_DIR%"
if not defined SRC if exist "D:\apps\Garmin\Express" set "SRC=D:\apps\Garmin\Express"
if not defined SRC if exist "%ProgramFiles(x86)%\Garmin\Express" set "SRC=%ProgramFiles(x86)%\Garmin\Express"
if not defined SRC (
  echo Set GARMIN_EXPRESS_DIR to the Garmin Express install folder.
  exit /b 1
)
copy /y "%SRC%\Interop.PortableDeviceApiLib.dll" "%DEST%\" >nul || exit /b 1
copy /y "%SRC%\Interop.PortableDeviceTypesLib.dll" "%DEST%\" >nul || exit /b 1
exit /b 0
```

- [ ] **Step 3: Write `build.cmd`**

```bat
@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
call "%ROOT%tools\bootstrap.cmd" || exit /b 1
if not exist "%ROOT%bin" mkdir "%ROOT%bin"
copy /y "%ROOT%lib\Interop.PortableDeviceApiLib.dll" "%ROOT%bin\" >nul || exit /b 1
copy /y "%ROOT%lib\Interop.PortableDeviceTypesLib.dll" "%ROOT%bin\" >nul || exit /b 1
set "REFS=-r:%ROOT%lib\Interop.PortableDeviceApiLib.dll -r:%ROOT%lib\Interop.PortableDeviceTypesLib.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Web.Extensions.dll -r:System.Xml.dll -r:System.Xml.Linq.dll"
(for /r "%ROOT%src" %%f in (*.cs) do @echo "%%f") > "%ROOT%bin\sources.rsp"
"%CSC%" -nologo -platform:x86 -target:exe -out:"%ROOT%bin\GarminMusicManager.exe" %REFS% @"%ROOT%bin\sources.rsp"
if errorlevel 1 exit /b 1
if /i "%1"=="test" goto test
echo Built %ROOT%bin\GarminMusicManager.exe
exit /b 0
:test
(for /r "%ROOT%src\Core" %%f in (*.cs) do @echo "%%f") > "%ROOT%bin\testsources.rsp"
(for /r "%ROOT%tests" %%f in (*.cs) do @echo "%%f") >> "%ROOT%bin\testsources.rsp"
"%CSC%" -nologo -platform:x86 -target:exe -out:"%ROOT%bin\tests.exe" %REFS% @"%ROOT%bin\testsources.rsp"
if errorlevel 1 exit /b 1
"%ROOT%bin\tests.exe"
exit /b %errorlevel%
```

- [ ] **Step 4: Write `src/Core/Model.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core
{
    public sealed class WpdDeviceInfo
    {
        public string PnpId { get; set; }
        public string FriendlyName { get; set; }
        public string Manufacturer { get; set; }
        public WpdDeviceInfo() { PnpId = ""; FriendlyName = ""; Manufacturer = ""; }
    }

    public sealed class WpdEntry
    {
        public string ObjectId { get; set; }
        public string ParentId { get; set; }
        public string Name { get; set; }
        public string OriginalFileName { get; set; }
        public string Path { get; set; }
        public bool IsFolder { get; set; }
        public bool IsStorage { get; set; }
        public ulong Size { get; set; }
        public ulong DurationTicks { get; set; }
        public string ContentType { get; set; }
        public WpdEntry() { ObjectId = ""; ParentId = ""; Name = ""; OriginalFileName = ""; Path = ""; ContentType = ""; }
    }

    public sealed class TrackInfo
    {
        public string ObjectId { get; set; }
        public string Path { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string Genre { get; set; }
        public ulong Size { get; set; }
        public long DurationTicks { get; set; }
        public TrackInfo() { ObjectId = ""; Path = ""; Title = ""; Artist = ""; Album = ""; Genre = ""; }
    }

    public sealed class PlaylistEntry
    {
        public string RawLine { get; set; }
        public string RawPath { get; set; }
        public string Path { get; set; }
        public TrackInfo Track { get; set; }
        public bool IsDangling { get; set; }
        public bool IsAmbiguous { get; set; }
        public PlaylistEntry() { RawLine = ""; RawPath = ""; Path = ""; }
    }

    public sealed class PlaylistInfo
    {
        public WpdEntry File { get; set; }
        public string Name { get; set; }
        public string OriginalText { get; set; }
        public List<PlaylistEntry> Entries { get; set; }
        public PlaylistInfo() { Name = ""; OriginalText = ""; Entries = new List<PlaylistEntry>(); }
    }

    public sealed class DuplicateGroup
    {
        public List<TrackInfo> Tracks { get; set; }
        public TrackInfo Keeper { get; set; }
        public List<TrackInfo> Candidates { get; set; }
        public bool Verified { get; set; }
        public DuplicateGroup() { Tracks = new List<TrackInfo>(); Candidates = new List<TrackInfo>(); Verified = false; }
    }

    public sealed class ScanReport
    {
        public string DeviceName { get; set; }
        public string StorageName { get; set; }
        public string TrackRoot { get; set; }
        public string PlaylistRoot { get; set; }
        public int TrackCount { get; set; }
        public int PlaylistCount { get; set; }
        public int PlaylistEntryCount { get; set; }
        public int DanglingEntryCount { get; set; }
        public int OrphanTrackCount { get; set; }
        public int DuplicateGroupCount { get; set; }
        public int DuplicateExtraCount { get; set; }
        public int SuspectedDuplicateGroupCount { get; set; }
        public int VerifiedDuplicateGroupCount { get; set; }
        public int AmbiguousReferenceCount { get; set; }
        public int UnresolvedReferenceCount { get; set; }
        public bool ReferenceResolutionComplete { get; set; }
        public long TotalTrackBytes { get; set; }
        public List<PlaylistInfo> Playlists { get; set; }
        public List<DuplicateGroup> Duplicates { get; set; }
        public List<TrackInfo> Orphans { get; set; }
        public ScanReport()
        {
            DeviceName = ""; StorageName = ""; TrackRoot = ""; PlaylistRoot = "";
            Playlists = new List<PlaylistInfo>();
            Duplicates = new List<DuplicateGroup>();
            Orphans = new List<TrackInfo>();
        }
    }
}
```

- [ ] **Step 5: Write `src/Core/Wpd/IWpdSession.cs`**

```csharp
using System;
using System.Collections.Generic;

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
        void DeleteObject(string objectId);
        ulong GetFreeSpace();
    }
}
```

- [ ] **Step 6: Write `tests/Check.cs` and `tests/TestMain.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace GarminMusicManager.Tests
{
    public static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(message + " expected=" + expected + " actual=" + actual);
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public static class TestMain
    {
        public static int Main()
        {
            int passed = 0, failed = 0;
            foreach (Type type in typeof(TestMain).Assembly.GetTypes())
            {
                foreach (System.Reflection.MethodInfo method in type.GetMethods(
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                {
                    if (method.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                    try
                    {
                        method.Invoke(null, null);
                        passed++;
                        Console.WriteLine("PASS " + type.Name + "." + method.Name);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Exception inner = ex.InnerException ?? ex;
                        Console.WriteLine("FAIL " + type.Name + "." + method.Name + ": " + inner.Message);
                    }
                }
            }
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
```

- [ ] **Step 7: Write `tests/SmokeTests.cs`**

```csharp
namespace GarminMusicManager.Tests
{
    public static class SmokeTests
    {
        [Test]
        public static void ArithmeticWorks()
        {
            Check.Equal(4, 2 + 2, "smoke");
        }
    }
}
```

- [ ] **Step 8: Write `src/Program.cs` placeholder that compiles**

```csharp
using System;

namespace GarminMusicManager
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Console.WriteLine("Garmin Music Manager scaffold");
        }
    }
}
```

- [ ] **Step 8b: Write compile stubs for the CLI and UI folders**

`src/Cli/CliApp.cs`:

```csharp
using System;

namespace GarminMusicManager.Cli
{
    public static class CliApp
    {
        public static int Run(string[] args) { return 2; }
    }
}
```

`src/App/MainForm.cs`:

```csharp
using System.Windows.Forms;

namespace GarminMusicManager.App
{
    public sealed class MainForm : Form { }
}
```

- [ ] **Step 9: Build and run tests**

Run: `build.cmd test`
Expected: `PASS SmokeTests.ArithmeticWorks`, `1 passed, 0 failed`.

- [ ] **Step 10: Commit**

```bash
git add .gitignore tools/bootstrap.cmd build.cmd src tests docs
git commit -m "chore: scaffold build, models, and test harness"
```

---

### Task 2: Path normalization, M3U codec, path guard

**Files:**
- Create: `src/Core/Pathing.cs`, `src/Core/M3uCodec.cs`, `tests/PathingTests.cs`, `tests/M3uTests.cs`

**Interfaces:**
- Consumes: `PlaylistEntry` from Task 1.
- Produces: `DevicePaths.Normalize(string)`, `PathGuard` with `IsAllowed`/`ThrowIfNotAllowed`, `M3uCodec.Parse(string, string)`, `M3uCodec.Write(IEnumerable<string>)`.

- [ ] **Step 1: Write failing tests**

`tests/PathingTests.cs`:

```csharp
using System;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class PathingTests
    {
        [Test]
        public static void NormalizeSlashesAndRelativeSegments()
        {
            Check.Equal("Music\\a\\b.mp3", DevicePaths.Normalize("./Music//a/./b.mp3"), "normalize");
            Check.Equal("Music\\b.mp3", DevicePaths.Normalize("Music\\a\\..\\b.mp3"), "dotdot");
        }

        [Test]
        public static void NormalizeRejectsEscape()
        {
            bool threw = false;
            try { DevicePaths.Normalize("..\\Garmin\\x"); }
            catch (ArgumentException) { threw = true; }
            Check.True(threw, "must reject ..");
        }

        [Test]
        public static void WriteGuardRejectsAbsoluteAndParentSegments()
        {
            PathGuard guard = new PathGuard(new string[] { "Music" }, true);
            Check.True(!guard.IsAllowed("\\Garmin\\x"), "absolute");
            Check.True(!guard.IsAllowed("C:\\Garmin\\x"), "drive");
            Check.True(!guard.IsAllowed("Music\\..\\Garmin\\x"), "parent");
            Check.True(guard.IsAllowed("Music\\a.mp3"), "inside");
        }

        [Test]
        public static void GuardAllowsOnlyRoots()
        {
            PathGuard guard = new PathGuard(new string[] { "Music" });
            Check.True(guard.IsAllowed("Music\\a.mp3"), "inside");
            Check.True(guard.IsAllowed("music\\a.mp3"), "case-insensitive");
            Check.True(!guard.IsAllowed("Garmin\\a.bin"), "outside");
            Check.True(!guard.IsAllowed("Music2\\a.mp3"), "prefix trap");
        }
    }
}
```

`tests/M3uTests.cs`:

```csharp
using System.Collections.Generic;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class M3uTests
    {
        [Test]
        public static void ParseSkipsCommentsAndHandlesSlashes()
        {
            string text = "\uFEFF#EXTM3U\r\n\r\nMusic/a.mp3\r\n# comment\r\nMusic\\b.mp3\r\n";
            IList<PlaylistEntry> entries = M3uCodec.Parse(text, "Music");
            Check.Equal(2, entries.Count, "count");
            Check.Equal("Music\\a.mp3", entries[0].Path, "a");
            Check.Equal("Music\\b.mp3", entries[1].Path, "b");
        }

        [Test]
        public static void ParseStripsVolumePrefix()
        {
            IList<PlaylistEntry> entries = M3uCodec.Parse("0:/MUSIC/A/x.MP3\r\n", "Music");
            Check.Equal("MUSIC\\A\\x.MP3", entries[0].Path, "volume prefix");
        }

        [Test]
        public static void ParseResolvesBareFileNameToPlaylistFolder()
        {
            IList<PlaylistEntry> entries = M3uCodec.Parse("c.mp3\r\n", "Music");
            Check.Equal("Music\\c.mp3", entries[0].Path, "bare");
        }

        [Test]
        public static void WriteUsesCrlf()
        {
            Check.Equal("Music\\a.mp3\r\nMusic\\b.mp3\r\n",
                M3uCodec.Write(new string[] { "Music\\a.mp3", "Music\\b.mp3" }), "write");
        }
    }
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `build.cmd test`
Expected: compile errors (`DevicePaths` etc. not defined).

- [ ] **Step 3: Implement `src/Core/Pathing.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core
{
    public static class DevicePaths
    {
        public static string Normalize(string raw)
        {
            if (raw == null) return string.Empty;
            string s = raw.Trim().Trim('"');
            if (s.Length == 0) return string.Empty;
            s = s.Replace('/', '\\');
            int colon = s.IndexOf(':');
            if (colon > 0 && colon <= 3)
            {
                bool digitsOnly = true;
                for (int i = 0; i < colon; i++) if (!char.IsDigit(s[i])) { digitsOnly = false; break; }
                if (digitsOnly) s = s.Substring(colon + 1);
            }
            if (s.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                Uri uri;
                if (!Uri.TryCreate(s, UriKind.Absolute, out uri)) throw new ArgumentException("Invalid file URI: " + raw);
                s = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
            }
            while (s.StartsWith(".\\", StringComparison.Ordinal)) s = s.Substring(2);
            s = s.TrimStart('\\');
            string[] parts = s.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> stack = new List<string>();
            foreach (string part in parts)
            {
                if (part == ".") continue;
                if (part == "..")
                {
                    if (stack.Count == 0) throw new ArgumentException("Path escapes root: " + raw);
                    stack.RemoveAt(stack.Count - 1);
                }
                else stack.Add(part);
            }
            return string.Join("\\", stack.ToArray());
        }

        public static bool IsUnder(string path, string root)
        {
            string p = Normalize(path);
            string r = Normalize(root).TrimEnd('\\');
            if (r.Length == 0) return false;
            if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
            return p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeForWrite(string raw)
        {
            if (raw == null) throw new ArgumentException("Path is null");
            string s = raw.Trim();
            if (s.Length == 0) throw new ArgumentException("Path is empty");
            if (s.StartsWith("\\", StringComparison.Ordinal) || s.StartsWith("/", StringComparison.Ordinal))
                throw new ArgumentException("Absolute path refused: " + raw);
            if (s.IndexOf(':') >= 0) throw new ArgumentException("Drive/URI path refused: " + raw);
            if (s.IndexOf("..", StringComparison.Ordinal) >= 0) throw new ArgumentException("Parent segment refused: " + raw);
            return Normalize(s);
        }
    }

    public sealed class PathGuard
    {
        private readonly List<string> _roots = new List<string>();
        private readonly bool _strict;

        public PathGuard(IEnumerable<string> roots) : this(roots, false) { }

        public PathGuard(IEnumerable<string> roots, bool strict)
        {
            _strict = strict;
            foreach (string root in roots)
            {
                string r = DevicePaths.Normalize(root).TrimEnd('\\');
                if (r.Length > 0) _roots.Add(r);
            }
            if (_roots.Count == 0) throw new ArgumentException("No allowed roots");
        }

        public bool IsAllowed(string path)
        {
            string p;
            try { p = _strict ? DevicePaths.NormalizeForWrite(path) : DevicePaths.Normalize(path); }
            catch (ArgumentException) { return false; }
            foreach (string root in _roots)
            {
                if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) return true;
                if (p.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public void ThrowIfNotAllowed(string path)
        {
            if (!IsAllowed(path)) throw new InvalidOperationException("Path outside allowed media roots: " + path);
        }
    }
}
```

- [ ] **Step 4: Implement `src/Core/M3uCodec.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Text;

namespace GarminMusicManager.Core
{
    public static class M3uCodec
    {
        public static IList<PlaylistEntry> Parse(string text, string playlistFolder)
        {
            List<PlaylistEntry> result = new List<PlaylistEntry>();
            if (text == null) return result;
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string folder = "";
            try { folder = DevicePaths.Normalize(playlistFolder).TrimEnd('\\'); }
            catch (ArgumentException) { folder = ""; }
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                PlaylistEntry entry = new PlaylistEntry();
                entry.RawLine = line;
                try { entry.RawPath = DevicePaths.Normalize(trimmed); }
                catch (ArgumentException)
                {
                    entry.RawPath = trimmed;
                    entry.Path = trimmed;
                    entry.IsDangling = true;
                    result.Add(entry);
                    continue;
                }
                if (entry.RawPath.Length == 0) continue;
                entry.Path = entry.RawPath;
                if (entry.RawPath.IndexOf('\\') < 0 && folder.Length > 0)
                    entry.Path = folder + "\\" + entry.RawPath;
                result.Add(entry);
            }
            return result;
        }

        public static string Write(IEnumerable<string> paths)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string path in paths) sb.Append(path).Append("\r\n");
            return sb.ToString();
        }
    }
}
```

- [ ] **Step 5: Run tests**

Run: `build.cmd test`
Expected: all Task 2 tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Pathing.cs src/Core/M3uCodec.cs tests
git commit -m "feat: add path normalization, path guard, and m3u codec"
```

---

### Task 3: Playlist reference index and rewrite

**Files:**
- Create: `src/Core/PlaylistIndex.cs`, `tests/PlaylistIndexTests.cs`

**Interfaces:**
- Consumes: `PlaylistInfo`, `PlaylistEntry`, `TrackInfo`, `M3uCodec`.
- Produces: `PlaylistIndex.Build`, `GetReferenceCount`, `GetExclusiveTracks`, `GetReferencedTracks`, `BuildRewrittenContent`.

- [ ] **Step 1: Write failing tests**

```csharp
using System;
using System.Collections.Generic;
using GarminMusicManager.Core;

namespace GarminMusicManager.Tests
{
    public static class PlaylistIndexTests
    {
        private static PlaylistInfo Pl(string name, params string[] paths)
        {
            PlaylistInfo p = new PlaylistInfo();
            p.Name = name;
            p.File = new WpdEntry();
            p.File.Path = "Music\\" + name + ".m3u8";
            foreach (string path in paths)
            {
                PlaylistEntry e = new PlaylistEntry();
                e.Path = path;
                p.Entries.Add(e);
            }
            return p;
        }

        [Test]
        public static void CountsSharedReferences()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3", "Music\\y.mp3"),
                Pl("B", "Music\\y.mp3")
            });
            Check.Equal(1, idx.GetReferenceCount("music\\x.mp3"), "x");
            Check.Equal(2, idx.GetReferenceCount("Music\\y.mp3"), "y");
        }

        [Test]
        public static void ExclusiveTracksOnlyRefCountOne()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3", "Music\\y.mp3"),
                Pl("B", "Music\\y.mp3")
            });
            IList<string> exclusive = idx.GetExclusiveTracks("Music\\A.m3u8");
            Check.Equal(1, exclusive.Count, "count");
            Check.Equal("Music\\x.mp3", exclusive[0], "x");
        }

        [Test]
        public static void ReportsPlaylistsReferencingTrack()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3"),
                Pl("B", "Music\\x.mp3")
            });
            IList<string> refs = idx.GetPlaylistsReferencing("Music\\x.mp3");
            Check.Equal(2, refs.Count, "refs");
        }

        [Test]
        public static void RewriteRemovesSelectedEntries()
        {
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] {
                Pl("A", "Music\\x.mp3", "Music\\y.mp3")
            });
            HashSet<string> remove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            remove.Add("Music\\y.mp3");
            string text = idx.BuildRewrittenContent("Music\\A.m3u8", remove);
            Check.Equal("Music\\x.mp3\r\n", text, "rewrite");
        }
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `build.cmd test` → `PlaylistIndex` not defined.

- [ ] **Step 3: Implement `src/Core/PlaylistIndex.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GarminMusicManager.Core
{
    public sealed class PlaylistIndex
    {
        private readonly Dictionary<string, List<string>> _trackToPlaylists;
        private readonly Dictionary<string, PlaylistInfo> _playlists;

        private PlaylistIndex()
        {
            _trackToPlaylists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            _playlists = new Dictionary<string, PlaylistInfo>(StringComparer.OrdinalIgnoreCase);
        }

        public static PlaylistIndex Build(IEnumerable<PlaylistInfo> playlists)
        {
            PlaylistIndex idx = new PlaylistIndex();
            foreach (PlaylistInfo p in playlists)
            {
                string key = DevicePaths.Normalize(p.File.Path);
                idx._playlists[key] = p;
                foreach (PlaylistEntry e in p.Entries)
                {
                    string track = DevicePaths.Normalize(e.Path);
                    List<string> list;
                    if (!idx._trackToPlaylists.TryGetValue(track, out list))
                    {
                        list = new List<string>();
                        idx._trackToPlaylists[track] = list;
                    }
                    if (!list.Contains(key, StringComparer.OrdinalIgnoreCase)) list.Add(key);
                }
            }
            return idx;
        }

        public int GetReferenceCount(string trackPath)
        {
            string key = DevicePaths.Normalize(trackPath);
            List<string> list;
            return _trackToPlaylists.TryGetValue(key, out list) ? list.Count : 0;
        }

        public IList<string> GetReferencedTracks(string playlistPath)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            if (!_playlists.TryGetValue(key, out p)) return new List<string>();
            return p.Entries.Select(e => e.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public IList<string> GetExclusiveTracks(string playlistPath)
        {
            List<string> result = new List<string>();
            foreach (string track in GetReferencedTracks(playlistPath))
            {
                if (GetReferenceCount(track) == 1) result.Add(track);
            }
            return result;
        }

        public IList<string> GetPlaylistsReferencing(string trackPath)
        {
            string key = DevicePaths.Normalize(trackPath);
            List<string> list;
            return _trackToPlaylists.TryGetValue(key, out list) ? list : new List<string>();
        }

        public string GetPlaylistObjectId(string playlistPath)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            return _playlists.TryGetValue(key, out p) ? p.File.ObjectId : "";
        }

        public string BuildRewrittenContent(string playlistPath, ISet<string> removedTrackPaths)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            if (!_playlists.TryGetValue(key, out p))
                throw new InvalidOperationException("Unknown playlist: " + playlistPath);
            if (string.IsNullOrEmpty(p.OriginalText))
            {
                List<string> keepPaths = new List<string>();
                foreach (PlaylistEntry e in p.Entries)
                    if (!removedTrackPaths.Contains(e.Path)) keepPaths.Add(e.Path);
                return M3uCodec.Write(keepPaths);
            }
            string text = p.OriginalText;
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string newline = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            StringBuilder sb = new StringBuilder();
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    sb.Append(line).Append(newline);
                    continue;
                }
                PlaylistEntry entry = FindEntryByRawLine(p, line);
                if (entry == null) { sb.Append(line).Append(newline); continue; }
                if (removedTrackPaths.Contains(entry.Path)) continue;
                sb.Append(line).Append(newline);
            }
            return sb.ToString();
        }

        private static PlaylistEntry FindEntryByRawLine(PlaylistInfo p, string line)
        {
            foreach (PlaylistEntry e in p.Entries)
                if (e.RawLine == line) return e;
            return null;
        }
    }
}
```

- [ ] **Step 4: Run tests**

Run: `build.cmd test` → all pass.

- [ ] **Step 5: Commit**

```bash
git add src/Core/PlaylistIndex.cs tests/PlaylistIndexTests.cs
git commit -m "feat: add playlist reference index and rewrite"
```

---

### Task 4: Duplicate finder with SHA-256 verification

**Files:**
- Create: `src/Core/DuplicateFinder.cs`, `tests/DuplicateFinderTests.cs`

**Interfaces:**
- Consumes: `IWpdSession.ReadFile`, `PlaylistIndex`, `TrackInfo`.
- Produces: `DuplicateFinder.Find`, `DuplicateFinder.VerifyCandidates`.

- [ ] **Step 1: Write failing tests**

```csharp
using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class DuplicateFinderTests
    {
        private static TrackInfo T(string id, string path, ulong size, long dur)
        {
            TrackInfo t = new TrackInfo();
            t.ObjectId = id; t.Path = path; t.Size = size; t.DurationTicks = dur;
            return t;
        }

        [Test]
        public static void GroupsBySizeAndDurationAndKeepsReferenced()
        {
            List<TrackInfo> tracks = new List<TrackInfo> {
                T("1", "Music\\a\\x.mp3", 100, 10),
                T("2", "Music\\b\\x.mp3", 100, 10),
                T("3", "Music\\c\\y.mp3", 200, 20)
            };
            PlaylistInfo p = new PlaylistInfo();
            p.Name = "A"; p.File = new WpdEntry(); p.File.Path = "Music\\A.m3u8";
            PlaylistEntry e = new PlaylistEntry(); e.Path = "Music\\a\\x.mp3"; p.Entries.Add(e);
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[] { p });
            IList<DuplicateGroup> groups = DuplicateFinder.Find(tracks, idx);
            Check.Equal(1, groups.Count, "groups");
            Check.Equal("Music\\a\\x.mp3", groups[0].Keeper.Path, "keeper");
            Check.Equal(1, groups[0].Candidates.Count, "candidates");
            Check.Equal("Music\\b\\x.mp3", groups[0].Candidates[0].Path, "candidate");
        }

        [Test]
        public static void HashMismatchIsNotDeletable()
        {
            List<TrackInfo> tracks = new List<TrackInfo> {
                T("1", "Music\\a\\x.mp3", 100, 10),
                T("2", "Music\\b\\x.mp3", 100, 10)
            };
            PlaylistIndex idx = PlaylistIndex.Build(new PlaylistInfo[0]);
            IList<DuplicateGroup> groups = DuplicateFinder.Find(tracks, idx);
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1, 2, 3 });
            fake.AddFile("2", new byte[] { 1, 2, 4 });
            DuplicateFinder.VerifyCandidates(groups, fake);
            Check.Equal(0, groups[0].Candidates.Count, "hash mismatch must remove candidate");
        }
    }
}
```

- [ ] **Step 2: Write `tests/FakeWpdSession.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public sealed class FakeWpdSession : IWpdSession
    {
        public string DeviceName { get { return "Fake"; } }
        public string StorageObjectId { get { return "STORAGE"; } }
        public string StorageName { get { return "Internal"; } }
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();
        private readonly List<WpdEntry> _entries = new List<WpdEntry>();
        private int _next = 1;
        public readonly HashSet<string> FailDeletes = new HashSet<string>();

        public void Open(string pnpDeviceId) { }
        public IList<WpdEntry> EnumerateAll() { return _entries; }
        public void AddEntry(WpdEntry e)
        {
            if (string.IsNullOrEmpty(e.OriginalFileName)) e.OriginalFileName = e.Name;
            _entries.Add(e);
        }
        public void AddFile(string objectId, byte[] data) { _files[objectId] = data; }
        public byte[] ReadFile(string objectId) { return _files[objectId]; }
        public string ReadTextFile(string objectId) { return Encoding.UTF8.GetString(_files[objectId]); }

        public string WriteTextFile(string parentObjectId, string name, string text)
        {
            WpdEntry parent = null;
            foreach (WpdEntry e in _entries) if (e.ObjectId == parentObjectId) parent = e;
            if (parent == null) throw new InvalidOperationException("parent not found: " + parentObjectId);
            string id = "G" + (_next++).ToString();
            byte[] data = Encoding.UTF8.GetBytes(text);
            _files[id] = data;
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id; entry.ParentId = parentObjectId; entry.Name = name;
            entry.OriginalFileName = name;
            entry.Path = parent.Path.Length == 0 ? name : parent.Path + "\\" + name;
            entry.Size = (ulong)data.Length;
            _entries.Add(entry);
            return id;
        }

        public void DeleteObject(string objectId)
        {
            if (FailDeletes.Contains(objectId)) throw new InvalidOperationException("simulated delete failure: " + objectId);
            _files.Remove(objectId);
            _entries.RemoveAll(delegate(WpdEntry e) { return e.ObjectId == objectId; });
        }

        public ulong GetFreeSpace() { return 1024UL * 1024UL * 1024UL; }
        public void Dispose() { }
    }
}
```

- [ ] **Step 3: Implement `src/Core/DuplicateFinder.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core
{
    public static class DuplicateFinder
    {
        public static IList<DuplicateGroup> Find(IEnumerable<TrackInfo> tracks, PlaylistIndex index)
        {
            Dictionary<string, List<TrackInfo>> map = new Dictionary<string, List<TrackInfo>>();
            foreach (TrackInfo t in tracks)
            {
                string key = t.Size.ToString() + "|" + t.DurationTicks.ToString();
                List<TrackInfo> list;
                if (!map.TryGetValue(key, out list)) { list = new List<TrackInfo>(); map[key] = list; }
                list.Add(t);
            }
            List<DuplicateGroup> groups = new List<DuplicateGroup>();
            foreach (List<TrackInfo> list in map.Values)
            {
                if (list.Count < 2) continue;
                List<TrackInfo> sorted = list
                    .OrderByDescending(t => index.GetReferenceCount(t.Path))
                    .ThenBy(t => t.Path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                DuplicateGroup g = new DuplicateGroup();
                g.Tracks.AddRange(sorted);
                g.Keeper = sorted[0];
                for (int i = 1; i < sorted.Count; i++)
                {
                    if (index.GetReferenceCount(sorted[i].Path) == 0) g.Candidates.Add(sorted[i]);
                }
                groups.Add(g);
            }
            return groups;
        }

        public static void VerifyCandidates(IEnumerable<DuplicateGroup> groups, IWpdSession session)
        {
            foreach (DuplicateGroup g in groups)
            {
                if (g.Candidates.Count == 0) continue;
                int original = g.Candidates.Count;
                byte[] keeper = session.ReadFile(g.Keeper.ObjectId);
                string keeperHash = Hash(keeper);
                List<TrackInfo> keep = new List<TrackInfo>();
                foreach (TrackInfo candidate in g.Candidates)
                {
                    byte[] data = session.ReadFile(candidate.ObjectId);
                    if (Hash(data) == keeperHash) keep.Add(candidate);
                }
                g.Candidates = keep;
                g.Verified = (keep.Count == original && original > 0);
            }
        }

        private static string Hash(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                return BitConverter.ToString(hash);
            }
        }
    }
}
```

- [ ] **Step 4: Run tests**

Run: `build.cmd test` → all pass.

- [ ] **Step 5: Commit**

```bash
git add src/Core/DuplicateFinder.cs tests
git commit -m "feat: add duplicate finder with hash verification"
```

---

### Task 5: WPD device discovery (read-only)

**Files:**
- Create: `src/Core/Wpd/WpdRawInterop.cs`, `src/Cli/CliApp.cs` (devices command), modify `src/Program.cs`

**Interfaces:**
- Consumes: `WpdDeviceInfo`.
- Produces: `WpdRawInterop.FindDevices()`, `WpdRawInterop.EnumerateChildIds(Interop.IPortableDeviceContent, string)` (used by Task 6), CLI `devices`.

- [ ] **Step 1: Implement `src/Core/Wpd/WpdRawInterop.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Api = PortableDeviceApiLib;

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
            List<WpdDeviceInfo> result = new List<WpdDeviceInfo>();
            IPortableDeviceManagerRaw manager = (IPortableDeviceManagerRaw)(object)new Api.PortableDeviceManagerClass();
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
            return result;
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
```

- [ ] **Step 2: Implement `src/Cli/CliApp.cs` with the devices command**

```csharp
using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Cli
{
    public static class CliApp
    {
        public static int Run(string[] args)
        {
            if (args.Length == 0) { PrintUsage(); return 2; }
            if (args[0] == "devices") return Devices();
            PrintUsage();
            return 2;
        }

        private static int Devices()
        {
            IList<WpdDeviceInfo> devices = WpdSessionFactory.FindDevices();
            if (devices.Count == 0)
            {
                Console.WriteLine("WATCH_NOT_READY: no WPD devices. Unlock the watch, reconnect USB, confirm MTP, close Express/Explorer.");
                return 3;
            }
            foreach (WpdDeviceInfo d in devices)
                Console.WriteLine(string.Format("{0} | {1} | {2}", d.FriendlyName, d.Manufacturer, d.PnpId));
            return 0;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("GarminMusicManager devices");
        }
    }
}
```

- [ ] **Step 3: Modify `src/Program.cs`**

```csharp
using System;
using System.Windows.Forms;
using GarminMusicManager.Cli;

namespace GarminMusicManager
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                Environment.ExitCode = CliApp.Run(args);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Console.WriteLine("UI not implemented yet");
        }
    }
}
```

- [ ] **Step 4: Build**

Run: `build.cmd`
Expected: `Built ...\bin\GarminMusicManager.exe`.

- [ ] **Step 5: Manual gate (watch connected)**

Run: `bin\GarminMusicManager.exe devices`
Expected with watch ready: a line containing `Forerunner 965`. Expected when not ready: `WATCH_NOT_READY...` and exit code 3.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Wpd/WpdRawInterop.cs src/Cli/CliApp.cs src/Program.cs
git commit -m "feat: add WPD device discovery"
```

---

### Task 6: WPD session — open, enumerate, read

**Files:**
- Create: `src/Core/Wpd/WpdKeys.cs`, `src/Core/Wpd/WpdSession.cs`

**Interfaces:**
- Consumes: `WpdRawInterop`, `IWpdSession`, models.
- Produces: real `IWpdSession`; `WpdKeys` constants; used by Tasks 8-11.

- [ ] **Step 1: Write `src/Core/Wpd/WpdKeys.cs`**

```csharp
using System;
using Api = PortableDeviceApiLib;

namespace GarminMusicManager.Core.Wpd
{
    internal static class WpdKeys
    {
        public static readonly Api._tagpropertykey ObjectId = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 2);
        public static readonly Api._tagpropertykey ObjectParentId = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 3);
        public static readonly Api._tagpropertykey ObjectName = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 4);
        public static readonly Api._tagpropertykey ObjectContentType = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 7);
        public static readonly Api._tagpropertykey ObjectSize = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 11);
        public static readonly Api._tagpropertykey ObjectOriginalFileName = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 12);
        public static readonly Api._tagpropertykey FunctionalObjectCategory = Key("8f052d93-abca-4fc5-a5ac-b01df4dbe598", 2);
        public static readonly Api._tagpropertykey MediaTitle = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 18);
        public static readonly Api._tagpropertykey MediaDuration = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 19);
        public static readonly Api._tagpropertykey MediaArtist = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 24);
        public static readonly Api._tagpropertykey MediaAlbum = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 25);
        public static readonly Api._tagpropertykey MediaGenre = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 32);
        public static readonly Api._tagpropertykey MediaTrackNumber = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 22);
        public static readonly Api._tagpropertykey StorageFreeSpace = Key("01a3057a-74d6-4e80-bea7-dc4c212ce50a", 5);
        public static readonly Api._tagpropertykey ResourceDefault = Key("e81e79be-34f0-41bf-b53f-f1a06ae87842", 0);

        private static Api._tagpropertykey Key(string guid, uint pid)
        {
            Api._tagpropertykey key = new Api._tagpropertykey();
            key.fmtid = new Guid(guid);
            key.pid = pid;
            return key;
        }
    }

    internal static class WpdGuids
    {
        public static readonly Guid FunctionalObject = new Guid("99ed0160-17ff-4c44-9d98-1d7a6f941921");
        public static readonly Guid Folder = new Guid("27e2e392-a111-48e0-ab0c-e17705a05f85");
        public static readonly Guid FunctionalCategoryStorage = new Guid("23f05bbc-15de-4c2a-a55b-a9af5ce412ef");
    }
}
```

- [ ] **Step 2: Implement `src/Core/Wpd/WpdSession.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Api = PortableDeviceApiLib;
using Types = PortableDeviceTypesLib;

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

        public WpdSession() { _deviceName = ""; StorageObjectId = ""; StorageName = ""; }

        public void Open(string pnpDeviceId)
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
                WpdEntry e = ReadEntry(id, new WpdEntry());
                if (FindChildByName(id, "Music") != null)
                {
                    StorageObjectId = id; StorageName = e.Name; return;
                }
            }
            StorageObjectId = storages[0];
            StorageName = ReadEntry(storages[0], new WpdEntry()).Name;
        }

        public IList<WpdEntry> EnumerateAll()
        {
            List<WpdEntry> all = new List<WpdEntry>();
            WpdEntry root = ReadEntry(StorageObjectId, new WpdEntry());
            root.Path = ""; root.IsFolder = true;
            all.Add(root);
            Queue<WpdEntry> queue = new Queue<WpdEntry>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                WpdEntry parent = queue.Dequeue();
                foreach (string childId in WpdRawInterop.EnumerateChildIds(_content, parent.ObjectId, 16))
                {
                    WpdEntry child = ReadEntry(childId, parent);
                    all.Add(child);
                    if (child.IsFolder) queue.Enqueue(child);
                }
            }
            return all;
        }

        private WpdEntry ReadEntry(string objectId, WpdEntry parent)
        {
            Api.IPortableDeviceValues values = GetValues(objectId,
                WpdKeys.ObjectName, WpdKeys.ObjectOriginalFileName, WpdKeys.ObjectContentType,
                WpdKeys.ObjectSize, WpdKeys.FunctionalObjectCategory);
            string name = TryGetString(values, WpdKeys.ObjectName);
            string original = TryGetString(values, WpdKeys.ObjectOriginalFileName);
            string filePart = string.IsNullOrEmpty(original) ? name : original;
            string effectiveName = string.IsNullOrEmpty(name) ? filePart : name;
            Guid contentType = TryGetGuid(values, WpdKeys.ObjectContentType);
            Guid category = TryGetGuid(values, WpdKeys.FunctionalObjectCategory);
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
                    Api.IPortableDeviceValues media = GetValues(objectId, WpdKeys.MediaDuration);
                    e.DurationTicks = TryGetULong(media, WpdKeys.MediaDuration);
                }
                catch (COMException) { }
            }
            return e;
        }

        private Api.IPortableDeviceValues GetValues(string objectId, params Api._tagpropertykey[] keys)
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
        }

        private static string TryGetString(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try { string value; values.GetStringValue(ref key, out value); return value; }
            catch (COMException) { return null; }
        }

        private static Guid TryGetGuid(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try { Guid value; values.GetGuidValue(ref key, out value); return value; }
            catch (COMException) { return Guid.Empty; }
        }

        private static ulong TryGetULong(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try { ulong value; values.GetUnsignedLargeIntegerValue(ref key, out value); return value; }
            catch (COMException) { return 0; }
        }

        private static long TryGetLong(Api.IPortableDeviceValues values, Api._tagpropertykey key)
        {
            try { long value; values.GetSignedLargeIntegerValue(ref key, out value); return value; }
            catch (COMException) { return 0; }
        }

        private WpdEntry FindChildByName(string parentId, string name)
        {
            foreach (string id in WpdRawInterop.EnumerateChildIds(_content, parentId, 16))
            {
                WpdEntry e = ReadEntry(id, new WpdEntry());
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(e.OriginalFileName, name, StringComparison.OrdinalIgnoreCase)) return e;
            }
            return null;
        }

        public byte[] ReadFile(string objectId)
        {
            Api._tagpropertykey key = WpdKeys.ResourceDefault;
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
            // The Forerunner can report a failed object while the object is actually gone.
            // Callers must verify absence by re-enumeration; do not treat results.Count as truth.
        }

        public ulong GetFreeSpace()
        {
            Api.IPortableDeviceValues values = GetValues(StorageObjectId, WpdKeys.StorageFreeSpace);
            return TryGetULong(values, WpdKeys.StorageFreeSpace);
        }

        private static void SetString(Api.IPortableDeviceValues values, Api._tagpropertykey key, string value)
        {
            values.SetStringValue(ref key, value);
        }

        private static void SetULong(Api.IPortableDeviceValues values, Api._tagpropertykey key, ulong value)
        {
            values.SetUnsignedLargeIntegerValue(ref key, value);
        }

        public void Dispose()
        {
            if (_device != null)
            {
                try { _device.Close(); } catch { }
                Marshal.ReleaseComObject(_device);
                _device = null;
            }
        }
    }
}
```

- [ ] **Step 3: Build**

Run: `build.cmd`
Expected: compiles.

- [ ] **Step 4: Manual gate (watch connected)**

Run: `bin\GarminMusicManager.exe devices` then verify the device appears. Do not run writes yet.

- [ ] **Step 5: Commit**

```bash
git add src/Core/Wpd/WpdKeys.cs src/Core/Wpd/WpdSession.cs
git commit -m "feat: add WPD session open, enumerate, and read"
```

---

### Task 7: Parse `GarminDevice.xml` and derive allowed paths

**Files:**
- Create: `src/Core/Garmin/GarminDeviceXml.cs`, `src/Core/Garmin/GarminPaths.cs`, `tests/GarminXmlTests.cs`

**Interfaces:**
- Consumes: XML text from the device.
- Produces: `GarminPaths` with `TrackRoot`, `PlaylistRoot`, `AudioExtensions`, `PlaylistExtensions`, `Guard`.

- [ ] **Step 1: Write failing test with a synthetic GarminDevice.xml**

```csharp
using System.Collections.Generic;
using GarminMusicManager.Core.Garmin;

namespace GarminMusicManager.Tests
{
    public static class GarminXmlTests
    {
        private const string Xml = @"<Device xmlns='http://www.garmin.com/xmlschemas/GarminDevice/v2'>
  <MassStorageMode>
    <DataType>
      <Name>MEDIA_TRACK</Name>
      <Files><File><Location><Path>Music</Path><FileExtension>mp3</FileExtension></Location><TransferDirection>InputToUnit</TransferDirection></File></Files>
    </DataType>
    <DataType>
      <Name>MEDIA_PLAYLIST</Name>
      <Files><File><Location><Path>Music</Path><FileExtension>m3u8</FileExtension></Location><TransferDirection>InputToUnit</TransferDirection></File></Files>
    </DataType>
  </MassStorageMode>
</Device>";

        [Test]
        public static void ParsesRootsAndExtensions()
        {
            GarminPaths paths = GarminDeviceXml.Parse(Xml);
            Check.Equal("Music", paths.TrackRoot, "track root");
            Check.Equal("Music", paths.PlaylistRoot, "playlist root");
            Check.True(paths.AudioExtensions.Contains(".mp3"), "mp3");
            Check.True(paths.PlaylistExtensions.Contains(".m3u8"), "m3u8");
            Check.True(paths.Guard.IsAllowed("Music\\a.mp3"), "guard");
            Check.True(paths.RootTrusted, "trusted root");
        }

        [Test]
        public static void UntrustedRootFallsBack()
        {
            string xml = "<Device><MassStorageMode><DataType><Name>MEDIA_TRACK</Name><Files><File><Location><Path>Garmin</Path></Location></File></Files></DataType></MassStorageMode></Device>";
            GarminPaths paths = GarminDeviceXml.Parse(xml);
            Check.True(!paths.RootTrusted, "Garmin root must be untrusted");
            Check.Equal("Music", paths.TrackRoot, "fallback track");
            Check.True(!paths.WriteGuard.IsAllowed("Garmin\\x.bin"), "write guard");
        }

        [Test]
        public static void FallsBackToMusicWhenMissing()
        {
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            Check.Equal("Music", paths.TrackRoot, "fallback track");
            Check.Equal("Music", paths.PlaylistRoot, "fallback playlist");
        }
    }
}
```

- [ ] **Step 2: Run to verify failure**

Run: `build.cmd test` → `GarminDeviceXml` not defined.

- [ ] **Step 3: Implement `src/Core/Garmin/GarminDeviceXml.cs` and `GarminPaths.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace GarminMusicManager.Core.Garmin
{
    public sealed class GarminPaths
    {
        public string TrackRoot { get; set; }
        public string PlaylistRoot { get; set; }
        public List<string> AudioExtensions { get; set; }
        public List<string> PlaylistExtensions { get; set; }
        public PathGuard Guard { get; set; }
        public PathGuard WriteGuard { get; set; }
        public bool RootTrusted { get; set; }
        public GarminPaths()
        {
            TrackRoot = "Music";
            PlaylistRoot = "Music";
            AudioExtensions = new List<string>();
            PlaylistExtensions = new List<string>();
            RootTrusted = false;
        }
    }

    public static class GarminDeviceXml
    {
        public static GarminPaths Parse(string xml)
        {
            GarminPaths result = new GarminPaths();
            List<string> tracks = new List<string>();
            List<string> lists = new List<string>();
            if (!string.IsNullOrEmpty(xml))
            {
                try
                {
                    XDocument doc = XDocument.Parse(xml);
                    foreach (XElement dt in Descendants(doc.Root, "DataType"))
                    {
                        string name = ChildValue(dt, "Name");
                        if (name != "MEDIA_TRACK" && name != "MEDIA_PLAYLIST") continue;
                        foreach (XElement file in Descendants(dt, "File"))
                        {
                            XElement location = Child(file, "Location");
                            if (location == null) continue;
                            string path = ChildValue(location, "Path");
                            string ext = ChildValue(location, "FileExtension");
                            if (!string.IsNullOrEmpty(path))
                            {
                                if (name == "MEDIA_TRACK") tracks.Add(path);
                                else lists.Add(path);
                            }
                            if (!string.IsNullOrEmpty(ext))
                            {
                                string dotted = ext.StartsWith(".", StringComparison.Ordinal) ? ext : "." + ext;
                                if (name == "MEDIA_TRACK") { if (!result.AudioExtensions.Contains(dotted.ToLowerInvariant())) result.AudioExtensions.Add(dotted.ToLowerInvariant()); }
                                else { if (!result.PlaylistExtensions.Contains(dotted.ToLowerInvariant())) result.PlaylistExtensions.Add(dotted.ToLowerInvariant()); }
                            }
                        }
                    }
                }
                catch (Exception) { }
            }
            if (tracks.Count > 0) result.TrackRoot = DevicePaths.Normalize(tracks[0]);
            if (lists.Count > 0) result.PlaylistRoot = DevicePaths.Normalize(lists[0]);
            result.RootTrusted = (tracks.Count > 0 || lists.Count > 0)
                && IsSafeMediaRoot(result.TrackRoot) && IsSafeMediaRoot(result.PlaylistRoot);
            if (!result.RootTrusted)
            {
                result.TrackRoot = "Music";
                result.PlaylistRoot = "Music";
            }
            if (result.AudioExtensions.Count == 0)
                result.AudioExtensions.AddRange(new string[] { ".mp3", ".m4a", ".aac", ".flac", ".ogg", ".wav" });
            if (result.PlaylistExtensions.Count == 0)
                result.PlaylistExtensions.AddRange(new string[] { ".m3u", ".m3u8" });
            List<string> roots = new List<string>();
            if (!string.IsNullOrEmpty(result.TrackRoot)) roots.Add(result.TrackRoot);
            if (!string.IsNullOrEmpty(result.PlaylistRoot) && !roots.Contains(result.PlaylistRoot)) roots.Add(result.PlaylistRoot);
            result.Guard = new PathGuard(roots);
            result.WriteGuard = new PathGuard(roots, true);
            return result;
        }

        private static bool IsSafeMediaRoot(string root)
        {
            if (string.IsNullOrEmpty(root)) return false;
            if (root.StartsWith("\\") || root.StartsWith("/")) return false;
            if (root.IndexOf(':') >= 0) return false;
            if (root.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (root.IndexOf('\\') >= 0 || root.IndexOf('/') >= 0) return false;
            string[] reserved = { "Garmin", "System", "Primary", "Internal", "Apps", "Settings" };
            foreach (string r in reserved)
                if (string.Equals(root, r, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private static IEnumerable<XElement> Descendants(XElement element, string localName)
        {
            foreach (XElement e in element.Descendants())
                if (e.Name.LocalName == localName) yield return e;
        }

        private static XElement Child(XElement element, string localName)
        {
            foreach (XElement e in element.Elements())
                if (e.Name.LocalName == localName) return e;
            return null;
        }

        private static string ChildValue(XElement element, string localName)
        {
            XElement e = Child(element, localName);
            return e == null ? "" : e.Value;
        }
    }
}
```

- [ ] **Step 4: Run tests**

Run: `build.cmd test` → pass.

- [ ] **Step 5: Commit**

```bash
git add src/Core/Garmin tests/GarminXmlTests.cs
git commit -m "feat: parse GarminDevice.xml and derive allowed media roots"
```

---

### Task 8: Device scan and report

**Files:**
- Create: `src/Core/Scan/DeviceScanner.cs`, `tests/ScannerTests.cs`, modify `src/Cli/CliApp.cs`

**Interfaces:**
- Consumes: `IWpdSession`, `GarminPaths`, `M3uCodec`, `PlaylistIndex`, `DuplicateFinder`.
- Produces: `DeviceScanner.Scan(session, paths)` → `ScanReport`; CLI `report --out <path>`.

- [ ] **Step 1: Write failing tests**

```csharp
using System.Collections.Generic;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Scan;

namespace GarminMusicManager.Tests
{
    public static class ScannerTests
    {
        [Test]
        public static void ScansTracksAndPlaylists()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\A", true, 0);
            Add(fake, "T1", "F1", "Music\\A\\x.mp3", false, 100);
            Add(fake, "T2", "F1", "Music\\A\\y.mp3", false, 200);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("T2", new byte[] { 2 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Music\\A\\x.mp3\r\nMusic\\A\\y.mp3\r\n"));
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            ScanReport report = DeviceScanner.Scan(fake, paths);
            Check.Equal(2, report.TrackCount, "tracks");
            Check.Equal(1, report.PlaylistCount, "playlists");
            Check.Equal(2, report.PlaylistEntryCount, "entries");
            Check.Equal(0, report.DanglingEntryCount, "dangling");
            Check.Equal(0, report.OrphanTrackCount, "orphans");
        }

        [Test]
        public static void ResolvesRelativeEntryAgainstPlaylistFolder()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\Sub", true, 0);
            Add(fake, "F2", "F1", "Music\\Sub\\Album", true, 0);
            Add(fake, "T1", "F2", "Music\\Sub\\Album\\song.mp3", false, 100);
            Add(fake, "P1", "F1", "Music\\Sub\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Album\\song.mp3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(report.ReferenceResolutionComplete, "complete");
            Check.Equal(1, report.Playlists[0].Entries.Count, "entries");
            Check.Equal("T1", report.Playlists[0].Entries[0].Track.ObjectId, "resolved to T1");
        }

        [Test]
        public static void UnresolvedEntryMarksReportIncomplete()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "T1", "D", "Music\\x.mp3", false, 100);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Missing\\song.mp3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(!report.ReferenceResolutionComplete, "incomplete");
            Check.Equal(1, report.UnresolvedReferenceCount, "unresolved");
        }

        [Test]
        public static void ResolvesVolumePrefixedPlaylistLine()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\A", true, 0);
            Add(fake, "T1", "F1", "Music\\A\\x.MP3", false, 100);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("0:/MUSIC/A/x.MP3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(report.ReferenceResolutionComplete, "complete");
            Check.Equal("T1", report.Playlists[0].Entries[0].Track.ObjectId, "resolved");
        }

        [Test]
        public static void UsesOriginalFileNameForExtensionAndPath()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            WpdEntry p = new WpdEntry();
            p.ObjectId = "P1"; p.ParentId = "D"; p.Name = "洛天依";
            p.OriginalFileName = "洛天依.m3u8"; p.Path = "Music\\洛天依.m3u8";
            fake.AddEntry(p);
            fake.AddFile("P1", Encoding.UTF8.GetBytes("0:/MUSIC/x.MP3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.Equal(1, report.PlaylistCount, "playlist by original name");
            Check.Equal("洛天依", report.Playlists[0].Name, "display name");
        }

        private static void Add(FakeWpdSession fake, string id, string parentId, string path, bool folder, ulong size)
        {
            WpdEntry e = new WpdEntry();
            e.ObjectId = id; e.ParentId = parentId; e.Path = path; e.IsFolder = folder; e.Size = size;
            e.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(e);
        }
    }
}
```

- [ ] **Step 2: Implement `src/Core/Scan/DeviceScanner.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Scan
{
    public static class DeviceScanner
    {
        public static ScanReport Scan(IWpdSession session, GarminPaths paths)
        {
            IList<WpdEntry> all = session.EnumerateAll();
            Dictionary<string, TrackInfo> tracksByPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            List<PlaylistInfo> playlists = new List<PlaylistInfo>();
            List<TrackInfo> tracks = new List<TrackInfo>();
            foreach (WpdEntry e in all)
            {
                if (e.IsFolder || e.ObjectId == session.StorageObjectId) continue;
                string fileName = string.IsNullOrEmpty(e.OriginalFileName) ? e.Name : e.OriginalFileName;
                string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
                if (IsUnder(e.Path, paths.TrackRoot) && paths.AudioExtensions.Contains(ext))
                {
                    TrackInfo t = new TrackInfo();
                    t.ObjectId = e.ObjectId; t.Path = e.Path; t.Size = e.Size;
                    t.DurationTicks = (long)e.DurationTicks;
                    t.Title = Path.GetFileNameWithoutExtension(e.Path);
                    tracks.Add(t);
                    tracksByPath[t.Path] = t;
                }
                else if (IsUnder(e.Path, paths.PlaylistRoot) && paths.PlaylistExtensions.Contains(ext))
                {
                    PlaylistInfo p = new PlaylistInfo();
                    p.File = e; p.Name = Path.GetFileNameWithoutExtension(e.Name);
                    string text = session.ReadTextFile(e.ObjectId);
                    p.OriginalText = text;
                    string folder = Path.GetDirectoryName(e.Path.Replace('/', '\\'));
                    IList<PlaylistEntry> entries = M3uCodec.Parse(text, folder);
                    p.Entries.AddRange(entries);
                    playlists.Add(p);
                }
            }
            int ambiguous = 0, unresolved = 0;
            foreach (PlaylistInfo p in playlists)
            {
                string folder = Path.GetDirectoryName(p.File.Path.Replace('/', '\\'));
                foreach (PlaylistEntry entry in p.Entries)
                {
                    if (entry.IsDangling) { unresolved++; continue; }
                    TrackInfo rootTrack, relativeTrack;
                    bool rootHit = tracksByPath.TryGetValue(entry.Path, out rootTrack);
                    bool relativeHit = false;
                    string relativePath = null;
                    try
                    {
                        relativePath = DevicePaths.Normalize(folder + "\\" + entry.RawPath);
                        relativeHit = tracksByPath.TryGetValue(relativePath, out relativeTrack);
                    }
                    catch (ArgumentException) { relativeTrack = null; }
                    if (rootHit && relativeHit && !ReferenceEquals(rootTrack, relativeTrack))
                    {
                        entry.IsAmbiguous = true;
                        ambiguous++;
                    }
                    else if (rootHit) entry.Track = rootTrack;
                    else if (relativeHit) { entry.Track = relativeTrack; entry.Path = relativePath; }
                    else { entry.IsDangling = true; unresolved++; }
                }
            }
            PlaylistIndex index = PlaylistIndex.Build(playlists);
            List<TrackInfo> orphans = new List<TrackInfo>();
            foreach (TrackInfo t in tracks)
                if (index.GetReferenceCount(t.Path) == 0) orphans.Add(t);
            IList<DuplicateGroup> duplicates = DuplicateFinder.Find(tracks, index);
            ScanReport report = new ScanReport();
            report.DeviceName = session.DeviceName;
            report.StorageName = session.StorageName;
            report.TrackRoot = paths.TrackRoot;
            report.PlaylistRoot = paths.PlaylistRoot;
            report.TrackCount = tracks.Count;
            report.PlaylistCount = playlists.Count;
            report.Playlists = playlists;
            report.Orphans = orphans;
            report.OrphanTrackCount = orphans.Count;
            report.Duplicates = new List<DuplicateGroup>(duplicates);
            report.DuplicateGroupCount = duplicates.Count;
            foreach (DuplicateGroup g in duplicates) report.DuplicateExtraCount += g.Tracks.Count - 1;
            foreach (DuplicateGroup g in duplicates)
            {
                if (g.Verified) report.VerifiedDuplicateGroupCount++;
                else report.SuspectedDuplicateGroupCount++;
            }
            report.AmbiguousReferenceCount = ambiguous;
            report.UnresolvedReferenceCount = unresolved;
            report.ReferenceResolutionComplete = (ambiguous == 0 && unresolved == 0);
            foreach (PlaylistInfo p in playlists)
            {
                report.PlaylistEntryCount += p.Entries.Count;
                foreach (PlaylistEntry e in p.Entries) if (e.IsDangling) report.DanglingEntryCount++;
            }
            foreach (TrackInfo t in tracks) report.TotalTrackBytes += (long)t.Size;
            return report;
        }

        private static bool IsUnder(string path, string root)
        {
            return DevicePaths.IsUnder(path, root);
        }
    }
}
```

- [ ] **Step 3: Add `report` to `src/Cli/CliApp.cs`**

```csharp
// add usings: System.IO, System.Web.Script.Serialization, GarminMusicManager.Core.Garmin, GarminMusicManager.Core.Scan
if (args[0] == "report") return Report(args);

private static int Report(string[] args)
{
    string outPath = "reports\\scan.json";
    for (int i = 1; i < args.Length - 1; i++)
        if (args[i] == "--out") outPath = args[i + 1];
    IList<WpdDeviceInfo> devices = WpdSessionFactory.FindDevices();
    WpdDeviceInfo target = null;
    foreach (WpdDeviceInfo d in devices)
        if (d.FriendlyName.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0) target = d;
    if (target == null && devices.Count > 0) target = devices[0];
    if (target == null) { Console.WriteLine("WATCH_NOT_READY..."); return 3; }
    using (WpdSession session = new WpdSession())
    {
        session.Open(target.PnpId);
        WpdEntry xmlEntry = null;
        foreach (WpdEntry e in session.EnumerateAll())
            if (string.Equals(e.Path, "Garmin\\GarminDevice.xml", StringComparison.OrdinalIgnoreCase)) xmlEntry = e;
        if (xmlEntry == null) Console.WriteLine("GarminDevice.xml not found; using fallback Music");
        string xml = xmlEntry == null ? "" : session.ReadTextFile(xmlEntry.ObjectId);
        GarminPaths paths = GarminDeviceXml.Parse(xml);
        ScanReport report = DeviceScanner.Scan(session, paths);
        Console.WriteLine("tracks=" + report.TrackCount + " playlists=" + report.PlaylistCount
            + " entries=" + report.PlaylistEntryCount + " dangling=" + report.DanglingEntryCount
            + " ambiguous=" + report.AmbiguousReferenceCount + " unresolved=" + report.UnresolvedReferenceCount
            + " orphans=" + report.OrphanTrackCount + " suspectedDup=" + report.SuspectedDuplicateGroupCount
            + " verifiedDup=" + report.VerifiedDuplicateGroupCount + " dupExtras=" + report.DuplicateExtraCount);
        string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        File.WriteAllText(outPath, serializer.Serialize(report), new UTF8Encoding(false));
        Console.WriteLine("report=" + Path.GetFullPath(outPath));
    }
    return 0;
}
```

**Real-device baseline (2026-11-26):** 744 folders, 646 files (637 tracks + 9 playlists); 9 playlists with 361 entries, all 361 resolved using `OriginalFileName` and volume-prefix stripping. `洛天依.m3u8` has 199 entries with lines like `0:/MUSIC/...`. Use this as the read-only acceptance target; the device is authoritative over the older Express cache.

- [ ] **Step 4: Build and run offline tests**

Run: `build.cmd test` → pass.

- [ ] **Step 5: Manual gate (watch connected)**

Run: `bin\GarminMusicManager.exe report --out reports\scan.json`
Expected: summary and JSON file; no writes.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Scan src/Cli/CliApp.cs tests/ScannerTests.cs
git commit -m "feat: add device scan and JSON report"
```

---

### Task 9: Write verification — create, read back, delete a test playlist

**Files:**
- Modify: `src/Core/Wpd/WpdSession.cs` (already has write/delete), `src/Cli/CliApp.cs`, add `src/Core/Safety/Preflight.cs`

**Interfaces:**
- Consumes: `WpdSession.WriteTextFile`, `DeleteObject`, `ReadTextFile`, `GarminPaths`.
- Produces: CLI `test-write --confirm`, `Preflight.CheckWritable()`.

- [ ] **Step 1: Implement `src/Core/Safety/Preflight.cs`**

```csharp
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Safety
{
    public static class Preflight
    {
        private static Mutex _mutex;

        public static void AcquireSingleInstance()
        {
            bool created;
            _mutex = new Mutex(true, "Global\\GarminMusicManager", out created);
            if (!created) throw new InvalidOperationException("Another GarminMusicManager instance is running.");
        }

        public static void RefuseIfExpressRunning()
        {
            Process[] processes = Process.GetProcessesByName("express");
            try
            {
                if (processes.Length > 0)
                    throw new InvalidOperationException("Garmin Express is running. Close it before writing to the watch.");
            }
            finally
            {
                foreach (Process p in processes) p.Dispose();
            }
        }
    }

    public sealed class WriteApproval
    {
        public string PnpId { get; set; }
        public string StorageObjectId { get; set; }
        public string IssuedUtc { get; set; }
        public string Nonce { get; set; }
        public WriteApproval() { PnpId = ""; StorageObjectId = ""; IssuedUtc = ""; Nonce = ""; }
    }

    public static class WriteApprovalStore
    {
        public static void Issue(string pnpId, string storageObjectId)
        {
            WriteApproval approval = new WriteApproval();
            approval.PnpId = pnpId;
            approval.StorageObjectId = storageObjectId;
            approval.IssuedUtc = DateTime.UtcNow.ToString("o");
            approval.Nonce = Guid.NewGuid().ToString("N");
            File.WriteAllText(ApprovalPath(), new JavaScriptSerializer().Serialize(approval), new UTF8Encoding(false));
        }

        public static void Require(string pnpId, string storageObjectId)
        {
            if (!File.Exists(ApprovalPath()))
                throw new InvalidOperationException("No write approval. Run test-write --confirm first.");
            WriteApproval approval = new JavaScriptSerializer().Deserialize<WriteApproval>(File.ReadAllText(ApprovalPath()));
            if (approval.PnpId != pnpId || approval.StorageObjectId != storageObjectId)
                throw new InvalidOperationException("Write approval belongs to a different device or storage. Re-run test-write.");
            DateTime issued = DateTime.Parse(approval.IssuedUtc, null,
                System.Globalization.DateTimeStyles.RoundtripKind);
            if (DateTime.UtcNow - issued > TimeSpan.FromHours(2))
                throw new InvalidOperationException("Write approval expired. Re-run test-write.");
        }

        private static string ApprovalPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GarminMusicManager");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "write-approval.json");
        }
    }
}
```

- [ ] **Step 2: Add `test-write` to `CliApp`**

```csharp
if (args[0] == "test-write") return TestWrite(args);

private static int TestWrite(string[] args)
{
    if (Array.IndexOf(args, "--confirm") < 0)
    {
        Console.WriteLine("Refusing to write without --confirm");
        return 4;
    }
    Preflight.AcquireSingleInstance();
    Preflight.RefuseIfExpressRunning();
    WpdDeviceInfo target = FindForerunner();
    if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
    using (WpdSession session = new WpdSession())
    {
        session.Open(target.PnpId);
        GarminPaths paths = LoadPaths(session);
        if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
        WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
        if (folder == null) { Console.WriteLine("Playlist root not found: " + paths.PlaylistRoot); return 5; }
        if (session.GetFreeSpace() < 1024UL * 1024UL) { Console.WriteLine("NOT_ENOUGH_SPACE"); return 10; }
        string name = "_gmm_write_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
        string text = "Music\\_gmm_test.mp3\r\n";
        session.WriteTextFile(folder.ObjectId, name, text);
        string expectedPath = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
        WpdEntry created = FindEntryByPath(session, expectedPath);
        if (created == null || created.ParentId != folder.ObjectId)
        {
            Console.WriteLine("WRITE_TEST_FAILED: created object not found in expected parent");
            return 6;
        }
        string readBack = session.ReadTextFile(created.ObjectId);
        if (readBack != text)
        {
            Console.WriteLine("WRITE_TEST_FAILED: read-back mismatch");
            return 6;
        }
        session.DeleteObject(created.ObjectId);
        if (FindEntryByPath(session, expectedPath) != null)
        {
            Console.WriteLine("WRITE_TEST_FAILED: delete did not take effect");
            return 11;
        }
        WriteApprovalStore.Issue(target.PnpId, session.StorageObjectId);
        Console.WriteLine("WRITE_TEST_OK");
    }
    return 0;
}

private static int CreateTestPlaylist(string[] args)
{
    if (Array.IndexOf(args, "--confirm") < 0) { Console.WriteLine("Refusing to write without --confirm"); return 4; }
    Preflight.AcquireSingleInstance();
    Preflight.RefuseIfExpressRunning();
    WpdDeviceInfo target = FindForerunner();
    if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
    using (WpdSession session = new WpdSession())
    {
        session.Open(target.PnpId);
        GarminPaths paths = LoadPaths(session);
        if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
        WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
        WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
        if (folder == null) { Console.WriteLine("Playlist root not found"); return 5; }
        string name = "_gmm_delete_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
        session.WriteTextFile(folder.ObjectId, name, "Music\\_gmm_test.mp3\r\n");
        Console.WriteLine("CREATE_TEST_PLAYLIST_OK name=" + System.IO.Path.GetFileNameWithoutExtension(name));
    }
    return 0;
}

private static GarminPaths LoadPaths(IWpdSession session)
{
    WpdEntry xmlEntry = FindEntryByPath(session, "Garmin\\GarminDevice.xml");
    return GarminDeviceXml.Parse(xmlEntry == null ? "" : session.ReadTextFile(xmlEntry.ObjectId));
}

private static WpdEntry FindEntryByPath(IWpdSession session, string path)
{
    string key = DevicePaths.Normalize(path);
    foreach (WpdEntry e in session.EnumerateAll())
        if (string.Equals(DevicePaths.Normalize(e.Path), key, StringComparison.OrdinalIgnoreCase)) return e;
    return null;
}

private static WpdEntry FindFolderByPath(IWpdSession session, string path)
{
    WpdEntry e = FindEntryByPath(session, path);
    return e != null && e.IsFolder ? e : null;
}

private static WpdDeviceInfo FindForerunner()
{
    DateTime deadline = DateTime.UtcNow.AddSeconds(15);
    while (DateTime.UtcNow < deadline)
    {
        foreach (WpdDeviceInfo d in WpdSessionFactory.FindDevices())
            if (d.FriendlyName.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0) return d;
        System.Threading.Thread.Sleep(500);
    }
    return null;
}
```

`GetDevices` can return 0 for several seconds after a replug even when PnP shows OK; poll before reporting `WATCH_NOT_READY`.

Add helpers `FindForerunner()` (same as `Report`) and `FindFolderByPath(session, path)` in `CliApp`.

Add `using GarminMusicManager.Core.Safety;`, `using GarminMusicManager.Core.Garmin;`, and `using GarminMusicManager.Core.Wpd;` to `CliApp`.

- [ ] **Step 3: Build**

Run: `build.cmd` → compiles.

Add routing to `CliApp.Run`:

```csharp
if (args[0] == "test-write") return TestWrite(args);
if (args[0] == "create-test-playlist") return CreateTestPlaylist(args);
```

The probe uses a unique name and is deleted after verification, so it overwrites no existing data and needs no playlist backup. Bulk writes still back up all playlists before execution.

The spike already proved create/read/delete on the Forerunner 965. Deletes must be verified by re-enumeration: the device can report a failed object while the object is actually gone.

- [ ] **Step 4: Manual gate (watch connected)**

Run: `bin\GarminMusicManager.exe test-write --confirm`
Expected: `WRITE_TEST_OK` and a write approval issued for this device/storage. If it fails, stop; do not proceed to Task 10/11.

- [ ] **Step 5: Commit**

```bash
git add src/Core/Safety/Preflight.cs src/Cli/CliApp.cs
git commit -m "feat: add write-path verification"
```

---

### Task 10: Playlist delete service and CLI

**Files:**
- Create: `src/Core/Safety/BackupService.cs`, `src/Core/Services/PlaylistDeleteService.cs`, `tests/DeleteServiceTests.cs`, modify `src/Cli/CliApp.cs`

**Interfaces:**
- Consumes: `PlaylistIndex`, `GarminPaths`, `IWpdSession`, `BackupService`.
- Produces: `PlaylistDeleteService.BuildPlan`, `Execute`; CLI `delete-playlist`.

- [ ] **Step 1: Implement `BackupService`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace GarminMusicManager.Core.Safety
{
    public sealed class BackupService
    {
        public string Root { get; private set; }
        public BackupService(string root) { Root = root; Directory.CreateDirectory(root); }

        public void BackupPlaylists(IWpdSession session, IEnumerable<PlaylistInfo> playlists)
        {
            string dir = Path.Combine(Root, "playlists");
            Directory.CreateDirectory(dir);
            List<Dictionary<string, string>> manifest = new List<Dictionary<string, string>>();
            foreach (PlaylistInfo p in playlists)
            {
                string safe = PathHash(p.File.Path) + ".m3u8";
                File.WriteAllBytes(Path.Combine(dir, safe), session.ReadFile(p.File.ObjectId));
                Dictionary<string, string> row = new Dictionary<string, string>();
                row["path"] = p.File.Path; row["objectId"] = p.File.ObjectId; row["backupFile"] = safe;
                manifest.Add(row);
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            File.WriteAllText(Path.Combine(Root, "playlists.json"), serializer.Serialize(manifest), new UTF8Encoding(false));
        }

        private static string PathHash(string path)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(path));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        public void WritePlan(object plan) { File.WriteAllText(Path.Combine(Root, "plan.json"), new JavaScriptSerializer().Serialize(plan), new UTF8Encoding(false)); }
        public void WriteResult(object result) { File.WriteAllText(Path.Combine(Root, "result.json"), new JavaScriptSerializer().Serialize(result), new UTF8Encoding(false)); }
    }
}
```

C# 5: add `using GarminMusicManager.Core;`, `using GarminMusicManager.Core.Wpd;`, `using System.Security.Cryptography;`, and `using System.Text;` to the file. Backups store the raw playlist bytes under hash-based names, so `Music\A_B.m3u8` and `Music\A\B.m3u8` cannot collide. Backups do not include audio; deleting tracks cannot be undone from these backups, and the CLI/README must say so.

- [ ] **Step 2: Implement `PlaylistDeleteService`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core.Safety;

namespace GarminMusicManager.Core.Services
{
    public enum DeleteMode { PlaylistOnly, ExclusiveTracks, AllTracks }

    public sealed class DeletePlan
    {
        public string PlaylistPath { get; set; }
        public string PlaylistName { get; set; }
        public string PlaylistObjectId { get; set; }
        public DeleteMode Mode { get; set; }
        public List<string> TrackPaths { get; set; }
        public List<string> SharedTrackPaths { get; set; }
        public List<PlaylistRewrite> Rewrites { get; set; }
        public DeletePlan() { TrackPaths = new List<string>(); SharedTrackPaths = new List<string>(); Rewrites = new List<PlaylistRewrite>(); }
    }

    public sealed class PlaylistRewrite
    {
        public string PlaylistPath { get; set; }
        public string ObjectId { get; set; }
        public string NewContent { get; set; }
    }

    public sealed class PlaylistDeleteService
    {
        public static bool TryParseMode(string text, out DeleteMode mode)
        {
            if (text == "playlist") { mode = DeleteMode.PlaylistOnly; return true; }
            if (text == "exclusive") { mode = DeleteMode.ExclusiveTracks; return true; }
            if (text == "all") { mode = DeleteMode.AllTracks; return true; }
            mode = DeleteMode.PlaylistOnly;
            return false;
        }

        public static DeletePlan BuildPlan(ScanReport report, PlaylistIndex index, GarminPaths paths, string playlistPath, DeleteMode mode)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo target = null;
            foreach (PlaylistInfo p in report.Playlists)
                if (string.Equals(DevicePaths.Normalize(p.File.Path), key, StringComparison.OrdinalIgnoreCase)) target = p;
            if (target == null) throw new InvalidOperationException("Playlist not found: " + playlistPath);
            if (!paths.RootTrusted) throw new InvalidOperationException("Untrusted media root; refusing write");
            if (mode != DeleteMode.PlaylistOnly && !report.ReferenceResolutionComplete)
                throw new InvalidOperationException("Reference resolution incomplete; refusing refcount-based deletion");
            DeletePlan plan = new DeletePlan();
            plan.PlaylistPath = target.File.Path;
            plan.PlaylistName = target.Name;
            plan.PlaylistObjectId = target.File.ObjectId;
            plan.Mode = mode;
            if (mode == DeleteMode.PlaylistOnly) return plan;
            IList<string> refs = index.GetReferencedTracks(target.File.Path);
            HashSet<string> toDelete = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> shared = new List<string>();
            foreach (string track in refs)
            {
                int count = index.GetReferenceCount(track);
                if (mode == DeleteMode.ExclusiveTracks && count > 1) continue;
                if (mode == DeleteMode.AllTracks && count > 1) shared.Add(track);
                toDelete.Add(track);
            }
            plan.TrackPaths.AddRange(toDelete);
            foreach (string track in plan.TrackPaths) paths.WriteGuard.ThrowIfNotAllowed(track);
            plan.SharedTrackPaths.AddRange(shared);
            if (shared.Count > 0)
            {
                Dictionary<string, HashSet<string>> removals =
                    new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (string track in shared)
                {
                    foreach (string other in index.GetPlaylistsReferencing(track))
                    {
                        if (string.Equals(DevicePaths.Normalize(other), DevicePaths.Normalize(target.File.Path), StringComparison.OrdinalIgnoreCase)) continue;
                        HashSet<string> set;
                        if (!removals.TryGetValue(other, out set))
                        {
                            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            removals[other] = set;
                        }
                        set.Add(track);
                    }
                }
                foreach (KeyValuePair<string, HashSet<string>> pair in removals)
                {
                    string newText = index.BuildRewrittenContent(pair.Key, pair.Value);
                    if (CountEntries(newText) == 0)
                        throw new InvalidOperationException("Aborting: deleting shared tracks would empty playlist " + pair.Key);
                    PlaylistRewrite rewrite = new PlaylistRewrite();
                    rewrite.PlaylistPath = pair.Key;
                    rewrite.ObjectId = index.GetPlaylistObjectId(pair.Key);
                    rewrite.NewContent = newText;
                    plan.Rewrites.Add(rewrite);
                }
            }
            return plan;
        }
        private static int CountEntries(string text)
        {
            return M3uCodec.Parse(text, "").Count;
        }
```

`PlaylistIndex` needs `GetPlaylistsReferencing(trackPath)` and `GetPlaylistObjectId`. Add them:

```csharp
public IList<string> GetPlaylistsReferencing(string trackPath)
{
    string key = DevicePaths.Normalize(trackPath);
    List<string> list;
    return _trackToPlaylists.TryGetValue(key, out list) ? list : new List<string>();
}

public string GetPlaylistObjectId(string playlistPath)
{
    PlaylistInfo p;
    return _playlists.TryGetValue(DevicePaths.Normalize(playlistPath), out p) ? p.File.ObjectId : "";
}
```

C# 5: no `out var`; use the explicit pattern.

- [ ] **Step 3: Execute the plan** (in `PlaylistDeleteService`)

```csharp
public static DeleteResult Execute(DeletePlan plan, ScanReport report, IWpdSession session, GarminPaths paths)
{
    Dictionary<string, TrackInfo> tracks = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
    foreach (PlaylistInfo p in report.Playlists)
        foreach (PlaylistEntry e in p.Entries)
            if (e.Track != null) tracks[e.Track.Path] = e.Track;
    foreach (string path in plan.TrackPaths)
    {
        paths.WriteGuard.ThrowIfNotAllowed(path);
        if (!tracks.ContainsKey(path)) throw new InvalidOperationException("Track not found: " + path);
    }
    DeleteResult result = new DeleteResult();
    // Rewrites: original parent, read back, verify, then continue.
    foreach (PlaylistRewrite rw in plan.Rewrites)
    {
        WpdEntry old = WpdLookup.Find(session, rw.PlaylistPath);
        if (old == null) throw new InvalidOperationException("Playlist not found: " + rw.PlaylistPath);
        if (old.ObjectId != rw.ObjectId) throw new InvalidOperationException("Playlist object changed: " + rw.PlaylistPath);
        string parentPath = System.IO.Path.GetDirectoryName(rw.PlaylistPath.Replace('/', '\\'));
        WpdEntry parent = WpdLookup.Find(session, parentPath);
        if (parent == null || !parent.IsFolder) throw new InvalidOperationException("Playlist parent not found: " + parentPath);
        session.DeleteObject(old.ObjectId);
        string name = System.IO.Path.GetFileName(rw.PlaylistPath.Replace('\\', '/'));
        session.WriteTextFile(parent.ObjectId, name, rw.NewContent);
        WpdEntry written = WpdLookup.Find(session, rw.PlaylistPath);
        if (written == null || session.ReadTextFile(written.ObjectId) != rw.NewContent)
            throw new InvalidOperationException("Rewrite verification failed for " + rw.PlaylistPath);
        result.CompletedSteps.Add("rewrite:" + rw.PlaylistPath);
    }
    // Tracks: delete and verify absence; stop before deleting the target playlist on failure.
    foreach (string path in plan.TrackPaths)
    {
        TrackInfo track = tracks[path];
        WpdEntry current = WpdLookup.Find(session, path);
        if (current == null || current.ObjectId != track.ObjectId || current.IsFolder)
        {
            result.FailedTracks.Add(track);
            continue;
        }
        try { session.DeleteObject(track.ObjectId); }
        catch (Exception) { result.FailedTracks.Add(track); continue; }
        if (WpdLookup.Find(session, path) != null)
        {
            result.FailedTracks.Add(track);
            continue;
        }
        result.DeletedTracks++;
        result.CompletedSteps.Add("delete-track:" + path);
    }
    if (result.FailedTracks.Count > 0) return result;
    // Target playlist last.
    WpdEntry target = WpdLookup.Find(session, plan.PlaylistPath);
    if (target == null || target.ObjectId != plan.PlaylistObjectId)
        throw new InvalidOperationException("Playlist object changed: " + plan.PlaylistPath);
    session.DeleteObject(plan.PlaylistObjectId);
    if (WpdLookup.Find(session, plan.PlaylistPath) != null)
        throw new InvalidOperationException("Playlist deletion did not take effect: " + plan.PlaylistPath);
    result.DeletedPlaylist = plan.PlaylistPath;
    result.CompletedSteps.Add("delete-playlist:" + plan.PlaylistPath);
    return result;
    }
}

public sealed class DeleteResult
{
    public int DeletedTracks { get; set; }
    public string DeletedPlaylist { get; set; }
    public List<TrackInfo> FailedTracks { get; set; }
    public List<string> CompletedSteps { get; set; }
    public DeleteResult()
    {
        DeletedPlaylist = "";
        FailedTracks = new List<TrackInfo>();
        CompletedSteps = new List<string>();
    }
}

public static class WpdLookup
{
    public static WpdEntry Find(IWpdSession session, string path)
    {
        string key = DevicePaths.Normalize(path);
        foreach (WpdEntry e in session.EnumerateAll())
            if (string.Equals(DevicePaths.Normalize(e.Path), key, StringComparison.OrdinalIgnoreCase)) return e;
        return null;
    }
}
}
```

- [ ] **Step 4: Add CLI `delete-playlist`**

Add this method to `CliApp` (plus `using` for the services and safety namespaces):

```csharp
private static int DeletePlaylist(string[] args)
{
    string name = GetArg(args, "--name");
    string modeText = GetArg(args, "--mode");
    bool confirm = Array.IndexOf(args, "--confirm") >= 0;
    if (name == null || modeText == null)
    {
        Console.WriteLine("usage: delete-playlist --name <name> --mode playlist|exclusive|all [--confirm]");
        return 2;
    }
    DeleteMode mode;
    if (!PlaylistDeleteService.TryParseMode(modeText, out mode))
    {
        Console.WriteLine("Invalid --mode: " + modeText);
        return 2;
    }
    WpdDeviceInfo target = FindForerunner();
    if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
    if (confirm)
    {
        Preflight.AcquireSingleInstance();
        Preflight.RefuseIfExpressRunning();
    }
    using (WpdSession session = new WpdSession())
    {
        session.Open(target.PnpId);
        GarminPaths paths = LoadPaths(session);
        if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
        ScanReport report = DeviceScanner.Scan(session, paths);
        PlaylistInfo found = null;
        foreach (PlaylistInfo p in report.Playlists)
        {
            if (!string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (found != null) { Console.WriteLine("Ambiguous playlist name: " + name); return 7; }
            found = p;
        }
        if (found == null) { Console.WriteLine("Playlist not found: " + name); return 8; }
        if (mode != DeleteMode.PlaylistOnly && !report.ReferenceResolutionComplete)
        {
            Console.WriteLine("REFERENCE_RESOLUTION_INCOMPLETE: refusing refcount-based deletion");
            return 12;
        }
        PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
        DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, paths, found.File.Path, mode);
        Console.WriteLine("playlist=" + plan.PlaylistPath + " tracks=" + plan.TrackPaths.Count
            + " shared=" + plan.SharedTrackPaths.Count + " rewrites=" + plan.Rewrites.Count);
        foreach (string t in plan.TrackPaths) Console.WriteLine("  delete " + t);
        if (!confirm) { Console.WriteLine("DRY_RUN"); return 0; }
        WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        BackupService backup = new BackupService(Path.Combine("backups", stamp));
        backup.BackupPlaylists(session, report.Playlists);
        backup.WritePlan(plan);
        DeleteResult result;
        try
        {
            result = PlaylistDeleteService.Execute(plan, report, session, paths);
        }
        catch (Exception ex)
        {
            backup.WriteResult("DELETE_FAILED: " + ex.Message);
            Console.WriteLine("DELETE_FAILED: " + ex.Message + " backup=" + Path.GetFullPath(backup.Root));
            return 14;
        }
        backup.WriteResult(result);
        Console.WriteLine("DELETED playlist=" + result.DeletedPlaylist + " tracks=" + result.DeletedTracks
            + " failedTracks=" + result.FailedTracks.Count + " backup=" + Path.GetFullPath(backup.Root));
        if (result.FailedTracks.Count > 0) return 13;
    }
    return 0;
}

private static string GetArg(string[] args, string name)
{
    for (int i = 0; i < args.Length - 1; i++)
        if (args[i] == name) return args[i + 1];
    return null;
}
```

- [ ] **Step 5: Unit tests with FakeWpdSession**

Test BuildPlan for the three modes using a fake report/index; no device.

```csharp
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.Tests
{
    public static class DeleteServiceTests
    {
        private static GarminPaths Paths()
        {
            GarminPaths p = new GarminPaths();
            p.TrackRoot = "Music"; p.PlaylistRoot = "Music";
            p.Guard = new PathGuard(new string[] { "Music" });
            p.WriteGuard = new PathGuard(new string[] { "Music" }, true);
            p.RootTrusted = true;
            return p;
        }

        private static void Add(PlaylistInfo p, string path)
        {
            PlaylistEntry e = new PlaylistEntry();
            e.Path = path;
            TrackInfo t = new TrackInfo();
            t.Path = path; t.ObjectId = path;
            e.Track = t;
            p.Entries.Add(e);
        }

        private static ScanReport Report()
        {
            ScanReport r = new ScanReport();
            PlaylistInfo a = new PlaylistInfo();
            a.Name = "A"; a.File = new WpdEntry(); a.File.Path = "Music\\A.m3u8"; a.File.ObjectId = "PA";
            Add(a, "Music\\x.mp3"); Add(a, "Music\\y.mp3");
            PlaylistInfo b = new PlaylistInfo();
            b.Name = "B"; b.File = new WpdEntry(); b.File.Path = "Music\\B.m3u8"; b.File.ObjectId = "PB";
            Add(b, "Music\\y.mp3"); Add(b, "Music\\z.mp3");
            r.Playlists.Add(a); r.Playlists.Add(b);
            r.ReferenceResolutionComplete = true;
            return r;
        }

        private static ScanReport ReportBOnlyY()
        {
            ScanReport r = new ScanReport();
            PlaylistInfo a = new PlaylistInfo();
            a.Name = "A"; a.File = new WpdEntry(); a.File.Path = "Music\\A.m3u8"; a.File.ObjectId = "PA";
            Add(a, "Music\\x.mp3"); Add(a, "Music\\y.mp3");
            PlaylistInfo b = new PlaylistInfo();
            b.Name = "B"; b.File = new WpdEntry(); b.File.Path = "Music\\B.m3u8"; b.File.ObjectId = "PB";
            Add(b, "Music\\y.mp3");
            r.Playlists.Add(a); r.Playlists.Add(b);
            r.ReferenceResolutionComplete = true;
            return r;
        }

        [Test]
        public static void InvalidModeIsRejected()
        {
            DeleteMode mode;
            Check.True(!PlaylistDeleteService.TryParseMode("exlusive", out mode), "invalid mode");
            Check.True(PlaylistDeleteService.TryParseMode("all", out mode), "valid mode");
        }

        [Test]
        public static void AllRefusesToEmptyOtherPlaylist()
        {
            ScanReport r = ReportBOnlyY();
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            bool threw = false;
            try { PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.AllTracks); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse to empty another playlist");
        }

        [Test]
        public static void PlaylistOnlyHasNoTracks()
        {
            ScanReport r = Report();
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.PlaylistOnly);
            Check.Equal(0, plan.TrackPaths.Count, "no tracks");
        }

        [Test]
        public static void ExclusiveSkipsSharedTrack()
        {
            ScanReport r = Report();
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.ExclusiveTracks);
            Check.Equal(1, plan.TrackPaths.Count, "only exclusive");
            Check.Equal("Music\\x.mp3", plan.TrackPaths[0], "x");
        }

        [Test]
        public static void AllPlansRewriteForSharedTrack()
        {
            ScanReport r = Report();
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.AllTracks);
            Check.Equal(2, plan.TrackPaths.Count, "all tracks");
            Check.Equal(1, plan.Rewrites.Count, "rewrite");
            Check.Equal("Music\\B.m3u8", plan.Rewrites[0].PlaylistPath, "rewrite target");
            Check.True(plan.Rewrites[0].NewContent.Contains("z.mp3"), "rewrite keeps z");
        }

        [Test]
        public static void ExclusiveBlockedWhenReferencesIncomplete()
        {
            ScanReport r = Report();
            r.ReferenceResolutionComplete = false;
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            bool threw = false;
            try { PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.ExclusiveTracks); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse incomplete refs");
        }

        private static void AddFake(FakeWpdSession fake, string id, string parentId, string path, bool folder)
        {
            WpdEntry e = new WpdEntry();
            e.ObjectId = id; e.ParentId = parentId; e.Path = path; e.IsFolder = folder;
            e.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(e);
        }

        [Test]
        public static void ExecuteStopsBeforePlaylistWhenTrackFails()
        {
            ScanReport r = Report();
            PlaylistIndex idx = PlaylistIndex.Build(r.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(r, idx, Paths(), "Music\\A.m3u8", DeleteMode.AllTracks);
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            AddFake(fake, "PB", "D", "Music\\B.m3u8", false);
            AddFake(fake, "Music\\x.mp3", "D", "Music\\x.mp3", false);
            AddFake(fake, "Music\\y.mp3", "D", "Music\\y.mp3", false);
            AddFake(fake, "Music\\z.mp3", "D", "Music\\z.mp3", false);
            fake.FailDeletes.Add("Music\\y.mp3");
            DeleteResult result = PlaylistDeleteService.Execute(plan, r, fake, Paths());
            Check.Equal(1, result.FailedTracks.Count, "one failed track");
            Check.Equal("Music\\y.mp3", result.FailedTracks[0].Path, "y");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") != null, "playlist kept on failure");
        }
    }
}
```

- [ ] **Step 6: Build and run tests**

Run: `build.cmd test` → pass.

- [ ] **Step 7: Manual gate (watch connected, write test passed)**

Create a disposable playlist via the tool? The successful `test-write` removes its own probe, so it cannot be reused. After `test-write --confirm` passes, run `create-test-playlist --confirm` (Task 9) to create `_gmm_delete_test_<guid>.m3u8` and leave it in place; then `delete-playlist --name <printed name> --mode playlist --confirm`. Do not test on an important playlist.

- [ ] **Step 8: Commit**

```bash
git add src/Core/Safety/BackupService.cs src/Core/Services/PlaylistDeleteService.cs src/Core/PlaylistIndex.cs tests/DeleteServiceTests.cs src/Cli/CliApp.cs
git commit -m "feat: add playlist deletion with cascade modes"
```

---

### Task 11: Duplicate and orphan cleanup

**Files:**
- Create: `src/Core/Services/CleanupService.cs`, `tests/CleanupTests.cs`, modify `src/Cli/CliApp.cs`

**Interfaces:**
- Consumes: `ScanReport`, `DuplicateFinder`, `PathGuard`, `IWpdSession`.
- Produces: `CleanupService.BuildPlan`, `Execute`; CLI `clean`.

- [ ] **Step 1: Implement plan/execute**

```csharp
public sealed class CleanupPlan
{
    public List<TrackInfo> DuplicateTracks { get; set; }
    public List<TrackInfo> Orphans { get; set; }
    public CleanupPlan() { DuplicateTracks = new List<TrackInfo>(); Orphans = new List<TrackInfo>(); }
}

public static class CleanupService
{
    public static CleanupPlan BuildPlan(ScanReport report, IWpdSession session, bool includeOrphans)
    {
        if (!report.ReferenceResolutionComplete)
            throw new InvalidOperationException("Reference resolution incomplete; refusing cleanup");
        CleanupPlan plan = new CleanupPlan();
        DuplicateFinder.VerifyCandidates(report.Duplicates, session);
        report.VerifiedDuplicateGroupCount = 0;
        report.SuspectedDuplicateGroupCount = 0;
        foreach (DuplicateGroup g in report.Duplicates)
        {
            if (g.Verified) report.VerifiedDuplicateGroupCount++;
            else report.SuspectedDuplicateGroupCount++;
        }
        HashSet<string> duplicateGroupPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DuplicateGroup g in report.Duplicates)
        {
            foreach (TrackInfo t in g.Tracks) duplicateGroupPaths.Add(t.Path);
            if (g.Verified) plan.DuplicateTracks.AddRange(g.Candidates);
        }
        if (includeOrphans)
        {
            foreach (TrackInfo t in report.Orphans)
                if (!duplicateGroupPaths.Contains(t.Path)) plan.Orphans.Add(t);
        }
        return plan;
    }

    public static void Execute(CleanupPlan plan, GarminPaths paths, IWpdSession session)
    {
        if (!paths.RootTrusted) throw new InvalidOperationException("Untrusted media root; refusing cleanup");
        foreach (TrackInfo t in plan.DuplicateTracks) paths.WriteGuard.ThrowIfNotAllowed(t.Path);
        foreach (TrackInfo t in plan.Orphans) paths.WriteGuard.ThrowIfNotAllowed(t.Path);
        foreach (TrackInfo t in plan.DuplicateTracks)
        {
            session.DeleteObject(t.ObjectId);
            if (WpdLookup.Find(session, t.Path) != null) throw new InvalidOperationException("Delete did not take effect: " + t.Path);
        }
        foreach (TrackInfo t in plan.Orphans)
        {
            session.DeleteObject(t.ObjectId);
            if (WpdLookup.Find(session, t.Path) != null) throw new InvalidOperationException("Delete did not take effect: " + t.Path);
        }
    }
}
```

- [ ] **Step 2: Add CLI `clean`**

```csharp
private static int Clean(string[] args)
{
    bool confirm = Array.IndexOf(args, "--confirm") >= 0;
    bool includeOrphans = Array.IndexOf(args, "--orphans") >= 0;
    WpdDeviceInfo target = FindForerunner();
    if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
    if (confirm)
    {
        Preflight.AcquireSingleInstance();
        Preflight.RefuseIfExpressRunning();
    }
    using (WpdSession session = new WpdSession())
    {
        session.Open(target.PnpId);
        GarminPaths paths = LoadPaths(session);
        if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
        ScanReport report = DeviceScanner.Scan(session, paths);
        CleanupPlan plan = CleanupService.BuildPlan(report, session, includeOrphans);
        Console.WriteLine("verifiedDupGroups=" + report.VerifiedDuplicateGroupCount
            + " suspectedDupGroups=" + report.SuspectedDuplicateGroupCount
            + " dupCandidates=" + plan.DuplicateTracks.Count
            + " orphans=" + plan.Orphans.Count);
        if (!confirm) { Console.WriteLine("DRY_RUN"); return 0; }
        WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        BackupService backup = new BackupService(Path.Combine("backups", stamp));
        backup.WritePlan(plan);
        CleanupService.Execute(plan, paths, session);
        backup.WriteResult("CLEANED");
        Console.WriteLine("CLEANED dupTracks=" + plan.DuplicateTracks.Count + " orphans=" + plan.Orphans.Count
            + " backup=" + Path.GetFullPath(backup.Root));
    }
    return 0;
}
```

Add `if (args[0] == "clean") return Clean(args);` to `CliApp.Run`. Backups do not contain audio; the confirmation output must say so.

- [ ] **Step 3: Tests**

```csharp
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.Tests
{
    public static class CleanupTests
    {
        private static TrackInfo T(string id, string path)
        {
            TrackInfo t = new TrackInfo();
            t.ObjectId = id; t.Path = path; t.Size = 1; t.DurationTicks = 10;
            return t;
        }

        [Test]
        public static void VerifiedDuplicateIsPlannedAndKeeperExcludedFromOrphans()
        {
            TrackInfo keeper = T("1", "Music\\a\\x.mp3");
            TrackInfo dup = T("2", "Music\\b\\x.mp3");
            ScanReport r = new ScanReport();
            r.ReferenceResolutionComplete = true;
            DuplicateGroup g = new DuplicateGroup();
            g.Tracks.Add(keeper); g.Tracks.Add(dup); g.Keeper = keeper; g.Candidates.Add(dup);
            r.Duplicates.Add(g);
            r.Orphans.Add(keeper); r.Orphans.Add(dup);
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1 });
            fake.AddFile("2", new byte[] { 1 });
            CleanupPlan plan = CleanupService.BuildPlan(r, fake, true);
            Check.Equal(1, plan.DuplicateTracks.Count, "one candidate");
            Check.Equal(0, plan.Orphans.Count, "keeper excluded");
        }

        [Test]
        public static void HashMismatchIsNotDeleted()
        {
            TrackInfo keeper = T("1", "Music\\a\\x.mp3");
            TrackInfo dup = T("2", "Music\\b\\x.mp3");
            ScanReport r = new ScanReport();
            r.ReferenceResolutionComplete = true;
            DuplicateGroup g = new DuplicateGroup();
            g.Tracks.Add(keeper); g.Tracks.Add(dup); g.Keeper = keeper; g.Candidates.Add(dup);
            r.Duplicates.Add(g);
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1 });
            fake.AddFile("2", new byte[] { 2 });
            CleanupPlan plan = CleanupService.BuildPlan(r, fake, true);
            Check.Equal(0, plan.DuplicateTracks.Count, "mismatch must not be deleted");
        }
    }
}
```

- [ ] **Step 4: Build/test and commit**

```bash
git add src/Core/Services/CleanupService.cs tests/CleanupTests.cs src/Cli/CliApp.cs
git commit -m "feat: add duplicate and orphan cleanup"
```

---

### Phase 2 (separate plan): WinForms UI

> **2026-11-26 update:** the UI was implemented early on `task-1-4-core` (light Clarity theme, virtualized list, storage bar). Production defaults to write-ready: the UI reuses a valid approval or runs the same temporary write probe automatically, then enables playlist deletion from the detail dialog with mode selection, fresh rescan/plan comparison, backups and an undo path for playlist-only deletions. `exclusive`/`all` UI modes share the tested services; duplicate/orphan cleanup remains CLI-only. Read-only is a dev-only `GMM_READONLY=1` switch.
>
> The user later manually deleted the 30-track 网易云日推 playlist through the UI `all` mode; the current device baseline is 607 tracks / 8 playlists / 331 entries (the earlier 637/9/361 baseline is not an error). That 2-minute run drove the batch-delete optimization (snapshot → bulk delete → single verification) and the modal progress/ETA window. UI backups are capped to the latest operation; older/undo-completed backups are deleted. See design §6.4.

Do not implement this in the current plan. After the CLI passes the manual device protocol, write a second plan that wraps the same Core services in WinForms. The UI must not contain new device logic; every action goes through the tested services and the same safety gates.

**Planned surface:**
- Device selector + Refresh, status bar, Scan, Export report, Backup playlists.
- TreeView: Playlists, Tracks, Duplicates, Orphans; ListView details.
- Write mode toggle, disabled until a successful `test-write` in the session.
- Delete-playlist dialog: only playlist / + exclusive tracks / + all tracks / cancel, with counts and a shared-track warning.
- Cleanup preview: unreferenced duplicate candidates and orphans in checked lists; dry-run counts and bytes.
- `Program.Main` starts the UI only when there are no CLI arguments.

---

### Task 12: Hardening, logging, README, final checklist

**Files:**
- Create: `src/Core/Safety/OperationLog.cs`, `README.md`
- Modify: `src/Core/Wpd/WpdSession.cs` (retry wrapper), `src/Cli/CliApp.cs` (error codes)

**Steps:**

- [ ] Add `OperationLog` writing to `logs\gmm-yyyyMMdd.log` with timestamp, command, device, plan summary, result.
- [ ] Wrap **reads/enumeration** in a retry helper; never blindly replay writes or deletes with unknown outcomes:

```csharp
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static T RetryRead<T>(Func<T> action, int attempts)
{
    int delay = 1000;
    for (int i = 0; i < attempts; i++)
    {
        try { return action(); }
        catch (COMException ex)
        {
            int hr = ex.HResult;
            if (hr != unchecked((int)0x800700AA) && hr != unchecked((int)0x8007001F)) throw;
            if (i == attempts - 1) throw;
            Thread.Sleep(delay); delay *= 2;
        }
    }
    throw new InvalidOperationException("unreachable");
}

public static bool DeleteWithReconcile(IWpdSession session, WpdEntry expected)
{
    try { session.DeleteObject(expected.ObjectId); }
    catch (COMException)
    {
        // Outcome unknown: reconcile before any retry.
        if (WpdLookup.Find(session, expected.Path) == null) return true;
        session.DeleteObject(expected.ObjectId);
    }
    return WpdLookup.Find(session, expected.Path) == null;
}
```

- [ ] Use `RetryRead` for `Open`, `ReadFile`, enumeration, and property reads. Use `DeleteWithReconcile` for deletes. For writes, read back after every write; on an unknown outcome, re-enumerate and only retry if the write provably did not take effect. Report `OUTCOME_UNKNOWN` and stop otherwise.
- [ ] Write README: purpose, build, prerequisites, safety rules, CLI examples, manual test protocol, release order, known limitations. Explicitly state: backups contain playlists only, so deleted audio is not recoverable from backups; unresolved/ambiguous references block refcount-based deletion; report duplicate counts are "suspected" until hashes are verified.
- [ ] Run `build.cmd test`; run the full manual protocol with the watch connected in the release order from spec section 3A.7.
- [ ] Final commit:

```bash
git add -A
git commit -m "docs: add README and harden WPD retries"
```

> **2026-11-26 status:** hardening, operation logging and README are implemented; 43 offline tests pass. Real device re-validation: test-write OK, disposable playlist-only delete OK, approval missing/wrong/expired rejected (exit 16), clean dry-run (98 verified / 1 suspected / 102 candidates) with no deletions. Per the user's no-existing-music constraint, `exclusive`/`all` and `clean --confirm` were **not** executed on the watch; they remain unit-tested only.

---

## Verification Checklist (before claiming v1 done)

- [ ] `build.cmd test` → 0 failed, and the batch file returns the test exit code (not a stale `%errorlevel%`).
- [ ] Offline tests cover M3U, paths, strict write guard, refcount, suspected/verified duplicates, delete plans, cleanup plans, and invalid `--mode`.
- [ ] `devices` lists the Forerunner when connected and returns `WATCH_NOT_READY` when not; it polls WPD for up to 15 seconds after a replug (PnP OK is not enough).
- [ ] A WPD-created playlist with a valid track entry is visible in the watch UI after unplug/replug, with the same content type/format as existing playlists; the dummy `test-write` probe may not be visible.
- [ ] `report` produces a JSON file; unresolved/ambiguous reference counts are explicit; the 2026-11-26 baseline is 744 folders, 646 files, 637 tracks, 9 playlists, 361 entries, 0 unresolved/ambiguous. The 637/9 Express cache is only an object-count comparison.
- [ ] `test-write --confirm` uses a unique name, verifies parent/name/bytes, deletes and verifies absence by re-enumeration (the WPD delete result collection is not treated as truth), then issues a device+storage-bound write approval.
- [ ] A write command without approval, with expired approval, or with approval for another device/storage is rejected before any device write.
- [ ] A subdirectory playlist with a relative entry resolves correctly; an unresolvable/ambiguous entry sets `ReferenceResolutionComplete=false` and blocks `exclusive`, `all`, and `clean`.
- [ ] `delete-playlist --mode playlist` on a disposable playlist removes only the `.m3u8`.
- [ ] `delete-playlist --mode exclusive` removes only refcount-1 tracks plus the playlist.
- [ ] `delete-playlist --mode all` rewrites to the original parent, reads back before deleting tracks, refuses to empty another playlist, and reports `FailedTracks` instead of claiming success.
- [ ] `clean --unreferenced-duplicates --dry-run` reports only verified, refcount-0 candidates; `--confirm` deletes them and a rescan shows they are gone; duplicate-group keepers are never in the orphan list.
- [ ] Backups use raw playlist bytes and collision-free hash names; README and confirmation state that audio deletions cannot be restored from backups.
- [ ] Every write operation leaves `backups\<timestamp>\` with playlists, plan.json, result.json.
- [ ] No command ever touches `Garmin\`, firmware, maps, or Express's `mediacache.db`.
- [ ] Release order followed: build/test → real-table read-only report → stateful fake failure tests → disposable real writes → `all` last.
- [ ] README documents that the watch may need a reconnect/reboot to refresh its media index.
