using System;
using System.Runtime.InteropServices;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class WpdRetryTests
    {
        [Test]
        public static void RetriesBusyThenSucceeds()
        {
            int calls = 0;
            int result = WpdRetry.RetryRead<int>(delegate
            {
                calls++;
                if (calls < 3)
                    throw Marshal.GetExceptionForHR(unchecked((int)0x800700AA));
                return 42;
            }, 4, 1);
            Check.Equal(42, result, "result");
            Check.Equal(3, calls, "attempts");
        }

        [Test]
        public static void DoesNotRetryOtherComErrors()
        {
            int calls = 0;
            bool threw = false;
            try
            {
                WpdRetry.RetryRead<int>(delegate
                {
                    calls++;
                    throw Marshal.GetExceptionForHR(unchecked((int)0x80004005));
                }, 4, 1);
            }
            catch (COMException) { threw = true; }
            Check.True(threw, "must surface non-retryable error");
            Check.Equal(1, calls, "no retry");
        }

        [Test]
        public static void DeleteWithReconcileAcceptsDeleteThenFail()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = "X";
            entry.Path = "Music\\x.mp3";
            fake.AddEntry(entry);
            fake.DeleteThenFail.Add("X");
            Check.True(WpdRetry.DeleteWithReconcile(fake, "X", "Music\\x.mp3"), "reconciled");
            Check.True(WpdLookup.Find(fake, "Music\\x.mp3") == null, "gone");
        }

        [Test]
        public static void DeleteWithReconcileRejectsStillPresent()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = "X";
            entry.Path = "Music\\x.mp3";
            fake.AddEntry(entry);
            fake.FailDeletes.Add("X");
            Check.True(!WpdRetry.DeleteWithReconcile(fake, "X", "Music\\x.mp3"), "still present");
        }

        [Test]
        public static void DeleteByIdWithReconcileAcceptsDeleteThenFail()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = "X";
            entry.Path = "Music\\x.mp3";
            fake.AddEntry(entry);
            fake.DeleteThenFail.Add("X");
            Check.True(WpdRetry.DeleteByIdWithReconcile(fake, "X"), "reconciled");
            Check.True(WpdLookup.Find(fake, "Music\\x.mp3") == null, "gone");
        }

        [Test]
        public static void DeleteByIdWithReconcileRejectsStillPresent()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = "X";
            entry.Path = "Music\\x.mp3";
            fake.AddEntry(entry);
            fake.FailDeletes.Add("X");
            Check.True(!WpdRetry.DeleteByIdWithReconcile(fake, "X"), "still present");
        }
    }
}
