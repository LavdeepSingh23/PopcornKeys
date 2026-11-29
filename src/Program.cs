using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Thock
{
    public static class Program
    {
        private const string MutexName = @"Local\PopcornKeysWindowsSingleInstance";
        private const string ShowEventName = @"Local\PopcornKeysWindowsShowPopup";

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                return RunSelfTest();
            }
            if (args != null && args.Length > 0 && args[0] == "--diag")
            {
                return RunDiag();
            }

            try { SetProcessDPIAware(); } catch { }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        AllowSetForegroundWindow(-1);
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return 0;
                }

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    RunApp(showEvent);
                }
            }
            return 0;
        }

        private static void RunApp(EventWaitHandle showEvent)
        {
            Forms.Application.EnableVisualStyles();

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var model = new AppModel(app.Dispatcher);
            MainWindow window = null;
            Forms.NotifyIcon tray = null;
            Icon currentIcon = null;
            bool shuttingDown = false;

            Action updateTray = delegate
            {
                if (tray == null) return;
                bool lightTaskbar = ThemePalette.SystemTaskbarIsLight();
                Icon next = TrayIconRenderer.CreateKeyboardIcon(model.Enabled, lightTaskbar);
                Icon prev = currentIcon;
                currentIcon = next;
                tray.Icon = next;
                if (prev != null) prev.Dispose();

                SwitchProfile prof = SwitchProfile.ById(model.ProfileId);
                string tip = model.Enabled
                    ? string.Format("PopcornKeys — {0}", prof.Name)
                    : "PopcornKeys — Off";
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                tray.Text = tip;
            };

            Action quit = delegate
            {
                if (shuttingDown) return;
                shuttingDown = true;
                if (tray != null)
                {
                    tray.Visible = false;
                    tray.Dispose();
                    tray = null;
                }
                if (currentIcon != null)
                {
                    currentIcon.Dispose();
                    currentIcon = null;
                }
                if (window != null) window.Close();
                model.Dispose();
                app.Shutdown();
            };

            window = new MainWindow(model, quit);

            var menu = new Forms.ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.ForeColor = System.Drawing.Color.FromArgb(245, 245, 248);
            menu.BackColor = System.Drawing.Color.FromArgb(14, 14, 17);
            menu.ShowCheckMargin = true;
            menu.ShowImageMargin = false;
            var toggleItem = new Forms.ToolStripMenuItem("Sound On");
            toggleItem.CheckOnClick = false;
            toggleItem.Click += delegate { model.Enabled = !model.Enabled; };
            var openItem = new Forms.ToolStripMenuItem("Open PopcornKeys");
            openItem.Click += delegate { window.ShowNearTray(false); };
            var demoItem = new Forms.ToolStripMenuItem("Play Demo");
            demoItem.Click += delegate { model.Sound.Demo(); };
            var quitItem = new Forms.ToolStripMenuItem("Quit");
            quitItem.Click += delegate { quit(); };

            menu.Items.Add(toggleItem);
            menu.Items.Add(openItem);
            menu.Items.Add(demoItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(quitItem);
            menu.Opening += delegate
            {
                toggleItem.Checked = model.Enabled;
            };

            tray = new Forms.NotifyIcon();
            tray.ContextMenuStrip = menu;
            updateTray();
            tray.Visible = true;
            tray.ShowBalloonTip(2500, "PopcornKeys is running",
                "Click the keyboard tray icon or press Ctrl+Alt+Shift+K.", Forms.ToolTipIcon.None);

            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e)
            {
                if (e.Button != Forms.MouseButtons.Left) return;
                if (window.IsVisible || window.WasJustDeactivated())
                {
                    window.Hide();
                }
                else
                {
                    window.ShowNearTray(true);
                }
            };

            model.PropertyChanged += delegate(object sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == "Enabled" || e.PropertyName == "ProfileId")
                {
                    updateTray();
                }
            };

            // Listen for second-instance activation signals
            var watcher = new Thread(delegate()
            {
                while (!shuttingDown)
                {
                    if (showEvent.WaitOne(500) && !shuttingDown)
                    {
                        app.Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (!shuttingDown && window != null) window.ShowNearTray(false);
                        });
                    }
                }
            });
            watcher.IsBackground = true;
            watcher.Start();

            // Show popup on first launch above the tray corner
            app.Dispatcher.BeginInvoke((Action)delegate
            {
                window.ShowNearTray(false);
            });

            app.Run();
        }

        private static int RunDiag()
        {
            using (var engine = new SoundEngine())
            using (var monitor = new InputMonitor(true))
            {
                var done = new ManualResetEvent(false);
                engine.Load(SwitchProfile.ById("thock"), 0.0, delegate { done.Set(); });
                done.WaitOne(3000);
                Thread.Sleep(500);
                engine.PlayKey(0x47, true, true);
                Thread.Sleep(100);
                Console.WriteLine("AudioStatus: " + engine.LastStatus);
                Console.WriteLine("KbHookActive: " + monitor.IsKbHookActive + " err=" + monitor.KbHookError);
                Console.WriteLine("MicInUse: " + CallDetector.MicInUse());
            }
            return 0;
        }

        private static int RunSelfTest()
        {
            try
            {
                // 1. Synthesize all 13 switch profiles & all 4 mouse button kinds
                MouseButtonKind[] mouseKinds = new MouseButtonKind[]
                {
                    MouseButtonKind.Left, MouseButtonKind.Right, MouseButtonKind.Middle, MouseButtonKind.Side
                };
                for (int i = 0; i < SwitchProfile.All.Length; i++)
                {
                    SwitchProfile p = SwitchProfile.All[i];
                    SoundBank bank = Synth.MakeBank(p, 0.1);
                    float[] norm = bank.GetBuffer(KeyCategory.Normal, false, 0.35, 0x45);
                    float[] space = bank.GetBuffer(KeyCategory.Space, false, 0.5, 0x20);
                    float[] enter = bank.GetBuffer(KeyCategory.Enter, false, 0.9, 0x0D);
                    float[] rel = bank.GetBuffer(KeyCategory.Normal, true, 0.35, 0x45);
                    if (norm == null || norm.Length == 0 || space == null || enter == null || rel == null)
                    {
                        Console.Error.WriteLine("FAIL: Empty buffer for profile " + p.Id);
                        return 1;
                    }
                    for (int m = 0; m < mouseKinds.Length; m++)
                    {
                        float[] md = bank.GetMouseBuffer(mouseKinds[m], false);
                        float[] mu = bank.GetMouseBuffer(mouseKinds[m], true);
                        if (md == null || md.Length == 0 || mu == null || mu.Length == 0)
                        {
                            Console.Error.WriteLine("FAIL: Empty mouse buffer for " + mouseKinds[m]);
                            return 1;
                        }
                    }
                }

                // 2. Verify keyboard spatial layout & board flex
                KeyInfo leftQ = KeyLayout.Info(0x51);
                KeyInfo centerG = KeyLayout.Info(0x47);
                KeyInfo rightP = KeyLayout.Info(0x50);
                KeyInfo spaceInfo = KeyLayout.Info(0x20);
                KeyInfo enterInfo = KeyLayout.Info(0x0D);
                if (!(leftQ.X < rightP.X && centerG.CenterFlex > leftQ.CenterFlex &&
                      spaceInfo.Category == KeyCategory.Space && enterInfo.Category == KeyCategory.Enter))
                {
                    Console.Error.WriteLine("FAIL: KeyLayout mapping/flex check failed");
                    return 2;
                }

                // 3. Verify CallDetector / ContextDetector doesn't throw
                ContextState ctx = CallDetector.SampleContext();
                bool mic = ctx.MicInUse;

                // 4. Verify SoundEngine init, load, cadence/dwell play, mouse buttons, dispose
                using (var engine = new SoundEngine())
                {
                    var done = new ManualResetEvent(false);
                    engine.Load(SwitchProfile.ById("bluebird"), 0.0, delegate { done.Set(); });
                    if (!done.WaitOne(5000))
                    {
                        Console.Error.WriteLine("FAIL: SoundEngine bank load timed out");
                        return 3;
                    }
                    engine.PlayKey(0x47, true, true);
                    Thread.Sleep(35);
                    engine.PlayKey(0x47, false, true);
                    Thread.Sleep(50);
                    engine.PlayKey(0x20, true, true);
                    Thread.Sleep(40);
                    engine.PlayMouse(MouseButtonKind.Left, true, 0.2);
                    engine.PlayMouse(MouseButtonKind.Right, false, 0.8);
                }

                // 5. Verify tray icon rendering, theme, InputMonitor, and MainWindow XAML/layout
                using (Icon i1 = TrayIconRenderer.CreateKeyboardIcon(true, false))
                using (Icon i2 = TrayIconRenderer.CreateKeyboardIcon(false, true))
                {
                    if (i1.Width <= 0 || i2.Width <= 0)
                    {
                        Console.Error.WriteLine("FAIL: Tray icon size invalid");
                        return 4;
                    }
                }

                Exception uiEx = null;
                var staDone = new ManualResetEvent(false);
                var sta = new Thread(delegate()
                {
                    try
                    {
                        var app = new Application();
                        using (var model = new AppModel(app.Dispatcher))
                        {
                            var win = new MainWindow(model, delegate { });
                            win.Measure(new System.Windows.Size(620, 800));
                            win.Arrange(new Rect(0, 0, win.Width, win.DesiredSize.Height));
                            win.UpdateLayout();
                            model.Sound.Demo();
                            model.Sound.StopDemo();
                            win.Close();
                        }
                    }
                    catch (Exception ex)
                    {
                        uiEx = ex;
                    }
                    finally
                    {
                        staDone.Set();
                    }
                });
                sta.SetApartmentState(ApartmentState.STA);
                sta.Start();
                if (!staDone.WaitOne(10000) || uiEx != null)
                {
                    Console.Error.WriteLine("FAIL: UI smoke test error: " + uiEx);
                    return 5;
                }

                Console.WriteLine("SELF_TEST_OK profiles={0} micInUse={1} media={2} fullscreen={3}",
                    SwitchProfile.All.Length, mic, ctx.MediaPlaying, ctx.FullscreenActive);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL: " + ex);
                return 9;
            }
        }

        private sealed class DarkColorTable : Forms.ProfessionalColorTable
        {
            private static readonly System.Drawing.Color Bg = System.Drawing.Color.FromArgb(14, 14, 17);
            private static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(32, 32, 38);
            private static readonly System.Drawing.Color Border = System.Drawing.Color.FromArgb(46, 46, 52);

            public override System.Drawing.Color MenuBorder { get { return Border; } }
            public override System.Drawing.Color MenuItemBorder { get { return Hover; } }
            public override System.Drawing.Color MenuItemSelected { get { return Hover; } }
            public override System.Drawing.Color MenuStripGradientBegin { get { return Bg; } }
            public override System.Drawing.Color MenuStripGradientEnd { get { return Bg; } }
            public override System.Drawing.Color ToolStripDropDownBackground { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientBegin { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientMiddle { get { return Bg; } }
            public override System.Drawing.Color ImageMarginGradientEnd { get { return Bg; } }
            public override System.Drawing.Color SeparatorDark { get { return Border; } }
            public override System.Drawing.Color SeparatorLight { get { return Bg; } }
            public override System.Drawing.Color CheckBackground { get { return Hover; } }
            public override System.Drawing.Color CheckSelectedBackground { get { return Hover; } }
        }

        private sealed class DarkMenuRenderer : Forms.ToolStripProfessionalRenderer
        {
            public DarkMenuRenderer() : base(new DarkColorTable()) { }

            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = System.Drawing.Color.FromArgb(245, 245, 248);
                base.OnRenderItemText(e);
            }
        }
    }
}
