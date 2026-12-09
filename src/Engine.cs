using System;
using System.Collections.Generic;

namespace Klava
{
    interface IHost
    {
        IntPtr Foreground();
        int LangOf(IntPtr fg);                 // Lay.EN / Lay.RU / -1
        string ProcessOf(IntPtr fg);
        void Replace(int backspaces, string text); // ' ' = Space key, '\r' = Enter key
        void SwitchLayout(IntPtr fg, int lang);
        long Now();
        void Defer(int ms, Action a);
        bool CapsOn();
        bool ModifiersDown();
        void SendCtrl(char key);
        object SaveClipboard();
        void RestoreClipboard(object saved);
        void ClearClipboard();
        string ClipboardText();
        void SetClipboardText(string s);
    }

    class Engine
    {
        public Settings S;
        Spell sp;
        IHost H;

        Word cur, prev;
        string trail = "";              // what was typed after prev (spaces, ". ")
        bool lsh, rsh, lct, rct, lal, ral, lwn, rwn, caps, capsHeld;
        bool capNext, dsArmed;
        long dsTick;
        IntPtr lastFg = IntPtr.Zero;
        bool excluded;
        bool shiftClean, shiftHeld;
        long shiftDownTick, lastShiftTap = -100000;
        int forcedLang = -1;
        long forcedUntil;
        IntPtr forcedFg;
        bool selBusy;

        public bool Capturing;          // settings window is recording a hotkey
        public event Action Changed;    // enabled / counters changed

        public Engine(Settings s, Spell spell, IHost host)
        {
            S = s; sp = spell; H = host;
            sp.User = s.MyWords;
            caps = H.CapsOn();
        }

        bool Shift { get { return lsh || rsh; } }
        bool Ctrl { get { return lct || rct; } }
        bool Alt { get { return lal || ral; } }
        bool Win { get { return lwn || rwn; } }
        int Mods { get { return (Alt ? Hotkey.ALT : 0) | (Ctrl ? Hotkey.CTRL : 0) | (Shift ? Hotkey.SHIFT : 0) | (Win ? Hotkey.WIN : 0); } }

        static bool IsModifier(int vk)
        {
            return vk == 0x10 || vk == 0x11 || vk == 0x12 || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C;
        }

        public void Track(int vk, bool down)
        {
            switch (vk)
            {
                case 0xA0: case 0x10: lsh = down; break;
                case 0xA1: rsh = down; break;
                case 0xA2: case 0x11: lct = down; break;
                case 0xA3: rct = down; break;
                case 0xA4: case 0x12: lal = down; break;
                case 0xA5: ral = down; break;
                case 0x5B: lwn = down; break;
                case 0x5C: rwn = down; break;
            }
        }

        void Fire() { if (Changed != null) Changed(); }

        public void Reset()
        {
            cur = null; prev = null; trail = ""; capNext = false; dsArmed = false;
        }

        public void Mouse() { Reset(); }

        // returns true = swallow the key
        public bool Key(int vk, bool down)
        {
            if (vk == 0x14) { if (down && !capsHeld) caps = !caps; capsHeld = down; return false; }
            bool isShift = vk == 0xA0 || vk == 0xA1 || vk == 0x10;

            if (!down)
            {
                if (isShift && shiftHeld)
                {
                    shiftHeld = false;
                    long now = H.Now();
                    if (shiftClean && now - shiftDownTick < 350)
                    {
                        if (S.DoubleShift && !Capturing && now - lastShiftTap <= 450) { lastShiftTap = -100000; ConvertLast(); }
                        else lastShiftTap = now;
                    }
                    else lastShiftTap = -100000;
                    shiftClean = false;
                }
                return false;
            }

            if (isShift)
            {
                if (!shiftHeld) { shiftHeld = true; shiftDownTick = H.Now(); shiftClean = !(Ctrl || Alt || Win); }
                return false;
            }
            shiftClean = false;
            lastShiftTap = -100000;
            if (Capturing || IsModifier(vk)) return false;

            int nvk = vk == 0x03 ? 0x13 : vk;   // Ctrl+Pause arrives as VK_CANCEL
            int m = Mods;
            if (S.HkLast.Matches(nvk, m)) { ConvertLast(); return true; }
            if (S.HkSel.Matches(nvk, m)) { ConvertSelection(); return true; }
            if (S.HkToggle.Matches(nvk, m)) { Toggle(); return true; }

            IntPtr fg = H.Foreground();
            if (fg != lastFg) { Reset(); lastFg = fg; excluded = IsExcluded(fg); }
            if (excluded) return false;
            if (Ctrl || Alt || Win) { Reset(); return false; }

            if (vk == 0x20) return Boundary(' ', fg);
            if (vk == 0x0D) return Boundary('\r', fg);
            if (vk == 0x08) { Backspace(); return false; }
            if (Lay.Has(vk)) return Char(vk, fg);
            Reset();
            return false;
        }

        bool IsExcluded(IntPtr fg)
        {
            string p = H.ProcessOf(fg);
            if (p == null) return false;
            p = p.ToLowerInvariant();
            // programs with a fixed layout are not auto-corrected: the layout there is always right
            return S.Apps.Contains(p) || S.AppLang.ContainsKey(p);
        }

        int Lang(IntPtr fg)
        {
            int l = H.LangOf(fg);
            if (forcedLang >= 0)
            {
                if (fg == forcedFg && H.Now() < forcedUntil && l != forcedLang) return forcedLang;
                forcedLang = -1;
            }
            return l;
        }

        void SetLang(IntPtr fg, int lang)
        {
            H.SwitchLayout(fg, lang);
            forcedLang = lang; forcedFg = fg; forcedUntil = H.Now() + 1500;
        }

        bool Char(int vk, IntPtr fg)
        {
            int lang = Lang(fg);
            if (lang < 0) { Reset(); return false; }
            if (cur != null && cur.Lang != lang) { cur = null; prev = null; trail = ""; }
            if (cur == null)
            {
                cur = new Word(); cur.Lang = lang;
                if (prev != null && trail.Length == 0) prev = null;
            }
            dsArmed = false;
            Stroke st = new Stroke(vk, Shift, caps);
            if (capNext)
            {
                capNext = false;
                if (S.Enabled && Lay.IsLetter(vk, lang) && !(st.Shift ^ st.Caps))
                {
                    st.Shift = !st.Shift;
                    cur.Keys.Add(st);
                    H.Replace(0, Lay.Ch(st, lang).ToString());
                    return true;
                }
            }
            cur.Keys.Add(st);
            if (cur.Keys.Count > 64) Reset();
            return false;
        }

        bool Boundary(char ch, IntPtr fg)
        {
            long now = H.Now();
            if (cur != null && cur.Keys.Count > 0)
            {
                Word w = cur; cur = null;
                bool handled = S.Enabled && AutoFix(w, ch, fg);
                capNext = false;
                if (ch == '\r') { prev = null; trail = ""; dsArmed = false; return handled; }
                prev = w; trail = " "; dsArmed = true; dsTick = now;
                return handled;
            }
            if (ch == '\r') { Reset(); return false; }
            if (dsArmed && S.Enabled && S.DoubleSpaceDot && prev != null && trail == " " && now - dsTick <= 700 && EndsWithWordChar(prev))
            {
                H.Replace(1, ". ");
                trail = ". "; dsArmed = false; capNext = S.CapAfterDot;
                return true;
            }
            dsArmed = false;
            if (prev != null) { trail += " "; if (trail.Length > 4) { prev = null; trail = ""; } }
            return false;
        }

        static bool EndsWithWordChar(Word w)
        {
            string t = Lay.Text(w.Keys, w.Lang);
            return t.Length > 0 && char.IsLetterOrDigit(t[t.Length - 1]);
        }

        void Backspace()
        {
            capNext = false; dsArmed = false;
            if (cur != null && cur.Keys.Count > 0)
            {
                cur.Keys.RemoveAt(cur.Keys.Count - 1);
                if (cur.Keys.Count == 0) cur = null;
                return;
            }
            if (prev != null && trail.Length > 0)
            {
                trail = trail.Substring(0, trail.Length - 1);
                if (trail.Length == 0) { cur = prev; prev = null; }
                return;
            }
            Reset();
        }

        static bool HasDigit(string s) { foreach (char c in s) if (char.IsDigit(c)) return true; return false; }

        static int Letters(string s) { int n = 0; foreach (char c in s) if (char.IsLetter(c)) n++; return n; }

        // a = what is on screen (layout la), b = same keys in layout lb
        public bool ShouldConvert(string a, int la, string b, int lb)
        {
            if (HasDigit(a) || HasDigit(b)) return false;
            string na = Spell.Norm(a, la), nb = Spell.Norm(b, lb);
            if (nb.Length == 0) return false;
            if (S.Exceptions.Contains(na) || S.Exceptions.Contains(a.ToLowerInvariant())) return false;
            if (nb.Length == 1 && !S.ShortWords) return false;
            bool ka = sp.Known(a, la), kb = sp.Known(b, lb);
            if (kb && !ka) return true;
            if (kb && ka) return nb.Length >= 2 && sp.Common(nb, lb) && !sp.Common(na, la);
            if (!ka && !kb) return Letters(nb) >= 4 && !Spell.Plausible(a, la) && Spell.Plausible(b, lb);
            return false;
        }

        bool PrevNeedsFix(Word p)
        {
            int la = p.Lang, lb = 1 - la;
            string pa = Lay.Text(p.Keys, la), pb = Lay.Text(p.Keys, lb);
            if (HasDigit(pa) || HasDigit(pb)) return false;
            string na = Spell.Norm(pa, la), nb = Spell.Norm(pb, lb);
            if (nb.Length == 0 || S.Exceptions.Contains(na)) return false;
            if (sp.Known(pa, la) && !(sp.Common(nb, lb) && !sp.Common(na, la))) return false;
            if (sp.Known(pb, lb)) return true;
            return !Spell.Plausible(pa, la) && Spell.Plausible(pb, lb);
        }

        bool AutoFix(Word w, char ch, IntPtr fg)
        {
            int la = w.Lang, lb = 1 - la;
            string a = Lay.Text(w.Keys, la), b = Lay.Text(w.Keys, lb);
            if (!ShouldConvert(a, la, b, lb)) return false;
            int del = a.Length; string ins = b;
            if (S.FixPrev && prev != null && !prev.Auto && !prev.Locked && prev.Lang == la && trail.Length > 0 && PrevNeedsFix(prev))
            {
                string pa = Lay.Text(prev.Keys, la), pb = Lay.Text(prev.Keys, lb);
                del += trail.Length + pa.Length;
                ins = pb + trail + b;
                prev.Lang = lb; prev.Auto = true;
            }
            w.Lang = lb; w.Auto = true;
            H.Replace(del, ins + ch);
            SetLang(fg, lb);
            S.AddCount();
            Fire();
            return true;
        }

        // Pause: convert the word being typed, or the last one (also undoes an automatic fix)
        public void ConvertLast()
        {
            IntPtr fg = H.Foreground();
            if (fg != lastFg) { Reset(); lastFg = fg; excluded = IsExcluded(fg); return; }
            Word w; string tr = "";
            if (cur != null && cur.Keys.Count > 0) w = cur;
            else if (prev != null && trail.Length > 0) { w = prev; tr = trail; }
            else return;
            int la = w.Lang, lb = 1 - la;
            string a = Lay.Text(w.Keys, la), b = Lay.Text(w.Keys, lb);
            if (w.Auto)
            {
                string orig = Spell.Norm(b, lb);
                if (orig.Length > 0) S.Exceptions.Add(orig);
                w.Auto = false;
            }
            else
            {
                S.AddCount();
                // fixed by hand a word the dictionaries don't know: remember it for next time
                string nb = Spell.Norm(b, lb);
                if (nb.Length > 1 && !sp.Known(b, lb) && !S.Exceptions.Contains(nb)) S.MyWords.Add(nb);
            }
            w.Locked = true;
            H.Replace(a.Length + tr.Length, b + tr);
            w.Lang = lb;
            capNext = false; dsArmed = false;
            SetLang(fg, lb);
            Fire();
        }

        public void Toggle()
        {
            S.Enabled = !S.Enabled;
            Reset();
            Fire();
        }

        // Shift+Pause: convert selected text through the clipboard
        public void ConvertSelection()
        {
            Log.W("selection: hotkey pressed" + (selBusy ? " (busy, ignored)" : ""));
            if (selBusy) return;
            selBusy = true;
            Reset();
            IntPtr fg = H.Foreground();
            SelWaitMods(fg, 0);
        }

        void SelWaitMods(IntPtr fg, int tries)
        {
            if (H.ModifiersDown() && tries < 200) { H.Defer(15, () => SelWaitMods(fg, tries + 1)); return; }
            Log.W("selection: keys released after " + (tries * 15) + " ms, fg=" + H.ProcessOf(fg));
            object saved = H.SaveClipboard();
            H.ClearClipboard();
            H.SendCtrl('C');
            H.Defer(40, () => SelRead(fg, saved, 0));
        }

        void SelRead(IntPtr fg, object saved, int tries)
        {
            string t = H.ClipboardText();
            if (string.IsNullOrEmpty(t) && tries < 24) { H.Defer(25, () => SelRead(fg, saved, tries + 1)); return; }
            if (string.IsNullOrEmpty(t))
            {
                Log.W("selection: app gave no text to the clipboard");
                H.RestoreClipboard(saved); selBusy = false; return;
            }
            int from = Lay.Dominant(t), to = 1 - from;
            Log.W("selection: got " + t.Length + " chars, converting " + (from == Lay.EN ? "EN->RU" : "RU->EN"));
            H.SetClipboardText(Lay.ConvertText(t, from, to));
            H.SendCtrl('V');
            SetLang(fg, to);
            S.AddCount();
            Fire();
            H.Defer(500, () => { H.RestoreClipboard(saved); selBusy = false; });
        }
    }
}
