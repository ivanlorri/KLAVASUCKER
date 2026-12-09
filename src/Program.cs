using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Klava
{
    static class Program
    {
        const string MutexName = "KLAVASUCKER_single_v1", ShowEvent = "KLAVASUCKER_show_v1", QuitEvent = "KLAVASUCKER_quit_v1";

        static Settings settings;
        static Engine engine;
        static Hooks hooks;
        static LayoutGuard guard;
        static MainForm form;
        static NotifyIcon tray;
        static ToolStripMenuItem trayToggle;
        static System.Windows.Forms.Timer saveTimer;
        static Icon iconOn, iconOff;

        [STAThread]
        static int Main(string[] args)
        {
            string a0 = args.Length > 0 ? args[0] : "";
            if (a0 == "--make-icon" && args.Length > 1) { IconArt.WriteIco(args[1]); return 0; }
            if (a0 == "--selftest" && args.Length > 1) return SelfTest.Run(args[1]);

            try { N.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) T.Scale = g.DpiX / 96f;

            if (a0 == "--shot" && args.Length > 1) { Shot(args[1]); return 0; }
            if (a0 == "--seltest" && args.Length > 1) { SelTest(args[1]); return 0; }
            if (a0 == "--guardtest" && args.Length > 1) { GuardTest(args[1]); return 0; }

            bool quiet = Array.IndexOf(args, "--quiet") >= 0;
            if (a0 == "--install")
            {
                SignalQuit();
                Installer.Install();
                Process.Start(Installer.InstalledExe, quiet ? "--tray" : "--first");
                return 0;
            }
            if (a0 == "--uninstall")
            {
                if (!quiet && !Dlg.Ask("Удалить KLAVASUCKER?", "Программа, её настройки и список исключений будут удалены с этого компьютера.", "Удалить", "Отмена")) return 0;
                SignalQuit();
                Installer.Uninstall();
                return 0;
            }

            settings = Settings.Load();

            // installing / updating from a downloaded exe
            if (!Installer.IsInstalledCopy && a0 != "--portable" && !settings.NoInstallPrompt)
            {
                bool update = Installer.IsInstalled;
                string text = update
                    ? "KLAVASUCKER уже установлен. Заменить установленную версию этой? Настройки сохранятся."
                    : "Программа скопируется в папку пользователя, появится в меню «Пуск» и будет тихо запускаться вместе с Windows. Права администратора не нужны.\n\nМожно и не ставить — тогда она просто поработает до перезагрузки.";
                if (Dlg.Ask(update ? "Обновить KLAVASUCKER?" : "Установить KLAVASUCKER?", text, update ? "Обновить" : "Установить", "Просто запустить"))
                {
                    SignalQuit();
                    try
                    {
                        Installer.Install();
                        Process.Start(Installer.InstalledExe, "--first");
                    }
                    catch (Exception ex)
                    {
                        Dlg.Ask("Не получилось установить", ex.Message, "Понятно", null);
                    }
                    return 0;
                }
                if (!update) { settings.NoInstallPrompt = true; settings.Save(); }
            }

            bool justUpdated = a0 == "--updated";
            using (Mutex mutex = new Mutex(false, MutexName))
            {
                bool got;
                // after an update the old copy is still closing: give it a few seconds
                try { got = mutex.WaitOne(justUpdated ? 10000 : 0); }
                catch (AbandonedMutexException) { got = true; }
                if (!got)
                {
                    try { EventWaitHandle.OpenExisting(ShowEvent).Set(); } catch { }
                    return 0;
                }
                Run(a0 == "--tray" || justUpdated, justUpdated);
                mutex.ReleaseMutex();
            }
            return 0;
        }

        static void SignalQuit()
        {
            try
            {
                EventWaitHandle q = EventWaitHandle.OpenExisting(QuitEvent);
                q.Set();
                Thread.Sleep(800);
            }
            catch { }
        }

        static void Run(bool startHidden, bool justUpdated)
        {
            Updater.Cleanup();
            Spell sp = new Spell();
            RealHost host = new RealHost();
            engine = new Engine(settings, sp, host);
            guard = new LayoutGuard(settings, host);
            form = new MainForm(engine, sp);
            IntPtr dummy = form.Handle; // create handle for hotkey checks and Invoke

            saveTimer = new System.Windows.Forms.Timer();
            saveTimer.Interval = 1500;
            saveTimer.Tick += (s, e) => { saveTimer.Stop(); settings.Save(); };
            Action queueSave = () => { saveTimer.Stop(); saveTimer.Start(); };

            iconOn = IconArt.MakeIcon(SystemInformation.SmallIconSize.Width, true, true);
            iconOff = IconArt.MakeIcon(SystemInformation.SmallIconSize.Width, false, true);

            ContextMenuStrip menu = Menus.Make();
            menu.Items.Add(Menus.Item("Открыть KLAVASUCKER", (s, e) => form.ShowWindow()));
            trayToggle = Menus.Item("Автопереключение", (s, e) => engine.Toggle());
            menu.Items.Add(trayToggle);
            ToolStripMenuItem autoUpd = Menus.Item("Автообновление", null);
            autoUpd.Checked = settings.AutoUpdate;
            autoUpd.Click += (s, e) => { settings.AutoUpdate = !settings.AutoUpdate; autoUpd.Checked = settings.AutoUpdate; settings.Save(); };
            menu.Items.Add(autoUpd);
            menu.Items.Add(Menus.Item("Проверить обновления", (s, e) => CheckUpdates(true)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Menus.Item("Выход", (s, e) => Quit()));

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) form.ShowWindow(); };
            tray.Visible = true;

            engine.Changed += () => { queueSave(); UpdateTray(); form.RefreshAll(); };
            form.SettingsChanged += () => { queueSave(); };
            UpdateTray();

            hooks = new Hooks(engine);
            if (!hooks.Ok) Dlg.Ask("Не удалось включить перехват клавиатуры", "Windows не дал поставить перехват. Попробуй перезапустить программу.", "Понятно", null);

            // other copies ask us to show the window or to quit
            EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent);
            EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
            Thread watcher = new Thread(() =>
            {
                WaitHandle[] hs = { show, quit };
                while (true)
                {
                    int i = WaitHandle.WaitAny(hs);
                    try
                    {
                        if (i == 0) form.BeginInvoke((Action)(() => form.ShowWindow()));
                        else { form.BeginInvoke((Action)Quit); return; }
                    }
                    catch { return; }
                }
            });
            watcher.IsBackground = true;
            watcher.Start();

            // updates: first check shortly after start, then every 6 hours
            Updater.Changed += () => { try { form.BeginInvoke((Action)(() => form.Invalidate())); } catch { } };
            form.CheckUpdates += () => CheckUpdates(true);
            System.Windows.Forms.Timer upd = new System.Windows.Forms.Timer();
            upd.Interval = 10 * 1000;
            upd.Tick += (s, e) => { upd.Interval = 6 * 60 * 60 * 1000; CheckUpdates(false); };
            upd.Start();
            if (justUpdated)
                tray.ShowBalloonTip(4000, "KLAVASUCKER обновлён", "Теперь версия " + Installer.Version, ToolTipIcon.None);

            if (!startHidden) form.Show();
            Application.Run();

            hooks.Dispose();
            tray.Visible = false;
            settings.Save();
        }

        // manual = asked by the user; the installed copy updates itself, a portable copy only reports
        static void CheckUpdates(bool manual)
        {
            if (!manual && !settings.AutoUpdate) return;
            bool apply = Installer.IsInstalledCopy && (settings.AutoUpdate || manual);
            Updater.CheckAsync(apply, exe =>
            {
                form.BeginInvoke((Action)(() =>
                {
                    settings.Save();
                    try { Process.Start(exe, "--updated"); } catch { return; }
                    Quit();
                }));
            });
        }

        static void UpdateTray()
        {
            tray.Icon = settings.Enabled ? iconOn : iconOff;
            tray.Text = "KLAVASUCKER — " + (settings.Enabled ? "работает" : "на паузе");
            trayToggle.Checked = settings.Enabled;
        }

        static void Quit()
        {
            settings.Save();
            if (hooks != null) hooks.Dispose();
            if (tray != null) tray.Visible = false;
            Application.Exit();
        }

        // renders the window into a PNG (used to check the design)
        static void Shot(string path)
        {
            Settings s = new Settings();
            s.CountTotal = 1284; s.AddCount();
            for (int i = 0; i < 16; i++) s.AddCount();
            s.AppLang["nuke17.0"] = Lay.EN; s.Apps.Add("cs2"); s.AppLang["telegram"] = Lay.RU;
            s.Exceptions.Add("ns"); s.Exceptions.Add("xoai");
            Spell sp = new Spell();
            Engine e = new Engine(s, sp, new RealHost());
            MainForm f = new MainForm(e, sp);
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-5000, -5000);
            f.Show();
            Application.DoEvents();
            int n = 0;
            s.MyWords.Add("слыш"); s.MyWords.Add("seedance");
            foreach (string tab in new[] { "main", "keys", "dict", "excl" })
            {
                SetTab(f, n++);
                Application.DoEvents();
                using (Bitmap b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                    b.Save(path.Replace(".png", "_" + tab + ".png"), ImageFormat.Png);
                }
            }
            using (Bitmap sheet = new Bitmap(520, 300))
            using (Graphics sg = Graphics.FromImage(sheet))
            {
                sg.Clear(Color.FromArgb(32, 32, 36));
                int sx = 10;
                foreach (int sz in new[] { 16, 24, 32, 48, 64 })
                {
                    using (Bitmap ic = IconArt.Draw(sz, true, false)) sg.DrawImage(ic, sx, 10);
                    using (Bitmap ic = IconArt.Draw(sz, true, true)) sg.DrawImage(ic, sx, 90);
                    using (Bitmap ic = IconArt.Draw(sz, false, true)) sg.DrawImage(ic, sx, 170);
                    sx += sz + 14;
                }
                using (Bitmap ic = IconArt.Draw(160, true, false)) sg.DrawImage(ic, 340, 10);
                sheet.Save(path.Replace(".png", "_icon.png"), ImageFormat.Png);
            }
            f.Dispose();
        }

        // presses Shift+Pause for real on a small window with selected text
        static void SelTest(string outPath)
        {
            Settings s = new Settings();
            Engine e = new Engine(s, new Spell(), new RealHost());
            Hooks hk = new Hooks(e);
            Form f = new Form(); f.Text = "seltest"; f.Size = new Size(500, 200); f.TopMost = true;
            TextBox tb = new TextBox(); tb.Dock = DockStyle.Fill; tb.Multiline = true; tb.Text = "Ghbdtn? rfr ltkf&";
            f.Controls.Add(tb);
            System.Text.StringBuilder log = new System.Text.StringBuilder();
            f.Shown += (o, a) =>
            {
                f.Activate(); tb.Focus(); tb.SelectAll();
                new RealHost().Defer(400, () =>
                {
                    log.AppendLine("fg is ours: " + (N.GetForegroundWindow() == f.Handle));
                    N.INPUT[] inp = new N.INPUT[4];
                    int[] vks = { 0xA0, 0x13, 0x13, 0xA0 }; uint[] fl = { 0, 0, 2, 2 };
                    for (int i = 0; i < 4; i++) { inp[i].type = 1; inp[i].u.ki.wVk = (ushort)vks[i]; inp[i].u.ki.dwFlags = fl[i]; }
                    N.SendInput(4, inp, System.Runtime.InteropServices.Marshal.SizeOf(typeof(N.INPUT)));
                    new RealHost().Defer(2500, () =>
                    {
                        log.AppendLine("text after: " + tb.Text);
                        System.IO.File.WriteAllText(outPath, log.ToString(), System.Text.Encoding.UTF8);
                        hk.Dispose(); f.Close();
                    });
                });
            };
            Application.Run(f);
        }

        // a window of this program set to "always RU": switch it to EN and see the guard bring RU back
        static void GuardTest(string outPath)
        {
            Settings s = new Settings();
            RealHost host = new RealHost();
            Form f = new Form(); f.Text = "guardtest"; f.Size = new Size(400, 150); f.TopMost = true;
            TextBox tb = new TextBox(); tb.Dock = DockStyle.Fill; f.Controls.Add(tb);
            System.Text.StringBuilder log = new System.Text.StringBuilder();
            f.Shown += (o, a) =>
            {
                f.Activate(); tb.Focus();
                s.AppLang[Process.GetCurrentProcess().ProcessName.ToLowerInvariant()] = Lay.RU;
                new LayoutGuard(s, host);
                host.Defer(800, () =>
                {
                    log.AppendLine("after focus: " + (host.LangOf(f.Handle) == Lay.RU ? "RU" : "EN"));
                    host.SwitchLayout(f.Handle, Lay.EN);
                    host.Defer(150, () =>
                    {
                        log.AppendLine("right after manual EN: " + (host.LangOf(f.Handle) == Lay.RU ? "RU" : "EN"));
                        host.Defer(1500, () =>
                        {
                            log.AppendLine("1.5 s later: " + (host.LangOf(f.Handle) == Lay.RU ? "RU" : "EN"));
                            System.IO.File.WriteAllText(outPath, log.ToString(), System.Text.Encoding.UTF8);
                            f.Close();
                        });
                    });
                });
            };
            Application.Run(f);
        }

        static void SetTab(MainForm f, int i)
        {
            foreach (Control c in f.Controls)
                foreach (Control c2 in c.Controls)
                    if (c2 is Segmented)
                    {
                        Segmented sg = (Segmented)c2;
                        sg.Selected = i;
                        System.Reflection.MethodInfo m = typeof(MainForm).GetMethod("ShowTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        m.Invoke(f, null);
                    }
        }
    }
}
