using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SdrBrightnessApp
{
    public static class TrayIcon
    {
        private const int NIM_ADD = 0x00000000;
        private const int NIM_DELETE = 0x00000002;

        private const int NIF_MESSAGE = 0x00000001;
        private const int NIF_ICON = 0x00000002;
        private const int NIF_TIP = 0x00000004;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONDBLCLK = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

        private static NOTIFYICONDATA _nid;
        private static bool _created;

        public static event Action? OnDoubleClick;
        public static event Action? OnExitClicked;

        public static void Create(IntPtr hWnd, string iconPath, string tooltip = "SDR 亮度调节器")
        {
            if (_created) return;

            IntPtr hIcon = LoadPngAsIcon(iconPath);

            _nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = hWnd,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = 0x8000,
                hIcon = hIcon,
                szTip = tooltip
            };

            if (!Shell_NotifyIcon(NIM_ADD, ref _nid))
            {
                throw new InvalidOperationException("创建托盘图标失败。");
            }

            _created = true;
        }

        private static IntPtr LoadPngAsIcon(string path)
        {
            using var bitmap = new Bitmap(path);
            using var resized = new Bitmap(16, 16);

            using (var g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(bitmap, 0, 0, 16, 16);
            }

            return resized.GetHicon();
        }

        public static void HandleMessage(uint msg, IntPtr lParam)
        {
            if (!_created) return;

            if (msg == _nid.uCallbackMessage)
            {
                int mouseMsg = lParam.ToInt32() & 0xFFFF;

                if (mouseMsg == WM_LBUTTONDOWN)
                {
                    OnDoubleClick?.Invoke();
                }
                else if (mouseMsg == WM_RBUTTONUP)
                {
                    ShowContextMenu();
                }
            }
        }

        public static void Destroy()
        {
            if (!_created) return;

            Shell_NotifyIcon(NIM_DELETE, ref _nid);
            _created = false;
        }

        private static void ShowContextMenu()
        {
            IntPtr menu = CreatePopupMenu();

            AppendMenu(menu, 0, 1, "显示主窗口");
            AppendMenu(menu, 0x800, 0, null);
            AppendMenu(menu, 0, 2, "退出");

            POINT pt;
            GetCursorPos(out pt);

            SetForegroundWindow(_nid.hWnd);

            int cmd = TrackPopupMenu(
                menu,
                0x0100,
                pt.X,
                pt.Y,
                0,
                _nid.hWnd,
                IntPtr.Zero);

            DestroyMenu(menu);

            if (cmd == 1)
            {
                OnDoubleClick?.Invoke();
            }
            else if (cmd == 2)
            {
                OnExitClicked?.Invoke();
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, uint uIDNewItem, string? lpNewItem);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr hMenu);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }
    }
}
