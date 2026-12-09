using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace Klava
{
    // Dark rounded square with two keycaps: a filled one and an outlined one.
    static class IconArt
    {
        public static Bitmap Draw(int s, bool enabled, bool tray)
        {
            Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                if (tray)
                {
                    // tray: one big keycap with «Я», readable even at 16 px
                    float sw0 = Math.Max(1f, s / 16f);
                    RectangleF key = new RectangleF(sw0 / 2, sw0 / 2, s - sw0, s - sw0);
                    using (GraphicsPath p = T.RR(key, s * 0.24f))
                    {
                        if (enabled) using (SolidBrush br = new SolidBrush(Color.FromArgb(236, 236, 240))) g.FillPath(br, p);
                        else
                        {
                            using (SolidBrush br = new SolidBrush(Color.FromArgb(28, 28, 32))) g.FillPath(br, p);
                            using (Pen pen = new Pen(Color.FromArgb(140, 140, 148), sw0)) g.DrawPath(pen, p);
                        }
                    }
                    using (Font f = new Font("Segoe UI", s * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (SolidBrush br = new SolidBrush(enabled ? Color.FromArgb(20, 20, 24) : Color.FromArgb(150, 150, 158)))
                        g.DrawString("Я", f, br, new RectangleF(0, s * 0.03f, s, s), sf);
                    return bmp;
                }

                float inset = tray ? 0 : s * 0.02f;
                RectangleF bg = new RectangleF(inset, inset, s - inset * 2, s - inset * 2);
                float rad = bg.Width * 0.24f;
                using (GraphicsPath p = T.RR(bg, rad))
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(bg, Color.FromArgb(34, 34, 40), Color.FromArgb(20, 20, 24), 90f))
                        g.FillPath(b, p);
                    if (s >= 24)
                        using (Pen pen = new Pen(Color.FromArgb(60, 255, 255, 255), Math.Max(1f, s / 128f)))
                            g.DrawPath(pen, p);
                }

                float k = s * (s < 64 ? 0.34f : 0.27f);
                float gap = s * (s < 64 ? 0.06f : 0.07f);
                float x0 = (s - (k * 2 + gap)) / 2f, y0 = (s - k) / 2f;
                float kr = k * 0.24f;
                float sw = Math.Max(1.2f, s * (s >= 64 ? 0.028f : 0.045f));
                Color fill = enabled ? Color.FromArgb(236, 236, 240) : Color.FromArgb(110, 110, 118);
                Color line = enabled ? Color.FromArgb(178, 178, 188) : Color.FromArgb(90, 90, 98);

                RectangleF a = new RectangleF(x0, y0, k, k);
                RectangleF b2 = new RectangleF(x0 + k + gap + sw / 2, y0 + sw / 2, k - sw, k - sw);
                if (enabled) using (GraphicsPath p = T.RR(a, kr)) using (SolidBrush br = new SolidBrush(fill)) g.FillPath(br, p);
                else using (GraphicsPath p = T.RR(new RectangleF(a.X + sw / 2, a.Y + sw / 2, k - sw, k - sw), kr)) using (Pen pen = new Pen(fill, sw)) g.DrawPath(pen, p);
                using (GraphicsPath p = T.RR(b2, kr)) using (Pen pen = new Pen(line, sw)) g.DrawPath(pen, p);

                if (s >= 20 && enabled)
                {
                    using (Font f = new Font("Segoe UI", k * (s < 64 ? 0.66f : 0.52f), s < 64 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        using (SolidBrush br = new SolidBrush(Color.FromArgb(22, 22, 26))) g.DrawString("Я", f, br, new RectangleF(a.X, a.Y + k * 0.02f, k, k), sf);
                        using (SolidBrush br = new SolidBrush(line)) g.DrawString("Z", f, br, new RectangleF(x0 + k + gap, y0 + k * 0.02f, k, k), sf);
                    }
                }
            }
            return bmp;
        }

        public static Icon MakeIcon(int s, bool enabled, bool tray)
        {
            using (Bitmap b = Draw(s, enabled, tray))
            {
                IntPtr h = b.GetHicon();
                Icon tmp = Icon.FromHandle(h);
                Icon ic = (Icon)tmp.Clone();
                tmp.Dispose();
                N.DestroyIcon(h);
                return ic;
            }
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (Bitmap b = Draw(s, true, s <= 16))
                using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (FileStream fs = File.Create(path))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }
    }
}
