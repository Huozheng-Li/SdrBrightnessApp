using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using System;
using System.Runtime.InteropServices;

namespace SdrBrightnessApp
{
    public sealed partial class MainWindow : Window
    {
        private readonly DispatcherQueueTimer _applyTimer;
        private bool _isLoaded;
        private IntPtr _oldWndProc;

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private WndProcDelegate? _wndProc;

        private const int GWL_WNDPROC = -4;
        private const uint WM_CLOSE = 0x0010;
        private const uint WM_SYSCOMMAND = 0x0112;
        private const uint SC_CLOSE = 0xF060;
        private const int SW_HIDE = 0;
        private const int SWP_NOSIZE = 0x0001;
        private const int SWP_NOZORDER = 0x0004;
        private const int SWP_SHOWWINDOW = 0x0040;
        private const uint ABM_GETTASKBARPOS = 0x00000005;
        private const uint ABE_BOTTOM = 3;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("shell32.dll")]
        private static extern uint SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public int lParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public MainWindow()
        {
            InitializeComponent();

            HideTitleBar();

            _applyTimer = DispatcherQueue.CreateTimer();
            _applyTimer.Interval = TimeSpan.FromMilliseconds(250);
            _applyTimer.Tick += ApplyTimer_Tick;

            _isLoaded = true;
            UpdateValueText();

            SubclassWindow();
            ResizeWindow(300, 200);
            PositionNearTray();
        }

        private void ResizeWindow(int width, int height)
        {
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, height, 0x0002 | SWP_NOZORDER | SWP_SHOWWINDOW);
        }

        private void PositionNearTray()
        {
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

            int screenWidth = GetSystemMetrics(0);
            int screenHeight = GetSystemMetrics(1);
            int windowWidth = 300;
            int windowHeight = 200;

            var abd = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
            SHAppBarMessage(ABM_GETTASKBARPOS, ref abd);

            int x, y;

            if (abd.uEdge == ABE_BOTTOM)
            {
                int taskbarHeight = abd.rc.Bottom - abd.rc.Top;
                y = screenHeight - taskbarHeight - windowHeight - 8;
                x = screenWidth - windowWidth - 16;
            }
            else
            {
                y = screenHeight - windowHeight - 8;
                x = screenWidth - windowWidth - 16;
            }

            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_SHOWWINDOW);
        }

        private void HideTitleBar()
        {
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);

            appWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        }

        private void SubclassWindow()
        {
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

            _wndProc = WndProc;
            IntPtr newProc = Marshal.GetFunctionPointerForDelegate(_wndProc);

            _oldWndProc = SetWindowLongPtr(hwnd, (int)GWL_WNDPROC, newProc);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_CLOSE)
            {
                ShowWindow(hWnd, SW_HIDE);
                return IntPtr.Zero;
            }

            if (msg == WM_SYSCOMMAND && (wParam.ToInt64() & 0xFFF0) == SC_CLOSE)
            {
                ShowWindow(hWnd, SW_HIDE);
                return IntPtr.Zero;
            }

            return CallWindowProc(_oldWndProc, hWnd, msg, wParam, lParam);
        }

        private void BrightnessSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (!_isLoaded)
            {
                return;
            }

            UpdateValueText();

            _applyTimer.Stop();
            _applyTimer.Start();
        }

        private void ApplyTimer_Tick(DispatcherQueueTimer sender, object args)
        {
            _applyTimer.Stop();
            ApplyBrightness();
        }

        private void ApplyButton_Click(object sender, RoutedEventArgs e)
        {
            _applyTimer.Stop();
            ApplyBrightness();
        }

        private void DefaultButton_Click(object sender, RoutedEventArgs e)
        {
            BrightnessSlider.Value = 50;
            _applyTimer.Stop();
            ApplyBrightness();
        }

        private void UpdateValueText()
        {
            int percent = (int)Math.Round(BrightnessSlider.Value);
            double boost = SdrBrightness.PercentToBoost(percent);
            ValueText.Text = $"{percent}%  /  boost {boost:0.0}";
        }

        private void ApplyBrightness()
        {
            try
            {
                int percent = (int)Math.Round(BrightnessSlider.Value);

                if (AllDisplaysCheckBox.IsChecked == true)
                {
                    SdrBrightness.SetAllDisplays(percent);
                }
                else
                {
                    IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                    SdrBrightness.SetForWindow(hwnd, percent);
                }

                UpdateValueText();
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private async void ShowError(string message)
        {
            ContentDialog dialog = new ContentDialog
            {
                Title = "设置失败",
                Content = message,
                CloseButtonText = "确定",
                XamlRoot = this.Content.XamlRoot
            };

            await dialog.ShowAsync();
        }
    }
}
