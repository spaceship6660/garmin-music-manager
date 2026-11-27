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

            IList<WpdDeviceInfo> wpd = probe.FindWpdDevices();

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
                else if (wpd.Count > 0)
                {
                    check.Status = DiagnosticStatus.Pass;
                    check.Message = "状态：" + service.Status + "（按需启动；WPD 可用）";
                }
                else
                {
                    check.Status = DiagnosticStatus.Warn;
                    check.Message = "状态：" + service.Status;
                    check.Fix = "如连接异常，以管理员身份启动该服务后重试。";
                }
                report.Checks.Add(check);
            }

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
