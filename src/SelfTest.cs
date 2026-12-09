using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Klava
{
    // Simulated text field + keyboard to check the engine without touching the real system.
    class FakeHost : IHost
    {
        public StringBuilder Text = new StringBuilder();
        public int CurLang;
        public long T;
        public IntPtr Foreground() { return (IntPtr)1; }
        public int LangOf(IntPtr fg) { return CurLang; }
        public string ProcessOf(IntPtr fg) { return "notepad"; }
        public void Replace(int bs, string text)
        {
            for (int i = 0; i < bs && Text.Length > 0; i++) Text.Length--;
            Text.Append(text.Replace('\r', '\n'));
        }
        public void SwitchLayout(IntPtr fg, int lang) { CurLang = lang; }
        public long Now() { return T; }
        public void Defer(int ms, Action a) { a(); }
        public bool CapsOn() { return false; }
        public bool ModifiersDown() { return false; }
        public void SendCtrl(char key) { }
        public object SaveClipboard() { return null; }
        public void RestoreClipboard(object saved) { }
        public void ClearClipboard() { }
        public string ClipboardText() { return null; }
        public void SetClipboardText(string s) { }
    }

    static class SelfTest
    {
        static FakeHost h;
        static Engine e;

        static void Press(int vk, bool shift)
        {
            h.T += 120;
            if (shift) { e.Track(0xA0, true); e.Key(0xA0, true); }
            e.Track(vk, true);
            bool blocked = e.Key(vk, true);
            if (!blocked)
            {
                if (vk == 0x20) h.Text.Append(' ');
                else if (vk == 0x0D) h.Text.Append('\n');
                else if (vk == 0x08) { if (h.Text.Length > 0) h.Text.Length--; }
                else if (Lay.Has(vk)) h.Text.Append(Lay.Ch(vk, shift, false, h.CurLang));
            }
            e.Track(vk, false); e.Key(vk, false);
            if (shift) { e.Track(0xA0, false); e.Key(0xA0, false); }
        }

        // keys: string written as it would look in layout `asLang`; '~' = backspace, '\n' = enter, '#' = Pause
        static void Type(string keys, int asLang)
        {
            foreach (char c in keys)
            {
                if (c == ' ') Press(0x20, false);
                else if (c == '\n') Press(0x0D, false);
                else if (c == '~') Press(0x08, false);
                else if (c == '#') Press(0x13, false);
                else
                {
                    int[] k = Lay.KeyFor(c, asLang);
                    if (k == null) throw new Exception("no key for " + c);
                    Press(k[0], k[1] == 1);
                }
            }
        }

        static int pass, fail;
        static StringBuilder log = new StringBuilder();

        static void Case(Spell sp, string name, int startLang, string keys, int keysLang, string expect, Action<Settings> cfg)
        {
            Settings s = new Settings();
            if (cfg != null) cfg(s);
            h = new FakeHost(); h.CurLang = startLang;
            e = new Engine(s, sp, h);
            Type(keys, keysLang);
            string got = h.Text.ToString().Replace("\n", "\\n");
            bool ok = got == expect;
            if (ok) pass++; else fail++;
            log.AppendLine((ok ? "OK   " : "FAIL ") + name + "  =>  [" + got + "]" + (ok ? "" : "  expected [" + expect + "]"));
        }

        public static int Run(string outPath)
        {
            Spell sp = new Spell();
            log.AppendLine("spell en=" + sp.HasEn + " ru=" + sp.HasRu);
            int EN = Lay.EN, RU = Lay.RU;
            // keys are given as the user *meant* them in keysLang? No: as physical keys written in keysLang.
            Case(sp, "en->ru phrase", EN, "ghbdtn rfr ltkf ", EN, "привет как дела ", null);
            Case(sp, "ru->en phrase", RU, "hello world ", EN, "hello world ", null);
            Case(sp, "normal english", EN, "hello world ", EN, "hello world ", null);
            Case(sp, "normal russian", RU, "привет мир ", RU, "привет мир ", null);
            Case(sp, "double space dot + capital", EN, "Ghbdtn  vbh ", EN, "Привет. Мир ", null);
            Case(sp, "double space off", EN, "Ghbdtn  vbh ", EN, "Привет  мир ", s => s.DoubleSpaceDot = false);
            Case(sp, "single letter z", EN, "z gjqle ", EN, "я пойду ", null);
            Case(sp, "single letter off, prev fix", EN, "z gjqle ", EN, "я пойду ", s => s.ShortWords = false);
            Case(sp, "ns -> ты", EN, "ns ult ", EN, "ты где ", null);
            Case(sp, "undo with Pause + exception", EN, "ns #ns ", EN, "ns ns ", null);
            Case(sp, "manual Pause on unknown", EN, "ghbdtnbrb#", EN, "приветики", null);
            Case(sp, "backspace inside word", EN, "ghbdtx~n ", EN, "привет ", null);
            Case(sp, "punctuation key letters", EN, "nt[ybxtcrbq ", EN, "технический ", null);
            Case(sp, "comma at end", EN, "ckjdj? ", EN, "слово, ", null);
            Case(sp, "enter boundary", EN, "ghbdtn\n", EN, "привет\\n", null);
            Case(sp, "html stays", EN, "html git ", EN, "html git ", null);
            Case(sp, "code-ish stays", EN, "x = y2 ", EN, "x = y2 ", null);
            Case(sp, "unknown slang fallback", EN, "ghbdtnbrb ", EN, "приветики ", null);
            Case(sp, "url stays", EN, "https://site.com ", EN, "https://site.com ", null);
            Case(sp, "russian typed english", RU, "show me ", EN, "show me ", null);
            Case(sp, "caps word", EN, "GHBDTN ", EN, "ПРИВЕТ ", null);
            Case(sp, "disabled", EN, "ghbdtn ", EN, "ghbdtn ", s => s.Enabled = false);
            Case(sp, "exception word", EN, "ghbdtn ", EN, "ghbdtn ", s => s.Exceptions.Add("ghbdtn"));
            Case(sp, "dot after russian word", RU, "слово  дальше ", RU, "слово. Дальше ", null);
            Case(sp, "unknown word stays", EN, "cksi ", EN, "cksi ", null);
            Case(sp, "fixed-layout app is not corrected", EN, "ghbdtn ", EN, "ghbdtn ", s => s.AppLang["notepad"] = EN);
            Case(sp, "excluded app is not corrected", EN, "ghbdtn ", EN, "ghbdtn ", s => s.Apps.Add("notepad"));
            Case(sp, "my words: cksi -> слыш", EN, "cksi ", EN, "слыш ", s => s.MyWords.Add("слыш"));
            Settings learn = null;
            Case(sp, "pause teaches a word", EN, "cksi#", EN, "слыш", s => learn = s);
            log.AppendLine((learn.MyWords.Contains("слыш") ? "OK   " : "FAIL ") + "learned word saved");
            if (!learn.MyWords.Contains("слыш")) fail++;
            sp.User = null;
            string conv = Lay.ConvertText("Ghbdtn? rfr ltkf&", EN, RU);
            log.AppendLine((conv == "Привет, как дела?" ? "OK   " : "FAIL ") + "ConvertText => " + conv);
            string conv2 = Lay.ConvertText("Руддщ? цщкдв", RU, EN);
            log.AppendLine((conv2 == "Hello& world" ? "OK   " : "FAIL ") + "ConvertText back => " + conv2);
            log.AppendLine("pass=" + pass + " fail=" + fail);
            File.WriteAllText(outPath, log.ToString(), new UTF8Encoding(false));
            return fail;
        }
    }
}
