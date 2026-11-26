using System;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Services
{
    public sealed class WriteVerifyResult
    {
        public bool Success;
        public int Code;
        public string Message = "";
    }

    public static class WriteVerifier
    {
        public static WriteVerifyResult Verify(IWpdSession session, GarminPaths paths, string pnpId)
        {
            if (!paths.RootTrusted) return Fail(9, "ROOT_UNTRUSTED");
            WpdEntry folder = Find(session, paths.PlaylistRoot);
            if (folder == null || !folder.IsFolder)
                return Fail(5, "Playlist root not found: " + paths.PlaylistRoot);
            if (session.GetFreeSpace() < 1024UL * 1024UL)
                return Fail(10, "NOT_ENOUGH_SPACE");

            string name = "_gmm_write_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
            string text = "Music\\_gmm_test.mp3\r\n";
            string expected = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
            try { paths.WriteGuard.ThrowIfNotAllowed(expected); }
            catch (Exception ex) { return Fail(9, "ROOT_UNTRUSTED: " + ex.Message); }

            WpdEntry created = null;
            bool cleaned = false;
            try
            {
                try { session.WriteTextFile(folder.ObjectId, name, text); }
                catch (Exception ex)
                {
                    return Fail(15, "OUTCOME_UNKNOWN: probe write failed: " + ex.Message);
                }
                created = Find(session, expected);
                if (created == null || created.ParentId != folder.ObjectId)
                    return Fail(6, "WRITE_TEST_FAILED: created object not found in expected parent");
                string readBack = session.ReadTextFile(created.ObjectId);
                if (readBack != text)
                    return Fail(6, "WRITE_TEST_FAILED: read-back mismatch");
                if (!WpdRetry.DeleteWithReconcile(session, created.ObjectId, expected))
                    return Fail(11, "WRITE_TEST_FAILED: delete did not take effect");
                cleaned = true;
                WriteApprovalStore.Issue(pnpId, session.StorageObjectId);
                WriteVerifyResult ok = new WriteVerifyResult();
                ok.Success = true;
                ok.Code = 0;
                ok.Message = "WRITE_TEST_OK";
                return ok;
            }
            finally
            {
                if (!cleaned) Cleanup(session, expected);
            }
        }

        private static void Cleanup(IWpdSession session, string expected)
        {
            try
            {
                WpdEntry remaining = Find(session, expected);
                if (remaining != null)
                    WpdRetry.DeleteWithReconcile(session, remaining.ObjectId, expected);
            }
            catch { }
        }

        private static WpdEntry Find(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry entry in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(entry.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }

        private static WriteVerifyResult Fail(int code, string message)
        {
            WriteVerifyResult result = new WriteVerifyResult();
            result.Success = false;
            result.Code = code;
            result.Message = message;
            return result;
        }
    }
}
