using System;
using System.IO;
using System.Text;

namespace Klava
{
    // Small diagnostic log: %APPDATA%\KLAVASUCKER\log.txt
    static class Log
    {
        public static bool On = true;
        public static void W(string s)
        {
            if (!On) return;
            try
            {
                string p = Path.Combine(Settings.Dir, "log.txt");
                Directory.CreateDirectory(Settings.Dir);
                if (File.Exists(p) && new FileInfo(p).Length > 200 * 1024) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n", Encoding.UTF8);
            }
            catch { }
        }
    }
}
