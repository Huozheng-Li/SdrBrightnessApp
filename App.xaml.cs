using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace SdrBrightnessApp
{
    public partial class App : Application
    {
        private Window? _window;
        private IntPtr _messageWnd;
        private const int WM_TRAYICON = 0x8000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr CreateWindowEx(
            uint dwExStyle, string? lpClassName, string? lpWindowName,
            uint dwStyle, int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private static WndProcDelegate? _wndProcDelegate;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            CreateMessageWindow();

            string iconPath = ExtractIconToTemp();
            TrayIcon.Create(_messageWnd, iconPath);

            TrayIcon.OnDoubleClick += ShowMainWindow;
            TrayIcon.OnExitClicked += ExitApp;
        }

        private static string ExtractIconToTemp()
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("SdrBrightnessApp.Assets.icon.png");

            if (stream == null)
            {
                throw new InvalidOperationException("未找到嵌入的图标资源。");
            }

            string tempPath = Path.Combine(Path.GetTempPath(), "SdrBrightnessApp_icon.png");

            using (var fs = File.Create(tempPath))
            {
                stream.CopyTo(fs);
            }

            return tempPath;
        }

        private void CreateMessageWindow()
        {
            _wndProcDelegate = WndProc;

            var wc = new WNDCLASS
            {
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                hInstance = GetModuleHandle(null),
                lpszClassName = "SdrBrightnessTrayMsg"
            };

            ushort atom = RegisterClass(ref wc);
            if (atom == 0)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != 1410) // ERROR_CLASS_ALREADY_EXISTS
                {
                    throw new InvalidOperationException($"RegisterClass 失败: {err}");
                }
            }

            _messageWnd = CreateWindowEx(
                0, "SdrBrightnessTrayMsg", null,
                0, 0, 0, 0, 0,
                new IntPtr(-3), // HWND_MESSAGE
                IntPtr.Zero,
                GetModuleHandle(null),
                IntPtr.Zero);

            if (_messageWnd == IntPtr.Zero)
            {
                throw new InvalidOperationException("创建消息窗口失败。");
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_TRAYICON)
            {
                TrayIcon.HandleMessage(msg, lParam);
                return IntPtr.Zero;
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void ShowMainWindow()
        {
            if (_window == null)
            {
                _window = new MainWindow();
            }

            _window.Activate();

            var hwnd = WindowNative.GetWindowHandle(_window);
            SetForegroundWindow(hwnd);
        }

        private void ExitApp()
        {
            TrayIcon.Destroy();

            if (_messageWnd != IntPtr.Zero)
            {
                DestroyWindow(_messageWnd);
                _messageWnd = IntPtr.Zero;
            }

            Exit();
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASS
        {
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string? lpszMenuName;
            public string? lpszClassName;
        }
    }
}
