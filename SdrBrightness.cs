using System;
using System.Runtime.InteropServices;

namespace SdrBrightnessApp
{
    public static class SdrBrightness
    {
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        private delegate bool MonitorEnumProc(
            IntPtr hMonitor,
            IntPtr hdcMonitor,
            IntPtr lprcMonitor,
            IntPtr dwData
        );

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(
            IntPtr hdc,
            IntPtr lprcClip,
            MonitorEnumProc lpfnEnum,
            IntPtr dwData
        );

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(
            IntPtr hwnd,
            uint dwFlags
        );

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddressByOrdinal(
            IntPtr hModule,
            IntPtr ordinal
        );

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int DwmpSDRToHDRBoostPtr(
            IntPtr monitor,
            double brightness
        );

        private static DwmpSDRToHDRBoostPtr GetDwmFunction()
        {
            IntPtr hModule = LoadLibrary("dwmapi.dll");

            if (hModule == IntPtr.Zero)
            {
                throw new InvalidOperationException("无法加载 dwmapi.dll。");
            }

            // 沿用前面 PowerShell 脚本使用的 DWM 私有接口序号。
            // 该接口没有微软公开文档，系统更新后可能变化。
            IntPtr proc = GetProcAddressByOrdinal(hModule, new IntPtr(171));

            if (proc == IntPtr.Zero)
            {
                throw new InvalidOperationException(
                    "无法找到 dwmapi.dll ordinal 171。当前 Windows 版本可能不支持此方式。"
                );
            }

            return Marshal.GetDelegateForFunctionPointer<DwmpSDRToHDRBoostPtr>(proc);
        }

        public static double PercentToBoost(double percent)
        {
            percent = Math.Clamp(percent, 0, 100);

            // 0%   -> 1.0
            // 50%  -> 3.5
            // 100% -> 6.0
            return 1.0 + percent / 20.0;
        }

        public static void SetForWindow(IntPtr hwnd, double percent)
        {
            double boost = PercentToBoost(percent);

            var func = GetDwmFunction();

            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

            if (monitor == IntPtr.Zero)
            {
                throw new InvalidOperationException("无法获取当前窗口所在显示器。");
            }

            int result = func(monitor, boost);

            if (result < 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }
        }

        public static void SetAllDisplays(double percent)
        {
            double boost = PercentToBoost(percent);

            var func = GetDwmFunction();

            bool ok = EnumDisplayMonitors(
                IntPtr.Zero,
                IntPtr.Zero,
                delegate (IntPtr hMonitor, IntPtr hdcMonitor, IntPtr lprcMonitor, IntPtr dwData)
                {
                    int result = func(hMonitor, boost);

                    if (result < 0)
                    {
                        Marshal.ThrowExceptionForHR(result);
                    }

                    return true;
                },
                IntPtr.Zero
            );

            if (!ok)
            {
                throw new InvalidOperationException("枚举显示器失败。");
            }
        }
    }
}