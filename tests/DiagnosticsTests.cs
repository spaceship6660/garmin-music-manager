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
        public static void StoppedServiceIsIgnoredWhenWpdWorks()
        {
            FakeProbe probe = Green();
            probe.ServiceStatus = "Stopped";
            DiagnosticReport report = DiagnosticsService.Run(probe);
            Check.True(!report.HasFailure, "no failure");
            Check.True(!report.HasWarning, "no warning when WPD works");
            Check.Equal("连接正常。", report.Conclusion, "conclusion");
        }
    }
}
