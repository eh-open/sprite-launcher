using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    // One motion vocabulary for settings controls. Layout and hit targets never move.
    internal sealed class JellyInteraction
    {
        private readonly Control owner;
        private readonly Timer timer = new Timer { Interval = 16 };
        private readonly Stopwatch elapsed = new Stopwatch();
        private float start, current, target;
        private bool inside, down;
        internal float Amount { get { return current; } }
        internal bool Hot { get { return inside && owner.Enabled; } }
        internal JellyInteraction(Control owner)
        {
            this.owner = owner;
            owner.MouseEnter += delegate { inside = true; Update(); };
            owner.MouseLeave += delegate { inside = false; Update(); };
            owner.MouseDown += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Update(); } };
            owner.MouseUp += delegate { down = false; Update(); };
            owner.MouseCaptureChanged += delegate { if (!owner.Capture) { down = false; Update(); } };
            owner.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { down = true; Update(); } };
            owner.KeyUp += delegate { down = false; Update(); };
            owner.LostFocus += delegate { down = false; Update(); };
            owner.EnabledChanged += delegate { down = false; Update(); };
            owner.VisibleChanged += delegate { if (!owner.Visible) { timer.Stop(); inside = down = false; current = target = 0; } };
            owner.Disposed += delegate { timer.Dispose(); };
            timer.Tick += delegate {
                double t = Math.Min(1, elapsed.Elapsed.TotalMilliseconds / (target < 0 ? 75.0 : 165.0));
                double u = t - 1;
                double ease = target < 0 ? 1-u*u : 1 + u*u*(2.4*u + 1.4);
                current = start + (target-start)*(float)ease;
                if (t >= 1) { current = target; timer.Stop(); }
                owner.Invalidate();
            };
        }
        private void Update()
        {
            float next = !owner.Enabled ? 0 : down ? -1 : inside ? 1 : 0;
            if (next == target) return;
            start = current; target = next;
            if (StudioTheme.HighContrast || !SystemInformation.IsMenuAnimationEnabled || !owner.Visible) {
                current = target; timer.Stop();
            } else { elapsed.Restart(); timer.Start(); }
            owner.Invalidate();
        }
        internal Rectangle Surface(Rectangle r, float dpi)
        {
            r.Inflate(-2,-3);
            int offset = (int)Math.Round(-current * 1.6f * dpi / 96f);
            r.Offset(0, offset);
            if (current < 0) r.Inflate(-(int)Math.Round(-current * 2 * dpi / 96f),0);
            return r;
        }
    }
}
