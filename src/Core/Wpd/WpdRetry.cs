using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace GarminMusicManager.Core.Wpd
{
    public static class WpdRetry
    {
        private const int ErrorBusy = unchecked((int)0x800700AA);
        private const int ErrorGenFailure = unchecked((int)0x8007001F);
        private const int ErrorNotReady = unchecked((int)0x80070015);

        public static T RetryRead<T>(Func<T> action)
        {
            return RetryRead(action, 4, 700);
        }

        public static T RetryRead<T>(Func<T> action, int attempts)
        {
            return RetryRead(action, attempts, 700);
        }

        public static T RetryRead<T>(Func<T> action, int attempts, int baseDelayMs)
        {
            if (attempts < 1) attempts = 1;
            int delay = Math.Max(1, baseDelayMs);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                try
                {
                    return action();
                }
                catch (COMException ex)
                {
                    if (!IsRetryable(ex.HResult) || attempt == attempts - 1) throw;
                    Thread.Sleep(delay);
                    delay *= 2;
                }
            }
            throw new InvalidOperationException("unreachable");
        }

        private static bool IsRetryable(int hresult)
        {
            return hresult == ErrorBusy || hresult == ErrorGenFailure || hresult == ErrorNotReady;
        }

        // A delete can succeed on the device while WPD reports a failure. Re-enumerate and
        // retry only when the object is still present.
        public static bool DeleteWithReconcile(IWpdSession session, string objectId, string path)
        {
            try { session.DeleteObject(objectId); }
            catch (COMException) { }
            if (Find(session, path) == null) return true;
            try { session.DeleteObject(objectId); }
            catch (COMException) { }
            return Find(session, path) == null;
        }

        public static bool DeleteByIdWithReconcile(IWpdSession session, string objectId)
        {
            try { session.DeleteObject(objectId); }
            catch (COMException) { }
            if (FindById(session, objectId) == null) return true;
            try { session.DeleteObject(objectId); }
            catch (COMException) { }
            return FindById(session, objectId) == null;
        }

        private static WpdEntry FindById(IWpdSession session, string objectId)
        {
            foreach (WpdEntry entry in session.EnumerateAll())
                if (string.Equals(entry.ObjectId, objectId, StringComparison.OrdinalIgnoreCase))
                    return entry;
            return null;
        }

        private static WpdEntry Find(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry entry in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(entry.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }
    }
}
