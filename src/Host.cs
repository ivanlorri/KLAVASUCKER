using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Klava
{
    class RealHost : IHost
    {
        public static readonly IntPtr Magic = (IntPtr)0x4B4C4156; // marks our own injected input
        static readonly Stopwatch clock = Stopwatch.StartNew();
        Dictionary<uint, string> procs = new Dictionary<uint, string>();

        public IntPtr Foreground() { return N.GetForegroundWindow(); }

        public int LangOf(IntPtr fg)
        {
            uint pid;
            uint tid = N.GetWindowThreadProcessId(fg, out pid);
            int p = (int)((long)N.GetKeyboardLayout(tid) & 0x3FF);
            return p == 0x09 ? Lay.EN : p == 0x19 ? Lay.RU : -1;
        }

        public string ProcessOf(IntPtr fg)
        {
            uint pid;
            N.GetWindowThreadProcessId(fg, out pid);
            string name;
            if (procs.TryGetValue(pid, out name)) return name;
            try { name = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
            catch { name = null; }
            if (procs.Count > 500) procs.Clear();
            procs[pid] = name;
            return name;
        }

        static N.INPUT Key(ushort vk, ushort scan, uint flags)
        {
            N.INPUT i = new N.INPUT();
            i.type = 1;
            // real scan codes too: some apps look at them, not only at the virtual key
            if (vk != 0 && scan == 0) scan = (ushort)N.MapVirtualKey(vk, 0);
            i.u.ki.wVk = vk; i.u.ki.wScan = scan; i.u.ki.dwFlags = flags; i.u.ki.extra = Magic;
            return i;
        }

        static void Send(List<N.INPUT> list)
        {
            if (list.Count == 0) return;
            N.SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(N.INPUT)));
        }

        public void Replace(int backspaces, string text)
        {
            List<N.INPUT> l = new List<N.INPUT>();
            for (int i = 0; i < backspaces; i++) { l.Add(Key(0x08, 0, 0)); l.Add(Key(0x08, 0, N.KEYEVENTF_KEYUP)); }
            foreach (char c in text)
            {
                if (c == ' ') { l.Add(Key(0x20, 0, 0)); l.Add(Key(0x20, 0, N.KEYEVENTF_KEYUP)); }
                else if (c == '\r') { l.Add(Key(0x0D, 0, 0)); l.Add(Key(0x0D, 0, N.KEYEVENTF_KEYUP)); }
                else { l.Add(Key(0, c, N.KEYEVENTF_UNICODE)); l.Add(Key(0, c, N.KEYEVENTF_UNICODE | N.KEYEVENTF_KEYUP)); }
            }
            Send(l);
        }

        public static IntPtr FindLayout(int lang)
        {
            IntPtr[] list = new IntPtr[32];
            int n = N.GetKeyboardLayoutList(list.Length, list);
            int want = lang == Lay.EN ? 0x09 : 0x19;
            for (int i = 0; i < n; i++) if (((long)list[i] & 0x3FF) == want) return list[i];
            return IntPtr.Zero;
        }

        public static bool HasLayouts() { return FindLayout(Lay.EN) != IntPtr.Zero && FindLayout(Lay.RU) != IntPtr.Zero; }

        public void SwitchLayout(IntPtr fg, int lang)
        {
            IntPtr hkl = FindLayout(lang);
            if (hkl != IntPtr.Zero && fg != IntPtr.Zero) N.PostMessage(fg, N.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
        }

        public long Now() { return clock.ElapsedMilliseconds; }

        public void Defer(int ms, Action a)
        {
            Timer t = new Timer();
            t.Interval = Math.Max(1, ms);
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); a(); };
            t.Start();
        }

        public bool CapsOn() { return (N.GetKeyState(0x14) & 1) != 0; }

        public bool ModifiersDown()
        {
            foreach (int vk in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 0x13, 0x91 })
                if ((N.GetAsyncKeyState(vk) & 0x8000) != 0) return true;
            return false;
        }

        public void SendCtrl(char key)
        {
            List<N.INPUT> l = new List<N.INPUT>();
            // if Shift is still physically held, release it for the app, or Ctrl+C turns into Ctrl+Shift+C
            foreach (ushort m in new ushort[] { 0xA0, 0xA1 })
                if ((N.GetAsyncKeyState(m) & 0x8000) != 0) l.Add(Key(m, 0, N.KEYEVENTF_KEYUP));
            l.Add(Key(0x11, 0, 0)); l.Add(Key((ushort)key, 0, 0));
            l.Add(Key((ushort)key, 0, N.KEYEVENTF_KEYUP)); l.Add(Key(0x11, 0, N.KEYEVENTF_KEYUP));
            Send(l);
        }

        public object SaveClipboard()
        {
            try
            {
                IDataObject d = Clipboard.GetDataObject();
                if (d == null) return null;
                DataObject copy = new DataObject();
                foreach (string f in d.GetFormats(false))
                {
                    try { object v = d.GetData(f, false); if (v != null) copy.SetData(f, false, v); } catch { }
                }
                return copy;
            }
            catch { return null; }
        }

        public void RestoreClipboard(object saved)
        {
            try
            {
                if (saved == null) Clipboard.Clear();
                else Clipboard.SetDataObject(saved, true, 3, 50);
            }
            catch { }
        }

        public void ClearClipboard() { try { Clipboard.Clear(); } catch { } }

        public string ClipboardText()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
            catch { return null; }
        }

        public void SetClipboardText(string s) { try { Clipboard.SetDataObject(s, true, 5, 40); } catch { } }
    }

    // Keeps the chosen layout in programs set to "always EN / always RU":
    // switches on focus and switches back if the user changes it there.
    class LayoutGuard
    {
        Settings S;
        RealHost host;
        Timer timer = new Timer();
        IntPtr lastFg;
        long lastPost = -10000;

        public LayoutGuard(Settings s, RealHost h)
        {
            S = s; host = h;
            timer.Interval = 250;
            timer.Tick += (o, e) => Tick();
            timer.Start();
        }

        void Tick()
        {
            if (S.AppLang.Count == 0) return;
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            string p = host.ProcessOf(fg);
            int want;
            if (p == null || !S.AppLang.TryGetValue(p, out want)) { lastFg = IntPtr.Zero; return; }
            if (host.LangOf(fg) == want) return;
            long now = host.Now();
            if (fg == lastFg && now - lastPost < 800) return; // give the window time to apply it
            host.SwitchLayout(fg, want);
            lastFg = fg; lastPost = now;
        }
    }

    class Hooks : IDisposable
    {
        Engine eng;
        N.HookProc kbProc, msProc;
        IntPtr kbHook, msHook;

        public Hooks(Engine e)
        {
            eng = e;
            kbProc = Kb; msProc = Ms;
            IntPtr mod = N.GetModuleHandle(null);
            kbHook = N.SetWindowsHookEx(N.WH_KEYBOARD_LL, kbProc, mod, 0);
            msHook = N.SetWindowsHookEx(N.WH_MOUSE_LL, msProc, mod, 0);
        }

        public bool Ok { get { return kbHook != IntPtr.Zero; } }

        IntPtr Kb(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                try
                {
                    N.KBDLLHOOKSTRUCT k = (N.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(N.KBDLLHOOKSTRUCT));
                    int msg = (int)w;
                    bool down = msg == N.WM_KEYDOWN || msg == N.WM_SYSKEYDOWN;
                    eng.Track((int)k.vkCode, down);
                    if (k.extra != RealHost.Magic && eng.Key((int)k.vkCode, down)) return (IntPtr)1;
                }
                catch { }
            }
            return N.CallNextHookEx(kbHook, code, w, l);
        }

        IntPtr Ms(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = (int)w;
                if (msg == N.WM_LBUTTONDOWN || msg == N.WM_RBUTTONDOWN || msg == N.WM_MBUTTONDOWN || msg == N.WM_XBUTTONDOWN)
                {
                    try { eng.Mouse(); } catch { }
                }
            }
            return N.CallNextHookEx(msHook, code, w, l);
        }

        public void Dispose()
        {
            if (kbHook != IntPtr.Zero) N.UnhookWindowsHookEx(kbHook);
            if (msHook != IntPtr.Zero) N.UnhookWindowsHookEx(msHook);
            kbHook = msHook = IntPtr.Zero;
        }
    }
}
