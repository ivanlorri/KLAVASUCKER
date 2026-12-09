using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Klava
{
    static class T
    {
        public static float Scale = 1f;
        public static int D(float v) { return (int)Math.Round(v * Scale); }

        static Color Hex(string h) { return ColorTranslator.FromHtml("#" + h); }
        public static readonly Color Bg = Hex("0B0B0D"), Side = Hex("121215"), Well = Hex("08080A"),
            Line = Hex("212126"), Line2 = Hex("2C2C33"), Field = Hex("17171B"), FieldHi = Hex("1F1F25"), Sel = Hex("26262D"),
            Text = Hex("E9E9ED"), Sub = Hex("8B8B95"), Dim = Hex("5C5C66"),
            Accent = Hex("8E93F4"), AccentHi = Hex("A3A7F8"), AccentText = Hex("121218"),
            Green = Hex("4FCB8D"), Red = Hex("EF6F69"), Yellow = Hex("E3B65B");

        static Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font F(float pt, bool bold)
        {
            string key = pt + (bold ? "b" : "");
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt, FontStyle.Regular, GraphicsUnit.Point);
                fonts[key] = f;
            }
            return f;
        }
        public static Font F(float pt) { return F(pt, false); }

        public static GraphicsPath RR(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (GraphicsPath p = RR(r, rad)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            RectangleF rr = new RectangleF(r.X + w / 2, r.Y + w / 2, r.Width - w, r.Height - w);
            using (GraphicsPath p = RR(rr, rad)) using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void Box(Graphics g, RectangleF r, float rad, Color fill, Color border)
        {
            Fill(g, r, rad, fill);
            Stroke(g, r, rad, border, Math.Max(1f, Scale));
        }

        public static void Txt(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags fl)
        {
            TextRenderer.DrawText(g, s, f, r, c, fl | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        public static void Txt(Graphics g, string s, Font f, int x, int y, Color c)
        {
            TextRenderer.DrawText(g, s, f, new Point(x, y), c, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        public static Size Measure(string s, Font f)
        {
            return TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        public static int Measure(string s, Font f, int width)
        {
            return TextRenderer.MeasureText(s, f, new Size(width, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak).Height;
        }

        // letter-spaced caps, like the title of the window
        public static int Spaced(Graphics g, string s, Font f, int x, int y, Color c, int gap)
        {
            foreach (char ch in s)
            {
                string t = ch.ToString();
                Txt(g, t, f, x, y, c);
                x += Measure(t + t, f).Width - Measure(t, f).Width + gap; // real advance of the glyph
            }
            return x - gap;
        }
    }

    class Ctl : Control
    {
        protected bool hover, pressed;
        public Ctl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Side;
            ForeColor = T.Text;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }
    }

    class Toggle : Ctl
    {
        bool on;
        public event EventHandler Changed;
        public Toggle() { Size = new Size(T.D(38), T.D(22)); Cursor = Cursors.Hand; }
        public bool Checked { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
        protected override void OnClick(EventArgs e)
        {
            on = !on; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            RectangleF r = new RectangleF(0, 0, Width - 1, Height - 1);
            float h = r.Height;
            if (on) T.Fill(g, r, h / 2, hover ? T.AccentHi : T.Accent);
            else T.Box(g, r, h / 2, T.Field, hover ? T.Dim : T.Line2);
            float k = h - T.D(8);
            float x = on ? r.Right - k - T.D(4) : T.D(4);
            using (SolidBrush b = new SolidBrush(on ? T.AccentText : T.Sub)) g.FillEllipse(b, x, T.D(4), k, k);
        }
    }

    class Segmented : Ctl
    {
        public string[] Items = new string[0];
        int sel;
        int hot = -1;
        public event EventHandler Changed;
        public Segmented() { Height = T.D(38); Cursor = Cursors.Hand; }
        public int Selected { get { return sel; } set { sel = value; Invalidate(); } }
        RectangleF Seg(int i)
        {
            float pad = T.D(4), w = (Width - pad * 2) / Items.Length;
            return new RectangleF(pad + w * i, pad, w, Height - pad * 2);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < Items.Length; i++) if (Seg(i).Contains(e.Location)) h = i;
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            for (int i = 0; i < Items.Length; i++)
                if (Seg(i).Contains(e.Location) && i != sel)
                {
                    sel = i; Invalidate();
                    if (Changed != null) Changed(this, EventArgs.Empty);
                }
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            T.Box(g, new RectangleF(0, 0, Width, Height), T.D(9), T.Bg, T.Line2);
            for (int i = 0; i < Items.Length; i++)
            {
                RectangleF r = Seg(i);
                if (i == sel) T.Box(g, r, T.D(7), T.Sel, T.Line2);
                Color c = i == sel ? T.Text : (i == hot ? T.Text : T.Sub);
                T.Txt(g, Items[i], T.F(Items.Length > 3 ? 9f : 9.5f), Rectangle.Round(r), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    class Btn : Ctl
    {
        public bool Primary;
        public float FontSize = 10f;
        public Btn(string text, bool primary) { Text = text; Primary = primary; Cursor = Cursors.Hand; Height = T.D(34); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            RectangleF r = new RectangleF(0, 0, Width, Height);
            float rad = Math.Min(T.D(10), Height / 2f);
            if (Primary) T.Fill(g, r, rad, pressed ? T.Accent : hover ? T.AccentHi : T.Accent);
            else T.Box(g, r, rad, hover ? T.FieldHi : T.Field, hover ? T.Dim : T.Line2);
            T.Txt(g, Text, T.F(FontSize, Primary), new Rectangle(0, 0, Width, Height), Primary ? T.AccentText : T.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    class Link : Ctl
    {
        public Link(string text) { Text = text; Cursor = Cursors.Hand; Font = T.F(9.5f); AutoFit(); }
        public void AutoFit() { Size = T.Measure(Text, Font) + new Size(2, 2); }
        protected override void OnTextChanged(EventArgs e) { AutoFit(); Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            T.Txt(e.Graphics, Text, Font, 0, 0, hover ? T.AccentHi : T.Text);
        }
    }

    // Setting with title, grey description and a toggle on the right
    class Row : Ctl
    {
        public string Title, Sub;
        public Toggle Tg = new Toggle();
        public Row(string title, string sub, bool value, Action<bool> set)
        {
            Title = title; Sub = sub;
            Tg.Checked = value;
            Tg.Changed += (s, e) => set(Tg.Checked);
            Controls.Add(Tg);
            Height = T.D(58);
        }
        protected override void OnResize(EventArgs e)
        {
            Tg.Location = new Point(Width - Tg.Width, T.D(4));
            base.OnResize(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = Width - Tg.Width - T.D(16);
            T.Txt(g, Title, T.F(10f), new Rectangle(0, T.D(4), w, T.D(20)), T.Text, TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Sub))
                T.Txt(g, Sub, T.F(8.75f), new Rectangle(0, T.D(26), w, Height - T.D(26)), T.Sub, TextFormatFlags.WordBreak);
        }
    }

    // Field that records a key combination
    class HotkeyBox : Ctl
    {
        Hotkey value;
        bool capturing;
        public event EventHandler Changed, CaptureChanged;
        public HotkeyBox() { Size = new Size(T.D(150), T.D(34)); Cursor = Cursors.Hand; TabStop = true; }
        public Hotkey Value { get { return value; } set { this.value = value; Invalidate(); } }
        public bool Capturing { get { return capturing; } }
        public bool Active;

        void SetCapture(bool c)
        {
            if (capturing == c) return;
            capturing = c; Invalidate();
            if (CaptureChanged != null) CaptureChanged(this, EventArgs.Empty);
        }
        protected override void OnClick(EventArgs e) { Focus(); SetCapture(true); base.OnClick(e); }
        protected override void OnLostFocus(EventArgs e) { SetCapture(false); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys k) { return true; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (capturing) { HandleKey(keyData); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (capturing) HandleKey(e.KeyData); e.Handled = true; e.SuppressKeyPress = true; }

        void HandleKey(Keys kd)
        {
            Keys k = kd & Keys.KeyCode;
            if (k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) return;
            int mods = 0;
            if ((kd & Keys.Control) != 0) mods |= Hotkey.CTRL;
            if ((kd & Keys.Alt) != 0) mods |= Hotkey.ALT;
            if ((kd & Keys.Shift) != 0) mods |= Hotkey.SHIFT;
            if ((N.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (N.GetAsyncKeyState(0x5C) & 0x8000) != 0) mods |= Hotkey.WIN;
            if (mods == 0 && k == Keys.Escape) { SetCapture(false); return; }
            if (mods == 0 && (k == Keys.Back || k == Keys.Delete)) { value = new Hotkey(0, 0); }
            else
            {
                int vk = (int)k;
                if (vk == 0x03) vk = 0x13;
                value = new Hotkey(vk, mods);
            }
            SetCapture(false);
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            RectangleF r = new RectangleF(0, 0, Width, Height);
            Color border = capturing ? T.Accent : (Active ? T.Dim : (hover ? T.Dim : T.Line2));
            T.Box(g, r, T.D(8), capturing ? T.FieldHi : T.Field, border);
            string s = capturing ? "Нажми сочетание…" : (value == null ? "" : value.ToString());
            Color c = capturing ? T.AccentHi : (value == null || value.Vk == 0 ? T.Dim : T.Text);
            T.Txt(g, s, T.F(capturing ? 9f : 9.75f, !capturing), new Rectangle(T.D(8), 0, Width - T.D(16), Height), c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Simple list with a remove cross on hover
    class ItemList : Ctl
    {
        public List<string> Items = new List<string>();
        public string Empty = "Пусто";
        public event Action<string> Removed;
        public event Action<string> Clicked;   // click on the row itself (not the cross)
        public Func<string, string> TagText;      // optional label on the right of a row
        int hot = -1, scroll;
        int RowH { get { return T.D(30); } }
        public ItemList() { }
        public void SetItems(IEnumerable<string> items) { Items = new List<string>(items); scroll = 0; Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = (e.Y - T.D(4)) / RowH + scroll;
            if (h < 0 || h >= Items.Count) h = -1;
            if (h != hot) { hot = h; Invalidate(); }
            Cursor = h >= 0 && (e.X > Width - T.D(36) || Clicked != null) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int vis = (Height - T.D(8)) / RowH;
            scroll = Math.Max(0, Math.Min(Math.Max(0, Items.Count - vis), scroll - Math.Sign(e.Delta)));
            Invalidate();
            base.OnMouseWheel(e);
        }
        protected override void OnMouseEnter(EventArgs e) { Focus(); base.OnMouseEnter(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (hot >= 0 && hot < Items.Count && e.X > Width - T.D(36))
            {
                string it = Items[hot];
                Items.RemoveAt(hot); hot = -1;
                Invalidate();
                if (Removed != null) Removed(it);
            }
            else if (hot >= 0 && hot < Items.Count && Clicked != null) Clicked(Items[hot]);
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            T.Box(g, new RectangleF(0, 0, Width, Height), T.D(9), T.Bg, T.Line2);
            if (Items.Count == 0)
            {
                T.Txt(g, Empty, T.F(9f), new Rectangle(T.D(12), 0, Width - T.D(24), Height), T.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            g.SetClip(new Rectangle(1, 1, Width - 2, Height - 2));
            int y = T.D(4);
            for (int i = scroll; i < Items.Count && y < Height; i++, y += RowH)
            {
                Rectangle r = new Rectangle(T.D(4), y, Width - T.D(8), RowH);
                if (i == hot) T.Fill(g, r, T.D(6), T.FieldHi);
                int tagW = 0;
                if (TagText != null)
                {
                    string tg = TagText(Items[i]);
                    bool on = tg.StartsWith("всегда");
                    tagW = T.Measure(tg, T.F(8.25f)).Width + T.D(16);
                    Rectangle tr = new Rectangle(r.Right - T.D(36) - tagW, r.Y + T.D(5), tagW, r.Height - T.D(10));
                    T.Box(g, tr, T.D(5), on ? T.Sel : T.Bg, on ? T.Accent : T.Line2);
                    T.Txt(g, tg, T.F(8.25f), tr, on ? T.AccentHi : T.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    tagW += T.D(8);
                }
                T.Txt(g, Items[i], T.F(9.5f), new Rectangle(r.X + T.D(10), r.Y, r.Width - T.D(44) - tagW, r.Height), T.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                if (i == hot)
                    T.Txt(g, "✕", T.F(9f), new Rectangle(r.Right - T.D(30), r.Y, T.D(24), r.Height), T.Sub,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    // Dark text input
    class Input : Ctl
    {
        public TextBox Box = new TextBox();
        public string Placeholder = "";
        public Input()
        {
            Height = T.D(34);
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = T.Field;
            Box.ForeColor = T.Text;
            Box.Font = T.F(9.75f);
            Box.TextChanged += (s, e) => Invalidate();
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
        }
        protected override void OnResize(EventArgs e)
        {
            Box.Location = new Point(T.D(10), (Height - Box.Height) / 2);
            Box.Width = Width - T.D(20);
            base.OnResize(e);
        }
        protected override void OnClick(EventArgs e) { Box.Focus(); base.OnClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; T.Smooth(g);
            T.Box(g, new RectangleF(0, 0, Width, Height), T.D(8), T.Field, Box.Focused ? T.Dim : T.Line2);
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return T.Side; } }
        public override Color MenuBorder { get { return T.Line2; } }
        public override Color MenuItemBorder { get { return T.Sel; } }
        public override Color MenuItemSelected { get { return T.Sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return T.Sel; } }
        public override Color MenuItemSelectedGradientEnd { get { return T.Sel; } }
        public override Color ImageMarginGradientBegin { get { return T.Side; } }
        public override Color ImageMarginGradientMiddle { get { return T.Side; } }
        public override Color ImageMarginGradientEnd { get { return T.Side; } }
        public override Color SeparatorDark { get { return T.Line2; } }
        public override Color SeparatorLight { get { return T.Side; } }
        public override Color CheckBackground { get { return T.Side; } }
        public override Color CheckSelectedBackground { get { return T.Sel; } }
        public override Color CheckPressedBackground { get { return T.Sel; } }
    }

    class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? T.Text : T.Dim;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            T.Txt(e.Graphics, "✓", T.F(10f), r, T.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = T.Sub; base.OnRenderArrow(e); }
    }

    static class Menus
    {
        public static ContextMenuStrip Make()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new DarkRenderer();
            m.BackColor = T.Side; m.ForeColor = T.Text;
            m.Font = T.F(9.75f);
            m.ShowImageMargin = true;
            return m;
        }
        public static ToolStripMenuItem Item(string text, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text, null, click);
            i.ForeColor = T.Text;
            i.Padding = new Padding(0, T.D(3), 0, T.D(3));
            return i;
        }
    }
}
