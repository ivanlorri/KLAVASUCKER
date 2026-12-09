using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Klava
{
    static class Installer
    {
        public const string Name = "KLAVASUCKER";
        public const string Version = "0.2.0";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KLAVASUCKER";

        public static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, Name + ".exe"); } }
        public static string CurrentExe { get { return Application.ExecutablePath; } }
        static string Shortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); } }

        public static bool IsInstalledCopy
        {
            get { return string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase); }
        }
        public static bool IsInstalled { get { return File.Exists(InstalledExe); } }

        public static bool AutoStart
        {
            get
            {
                try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Name) != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue(Name, "\"" + CurrentExe + "\" --tray");
                        else k.DeleteValue(Name, false);
                    }
                }
                catch { }
            }
        }

        public static void Install()
        {
            Directory.CreateDirectory(InstallDir);
            for (int i = 0; ; i++)
            {
                try { File.Copy(CurrentExe, InstalledExe, true); break; }
                catch (IOException) { if (i > 30) throw; System.Threading.Thread.Sleep(100); }
            }
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic lnk = sh.CreateShortcut(Shortcut);
                lnk.TargetPath = InstalledExe;
                lnk.WorkingDirectory = InstallDir;
                lnk.Description = "Автопереключение раскладки";
                lnk.Save();
            }
            catch { }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstKey))
            {
                k.SetValue("DisplayName", Name);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", Name);
                k.SetValue("DisplayIcon", InstalledExe);
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + InstalledExe + "\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                k.SetValue(Name, "\"" + InstalledExe + "\" --tray");
        }

        public static void Uninstall()
        {
            try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue(Name, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstKey, false); } catch { }
            try { if (File.Exists(Shortcut)) File.Delete(Shortcut); } catch { }
            try { if (Directory.Exists(Settings.Dir)) Directory.Delete(Settings.Dir, true); } catch { }
            // the exe can't delete itself while running: let cmd do it a moment later
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + InstallDir + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
        }
    }

    // Small dark dialog: icon, title, text, two buttons
    class Dlg : Form
    {
        string title, body;
        Btn yes, no;
        Bitmap icon;

        Dlg(string title, string body, string yesText, string noText)
        {
            this.title = title; this.body = body;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = T.Side;
            ShowInTaskbar = true;
            Text = Installer.Name;
            Icon = IconArt.MakeIcon(32, true, false);
            DoubleBuffered = true;
            int w = T.D(460);
            int textH = T.Measure(body, T.F(9.75f), w - T.D(56));
            ClientSize = new Size(w, T.D(150) + textH);
            icon = IconArt.Draw(T.D(44), true, false);

            yes = new Btn(yesText, true); yes.BackColor = T.Side;
            yes.Size = new Size(T.D(150), T.D(40));
            yes.Location = new Point(w - T.D(28) - yes.Width, ClientSize.Height - T.D(28) - yes.Height);
            yes.Click += (s, e) => { DialogResult = DialogResult.Yes; Close(); };
            Controls.Add(yes);
            if (noText != null)
            {
                no = new Btn(noText, false); no.BackColor = T.Side;
                no.Size = new Size(T.D(150), T.D(40));
                no.Location = new Point(yes.Left - T.D(10) - no.Width, yes.Top);
                no.Click += (s, e) => { DialogResult = DialogResult.No; Close(); };
                Controls.Add(no);
            }
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { N.ReleaseCapture(); N.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } };
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.No; Close(); } };
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            MainForm.RoundCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            g.DrawImage(icon, T.D(28), T.D(28));
            T.Txt(g, title, T.F(13f, true), T.D(86), T.D(30), T.Text);
            T.Txt(g, Installer.Name + "  " + Installer.Version, T.F(8.5f), T.D(87), T.D(56), T.Dim);
            T.Txt(g, body, T.F(9.75f), new Rectangle(T.D(28), T.D(92), ClientSize.Width - T.D(56), ClientSize.Height), T.Sub, TextFormatFlags.WordBreak);
            using (Pen p = new Pen(T.Line2)) g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        public static bool Ask(string title, string body, string yesText, string noText)
        {
            using (Dlg d = new Dlg(title, body, yesText, noText)) return d.ShowDialog() == DialogResult.Yes;
        }
    }
}
