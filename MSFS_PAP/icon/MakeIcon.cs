// Copyright (c) 2026 github.com/tr43wq. All rights reserved. Free to use; see LICENSE for the terms.
// Draws MSFS_PAP.ico, the app's icon (build.cmd puts it in the exe). Run from MSFS_PAP\icon:
//   csc /reference:System.Drawing.dll MakeIcon.cs && MakeIcon ..\MSFS_PAP.ico preview.png
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class MakeIcon
{
    static readonly Color Panel = Color.FromArgb(62, 71, 87), PanelDark = Color.FromArgb(34, 39, 49), PanelEdge = Color.FromArgb(98, 110, 128);
    static readonly Color Slot = Color.FromArgb(12, 14, 18), Bezel = Color.FromArgb(22, 24, 28);
    static readonly Color Sky = Color.FromArgb(30, 150, 236), SkyHi = Color.FromArgb(70, 178, 250), Ground = Color.FromArgb(140, 76, 30), GroundLo = Color.FromArgb(104, 54, 20);
    static readonly Color Yellow = Color.FromArgb(255, 236, 40), White = Color.FromArgb(245, 245, 245), Cyan = Color.FromArgb(32, 206, 255);
    static readonly Color MetalHi = Color.FromArgb(236, 239, 243), MetalMid = Color.FromArgb(168, 174, 182), MetalLo = Color.FromArgb(92, 97, 106);
    static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // drawn in 256 units, scaled to n; small sizes get one lever and a bigger instrument
    static Bitmap Draw(int n)
    {
        Bitmap b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float k = n / 256f;
            g.ScaleTransform(k, k);
            bool small = n <= 24, fine = n >= 64;   // fine: the thin details too
            float px = 256f / n;   // one pixel in design units

            // the tile
            RectangleF tile = small ? new RectangleF(4, 4, 248, 248) : new RectangleF(8, 8, 240, 240);
            using (GraphicsPath p = Round(tile, small ? 44 : 52))
            {
                using (LinearGradientBrush lg = new LinearGradientBrush(tile, Panel, PanelDark, 90f)) g.FillPath(lg, p);
                using (Pen e = new Pen(PanelEdge, Math.Max(4f, px))) { e.Alignment = PenAlignment.Inset; g.DrawPath(e, p); }
            }

            // the attitude indicator: bezel, sky and ground banked a little, horizon, the aircraft symbol
            float cx = small ? 96 : 98, cy = 128, R = small ? 82 : 72, ring = small ? Math.Max(14, px * 1.2f) : 10;
            using (SolidBrush bz = new SolidBrush(Bezel)) g.FillEllipse(bz, cx - R, cy - R, 2 * R, 2 * R);
            float r = R - ring;
            using (GraphicsPath ball = new GraphicsPath())
            {
                ball.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                GraphicsState st = g.Save();
                g.SetClip(ball);
                g.TranslateTransform(cx, cy + r * 0.08f);
                g.RotateTransform(-12);
                using (LinearGradientBrush sb = new LinearGradientBrush(new RectangleF(-2 * r, -2 * r, 4 * r, 2 * r), SkyHi, Sky, 90f)) g.FillRectangle(sb, -2 * r, -2 * r, 4 * r, 2 * r);
                using (LinearGradientBrush gb = new LinearGradientBrush(new RectangleF(-2 * r, 0, 4 * r, 2 * r), Ground, GroundLo, 90f)) g.FillRectangle(gb, -2 * r, 0, 4 * r, 2 * r);
                using (Pen h = new Pen(White, Math.Max(small ? 10 : fine ? 5 : 8, px))) g.DrawLine(h, -2 * r, 0, 2 * r, 0);
                if (fine)
                    using (Pen t = new Pen(White, Math.Max(3.5f, px * 0.8f)))
                    {
                        // pitch ladder
                        g.DrawLine(t, -18, -24, 18, -24);
                        g.DrawLine(t, -10, -12, 10, -12);
                        g.DrawLine(t, -10, 12, 10, 12);
                        g.DrawLine(t, -18, 24, 18, 24);
                    }
                g.Restore(st);
            }
            // the aircraft symbol, fixed: two wing bars and the centre square, yellow outlined in black
            float w = small ? 15 : fine ? 13 : 17, arm = small ? 30 : 28, gap = small ? 12 : 14;
            Color outline = Color.FromArgb(20, 20, 20);
            using (SolidBrush y = new SolidBrush(Yellow))
            using (Pen o = new Pen(outline, Math.Max(3f, px * 0.6f)))
            {
                RectangleF lw = new RectangleF(cx - gap - arm, cy - w / 2, arm, w), rw = new RectangleF(cx + gap, cy - w / 2, arm, w), c = new RectangleF(cx - w / 2, cy - w / 2, w, w);
                foreach (RectangleF q in new[] { lw, rw, c }) { g.FillRectangle(y, q); if (fine) g.DrawRectangle(o, q.X, q.Y, q.Width, q.Height); }
            }

            // thrust levers: a dark slot each and a metal handle across it
            float[] xs = small ? new float[] { 206 } : new float[] { 180, 224 };
            float slotW = small ? 26 : 13, top = small ? 46 : 46, bot = small ? 210 : 210;
            foreach (float x in xs)
            {
                using (GraphicsPath s = Round(new RectangleF(x - slotW / 2, top, slotW, bot - top), slotW / 2))
                using (SolidBrush sb = new SolidBrush(Slot)) g.FillPath(sb, s);
            }
            float hy = small ? 100 : 88, hw = small ? 58 : 32, hh = small ? 34 : (fine ? 24 : 28);
            for (int i = 0; i < xs.Length; i++)
            {
                RectangleF h = new RectangleF(xs[i] - hw / 2, hy - hh / 2, hw, hh);
                using (GraphicsPath p = Round(h, hh / 3))
                {
                    using (LinearGradientBrush mb = new LinearGradientBrush(new RectangleF(h.X, h.Y - 1, h.Width, h.Height + 2), MetalHi, MetalLo, 90f))
                    {
                        ColorBlend cb = new ColorBlend();
                        cb.Colors = new[] { MetalHi, MetalMid, MetalLo };
                        cb.Positions = new[] { 0f, 0.55f, 1f };
                        mb.InterpolationColors = cb;
                        g.FillPath(mb, p);
                    }
                    using (Pen e = new Pen(Color.FromArgb(40, 44, 50), Math.Max(2.5f, px * 0.5f))) g.DrawPath(e, p);
                }
                if (fine)
                    using (Pen c = new Pen(Cyan, 4f)) g.DrawLine(c, h.Left + 6, hy, h.Right - 6, hy);   // the CL mark on the handle
            }
            if (fine)
            {
                // the detent ticks beside the slots
                using (Pen t = new Pen(Color.FromArgb(200, 226, 232, 238), 3f))
                    for (int i = 0; i < 5; i++)
                    {
                        float ty = 66 + i * 32;
                        g.DrawLine(t, 197, ty, 207, ty);
                    }
            }
        }
        return b;
    }

    static byte[] Dib(Bitmap b)
    {
        int n = b.Width;
        int maskRow = ((n + 31) / 32) * 4;
        using (MemoryStream m = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(m))
        {
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0);
            w.Write(n * n * 4 + maskRow * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            BitmapData d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] px = new byte[d.Stride * n];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
            b.UnlockBits(d);
            for (int y = n - 1; y >= 0; y--) w.Write(px, y * d.Stride, n * 4);
            for (int y = n - 1; y >= 0; y--)
            {
                byte[] row = new byte[maskRow];
                for (int x = 0; x < n; x++) if (px[y * d.Stride + x * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                w.Write(row);
            }
            return m.ToArray();
        }
    }

    static void Main(string[] args)
    {
        List<byte[]> images = new List<byte[]>();
        List<Bitmap> bmps = new List<Bitmap>();
        foreach (int n in Sizes)
        {
            Bitmap b = Draw(n);
            bmps.Add(b);
            if (n == 256) using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); images.Add(m.ToArray()); }
            else images.Add(Dib(b));
        }
        using (FileStream f = File.Create(args[0]))
        using (BinaryWriter w = new BinaryWriter(f))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i])); w.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] im in images) w.Write(im);
        }
        // preview: each size at 1x on dark and light, then 16/24/32/48 magnified, then 256
        using (Bitmap pv = new Bitmap(1100, 560))
        using (Graphics g = Graphics.FromImage(pv))
        {
            g.Clear(Color.FromArgb(32, 32, 32));
            g.FillRectangle(new SolidBrush(Color.FromArgb(243, 243, 243)), 0, 280, 1100, 280);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int band = 0; band < 2; band++)
            {
                int y0 = band * 280 + 10, x = 10;
                for (int i = 0; i < 7; i++) { g.DrawImage(bmps[i], x, y0); x += Sizes[i] + 10; }
                x = 10;
                foreach (int i in new[] { 0, 2, 3, 5 })
                {
                    int z = Sizes[i] <= 24 ? 8 : 4;
                    g.DrawImage(bmps[i], new Rectangle(x, y0 + 74, Sizes[i] * z, Sizes[i] * z));
                    x += Sizes[i] * z + 14;
                }
                g.DrawImage(bmps[8], 830, y0 + 8);
            }
            pv.Save(args[1], ImageFormat.Png);
        }
        Console.WriteLine("wrote " + args[0] + " (" + new FileInfo(args[0]).Length + " bytes)");
    }
}
