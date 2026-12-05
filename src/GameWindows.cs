using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    internal static class GameWindows
    {
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpNoOwnerZOrder = 0x0200;
        private const uint SwpAsyncWindowPos = 0x4000;
        private const uint GwOwner = 4;

        public static async Task<string> ApplyDuringStartup(Process process, Size target, Action<string> report,
            CancellationToken token, TimeSpan findTimeout, TimeSpan watchAfterMatch)
        {
            var clock = Stopwatch.StartNew();
            TimeSpan? watchUntil = null;
            IntPtr lastWindow = IntPtr.Zero;
            Size actual = Size.Empty;
            int lastError = 0;
            string lastReport = null;

            // Bounded polling: listen for startup resets, not later user-initiated resizing.
            while (!process.HasExited)
            {
                token.ThrowIfCancellationRequested();
                var window = FindVisibleWindow(process.Id);
                actual = Size.Empty;
                if (window != lastWindow)
                {
                    lastWindow = window;
                    lastError = 0;
                }

                string status;
                if (window == IntPtr.Zero)
                    status = "等待游戏窗口出现…";
                else if (IsZoomed(window))
                    status = "游戏窗口已最大化，请还原为普通窗口。";
                else if (!TryGetClientSize(window, out actual))
                    status = "等待游戏窗口可用…";
                else if (actual == target)
                {
                    if (!watchUntil.HasValue) watchUntil = clock.Elapsed + watchAfterMatch;
                    status = string.Format("窗口已到 {0} × {1}，正在检查启动时是否重置…", target.Width, target.Height);
                }
                else
                {
                    lastError = Resize(window, target, actual);
                    status = string.Format("正在调整窗口：当前 {0} × {1}，目标 {2} × {3}…",
                        actual.Width, actual.Height, target.Width, target.Height);
                }

                if (clock.Elapsed >= (watchUntil ?? findTimeout)) break;
                if (status != lastReport)
                {
                    lastReport = status;
                    report(status);
                }
                await Task.Delay(500, token);
            }

            if (process.HasExited)
                return "启动的进程已退出。若游戏由另一个启动器打开，请选择真正的游戏 EXE。";
            if (actual == target)
                return string.Format("已确认游戏窗口客户区：{0} × {1} 像素。", actual.Width, actual.Height);
            if (lastError == 5)
                return "Windows 拒绝调整游戏窗口。工具不会提升权限或绕过限制。";
            if (lastWindow == IntPtr.Zero)
                return "没有找到此次启动进程的游戏窗口。请确认选择的是游戏 EXE，不是官方启动器。";
            if (actual.IsEmpty)
                return "未能验证游戏窗口尺寸。请确保游戏没有最小化或最大化，再用窗口模式启动。";
            return string.Format("未达到目标：Win32 测得窗口客户区为 {0} × {1} 像素。请检查游戏是否处于窗口模式。",
                actual.Width, actual.Height);
        }

        internal static IntPtr FindVisibleWindow(int processId)
        {
            IntPtr best = IntPtr.Zero;
            long largestArea = 0;
            EnumWindows(delegate(IntPtr window, IntPtr unused)
            {
                uint ownerProcess;
                GetWindowThreadProcessId(window, out ownerProcess);
                if (ownerProcess != processId || !IsWindowVisible(window) || IsIconic(window) ||
                    GetWindow(window, GwOwner) != IntPtr.Zero)
                    return true;

                Size client;
                if (!TryGetClientSize(window, out client) || client.Width < Profile.MinWidth || client.Height < Profile.MinHeight)
                    return true;
                long area = (long)client.Width * client.Height;
                if (area > largestArea)
                {
                    best = window;
                    largestArea = area;
                }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        internal static bool TryGetClientSize(IntPtr window, out Size client)
        {
            Rect rect;
            bool ok = GetClientRect(window, out rect);
            client = ok ? new Size(rect.Right - rect.Left, rect.Bottom - rect.Top) : Size.Empty;
            return ok;
        }

        private static int Resize(IntPtr window, Size target, Size actual)
        {
            Rect outer;
            if (!GetWindowRect(window, out outer)) return Marshal.GetLastWin32Error();

            // GetWindowRect and GetClientRect use pixels with our per-monitor DPI manifest.
            int width = target.Width + Math.Max(0, (outer.Right - outer.Left) - actual.Width);
            int height = target.Height + Math.Max(0, (outer.Bottom - outer.Top) - actual.Height);
            Rectangle work = Screen.FromHandle(window).WorkingArea;
            int x = work.Left + Math.Max(0, (work.Width - width) / 2);
            int y = work.Top + Math.Max(0, (work.Height - height) / 2);

            return SetWindowPos(window, IntPtr.Zero, x, y, width, height,
                SwpNoZOrder | SwpNoActivate | SwpNoOwnerZOrder | SwpAsyncWindowPos) ? 0 : Marshal.GetLastWin32Error();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }
        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr unused);
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr unused);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetClientRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }
}
