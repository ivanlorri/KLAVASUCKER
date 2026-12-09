using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Klava
{
    class Hotkey
    {
        public const int ALT = 1, CTRL = 2, SHIFT = 4, WIN = 8;
        public int Vk, Mods;
        public Hotkey(int vk, int mods) { Vk = vk; Mods = mods; }
        public bool Matches(int vk, int mods) { return Vk != 0 && Vk == vk && Mods == mods; }
        public bool Same(Hotkey o) { return o != null && o.Vk == Vk && o.Mods == Mods; }
        public string Save() { return Mods + "," + Vk; }
        public static Hotkey Parse(string s, Hotkey def)
        {
            try { string[] p = s.Split(','); return new Hotkey(int.Parse(p[1]), int.Parse(p[0])); }
            catch { return def; }
        }

        public override string ToString()
        {
            if (Vk == 0) return "Не задано";
            List<string> p = new List<string>();
            if ((Mods & CTRL) != 0) p.Add("Ctrl");
            if ((Mods & ALT) != 0) p.Add("Alt");
            if ((Mods & SHIFT) != 0) p.Add("Shift");
            if ((Mods & WIN) != 0) p.Add("Win");
            p.Add(KeyName(Vk));
            return string.Join(" + ", p.ToArray());
        }

        public static string KeyName(int vk)
        {
            switch (vk)
            {
                case 0x13: return "Pause";
                case 0x91: return "ScrollLock";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x20: return "Space";
                case 0x0D: return "Enter";
                case 0x09: return "Tab";
                case 0x1B: return "Esc";
                case 0x08: return "Backspace";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x25: return "←";
                case 0x26: return "↑";
                case 0x27: return "→";
                case 0x28: return "↓";
                case 0x14: return "CapsLock";
                case 0x2C: return "PrintScreen";
                case 0x5D: return "Menu";
                case 0x90: return "NumLock";
            }
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            uint ch = N.MapVirtualKey((uint)vk, 2) & 0xFFFF;
            if (ch > 32) return ((char)ch).ToString();
            return "0x" + vk.ToString("X2");
        }
    }

    class Settings
    {
        public bool Enabled = true, DoubleSpaceDot = true, CapAfterDot = true, ShortWords = true, FixPrev = true, DoubleShift = true;
        public bool NoInstallPrompt = false, AutoUpdate = true;
        public Hotkey HkLast = new Hotkey(0x13, 0), HkSel = new Hotkey(0x13, Hotkey.SHIFT), HkToggle = new Hotkey(0x13, Hotkey.CTRL);
        public SortedSet<string> Exceptions = new SortedSet<string>(), Apps = new SortedSet<string>(), MyWords = new SortedSet<string>();
        public SortedDictionary<string, int> AppLang = new SortedDictionary<string, int>(); // program -> always this layout
        public int CountTotal, countToday;
        public string CountDay = "";

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KLAVASUCKER"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }
        public int CountToday { get { return CountDay == Today ? countToday : 0; } }
        public void AddCount()
        {
            if (CountDay != Today) { CountDay = Today; countToday = 0; }
            countToday++; CountTotal++;
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "enabled": s.Enabled = v == "1"; break;
                        case "double_space_dot": s.DoubleSpaceDot = v == "1"; break;
                        case "cap_after_dot": s.CapAfterDot = v == "1"; break;
                        case "short_words": s.ShortWords = v == "1"; break;
                        case "fix_prev": s.FixPrev = v == "1"; break;
                        case "double_shift": s.DoubleShift = v == "1"; break;
                        case "no_install_prompt": s.NoInstallPrompt = v == "1"; break;
                        case "auto_update": s.AutoUpdate = v == "1"; break;
                        case "hk_last": s.HkLast = Hotkey.Parse(v, s.HkLast); break;
                        case "hk_sel": s.HkSel = Hotkey.Parse(v, s.HkSel); break;
                        case "hk_toggle": s.HkToggle = Hotkey.Parse(v, s.HkToggle); break;
                        case "count_total": int.TryParse(v, out s.CountTotal); break;
                        case "count_today": int.TryParse(v, out s.countToday); break;
                        case "count_day": s.CountDay = v; break;
                        case "word": if (v.Length > 0) s.Exceptions.Add(v); break;
                        case "app": if (v.Length > 0) s.Apps.Add(v); break;
                        case "my": if (v.Length > 0) s.MyWords.Add(v); break;
                        case "applang":
                            {
                                int bar = v.LastIndexOf('|');
                                if (bar > 0) s.AppLang[v.Substring(0, bar)] = v.Substring(bar + 1) == "ru" ? Lay.RU : Lay.EN;
                                break;
                            }
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                StringBuilder sb = new StringBuilder();
                Action<string, bool> b = (k, v) => sb.Append(k).Append('=').Append(v ? "1" : "0").Append("\r\n");
                b("enabled", Enabled); b("double_space_dot", DoubleSpaceDot); b("cap_after_dot", CapAfterDot);
                b("short_words", ShortWords); b("fix_prev", FixPrev); b("double_shift", DoubleShift);
                b("no_install_prompt", NoInstallPrompt); b("auto_update", AutoUpdate);
                sb.Append("hk_last=").Append(HkLast.Save()).Append("\r\n");
                sb.Append("hk_sel=").Append(HkSel.Save()).Append("\r\n");
                sb.Append("hk_toggle=").Append(HkToggle.Save()).Append("\r\n");
                sb.Append("count_total=").Append(CountTotal).Append("\r\n");
                sb.Append("count_today=").Append(countToday).Append("\r\n");
                sb.Append("count_day=").Append(CountDay).Append("\r\n");
                foreach (string w in Exceptions) sb.Append("word=").Append(w).Append("\r\n");
                foreach (string a in Apps) sb.Append("app=").Append(a).Append("\r\n");
                foreach (string m in MyWords) sb.Append("my=").Append(m).Append("\r\n");
                foreach (KeyValuePair<string, int> kv in AppLang)
                    sb.Append("applang=").Append(kv.Key).Append('|').Append(kv.Value == Lay.RU ? "ru" : "en").Append("\r\n");
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch { }
        }
    }
}
