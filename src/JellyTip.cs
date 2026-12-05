using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ResolutionLauncher
{
    internal sealed class JellyTip : ToolTip
    {
        private readonly Font face = StudioTheme.Ui(9);
        private string transientText;
        private const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        internal JellyTip()
        {
            ShowAlways = true;
            if (StudioTheme.HighContrast) return;
            OwnerDraw = true;
            BackColor = StudioTheme.Canvas; ForeColor = StudioTheme.Text;
            Popup += delegate(object sender, PopupEventArgs e) {
                var owner=e.AssociatedControl;
                if(owner==null) return;
                string text=transientText ?? GetToolTip(owner);
                if(string.IsNullOrEmpty(text)) return;
                using(var g=owner.CreateGraphics()) {
                    float scale=g.DpiX/96f;
                    int max=Math.Min((int)(320*scale), Screen.FromControl(owner).WorkingArea.Width/2);
                    var content=TextRenderer.MeasureText(g,text,face,new Size(max,0),Flags);
                    e.ToolTipSize=new Size(content.Width+(int)(30*scale),content.Height+(int)(16*scale));
                }
            };
            Draw += delegate(object sender,DrawToolTipEventArgs e) {
                var g=e.Graphics; float scale=g.DpiX/96f;
                var r=e.Bounds; r.Width--; r.Height--; if(r.Width<4||r.Height<4)return;
                g.Clear(StudioTheme.Canvas); g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var shape=PocketRow.Round(r,(int)(10*scale)))
                using(var fill=new LinearGradientBrush(r,StudioTheme.Field,StudioTheme.Panel,90f))
                using(var outline=new Pen(StudioTheme.Edge)) {g.FillPath(fill,shape);g.DrawPath(outline,shape);}
                int d=(int)(6*scale);
                using(var dot=new SolidBrush(StudioTheme.Accent))g.FillEllipse(dot,r.Left+(int)(8*scale),r.Top+(r.Height-d)/2,d,d);
                var textRect=Rectangle.FromLTRB(r.Left+(int)(19*scale),r.Top+(int)(3*scale),r.Right-(int)(8*scale),r.Bottom-(int)(3*scale));
                TextRenderer.DrawText(g,e.ToolTipText,face,textRect,StudioTheme.Text,Flags);
            };
        }
        internal void ShowMessage(string message, Control owner, int x, int y, int duration)
        {
            transientText=message;
            try { Show(message,owner,x,y,duration); }
            finally { transientText=null; }
        }
        protected override void Dispose(bool disposing) {base.Dispose(disposing); if(disposing) face.Dispose();}
    }
}
