using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Klava
{
    // Checks GitHub Releases for a newer version, downloads it, verifies the SHA-256 and swaps the exe.
    static class Updater
    {
        public const string Repo = "ivanlorri/KLAVASUCKER";
        public static string ReleasesPage { get { return "https://github.com/" + Repo + "/releases/latest"; } }

        public enum State { Idle, Checking, UpToDate, Downloading, Ready, Failed }
        public static State Status = State.Idle;
        public static string Latest = "";      // version found on GitHub
        public static string Error = "";
        public static event Action Changed;    // raised on a worker thread

        static int busy;

        static void Set(State s)
        {
            Status = s;
            Action c = Changed;
            if (c != null) try { c(); } catch { }
        }

        public static int Compare(string a, string b)
        {
            int[] x = Parse(a), y = Parse(b);
            for (int i = 0; i < 3; i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            return 0;
        }

        static int[] Parse(string v)
        {
            int[] r = new int[3];
            string[] p = v.Trim().TrimStart('v', 'V').Split('.');
            for (int i = 0; i < 3 && i < p.Length; i++) int.TryParse(Regex.Match(p[i], @"^\d+").Value, out r[i]);
            return r;
        }

        static WebClient Client()
        {
            WebClient w = new WebClient();
            w.Headers[HttpRequestHeader.UserAgent] = "KLAVASUCKER-updater";
            w.Encoding = Encoding.UTF8;
            return w;
        }

        // Runs in the background. apply=true: download and swap if newer (only for the installed copy).
        public static void CheckAsync(bool apply, Action<string> updated)
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            Thread t = new Thread(() =>
            {
                try { Check(apply, updated); }
                catch (Exception ex) { Error = ex.Message; Log.W("update: " + ex.Message); Set(State.Failed); }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void Check(bool apply, Action<string> updated)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            Set(State.Checking);
            string json;
            using (WebClient w = Client())
            {
                w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                json = w.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest");
            }
            Latest = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value.TrimStart('v', 'V');
            if (Latest.Length == 0 || Compare(Latest, Installer.Version) <= 0) { Set(State.UpToDate); return; }
            Log.W("update: found " + Latest + " (have " + Installer.Version + ")");
            if (!apply) { Set(State.Ready); return; }

            string exeUrl = Asset(json, "KLAVASUCKER.exe"), shaUrl = Asset(json, "KLAVASUCKER.exe.sha256");
            if (exeUrl == null || shaUrl == null) throw new Exception("в релизе нет exe или контрольной суммы");

            Set(State.Downloading);
            string dir = Installer.InstallDir;
            string fresh = Path.Combine(dir, "KLAVASUCKER.new.exe");
            string expected;
            using (WebClient w = Client())
            {
                expected = w.DownloadString(shaUrl).Trim().Split(' ', '\t', '\r', '\n')[0].ToLowerInvariant();
                w.DownloadFile(exeUrl, fresh);
            }
            string actual;
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(fresh))
                actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            if (actual != expected || new FileInfo(fresh).Length < 50 * 1024)
            {
                File.Delete(fresh);
                throw new Exception("контрольная сумма не совпала, обновление отменено");
            }

            // a running exe can't be overwritten, but it can be renamed
            string exe = Installer.InstalledExe, old = Path.Combine(dir, "KLAVASUCKER.old.exe");
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            File.Move(fresh, exe);
            Log.W("update: installed " + Latest);
            Set(State.Ready);
            if (updated != null) updated(exe);
        }

        static string Asset(string json, string name)
        {
            Match m = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*/" + Regex.Escape(name) + ")\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        // remove the previous exe left after an update
        public static void Cleanup()
        {
            try
            {
                string old = Path.Combine(Installer.InstallDir, "KLAVASUCKER.old.exe");
                for (int i = 0; i < 20 && File.Exists(old); i++)
                {
                    try { File.Delete(old); } catch { Thread.Sleep(250); }
                }
            }
            catch { }
        }
    }
}
