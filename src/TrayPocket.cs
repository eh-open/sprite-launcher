using System;
using System.Drawing;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    // Keep native menu actions, keyboard navigation and notification-area placement.
    internal sealed class TrayPocket : ContextMenuStrip
    {
        private readonly Font labelFont = StudioTheme.Ui(10);
        private int corner = 11;

        internal TrayPocket()
        {
            ShowImageMargin = ShowCheckMargin = false;
            Font = labelFont;
            if (!SystemInformation.HighContrast)
            {
                BackColor = Color.White;
                ForeColor = Color.FromArgb(30, 32, 35);
                Renderer = new PlainRenderer();
            }
        }

        protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
        {
            float scale;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            int inset = (int)Math.Ceiling(8 * scale);
            corner = (int)Math.Ceiling(11 * scale);
            int width = (int)Math.Ceiling(140 * scale);
            Padding = new Padding(0, inset, 0, inset);
            int height = Padding.Vertical;
            foreach (ToolStripItem item in Items)
            {
                item.AutoSize = false;
                item.Size = new Size(width, item is ToolStripSeparator ? inset : (int)Math.Ceiling(30 * scale));
                item.Padding = new Padding((int)Math.Ceiling(19 * scale), 0, inset, 0);
                item.TextAlign = ContentAlignment.MiddleLeft;
                height += item.Height + item.Margin.Vertical;
            }
            AutoSize = false;
            Size = new Size(width, height);
            base.OnOpening(e);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width < 10 || Height < 10 || SystemInformation.HighContrast) return;
            using (var path = PocketRow.Round(ClientRectangle, Math.Max(1,corner)))
            {
                var old = Region; Region = new Region(path); if (old != null) old.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) labelFont.Dispose();
        }

        private sealed class PlainRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Color.White); }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(224, 229, 234)))
                    e.Graphics.DrawLine(pen, 0, e.Item.Height / 2, e.Item.Width, e.Item.Height / 2);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected) return;
                using (var brush = new SolidBrush(Color.FromArgb(236, 241, 246)))
                    e.Graphics.FillRectangle(brush, 0, 0, e.Item.Width, e.Item.Height);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                int left = e.Item.Padding.Left;
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont,
                    new Rectangle(left, 0, e.Item.Width - left - e.Item.Padding.Right, e.Item.Height),
                    e.Item.Enabled ? e.ToolStrip.ForeColor : SystemColors.GrayText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }
}
