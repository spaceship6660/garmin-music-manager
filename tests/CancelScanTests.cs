using System;
using System.Threading;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Scan;

namespace GarminMusicManager.Tests
{
    // 取消语义：取消必须真正打断扫描（抛 OperationCanceledException），
    // 而不是只让界面放弃等待、留下一个仍占用设备的后台线程。
    public static class CancelScanTests
    {
        [Test]
        public static void CancelledTokenAbortsScan()
        {
            FakeWpdSession fake = new FakeWpdSession();
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            CancellationTokenSource cts = new CancellationTokenSource();
            cts.Cancel();
            bool thrown = false;
            try
            {
                DeviceScanner.Scan(fake, paths, null, cts.Token);
            }
            catch (OperationCanceledException)
            {
                thrown = true;
            }
            Check.True(thrown, "cancelled scan throws OperationCanceledException");
        }

        [Test]
        public static void CancelledEnumerationIsRejectedBeforeReadingObjects()
        {
            FakeWpdSession fake = new FakeWpdSession();
            CancellationTokenSource cts = new CancellationTokenSource();
            cts.Cancel();
            bool thrown = false;
            try
            {
                fake.EnumerateAll(null, cts.Token);
            }
            catch (OperationCanceledException)
            {
                thrown = true;
            }
            Check.True(thrown, "cancelled enumeration throws");
            // 取消必须在真正遍历前生效，不能先把设备对象读一遍再报取消。
            Check.Equal(0, fake.EnumerateCalls, "no enumeration performed");
        }

        [Test]
        public static void LiveTokenCompletesScan()
        {
            FakeWpdSession fake = new FakeWpdSession();
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            ScanReport report = DeviceScanner.Scan(fake, paths, null, CancellationToken.None);
            Check.True(report != null, "scan with live token completes");
        }
    }
}
