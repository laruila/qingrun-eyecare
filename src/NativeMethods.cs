using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace QingRunEyeCare
{
    internal sealed class MonitorInfo
    {
        public string DeviceName;
        public bool IsPrimary;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    internal static class NativeMethods
    {
        internal const int WmHotKey = 0x0312;
        internal const int WmShowExisting = 0x8000 + 42;
        internal const int WmRestoreRequested = 0x8000 + 43;
        private const string MainWindowTitle = "清润护眼";
        internal const uint ModAlt = 0x0001;
        internal const uint ModControl = 0x0002;
        internal const uint ModShift = 0x0004;
        internal const uint ModNoRepeat = 0x4000;

        internal delegate bool MonitorEnumProc(
            IntPtr monitor,
            IntPtr displayDc,
            IntPtr monitorRect,
            IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfoEx
        {
            internal int Size;
            internal Rect Monitor;
            internal Rect Work;
            internal uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            internal string DeviceName;
        }

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(
            IntPtr displayDc,
            IntPtr clipRect,
            MonitorEnumProc callback,
            IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateDCW")]
        internal static extern IntPtr CreateDC(
            string driver,
            string device,
            string port,
            IntPtr initData);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        internal static extern bool GetDeviceGammaRamp(
            IntPtr dc,
            [Out] ushort[] ramp);

        [DllImport("gdi32.dll")]
        internal static extern bool SetDeviceGammaRamp(
            IntPtr dc,
            [In] ushort[] ramp);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr window,
            uint message,
            IntPtr wParam,
            IntPtr lParam,
            uint flags,
            uint timeoutMilliseconds,
            out IntPtr result);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(
            IntPtr window,
            int id,
            uint modifiers,
            uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        internal static extern bool DestroyIcon(IntPtr icon);

        [DllImport("kernel32.dll")]
        internal static extern ulong GetTickCount64();

        internal static List<MonitorInfo> GetMonitors()
        {
            List<MonitorInfo> monitors = new List<MonitorInfo>();
            MonitorEnumProc callback = delegate(IntPtr monitor, IntPtr displayDc, IntPtr monitorRect, IntPtr data)
            {
                MonitorInfoEx info = new MonitorInfoEx();
                info.Size = Marshal.SizeOf(typeof(MonitorInfoEx));
                if (!GetMonitorInfo(monitor, ref info))
                {
                    return true;
                }

                MonitorInfo item = new MonitorInfo();
                item.DeviceName = info.DeviceName;
                item.IsPrimary = (info.Flags & 1) != 0;
                item.Left = info.Monitor.Left;
                item.Top = info.Monitor.Top;
                item.Right = info.Monitor.Right;
                item.Bottom = info.Monitor.Bottom;
                monitors.Add(item);
                return true;
            };

            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法枚举显示器。");
            }

            return monitors;
        }

        internal static bool NotifyExistingInstance()
        {
            bool restored;
            return NotifyMainWindow(WmShowExisting, out restored);
        }

        internal static bool NotifyRestoreRequested(out bool restored)
        {
            return NotifyMainWindow(WmRestoreRequested, out restored);
        }

        private static bool NotifyMainWindow(int message, out bool restored)
        {
            restored = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                IntPtr window = FindWindow(null, MainWindowTitle);
                if (window != IntPtr.Zero)
                {
                    IntPtr result;
                    const uint abortIfHung = 0x0002;
                    const uint block = 0x0001;
                    bool delivered = SendMessageTimeout(
                        window,
                        (uint)message,
                        IntPtr.Zero,
                        IntPtr.Zero,
                        abortIfHung | block,
                        8000,
                        out result) != IntPtr.Zero;
                    restored = delivered && result != IntPtr.Zero;
                    return delivered;
                }
                Thread.Sleep(100);
            }
            return false;
        }
    }
}
