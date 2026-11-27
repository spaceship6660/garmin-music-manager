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

        public StorageProbeResult()
        {
            Message = "";
        }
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
