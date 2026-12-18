using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace IWinClip
{
    /// <summary>DWM effects (Mica, dark title bar, rounded corners) and window placement in physical pixels.</summary>
    static class NativeWin
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        public const int CornerRound = 2, CornerRoundSmall = 3;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const uint SWP_NOSIZE = 0x1, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

        [StructLayout(LayoutKind.Sequential)] struct Margins { public int L, R, T, B; }
        [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("dwmapi")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins m);
        [DllImport("user32")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out Rect r);
        [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr hwnd);

        /// <summary>Mica needs Windows 11 22H2 (build 22621).</summary>
        public static bool MicaSupported => Environment.OSVersion.Version.Build >= 22621;
        public static bool RoundCornersSupported => Environment.OSVersion.Version.Build >= 22000;

        static void Set(IntPtr hwnd, int attr, int value) => DwmSetWindowAttribute(hwnd, attr, ref value, sizeof(int));

        public static IntPtr Handle(Window w) => new WindowInteropHelper(w).EnsureHandle();

        public static void SetDarkFrame(Window w, bool dark) => Set(Handle(w), DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);

        public static void SetCorners(Window w, int pref)
        {
            if (RoundCornersSupported) Set(Handle(w), DWMWA_WINDOW_CORNER_PREFERENCE, pref);
        }

        /// <summary>Glass backdrop under the whole window. Returns false where it isn't available.</summary>
        public static bool TryMica(Window w)
        {
            if (!MicaSupported) return false;
            IntPtr h = Handle(w);
            var src = HwndSource.FromHwnd(h);
            if (src?.CompositionTarget != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
            var m = new Margins { L = -1, R = -1, T = -1, B = -1 };
            DwmExtendFrameIntoClientArea(h, ref m);
            Set(h, DWMWA_SYSTEMBACKDROP_TYPE, 2); // 2 = Mica
            return true;
        }

        /// <summary>Hides the system caption buttons that the glass frame would otherwise draw.</summary>
        public static void HideSystemButtons(Window w)
        {
            const int GWL_STYLE = -16, WS_SYSMENU = 0x80000, WS_MINIMIZEBOX = 0x20000, WS_MAXIMIZEBOX = 0x10000;
            IntPtr h = Handle(w);
            SetWindowLong(h, GWL_STYLE, GetWindowLong(h, GWL_STYLE) & ~(WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX));
        }

        /// <summary>Never steals focus (toast) and stays out of Alt+Tab.</summary>
        public static void MakeNoActivate(Window w)
        {
            IntPtr h = Handle(w);
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        }

        public static void MakeToolWindow(Window w)
        {
            IntPtr h = Handle(w);
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
        }

        public static System.Drawing.Size PixelSize(Window w)
        {
            GetWindowRect(Handle(w), out var r);
            return new System.Drawing.Size(r.Right - r.Left, r.Bottom - r.Top);
        }

        /// <summary>Move in physical pixels: avoids DIP/pixel mix-ups across monitors with different scaling.</summary>
        public static void MoveTo(Window w, int x, int y) =>
            SetWindowPos(Handle(w), IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}
