using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    internal class JellyField : Panel
    {
        internal JellyField(Control editor)
        {
            DoubleBuffered = true;
            BackColor = StudioTheme.Field;
            Controls.Add(editor);
            editor.GotFocus += delegate { Invalidate(); };
            editor.LostFocus += delegate { Invalidate(); };
            editor.MouseEnter += delegate { Invalidate(); };
            editor.MouseLeave += delegate { Invalidate(); };
            MouseEnter += delegate { Invalidate(); }; MouseLeave += delegate { Invalidate(); };
            Click += delegate { editor.Focus(); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.Clear(Parent.BackColor);
            Rectangle r=ClientRectangle; r.Inflate(-2,-2);
            if (r.Width<4 || r.Height<4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool hover = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            using(var path=PocketRow.Round(r, Math.Min(13,r.Height/2)))
            using(var fill=new SolidBrush(Enabled ? StudioTheme.Field : SystemColors.Control))
            using(var pen=new Pen(ContainsFocus || hover ? StudioTheme.Accent : StudioTheme.Edge,ContainsFocus ? 2 : 1))
            { g.FillPath(fill,path); g.DrawPath(pen,path); }
        }
    }

    // NumericUpDown has a font-defined native height even if Dock.Fill is requested.
    // Center that actual height instead of positioning it with a fixed top padding.
    internal sealed class NumberFieldPanel : JellyField
    {
        private readonly NumericUpDown number;
        internal NumberFieldPanel(NumericUpDown editor) : base(editor)
        {
            number = editor;
            number.Dock = DockStyle.None;
            Padding = new Padding(9, 0, 8, 0);
            number.FontChanged += delegate { PerformLayout(); };
            PerformLayout();
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (number == null) return;
            var space = DisplayRectangle;
            number.SetBounds(space.Left, space.Top + Math.Max(0, (space.Height - number.Height) / 2),
                Math.Max(1, space.Width), number.Height);
        }
    }

    // Keep NumericUpDown's native edit, accessibility and auto-repeat. Restyle the existing
    // UpDownButtons paint surface rather than covering it with nonfunctional arrow icons.
    internal sealed class JellyNumber : NumericUpDown
    {
        private Control arrows;
        private int hovered=-1, pressed=-1;
        internal JellyNumber()
        {
            BorderStyle=BorderStyle.None;
            foreach(Control child in Controls) {
                if(child is TextBoxBase) continue;
                arrows=child; break;
            }
            if(arrows==null || StudioTheme.HighContrast) return;
            arrows.Paint += PaintArrows;
            arrows.MouseMove += delegate(object sender,MouseEventArgs e) {
                int half=Half(e.Location); if(hovered!=half) { hovered=half; arrows.Invalidate(); }
            };
            arrows.MouseDown += delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) { pressed=Half(e.Location); arrows.Invalidate(); } };
            arrows.MouseUp += delegate { pressed=-1; arrows.Invalidate(); };
            arrows.MouseLeave += delegate { hovered=-1; arrows.Invalidate(); };
            arrows.MouseCaptureChanged += delegate { if(!arrows.Capture) {pressed=-1;arrows.Invalidate();} };
        }
        private int Half(Point p) { return p.Y < arrows.Height/2 ? 0 : 1; }
        private void PaintArrows(object sender,PaintEventArgs e)
        {
            Graphics g=e.Graphics; g.Clear(BackColor); g.SmoothingMode=SmoothingMode.AntiAlias;
            float scale=g.DpiX/96f;
            for(int i=0;i<2;i++) {
                int top=i*arrows.Height/2, bottom=(i+1)*arrows.Height/2;
                var r=new Rectangle(0,top,arrows.Width-1,bottom-top-1);
                if(r.Width<4 || r.Height<4) continue;
                var tint=pressed==i ? Color.FromArgb(159,211,239) : hovered==i ? StudioTheme.Selected : StudioTheme.Panel;
                using(var shape=PocketRow.Round(r,Math.Min(5,r.Height/2))) using(var brush=new SolidBrush(Enabled?tint:SystemColors.Control))
                using(var pen=new Pen(Enabled?StudioTheme.Accent:SystemColors.GrayText,Math.Max(1.4f,1.4f*scale)) {StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                    g.FillPath(brush,shape);
                    float x=r.Width/2f, y=top+r.Height/2f+(pressed==i ? scale : 0), dir=i==0 ? -1 : 1;
                    g.DrawLines(pen,new[]{new PointF(x-3*scale,y-dir*scale),new PointF(x,y+dir*scale),new PointF(x+3*scale,y-dir*scale)});
                }
            }
        }
    }

    internal sealed class JellyCheck : CheckBox
    {
        private readonly JellyInteraction motion;
        internal JellyCheck() { Appearance=Appearance.Button; FlatStyle=FlatStyle.Flat; DoubleBuffered=true; motion=new JellyInteraction(this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(StudioTheme.HighContrast) {base.OnPaint(e); return;}
            var g=e.Graphics; g.Clear(Parent.BackColor); float scale=g.DpiX/96f;
            Rectangle r=motion.Surface(ClientRectangle,g.DpiX);
            JellyPaint.Capsule(g,r,Checked?Color.FromArgb(183,237,219):StudioTheme.Panel,Focused||motion.Hot);
            int d=Math.Min(r.Height-4,(int)(18*scale)); if(d<4)return;
            Rectangle box=new Rectangle(r.Left+(int)(8*scale),r.Top+(r.Height-d)/2,d,d);
            using(var p=PocketRow.Round(box,d/3)) using(var b=new SolidBrush(Checked?StudioTheme.Accent:StudioTheme.Field))
            using(var pen=new Pen(Enabled?StudioTheme.Accent:SystemColors.GrayText)) {
                g.FillPath(b,p); g.DrawPath(pen,p);
                if(Checked) using(var tick=new Pen(Color.White,2*scale){StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawLines(tick,new[]{new PointF(box.Left+d*.23f,box.Top+d*.50f),new PointF(box.Left+d*.44f,box.Top+d*.70f),new PointF(box.Left+d*.78f,box.Top+d*.30f)});
            }
            TextRenderer.DrawText(g,Text,Font,Rectangle.FromLTRB(box.Right+(int)(6*scale),r.Top,r.Right-4,r.Bottom),Enabled?StudioTheme.Text:SystemColors.GrayText,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
    }
}
