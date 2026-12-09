using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace QingRunEyeCare
{
    internal sealed class GammaOperationResult
    {
        internal bool Success;
        internal string Message;
        internal int DeviceCount;

        internal static GammaOperationResult Ok(string message, int deviceCount)
        {
            GammaOperationResult result = new GammaOperationResult();
            result.Success = true;
            result.Message = message;
            result.DeviceCount = deviceCount;
            return result;
        }

        internal static GammaOperationResult Fail(string message, int deviceCount)
        {
            GammaOperationResult result = new GammaOperationResult();
            result.Success = false;
            result.Message = message;
            result.DeviceCount = deviceCount;
            return result;
        }
    }

    internal sealed class GammaEngine
    {
        private Dictionary<string, ushort[]> _baseline =
            new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);

        internal bool IsActive { get; private set; }
        internal bool IsRecoveryPending { get; private set; }
        internal bool PendingRestoreRequired
        {
            get { return IsRecoveryPending || (!IsActive && RescueStore.Exists); }
        }
        internal string ActiveThemeName { get; private set; }
        internal int ActiveIntensity { get; private set; }
        internal int ActiveDeviceCount { get; private set; }

        internal GammaOperationResult Apply(ThemePreset preset, int intensity)
        {
            if (preset == null)
            {
                return GammaOperationResult.Fail("未选择配色。", 0);
            }

            if (IsRecoveryPending)
            {
                return GammaOperationResult.Fail(
                    "上一次恢复尚未完成。请先点击“恢复原色”，确认成功后再应用新配色。",
                    _baseline.Count);
            }

            if (!IsActive && RescueStore.Exists)
            {
                return GammaOperationResult.Fail(
                    "发现上次未完成的恢复记录。请先点击“恢复原色”或重新启动程序完成恢复。",
                    _baseline.Count);
            }

            List<MonitorInfo> monitors;
            try
            {
                monitors = NativeMethods.GetMonitors();
            }
            catch (Exception ex)
            {
                return GammaOperationResult.Fail(
                    "无法读取显示器信息，未进行任何更改：" + ex.Message,
                    0);
            }

            if (monitors.Count == 0)
            {
                return GammaOperationResult.Fail("没有检测到可用显示器，未进行任何更改。", 0);
            }

            Dictionary<string, ushort[]> workingBaseline = CloneBaseline(_baseline);
            if (!IsActive)
            {
                try
                {
                    workingBaseline = CaptureMonitors(monitors);
                }
                catch (Exception ex)
                {
                    return GammaOperationResult.Fail(
                        "无法读取全部显示器的原始色彩，未进行任何更改：" + ex.Message,
                        0);
                }
                if (workingBaseline.Count != monitors.Count)
                {
                    return GammaOperationResult.Fail(
                        "无法读取全部显示器的原始色彩，未进行任何更改。",
                        workingBaseline.Count);
                }
            }

            bool monitorSetChanged = IsActive && workingBaseline.Count != monitors.Count;
            foreach (MonitorInfo monitor in monitors)
            {
                if (monitorSetChanged || !workingBaseline.ContainsKey(monitor.DeviceName))
                {
                    if (IsActive)
                    {
                        bool restored = RestoreBaseline(workingBaseline);
                        if (restored)
                        {
                            if (RescueStore.Delete())
                            {
                                _baseline.Clear();
                                IsActive = false;
                                IsRecoveryPending = false;
                                return GammaOperationResult.Fail(
                                    "显示设备发生改变。已恢复原色，请重新应用配色。",
                                    workingBaseline.Count);
                            }

                            _baseline = workingBaseline;
                            IsActive = true;
                            IsRecoveryPending = true;
                            ActiveThemeName = "待清理";
                            ActiveIntensity = 0;
                            ActiveDeviceCount = workingBaseline.Count;
                            return GammaOperationResult.Fail(
                                "显示设备发生改变，原始色彩已恢复，但恢复记录无法删除。请点击“恢复原色”重试清理。",
                                workingBaseline.Count);
                        }
                        else
                        {
                            _baseline = workingBaseline;
                            IsActive = true;
                            IsRecoveryPending = true;
                            ActiveThemeName = "待恢复";
                            ActiveIntensity = 0;
                            ActiveDeviceCount = workingBaseline.Count;
                        }
                        return GammaOperationResult.Fail(
                            restored
                                ? "显示设备发生改变。已恢复原色，请重新应用配色。"
                                : "显示设备发生改变，且自动恢复未完成。恢复记录已保留，请点击“恢复原色”重试。",
                            workingBaseline.Count);
                    }
                    return GammaOperationResult.Fail(
                        "显示设备发生改变，未进行任何更改。请重新应用配色。",
                        workingBaseline.Count);
                }
            }

            try
            {
                if (!IsActive)
                {
                    RescueStore.Save(workingBaseline);
                }

                ushort[] target = BuildRamp(preset.GetMultipliers(intensity));
                int applied = ApplyToMonitors(monitors, target, true);
                if (applied != monitors.Count)
                {
                    bool restored = RestoreBaseline(workingBaseline);
                    if (restored)
                    {
                        if (RescueStore.Delete())
                        {
                            _baseline.Clear();
                            IsActive = false;
                            IsRecoveryPending = false;
                            return GammaOperationResult.Fail(
                                "部分显示器拒绝了色彩调节。已安全恢复原色。",
                                applied);
                        }

                        _baseline = workingBaseline;
                        IsActive = true;
                        IsRecoveryPending = true;
                        ActiveThemeName = "待清理";
                        ActiveIntensity = 0;
                        ActiveDeviceCount = workingBaseline.Count;
                        return GammaOperationResult.Fail(
                            "部分显示器拒绝了色彩调节，原始色彩已恢复，但恢复记录无法删除。请点击“恢复原色”重试清理。",
                            applied);
                    }
                    else
                    {
                        _baseline = workingBaseline;
                        IsActive = true;
                        IsRecoveryPending = true;
                        ActiveThemeName = preset.Name;
                        ActiveIntensity = 0;
                        ActiveDeviceCount = applied;
                    }
                    return GammaOperationResult.Fail(
                        "部分显示器拒绝了色彩调节，自动恢复未完成。恢复记录已保留，请点击“恢复原色”重试。",
                        applied);
                }

                _baseline = workingBaseline;
                IsActive = true;
                IsRecoveryPending = false;
                ActiveThemeName = preset.Name;
                ActiveIntensity = intensity;
                ActiveDeviceCount = monitors.Count;
                return GammaOperationResult.Ok(
                    string.Format("{0} 已应用到 {1} 台显示器。", preset.Name, monitors.Count),
                    monitors.Count);
            }
            catch (Exception ex)
            {
                bool restored = RestoreBaseline(workingBaseline);
                if (restored)
                {
                    if (RescueStore.Delete())
                    {
                        _baseline.Clear();
                        IsActive = false;
                        IsRecoveryPending = false;
                        return GammaOperationResult.Fail(
                            "色彩调节未完成，原始色彩已恢复：" + ex.Message,
                            workingBaseline.Count);
                    }

                    _baseline = workingBaseline;
                    IsActive = true;
                    IsRecoveryPending = true;
                    ActiveThemeName = "待清理";
                    ActiveIntensity = 0;
                    ActiveDeviceCount = workingBaseline.Count;
                    return GammaOperationResult.Fail(
                        "色彩调节未完成，原始色彩已恢复，但恢复记录无法删除。请点击“恢复原色”重试清理："
                            + ex.Message,
                        workingBaseline.Count);
                }
                else
                {
                    _baseline = workingBaseline;
                    IsActive = true;
                    IsRecoveryPending = true;
                    ActiveThemeName = preset.Name;
                    ActiveIntensity = 0;
                    ActiveDeviceCount = 0;
                }
                return GammaOperationResult.Fail(
                    ("色彩调节未完成，自动恢复未成功。恢复记录已保留，请点击“恢复原色”重试：")
                        + ex.Message,
                    workingBaseline.Count);
            }
        }

        internal GammaOperationResult Restore()
        {
            if (_baseline.Count == 0 && RescueStore.Exists)
            {
                try
                {
                    RescueSnapshot snapshot = RescueStore.Load();
                    _baseline = CloneBaseline(snapshot.Baselines);
                    IsActive = true;
                    IsRecoveryPending = true;
                    ActiveThemeName = "待恢复";
                    ActiveIntensity = 0;
                    ActiveDeviceCount = _baseline.Count;
                }
                catch (Exception ex)
                {
                    return GammaOperationResult.Fail(
                        "恢复记录无法读取，未更改显示色彩：" + ex.Message,
                        _baseline.Count);
                }
            }

            if (_baseline.Count == 0)
            {
                IsActive = false;
                IsRecoveryPending = false;
                return GammaOperationResult.Ok("当前没有需要恢复的色彩效果。", 0);
            }

            bool restored = RestoreBaseline(_baseline);
            if (restored)
            {
                if (!RescueStore.Delete())
                {
                    IsActive = true;
                    IsRecoveryPending = true;
                    ActiveThemeName = "待清理";
                    ActiveIntensity = 0;
                    ActiveDeviceCount = _baseline.Count;
                    return GammaOperationResult.Fail(
                        "原始色彩已恢复，但恢复记录无法删除。请关闭可能占用恢复文件的程序后再次点击“恢复原色”。",
                        _baseline.Count);
                }

                _baseline.Clear();
                IsActive = false;
                IsRecoveryPending = false;
                ActiveThemeName = null;
                ActiveIntensity = 0;
                ActiveDeviceCount = 0;
                return GammaOperationResult.Ok("已恢复显示器原始色彩。", 0);
            }

            IsActive = true;
            IsRecoveryPending = true;
            ActiveThemeName = "待恢复";
            ActiveIntensity = 0;
            ActiveDeviceCount = _baseline.Count;
            return GammaOperationResult.Fail(
                "部分显示器未能恢复。原始曲线和恢复记录均已保留，请再次点击“恢复原色”重试。",
                _baseline.Count);
        }

        internal static bool RecoverPreviousRun(out string message)
        {
            message = "";
            if (!RescueStore.Exists)
            {
                return false;
            }

            try
            {
                RescueSnapshot snapshot = RescueStore.Load();
                long currentBoot = RescueStore.CurrentBootMarker();
                long tolerance = TimeSpan.TicksPerMinute * 12L;
                bool sameBoot = Math.Abs(snapshot.BootMarker - currentBoot) <= tolerance;
                bool recent = snapshot.CreatedUtc > DateTime.UtcNow.AddDays(-2);
                if (!sameBoot && !recent)
                {
                    if (!RescueStore.Delete())
                    {
                        message = "上次开机遗留的恢复记录无法清理。请打开程序后点击“恢复原色”重试。";
                        return true;
                    }
                    message = "已清理上次开机遗留的恢复记录。";
                    return false;
                }

                GammaEngine engine = new GammaEngine();
                if (GammaEngine.RestoreBaseline(snapshot.Baselines))
                {
                    if (!RescueStore.Delete())
                    {
                        message = "上次运行的色彩已恢复，但恢复记录无法删除。请打开程序后点击“恢复原色”重试清理。";
                        return true;
                    }
                    message = "检测到上次程序异常结束，已自动恢复原始屏幕色彩。";
                    return true;
                }

                message = "检测到待恢复的屏幕色彩，但自动恢复未完全成功。请打开程序后点击恢复。";
                return false;
            }
            catch (Exception ex)
            {
                message = "恢复记录无法读取，屏幕色彩未做更改：" + ex.Message;
                return false;
            }
        }

        internal static bool RestoreFromRescue(out string message)
        {
            message = "";
            if (!RescueStore.Exists)
            {
                message = "当前没有需要恢复的屏幕色彩。";
                return true;
            }

            try
            {
                RescueSnapshot snapshot = RescueStore.Load();
                GammaEngine engine = new GammaEngine();
                bool success = GammaEngine.RestoreBaseline(snapshot.Baselines);
                if (success)
                {
                    if (!RescueStore.Delete())
                    {
                        message = "原始色彩已恢复，但恢复记录无法删除。请关闭可能占用恢复文件的程序后重试。";
                        return false;
                    }
                    message = "已从恢复记录还原屏幕色彩。";
                }
                else
                {
                    message = "部分显示器未能恢复，请重新登录 Windows 后再试。";
                }
                return success;
            }
            catch (Exception ex)
            {
                message = "恢复失败：" + ex.Message;
                return false;
            }
        }

        internal static string RunDiagnostic()
        {
            try
            {
                List<MonitorInfo> monitors = NativeMethods.GetMonitors();
                if (monitors.Count == 0)
                {
                    return "FAIL: no monitors";
                }

                int good = 0;
                foreach (MonitorInfo monitor in monitors)
                {
                    IntPtr dc = NativeMethods.CreateDC("DISPLAY", monitor.DeviceName, null, IntPtr.Zero);
                    if (dc == IntPtr.Zero)
                    {
                        continue;
                    }
                    try
                    {
                        ushort[] original = new ushort[RampValidation.Length];
                        if (!NativeMethods.GetDeviceGammaRamp(dc, original))
                        {
                            continue;
                        }
                        RampValidation.Validate(original);
                        if (!NativeMethods.SetDeviceGammaRamp(dc, original))
                        {
                            continue;
                        }
                        ushort[] readback = new ushort[RampValidation.Length];
                        if (!NativeMethods.GetDeviceGammaRamp(dc, readback)
                            || !RampsEquivalent(original, readback))
                        {
                            continue;
                        }
                        good++;
                    }
                    finally
                    {
                        NativeMethods.DeleteDC(dc);
                    }
                }

                return good == monitors.Count
                    ? string.Format("PASS: {0} display(s), gamma read/write verified without visual change.", good)
                    : string.Format("PARTIAL: {0}/{1} display(s) support gamma ramp.", good, monitors.Count);
            }
            catch (Exception ex)
            {
                return "FAIL: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        internal static string RunSelfTest()
        {
            StringBuilder report = new StringBuilder();
            GammaEngine engine = new GammaEngine();
            try
            {
                string diagnostic = RunDiagnostic();
                report.AppendLine(diagnostic);
                if (!diagnostic.StartsWith("PASS:", StringComparison.Ordinal))
                {
                    return report.ToString().TrimEnd();
                }

                if (RescueStore.Exists)
                {
                    string recoveryMessage;
                    RecoverPreviousRun(out recoveryMessage);
                    if (RescueStore.Exists)
                    {
                        report.AppendLine("FAIL: pending rescue data could not be restored.");
                        report.AppendLine(recoveryMessage);
                        return report.ToString().TrimEnd();
                    }
                }

                List<ThemePreset> presets = ThemePreset.BuiltIn();
                presets.Add(ThemePreset.DefaultCustom());

                int operations = 0;
                foreach (ThemePreset preset in presets)
                {
                    GammaOperationResult result = engine.Apply(preset, 60);
                    operations++;
                    if (!result.Success)
                    {
                        report.AppendLine("FAIL: initial apply " + preset.Id + ": " + result.Message);
                        return report.ToString().TrimEnd();
                    }
                }

                if (!engine.IsActive || !RescueStore.Exists)
                {
                    report.AppendLine("FAIL: active state or rescue data was not established.");
                    return report.ToString().TrimEnd();
                }

                for (int i = 0; i < 24; i++)
                {
                    ThemePreset preset = presets[i % presets.Count];
                    int intensity = 35 + (i * 7) % 46;
                    GammaOperationResult result = engine.Apply(preset, intensity);
                    operations++;
                    if (!result.Success)
                    {
                        report.AppendLine("FAIL: rapid update " + (i + 1) + ": " + result.Message);
                        return report.ToString().TrimEnd();
                    }
                }

                GammaOperationResult restore = engine.Restore();
                if (!restore.Success)
                {
                    report.AppendLine("FAIL: restore: " + restore.Message);
                    return report.ToString().TrimEnd();
                }

                if (engine.IsActive || engine.PendingRestoreRequired || RescueStore.Exists)
                {
                    report.AppendLine("FAIL: restore left active state or rescue data.");
                    return report.ToString().TrimEnd();
                }

                report.AppendLine(string.Format(
                    "PASS: {0} presets, {1} gamma updates, final restore and cleanup verified.",
                    presets.Count,
                    operations));
                return report.ToString().TrimEnd();
            }
            catch (Exception ex)
            {
                report.AppendLine("FAIL: " + ex.GetType().Name + ": " + ex.Message);
                return report.ToString().TrimEnd();
            }
            finally
            {
                try
                {
                    engine.Restore();
                }
                catch
                {
                }
            }
        }

        private static Dictionary<string, ushort[]> CaptureMonitors(List<MonitorInfo> monitors)
        {
            Dictionary<string, ushort[]> result =
                new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);

            foreach (MonitorInfo monitor in monitors)
            {
                IntPtr dc = NativeMethods.CreateDC("DISPLAY", monitor.DeviceName, null, IntPtr.Zero);
                if (dc == IntPtr.Zero)
                {
                    continue;
                }
                try
                {
                    ushort[] ramp = new ushort[RampValidation.Length];
                    if (NativeMethods.GetDeviceGammaRamp(dc, ramp))
                    {
                        RampValidation.Validate(ramp);
                        result[monitor.DeviceName] = ramp;
                    }
                }
                finally
                {
                    NativeMethods.DeleteDC(dc);
                }
            }
            return result;
        }

        private static int ApplyToMonitors(
            List<MonitorInfo> monitors,
            ushort[] ramp,
            bool verify)
        {
            int applied = 0;
            foreach (MonitorInfo monitor in monitors)
            {
                IntPtr dc = NativeMethods.CreateDC("DISPLAY", monitor.DeviceName, null, IntPtr.Zero);
                if (dc == IntPtr.Zero)
                {
                    continue;
                }

                bool success = false;
                try
                {
                    success = NativeMethods.SetDeviceGammaRamp(dc, ramp);
                    if (success && verify)
                    {
                        ushort[] readback = new ushort[RampValidation.Length];
                        if (!NativeMethods.GetDeviceGammaRamp(dc, readback))
                        {
                            success = false;
                        }
                        else
                        {
                            for (int channel = 0; channel < 3 && success; channel++)
                            {
                                int offset = channel * 256;
                                for (int sample = 0; sample < 256; sample += 32)
                                {
                                    int difference = Math.Abs(ramp[offset + sample] - readback[offset + sample]);
                                    if (difference > 257)
                                    {
                                        success = false;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                finally
                {
                    NativeMethods.DeleteDC(dc);
                }

                if (success)
                {
                    applied++;
                }
            }
            return applied;
        }

        private static bool RestoreBaseline(Dictionary<string, ushort[]> baseline)
        {
            if (baseline == null || baseline.Count == 0)
            {
                return true;
            }

            try
            {
                List<MonitorInfo> current = NativeMethods.GetMonitors();
                bool success = true;
                HashSet<string> matchedDevices =
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (MonitorInfo monitor in current)
                {
                    ushort[] original;
                    if (!baseline.TryGetValue(monitor.DeviceName, out original))
                    {
                        continue;
                    }

                    matchedDevices.Add(monitor.DeviceName);
                    IntPtr dc = NativeMethods.CreateDC("DISPLAY", monitor.DeviceName, null, IntPtr.Zero);
                    if (dc == IntPtr.Zero)
                    {
                        success = false;
                        continue;
                    }
                    try
                    {
                        if (!NativeMethods.SetDeviceGammaRamp(dc, original))
                        {
                            success = false;
                            continue;
                        }

                        ushort[] readback = new ushort[RampValidation.Length];
                        if (!NativeMethods.GetDeviceGammaRamp(dc, readback)
                            || !RampsEquivalent(original, readback))
                        {
                            success = false;
                        }
                    }
                    finally
                    {
                        NativeMethods.DeleteDC(dc);
                    }
                }

                foreach (string deviceName in baseline.Keys)
                {
                    if (!matchedDevices.Contains(deviceName))
                    {
                        success = false;
                    }
                }
                return success && matchedDevices.Count == baseline.Count;
            }
            catch
            {
                return false;
            }
        }

        private static bool RampsEquivalent(ushort[] expected, ushort[] actual)
        {
            if (expected == null || actual == null
                || expected.Length != RampValidation.Length
                || actual.Length != RampValidation.Length)
            {
                return false;
            }

            for (int channel = 0; channel < 3; channel++)
            {
                int offset = channel * 256;
                for (int sample = 0; sample < 256; sample += 32)
                {
                    int difference = Math.Abs(expected[offset + sample] - actual[offset + sample]);
                    if (difference > 257)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static ushort[] BuildRamp(double[] multipliers)
        {
            ushort[] ramp = new ushort[RampValidation.Length];
            for (int channel = 0; channel < 3; channel++)
            {
                int offset = channel * 256;
                double multiplier = multipliers[channel];
                for (int i = 0; i < 256; i++)
                {
                    int value = (int)Math.Round(i * 257.0 * multiplier);
                    ramp[offset + i] = (ushort)Math.Max(0, Math.Min(65535, value));
                }
            }
            RampValidation.Validate(ramp);
            return ramp;
        }

        private static Dictionary<string, ushort[]> CloneBaseline(Dictionary<string, ushort[]> source)
        {
            Dictionary<string, ushort[]> result =
                new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);
            if (source == null)
            {
                return result;
            }

            foreach (KeyValuePair<string, ushort[]> pair in source)
            {
                result[pair.Key] = (ushort[])pair.Value.Clone();
            }
            return result;
        }
    }
}
