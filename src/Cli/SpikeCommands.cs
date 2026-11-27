using System;
using System.Collections.Generic;
using System.IO;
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
                        string volText = session.ReadTextFile(volId);
                        string relText = session.ReadTextFile(relId);
                        string expected = paths.TrackRoot + "\\" + folderName + "\\" + wavName;
                        if (!PlaylistReferences(volText, expected)
                            || !PlaylistReferences(relText, expected))
                        {
                            Console.WriteLine("SPIKE_WRITE_FAILED: playlist does not reference " + expected);
                            Console.WriteLine("vol=" + Escape(volText));
                            Console.WriteLine("rel=" + Escape(relText));
                            return 6;
                        }
                        if (volText != volLine + "\r\n" || relText != relLine + "\r\n")
                            Console.WriteLine("SPIKE_PLAYLIST_CANONICALIZED vol=" + Escape(volText)
                                + " rel=" + Escape(relText));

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

        private static bool PlaylistReferences(string text, string expectedPath)
        {
            try
            {
                string expected = DevicePaths.Normalize(expectedPath);
                foreach (PlaylistEntry entry in M3uCodec.Parse(text, ""))
                {
                    if (string.Equals(DevicePaths.Normalize(entry.Path), expected,
                        StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch (ArgumentException) { }
            return false;
        }

        private static string Escape(string text)
        {
            return (text ?? "").Replace("\r", "\\r").Replace("\n", "\\n");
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
