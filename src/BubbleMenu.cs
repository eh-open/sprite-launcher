using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SpriteLauncher
{
    internal sealed class BubbleMenu : Form
    {
        private readonly JellyTip tips = new JellyTip();
        private readonly PocketRow[] rows = new PocketRow[Game.All.Length];
        private static readonly Color Ink = Color.FromArgb(37, 65, 94);
        private static readonly Color Paper = Color.FromArgb(247, 252, 255);
        internal static readonly Color[] Flavors = { Color.FromArgb(255,222,224), Color.FromArgb(222,222,255), Color.FromArgb(228,241,184), Color.FromArgb(199,242,232), Color.FromArgb(255,233,178) };
        private static readonly string[] Marks = { "03", "✦", "Z", "◇", "✿" };

        public BubbleMenu(Action<Game> launch, Action<Game> close, Action settings, Action hide)
        {
            AutoScaleDimensions = new SizeF(96,96); AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            BackColor = Paper; ForeColor = Ink; Font = StudioTheme.Ui(9); ClientSize = new Size(252, 315);
            Padding = new Padding(14, 12, 14, 12); KeyPreview = true; Text = "游戏口袋";
            var stack = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 1, RowCount = 7 };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); Controls.Add(stack);
            var title = new Label { Text = "游戏口袋", Font = StudioTheme.Ui(15,true), TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute,34)); stack.Controls.Add(title,0,0);

            for (int i=0;i<rows.Length;i++)
            {
                var game = Game.All[i];
                var row = new PocketRow(game.ToString(), Marks[i], Flavors[i], delegate { launch(game); }, delegate { close(game); });
                rows[i] = row; stack.RowStyles.Add(new RowStyle(SizeType.Absolute,43)); stack.Controls.Add(row,0,i+1);
                tips.SetToolTip(row,"长按 0.5 秒启动 · 双击请求关闭");
            }
            var actions = new TableLayoutPanel {Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Margin=Padding.Empty};
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            actions.Controls.Add(ActionButton("窗口设置", settings),0,0); actions.Controls.Add(ActionButton("收起精灵",hide),1,0);
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute,38)); stack.Controls.Add(actions,0,6);
            KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode==Keys.Escape) Hide(); };
            Deactivate += delegate { if (IsHandleCreated) BeginInvoke((Action)delegate { if (Visible && !ContainsFocus) Hide(); }); };
            VisibleChanged += delegate { if (!Visible) foreach (var row in rows) if (row != null) row.CancelHold(); };
            SizeChanged += delegate { RoundWindow(); }; RoundWindow();
        }
        private void RoundWindow()
        {
            if (Width<24 || Height<24) return;
            using(var shape=PocketRow.Round(new Rectangle(0,0,Width,Height),20)) {var old=Region; Region=new Region(shape); if(old!=null) old.Dispose();}
        }
        private static Button ActionButton(string label, Action action)
        {
            var b=new CandyButton {Text=label, Dock=DockStyle.Fill, FlatStyle=FlatStyle.Flat, ForeColor=Ink, BackColor=Paper, Margin=new Padding(2,4,2,4)};
            b.FlatAppearance.BorderColor=Color.FromArgb(194,218,232); b.Click+=delegate {action();}; return b;
        }
        public void ShowTip(string message)
        {
            if (Visible && IsHandleCreated) tips.ShowMessage(message, this, 12, ClientSize.Height - 8, 3500);
        }
        protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }
    }

    internal sealed class PocketRow : Control
    {
        internal const int HoldMilliseconds = 500;
        private readonly Action launch, close;
        private readonly string mark;
        private readonly Color flavor;
        private readonly Timer timer = new Timer { Interval=24 };
        private readonly Stopwatch hold = new Stopwatch();
        private bool hover, keyboard;
        public PocketRow(string name,string mark,Color flavor,Action launch,Action close)
        {
            this.mark=mark; this.flavor=flavor; this.launch=launch; this.close=close;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
                ControlStyles.StandardDoubleClick|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
            TabStop=true; AccessibleRole=AccessibleRole.PushButton; AccessibleName=Text=name;
            AccessibleDescription="按住鼠标或空格 0.5 秒启动，双击或按 Delete 请求关闭游戏。";
            Font=StudioTheme.Ui(10,true); Dock=DockStyle.Fill; Margin=new Padding(0,1,0,2); Cursor=Cursors.Hand;
            timer.Tick+=delegate {if(hold.ElapsedMilliseconds>=HoldMilliseconds) {CancelHold(); launch();} else Invalidate();};
        }
        internal static GraphicsPath Round(Rectangle rect,int radius)
        {
            var path=new GraphicsPath(); int d=Math.Max(2,Math.Min(radius*2,Math.Min(rect.Width,rect.Height)));
            path.AddArc(rect.X,rect.Y,d,d,180,90);path.AddArc(rect.Right-d,rect.Y,d,d,270,90);
            path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);path.AddArc(rect.X,rect.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
        internal void CancelHold() {timer.Stop(); hold.Reset(); if(Capture) Capture=false; Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if(e.Button!=MouseButtons.Left) return;
            Focus(); if(e.Clicks==2) {CancelHold(); close(); return;} Capture=true; hold.Restart(); timer.Start(); Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) {base.OnMouseUp(e); if(e.Button==MouseButtons.Left) CancelHold();}
        protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e); if(!Capture && hold.IsRunning) CancelHold();}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;CancelHold();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);keyboard=false;CancelHold();}
        protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Space && !keyboard){keyboard=true;hold.Restart();timer.Start();} if(e.KeyCode==Keys.Delete && !keyboard){keyboard=true;close();}}
        protected override void OnKeyUp(KeyEventArgs e){base.OnKeyUp(e);keyboard=false;CancelHold();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias; float scale=g.DpiX/96f;
            int pad=hold.IsRunning?(int)(3*scale):1;
            Rectangle r=new Rectangle(pad,2,Width-2*pad-1,Height-5); if(r.Width<10||r.Height<10)return;
            Color ink=SystemInformation.HighContrast?SystemColors.WindowText:Color.FromArgb(35,61,84);
            Color color=SystemInformation.HighContrast?SystemColors.Window:flavor;
            using(var shape=Round(r,r.Height/2)) using(var fill=new LinearGradientBrush(r,ControlPaint.LightLight(color),color,90f))
            using(var edge=new Pen(Focused||hover?ink:ControlPaint.Dark(color,.07f)))
            {
                g.FillPath(fill,shape); if(hold.IsRunning){var state=g.Save();g.SetClip(shape);using(var bar=new SolidBrush(Color.FromArgb(100,95,193,244)))g.FillRectangle(bar,r.Left,r.Top,(float)(r.Width*Math.Min(1,hold.Elapsed.TotalMilliseconds/HoldMilliseconds)),r.Height);g.Restore(state);} g.DrawPath(edge,shape);
            }
            int s=r.Height-8; var dot=new Rectangle(r.Left+7,r.Top+4,s,s);
            using(var b=new SolidBrush(Color.FromArgb(192,255,255,255)))g.FillEllipse(b,dot);
            TextRenderer.DrawText(g,mark,Font,dot,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            Rectangle label=Rectangle.FromLTRB(dot.Right+8,r.Top,r.Right-10,r.Bottom);
            TextRenderer.DrawText(g,Text,Font,label,ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    }
}
