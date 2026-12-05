using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SpriteLauncher
{
    internal sealed class LauncherForm : Form
    {
        private readonly CheckBox dx12 = new JellyCheck { Text = "使用 DirectX 12", Size = new Size(158,32), Margin = Padding.Empty, Anchor = AnchorStyles.Left };
        private readonly TextBox exe = new TextBox { Dock = DockStyle.Fill };
        private readonly NumericUpDown width = CreateDimension(Profile.MinWidth);
        private readonly NumericUpDown height = CreateDimension(Profile.MinHeight);
        private readonly Label title = MakeLabel(StudioTheme.Ui(20, true), StudioTheme.Text);
        private readonly Label strategy = MakeLabel(StudioTheme.Ui(9), StudioTheme.Muted);
        private readonly Label dimensions = MakeLabel(StudioTheme.Mono(29, true), StudioTheme.Text);
        private readonly Label ratio = MakeLabel(StudioTheme.Mono(9, true), StudioTheme.Accent);
        private readonly Label status = MakeLabel(StudioTheme.Ui(9), StudioTheme.Text);
        private readonly ViewportPreview preview = new ViewportPreview { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Button browse = MakeButton("选择 EXE…");
        private readonly Button save = MakeButton("保存配置");
        private readonly Button launch = MakeButton("启动游戏  →", true);
        private readonly Button cancel = MakeButton("停止调整");
        private readonly RadioButton[] gameButtons = new RadioButton[Game.All.Length];
        private readonly JellyTip toolTip = new JellyTip();
        private readonly System.Collections.Generic.Dictionary<string, Process> sessions = new System.Collections.Generic.Dictionary<string, Process>();
        internal event Action<string> StatusChanged;
        internal event Action Minimized;
        private readonly Icon appIcon;
        private readonly ProfileStore store;
        private FormWindowState lastVisibleWindowState = FormWindowState.Normal;
        private bool inTray;
        private Game selected;
        private CancellationTokenSource pending;
        private bool loadingSelection;
        private bool closing;

        public LauncherForm() : this(ProfileStore.DefaultPath) { }

        internal LauncherForm(string profilePath)
        {
            SuspendLayout();
            Text = "sprite-launcher · 游戏窗口设置台";
            Font = StudioTheme.Ui(10);
            BackColor = StudioTheme.Canvas;
            ForeColor = StudioTheme.Text;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(922, 515);
            MinimumSize = new Size(780, 538);
            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Icon = appIcon ?? SystemIcons.Application;

            var shell = Table(2, 1);
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 222));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(BuildRail(), 0, 0);
            shell.Controls.Add(BuildWorkspace(), 1, 0);
            Controls.Add(shell);

            browse.Click += Browse;
            save.Click += Save;
            launch.Click += Launch;
            cancel.Click += delegate { if (pending != null) pending.Cancel(); };
            width.ValueChanged += delegate { if (!loadingSelection) RefreshViewport(); };
            height.ValueChanged += delegate { if (!loadingSelection) RefreshViewport(); };
            exe.TextChanged += delegate { toolTip.SetToolTip(exe, exe.Text); };
            AcceptButton = launch;

            try { store = new ProfileStore(profilePath); }
            catch (Exception error)
            {
                SetStatus("无法读取配置，未覆盖原文件。", StudioTheme.Error);
                toolTip.SetToolTip(status, profilePath + Environment.NewLine + error.Message);
            }
            gameButtons[0].Checked = true;
            SetBusy(false);
            ResumeLayout(true);
        }

        private Control BuildRail()
        {
            var rail = Table(1, 10);
            rail.BackColor = StudioTheme.Rail;
            rail.Padding = new Padding(16, 27, 16, 16);
            rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Rows(rail, 24, 41, 39, 43, 43, 43, 43, 43, -1, 38);
            var portrait = new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Left, Width = 54, Margin = Padding.Empty };
            portrait.Disposed += delegate { portrait.Image.Dispose(); };
            var header = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin=Padding.Empty };
            portrait.Size=new Size(54,54); portrait.Dock=DockStyle.None; header.Controls.Add(portrait);
            header.Controls.Add(new Label { Text="泡泡设置", AutoSize=true, Font=StudioTheme.Ui(14,true), ForeColor=StudioTheme.Text, Margin=new Padding(2,16,0,0) });
            rail.Controls.Add(header,0,0); rail.SetRowSpan(header,2);
            rail.Controls.Add(MakeLabel(StudioTheme.Ui(9), StudioTheme.Muted, "游戏列表"), 0, 2);
            for (int i = 0; i < Game.All.Length; i++)
            {
                Game game = Game.All[i];
                var item = new CandyChoice { Flavor = BubbleMenu.Flavors[i],
                    Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill,
                    Text = string.Format("{0:00}   {1}", i + 1, game), TextAlign = ContentAlignment.MiddleLeft,
                    Margin = new Padding(0, 0, 0, 5), Padding = new Padding(6, 0, 0, 0),
                    Font = StudioTheme.Ui(9.5f), UseVisualStyleBackColor = false, AccessibleName = game.ToString()
                };
                item.FlatAppearance.MouseOverBackColor = StudioTheme.Selected;
                item.FlatAppearance.CheckedBackColor = StudioTheme.Selected;
                item.CheckedChanged += delegate {
                    StyleGameItem(item);
                    if (item.Checked) LoadSelection(game);
                };
                StyleGameItem(item);
                gameButtons[i] = item;
                rail.Controls.Add(item, 0, i + 3);
            }
            rail.Controls.Add(MakeLabel(StudioTheme.Ui(9), StudioTheme.Muted, "仅启动与调整窗口"), 0, 9);
            return rail;
        }

        private Control BuildWorkspace()
        {
            var area = Table(1, 9);
            area.Padding = new Padding(24, 24, 24, 13);
            area.AutoScroll = true;
            area.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Rows(area, 20, 40, 30, 166, 37, 38, 34, 55, -1);
            area.Controls.Add(MakeLabel(StudioTheme.Mono(9, true), StudioTheme.Accent, "泡泡的窗口设置"), 0, 0);
            area.Controls.Add(title, 0, 1);
            area.Controls.Add(strategy, 0, 2);
            area.Controls.Add(BuildViewportPanel(), 0, 3);
            area.Controls.Add(MakeLabel(StudioTheme.Ui(10, true), StudioTheme.Text, "游戏本体 EXE"), 0, 4);

            var path = Table(2, 1);
            path.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            path.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            path.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            exe.AccessibleName = "游戏本体 EXE 路径";
            exe.Font = StudioTheme.Ui(10);
            exe.BackColor = StudioTheme.Field;
            exe.ForeColor = StudioTheme.Text;
            exe.BorderStyle = BorderStyle.None;
            exe.Margin = Padding.Empty;
            var pathField = new JellyField(exe) { Dock = DockStyle.Fill, Margin = new Padding(0,0,9,0), Padding = new Padding(13,8,13,5) };
            path.Controls.Add(pathField, 0, 0);
            path.Controls.Add(browse, 1, 0);
            area.Controls.Add(path, 0, 5);
            toolTip.SetToolTip(browse, "选择游戏本体，不是官方启动器。");
            toolTip.SetToolTip(dx12, "仅绝区零：启动时添加 -use-d3d12。取消勾选则跟随游戏默认设置。");
            area.Controls.Add(dx12, 0, 6);

            var actions = Table(4, 1);
            actions.Padding = new Padding(0, 8, 0, 6);
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            launch.Margin = save.Margin = new Padding(0, 0, 9, 0);
            actions.Controls.Add(launch, 0, 0);
            actions.Controls.Add(save, 1, 0);
            actions.Controls.Add(cancel, 2, 0);
            area.Controls.Add(actions, 0, 7);

            var readout = Table(2, 1);
            readout.BackColor = StudioTheme.Panel;
            readout.Padding = new Padding(10, 1, 10, 1);
            readout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            readout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            readout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            readout.Controls.Add(MakeLabel(StudioTheme.Ui(9, true), StudioTheme.Muted, "状态"), 0, 0);
            readout.Controls.Add(status, 1, 0);
            area.Controls.Add(readout, 0, 8);
            return area;
        }

        private Control BuildViewportPanel()
        {
            var panel = Table(2, 1);
            panel.BackColor = StudioTheme.Panel;
            panel.Padding = new Padding(16, 10, 12, 10);
            panel.CellBorderStyle = TableLayoutPanelCellBorderStyle.None;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 275));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var values = Table(1, 4);
            values.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Rows(values, 22, 52, 21, 45);
            values.Controls.Add(MakeLabel(StudioTheme.Ui(9, true), StudioTheme.Muted, "目标客户区 · 不含边框"), 0, 0);
            dimensions.AutoEllipsis = false;
            values.Controls.Add(dimensions, 0, 1);
            var inputs = Table(4, 2);
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Rows(inputs, 21, -1);
            width.AccessibleName = "窗口客户区宽度（像素）";
            height.AccessibleName = "窗口客户区高度（像素）";
            inputs.Controls.Add(MakeLabel(StudioTheme.Ui(8.5f), StudioTheme.Muted, "宽度（像素）"), 0, 0);
            inputs.Controls.Add(MakeLabel(StudioTheme.Ui(8.5f), StudioTheme.Muted, "高度（像素）"), 2, 0);
            inputs.Controls.Add(NumberField(width), 0, 1);
            var multiply = MakeLabel(StudioTheme.Mono(10), StudioTheme.Muted, "×");
            multiply.TextAlign = ContentAlignment.MiddleCenter;
            multiply.Margin = width.Parent.Margin;
            inputs.Controls.Add(multiply, 1, 1);
            inputs.Controls.Add(NumberField(height), 2, 1);
            values.Controls.Add(inputs, 0, 2);
            values.SetRowSpan(inputs, 2);
            panel.Controls.Add(values, 0, 0);

            var schematic = Table(2, 2);
            schematic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            schematic.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 93));
            Rows(schematic, 27, -1);
            schematic.Controls.Add(MakeLabel(StudioTheme.Ui(9), StudioTheme.Muted, "窗口比例示意"), 0, 0);
            ratio.TextAlign = ContentAlignment.MiddleRight;
            schematic.Controls.Add(ratio, 1, 0);
            schematic.Controls.Add(preview, 0, 1);
            schematic.SetColumnSpan(preview, 2);
            panel.Controls.Add(schematic, 1, 0);
            return panel;
        }

        private static TableLayoutPanel Table(int columns, int rows)
        {
            return new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize, Margin = Padding.Empty
            };
        }

        private static void Rows(TableLayoutPanel panel, params int[] heights)
        {
            foreach (int h in heights)
                panel.RowStyles.Add(h < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, h));
        }

        private static Label MakeLabel(Font font, Color color, string text = "")
        {
            return new Label {
                Font = font, ForeColor = color, Text = text, UseMnemonic = false, AutoEllipsis = true,
                Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private static Button MakeButton(string text, bool primary = false)
        {
            var button = new CandyButton { Flavor = primary ? Color.FromArgb(154,225,248) : Color.FromArgb(220,236,248),
                Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
                Font = StudioTheme.Ui(9.5f, primary), BackColor = primary ? StudioTheme.Accent : StudioTheme.Canvas,
                ForeColor = primary ? StudioTheme.OnAccent : StudioTheme.Text, UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = primary ? StudioTheme.Accent : StudioTheme.Edge;
            if (!primary && !StudioTheme.HighContrast) button.FlatAppearance.MouseOverBackColor = StudioTheme.Selected;
            return button;
        }

        private static Control NumberField(NumericUpDown number)
        {
            return new NumberFieldPanel(number) { Dock=DockStyle.Fill, Margin=new Padding(0,0,0,12) };
        }

        private static NumericUpDown CreateDimension(int minimum)
        {
            return new JellyNumber {
                Minimum = minimum, Maximum = Profile.MaxDimension, Value = minimum, Dock = DockStyle.Fill,
                Margin = Padding.Empty, Font = StudioTheme.Mono(12), BackColor = StudioTheme.Field,
                ForeColor = StudioTheme.Text, TextAlign = HorizontalAlignment.Center
            };
        }

        private static void StyleGameItem(RadioButton item)
        {
            item.BackColor = item.Checked ? StudioTheme.Selected : StudioTheme.Rail;
            item.ForeColor = item.Checked ? StudioTheme.OnSelected : StudioTheme.Text;
            item.FlatAppearance.BorderColor = item.Checked ? StudioTheme.Accent : StudioTheme.Rail;
        }

        private void RefreshViewport()
        {
            var size = new Size((int)width.Value, (int)height.Value);
            dimensions.Font = size.Width >= 10000 || size.Height >= 10000 ? compactDigits : largeDigits;
            dimensions.Text = string.Format("{0} × {1}", size.Width, size.Height);
            var x = size.Width;
            var y = size.Height;
            while (y != 0)
            {
                int remainder = x % y;
                x = y;
                y = remainder;
            }
            ratio.Text = string.Format("{0}:{1}", size.Width / x, size.Height / x);
            preview.SetSize(size);
        }

        private readonly Font largeDigits = StudioTheme.Mono(29, true);
        private readonly Font compactDigits = StudioTheme.Mono(23, true);

        private void LoadSelection(Game game)
        {
            selected = game;
            var profile = store == null ? new Profile() : store.Get(game.Id);
            title.Text = game.ToString();
            strategy.Text = game.UseUnityArguments ? "窗口启动参数 + 实际尺寸核对" : "通用窗口调整 · 实机兼容性待验证";
            loadingSelection = true;
            dx12.Visible = game.Id == "zzz";
            dx12.Checked = game.Id == "zzz" && profile.UseDx12;
            exe.Text = profile.ExePath ?? string.Empty;
            width.Value = Profile.Clamp(profile.Width, Profile.MinWidth);
            height.Value = Profile.Clamp(profile.Height, Profile.MinHeight);
            loadingSelection = false;
            RefreshViewport();
            if (store != null)
                SetStatus(string.IsNullOrWhiteSpace(exe.Text) ? "尚未选择游戏 EXE。" : "已载入此游戏的配置。");
        }

        private void SetStatus(string message, Color? color = null)
        {
            if (closing || IsDisposed) return;
            status.Text = message;
            status.ForeColor = color ?? StudioTheme.Text;
            toolTip.SetToolTip(status, message);
            if (StatusChanged != null) StatusChanged(message);
        }

        private void Browse(object sender, EventArgs args)
        {
            using (var dialog = new OpenFileDialog { Filter = "游戏程序 (*.exe)|*.exe", CheckFileExists = true })
            {
                if (File.Exists(exe.Text)) dialog.InitialDirectory = Path.GetDirectoryName(exe.Text);
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    exe.Text = dialog.FileName;
                    SetStatus("已选择 EXE。启动时会自动保存配置。");
                }
            }
        }

        private Profile ReadProfile()
        {
            return new Profile { ExePath = exe.Text.Trim().Trim('"'), Width = (int)width.Value, Height = (int)height.Value, UseDx12 = selected.Id == "zzz" && dx12.Checked };
        }

        private void Save(object sender, EventArgs args)
        {
            try
            {
                store.Save(selected.Id, ReadProfile());
                SetStatus("已保存。下次从此工具启动时会重新应用尺寸。", StudioTheme.Accent);
            }
            catch (Exception error) { SetStatus("保存失败：" + error.Message, StudioTheme.Error); }
        }

        internal void QuickLaunch(Game game)
        {
            if (store == null) { SetStatus("配置不可用，请打开设置检查。"); return; }
            if (pending != null) { SetStatus("正在调整另一个窗口，请稍后再试。"); return; }
            gameButtons[Array.IndexOf(Game.All, game)].Checked = true;
            Launch(this, EventArgs.Empty);
        }

        internal void RequestGameClose(Game game)
        {
            Process session;
            try
            {
                if (!sessions.TryGetValue(game.Id, out session) || session.HasExited)
                    SetStatus("没有本工具启动且正在运行的「" + game + "」。");
                else
                {
                    session.Refresh();
                    SetStatus(session.CloseMainWindow() ? "已请求关闭「" + game + "」，请留意游戏内确认。" : "游戏暂不接受关闭请求，请在游戏内退出。");
                }
            }
            catch (Exception error) { SetStatus("无法关闭游戏：" + error.Message); }
        }

        private async void Launch(object sender, EventArgs args)
        {
            if (pending != null) return;
            var game = selected;
            var profile = ReadProfile();
            Process previous;
            if (sessions.TryGetValue(game.Id, out previous))
            {
                if (!previous.HasExited) { SetStatus("「" + game + "」已在运行。"); return; }
                sessions.Remove(game.Id);
                previous.Dispose();
            }
            if (!File.Exists(profile.ExePath) || !string.Equals(Path.GetExtension(profile.ExePath), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("请选择存在的游戏 EXE，再启动。", StudioTheme.Error);
                exe.Focus();
                return;
            }

            pending = new CancellationTokenSource();
            SetBusy(true);
            try
            {
                profile.ExePath = Path.GetFullPath(profile.ExePath);
                store.Save(game.Id, profile);
                SetStatus("正在启动 " + game + "…", StudioTheme.Accent);
                var info = new ProcessStartInfo {
                    FileName = profile.ExePath,
                    WorkingDirectory = Path.GetDirectoryName(profile.ExePath),
                    Arguments = game.GetArguments(profile.Size, profile.UseDx12),
                    UseShellExecute = false
                };
                Process process = Process.Start(info);
                if (process == null) throw new InvalidOperationException("未能取得启动进程。");
                sessions[game.Id] = process;
                string result = await GameWindows.ApplyDuringStartup(process, profile.Size,
                    message => SetStatus(message, StudioTheme.Accent), pending.Token,
                    TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(30));
                if (!closing) SetStatus(result);
            }
            catch (OperationCanceledException) { if (!closing) SetStatus("已停止调整；不会关闭游戏。"); }
            catch (Win32Exception error)
            {
                if (!closing)
                    SetStatus(error.NativeErrorCode == 740
                        ? "游戏需要管理员权限。请退出工具，再右键工具 EXE → 以管理员身份运行。"
                        : "启动或调整失败：" + error.Message, StudioTheme.Error);
            }
            catch (Exception error) { if (!closing) SetStatus("启动或调整失败：" + error.Message, StudioTheme.Error); }
            finally
            {
                pending.Dispose();
                pending = null;
                if (!closing) SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            bool editable = !busy && store != null;
            foreach (var item in gameButtons) item.Enabled = editable;
            dx12.Enabled = exe.Enabled = width.Enabled = height.Enabled = browse.Enabled = save.Enabled = launch.Enabled = editable;
            launch.Text = busy ? "启动中…" : "启动游戏  →";
            cancel.Visible = busy;
            cancel.Enabled = busy;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (closing || inTray) return;
            if (WindowState != FormWindowState.Minimized)
            {
                lastVisibleWindowState = WindowState;
                return;
            }
            if (!Visible || !IsHandleCreated) return;

            inTray = true;
            Hide();
            ShowInTaskbar = false;
            if (Minimized != null) Minimized();
        }

        internal void RestoreFromTray()
        {
            if (!inTray || closing) return;
            ShowInTaskbar = true;
            Show();
            WindowState = lastVisibleWindowState;
            inTray = false;
            Activate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (StudioTheme.HighContrast) return;
            // Theme only this form's title bar; Windows versions without this attribute keep their default.
            int dark = 0;
            const int useImmersiveDarkMode = 20;
            DwmSetWindowAttribute(Handle, useImmersiveDarkMode, ref dark, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);

        internal bool HideOnClose { get; set; }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            if (HideOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            closing = true;
            if (pending != null) pending.Cancel();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                closing = true;
                if (pending != null) pending.Cancel();
                foreach (var process in sessions.Values) process.Dispose();
                sessions.Clear();
                toolTip.Dispose();
            }
            base.Dispose(disposing);
            if (disposing)
            {
                if (appIcon != null) appIcon.Dispose();
                largeDigits.Dispose();
                compactDigits.Dispose();
            }
        }
    }
}
