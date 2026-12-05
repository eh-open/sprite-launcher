using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    internal static class StudioTheme
    {
        public static readonly bool HighContrast = SystemInformation.HighContrast;
        public static readonly Color Canvas = Pick(248, 252, 255, SystemColors.Window);
        public static readonly Color Rail = Pick(225, 243, 255, SystemColors.Window);
        public static readonly Color Panel = Pick(230, 246, 255, SystemColors.Window);
        public static readonly Color Field = Pick(255, 255, 255, SystemColors.Window);
        public static readonly Color Edge = Pick(142, 182, 208, SystemColors.WindowText);
        public static readonly Color Muted = Pick(65, 95, 119, SystemColors.WindowText);
        public static readonly Color Text = Pick(33, 62, 88, SystemColors.WindowText);
        public static readonly Color Accent = Pick(27, 105, 154, SystemColors.Highlight);
        public static readonly Color OnAccent = Pick(249, 254, 255, SystemColors.HighlightText);
        public static readonly Color Selected = Pick(197, 231, 252, SystemColors.Highlight);
        public static readonly Color OnSelected = HighContrast ? SystemColors.HighlightText : Accent;
        public static readonly Color Error = Pick(160, 52, 68, SystemColors.WindowText);

        private static Color Pick(int r, int g, int b, Color fallback)
        {
            return HighContrast ? fallback : Color.FromArgb(r, g, b);
        }

        public static Font Ui(float size, bool bold = false)
        {
            return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        public static Font Mono(float size, bool bold = false)
        {
            return new Font("Consolas", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    internal sealed class ViewportPreview : Control
    {
        private Size target = new Size(2520, 1080);
        private double displayedRatio = 2520.0 / 1080;
        private readonly Timer motion = new Timer { Interval = 16 };

        public ViewportPreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = StudioTheme.Field;
            Font = StudioTheme.Mono(9);
            TabStop = false;
            motion.Tick += delegate {
                double ratio = (double)target.Width / target.Height;
                if (Math.Abs(displayedRatio - ratio) < 0.015)
                {
                    displayedRatio = ratio;
                    motion.Stop();
                }
                else displayedRatio += (ratio - displayedRatio) * 0.32;
                Invalidate();
            };
        }

        public void SetSize(Size size)
        {
            target = size;
            AccessibleName = string.Format("窗口比例示意：{0} × {1} 像素", size.Width, size.Height);
            if (!StudioTheme.HighContrast && SystemInformation.IsMenuAnimationEnabled && Visible && IsHandleCreated)
                motion.Start();
            else
            {
                motion.Stop();
                displayedRatio = (double)size.Width / size.Height;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 76 || Height < 58) return;
            var g = e.Graphics;
            var scale = g.DpiX / 96f;
            int inset = (int)(13 * scale);
            int availableWidth = Math.Max(1, Width - inset * 2);
            int availableHeight = Math.Max(1, Height - inset * 2 - Font.Height / 2);
            int w = (int)Math.Max(1, Math.Min(availableWidth, availableHeight * displayedRatio));
            int h = (int)Math.Max(1, Math.Min(availableHeight, availableWidth / displayedRatio));
            var box = new Rectangle((Width - w) / 2, (Height - h - Font.Height / 2) / 2, w, h);
            using (var grid = new Pen(StudioTheme.Edge))
            using (var fill = new SolidBrush(StudioTheme.Selected))
            using (var outline = new Pen(StudioTheme.Accent))
            {
                var step = Math.Max(8, (int)(16 * scale));
                if (!StudioTheme.HighContrast)
                {
                    grid.DashStyle = DashStyle.Dot;
                    for (int x = Width / 2 % step; x < Width; x += step) g.DrawLine(grid, x, 0, x, Height);
                    for (int y = Height / 2 % step; y < Height; y += step) g.DrawLine(grid, 0, y, Width, y);
                }
                g.FillRectangle(fill, box);
                g.DrawRectangle(outline, box);
                if (w > 36 && h > 28)
                {
                    var cx = box.Left + box.Width / 2;
                    var cy = box.Top + box.Height / 2;
                    g.DrawLine(outline, cx - 5 * scale, cy, cx + 5 * scale, cy);
                    g.DrawLine(outline, cx, cy - 5 * scale, cx, cy + 5 * scale);
                }
            }
            using (var brush = new SolidBrush(StudioTheme.Muted))
            using (var align = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString("PX", Font, brush, new PointF(Width - inset / 2, Height - Font.Height - 2), align);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) motion.Dispose();
            base.Dispose(disposing);
        }
    }
}
