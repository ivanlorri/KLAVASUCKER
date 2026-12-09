using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Klava
{
    class Surface : Ctl
    {
        public event Action<Graphics> Painted;
        public Surface(Color bg) { BackColor = bg; }
        protected override void OnPaint(PaintEventArgs e)
        {
            T.Smooth(e.Graphics);
            if (Painted != null) Painted(e.Graphics);
        }
    }

    class MainForm : Form
    {
        Engine eng;
        Spell sp;
        Settings S { get { return eng.S; } }
        public event Action SettingsChanged;

        int W, H, TB, SX;
        Surface side, tabMain, tabKeys, tabExcl, tabDict;
        ItemList myWords;
        Input myIn;
        Segmented seg;
        TextBox test;
        Btn mainBtn;
        Link hideLink, clearLink, addApp;
        HotkeyBox[] hk = new HotkeyBox[3];
        string[] hkTitle = { "Перевести слово", "Перевести выделенное", "Включить / выключить" };
        int activeHk;
        List<Btn> chips = new List<Btn>();
        ItemList apps, words;
        Input wordIn;
        int hotBtn = -1; // 0 = minimize, 1 = close
        int titleEnd;

        public static void RoundCorners(IntPtr h)
        {
            try
            {
                int v = 2; N.DwmSetWindowAttribute(h, 33, ref v, 4);           // rounded corners (Windows 11)
                int c = 0x00332C2C; N.DwmSetWindowAttribute(h, 34, ref c, 4);  // border colour
            }
            catch { }
        }

        public MainForm(Engine e, Spell spell)
        {
            eng = e; sp = spell;
            W = T.D(1000); H = T.D(700); TB = T.D(46); SX = W - T.D(372);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, H);
            BackColor = T.Bg;
            DoubleBuffered = true;
            Text = Installer.Name;
            Icon = IconArt.MakeIcon(T.D(32), true, false);
            ShowInTaskbar = true;
            KeyPreview = true;

            BuildLeft();
            BuildSide();
            RefreshAll();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;      // drop shadow
                cp.Style |= 0x00020000;        // minimize from taskbar
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RoundCorners(Handle); }

        void Changed()
        {
            if (SettingsChanged != null) SettingsChanged();
            RefreshAll();
        }

        // ---------------- left: test field + counters ----------------

        void BuildLeft()
        {
            int x = T.D(28), w = SX - T.D(56);
            Rectangle well = WellRect();
            test = new TextBox();
            test.Multiline = true; test.AcceptsReturn = true; test.BorderStyle = BorderStyle.None;
            test.BackColor = T.Well; test.ForeColor = T.Text; test.Font = T.F(15f);
            test.ScrollBars = ScrollBars.None; test.WordWrap = true;
            test.Location = new Point(well.X + T.D(22), well.Y + T.D(20));
            test.Size = new Size(well.Width - T.D(44), well.Height - T.D(40));
            test.TextChanged += (s, e) => Invalidate(WellRect());
            Controls.Add(test);

            clearLink = new Link("Очистить");
            clearLink.BackColor = T.Bg; clearLink.Font = T.F(9f); clearLink.AutoFit();
            clearLink.Location = new Point(x + w - clearLink.Width, TB + T.D(18));
            clearLink.Click += (s, e) => { test.Clear(); test.Focus(); };
            Controls.Add(clearLink);
        }

        Rectangle WellRect() { return new Rectangle(T.D(28), TB + T.D(44), SX - T.D(56), H - TB - T.D(44) - T.D(156)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            // title bar
            // identity: bold white "KLAVA" + thin light-grey "SUCKER"
            int x = T.Spaced(g, "KLAVA", TitleBold, T.D(24), T.D(14), Color.White, T.D(1.4f));
            x = T.Spaced(g, "SUCKER", TitleThin, x + T.D(1.4f), T.D(14), Color.FromArgb(196, 196, 202), T.D(1.4f));
            x += T.D(14);
            Font bf = BadgeFont;
            Size bs = T.Measure("ALPHA", bf);
            int sw = 0;
            foreach (char ch in "ALPHA") { string t = ch.ToString(); sw += T.Measure(t + t, bf).Width - T.Measure(t, bf).Width + T.D(1); }
            int bw = sw - T.D(1) + T.D(14);
            Rectangle badge = new Rectangle(x, T.D(13), bw, T.D(20));
            T.Stroke(g, badge, T.D(4), Color.FromArgb(110, 110, 118), Math.Max(1f, T.Scale));
            T.Spaced(g, "ALPHA", bf, x + T.D(7), badge.Y + (badge.Height - bs.Height) / 2, Color.FromArgb(225, 225, 230), T.D(1));
            x += bw + T.D(14);
            T.Txt(g, Installer.Version, T.F(8.5f), x, T.D(16), T.Dim);
            titleEnd = x + T.Measure(Installer.Version, T.F(8.5f)).Width + T.D(28);
            using (SolidBrush b = new SolidBrush(T.Line)) g.FillRectangle(b, 0, TB - 1, W, 1);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 70, 80))) g.FillRectangle(b, 0, TB - 2, titleEnd, 2);

            // update status, top right (like "Скачивается 0.1.245" in SLOPSUCKER)
            string us = UpdateText();
            Size usz = T.Measure(us, T.F(8.75f));
            updRect = new Rectangle(W - T.D(92) - T.D(18) - usz.Width, (TB - usz.Height) / 2, usz.Width, usz.Height);
            bool clickable = Updater.Status != Updater.State.Checking && Updater.Status != Updater.State.Downloading;
            T.Txt(g, us, T.F(8.75f), updRect.X, updRect.Y, updHover && clickable ? T.AccentHi : T.Dim);

            // window buttons
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = WinBtn(i);
                if (hotBtn == i) using (SolidBrush b = new SolidBrush(i == 1 ? Color.FromArgb(196, 43, 28) : T.Sel)) g.FillRectangle(b, r);
                int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, k = T.D(5);
                using (Pen p = new Pen(hotBtn == i ? Color.White : T.Sub, Math.Max(1f, T.Scale)))
                {
                    if (i == 0) g.DrawLine(p, cx - k, cy, cx + k, cy);
                    else { g.DrawLine(p, cx - k, cy - k, cx + k, cy + k); g.DrawLine(p, cx - k, cy + k, cx + k, cy - k); }
                }
            }

            // test field
            T.Txt(g, "Тестовое поле  ·  попробуй напечатать «ghbdtn rfr ltkf» и пробел", T.F(9f), T.D(28), TB + T.D(18), T.Sub);
            Rectangle well = WellRect();
            T.Box(g, well, T.D(12), T.Well, T.Line);

            int hy = well.Bottom + T.D(14);
            T.Txt(g, "слово + два пробела = точка   ·   " + S.HkLast + " = перевести последнее слово", T.F(8.75f),
                new Rectangle(T.D(28), hy, well.Width, T.D(20)), T.Dim, TextFormatFlags.EndEllipsis);

            // counters
            int ty = H - T.D(110), th = T.D(84), gap = T.D(12);
            int tw = (well.Width - gap * 2) / 3;
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = new Rectangle(T.D(28) + i * (tw + gap), ty, tw, th);
                T.Box(g, r, T.D(12), T.Side, T.Line);
                string label = i == 0 ? "СЕГОДНЯ" : i == 1 ? "ВСЕГО" : "СЛОВАРИ";
                T.Spaced(g, label, T.F(7.5f, true), r.X + T.D(18), r.Y + T.D(16), T.Dim, T.D(2));
                if (i < 2)
                    T.Txt(g, (i == 0 ? S.CountToday : S.CountTotal).ToString("N0"), T.F(19f, true), r.X + T.D(16), r.Y + T.D(36), T.Text);
                else
                {
                    int vx = r.X + T.D(16);
                    vx = Dict(g, "RU", sp.HasRu, vx, r.Y + T.D(36));
                    Dict(g, "EN", sp.HasEn, vx + T.D(14), r.Y + T.D(36));
                }
            }
        }

        int Dict(Graphics g, string name, bool ok, int x, int y)
        {
            T.Txt(g, name, T.F(19f, true), x, y, ok ? T.Text : T.Dim);
            x += T.Measure(name, T.F(19f, true)).Width + T.D(5);
            T.Txt(g, ok ? "✓" : "✕", T.F(11f, true), x, y + T.D(9), ok ? T.Green : T.Red);
            return x + T.Measure("✓", T.F(11f, true)).Width;
        }

        Rectangle updRect;
        bool updHover;
        public event Action CheckUpdates;

        static string UpdateText()
        {
            switch (Updater.Status)
            {
                case Updater.State.Checking: return "Проверяю обновления…";
                case Updater.State.UpToDate: return "Последняя версия";
                case Updater.State.Downloading: return "Скачивается " + Updater.Latest;
                case Updater.State.Ready:
                    return Installer.IsInstalledCopy ? "Обновлено до " + Updater.Latest + ", перезапуск…" : "Есть версия " + Updater.Latest + " — скачать";
                case Updater.State.Failed: return "Не удалось проверить обновления";
                default: return "Проверить обновления";
            }
        }

        void UpdateClick()
        {
            if (Updater.Status == Updater.State.Checking || Updater.Status == Updater.State.Downloading) return;
            if (Updater.Status == Updater.State.Ready && !Installer.IsInstalledCopy)
            {
                try { Process.Start(Updater.ReleasesPage); } catch { }
                return;
            }
            if (CheckUpdates != null) CheckUpdates();
        }

        static Font titleThin, titleBold, badgeFont;
        static Font TitleThin { get { return titleThin ?? (titleThin = new Font("Segoe UI", 10f, FontStyle.Regular)); } }
        static Font TitleBold { get { return titleBold ?? (titleBold = new Font("Segoe UI", 10f, FontStyle.Bold)); } }
        static Font BadgeFont { get { return badgeFont ?? (badgeFont = new Font("Segoe UI", 7.5f, FontStyle.Bold)); } }

        Rectangle WinBtn(int i) { return new Rectangle(W - T.D(46) * (2 - i), 0, T.D(46), TB - 2); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < 2; i++) if (WinBtn(i).Contains(e.Location)) h = i;
            if (h != hotBtn) { hotBtn = h; Invalidate(new Rectangle(W - T.D(92), 0, T.D(92), TB)); }
            bool uh = updRect.Contains(e.Location);
            if (uh != updHover) { updHover = uh; Cursor = uh ? Cursors.Hand : Cursors.Default; Invalidate(new Rectangle(0, 0, W, TB)); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            if (hotBtn >= 0) { hotBtn = -1; Invalidate(new Rectangle(W - T.D(92), 0, T.D(92), TB)); }
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && updHover) { UpdateClick(); return; }
            if (e.Button == MouseButtons.Left && e.Y < TB && hotBtn < 0)
            {
                N.ReleaseCapture();
                N.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (hotBtn == 0) WindowState = FormWindowState.Minimized;
            else if (hotBtn == 1) Hide();
            base.OnMouseClick(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            base.OnFormClosing(e);
        }

        // ---------------- right panel ----------------

        int P { get { return T.D(24); } }
        int IW { get { return T.D(372) - P * 2; } }
        int BottomTop { get { return H - TB - T.D(178); } }

        void BuildSide()
        {
            side = new Surface(T.Side);
            side.Bounds = new Rectangle(SX, TB, W - SX, H - TB);
            side.Painted += PaintSide;
            Controls.Add(side);

            seg = new Segmented();
            seg.Items = new[] { "Основное", "Клавиши", "Словарь", "Исключения" };
            seg.Bounds = new Rectangle(P, T.D(84), IW, T.D(38));
            seg.Changed += (s, e) => ShowTab();
            side.Controls.Add(seg);

            Rectangle tabR = new Rectangle(P, T.D(140), IW, BottomTop - T.D(140) - T.D(6));
            tabMain = new Surface(T.Side); tabMain.Bounds = tabR;
            tabKeys = new Surface(T.Side); tabKeys.Bounds = tabR;
            tabExcl = new Surface(T.Side); tabExcl.Bounds = tabR;
            tabDict = new Surface(T.Side); tabDict.Bounds = tabR;
            side.Controls.Add(tabMain); side.Controls.Add(tabKeys); side.Controls.Add(tabExcl); side.Controls.Add(tabDict);
            BuildMainTab(); BuildKeysTab(); BuildExclTab(); BuildDictTab();
            ShowTab();

            hideLink = new Link("Свернуть в трей");
            hideLink.BackColor = T.Side; hideLink.Font = T.F(9f); hideLink.AutoFit();
            hideLink.Location = new Point(P + IW - hideLink.Width, BottomTop + T.D(20));
            hideLink.Click += (s, e) => Hide();
            side.Controls.Add(hideLink);

            mainBtn = new Btn("", true);
            mainBtn.FontSize = 10.5f;
            mainBtn.Bounds = new Rectangle(P, side.Height - P - T.D(46), IW, T.D(46));
            mainBtn.Click += (s, e) => { eng.Toggle(); };
            side.Controls.Add(mainBtn);
        }

        void PaintSide(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(T.Line)) g.FillRectangle(b, 0, 0, 1, side.Height);
            T.Txt(g, "Автопереключение", T.F(12.5f, true), P, T.D(22), T.Text);
            T.Txt(g, "Английский ⇄ русский  ·  словари Windows", T.F(9f), P, T.D(52), T.Sub);

            int y = BottomTop;
            using (SolidBrush b = new SolidBrush(T.Line)) g.FillRectangle(b, 0, y, side.Width, 1);
            bool layouts = RealHost.HasLayouts();
            string st = !layouts ? "Нет раскладки EN или RU" : S.Enabled ? "Работает" : "На паузе";
            Color sc = !layouts ? T.Red : S.Enabled ? T.Green : T.Sub;
            T.Txt(g, st, T.F(10f, true), P, y + T.D(20), sc);
            T.Txt(g, "Сегодня исправлено " + S.CountToday + "  ·  всего " + S.CountTotal, T.F(8.75f), P, y + T.D(48), T.Sub);
            string keys = S.HkLast + " — слово  ·  " + S.HkSel + " — выделенное";
            T.Txt(g, keys, T.F(8.75f), new Rectangle(P, y + T.D(68), IW, T.D(18)), T.Sub, TextFormatFlags.EndEllipsis);
        }

        void ShowTab()
        {
            tabMain.Visible = seg.Selected == 0;
            tabKeys.Visible = seg.Selected == 1;
            tabDict.Visible = seg.Selected == 2;
            tabExcl.Visible = seg.Selected == 3;
            if (seg.Selected == 1) RefreshKeys();
        }

        void BuildMainTab()
        {
            int y = 0, rh = T.D(54);
            Action<Row> add = r => { r.Bounds = new Rectangle(0, y, IW, rh); tabMain.Controls.Add(r); y += rh; };
            add(new Row("Исправлять раскладку", "Переводит слово после пробела", S.Enabled, v => { if (v != S.Enabled) eng.Toggle(); }));
            add(new Row("Точка двойным пробелом", "слово␣␣  →  «слово. »", S.DoubleSpaceDot, v => { S.DoubleSpaceDot = v; Changed(); }));
            add(new Row("Заглавная после точки", "Следующее слово — с большой буквы", S.CapAfterDot, v => { S.CapAfterDot = v; Changed(); }));
            add(new Row("Однобуквенные слова сразу", "z → я,  b → и,  f → а", S.ShortWords, v => { S.ShortWords = v; Changed(); }));
            add(new Row("Чинить слово перед ним", "Dfcz ghbitk  →  Вася пришёл", S.FixPrev, v => { S.FixPrev = v; Changed(); }));
            add(new Row("Запуск вместе с Windows", "Тихо стартует в трее", Installer.AutoStart, v => { Installer.AutoStart = v; }));
        }

        // ---------------- hotkeys ----------------

        Hotkey GetHk(int i) { return i == 0 ? S.HkLast : i == 1 ? S.HkSel : S.HkToggle; }
        void SetHk(int i, Hotkey h) { if (i == 0) S.HkLast = h; else if (i == 1) S.HkSel = h; else S.HkToggle = h; }

        void BuildKeysTab()
        {
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                HotkeyBox b = new HotkeyBox();
                b.BackColor = T.Side;
                b.Location = new Point(IW - b.Width, i * T.D(58) + T.D(2));
                b.Value = GetHk(i);
                b.Click += (s, e) => { activeHk = idx; RefreshKeys(); };
                b.CaptureChanged += (s, e) => { eng.Capturing = false; foreach (HotkeyBox x in hk) if (x.Capturing) eng.Capturing = true; };
                b.Changed += (s, e) => { SetHk(idx, b.Value); Changed(); RefreshKeys(); };
                hk[i] = b;
                tabKeys.Controls.Add(b);
            }
            Row ds = new Row("Двойной Shift", "То же, что «Перевести слово»", S.DoubleShift, v => { S.DoubleShift = v; Changed(); });
            ds.Bounds = new Rectangle(0, T.D(174), IW, T.D(54));
            tabKeys.Controls.Add(ds);
            tabKeys.Painted += PaintKeys;
        }

        void PaintKeys(Graphics g)
        {
            for (int i = 0; i < 3; i++)
            {
                int y = i * T.D(58);
                T.Txt(g, hkTitle[i], T.F(10f), new Rectangle(0, y + T.D(4), IW - T.D(160), T.D(20)), i == activeHk ? T.Text : T.Text, TextFormatFlags.EndEllipsis);
                string txt; Color c;
                Status(i, out txt, out c);
                using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, 0, y + T.D(31), T.D(6), T.D(6));
                T.Txt(g, txt, T.F(8.5f), new Rectangle(T.D(12), y + T.D(26), IW - T.D(170), T.D(30)), T.Sub, TextFormatFlags.WordBreak);
            }
            T.Txt(g, "Свободные сочетания → «" + hkTitle[activeHk] + "»", T.F(8.75f),
                new Rectangle(0, T.D(234), IW, T.D(18)), T.Sub, TextFormatFlags.EndEllipsis);
        }

        static readonly string[] commonInApps = { "A", "C", "V", "X", "Z", "Y", "S", "F", "N", "O", "P", "W", "T", "R", "H", "B", "I", "U", "D", "E", "G", "K", "L", "M", "Q", "J" };

        // 0 free, 1 often used inside programs, 2 taken, 3 typing key, -1 not set
        int Check(Hotkey h, int self)
        {
            if (h == null || h.Vk == 0) return -1;
            int m = h.Mods, vk = h.Vk;
            if ((m == 0 || m == Hotkey.SHIFT) && (Lay.Has(vk) || vk == 0x20 || vk == 0x0D || vk == 0x08 || vk == 0x09 || vk == 0x1B || (vk >= 0x21 && vk <= 0x28) || vk == 0x2E || vk == 0x14))
                return 3;
            if ((m == Hotkey.ALT && (vk == 0x09 || vk == 0x73 || vk == 0x1B || vk == 0x20)) ||
                (m == Hotkey.CTRL && vk == 0x1B) || (m == (Hotkey.CTRL | Hotkey.SHIFT) && vk == 0x1B) ||
                (m == (Hotkey.CTRL | Hotkey.ALT) && vk == 0x2E) || vk == 0x2C || (m & Hotkey.WIN) != 0 && vk == 0x4C)
                return 2;
            bool free = true;
            if (IsHandleCreated)
            {
                free = N.RegisterHotKey(Handle, 0x4B00, (uint)(m | 0x4000), (uint)vk);
                if (free) N.UnregisterHotKey(Handle, 0x4B00);
            }
            if (!free) return 2;
            bool letter = vk >= 0x41 && vk <= 0x5A;
            if ((m == Hotkey.CTRL || m == (Hotkey.CTRL | Hotkey.SHIFT) || m == Hotkey.ALT) && (letter || (vk >= 0x30 && vk <= 0x39))) return 1;
            if ((vk >= 0x70 && vk <= 0x7B) || vk == 0x2D) return 1;
            if ((m & Hotkey.WIN) != 0) return 1;
            return 0;
        }

        int Conflict(int i)
        {
            for (int j = 0; j < 3; j++) if (j != i && GetHk(i).Vk != 0 && GetHk(i).Same(GetHk(j))) return j;
            return -1;
        }

        void Status(int i, out string txt, out Color c)
        {
            int conf = Conflict(i);
            if (conf >= 0) { txt = "уже стоит на «" + hkTitle[conf] + "»"; c = T.Red; return; }
            switch (Check(GetHk(i), i))
            {
                case -1: txt = "не задано"; c = T.Dim; break;
                case 0: txt = "свободно"; c = T.Green; break;
                case 1: txt = "часто занято в программах"; c = T.Yellow; break;
                case 2: txt = "занято Windows или другой программой"; c = T.Red; break;
                default: txt = "обычная клавиша — помешает печатать"; c = T.Red; break;
            }
        }

        void RefreshKeys()
        {
            for (int i = 0; i < 3; i++) { hk[i].Value = GetHk(i); hk[i].Active = i == activeHk; hk[i].Invalidate(); }
            foreach (Btn b in chips) { tabKeys.Controls.Remove(b); b.Dispose(); }
            chips.Clear();
            Hotkey[] cand = {
                new Hotkey(0x13, 0), new Hotkey(0x13, Hotkey.SHIFT), new Hotkey(0x13, Hotkey.CTRL), new Hotkey(0x13, Hotkey.ALT),
                new Hotkey(0x91, 0), new Hotkey(0x91, Hotkey.SHIFT), new Hotkey(0x91, Hotkey.CTRL),
                new Hotkey(0x20, Hotkey.CTRL | Hotkey.ALT), new Hotkey(0x5A, Hotkey.CTRL | Hotkey.ALT), new Hotkey(0x58, Hotkey.CTRL | Hotkey.ALT),
                new Hotkey(0x7C, 0), new Hotkey(0x7D, 0), new Hotkey(0x7B, Hotkey.CTRL | Hotkey.SHIFT), new Hotkey(0xC0, Hotkey.CTRL | Hotkey.ALT)
            };
            int x = 0, y = T.D(258), n = 0;
            foreach (Hotkey h in cand)
            {
                bool used = false;
                for (int j = 0; j < 3; j++) if (GetHk(j).Same(h)) used = true;
                if (used || Check(h, -1) != 0) continue;
                Btn b = new Btn(h.ToString(), false);
                b.FontSize = 8.5f; b.BackColor = T.Side;
                b.Size = new Size(T.Measure(b.Text, T.F(8.5f)).Width + T.D(20), T.D(26));
                if (x + b.Width > IW) { x = 0; y += T.D(32); }
                if (y + b.Height > tabKeys.Height) break;
                b.Location = new Point(x, y);
                x += b.Width + T.D(6);
                Hotkey copy = h;
                b.Click += (s, e) => { SetHk(activeHk, new Hotkey(copy.Vk, copy.Mods)); Changed(); RefreshKeys(); };
                chips.Add(b); tabKeys.Controls.Add(b);
                if (++n >= 10) break;
            }
            tabKeys.Invalidate();
        }

        // ---------------- exclusions ----------------

        void BuildExclTab()
        {
            addApp = new Link("+ Добавить");
            addApp.BackColor = T.Side; addApp.Font = T.F(9.5f); addApp.AutoFit();
            addApp.Location = new Point(IW - addApp.Width, T.D(2));
            addApp.Click += (s, e) => AppMenu();
            tabExcl.Controls.Add(addApp);

            apps = new ItemList();
            apps.BackColor = T.Side;
            apps.Empty = "Нет. Добавь игры или программы с хоткеями";
            apps.Bounds = new Rectangle(0, T.D(48), IW, T.D(104));
            apps.Removed += a => { S.Apps.Remove(a); S.AppLang.Remove(a); Changed(); };
            apps.TagText = a => { int md = AppMode(a); return md == 1 ? "всегда EN" : md == 2 ? "всегда RU" : "не трогать"; };
            apps.Clicked += a => SetAppMode(a, (AppMode(a) + 1) % 3);
            tabExcl.Controls.Add(apps);

            wordIn = new Input();
            wordIn.BackColor = T.Side;
            wordIn.Bounds = new Rectangle(0, T.D(216), IW - T.D(44), T.D(34));
            wordIn.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AddWord(); e.SuppressKeyPress = true; } };
            tabExcl.Controls.Add(wordIn);
            Btn plus = new Btn("+", false);
            plus.BackColor = T.Side; plus.FontSize = 12f;
            plus.Bounds = new Rectangle(IW - T.D(36), T.D(216), T.D(36), T.D(34));
            plus.Click += (s, e) => AddWord();
            tabExcl.Controls.Add(plus);

            words = new ItemList();
            words.BackColor = T.Side;
            words.Empty = "Пусто";
            words.Bounds = new Rectangle(0, T.D(258), IW, tabExcl.Height - T.D(266));
            words.Removed += w => { S.Exceptions.Remove(w); Changed(); };
            tabExcl.Controls.Add(words);

            tabExcl.Painted += g =>
            {
                T.Txt(g, "Программы", T.F(10f), 0, T.D(2), T.Text);
                T.Txt(g, "Не трогать или всегда один язык · клик меняет", T.F(8.75f), 0, T.D(24), T.Sub);
                T.Txt(g, "Слова", T.F(10f), 0, T.D(168), T.Text);
                T.Txt(g, "Не исправляются · сюда попадают отменённые", T.F(8.75f), 0, T.D(190), T.Sub);
            };
        }

        // ---------------- my words ----------------

        void BuildDictTab()
        {
            myIn = new Input();
            myIn.BackColor = T.Side;
            myIn.Bounds = new Rectangle(0, T.D(70), IW - T.D(44), T.D(34));
            myIn.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { AddMyWord(); e.SuppressKeyPress = true; } };
            tabDict.Controls.Add(myIn);
            Btn plus = new Btn("+", false);
            plus.BackColor = T.Side; plus.FontSize = 12f;
            plus.Bounds = new Rectangle(IW - T.D(36), T.D(70), T.D(36), T.D(34));
            plus.Click += (s, e) => AddMyWord();
            tabDict.Controls.Add(plus);

            myWords = new ItemList();
            myWords.BackColor = T.Side;
            myWords.Empty = "Пусто. Впиши слово как надо, например «слыш»,\nи cksi будет меняться на него";
            myWords.Bounds = new Rectangle(0, T.D(114), IW, tabDict.Height - T.D(122));
            myWords.Removed += w => { S.MyWords.Remove(w); Changed(); };
            tabDict.Controls.Add(myWords);

            tabDict.Painted += g =>
            {
                T.Txt(g, "Мои слова", T.F(10f), 0, T.D(2), T.Text);
                T.Txt(g, "Сленг и названия, которых нет в словарях.\nПереведённое через Pause попадает сюда само.",
                    T.F(8.75f), new Rectangle(0, T.D(24), IW, T.D(40)), T.Sub, TextFormatFlags.WordBreak);
            };
        }

        void AddMyWord()
        {
            string w = myIn.Box.Text.Trim().ToLowerInvariant();
            if (w.Length < 2) return;
            S.MyWords.Add(w);
            S.Exceptions.Remove(w);
            myIn.Box.Clear();
            Changed();
        }

        void AddWord()
        {
            string w = wordIn.Box.Text.Trim().ToLowerInvariant();
            if (w.Length == 0) return;
            S.Exceptions.Add(w);
            wordIn.Box.Clear();
            Changed();
        }

        void AppMenu()
        {
            ContextMenuStrip m = Menus.Make();
            HashSet<string> seen = new HashSet<string>();
            string self = Process.GetCurrentProcess().ProcessName.ToLowerInvariant();
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(p.MainWindowTitle)) continue;
                    string n = p.ProcessName.ToLowerInvariant();
                    if (n == self || n == "explorer" || n == "applicationframehost" || n == "textinputhost" || S.Apps.Contains(n) || S.AppLang.ContainsKey(n) || !seen.Add(n)) continue;
                    string t = p.MainWindowTitle;
                    if (t.Length > 38) t = t.Substring(0, 37) + "…";
                    list.Add(new KeyValuePair<string, string>(n, t));
                }
                catch { }
            }
            list.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (KeyValuePair<string, string> kv in list)
            {
                string name = kv.Key;
                ToolStripMenuItem it = Menus.Item(name + "   —   " + kv.Value, null);
                it.DropDown.Renderer = m.Renderer;
                it.DropDown.BackColor = T.Side;
                it.DropDownItems.Add(Menus.Item("Всегда EN", (s, e) => SetAppMode(name, 1)));
                it.DropDownItems.Add(Menus.Item("Всегда RU", (s, e) => SetAppMode(name, 2)));
                it.DropDownItems.Add(Menus.Item("Не трогать", (s, e) => SetAppMode(name, 0)));
                m.Items.Add(it);
            }
            if (list.Count == 0) { ToolStripMenuItem none = Menus.Item("Нет открытых программ", null); none.Enabled = false; m.Items.Add(none); }
            m.Show(addApp, new Point(addApp.Width, addApp.Height + T.D(4)), ToolStripDropDownDirection.BelowLeft);
        }

        // 0 = don't touch (excluded), 1 = always EN, 2 = always RU
        int AppMode(string name)
        {
            int l;
            if (S.AppLang.TryGetValue(name, out l)) return l == Lay.RU ? 2 : 1;
            return 0;
        }

        void SetAppMode(string name, int mode)
        {
            S.Apps.Remove(name); S.AppLang.Remove(name);
            if (mode == 0) S.Apps.Add(name);
            else S.AppLang[name] = mode == 2 ? Lay.RU : Lay.EN;
            Changed();
        }

        IEnumerable<string> AllApps()
        {
            SortedSet<string> all = new SortedSet<string>(S.Apps);
            foreach (string k in S.AppLang.Keys) all.Add(k);
            return all;
        }

        // ---------------- refresh ----------------

        public void RefreshAll()
        {
            if (mainBtn != null) mainBtn.Text = S.Enabled ? "Поставить на паузу" : "Включить";
            if (tabMain != null && tabMain.Controls.Count > 0) ((Row)tabMain.Controls[0]).Tg.Checked = S.Enabled;
            if (apps != null) apps.SetItems(AllApps());
            if (words != null) words.SetItems(S.Exceptions);
            if (myWords != null) myWords.SetItems(S.MyWords);
            if (side != null) side.Invalidate();
            if (seg != null && seg.Selected == 1) tabKeys.Invalidate();
            Invalidate();
        }

        public void ShowWindow()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }
    }
}
