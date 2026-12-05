using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    // Same soft outline, candy fill and inset shine as the pocket, without losing native keyboard input.
    internal static class JellyPaint
    {
        internal static void Capsule(Graphics g, Rectangle box, Color color, bool active)
        {
            if (box.Width < 4 || box.Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = PocketRow.Round(box, box.Height / 2))
            using (var fill = new LinearGradientBrush(box, ControlPaint.LightLight(color), color, 90f))
            using (var line = new Pen(active ? StudioTheme.Accent : Color.FromArgb((color.R*3+StudioTheme.Muted.R)/4,
                (color.G*3+StudioTheme.Muted.G)/4, (color.B*3+StudioTheme.Muted.B)/4), active ? 2 : 1))
            { g.FillPath(fill, shape); g.DrawPath(line, shape); }
        }
    }
    internal sealed class CandyButton : Button
    {
        internal Color Flavor = Color.FromArgb(213,235,250);
        private readonly JellyInteraction motion;
        internal CandyButton() { DoubleBuffered = true; motion = new JellyInteraction(this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (StudioTheme.HighContrast) { base.OnPaint(e); return; }
            e.Graphics.Clear(Parent.BackColor);
            var r = motion.Surface(ClientRectangle, e.Graphics.DpiX);
            JellyPaint.Capsule(e.Graphics, r, Enabled ? Flavor : Color.Gainsboro, Focused || motion.Hot);
            TextRenderer.DrawText(e.Graphics,Text,Font,r,Enabled ? StudioTheme.Text : SystemColors.GrayText,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
    internal sealed class CandyChoice : RadioButton
    {
        internal Color Flavor;
        private readonly JellyInteraction motion;
        internal CandyChoice() { DoubleBuffered = true; motion = new JellyInteraction(this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (StudioTheme.HighContrast) { base.OnPaint(e); return; }
            e.Graphics.Clear(Parent.BackColor);
            var r = motion.Surface(ClientRectangle, e.Graphics.DpiX);
            JellyPaint.Capsule(e.Graphics,r,Checked ? Flavor : ControlPaint.Light(Flavor,.65f),Checked || Focused || motion.Hot);
            r.Inflate(-10,0);
            TextRenderer.DrawText(e.Graphics,Text,Font,r,Enabled ? StudioTheme.Text : SystemColors.GrayText,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
    }
}
