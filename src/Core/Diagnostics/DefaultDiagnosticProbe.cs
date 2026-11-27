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
