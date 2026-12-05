using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SpriteLauncher
{
    internal static class SmokeTests
    {
        private static readonly Size TestSize = new Size(2520, 1080);
        private static readonly Size ResetSize = new Size(660, 490);
        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 2 && args[0] == "--test-window")
            {
                RunTestWindow(args[1]);
                return 0;
            }

            var report = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "smoke-tests.txt");
            try
            {
                TestProfiles();
                File.WriteAllText(report, "PASS: defaults, per-game persistence, launch arguments, legacy profiles and corrupt profile handling." + Environment.NewLine);
                TestStudioLayout();
                File.AppendAllText(report, "PASS: studio renders defaults, switches profiles, fits its minimum size, and minimizes to and restores from tray." + Environment.NewLine);
                TestTrayPocket();
                TestPet();
                File.AppendAllText(report, "PASS: pet menu, persistent tray, restoration, hold cancellation, single launch and double click." + Environment.NewLine);
                TestWindow();
                File.AppendAllText(report, "PASS: PID-scoped Win32 window resize, size verification, and startup reset recovery." + Environment.NewLine);
                return 0;
            }
            catch (Exception error)
            {
                File.AppendAllText(report, "FAIL: " + error + Environment.NewLine);
                return 1;
            }
        }

        private static void TestProfiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "sprite-launcher-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "profiles.json");
            try
            {
                var store = new ProfileStore(path);
                var expected = new Size(2520, 1080);
                Assert(Game.All.Length == 5, "Expected five presets.");
                foreach (var game in Game.All)
                {
                    Assert(store.Get(game.Id).Size == expected, "Default size was not 2520x1080.");
                    Assert(game.GetArguments(expected,true).Contains("-use-d3d12") == (game.Id == "zzz"), "DX12 leaked to another game.");
                    var arguments = game.GetArguments(expected);
                    Assert(arguments == (game.Id == "petit-planet" ? "" : "-screen-fullscreen 0 -screen-width 2520 -screen-height 1080"),
                        "Wrong launch arguments for " + game.Id);
                }

                store.Save("gi", new Profile { ExePath = "测试 Game.exe", Width = 1600, Height = 900 });
                store.Save("hsr", new Profile { ExePath = "StarRail.exe" });
                store.Save("zzz", new Profile { UseDx12 = true });
                store = new ProfileStore(path);
                Assert(store.Get("zzz").UseDx12 && !store.Get("gi").UseDx12, "DX12 setting was not scoped or persisted.");
                Assert(store.Get("gi").ExePath == "测试 Game.exe" && store.Get("gi").Size == new Size(1600, 900),
                    "Game-specific settings did not round trip.");
                Assert(store.Get("hsr").Size == expected && store.Get("hi3").ExePath == "", "Other game presets were affected.");

                string renamedPath = Path.Combine(folder, "sprite-launcher", "profiles.json");
                string original = File.ReadAllText(path);
                var renamed = new ProfileStore(renamedPath, path);
                Assert(renamed.Get("gi").ExePath == "测试 Game.exe" && !File.Exists(renamedPath),
                    "Existing profiles were not read without modifying disk.");
                renamed.Save("gi", new Profile { ExePath = "new.exe" });
                renamed = new ProfileStore(renamedPath, path);
                Assert(renamed.Get("gi").ExePath == "new.exe" && renamed.Get("zzz").UseDx12 && File.ReadAllText(path) == original,
                    "New profiles did not take precedence or changed the legacy file.");

                File.WriteAllText(renamedPath, "null");
                bool rejected = false;
                try { new ProfileStore(renamedPath, path); }
                catch (InvalidDataException) { rejected = true; }
                Assert(rejected && File.ReadAllText(renamedPath) == "null", "Invalid config was accepted or overwritten.");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static void TestStudioLayout()
        {
            string config = Path.Combine(Path.GetTempPath(), "sprite-launcher-" + Guid.NewGuid().ToString("N"), "profiles.json");
            using (var studio = new LauncherForm(config))
            {
                studio.Show();
                Application.DoEvents();
                var labels = Descendants(studio);
                var display = FindText(labels, "2520 × 1080");
                Assert(display != null && FindText(labels, "7:3") != null, "Default dimensions or aspect ratio is missing.");
                using (var screenshot = new Bitmap(studio.Width, studio.Height))
                {
                    studio.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                    screenshot.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "studio-preview.png"));
                }
                var zzz = (RadioButton)FindText(labels, "03   绝区零");
                zzz.Checked = true;
                var toggle = (CheckBox)FindText(labels, "使用 DirectX 12");
                Assert(toggle.Visible && toggle.CanSelect, "DX12 checkbox not reachable.");
                toggle.Checked = true;
                var spinner = (NumericUpDown)labels.Find(x => x is NumericUpDown && x.AccessibleName.Contains("宽度"));
                var field = spinner.Parent;
                Assert(Math.Abs((field.ClientSize.Height - spinner.Bottom) - spinner.Top) <= 1, "Number editor is not vertically centered.");
                var times = FindText(labels, "×");
                int fieldY = field.PointToScreen(new Point(0, field.Height / 2)).Y;
                Assert(Math.Abs(times.PointToScreen(new Point(0, times.Height / 2)).Y - fieldY) <= 1, "Dimension separator is not centered.");
                spinner.UpButton();
                Assert(display.Text == "2521 × 1080", "Stepper did not update viewport.");
                spinner.DownButton();
                toggle.Focus(); Application.DoEvents();
                using (var screenshot = new Bitmap(studio.Width, studio.Height))
                {
                    studio.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                    screenshot.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings-controls-preview.png"));
                }
                if (!StudioTheme.HighContrast)
                using (var tip = new JellyTip())
                {
                    Size measured = Size.Empty;
                    tip.Popup += delegate(object sender, PopupEventArgs e) { measured = e.ToolTipSize; };
                    tip.ShowMessage("仅绝区零：启动时添加 -use-d3d12。", toggle, 0, toggle.Height, 700);
                    Pump(150);
                    Assert(tip.OwnerDraw && measured.Width > 50 && measured.Height >= toggle.Font.Height, "Transient styled tip was not measured.");
                    tip.Hide(toggle);
                }
                var planet = (RadioButton)FindText(labels, "05   星布谷地");
                planet.Checked = true;
                Assert(FindText(labels, "通用窗口调整 · 实机兼容性待验证") != null, "Profile did not update on selection.");
                foreach (Control control in labels)
                {
                    var input = control as NumericUpDown;
                    if (input != null && input.AccessibleName.Contains("宽度")) input.Value = 1920;
                }
                Assert(display.Text == "1920 × 1080" && FindText(labels, "16:9") != null, "Live viewport did not update.");
                Assert(ActiveFormIs(studio), "Studio window is not visible.");
                studio.Size = studio.MinimumSize;
                studio.PerformLayout();
                foreach (string caption in new[] { "启动游戏  →", "保存配置", "尚未选择游戏 EXE。" })
                {
                    Control control = FindText(labels, caption);
                    Assert(control != null && control.Visible && ControlFits(studio, control), caption + " is clipped at minimum size.");
                }
                foreach (FormWindowState previous in new[] { FormWindowState.Normal, FormWindowState.Maximized })
                {
                    studio.WindowState = previous;
                    Application.DoEvents();
                    studio.WindowState = FormWindowState.Minimized;
                    Application.DoEvents();
                    Assert(!studio.ShowInTaskbar && !studio.Visible, "Minimize did not remove the window from the taskbar.");
                    studio.RestoreFromTray();
                    Application.DoEvents();
                    Assert(studio.Visible && studio.ShowInTaskbar && studio.WindowState == previous,
                        string.Format("Tray restoration expected {0}; actual {1}, Visible={2}, ShowInTaskbar={3}.",
                            previous, studio.WindowState, studio.Visible, studio.ShowInTaskbar));
                }
                studio.Close();
            }
        }

        private static void TestTrayPocket()
        {
            bool fired = false;
            using (var host = new Form())
            using (var menu = new TrayPocket())
            {
                foreach (string s in new[] { "叫出精灵", "游戏口袋", "窗口设置", "收起到托盘" }) menu.Items.Add(s);
                menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("退出泡泡星", null, delegate { fired = true; });
                host.Show(); menu.Show(host,new Point(8,8)); Application.DoEvents();
                Assert(menu.Visible && menu.ClientRectangle.Contains(menu.Items[5].Bounds), "Tray menu clipped: " + menu.Visible + " " + menu.ClientRectangle + " item " + menu.Items[5].Bounds);
                using (var bmp = new Bitmap(menu.Width,menu.Height)) {
                    menu.DrawToBitmap(bmp,menu.ClientRectangle);
                    bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-preview.png"));
                }
                menu.Items[5].PerformClick(); Assert(fired,"Tray action was lost.");
            }
        }

        private static void TestPet()
        {
            string config = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "profiles.json");
            using (var pet = new PetForm(config))
            {
                pet.Show(); Application.DoEvents();
                Assert(pet.TrayPresent, "Initial tray icon missing.");
                pet.OpenGames(); Application.DoEvents();
                var menu = (BubbleMenu)pet.OwnedForms[0];
                Assert(menu.Visible && menu.Right <= pet.Left + 5, "Menu did not open to the left.");
                using (var shot = new Bitmap(menu.Width, menu.Height))
                {
                    menu.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
                    shot.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pocket-preview.png"));
                }
                var tuckButton = (Button)FindText(Descendants(menu), "收起精灵");
                Assert(tuckButton.Visible && tuckButton.Height>=20 && ControlFits(menu,tuckButton), "Tuck button clipped.");
                tuckButton.PerformClick(); Application.DoEvents();
                Assert(!pet.Visible && !pet.ShowInTaskbar && pet.TrayPresent, "Tray-only mode failed.");
                pet.RestorePet(); Application.DoEvents();
                Assert(pet.Visible && !pet.ShowInTaskbar && pet.TrayPresent, "Pet should restore without a taskbar button.");
                var area = Screen.FromControl(pet).WorkingArea;
                foreach(var edge in new[] { new Point(area.Left,area.Top+80), new Point(area.Right-pet.Width,area.Top+80), new Point(area.Left+80,area.Top), new Point(area.Left+80,area.Bottom-pet.Height) })
                {
                    pet.Location=edge; pet.SnapToEdge(area); pet.CheckDock(Point.Empty,1000); pet.CheckDock(Point.Empty,1700);
                    Assert(pet.Tucked, "Pet did not tuck at the edge.");
                    using (var frame = new Bitmap(pet.Width,pet.Height))
                    using (var full = new Bitmap(pet.Width,pet.Height))
                    {
                        using (var g = Graphics.FromImage(frame)) pet.DrawPose(g,1,0);
                        using (var g = Graphics.FromImage(full)) pet.DrawPose(g,0,0);
                        int shown = 0, normal = 0;
                        for (int y=0;y<frame.Height;y++) for (int x=0;x<frame.Width;x++) {
                            if (frame.GetPixel(x,y).A>128) shown++;
                            if (full.GetPixel(x,y).A>128) normal++;
                        }
                        Assert(shown > normal*.42 && shown < normal*.75, "Expected about half a pet at the edge.");
                        if (pet.Left==area.Left) frame.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"peek-preview.png"));
                    }
                    var hit = pet.PeekArea;
                    pet.CheckDock(pet.PointToScreen(new Point(hit.Left+hit.Width/2,hit.Top+hit.Height/2)),1800);
                    Assert(!pet.Tucked, "Hovering the peeking pet did not reveal it.");
                }
                pet.OpenSettings(); Application.DoEvents();
                var settings = Application.OpenForms["LauncherForm"] as LauncherForm;
                if (settings == null) foreach (Form open in Application.OpenForms) if (open is LauncherForm) settings = (LauncherForm)open;
                Assert(settings != null && settings.Visible, "Settings did not open.");
                settings.Close(); Application.DoEvents();
                Assert(!settings.Visible && pet.Visible && pet.TrayPresent, "Closing settings should keep pet alive.");
            }
            int launches=0, closes=0;
            using (var row = new PocketRow("测试", "Z", Color.AliceBlue, delegate { launches++; }, delegate { closes++; }))
            {
                // Exercise the same hold timer through Space without depending on desktop mouse capture or focus.
                const System.Reflection.BindingFlags handlers = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var space = new KeyEventArgs(Keys.Space);
                var keyDown = typeof(PocketRow).GetMethod("OnKeyDown", handlers);
                keyDown.Invoke(row, new object[] { space });
                typeof(PocketRow).GetMethod("OnKeyUp", handlers).Invoke(row, new object[] { space });
                Pump(PocketRow.HoldMilliseconds / 2);
                Assert(launches == 0, "Short hold launched.");

                keyDown.Invoke(row, new object[] { space });
                var deadline = Stopwatch.StartNew();
                while (launches == 0 && deadline.ElapsedMilliseconds < 3000) Pump(25);
                Assert(launches == 1, "Long press did not launch exactly once.");

                typeof(PocketRow).GetMethod("OnMouseDown", handlers).Invoke(row, new object[] { new MouseEventArgs(MouseButtons.Left, 2, 4, 4, 0) });
                Pump(1050);
                Assert(closes == 1 && launches == 1, "Double click must only close.");
            }
        }

        private static void Pump(int ms)
        {
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<ms){ Application.DoEvents(); Thread.Sleep(10); }
        }

        private static bool ActiveFormIs(Form studio) { return studio.Visible && studio.IsHandleCreated; }

        private static bool ControlFits(Form studio, Control control)
        {
            return studio.RectangleToScreen(studio.ClientRectangle).Contains(control.RectangleToScreen(control.ClientRectangle));
        }

        private static System.Collections.Generic.List<Control> Descendants(Control root)
        {
            var result = new System.Collections.Generic.List<Control>();
            foreach (Control child in root.Controls)
            {
                result.Add(child);
                result.AddRange(Descendants(child));
            }
            return result;
        }

        private static Control FindText(System.Collections.Generic.List<Control> controls, string text)
        {
            return controls.Find(control => control.Text == text);
        }

        private static void RunTestWindow(string resetEvent)
        {
            using (var signal = EventWaitHandle.OpenExisting(resetEvent))
            using (var form = new Form { Text = "sprite-launcher smoke-test window", ClientSize = new Size(640, 480) })
            using (var timer = new System.Windows.Forms.Timer { Interval = 100 })
            {
                // Win32 normally caps a resizable window at the desktop's max tracking size.
                // Override the cap in this fixture so small CI desktops still test 2520 x 1080.
                form.MaximumSize = new Size(4096, 2160);
                timer.Tick += delegate {
                    if (!signal.WaitOne(0)) return;
                    timer.Stop();
                    form.ClientSize = ResetSize;
                };
                form.Shown += delegate { timer.Start(); };
                Application.Run(form);
            }
        }

        private static void TestWindow()
        {
            var target = TestSize;
            string resetEvent = "sprite-launcher-SmokeReset-" + Guid.NewGuid().ToString("N");
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, resetEvent))
            using (var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--test-window " + resetEvent) { UseShellExecute = false }))
            using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(18)))
            {
                try
                {
                    bool matched = false;
                    bool recoveredReset = false;
                    string resetStatus = string.Format("正在调整窗口：当前 {0} × {1}，", ResetSize.Width, ResetSize.Height);
                    string result = GameWindows.ApplyDuringStartup(child, target, message => {
                        // Reset only after the first match has been observed by the launcher.
                        if (!matched && message.StartsWith("窗口已到 ", StringComparison.Ordinal))
                        {
                            matched = true;
                            signal.Set();
                        }
                        if (matched && message.StartsWith(resetStatus, StringComparison.Ordinal)) recoveredReset = true;
                    }, deadline.Token, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
                    Size final;
                    var window = GameWindows.FindVisibleWindow(child.Id);
                    Assert(GameWindows.TryGetClientSize(window, out final) && final == target,
                        string.Format("Expected {0}; measured {1}; desktop {2}. {3}", target, final, Screen.FromHandle(window).Bounds, result));
                    Assert(result.StartsWith("已确认", StringComparison.Ordinal) && recoveredReset,
                        "The test window's startup reset was not recovered: " + result);
                }
                finally
                {
                    if (!child.HasExited && (!child.CloseMainWindow() || !child.WaitForExit(1000))) child.Kill();
                }
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
