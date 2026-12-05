using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    // A per-pixel alpha window: only our own tiny sprite is drawn, never the game window.
    internal sealed class PetForm : Form
    {
        private readonly Bitmap awake = ReadSprite("viewport"), sleepy = ReadSprite("blink");
        private readonly Timer animator = new Timer { Interval = 50 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly TrayPocket menu = new TrayPocket();
        private readonly JellyTip hint = new JellyTip();
        private readonly LauncherForm settings;
        private readonly BubbleMenu bubbles;
        private readonly Icon petIcon;
        private readonly Timer edgeTimer = new Timer { Interval = 100 };
        private enum DockEdge { None, Left, Top, Right, Bottom }
        private DockEdge dock;
        private bool tucked, moved;
        private long leftAt = -1, tappedAt = -2000, peekStarted;
        private float peekFrom;
        private const int PeekDuration = 280;
        private Point dragStart, dragOrigin;
        private bool dragging, settingsWasMinimized, exiting;

        public PetForm() : this(ProfileStore.DefaultPath) { }
        internal PetForm(string path)
        {
            Text = "泡泡星 · 游戏精灵";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(132, 132);
            var work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(work.Right - Width - 36, work.Bottom - Height - 34);
            settings = new LauncherForm(path) { HideOnClose = true };
            bubbles = new BubbleMenu(settings.QuickLaunch, settings.RequestGameClose, OpenSettings, HideToTray);
            settings.Minimized += delegate { settingsWasMinimized = true; HideToTray(); };
            settings.StatusChanged += delegate(string message) { bubbles.ShowTip(message); };
            petIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Icon = tray.Icon = petIcon ?? SystemIcons.Application;
            tray.Text = "泡泡星 · 游戏精灵";
            menu.Items.Add("叫出精灵", null, delegate { RestorePet(); });
            menu.Items.Add("游戏口袋", null, delegate { RestorePet(); OpenGames(); });
            menu.Items.Add("窗口设置", null, delegate { OpenSettings(); });
            menu.Items.Add("收起到托盘", null, delegate { HideToTray(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出泡泡星", null, delegate { Close(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                RestorePet();
                if (settingsWasMinimized || settings.Visible) OpenSettings();
            };
            tray.Visible = true;
            hint.SetToolTip(this, "右键打开游戏口袋 · 拖动换个位置");
            animator.Tick += delegate { RenderPet(); };
            edgeTimer.Tick += delegate { CheckDock(Cursor.Position, clock.ElapsedMilliseconds); };
            Shown += delegate { RenderPet(); SyncAnimation(); };
            VisibleChanged += delegate { SyncAnimation(); edgeTimer.Enabled = Visible && dock != DockEdge.None; };
            MouseDown += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                RevealEdge(); moved = false;
                dragStart = Cursor.Position; dragOrigin = Location; dragging = Capture = true;
            };
            MouseMove += delegate {
                if (!dragging || !Capture) return;
                Point p = Cursor.Position; var bounds = Screen.FromPoint(p).WorkingArea;
                if (!moved && Math.Abs(p.X-dragStart.X) < SystemInformation.DragSize.Width/2 && Math.Abs(p.Y-dragStart.Y) < SystemInformation.DragSize.Height/2) return;
                moved = true; dock = DockEdge.None; edgeTimer.Stop();
                Location = new Point(Clamp(dragOrigin.X + p.X - dragStart.X, bounds.Left, bounds.Right - Width),
                                     Clamp(dragOrigin.Y + p.Y - dragStart.Y, bounds.Top, bounds.Bottom - Height));
            };
            MouseUp += delegate(object sender, MouseEventArgs e) {
                bool tap = dragging && !moved;
                dragging = Capture = false;
                if (e.Button == MouseButtons.Left && moved) SnapToEdge(Screen.FromControl(this).WorkingArea);
                if (e.Button == MouseButtons.Left && tap) { tappedAt = clock.ElapsedMilliseconds; RenderPet(); }
                if (e.Button == MouseButtons.Right) OpenGames();
            };
            KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Apps || e.KeyCode == Keys.Enter || (e.KeyCode == Keys.F10 && e.Shift)) OpenGames();
                if (e.KeyCode == Keys.Escape) HideToTray();
            };
        }

        internal void SnapToEdge(Rectangle area)
        {
            int[] gaps = { Math.Abs(Left-area.Left), Math.Abs(Top-area.Top), Math.Abs(area.Right-Right), Math.Abs(area.Bottom-Bottom) };
            int nearest = 0; for (int i=1;i<gaps.Length;i++) if (gaps[i]<gaps[nearest]) nearest=i;
            dock = gaps[nearest] <= Width/9 ? (DockEdge)(nearest+1) : DockEdge.None;
            if (dock==DockEdge.Left) Left=area.Left; else if (dock==DockEdge.Right) Left=area.Right-Width;
            else if (dock==DockEdge.Top) Top=area.Top; else if (dock==DockEdge.Bottom) Top=area.Bottom-Height;
            leftAt = -1; edgeTimer.Enabled = Visible && dock != DockEdge.None;
        }
        // Only the drawing slides; the window stays on its monitor, even at a shared edge.
        internal Rectangle PeekArea
        {
            get
            {
                int w = Width * 3 / 5, h = Height * 3 / 5;
                if (dock == DockEdge.Left || dock == DockEdge.Right)
                    return new Rectangle(dock == DockEdge.Left ? 0 : Width - w, Height / 9, w, Height * 7 / 9);
                return new Rectangle(Width / 9, dock == DockEdge.Top ? 0 : Height - h, Width * 7 / 9, h);
            }
        }
        private static bool Motion { get { return SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast; } }
        private float PeekAmount(long now)
        {
            float target = tucked ? 1 : 0;
            if (!Motion) return target;
            float u = Math.Min(1, Math.Max(0, (now - peekStarted) / (float)PeekDuration));
            return peekFrom + (target - peekFrom) * u*u*(3 - 2*u);
        }
        private void SetPeek(bool value)
        {
            if (tucked == value) return;
            long now = clock.ElapsedMilliseconds;
            peekFrom = PeekAmount(now); peekStarted = now; tucked = value;
            SyncAnimation();
        }
        internal bool Tucked { get { return tucked; } }
        internal void CheckDock(Point cursor, long now)
        {
            if (dock==DockEdge.None || !Visible || dragging || bubbles.Visible) { leftAt=-1; return; }
            if (tucked) { if (PeekArea.Contains(PointToClient(cursor))) RevealEdge(); return; }
            if (Bounds.Contains(cursor)) { leftAt=-1; return; }
            if (leftAt < 0) leftAt=now;
            if (now-leftAt>=650) SetPeek(true);
        }
        private void RevealEdge() { leftAt=-1; SetPeek(false); }

        private static int Clamp(int n, int lo, int hi) { return Math.Max(lo, Math.Min(hi, n)); }
        private static Bitmap ReadSprite(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pet." + name))
            using (var original = new Bitmap(stream)) return new Bitmap(original);
        }
        private void SyncAnimation()
        {
            animator.Enabled = Visible && !exiting && Motion;
            if (Visible) RenderPet();
        }
        internal void OpenSettings()
        {
            bubbles.Hide();
            settingsWasMinimized = false;
            settings.RestoreFromTray();
            if (!settings.Visible) settings.Show();
            settings.Activate();
        }
        internal void OpenGames()
        {
            RevealEdge();
            if (bubbles.Visible) { bubbles.Hide(); return; }
            var area = Screen.FromControl(this).WorkingArea;
            int left = Left - bubbles.Width + 4;
            if (left < area.Left) left = Right - 4;
            bubbles.Location = new Point(Clamp(left, area.Left, area.Right - bubbles.Width),
                Clamp(Bottom - bubbles.Height, area.Top, area.Bottom - bubbles.Height));
            bubbles.Show(this);
            bubbles.Activate();
        }
        internal void HideToTray()
        {
            bubbles.Hide();
            if (settings.Visible) settings.Hide();
            animator.Stop(); edgeTimer.Stop(); Hide();
        }
        internal void RestorePet()
        {
            RevealEdge(); WindowState = FormWindowState.Normal; Show(); Activate(); RenderPet();
        }
        internal bool TrayPresent { get { return tray.Visible; } }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Visible && WindowState == FormWindowState.Minimized && bubbles != null) HideToTray();
        }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x80080; return cp; } // WS_EX_LAYERED
        }
        private void RenderPet()
        {
            if (!Visible || !IsHandleCreated || Width < 1 || Height < 1 || WindowState == FormWindowState.Minimized) return;
            double t = SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast ? clock.Elapsed.TotalSeconds : 0;
            using (var frame = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(frame))
                {
                    DrawPose(g, dock == DockEdge.None ? 0 : PeekAmount(clock.ElapsedMilliseconds), t);
                }
                IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bitmap = frame.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bitmap);
                try
                {
                    Point dest = Location, source = Point.Empty; Size size = Size;
                    var blend = new Blend { alpha = 255, format = 1 };
                    UpdateLayeredWindow(Handle, IntPtr.Zero, ref dest, ref size, dc, ref source, 0, ref blend, 2);
                }
                finally { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); }
            }
        }
        internal void DrawPose(Graphics g, float peek, double t)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float w = Width * .92f, h = Height * .92f;
            float dx = dock == DockEdge.Left ? -1 : dock == DockEdge.Right ? 1 : 0;
            float dy = dock == DockEdge.Top ? -1 : dock == DockEdge.Bottom ? 1 : 0;
            float sway = (float)Math.Sin(t * 1.8);
            float retreat = peek * (.415f + .012f * sway);
            g.TranslateTransform(Width * (.5f + dx * retreat), Height * (.5f + dy * retreat + .015f * sway));
            // Up top she leans over the ledge; at the sides she turns her eye towards the desktop.
            float lean = dock == DockEdge.Top ? 162 : dock == DockEdge.Bottom ? -10 : dx * -16;
            g.RotateTransform(lean * peek + sway * 3);
            if (dock == DockEdge.Left) g.ScaleTransform(-1, 1);
            g.ScaleTransform(1 + .012f * sway, 1 - .012f * sway);
            double tap = (clock.ElapsedMilliseconds - tappedAt) / 560.0;
            if (t > 0 && tap >= 0 && tap < 1) {
                float pulse = (float)(Math.Sin(tap * Math.PI * 3) * Math.Exp(-tap * 3));
                g.TranslateTransform(0, -Height * .07f * (float)Math.Sin(tap * Math.PI));
                g.ScaleTransform(1 + .17f * pulse, 1 - .15f * pulse);
            }
            g.DrawImage(t % 4.8 > 4.59 || (tap >= 0 && tap < .38) ? sleepy : awake, -w / 2, -h / 2, w, h);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend { public byte op, flags, alpha, format; }
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr dst, ref Point pt, ref Size size, IntPtr src, ref Point origin, int color, ref Blend blend, int flags);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        protected override void Dispose(bool disposing)
        {
            if (disposing && !exiting)
            {
                exiting = true; edgeTimer.Dispose(); animator.Dispose(); tray.Dispose(); menu.Dispose(); hint.Dispose();
                bubbles.Dispose(); settings.HideOnClose = false; settings.Close(); settings.Dispose();
                awake.Dispose(); sleepy.Dispose(); if (petIcon != null) petIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
