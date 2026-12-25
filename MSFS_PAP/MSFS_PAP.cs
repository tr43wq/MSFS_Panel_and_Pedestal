// Copyright (c) 2026 github.com/tr43wq. All rights reserved. Free to use; see LICENSE for the terms.
// MSFS_PAP (MSFS Panel and Pedestal): a stand-alone panel window for aircraft in MSFS 2020. The whole app is this
// one file; build.cmd compiles it (C# 5, .NET Framework 4, x64) into a single exe, MSFS_PAP.exe, that carries the
// SimConnect libraries. It opens the panel of the aircraft opened last, or first a picker of the aircraft it has
// panels for (the Skyhawk, the A320 with two panels, the A380 and the 747); a panel goes back to the picker from its menu or from the button strip of
// full screen. The start (PanelApp .. AircraftPicker), Feed, PanelWindow, TitleStrip, the pop-out windows and Sim's
// connection are common to all aircraft; the last four sections are the Skyhawk's, the A380's, the A320v2's (another
// layout of the A320's panel) and the 747's, the rest the A320's.
// The A320's panel, for the FlyByWire A32NX:
//   control column : its three panels are dragged by the grip in their top-left corner into any order, or to
//                    the far end to put the column on the other side; its controls are worked with the mouse
//   display slots  : for the sim's pop-out displays. A pop-out window dropped onto a free slot is snapped
//                    into it (frame removed) and follows this window
//   The window's shape picks how much is shown (Fit): four displays and the column, two displays and the
//   column, the column alone, or two displays side by side and the thrust panel alone. A pop-out whose slot
//   is not shown is minimized until it is.
//   overhead strip : in the four-display layout: the EXT LT switches, SEAT BELTS and NO PORTABLE ELEC DEVICE,
//                    dragged up or down, and the ECAM control panel's keys, pushed;
//                    the grip in its top-left corner puts it between the displays and the column, or at
//                    either end
// Sections, in this order:
//   start            PanelApp, Settings (MSFS_PAP.ini), Libs (SimConnect's libraries), Aircraft and Aircrafts
//                    (the list), AircraftPicker
//   window           Feed, PanelWindow, PanelForm, Ghost, TitleStrip, Art, Painter, Pedestal (drawing the column)
//   controls         Pedestal (the controls under the mouse), ThrottleMap
//   overhead         Overhead: the overhead strip's switches and keys
//   pop-out windows  Popups, DragOut, Native
//   sim              Vars, Sim: SimConnect, the values read and the commands sent
//   art              A320Art: the images of the column and the overhead strip, drawn when the app starts
//   skyhawk          the Cessna 172 Skyhawk's panel (G1000): GCtl, G1000 (its units), LCtl, Lower (the switches, levers
//                    and standby instruments under them), SkyhawkForm (its window)
//   a380             the A380X's panel: A380 (its thrust levers and ENG MASTER switches), A380Form (its window)
//   a320v2           the A320's controls laid out anew, with more of the cockpit's: A320v2 (places and own controls), its art,
//                    A320v2Form (its window)
//   b747             the 747-8's panel: B747 (its thrust levers, speed brake and flaps), B747Form (its window)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.FlightSimulator.SimConnect;
using Timer = System.Windows.Forms.Timer;

// the exe's file properties (Details)
[assembly: System.Reflection.AssemblyTitle(PanelApp.Name)]
[assembly: System.Reflection.AssemblyProduct(PanelApp.Name + " (MSFS Panel and Pedestal)")]
[assembly: System.Reflection.AssemblyCopyright(PanelApp.Copyright)]

// ========================================================================================== start
static class PanelApp
{
    // the app's name: its exe, its settings file, its libraries' folder, its client name in the sim, window titles
    public const string Name = "MSFS_PAP";
    // the copyright notice, as in LICENSE and the READMEs: the picker shows it, and the exe's properties
    public const string Copyright = "Copyright (c) 2026 github.com/tr43wq. All rights reserved.";
    public static readonly string[] Terms = {
        "저작권은 저작자 github.com/tr43wq에게 있습니다. 누구나 무료로 사용할 수",
        "있지만, 복제본·수정본 배포, 판매, 다른 프로젝트에 넣기는 저작자의 허락이",
        "필요합니다. 있는 그대로 제공되며 보증하지 않습니다." };

    // the windows' icon: MSFS_PAP.ico, which build.cmd embeds (also as the exe's own icon); null in a build
    // without it, whose windows keep the usual one
    static Icon icon;
    static bool iconTried;
    public static Icon AppIcon
    {
        get
        {
            if (!iconTried)
            {
                iconTried = true;
                try
                {
                    using (Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(Name + ".ico"))
                        if (s != null) icon = new Icon(s);
                }
                catch (Exception) { }
            }
            return icon;
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        // started by Libs as the cleaner of a panel's libraries: no window, waits for that panel to end
        if (args.Length == 3 && args[0] == Libs.CleanArg) { Libs.Clean(args[1], args[2]); return; }
        Libs.Prepare();   // before anything that touches SimConnect
        Run();
    }

    // apart from Main, so nothing SimConnect is loaded before Libs is ready
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run()
    {
        Native.SetDpiAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // the aircraft opened last opens at once; the picker comes first when there is none, and whenever a panel
        // goes back to it
        Aircraft a = Aircrafts.Find(Settings.Get("aircraft")), last = a;
        while (true)
        {
            if (a == null) a = AircraftPicker.Choose(last);
            if (a == null) return;            // the picker closed without a choice: the app ends
            Settings.Set("aircraft", a.Model);
            if (!a.Open()) return;            // its panel closed: the app ends
            last = a;
            a = null;                         // its panel went back to the picker
        }
    }
}

// MSFS_PAP.ini beside the exe, key=value lines: the aircraft opened last (aircraft) and the panels' own keys.
// Each part of the app writes its own keys and keeps the other lines as they are.
static class Settings
{
    public static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PanelApp.Name + ".ini");

    public static string Get(string key)
    {
        try
        {
            foreach (string line in File.ReadAllLines(FilePath))
            {
                int i = line.IndexOf('=');
                if (i > 0 && line.Substring(0, i) == key) return line.Substring(i + 1).Trim();
            }
        }
        catch (Exception) { }
        return null;
    }

    // key, value, key, value ...: each written over its line, or added at the end
    public static void Set(params string[] kv)
    {
        try
        {
            List<string> lines = new List<string>();
            if (File.Exists(FilePath)) lines.AddRange(File.ReadAllLines(FilePath));
            for (int k = 0; k + 1 < kv.Length; k += 2)
            {
                string key = kv[k] + "=";
                int at = lines.FindIndex(l => l.StartsWith(key));
                if (at >= 0) lines[at] = key + kv[k + 1];
                else lines.Add(key + kv[k + 1]);
            }
            File.WriteAllLines(FilePath, lines);
        }
        catch (Exception) { }
    }
}

// SimConnect's libraries travel inside the exe: build.cmd embeds lib\*.dll as resources named "lib.<file>". Each
// run writes them to its own folder, %LOCALAPPDATA%\MSFS_PAP\run-<process id> (else under %TEMP%), and loads them
// from there: the managed wrapper is a mixed C++/CLI assembly, which cannot be loaded from memory. The folder goes
// when the panel ends, however it ends: a cleaner (this exe again, without a window) waits for the panel's process
// and deletes it once Windows has let go of the libraries. A folder left behind anyway (the cleaner ended too, or
// an older build's lib-<hash>) is deleted when a panel next starts. Built without them, the exe uses the libraries
// beside it.
static class Libs
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
    const string Prefix = "lib.", Top = PanelApp.Name, Run = "run-";
    internal const string CleanArg = "--clean-libs";
    // where the libraries were written (SimConnect.cfg goes there too), null when they are beside the exe
    internal static string Dir;

    internal static void Prepare()
    {
        System.Reflection.Assembly me = System.Reflection.Assembly.GetExecutingAssembly();
        List<string> names = new List<string>();
        foreach (string n in me.GetManifestResourceNames()) if (n.StartsWith(Prefix)) names.Add(n);
        if (names.Count == 0) return;
        List<byte[]> data = new List<byte[]>();
        foreach (string n in names)
            using (Stream s = me.GetManifestResourceStream(n))
            using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); data.Add(m.ToArray()); }
        int pid = Process.GetCurrentProcess().Id;
        foreach (string root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.GetTempPath() })
        {
            if (string.IsNullOrEmpty(root)) continue;
            string top = Path.Combine(root, Top);
            Sweep(top, pid);
            string dir = Path.Combine(top, Run + pid);
            if (WriteAll(dir, names, data)) { Dir = dir; break; }
        }
        if (Dir == null) return;   // nowhere to write: the libraries beside the exe, if any
        StartCleaner(pid);
        SetDllDirectory(Dir);                                  // the C++ runtime the wrapper needs
        LoadLibrary(Path.Combine(Dir, "SimConnect.dll"));      // the native client, which the wrapper imports
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            new System.Reflection.AssemblyName(e.Name).Name == "Microsoft.FlightSimulator.SimConnect"
                ? System.Reflection.Assembly.LoadFrom(Path.Combine(Dir, "Microsoft.FlightSimulator.SimConnect.dll")) : null;
    }

    // the libraries written into dir (a folder of this run's own, or one a dead process with this id left)
    static bool WriteAll(string dir, List<string> names, List<byte[]> data)
    {
        try
        {
            Directory.CreateDirectory(dir);
            for (int i = 0; i < names.Count; i++) File.WriteAllBytes(Path.Combine(dir, names[i].Substring(Prefix.Length)), data[i]);
            return true;
        }
        catch (Exception) { return false; }
    }

    // the folders in top that no panel uses any more: one whose process is still there is left alone (it may be
    // starting), and so is one whose SimConnect.dll cannot be deleted (a panel has it loaded)
    static void Sweep(string top, int me)
    {
        try
        {
            if (!Directory.Exists(top)) return;
            foreach (string d in Directory.GetDirectories(top))
            {
                string name = Path.GetFileName(d);
                int pid;
                if (name == Run + me) continue;   // this run's: written over
                if (name.StartsWith(Run) && int.TryParse(name.Substring(Run.Length), out pid) && Alive(pid)) continue;
                try
                {
                    string sc = Path.Combine(d, "SimConnect.dll");
                    if (File.Exists(sc)) File.Delete(sc);
                    Directory.Delete(d, true);
                }
                catch (Exception) { }
            }
        }
        catch (Exception) { }
    }

    static bool Alive(int pid)
    {
        try { using (Process p = Process.GetProcessById(pid)) return !p.HasExited; }
        catch (ArgumentException) { return false; }    // no such process
        catch (Exception) { return true; }             // there, but not ours to look at
    }

    // this exe again as the cleaner of Dir, without a window; if it cannot start, the next panel sweeps the folder
    static void StartCleaner(int pid)
    {
        try
        {
            ProcessStartInfo si = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
                CleanArg + " " + pid + " \"" + Dir + "\"");
            si.UseShellExecute = false;
            si.CreateNoWindow = true;
            si.WorkingDirectory = Path.GetTempPath();   // not in the folder it deletes
            Process.Start(si).Dispose();
        }
        catch (Exception) { }
    }

    // the cleaner: waits for the panel (pid) to end, then deletes its folder (only a run-<pid> folder in a
    // MSFS_PAP folder), and the MSFS_PAP folder too when nothing else is left in it
    internal static void Clean(string pidText, string dir)
    {
        int pid;
        if (!int.TryParse(pidText, out pid)) return;
        dir = dir.TrimEnd('\\');
        string top = Path.GetDirectoryName(dir);
        if (Path.GetFileName(dir) != Run + pid || !string.Equals(Path.GetFileName(top), Top, StringComparison.OrdinalIgnoreCase)) return;
        try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(); }
        catch (Exception) { }   // already gone
        for (int i = 0; i < 40 && Directory.Exists(dir); i++)
        {
            try { Directory.Delete(dir, true); }
            catch (Exception) { Thread.Sleep(250); }   // the libraries are let go a moment after the process ends
        }
        try { if (Directory.GetFileSystemEntries(top).Length == 0) Directory.Delete(top); }
        catch (Exception) { }
    }
}

// An aircraft the app has a panel for: what the picker shows of it (Model also names it in MSFS_PAP.ini), and
// Open, which runs its panel (its sim side and its window) until that window closes, and is true when it closed
// to go back to the picker.
sealed class Aircraft
{
    public string Maker, Model, Addon, Platform;
    public Func<bool> Open;
}

// The aircraft the picker offers, in its order. Another one is added with its own panel (window, sim side and art,
// as PanelForm, Sim and A320Art are the A320's, SkyhawkForm, G1000 and Sim's G1000 part the Skyhawk's, and A380Form, A380 and Sim's A380 part the
// A380's; A320v2Form and A320v2 are a second panel for the A320, over the same Sim; B747Form, B747 and Sim's 747 part the 747's) and an entry here.
static class Aircrafts
{
    public static readonly Aircraft[] All =
    {
        new Aircraft
        {
            Maker = "CESSNA", Model = "C172", Addon = "Skyhawk G1000", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start(Craft.C172);
                SkyhawkForm f = new SkyhawkForm();
                Application.Run(f);
                Feed.Stop();
                return f.ToPicker;
            },
        },
        new Aircraft
        {
            Maker = "AIRBUS", Model = "A320", Addon = "FlyByWire A32NX", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start(Craft.A320);
                PanelForm f = new PanelForm();
                Application.Run(f);
                Feed.Stop();
                return f.ToPicker;
            },
        },
        new Aircraft
        {
            Maker = "AIRBUS", Model = "A320v2", Addon = "FlyByWire A32NX", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start(Craft.A320);      // the same aircraft as the A320's panel
                A320v2Form f = new A320v2Form();
                Application.Run(f);
                Feed.Stop();
                return f.ToPicker;
            },
        },
        new Aircraft
        {
            Maker = "AIRBUS", Model = "A380", Addon = "FlyByWire A380X", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start(Craft.A380);
                A380Form f = new A380Form();
                Application.Run(f);
                Feed.Stop();
                return f.ToPicker;
            },
        },
        new Aircraft
        {
            Maker = "BOEING", Model = "B747", Addon = "Salty 747-8i", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start(Craft.B747);
                B747Form f = new B747Form();
                Application.Run(f);
                Feed.Stop();
                return f.ToPicker;
            },
        },
    };

    public static Aircraft Find(string model)
    {
        foreach (Aircraft a in All) if (a.Model == model) return a;
        return null;
    }
}

// The aircraft picker, shown when no aircraft was opened before and when a panel goes back to it: a card per
// aircraft and one for those still to come. A card is picked with a click, or with the arrow keys and Enter; Esc or
// closing the window ends the app. Drawn in logical units scaled to the DPI of
// the monitor it is on; it opens in the middle of the one the pointer is on.
class AircraftPicker : Form
{
    const float PadX = 40, HeadH = 120, CardW = 220, CardH = 236, Gap = 24, FootH = 64, CopyH = 104;   // CopyH: the copyright under the keys line
    const int PerRow = 3;
    const string Kor = "Malgun Gothic", Num = "Bahnschrift";
    static readonly Color Back = Color.FromArgb(20, 23, 28), Card = Color.FromArgb(40, 46, 57), CardHot = Color.FromArgb(54, 62, 76),
        Edge = Color.FromArgb(84, 94, 110), Cyan = Color.FromArgb(0x20, 0xCE, 0xFF), Ink = Color.FromArgb(226, 232, 238),
        Dim = Color.FromArgb(140, 150, 164), Faint = Color.FromArgb(96, 104, 116);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    readonly Aircraft[] list = Aircrafts.All;
    readonly int cols;
    readonly float lw, lh;     // the window's inside, logical
    float scale;
    int sel;
    Aircraft chosen;

    // the aircraft picked, or null when the window was closed without one; the card of current (the aircraft
    // opened last) is the one selected at first
    public static Aircraft Choose(Aircraft current)
    {
        using (AircraftPicker f = new AircraftPicker())
        {
            f.sel = Math.Max(0, Array.IndexOf(f.list, current));
            f.ShowDialog();
            return f.chosen;
        }
    }

    AircraftPicker()
    {
        Text = PanelApp.Name + " - 기체 선택";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Back;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        int cards = list.Length + 1;
        cols = Math.Min(PerRow, cards);
        int rows = (cards + cols - 1) / cols;
        lw = 2 * PadX + cols * CardW + (cols - 1) * Gap;
        lh = HeadH + rows * CardH + (rows - 1) * Gap + FootH + CopyH;
        Point at = Cursor.Position;
        scale = DpiAt(at) / 96f;
        ClientSize = new Size((int)Math.Round(lw * scale), (int)Math.Round(lh * scale));
        Rectangle wa = Screen.FromPoint(at).WorkingArea;
        Location = new Point(wa.Left + Math.Max(0, (wa.Width - Width) / 2), wa.Top + Math.Max(0, (wa.Height - Height) / 2));
    }

    static float DpiAt(Point p)
    {
        try
        {
            uint x, y;
            if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y) == 0 && x > 0) return x;   // nearest monitor, effective DPI
        }
        catch (Exception) { }   // before Windows 8.1
        return 96;
    }

    // a dark title bar, as the window (Windows 10 20H1 and later; else the usual one)
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref on, 4); }   // DWMWA_USE_IMMERSIVE_DARK_MODE
        catch (Exception) { }
    }

    // moved to a monitor of another scale
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x02E0)   // WM_DPICHANGED
        {
            scale = (m.WParam.ToInt64() & 0xFFFF) / 96f;
            ClientSize = new Size((int)Math.Round(lw * scale), (int)Math.Round(lh * scale));
            Invalidate();
        }
    }

    RectangleF CardRect(int i)
    {
        return new RectangleF(PadX + (i % cols) * (CardW + Gap), HeadH + (i / cols) * (CardH + Gap), CardW, CardH);
    }

    // the aircraft whose card is under a point of the window's inside, else -1
    int CardAt(Point p)
    {
        PointF q = new PointF(p.X / scale, p.Y / scale);
        for (int i = 0; i < list.Length; i++) if (CardRect(i).Contains(q)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = CardAt(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i >= 0 && i != sel) { sel = i; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = CardAt(e.Location);
        if (e.Button == MouseButtons.Left && i >= 0) Pick(i);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        switch (key)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Enter: case Keys.Space: Pick(sel); return true;
            case Keys.Left: Step(-1); return true;
            case Keys.Right: Step(1); return true;
            case Keys.Up: Step(-cols); return true;
            case Keys.Down: Step(cols); return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    void Step(int d)
    {
        int i = sel + d;
        if (i >= 0 && i < list.Length && i != sel) { sel = i; Invalidate(); }
    }

    void Pick(int i)
    {
        chosen = list[i];
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);
        Write(g, "기체 선택", PadX, 52, 26, Ink, true, Kor, false);
        Write(g, "패널을 열 기체를 고르세요", PadX, 88, 14, Dim, false, Kor, false);
        for (int i = 0; i < list.Length; i++) DrawCard(g, CardRect(i), list[i], i == sel);
        DrawToCome(g, CardRect(list.Length));
        Write(g, "클릭 또는 Enter: 열기      Esc: 닫기", PadX, lh - CopyH - FootH / 2, 12, Faint, false, Kor, false);
        // the copyright, under a line
        float y = lh - CopyH;
        using (Pen line = new Pen(Card, 1.5f)) g.DrawLine(line, PadX, y, lw - PadX, y);
        Write(g, PanelApp.Copyright, PadX, y + 24, 12, Dim, false, Num, false);
        for (int i = 0; i < PanelApp.Terms.Length; i++) Write(g, PanelApp.Terms[i], PadX, y + 48 + i * 19, 12, Dim, false, Kor, false);
    }

    static void DrawCard(Graphics g, RectangleF r, Aircraft a, bool hot)
    {
        using (GraphicsPath p = Round(r, 10))
        {
            using (SolidBrush b = new SolidBrush(hot ? CardHot : Card)) g.FillPath(b, p);
            using (Pen e = new Pen(hot ? Cyan : Edge, hot ? 2.5f : 1.5f)) g.DrawPath(e, p);
        }
        float x = r.Left + 24;
        Write(g, a.Maker, x, r.Top + 34, 14, hot ? Cyan : Dim, false, Num, false);
        // as large as the card is wide enough for
        float size = 56;
        using (Font f = new Font(Num, size, FontStyle.Regular, GraphicsUnit.Pixel))
            size = Math.Min(size, size * (r.Right - 30 - x) / g.MeasureString(a.Model, f, 9999, StringFormat.GenericTypographic).Width);
        Write(g, a.Model, x - 3, r.Top + 82, size, Ink, false, Num, false);
        using (Pen e = new Pen(Edge, 1.5f)) g.DrawLine(e, x, r.Top + 124, r.Right - 24, r.Top + 124);
        Write(g, a.Addon, x, r.Top + 150, 17, Ink, false, Num, false);
        Write(g, a.Platform, x, r.Top + 176, 15, Dim, false, Num, false);
        if (hot) Write(g, "열기 ›", x, r.Bottom - 30, 15, Cyan, true, Kor, false);
    }

    // the card for aircraft still to come: a dashed outline with a plus
    static void DrawToCome(Graphics g, RectangleF r)
    {
        using (GraphicsPath p = Round(r, 10))
        using (Pen e = new Pen(Faint, 1.5f))
        {
            e.DashStyle = DashStyle.Dash;
            g.DrawPath(e, p);
        }
        float cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2 - 14;
        using (Pen e = new Pen(Faint, 2.5f))
        {
            g.DrawLine(e, cx - 14, cy, cx + 14, cy);
            g.DrawLine(e, cx, cy - 14, cx, cy + 14);
        }
        Write(g, "다른 기체는 추가 예정", cx, cy + 44, 13, Faint, false, Kor, true);
    }

    // text vertically centred on y, from x (or centred on x)
    static void Write(Graphics g, string s, float x, float y, float size, Color c, bool bold, string family, bool centre)
    {
        using (Font f = new Font(family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (SolidBrush b = new SolidBrush(c))
        using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip))
        {
            sf.LineAlignment = StringAlignment.Center;
            sf.Alignment = centre ? StringAlignment.Center : StringAlignment.Near;
            g.DrawString(s, f, b, new RectangleF(centre ? x - 500 : x, y - size, 1000, size * 2), sf);
        }
    }

    static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// ========================================================================================= window
enum Craft { A320, C172, A380, B747 }

// SimConnect on a worker thread; the window reads the latest computed values (a fresh dictionary each time)
// Values is replaced only when one of them changed, so the window repaints only then (a new dictionary each time:
// the window keeps the one it painted and compares references).
static class Feed
{
    static volatile Dictionary<string, object> values = new Dictionary<string, object>();
    static volatile bool connected;
    public static Dictionary<string, object> Values { get { return values; } }
    public static bool Connected { get { return connected; } }

    static Thread thread;
    static volatile bool stop;

    // craft: whose panel it is for (Sim)
    public static void Start(Craft craft)
    {
        if (thread != null) return;
        Sim.AppInit(craft);
        stop = false;
        thread = new Thread(Run);
        thread.IsBackground = true;
        thread.Name = "SimConnect";
        thread.Start();
    }

    // its panel has closed: the commands still queued are sent, then the connection is closed (Start opens it again)
    public static void Stop()
    {
        if (thread == null) return;
        stop = true;
        thread.Join(3000);
        thread = null;
        connected = false;
        values = new Dictionary<string, object>();
    }

    static void Run()
    {
        DateTime last = DateTime.MinValue;
        while (!stop)
        {
            bool ok = false;
            try { ok = Sim.AppPump(); } catch (Exception) { }
            connected = ok;
            if (ok && (DateTime.Now - last).TotalMilliseconds >= 33)
            {
                last = DateTime.Now;
                try
                {
                    Dictionary<string, object> v = Sim.AppCompute();
                    if (!Same(v, values)) values = v;
                }
                catch (Exception) { }
            }
            Thread.Sleep(10);
        }
        try { Sim.AppEnd(); } catch (Exception) { }
    }

    static bool Same(Dictionary<string, object> a, Dictionary<string, object> b)
    {
        if (a.Count != b.Count) return false;
        foreach (KeyValuePair<string, object> e in a)
        {
            object o;
            if (!b.TryGetValue(e.Key, out o) || !Equals(e.Value, o)) return false;
        }
        return true;
    }
}

// What the panels' windows have in common: the slots for the sim's pop-outs (as Popups, DragOut and TitleStrip use
// them), full screen, the z-order under the pop-outs, and going back to the aircraft picker.
abstract class PanelWindow : Form
{
    protected Popups popups;             // made by the panel's constructor
    protected ToolStripMenuItem fullItem;
    protected bool fullScreen;
    protected Rectangle normalBounds;    // the window's place outside full screen

    // slots 0 .. 3 (a panel with fewer shows only its own): whether the layout shows slot i, its place in screen
    // pixels (empty if not shown), and the slot a pop-out's title names (-1 for none)
    public abstract bool SlotShown(int i);
    public abstract Rectangle SlotScreenRect(int i);
    public abstract int SlotFor(string title);
    // whose displays its slots take: panels of one aircraft hand their pop-outs on to each other (Popups)
    public virtual string Displays { get { return GetType().Name; } }
    protected abstract void Relayout();                          // the window's size changed
    protected virtual void MouseMoved(Point c, bool leftDown) { }
    protected virtual void InputSeen() { }                       // a key or the mouse was used

    public bool IsShown { get { return Visible && WindowState != FormWindowState.Minimized; } }
    public bool FullScreen { get { return fullScreen; } }
    protected static int Px(float v) { return (int)Math.Round(v); }
    protected static string[] TitleWords(string title) { return Regex.Split(title.ToUpperInvariant(), "[^A-Z0-9/]+"); }

    // is a saved window place still on a connected screen, and of a usable size?
    protected static bool OnScreen(Rectangle b)
    {
        if (b.Width < 200 || b.Height < 150) return false;
        foreach (Screen s in Screen.AllScreens) if (s.WorkingArea.IntersectsWith(b)) return true;
        return false;
    }

    // ---------------------------------------------------------------- window state
    // how far down the strip with the window buttons reaches in full screen (TitleStrip)
    public virtual int StripHeight { get { return Math.Max(28, (int)Math.Round(Height * 0.037)); } }

    // Full screen: no title bar, the whole monitor including the taskbar's strip. The window is kept on top
    // (with the snapped pop-outs above it), else the taskbar comes back over it whenever another window,
    // such as the sim, is clicked.
    protected void SetFullScreen(bool on)
    {
        if (on == fullScreen) return;
        fullScreen = on;
        if (on)
        {
            normalBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            Rectangle screen = Screen.FromControl(this).Bounds;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            Bounds = screen;
            TopMost = true;
        }
        else
        {
            TopMost = false;
            FormBorderStyle = FormBorderStyle.Sizable;
            Bounds = normalBounds;
        }
        fullItem.Checked = on;
        Relayout();
        popups.Follow();
        popups.Raise();
    }

    public void ExitFullScreen() { SetFullScreen(false); }

    // maximize (button, title bar double-click, Win+Up) goes to full screen
    protected override void WndProc(ref Message m)
    {
        const int WM_SYSCOMMAND = 0x0112, SC_MAXIMIZE = 0xF030, WM_WINDOWPOSCHANGING = 0x0046;
        const int WM_MOUSEMOVE = 0x0200, MK_LBUTTON = 1;
        // keys (WM_KEYDOWN .. WM_SYSDEADCHAR), the mouse (WM_MOUSEMOVE .. WM_MOUSEHWHEEL, WM_MOUSELEAVE): repaint
        if ((m.Msg >= 0x0100 && m.Msg <= 0x0109) || (m.Msg >= 0x0200 && m.Msg <= 0x020E) || m.Msg == 0x02A3) InputSeen();
        if (m.Msg == WM_SYSCOMMAND && (m.WParam.ToInt64() & 0xFFF0) == SC_MAXIMIZE)
        {
            SetFullScreen(true);
            return;
        }
        if (m.Msg == WM_WINDOWPOSCHANGING && !fullScreen && popups != null) StayUnderPopups(m.LParam);
        if (m.Msg == WM_MOUSEMOVE)
        {
            long lp = m.LParam.ToInt64();
            MouseMoved(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)), (m.WParam.ToInt64() & MK_LBUTTON) != 0);
        }
        base.WndProc(ref m);
    }

    // In a normal window the snapped pop-outs are above the panel only by z-order, and a click on the panel
    // (activation) would put it over them. So whenever the panel is about to go above the lowest shown
    // pop-out, it goes directly under that one instead; when it comes to the top, the pop-outs are first
    // brought there, so the panel still comes up over other programs' windows.
    void StayUnderPopups(IntPtr lParam)
    {
        Native.WINDOWPOS wp = (Native.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(Native.WINDOWPOS));
        if ((wp.flags & Native.SWP_NOZORDER) != 0) return;
        IntPtr after = wp.hwndInsertAfter;
        long a = after.ToInt64();
        if (a == 1 || a == -1 || a == -2) return;          // HWND_BOTTOM, HWND_TOPMOST, HWND_NOTOPMOST: left as asked
        bool toTop = a == 0;
        IntPtr low = popups.LowestShown(toTop);
        Sim.AppTrace("z-order asked: after " + a.ToString("X") + " flags " + wp.flags.ToString("X") + ", lowest pop-out " + low.ToInt64().ToString("X"));
        if (low == IntPtr.Zero || low == after) return;
        if (!toTop && !Popups.AtOrAbove(after, low)) return;   // going under the pop-outs anyway
        Sim.AppTrace("z-order: under the lowest pop-out instead");
        wp.hwndInsertAfter = low;
        Marshal.StructureToPtr(wp, lParam, false);
    }

    // the taskbar came up over the full-screen window: back on top of it
    public void AboveTaskbar()
    {
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        popups.Raise();
    }

    // closed to go back to the aircraft picker (Aircrafts reads it once the window has closed)
    public bool ToPicker { get; private set; }
    public void BackToPicker() { ToPicker = true; Close(); }
}

// The A320's window. The layout works in logical units (1920 x 1080 for the full layout), scaled to the window with
// the aspect kept.
class PanelForm : PanelWindow
{
    // PED_X: where ped_base and Pedestal put the column; it is drawn shifted to ColX when it sits on the left
    public const float W = 1920, H = 1080, PED_X = 1280, PED_W = 640;
    static readonly string[] SlotNames = { "PFD", "ND", "E/WD", "SD" };
    static readonly Color GridColor = Color.FromArgb(0x5A, 0x62, 0x6E);
    // The layouts, in logical units. The one nearest to the window's shape (width / height, on a log scale) is used:
    //   Four   1920 x 1080  four displays (2 x 2, 540 x 540 cells), the overhead strip and the column
    //   Two    1280 x 1080  two displays one above the other (640 x 540 cells) and the column
    //   Column  640 x 1080  the column alone
    //   Wide   1920 x  540  two displays side by side (640 x 540 cells) and the thrust panel alone
    // The A32NX displays are square: in a 640 x 540 cell a pop-out shows them 540 x 540 with black margins at the
    // sides, so in Four the cells are square and the margins make room for the overhead strip (Overhead.W) beside
    // the column, the displays keeping their size.
    // The two displays are picked in the menu (PFD + ND unless changed); the first is the top / left one.
    enum Fit { Four, Two, Column, Wide }
    const float CELL_H = 540;
    float CellW { get { return fit == Fit.Four ? CELL_H : 640; } }
    float StripW { get { return fit == Fit.Four ? Overhead.W : 0; } }
    static readonly int[][] Pairs = { new[] { 0, 1 }, new[] { 0, 2 }, new[] { 0, 3 }, new[] { 1, 2 }, new[] { 1, 3 }, new[] { 2, 3 } };
    Fit fit = Fit.Four;
    int[] pair = { 0, 1 };
    readonly ToolStripMenuItem pairMenu;

    readonly Art art;
    readonly ToolStripMenuItem sideItem;
    float k = 1, ox, oy;                 // logical -> client pixels: x * k + ox
    Bitmap background;
    // The window's live parts: the column's panels 0 .. 2 and the overhead strip (STRIP). Each is repainted only
    // when a value it read when it was last drawn has changed (drawnFrom: the values it was drawn from; reads:
    // the ones it read), when the pointer or the keyboard is used (touched), or while the strip waits on a
    // timeout; all of the window when the waiting screen comes or goes (paintedConnected).
    readonly Dictionary<string, object>[] drawnFrom = new Dictionary<string, object>[4];
    readonly HashSet<string>[] reads = { new HashSet<string>(), new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };
    bool paintedConnected;
    bool touched;
    // control column panels, top to bottom (see Pedestal.BandY); one is dragged to a new place with the left button
    // by default (and as the menu resets it): landing gear (RMP 1, gear, autobrake) at the top, thrust in the middle,
    // speed brake (rudder trim, parking brake, speed brake, flaps) at the bottom
    static readonly int[] DefaultOrder = { 2, 0, 1 };
    int[] order = (int[])DefaultOrder.Clone();
    bool colLeft;                        // the column on the left of the displays (dragged to the left end)
    // the overhead strip (Four layout), moved by the grip in its top-left corner: between the displays and the
    // column, on the column's outer side, or on the displays' outer side
    enum StripAt { Between, Column, Displays }
    StripAt stripAt = StripAt.Between;
    StripAt previewAt;                   // where the carried strip would go if dropped now
    const int STRIP = 3;                 // dragSec / ctlPanel: the overhead strip rather than a column panel
    int dragSec = -1;                    // the pressed panel
    bool dragging;                       // moved far enough to be carried
    Point downAt;
    float grabX, grab;                   // pointer from the panel's left edge / band top (logical)
    float dragLeft, dragTop;             // where the carried panel is (logical)
    int[] preview;                       // the order if it were dropped now
    int ctlPanel = -1;                   // the panel whose control is being operated (controls)
    int ctlLost;                         // frames with the button found up while operating
    bool previewLeft;                    // the side if it were dropped now
    Ghost carried, zone;                 // the carried panel, and the other side lit up while it would go there
    int GridCols { get { return fit == Fit.Two ? 1 : fit == Fit.Column ? 0 : 2; } }
    int GridRows { get { return fit == Fit.Wide ? 1 : fit == Fit.Column ? 0 : 2; } }
    float CW { get { return PED_W + StripW + GridCols * CellW; } }       // the layout's logical size
    float CH { get { return fit == Fit.Wide ? CELL_H : H; } }
    bool ThrustOnly { get { return fit == Fit.Wide; } }
    float ColX { get { return XOf(colLeft, stripAt, 0); } }
    float StripX { get { return XOf(colLeft, stripAt, 1); } }
    float DispX { get { return XOf(colLeft, stripAt, 2); } }
    // x of the column (part 0), the overhead strip (1) or the displays (2), the column on the left or not and the
    // strip at `at`. Left to right with the column on the right: displays, strip, column (Between); displays,
    // column, strip (Column); strip, displays, column (Displays). With the column on the left, mirrored.
    float XOf(bool left, StripAt at, int part)
    {
        float gw = GridCols * CellW, sw = StripW;
        float gx = at == StripAt.Displays ? sw : 0;
        float cx = at == StripAt.Column ? gw : at == StripAt.Displays ? sw + gw : gw + sw;
        float sx = at == StripAt.Column ? gw + PED_W : at == StripAt.Displays ? 0 : gw;
        float x = part == 0 ? cx : part == 1 ? sx : gx, w = part == 0 ? PED_W : part == 1 ? sw : gw;
        return left ? CW - x - w : x;
    }

    public PanelForm()
    {
        Text = PanelApp.Name + " - A320";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        BackColor = Color.Black;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(480, 300);
        art = new Art();
        popups = new Popups(this);
        TitleStrip strip = new TitleStrip(this);
        FormClosed += delegate { strip.Dispose(); };

        ContextMenuStrip menu = new ContextMenuStrip();
        fullItem = new ToolStripMenuItem("전체 화면 (F11)", null, delegate { SetFullScreen(!fullScreen); });
        menu.Items.Add(fullItem);
        menu.Items.Add(new ToolStripMenuItem("팝업창 모두 풀기", null, delegate { popups.ReleaseAll(); }));
        menu.Items.Add(new ToolStripMenuItem("스로틀 영역 순서 초기화", null, delegate { SetLayout(DefaultOrder, colLeft); }));
        sideItem = new ToolStripMenuItem("스로틀 영역 왼쪽에 두기", null, delegate { SetLayout(order, !colLeft); });
        menu.Items.Add(sideItem);
        pairMenu = new ToolStripMenuItem("디스플레이 2개일 때 보일 화면");
        foreach (int[] q in Pairs)
        {
            int[] pq = q;
            ToolStripMenuItem it = new ToolStripMenuItem(SlotNames[pq[0]] + " + " + SlotNames[pq[1]], null, delegate { SetPair(pq); });
            it.Tag = pq;
            pairMenu.DropDownItems.Add(it);
        }
        menu.Items.Add(pairMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("기체 선택", null, delegate { BackToPicker(); }));
        menu.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Close(); }));
        ContextMenuStrip = menu;

        LoadSettings();
        sideItem.Checked = colLeft;
        CheckPair();
        // up to 30 frames a second, each painting only the parts that may have changed (see drawnFrom)
        Timer frame = new Timer();
        frame.Interval = 33;
        frame.Tick += delegate
        {
            // a release that never came (the rudder trim must not keep turning)
            if (ctlPanel >= 0 && (MouseButtons & MouseButtons.Left) == 0 && ++ctlLost > 10) EndControl(false, Point.Empty, "button up for 10 frames");
            if (Feed.Connected != paintedConnected) Invalidate();
            else if (touched) InvalidateLive();
            else
            {
                Dictionary<string, object> v = Feed.Values;
                for (int s = 0; s <= STRIP; s++)
                    if (drawnFrom[s] != v)
                    {
                        if (Changed(reads[s], drawnFrom[s], v)) InvalidatePart(s);
                        else drawnFrom[s] = v;   // what it shows holds for these values too
                    }
                if (Overhead.Waiting) InvalidatePart(STRIP);
                if (Pedestal.Waiting) InvalidatePart(1);
            }
            touched = false;
        };
        frame.Start();
        // the window's place, size and full screen are saved a moment after they last changed, not only on
        // closing: a panel that is killed or crashes keeps them too
        Timer saveSoon = new Timer();
        saveSoon.Interval = 1000;
        saveSoon.Tick += delegate { saveSoon.Stop(); SaveSettings(); };
        Move += delegate { popups.Follow(); saveSoon.Stop(); saveSoon.Start(); };
        Resize += delegate
        {
            // maximized some other way (dragged to the top edge): full screen instead
            if (WindowState == FormWindowState.Maximized && !fullScreen && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { if (WindowState == FormWindowState.Maximized) SetFullScreen(true); });
            Relayout();
            popups.Follow();
            saveSoon.Stop(); saveSoon.Start();
        };
        Activated += delegate { popups.Raise(); };
        Deactivate += delegate { EndDrag("deactivated"); EndControl(false, Point.Empty, "deactivated"); Pedestal.ComCancel(); touched = true; };
        FormClosing += delegate
        {
            EndControl(false, Point.Empty, "closing");
            SaveSettings();
            if (ToPicker) popups.HandOver();   // the pop-outs go back into their slots when the panel opens again
            popups.ReleaseAll();
        };
        KeyPress += (s, e) => { if (Pedestal.ComEditing) { Pedestal.ComKey(e.KeyChar); e.Handled = true; } };
        KeyDown += (s, e) =>
        {
            if (Pedestal.ComEditing && (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter))
            {
                if (e.KeyCode == Keys.Enter) Pedestal.ComEnter(); else Pedestal.ComCancel();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape && ctlPanel >= 0) EndControl(false, Point.Empty, "Esc");
            else if (e.KeyCode == Keys.Escape && dragSec >= 0) EndDrag("Esc");
            else if (e.KeyCode == Keys.F11) SetFullScreen(!fullScreen);
            else if (e.KeyCode == Keys.Escape && fullScreen) SetFullScreen(false);
        };
        Relayout();
    }

    // ---------------------------------------------------------------- layout
    protected override void Relayout()
    {
        Size c = ClientSize;
        if (c.Width < 1 || c.Height < 1) return;
        Fit f = FitFor(c);
        if (f != fit)
        {
            EndDrag("layout changed");
            fit = f;
            Sim.AppTrace("layout " + f);
        }
        k = Math.Min(c.Width / CW, c.Height / CH);
        ox = (float)Math.Round((c.Width - CW * k) / 2);
        oy = (float)Math.Round((c.Height - CH * k) / 2);
        art.ClearScaled();
        if (background != null) { background.Dispose(); background = null; }
        Invalidate();
    }

    static float Aspect(Fit f)
    {
        return f == Fit.Four ? 1920f / 1080 : f == Fit.Two ? 1280f / 1080 : f == Fit.Column ? 640f / 1080 : 1920f / 540;
    }

    // the layout nearest to the window's shape
    static Fit FitFor(Size c)
    {
        double a = c.Width / (double)c.Height, best = double.MaxValue;
        Fit pick = Fit.Four;
        foreach (Fit f in new[] { Fit.Four, Fit.Two, Fit.Column, Fit.Wide })
        {
            double d = Math.Abs(Math.Log(a / Aspect(f)));
            if (d < best) { best = d; pick = f; }
        }
        return pick;
    }

    // the cell display slot i takes in this layout's grid, if the layout shows it
    bool SlotCell(int i, out int col, out int row)
    {
        col = row = 0;
        if (fit == Fit.Four) { col = i % 2; row = i / 2; return true; }
        int at = Array.IndexOf(pair, i);
        if (fit == Fit.Column || at < 0) return false;
        if (fit == Fit.Two) row = at; else col = at;
        return true;
    }
    public override bool SlotShown(int i) { int col, row; return SlotCell(i, out col, out row); }

    // a display slot in screen pixels, 2 logical px inside the dividing lines; empty if it is not shown
    public override Rectangle SlotScreenRect(int i)
    {
        int col, row;
        if (!SlotCell(i, out col, out row)) return Rectangle.Empty;
        float x = DispX + col * CellW, y = row * CELL_H;
        int x0 = Px(ox + (x + (col > 0 ? 2 : 0)) * k), x1 = Px(ox + (x + CellW - (col < GridCols - 1 ? 2 : 0)) * k);
        int y0 = Px(oy + (y + (row > 0 ? 2 : 0)) * k), y1 = Px(oy + (y + CELL_H - (row < GridRows - 1 ? 2 : 0)) * k);
        Point p = PointToScreen(new Point(x0, y0));
        return new Rectangle(p.X, p.Y, x1 - x0, y1 - y0);
    }
    public override string Displays { get { return "A32NX"; } }
    public override int SlotFor(string title) { return DisplayOf(title); }
    // slot named by a title word: PFD 0, ND 1, EWD (E/WD) 2, SD 3; -1 for none
    internal static int DisplayOf(string title)
    {
        foreach (string w in TitleWords(title))
        {
            if (w == "PFD") return 0;
            if (w == "ND") return 1;
            if (w == "EWD" || w == "E/WD") return 2;
            if (w == "SD") return 3;
        }
        return -1;
    }

    // ---------------------------------------------------------------- drawing
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (background == null) background = MakeBackground();
        g.DrawImageUnscaled(background, 0, 0);
        Dictionary<string, object> v = Feed.Values;
        bool connected = Feed.Connected;
        paintedConnected = connected;
        Painter p = new Painter(g, art, k, ox, oy, v);
        DrawColumn(p, e.ClipRectangle);
        if (StripW > 0 && e.ClipRectangle.IntersectsWith(PartRect(STRIP)))
        {
            p.Dx = StripX + BoxX;
            Record(p, STRIP);
            Overhead.Draw(p);
            p.Reads = null;
            p.Dx = 0;
        }
        if (!connected)
        {
            float my = CH / 2;
            p.Rect(0, 0, CW, CH, Color.FromArgb(0xE6, 0, 0, 0));
            p.Img("idle_logo", (CW - 200) / 2, my - 260, 200, 200);
            p.Text("WAITING FOR MSFS2020", 0, my - 40, CW, 60, 42, Color.FromArgb(0xF5, 0xF5, 0xF5), 1);
            p.Text(PanelApp.Name + " - A320 (FlyByWire A32NX)", 0, my + 70, CW, 40, 22, Color.FromArgb(0x20, 0xCE, 0xFF), 1);
        }
    }

    // part s (a column panel, or STRIP) in client pixels, empty when the layout does not show it. The parts' moving
    // pieces stay inside them; the column's panels tile it in the order shown, the strip is beside it.
    Rectangle PartRect(int s)
    {
        float x, y, w, h;
        if (s == STRIP) { x = StripX; y = 0; w = StripW; h = CH; }
        else { x = ColX; y = TopsOf(order)[s]; w = PED_W; h = Pedestal.BandH[s]; }
        if (w <= 0 || float.IsNaN(y)) return Rectangle.Empty;
        int x0 = Px(ox + x * k), y0 = Px(oy + y * k);
        return new Rectangle(x0, y0, Px(ox + (x + w) * k) - x0, Px(oy + (y + h) * k) - y0);
    }

    void InvalidatePart(int s)
    {
        if (dragging && dragSec != STRIP) { InvalidateLive(); return; }   // the panels stand elsewhere meanwhile
        Rectangle r = PartRect(s);
        if (!r.IsEmpty) Invalidate(r);
    }

    // everything that changes under the pointer: the column and the strip
    void InvalidateLive()
    {
        int y0 = Px(oy), y1 = Px(oy + CH * k);
        foreach (float[] xw in new[] { new[] { ColX, PED_W }, new[] { StripX, StripW } })
        {
            if (xw[1] <= 0) continue;
            int x0 = Px(ox + xw[0] * k), x1 = Px(ox + (xw[0] + xw[1]) * k);
            Invalidate(new Rectangle(x0, y0, x1 - x0, y1 - y0));
        }
    }

    // part s is being drawn from the painter's values: which of them it reads is recorded as it draws
    void Record(Painter p, int s)
    {
        reads[s].Clear();
        p.Reads = reads[s];
        drawnFrom[s] = p.Values;
    }

    // has one of these keys a value in b other than in a?
    internal static bool Changed(HashSet<string> keys, Dictionary<string, object> a, Dictionary<string, object> b)
    {
        if (a == null || b == null) return true;
        foreach (string key in keys)
        {
            object x, y;
            a.TryGetValue(key, out x);
            b.TryGetValue(key, out y);
            if (!Equals(x, y)) return true;
        }
        return false;
    }

    Bitmap MakeBackground()
    {
        Size c = ClientSize;
        Bitmap b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height), PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.Black);
            Painter p = new Painter(g, art, k, ox, oy, null);
            // slot names and a hint, hidden once the pop-outs sit on them
            for (int i = 0; i < 4; i++)
            {
                int col, row;
                if (!SlotCell(i, out col, out row)) continue;
                float x = DispX + col * CellW, y = row * CELL_H;
                p.Text(SlotNames[i], x, y + CELL_H / 2 - 50, CellW, 70, 56, Color.FromArgb(0x3A, 0x40, 0x48), 1);
                p.Text("팝업창을 여기로 끌어다 놓으세요", x, y + CELL_H / 2 + 22, CellW, 36, 22, Color.FromArgb(0x3A, 0x40, 0x48), 1, "Malgun Gothic");
            }
            if (GridCols > 1) p.Rect(DispX + CellW - 1, 0, 2, CH, GridColor);
            if (GridRows > 1) p.Rect(DispX, CELL_H - 1, GridCols * CellW, 2, GridColor);
            p.Dx = ColX - PED_X;
            if (ThrustOnly)
            {
                Pedestal.DrawBack(p, 0, CH);
                Pedestal.DrawBase(p, 0, Pedestal.COL_TOP);
            }
            else
            {
                p.Img("ped_base", PED_X, 0, PED_W, H, true);
                // panels moved from where ped_base has them
                float[] t = Pedestal.Tops(order);
                for (int s = 0; s < 3; s++) if (t[s] != Pedestal.BandY[s]) Pedestal.DrawBase(p, s, t[s]);
            }
            p.Dx = 0;
            // after the column: the strip's boxes may reach a pixel into its margin (BoxX)
            if (StripW > 0)
            {
                p.Rect(StripX, 0, StripW, CH, Overhead.Back);
                p.Img("ovhd_base", StripX + BoxX, 0, Overhead.BOX_W, H, true);
            }
        }
        return b;
    }

    // the column's moving parts in the chosen order; while a panel is carried (in its own window, above the
    // pop-outs), the others stand where they would be if it were dropped now, around a dashed gap
    void DrawColumn(Painter p, Rectangle clip)
    {
        p.Dx = ColX - PED_X;
        if (!dragging || dragSec == STRIP)
        {
            float[] t = TopsOf(order);
            for (int s = 0; s < 3; s++)
                if (PanelShown(s) && clip.IntersectsWith(PartRect(s)))
                {
                    p.Dy = t[s] - Pedestal.BandY[s];
                    Record(p, s);
                    Pedestal.Draw(p, s);
                    p.Reads = null;
                }
        }
        else
        {
            float[] pt = TopsOf(preview);
            p.Dy = 0;
            for (int s = 0; s < 3; s++)
                if (!PanelShown(s)) continue;
                else if (s == dragSec) Pedestal.DrawGap(p, s, pt[s]);
                else Pedestal.DrawBase(p, s, pt[s]);
            for (int s = 0; s < 3; s++)
                if (s != dragSec && PanelShown(s)) { p.Dy = pt[s] - Pedestal.BandY[s]; Record(p, s); Pedestal.Draw(p, s); p.Reads = null; }
        }
        p.Dx = 0;
        p.Dy = 0;
    }

    // logical rectangle -> screen pixels
    Rectangle ScreenRect(float x, float y, float w, float h)
    {
        int x0 = Px(ox + x * k), y0 = Px(oy + y * k);
        Point p = PointToScreen(new Point(x0, y0));
        return new Rectangle(p.X, p.Y, Px(ox + (x + w) * k) - x0, Px(oy + (y + h) * k) - y0);
    }

    // panel s as it looks now, outlined, at screen scale
    Bitmap PanelImage(int s)
    {
        int w = Math.Max(1, Px(PED_W * k)), h = Math.Max(1, Px(Pedestal.BandH[s] * k));
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(20, 23, 28));
            Painter p = new Painter(g, art, k, -PED_X * k, 0, Feed.Values);
            Pedestal.DrawBase(p, s, 0);
            p.Dy = -Pedestal.BandY[s];
            Pedestal.Draw(p, s);
            p.Dy = 0;
            Pedestal.DrawLifted(p, s, 0);
        }
        return b;
    }

    // the overhead strip as it looks now, outlined, at screen scale
    Bitmap StripImage()
    {
        int w = Math.Max(1, Px(StripW * k)), h = Math.Max(1, Px(CH * k));
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Overhead.Back);
            Painter p = new Painter(g, art, k, 0, 0, Feed.Values);
            p.Dx = BoxX;
            p.Img("ovhd_base", 0, 0, Overhead.BOX_W, Overhead.H, true);
            Overhead.Draw(p);
            Overhead.DrawLifted(p, BoxX);
        }
        return b;
    }

    // ---------------------------------------------------------------- reordering the column panels
    PointF Logical(Point c) { return new PointF((c.X - ox) / k, (c.Y - oy) / k); }

    // band tops of the column's panels in this order; in Wide the thrust panel alone (the others NaN)
    float[] TopsOf(int[] o) { return ThrustOnly ? new[] { Pedestal.COL_TOP, float.NaN, float.NaN } : Pedestal.Tops(o); }
    bool PanelShown(int s) { return !ThrustOnly || s == 0; }

    int PanelAt(PointF l)
    {
        if (l.X < ColX || l.X >= ColX + PED_W || l.Y < 0 || l.Y >= CH) return -1;
        float[] t = TopsOf(order);
        for (int s = 0; s < 3; s++) if (PanelShown(s) && l.Y >= t[s] && l.Y < t[s] + Pedestal.BandH[s]) return s;
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Pedestal.ComCancel();   // a frequency being typed is dropped by any click (a click on a COM window starts a new one)
        if (e.Button != MouseButtons.Left) return;
        PointF l = Logical(e.Location);
        if (InStrip(l))
        {
            // the strip's grip moves the strip; a switch is dragged up or down
            PointF sl = StripLocal(l);
            if (Overhead.OnGrip(sl))
            {
                dragSec = STRIP;
                Overhead.GripLit = true;
                Sim.AppTrace("grip of the overhead strip pressed");
                downAt = e.Location;
                grabX = l.X - StripX;
                Capture = true;
            }
            else if (Feed.Connected && Overhead.BeginControl(sl, Feed.Values))
            {
                ctlPanel = STRIP;
                ctlLost = 0;
                Capture = true;
            }
            return;
        }
        // the grip in a panel's corner moves the panel; a control under the pointer is operated
        int s = PanelAt(l);
        if (s < 0) return;
        if (!Pedestal.OnGrip(s, PanelLocal(l, s)))
        {
            if (Feed.Connected && Pedestal.BeginControl(s, PanelLocal(l, s), Feed.Values, e.Clicks))
            {
                ctlPanel = s;
                ctlLost = 0;
                Capture = true;
            }
            return;
        }
        dragSec = s;
        Pedestal.GripLit = s;
        Sim.AppTrace("grip of panel " + s + " pressed");
        downAt = e.Location;
        grabX = l.X - ColX;
        grab = l.Y - TopsOf(order)[dragSec];
        Capture = true;
    }

    protected override void InputSeen() { touched = true; }

    // Moves come here from WndProc with the button state the message carries. The carried panel follows the
    // pointer both ways: up and down it takes another place in the column; held near the other end of the
    // window (its centre in the far third) it takes the whole column to that side.
    protected override void MouseMoved(Point c, bool leftDown)
    {
        PointF l = Logical(c);
        if (ctlPanel >= 0)
        {
            if (!leftDown) { EndControl(false, c, "move without the button at " + c.X + "," + c.Y); return; }
            ctlLost = 0;
            if (ctlPanel == STRIP) Overhead.DragControl(StripLocal(l));
            else Pedestal.DragControl(PanelLocal(l, ctlPanel));
            return;
        }
        if (dragSec < 0)
        {
            // over a grip: its panel (or the strip) can be moved and the grip lights; over a control: how it moves
            int s = PanelAt(l);
            Cursor want = Cursors.Default;
            int lit = -1;
            bool stripLit = false;
            if (s >= 0 && Pedestal.OnGrip(s, PanelLocal(l, s))) { want = Cursors.SizeAll; lit = s; }
            else if (s >= 0 && Feed.Connected) want = Pedestal.ControlCursor(s, PanelLocal(l, s), Feed.Values) ?? Cursors.Default;
            else if (InStrip(l) && Overhead.OnGrip(StripLocal(l))) { want = Cursors.SizeAll; stripLit = true; }
            else if (InStrip(l) && Feed.Connected) want = Overhead.CursorAt(StripLocal(l)) ?? Cursors.Default;
            Pedestal.GripLit = lit;
            Overhead.GripLit = stripLit;
            if (Cursor != want) Cursor = want;
            return;
        }
        if (!leftDown) { EndDrag("move without the button at " + c.X + "," + c.Y); return; }   // the release was missed
        if (!dragging)
        {
            Size d = SystemInformation.DragSize;
            if (Math.Abs(c.X - downAt.X) * 2 <= d.Width && Math.Abs(c.Y - downAt.Y) * 2 <= d.Height) return;
            dragging = true;
            Cursor = Cursors.SizeAll;
            carried = new Ghost(0.92);
            carried.Image = dragSec == STRIP ? StripImage() : PanelImage(dragSec);
            zone = new Ghost(0.45);
            zone.Label = dragSec == STRIP ? "여기에 놓으면 오버헤드가 이쪽으로 옮겨집니다" : "여기에 놓으면 스로틀 영역이 이쪽으로 옮겨집니다";
        }
        if (dragSec == STRIP)
        {
            // the carried strip follows the pointer sideways and goes to the place nearest to it
            dragLeft = Math.Max(0, Math.Min(CW - StripW, l.X - grabX));
            float best = float.MaxValue;
            foreach (StripAt at in new[] { StripAt.Between, StripAt.Column, StripAt.Displays })
            {
                float dx = Math.Abs(XOf(colLeft, at, 1) - dragLeft);
                if (dx < best) { best = dx; previewAt = at; }
            }
            if (previewAt != stripAt) zone.Place(ScreenRect(XOf(colLeft, previewAt, 1), 0, StripW, CH));
            else zone.Hide();
            carried.Place(ScreenRect(dragLeft, 0, StripW, CH));
            return;
        }
        dragLeft = Math.Max(0, Math.Min(CW - PED_W, l.X - grabX));
        dragTop = Math.Max(Pedestal.COL_TOP, Math.Min(CH - Pedestal.COL_TOP - Pedestal.BandH[dragSec], l.Y - grab));
        // the thrust panel alone (Wide) only changes sides
        preview = ThrustOnly ? (int[])order.Clone() : Pedestal.Insert(order, dragSec, dragTop);
        float mid = dragLeft + PED_W / 2;
        previewLeft = mid < CW / 3 ? true : mid > CW * 2 / 3 ? false : colLeft;
        if (previewLeft != colLeft) zone.Place(ScreenRect(XOf(previewLeft, stripAt, 0), 0, PED_W, CH));
        else zone.Hide();
        carried.Place(ScreenRect(dragLeft, dragTop, PED_W, Pedestal.BandH[dragSec]));
        Invalidate();
    }

    // the overhead strip: whether logical point l is on it, and l in its boxes' units (Overhead)
    bool InStrip(PointF l) { return StripW > 0 && l.X >= StripX && l.X < StripX + StripW && l.Y >= 0 && l.Y < CH; }
    PointF StripLocal(PointF l) { return new PointF(l.X - StripX - BoxX, l.Y); }
    // the strip's boxes in it: against the side the column is on, else in the middle. Against the column, their
    // edge line (a pixel inside ovhd_base) lies on the strip's edge, so the column's own margin makes the gap the
    // column's panels have between them; the image then reaches a pixel into the column's margin.
    float BoxX
    {
        get
        {
            float room = Overhead.W - Overhead.BOX_W;
            if (Math.Abs(ColX - (StripX + StripW)) < 0.5f) return room + 1;   // the column on the right
            if (Math.Abs(ColX + PED_W - StripX) < 0.5f) return -1;            // on the left
            return room / 2;
        }
    }

    // the wheel over an overhead switch moves it one position; over the column's levers and dials see Pedestal.Wheel
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Feed.Connected || e.Delta == 0 || ctlPanel >= 0 || dragSec >= 0) return;
        PointF l = Logical(e.Location);
        if (InStrip(l)) { Overhead.Wheel(StripLocal(l), e.Delta > 0, Feed.Values); return; }
        int s = PanelAt(l);
        if (s >= 0) Pedestal.Wheel(s, PanelLocal(l, s), e.Delta, Feed.Values);
    }

    // panel s's own coordinates (ped_base, where Pedestal's constants apply) of logical point l
    PointF PanelLocal(PointF l, int s)
    {
        float[] t = TopsOf(order);
        return new PointF(l.X - ColX, l.Y - (t[s] - Pedestal.BandY[s]));
    }

    void EndControl(bool released, Point c, string why)
    {
        if (ctlPanel < 0) return;
        Sim.AppTrace(why);
        if (ctlPanel == STRIP) Overhead.EndControl();
        else Pedestal.EndControl(PanelLocal(Logical(c), ctlPanel), released);
        ctlPanel = -1;
        Capture = false;
        touched = true;   // a control let go looks so
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (ctlPanel >= 0) { if (e.Button == MouseButtons.Left) EndControl(true, e.Location, "button up"); return; }
        if (e.Button != MouseButtons.Left || dragSec < 0) return;
        if (dragSec == STRIP)
        {
            bool moved = dragging;
            StripAt at = previewAt;
            EndDrag(moved ? "strip dropped" : "strip released before moving");
            if (moved) SetStripAt(at);
            return;
        }
        int[] drop = dragging ? preview : null;
        bool left = previewLeft;
        EndDrag(drop != null ? "dropped" : "released before moving");
        if (drop != null) SetLayout(drop, left);
    }

    void EndDrag(string why)
    {
        if (dragSec < 0) return;
        Sim.AppTrace("panel drag ended: " + why);
        dragSec = -1;
        dragging = false;
        preview = null;
        if (carried != null) { carried.Dispose(); carried = null; }
        if (zone != null) { zone.Dispose(); zone = null; }
        Capture = false;
        Cursor = Cursors.Default;
        Pedestal.GripLit = -1;
        Overhead.GripLit = false;
        Invalidate();
    }

    // the pointer left the window: no grip stays lit
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (dragSec < 0) { Pedestal.GripLit = -1; Overhead.GripLit = false; }
    }

    void SetStripAt(StripAt at)
    {
        if (at == stripAt) return;
        stripAt = at;
        Sim.AppTrace("overhead strip: " + at);
        if (background != null) { background.Dispose(); background = null; }
        SaveSettings();
        popups.Follow();     // the snapped pop-outs go with their slots
        Invalidate();
    }

    void SetLayout(int[] o, bool left)
    {
        if (!Pedestal.IsValidOrder(o)) return;
        bool same = left == colLeft;
        for (int i = 0; i < 3; i++) if (o[i] != order[i]) same = false;
        if (same) return;
        bool moved = left != colLeft;
        order = (int[])o.Clone();
        colLeft = left;
        sideItem.Checked = left;
        if (background != null) { background.Dispose(); background = null; }
        SaveSettings();
        if (moved) popups.Follow();     // the snapped pop-outs go with their slots
        Invalidate();
    }

    // the two displays the two-display layouts show
    void SetPair(int[] q)
    {
        if (q[0] == pair[0] && q[1] == pair[1]) return;
        pair = (int[])q.Clone();
        CheckPair();
        if (background != null) { background.Dispose(); background = null; }
        SaveSettings();
        popups.Follow();
        Invalidate();
    }

    void CheckPair()
    {
        foreach (ToolStripItem it in pairMenu.DropDownItems)
        {
            int[] q = it.Tag as int[];
            ToolStripMenuItem m = it as ToolStripMenuItem;
            if (q != null && m != null) m.Checked = q[0] == pair[0] && q[1] == pair[1];
        }
    }

    static bool IsPair(int[] q)
    {
        foreach (int[] p in Pairs) if (q != null && q.Length == 2 && q[0] == p[0] && q[1] == p[1]) return true;
        return false;
    }

    void LoadSettings()
    {
        Rectangle b = new Rectangle(100, 100, 1280, 720);
        bool full = false, max = false;
        try
        {
            foreach (string line in File.ReadAllLines(Settings.FilePath))
            {
                string[] kv = line.Split(new[] { '=' }, 2);
                if (kv.Length < 2) continue;
                if (kv[0] == "bounds")
                {
                    string[] n = kv[1].Split(',');
                    if (n.Length == 4) b = new Rectangle(int.Parse(n[0], CultureInfo.InvariantCulture), int.Parse(n[1], CultureInfo.InvariantCulture), int.Parse(n[2], CultureInfo.InvariantCulture), int.Parse(n[3], CultureInfo.InvariantCulture));
                }
                else if (kv[0] == "fullscreen") full = kv[1].Trim() == "1";
                else if (kv[0] == "maximized") max = kv[1].Trim() == "1";
                else if (kv[0] == "column") colLeft = kv[1].Trim() == "left";
                else if (kv[0] == "overhead")
                {
                    string a = kv[1].Trim();
                    stripAt = a == "column" ? StripAt.Column : a == "displays" ? StripAt.Displays : StripAt.Between;
                }
                else if (kv[0] == "pair")
                {
                    string[] n = kv[1].Split(',');
                    if (n.Length == 2)
                    {
                        int[] q = { int.Parse(n[0].Trim(), CultureInfo.InvariantCulture), int.Parse(n[1].Trim(), CultureInfo.InvariantCulture) };
                        if (IsPair(q)) pair = q;
                    }
                }
                else if (kv[0] == "order")
                {
                    string[] n = kv[1].Split(',');
                    int[] o = new int[n.Length];
                    for (int i = 0; i < n.Length; i++) o[i] = int.Parse(n[i].Trim(), CultureInfo.InvariantCulture);
                    if (Pedestal.IsValidOrder(o)) order = o;
                }
            }
        }
        catch (Exception) { }
        if (!OnScreen(b)) b = new Rectangle(100, 100, 1280, 720);
        Bounds = b;
        normalBounds = b;
        if (full || max) Load += delegate { SetFullScreen(true); };
    }

    void SaveSettings()
    {
        Rectangle b = fullScreen ? normalBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
        Settings.Set(
            "bounds", b.X + "," + b.Y + "," + b.Width + "," + b.Height,
            "fullscreen", fullScreen ? "1" : "0",
            "maximized", !fullScreen && WindowState == FormWindowState.Maximized ? "1" : "0",
            "order", order[0] + "," + order[1] + "," + order[2],
            "column", colLeft ? "left" : "right",
            "overhead", stripAt.ToString().ToLowerInvariant(),
            "pair", pair[0] + "," + pair[1]);
    }

}

// A window above everything, the pop-outs too, that the mouse passes through and that never takes the focus:
// the panel being carried (Image), or the side the column would go to (Label).
class Ghost : Form
{
    public Bitmap Image;
    public string Label;
    static readonly Color Fill = Color.FromArgb(0x0E, 0x4A, 0x66), Edge = Color.FromArgb(0x20, 0xCE, 0xFF);

    public Ghost(double opacity)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Fill;
        Opacity = opacity;   // on top by its style: the TopMost property activates the window when it is created
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80 | 0x08000000 | 0x20 | 0x80000 | 0x8;   // tool window, no activate, mouse passes through, layered, topmost
            return cp;
        }
    }

    // to this screen rectangle, on top of everything
    public void Place(Rectangle r)
    {
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE);
        // painted at once: while the pointer moves, the panel window's own repaints come first and this one would
        // wait (shown blank) until the drag ends
        if (!Visible) { Bounds = r; Show(); Update(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (Image != null) { g.DrawImageUnscaled(Image, 0, 0); return; }
        g.Clear(Fill);
        int b = Math.Max(3, ClientSize.Width / 120);
        using (Pen p = new Pen(Edge, b)) g.DrawRectangle(p, b / 2, b / 2, ClientSize.Width - b, ClientSize.Height - b);
        if (string.IsNullOrEmpty(Label)) return;
        // sized by the width, or for a narrow zone (the overhead strip's) by the height
        using (Font f = new Font("Malgun Gothic", Math.Max(9, Math.Max(ClientSize.Width, ClientSize.Height * 0.6f) / 26f), FontStyle.Bold, GraphicsUnit.Pixel))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            g.DrawString(Label, f, Brushes.White, new RectangleF(b * 3, 0, ClientSize.Width - b * 6, ClientSize.Height), sf);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Image != null) { Image.Dispose(); Image = null; }
        base.Dispose(disposing);
    }
}

// Full screen has no title bar: a strip with the window buttons appears at the top while the pointer rests
// there (the pointer does not stop at that edge when another monitor sits above, so it is a band, not the
// edge). It never takes the focus from the sim, and it sits above the snapped pop-outs too.
class TitleStrip : Form
{
    const int ShowAfter = 300, HideAfter = 500;      // ms resting in the band / away from the strip
    static readonly Color Back = Color.FromArgb(0x1E, 0x23, 0x2A), Hover = Color.FromArgb(0x3A, 0x41, 0x4B),
        CloseHover = Color.FromArgb(0xC4, 0x2B, 0x1C), Ink = Color.FromArgb(0xE8, 0xEC, 0xF0);
    readonly PanelWindow panel;
    readonly Timer timer = new Timer();
    readonly Rectangle[] buttons = new Rectangle[3];  // 0 window mode, 1 close, 2 back to the aircraft picker
    int hot = -1, rest, away;

    public TitleStrip(PanelWindow panel)
    {
        this.panel = panel;
        Text = panel.Text;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Back;
        Opacity = 0.95;
        TopMost = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        timer.Interval = 50;
        timer.Tick += delegate { Poll(); };
        timer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80 | 0x08000000;     // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            return cp;
        }
    }

    void Poll()
    {
        if (!panel.FullScreen || !panel.IsShown)
        {
            if (Visible) Hide();
            rest = 0;
            return;
        }
        Rectangle b = panel.Bounds;
        Rectangle band = new Rectangle(b.Left, b.Top, b.Width, panel.StripHeight);
        bool inBand = band.Contains(Cursor.Position);
        if (!Visible)
        {
            rest = inBand ? rest + timer.Interval : 0;
            if (rest < ShowAfter) return;
            Bounds = band;
            PlaceButtons(band.Size);
            hot = -1;
            away = 0;
            Show();
            OnTop();
        }
        else
        {
            away = inBand || MouseButtons != MouseButtons.None ? 0 : away + timer.Interval;
            if (away >= HideAfter) { Hide(); rest = 0; }
            else OnTop();
        }
    }

    // the pop-outs are put back on top now and then; stay above them
    void OnTop()
    {
        if (Native.GetWindow(Handle, Native.GW_HWNDPREV) != IntPtr.Zero)
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    void PlaceButtons(Size s)
    {
        int w = (int)Math.Round(s.Height * 1.4);
        buttons[1] = new Rectangle(s.Width - w, 0, w, s.Height);
        buttons[0] = new Rectangle(s.Width - 2 * w, 0, w, s.Height);
        buttons[2] = new Rectangle(s.Width - 3 * w, 0, w, s.Height);
    }

    int At(Point p)
    {
        for (int i = 0; i < buttons.Length; i++) if (buttons[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = At(e.Location);
        if (h != hot) { hot = h; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int h = At(e.Location);
        if (h < 0) return;
        Hide();
        rest = 0;
        if (h == 0) panel.ExitFullScreen();
        else if (h == 2) panel.BackToPicker();
        else panel.Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        int h = ClientSize.Height;
        using (Font f = new Font("Malgun Gothic", h * 0.36f, FontStyle.Regular, GraphicsUnit.Pixel))
        using (SolidBrush ink = new SolidBrush(Ink))
        using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
        {
            sf.LineAlignment = StringAlignment.Center;
            g.DrawString(panel.Text, f, ink, new RectangleF(h * 0.4f, 0, ClientSize.Width / 2f, h), sf);
            sf.Alignment = StringAlignment.Far;
            string tip = hot == 0 ? "창 모드 (Esc)" : hot == 1 ? "닫기" : hot == 2 ? "기체 선택" : "";
            g.DrawString(tip, f, ink, new RectangleF(0, 0, buttons[2].Left - h * 0.4f, h), sf);
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            Rectangle r = buttons[i];
            if (hot == i) using (SolidBrush br = new SolidBrush(i == 1 ? CloseHover : Hover)) g.FillRectangle(br, r);
            float cx = r.Left + r.Width / 2f, cy = h / 2f, a = h * 0.17f;
            using (Pen pen = new Pen(Ink, Math.Max(1f, h / 30f)))
            {
                if (i == 1)
                {
                    g.DrawLine(pen, cx - a, cy - a, cx + a, cy + a);
                    g.DrawLine(pen, cx - a, cy + a, cx + a, cy - a);
                }
                else if (i == 2)
                {
                    // four cards: the aircraft picker
                    float q = a * 0.84f, gap = a * 0.32f;
                    for (int c = 0; c < 4; c++)
                        g.DrawRectangle(pen, cx - q - gap / 2 + (c % 2) * (q + gap), cy - q - gap / 2 + (c / 2) * (q + gap), q, q);
                }
                else
                {
                    // two overlapping frames: back to a window
                    float d = a * 0.45f;
                    g.DrawRectangle(pen, cx - a, cy - a + d, 2 * a - d, 2 * a - d);
                    g.DrawLines(pen, new[] { new PointF(cx - a + d, cy - a + d), new PointF(cx - a + d, cy - a), new PointF(cx + a, cy - a), new PointF(cx + a, cy + a - d), new PointF(cx + a - d, cy + a - d) });
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

// The control column's images (A320Art, drawn at twice the logical size when the app starts), scaled once per
// window size.
class Art
{
    readonly Dictionary<string, Bitmap> source;
    readonly Dictionary<string, Bitmap> scaled = new Dictionary<string, Bitmap>();

    // v2: with the A320v2's
    public Art(bool v2 = false) { source = A320Art.RenderAll(v2); }

    Bitmap Source(string name)
    {
        Bitmap b;
        return source.TryGetValue(name, out b) ? b : null;
    }

    public Bitmap Scaled(string name, int w, int h)
    {
        string key = name + "|" + w + "x" + h;
        Bitmap b;
        if (scaled.TryGetValue(key, out b)) return b;
        Bitmap src = Source(name);
        b = null;
        if (src != null && w > 0 && h > 0)
        {
            b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                ia.SetWrapMode(WrapMode.TileFlipXY);   // no dark fringe at the edges
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
        }
        scaled[key] = b;
        return b;
    }

    public void ClearScaled()
    {
        foreach (Bitmap b in scaled.Values) if (b != null) b.Dispose();
        scaled.Clear();
    }
}

// Draws in logical units; values read as numbers, on/off or text (N / B / S).
class Painter
{
    readonly Graphics g;
    readonly Art art;
    readonly float k, ox, oy;
    readonly Dictionary<string, object> v;
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    public float Dx, Dy;   // added to every x / y: draws a column panel away from where ped_base has it
    public HashSet<string> Reads;   // when set, each value read is added to it
    public Dictionary<string, object> Values { get { return v; } }

    public Painter(Graphics g, Art art, float k, float ox, float oy, Dictionary<string, object> v)
    {
        this.g = g; this.art = art; this.k = k; this.ox = ox; this.oy = oy; this.v = v;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
    }

    public double N(string key)
    {
        object o;
        if (Reads != null) Reads.Add(key);
        if (v == null || !v.TryGetValue(key, out o) || o == null) return 0;
        if (o is bool) return (bool)o ? 1 : 0;
        if (o is string) { double d; return double.TryParse((string)o, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }
        try { double d = Convert.ToDouble(o, CultureInfo.InvariantCulture); return double.IsNaN(d) ? 0 : d; }
        catch (Exception) { return 0; }
    }
    public bool B(string key) { return N(key) > 0.5; }
    public string S(string key)
    {
        object o;
        if (Reads != null) Reads.Add(key);
        if (v == null || !v.TryGetValue(key, out o) || o == null) return "";
        return Convert.ToString(o, CultureInfo.InvariantCulture);
    }

    int X(float x) { return (int)Math.Round(ox + (x + Dx) * k); }
    int Y(float y) { return (int)Math.Round(oy + (y + Dy) * k); }

    // edges are rounded, so neighbouring parts meet without gaps
    public void Img(string name, float x, float y, float w, float h) { Img(name, x, y, w, h, false); }
    public void Img(string name, float x, float y, float w, float h, bool exact)
    {
        int x0 = X(x), y0 = Y(y), pw = X(x + w) - x0, ph = Y(y + h) - y0;
        Bitmap b = art.Scaled(name, pw, ph);
        if (b == null) return;
        InterpolationMode m = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(b, x0, y0, pw, ph);
        g.InterpolationMode = m;
    }

    // turned about its centre, degrees clockwise
    public void ImgRot(string name, float x, float y, float w, float h, double deg)
    {
        int pw = Math.Max(1, (int)Math.Round(w * k)), ph = Math.Max(1, (int)Math.Round(h * k));
        Bitmap b = art.Scaled(name, pw, ph);
        if (b == null) return;
        GraphicsState st = g.Save();
        g.TranslateTransform(ox + (x + Dx + w / 2) * k, oy + (y + Dy + h / 2) * k);
        g.RotateTransform((float)deg);
        g.DrawImage(b, -pw / 2f, -ph / 2f, pw, ph);
        g.Restore(st);
    }

    // rows sy .. sy + sh of an image laid out at x, y, w, h, drawn unscaled with their top at `to`
    public void ImgSlice(string name, float x, float y, float w, float h, float sy, float sh, float to)
    {
        int x0 = X(x), y0 = Y(y), pw = X(x + w) - x0, ph = Y(y + h) - y0;
        Bitmap b = art.Scaled(name, pw, ph);
        if (b == null) return;
        int r0 = Math.Max(0, Y(sy) - y0), r1 = Math.Min(ph, Y(sy + sh) - y0);
        if (r1 <= r0) return;
        InterpolationMode m = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(b, new Rectangle(x0, Y(to), pw, r1 - r0), new Rectangle(0, r0, pw, r1 - r0), GraphicsUnit.Pixel);
        g.InterpolationMode = m;
    }

    // outline of a rounded box
    public void Frame(float x, float y, float w, float h, float r, Color c, float width, bool dashed)
    {
        float x0 = ox + (x + Dx) * k, y0 = oy + (y + Dy) * k, ww = w * k, hh = h * k, d = 2 * r * k;
        using (GraphicsPath gp = new GraphicsPath())
        using (Pen pen = new Pen(c, Math.Max(1, width * k)))
        {
            gp.AddArc(x0, y0, d, d, 180, 90);
            gp.AddArc(x0 + ww - d, y0, d, d, 270, 90);
            gp.AddArc(x0 + ww - d, y0 + hh - d, d, d, 0, 90);
            gp.AddArc(x0, y0 + hh - d, d, d, 90, 90);
            gp.CloseFigure();
            if (dashed) pen.DashStyle = DashStyle.Dash;
            g.DrawPath(pen, gp);
        }
    }

    public void Rect(float x, float y, float w, float h, Color c)
    {
        int x0 = X(x), y0 = Y(y);
        g.FillRectangle(Brush(c), x0, y0, X(x + w) - x0, Y(y + h) - y0);
    }

    // brushes and text formats are made once and kept (the window thread only)
    static readonly Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
    static readonly StringFormat[] formats = new StringFormat[3];
    static SolidBrush Brush(Color c)
    {
        SolidBrush b;
        if (!brushes.TryGetValue(c.ToArgb(), out b)) brushes[c.ToArgb()] = b = new SolidBrush(c);
        return b;
    }
    static StringFormat Format(int align)
    {
        if (formats[align] == null)
        {
            StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip);
            sf.Alignment = align == 0 ? StringAlignment.Near : align == 1 ? StringAlignment.Center : StringAlignment.Far;
            sf.LineAlignment = StringAlignment.Center;
            formats[align] = sf;
        }
        return formats[align];
    }

    // align: 0 left, 1 centre, 2 right; vertically centred in the box
    public void Text(string s, float x, float y, float w, float h, float size, Color c, int align) { Text(s, x, y, w, h, size, c, align, "Bahnschrift"); }
    public void Text(string s, float x, float y, float w, float h, float size, Color c, int align, string family)
    {
        if (string.IsNullOrEmpty(s)) return;
        float px = size * k;
        if (px < 1) return;
        string key = family + "|" + px.ToString("0.0", CultureInfo.InvariantCulture);
        Font f;
        if (!fonts.TryGetValue(key, out f))
        {
            try { f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (Exception) { f = new Font(FontFamily.GenericSansSerif, px, FontStyle.Regular, GraphicsUnit.Pixel); }
            fonts[key] = f;
        }
        g.DrawString(s, f, Brush(c), new RectangleF(ox + (x + Dx) * k, oy + (y + Dy) * k, w * k, h * k), Format(align));
    }

    public void Clip(float x, float y, float w, float h)
    {
        int x0 = X(x), y0 = Y(y);
        g.SetClip(new Rectangle(x0, y0, X(x + w) - x0, Y(y + h) - y0));
    }
    public void NoClip() { g.ResetClip(); }
}

// The control column, in ped_base units (origin at its top left).
static partial class Pedestal
{
    const float OX = PanelForm.PED_X;
    // geometry shared with A320Art (art: control column)
    const float THR_Y0 = 398, THR_K = 7.5f, THR_LX = 214, THR_RX = 426, THR_REV_Y = 500, THR_REV_TLA = -20;
    const float SB_X = 398, SB_Y0 = 598, SB_LEN = 172, FL_X = 584, FL_Y0 = 598, FL_STEP = 43;
    const float GEAR_LX = 366, GEAR_UP_Y = 984, GEAR_DN_Y = 1040, PB_X = 72, PB_Y = 760, PB_KNOB = 120, BG_X = 498, BG_Y = 1010, BG_R = 44;
    const float RUD_X = 92, RUD_Y = 580, RK_X = 242, RK_Y = 604, RK_R = 26, RK_S = 60, RK_TURN = 35;
    const float RAD_Y = 846, RAD_H = 40, RAD_W = 110, RAD_ACT_X = 76, RAD_STBY_X = 248, RAD_SW_X = 162, RAD_SW_W = 48;
    const float RMP_KW = 60, RMP_KH = 30, RMP_X0 = 52, RMP_DX = 73, RMP_Y1 = 916, RMP_Y2 = 962;
    // the STBY NAV row under them: NAV, VOR, ILS, GLS, MLS, ADF (key width, first centre, step, centre y)
    internal const float NAV_KW = 42, NAV_X0 = 42, NAV_DX = 48, RMP_Y3 = 1026;
    // section 2, left of the parking brake: the TCAS panel's TRAFFIC selector (THRT, ALL, ABV, BLW): centre, the
    // pointer knob's size, the angles of its positions (degrees clockwise from up)
    internal const float TFC_X = 240, TFC_Y = 764, TK_S = 50;   // TK_S: the knob (and its seat), its legends round it
    // the transponder (XPDR) code window over the TRAFFIC selector, its legend above it: centre x, top, width, height
    internal const float XP_X = TFC_X, XP_Y = 668, XP_W = 110, XP_H = 40;
    internal static readonly float[] TfcAngles = { -75, -28, 28, 75 };
    internal static readonly string[] TfcLabels = { "THRT", "ALL", "ABV", "BLW" };
    const float LG_Y = 846, LG_H = 32, LG_W = 62, AB_Y = 916, AB_H = 30;
    const float RC_X = 578, BF_W = 56, BF_H = 38, SK_X = RC_X - 10, SK_Y = 962;   // BRK FAN (centre x, size), A/SKID pivot
    const float TRIM_WL = 34, TRIM_WR = 606, TRIM_TOP = 138, TRIM_BOT = 504, TRIM_C = 321, TRIM_K = 60, TRIM_UP = 13.5f, TRIM_DN = -4;
    const float TRIM_MARK_GAP = 60, TRIM_NUM_X = 58, TRIM_LBL_W = 34, TRIM_LBL_H = 36, TRIM_LINE_X = 92, TRIM_BAND_W = 4;
    const float TRIM_COV_X0 = 10, TRIM_COV_X1 = 112, TRIM_END_H = 48, TRIM_END_TICK_UP = 40, TRIM_END_TICK_DN = 16;
    const float LAMP_W = 72, LAMP_H = 24, SYNC_Y = 130, ATHR_Y = 166;   // the 1+2 and A/THR lamps under ENG MODE (controls)
    const float ENGM_LX = 58, ENGM_RX = 582, ENGM_Y = 72, ENGM_S = 48, TRIM_BAND_UP = 3.71f, TRIM_BAND_DN = -2.5f;

    static readonly Color Lcd = Color.FromArgb(0xFF, 0xB0, 0x20), Cyan = Color.FromArgb(0x20, 0xCE, 0xFF), Amber = Color.FromArgb(0xFF, 0x9A, 0x10);
    static readonly Color Green = Color.FromArgb(0x3A, 0xE8, 0x54), DarkGreen = Color.FromArgb(0x24, 0x30, 0x24);
    static readonly Color OffLit = Color.FromArgb(0xF5, 0xF5, 0xF5), OffDark = Color.FromArgb(0x30, 0x30, 0x30), BadEntry = Color.FromArgb(0xFF, 0x30, 0x30);
    static readonly Color ScaleLine = Color.FromArgb(0xE2, 0xE8, 0xEE), TakeoffBand = Color.FromArgb(0x1F, 0xAA, 0x3A);

    internal static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }

    // The three panels as ped_base has them, top to bottom: 0 thrust levers, 1 rudder trim / parking brake |
    // speed brake / flaps, 2 RMP 1 | gear / autobrake / brakes. A band is a panel box with half the gap round it;
    // stacked in any order the bands fill COL_TOP .. COL_BOT.
    public const float COL_TOP = 4, COL_BOT = 1076;
    public static readonly float[] BandY = { 4, 536, 806 }, BandH = { 532, 270, 270 };
    static readonly Color ColumnBack = Color.FromArgb(20, 23, 28), GapLine = Color.FromArgb(0x5A, 0x62, 0x6E);

    // band tops for panels stacked in this order
    public static float[] Tops(int[] order)
    {
        float[] t = new float[3];
        float y = COL_TOP;
        foreach (int s in order) { t[s] = y; y += BandH[s]; }
        return t;
    }

    // the order with panel s moved to the place nearest to band top `top`
    public static int[] Insert(int[] order, int s, float top)
    {
        int[] best = order;
        float bestD = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            List<int> o = new List<int>();
            foreach (int x in order) if (x != s) o.Add(x);
            o.Insert(i, s);
            int[] a = o.ToArray();
            float d = Math.Abs(Tops(a)[s] - top);
            if (d < bestD) { bestD = d; best = a; }
        }
        return best;
    }

    public static bool IsValidOrder(int[] o)
    {
        if (o == null || o.Length != 3) return false;
        bool[] seen = new bool[3];
        foreach (int s in o) { if (s < 0 || s > 2 || seen[s]) return false; seen[s] = true; }
        return true;
    }

    // panel s of ped_base with its band top at `top`
    // the column's bare background
    public static void DrawBack(Painter p, float top, float h) { p.Rect(OX, top, 640, h, ColumnBack); }
    public static void DrawBase(Painter p, int s, float top) { p.ImgSlice("ped_base", OX, 0, 640, PanelForm.H, BandY[s], BandH[s], top); }
    // the empty place a carried panel will drop into
    public static void DrawGap(Painter p, int s, float top)
    {
        p.Rect(OX, top, 640, BandH[s], ColumnBack);
        p.Frame(OX + 8, top + 4, 624, BandH[s] - 8, 10, GapLine, 2, true);
    }
    // the grip a panel is moved by, in its top-left corner over the screw; lit under the pointer and while carried
    const float GRIP_X = 12, GRIP_DY = 4, GRIP_W = 22, GRIP_H = 30;
    public static int GripLit = -1;
    static float GripTop(int s) { return BandY[s] + 4 + GRIP_DY; }   // the panel box starts 4 below its band
    public static bool OnGrip(int s, PointF p)
    {
        return p.X >= GRIP_X - 2 && p.X <= GRIP_X + GRIP_W + 2 && p.Y >= GripTop(s) - 2 && p.Y <= GripTop(s) + GRIP_H + 2;
    }
    static void DrawGrip(Painter p, int s) { p.Img(GripLit == s ? "panel_grip_on" : "panel_grip", OX + GRIP_X, GripTop(s), GRIP_W, GRIP_H); }

    // the carried panel's outline
    public static void DrawLifted(Painter p, int s, float top) { p.Frame(OX + 7, top + 3, 626, BandH[s] - 6, 11, Cyan, 3, false); }

    // thrust lever y (REV FULL -20 .. TOGA 45)
    static float ThrY(double t) { return A320Shape.Y(t); }

    // the moving parts of panel s; the caller sets p.Dy to where the panel is
    public static void Draw(Painter p, int s)
    {
        if (s == 0) Thrust(p); else if (s == 1) Middle(p); else Lower(p);
        DrawGrip(p, s);
    }

    // The thrust levers' panel, as the A320 has it or lower (the A320v2): where the levers stand at IDLE, their travel per
    // degree up from there, the REV FULL stop, their slots' bottom; the trim's window and the y it is read at; whether
    // the detents' names and the trim are on both sides or on the left only; how far the levers (with what is between
    // them) stand right of the A320's place, and the names left of theirs.
    internal sealed class ThrustShape
    {
        public readonly float Idle, K, Rev, Bottom, TrimTop, TrimBot, TrimC;
        public readonly bool Both;
        public readonly float LeversDx, NamesDx;
        public ThrustShape(float idle, float k, float rev, float bottom, float trimTop, float trimBot, float trimC, bool both, float leversDx, float namesDx)
        {
            LeversDx = leversDx; NamesDx = namesDx;
            Idle = idle; K = k; Rev = rev; Bottom = bottom; TrimTop = trimTop; TrimBot = trimBot; TrimC = trimC; Both = both;
        }
        // a lever's y at angle t (REV FULL -20 .. TOGA 45)
        public float Y(double t)
        {
            t = Clamp(t, THR_REV_TLA, 45);
            return (float)(t >= 0 ? Idle - t * K : Idle + t / THR_REV_TLA * (Rev - Idle));
        }
        // y here as the same angle's y in the A320's shape, on past the ends too
        public float ToA320(float y) { return y <= Idle ? THR_Y0 - (Idle - y) / K * THR_K : THR_Y0 + (y - Idle) / (Rev - Idle) * (THR_REV_Y - THR_Y0); }
    }
    internal static readonly ThrustShape A320Shape = new ThrustShape(THR_Y0, THR_K, THR_REV_Y, 524, TRIM_TOP, TRIM_BOT, TRIM_C, true, 0, 0);

    static void Thrust(Painter p)
    {
        Levers(p, A320Shape);
        ModeKnob(p);
        // lamps: 1+2 (the levers move together, this app's setting) and A/THR (lit while A/THR is engaged, armed or active)
        Lamp(p, SYNC_Y, "1+2", SyncOn);
        Lamp(p, ATHR_Y, "A/THR", p.N("ATHR_STATUS") > 0.5);
        Trim(p, A320Shape);
        for (int e = 1; e <= 2; e++) Master(p, e, OX + (e == 1 ? ENGM_LX : ENGM_RX) - ENGM_S / 2, ENGM_Y - ENGM_S / 2);
    }

    internal static void Levers(Painter p, ThrustShape shape)
    {
        // thrust levers with their detent text
        for (int e = 1; e <= 2; e++)
        {
            float x = (e == 1 ? THR_LX : THR_RX) + shape.LeversDx, y = shape.Y(p.N("TLA_" + e));
            p.Img("thr_handle", OX + x - 60, y - 22, 120, 44);
            p.Text(p.S("TLA_" + e + "_TEXT"), OX + x - 60, y - 11, 120, 22, 16, Cyan, 1);
        }
    }

    internal static void ModeKnob(Painter p)
    {
        // ENG MODE selector: 0 CRANK, 1 NORM, 2 IGN START
        int mode = (int)Math.Round(p.N("ENG_MODE"));
        p.ImgRot("mode_knob", OX + 320 - 42, 72 - 42, 84, 84, mode == 0 ? -50 : (mode == 2 ? 50 : 0));
    }

    // ENG MASTER e: a square lamp (its top left at x0, y0), ON (green) over OFF (white), the one that holds lit
    internal static void Master(Painter p, int e, float x0, float y0)
    {
        bool on = p.B("ENG_MASTER_" + e);
        p.Text("ON", x0, y0, ENGM_S, ENGM_S / 2, 16, on ? Green : DarkGreen, 1);
        p.Text("OFF", x0, y0 + ENGM_S / 2, ENGM_S, ENGM_S / 2, 16, on ? OffDark : OffLit, 1);
    }

    // an RMP 1 window centred at x: its frequency, or while one is typed into it (controls) the digits so far, in a
    // cyan frame
    static void ComWindow(Painter p, int field, float x, string key)
    {
        string typed = ComEntryText(field);
        float l = OX + x - RAD_W / 2;
        if (typed == null) { p.Text(p.S(key), l, RAD_Y, RAD_W, RAD_H, 28, Lcd, 1); return; }
        p.Text(typed, l, RAD_Y, RAD_W, RAD_H, 28, ComBad ? BadEntry : Lcd, 1);
        p.Frame(l - 3, RAD_Y - 3, RAD_W + 6, RAD_H + 6, 5, Cyan, 2, false);
    }

    // RMP 1's keys, as on the panel: VHF 1, VHF 2, VHF 3, LOAD over HF 1, (the SEL light), HF 2, AM, over the
    // STBY NAV row (NAV, VOR, ILS, GLS, MLS, ADF; narrower keys); each with its light above it. Their controls are
    // Ctl.RmpVhf1 + the index.
    internal static readonly string[] RmpKeys = { "VHF1", "VHF2", "VHF3", "LOAD", "HF1", "HF2", "AM", "NAV", "VOR", "ILS", "GLS", "MLS", "ADF" };
    internal static readonly string[] RmpLabels = { "VHF 1", "VHF 2", "VHF 3", "LOAD", "HF 1", "HF 2", "AM", "NAV", "VOR", "ILS", "GLS", "MLS", "ADF" };
    internal static float RmpKeyX(int i) { return i >= 7 ? NAV_X0 + (i - 7) * NAV_DX : RMP_X0 + (i < 4 ? i : i == 4 ? 0 : i - 3) * RMP_DX; }
    internal static float RmpKeyY(int i) { return i >= 7 ? RMP_Y3 : i < 4 ? RMP_Y1 : RMP_Y2; }
    internal static float RmpKeyW(int i) { return i >= 7 ? NAV_KW : RMP_KW; }
    internal static float RmpLedY(float keyY) { return keyY - RMP_KH / 2 - 7; }   // the light's centre
    internal static PointF RmpSel { get { return new PointF(RMP_X0 + RMP_DX, RMP_Y2); } }

    internal static void Lamp(Painter p, float y, string word, bool on)
    {
        p.Img("lamp_box", OX + 320 - LAMP_W / 2 - 4, y - 4, LAMP_W + 8, LAMP_H + 8);
        p.Text(word, OX + 320 - LAMP_W / 2, y, LAMP_W, LAMP_H, 17, on ? Green : DarkGreen, 1);
    }

    static void Middle(Painter p)
    {
        // speed brake: handle and the ARMED legend
        double sb = p.N("SPLR_HANDLE");
        bool armed = p.B("SPLR_ARMED");
        p.Img("sb_handle", OX + SB_X - 35, (float)(SB_Y0 - 15 + Clamp(sb, 0, 1) * SB_LEN - (armed && sb < 0.05 ? 8 : 0)), 70, 30);
        string word = "ARMED";
        for (int i = 0; i < word.Length; i++)
            p.Text(word[i].ToString(), OX + SB_X - 41, SB_Y0 + 8 + i * 23, 22, 22, 19, armed ? Green : DarkGreen, 1);
        if (active == Ctl.SbArmed) p.Frame(OX + SB_X - 40, SB_Y0 + 7, 20, 116, 3, Color.FromArgb(90, 255, 255, 255), 2, false);   // held down
        // XPDR: the transponder code, or while one is typed into it the digits so far, in a cyan frame
        string typed = ComEntryText(3);
        float xl = OX + XP_X - XP_W / 2;
        p.Text(typed ?? p.S("XPDR_TEXT"), xl, XP_Y, XP_W, XP_H, 28, typed != null && ComBad ? BadEntry : Lcd, 1);
        if (typed != null) p.Frame(xl - 3, XP_Y - 3, XP_W + 6, XP_H + 6, 5, Cyan, 2, false);
        // flaps
        p.Img("flap_handle", OX + FL_X - 38, (float)(FL_Y0 - 16 + Clamp(Math.Round(p.N("FLAPS_HANDLE")), 0, 4) * FL_STEP), 76, 32);
        RudTrim(p);
        ParkBrake(p);
        // TCAS TRAFFIC: the selector's pointer
        p.ImgRot("tcas_knob", OX + TFC_X - TK_S / 2, TFC_Y - TK_S / 2, TK_S, TK_S, TfcAngles[TrafficPos(p.N("TCAS_TFC"))]);
    }

    internal static void RudTrim(Painter p)
    {
        p.Text(p.S("RUD_TRIM_TEXT"), OX + RUD_X - 62, RUD_Y, 124, 48, 32, Lcd, 1);
        RudKnob(p);
    }

    internal static void RudKnob(Painter p)
    {
        p.ImgRot("rud_knob", OX + RK_X - RK_S / 2, RK_Y - RK_S / 2, RK_S, RK_S, RudShown() * RK_TURN);
    }

    internal static void ParkBrake(Painter p)
    {
        // parking brake: needle at 0 deg = OFF, 90 deg = ON
        p.ImgRot("park_knob", OX + PB_X - PB_KNOB / 2, PB_Y - PB_KNOB / 2, PB_KNOB, PB_KNOB, p.B("PARK_BRK") ? 90 : 0);
    }

    // the TRAFFIC selector's position (0 .. 3) from what the sim keeps
    static int TrafficPos(double v) { return (int)Clamp(Math.Round(double.IsNaN(v) ? 0 : v), 0, TfcAngles.Length - 1); }

    // the position of the TRAFFIC selector whose legend is under p (a press there turns the selector to it), else -1
    static int TrafficAt(PointF p)
    {
        float d = Dist(p, TFC_X, TFC_Y);
        if (d < TK_S / 2 + 2) return -1;   // on the knob
        double a = Math.Atan2(p.X - TFC_X, TFC_Y - p.Y) * 180 / Math.PI;
        int best = -1;
        for (int i = 0; i < TfcAngles.Length; i++)
            if (Math.Abs(a - TfcAngles[i]) <= 22 && (best < 0 || Math.Abs(a - TfcAngles[i]) < Math.Abs(a - TfcAngles[best]))) best = i;
        // past the legend: a legend beside the knob reaches further than one above it
        if (best >= 0 && d > TK_S / 2 + (Math.Abs(TfcAngles[best]) >= 60 ? 54 : 32)) return -1;
        return best;
    }

    static void Lower(Painter p)
    {
        // RMP 1: the two windows, the lights of the VHF selected and of LOAD, SEL, a key held down
        ComWindow(p, 1, RAD_ACT_X, "RMP_ACT_TEXT");
        ComWindow(p, 2, RAD_STBY_X, "RMP_STBY_TEXT");
        int mode = (int)Math.Round(p.N("RMP_MODE"));
        for (int i = 0; i < RmpKeys.Length; i++)
        {
            float kx = OX + RmpKeyX(i), ky = RmpKeyY(i), kw = RmpKeyW(i);
            // VHF 1..3 by the mode, LOAD by the offer, NAV while selected, VOR .. ADF by the mode (6 .. 10)
            bool lit = i < 3 ? mode == i + 1 : i == 3 ? p.B("RMP_LOAD") : i == 7 ? p.B("RMP_NAV") : i > 7 && mode == i - 2;
            if (lit) p.Img("rmp_led", kx - 7, RmpLedY(ky) - 4.5f, 14, 9);
            if (active == Ctl.RmpVhf1 + i) p.Img("rmp_" + RmpKeys[i].ToLowerInvariant() + "_dn", kx - kw / 2, ky - RMP_KH / 2, kw, RMP_KH);
        }
        if (p.B("RMP_SEL")) p.Img("rmp_sel_on", OX + RmpSel.X - 18, RmpSel.Y - 18, 36, 36);
        if (active == Ctl.ComSwap) p.Img("rmp_xfer_dn", OX + RAD_SW_X - RAD_SW_W / 2, RAD_Y + 4, RAD_SW_W, RAD_H - 8);
        GearPanel(p);
    }

    // landing gear, autobrake, BRK FAN, A/SKID and the brake pressure gauge
    internal static void GearPanel(Painter p)
    {
        // landing gear lights L / NOSE / R
        string[] gears = { "GEAR_L", "GEAR_N", "GEAR_R" };
        float[] gx = AbX;
        for (int i = 0; i < 3; i++)
        {
            double g = p.N(gears[i]);
            if (g > 0.95) p.Img("gearlt_dn", OX + gx[i] - LG_W / 2, LG_Y, LG_W, LG_H);
            else if (g > 0.05) p.Img("gearlt_unlk", OX + gx[i] - LG_W / 2, LG_Y, LG_W, LG_H);
        }
        // autobrake LO / MED / MAX
        double ab = p.N("AUTOBRK");
        for (int m = 1; m <= 3; m++)
        {
            if (Math.Abs(ab - m) > 0.01) continue;
            if (p.B("AB_DECEL")) p.Text("DECEL", OX + gx[m - 1] - LG_W / 2, AB_Y, LG_W, AB_H / 2, 12, Green, 1);
            p.Text("ON", OX + gx[m - 1] - LG_W / 2, AB_Y + AB_H / 2, LG_W, AB_H / 2, 14, Cyan, 1);
        }
        // BRK FAN: HOT (brakes hot) and ON (the fan selected), lit with AC bus 2; A/SKID & N/W STRG
        if (p.B("AC2_PWR"))
        {
            if (p.B("BRK_HOT")) p.Text("HOT", OX + RC_X - BF_W / 2, LG_Y + 2, BF_W, BF_H / 2 - 2, 14, Amber, 1);
            if (p.B("BRK_FAN")) p.Text("ON", OX + RC_X - BF_W / 2, LG_Y + BF_H / 2, BF_W, BF_H / 2 - 2, 14, Cyan, 1);
        }
        if (active == Ctl.BrkFan) p.Frame(OX + RC_X - BF_W / 2 + 1, LG_Y + 1, BF_W - 2, BF_H - 2, 4, Color.FromArgb(90, 255, 255, 255), 2, false);
        p.Img(Overhead.LeverImage(Overhead.Kind.Ball, p.B("ANTISKID") ? 0 : 2), OX + SK_X - Overhead.LEVER_W / 2, SK_Y - Overhead.LEVER_H / 2, Overhead.LEVER_W, Overhead.LEVER_H);
        // gear lever
        p.Img("gear_handle", OX + GEAR_LX - 42, (p.B("GEAR_HANDLE") ? GEAR_DN_Y : GEAR_UP_Y) - 25, 84, 50);
        // brake pressure needles (psi, 0..3000)
        float bx = OX + BG_X - BG_R, by = BG_Y - BG_R, bs = 2 * BG_R;
        p.ImgRot("brk_needle", bx, by, bs, bs, -50 + Clamp(p.N("BRK_ACC_PSI"), 0, 3000) / 3000 * 100);
        p.ImgRot("brk_needle", bx, by, bs, bs, 200 + Clamp(p.N("BRK_L_PSI"), 0, 3000) / 3000 * 60);
        p.ImgRot("brk_needle", bx, by, bs, bs, 160 - Clamp(p.N("BRK_R_PSI"), 0, 3000) / 3000 * 60);
    }

    // Pitch trim wheels: rim marks and the THS scale turn with TRIM_SCALE (what the cockpit scale reads) and are
    // read against the fixed index at the shape's TrimC. The window shows some six degrees; what turns past it is clipped.
    internal static void Trim(Painter p, ThrustShape shape)
    {
        float c = shape.TrimC, wt = shape.TrimTop + 3, wb = shape.TrimBot - 3, mh = 9, lh = TRIM_LBL_H;
        double t = p.N("TRIM_SCALE");
        float gap = TRIM_MARK_GAP, y0 = wt - mh;
        int count = (int)Math.Ceiling((wb - wt + mh) / gap) + 1;
        float span = count * gap, cw = TRIM_COV_X1 - TRIM_COV_X0;
        foreach (string side in shape.Both ? new[] { "l", "r" } : new[] { "l" })
        {
            bool left = side == "l";
            float wheel = left ? TRIM_WL : TRIM_WR;
            p.Clip(OX + (left ? TRIM_COV_X0 : 640 - TRIM_COV_X0 - cw), wt, cw, wb - wt);
            // rim marks, one per degree, wrapping round
            for (int i = 0; i < count; i++)
            {
                double y = y0 + (((i * gap + c - mh / 2 - y0) + t * TRIM_K) % span + span) % span;
                p.Img("trim_mark", OX + wheel - 13, (float)y, 26, mh);
            }
            // scale line from the NOSE UP 13.5 stop to the NOSE DN 4 stop, the green takeoff range over it
            float u = At(TRIM_UP, t, c), d = At(TRIM_DN, t, c);
            if (d - u > 1) p.Rect(OX + Mx(left, TRIM_LINE_X - 1, 2), u, 2, d - u, ScaleLine);
            u = At(TRIM_BAND_UP, t, c); d = At(TRIM_BAND_DN, t, c);
            if (d - u > 1) p.Rect(OX + Mx(left, TRIM_LINE_X - TRIM_BAND_W / 2, TRIM_BAND_W), u, TRIM_BAND_W, d - u, TakeoffBand);
            // end marks and the numbers
            float lx = OX + Mx(left, TRIM_NUM_X, TRIM_LBL_W);
            p.Img("trim_end_" + side + "_up", lx, At(TRIM_UP, t, c) - TRIM_END_TICK_UP, TRIM_LBL_W, TRIM_END_H);
            p.Img("trim_end_" + side + "_dn", lx, At(TRIM_DN, t, c) - TRIM_END_TICK_DN, TRIM_LBL_W, TRIM_END_H);
            for (int deg = (int)TRIM_DN + 1; deg <= 13; deg++)
            {
                float y = At(deg, t, c);
                if (y + lh / 2 > wt && y - lh / 2 < wb)
                    p.Img("trim_lbl_" + side + "_" + (deg < 0 ? "m" + (-deg) : deg.ToString(CultureInfo.InvariantCulture)), lx, y - lh / 2, TRIM_LBL_W, lh);
            }
            p.NoClip();
        }
    }
    static float At(double deg, double trim, float c) { return (float)(c - (deg - trim) * TRIM_K); }
    // the right wheel mirrors the left one
    static float Mx(bool left, float x, float w) { return left ? x : 640 - x - w; }
}

// ======================================================================================= controls
// Mouse operation of the control column. Each control is grabbed with the left button and dragged the way it
// moves in the cockpit; push buttons act when released over them. Commands go out the way the cockpit's own
// controls send them in the FlyByWire A32NX (its model behaviours and docs), queued to the SimConnect thread:
//   thrust levers   THROTTLE1/2_AXIS_SET_EX1, through the detents of FBW's throttle configuration; while the 1+2
//                   lamp under ENG MODE is lit (on at start, a click toggles it) either lever moves both, to the
//                   same angle; below IDLE
//                   THROTTLE_REVERSE_THRUST_HOLD (both engines) where reverse is not on the axis (TLA = -10 (axis + 1))
//   ENG MODE        L:XMLVAR_ENG_MODE_SEL and TURBINE_IGNITION_SWITCH_SET(1/2)
//   pitch trim      AXIS_ELEV_TRIM_SET from the trim wheel percentage (0 % = 4 DN .. 100 % = 13.5 UP), sent again
//                   and again until the wheel is let go: the A32NX moves its wheel towards the value, and keeps the
//                   autotrim off it, only in the frames an event comes in
//   ENG MASTER      FUELSYSTEM_VALVE_OPEN / CLOSE, valve 1 / 2, on the square ON / OFF lamp: a click turns the
//                   engine on, only a double click turns it off (a stray click must not shut one down)
//   speed brake     SPOILERS_SET 0 .. 16384, armed above RET with SPOILERS_ARM_ON / OFF; with the lever at RET a
//                   click on the ARMED light arms or disarms (SPOILERS_ARM_ON / OFF)
//   flaps           FLAPS_INCR / FLAPS_DECR, one per notch
//   rudder trim     the knob right of the number, dragged left or right or held down on NOSE L / NOSE R, turns
//                   that way while held and springs back when let go: RUDDER_TRIM_LEFT / RIGHT repeated meanwhile;
//                   the number is a button: a click on it sets the trim to 0 (RUDDER_TRIM_RESET, as the RESET
//                   button, and RUDDER_TRIM_SET 0)
//   parking brake   PARKING_BRAKES (a toggle)
//   TRAFFIC         the TCAS panel's selector, L:A32NX_SWITCH_TCAS_Traffic_Position (THRT, ALL, ABV, BLW):
//                   dragged left or right, a position per 30 units, or pressed on a position's legend
//   gear            GEAR_UP / GEAR_DOWN
//   autobrake       A32NX.AUTOBRAKE_BUTTON_LO / MED / MAX
//   BRK FAN         L:A32NX_BRAKE_FAN_BTN_PRESSED turned over, as its key does (a click)
//   A/SKID & N/W STRG  ANTISKID_BRAKES_TOGGLE when dragged to the other position (up ON, down OFF)
//   RMP 1           the captain's radio management panel (Sim.Rmp): its VHF 1 / 2 / 3 keys select the VHF its
//                   windows show; the transfer key exchanges that VHF's two frequencies; LOAD puts the frequency
//                   the ATSU offers into standby; HF 1, HF 2 and AM do nothing, as in the A32NX. STBY NAV: NAV
//                   selects it (the RMP tunes the navaids), VOR / ILS / GLS / MLS / ADF then select what the
//                   windows show; the transfer key makes the standby frequency active, then sets the course
//   RMP windows     a click on ACTIVE or STBY/CRS lets a frequency be typed: digits, Backspace, Enter sets it on
//                   the VHF shown, Esc or a click elsewhere drops it; for VOR, ILS and ADF only STBY/CRS (the
//                   standby frequency, or the course while it shows C-ddd; ADF in kHz with a point)
//   XPDR window     the transponder code, over the TRAFFIC selector; a click lets a squawk be typed as into
//                   an RMP window (four digits 0 .. 7), and Enter sets it: XPNDR_SET with the code as BCO16
//   A/THR lamp      A32NX.FCU_ATHR_PUSH, as the FCU's A/THR button; lit while A/THR is engaged (armed or active)
//   mouse wheel     over the thrust levers, speed brake, flaps, both trims, ENG MODE, TRAFFIC and the RMP's STBY/CRS
//                   window (see Pedestal.Wheel)
// Positions are in ped_base units of the panel that was grabbed (the column's own coordinates).

static partial class Pedestal
{
    internal enum Ctl { None, Thrust1, Thrust2, SyncLamp, AthrLamp, ModeKnob, TrimL, TrimR, Master1, Master2, RudderTrim, RudKnob, ParkBrake, TcasTraffic, SpeedBrake, SbArmed, Xpdr, Flaps, ComSwap, ComAct, ComStby, AbLo, AbMed, AbMax, RmpVhf1, RmpVhf2, RmpVhf3, RmpLoad, RmpHf1, RmpHf2, RmpAm, RmpNav, RmpVor, RmpIls, RmpGls, RmpMls, RmpAdf, BrkFan, AntiSkid, Gear }

    static Ctl active = Ctl.None;
    internal static Ctl Active { get { return active; } }
    static PointF grabAt;                 // where the control was grabbed
    static float grabOff;                 // pointer below the part's own position when grabbed
    static Dictionary<string, object> startValues;
    // what has been commanded during this drag (the sim's reading lags behind)
    static int cmdInt;                    // flaps notch, ENG MODE, the TRAFFIC selector's position
    static int selStart;                  // the TRAFFIC selector's position when pressed (or turned to by the press)
    static int rudDir, rudStart;          // the rudder trim knob: turned left (-1), right (1) or not; as pressed
    static bool cmdBool;                  // parking brake, gear down, spoilers armed
    static double cmdNum = double.NaN;    // speed brake, trim, thrust
    static bool revOn;                    // reverse engaged (key mode)
    static bool syncOn = true;            // 1+2 lamp: the levers move together
    static int downClicks;                // 2 for the second press of a double click
    static readonly bool[] masterWasOn = new bool[3];   // ENG MASTER n at the first click of a (double) click
    static int thrE;                      // the lever being moved: 1, 2 or 0 for both
    static ThrottleMap thr;

    static double Val(Dictionary<string, object> v, string key)
    {
        object o;
        if (v == null || !v.TryGetValue(key, out o) || o == null) return 0;
        if (o is bool) return (bool)o ? 1 : 0;
        try { double d = Convert.ToDouble(o, CultureInfo.InvariantCulture); return double.IsNaN(d) ? 0 : d; }
        catch (Exception) { return 0; }
    }

    static bool In(PointF p, float x0, float y0, float x1, float y1) { return p.X >= x0 && p.X <= x1 && p.Y >= y0 && p.Y <= y1; }
    internal static float Dist(PointF p, float x, float y) { return (float)Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y)); }
    static readonly float[] AbX = { 360, 432, 504 };   // the gear lights' and autobrake keys' centres

    // the control of panel s under p
    internal static Ctl HitTest(int s, PointF p, Dictionary<string, object> v)
    {
        if (s == 0)
        {
            if (Dist(p, 320, 72) <= 46) return Ctl.ModeKnob;
            if (Math.Abs(p.X - THR_LX) <= 60 && Math.Abs(p.Y - ThrY(Val(v, "TLA_1"))) <= 24) return Ctl.Thrust1;
            if (Math.Abs(p.X - THR_RX) <= 60 && Math.Abs(p.Y - ThrY(Val(v, "TLA_2"))) <= 24) return Ctl.Thrust2;
            if (Math.Abs(p.X - 320) <= LAMP_W / 2 + 4)
            {
                if (p.Y >= SYNC_Y - 4 && p.Y <= SYNC_Y + LAMP_H + 4) return Ctl.SyncLamp;
                if (p.Y >= ATHR_Y - 4 && p.Y <= ATHR_Y + LAMP_H + 4) return Ctl.AthrLamp;
            }
            if (In(p, TRIM_COV_X0, TRIM_TOP, TRIM_COV_X1, TRIM_BOT)) return Ctl.TrimL;
            if (In(p, 640 - TRIM_COV_X1, TRIM_TOP, 640 - TRIM_COV_X0, TRIM_BOT)) return Ctl.TrimR;
            if (Math.Abs(p.X - ENGM_LX) <= ENGM_S / 2 + 4 && Math.Abs(p.Y - ENGM_Y) <= ENGM_S / 2 + 4) return Ctl.Master1;
            if (Math.Abs(p.X - ENGM_RX) <= ENGM_S / 2 + 4 && Math.Abs(p.Y - ENGM_Y) <= ENGM_S / 2 + 4) return Ctl.Master2;
        }
        else if (s == 1)
        {
            if (In(p, RUD_X - 64, RUD_Y - 2, RUD_X + 64, RUD_Y + 50)) return Ctl.RudderTrim;   // the number (a button)
            if (In(p, RK_X - 66, RUD_Y - 4, RK_X + 70, RUD_Y + 52)) return Ctl.RudKnob;   // the knob, NOSE L and NOSE R
            if (In(p, XP_X - XP_W / 2 - 3, XP_Y - 3, XP_X + XP_W / 2 + 3, XP_Y + XP_H + 3)) return Ctl.Xpdr;   // over TRAFFIC
            if (Dist(p, TFC_X, TFC_Y) <= TK_S / 2 + 8 || TrafficAt(p) >= 0) return Ctl.TcasTraffic;   // the knob and its legends
            if (Dist(p, PB_X, PB_Y) <= PB_KNOB / 2 + 6 && p.Y > RUD_Y + 62) return Ctl.ParkBrake;
            double h = Val(v, "SPLR_HANDLE");
            float sy = (float)(SB_Y0 + Clamp(h, 0, 1) * SB_LEN - (Val(v, "SPLR_ARMED") > 0.5 && h < 0.05 ? 8 : 0));
            if (Math.Abs(p.X - SB_X) <= 36 && Math.Abs(p.Y - sy) <= 18) return Ctl.SpeedBrake;
            // the ARMED light (A320Art draws it at SB_X - 41, SB_Y0 + 6, 22 x 118), a button while the lever is at RET
            if (h < 0.05 && In(p, SB_X - 44, SB_Y0 + 3, SB_X - 16, SB_Y0 + 127)) return Ctl.SbArmed;
            float fy = (float)(FL_Y0 + Clamp(Math.Round(Val(v, "FLAPS_HANDLE")), 0, 4) * FL_STEP);
            if (Math.Abs(p.X - FL_X) <= 40 && Math.Abs(p.Y - fy) <= 18) return Ctl.Flaps;
        }
        else
        {
            if (Math.Abs(p.X - RAD_SW_X) <= RAD_SW_W / 2 + 2 && p.Y >= RAD_Y && p.Y <= RAD_Y + RAD_H) return Ctl.ComSwap;
            // a frequency is typed into either window for a VHF, into STBY/CRS only for VOR, ILS and ADF (GLS and MLS
            // show nothing to set)
            int kind = (int)Math.Round(Val(v, "RMP_KIND"));
            if (kind == 0 && In(p, RAD_ACT_X - RAD_W / 2, RAD_Y, RAD_ACT_X + RAD_W / 2, RAD_Y + RAD_H)) return Ctl.ComAct;
            if (kind != 3 && In(p, RAD_STBY_X - RAD_W / 2, RAD_Y, RAD_STBY_X + RAD_W / 2, RAD_Y + RAD_H)) return Ctl.ComStby;
            for (int i = 0; i < RmpKeys.Length; i++)
                if (Math.Abs(p.X - RmpKeyX(i)) <= RmpKeyW(i) / 2 + 2 && Math.Abs(p.Y - RmpKeyY(i)) <= RMP_KH / 2 + 2) return Ctl.RmpVhf1 + i;
            for (int i = 0; i < 3; i++) if (In(p, AbX[i] - LG_W / 2, AB_Y, AbX[i] + LG_W / 2, AB_Y + AB_H)) return Ctl.AbLo + i;
            if (In(p, RC_X - BF_W / 2, LG_Y, RC_X + BF_W / 2, LG_Y + BF_H)) return Ctl.BrkFan;
            if (In(p, SK_X - 22, SK_Y - 40, SK_X + 22, SK_Y + 40)) return Ctl.AntiSkid;
            float gy = Val(v, "GEAR_HANDLE") > 0.5 ? GEAR_DN_Y : GEAR_UP_Y;
            if (Math.Abs(p.X - GEAR_LX) <= 42 && Math.Abs(p.Y - gy) <= 26) return Ctl.Gear;
        }
        return Ctl.None;
    }

    // the pointer over a control: how it is moved
    public static Cursor ControlCursor(int s, PointF p, Dictionary<string, object> v)
    {
        return CursorOf(HitTest(s, p, v));
    }
    internal static Cursor CursorOf(Ctl c)
    {
        switch (c)
        {
            case Ctl.None: return null;
            case Ctl.ModeKnob: case Ctl.RudKnob: case Ctl.ParkBrake: case Ctl.TcasTraffic: return Cursors.SizeWE;
            case Ctl.RmpVhf1: case Ctl.RmpVhf2: case Ctl.RmpVhf3: case Ctl.RmpLoad: case Ctl.RmpHf1: case Ctl.RmpHf2: case Ctl.RmpAm:
            case Ctl.RmpNav: case Ctl.RmpVor: case Ctl.RmpIls: case Ctl.RmpGls: case Ctl.RmpMls: case Ctl.RmpAdf:
            case Ctl.BrkFan: case Ctl.SbArmed:
            case Ctl.RudderTrim: case Ctl.ComSwap: case Ctl.AbLo: case Ctl.AbMed: case Ctl.AbMax: case Ctl.SyncLamp: case Ctl.AthrLamp:
            case Ctl.Master1: case Ctl.Master2: return Cursors.Hand;
            case Ctl.ComAct: case Ctl.ComStby: case Ctl.Xpdr: return Cursors.IBeam;
            default: return Cursors.SizeNS;
        }
    }

    public static bool SyncOn { get { return syncOn; } }

    // left button down at p on panel s: true when it grabbed a control
    public static bool BeginControl(int s, PointF p, Dictionary<string, object> v, int clicks)
    {
        Ctl c = HitTest(s, p, v);
        Sim.AppTrace("down panel " + s + " at " + p.X + "," + p.Y + ": " + c);
        if (c == Ctl.None) return false;
        Begin(c, p, v, clicks);
        return true;
    }

    // control c grabbed at p (in ped_base units, wherever the panel shows it: the A320v2 has its own places)
    internal static void Begin(Ctl c, PointF p, Dictionary<string, object> v, int clicks)
    {
        active = c;
        wheelCtl = Ctl.None;
        downClicks = clicks;
        grabAt = p;
        startValues = v;
        cmdNum = double.NaN;
        switch (c)
        {
            case Ctl.Thrust1: case Ctl.Thrust2:
            {
                double t1 = Val(v, "TLA_1"), t2 = Val(v, "TLA_2");
                grabOff = p.Y - ThrY(c == Ctl.Thrust1 ? t1 : t2);
                thrE = syncOn ? 0 : c == Ctl.Thrust1 ? 1 : 2;
                revOn = t1 < -0.5 || t2 < -0.5;
                thr = ThrottleMap.Load("flybywire-aircraft-a320-neo", 2);
                break;
            }
            case Ctl.ModeKnob: cmdInt = (int)Math.Round(Val(v, "ENG_MODE")); break;
            case Ctl.TcasTraffic:
            {
                // pressed on a position's legend it turns there at once; then dragged sideways, a position per 30
                cmdInt = TrafficPos(Val(v, "TCAS_TFC"));
                int at = TrafficAt(p);
                if (at >= 0 && at != cmdInt) { cmdInt = at; Sim.AppSend(Sim.TcasTfcVar, at); }
                selStart = cmdInt;
                break;
            }
            case Ctl.ParkBrake: cmdBool = Val(v, "PARK_BRK") > 0.5; break;
            case Ctl.Gear: cmdBool = Val(v, "GEAR_HANDLE") > 0.5; break;
            case Ctl.AntiSkid: cmdBool = Val(v, "ANTISKID") > 0.5; break;
            case Ctl.Flaps:
                cmdInt = (int)Clamp(Math.Round(Val(v, "FLAPS_HANDLE")), 0, 4);
                grabOff = p.Y - (FL_Y0 + cmdInt * FL_STEP);
                break;
            case Ctl.SpeedBrake:
            {
                double h = Clamp(Val(v, "SPLR_HANDLE"), 0, 1);
                cmdBool = Val(v, "SPLR_ARMED") > 0.5;
                cmdNum = h;
                grabOff = p.Y - (float)(SB_Y0 + h * SB_LEN - (cmdBool && h < 0.05 ? 8 : 0));
                break;
            }
            case Ctl.RudKnob:
                // pressed on NOSE L or NOSE R it turns that way at once; on the knob itself, when dragged
                rudStart = p.X < RK_X - RK_R ? -1 : p.X > RK_X + RK_R ? 1 : 0;
                RudTurn(rudStart);
                break;
        }
    }

    // the grabbed control dragged to p
    public static void DragControl(PointF p)
    {
        float dx = p.X - grabAt.X, dy = p.Y - grabAt.Y;
        switch (active)
        {
            case Ctl.Thrust1: case Ctl.Thrust2: Thrust(thrE, LeverTla(p.Y - grabOff, thrE)); break;
            case Ctl.ModeKnob:
            {
                int m = (int)Clamp(Math.Round(Val(startValues, "ENG_MODE")) + Math.Round(dx / 40.0), 0, 2);
                if (m != cmdInt) { cmdInt = m; EngMode(m); }
                break;
            }
            case Ctl.TrimL: case Ctl.TrimR:
            {
                // the scale turns with the pointer: one degree per TRIM_K down is one degree more nose up
                double pct = TrimPercent(Clamp(Val(startValues, "TRIM_SCALE") + dy / TRIM_K, TRIM_DN, TRIM_UP));
                if (double.IsNaN(cmdNum) || Math.Abs(pct - cmdNum) > 0.05)
                {
                    cmdNum = pct;
                    PitchTrim(pct);
                    Sim.AppHold("AXIS_ELEV_TRIM_SET", TrimAxis(pct), 0);   // and stays there until let go
                }
                break;
            }
            case Ctl.RudKnob: RudTurn(dx < -12 ? -1 : dx > 12 ? 1 : rudStart); break;
            case Ctl.TcasTraffic:
            {
                int m = (int)Clamp(selStart + Math.Round(dx / 30.0), 0, TfcAngles.Length - 1);
                if (m != cmdInt) { cmdInt = m; Sim.AppSend(Sim.TcasTfcVar, m); }
                break;
            }
            case Ctl.ParkBrake:
            {
                // turned right (clockwise) is ON, left is OFF
                bool want = dx > 18 ? true : dx < -18 ? false : cmdBool;
                if (want != cmdBool) { cmdBool = want; Sim.AppSend("PARKING_BRAKES", 0); }
                break;
            }
            case Ctl.AntiSkid:
            {
                // up is ON, down OFF; the switch is a toggle in the sim
                bool on = dy < -14 ? true : dy > 14 ? false : cmdBool;
                if (on != cmdBool) { cmdBool = on; Sim.AppSend("ANTISKID_BRAKES_TOGGLE", 0); }
                break;
            }
            case Ctl.Gear:
            {
                bool down = dy > 22 ? true : dy < -22 ? false : cmdBool;
                if (down != cmdBool) { cmdBool = down; Sim.AppSend(down ? "GEAR_DOWN" : "GEAR_UP", 0); }
                break;
            }
            case Ctl.Flaps:
            {
                int n = (int)Clamp(Math.Round((p.Y - grabOff - FL_Y0) / FL_STEP), 0, 4);
                while (cmdInt < n) { cmdInt++; Sim.AppSend("FLAPS_INCR", 0); }
                while (cmdInt > n) { cmdInt--; Sim.AppSend("FLAPS_DECR", 0); }
                break;
            }
            case Ctl.SpeedBrake:
            {
                float y = p.Y - grabOff;
                if (y < SB_Y0 - 6)
                {
                    // pulled up at RET: ground spoilers armed
                    if (!cmdBool || cmdNum != 0) { Sim.AppSend("SPOILERS_ARM_ON", 0); Sim.AppSend("SPOILERS_SET", 0); }
                    cmdBool = true; cmdNum = 0;
                    break;
                }
                double h = Clamp((y - SB_Y0) / SB_LEN, 0, 1);
                double q = Math.Round(h * 4) / 4;
                if (Math.Abs(h - q) < 0.04) h = q;           // the RET, 1/4, 1/2, 3/4 and FULL marks
                if (cmdBool && h < 0.03) break;              // still at the armed stop
                if (cmdBool) { cmdBool = false; Sim.AppSend("SPOILERS_ARM_OFF", 0); cmdNum = double.NaN; }
                if (double.IsNaN(cmdNum) || Math.Abs(h - cmdNum) > 0.004) { cmdNum = h; Sim.AppSend("SPOILERS_SET", h * 16384); }
                break;
            }
        }
    }

    // left button released at p (or the drag lost)
    public static void EndControl(PointF p, bool released) { Release(released, released && HitTest(PanelOf(active), p, startValues) == active); }

    // let go, or lost; over: still on the control, which is what a push button acts on
    internal static void Release(bool released, bool over)
    {
        Ctl c = active;
        active = Ctl.None;
        Sim.AppHold(null);
        rudDir = 0;   // the rudder trim knob springs back
        Sim.AppTrace("end " + c + (released ? " released" : " lost"));
        if (!over) return;
        if (c == Ctl.ComSwap) Sim.AppRmp("SWAP", 0);
        else if (c >= Ctl.RmpVhf1 && c <= Ctl.RmpVhf3) Sim.AppRmp("MODE", c - Ctl.RmpVhf1 + 1);
        else if (c == Ctl.RmpLoad) Sim.AppRmp("LOAD", 0);
        else if (c == Ctl.RmpNav) Sim.AppRmp("NAV", 0);
        else if (c >= Ctl.RmpVor && c <= Ctl.RmpAdf) Sim.AppRmp("NAVMODE", 6 + (c - Ctl.RmpVor));   // VOR 6 .. ADF 10
        else if (c == Ctl.BrkFan) Sim.AppSend(Sim.BrkFanVar, Val(startValues, "BRK_FAN") > 0.5 ? 0 : 1);
        else if (c == Ctl.SbArmed)
        {
            // as pulling the lever up at RET (DragControl): armed with the handle kept at RET; or disarmed
            if (Val(startValues, "SPLR_ARMED") > 0.5) Sim.AppSend("SPOILERS_ARM_OFF", 0);
            else { Sim.AppSend("SPOILERS_ARM_ON", 0); Sim.AppSend("SPOILERS_SET", 0); }
        }
        else if (c >= Ctl.RmpHf1 && c <= Ctl.RmpAm) Sim.AppTrace(c + ": inoperative");
        else if (c == Ctl.RudderTrim)
        {
            Sim.AppTrace("rudder trim reset");
            Sim.AppSend("RUDDER_TRIM_RESET", 0);
            Sim.AppSend("RUDDER_TRIM_SET", 0);
        }
        else if (c == Ctl.AbLo) Sim.AppSend("A32NX.AUTOBRAKE_BUTTON_LO", 0);
        else if (c == Ctl.AbMed) Sim.AppSend("A32NX.AUTOBRAKE_BUTTON_MED", 0);
        else if (c == Ctl.AbMax) Sim.AppSend("A32NX.AUTOBRAKE_BUTTON_MAX", 0);
        else if (c == Ctl.SyncLamp) { syncOn = !syncOn; Sim.AppTrace("1+2 " + (syncOn ? "on" : "off")); }
        else if (c == Ctl.AthrLamp) Sim.AppSend("A32NX.FCU_ATHR_PUSH", 0);
        else if (c == Ctl.Master1 || c == Ctl.Master2)
        {
            // first click: on if it was off; second click of a double click: off if it was on at the first one
            // (not the state read now, which may already show the engine the first click turned on)
            int e = c == Ctl.Master1 ? 1 : 2;
            if (downClicks >= 2) { if (masterWasOn[e]) Sim.AppSend("FUELSYSTEM_VALVE_CLOSE", e); }
            else
            {
                masterWasOn[e] = Val(startValues, "ENG_MASTER_" + e) > 0.5;
                if (!masterWasOn[e]) Sim.AppSend("FUELSYSTEM_VALVE_OPEN", e);
            }
        }
        else if (c == Ctl.ComAct || c == Ctl.ComStby)
        {
            // what is typed follows what the window shows when clicked
            int kind = (int)Math.Round(Val(startValues, "RMP_KIND"));
            comField = c == Ctl.ComAct ? 1 : 2; comDigits = ""; comBad = false;
            comKind = kind == 1 || kind == 2 ? (Val(startValues, "RMP_CRS") > 0.5 ? 'C' : kind == 1 ? 'V' : 'I') : kind == 5 ? 'A' : 'M';
        }
        else if (c == Ctl.Xpdr) { comField = 3; comDigits = ""; comBad = false; comKind = 'X'; }
    }

    // ---- typing into an RMP 1 window or the XPDR window: a click on a window starts it, Backspace takes a
    // character back, Enter sets what is typed (out of range it turns red and stays), Esc, a click or leaving the
    // window drops it.
    //   VHF (either window)   digits fill ddd.ddd, the point coming by itself: 118.000 .. 136.990 MHz
    //   VOR / ILS (STBY)      the same: 108.000 .. 117.950 MHz / 108.000 .. 111.950 MHz
    //   ADF (STBY)            kHz, with a point typed for the half: 190 .. 1750, in steps of 0.5
    //   a course (STBY/CRS)   C-ddd: 0 .. 360 degrees (360 is 0)
    //   a squawk (XPDR)       four digits 0 .. 7 (8 and 9 turn it red and are not taken), all four for Enter
    static int comField;                  // 0 none, 1 active, 2 standby, 3 the XPDR window
    static char comKind;                  // M a VHF, V VOR, I ILS, A ADF, C a course, X a squawk
    static string comDigits = "";
    static bool comBad;
    public static bool ComEditing { get { return comField != 0; } }
    public static bool ComBad { get { return comBad; } }
    // what window field shows while typed into, else null
    public static string ComEntryText(int field)
    {
        if (comField == 0 || comField != field) return null;
        if (comKind == 'C') return "C-" + comDigits.PadRight(3, '_');
        if (comKind == 'X') return comDigits.PadRight(4, '_');
        if (comKind == 'A') return comDigits + (comDigits.Length < 6 && comDigits.IndexOf('.') < 0 || comDigits.EndsWith(".") ? "_" : "");
        char[] t = "___.___".ToCharArray();
        for (int i = 0; i < comDigits.Length; i++) t[i < 3 ? i : i + 1] = comDigits[i];
        return new string(t);
    }
    public static void ComCancel() { comField = 0; comDigits = ""; comBad = false; }
    public static void ComKey(char ch)
    {
        if (comField == 0) return;
        int dot = comDigits.IndexOf('.');
        if (comKind == 'X' && ch >= '0' && ch <= '9')
        {
            // a squawk's digits are octal
            if (ch > '7') { comBad = true; return; }
            if (comDigits.Length < 4) comDigits += ch;
            comBad = false;
        }
        else if (ch >= '0' && ch <= '9')
        {
            bool room = comKind == 'C' ? comDigits.Length < 3 : comKind == 'A' ? (dot < 0 ? comDigits.Length < 4 : comDigits.Length == dot + 1) : comDigits.Length < 6;
            if (room) comDigits += ch;
            comBad = false;
        }
        else if ((ch == '.' || ch == ',') && comKind == 'A' && dot < 0 && comDigits.Length > 0) { comDigits += '.'; comBad = false; }
        else if (ch == '\b') { if (comDigits.Length > 0) comDigits = comDigits.Substring(0, comDigits.Length - 1); comBad = false; }
    }
    public static void ComEnter()
    {
        if (comField == 0) return;
        if (comDigits.Length == 0) { ComCancel(); return; }
        if (comKind == 'C')
        {
            int deg = int.Parse(comDigits, CultureInfo.InvariantCulture);
            if (deg > 360) { comBad = true; return; }
            Sim.AppRmp("CRS", deg % 360);
        }
        else if (comKind == 'X')
        {
            // XPNDR_SET takes the code as BCO16, as the A32NX's ATC panel sends it: 1200 is 0x1200
            if (comDigits.Length < 4) { comBad = true; return; }
            Sim.AppSend("XPNDR_SET", Convert.ToInt32(comDigits, 16));
        }
        else if (comKind == 'A')
        {
            double khz = double.Parse(comDigits.TrimEnd('.'), CultureInfo.InvariantCulture);
            if (khz < 190 || khz > 1750 || Math.Abs(khz * 2 - Math.Round(khz * 2)) > 1e-9) { comBad = true; return; }
            Sim.AppRmp("STBY", Math.Round(khz * 1000));
        }
        else
        {
            if (comDigits.Length < 3) { comBad = true; return; }
            double mhz = int.Parse(comDigits.Substring(0, 3)) + int.Parse(comDigits.Substring(3).PadRight(3, '0')) / 1000.0;
            double lo = comKind == 'M' ? 118 : 108, hi = comKind == 'M' ? 136.9905 : comKind == 'V' ? 117.9505 : 111.9505;
            if (mhz < lo || mhz > hi) { comBad = true; return; }
            Sim.AppRmp(comField == 1 ? "ACT" : "STBY", Math.Round(mhz * 1000) * 1000);
        }
        ComCancel();
    }

    // the rudder trim knob turned to d (-1 NOSE L, 0 back, 1 NOSE R): its event repeated while it stays there
    static void RudTurn(int d)
    {
        if (d == rudDir) return;
        rudDir = d;
        Sim.AppHold(d < 0 ? "RUDDER_TRIM_LEFT" : d > 0 ? "RUDDER_TRIM_RIGHT" : null);
    }

    static void EngMode(int m)
    {
        Sim.AppSend("L:XMLVAR_ENG_MODE_SEL", m);
        if (m == 0) Sim.AppSend("TURBINE_IGNITION_SWITCH_SET", 0);   // CRANK
        else { Sim.AppSend("TURBINE_IGNITION_SWITCH_SET1", m); Sim.AppSend("TURBINE_IGNITION_SWITCH_SET2", m); }
    }
    static double TrimAxis(double pct) { return pct / 100 * 16383 * 2 - 16383; }
    static void PitchTrim(double pct) { Sim.AppSend("AXIS_ELEV_TRIM_SET", TrimAxis(pct)); }

    // ---- the mouse wheel: a step a notch, a lever up or a dial clockwise when turned up (the pitch trim as its
    // wheel's top goes: up is nose down). A lever takes it over its whole slot, since it moves away under the pointer.
    // A step starts from what was last asked for while that is fresh (the sim's reading lags behind).
    //   thrust          1 degree up to CL (2.5 when spun quickly), then FLX/MCT and TOGA; reverse only by dragging,
    //                   but turned up out of it, to IDLE
    //   speed brake     the marks RET, 1/4, 1/2, 3/4, FULL; up at RET arms, down when armed disarms
    //   flaps, ENG MODE, TRAFFIC   a position
    //   pitch trim      0.1 degree (0.5 when spun quickly)
    //   rudder trim     its knob held that way for RUD_NOTCH ms
    //   RMP STBY/CRS    left of the point MHz, right of it the next channel (25 kHz apart when spun quickly; VOR and
    //                   ILS 50 kHz), each going round in its band; ADF 10 kHz and 1 kHz; a course 1 degree (10)
    // The thrust levers stop at IDLE, CL and FLX/MCT, the speed brake at RET, until the wheel has rested WHEEL_REST ms,
    // so that a fast spin does not run on into TOGA; levers and dials with few positions take one per WHEEL_GAP ms.
    // Not by the wheel, where a stray notch would do harm: gear, parking brake, ENG MASTER, autobrake, A/SKID, the
    // RMP's ACTIVE window, and XPDR (each notch would send a code in between, 7500, 7600 or 7700 among them).
    const int WHEEL_KEEP = 1500, WHEEL_KEEP_TRIM = 3000, WHEEL_QUICK = 60, WHEEL_REST = 250, WHEEL_GAP = 150, RUD_NOTCH = 150;
    const double SB_ARMED = -0.25;        // the armed stop above RET as a speed brake position
    static Ctl wheelCtl = Ctl.None;       // what the last notch was for
    static int wheelAcc;                  // movement short of a notch
    static int wheelAt, wheelMoved;       // when the last notch came, and the last one that moved it
    static int wheelStop;                 // stopped on the way up (1) or down (-1)
    static double wheelVal = double.NaN;  // what was asked for last
    static string wheelShows;             // what the RMP window showed then: its kind, or a course
    static int rudWheel, rudWheelEnd;     // the rudder trim knob turned by the wheel, and until when

    // the rudder trim knob is drawn turned by the wheel until rudWheelEnd: its panel is repainted meanwhile
    public static bool Waiting { get { return rudWheel != 0; } }
    static int RudShown()
    {
        if (rudWheel != 0 && unchecked(Environment.TickCount - rudWheelEnd) >= 0) rudWheel = 0;
        return rudDir != 0 ? rudDir : rudWheel;
    }

    // what the wheel works at p on panel s
    static Ctl WheelAt(int s, PointF p, Dictionary<string, object> v)
    {
        if (s == 0)
        {
            if (In(p, THR_LX - 60, ThrY(45) - 24, THR_LX + 60, THR_REV_Y + 24)) return Ctl.Thrust1;
            if (In(p, THR_RX - 60, ThrY(45) - 24, THR_RX + 60, THR_REV_Y + 24)) return Ctl.Thrust2;
        }
        else if (s == 1)
        {
            if (In(p, SB_X - 44, SB_Y0 - 27, SB_X + 74, SB_Y0 + SB_LEN + 18)) return Ctl.SpeedBrake;
            if (In(p, FL_X - 74, FL_Y0 - 27, FL_X + 40, FL_Y0 + 4 * FL_STEP + 18)) return Ctl.Flaps;
        }
        Ctl c = HitTest(s, p, v);
        switch (c)
        {
            case Ctl.ModeKnob: case Ctl.TcasTraffic: case Ctl.RudKnob: case Ctl.ComStby: return c;
            case Ctl.TrimL: case Ctl.TrimR: return Ctl.TrimL;
            case Ctl.RudderTrim: return Ctl.RudKnob;
        }
        return Ctl.None;
    }

    // the wheel turned by delta (120 a notch, up above 0) at p on panel s
    public static void Wheel(int s, PointF p, int delta, Dictionary<string, object> v)
    {
        WheelOn(active == Ctl.None ? WheelAt(s, p, v) : Ctl.None, p, delta, v);
    }

    // the wheel over control c, p in ped_base units (Begin)
    internal static void WheelOn(Ctl c, PointF p, int delta, Dictionary<string, object> v)
    {
        if (active != Ctl.None || c == Ctl.None || c == Ctl.ComStby && ComEditing) return;
        int now = Environment.TickCount;
        if (c != wheelCtl) { wheelAcc = 0; wheelAt = wheelMoved = unchecked(now - 100000); }
        if (c != wheelCtl || unchecked(now - wheelAt) > (c == Ctl.TrimL ? WHEEL_KEEP_TRIM : WHEEL_KEEP))
        {
            wheelCtl = c;
            wheelVal = double.NaN;
            wheelStop = 0;
        }
        if ((long)wheelAcc * delta < 0) wheelAcc = 0;   // turned back
        wheelAcc += delta;
        int n = wheelAcc / 120, d = Math.Sign(n);
        wheelAcc -= n * 120;
        for (n = Math.Abs(n); n > 0; n--)
        {
            int rest = unchecked(now - wheelAt);
            wheelAt = now;
            if (wheelStop == d && rest < WHEEL_REST) continue;
            bool few = c == Ctl.SpeedBrake || c == Ctl.Flaps || c == Ctl.ModeKnob || c == Ctl.TcasTraffic;
            if (few && unchecked(now - wheelMoved) < WHEEL_GAP) continue;
            wheelStop = 0;
            if (Notch(c, d, rest < WHEEL_QUICK, p, v)) wheelMoved = now;
        }
    }

    // a notch up (d 1) or down (-1) on c: false when it is at its end
    static bool Notch(Ctl c, int d, bool quick, PointF p, Dictionary<string, object> v)
    {
        bool fresh = double.IsNaN(wheelVal);
        double from, to;
        switch (c)
        {
            case Ctl.Thrust1: case Ctl.Thrust2:
            {
                int e = c == Ctl.Thrust1 ? 1 : 2;
                from = fresh ? Val(v, "TLA_" + e) : wheelVal;
                double step = quick ? 2.5 : 1;
                if (d > 0) to = from < -0.5 ? 0 : from < 24.8 ? Math.Min(25, OnGrid(from, step, 1)) : from < 34.8 ? 35 : 45;
                else to = from > 35.2 ? 35 : from > 25.2 ? 25 : from > 0.2 ? Math.Max(0, OnGrid(from, step, -1)) : from;
                if (Math.Abs(to - from) < 0.2) return false;
                if (fresh)
                {
                    revOn = Val(v, "TLA_1") < -0.5 || Val(v, "TLA_2") < -0.5;
                    thr = ThrottleMap.Load("flybywire-aircraft-a320-neo", 2);
                }
                cmdNum = double.NaN;
                Thrust(syncOn ? 0 : e, to);
                if (to == 0 || to == 25 || to == 35) wheelStop = d;
                break;
            }
            case Ctl.TrimL:
                from = fresh ? Val(v, "TRIM_SCALE") : wheelVal;
                to = Clamp(OnGrid(from, quick ? 0.5 : 0.1, -d), TRIM_DN, TRIM_UP);
                if (Math.Abs(to - from) < 0.01) return false;
                {
                    // kept on until the A32NX's wheel is there: it does 12 percent a second at most, and slows down
                    // over the last 4.5 (by a third of a second for each factor e)
                    double pct = TrimPercent(to), way = Math.Abs(pct - TrimPercent(Val(v, "TRIM_SCALE")));
                    PitchTrim(pct);
                    Sim.AppKeep("AXIS_ELEV_TRIM_SET", TrimAxis(pct), 0, (int)(1500 + way * 100));
                }
                break;
            case Ctl.RudKnob:
                rudWheel = d;
                rudWheelEnd = Sim.AppPulse(d < 0 ? "RUDDER_TRIM_LEFT" : "RUDDER_TRIM_RIGHT", RUD_NOTCH);
                to = 0;
                break;
            case Ctl.ModeKnob: case Ctl.TcasTraffic:
                from = Math.Round(fresh ? Val(v, c == Ctl.ModeKnob ? "ENG_MODE" : "TCAS_TFC") : wheelVal);
                to = Clamp(from + d, 0, c == Ctl.ModeKnob ? 2 : TfcAngles.Length - 1);
                if (to == from) return false;
                if (c == Ctl.ModeKnob) EngMode((int)to); else Sim.AppSend(Sim.TcasTfcVar, to);
                break;
            case Ctl.Flaps:
                from = Clamp(Math.Round(fresh ? Val(v, "FLAPS_HANDLE") : wheelVal), 0, 4);
                to = Clamp(from - d, 0, 4);
                if (to == from) return false;
                Sim.AppSend(d > 0 ? "FLAPS_DECR" : "FLAPS_INCR", 0);
                break;
            case Ctl.SpeedBrake:
            {
                double h = Clamp(Val(v, "SPLR_HANDLE"), 0, 1);
                from = !fresh ? wheelVal : Val(v, "SPLR_ARMED") > 0.5 && h < 0.05 ? SB_ARMED : h < 0.02 ? 0 : h;
                to = Clamp(OnGrid(from, 0.25, -d), SB_ARMED, 1);
                if (to == from) return false;
                if (to < 0) { Sim.AppSend("SPOILERS_ARM_ON", 0); Sim.AppSend("SPOILERS_SET", 0); }
                else if (from < 0) Sim.AppSend("SPOILERS_ARM_OFF", 0);
                else Sim.AppSend("SPOILERS_SET", to * 16384);
                if (to == 0) wheelStop = d;
                break;
            }
            default: return Tune(p.X < RAD_STBY_X, d, quick, v);
        }
        wheelVal = to;
        Sim.AppTrace("wheel " + c + " " + (d > 0 ? "up" : "down") + (quick ? " quick" : "") + " to " + to.ToString("0.##", CultureInfo.InvariantCulture));
        return true;
    }

    // the next multiple of step above (d 1) or below (-1) x; one that x all but stands on is the one it leaves
    static double OnGrid(double x, double step, int d)
    {
        return (d > 0 ? Math.Floor(x / step + 0.1) + 1 : Math.Ceiling(x / step - 0.1) - 1) * step;
    }

    // a notch on the RMP's STBY/CRS window: on its left half (MHz) or right half
    static bool Tune(bool left, int d, bool quick, Dictionary<string, object> v)
    {
        int kind = (int)Math.Round(Val(v, "RMP_KIND"));
        bool crs = (kind == 1 || kind == 2) && Val(v, "RMP_CRS") > 0.5;
        string shows = kind + (crs ? "C" : "");
        if (shows != wheelShows) { wheelShows = shows; wheelVal = double.NaN; }
        object o;
        string text = v != null && v.TryGetValue("RMP_STBY_TEXT", out o) ? o as string : null;
        // the course in degrees, else the frequency in kHz; none yet (DATA) starts at the bottom of the band
        double now = wheelVal;
        bool none = double.IsNaN(now) && !double.TryParse(crs && text != null ? text.Replace("C-", "") : text, NumberStyles.Float, CultureInfo.InvariantCulture, out now);
        if (crs)
        {
            if (none) return false;
            wheelVal = ((Math.Round(now) + d * (quick ? 10 : 1)) % 360 + 360) % 360;
            Sim.AppRmp("CRS", wheelVal);
            return true;
        }
        if (kind == 5) now = none ? 190 : Clamp(now + d * (left ? 10 : 1), 190, 1750);
        else
        {
            int lo = kind == 0 ? 118 : 108, hi = kind == 0 ? 136 : kind == 1 ? 117 : 111;
            int khz = none ? lo * 1000 : (int)Math.Round(double.IsNaN(wheelVal) ? now * 1000 : now), mhz = khz / 1000, part = khz % 1000;
            if (none) { }
            else if (left) mhz = lo + (mhz - lo + d + (hi - lo + 1)) % (hi - lo + 1);
            else if (kind != 0 || quick) part = ((int)Math.Round(OnGrid(part, kind != 0 ? 50 : 25, d)) + 1000) % 1000;
            else
            {
                // the 25 kHz and 8.33 kHz channels' names: every 5 kHz but x20, x45, x70 and x95
                part = (int)Math.Round(part / 5.0) * 5;
                do part = (part + 5 * d + 1000) % 1000; while (part % 25 == 20);
            }
            now = mhz * 1000 + part;
        }
        if (now == wheelVal) return false;
        wheelVal = now;
        Sim.AppRmp("STBY", now * 1000);
        return true;
    }

    static int PanelOf(Ctl c)
    {
        if (c <= Ctl.Master2) return 0;
        if (c <= Ctl.Flaps) return 1;
        return 2;
    }

    // ---- thrust levers
    // the lever angle for a handle at y, held at the detents near it; below IDLE only while the other lever
    // (when one is moved) is at IDLE too, since reverse engages on both
    static double LeverTla(float y, int e)
    {
        double t = y <= THR_Y0 ? (THR_Y0 - y) / THR_K : (y - THR_Y0) / (THR_REV_Y - THR_Y0) * THR_REV_TLA;
        t = Clamp(t, THR_REV_TLA, 45);
        foreach (double d in new double[] { THR_REV_TLA, -6, 0, 25, 35, 45 }) if (Math.Abs(t - d) < 1.6) { t = d; break; }
        if (t < 0)
        {
            bool otherIdle = e == 0 || Math.Abs(Val(startValues, e == 1 ? "TLA_2" : "TLA_1")) < 1;
            if (!otherIdle) t = 0;
        }
        return t;
    }

    // e: 1, 2 or 0 for both
    static void Thrust(int e, double tla)
    {
        if (!double.IsNaN(cmdNum) && Math.Abs(tla - cmdNum) < 0.05) return;
        cmdNum = tla;
        if (!thr.ReverseOnAxis)
        {
            bool wantRev = tla < -0.25;
            if (wantRev && !revOn)
            {
                Sim.AppSend("THROTTLE_REVERSE_THRUST_HOLD", 1);
                revOn = true;
                if (e != 0) Sim.AppSend(e == 1 ? "THROTTLE2_AXIS_SET_EX1" : "THROTTLE1_AXIS_SET_EX1", -16384);   // the other lever stays at IDLE
            }
            else if (!wantRev && revOn)
            {
                Sim.AppSend("THROTTLE_REVERSE_THRUST_HOLD", 0);   // FBW puts both axes back to IDLE
                revOn = false;
            }
            if (wantRev) { SendAxis(e, -tla / 10 - 1, 0); return; }   // reverse: TLA = -10 (axis + 1)
        }
        if (!thr.TogaOnAxis && tla > 35)
        {
            if (tla >= 40) { if (e != 2) Sim.AppSend("THROTTLE1_FULL", 0); if (e != 1) Sim.AppSend("THROTTLE2_FULL", 0); return; }
            tla = 35;
        }
        SendAxis(e, double.NaN, tla);
    }

    static void SendAxis(int e, double axis, double tla)
    {
        for (int k = 1; k <= 2; k++)
        {
            if (e != 0 && e != k) continue;
            double a = double.IsNaN(axis) ? thr.ToAxis(k, tla) : axis;
            Sim.AppSend(k == 1 ? "THROTTLE1_AXIS_SET_EX1" : "THROTTLE2_AXIS_SET_EX1", Math.Round(Clamp(a, -1, 1) * 16384));
        }
    }

    // ---- pitch trim: the wheel percentage whose scale reading is deg (TrimScale rises with the percentage)
    static double TrimPercent(double deg)
    {
        double lo = 0, hi = 100;
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (Sim.TrimScale(mid) < deg) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }
}

// FBW's throttle configuration (the EFB writes it to ThrottleConfiguration.ini in the package's work folder):
// for each lever the axis ranges (-1 .. 1) held at REVERSE, REVERSE IDLE, IDLE, CLB, FLX/MCT and TOGA, and whether
// reverse and TOGA are on the axis. Without the file, FBW's defaults.
class ThrottleMap
{
    public bool ReverseOnAxis, TogaOnAxis = true;
    // per lever: low / high of REV, REV IDLE, IDLE, CLB, FLX, TOGA
    readonly double[][] det = new double[5][];
    static readonly string[] Names = { "reverse", "reverse_idle", "idle", "climb", "flex_mct", "toga" };
    static readonly double[] Tla = { -20, -6, 0, 25, 35, 45 };
    static readonly double[] Defaults = { -1, -0.95, -0.85, -0.75, -0.55, -0.45, -0.05, 0.05, 0.45, 0.55, 0.95, 1 };

    // package: the aircraft's; levers: how many it has
    public static ThrottleMap Load(string package, int levers)
    {
        ThrottleMap m = new ThrottleMap();
        for (int k = 1; k <= levers; k++) m.det[k] = (double[])Defaults.Clone();
        string[] files = {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft Flight Simulator\Packages", package, @"work\ThrottleConfiguration.ini"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\Microsoft.FlightSimulator_8wekyb3d8bbwe\LocalState\packages", package, @"work\ThrottleConfiguration.ini") };
        foreach (string f in files)
        {
            if (!File.Exists(f)) continue;
            try
            {
                string section = "";
                foreach (string raw in File.ReadAllLines(f))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("[")) { section = line.Trim('[', ']'); continue; }
                    string[] kv = line.Split(new[] { '=' }, 2);
                    if (kv.Length < 2) continue;
                    string key = kv[0].Trim(), val = kv[1].Trim();
                    if (section == "throttle_common")
                    {
                        if (key == "reverse_on_axis") m.ReverseOnAxis = val == "true" || val == "1";
                        else if (key == "toga_on_axis") m.TogaOnAxis = val == "true" || val == "1";
                    }
                    else if (section.StartsWith("throttle_axis_"))
                    {
                        int k;
                        if (!int.TryParse(section.Substring(14), out k) || k < 1 || k > levers) continue;
                        for (int i = 0; i < Names.Length; i++)
                        {
                            double d;
                            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) continue;
                            if (key == Names[i] + "_low") m.det[k][2 * i] = d;
                            else if (key == Names[i] + "_high") m.det[k][2 * i + 1] = d;
                        }
                    }
                }
            }
            catch (Exception) { }
            break;
        }
        return m;
    }

    // the axis value that gives lever angle tla on lever k: the middle of a detent's range for a detent, else along
    // the straight line between the neighbouring detents (FBW interpolates its table linearly)
    public double ToAxis(int k, double tla)
    {
        List<double[]> pts = new List<double[]>();
        for (int i = ReverseOnAxis ? 0 : 2; i < (TogaOnAxis ? 6 : 5); i++)
        {
            pts.Add(new[] { det[k][2 * i], Tla[i] });
            pts.Add(new[] { det[k][2 * i + 1], Tla[i] });
        }
        for (int i = 0; i < pts.Count; i += 2) if (Math.Abs(pts[i][1] - tla) < 0.01) return (pts[i][0] + pts[i + 1][0]) / 2;
        if (tla <= pts[0][1]) return pts[0][0];
        for (int i = 1; i < pts.Count; i++)
        {
            double[] a = pts[i - 1], b = pts[i];
            if (tla < b[1]) return b[1] - a[1] < 1e-9 ? b[0] : a[0] + (tla - a[1]) / (b[1] - a[1]) * (b[0] - a[0]);
        }
        return pts[pts.Count - 1][0];
    }
}

// ======================================================================================= overhead
// The overhead strip beside the column in the Four layout, W x H: the EXT LT switches, and SEAT BELTS and NO
// PORTABLE ELEC DEVICE of INT LT, two to a row, at the top; the ECAM control panel's keys under them (see Keys),
// down to the bottom.
// A switch shows the position the sim reports (value SW_<key>: the index of the position from the top, see
// Sim.SwitchPos) or, for a moment after it is moved, the position asked for. It is dragged up or down like the
// column's levers, a position every POS_STEP; the mouse wheel over it moves it one position. Sim.AppSwitch sends
// the move the way the cockpit's own switch makes it. The grip over the EXT LT box's top-left screw moves the
// whole strip (PanelForm). The strip's art (A320Art.OverheadAll) is drawn from the same table.
// The panel boxes are BOX_W wide, as far from the column beside them as the column's panels are from each
// other; PanelForm.BoxX puts them in the strip. Everything here is in the boxes' units (x from their left edge).
static class Overhead
{
    public const float W = 200, H = 1080, BOX_W = 194;
    public enum Kind { Ball, Paddle, Land }   // the lever, as on the panel

    // a switch: its cell's centre x, its lever's pivot (X, Y), title (lines split by '|'), positions top to bottom
    public sealed class Sw
    {
        public readonly string Key, Title;
        public readonly Kind Kind;
        public readonly float Cx, X, Y;
        public readonly string[] Pos;
        public Sw(string key, string title, Kind kind, float cx, float rowTop, params string[] pos)
        {
            Key = key; Title = title; Kind = kind; Cx = cx; Pos = pos;
            X = kind == Kind.Land ? cx : cx - LEVER_DX;
            Y = rowTop + LEVER_DY;
        }
    }

    // The switches' two panel boxes (EXT LT, INT LT) down to y 654; two columns of cells CELL_W wide centred on C0 / C1, rows
    // ROW_H high. The switches are drawn at S (0.8) of their first size. The pivot sits left of the cell's centre
    // so the position names fit on its right, POS_DY apart; the two LAND switches sit in their cells' centres
    // with the names once between them, as on the panel.
    public const float S = 0.8f;
    public const float HEAD = 34, ROW_H = 110, FOOT = 10;   // a box title, a row, the room under the last row
    public const float EXT_Y = 8, EXT_H = HEAD + 4 * ROW_H + FOOT, INT_Y = EXT_Y + EXT_H + 8, INT_H = HEAD + ROW_H + FOOT;
    public const float C0 = BOX_W / 4, C1 = BOX_W * 3 / 4, CELL_W = BOX_W / 2;
    public const float LEVER_DX = 16, LEVER_DY = 66, BEZEL_R = 15.5f, POS_DY = 19, LEVER_W = 60 * S, LEVER_H = 100 * S;
    public const float POS_STEP = 24;   // dragged this far, a switch moves one position
    const float R1 = EXT_Y + HEAD, R2 = R1 + ROW_H, R3 = R2 + ROW_H, R4 = R3 + ROW_H, R5 = INT_Y + HEAD;
    public static readonly Sw[] Switches = {
        new Sw("STROBE", "STROBE", Kind.Paddle, C0, R1, "ON", "AUTO", "OFF"),
        new Sw("BEACON", "BEACON", Kind.Paddle, C1, R1, "ON", "OFF"),
        new Sw("WING", "WING", Kind.Ball, C0, R2, "ON", "OFF"),
        new Sw("NAV_LOGO", "NAV & LOGO", Kind.Paddle, C1, R2, "2", "1", "OFF"),
        new Sw("RWY_TURNOFF", "RWY TURN OFF", Kind.Ball, C0, R3, "ON", "OFF"),
        new Sw("NOSE", "NOSE", Kind.Ball, C1, R3, "T.O", "TAXI", "OFF"),
        new Sw("LAND_L", "LAND L", Kind.Land, C0, R4, "ON", "OFF", "RETRACT"),
        new Sw("LAND_R", "LAND R", Kind.Land, C1, R4, "ON", "OFF", "RETRACT"),
        new Sw("SEAT_BELTS", "SEAT BELTS", Kind.Ball, C0, R5, "ON", "OFF"),
        new Sw("NO_PED", "NO PORTABLE|ELEC DEVICE", Kind.Ball, C1, R5, "ON", "AUTO", "OFF"),
    };
    static readonly Color Cyan = Color.FromArgb(0x20, 0xCE, 0xFF);

    // the lever image of a switch in position pos (a two-position switch uses the top and bottom images)
    public static string LeverImage(Kind k, int pos) { return "ovhd_" + k.ToString().ToLowerInvariant() + "_" + pos; }

    // y of position i's name, beside the pivot
    public static float PosY(Sw s, int i) { return s.Y + (s.Pos.Length == 2 ? (i == 0 ? -1 : 1) : i - 1) * POS_DY; }

    static readonly int[] pending = NewPending(), pendingAt = new int[Switches.Length];
    static int[] NewPending() { int[] a = new int[Switches.Length]; for (int i = 0; i < a.Length; i++) a[i] = -1; return a; }

    // something drawn waits on a timeout (a switch on the position asked for, the EMER CANC guard lifted): the strip
    // is repainted each frame until it is over
    public static bool Waiting { get { return CoverOpen || Array.Exists(pending, p => p >= 0); } }

    // the position shown: the sim's, or for up to 1.5 s after a move the one asked for (the sim takes a frame or two)
    static int Shown(int i, double sim)
    {
        int n = Switches[i].Pos.Length;
        int p = double.IsNaN(sim) ? 0 : Math.Max(0, Math.Min(n - 1, (int)Math.Round(sim)));
        if (pending[i] >= 0)
        {
            if (p == pending[i] || unchecked(Environment.TickCount - pendingAt[i]) > 1500) pending[i] = -1;
            else return pending[i];
        }
        return p;
    }

    static double Num(Dictionary<string, object> v, string key)
    {
        object o;
        if (v == null || !v.TryGetValue(key, out o) || !(o is double)) return double.NaN;
        return (double)o;
    }

    // the switch whose cell holds point l (strip units), -1 if none
    public static int At(PointF l)
    {
        for (int i = 0; i < Switches.Length; i++)
        {
            Sw s = Switches[i];
            if (Math.Abs(l.X - s.Cx) <= CELL_W / 2 && l.Y >= s.Y - 40 && l.Y <= s.Y + 40) return i;
        }
        return -1;
    }

    // ---- dragging a switch: grabbed at its position then, it goes a position up or down every POS_STEP the
    // pointer moves, each move sent as it is made (as the column's flaps lever)
    static int active = -1, with = -1, startPos, cmdPos;
    static float grabY;

    // left button down at l: true when it grabbed a switch or holds a key down
    public static bool BeginControl(PointF l, Dictionary<string, object> v)
    {
        int i = At(l), ki = i < 0 ? KeyAt(l) : -1;
        Sim.AppTrace("down overhead at " + l.X + "," + l.Y + ": " + (i >= 0 ? Switches[i].Key : ki >= 0 ? Keys[ki].Id : "none"));
        if (ki >= 0) return PressKey(ki, l);
        if (i < 0) return false;
        Grab(i, -1, l.Y, v);
        return true;
    }

    // switch i grabbed at y (strip units); also: another that moves with it, -1 for none (the A320v2's one LAND switch)
    internal static void Grab(int i, int also, float y, Dictionary<string, object> v)
    {
        active = i;
        with = also;
        grabY = y;
        startPos = cmdPos = Shown(i, Num(v, "SW_" + Switches[i].Key));
    }

    public static void DragControl(PointF l)
    {
        if (active < 0) return;
        int to = Math.Max(0, Math.Min(Switches[active].Pos.Length - 1, startPos + (int)Math.Round((l.Y - grabY) / POS_STEP)));
        if (to != cmdPos) { Move(active, with, cmdPos, to); cmdPos = to; }
    }

    public static void EndControl() { active = -1; ReleaseKey(); }

    public static void Wheel(PointF l, bool up, Dictionary<string, object> v)
    {
        int i = At(l);
        if (i >= 0 && i != active) Step(i, -1, up, v);
    }

    // switch i a position up or down, and also with it (Grab)
    internal static void Step(int i, int also, bool up, Dictionary<string, object> v)
    {
        Sw s = Switches[i];
        int from = Shown(i, Num(v, "SW_" + s.Key)), to = Math.Max(0, Math.Min(s.Pos.Length - 1, from + (up ? -1 : 1)));
        if (to != from) Move(i, also, from, to);
    }

    static void Move(int i, int also, int from, int to)
    {
        if (also >= 0) Move(also, -1, from, to);
        Sw s = Switches[i];
        pending[i] = to;
        pendingAt[i] = Environment.TickCount;
        Sim.AppTrace("overhead " + s.Key + " " + s.Pos[from] + " -> " + s.Pos[to]);
        Sim.AppSwitch(s.Key, from, to);
    }

    // ---- the grip that moves the strip: the column panels' grip, over the EXT LT box's top-left screw
    public const float GRIP_X = 5, GRIP_Y = EXT_Y + 4;
    public static bool GripLit;
    public static bool OnGrip(PointF l)
    {
        return l.X >= GRIP_X - 2 && l.X <= GRIP_X + A320Art.GRIP_W + 2 && l.Y >= GRIP_Y - 2 && l.Y <= GRIP_Y + A320Art.GRIP_H + 2;
    }

    // ---- the ECAM control panel's keys (ECP box, under INT LT): T.O CONFIG and EMER CANC (under its guard) over the
    // system page keys, three to a row in the panel's order (its two rows of six split in two). A key is pressed
    // while the button is down (Sim.AppEcp); a page key's three bars light as the panel lights them. EMER CANC's
    // guard is lifted by a click (and put down by a click on it when up, or 5 s after its key was last used); the
    // key can be pressed only when it is up.
    public sealed class Key
    {
        public readonly string Id, Label, Light;   // Label: lines split by '|'; Light: the panel's name for its light (ECP_<Light>)
        public readonly float X, Y;                // centre
        public Key(string id, string label, string light, float x, float y) { Id = id; Label = label; Light = light; X = x; Y = y; }
    }
    // The ECAM box takes the rest of the strip, down to the same 8 px margin as at the top; its four rows of page
    // keys are spread from SYS_TOP down to ECP_FOOT above its bottom (clear of the screws).
    public const float ECP_Y = INT_Y + INT_H + 8, ECP_H = H - 8 - ECP_Y, KEY_W = 54, KEY_H = 50, KEY_TOP = ECP_Y + HEAD + 18,
        SYS_TOP = KEY_TOP + KEY_H + 28, ECP_FOOT = 26, KEY_ROW = (ECP_Y + ECP_H - ECP_FOOT - KEY_H - SYS_TOP) / 3;
    const float KM = 8, KC = (BOX_W - 2 * KM) / 3, K0 = KM + KC / 2, K1 = K0 + KC, K2 = K1 + KC;
    const float Y0 = KEY_TOP + KEY_H / 2, Y1 = SYS_TOP + KEY_H / 2, Y2 = Y1 + KEY_ROW, Y3 = Y2 + KEY_ROW, Y4 = Y3 + KEY_ROW;
    public const float BAR_W = 30, BAR_Y = 8, BAR_GAP = 3.5f, BAR_T = 2, COVER_UP = 17;   // a key's bars (from its top); the lifted guard
    public static readonly Key[] Keys = {
        new Key("TO_CONFIG", "T.O|CONFIG", null, C0, Y0), new Key("EMER_CANC", "EMER|CANC", null, C1, Y0),
        new Key("ENG", "ENG", "ENG", K0, Y1), new Key("BLEED", "BLEED", "BLEED", K1, Y1), new Key("PRESS", "PRESS", "PRESS", K2, Y1),
        new Key("ELEC", "ELEC", "ELEC", K0, Y2), new Key("HYD", "HYD", "HYD", K1, Y2), new Key("FUEL", "FUEL", "FUEL", K2, Y2),
        new Key("APU", "APU", "APU", K0, Y3), new Key("COND", "COND", "COND", K1, Y3), new Key("DOOR", "DOOR", "DOOR", K2, Y3),
        new Key("WHEEL", "WHEEL", "BRAKES", K0, Y4), new Key("FCTL", "F CTL", "FLT_CTL", K1, Y4), new Key("ALL", "ALL", null, K2, Y4),
    };
    static readonly Color Lit = Color.FromArgb(255, 226, 170);
    static int keyDown = -1, coverAt;
    public static bool CoverOpen;
    static bool IsEmer(int i) { return Keys[i].Id == "EMER_CANC"; }

    // the key under point l (strip units), -1 if none; EMER CANC's reaches up over its lifted guard
    public static int KeyAt(PointF l)
    {
        for (int i = 0; i < Keys.Length; i++)
        {
            Key k = Keys[i];
            float top = k.Y - KEY_H / 2 - (IsEmer(i) && CoverOpen ? COVER_UP + 1 : 0);
            if (Math.Abs(l.X - k.X) <= KEY_W / 2 + 2 && l.Y >= top - 2 && l.Y <= k.Y + KEY_H / 2 + 2) return i;
        }
        return -1;
    }

    // how the pointer looks over l: a switch moves up and down, a key is pushed; null elsewhere
    public static Cursor CursorAt(PointF l)
    {
        if (At(l) >= 0) return Cursors.SizeNS;
        if (KeyAt(l) >= 0) return Cursors.Hand;
        return null;
    }

    // a click on a key: true when it is held down (EndControl lets it go); EMER CANC's guard is lifted or put
    // down instead, unless it is up and the key itself was clicked
    static bool PressKey(int i, PointF l)
    {
        Key k = Keys[i];
        if (IsEmer(i) && (!CoverOpen || l.Y < k.Y - KEY_H / 2))
        {
            CoverOpen = !CoverOpen;
            coverAt = Environment.TickCount;
            Sim.AppTrace("EMER CANC guard " + (CoverOpen ? "lifted" : "put down"));
            return false;
        }
        keyDown = i;
        coverAt = Environment.TickCount;
        Sim.AppTrace("ECP " + k.Id + " pressed");
        Sim.AppEcp(k.Id, true);
        return true;
    }

    static void ReleaseKey()
    {
        if (keyDown < 0) return;
        Sim.AppTrace("ECP " + Keys[keyDown].Id + " let go");
        Sim.AppEcp(Keys[keyDown].Id, false);
        coverAt = Environment.TickCount;
        keyDown = -1;
    }

    // the carried strip's outline, the boxes at boxX in it
    public static void DrawLifted(Painter p, float boxX) { p.Frame(3 - boxX, 3, W - 6, H - 6, 11, Cyan, 3, false); }
    public static readonly Color Back = Color.FromArgb(20, 23, 28);   // round the boxes, as the column's

    internal static void DrawLever(Painter p, int i)
    {
        Sw s = Switches[i];
        int pos = Shown(i, p.N("SW_" + s.Key));
        if (s.Pos.Length == 2 && pos == 1) pos = 2;
        p.Img(LeverImage(s.Kind, pos), s.X - LEVER_W / 2, s.Y - LEVER_H / 2, LEVER_W, LEVER_H);
    }

    // the levers, the keys and the grip; the rest is ovhd_base, in the window's background
    public static void Draw(Painter p)
    {
        for (int i = 0; i < Switches.Length; i++) DrawLever(p, i);
        if (CoverOpen && keyDown < 0 && unchecked(Environment.TickCount - coverAt) > 5000) CoverOpen = false;
        for (int i = 0; i < Keys.Length; i++)
        {
            Key k = Keys[i];
            bool dn = i == keyDown;
            float x = k.X - KEY_W / 2, y = k.Y - KEY_H / 2, d = dn ? 1 : 0;
            p.Img(KeyImage(k, dn), x, y, KEY_W, KEY_H);
            if (k.Light != null && p.N("ECP_" + k.Light) > 0)
                for (int b = 0; b < 3; b++) p.Rect(k.X - BAR_W / 2, y + BAR_Y + b * BAR_GAP + d, BAR_W, BAR_T, Lit);
            if (IsEmer(i))
            {
                if (CoverOpen) p.Img("ecp_cover_up", x - 3, y - COVER_UP - 1, KEY_W + 6, COVER_UP);
                else p.Img("ecp_cover", x - 3, y - 3, KEY_W + 6, KEY_H + 6);
            }
        }
        p.Img(GripLit ? "panel_grip_on" : "panel_grip", GRIP_X, GRIP_Y, A320Art.GRIP_W, A320Art.GRIP_H);
    }
    public static string KeyImage(Key k, bool down) { return "ecp_" + k.Id.ToLowerInvariant() + (down ? "_dn" : ""); }
}

// ================================================================================ pop-out windows
// The sim's pop-out windows: top-level "AceApp" windows of FlightSimulator.exe owned by its main window
// (their titles vary: "WASMINSTRUMENT", "A32NX_PFD_1", or a name given by the user). A new one whose title
// names a display (PFD / ND / EWD / SD) goes to that slot by itself; any other is snapped into the free slot
// it is dropped onto. Snapped: its frame is taken off, it is sized to the slot and then follows the panel
// when that moves or is resized. Dragging a snapped one far enough pulls it out (DragOut): it gets its frame
// and size back and follows the pointer; dropped on a free slot it is snapped there, elsewhere it stays
// loose; dropped on a slot that holds another display it goes back where it came from (a slot holds one
// display). "Release" gives all the frames back; a released window is left alone until it is moved again. The
// panel releases them all when it closes; when it closes to go back to the aircraft picker it also hands its
// slots on, and the next panel snaps those windows into the same slots again.
// A snapped one whose slot the panel's layout does not show is minimized, and restored into its slot when
// the slot is shown again.
// The windows stay in the sim's process (no re-parenting), only their style, position and z-order change.

class Popups
{
    readonly PanelWindow form;
    readonly IntPtr[] slot = new IntPtr[4];
    readonly Dictionary<IntPtr, long> savedStyle = new Dictionary<IntPtr, long>();
    readonly Dictionary<IntPtr, Native.RECT> released = new Dictionary<IntPtr, Native.RECT>();
    readonly Dictionary<uint, bool> simPid = new Dictionary<uint, bool>();
    readonly Dictionary<IntPtr, Size> looseSize = new Dictionary<IntPtr, Size>();   // window size before snapping
    readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();       // placed by title only the first time
    readonly HashSet<IntPtr> floating = new HashSet<IntPtr>();   // loose ones we keep above the full-screen panel
    readonly Dictionary<IntPtr, Rectangle> lastGood = new Dictionary<IntPtr, Rectangle>(); // loose, last place not on a taken slot
    readonly Dictionary<IntPtr, int> pulledFrom = new Dictionary<IntPtr, int>();         // pulled out of this slot, not yet set down
    // While the sim is not the active program it puts the frame we take off a pop-out straight back, each time a frame
    // larger: taking it off again and again only flickers. A pop-out that happened to waits (framed) with its frame on
    // until the sim is active, which the panel sees to if it is the active one itself; the frame then stays off.
    sealed class Wait { public int Tries, AskedAt; public bool Asked; public Rectangle On; }
    readonly Dictionary<IntPtr, int> strippedAt = new Dictionary<IntPtr, int>();         // TickCount when we last took the frame off
    readonly Dictionary<IntPtr, Wait> framed = new Dictionary<IntPtr, Wait>();
    const int MaxTries = 3;              // then the frame is left on until the slot moves
    readonly DragOut drag;
    IntPtr carried = IntPtr.Zero;                                // pulled out, following the pointer
    // A panel closed to go back to the aircraft picker hands its slots on (HandOver): the next panel snaps those
    // pop-outs into the same slots again as soon as it is shown (handedOn, taken by it).
    // Only a panel of the same aircraft (Displays) takes them: another one's slots are for other displays.
    static IntPtr[] handover;
    static string handoverFrom;
    IntPtr[] handedOn;

    public Popups(PanelWindow form)
    {
        this.form = form;
        if (handoverFrom == form.Displays) handedOn = handover;
        handover = null;
        drag = new DragOut(this, form);
        Timer t = new Timer();
        t.Interval = 250;
        t.Tick += delegate { Tick(); };
        t.Start();
    }

    void Tick()
    {
        // forget pop-outs the sim closed
        for (int i = 0; i < 4; i++)
            if (slot[i] != IntPtr.Zero && (!Native.IsWindow(slot[i]) || !Native.IsWindowVisible(slot[i])))
            {
                savedStyle.Remove(slot[i]);
                slot[i] = IntPtr.Zero;
            }
        seen.RemoveWhere(delegate (IntPtr h) { return !Native.IsWindow(h); });
        floating.RemoveWhere(delegate (IntPtr h) { return !Native.IsWindow(h); });
        Prune(lastGood); Prune(pulledFrom); Prune(looseSize); Prune(released); Prune(savedStyle);
        Prune(strippedAt); Prune(framed);
        if (!form.IsShown) return;
        if (handedOn != null)
        {
            for (int i = 0; i < 4; i++)
            {
                IntPtr h = handedOn[i];
                if (h != IntPtr.Zero && slot[i] == IntPtr.Zero && Array.IndexOf(slot, h) < 0 && Native.IsWindow(h) && IsSimPopup(h))
                {
                    Sim.AppTrace("pop-out handed on into slot " + i);
                    Snap(h, i);
                }
            }
            handedOn = null;
        }
        Publish();
        if (form.FullScreen && TaskbarOver()) form.AboveTaskbar();
        else if (PanelOverPopup()) Raise();
        List<IntPtr> all = Find();
        KeepLooseVisible(all);
        // nothing is decided while a mouse button is held (a pop-out being dragged)
        if ((Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0) return;
        List<IntPtr> free = new List<IntPtr>();
        foreach (IntPtr h in all)
        {
            int at = Array.IndexOf(slot, h);
            if (at >= 0) { Place(h, at, false); continue; }
            if (Native.IsIconic(h)) continue;
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) continue;
            Native.RECT was;
            if (released.TryGetValue(h, out was))
            {
                if (Same(was, r)) continue;      // released and not moved since
                released.Remove(h);
            }
            free.Add(h);
        }
        // first new ones whose title names their display, then by where they were dropped
        foreach (IntPtr h in free)
        {
            if (seen.Contains(h)) continue;
            int i = form.SlotFor(TitleOf(h));
            if (i >= 0 && slot[i] == IntPtr.Zero) Snap(h, i);
        }
        foreach (IntPtr h in free) seen.Add(h);
        foreach (IntPtr h in free)
        {
            if (Array.IndexOf(slot, h) >= 0) continue;
            Native.RECT r;
            Native.GetWindowRect(h, out r);
            Point c = new Point((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
            for (int i = 0; i < 4; i++)
                if (slot[i] == IntPtr.Zero && form.SlotScreenRect(i).Contains(c)) { Snap(h, i); break; }
        }
        // one display per slot: a loose one left on a slot that holds another display would cover it
        foreach (IntPtr h in all)
        {
            if (Array.IndexOf(slot, h) >= 0 || Native.IsIconic(h)) continue;
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) continue;
            Rectangle rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (!OnTakenSlot(rect))
            {
                lastGood[h] = rect;
                pulledFrom.Remove(h);
                continue;
            }
            // pulled out of a slot that is still free: back into it; else to where it lay before; else off the panel
            int from;
            Rectangle back;
            if (pulledFrom.TryGetValue(h, out from) && slot[from] == IntPtr.Zero) Snap(h, from);
            else if (lastGood.TryGetValue(h, out back) && !OnTakenSlot(back)) MoveTo(h, back.Location);
            else MoveOff(h, rect.Size);
        }
        Publish();
    }

    // is the window's centre on a slot that holds a display?
    bool OnTakenSlot(Rectangle r)
    {
        Point c = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
        for (int i = 0; i < 4; i++) if (slot[i] != IntPtr.Zero && form.SlotScreenRect(i).Contains(c)) return true;
        return false;
    }

    static void MoveTo(IntPtr h, Point p)
    {
        Native.SetWindowPos(h, IntPtr.Zero, p.X, p.Y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }

    // to the middle of a screen the panel is not on (the primary one first); left alone if there is none
    void MoveOff(IntPtr h, Size z)
    {
        List<Screen> screens = new List<Screen>(Screen.AllScreens);
        screens.Sort(delegate (Screen a, Screen b) { return (b.Primary ? 1 : 0) - (a.Primary ? 1 : 0); });
        foreach (Screen sc in screens)
        {
            if (sc.Bounds.IntersectsWith(form.Bounds)) continue;
            Rectangle w = sc.WorkingArea;
            MoveTo(h, new Point(w.Left + Math.Max(0, (w.Width - z.Width) / 2), w.Top + Math.Max(0, (w.Height - z.Height) / 2)));
            return;
        }
    }

    static void Prune<T>(Dictionary<IntPtr, T> d)
    {
        List<IntPtr> gone = new List<IntPtr>();
        foreach (IntPtr h in d.Keys) if (!Native.IsWindow(h)) gone.Add(h);
        foreach (IntPtr h in gone) d.Remove(h);
    }

    // In full screen the panel stays on top: a loose pop-out over it (being dragged to a slot, or left there)
    // is kept above it too, and let go again once it is off the panel. Also while it is being dragged.
    void KeepLooseVisible(List<IntPtr> all)
    {
        Rectangle panel = form.Bounds;
        foreach (IntPtr h in all)
        {
            if (Array.IndexOf(slot, h) >= 0) continue;
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) continue;
            bool over = form.FullScreen && !Native.IsIconic(h) && panel.IntersectsWith(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            bool pinned = (Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOPMOST) != 0;
            if (over && !pinned)
            {
                floating.Add(h);
                Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_ASYNCWINDOWPOS);
            }
            else if (!over && floating.Remove(h)) Unpin(h);
        }
    }

    // where the snapped pop-outs are, for the mouse hook's thread
    void Publish()
    {
        DragOut.Slots s = new DragOut.Slots();
        for (int i = 0; i < 4; i++)
            if (slot[i] != IntPtr.Zero && form.SlotShown(i)) { s.Win[i] = slot[i]; s.Rect[i] = form.SlotScreenRect(i); }
        drag.Current = s;
    }

    // ---- pulling a snapped pop-out out (called on the UI thread by DragOut)
    // the press was on pop-out h in slot i and the pointer has gone far enough: frame and size back, under the pointer
    public void PullOut(IntPtr h, int i, Point down, Point p, PointF grip)
    {
        if (slot[i] != h || !Native.IsWindow(h)) return;
        // only if it was really the pop-out that was pressed (not a window lying over it)
        if (Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = down.X, Y = down.Y }), Native.GA_ROOT) != h) return;
        slot[i] = IntPtr.Zero;
        long style;
        if (!savedStyle.TryGetValue(h, out style)) style = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64() | Native.FRAME;
        savedStyle.Remove(h);
        strippedAt.Remove(h); framed.Remove(h);
        Native.SetWindowLongPtr(h, Native.GWL_STYLE, new IntPtr(style));
        Size z;
        if (!looseSize.TryGetValue(h, out z)) z = form.SlotScreenRect(i).Size;
        carried = h;
        pulledFrom[h] = i;
        if (form.FullScreen) floating.Add(h);
        Native.SetWindowPos(h, Z(), p.X - (int)(grip.X * z.Width), p.Y - (int)(grip.Y * z.Height), z.Width, z.Height,
            Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
        Publish();
    }

    // keeps the same spot of the window under the pointer
    public void Carry(IntPtr h, Point p, PointF grip)
    {
        if (h != carried || !Native.IsWindow(h)) return;
        Native.RECT r;
        if (!Native.GetWindowRect(h, out r)) return;
        Native.SetWindowPos(h, IntPtr.Zero, p.X - (int)(grip.X * (r.Right - r.Left)), p.Y - (int)(grip.Y * (r.Bottom - r.Top)), 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_ASYNCWINDOWPOS);
    }

    // let go: on a free slot Tick snaps it there; elsewhere it stays loose (KeepLooseVisible sees to its z-order)
    public void Drop(IntPtr h)
    {
        if (h == carried) carried = IntPtr.Zero;
    }

    static string TitleOf(IntPtr h)
    {
        int n = Native.GetWindowTextLength(h);
        if (n <= 0) return "";
        StringBuilder sb = new StringBuilder(n + 1);
        Native.GetWindowText(h, sb, n + 1);
        return sb.ToString();
    }

    List<IntPtr> Find()
    {
        List<IntPtr> list = new List<IntPtr>();
        Native.EnumWindows(delegate (IntPtr h, IntPtr l) { if (IsSimPopup(h)) list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }

    // A dry run (Sim.DryRun) leaves the sim's own windows alone, as it leaves the sim: its pop-outs are stood in
    // for only by the AceApp windows of a process named in MSFS_PAP_DRYRUN_POPUPS, if that is set.
    static readonly string standIn = Environment.GetEnvironmentVariable(PanelApp.Name + "_DRYRUN_POPUPS");

    // a pop-out: visible, class AceApp, owned by another window (the sim's main window has no owner)
    bool IsSimPopup(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.GetWindow(h, Native.GW_OWNER) == IntPtr.Zero) return false;
        StringBuilder cls = new StringBuilder(32);
        Native.GetClassName(h, cls, cls.Capacity);
        if (cls.ToString() != "AceApp") return false;
        uint pid;
        Native.GetWindowThreadProcessId(h, out pid);
        bool sim;
        if (!simPid.TryGetValue(pid, out sim))
        {
            try
            {
                string name = Process.GetProcessById((int)pid).ProcessName;
                sim = Sim.DryRun ? standIn != null && string.Equals(name, standIn, StringComparison.OrdinalIgnoreCase)
                                 : name.StartsWith("FlightSimulator", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { sim = false; }
            simPid[pid] = sim;
        }
        return sim;
    }

    // is the taskbar showing over the bottom edge of the full-screen panel?
    bool TaskbarOver()
    {
        Rectangle b = form.Bounds;
        IntPtr w = Native.WindowFromPoint(new Native.POINT { X = b.Left + b.Width / 2, Y = b.Bottom - 2 });
        if (w == IntPtr.Zero) return false;
        IntPtr root = Native.GetAncestor(w, Native.GA_ROOT);
        StringBuilder cls = new StringBuilder(64);
        Native.GetClassName(root, cls, cls.Capacity);
        string c = cls.ToString();
        return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
    }

    // has the panel come up over a snapped pop-out (it was activated, or put on top by the system)?
    bool PanelOverPopup()
    {
        IntPtr me = form.Handle;
        foreach (IntPtr h in Above())
            for (IntPtr w = Native.GetWindow(h, Native.GW_HWNDPREV); w != IntPtr.Zero; w = Native.GetWindow(w, Native.GW_HWNDPREV))
                if (w == me) return true;
        return false;
    }

    // the pop-outs that belong above the panel: the snapped ones and the loose ones over it
    List<IntPtr> Above()
    {
        List<IntPtr> list = new List<IntPtr>();
        foreach (IntPtr h in slot) if (h != IntPtr.Zero && Native.IsWindow(h) && !Native.IsIconic(h)) list.Add(h);
        foreach (IntPtr h in floating) if (Native.IsWindow(h) && !list.Contains(h)) list.Add(h);
        return list;
    }

    // above the panel: in full screen the panel stays on top, so the pop-outs on it must too
    IntPtr Z() { return form.FullScreen ? Native.HWND_TOPMOST : Native.HWND_TOP; }

    static void Unpin(IntPtr h)
    {
        if ((Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOPMOST) != 0)
            Native.SetWindowPos(h, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    void Snap(IntPtr h, int i)
    {
        Native.RECT r;
        if (Native.GetWindowRect(h, out r)) looseSize[h] = new Size(r.Right - r.Left, r.Bottom - r.Top);
        floating.Remove(h);
        seen.Add(h);
        pulledFrom.Remove(h);
        lastGood.Remove(h);
        strippedAt.Remove(h); framed.Remove(h);
        savedStyle[h] = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64();
        slot[i] = h;
        Place(h, i, true);
    }

    // frame off, exactly on the slot; brought to the top when first snapped. On a slot the layout does not show
    // it is minimized instead, and restored when the slot is shown again (neither while the left button is
    // held: the panel may be being resized through several layouts)
    const int OutOfSight = -32000;
    void Place(IntPtr h, int i, bool first)
    {
        bool held = (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0;
        if (!form.SlotShown(i))
        {
            if (!Native.IsIconic(h))
            {
                if (held) return;
                Sim.AppTrace("pop-out of slot " + i + " minimized");
                Native.ShowWindow(h, Native.SW_SHOWMINNOACTIVE);
            }
            // a minimized window without a taskbar button is left as a small bar above the main screen's
            // taskbar, over the sim: this one is put out of sight instead (where the system keeps hidden ones)
            Native.RECT m;
            if (Native.IsIconic(h) && Native.GetWindowRect(h, out m) && (m.Left != OutOfSight || m.Top != OutOfSight))
                Native.SetWindowPos(h, IntPtr.Zero, OutOfSight, OutOfSight, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            return;
        }
        if (Native.IsIconic(h))
        {
            if (held) return;
            Sim.AppTrace("pop-out of slot " + i + " restored");
            Native.ShowWindow(h, Native.SW_SHOWNOACTIVATE);
            // the sim does not always draw a restored pop-out again until its size changes: a pixel narrower
            // now, and the next tick (or move) gives it the slot's size
            Rectangle n = form.SlotScreenRect(i);
            Native.SetWindowPos(h, Z(), n.X, n.Y, n.Width - 1, n.Height, Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
            return;
        }
        if (framed.ContainsKey(h) && !MayStrip(h, i, held)) return;
        long style = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64();
        long bare = style & ~Native.FRAME;
        bool restyle = bare != style;
        if (restyle)
        {
            int at;
            if (!first && strippedAt.TryGetValue(h, out at) && unchecked(Environment.TickCount - at) < 2000)
            {
                Wait w;
                if (!framed.TryGetValue(h, out w)) framed[h] = w = new Wait();
                w.Tries++;
                w.Asked = false;
                strippedAt.Remove(h);
                Sim.AppTrace("the sim put the frame back on the pop-out of slot " + i + " (" + w.Tries + ")");
                MayStrip(h, i, held);
                return;
            }
            strippedAt[h] = Environment.TickCount;
        }
        if (restyle) Native.SetWindowLongPtr(h, Native.GWL_STYLE, new IntPtr(bare));
        Rectangle t = form.SlotScreenRect(i);
        Native.RECT r;
        Native.GetWindowRect(h, out r);
        bool there = r.Left == t.Left && r.Top == t.Top && r.Right == t.Right && r.Bottom == t.Bottom;
        if (first || restyle || !there)
        {
            // snapped where it already lay (left on its slot by a panel that ended, or handed on from the picker):
            // a pixel narrower first, and the next tick gives it the slot's size. A frame taken off in place
            // changes no size, and the sim does not always draw such a pop-out again (an ND once did not show).
            int w = first && there ? t.Width - 1 : t.Width;
            if (first && there) Sim.AppTrace("pop-out snapped in place into slot " + i + ": a pixel narrower first");
            Native.SetWindowPos(h, Z(), t.X, t.Y, w, t.Height,
                Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED | (first ? 0 : Native.SWP_NOZORDER));
        }
    }

    // A pop-out the sim gave its frame back: may it be taken off now? Until then its inside is put on the slot, once
    // for each place of the slot (the frame lies over the panel's edge round it).
    bool MayStrip(IntPtr h, int i, bool held)
    {
        Wait w = framed[h];
        Rectangle t = form.SlotScreenRect(i);
        if (w.On != t)
        {
            if (!w.On.IsEmpty) { w.Tries = 1; w.Asked = false; }
            w.On = t;
            Native.RECT r, c;
            Native.POINT o = new Native.POINT();
            if (Native.GetWindowRect(h, out r) && Native.GetClientRect(h, out c) && Native.ClientToScreen(h, ref o))
                Native.SetWindowPos(h, IntPtr.Zero, t.X - (o.X - r.Left), t.Y - (o.Y - r.Top),
                    t.Width + (r.Right - r.Left) - c.Right, t.Height + (r.Bottom - r.Top) - c.Bottom, Native.SWP_NOACTIVATE | Native.SWP_NOZORDER);
        }
        if (held) return false;
        long style = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64();
        if ((style & Native.FRAME) == 0)
        {
            // off, and off for long enough: an ordinary snapped pop-out again
            int at;
            if (!strippedAt.TryGetValue(h, out at) || unchecked(Environment.TickCount - at) >= 2000) framed.Remove(h);
            return true;
        }
        if (strippedAt.ContainsKey(h)) return true;        // put back once more: Place counts it
        if (w.Tries > MaxTries) return false;
        uint sim, front, me = (uint)Process.GetCurrentProcess().Id;
        Native.GetWindowThreadProcessId(h, out sim);
        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out front);
        if (front == sim) return true;
        // the panel is the active one: over to the pop-out (no other program is ever put behind)
        if (front == me && (!w.Asked || unchecked(Environment.TickCount - w.AskedAt) > 3000))
        {
            w.Asked = true;
            w.AskedAt = Environment.TickCount;
            Native.SetForegroundWindow(h);
        }
        return false;
    }

    // the panel moved or was resized
    public void Follow()
    {
        if (!form.IsShown) return;
        for (int i = 0; i < 4; i++) if (slot[i] != IntPtr.Zero && Native.IsWindow(slot[i])) Place(slot[i], i, false);
        Publish();
    }

    // The lowest, in z-order, of the snapped pop-outs the panel shows (zero if none, or if it is topmost: in
    // full screen, or while being let go of that); the panel in a normal window is put directly under it.
    // With raise the pop-outs are first brought above all other (non-topmost) windows: pinned and let go at
    // once, which puts a window at the top of the non-topmost ones (a plain HWND_TOP from this process is
    // not always carried out for the sim's windows).
    public IntPtr LowestShown(bool raise)
    {
        List<IntPtr> shown = new List<IntPtr>();
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = slot[i];
            if (h != IntPtr.Zero && form.SlotShown(i) && Native.IsWindow(h) && Native.IsWindowVisible(h) && !Native.IsIconic(h)) shown.Add(h);
        }
        if (shown.Count == 0) return IntPtr.Zero;
        if (raise)
            foreach (IntPtr h in shown)
            {
                Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                Native.SetWindowPos(h, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        IntPtr lowest = IntPtr.Zero;
        for (IntPtr w = Native.GetTopWindow(IntPtr.Zero); w != IntPtr.Zero; w = Native.GetWindow(w, Native.GW_HWNDNEXT))
            if (shown.Contains(w)) lowest = w;
        if (lowest == IntPtr.Zero || (Native.GetWindowLongPtr(lowest, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOPMOST) != 0) return IntPtr.Zero;
        return lowest;
    }

    // is window a at or above window b in z-order?
    public static bool AtOrAbove(IntPtr a, IntPtr b)
    {
        for (IntPtr w = b; w != IntPtr.Zero; w = Native.GetWindow(w, Native.GW_HWNDPREV)) if (w == a) return true;
        return false;
    }

    // the panel came to the front (or left full screen): keep the snapped pop-outs above it
    public void Raise()
    {
        if (!form.FullScreen)
        {
            foreach (IntPtr h in floating) if (Native.IsWindow(h)) Unpin(h);
            floating.Clear();
        }
        foreach (IntPtr h in Above())
        {
            if (!form.FullScreen) Unpin(h);
            Native.SetWindowPos(h, Z(), 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
    }

    // the panel is closing to go back to the aircraft picker: the next panel snaps these into the same slots
    public void HandOver() { handover = (IntPtr[])slot.Clone(); handoverFrom = form.Displays; }

    // frames back on, where they are; they are snapped again only after being moved
    public void ReleaseAll()
    {
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = slot[i];
            slot[i] = IntPtr.Zero;
            if (h == IntPtr.Zero || !Native.IsWindow(h)) continue;
            if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_SHOWNOACTIVATE);   // one a layout had put away
            long style;
            if (!savedStyle.TryGetValue(h, out style)) style = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64() | Native.FRAME;
            savedStyle.Remove(h);
            strippedAt.Remove(h); framed.Remove(h);
            Native.SetWindowLongPtr(h, Native.GWL_STYLE, new IntPtr(style));
            Unpin(h);
            Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
            Native.RECT r;
            if (Native.GetWindowRect(h, out r)) released[h] = r;
        }
        foreach (IntPtr h in floating) if (Native.IsWindow(h)) Unpin(h);
        floating.Clear();
        Publish();
    }

    static bool Same(Native.RECT a, Native.RECT b)
    {
        return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
    }
}

// Watches the left mouse button everywhere with a low-level mouse hook. The hook has a thread of its own
// that does nothing else, so the pointer never waits on the panel's drawing. A press on a snapped pop-out
// followed by a drag of an eighth of the slot's width pulls it out; it then follows the pointer until the
// button is let go. The clicks themselves still go to the sim as usual.
class DragOut
{
    public sealed class Slots
    {
        public readonly IntPtr[] Win = new IntPtr[4];
        public readonly Rectangle[] Rect = new Rectangle[4];
    }
    public volatile Slots Current = new Slots();

    const int WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WH_MOUSE_LL = 14;
    readonly Popups popups;
    readonly Control ui;
    Native.LowLevelMouseProc proc;      // held, so the delegate the hook calls is not collected
    IntPtr hook;
    // hook thread only
    IntPtr win;
    int at, pull;
    Point down;
    PointF grip;
    bool pulled;
    // handed to the UI thread
    Point latest;
    int pending;

    public DragOut(Popups popups, Control ui)
    {
        this.popups = popups;
        this.ui = ui;
        Thread t = new Thread(Run);
        t.IsBackground = true;
        t.Name = "MouseHook";
        t.Start();
    }

    void Run()
    {
        proc = Hook;
        hook = Native.SetWindowsHookEx(WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
        if (hook != IntPtr.Zero) Application.Run();
    }

    IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                Native.MSLLHOOKSTRUCT m = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                Mouse(wParam.ToInt32(), new Point(m.pt.X, m.pt.Y));
            }
            catch (Exception) { }
        }
        return Native.CallNextHookEx(hook, code, wParam, lParam);
    }

    void Mouse(int msg, Point p)
    {
        if (msg == WM_LBUTTONDOWN)
        {
            win = IntPtr.Zero;
            pulled = false;
            Slots s = Current;
            for (int i = 0; i < 4; i++)
            {
                Rectangle r = s.Rect[i];
                if (s.Win[i] == IntPtr.Zero || !r.Contains(p)) continue;
                win = s.Win[i];
                at = i;
                down = p;
                grip = new PointF((p.X - r.Left) / (float)r.Width, (p.Y - r.Top) / (float)r.Height);
                pull = Math.Max(24, r.Width / 8);
                break;
            }
        }
        else if (msg == WM_MOUSEMOVE && win != IntPtr.Zero)
        {
            IntPtr w = win;
            PointF g = grip;
            if (!pulled)
            {
                int dx = p.X - down.X, dy = p.Y - down.Y;
                if (dx * dx + dy * dy < pull * pull) return;
                pulled = true;
                int i = at;
                Point d = down;
                ui.BeginInvoke((MethodInvoker)delegate { popups.PullOut(w, i, d, p, g); });
            }
            else
            {
                latest = p;
                // one move waiting on the UI thread at a time; it takes the latest point
                if (Interlocked.Exchange(ref pending, 1) == 0)
                    ui.BeginInvoke((MethodInvoker)delegate { Interlocked.Exchange(ref pending, 0); popups.Carry(w, latest, g); });
            }
        }
        else if (msg == WM_LBUTTONUP && win != IntPtr.Zero)
        {
            IntPtr w = win;
            if (pulled) ui.BeginInvoke((MethodInvoker)delegate { popups.Drop(w); });
            win = IntPtr.Zero;
        }
    }
}

static class Native
{
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20, VK_LBUTTON = 0x01;
    public const uint GW_HWNDNEXT = 2, GW_HWNDPREV = 3, GW_OWNER = 4, GA_ROOT = 2;
    public const long WS_EX_TOPMOST = 0x8;
    public const long WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_SYSMENU = 0x00080000,
        WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000;
    public const long FRAME = WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX;
    public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20, SWP_ASYNCWINDOWPOS = 0x4000;
    public static readonly IntPtr HWND_TOP = IntPtr.Zero, HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
    public delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr hWnd);
    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder s, int max);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    public const int SW_SHOWNOACTIVATE = 4, SW_SHOWMINNOACTIVE = 7;
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, LowLevelMouseProc fn, IntPtr module, uint thread);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    // per-monitor DPI aware (v2), so window positions are real pixels on every screen
    public static void SetDpiAware()
    {
        try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }
        catch (EntryPointNotFoundException) { }
        try { SetProcessDPIAware(); } catch (Exception) { }
    }
}

// ============================================================================================ sim
// SimConnect side of the A320 panel: reads the FlyByWire A32NX values the control column shows and sends the
// commands its controls give. Feed drives it from a worker thread: AppInit once, then AppPump in a loop and
// AppCompute whenever it wants fresh values.

static class Vars
{
    // value name, SimVar / L:var, unit (names starting with "_" are inputs only, left out of AppCompute's values)
    public static readonly string[,] List = {
        // gear, brakes, speed brake
        {"GEAR_L", "GEAR LEFT POSITION", "percent over 100"},
        {"GEAR_N", "GEAR CENTER POSITION", "percent over 100"},
        {"GEAR_R", "GEAR RIGHT POSITION", "percent over 100"},
        {"GEAR_HANDLE", "L:A32NX_GEAR_HANDLE_POSITION", "number"},   // lever as set by the pilot, not the gear
        {"PARK_BRK", "L:A32NX_PARK_BRAKE_LEVER_POS", "number"},
        {"SPLR_ARMED", "L:A32NX_SPOILERS_ARMED", "number"},
        {"SPLR_HANDLE", "L:A32NX_SPOILERS_HANDLE_POSITION", "number"},
        {"ATHR_STATUS", "L:A32NX_AUTOTHRUST_STATUS", "number"},
        {"AUTOBRK", "L:A32NX_AUTOBRAKES_ARMED_MODE", "number"},
        {"FLAPS_HANDLE", "L:A32NX_FLAPS_HANDLE_INDEX", "number"},
        {"BRK_FAN", "L:A32NX_BRAKE_FAN_BTN_PRESSED", "number"},   // BRK FAN selected (its ON light)
        {"BRK_HOT", "L:A32NX_BRAKES_HOT", "number"},
        {"AC2_PWR", "L:A32NX_ELEC_AC_2_BUS_IS_POWERED", "number"},   // BRK FAN's lights' power
        {"ANTISKID", "ANTISKID BRAKES ACTIVE", "bool"},   // A/SKID & N/W STRG
        // pedestal
        {"_COM1_ACT", "COM ACTIVE FREQUENCY:1", "MHz"},
        {"_COM1_STBY", "COM STANDBY FREQUENCY:1", "MHz"},
        // RMP 1 (Sim.Rmp): VHF 2 and 3 active, its mode and RMP 2's, its available mode, its own standbys (Hz), the ATSU's offer
        {"_COM2_ACT", "COM ACTIVE FREQUENCY:2", "MHz"},
        {"_COM3_ACT", "COM ACTIVE FREQUENCY:3", "MHz"},
        {"_RMP_MODE", "L:A32NX_RMP_L_SELECTED_MODE", "number"},
        {"_RMP_R_MODE", "L:A32NX_RMP_R_SELECTED_MODE", "number"},
        {"_RMP_AVAIL", "L:A32NX_RMP_L_AVAILABLE_MODE", "number"},
        {"_RMP_STBY2", "L:A32NX_RMP_L_VHF2_STANDBY_FREQUENCY", "number"},
        {"_RMP_STBY3", "L:A32NX_RMP_L_VHF3_STANDBY_FREQUENCY", "number"},
        {"_ATSU_RMP", "L:A32NX_ATSU_RMP_FREQUENCY", "number"},
        // its STBY NAV: NAV selected on it and on RMP 2, the VOR, ILS and ADF frequencies (Hz) and courses it keeps
        {"_RMP_NAV", "L:A32NX_RMP_L_NAV_BUTTON_SELECTED", "number"},
        {"_RMP_R_NAV", "L:A32NX_RMP_R_NAV_BUTTON_SELECTED", "number"},
        {"_RMP_VOR_ACT", "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_VOR", "number"},
        {"_RMP_VOR_STBY", "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_VOR", "number"},
        {"_RMP_ILS_ACT", "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ILS", "number"},
        {"_RMP_ILS_STBY", "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ILS", "number"},
        {"_RMP_ADF_ACT", "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ADF", "number"},
        {"_RMP_ADF_STBY", "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ADF", "number"},
        {"_RMP_VOR_CRS", "L:A32NX_RMP_L_SAVED_COURSE_VOR", "number"},
        {"_RMP_ILS_CRS", "L:A32NX_RMP_L_SAVED_COURSE_ILS", "number"},
        // TCAS panel: TRAFFIC (0 THRT, 1 ALL, 2 ABV, 3 BLW)
        {"TCAS_TFC", "L:A32NX_SWITCH_TCAS_Traffic_Position", "number"},
        // ATC panel: the transponder code, four octal digits kept as BCO16 (0x1200 for 1200), as the A32NX reads it
        {"_XPDR", "TRANSPONDER CODE:1", "Bco16"},
        {"TLA_1", "L:A32NX_AUTOTHRUST_TLA:1", "number"},
        {"TLA_2", "L:A32NX_AUTOTHRUST_TLA:2", "number"},
        {"_RUD_TRIM", "L:A32NX_HYD_RUDDER_TRIM_FEEDBACK_ANGLE", "number"},
        {"_RUD_TRIM_STD", "RUDDER TRIM", "degrees"},
        {"BRK_ACC_PSI", "L:A32NX_HYD_BRAKE_ALTN_ACC_PRESS", "number"},
        {"BRK_L_PSI", "L:A32NX_HYD_BRAKE_ALTN_LEFT_PRESS", "number"},
        {"BRK_R_PSI", "L:A32NX_HYD_BRAKE_ALTN_RIGHT_PRESS", "number"},
        {"AB_DECEL", "L:A32NX_AUTOBRAKES_DECEL_LIGHT", "number"},
        {"ENG_MODE", "L:XMLVAR_ENG_MODE_SEL", "number"},
        {"ENG_MASTER_1", "FUELSYSTEM VALVE SWITCH:1", "bool"}, {"ENG_MASTER_2", "FUELSYSTEM VALVE SWITCH:2", "bool"},
        // pitch trim (the FCDC value is an ARINC 429 word, the sim's elevator trim is the fallback)
        {"_ETRIM", "L:A32NX_FCDC_1_ELEVATOR_TRIM_POS", "number"}, {"_TRIMWHL", "L:A32NX_HYD_TRIM_WHEEL_PERCENT", "number"},
        {"_ETRIM_S", "ELEVATOR TRIM POSITION", "degrees"},
        // overhead switches, as the cockpit's own switches keep them (Sim.SwitchPos turns them into positions)
        {"_STROBE", "L:LIGHTING_STROBE_0", "number"},               // 0 ON, 1 AUTO, 2 OFF
        {"_BEACON", "LIGHT BEACON", "bool"},
        {"_WING", "LIGHT WING", "bool"},
        {"_NAV_LOGO", "L:A32NX_LIGHTS_NAV_LOGO", "number"},         // 0 OFF, 1 SYS 1, 2 SYS 2
        {"_RWY_TURNOFF", "LIGHT TAXI:2", "bool"},                   // with TAXI:3, the other runway turn off light
        {"_LAND_L", "L:LIGHTING_LANDING_2", "number"},              // 0 ON, 1 OFF, 2 RETRACT
        {"_LAND_R", "L:LIGHTING_LANDING_3", "number"},
        {"_NOSE", "L:LIGHTING_LANDING_1", "number"},                // 0 T.O, 1 TAXI, 2 OFF
        {"_SEAT_BELTS", "CABIN SEATBELTS ALERT SWITCH", "bool"},
        {"_NO_PED", "L:XMLVAR_SWITCH_OVHD_INTLT_NOSMOKING_Position", "number"},   // 0 ON, 1 AUTO, 2 OFF
        // ECAM control panel: the SD page shown (-1 none), the panel's warning switch word, the lights of its page
        // keys (brightness, 0 off) under the names the panel gives them
        {"_SD_PAGE", "L:A32NX_ECAM_SD_CURRENT_PAGE_INDEX", "number"},
        {"_ECP_WARN_WORD", "L:A32NX_ECP_WARNING_SWITCH_WORD", "number"},
        {"ECP_ENG", "L:A32NX_ECP_LIGHT_ENG", "number"}, {"ECP_BLEED", "L:A32NX_ECP_LIGHT_BLEED", "number"},
        {"ECP_PRESS", "L:A32NX_ECP_LIGHT_PRESS", "number"}, {"ECP_ELEC", "L:A32NX_ECP_LIGHT_ELEC", "number"},
        {"ECP_HYD", "L:A32NX_ECP_LIGHT_HYD", "number"}, {"ECP_FUEL", "L:A32NX_ECP_LIGHT_FUEL", "number"},
        {"ECP_APU", "L:A32NX_ECP_LIGHT_APU", "number"}, {"ECP_COND", "L:A32NX_ECP_LIGHT_COND", "number"},
        {"ECP_DOOR", "L:A32NX_ECP_LIGHT_DOOR", "number"}, {"ECP_BRAKES", "L:A32NX_ECP_LIGHT_BRAKES", "number"},
        {"ECP_FLT_CTL", "L:A32NX_ECP_LIGHT_FLT_CTL", "number"},
        // the A320v2's own: the other lit ECAM keys, the ATC and TCAS panel, the weather radar's switches (A320v2.Dials)
        {"ECP_CLR_1", "L:A32NX_ECP_LIGHT_CLR_1", "number"}, {"ECP_CLR_2", "L:A32NX_ECP_LIGHT_CLR_2", "number"},
        {"ECP_STS", "L:A32NX_ECP_LIGHT_STS", "number"},
        {"ATC_MODE", Sim.AtcModeVar, "number"}, {"ATC_SYS", Sim.AtcSysVar, "number"}, {"ATC_ALT", Sim.AtcAltVar, "number"},
        {"TCAS_MODE", Sim.TcasModeVar, "number"},
        {"WXR_SCAN", Sim.WxrScanVar, "number"}, {"WXR_GCS", Sim.WxrGcsVar, "number"}, {"WXR_MODE", Sim.WxrModeVar, "number"},
        {"WXR_SYS", Sim.WxrSysVar, "number"}, {"WXR_PWS", Sim.WxrPwsVar, "number"},
    };
    public const int Count = 85;   // the rows of List (AppInit checks it): raise it with a row added
}

[StructLayout(LayoutKind.Sequential)]
struct NumData
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = Vars.Count)]
    public double[] v;
}

[StructLayout(LayoutKind.Sequential)]
struct G1000Data
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = Sim.G1000Count)]
    public double[] v;
}

[StructLayout(LayoutKind.Sequential)]
struct A380Data
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = Sim.A380Count)]
    public double[] v;
}

[StructLayout(LayoutKind.Sequential)]
struct B747Data
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = Sim.B747Count)]
    public double[] v;
}

enum Def { Num, G1000, A380, B747 }
enum Req { Num, InputEvents, G1000, CabinHeat, CabinAir, A380, B747 }

static class Sim
{
    const string App = PanelApp.Name;
    static SimConnect sc;
    static double[] num = new double[Vars.Count];
    static bool haveData;
    static readonly Dictionary<string, int> idx = new Dictionary<string, int>();
    static bool simOpen; static DateTime simTry; static uint simCfg;
    // SimConnect over the sim's local TCP ports: the default named pipe can stop answering
    // after clients die without closing; sections are tried in turn on each retry
    const string SimCfg = "[SimConnect.0]\r\nProtocol=IPv4\r\nAddress=127.0.0.1\r\nPort=500\r\nMaxReceiveSize=41088\r\nDisableNagle=1\r\n\r\n" +
                          "[SimConnect.1]\r\nProtocol=IPv6\r\nAddress=::1\r\nPort=501\r\nMaxReceiveSize=41088\r\nDisableNagle=1\r\n";

    static DateTime appLastTry = DateTime.MinValue;
    internal static void AppInit(Craft craft)
    {
        g1000 = craft == Craft.C172;
        a380 = craft == Craft.A380;
        b747 = craft == Craft.B747;
        haveG1000 = false;
        if (Vars.List.GetLength(0) != Vars.Count || G1000Vars.GetLength(0) != G1000Count || A380Vars.GetLength(0) != A380Count
            || B747Vars.GetLength(0) != B747Count) throw new InvalidOperationException("Vars.Count mismatch");
        for (int i = 0; i < Vars.Count; i++) idx[Vars.List[i, 0]] = i;
        // SimConnect.cfg is read from here: beside the libraries the exe carries, else beside the exe
        Environment.CurrentDirectory = Libs.Dir ?? AppDomain.CurrentDomain.BaseDirectory;
        try { if (!File.Exists("SimConnect.cfg") || File.ReadAllText("SimConnect.cfg") != SimCfg) File.WriteAllText("SimConnect.cfg", SimCfg); }
        catch (Exception) { }
    }
    // connects (every 3 s while MSFS is away), switches IPv4 / IPv6 when MSFS does not answer, reads messages;
    // true once data is flowing
    internal static bool AppPump()
    {
        if (sc == null && (DateTime.Now - appLastTry).TotalSeconds > 3) { appLastTry = DateTime.Now; ConnectSim(); }
        if (sc != null && !simOpen && (DateTime.Now - simTry).TotalSeconds > 8) { CloseSim(); simCfg ^= 1; }
        if (sc != null)
        {
            try { sc.ReceiveMessage(); }
            catch (Exception) { CloseSim(); }
        }
        SendCommands();
        if (g1000) G1000Pump();
        return sc != null && haveData;
    }
    internal static Dictionary<string, object> AppCompute()
    {
        if (!g1000 && !a380 && !b747) return Compute();
        Dictionary<string, object> o = new Dictionary<string, object>();
        if (b747)
        {
            for (int i = 0; i < B747Count; i++) o[B747Vars[i, 0]] = Math.Round(b747Now[i], 2);
            return o;
        }
        if (a380)
        {
            for (int i = 0; i < A380Count; i++) 
                if (A380Vars[i, 0][0] != '_') o[A380Vars[i, 0]] = Math.Round(a380Now[i], A380Vars[i, 0] == "PITCH" ? 1 : 2);   // a lever moves 0.04 px
            double status = Word(a380Now[15]), rud = Word(a380Now[!double.IsNaN(status) && ((uint)status >> 27 & 1) != 0 ? 16 : 17]);
            o["RUD_TEXT"] = double.IsNaN(rud) ? "" : (rud >= 0 ? "L  " : "R  ") + Math.Abs(rud).ToString("0.0", CultureInfo.InvariantCulture);
            return o;
        }
        o["G1000"] = haveG1000;
        for (int i = 0; i < G1000Count; i++) o[G1000Vars[i, 0]] = apNow[i];
        o["CABHT"] = cabinHeat; o["CABAIR"] = cabinAir;
        return o;
    }
    // the feed is ending (its panel closed): what is queued is sent, an ECP key still down is let go at once, and
    // the connection is closed; nothing is left to be sent when it opens again
    internal static void AppEnd()
    {
        AppHold(null);
        if (sc != null)
        {
            SendCommands();
            for (int i = ecpLater.Count - 1; i >= 0; i--) { string k = ecpLater[i].Value; ecpLater.RemoveAt(i); EcpOut(k, false); }
        }
        ecpLater.Clear();
        lock (commands) commands.Clear();
        CloseSim();
    }

    // ------------------------------------------------------------ commands from the A320 panel's controls
    // The window thread queues them (AppSend), the SimConnect thread sends them from AppPump. Each goes to the user
    // aircraft as the cockpit's own control sends it (see controls, and AppSwitch for the overhead). A name is
    //   EVENT          a sim event, with the value
    //   EVENT:index    a sim event that takes two: the value, then the index (of the light, for *_LIGHTS_SET)
    //   L:name         an L variable to write (one of WritableVars)
    //   B:name         an input event of the aircraft, set to the value: it runs the code its cockpit control runs.
    //                  The aircraft's input events are listed when the connection opens, and again when one is not
    //                  found (the aircraft was not loaded yet); a command waits up to 5 s for the list. The sim
    //                  does not always list the A32NX's own ones (A32NX_*, LIGHTING_LANDING_1), so the switches
    //                  and keys that have one are sent another way (AppSwitch, AppEcp).
    //   ECP:key        a key of the ECAM control panel, 1 pressed or 0 let go (see AppEcp)
    //   RMP:what       RMP 1: MODE (the VHF to select), NAV, NAVMODE (6 .. 10), SWAP, ACT / STBY (a frequency in Hz),
    //                  CRS (a course), LOAD (see AppRmp)
    //   APT:key:name   the Skyhawk's: input event name set to the opposite of what the autopilot mode key is now
    // A held event (the rudder trim knob turned and held) repeats every 25 ms until AppHold(null); so does a value
    // kept on (a trim wheel held where it was dragged to, against the autotrim or the autopilot).
    // With MSFS_PAP_DRYRUN set to a file, commands are written there instead of being sent, and the sim's pop-outs
    // are left alone (Popups).
    static readonly string[] EventNames = {
        "THROTTLE1_AXIS_SET_EX1", "THROTTLE2_AXIS_SET_EX1", "THROTTLE1_FULL", "THROTTLE2_FULL", "THROTTLE_REVERSE_THRUST_HOLD",
        "THROTTLE3_AXIS_SET_EX1", "THROTTLE4_AXIS_SET_EX1", "THROTTLE3_FULL", "THROTTLE4_FULL", "ELEV_TRIM_DN", "ELEV_TRIM_UP",
        "FLAPS_INCR", "FLAPS_DECR", "SPOILERS_SET", "SPOILERS_ARM_ON", "SPOILERS_ARM_OFF", "GEAR_UP", "GEAR_DOWN", "PARKING_BRAKES",
        "A32NX.AUTOBRAKE_BUTTON_LO", "A32NX.AUTOBRAKE_BUTTON_MED", "A32NX.AUTOBRAKE_BUTTON_MAX", "A32NX.FCU_ATHR_PUSH",
        "FUELSYSTEM_VALVE_OPEN", "FUELSYSTEM_VALVE_CLOSE",
        "TURBINE_IGNITION_SWITCH_SET", "TURBINE_IGNITION_SWITCH_SET1", "TURBINE_IGNITION_SWITCH_SET2",
        "TURBINE_IGNITION_SWITCH_SET3", "TURBINE_IGNITION_SWITCH_SET4",
        "RUDDER_TRIM_LEFT", "RUDDER_TRIM_RIGHT", "RUDDER_TRIM_RESET", "RUDDER_TRIM_SET", "AXIS_ELEV_TRIM_SET", "ANTISKID_BRAKES_TOGGLE",
        "COM_RADIO_SET_HZ", "COM_STBY_RADIO_SET_HZ", "COM2_RADIO_SET_HZ", "COM3_RADIO_SET_HZ",
        "NAV1_RADIO_SET_HZ", "NAV3_RADIO_SET_HZ", "ADF_ACTIVE_SET", "VOR1_SET",
        "BEACON_LIGHTS_SET", "WING_LIGHTS_SET", "TAXI_LIGHTS_SET", "NAV_LIGHTS_SET", "LOGO_LIGHTS_SET", "LANDING_LIGHTS_SET",
        "CABIN_SEATBELTS_ALERT_SWITCH_TOGGLE", "XPNDR_SET", "XPNDR_IDENT_ON", "PILOT_TRANSMITTER_SET",
        "COM2_STBY_RADIO_SET_HZ", "COM3_STBY_RADIO_SET_HZ", "COM_STBY_RADIO_SWAP", "COM2_RADIO_SWAP", "COM3_RADIO_SWAP",
        "COM_RADIO_WHOLE_INC", "COM_RADIO_WHOLE_DEC", "COM_RADIO_FRACT_INC", "COM_RADIO_FRACT_DEC",
        "COM2_RADIO_WHOLE_INC", "COM2_RADIO_WHOLE_DEC", "COM2_RADIO_FRACT_INC", "COM2_RADIO_FRACT_DEC",
        "COM3_RADIO_WHOLE_INC", "COM3_RADIO_WHOLE_DEC", "COM3_RADIO_FRACT_INC", "COM3_RADIO_FRACT_DEC",
        "THROTTLE1_SET", "THROTTLE2_SET", "THROTTLE3_SET", "THROTTLE4_SET", "STROBES_SET", "SET_AUTOBRAKE_CONTROL", "PARKING_BRAKE_SET", "RUDDER_TRIM_SET_EX1",
        "AILERON_TRIM_SET_EX1", "AUTOPILOT_OFF" };
    const string ModeSelVar = "L:XMLVAR_ENG_MODE_SEL";
    const string NoPedVar = "L:XMLVAR_SWITCH_OVHD_INTLT_NOSMOKING_Position";
    const string NavLogoVar = "L:A32NX_LIGHTS_NAV_LOGO", NoseVar = "L:LIGHTING_LANDING_1";
    const string SdPageVar = "L:A32NX_ECAM_SD_CURRENT_PAGE_INDEX", EcpWarnWordVar = "L:A32NX_ECP_WARNING_SWITCH_WORD";
    const string EcpAllVar = "L:A32NX_ECP_DISCRETE_OUT_ALL", EcpEmerCancVar = "L:A32NX_ECP_DISCRETE_OUT_EMER_CANC",
        EcpClrVar = "L:A32NX_ECP_DISCRETE_OUT_CLR", EcpStsVar = "L:A32NX_ECP_DISCRETE_OUT_STS", EcpRclVar = "L:A32NX_ECP_DISCRETE_OUT_RCL";
    static readonly string[] WritableVars = { ModeSelVar, NoPedVar, NavLogoVar, NoseVar, SdPageVar, EcpWarnWordVar, EcpAllVar, EcpEmerCancVar,
        RmpModeVar, RmpStby2Var, RmpStby3Var, Rmp2Stby3Var, AtsuRmpVar, BrkFanVar,
        RmpNavVar, RmpVorActVar, RmpVorStbyVar, RmpVorCrsVar, RmpIlsActVar, RmpIlsStbyVar, RmpIlsCrsVar, RmpAdfActVar, RmpAdfStbyVar,
        LsCourseVar, TcasTfcVar, AthrDiscVar, SeatBeltVar, AutoBrakeVar, RtoVar, StsPageVar, StsMoreVar,
        Btn + "TOCONFIG", Btn + "CL", Btn + "CHECK_LH", Btn + "CHECK_RH", Btn + "ABNPROC", Btn + "EMERCANC", Btn + "UP", Btn + "DOWN",
        Btn + "ALL", Btn + "CLR", Btn + "CLR2", Btn + "RCL",
        EcpClrVar, EcpStsVar, EcpRclVar, AtcModeVar, AtcSysVar, AtcAltVar, TcasModeVar, WxrScanVar, WxrGcsVar, WxrModeVar, WxrSysVar, WxrPwsVar, BeltsVar };
    internal const string BrkFanVar = "L:A32NX_BRAKE_FAN_BTN_PRESSED";   // BRK FAN (Pedestal)
    // the TCAS panel's TRAFFIC selector (Pedestal), as the cockpit's selector keeps it
    internal const string TcasTfcVar = "L:A32NX_SWITCH_TCAS_Traffic_Position";
    // the A320v2's selectors, as the cockpit's own keep them: ATC (0 STBY, 1 AUTO, 2 ON; 0 system 1, 1 system 2; 1 ALT RPTG
    // on), TCAS (0 STBY, 1 TA, 2 TA/RA), weather radar (1 AUTO; MODE 0 WX, 1 WX+T, 2 TURB, 3 MAP; SYS 0 system 1, 1 OFF,
    // 2 system 2). The A32NX sets the transponder from the ATC ones itself.
    internal const string AtcModeVar = "L:A32NX_TRANSPONDER_MODE", AtcSysVar = "L:A32NX_TRANSPONDER_SYSTEM", AtcAltVar = "L:A32NX_SWITCH_ATC_ALT",
        TcasModeVar = "L:A32NX_SWITCH_TCAS_Position", WxrScanVar = "L:A32NX_RADAR_MULTISCAN_AUTO", WxrGcsVar = "L:A32NX_RADAR_GCS_AUTO",
        WxrModeVar = "L:XMLVAR_A320_WeatherRadar_Mode", WxrSysVar = "L:XMLVAR_A320_WeatherRadar_Sys", WxrPwsVar = "L:A32NX_SWITCH_RADAR_PWS_Position";
    enum Ev { First = 100 }
    enum Priority : uint { Highest = 1 }            // SIMCONNECT_GROUP_PRIORITY_HIGHEST
    enum WriteDef { First = 10 }                    // + the index in WritableVars
    [StructLayout(LayoutKind.Sequential)] struct OneNumber { public double v; }
    static readonly Dictionary<string, uint> eventId = new Dictionary<string, uint>();
    static readonly Queue<KeyValuePair<string, double>> commands = new Queue<KeyValuePair<string, double>>();
    // what is repeated, a key held or a value kept on: every heldEvery ms, until let go or (heldEnds) until heldEnd
    // (Environment.TickCount). All under commands' lock but heldLast (SimConnect thread only).
    static string held;
    static double heldData;
    static int heldEvery, heldEnd;
    static bool heldEnds;
    static DateTime heldLast;
    static readonly string dryRun = Environment.GetEnvironmentVariable(PanelApp.Name + "_DRYRUN");
    internal static bool DryRun { get { return dryRun != null; } }
    // input events (SimConnect thread only): name -> hash, and the commands waiting for the list
    static readonly Dictionary<string, ulong> inputHash = new Dictionary<string, ulong>();
    static readonly List<KeyValuePair<string, double>> inputWaiting = new List<KeyValuePair<string, double>>();
    static DateTime inputAsked, inputWaitSince;

    internal static void AppSend(string name, double data) { lock (commands) commands.Enqueue(new KeyValuePair<string, double>(name, data)); }
    internal static void AppHold(string name) { AppHold(name, 0, 25); }
    internal static void AppHold(string name, double data, int every)
    {
        lock (commands) { held = name; heldData = data; heldEvery = every; heldEnds = false; }
    }
    // held for ms more (a second at most in all, so that it ends soon after the wheel does); the other way at once
    internal static int AppPulse(string name, int ms)
    {
        lock (commands)
        {
            int now = Environment.TickCount, left = heldEnds && held == name ? Math.Max(0, unchecked(heldEnd - now)) : 0;
            AppHold(name);
            heldEnds = true;
            return heldEnd = unchecked(now + Math.Min(left + ms, 1000));
        }
    }
    // a value kept on for ms from now
    internal static void AppKeep(string name, double data, int every, int ms)
    {
        lock (commands) { AppHold(name, data, every); heldEnds = true; heldEnd = unchecked(Environment.TickCount + ms); }
    }
    // a note in the dry-run file (nothing without one)
    internal static void AppTrace(string what)
    {
        if (dryRun == null) return;
        try { File.AppendAllText(dryRun, DateTime.Now.ToString("HH:mm:ss.fff ") + "# " + what + "\r\n"); }
        catch (Exception) { }
    }

    static void MapCommands(SimConnect s)
    {
        for (int i = 0; i < EventNames.Length; i++)
        {
            s.MapClientEventToSimEvent((Ev)(100 + i), EventNames[i]);
            eventId[EventNames[i]] = (uint)(100 + i);
        }
        for (int i = 0; i < WritableVars.Length; i++)
            s.AddToDataDefinition((WriteDef)(10 + i), WritableVars[i], "number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        inputHash.Clear();
        inputWaiting.Clear();
        inputAsked = DateTime.Now;
        s.EnumerateInputEvents(Req.InputEvents);
    }

    // the aircraft's input events (one message per page of the list); then the commands that waited for them
    static void OnInputEvents(SimConnect s, SIMCONNECT_RECV_ENUMERATE_INPUT_EVENTS d)
    {
        foreach (object o in d.rgData)
        {
            SIMCONNECT_INPUT_EVENT_DESCRIPTOR e = (SIMCONNECT_INPUT_EVENT_DESCRIPTOR)o;
            inputHash[e.Name] = e.Hash;
        }
        AppTrace("input events listed: " + inputHash.Count);
        List<KeyValuePair<string, double>> w = new List<KeyValuePair<string, double>>(inputWaiting);
        inputWaiting.Clear();
        foreach (KeyValuePair<string, double> c in w) Command(c.Key, c.Value);
    }

    static void SendCommands()
    {
        while (true)
        {
            KeyValuePair<string, double> c;
            lock (commands) { if (commands.Count == 0) break; c = commands.Dequeue(); }
            Command(c.Key, c.Value);
        }
        string h;
        double hd;
        int every;
        lock (commands)
        {
            if (heldEnds && unchecked(heldEnd - Environment.TickCount) <= 0) { held = null; heldEnds = false; }
            h = held; hd = heldData; every = heldEvery;
        }
        if (h != null && (DateTime.Now - heldLast).TotalMilliseconds >= every) { heldLast = DateTime.Now; Command(h, hd); }
        for (int i = ecpLater.Count - 1; i >= 0; i--)
            if (DateTime.Now >= ecpLater[i].Key) { string k = ecpLater[i].Value; ecpLater.RemoveAt(i); EcpOut(k, false); }
        if (inputWaiting.Count > 0 && (DateTime.Now - inputWaitSince).TotalSeconds > 5)
        {
            AppTrace("dropped, input event not found: " + inputWaiting[0].Key + (inputWaiting.Count > 1 ? " and " + (inputWaiting.Count - 1) + " more" : ""));
            inputWaiting.Clear();
        }
    }

    static void Command(string name, double data)
    {
        if (name.StartsWith("ECP:")) { Ecp(name.Substring(4), data > 0.5); return; }
        if (name.StartsWith("RMP:")) { Rmp(name.Substring(4), data); return; }
        if (name.StartsWith("APT:"))
        {
            int at = name.IndexOf(':', 4);
            Command("B:" + name.Substring(at + 1), G1000On(name.Substring(4, at - 4)) ? 0 : 1);
            return;
        }
        if (dryRun != null)
        {
            try { File.AppendAllText(dryRun, DateTime.Now.ToString("HH:mm:ss.fff ") + name + " " + data.ToString(CultureInfo.InvariantCulture) + "\r\n"); }
            catch (Exception) { }
            return;
        }
        if (sc == null || !simOpen) return;
        try
        {
            if (name.StartsWith("L:"))
            {
                int w = Array.IndexOf(WritableVars, name);
                if (w < 0) return;
                OneNumber n; n.v = data;
                sc.SetDataOnSimObject((WriteDef)(10 + w), SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_DATA_SET_FLAG.DEFAULT, n);
                return;
            }
            if (name.StartsWith("B:"))
            {
                ulong hash;
                if (inputHash.TryGetValue(name.Substring(2), out hash)) { sc.SetInputEvent(hash, data); return; }
                if (inputWaiting.Count == 0) inputWaitSince = DateTime.Now;
                inputWaiting.Add(new KeyValuePair<string, double>(name, data));
                if ((DateTime.Now - inputAsked).TotalSeconds > 2) { inputAsked = DateTime.Now; sc.EnumerateInputEvents(Req.InputEvents); }
                return;
            }
            string ev = name;
            uint index = 0;
            int colon = name.IndexOf(':');
            if (colon > 0) { ev = name.Substring(0, colon); index = uint.Parse(name.Substring(colon + 1), CultureInfo.InvariantCulture); }
            uint id;
            if (!eventId.TryGetValue(ev, out id)) return;
            uint value = unchecked((uint)(int)Math.Round(data));
            if (colon > 0)
                sc.TransmitClientEvent_EX1(SimConnect.SIMCONNECT_OBJECT_ID_USER, (Ev)id, Priority.Highest, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY,
                    value, index, 0, 0, 0);
            else
                sc.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, (Ev)id, value, Priority.Highest, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        }
        catch (Exception) { }
    }

    // ------------------------------------------------------------ overhead switches
    // A switch moved on the overhead strip (Overhead) from position `from` to `to` (indices from the top), sent as
    // the A32NX's own cockpit switch sets the sim (its model behaviours): the input event where the aircraft has
    // one the sim always lists; else the light event for each light the switch works, the seat belt toggle, or the
    // L variable that is the switch (with the light events the switch's own code sends).
    internal static void AppSwitch(string key, int from, int to)
    {
        double on = to == 0 ? 1 : 0;   // two-position switches: ON at the top
        switch (key)
        {
            case "STROBE": AppSend("B:LIGHTING_STROBE_0", to); break;
            case "BEACON": AppSend("BEACON_LIGHTS_SET", on); break;
            case "WING": AppSend("WING_LIGHTS_SET:0", on); AppSend("WING_LIGHTS_SET:1", on); break;
            case "NAV_LOGO": NavLogo(2 - to); break;
            case "RWY_TURNOFF": AppSend("TAXI_LIGHTS_SET:2", on); AppSend("TAXI_LIGHTS_SET:3", on); break;
            case "LAND_L": AppSend("B:LIGHTING_LANDING_2", to); break;
            case "LAND_R": AppSend("B:LIGHTING_LANDING_3", to); break;
            case "NOSE": Nose(to); break;
            case "SEAT_BELTS": if (from != to) AppSend("CABIN_SEATBELTS_ALERT_SWITCH_TOGGLE", 0); break;
            case "NO_PED": AppSend(NoPedVar, to); break;
        }
    }

    // NAV & LOGO set to v (0 OFF, 1 SYS 1, 2 SYS 2) without its input event: the variable that is the switch (the
    // cockpit's switch follows it), then the lights as the switch's own code sets them (A32NX_Lights.xml): logo
    // lights on with either system, nav lights 1-3 for SYS 1 or 4-6 for SYS 2
    static void NavLogo(int v)
    {
        AppSend(NavLogoVar, v);
        AppSend("LOGO_LIGHTS_SET:0", v > 0 ? 1 : 0);
        AppSend("NAV_LIGHTS_SET:0", v > 0 ? 1 : 0);
        if (v > 0) for (int i = 1; i <= 6; i++) AppSend("NAV_LIGHTS_SET:" + i, (i <= 3) == (v == 1) ? 1 : 0);
    }

    // NOSE set to p (0 T.O, 1 TAXI, 2 OFF): the variable that is the switch, and its two lights as the cockpit's
    // switch sets them (A320_NEO_INTERIOR.xml): the take-off light (LANDING 1) at T.O, the taxi light (TAXI 1) at
    // T.O and TAXI; the cockpit's switch shows what the two lights are
    static void Nose(int p)
    {
        AppSend(NoseVar, p);
        AppSend("LANDING_LIGHTS_SET:1", p == 0 ? 1 : 0);
        AppSend("TAXI_LIGHTS_SET:1", p <= 1 ? 1 : 0);
    }

    // ------------------------------------------------------------ RMP 1
    // The column's radio panel is the captain's RMP (RMP 1, "L" in the A32NX). Its keys are sent past the RMP's own
    // interaction events to what those change in the A32NX (RMP/rmp.js), whose display follows:
    //   VHF 1 / 2 / 3   the RMP's selected mode (1 .. 3)
    //   transfer        the VHF's active and standby frequencies exchanged; for VHF 3, RMP 2's VHF 3 standby set to
    //                   the active one first, as the A32NX does
    //   ACT / STBY      a typed frequency, for the VHF's active or standby
    //   LOAD            the frequency the ATSU offers (CPDLC) put into standby and the offer cleared, when there is one
    //                   (the RMP's available mode 32, which lights LOAD)
    // HF 1, HF 2 and AM are inoperative, as in the A32NX. VHF 1's frequencies are the sim's COM 1 ones; RMP 1 keeps
    // its own standby for VHF 2 and 3, in Hz.
    // STBY NAV, as the A32NX's RMP works it (NavRadioPanel). NAV selected on either RMP hands the navaids' tuning
    // from the FMGC to the RMPs (the FMGC passes the tuning events then):
    //   NAV             selected, or let go: then back to the VHF selected before
    //   VOR / ILS / ADF with NAV selected, the mode 6 / 7 / 10: the RMP keeps an active and a standby frequency
    //                   for each (and a course for VOR and ILS), which the windows show
    //   GLS / MLS       the mode 8 / 9; the A32NX has neither and shows 808.080 in both windows
    //   transfer        the standby frequency made active and tuned: VOR 1 (NAV 1), the ILS (NAV 3, only with NAV
    //                   selected on both RMPs) or ADF 1; for VOR and ILS the standby window then shows the course
    //                   (C-ddd), and the next transfer sets it (VOR 1's OBS, the ILS course) and shows the
    //                   frequency again, as does a new standby frequency
    //   STBY / CRS      a typed standby frequency, or course while it shows one
    // The RMP's own display (the A32NX's) changes to VOR, ILS or ADF only by its own keys; its lights follow these.
    // Unlike the A32NX, an ADF transfer does not also send ADF frequency to NAV 1.
    const string RmpModeVar = "L:A32NX_RMP_L_SELECTED_MODE", RmpStby2Var = "L:A32NX_RMP_L_VHF2_STANDBY_FREQUENCY",
        RmpStby3Var = "L:A32NX_RMP_L_VHF3_STANDBY_FREQUENCY", Rmp2Stby3Var = "L:A32NX_RMP_R_VHF3_STANDBY_FREQUENCY",
        AtsuRmpVar = "L:A32NX_ATSU_RMP_FREQUENCY", RmpNavVar = "L:A32NX_RMP_L_NAV_BUTTON_SELECTED",
        RmpVorActVar = "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_VOR", RmpVorStbyVar = "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_VOR",
        RmpVorCrsVar = "L:A32NX_RMP_L_SAVED_COURSE_VOR", RmpIlsActVar = "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ILS",
        RmpIlsStbyVar = "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ILS", RmpIlsCrsVar = "L:A32NX_RMP_L_SAVED_COURSE_ILS",
        RmpAdfActVar = "L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ADF", RmpAdfStbyVar = "L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ADF",
        LsCourseVar = "L:A32NX_FM_LS_COURSE";
    internal static void AppRmp(string what, double data) { AppSend("RMP:" + what, data); }

    // STBY NAV's state of RMP 1 that the A32NX keeps in its display only: the VHF to go back to when NAV is let go,
    // and the course shown in the standby window: in mode crsMode while the standby is still crsStby
    static int rmpLastVhf = 1, crsMode;
    static double crsStby;
    static readonly object crsLock = new object();

    // what the mode shows: 0 a VHF, 1 VOR, 2 ILS, 3 GLS or MLS, 5 ADF (the A32NX's transceiver types)
    static int RmpKind(int mode) { return mode == 6 ? 1 : mode == 7 ? 2 : mode == 8 || mode == 9 ? 3 : mode == 10 ? 5 : 0; }
    static double RmpNavAct(int kind) { return V(kind == 1 ? "_RMP_VOR_ACT" : kind == 2 ? "_RMP_ILS_ACT" : "_RMP_ADF_ACT"); }
    static double RmpNavStby(int kind) { return V(kind == 1 ? "_RMP_VOR_STBY" : kind == 2 ? "_RMP_ILS_STBY" : "_RMP_ADF_STBY"); }
    static double RmpCourse(int kind) { return V(kind == 1 ? "_RMP_VOR_CRS" : "_RMP_ILS_CRS"); }
    static bool RmpCourseShown(int mode, int kind)
    {
        if (kind != 1 && kind != 2) return false;
        lock (crsLock) return crsMode == mode && crsStby == RmpNavStby(kind);
    }
    // the transponder code as the ATC panel shows it, from its BCO16 value (0x1200 is 1200); empty for none
    static string XpdrText(double bco)
    {
        if (double.IsNaN(bco) || bco < 0 || bco > 0x7777) return "";
        string s = ((int)Math.Round(bco)).ToString("X4", CultureInfo.InvariantCulture);
        foreach (char ch in s) if (ch > '7') return "";
        return s;
    }
    // a frequency as the RMP shows it: MHz with three decimals, kHz with one (ADF), DATA for none
    static string RmpFreqText(double hz)
    {
        if (!(hz > 0)) return "DATA";
        return hz >= 108e6 ? (hz / 1e6).ToString("000.000", CultureInfo.InvariantCulture) : (hz / 1e3).ToString("0.0", CultureInfo.InvariantCulture);
    }
    // an ADF frequency (Hz) as ADF_ACTIVE_SET takes it (the sim's Avionics.Utils.make_adf_bcd32)
    internal static double AdfBcd32(double hz)
    {
        int i = (int)Math.Floor(hz / 100);
        return (double)((i % 10 | i / 10 % 10 << 4 | i / 100 % 10 << 8 | i / 1000 % 10 << 12 | i / 10000 % 10 << 16) << 12);
    }

    // the VHF RMP 1 shows, and its frequencies in Hz
    static int RmpVhf() { int m = (int)Math.Round(V("_RMP_MODE")); return m == 2 || m == 3 ? m : 1; }
    static double RmpActHz(int n) { return Math.Round(V("_COM" + n + "_ACT") * 1e6); }
    static double RmpStbyHz(int n) { return n == 1 ? Math.Round(V("_COM1_STBY") * 1e6) : Math.Round(V("_RMP_STBY" + n)); }
    static void RmpSetAct(int n, double hz) { Command(n == 1 ? "COM_RADIO_SET_HZ" : "COM" + n + "_RADIO_SET_HZ", hz); }
    static void RmpSetStby(int n, double hz) { Command(n == 1 ? "COM_STBY_RADIO_SET_HZ" : n == 2 ? RmpStby2Var : RmpStby3Var, hz); }

    // on the SimConnect thread
    static void Rmp(string what, double data)
    {
        int n = RmpVhf(), mode = (int)Math.Round(V("_RMP_MODE")), kind = RmpKind(mode);
        bool nav = V("_RMP_NAV") > 0.5;
        if (mode >= 1 && mode <= 3) rmpLastVhf = mode;
        switch (what)
        {
            case "MODE": Command(RmpModeVar, data); rmpLastVhf = (int)data; break;
            case "NAV":
                if (nav && kind != 0) Command(RmpModeVar, rmpLastVhf);
                Command(RmpNavVar, nav ? 0 : 1);
                break;
            case "NAVMODE": if (nav) Command(RmpModeVar, data); break;
            case "ACT": if (kind == 0 && data >= 118e6 && data < 137e6) RmpSetAct(n, data); break;
            case "STBY":
                // only what fits what the window shows now (it may have changed while the frequency was typed)
                if (kind == 0) { if (data >= 118e6 && data < 137e6) RmpSetStby(n, data); }
                else if (kind == 1 && data >= 108e6 && data < 118e6) Command(RmpVorStbyVar, data);
                else if (kind == 2 && data >= 108e6 && data < 112e6) Command(RmpIlsStbyVar, data);
                else if (kind == 5 && data >= 190e3 && data <= 1750e3) Command(RmpAdfStbyVar, data);
                break;
            case "CRS":
                if (RmpCourseShown(mode, kind)) Command(kind == 1 ? RmpVorCrsVar : RmpIlsCrsVar, data);
                break;
            case "SWAP":
            {
                if (kind == 3) return;
                if (kind != 0) { RmpNavSwap(mode, kind, nav); return; }
                double act = RmpActHz(n), stby = RmpStbyHz(n);
                if (n == 3) Command(Rmp2Stby3Var, act);
                else if (act < 1e8 || stby < 1e8) return;   // not read yet
                RmpSetAct(n, stby);
                RmpSetStby(n, act);
                break;
            }
            case "LOAD":
            {
                if (kind != 0) return;   // the A32NX's LOAD works with a VHF shown
                // the offer is an ARINC word (see WordBit) whose value packs the frequency in BCD: 1dd.ddd MHz
                double raw = V("_ATSU_RMP");
                if (Math.Round(V("_RMP_AVAIL")) != 32 || double.IsNaN(raw) || raw < 0 || raw >= 4.0 * 4294967296.0) return;
                long r = (long)raw;
                if (((r >> 32) & 3) != 3) return;   // not in normal operation
                float f = BitConverter.ToSingle(BitConverter.GetBytes((uint)(r & 0xFFFFFFFFL)), 0);
                if (float.IsNaN(f) || float.IsInfinity(f)) return;
                int b = (int)f;
                RmpSetStby(n, 1e8 + 1e7 * (b >> 16 & 7) + 1e6 * (b >> 12 & 15) + 1e5 * (b >> 8 & 15) + 1e4 * (b >> 4 & 15) + 1e3 * (b & 15));
                Command(AtsuRmpVar, 0);
                break;
            }
        }
    }

    // STBY NAV's transfer (see the RMP 1 comment), on the SimConnect thread
    static void RmpNavSwap(int mode, int kind, bool nav)
    {
        if (RmpCourseShown(mode, kind))
        {
            double crs = RmpCourse(kind);
            if (kind == 1) Command("VOR1_SET", crs); else Command(LsCourseVar, crs);
            lock (crsLock) crsMode = 0;
            return;
        }
        double stby = RmpNavStby(kind);
        if (!(stby > 0)) return;   // not read yet
        if (kind != 5) lock (crsLock) { crsMode = mode; crsStby = stby; }
        if (kind == 1) Command("NAV1_RADIO_SET_HZ", stby);
        else if (kind == 2) { if (nav && V("_RMP_R_NAV") > 0.5) Command("NAV3_RADIO_SET_HZ", stby); }
        else Command("ADF_ACTIVE_SET", AdfBcd32(stby));
        Command(kind == 1 ? RmpVorActVar : kind == 2 ? RmpIlsActVar : RmpAdfActVar, stby);
    }

    // ------------------------------------------------------------ ECAM control panel
    // A key of the ECAM control panel (Overhead.Keys) pressed (down) or let go, sent past the panel to what reads
    // it in the A32NX (SystemsHost/index.js), as the panel's own input events are not always listed:
    //   page keys   the SD page is set as the display management computer sets it when one is pressed: that
    //               page, or none when it is the one shown
    //   ALL         held on the panel's hardwired output, which the SD reads (pages cycle while it is held)
    //   EMER CANC, CLR, STS, RCL   held on the panel's hardwired outputs, which the warning system reads (the last three
    //               are keys of the A320v2's panel only)
    //   T.O CONFIG  held in bit 18 of the panel's warning switch word, which the warning system reads
    // What is held stays at least 300 ms, as the panel holds a key's output for the systems to see it.
    static readonly string[] SdPages = { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "APU", "COND", "DOOR", "WHEEL", "FCTL" };
    static readonly Dictionary<string, DateTime> ecpDownAt = new Dictionary<string, DateTime>();
    static readonly List<KeyValuePair<DateTime, string>> ecpLater = new List<KeyValuePair<DateTime, string>>();
    internal static void AppEcp(string key, bool down) { AppSend("ECP:" + key, down ? 1 : 0); }

    // on the SimConnect thread
    static void Ecp(string key, bool down)
    {
        int page = Array.IndexOf(SdPages, key);
        if (page >= 0)
        {
            if (down) Command(SdPageVar, Math.Round(V("_SD_PAGE")) == page ? -1 : page);
            return;
        }
        DateTime t;
        if (down) { ecpDownAt[key] = DateTime.Now; ecpLater.RemoveAll(x => x.Value == key); }
        else if (ecpDownAt.TryGetValue(key, out t) && (DateTime.Now - t).TotalMilliseconds < 300)
        {
            ecpLater.Add(new KeyValuePair<DateTime, string>(t.AddMilliseconds(300), key));
            return;
        }
        EcpOut(key, down);
    }

    static void EcpOut(string key, bool down)
    {
        switch (key)
        {
            case "ALL": Command(EcpAllVar, down ? 1 : 0); break;
            case "EMER_CANC": Command(EcpEmerCancVar, down ? 1 : 0); break;
            case "CLR": Command(EcpClrVar, down ? 1 : 0); break;
            case "STS": Command(EcpStsVar, down ? 1 : 0); break;
            case "RCL": Command(EcpRclVar, down ? 1 : 0); break;
            case "TO_CONFIG": Command(EcpWarnWordVar, WordBit(V("_ECP_WARN_WORD"), 18, down)); break;
        }
    }

    // An ARINC 429 word as the A32NX keeps it in an L variable: the float32 bits of the word's value plus the
    // SSM times 2^32; a discrete word's value is a whole number whose bit n (from 1) is 1 << (n - 1). The word
    // with that bit set or cleared.
    internal static double WordBit(double raw, int bit, bool on)
    {
        if (double.IsNaN(raw) || raw < 0 || raw >= 4.0 * 4294967296.0) raw = 0;
        long r = (long)raw;
        uint u = (uint)(r & 0xFFFFFFFFL);
        long ssm = (r >> 32) & 3;
        float f = BitConverter.ToSingle(BitConverter.GetBytes(u), 0);
        int v = float.IsNaN(f) || float.IsInfinity(f) ? 0 : (int)f;
        v = on ? v | (1 << (bit - 1)) : v & ~(1 << (bit - 1));
        return BitConverter.ToUInt32(BitConverter.GetBytes((float)v), 0) + ssm * 4294967296.0;
    }

    // a switch's position (index from the top) from what the sim keeps (Vars, "_" + key)
    static int SwitchPos(string key)
    {
        double v = V("_" + key);
        switch (key)
        {
            case "BEACON": case "WING": case "RWY_TURNOFF": case "SEAT_BELTS": return v > 0.5 ? 0 : 1;
            case "NAV_LOGO": return 2 - Pos3(v);
            default: return Pos3(v);
        }
    }
    static int Pos3(double v) { return double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(2, (int)Math.Round(v))); }

    // ------------------------------------------------------------ SimConnect
    static void ConnectSim()
    {
        try
        {
            simOpen = false; simTry = DateTime.Now;
            sc = new SimConnect(App, IntPtr.Zero, 0, null, simCfg);
            sc.OnRecvOpen += OnOpen;
            sc.OnRecvQuit += (s, d) => { AppTrace("MSFS closed"); CloseSim(); };
            sc.OnRecvException += (s, d) => { AppTrace("SimConnect exception " + d.dwException + " at param " + d.dwIndex); };
            sc.OnRecvSimobjectData += OnData;
            sc.OnRecvEnumerateInputEvents += OnInputEvents;
        }
        catch (COMException) { sc = null; simCfg ^= 1; }
    }

    static void OnOpen(SimConnect s, SIMCONNECT_RECV_OPEN d)
    {
        simOpen = true;
        AppTrace("connected to MSFS");
        if (g1000) { OpenG1000(s); return; }
        if (a380) { OpenA380(s); return; }
        if (b747) { OpenB747(s); return; }
        for (int i = 0; i < Vars.Count; i++)
            s.AddToDataDefinition(Def.Num, Vars.List[i, 1], Vars.List[i, 2], SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        s.RegisterDataDefineStruct<NumData>(Def.Num);
        MapCommands(s);
        s.RequestDataOnSimObject(Req.Num, Def.Num, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0);
    }

    static void OnData(SimConnect s, SIMCONNECT_RECV_SIMOBJECT_DATA d)
    {
        if (d.dwRequestID == (uint)Req.Num) { num = ((NumData)d.dwData[0]).v; haveData = true; }
        else if (d.dwRequestID == (uint)Req.G1000) { apNow = ((G1000Data)d.dwData[0]).v; haveData = true; }
        else if (d.dwRequestID == (uint)Req.A380) { a380Now = ((A380Data)d.dwData[0]).v; haveData = true; }
        else if (d.dwRequestID == (uint)Req.B747) { b747Now = ((B747Data)d.dwData[0]).v; haveData = true; }
    }

    static void CloseSim()
    {
        try { if (sc != null) sc.Dispose(); } catch { }
        sc = null; haveData = false; haveG1000 = false;
    }

    // ------------------------------------------------------------ the 747-8
    // What its panel shows (B747): the levers as the Working Title avionics keep them (a thrust lever in percent, reverse
    // below 0 down to -25; the speed brake lever 0 .. 16384), as the sim's own throttles are what the avionics command.
    internal const int B747Count = 53;
    static readonly string[,] B747Vars = {
        {"LEVER_1", "L:WT_Virtual_Throttle_Lever_Pos_1", "percent"}, {"LEVER_2", "L:WT_Virtual_Throttle_Lever_Pos_2", "percent"},
        {"LEVER_3", "L:WT_Virtual_Throttle_Lever_Pos_3", "percent"}, {"LEVER_4", "L:WT_Virtual_Throttle_Lever_Pos_4", "percent"},
        {"SPEEDBRAKE", "L:WT_SPEEDBRAKE_LEVER_POS", "number"}, {"ARMED", "SPOILERS ARMED", "bool"},
        {"FLAPS", "FLAPS HANDLE INDEX", "number"},
        {"ENGINES", "NUMBER OF ENGINES", "number"}, {"SPAN", "WING SPAN", "feet"},      // whether it is a 747-8 (B747.Found)
        {"LAND_1", "LIGHT LANDING:1", "bool"}, {"LAND_2", "LIGHT LANDING:2", "bool"}, {"LAND_3", "LIGHT LANDING:3", "bool"}, {"LAND_4", "LIGHT LANDING:4", "bool"},
        {"TAXI_1", "LIGHT TAXI:1", "bool"}, {"TAXI_2", "LIGHT TAXI:2", "bool"}, {"TAXI_3", "LIGHT TAXI:3", "bool"},      // runway turnoff L, R; taxi
        {"BEACON_1", "LIGHT BEACON:1", "bool"}, {"BEACON_2", "LIGHT BEACON:2", "bool"},                                  // lower, upper
        {"NAV", "LIGHT NAV", "bool"}, {"STROBE", "LIGHT STROBE", "bool"}, {"WING", "LIGHT WING", "bool"}, {"LOGO", "LIGHT LOGO", "bool"},
        {"GEAR", "GEAR HANDLE POSITION", "bool"}, {"GROUND", "SIM ON GROUND", "bool"},
        {"AUTOBRAKE", "AUTO BRAKE SWITCH CB", "number"},      // 0 RTO, 1 OFF or DISARM, 2 .. 5 for 1 .. 4, 6 MAX AUTO
        {"COM_1", "COM ACTIVE FREQUENCY:1", "KHz"}, {"COM_2", "COM ACTIVE FREQUENCY:2", "KHz"}, {"COM_3", "COM ACTIVE FREQUENCY:3", "KHz"},
        {"STBY_1", "COM STANDBY FREQUENCY:1", "KHz"}, {"STBY_2", "COM STANDBY FREQUENCY:2", "KHz"}, {"STBY_3", "COM STANDBY FREQUENCY:3", "KHz"},
        {"MIC_1", "COM TRANSMIT:1", "bool"}, {"MIC_2", "COM TRANSMIT:2", "bool"}, {"MIC_3", "COM TRANSMIT:3", "bool"},
        {"FUEL_1", "FUELSYSTEM VALVE SWITCH:5", "bool"}, {"FUEL_2", "FUELSYSTEM VALVE SWITCH:6", "bool"},      // the engines' valves
        {"FUEL_3", "FUELSYSTEM VALVE SWITCH:7", "bool"}, {"FUEL_4", "FUELSYSTEM VALVE SWITCH:8", "bool"},
        {"SEAT", BeltsVar, "number"}, {"TRIM", "RUDDER TRIM", "degrees"},      // 0 OFF, 1 AUTO, 2 ON; + nose right
        {"PARK", "BRAKE PARKING POSITION", "bool"}, {"SIGNS", "CABIN SEATBELTS ALERT SWITCH", "bool"},
        {"TRIM_SW", "L:XMLVAR_RudderTrim_Switch_1", "number"},      // the cockpit's rudder trim knob: 0 left, 1 let go, 2 right
        {"ROLL", "AILERON TRIM", "degrees"}, {"ROLL_SW", "L:XMLVAR_AileronTrim_Switch_1", "number"},      // + right wing down; as the rudder's
        {"CODE", "TRANSPONDER CODE:1", "number"}, {"XPDR", "L:XMLVAR_Transponder_Mode", "number"},      // 0 STBY and ALT RPTG OFF, 1 XPNDR, 2 TA, 3 TA/RA
        {"XPDR_STATE", "TRANSPONDER STATE:1", "enum"}, {"AIRSPACE", "L:XMLVAR_ATC_AIRSPACE_MODE_ABV_BLW", "number"},      // 1 standby; 0 ABV, 1 N, 2 BLW
        {"STAB", "ELEVATOR TRIM POSITION", "degrees"}, {"STAB_SW", "L:XMLVAR_ElevatorTrim_Switch_1", "number"},      // the yoke's switch: 0 nose down, 1 let go, 2 nose up
        {"AP", "AUTOPILOT MASTER", "bool"}, {"AP_WARN", "L:WT_Boeing_Autopilot_Disconnected", "bool"},      // the warning after it went off
    };
    internal const string BeltsVar = "L:WT_SEAT_BELTS_MODE";
    static bool b747;
    static double[] b747Now = new double[B747Count];

    static void OpenB747(SimConnect s)
    {
        for (int i = 0; i < B747Count; i++)
            s.AddToDataDefinition(Def.B747, B747Vars[i, 1], B747Vars[i, 2], SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        s.RegisterDataDefineStruct<B747Data>(Def.B747);
        MapCommands(s);
        s.RequestDataOnSimObject(Req.B747, Def.B747, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
    }

    // ------------------------------------------------------------ the A380X
    // What its panel shows (A380). The commands are sent as the A320's (MapCommands): the A380X takes the same events.
    internal const int A380Count = 68;
    static readonly string[,] A380Vars = {
        {"TLA_1", "L:A32NX_AUTOTHRUST_TLA:1", "number"}, {"TLA_2", "L:A32NX_AUTOTHRUST_TLA:2", "number"},
        {"TLA_3", "L:A32NX_AUTOTHRUST_TLA:3", "number"}, {"TLA_4", "L:A32NX_AUTOTHRUST_TLA:4", "number"},
        {"MASTER_1", "FUELSYSTEM VALVE SWITCH:1", "bool"}, {"MASTER_2", "FUELSYSTEM VALVE SWITCH:2", "bool"},
        {"MASTER_3", "FUELSYSTEM VALVE SWITCH:3", "bool"}, {"MASTER_4", "FUELSYSTEM VALVE SWITCH:4", "bool"},
        {"ATHR_STATUS", "L:A32NX_AUTOTHRUST_STATUS", "number"},
        {"ENGINES", "NUMBER OF ENGINES", "number"},     // the panel waits until the aircraft has four
        {"SPLR_ARMED", "L:A32NX_SPOILERS_ARMED", "number"}, {"SPLR_HANDLE", "L:A32NX_SPOILERS_HANDLE_POSITION", "number"},
        {"FLAPS", "L:A32NX_FLAPS_HANDLE_INDEX", "number"}, {"PARK", "L:A32NX_PARK_BRAKE_LEVER_POS", "number"},
        {"PITCH", "ELEVATOR TRIM POSITION", "degrees"},   // + nose up
        // what the rudder trim window shows (RUD_TEXT): SEC 1's word, or SEC 3's when bit 28 of SEC 1's status is off
        {"_SEC1", "L:A32NX_SEC_1_RUDDER_STATUS_WORD", "number"},
        {"_RUD1", "L:A32NX_SEC_1_RUDDER_ACTUAL_POSITION", "number"}, {"_RUD3", "L:A32NX_SEC_3_RUDDER_ACTUAL_POSITION", "number"},
        // overhead switches: 0 ON, 1 AUTO (NOSE: 0 T.O, 1 TAXI), 2 OFF, or the light itself; the seat belt signs
        {"SW_STROBE", "L:LIGHTING_STROBE_0", "number"}, {"SW_BEACON", "LIGHT BEACON", "bool"}, {"SW_NAV", "LIGHT NAV", "bool"},
        {"SW_LOGO", "L:LIGHTING_LOGO_0", "number"}, {"SW_WING", "LIGHT WING", "bool"}, {"SW_RWY_TURNOFF", "LIGHT TAXI:2", "bool"},
        {"SW_LAND", "LIGHT LANDING:2", "bool"}, {"SW_NOSE", "L:LIGHTING_LANDING_1", "number"},
        {"SW_SEAT_BELTS", SeatBeltVar, "number"}, {"SW_NO_SMOKING", NoPedVar, "number"},
        {"SEAT_SIGN", "CABIN SEATBELTS ALERT SWITCH", "bool"},
        // landing gear panel, ENG START
        {"GEAR_HANDLE", "L:A32NX_GEAR_HANDLE_POSITION", "number"}, {"GEAR_N", "GEAR POSITION:0", "percent over 100"},
        {"GEAR_L", "GEAR POSITION:1", "percent over 100"}, {"GEAR_R", "GEAR POSITION:2", "percent over 100"},
        {"RTO_ARMED", "L:A32NX_AUTOBRAKES_RTO_ARMED", "number"}, {"AB_MODE", AutoBrakeVar, "number"},   // 0 DISARM, BTV, LO, 2, 3, 5 HI
        {"ANTISKID", "ANTISKID BRAKES ACTIVE", "bool"}, {"BRK_ACC", "L:A32NX_HYD_BRAKE_ALTN_ACC_PRESS", "number"},
        {"BRK_L", "L:A32NX_HYD_BRAKE_ALTN_LEFT_PRESS", "number"}, {"BRK_R", "L:A32NX_HYD_BRAKE_ALTN_RIGHT_PRESS", "number"},
        {"ENG_MODE", ModeSelVar, "number"}, {"AC_SHED", "L:A32NX_ELEC_AC_ESS_SHED_BUS_IS_POWERED", "number"},
        {"DC_ESS", "L:A32NX_ELEC_DC_ESS_BUS_IS_POWERED", "number"},
        // ECAM control panel: the page asked for (-1 none), the panel failed, a failure to clear; the STATUS page's own pages
        {"SD_PAGE", SdPageVar, "number"}, {"ECP_FAILED", "L:A32NX_FWS_ECP_FAILED", "number"}, {"ECAM_FAIL", "L:A32NX_ECAM_FAILURE_ACTIVE", "number"},
        {"STS_MORE", StsMoreVar, "number"}, {"STS_MORE_AVAIL", "L:A32NX_ECAM_SD_STS_MORE_AVAILABLE", "number"},
        {"STS_PAGE", StsPageVar, "number"}, {"STS_PAGES", "L:A32NX_ECAM_SD_STS_NUMBER_OF_PAGES", "number"},
        // the RMPs' VHF frequencies and modes (0 a frequency, 1 DATA, 2 EMER), RMP 1's call keys and state (2 on), the transponder
        {"ACT_1", "L:FBW_RMP_FREQUENCY_ACTIVE_1", "Frequency BCD32"}, {"ACT_2", "L:FBW_RMP_FREQUENCY_ACTIVE_2", "Frequency BCD32"},
        {"ACT_3", "L:FBW_RMP_FREQUENCY_ACTIVE_3", "Frequency BCD32"}, {"STBY_1", "L:FBW_RMP_FREQUENCY_STANDBY_1", "Frequency BCD32"},
        {"STBY_2", "L:FBW_RMP_FREQUENCY_STANDBY_2", "Frequency BCD32"}, {"STBY_3", "L:FBW_RMP_FREQUENCY_STANDBY_3", "Frequency BCD32"},
        {"ACTM_1", "L:FBW_RMP_MODE_ACTIVE_1", "number"}, {"ACTM_2", "L:FBW_RMP_MODE_ACTIVE_2", "number"}, {"ACTM_3", "L:FBW_RMP_MODE_ACTIVE_3", "number"},
        {"STBYM_1", "L:FBW_RMP_MODE_STANDBY_1", "number"}, {"STBYM_2", "L:FBW_RMP_MODE_STANDBY_2", "number"}, {"STBYM_3", "L:FBW_RMP_MODE_STANDBY_3", "number"},
        {"TX_1", "L:A380X_RMP_1_VHF_TX_1", "number"}, {"TX_2", "L:A380X_RMP_1_VHF_TX_2", "number"}, {"TX_3", "L:A380X_RMP_1_VHF_TX_3", "number"},
        {"RMP_STATE", "L:A380X_RMP_1_STATE", "number"},
        {"XPDR", "TRANSPONDER CODE:1", "Bco16"}, {"XPDR_STATE", "TRANSPONDER STATE:1", "enum"}, {"IDENT", "TRANSPONDER IDENT:1", "bool"},
    };
    internal const string Btn = "L:A32NX_BTN_";        // an ECAM key held: 1
    const string StsPageVar = "L:A32NX_ECAM_SD_STS_PAGE_TO_SHOW", StsMoreVar = "L:A32NX_ECAM_SD_MORE_SHOWN";
    const string SeatBeltVar = "L:XMLVAR_SWITCH_OVHD_INTLT_SEATBELT_Position";
    internal const string AutoBrakeVar = "L:A32NX_AUTOBRAKES_SELECTED_MODE", RtoVar = "L:A32NX_OVHD_AUTOBRK_RTO_ARM_IS_PRESSED";

    // an overhead switch put to position to (from the top), as the A380X's own switch does it; signs: the seat belt signs are on
    static bool signsAsked;
    static int signsAt = Environment.TickCount - 5000;
    internal static void A380Switch(string key, int to, bool signs)
    {
        if (unchecked(Environment.TickCount - signsAt) < 500) signs = signsAsked;      // the sim's reading lags behind a toggle
        switch (key)
        {
            case "STROBE": case "LOGO": AppSend("B:LIGHTING_" + key + "_0", to); break;
            case "NAV": AppSend("NAV_LIGHTS_SET:0", 1 - to); break;
            case "LAND": AppSend("LANDING_LIGHTS_SET:2", 1 - to); break;
            case "NO_SMOKING": AppSend(NoPedVar, to); break;
            case "SEAT_BELTS":
                AppSend(SeatBeltVar, to);                 // at AUTO the A380X works the signs itself
                if (to == 0 && !signs || to == 2 && signs)
                {
                    AppSend("CABIN_SEATBELTS_ALERT_SWITCH_TOGGLE", 0);
                    signsAsked = !signs; signsAt = Environment.TickCount;
                }
                break;
            default: AppSwitch(key, 0, to); break;        // BEACON, WING, RWY_TURNOFF, NOSE: as the A320's
        }
    }

    // An ECAM page key: its page, or none when it is the one shown, as the cockpit's key does it. STS and MORE work the STATUS
    // page's own pages by H: events there, which a panel cannot send: what the A380X's FwsSystemDisplayLogic does at them is
    // done here instead.
    const int Sts = 14;
    static int pageAsked, pageAt = Environment.TickCount - 5000;
    internal static void A380Page(int page)
    {
        if (page != Sts && A380.N("ECP_FAILED") > 0.5) return;
        bool shown = A380PageShown() == page;
        if (!shown) { A380SetPage(page); return; }
        if (page == Sts)
        {
            int at = (int)Math.Round(A380.N("STS_PAGE"));
            if (at + 2 <= A380.N("STS_PAGES")) { AppSend(StsPageVar, at + 1); return; }
            AppSend(StsPageVar, 0);
            AppSend(StsMoreVar, 0);
        }
        A380SetPage(-1);
    }
    static int A380PageShown()        // the sim's reading lags behind what was just asked for
    {
        return unchecked(Environment.TickCount - pageAt) < 300 ? pageAsked : (int)Math.Round(A380.N("SD_PAGE"));
    }
    static void A380SetPage(int page) { pageAsked = page; pageAt = Environment.TickCount; AppSend(SdPageVar, page); }
    internal static void A380More()
    {
        if (A380PageShown() != Sts) return;
        bool more = A380.N("STS_MORE") > 0.5, any = A380.N("STS_MORE_AVAIL") > 0.5;
        if (any) AppSend(StsPageVar, 0);
        AppSend(StsMoreVar, any && !more ? 1 : 0);
    }

    // ENG START: 0 CRANK, 1 NORM, 2 IGN START
    internal static void A380EngMode(int m)
    {
        AppSend(ModeSelVar, m);
        if (m == 0) AppSend("TURBINE_IGNITION_SWITCH_SET", 0);
        else for (int e = 1; e <= 4; e++) AppSend("TURBINE_IGNITION_SWITCH_SET" + e, m);
    }

    internal const string AthrDiscVar = "L:A32NX_AUTOTHRUST_DISCONNECT";   // 1 while a lever's red button is held
    static bool a380;
    static double[] a380Now = new double[A380Count];

    static void OpenA380(SimConnect s)
    {
        for (int i = 0; i < A380Count; i++)
            s.AddToDataDefinition(Def.A380, A380Vars[i, 1], A380Vars[i, 2], SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        s.RegisterDataDefineStruct<A380Data>(Def.A380);
        MapCommands(s);
        s.RequestDataOnSimObject(Req.A380, Def.A380, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
    }

    // ------------------------------------------------------------ the Skyhawk's G1000
    // Its controls are the aircraft's own input events (AS1000_PFD_1_* and AS1000_MFD_1_*, SkyhawkForm), listed like
    // the A320's and set as "B:name". Until the list has them (no aircraft loaded yet, or another one) the panel
    // waits (haveG1000) and the list is asked for again; an aircraft loaded later has events of its own, so the list
    // starts afresh then. An autopilot key's event is set to the state the key would bring, so the modes are read:
    // each as the cockpit's key reads it. The rest is what the switches, levers and standby instruments under the
    // units show (Lower), read the same way; the cabin heat and air levers are only known by their input events,
    // which are asked for twice a second.
    internal const int G1000Count = 51;
    static readonly string[,] G1000Vars = {
        {"AP", "AUTOPILOT MASTER", "bool"}, {"FD", "AUTOPILOT FLIGHT DIRECTOR ACTIVE", "bool"}, {"HDG", "AUTOPILOT HEADING LOCK", "bool"},
        {"ALT", "AUTOPILOT ALTITUDE LOCK", "bool"}, {"NAV", "AUTOPILOT NAV1 LOCK", "bool"}, {"VNV", "L:XMLVAR_VNAVButtonValue", "bool"},
        {"APR", "AUTOPILOT APPROACH HOLD", "bool"}, {"BC", "AUTOPILOT BACKCOURSE HOLD", "bool"}, {"VS", "AUTOPILOT VERTICAL HOLD", "bool"},
        {"FLC", "AUTOPILOT FLIGHT LEVEL CHANGE", "bool"},
        {"BCN", "LIGHT BEACON", "bool"}, {"LAND", "LIGHT LANDING", "bool"}, {"TAXI", "LIGHT TAXI", "bool"},
        {"NAVL", "LIGHT NAV", "bool"}, {"STRB", "LIGHT STROBE", "bool"},
        {"PUMP", "GENERAL ENG FUEL PUMP SWITCH EX1:1", "enum"}, {"PITOT", "PITOT HEAT SWITCH:1", "bool"},
        {"MAGL", "RECIP ENG LEFT MAGNETO:1", "bool"}, {"MAGR", "RECIP ENG RIGHT MAGNETO:1", "bool"}, {"STARTER", "GENERAL ENG STARTER:1", "bool"},
        {"THR", "GENERAL ENG THROTTLE LEVER POSITION:1", "percent"}, {"MIX", "GENERAL ENG MIXTURE LEVER POSITION:1", "percent"},
        {"FLAPS", "FLAPS HANDLE PERCENT", "percent"}, {"FLAPDEG", "TRAILING EDGE FLAPS LEFT ANGLE", "degrees"},
        {"TRIM", "ELEVATOR TRIM PCT", "percent"}, {"PARK", "BRAKE PARKING POSITION", "bool"},
        {"ASTAT", "ALTERNATE STATIC SOURCE OPEN", "bool"},
        {"IAS", "AIRSPEED INDICATED", "knots"}, {"TASCAL", "AIRSPEED TRUE CALIBRATE", "degrees"},
        {"PITCH", "ATTITUDE INDICATOR PITCH DEGREES", "degrees"}, {"BANK", "ATTITUDE INDICATOR BANK DEGREES", "degrees"},
        {"BARS", "ATTITUDE BARS POSITION", "percent"}, {"SUCT", "SUCTION PRESSURE", "inhg"},
        {"ALTIM", "INDICATED ALTITUDE:2", "feet"}, {"BAROHG", "KOHLSMAN SETTING HG:2", "inhg"}, {"BAROMB", "KOHLSMAN SETTING MB:2", "millibars"},
        {"COM1T", "COM TRANSMIT:1", "bool"}, {"COM1R", "COM RECEIVE:1", "bool"}, {"COM2T", "COM TRANSMIT:2", "bool"}, {"COM2R", "COM RECEIVE:2", "bool"},
        {"SPKR", "SPEAKER ACTIVE", "bool"}, {"MKR", "MARKER BEACON TEST MUTE", "bool"}, {"HISENS", "MARKER BEACON SENSITIVITY HIGH", "bool"},
        {"DMES", "DME SOUND", "bool"}, {"NAV1S", "NAV SOUND:1", "bool"}, {"NAV2S", "NAV SOUND:2", "bool"}, {"ADFS", "ADF SOUND", "bool"},
        {"ICSMODE", "INTERCOM MODE", "enum"}, {"ICSON", "INTERCOM SYSTEM ACTIVE", "bool"}, {"AUDVOL", "AUDIO PANEL VOLUME", "percent"},
        {"BACKUP", "L:AS1000_MID_Display_Backup_Active", "bool"},
    };
    const string G1000Probe = "AS1000_PFD_1_Softkey_1";   // an aircraft with it has the G1000
    enum SysEvent { AircraftLoaded = 1 }
    static bool g1000, haveG1000;
    static double[] apNow = new double[G1000Count];
    static double cabinHeat, cabinAir;
    static DateTime cabinAsked;

    static bool G1000On(string key)
    {
        for (int i = 0; i < G1000Count; i++) if (G1000Vars[i, 0] == key) return apNow[i] > 0.5;
        return false;
    }

    static void OpenG1000(SimConnect s)
    {
        for (int i = 0; i < G1000Count; i++)
            s.AddToDataDefinition(Def.G1000, G1000Vars[i, 1], G1000Vars[i, 2], SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        s.RegisterDataDefineStruct<G1000Data>(Def.G1000);
        s.OnRecvGetInputEvent += delegate (SimConnect x, SIMCONNECT_RECV_GET_INPUT_EVENT d)
        {
            if (d.Value == null || d.Value.Length == 0 || !(d.Value[0] is double)) return;
            if (d.dwRequestID == (uint)Req.CabinHeat) cabinHeat = (double)d.Value[0];
            else if (d.dwRequestID == (uint)Req.CabinAir) cabinAir = (double)d.Value[0];
        };
        s.OnRecvEventFilename += delegate (SimConnect x, SIMCONNECT_RECV_EVENT_FILENAME d)
        {
            if (d.uEventID != (uint)SysEvent.AircraftLoaded) return;
            AppTrace("aircraft loaded");
            inputHash.Clear();
            inputAsked = DateTime.Now;   // asked for in a moment, by G1000Pump
        };
        s.SubscribeToSystemEvent(SysEvent.AircraftLoaded, "AircraftLoaded");
        inputHash.Clear();
        inputWaiting.Clear();
        inputAsked = DateTime.Now;
        s.EnumerateInputEvents(Req.InputEvents);
        s.RequestDataOnSimObject(Req.G1000, Def.G1000, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
    }

    static void G1000Pump()
    {
        haveG1000 = sc != null && simOpen && inputHash.ContainsKey(G1000Probe);
        if (haveG1000 && (DateTime.Now - cabinAsked).TotalMilliseconds >= 500)
        {
            cabinAsked = DateTime.Now;
            ulong hash;
            if (inputHash.TryGetValue("PASSENGER_Cabin_Heat_1", out hash)) sc.GetInputEvent(Req.CabinHeat, hash);
            if (inputHash.TryGetValue("PASSENGER_Cabin_Air_1", out hash)) sc.GetInputEvent(Req.CabinAir, hash);
        }
        if (haveG1000 || sc == null || !simOpen || (DateTime.Now - inputAsked).TotalSeconds < 3) return;
        inputAsked = DateTime.Now;
        sc.EnumerateInputEvents(Req.InputEvents);
    }

    // ------------------------------------------------------------ derived values
    internal static double V(string n) { return num[idx[n]]; }

    // FlyByWire ARINC 429 word: SSM in bits 32-33, float32 value in the low 32 bits.
    // Returns NaN unless the SSM is "normal operation".
    internal static double A(string n) { return Word(num[idx[n]]); }
    static double Word(double raw)
    {
        if (double.IsNaN(raw) || raw < 0) return double.NaN;
        ulong w = (ulong)raw;
        if (((w >> 32) & 3) != 3) return double.NaN;
        return BitConverter.ToSingle(BitConverter.GetBytes((uint)(w & 0xFFFFFFFF)), 0);
    }

    // pitch trim (THS) in degrees, + nose up. FCDC 1 sends it + nose DOWN (FBW's F/CTL page shows DN for
    // a positive value); without a valid FCDC word the sim's elevator trim is used
    const double SimTrimSign = 1;
    internal static double PitchTrimUp()
    {
        double f = A("_ETRIM");
        if (!double.IsNaN(f)) return -f;
        double s = V("_ETRIM_S");
        return double.IsNaN(s) ? 0 : SimTrimSign * s;
    }

    // What the cockpit's pitch trim scale reads. In the FBW model the scale ring is driven by the trim wheel
    // percentage (0 % = 4 DN .. 100 % = 13.5 UP) through a 36 frame animation keyed at THS -4, 0, +4 and 13.5 deg
    // (frames 1, 9, 17, 36) with eased motion in between, so between those keys the ring shows up to ~0.3 deg more
    // or less than the THS. TrimRing is the ring angle per frame (deg, from the model's animation); its marks are
    // evenly spaced, so the reading is linear in ring angle between the keys.
    static readonly double[] TrimRing = {
        62.696, 54.5197, 46.0672, 37.4198, 28.6717, 19.9235, 11.2762, 2.8236, -5.3527, -13.5023, -21.9254, -30.5412,
        -39.2567, -47.9721, -56.5879, -65.011, -73.1607, -79.4009, -86.2131, -93.6246, -101.6478, -110.2731, -119.4625, -129.1442,
        -139.2112, -149.5243, -159.9222, -170.2353, -180.3023, -189.984, -199.1734, -207.7987, -215.8219, -223.2334, -230.0456, -236.2859 };
    static readonly int[] TrimKeyFrame = { 1, 9, 17, 36 };
    static readonly double[] TrimKeyDeg = { -4, 0, 4, 13.5 };
    internal static double TrimScale(double pct)
    {
        double f = 1 + 35 * Math.Max(0, Math.Min(100, pct)) / 100;   // frame, 1 .. 36
        int i = Math.Min(35, (int)Math.Floor(f));
        double ang = TrimRing[i - 1] + (TrimRing[i] - TrimRing[i - 1]) * (f - i);
        for (int k = 0; k < 3; k++)
        {
            double a0 = TrimRing[TrimKeyFrame[k] - 1], a1 = TrimRing[TrimKeyFrame[k + 1] - 1];
            if (k == 2 || ang >= a1)
                return TrimKeyDeg[k] + (TrimKeyDeg[k + 1] - TrimKeyDeg[k]) * (a0 - ang) / (a0 - a1);
        }
        return 0;
    }

    // the values the control column reads (Pedestal): the raw ones plus the texts. The ones that drift all the time
    // in flight are kept to well under a pixel of what is drawn from them (a needle's tip, a lever), so the window
    // repaints when something it shows moves, not with the sim's noise.
    static readonly Dictionary<string, double> Steps = new Dictionary<string, double> {
        { "TLA_1", 0.01 }, { "TLA_2", 0.01 },                               // degrees: a lever moves 0.08 px
        { "BRK_ACC_PSI", 5 }, { "BRK_L_PSI", 5 }, { "BRK_R_PSI", 5 } };    // psi: a needle's tip moves 0.13 px at most
    static Dictionary<string, object> Compute()
    {
        Dictionary<string, object> o = new Dictionary<string, object>();
        for (int i = 0; i < Vars.Count; i++)
        {
            string name = Vars.List[i, 0];
            if (name[0] == '_') continue;
            double step;
            o[name] = Steps.TryGetValue(name, out step) && !double.IsNaN(num[i]) ? Math.Round(num[i] / step) * step : num[i];
        }

        // RMP 1: what it shows (RMP_KIND, see RmpKind) and its two windows (DATA for no frequency, as its display
        // shows it; C-ddd for a course), its lights: the mode selected, NAV, SEL (a VHF of another RMP selected on
        // it, or VHF 1 on RMP 2), LOAD (an offer to load)
        int vhf = RmpVhf(), mode = (int)Math.Round(V("_RMP_MODE")), kind = RmpKind(mode);
        bool crs = RmpCourseShown(mode, kind);
        o["RMP_MODE"] = (double)mode;
        o["RMP_KIND"] = (double)kind;
        o["RMP_CRS"] = crs ? 1.0 : 0.0;
        o["RMP_NAV"] = V("_RMP_NAV") > 0.5 ? 1.0 : 0.0;
        if (kind == 0) { o["RMP_ACT_TEXT"] = RmpFreqText(RmpActHz(vhf)); o["RMP_STBY_TEXT"] = RmpFreqText(RmpStbyHz(vhf)); }
        else if (kind == 3) { o["RMP_ACT_TEXT"] = "808.080"; o["RMP_STBY_TEXT"] = "808.080"; }
        else
        {
            o["RMP_ACT_TEXT"] = RmpFreqText(RmpNavAct(kind));
            double c = RmpCourse(kind);
            o["RMP_STBY_TEXT"] = crs ? "C-" + Math.Abs(Math.Round(double.IsNaN(c) ? 0 : c)).ToString("000", CultureInfo.InvariantCulture) : RmpFreqText(RmpNavStby(kind));
        }
        o["RMP_SEL"] = mode == 2 || mode == 3 || Math.Round(V("_RMP_R_MODE")) == 1 ? 1.0 : 0.0;
        o["RMP_LOAD"] = Math.Round(V("_RMP_AVAIL")) == 32 ? 1.0 : 0.0;
        double rt = Math.Abs(V("_RUD_TRIM")) > 0.001 ? V("_RUD_TRIM") : V("_RUD_TRIM_STD");
        o["RUD_TRIM_TEXT"] = (rt < -0.05 ? "L" : "R") + " " + Math.Abs(rt).ToString("0.0", CultureInfo.InvariantCulture);
        o["XPDR_TEXT"] = XpdrText(V("_XPDR"));
        // what the pitch trim scale reads: from the trim wheel, else the THS itself
        double wheel = V("_TRIMWHL");
        o["TRIM_SCALE"] = Math.Round(double.IsNaN(wheel) ? PitchTrimUp() : TrimScale(wheel), 2);
        o["TLA_1_TEXT"] = Detent(V("TLA_1"));
        o["TLA_2_TEXT"] = Detent(V("TLA_2"));
        // overhead: each switch's position
        foreach (Overhead.Sw s in Overhead.Switches) o["SW_" + s.Key] = (double)SwitchPos(s.Key);
        return o;
    }

    static string Detent(double tla)
    {
        if (tla >= 44) return "TOGA";
        if (tla >= 34) return "FLX/MCT";
        if (tla >= 24) return "CL";
        if (tla > 0.5) return "MAN";
        if (tla > -0.5) return "IDLE";
        return "REV";
    }
}

// ============================================================================================ art
// Draws the A320 panel's artwork when the app starts: the control column (next section) and the logo shown while
// waiting for the sim. Everything is drawn in panel units with a 2x scale transform so the images stay sharp;
// Art scales them to the window.

static partial class A320Art
{
    const float K = 2f; // render scale

    // palette
    static readonly Color Green = Color.FromArgb(255, 58, 232, 84);
    static readonly Color Cyan = Color.FromArgb(255, 32, 206, 255);
    static readonly Color Yellow = Color.FromArgb(255, 255, 236, 40);
    static readonly Color Red = Color.FromArgb(255, 255, 48, 48);
    static readonly Color White = Color.FromArgb(255, 245, 245, 245);
    static readonly Color Bezel = Color.FromArgb(255, 34, 36, 40);
    static readonly Color Sky = Color.FromArgb(255, 30, 150, 236);
    static readonly Color Ground = Color.FromArgb(255, 140, 76, 30);

    const string FontName = "Bahnschrift SemiCondensed";
    static Dictionary<string, Bitmap> images;

    // every image, by name
    public static Dictionary<string, Bitmap> RenderAll(bool v2)
    {
        images = new Dictionary<string, Bitmap>();
        Idle();
        PedestalAll();
        OverheadAll();
        if (v2) V2All();
        return images;
    }

    // ------------------------------------------------------------------ helpers
    static Bitmap Bmp(float w, float h) { return new Bitmap((int)Math.Ceiling(w * K), (int)Math.Ceiling(h * K), PixelFormat.Format32bppArgb); }

    static Graphics Gfx(Bitmap b)
    {
        Graphics g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(K, K);
        return g;
    }

    static void Save(Graphics g, Bitmap b, string name)
    {
        g.Dispose();
        images[name] = b;
    }

    static Pen P(Color c, float w) { Pen p = new Pen(c, w); p.StartCap = LineCap.Flat; p.EndCap = LineCap.Flat; return p; }
    static SolidBrush Br(Color c) { return new SolidBrush(c); }

    static void Line(Graphics g, Color c, float w, float x1, float y1, float x2, float y2) { using (Pen p = P(c, w)) g.DrawLine(p, x1, y1, x2, y2); }

    // align: 0 left, 1 centre, 2 right (x is the anchor); y is the vertical centre
    static void Text(Graphics g, string s, float x, float y, float size, Color c, int align)
    {
        using (Font f = new Font(FontName, size, FontStyle.Regular, GraphicsUnit.Pixel))
        using (SolidBrush b = Br(c))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = align == 0 ? StringAlignment.Near : align == 1 ? StringAlignment.Center : StringAlignment.Far;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            g.DrawString(s, f, b, x, y, sf);
        }
    }

    // a: degrees, 0 = up, clockwise
    static PointF Pol(float cx, float cy, float a, float r)
    {
        double rad = a * Math.PI / 180.0;
        return new PointF(cx + (float)(r * Math.Sin(rad)), cy - (float)(r * Math.Cos(rad)));
    }

    static void RadTick(Graphics g, Color c, float w, float cx, float cy, float a, float r1, float r2)
    {
        PointF p1 = Pol(cx, cy, a, r1), p2 = Pol(cx, cy, a, r2);
        Line(g, c, w, p1.X, p1.Y, p2.X, p2.Y);
    }

    static void ArcDeg(Graphics g, Color c, float w, float cx, float cy, float r, float a1, float a2)
    {
        using (Pen p = P(c, w)) g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, a1 - 90f, a2 - a1);
    }

    static void Tri(Graphics g, Color c, float x1, float y1, float x2, float y2, float x3, float y3)
    {
        using (SolidBrush b = Br(c)) g.FillPolygon(b, new PointF[] { new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3) });
    }

    // shown with "WAITING FOR MSFS2020" while there is no data
    static void Idle()
    {
        float S = 200;
        Bitmap b = Bmp(S, S); Graphics g = Gfx(b);
        using (Pen p = P(Bezel, 8)) g.DrawRectangle(p, 4, 4, S - 8, S - 8);
        using (SolidBrush s = Br(Sky)) g.FillRectangle(s, 20, 20, S - 40, (S - 40) / 2);
        using (SolidBrush s = Br(Ground)) g.FillRectangle(s, 20, S / 2, S - 40, (S - 40) / 2);
        Line(g, White, 2, 20, S / 2, S - 20, S / 2);
        Line(g, Yellow, 5, 60, S / 2, 85, S / 2); Line(g, Yellow, 5, S - 85, S / 2, S - 60, S / 2);
        Save(g, b, "idle_logo");
    }
}

// ============================================================================ art: control column
// The A320 panel's control column: radio, thrust levers, speed brake, flaps, rudder
// trim, parking brake, landing gear, autobrake and brake pressure. Panel origin
// is the top-left of the 640 x 1080 column.

static partial class A320Art
{
    static readonly Color Panel = Color.FromArgb(255, 54, 62, 76);
    static readonly Color PanelDark = Color.FromArgb(255, 40, 46, 57);
    static readonly Color PanelEdge = Color.FromArgb(255, 84, 94, 110);
    static readonly Color SlotCol = Color.FromArgb(255, 14, 16, 20);
    static readonly Color Engrave = Color.FromArgb(255, 226, 232, 238);
    static readonly Color LcdCol = Color.FromArgb(255, 12, 9, 6);
    static readonly Color RevRed = Color.FromArgb(255, 222, 66, 48);

    // ---- geometry (keep in step with Pedestal in the window section) ----
    public const float PW = 640, PH = 1080;
    // the three panels: 1 thrust levers (top half), then a quarter each for 2 rudder trim / parking brake |
    // speed brake / flaps and 3 RMP 1 | gear / autobrake / brake pressure
    public const float S1_Y = 8, S1_H = 524, S2_Y = 540, S2_H = 262, S3_Y = 810, S3_H = 262;
    public const float THR_LX = 214, THR_RX = 426;                              // the levers' y: Pedestal.ThrustShape
    public const float SB_X = 398, SB_Y0 = 598, SB_LEN = 172;                  // y = SB_Y0 + handle * SB_LEN
    public const float FL_X = 584, FL_Y0 = 598, FL_STEP = 43;                  // y = FL_Y0 + index * FL_STEP
    public const float GEAR_LX = 366, GEAR_UP_Y = 984, GEAR_DN_Y = 1040;
    // section 2 left: rudder trim LCD (centre x, top) and its knob (centre, seat radius, image size, turn while
    // held), parking brake dial (centre). The parking brake knob image is drawn at PB_KNOB_ART and shown at
    // PB_KNOB; its needle tip reaches the dial ticks at that size.
    public const float RUD_X = 92, RUD_Y = 580, RK_X = 242, RK_Y = 604, RK_R = 26, RK_S = 60, RK_TURN = 35;
    // Right of it the transponder (XPDR) code window and under that the TCAS panel's TRAFFIC selector (Pedestal
    // places both); the parking brake's legend is above its dial.
    public const float PB_X = 72, PB_Y = 760, PB_DIAL_R = 65, PB_KNOB = 120, PB_KNOB_ART = 150;
    // section 3 left: RMP 1's windows side by side (top, height, width, centres x) with the transfer key between
    // them (centre x, width), and its keys (height; Pedestal.RmpKeyX / Y / W place them)
    public const float RAD_Y = 846, RAD_H = 40, RAD_W = 110, RAD_ACT_X = 76, RAD_STBY_X = 248, RAD_SW_X = 162, RAD_SW_W = 48;
    public const float RMP_KH = 30;
    // section 3 right: gear lights and autobrake buttons (tops, heights, width; centres x in GearX), brake pressure
    // gauge; beside them BRK FAN (centre x, size) over A/SKID & N/W STRG (the switch's pivot)
    public const float LG_Y = 846, LG_H = 32, LG_W = 62, AB_Y = 916, AB_H = 30;
    public const float BG_X = 498, BG_Y = 1010, BG_R = 44;
    public const float RC_X = 578, BF_W = 56, BF_H = 38, SK_X = RC_X - 10, SK_Y = 962;
    static readonly float[] GearX = { 360, 432, 504 };

    // forward range is linear from IDLE (0) to TOGA (45); reverse (TLA 0..-20) runs down to the REV FULL stop
    // (Pedestal.ThrustShape)

    static void PedestalAll()
    {
        PedBase();
        ThrHandle(); SbHandle(); FlapHandle(); GearHandle(); ParkKnob(); RudKnob(); RmpImages(); TcasKnob(); SmallNeedle();
        GearLight(true); GearLight(false);
        ModeKnob(); LampBox(); PanelGrip(false); PanelGrip(true);
        TrimMark(); TrimScaleParts();
    }

    // ---- pitch trim wheels, outboard of the thrust levers and under the ENG MASTER switches. Each wheel carries a THS scale that turns with it:
    // degrees (UP above 0, DN below) with their ticks on the wheel side of one scale line, which is green over
    // the takeoff range. It is read against a fixed white index at TrimC (the shape's, as the window's top and bottom). A scale value d sits at
    // y = TrimC - (d - trim) * TRIM_K (placed by the app, which clips the parts to the window
    // TrimTop..TrimBot, TRIM_COV_X0..TRIM_COV_X1); the rim marks scroll at the same rate.
    public const float TRIM_WL = 34, TRIM_WR = 606, TRIM_K = 60;
    public const float TRIM_UP = 13.5f, TRIM_DN = -4, TRIM_MARK_GAP = 60, TRIM_COV_X0 = 10, TRIM_COV_X1 = 112;
    // green takeoff range on the scale line (deg, + up), as on the aircraft's pedestal scale
    public const float TRIM_BAND_UP = 3.71f, TRIM_BAND_DN = -2.5f;
    // x of the scale parts, left wheel (the right wheel mirrors them about the panel centre):
    // number labels TRIM_LBL_W x TRIM_LBL_H from TRIM_NUM_X with their tick ending on the line, the line, the index tip
    // trim_end_<side>_up / _dn: the travel stop legends, TRIM_LBL_W x TRIM_END_H, tick at TRIM_END_TICK_UP / _DN
    public const float TRIM_END_H = 48, TRIM_END_TICK_UP = 40, TRIM_END_TICK_DN = 16;
    public const float TRIM_NUM_X = 58, TRIM_LBL_W = 34, TRIM_LBL_H = 36, TRIM_LINE_X = 92, TRIM_BAND_W = 4, TRIM_IDX_X = 96;

    static void TrimWheelAndScale(Graphics g, int side, Pedestal.ThrustShape shape)
    {
        float top = shape.TrimTop, height = shape.TrimBot - top, at = shape.TrimC;
        float c = side < 0 ? TRIM_WL : TRIM_WR;
        // wheel seen edge-on in its well: dark rim, lighter in the middle where it bulges
        using (GraphicsPath well = Rounded(c - 20, top - 4, 40, height + 8, 12)) using (SolidBrush s = Br(SlotCol)) g.FillPath(s, well);
        using (GraphicsPath body = Rounded(c - 16, top, 32, height, 10))
        using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(c - 16, 0), new PointF(c + 16, 0), Color.Black, Color.Black))
        {
            ColorBlend cb = new ColorBlend();
            cb.Colors = new Color[] { Color.FromArgb(255, 10, 11, 13), Color.FromArgb(255, 52, 56, 62), Color.FromArgb(255, 10, 11, 13) };
            cb.Positions = new float[] { 0, 0.42f, 1 };
            lg.InterpolationColors = cb;
            g.FillPath(lg, body);
        }
        // the fixed index (the scale line turns with the scale: it ends at the travel stops, drawn by the app)
        float ix = side < 0 ? TRIM_IDX_X : PW - TRIM_IDX_X, iw = 11 * side;   // points at the line from the lever side
        PointF[] tri = { new PointF(ix, at), new PointF(ix - iw, at - 7), new PointF(ix - iw, at + 7) };
        using (SolidBrush s = Br(Color.White)) g.FillPolygon(s, tri);
        using (Pen p = P(Color.FromArgb(255, 20, 22, 26), 1.2f)) g.DrawPolygon(p, tri);
    }

    // light rim mark on the wheel (several are scrolled by the app)
    static void TrimMark()
    {
        Bitmap b = Bmp(26, 9); Graphics g = Gfx(b);
        using (GraphicsPath p = Rounded(0.5f, 0.5f, 25, 8, 3))
        using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, 0), new PointF(26, 0), Color.FromArgb(255, 120, 126, 134), Color.FromArgb(255, 120, 126, 134)))
        {
            ColorBlend cb = new ColorBlend();
            cb.Colors = new Color[] { Color.FromArgb(255, 110, 116, 124), Color.FromArgb(255, 226, 230, 234), Color.FromArgb(255, 110, 116, 124) };
            cb.Positions = new float[] { 0, 0.42f, 1 };
            lg.InterpolationColors = cb;
            g.FillPath(lg, p);
        }
        Save(g, b, "trim_mark");
    }

    // turning scale parts, one image per degree d for the left (l) and right (r) wheel:
    //   trim_lbl_<side>_<d>   TRIM_LBL_W x TRIM_LBL_H, number with UP / DN under it on the wheel side, tick to the scale line
    public static string TrimDeg(int d) { return d < 0 ? "m" + (-d) : d.ToString(); }
    static void TrimScaleParts()
    {
        foreach (int side in new int[] { -1, 1 })
        {
            string sd = side < 0 ? "l" : "r";
            for (int d = (int)TRIM_DN + 1; d <= 13; d++)
            {
                Bitmap b = Bmp(TRIM_LBL_W, TRIM_LBL_H); Graphics g = Gfx(b);
                float cy = TRIM_LBL_H / 2, tx0 = side < 0 ? TRIM_LBL_W - 10 : 0, nx = side < 0 ? 13 : TRIM_LBL_W - 13;
                Line(g, Engrave, 2, tx0, cy, tx0 + 10, cy);
                if (d == 0) Text(g, "0", nx, cy, 17, Engrave, 1);
                else { Text(g, Math.Abs(d).ToString(), nx, cy - 7, 17, Engrave, 1); Text(g, d > 0 ? "UP" : "DN", nx, cy + 9, 10, Engrave, 1); }
                Save(g, b, "trim_lbl_" + sd + "_" + TrimDeg(d));
            }
            // travel stops: NOSE UP 13.5 with its tick under the legend; 4 by its tick with NOSE DN under it
            foreach (bool up in new bool[] { true, false })
            {
                Bitmap b = Bmp(TRIM_LBL_W, TRIM_END_H); Graphics g = Gfx(b);
                float tx0 = side < 0 ? TRIM_LBL_W - 10 : 0, nx = side < 0 ? 13 : TRIM_LBL_W - 13;
                float ty = up ? TRIM_END_TICK_UP : TRIM_END_TICK_DN;
                Line(g, Engrave, 2, tx0, ty, tx0 + 10, ty);
                if (up) { Text(g, "NOSE", nx, 8, 9, Engrave, 1); Text(g, "UP", nx, 18, 9, Engrave, 1); Text(g, "13.5", nx, 30, 13, Engrave, 1); }
                else { Text(g, "4", nx, TRIM_END_TICK_DN - 7, 17, Engrave, 1); Text(g, "NOSE", nx, 27, 9, Engrave, 1); Text(g, "DN", nx, 37, 9, Engrave, 1); }
                Save(g, b, "trim_end_" + sd + (up ? "_up" : "_dn"));
            }

        }
    }
    // ENG MODE selector: CRANK / NORM / IGN START at -50 / 0 / +50 degrees
    public const float MODE_X = 320, MODE_Y = 72, MODE_KNOB = 84, MODE_ANG = 50;
    static void ModeKnob()
    {
        Bitmap b = Bmp(MODE_KNOB, MODE_KNOB); Graphics g = Gfx(b);
        float c = MODE_KNOB / 2;
        using (SolidBrush s = Br(Color.FromArgb(255, 30, 33, 38))) g.FillEllipse(s, c - 27, c - 27, 54, 54);
        using (Pen p = P(PanelEdge, 2.5f)) g.DrawEllipse(p, c - 27, c - 27, 54, 54);
        using (GraphicsPath bar = Rounded(c - 8, c - 33, 16, 66, 6)) using (SolidBrush s = Br(Color.FromArgb(255, 58, 63, 72))) g.FillPath(s, bar);
        Line(g, Color.White, 4, c, c - 4, c, c - 30);
        Save(g, b, "mode_knob");
    }

    // ENG MASTER switches: square lamp windows in the top corners, over the trim wheels (ENGM_S square, centred on
    // ENGM_LX / ENGM_RX, ENGM_Y); the app writes ON over OFF in them, the one that holds lit
    public const float ENGM_LX = 58, ENGM_RX = 582, ENGM_Y = 72, ENGM_S = 48;

    // The A320 panel's two lamp buttons under ENG MODE, lit like the ARMED light: 1+2 (the levers move together) over
    // A/THR. Not part of ped_base: lamp_box is the bezel and the dark window, LAMP_W x LAMP_H inside a 4 px bezel;
    // the app writes the word in it.
    public const float LAMP_W = 72, LAMP_H = 24, SYNC_Y = 130, ATHR_Y = 166;   // window tops, centred on x 320
    // The A320 panel's grip for moving a panel, over the top-left screw of each panel (not part of ped_base either):
    // a small plate with two rows of dots, panel_grip normally, panel_grip_on (cyan) under the pointer or carried
    public const float GRIP_X = 12, GRIP_DY = 4, GRIP_W = 22, GRIP_H = 30;   // GRIP_DY below the panel's top edge
    static void PanelGrip(bool lit)
    {
        Bitmap b = Bmp(GRIP_W, GRIP_H); Graphics g = Gfx(b);
        using (GraphicsPath p = Rounded(1, 1, GRIP_W - 2, GRIP_H - 2, 5))
        {
            using (SolidBrush s = Br(PanelDark)) g.FillPath(s, p);
            using (Pen e = P(lit ? Cyan : PanelEdge, 1.5f)) g.DrawPath(e, p);
        }
        using (SolidBrush s = Br(lit ? Cyan : Engrave))
            for (int i = 0; i < 4; i++)
                foreach (float x in new float[] { 8, 14 }) g.FillEllipse(s, x - 1.8f, 7.5f + i * 5 - 1.8f, 3.6f, 3.6f);
        Save(g, b, lit ? "panel_grip_on" : "panel_grip");
    }

    static void LampBox()
    {
        Bitmap b = Bmp(LAMP_W + 8, LAMP_H + 8); Graphics g = Gfx(b);
        Lcd(g, 4, 4, LAMP_W, LAMP_H);
        Save(g, b, "lamp_box");
    }

    static void PanelBox(Graphics g, float x, float y, float w, float h, Color fill)
    {
        PanelPlate(g, x, y, w, h, fill);
        foreach (PointF s in new PointF[] { new PointF(x + 14, y + 14), new PointF(x + w - 14, y + 14), new PointF(x + 14, y + h - 14), new PointF(x + w - 14, y + h - 14) })
        {
            using (SolidBrush b = Br(Color.FromArgb(255, 30, 34, 40))) g.FillEllipse(b, s.X - 6, s.Y - 6, 12, 12);
            using (Pen p = P(Color.FromArgb(255, 110, 120, 136), 1.5f)) { g.DrawEllipse(p, s.X - 6, s.Y - 6, 12, 12); g.DrawLine(p, s.X - 4, s.Y, s.X + 4, s.Y); }
        }
    }

    // a panel's plate, without the screws
    static void PanelPlate(Graphics g, float x, float y, float w, float h, Color fill)
    {
        using (GraphicsPath p = Rounded(x, y, w, h, 10))
        {
            using (SolidBrush b = Br(fill)) g.FillPath(b, p);
            using (Pen e = P(PanelEdge, 2)) g.DrawPath(e, p);
        }
    }

    static GraphicsPath Rounded(float x, float y, float w, float h, float r)
    {
        GraphicsPath p = new GraphicsPath();
        float d = 2 * r;
        p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void SlotRect(Graphics g, float cx, float y1, float y2, float w)
    {
        using (GraphicsPath p = Rounded(cx - w / 2, y1, w, y2 - y1, w / 2 - 1))
        using (SolidBrush b = Br(SlotCol)) g.FillPath(b, p);
    }

    static void Lcd(Graphics g, float x, float y, float w, float h)
    {
        using (GraphicsPath p = Rounded(x - 4, y - 4, w + 8, h + 8, 6)) using (SolidBrush b = Br(Color.FromArgb(255, 24, 26, 30))) g.FillPath(b, p);
        using (SolidBrush b = Br(LcdCol)) g.FillRectangle(b, x, y, w, h);
    }

    static void Arrow(Graphics g, Color c, float x, float y1, float y2, float head)
    {
        Line(g, c, 3, x, y1, x, y2);
        float dir = y2 < y1 ? -1 : 1;
        Tri(g, c, x, y2 + dir * 2, x - head, y2 - dir * head * 1.4f, x + head, y2 - dir * head * 1.4f);
    }

    static void PedBase()
    {
        Bitmap b = Bmp(PW, PH); Graphics g = Gfx(b);
        using (SolidBrush s = Br(Color.FromArgb(255, 20, 23, 28))) g.FillRectangle(s, 0, 0, PW, PH);

        // ===== section 1: thrust levers (full height)
        PanelBox(g, 8, S1_Y, 624, S1_H, Panel);

        // ENG MODE selector
        foreach (float a in new float[] { -MODE_ANG, 0, MODE_ANG }) RadTick(g, Engrave, 2.5f, MODE_X, MODE_Y, a, 36, 45);
        Text(g, "CRANK", 282, 41, 13, Engrave, 2);
        Text(g, "NORM", MODE_X, 19, 13, Engrave, 1);
        Text(g, "IGN", 358, 35, 13, Engrave, 0); Text(g, "START", 358, 49, 13, Engrave, 0);
        Text(g, "ENG MODE", MODE_X, 116, 13, Engrave, 1);

        // ENG 1 / ENG 2 master switches (top corners): square lamp windows
        foreach (int e in new int[] { 1, 2 })
        {
            float x = e == 1 ? ENGM_LX : ENGM_RX;
            Text(g, "ENG " + e, x, ENGM_Y - 46, 14, Engrave, 1);
            Lcd(g, x - ENGM_S / 2, ENGM_Y - ENGM_S / 2, ENGM_S, ENGM_S);
        }

        ThrustBase(g, Pedestal.A320Shape);

        // ===== section 2: rudder trim, parking brake (left) | speed brake + flaps (right)
        PanelBox(g, 8, S2_Y, 624, S2_H, Panel);
        Line(g, PanelEdge, 2, 320, S2_Y + 12, 320, S2_Y + S2_H - 12);
        RudTrimBase(g);
        Line(g, Engrave, 1.5f, 28, RUD_Y + 60, 300, RUD_Y + 60);
        // XPDR, the transponder code window (Pedestal writes the code), right of the parking brake and over
        // TRAFFIC; the parking brake's legend above its dial
        Text(g, "XPDR", Pedestal.XP_X, Pedestal.XP_Y - 12, 15, Engrave, 1);
        Lcd(g, Pedestal.XP_X - Pedestal.XP_W / 2, Pedestal.XP_Y, Pedestal.XP_W, Pedestal.XP_H);
        Text(g, "PARKING BRK", PB_X + 12, RUD_Y + 82, 18, Engrave, 1);
        ParkDial(g);
        // TCAS TRAFFIC: the selector's seat, a tick and legend per position
        SelectorSeat(g, Pedestal.TFC_X, Pedestal.TFC_Y, Pedestal.TfcAngles, Pedestal.TfcLabels);

        Text(g, "SPEED BRAKE", SB_X, S2_Y + 22, 18, Engrave, 1);
        Lcd(g, SB_X - 41, SB_Y0 + 6, 22, 118);   // vertical ARMED light
        SlotRect(g, SB_X, SB_Y0 - 12, SB_Y0 + SB_LEN + 10, 24);
        // five equal steps: RET, 1/4, 1/2, 3/4, FULL (labels on RET, 1/2, FULL)
        string[] sbL = { "RET", "", "1/2", "", "FULL" };
        for (int i = 0; i < 5; i++)
        {
            float y = SB_Y0 + SB_LEN * i / 4f;
            Line(g, Engrave, 2, SB_X + 20, y, SB_X + 32, y);
            if (sbL[i] != "") Text(g, sbL[i], SB_X + 36, y, 15, Engrave, 0);
        }


        Text(g, "FLAPS", FL_X, S2_Y + 22, 18, Engrave, 1);
        SlotRect(g, FL_X, FL_Y0 - 12, FL_Y0 + 4 * FL_STEP + 10, 24);
        string[] flL = { "0", "1", "2", "3", "FULL" };
        for (int i = 0; i < 5; i++)
        {
            float y = FL_Y0 + i * FL_STEP;
            Line(g, Engrave, 2, FL_X - 32, y, FL_X - 20, y);
            Text(g, flL[i], FL_X - 36, y, 15, Engrave, 2);
        }

        // ===== section 3: RMP 1 (left) | gear, autobrake, brake pressure
        PanelBox(g, 8, S3_Y, 624, S3_H, Panel);
        Line(g, PanelEdge, 2, 316, S3_Y + 12, 316, S3_Y + S3_H - 12);
        // RMP 1: ACTIVE and STBY/CRS side by side, the transfer key between them; its keys under them, each with its
        // light (unlit) above it, and SEL
        Text(g, "ACTIVE", RAD_ACT_X, S3_Y + 22, 14, Engrave, 1);
        Text(g, "STBY/CRS", RAD_STBY_X, S3_Y + 22, 14, Engrave, 1);
        Lcd(g, RAD_ACT_X - RAD_W / 2, RAD_Y, RAD_W, RAD_H);
        Lcd(g, RAD_STBY_X - RAD_W / 2, RAD_Y, RAD_W, RAD_H);
        RmpTransfer(g, RAD_SW_X, RAD_Y + RAD_H / 2, false);
        for (int i = 0; i < Pedestal.RmpKeys.Length; i++)
        {
            float kx = Pedestal.RmpKeyX(i), ky = Pedestal.RmpKeyY(i);
            RmpKey(g, Pedestal.RmpLabels[i], kx, ky, Pedestal.RmpKeyW(i), false);
            RmpLed(g, Color.FromArgb(255, 62, 66, 74), kx, Pedestal.RmpLedY(ky));
        }
        RmpSelLight(g, Pedestal.RmpSel.X, Pedestal.RmpSel.Y, false);
        // STBY NAV over VOR .. ADF: a line with its ends turned down, the legend in its middle
        {
            float x0 = Pedestal.RmpKeyX(8) - Pedestal.NAV_KW / 2, x1 = Pedestal.RmpKeyX(12) + Pedestal.NAV_KW / 2;
            float y = Pedestal.RMP_Y3 - RMP_KH / 2 - 21, xm = (x0 + x1) / 2;
            Line(g, Engrave, 1.5f, x0, y + 5, x0, y); Line(g, Engrave, 1.5f, x0, y, xm - 34, y);
            Line(g, Engrave, 1.5f, xm + 34, y, x1, y); Line(g, Engrave, 1.5f, x1, y, x1, y + 5);
            Text(g, "STBY NAV", xm, y, 12, Engrave, 1);
        }

        GearBase(g);
        Save(g, b, "ped_base");
    }

    // the thrust levers' scale, slots and legends, and the pitch trim wheels
    static void ThrustBase(Graphics g, Pedestal.ThrustShape shape)
    {
        float dx = shape.LeversDx, mid = 320 + dx;
        // thrust lever scale: 0 at the REV FULL stop, 45 at the CL detent
        for (int t = 0; t <= 45; t++)
        {
            float y = shape.Rev + (shape.Y(25) - shape.Rev) * t / 45f;
            bool five = t % 5 == 0;
            Line(g, Engrave, 1.5f, mid - 24 - (five ? 8 : 0), y, mid - 14, y);
            Line(g, Engrave, 1.5f, mid + 14, y, mid + 24 + (five ? 8 : 0), y);
            if (five) Text(g, t.ToString(), mid, y, 15, Engrave, 1);
        }
        SlotRect(g, THR_LX + dx, 44, shape.Bottom, 64);
        SlotRect(g, THR_RX + dx, 44, shape.Bottom, 64);
        foreach (int side in shape.Both ? new int[] { -1, 1 } : new int[] { -1 })
        {
            float slot = side < 0 ? THR_LX - shape.NamesDx : THR_RX + shape.NamesDx;
            float tx = slot + side * 74;          // detent labels
            float ax = slot + side * 40;          // detent arrows
            int al = side < 0 ? 2 : 0;
            float lx = side < 0 ? tx + 8 : tx - 8;
            Text(g, "TO", lx, shape.Y(45) - 8, 14, Engrave, al); Text(g, "GA", lx, shape.Y(45) + 7, 14, Engrave, al);
            Text(g, "FLX", lx, shape.Y(35) - 8, 14, Engrave, al); Text(g, "MCT", lx, shape.Y(35) + 7, 14, Engrave, al);
            Text(g, "CL", lx, shape.Y(25), 15, Engrave, al);
            Text(g, "0", lx, shape.Y(0), 16, Engrave, al);
            foreach (int d in new int[] { 45, 35, 25, 0 })
                Tri(g, Engrave, ax, shape.Y(d), ax + side * 9, shape.Y(d) - 6, ax + side * 9, shape.Y(d) + 6);
            // A/THR range bracket, from the 0 detent up to FLX
            float bx = slot + side * 54;
            Line(g, Engrave, 1.5f, bx, shape.Y(35), bx, shape.Y(0));
            Line(g, Engrave, 1.5f, bx, shape.Y(35), bx - side * 6, shape.Y(35));
            Line(g, Engrave, 1.5f, bx, shape.Y(0), bx - side * 6, shape.Y(0));
            string[] ath = { "A", "/", "T", "H", "R" };
            for (int i = 0; i < ath.Length; i++) Text(g, ath[i], bx + side * 14, shape.Y(21) + i * 15, 14, Engrave, 1);
            // reverse zone
            float rx = side < 0 ? slot - 76 : slot + 40, ry = shape.Y(0) + 10;
            using (Pen p = P(RevRed, 2)) g.DrawRectangle(p, rx, ry, 36, 58);
            for (int i = 0; i < 5; i++) Line(g, RevRed, 2, rx + 2, ry + 8 + i * 11, rx + 18, ry + 2 + i * 11);
            Text(g, "R", rx + 26, ry + 12, 13, RevRed, 1); Text(g, "E", rx + 26, ry + 28, 13, RevRed, 1); Text(g, "V", rx + 26, ry + 44, 13, RevRed, 1);
            Text(g, "FULL", rx + 18, ry + 68, 12, RevRed, 1);
        }
        Text(g, "1", THR_LX + dx, 28, 15, Engrave, 1);
        Text(g, "2", THR_RX + dx, 28, 15, Engrave, 1);
        // pitch trim wheels and THS scales
        TrimWheelAndScale(g, -1, shape);
        if (shape.Both) TrimWheelAndScale(g, 1, shape);
    }

    // the rudder trim's window and its knob's seat
    static void RudTrimBase(Graphics g)
    {
        Text(g, "RUD TRIM", 164, S2_Y + 22, 18, Engrave, 1);
        Lcd(g, RUD_X - 62, RUD_Y, 124, 48);
        // NOSE L / NOSE R on the knob's sides
        RudSeat(g);
        Text(g, "NOSE", RK_X - 50, RUD_Y + 16, 12, Engrave, 1); Text(g, "L", RK_X - 50, RUD_Y + 32, 12, Engrave, 1);
        Text(g, "NOSE", RK_X + 50, RUD_Y + 16, 12, Engrave, 1); Text(g, "R", RK_X + 50, RUD_Y + 32, 12, Engrave, 1);
    }

    // the rudder trim knob's seat, ticks at its rest and at either turn
    static void RudSeat(Graphics g)
    {
        using (SolidBrush s = Br(Color.FromArgb(255, 24, 26, 30))) g.FillEllipse(s, RK_X - RK_R, RK_Y - RK_R, 2 * RK_R, 2 * RK_R);
        using (Pen e = P(PanelEdge, 1.5f)) g.DrawEllipse(e, RK_X - RK_R, RK_Y - RK_R, 2 * RK_R, 2 * RK_R);
        foreach (float a in new[] { -RK_TURN, 0, RK_TURN }) RadTick(g, a == 0 ? White : Engrave, 2, RK_X, RK_Y, a, RK_R + 2, RK_R + 7);
    }

    // the parking brake's dial
    static void ParkDial(Graphics g)
    {
        // dial: OFF at 0 deg (up), ON at 90 deg (right)
        ArcDeg(g, Engrave, 2, PB_X, PB_Y, PB_DIAL_R, 0, 90);
        RadTick(g, White, 4, PB_X, PB_Y, 0, PB_DIAL_R - 6, PB_DIAL_R + 10);
        RadTick(g, White, 4, PB_X, PB_Y, 90, PB_DIAL_R - 6, PB_DIAL_R + 10);
        Text(g, "OFF", PB_X - 10, PB_Y - PB_DIAL_R - 4, 16, White, 2);
        Text(g, "ON", PB_X + PB_DIAL_R + 4, PB_Y + 20, 16, White, 0);
    }

    // landing gear, autobrake, BRK FAN, A/SKID and the brake pressure gauge
    static void GearBase(Graphics g)
    {
        Text(g, "LDG GEAR", GearX[1], S3_Y + 22, 18, Engrave, 1);
        foreach (float cx in GearX) Lcd(g, cx - LG_W / 2, LG_Y, LG_W, LG_H);
        Text(g, "AUTO BRK", GearX[1], LG_Y + LG_H + 14, 18, Engrave, 1);
        string[] ab = { "LO", "MED", "MAX" };
        for (int i = 0; i < 3; i++) { Text(g, ab[i], GearX[i], AB_Y - 9, 13, Engrave, 1); Lcd(g, GearX[i] - LG_W / 2, AB_Y, LG_W, AB_H); }
        // BRK FAN: a key with two lights (HOT over ON); A/SKID & N/W STRG: a toggle switch, ON up, OFF down
        Text(g, "BRK FAN", RC_X, S3_Y + 22, 13, Engrave, 1);
        Lcd(g, RC_X - BF_W / 2, LG_Y, BF_W, BF_H);
        using (Pen e = P(Color.FromArgb(255, 132, 138, 148), 1.5f)) using (GraphicsPath p = Rounded(RC_X - BF_W / 2 - 1, LG_Y - 1, BF_W + 2, BF_H + 2, 5)) g.DrawPath(e, p);
        Text(g, "A/SKID &", RC_X, SK_Y - 60, 12, Engrave, 1);
        Text(g, "N/W STRG", RC_X, SK_Y - 47, 12, Engrave, 1);
        float br = Overhead.BEZEL_R;
        using (SolidBrush f = Br(Color.FromArgb(255, 14, 16, 20))) g.FillEllipse(f, SK_X - br, SK_Y - br, 2 * br, 2 * br);
        using (Pen e = P(PanelEdge, 1.5f)) g.DrawEllipse(e, SK_X - br, SK_Y - br, 2 * br, 2 * br);
        using (Pen e = P(Color.FromArgb(255, 34, 38, 44), 1)) g.DrawEllipse(e, SK_X - br + 3.5f, SK_Y - br + 3.5f, 2 * br - 7, 2 * br - 7);
        foreach (int d in new[] { -1, 1 })
        {
            float y = SK_Y + d * Overhead.POS_DY;
            Line(g, Engrave, 1.2f, SK_X + br + 2, y, SK_X + br + 6, y);
            Text(g, d < 0 ? "ON" : "OFF", SK_X + br + 8, y, 13, Engrave, 0);
        }

        SlotRect(g, GEAR_LX, GEAR_UP_Y - 20, GEAR_DN_Y + 24, 30);
        Text(g, "UP", GEAR_LX + 60, GEAR_UP_Y - 12, 15, Engrave, 1);
        Arrow(g, Engrave, GEAR_LX + 60, GEAR_UP_Y + 24, GEAR_UP_Y + 4, 7);
        Text(g, "DOWN", GEAR_LX + 60, GEAR_DN_Y + 14, 15, Engrave, 1);
        Arrow(g, Engrave, GEAR_LX + 60, GEAR_DN_Y - 26, GEAR_DN_Y - 2, 7);

        // triple brake pressure gauge
        Text(g, "ACCU PRESS", BG_X, BG_Y - BG_R - 8, 11, Engrave, 1);
        using (SolidBrush s = Br(Color.FromArgb(255, 14, 15, 18))) g.FillEllipse(s, BG_X - BG_R, BG_Y - BG_R, 2 * BG_R, 2 * BG_R);
        using (Pen p = P(PanelEdge, 3)) g.DrawEllipse(p, BG_X - BG_R, BG_Y - BG_R, 2 * BG_R, 2 * BG_R);
        ArcDeg(g, White, 2, BG_X, BG_Y, BG_R - 10, -50, 50);
        ArcDeg(g, White, 2, BG_X, BG_Y, BG_R - 10, 200, 260);
        ArcDeg(g, White, 2, BG_X, BG_Y, BG_R - 10, 100, 160);
        ArcDeg(g, Green, 4, BG_X, BG_Y, BG_R - 10, 200 + 60f * 1000 / 3000, 200 + 60f * 2700 / 3000);
        ArcDeg(g, Green, 4, BG_X, BG_Y, BG_R - 10, 160 - 60f * 2700 / 3000, 160 - 60f * 1000 / 3000);
        for (int k = 0; k <= 3; k++)
        {
            float f = k / 3f;
            PointF a = Pol(BG_X, BG_Y, -50 + 100 * f, BG_R - 20); Text(g, k.ToString(), a.X, a.Y, 9, White, 1);
            RadTick(g, White, 2, BG_X, BG_Y, -50 + 100 * f, BG_R - 15, BG_R - 7);
            RadTick(g, White, 2, BG_X, BG_Y, 200 + 60 * f, BG_R - 15, BG_R - 7);
            RadTick(g, White, 2, BG_X, BG_Y, 160 - 60 * f, BG_R - 15, BG_R - 7);
        }
        Text(g, "BRAKES", BG_X, BG_Y + 20, 9, White, 1);
        Text(g, "PSI x1000", BG_X, BG_Y + BG_R + 9, 10, Engrave, 1);
    }

    static void HandleBody(Graphics g, float w, float h, Color body, Color stripe)
    {
        using (GraphicsPath p = Rounded(1, 1, w - 2, h - 2, h / 3))
        {
            using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), Lighten(body, 0.35f), body)) g.FillPath(lg, p);
            using (Pen e = P(Color.FromArgb(255, 8, 8, 10), 2)) g.DrawPath(e, p);
        }
        Line(g, stripe, 3, w * 0.2f, h / 2, w * 0.8f, h / 2);
    }

    static Color Lighten(Color c, float f)
    {
        return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));
    }

    static void ThrHandle() { Bitmap b = Bmp(120, 44); Graphics g = Gfx(b); HandleBody(g, 120, 44, Color.FromArgb(255, 30, 33, 38), Color.FromArgb(255, 90, 98, 110)); Save(g, b, "thr_handle"); }
    static void SbHandle() { Bitmap b = Bmp(70, 30); Graphics g = Gfx(b); HandleBody(g, 70, 30, Color.FromArgb(255, 30, 33, 38), White); Save(g, b, "sb_handle"); }
    static void FlapHandle() { Bitmap b = Bmp(76, 32); Graphics g = Gfx(b); HandleBody(g, 76, 32, Color.FromArgb(255, 150, 158, 168), Color.FromArgb(255, 40, 44, 50)); Save(g, b, "flap_handle"); }

    static void GearHandle()
    {
        Bitmap b = Bmp(84, 50); Graphics g = Gfx(b);
        using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, 50), Color.FromArgb(255, 200, 204, 210), Color.FromArgb(255, 110, 116, 124)))
            g.FillEllipse(lg, 4, 4, 76, 42);
        using (Pen p = P(Color.FromArgb(255, 20, 22, 26), 2)) { g.DrawEllipse(p, 4, 4, 76, 42); for (int i = 0; i < 4; i++) g.DrawLine(p, 24 + i * 12, 10, 24 + i * 12, 40); }
        Save(g, b, "gear_handle");
    }

    static void ParkKnob()
    {
        // drawn at rotation 0 (OFF): needle points straight up
        float S = PB_KNOB_ART, c = S / 2;
        Bitmap b = Bmp(S, S); Graphics g = Gfx(b);
        using (SolidBrush s = Br(Color.FromArgb(255, 120, 126, 134))) g.FillEllipse(s, c - 28, c - 28, 56, 56);
        using (GraphicsPath p = Rounded(c - 16, c - 58, 32, 98, 10))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 22, 24, 28))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 200, 204, 210), 2)) g.DrawPath(e, p);
        }
        // white needle on the handle, tip reaching the dial ticks
        Line(g, White, 5, c, c + 10, c, c - 62);
        Tri(g, White, c, c - 74, c - 9, c - 58, c + 9, c - 58);
        using (SolidBrush s = Br(Color.FromArgb(255, 200, 204, 210))) g.FillEllipse(s, c - 7, c - 7, 14, 14);
        Save(g, b, "park_knob");
    }

    static void RudKnob()
    {
        // drawn at rotation 0 (at rest): the pointer straight up; the panel turns it RK_TURN either way while held
        float S = RK_S, c = S / 2;
        Bitmap b = Bmp(S, S); Graphics g = Gfx(b);
        using (SolidBrush s = Br(Color.FromArgb(255, 120, 126, 134))) g.FillEllipse(s, c - 17, c - 17, 34, 34);
        using (GraphicsPath p = Rounded(c - 8, c - 23, 16, 46, 7))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 22, 24, 28))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 200, 204, 210), 1.5f)) g.DrawPath(e, p);
        }
        Line(g, White, 3, c, c + 4, c, c - 18);
        Tri(g, White, c, c - 26, c - 5, c - 17, c + 5, c - 17);
        using (SolidBrush s = Br(Color.FromArgb(255, 200, 204, 210))) g.FillEllipse(s, c - 4, c - 4, 8, 8);
        Save(g, b, "rud_knob");
    }

    // RMP 1's keys held down, its lit light (green) and lit SEL
    static void RmpImages()
    {
        for (int i = 0; i < Pedestal.RmpKeys.Length; i++)
        {
            float w = Pedestal.RmpKeyW(i);
            Bitmap k = Bmp(w, RMP_KH); Graphics kg = Gfx(k);
            RmpKey(kg, Pedestal.RmpLabels[i], w / 2, RMP_KH / 2, w, true);
            Save(kg, k, "rmp_" + Pedestal.RmpKeys[i].ToLowerInvariant() + "_dn");
        }
        Bitmap b = Bmp(14, 9); Graphics g = Gfx(b);
        RmpLed(g, Green, 7, 4.5f);
        Save(g, b, "rmp_led");
        b = Bmp(36, 36); g = Gfx(b);
        RmpSelLight(g, 18, 18, true);
        Save(g, b, "rmp_sel_on");
        b = Bmp(RAD_SW_W, RAD_H - 8); g = Gfx(b);
        RmpTransfer(g, RAD_SW_W / 2, (RAD_H - 8) / 2, true);
        Save(g, b, "rmp_xfer_dn");
    }

    // an RMP key centred at (x, y), w wide: a dark key in a light rim, its legend white; held down, the face darker
    // and the legend a unit lower
    static void RmpKey(Graphics g, string label, float x, float y, float w, bool down)
    {
        float l = x - w / 2, t = y - RMP_KH / 2, d = down ? 1 : 0;
        using (GraphicsPath p = Rounded(l + 0.75f, t + 0.75f, w - 1.5f, RMP_KH - 1.5f, 5))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 16, 17, 20))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 132, 138, 148), 1.5f)) g.DrawPath(e, p);
        }
        using (GraphicsPath p = Rounded(l + 3.5f, t + 3.5f + d, w - 7, RMP_KH - 7 - d, 3.5f))
        using (SolidBrush s = Br(down ? Color.FromArgb(255, 22, 24, 28) : Color.FromArgb(255, 38, 41, 47))) g.FillPath(s, p);
        Text(g, label, x, y + d, 15, White, 1);
    }

    // a selector's seat centred at (cx, cy): a dark ring, a tick at each position and its legend beyond it
    // (beside the tick for the outer ones, above it for the others)
    static void SelectorSeat(Graphics g, float cx, float cy, float[] angles, string[] labels)
    {
        float r = Pedestal.TK_S / 2;
        using (SolidBrush s = Br(Color.FromArgb(255, 24, 26, 30))) g.FillEllipse(s, cx - r, cy - r, 2 * r, 2 * r);
        using (Pen e = P(PanelEdge, 2f)) g.DrawEllipse(e, cx - r, cy - r, 2 * r, 2 * r);
        for (int i = 0; i < angles.Length; i++)
        {
            RadTick(g, Engrave, 2f, cx, cy, angles[i], r + 1, r + 7);
            bool side = Math.Abs(angles[i]) >= 60;
            PointF a = Pol(cx, cy, angles[i], side ? r + 10 : r + 19);
            Text(g, labels[i], a.X, a.Y, 15, Engrave, side ? (angles[i] < 0 ? 2 : 0) : 1);
        }
    }

    // the TRAFFIC selector's pointer knob (Pedestal turns it to the position)
    static void TcasKnob()
    {
        float S = Pedestal.TK_S, c = S / 2, f = S / 30;   // drawn for a 30 knob, scaled to TK_S
        Bitmap b = Bmp(S, S); Graphics g = Gfx(b);
        using (SolidBrush s = Br(Color.FromArgb(255, 120, 126, 134))) g.FillEllipse(s, c - 9 * f, c - 9 * f, 18 * f, 18 * f);
        using (GraphicsPath p = Rounded(c - 5 * f, c - 13 * f, 10 * f, 26 * f, 4.5f * f))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 22, 24, 28))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 200, 204, 210), 1.2f * f)) g.DrawPath(e, p);
        }
        Line(g, White, 2 * f, c, c + 2 * f, c, c - 10 * f);
        Tri(g, White, c, c - 14 * f, c - 3.5f * f, c - 9 * f, c + 3.5f * f, c - 9 * f);
        Save(g, b, "tcas_knob");
    }

    // a key's light: a small triangle pointing down at the key, centred at (x, y)
    static void RmpLed(Graphics g, Color c, float x, float y) { Tri(g, c, x, y + 3.5f, x - 6, y - 3.5f, x + 6, y - 3.5f); }

    // SEL, a round light centred at (x, y): its word dim, or lit white
    static void RmpSelLight(Graphics g, float x, float y, bool lit)
    {
        using (SolidBrush s = Br(Color.FromArgb(255, 16, 17, 20))) g.FillEllipse(s, x - 16, y - 16, 32, 32);
        using (Pen e = P(lit ? Color.FromArgb(255, 230, 232, 236) : Color.FromArgb(255, 132, 138, 148), 1.5f)) g.DrawEllipse(e, x - 16, y - 16, 32, 32);
        Text(g, "SEL", x, y, 12, lit ? White : Color.FromArgb(255, 120, 124, 132), 1);
    }

    // RMP 1's transfer key centred at (x, y): a key as the others with a green double arrow; held down, darker
    static void RmpTransfer(Graphics g, float x, float y, bool down)
    {
        float w = RAD_SW_W, h = RAD_H - 8, l = x - w / 2, t = y - h / 2, d = down ? 1 : 0;
        using (GraphicsPath p = Rounded(l + 0.75f, t + 0.75f, w - 1.5f, h - 1.5f, 5))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 16, 17, 20))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 132, 138, 148), 1.5f)) g.DrawPath(e, p);
        }
        using (GraphicsPath p = Rounded(l + 3.5f, t + 3.5f + d, w - 7, h - 7 - d, 3.5f))
        using (SolidBrush s = Br(down ? Color.FromArgb(255, 22, 24, 28) : Color.FromArgb(255, 38, 41, 47))) g.FillPath(s, p);
        y += d;
        Line(g, Green, 4, x - 9, y, x + 9, y);
        Tri(g, Green, x - 17, y, x - 7, y - 9, x - 7, y + 9);
        Tri(g, Green, x + 17, y, x + 7, y - 9, x + 7, y + 9);
    }

    static void SmallNeedle()
    {
        float S = 2 * BG_R, c = S / 2;
        Bitmap b = Bmp(S, S); Graphics g = Gfx(b);
        Line(g, White, 3, c, c, c, c - (BG_R - 14));
        using (SolidBrush s = Br(Color.FromArgb(255, 60, 64, 70))) g.FillEllipse(s, c - 6, c - 6, 12, 12);
        Save(g, b, "brk_needle");
    }

    static void GearLight(bool down)
    {
        Bitmap b = Bmp(LG_W, LG_H); Graphics g = Gfx(b);
        float t = LG_H * 0.2f, bt = LG_H * 0.8f, hw = (bt - t) * 0.85f, c = LG_W / 2;
        if (down) { Tri(g, Green, c - hw, t, c + hw, t, c, bt); }
        else Text(g, "UNLK", c, LG_H / 2, 17, Red, 1);
        Save(g, b, down ? "gearlt_dn" : "gearlt_unlk");
    }
}

// ============================================================================ art: overhead
// The overhead strip (Overhead, Four layout): ovhd_base, BOX_W wide: the three panel boxes (EXT LT, INT LT,
// ECAM) with the titles, position names and lever bezels, in the window's background; the levers, LEVER_W x
// LEVER_H centred on the pivot, one image per kind and position: ovhd_<ball | paddle | land>_<0 up | 1 middle |
// 2 down> (a lever is drawn in a 60 x 100 box scaled to Overhead.S, its size on the strip); the ECAM keys, KEY_W x
// KEY_H, up and pressed: ecp_<id> and ecp_<id>_dn, a page key with its three bars unlit (lit ones are drawn over
// them); and EMER CANC's guard, down over the key (ecp_cover) or lifted above it (ecp_cover_up).

static partial class A320Art
{
    static readonly Color MetalHi = Color.FromArgb(255, 232, 235, 239);
    static readonly Color MetalMid = Color.FromArgb(255, 160, 166, 174);
    static readonly Color MetalLo = Color.FromArgb(255, 72, 76, 84);
    static readonly Color Nut = Color.FromArgb(255, 96, 102, 112);
    const float OvhdHead = 17, OvhdTitle = 14, OvhdPos = 13, OvhdKey = 14;   // font sizes: box titles, switch titles, positions, keys
    const float LeverBoxW = 60, LeverBoxH = 100;               // a lever's drawing box, before the scaling

    static void OverheadAll()
    {
        OverheadBase();
        for (int pos = 0; pos < 3; pos++) { BallLever(pos); PaddleLever(pos); LandLever(pos); }
        foreach (Overhead.Key k in Overhead.Keys) { EcpKey(k, false); EcpKey(k, true); }
        EcpCover(false); EcpCover(true);
    }

    static void OverheadBase()
    {
        float w = Overhead.BOX_W, h = Overhead.H;
        Bitmap b = Bmp(w, h); Graphics g = Gfx(b);
        using (SolidBrush s = Br(Overhead.Back)) g.FillRectangle(s, 0, 0, w, h);
        PanelBox(g, 1, Overhead.EXT_Y, w - 2, Overhead.EXT_H, Panel);   // the edge line just inside the image
        PanelBox(g, 1, Overhead.INT_Y, w - 2, Overhead.INT_H, Panel);
        PanelBox(g, 1, Overhead.ECP_Y, w - 2, Overhead.ECP_H, Panel);
        Text(g, "EXT LT", w / 2, Overhead.EXT_Y + 18, OvhdHead, Engrave, 1);
        Text(g, "INT LT", w / 2, Overhead.INT_Y + 18, OvhdHead, Engrave, 1);
        Text(g, "ECAM", w / 2, Overhead.ECP_Y + 18, OvhdHead, Engrave, 1);
        foreach (Overhead.Sw s in Overhead.Switches) SwitchBase(g, s);
        Save(g, b, "ovhd_base");
    }

    // a switch's title, its bezel and its positions' names
    static void SwitchBase(Graphics g, Overhead.Sw s)
    {
        string[] title = s.Title.Split('|');
        float top = s.Y - Overhead.LEVER_DY;
        for (int i = 0; i < title.Length; i++) Text(g, title[i], s.Cx, top + (title.Length == 1 ? 11 : 5 + 14.5f * i), OvhdTitle, Engrave, 1);
        SwitchSeat(g, s, s.Kind == Overhead.Kind.Land);
    }

    // the bezel and the positions' names, beside it or between the two LAND switches
    static void SwitchSeat(Graphics g, Overhead.Sw s, bool between)
    {
        // the bezel, and a tick from it to each position's name
        float r = Overhead.BEZEL_R;
        using (SolidBrush f = Br(Color.FromArgb(255, 14, 16, 20))) g.FillEllipse(f, s.X - r, s.Y - r, 2 * r, 2 * r);
        using (Pen p = P(PanelEdge, 1.5f)) g.DrawEllipse(p, s.X - r, s.Y - r, 2 * r, 2 * r);
        using (Pen p = P(Color.FromArgb(255, 34, 38, 44), 1)) g.DrawEllipse(p, s.X - r + 3.5f, s.Y - r + 3.5f, 2 * r - 7, 2 * r - 7);
        for (int i = 0; i < s.Pos.Length; i++)
        {
            float y = Overhead.PosY(s, i);
            if (between) { if (s.Cx == Overhead.C0) Text(g, s.Pos[i], (Overhead.C0 + Overhead.C1) / 2, y, OvhdPos, Engrave, 1); continue; }
            float x = s.X + r + (s.Kind == Overhead.Kind.Land ? 4 : 0);      // clear of the wide lever
            Line(g, Engrave, 1.2f, x + 2, y, x + 6, y);
            Text(g, s.Pos[i], x + 8, y, OvhdPos, Engrave, 0);
        }
    }

    // an ECAM key: a dark key in a light rim, its legend low (under the bars of a page key) or in the middle;
    // pressed, the face is darker and its content a unit lower. EMER CANC is red.
    static void EcpKey(Overhead.Key k, bool down)
    {
        float w = Overhead.KEY_W, h = Overhead.KEY_H, d = down ? 1 : 0;
        bool red = k.Id == "EMER_CANC";
        Bitmap b = Bmp(w, h); Graphics g = Gfx(b);
        using (GraphicsPath p = Rounded(0.75f, 0.75f, w - 1.5f, h - 1.5f, 5))
        {
            using (SolidBrush s = Br(Color.FromArgb(255, 16, 17, 20))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(255, 132, 138, 148), 1.5f)) g.DrawPath(e, p);
        }
        Color face = red ? (down ? Color.FromArgb(255, 128, 26, 28) : Color.FromArgb(255, 170, 38, 40))
                         : (down ? Color.FromArgb(255, 22, 24, 28) : Color.FromArgb(255, 38, 41, 47));
        using (GraphicsPath p = Rounded(3.5f, 3.5f + d, w - 7, h - 7 - d, 3.5f)) using (SolidBrush s = Br(face)) g.FillPath(s, p);
        if (k.Light != null)
            using (SolidBrush s = Br(Color.FromArgb(255, 78, 82, 90)))
                for (int i = 0; i < 3; i++) g.FillRectangle(s, w / 2 - Overhead.BAR_W / 2, Overhead.BAR_Y + i * Overhead.BAR_GAP + d, Overhead.BAR_W, Overhead.BAR_T);
        string[] lines = k.Label.Split('|');
        float ty = k.Light != null ? h - 15 : h / 2;
        for (int i = 0; i < lines.Length; i++) Text(g, lines[i], w / 2, ty + d + (i - (lines.Length - 1) / 2f) * 14, OvhdKey, White, 1);
        Save(g, b, Overhead.KeyImage(k, down));
    }

    // EMER CANC's clear guard: down over the key, hinged along its top; or lifted, seen edge on above the key
    static void EcpCover(bool up)
    {
        float w = Overhead.KEY_W + 6, h = up ? Overhead.COVER_UP : Overhead.KEY_H + 6;
        Bitmap b = Bmp(w, h); Graphics g = Gfx(b);
        using (GraphicsPath p = Rounded(0.75f, 0.75f, w - 1.5f, h - 1.5f, up ? 3 : 6))
        {
            using (SolidBrush s = Br(Color.FromArgb(up ? 170 : 64, 196, 204, 216))) g.FillPath(s, p);
            using (Pen e = P(Color.FromArgb(210, 206, 212, 222), 1.5f)) g.DrawPath(e, p);
        }
        Line(g, Color.FromArgb(230, 110, 116, 126), 2.5f, 6, up ? h - 3.5f : 3.5f, w - 6, up ? h - 3.5f : 3.5f);   // the hinge
        if (!up) Line(g, Color.FromArgb(120, 255, 255, 255), 1.5f, 5, 15, 12, 7);   // a glint in the corner
        Save(g, b, up ? "ecp_cover_up" : "ecp_cover");
    }

    static Bitmap LeverBmp(out Graphics g)
    {
        Bitmap b = Bmp(Overhead.LEVER_W, Overhead.LEVER_H);
        g = Gfx(b);
        g.ScaleTransform(Overhead.S, Overhead.S);
        return b;
    }

    // a metal part shaded left to right (lit from the upper left)
    static void Metal(Graphics g, GraphicsPath path, RectangleF r)
    {
        using (LinearGradientBrush lg = new LinearGradientBrush(new PointF(r.Left - 1, r.Top - 1), new PointF(r.Right + 1, r.Bottom + 1), MetalHi, MetalLo))
        {
            ColorBlend cb = new ColorBlend();
            cb.Colors = new Color[] { MetalMid, MetalHi, MetalMid, MetalLo };
            cb.Positions = new float[] { 0, 0.3f, 0.65f, 1 };
            lg.InterpolationColors = cb;
            g.FillPath(lg, path);
        }
        using (Pen p = P(Color.FromArgb(255, 40, 43, 48), 1)) g.DrawPath(p, path);
    }

    static void Ball(Graphics g, float cx, float cy, float r)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
            using (PathGradientBrush pg = new PathGradientBrush(p))
            {
                pg.CenterPoint = new PointF(cx - r * 0.35f, cy - r * 0.35f);
                pg.CenterColor = MetalHi;
                pg.SurroundColors = new Color[] { MetalLo };
                g.FillPath(pg, p);
            }
            using (Pen e = P(Color.FromArgb(255, 40, 43, 48), 1)) g.DrawPath(e, p);
        }
    }

    // the nut the lever comes out of
    static void LeverNut(Graphics g, float cx, float cy)
    {
        using (SolidBrush s = Br(Nut)) g.FillEllipse(s, cx - 9, cy - 9, 18, 18);
        using (Pen p = P(Color.FromArgb(255, 44, 48, 54), 1.5f)) g.DrawEllipse(p, cx - 9, cy - 9, 18, 18);
    }

    // a shaft from the pivot towards dir (-1 up, 1 down), tapering, of length len
    static void Shaft(Graphics g, float cx, float cy, int dir, float len, float w0, float w1)
    {
        float ye = cy + dir * len;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddPolygon(new PointF[] { new PointF(cx - w0 / 2, cy), new PointF(cx + w0 / 2, cy), new PointF(cx + w1 / 2, ye), new PointF(cx - w1 / 2, ye) });
            Metal(g, p, new RectangleF(cx - w0 / 2, Math.Min(cy, ye), w0, len));
        }
    }

    // toggle with a round tip (WING, RWY TURN OFF, NOSE, the signs)
    static void BallLever(int pos)
    {
        Graphics g; Bitmap b = LeverBmp(out g);
        float cx = LeverBoxW / 2, cy = LeverBoxH / 2;
        LeverNut(g, cx, cy);
        if (pos == 1) Ball(g, cx, cy, 8);   // pointing at the viewer
        else
        {
            int dir = pos == 0 ? -1 : 1;
            Shaft(g, cx, cy, dir, 34, 8, 5);
            Ball(g, cx, cy + dir * 36, 7);
        }
        Save(g, b, Overhead.LeverImage(Overhead.Kind.Ball, pos));
    }

    // toggle with a flat paddle (STROBE, BEACON, NAV & LOGO)
    static void PaddleLever(int pos)
    {
        Graphics g; Bitmap b = LeverBmp(out g);
        float cx = LeverBoxW / 2, cy = LeverBoxH / 2;
        LeverNut(g, cx, cy);
        if (pos == 1)
            using (GraphicsPath p = Rounded(cx - 13, cy - 4, 26, 8, 3)) Metal(g, p, new RectangleF(cx - 13, cy - 4, 26, 8));   // edge-on
        else
        {
            int dir = pos == 0 ? -1 : 1;
            Shaft(g, cx, cy, dir, 22, 7, 6);
            float py = dir < 0 ? cy - 42 : cy + 22;
            using (GraphicsPath p = Rounded(cx - 10, py, 20, 20, 3)) Metal(g, p, new RectangleF(cx - 10, py, 20, 20));
            for (int i = 0; i < 3; i++) Line(g, MetalLo, 1, cx - 6, py + 6 + 4 * i, cx + 6, py + 6 + 4 * i);
        }
        Save(g, b, Overhead.LeverImage(Overhead.Kind.Paddle, pos));
    }

    // landing light switch: a wide handle with three studs, up (ON), middle (OFF) or down (RETRACT)
    static void LandLever(int pos)
    {
        Graphics g; Bitmap b = LeverBmp(out g);
        float cx = LeverBoxW / 2, cy = LeverBoxH / 2;
        LeverNut(g, cx, cy);
        float hy = cy + (pos - 1) * 26;
        if (pos != 1) Shaft(g, cx, cy, pos == 0 ? -1 : 1, 24, 8, 7);
        using (GraphicsPath p = Rounded(cx - 21, hy - 9, 42, 18, 7)) Metal(g, p, new RectangleF(cx - 21, hy - 9, 42, 18));
        using (SolidBrush s = Br(Color.FromArgb(255, 52, 46, 40)))
            foreach (float dx in new float[] { -11, 0, 11 }) g.FillEllipse(s, cx + dx - 3.5f, hy - 3.5f, 7, 7);
        Save(g, b, Overhead.LeverImage(Overhead.Kind.Land, pos));
    }
}

// ======================================================================================== skyhawk
// The panel of the Cessna 172 Skyhawk with the G1000: its two units, PFD and MFD, side by side, or one above the
// other in a tall window. Each is a slot for its pop-out (4:3, as the G1000's screen) in the unit's bezel, whose keys
// and knobs are worked with the mouse. A control sends the aircraft's own input event for it (Sim, "B:" and "APT:"),
// so it does what the cockpit's control does.
//   key     a click; CLR and the COM transfer key can also be held (2 s: default map, 121.5), as in the cockpit
//   knob    the mouse wheel over a ring turns that ring one step a notch; so does dragging it left or right, or a
//           click on the left / right half of an outer ring. A click on the inner knob pushes it.
//   RANGE   the wheel zooms, a click on the knob pushes it (PAN), the arrows round it pan (again while held)
// Under the units is the audio panel, a row of keys, and under that are the cockpit's switches, levers and standby instruments (Lower): switches are clicked, levers
// and the trim wheel dragged up and down or turned with the wheel, START is held; the magnetos' slider
// can also be dragged left and right. The button in the
// knobs of the mixture and the cabin levers is only seen to go in while they are moved, as in the cockpit.

// a control of a G1000 unit, at x, y in the unit (its centre), and what it sends. {U} in an event's name stands for
// the unit, PFD_1 or MFD_1.
sealed class GCtl
{
    public enum Kind { Key, Toggle, Held, Knob, Stick }
    public Kind Is;
    public float X, Y, W, H;             // a key's size; a knob's outer (W) and inner (H) radius, H 0 for a single one
    public string Label = "";
    public string Event;                 // a key's event; a knob's outer (or only) ring's
    public string Inner, Push;           // a knob's inner ring's, and its push's
    public string State;                 // Toggle: what tells whether it is on (Sim.G1000Vars)

    public RectangleF Box
    {
        get
        {
            float w = Is == Kind.Knob ? W * 2 : Is == Kind.Stick ? G1000.STICK * 2 : W, h = Is == Kind.Knob ? W * 2 : Is == Kind.Stick ? G1000.STICK * 2 : H;
            return new RectangleF(X - w / 2, Y - h / 2, w, h);
        }
    }

    // the part under a point of the unit: 0 none, 1 the key or a knob's outer ring, 2 the inner knob (or the only
    // one, or the stick), 3 .. 6 the stick's arrows left, right, up, down
    public int PartAt(PointF p)
    {
        float dx = p.X - X, dy = p.Y - Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
        if (Is == Kind.Knob) return d > W ? 0 : H > 0 && d > H ? 1 : 2;
        if (Is == Kind.Stick)
        {
            if (d <= W) return 2;
            if (d > G1000.STICK) return 0;
            return Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? 3 : 4) : (dy < 0 ? 5 : 6);
        }
        return Box.Contains(p) ? 1 : 0;
    }
}

// A G1000 unit: its measures, its controls, and drawing it (in the unit's own coordinates).
static class G1000
{
    public const float W = 960, H = 646, SX = 80, SY = 5, SW = 800, SH = 600;   // the unit; the screen in it
    public const float STICK = 36;       // radius of the RANGE stick with its arrows
    public static readonly string[] Units = { "PFD_1", "MFD_1" };
    public static readonly GCtl[] Controls = Make();

    static GCtl Key(float x, float y, float w, float h, string label, string ev) { return new GCtl { Is = GCtl.Kind.Key, X = x, Y = y, W = w, H = h, Label = label, Event = "AS1000_{U}_" + ev }; }
    static GCtl Ap(int col, int row, string label, string ev, string state)
    {
        GCtl c = Key(col == 0 ? 21 : 58, 316 + row * 36, 35, 29, label, ev);
        if (state != null) { c.Is = GCtl.Kind.Toggle; c.State = state; }
        return c;
    }
    static GCtl Knob(float x, float y, float r, float r2, string outer, string inner, string push)
    {
        return new GCtl { Is = GCtl.Kind.Knob, X = x, Y = y, W = r, H = r2, Event = "AS1000_{U}_" + outer,
            Inner = inner == null ? null : "AS1000_{U}_" + inner, Push = push == null ? null : "AS1000_{U}_" + push };
    }

    static GCtl[] Make()
    {
        const float R = SX + SW;         // the right-hand column's left edge
        List<GCtl> l = new List<GCtl>();
        // left: NAV, heading, autopilot, altitude
        l.Add(Knob(54, 26, 20, 0, "NAV_Volume", null, null));
        l.Add(Key(50, 72, 48, 27, "swap", "NAV_Swap"));
        l.Add(Knob(39, 150, 36, 22, "NAV_Mhz", "NAV_Khz", "NAV_Khz_Button"));
        l.Add(Knob(39, 250, 29, 0, "Heading", null, "Heading_Sync"));
        l.Add(Ap(0, 0, "AP", "AP_{N}", "AP")); l.Add(Ap(1, 0, "FD", "FD_0_Mode", "FD"));
        l.Add(Ap(0, 1, "HDG", "Heading_Mode", "HDG")); l.Add(Ap(1, 1, "ALT", "Altitude_Button", "ALT"));
        l.Add(Ap(0, 2, "NAV", "NAV_Mode", "NAV")); l.Add(Ap(1, 2, "VNV", "VNAV_Mode", "VNV"));
        l.Add(Ap(0, 3, "APR", "Approach_Button", "APR")); l.Add(Ap(1, 3, "BC", "Backcourse_Button", "BC"));
        l.Add(Ap(0, 4, "VS", "VS_Mode", "VS")); l.Add(Ap(1, 4, "NOSE\nUP", "VS_UP", null));
        l.Add(Ap(0, 5, "FLC", "FLC_Button", "FLC")); l.Add(Ap(1, 5, "NOSE\nDN", "VS_DN", null));
        l.Add(Knob(39, 591, 36, 22, "Altitude_1000", "Altitude_100", null));
        // right: COM, course and altimeter setting, range, page keys, FMS
        l.Add(Knob(R + 26, 26, 20, 0, "COM_Volume", null, null));
        GCtl swap = Key(R + 26, 72, 40, 27, "swap", "COM_Swap"); swap.Is = GCtl.Kind.Held; l.Add(swap);
        l.Add(Knob(R + 41, 150, 36, 22, "COM_Mhz", "COM_Khz", "COM_Khz_Button"));
        l.Add(Knob(R + 41, 258, 35, 21, "Baro", "Course", "Course_Button"));
        l.Add(new GCtl { Is = GCtl.Kind.Stick, X = R + 41, Y = 364, W = 18, Event = "AS1000_{U}_Range_Zoom", Push = "AS1000_{U}_Range_Cursor" });
        l.Add(Key(R + 22, 441, 35, 29, "direct", "DirectTo")); l.Add(Key(R + 59, 441, 35, 29, "MENU", "Menu"));
        l.Add(Key(R + 22, 475, 35, 29, "FPL", "FlightPlan")); l.Add(Key(R + 59, 475, 35, 29, "PROC", "Procedure"));
        GCtl clr = Key(R + 22, 509, 35, 29, "CLR", "Clear"); clr.Is = GCtl.Kind.Held; l.Add(clr);
        l.Add(Key(R + 59, 509, 35, 29, "ENT", "Enter"));
        l.Add(Knob(R + 41, 591, 36, 22, "FMS_Outer", "FMS_Inner", "FMS_Inner_Button"));
        for (int i = 1; i <= 12; i++) l.Add(Key(SX + SW / 12 * (i - 0.5f), 626, 54, 27, "soft", "Softkey_" + i));
        return l.ToArray();
    }

    // an event's name for unit u (the autopilot key's ends in 1 on the PFD, in 2 on the MFD)
    public static string Name(string ev, int u) { return ev.Replace("{U}", Units[u]).Replace("{N}", (u + 1).ToString(CultureInfo.InvariantCulture)); }

    // -------------------------------------------------------------- drawing
    public static readonly Color Ink = Color.FromArgb(226, 229, 232), Dim = Color.FromArgb(150, 155, 160), Lit = Color.FromArgb(0x20, 0xCE, 0xFF),
        Hint = Color.FromArgb(0x4A, 0x52, 0x5C);
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

    public static void Quality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
    }

    public static void Text(Graphics g, string s, float x, float y, float size, Color c) { Text(g, s, x, y, size, c, "Bahnschrift", FontStyle.Bold); }
    public static void Text(Graphics g, string s, float x, float y, float size, Color c, string family, FontStyle style)
    {
        string key = family + size.ToString(CultureInfo.InvariantCulture) + style;
        Font f;
        if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(family, size, style, GraphicsUnit.Pixel);
        using (SolidBrush b = new SolidBrush(c))
        using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip))
        {
            sf.Alignment = sf.LineAlignment = StringAlignment.Center;
            g.DrawString(s, f, b, x, y, sf);
        }
    }

    static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Fill(Graphics g, RectangleF r, float rad, Color top, Color bottom, Color edge)
    {
        using (GraphicsPath p = Round(r, rad))
        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f))
        using (Pen e = new Pen(edge, 1.2f)) { g.FillPath(b, p); g.DrawPath(e, p); }
    }

    // the unit without its controls: bezel, legends, and the empty screen with a hint (the pop-out covers it)
    public static void DrawUnit(Graphics g, int u)
    {
        Fill(g, new RectangleF(2, 2, W - 4, H - 4), 12, Color.FromArgb(44, 46, 49), Color.FromArgb(30, 32, 34), Color.FromArgb(70, 73, 77));
        Fill(g, new RectangleF(SX - 3, SY - 3, SW + 6, SH + 6), 3, Color.FromArgb(14, 15, 16), Color.FromArgb(22, 23, 25), Color.FromArgb(8, 8, 9));
        using (SolidBrush b = new SolidBrush(Color.Black)) g.FillRectangle(b, SX, SY, SW, SH);
        string name = u == 0 ? "PFD" : "MFD";
        Text(g, name, SX + SW / 2, SY + SH / 2 - 24, 64, Hint);
        Text(g, "팝업창을 여기로 끌어다 놓으세요", SX + SW / 2, SY + SH / 2 + 34, 20, Hint, "Malgun Gothic", FontStyle.Regular);

        const float R = SX + SW;
        Text(g, "VOL", 17, 26, 11, Ink);
        Text(g, "NAV", 39, 101, 15, Ink);
        Text(g, "PUSH 1-2", 39, 197, 10, Dim);
        Text(g, "HDG", 39, 212, 15, Ink);
        Text(g, "PUSH HDG SYNC", 39, 288, 9, Dim);
        Text(g, "ALT", 39, 542, 15, Ink);
        Text(g, "VOL", R + 63, 26, 11, Ink);
        Text(g, "EMERG", R + 62, 68, 8.5f, Dim); Text(g, "HOLD", R + 62, 79, 8.5f, Dim);
        Text(g, "COM", R + 41, 101, 15, Ink);
        Text(g, "PUSH 1-2", R + 41, 197, 10, Dim);
        Text(g, "CRS / BARO", R + 41, 213, 12, Ink);
        Text(g, "PUSH CRS CTR", R + 41, 303, 9, Dim);
        Text(g, "RANGE", R + 41, 316, 13, Ink);
        Text(g, "-", R + 10, 333, 16, Ink); Text(g, "+", R + 72, 333, 16, Ink);
        Text(g, "PUSH PAN", R + 41, 417, 10, Dim);
        Text(g, "HOLD CLR: MAP", R + 41, 530, 9, Dim);
        Text(g, "FMS", R + 41, 543, 14, Ink);
        Text(g, "PUSH CRSR", R + 41, 637, 10, Dim);
    }

    // the piece of panel over unit u, h high: a plate with screws, louvres and a name
    public static void DrawTop(Graphics g, int u, float h)
    {
        Fill(g, new RectangleF(2, 3, W - 4, h - 4), 8, Color.FromArgb(62, 66, 72), Color.FromArgb(36, 39, 43), Color.FromArgb(84, 88, 94));
        using (Pen p = new Pen(Color.FromArgb(40, 255, 255, 255), 1)) g.DrawLine(p, 10, 5, W - 10, 5);
        float y = h / 2 + 1;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = W / 2 + side * (W / 2 - 20);
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - 7, y - 7, 14, 14), Color.FromArgb(150, 154, 160), Color.FromArgb(62, 65, 70), 60f)) g.FillEllipse(b, x - 6.5f, y - 6.5f, 13, 13);
            using (Pen p = new Pen(Color.FromArgb(20, 21, 23), 1.2f)) g.DrawEllipse(p, x - 6.5f, y - 6.5f, 13, 13);
            using (Pen p = new Pen(Color.FromArgb(28, 30, 32), 2)) { g.DrawLine(p, x - 3, y - 3, x + 3, y + 3); g.DrawLine(p, x - 3, y + 3, x + 3, y - 3); }
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = new RectangleF(side < 0 ? 60 : W - 60 - 270, y - 10 + i * 8, 270, 4);
                Fill(g, r, 2, Color.FromArgb(8, 8, 9), Color.FromArgb(20, 21, 23), Color.FromArgb(22, 24, 26));
                using (Pen p = new Pen(Color.FromArgb(48, 255, 255, 255), 1)) g.DrawLine(p, r.Left + 3, r.Bottom + 1, r.Right - 3, r.Bottom + 1);
            }
        }
        Fill(g, new RectangleF(W / 2 - 88, y - 11, 176, 22), 4, Color.FromArgb(24, 25, 27), Color.FromArgb(32, 34, 36), Color.FromArgb(104, 108, 114));
        Text(g, u == 0 ? "SKYHAWK 172" : "G1000", W / 2, y + 1, 13, Ink);
    }

    // a control: hot, the part under the pointer (0 none); down, it is pressed; a1 / a2, how far its outer (or only)
    // and inner ring have been turned, degrees
    public static void Draw(Graphics g, GCtl c, int hot, bool down, float a1, float a2)
    {
        if (c.Is == GCtl.Kind.Knob)
        {
            if (c.H > 0) Ring(g, c.X, c.Y, c.W, a1, hot == 1, false);
            Ring(g, c.X, c.Y, c.H > 0 ? c.H : c.W, c.H > 0 ? a2 : a1, hot == 2, down && hot == 2);
        }
        else if (c.Is == GCtl.Kind.Stick)
        {
            Arrow(g, c.X - 28, c.Y, 180, hot == 3); Arrow(g, c.X + 28, c.Y, 0, hot == 4);
            Arrow(g, c.X, c.Y - 28, 270, hot == 5); Arrow(g, c.X, c.Y + 28, 90, hot == 6);
            Ring(g, c.X, c.Y, c.W, a1, hot == 2, down && hot == 2);
        }
        else DrawKey(g, c, hot > 0, down);
    }

    static void Arrow(Graphics g, float x, float y, float deg, bool hot)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(deg);
        using (SolidBrush b = new SolidBrush(hot ? Lit : Ink)) g.FillPolygon(b, new[] { new PointF(6, 0), new PointF(-4, -6), new PointF(-4, 6) });
        g.Restore(st);
    }

    public static void Ring(Graphics g, float x, float y, float r, float a, bool hot, bool down)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(b, x - r - 1, y - r + 1.5f, 2 * r + 2, 2 * r + 2);
        RectangleF q = new RectangleF(x - r, y - r, 2 * r, 2 * r);
        using (LinearGradientBrush b = new LinearGradientBrush(q, Color.FromArgb(down ? 40 : 78, down ? 42 : 80, down ? 44 : 84), Color.FromArgb(18, 19, 20), 60f)) g.FillEllipse(b, q);
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(a);
        using (Pen p = new Pen(Color.FromArgb(120, 6, 6, 7), 1.4f))
            for (int i = 0; i < 24; i++) { g.DrawLine(p, 0, -r + 0.8f, 0, -r + 4.5f); g.RotateTransform(15); }
        using (Pen p = new Pen(hot ? Lit : Ink, 2f)) g.DrawLine(p, 0, -r + 2, 0, -r + 8);
        g.Restore(st);
        using (Pen p = new Pen(hot ? Lit : Color.FromArgb(120, 124, 128), hot ? 1.8f : 1.1f)) g.DrawEllipse(p, q);
    }

    static void DrawKey(Graphics g, GCtl c, bool hot, bool down)
    {
        RectangleF r = c.Box;
        Fill(g, r, 5, down ? Color.FromArgb(20, 21, 22) : Color.FromArgb(62, 64, 68), down ? Color.FromArgb(34, 36, 38) : Color.FromArgb(30, 32, 34), hot ? Lit : Color.FromArgb(10, 10, 11));
        float y = c.Y + (down ? 1 : 0);
        using (Pen p = new Pen(Ink, 2f))
        using (SolidBrush b = new SolidBrush(Ink))
            switch (c.Label)
            {
                case "soft": g.FillPolygon(b, new[] { new PointF(c.X, y - 5), new PointF(c.X - 7, y + 5), new PointF(c.X + 7, y + 5) }); break;
                case "swap":
                    g.DrawLine(p, c.X - 11, y, c.X + 11, y);
                    g.FillPolygon(b, new[] { new PointF(c.X - 15, y), new PointF(c.X - 8, y - 5), new PointF(c.X - 8, y + 5) });
                    g.FillPolygon(b, new[] { new PointF(c.X + 15, y), new PointF(c.X + 8, y - 5), new PointF(c.X + 8, y + 5) });
                    break;
                case "direct":
                    Text(g, "D", c.X - 1, y + 1, 18, Ink);
                    g.DrawLine(p, c.X - 13, y, c.X + 9, y);
                    g.FillPolygon(b, new[] { new PointF(c.X + 15, y), new PointF(c.X + 8, y - 5), new PointF(c.X + 8, y + 5) });
                    break;
                default:
                    int n = c.Label.IndexOf('\n');
                    if (n < 0) Text(g, c.Label, c.X, y + 1, 11.5f, Ink);
                    else { Text(g, c.Label.Substring(0, n), c.X, y - 5, 10, Ink); Text(g, c.Label.Substring(n + 1), c.X, y + 6, 10, Ink); }
                    break;
            }
    }
}

// a control of the panel under the G1000's units (Lower) or of the audio panel over it, in one of their parts
sealed class LCtl
{
    public enum Kind { Toggle, Mag, Brake, Baro, Pull, Flaps, Trim, PushPull, Key, Backup, Dead }
    public Kind Is;
    public int Half;
    public RectangleF Box;               // where it takes the mouse
    public string Label = "", Key;       // Key: the value that shows it (Sim.G1000Vars)
    public string Event;                 // its input event (none: only drawn)
    public bool Select;                  // Key: a push always chooses it (the microphones), it does not go off again
    public double Max = 1;               // Pull: the event's value at 100 %
    public bool OutIsOn;                 // Pull: 0 % is pushed in (the cabin levers), else 100 % is (throttle, mixture)
    public bool Button;                  // Pull: its knob has a button, seen to go in while the lever is moved
    public Color Face;
    public double Step;                  // Baro: what a step adds, of a value from Lo to Hi
    public double Lo, Hi;
}

// The panel under the units, as the cockpit has it there: light switches, magnetos, parking brake, the
// standby instruments, alternate static air; trim, throttle, mixture, flaps, cabin heat
// and air. Two parts, each Wide[part] x H, side by side under the units (or one above the other in the tall
// arrangement, the first made smaller to fit).
// Parts 2 and 3 are the audio panel, in one row between the units and the rest (two rows in the tall arrangement). As in the sim's
// cockpit COM3, COM 1/2, TEL and AUX do nothing, and only the volume's inner knob, the pilot's, does something.
// Each control sets the aircraft's input event for it to the position asked for ("B:" in Sim) and shows what the
// sim says. CABIN PWR 12V does nothing in the sim's cockpit either: it is only drawn.
static class Lower
{
    public const float H = 344, AudioH = 48;                    // of the panel, and of the audio panel over it
    public static readonly float[] Wide = { 1140, 780, 960, 960 };
    const float GX = 519, GDX = 244, GY = 172;                // the instruments: first centre, spacing
    const float GR = 84, GS = 1.356f;                         // their radius as they are drawn, and how much larger they are shown
    const float SlideY = 294, MX = 35, MStep = 48;            // the magnetos' slider: its height, first position and spacing
    const float PullTop = 96, PullBottom = 266;               // a pull lever's knob at the ends of its travel
    const float FlapTop = 92, FlapStep = 57, FlapX = 526;
    const float TrimTop = 66, TrimBottom = 280;
    const double TrimMin = -46.43, TrimMax = 100, TakeOff = 10.7;   // the trim's range in percent (13 deg down, 28 up); its mark (3 deg up)
    static readonly Color Red = Color.FromArgb(196, 40, 44), Green = Color.FromArgb(70, 200, 110), Amber = Color.FromArgb(235, 190, 60);
    public static readonly LCtl[] Controls = Make();

    static LCtl[] Make()
    {
        List<LCtl> l = new List<LCtl>();
        string[,] lights = { { "BEACON", "BCN", "LIGHTING_BEACON_1" }, { "LAND", "LAND", "LIGHTING_LANDING_1" }, { "TAXI", "TAXI", "LIGHTING_TAXI_1" },
            { "NAV", "NAVL", "LIGHTING_NAV_0" }, { "STROBE", "STRB", "LIGHTING_STROBE_0" },
            { "FUEL PUMP", "PUMP", "FUEL_Pump_1" }, { "PITOT HEAT", "PITOT", "DEICE_Pitot_1" }, { "CABIN PWR 12V", null, null } };
        for (int i = 0; i < 8; i++)
            l.Add(new LCtl { Is = i == 7 ? LCtl.Kind.Dead : LCtl.Kind.Toggle, Box = i < 5 ? new RectangleF(12 + i * 74, 42, 72, 78) : new RectangleF(12 + (i - 5) * 96, 134, 92, 78),
                Label = lights[i, 0], Key = lights[i, 1], Event = lights[i, 2], Face = i == 6 ? Color.FromArgb(40, 130, 60) : Color.FromArgb(222, 224, 226) });
        l.Add(new LCtl { Is = LCtl.Kind.Mag, Box = new RectangleF(12, 258, 242, 74), Key = "MAG", Event = "ENGINE_Magneto_1" });
        l.Add(new LCtl { Is = LCtl.Kind.Brake, Box = new RectangleF(272, 258, 110, 76), Key = "PARK", Event = "LANDING_GEAR_ParkingBrake" });
        l.Add(Small(0, "TASCAL", "INSTRUMENT_Airspeed_Calibrator", 0.5, 0, 30));
        l.Add(Small(1, "BARS", "INSTRUMENT_Attitude_Indicator_Bars", 2, -100, 100));
        l.Add(Small(2, "BAROMB", "INSTRUMENT_Altimeter_2", 0.338639, 955, 1060));
        l.Add(new LCtl { Is = LCtl.Kind.Trim, Half = 1, Box = new RectangleF(14, 52, 138, 246), Key = "TRIM", Event = "HANDLING_ElevatorTrim_Wheel" });
        l.Add(new LCtl { Is = LCtl.Kind.Pull, Half = 1, Box = new RectangleF(200, 52, 80, 278), Key = "THR", Event = "ENGINE_Throttle_1", Face = Color.FromArgb(46, 47, 50) });
        l.Add(new LCtl { Is = LCtl.Kind.Pull, Half = 1, Box = new RectangleF(328, 52, 80, 278), Key = "MIX", Event = "FUEL_Mixture_1", Button = true, Face = Red });
        l.Add(new LCtl { Is = LCtl.Kind.Flaps, Half = 1, Box = new RectangleF(428, 58, 138, 248), Key = "FLAPS", Event = "HANDLING_Flaps" });
        l.Add(new LCtl { Is = LCtl.Kind.PushPull, Box = new RectangleF(304, 134, 80, 78), Key = "ASTAT", Event = "SAFETY_Alternate_Static_Air", OutIsOn = true, Face = Red });
        l.Add(new LCtl { Is = LCtl.Kind.Pull, Half = 1, Box = new RectangleF(586, 52, 84, 278), Key = "CABHT", Event = "PASSENGER_Cabin_Heat_1", Max = 100, OutIsOn = true, Button = true, Face = Color.FromArgb(46, 47, 50) });
        l.Add(new LCtl { Is = LCtl.Kind.Pull, Half = 1, Box = new RectangleF(682, 52, 84, 278), Key = "CABAIR", Event = "PASSENGER_Cabin_Air_1", Max = 100, OutIsOn = true, Button = true, Face = Color.FromArgb(46, 47, 50) });
        string[,] audio = { { "COM1\nMIC", "COM1T", "COM_1_Mic" }, { "COM1", "COM1R", "COM_1" }, { "COM2\nMIC", "COM2T", "COM_2_Mic" }, { "COM2", "COM2R", "COM_2" },
            { "COM3\nMIC", null, null }, { "COM3", null, null }, { "COM\n1/2", null, null }, { "TEL", null, null },
            { "PA", null, "PA" }, { "SPKR", "SPKR", "SPKR" }, { "MKR\nMUTE", "MKR", "MKR" }, { "HI\nSENS", "HISENS", "HI" },
            { "DME", "DMES", "DME" }, { "NAV1", "NAV1S", "NAV_1" }, { "ADF", "ADFS", "ADF" }, { "NAV2", "NAV2S", "NAV_2" }, { "AUX", null, null },
            { "MAN\nSQ", null, "MAN_SQ" }, { "PLAY", null, "Play" }, { "PILOT", "ICS1", "Isolate_Pilot" }, { "COPLT", "ICS2", "Isolate_Copilot" } };
        for (int i = 0; i < audio.GetLength(0); i++)
        {
            float x = i < 8 ? 14 + i * 78 : i < 12 ? 648 + (i - 8) * 77 : i < 17 ? 14 + (i - 12) * 78 : i < 19 ? 418 + (i - 17) * 77 : 588 + (i - 19) * 78;
            l.Add(new LCtl { Is = LCtl.Kind.Key, Half = i < 12 ? 2 : 3, Box = new RectangleF(x, 14, 70, 29), Label = audio[i, 0], Key = audio[i, 1],
                Event = audio[i, 2] == null ? null : "AS1000_MID_" + audio[i, 2], Select = i == 0 || i == 2 });
        }
        l.Add(new LCtl { Is = LCtl.Kind.Baro, Half = 3, Box = new RectangleF(753, 9, 30, 30), Key = "AUDVOL", Event = "AS1000_MID_Pass_Pilot", Step = 5, Lo = 0, Hi = 100 });
        l.Add(new LCtl { Is = LCtl.Kind.Backup, Half = 3, Box = new RectangleF(908, 7, 34, 34), Key = "BACKUP", Event = "AS1000_MID_Display_Backup" });
        return l.ToArray();
    }
    static LCtl Small(int gauge, string key, string ev, double step, double lo, double hi)
    {
        return new LCtl { Is = LCtl.Kind.Baro, Box = new RectangleF(GX + gauge * GDX - 117, GY + 92, 30, 30), Key = key, Event = ev, Step = step, Lo = lo, Hi = hi };
    }

    // the instruments: where each is drawn, and what it shows (redrawn when that changes)
    public static RectangleF GaugeBox(int i) { float r = (GR + 3) * GS; return new RectangleF(GX + i * GDX - r, GY - r, 2 * r, 2 * r); }
    static GraphicsState Larger(Graphics g, float cx)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(cx, GY);
        g.ScaleTransform(GS, GS);
        g.TranslateTransform(-cx, -GY);
        return st;
    }

    // -------------------------------------------------------------- what the mouse asks for
    // the travel of a pull lever's knob, and the height of its middle at v percent
    public static float Travel() { return PullBottom - PullTop; }
    const float ButtonPart = 0.62f;      // the button's radius, of the knob's
    public static float SlideStep { get { return MStep; } }
    static float KnobR(LCtl c) { return c.OutIsOn ? 21 : 28; }
    static float PullY(LCtl c, double v)
    {
        float t = (float)(Math.Max(0, Math.Min(100, v)) / 100);
        return c.OutIsOn ? PullTop + t * (PullBottom - PullTop) : PullBottom - t * (PullBottom - PullTop);
    }
    // the key position (0 OFF, 1 R, 2 L, 3 BOTH, 4 START) nearest a point
    public static int MagAt(PointF p) { return Math.Max(0, Math.Min(4, (int)Math.Round((p.X - MX) / MStep))); }
    public static int FlapAt(PointF p) { return Math.Max(0, Math.Min(3, (int)Math.Round((p.Y - FlapTop) / FlapStep))); }
    public static double ClampTrim(double v) { return Math.Max(TrimMin, Math.Min(TrimMax, v)); }

    // -------------------------------------------------------------- drawing
    static void Box(Graphics g, float x, float y, float w, float h, bool upper)
    {
        G1000.Fill(g, new RectangleF(x, y, w, h), 8, upper ? Color.FromArgb(66, 71, 77) : Color.FromArgb(38, 40, 43), upper ? Color.FromArgb(50, 54, 59) : Color.FromArgb(26, 27, 29), Color.FromArgb(84, 88, 94));
    }

    // the line round a group of the audio panel's keys
    static void Frame(Graphics g, float x, float w)
    {
        G1000.Fill(g, new RectangleF(x, 3, w, 42), 5, Color.FromArgb(38, 40, 43), Color.FromArgb(28, 30, 32), Color.FromArgb(130, 134, 140));
    }

    static void Slot(Graphics g, float x, float y0, float y1, float w)
    {
        G1000.Fill(g, new RectangleF(x - w / 2, y0, w, y1 - y0), w / 2, Color.FromArgb(8, 8, 9), Color.FromArgb(16, 17, 18), Color.FromArgb(70, 73, 78));
    }

    // the track of a slider with n positions, a mark at each
    static void Track(Graphics g, float x, float step, int n)
    {
        for (int i = 0; i < n; i++)
            using (Pen p = new Pen(G1000.Dim, 1.5f)) g.DrawLine(p, x + i * step, SlideY - 13, x + i * step, SlideY + 13);
        G1000.Fill(g, new RectangleF(x - 14, SlideY - 6, (n - 1) * step + 28, 12), 6, Color.FromArgb(8, 8, 9), Color.FromArgb(16, 17, 18), Color.FromArgb(70, 73, 78));
    }
    static void Slider(Graphics g, float x, float w, Color top, Color bottom, Color edge)
    {
        G1000.Fill(g, new RectangleF(x - w / 2, SlideY - 16, w, 32), 6, top, bottom, edge);
        using (Pen p = new Pen(Color.FromArgb(50, 50, 52), 2)) g.DrawLine(p, x, SlideY - 10, x, SlideY + 10);
    }

    static void Label(Graphics g, string s, float x, float y, float size) { G1000.Text(g, s, x, y, size, G1000.Ink); }
    static void Faint(Graphics g, string s, float x, float y, float size) { G1000.Text(g, s, x, y, size, G1000.Dim); }

    // part h without what moves
    public static void DrawHalf(Graphics g, int h)
    {
        if (h > 1)
        {
            G1000.Fill(g, new RectangleF(2, 1, 956, AudioH - 2), 8, Color.FromArgb(44, 46, 49), Color.FromArgb(30, 32, 34), Color.FromArgb(70, 73, 77));
            if (h == 2) { Frame(g, 8, 630); return; }
            Frame(g, 8, 396);
            Frame(g, 582, 156);
            Label(g, "ICS", 662, 8.5f, 8);
            using (Pen p = new Pen(Color.FromArgb(96, 100, 106), 4)) g.DrawEllipse(p, 749, 5, 38, 38);
            Label(g, "PILOT", 814, 17, 11); Faint(g, "VOLUME", 814, 31, 10);
            Label(g, "DISPLAY", 876, 17, 11); Label(g, "BACKUP", 876, 31, 11);
            return;
        }
        if (h == 0)
        {
            Box(g, 8, 6, 380, 222, true);
            Label(g, "LIGHTS", 198, 22, 13);
            Box(g, 8, 236, 250, 102, false);
            Label(g, "MAGNETOS", 133, 249, 13);
            string[] mag = { "OFF", "R", "L", "BOTH", "START" };
            for (int i = 0; i < 5; i++) Label(g, mag[i], MX + i * MStep, 270, 12);
            Track(g, MX, MStep, 5);
            Faint(g, "START: HOLD", MX + 4 * MStep - 10, 322, 10);
            Box(g, 266, 236, 122, 102, false);
            Label(g, "PARKING BRAKE", 327, 249, 12.5f);
            Box(g, 396, 6, 736, 332, true);
            for (int i = 0; i < 3; i++) { GraphicsState st = Larger(g, GX + i * GDX); Dial(g, i); g.Restore(st); }
            return;
        }
        Box(g, 8, 6, 150, 332, false);
        Label(g, "ELEVATOR TRIM", 83, 22, 13);
        Label(g, "NOSE DOWN", 83, 42, 11); Label(g, "NOSE UP", 83, 306, 11);
        Slot(g, 46, TrimTop - 8, TrimBottom + 8, 14);
        float to = TrimY(TakeOff);
        using (Pen p = new Pen(G1000.Ink, 2)) g.DrawLine(p, 26, to, 38, to);
        G1000.Text(g, "T/O", 22, to - 9, 10, G1000.Ink);
        Box(g, 166, 6, 120, 332, false);
        Label(g, "THROTTLE", 226, 22, 14); Faint(g, "PUSH OPEN", 226, 39, 10);
        Slot(g, 240, PullTop - 14, PullBottom + 14, 16);
        Faint(g, "OPEN", 190, PullTop, 11); Faint(g, "IDLE", 190, PullBottom, 11);
        Box(g, 294, 6, 120, 332, false);
        Label(g, "MIXTURE", 354, 22, 14); Faint(g, "PULL LEAN", 354, 39, 10);
        Slot(g, 368, PullTop - 14, PullBottom + 14, 16);
        Faint(g, "RICH", 317, PullTop, 11); Faint(g, "CUTOFF", 317, PullBottom, 11);
        Box(g, 422, 6, 150, 332, false);
        Label(g, "WING FLAPS", 497, 22, 14);
        Slot(g, FlapX, FlapTop - 12, FlapTop + 3 * FlapStep + 12, 16);
        string[] flap = { "UP", "10°", "20°", "FULL" }, speed = { null, "110 KIAS", "85 KIAS", "85 KIAS" };
        for (int i = 0; i < 4; i++)
        {
            float y = FlapTop + i * FlapStep;
            Label(g, flap[i], 452, y, 14);
            if (speed[i] != null) Faint(g, speed[i], 452, y + 15, 9);
            using (Pen p = new Pen(G1000.Dim, 1.5f)) g.DrawLine(p, 475, y, 485, y);
        }
        Box(g, 580, 6, 192, 332, false);
        string[] cabin = { "CABIN HT", "CABIN AIR" };
        for (int i = 0; i < 2; i++)
        {
            float x = 628 + i * 96;
            Label(g, cabin[i], x, 22, 14); Faint(g, "PULL ON", x, 39, 10);
            Slot(g, x, PullTop - 14, PullBottom + 14, 12);
        }
    }

    static float TrimY(double pct) { return (float)(TrimTop + (ClampTrim(pct) - TrimMin) / (TrimMax - TrimMin) * (TrimBottom - TrimTop)); }

    // what control c shows, for telling when to draw it again; v is its value
    public static string Shows(LCtl c, double v)
    {
        double n = Math.Round(v, c.Is == LCtl.Kind.Baro ? 2 : 1);
        return n.ToString(CultureInfo.InvariantCulture) + (c.Is == LCtl.Kind.Flaps ? "/" + Math.Round(N("FLAPDEG")).ToString(CultureInfo.InvariantCulture) : "");
    }
    public static string GaugeShows(int i)
    {
        if (i == 0) return Math.Round(N("IAS"), 1) + "/" + Math.Round(N("TASCAL"), 1);
        if (i == 1) return Math.Round(N("PITCH"), 1) + "/" + Math.Round(N("BANK"), 1) + "/" + Math.Round(N("BARS")) + "/" + (N("SUCT") > 2.3);
        return Math.Round(N("ALTIM")) + "/" + Math.Round(N("BAROHG"), 2);
    }

    // a value of the sim, 0 while there is none
    public static double N(string key)
    {
        object o;
        if (!Feed.Values.TryGetValue(key, out o) || !(o is double)) return 0;
        double d = (double)o;
        return double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;
    }

    // a control at value v; hot: under the pointer, down: being operated; pressed: how far the button in its knob is in, 0 to 1
    public static void Draw(Graphics g, LCtl c, double v, bool hot, bool down, float pressed)
    {
        Color edge = hot ? G1000.Lit : Color.FromArgb(12, 12, 13);
        float x = c.Box.X + c.Box.Width / 2, y = c.Box.Y;
        switch (c.Is)
        {
            case LCtl.Kind.Toggle:
            case LCtl.Kind.Dead:
            {
                bool on = v > 0.5, dead = c.Is == LCtl.Kind.Dead;
                float cy = y + 42;
                G1000.Text(g, c.Label, x, y + 9, 11, dead ? Color.FromArgb(120, 124, 130) : G1000.Ink);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(24, 25, 27))) g.FillEllipse(b, x - 12, cy - 12, 24, 24);
                using (Pen p = new Pen(hot ? G1000.Lit : Color.FromArgb(150, 154, 160), hot ? 2 : 1.4f)) g.DrawEllipse(p, x - 12, cy - 12, 24, 24);
                float ty = cy + (on ? -17 : 17);
                Color f = dead ? Color.FromArgb(110, 113, 118) : c.Face;
                using (Pen p = new Pen(Shade(f, 0.75f), 9)) { p.StartCap = LineCap.Round; g.DrawLine(p, x, cy, x, ty); }
                using (SolidBrush b = new SolidBrush(f)) g.FillEllipse(b, x - 7.5f, ty - 7.5f, 15, 15);
                if (!dead) G1000.Text(g, on ? "ON" : "OFF", x + 25, cy, 10, on ? Green : G1000.Dim);
                break;
            }
            case LCtl.Kind.Key:
            {
                // lit: a white triangle over the key, as the cockpit has it
                bool dead = c.Event == null;
                G1000.Fill(g, c.Box, 5, down ? Color.FromArgb(20, 21, 22) : Color.FromArgb(62, 64, 68), down ? Color.FromArgb(34, 36, 38) : Color.FromArgb(30, 32, 34), edge);
                Color ink = dead ? Color.FromArgb(104, 108, 114) : G1000.Ink;
                float ky = y + c.Box.Height / 2 + (down ? 1 : 0);
                int n = c.Label.IndexOf('\n');
                if (n < 0) G1000.Text(g, c.Label, x, ky + 1, 13, ink);
                else { G1000.Text(g, c.Label.Substring(0, n), x, ky - 5, 11, ink); G1000.Text(g, c.Label.Substring(n + 1), x, ky + 7, 11, ink); }
                if (v > 0.5) using (SolidBrush b = new SolidBrush(Color.White)) g.FillPolygon(b, new[] { new PointF(x - 7, y - 9), new PointF(x + 7, y - 9), new PointF(x, y - 2) });
                break;
            }
            case LCtl.Kind.Backup:
                Knob(g, x, y + 17, 15, down || v > 0.5 ? Color.FromArgb(120, 24, 28) : Red, hot, -1);
                if (v > 0.5) using (Pen p = new Pen(Amber, 2.5f)) g.DrawEllipse(p, x - 15, y + 2, 30, 30);
                break;
            case LCtl.Kind.Mag:
                Slider(g, MX + Math.Max(0, Math.Min(4, (int)Math.Round(v))) * MStep, 22, Color.FromArgb(214, 188, 120), Color.FromArgb(136, 112, 60), edge);
                break;
            case LCtl.Kind.Brake:
            {
                // the handle stands upright when set and lies across when released
                bool on = v > 0.5;
                const float cy = 289;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 14, 15))) g.FillEllipse(b, x - 19, cy - 19, 38, 38);
                using (Pen p = new Pen(Color.FromArgb(90, 94, 100), 1.4f)) g.DrawEllipse(p, x - 19, cy - 19, 38, 38);
                RectangleF bar = !on ? new RectangleF(x - 30, cy - 11, 60, 22) : new RectangleF(x - 11, cy - 30, 22, 60);
                G1000.Fill(g, bar, 9, Color.FromArgb(96, 98, 102), Color.FromArgb(36, 37, 39), edge);
                using (Pen p = new Pen(on ? Amber : Color.FromArgb(150, 154, 160), 3))
                    if (!on) g.DrawLine(p, x - 21, cy, x + 21, cy); else g.DrawLine(p, x, cy - 21, x, cy + 21);
                G1000.Text(g, on ? "SET" : "RELEASED", x, 328, 13, on ? Amber : G1000.Dim);
                break;
            }
            case LCtl.Kind.Baro:
                G1000.Ring(g, x, y + 15, 14, (float)(v / c.Step * 15 % 360), hot, down);
                break;
            case LCtl.Kind.Pull: Pull(g, c, x, v, hot, pressed); break;
            case LCtl.Kind.PushPull:
            {
                // among the light switches, its state beside it as theirs is; pulled out it is on
                bool outside = v > 0.5;
                float ky = y + 34 + (outside ? 22 : 0);
                G1000.Text(g, "ALT STATIC AIR", x, y + 9, 11, G1000.Ink);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 14, 15))) g.FillEllipse(b, x - 15, y + 19, 30, 30);
                using (Pen p = new Pen(Color.FromArgb(150, 154, 160), 1.4f)) g.DrawEllipse(p, x - 15, y + 19, 30, 30);
                using (Pen p = new Pen(Color.FromArgb(140, 144, 150), 7)) g.DrawLine(p, x, y + 34, x, ky);
                Knob(g, x, ky, 13, c.Face, hot, -1);
                G1000.Text(g, outside ? "ON" : "OFF", x + 27, y + 42, 10, outside ? Amber : G1000.Dim);
                break;
            }
            case LCtl.Kind.Flaps:
            {
                float fy = FlapTop + (float)(Math.Max(0, Math.Min(100, v)) / 100 * 3 * FlapStep), real = FlapTop + (float)Math.Max(0, Math.Min(3, N("FLAPDEG") / 10)) * FlapStep;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(0x20, 0xCE, 0xFF))) g.FillPolygon(b, new[] { new PointF(499, real), new PointF(488, real - 6), new PointF(488, real + 6) });
                G1000.Fill(g, new RectangleF(FlapX - 26, fy - 13, 64, 26), 9, Color.FromArgb(206, 208, 210), Color.FromArgb(120, 123, 128), edge);
                using (Pen p = new Pen(Color.FromArgb(60, 62, 66), 2)) g.DrawLine(p, FlapX - 15, fy, FlapX + 27, fy);
                break;
            }
            case LCtl.Kind.Trim:
            {
                using (SolidBrush b = new SolidBrush(G1000.Ink))
                {
                    float ty = TrimY(v);
                    g.FillRectangle(b, 40, ty - 2.5f, 12, 5);
                }
                RectangleF w = new RectangleF(82, TrimTop - 8, 44, TrimBottom - TrimTop + 16);
                G1000.Fill(g, w, 10, Color.FromArgb(20, 21, 22), Color.FromArgb(20, 21, 22), edge);
                // the wheel's ridges, seen from its edge: closer together towards the ends
                double turn = v * 6;
                float mid = (w.Top + w.Bottom) / 2, half = w.Height / 2 - 6;
                for (int i = 0; i < 24; i++)
                {
                    double a = (i * 15 + turn) % 360 * Math.PI / 180;
                    if (Math.Cos(a) <= 0.05) continue;
                    float ry = mid + (float)Math.Sin(a) * half;
                    int lum = 40 + (int)(70 * Math.Cos(a));
                    using (Pen p = new Pen(Color.FromArgb(lum, lum, lum + 3), 1 + 6 * (float)Math.Cos(a))) g.DrawLine(p, w.Left + 6, ry, w.Right - 6, ry);
                }
                G1000.Text(g, (v > 0.05 ? "UP " : v < -0.05 ? "DN " : "") + Math.Abs(v).ToString("0", CultureInfo.InvariantCulture) + " %", 83, 323, 12, G1000.Dim);
                break;
            }
        }
    }


    static Color Shade(Color c, float f)
    {
        return Color.FromArgb(Math.Min(255, (int)(c.R * f)), Math.Min(255, (int)(c.G * f)), Math.Min(255, (int)(c.B * f)));
    }

    // a knob on its shaft; button: how far its button is in, 0 to 1, or -1 if it has none
    static void Knob(Graphics g, float x, float y, float r, Color face, bool hot, float button)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(100, 0, 0, 0))) g.FillEllipse(b, x - r - 1, y - r + 2, 2 * r + 2, 2 * r + 2);
        RectangleF q = new RectangleF(x - r, y - r, 2 * r, 2 * r);
        using (LinearGradientBrush b = new LinearGradientBrush(q, Shade(face, 1.5f), Shade(face, 0.6f), 60f)) g.FillEllipse(b, q);
        using (Pen p = new Pen(hot ? G1000.Lit : Color.FromArgb(120, 124, 128), hot ? 2 : 1.1f)) g.DrawEllipse(p, q);
        float s = r * ButtonPart;
        if (button < 0)
        {
            using (Pen p = new Pen(Shade(face, 0.45f), 1.5f)) g.DrawEllipse(p, x - s, y - s, 2 * s, 2 * s);
            return;
        }
        // further in: smaller, darker and lower in its hole, whose upper edge throws a shadow on it
        using (SolidBrush b = new SolidBrush(Color.FromArgb(10, 10, 11))) g.FillEllipse(b, x - s - 1.5f, y - s - 1.5f, 2 * s + 3, 2 * s + 3);
        s *= 1 - 0.26f * button;
        float cy = y + r * 0.07f * button, lum = 1 - 0.45f * button;
        RectangleF t = new RectangleF(x - s, cy - s, 2 * s, 2 * s);
        using (LinearGradientBrush b = new LinearGradientBrush(t, Shade(Color.FromArgb(224, 226, 222), lum), Shade(Color.FromArgb(150, 152, 148), lum), 60f)) g.FillEllipse(b, t);
    }

    static void Pull(Graphics g, LCtl c, float x, double v, bool hot, float pressed)
    {
        float y = PullY(c, v);
        using (Pen p = new Pen(Color.FromArgb(150, 154, 160), c.OutIsOn ? 6 : 8)) if (y > PullTop) g.DrawLine(p, x, PullTop - 6, x, y);
        Knob(g, x, y, KnobR(c), c.Face, hot, c.Button ? pressed : -1);
        G1000.Text(g, Math.Round(v).ToString(CultureInfo.InvariantCulture) + " %", x, 320, c.OutIsOn ? 12 : 14, G1000.Ink);
    }

    // -------------------------------------------------------------- the standby instruments
    static readonly double[] KnotsAt = { 0, 40, 60, 80, 100, 120, 140, 160, 180, 200 }, KnotsAngle = { 0, 34, 78, 124, 160, 196, 227, 256, 285, 316 };
    static float Knots(double kt)
    {
        kt = Math.Max(0, Math.Min(205, kt));
        int i = 1;
        while (i < KnotsAt.Length - 1 && kt > KnotsAt[i]) i++;
        return (float)(KnotsAngle[i - 1] + (kt - KnotsAt[i - 1]) / (KnotsAt[i] - KnotsAt[i - 1]) * (KnotsAngle[i] - KnotsAngle[i - 1]));
    }

    static void Tick(Graphics g, float cx, float deg, float r0, float r1, Color c, float w)
    {
        double a = deg * Math.PI / 180;
        float s = (float)Math.Sin(a), k = -(float)Math.Cos(a);
        using (Pen p = new Pen(c, w)) g.DrawLine(p, cx + s * r0, GY + k * r0, cx + s * r1, GY + k * r1);
    }
    static void On(Graphics g, string t, float cx, float deg, float r, float size)
    {
        double a = deg * Math.PI / 180;
        G1000.Text(g, t, cx + (float)Math.Sin(a) * r, GY - (float)Math.Cos(a) * r, size, Color.White);
    }
    static void Arc(Graphics g, float cx, double from, double to, float r, Color c, float w)
    {
        float a = Knots(from);
        using (Pen p = new Pen(c, w)) g.DrawArc(p, cx - r, GY - r, 2 * r, 2 * r, a - 90, Knots(to) - a);
    }

    // an instrument's face, which does not move
    static void Dial(Graphics g, int i)
    {
        float cx = GX + i * GDX;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 32, 35))) g.FillEllipse(b, cx - GR - 2, GY - GR - 2, 2 * GR + 4, 2 * GR + 4);
        using (Pen p = new Pen(Color.FromArgb(104, 108, 114), 2)) g.DrawEllipse(p, cx - GR - 1, GY - GR - 1, 2 * GR + 2, 2 * GR + 2);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(10, 11, 12))) g.FillEllipse(b, cx - GR + 4, GY - GR + 4, 2 * GR - 8, 2 * GR - 8);
        if (i == 0)
        {
            Arc(g, cx, 48, 129, 77, Color.FromArgb(40, 170, 80), 5);
            Arc(g, cx, 129, 163, 77, Color.FromArgb(230, 200, 40), 5);
            Arc(g, cx, 40, 85, 71.5f, Color.White, 4);
            for (int kt = 40; kt <= 200; kt += 5) Tick(g, cx, Knots(kt), kt % 10 == 0 ? 66 : 71, 79, Color.White, kt % 10 == 0 ? 2 : 1);
            Tick(g, cx, Knots(163), 64, 80, Color.Red, 3);
            for (int kt = 40; kt <= 200; kt += 20) On(g, kt.ToString(CultureInfo.InvariantCulture), cx, Knots(kt), 53, 13);
            G1000.Text(g, "KNOTS", cx, GY + 28, 9, G1000.Dim);
        }
        else if (i == 2)
        {
            for (int t = 0; t < 50; t++) Tick(g, cx, t * 7.2f, t % 5 == 0 ? 67 : 73, 79, Color.White, t % 5 == 0 ? 2 : 1);
            for (int t = 0; t < 10; t++) On(g, t.ToString(CultureInfo.InvariantCulture), cx, t * 36, 57, 15);
            G1000.Text(g, "ALT", cx - 24, GY - 18, 11, Color.White);
        }
    }

    // what moves on instrument i
    public static void DrawGauge(Graphics g, int i)
    {
        float cx = GX + i * GDX;
        GraphicsState whole = Larger(g, cx);
        if (i == 0)
        {
            double cal = N("TASCAL");
            if (cal > 0.05) G1000.Text(g, "TAS " + cal.ToString("0.#", CultureInfo.InvariantCulture), cx, GY - 30, 9, G1000.Dim);
            Hand(g, cx, Knots(N("IAS")), 70, 6, 18, Color.White);
        }
        else if (i == 1) Horizon(g, cx);
        else
        {
            double alt = N("ALTIM");
            G1000.Fill(g, new RectangleF(cx + 13, GY - 9, 40, 18), 2, Color.FromArgb(28, 29, 31), Color.FromArgb(28, 29, 31), Color.FromArgb(120, 124, 130));
            G1000.Text(g, N("BAROHG").ToString("0.00", CultureInfo.InvariantCulture), cx + 33, GY + 1, 12, Color.White);
            // 10,000 ft: a thin hand with a triangle at the rim; 1,000 ft: short and wide; 100 ft: long
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, GY);
            g.RotateTransform((float)(alt / 100000 * 360 % 360));
            using (Pen p = new Pen(Color.White, 1.5f)) g.DrawLine(p, 0, 0, 0, -66);
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillPolygon(b, new[] { new PointF(0, -66), new PointF(-6, -78), new PointF(6, -78) });
            g.Restore(st);
            Hand(g, cx, (float)(alt / 10000 * 360 % 360), 42, 10, 12, Color.White);
            Hand(g, cx, (float)(alt / 1000 * 360 % 360), 70, 6, 18, Color.White);
        }
        g.Restore(whole);
    }

    static void Hand(Graphics g, float cx, float deg, float len, float w, float tail, Color c)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(cx, GY);
        g.RotateTransform(deg);
        using (SolidBrush b = new SolidBrush(c))
        using (Pen p = new Pen(Color.Black, 1))
        {
            PointF[] hand = { new PointF(0, -len), new PointF(w / 2, -len + w * 1.6f), new PointF(w / 2 * 0.8f, 0), new PointF(-w / 2 * 0.8f, 0), new PointF(-w / 2, -len + w * 1.6f) };
            g.FillPolygon(b, hand); g.DrawPolygon(p, hand);
            using (Pen t = new Pen(Color.FromArgb(70, 72, 76), w * 0.8f)) g.DrawLine(t, 0, 0, 0, tail);
            using (SolidBrush hub = new SolidBrush(Color.FromArgb(48, 50, 54))) g.FillEllipse(hub, -7, -7, 14, 14);
        }
        g.Restore(st);
    }

    // The sim's pitch is + nose down and its bank + left wing down.
    static void Horizon(Graphics g, float cx)
    {
        const float R = GR - 5, Deg = 1.7f;
        float pitch = -(float)Math.Max(-40, Math.Min(40, N("PITCH"))), bank = -(float)N("BANK");
        GraphicsState st = g.Save();
        g.TranslateTransform(cx, GY);
        GraphicsState level = g.Save();
        g.RotateTransform(-bank);
        // the disc first (its rim smooth), then the ground as a part of it, so no clipping is needed
        float y = Math.Max(-R + 1, Math.Min(R - 1, pitch * Deg));
        using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 128, 190))) g.FillEllipse(b, -R, -R, 2 * R, 2 * R);
        float a = (float)(Math.Asin(y / R) * 180 / Math.PI);
        using (GraphicsPath ground = new GraphicsPath())
        using (SolidBrush b = new SolidBrush(Color.FromArgb(126, 78, 42)))
        {
            ground.AddArc(-R, -R, 2 * R, 2 * R, a, 180 - 2 * a);
            ground.CloseFigure();
            g.FillPath(b, ground);
        }
        float half = (float)Math.Sqrt(R * R - y * y);
        using (Pen p = new Pen(Color.White, 2)) g.DrawLine(p, -half, y, half, y);
        using (Pen p = new Pen(Color.White, 1.3f))
            for (int d = -30; d <= 30; d += 5)
            {
                float ly = (pitch - d) * Deg, w = d % 10 == 0 ? 20 : 9;
                if (d == 0 || Math.Abs(ly) > 48) continue;
                g.DrawLine(p, -w, ly, w, ly);
            }
        // the bank scale turns with the horizon; the pointer at the top stays
        foreach (int t in new[] { -90, -60, -30, -20, -10, 0, 10, 20, 30, 60, 90 })
        {
            GraphicsState s2 = g.Save();
            g.RotateTransform(t);
            using (Pen p = new Pen(Color.White, t % 30 == 0 ? 2.4f : 1.3f)) g.DrawLine(p, 0, -R + 1, 0, -R + (t % 30 == 0 ? 12 : 8));
            g.Restore(s2);
        }
        g.Restore(level);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(250, 150, 40)))
            g.FillPolygon(b, new[] { new PointF(0, -R + 13), new PointF(-6, -R + 24), new PointF(6, -R + 24) });
        float bars = -(float)N("BARS") / 100 * 12;
        using (Pen p = new Pen(Color.FromArgb(250, 150, 40), 3.4f))
        {
            g.DrawLine(p, -42, bars, -15, bars); g.DrawLine(p, 15, bars, 42, bars);
            g.DrawLines(p, new[] { new PointF(-15, bars), new PointF(0, bars + 8), new PointF(15, bars) });
        }
        if (N("SUCT") <= 2.3)
        {
            using (SolidBrush b = new SolidBrush(Red)) g.FillRectangle(b, 24, 28, 34, 15);
            G1000.Text(g, "GYRO", 41, 36, 11, Color.White);
        }
        g.Restore(st);
    }
}

// The Skyhawk's window: the two units, the audio panel and the panel under it (Lower), in logical units scaled to
// the window with the aspect kept.
class SkyhawkForm : PanelWindow
{
    const string Keys_ = "c172.";        // its keys in MSFS_PAP.ini
    const float StepPx = 9;              // a knob dragged this far (logical) turns one step
    bool stacked;                        // the MFD under the PFD (a tall window) rather than beside it
    float k = 1, ox, oy;                 // logical -> client pixels: x * k + ox
    Bitmap background;
    bool paintedReady, paintedConnected;
    readonly float[,,] turned = new float[2, G1000.Controls.Length, 2];   // degrees each ring has been turned
    int hotU = -1, hotC = -1, hotPart;   // the part under the pointer
    int downU = -1, downC = -1, downPart; // the part being operated
    PointF downAt;
    int dragged;                         // steps a dragged knob has turned
    bool wasDragged;
    int lost;                            // frames with the button found up while operating
    int wheel;                           // wheel movement short of a notch
    // the panel under the units (Lower): the control under the pointer and the one being operated
    int hotL = -1, downL = -1;
    readonly float[] pressed = new float[Lower.Controls.Length];   // how far the button in a lever's knob is in, 0 to 1
    int wheeled = -1, wheeledAt;         // the lever last moved with the wheel, and when
    int startAt;                         // the position the magnetos' slider was in when taken
    double startV;                       // a lever's value when it was taken
    bool startUsed;                      // the key was held at START, let go at startEnd; startAgain: when BOTH was last sent
    int startEnd, startAgain;
    readonly string[] shown = new string[Lower.Controls.Length], gauges = new string[3];
    readonly Dictionary<string, double> asked = new Dictionary<string, double>();    // set, but not yet said back by the sim
    readonly Dictionary<string, int> askedAt = new Dictionary<string, int>();
    readonly Timer pan = new Timer();    // an arrow of the stick held: pans again

    static bool Ready { get { object o; return Feed.Connected && Feed.Values.TryGetValue("G1000", out o) && (bool)o; } }
    float CW { get { return stacked ? G1000.W : 2 * G1000.W; } }
    float CH { get { return stacked ? TallH : WideH; } }
    const float Top_ = 40;               // the plate over the units, without controls: in full screen the window buttons appear there
    static readonly float WideH = Top_ + Lower.AudioH + G1000.H + Lower.H, TallH = Top_ + 2 * (Lower.AudioH + G1000.H) + Lower.H * (Fit(0) + Fit(1));
    float UX(int u) { return stacked ? 0 : u * G1000.W; }
    float UY(int u) { return Top_ + (stacked ? u * G1000.H : 0); }
    const int Parts = 4;
    // Lower's parts: 0 and 1 at the bottom (in the tall arrangement the wide one is made smaller to fit), 2 and 3 over them
    static float Fit(int h) { return Math.Min(1, G1000.W / Lower.Wide[h]); }
    float LK(int h) { return stacked ? Fit(h) : 1; }
    float LX(int h) { return stacked ? (G1000.W - Lower.Wide[h] * Fit(h)) / 2 : h == 1 ? Lower.Wide[0] : h == 3 ? Lower.Wide[2] : 0; }
    float LY(int h)
    {
        if (h > 1) return Top_ + (stacked ? 2 * G1000.H + (h - 2) * Lower.AudioH : G1000.H);
        return Top_ + (stacked ? 2 * (Lower.AudioH + G1000.H) + h * Lower.H * Fit(0) : Lower.AudioH + G1000.H);
    }

    public SkyhawkForm()
    {
        Text = PanelApp.Name + " - C172";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        BackColor = Color.Black;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(480, 240);
        popups = new Popups(this);
        TitleStrip strip = new TitleStrip(this);
        FormClosed += delegate { strip.Dispose(); };

        ContextMenuStrip menu = new ContextMenuStrip();
        fullItem = new ToolStripMenuItem("전체 화면 (F11)", null, delegate { SetFullScreen(!fullScreen); });
        menu.Items.Add(fullItem);
        menu.Items.Add(new ToolStripMenuItem("팝업창 모두 풀기", null, delegate { popups.ReleaseAll(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("기체 선택", null, delegate { BackToPicker(); }));
        menu.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Close(); }));
        ContextMenuStrip = menu;

        LoadSettings();
        Timer frame = new Timer();
        frame.Interval = 50;
        frame.Tick += delegate
        {
            // a release that never came
            if (downC >= 0 && (MouseButtons & MouseButtons.Left) == 0 && ++lost > 6) Release(false);
            if (downL >= 0 && (MouseButtons & MouseButtons.Left) == 0 && ++lost > 6) ReleaseLower();
            StopStarter();
            MoveButtons();
            if (Ready != paintedReady || Feed.Connected != paintedConnected) Invalidate();
            else if (Ready) RedrawChanged();
        };
        frame.Start();
        pan.Interval = 200;              // as often as the cockpit's stick pans while held
        pan.Tick += delegate { if (downC >= 0) Pan(downU, downPart); else pan.Stop(); };
        Timer saveSoon = new Timer();
        saveSoon.Interval = 1000;
        saveSoon.Tick += delegate { saveSoon.Stop(); SaveSettings(); };
        Move += delegate { popups.Follow(); saveSoon.Stop(); saveSoon.Start(); };
        Resize += delegate
        {
            // maximized some other way (dragged to the top edge): full screen instead
            if (WindowState == FormWindowState.Maximized && !fullScreen && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { if (WindowState == FormWindowState.Maximized) SetFullScreen(true); });
            Relayout();
            popups.Follow();
            saveSoon.Stop(); saveSoon.Start();
        };
        Activated += delegate { popups.Raise(); };
        Deactivate += delegate { Release(false); ReleaseLower(); };
        FormClosing += delegate
        {
            Release(false);
            ReleaseLower();
            SaveSettings();
            if (ToPicker) popups.HandOver();
            popups.ReleaseAll();
        };
        FormClosed += delegate { frame.Dispose(); pan.Dispose(); saveSoon.Dispose(); };
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F11) SetFullScreen(!fullScreen);
            else if (e.KeyCode == Keys.Escape && fullScreen) SetFullScreen(false);
        };
        Relayout();
    }

    // ---------------------------------------------------------------- layout
    protected override void Relayout()
    {
        Size c = ClientSize;
        if (c.Width < 1 || c.Height < 1) return;
        // the arrangement in which the units come out larger
        float side = Math.Min(c.Width / (2 * G1000.W), c.Height / WideH),
            tall = Math.Min(c.Width / G1000.W, c.Height / TallH);
        stacked = tall > side;
        k = Math.Max(side, tall);
        ox = (float)Math.Round((c.Width - CW * k) / 2);
        oy = (float)Math.Round((c.Height - CH * k) / 2);
        if (background != null) { background.Dispose(); background = null; }
        Invalidate();
    }

    // the strip stays over the plate at the top, off the units' uppermost knobs
    public override int StripHeight { get { return Math.Max(20, Math.Min(base.StripHeight, (int)(oy + Top_ * k))); } }

    public override bool SlotShown(int i) { return i < 2; }

    public override Rectangle SlotScreenRect(int i)
    {
        if (i > 1) return Rectangle.Empty;
        Rectangle r = ClientRect(new RectangleF(UX(i) + G1000.SX, UY(i) + G1000.SY, G1000.SW, G1000.SH));
        return new Rectangle(PointToScreen(r.Location), r.Size);
    }

    // PFD 0, MFD 1. The screens' own names in the aircraft are AS1000_PFD_1 and AS1000_PFD_2 (the MFD's).
    public override int SlotFor(string title)
    {
        string[] w = TitleWords(title);
        if (Array.IndexOf(w, "MFD") >= 0) return 1;
        int p = Array.IndexOf(w, "PFD");
        if (p < 0) return -1;
        return p + 1 < w.Length && w[p + 1] == "2" ? 1 : 0;
    }

    Rectangle ClientRect(RectangleF r)
    {
        int x0 = Px(ox + r.Left * k), y0 = Px(oy + r.Top * k);
        return new Rectangle(x0, y0, Px(ox + r.Right * k) - x0, Px(oy + r.Bottom * k) - y0);
    }

    // ---------------------------------------------------------------- drawing
    void Unit(Graphics g, int u) { Origin(g, UX(u), UY(u), 1); }
    void Origin(Graphics g, float x, float y, float scale)
    {
        g.ResetTransform();
        g.TranslateTransform(ox + x * k, oy + y * k);
        g.ScaleTransform(k * scale, k * scale);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (background == null)
        {
            background = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
            using (Graphics b = Graphics.FromImage(background))
            {
                b.Clear(Color.Black);
                G1000.Quality(b);
                for (int u = 0; u < (stacked ? 1 : 2); u++) { Origin(b, UX(u), 0, 1); G1000.DrawTop(b, u, Top_); }
                for (int u = 0; u < 2; u++) { Unit(b, u); G1000.DrawUnit(b, u); }
                for (int h = 0; h < Parts; h++) { Origin(b, LX(h), LY(h), LK(h)); Lower.DrawHalf(b, h); }
            }
        }
        g.DrawImageUnscaled(background, 0, 0);
        G1000.Quality(g);
        for (int u = 0; u < 2; u++)
        {
            Unit(g, u);
            for (int i = 0; i < G1000.Controls.Length; i++)
            {
                if (!e.ClipRectangle.IntersectsWith(CtlRect(u, i))) continue;
                bool down = u == downU && i == downC;
                int hot = down ? downPart : u == hotU && i == hotC ? hotPart : 0;
                G1000.Draw(g, G1000.Controls[i], hot, down, turned[u, i, 0], turned[u, i, 1]);
            }
        }
        for (int h = 0; h < Parts; h++)
        {
            Origin(g, LX(h), LY(h), LK(h));
            if (h == 0)
                for (int i = 0; i < 3; i++) if (e.ClipRectangle.IntersectsWith(LowRect(0, Lower.GaugeBox(i)))) Lower.DrawGauge(g, i);
            for (int i = 0; i < Lower.Controls.Length; i++)
            {
                LCtl c = Lower.Controls[i];
                if (c.Half == h && e.ClipRectangle.IntersectsWith(LowRect(i))) Lower.Draw(g, c, Value(c.Key), i == hotL || i == downL, i == downL, pressed[i]);
            }
        }
        g.ResetTransform();
        paintedConnected = Feed.Connected;
        paintedReady = Ready;
        if (paintedReady) return;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(0xD8, 0, 0, 0))) g.FillRectangle(b, ClientRectangle);
        using (Font f = new Font("Bahnschrift", Math.Max(8, 40 * k), FontStyle.Regular, GraphicsUnit.Pixel))
        using (Font f2 = new Font("Bahnschrift", Math.Max(6, 22 * k), FontStyle.Regular, GraphicsUnit.Pixel))
        using (StringFormat sf = new StringFormat())
        using (SolidBrush b = new SolidBrush(Color.FromArgb(0x20, 0xCE, 0xFF)))
        {
            sf.Alignment = sf.LineAlignment = StringAlignment.Center;
            float my = ClientSize.Height / 2f;
            g.DrawString(paintedConnected ? "WAITING FOR THE SKYHAWK G1000" : "WAITING FOR MSFS2020", f, Brushes.WhiteSmoke, new RectangleF(0, my - 60 * k, ClientSize.Width, 60 * k), sf);
            g.DrawString(PanelApp.Name + " - C172 (Skyhawk G1000)", f2, b, new RectangleF(0, my + 10 * k, ClientSize.Width, 40 * k), sf);
        }
    }

    // control i of unit u in client pixels, with room for its edge and shadow
    Rectangle CtlRect(int u, int i)
    {
        RectangleF r = G1000.Controls[i].Box;
        r.Offset(UX(u), UY(u));
        r.Inflate(4, 4);
        return ClientRect(r);
    }
    void Redraw(int u, int i) { if (u >= 0 && i >= 0) Invalidate(CtlRect(u, i)); }

    // ---------------------------------------------------------------- the panel under the units
    // a control's place in client pixels: its box, with the trim's state under it or an audio key's light over it
    Rectangle LowRect(int i)
    {
        LCtl c = Lower.Controls[i];
        RectangleF r = c.Box;
        if (c.Is == LCtl.Kind.Trim) r = RectangleF.FromLTRB(r.Left, r.Top, r.Right, r.Bottom + 36);
        else if (c.Is == LCtl.Kind.Key) r = RectangleF.FromLTRB(r.Left, r.Top - 7, r.Right, r.Bottom);
        return LowRect(c.Half, r);
    }
    Rectangle LowRect(int h, RectangleF r)
    {
        r.Inflate(4, 4);
        float s = LK(h);
        return ClientRect(new RectangleF(LX(h) + r.X * s, LY(h) + r.Y * s, r.Width * s, r.Height * s));
    }
    void RedrawLower(int i) { if (i >= 0) Invalidate(LowRect(i)); }

    // what has changed in the sim since it was last looked at is drawn again
    void RedrawChanged()
    {
        for (int i = 0; i < Lower.Controls.Length; i++)
        {
            LCtl c = Lower.Controls[i];
            if (c.Key == null) continue;
            string now = Lower.Shows(c, Value(c.Key));
            if (now == shown[i]) continue;
            shown[i] = now;
            RedrawLower(i);
        }
        for (int i = 0; i < 3; i++)
        {
            string now = Lower.GaugeShows(i);
            if (now == gauges[i]) continue;
            gauges[i] = now;
            Invalidate(LowRect(0, Lower.GaugeBox(i)));
        }
    }

    // a value as the panel shows it: what was just asked for, until the sim has had time to say it back; else the sim's
    double Value(string key)
    {
        if (key == null) return 0;
        int at;
        if (askedAt.TryGetValue(key, out at))
        {
            if ((downL >= 0 && Lower.Controls[downL].Key == key) || unchecked(Environment.TickCount - at) < 800) return asked[key];
            askedAt.Remove(key);
        }
        // the intercom: with the pilot isolated (mode 0), the crew (1) or the copilot (2)
        if (key == "ICS1") return Lower.N("ICSON") > 0.5 && Lower.N("ICSMODE") < 1.5 ? 1 : 0;
        if (key == "ICS2") return Lower.N("ICSON") > 0.5 && Lower.N("ICSMODE") > 0.5 ? 1 : 0;
        if (key != "MAG") return Lower.N(key);
        bool l = Lower.N("MAGL") > 0.5, r = Lower.N("MAGR") > 0.5;
        return l && r ? (Lower.N("STARTER") > 0.5 ? 4 : 3) : l ? 2 : r ? 1 : 0;
    }

    // sets control c: v as Value has it, sent as the input event wants it
    void Ask(LCtl c, double v, double sent)
    {
        asked[c.Key] = v;
        askedAt[c.Key] = Environment.TickCount;
        Sim.AppSend("B:" + c.Event, sent);
        RedrawLower(Array.IndexOf(Lower.Controls, c));
    }
    void AskPull(LCtl c, double pct)
    {
        pct = Math.Round(Math.Max(0, Math.Min(100, pct)), 1);
        if (pct != Value(c.Key)) Ask(c, pct, pct / 100 * c.Max);
    }
    void AskFlaps(LCtl c, int i) { double v = Math.Round(i * 100 / 3.0, 1); if (Math.Abs(v - Value(c.Key)) > 1) Ask(c, v, Math.Round(i * 16384 / 3.0)); }
    void AskTrim(LCtl c, double pct) { pct = Math.Round(Lower.ClampTrim(pct), 1); if (pct != Value(c.Key)) Ask(c, pct, Math.Round(pct / 100 * 16384)); }
    void AskMag(LCtl c, int i) { if (i != (int)Value(c.Key)) Ask(c, i, i); }
    void AskStep(LCtl c, int n) { Ask(c, Math.Max(c.Lo, Math.Min(c.Hi, Value(c.Key) + n * c.Step)), Math.Max(c.Lo, Math.Min(c.Hi, Value(c.Key) + n * c.Step))); }

    int LowerAt(Point p)
    {
        PointF l = Logical(p);
        for (int i = 0; i < Lower.Controls.Length; i++)
            if (Lower.Controls[i].Event != null && Lower.Controls[i].Box.Contains(InHalf(i, l))) return i;
        return -1;
    }
    PointF InHalf(int i, PointF l) { int h = Lower.Controls[i].Half; return new PointF((l.X - LX(h)) / LK(h), (l.Y - LY(h)) / LK(h)); }

    void SetHotLower(int i)
    {
        if (i == hotL) return;
        RedrawLower(hotL); RedrawLower(i);
        hotL = i;
        wheel = 0;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
    }

    void PressLower(int i, Point p)
    {
        LCtl c = Lower.Controls[i];
        PointF at = InHalf(i, Logical(p));
        SetHotLower(i);
        startV = Value(c.Key);
        downL = i;
        downAt = Logical(p);
        dragged = 0;
        wasDragged = false;
        lost = 0;
        Capture = true;
        switch (c.Is)
        {
            case LCtl.Kind.Key:
                if (c.Key == null) Sim.AppSend("B:" + c.Event, 1);
                else { double to = c.Select || startV < 0.5 ? 1 : 0; Ask(c, to, to); }
                break;
            case LCtl.Kind.Toggle: case LCtl.Kind.Brake: case LCtl.Kind.PushPull: case LCtl.Kind.Backup:
                Ask(c, startV > 0.5 ? 0 : 1, startV > 0.5 ? 0 : 1);
                break;
            case LCtl.Kind.Mag:
                AskMag(c, Lower.MagAt(at));
                startAt = (int)Value(c.Key);
                break;
            case LCtl.Kind.Flaps: AskFlaps(c, Lower.FlapAt(at)); break;
        }
        MoveButtons();
        RedrawLower(i);
    }

    void DragLower(Point p)
    {
        LCtl c = Lower.Controls[downL];
        PointF l = Logical(p);
        float dx = l.X - downAt.X, dy = l.Y - downAt.Y;
        if (Math.Abs(dx) + Math.Abs(dy) > 6) wasDragged = true;
        if (c.Is == LCtl.Kind.Flaps) AskFlaps(c, Lower.FlapAt(InHalf(downL, l)));
        else if (c.Is == LCtl.Kind.Baro)
        {
            int n = (int)(dx / StepPx);
            if (n != dragged) { AskStep(c, Math.Max(-5, Math.Min(5, n - dragged))); dragged = n; }
        }
        else if (!wasDragged) return;
        else if (c.Is == LCtl.Kind.Mag)
        {
            // left and right through the positions, back as well; START holds as long as the button is down
            int to = startAt + (int)Math.Round(dx / LK(c.Half) / Lower.SlideStep);
            AskMag(c, Math.Max(0, Math.Min(4, to)));
        }
        else if (c.Is == LCtl.Kind.Pull) AskPull(c, startV + (c.OutIsOn ? dy : -dy) / Lower.Travel() * 100);
        else if (c.Is == LCtl.Kind.Trim)
        {
            AskTrim(c, startV + dy / 8);     // the wheel down: nose up
            // and it stays there until let go, whatever the autopilot trims meanwhile
            Sim.AppHold("B:" + c.Event, Math.Round(Value(c.Key) / 100 * 16384), 25);
        }
    }

    void ReleaseLower()
    {
        if (downL < 0) return;
        int i = downL;
        LCtl c = Lower.Controls[i];
        if (askedAt.ContainsKey(c.Key ?? "")) askedAt[c.Key] = Environment.TickCount;
        downL = -1;
        Capture = false;
        if (c.Is == LCtl.Kind.Trim) Sim.AppHold(null);
        if (c.Is == LCtl.Kind.Mag && Value(c.Key) > 3.5)    // START springs back to BOTH
        {
            Ask(c, 3, 3);
            startUsed = true;
            startEnd = startAgain = Environment.TickCount;
        }
        else if (c.Is == LCtl.Kind.Baro && !wasDragged) AskStep(c, InHalf(i, downAt).X < c.Box.X + c.Box.Width / 2 ? -1 : 1);
        RedrawLower(i);
    }

    // the button in a lever's knob goes in while the lever is moved, and comes out after
    void MoveButtons()
    {
        for (int i = 0; i < pressed.Length; i++)
        {
            if (!Lower.Controls[i].Button) continue;
            bool moving = i == downL || i == wheeled && unchecked(Environment.TickCount - wheeledAt) < 350;
            float to = moving ? Math.Min(1, pressed[i] + 0.35f) : Math.Max(0, pressed[i] - 0.35f);
            if (to == pressed[i]) continue;
            pressed[i] = to;
            RedrawLower(i);
        }
    }

    // The aircraft stops the starter on BOTH only if it already runs, so after a very short START the BOTH may have
    // come too early: it is sent again while the starter still runs, for 3 s after the key was let go.
    void StopStarter()
    {
        if (!startUsed || downL >= 0) return;
        int now = Environment.TickCount;
        if (unchecked(now - startEnd) > 3000) { startUsed = false; return; }
        if (unchecked(now - startAgain) < 300 || Lower.N("STARTER") < 0.5 || Lower.N("MAGL") < 0.5 || Lower.N("MAGR") < 0.5) return;
        startAgain = now;
        Sim.AppSend("B:ENGINE_Magneto_1", 3);
    }

    void WheelLower(int i, int delta)
    {
        SetHotLower(i);
        wheel += delta;
        int n = wheel / 120;
        wheel -= n * 120;
        if (n == 0) return;
        LCtl c = Lower.Controls[i];
        double v = Value(c.Key);
        switch (c.Is)
        {
            case LCtl.Kind.Pull:
                AskPull(c, v + (c.OutIsOn ? -5 : 2) * n);        // up pushes in
                wheeled = i;
                wheeledAt = Environment.TickCount;
                break;
            case LCtl.Kind.Trim: AskTrim(c, v - n); break;                              // up: nose down
            case LCtl.Kind.Flaps: AskFlaps(c, Math.Max(0, Math.Min(3, (int)Math.Round(v * 3 / 100) - n))); break;
            case LCtl.Kind.Mag: if (v < 3.5) AskMag(c, Math.Max(0, Math.Min(3, (int)v + n))); break;    // not on to START
            case LCtl.Kind.Baro: AskStep(c, n); break;
        }
    }

    // ---------------------------------------------------------------- the mouse
    PointF Logical(Point c) { return new PointF((c.X - ox) / k, (c.Y - oy) / k); }

    // the control under a point of the window, if any
    bool At(Point c, out int u, out int i, out int part)
    {
        PointF l = Logical(c);
        for (u = 0; u < 2; u++)
        {
            PointF p = new PointF(l.X - UX(u), l.Y - UY(u));
            for (i = 0; i < G1000.Controls.Length; i++)
            {
                part = G1000.Controls[i].PartAt(p);
                if (part > 0) return true;
            }
        }
        u = i = -1;
        part = 0;
        return false;
    }

    void SetHot(int u, int i, int part)
    {
        if (u == hotU && i == hotC && part == hotPart) return;
        Redraw(hotU, hotC);
        hotU = u; hotC = i; hotPart = part;
        Redraw(hotU, hotC);
        wheel = 0;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
    }

    static void Send(string ev, int u, double v) { Sim.AppSend("B:" + G1000.Name(ev, u), v); }

    // a ring of a knob turned by n steps, clockwise if positive
    void Turn(int u, int i, int part, int n)
    {
        GCtl c = G1000.Controls[i];
        bool inner = c.Is == GCtl.Kind.Knob && c.H > 0 && part == 2;
        for (int j = Math.Abs(n); j > 0; j--) Send(inner ? c.Inner : c.Event, u, Math.Sign(n));
        turned[u, i, inner ? 1 : 0] = (turned[u, i, inner ? 1 : 0] + n * 15 + 3600) % 360;
        Redraw(u, i);
    }

    static void Pan(int u, int part)
    {
        if (part <= 4) Send("AS1000_{U}_Range_Pan_X", u, part == 4 ? 1 : -1);
        else Send("AS1000_{U}_Range_Pan_Y", u, part == 5 ? 1 : -1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int u, i, part;
        if (e.Button != MouseButtons.Left || downC >= 0 || downL >= 0 || !Ready) return;
        if (!At(e.Location, out u, out i, out part))
        {
            int low = LowerAt(e.Location);
            if (low >= 0) PressLower(low, e.Location);
            return;
        }
        SetHot(u, i, part);
        downU = u; downC = i; downPart = part;
        downAt = Logical(e.Location);
        dragged = 0;
        wasDragged = false;
        lost = 0;
        Capture = true;
        GCtl c = G1000.Controls[i];
        if (c.Is == GCtl.Kind.Key || c.Is == GCtl.Kind.Held) Send(c.Event, u, 1);
        else if (c.Is == GCtl.Kind.Toggle) Sim.AppSend("APT:" + c.State + ":" + G1000.Name(c.Event, u), 0);
        else if (c.Is == GCtl.Kind.Stick && part > 2) { Pan(u, part); pan.Start(); }
        Redraw(u, i);
    }

    protected override void MouseMoved(Point p, bool leftDown)
    {
        if (downL >= 0)
        {
            if (!leftDown) { ReleaseLower(); return; }
            lost = 0;
            DragLower(p);
            return;
        }
        if (downC < 0)
        {
            int u, i, part;
            At(p, out u, out i, out part);
            if (!Ready) u = i = -1;
            SetHot(u, i, i < 0 ? 0 : part);
            SetHotLower(i < 0 && Ready ? LowerAt(p) : -1);
            return;
        }
        if (!leftDown) { Release(false); return; }   // the release was missed
        lost = 0;
        GCtl c = G1000.Controls[downC];
        PointF l = Logical(p);
        if (c.Is != GCtl.Kind.Knob && !(c.Is == GCtl.Kind.Stick && downPart == 2)) return;
        int n = (int)((l.X - downAt.X) / StepPx);
        if (Math.Abs(l.X - downAt.X) + Math.Abs(l.Y - downAt.Y) > 6) wasDragged = true;
        // a jump of the pointer turns it a few steps at most
        if (n != dragged) { Turn(downU, downC, downPart, Math.Max(-5, Math.Min(5, n - dragged))); dragged = n; }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) { Release(true); ReleaseLower(); }
    }

    // the control is let go; clicked: by the button (else the press was lost, and does nothing more)
    void Release(bool clicked)
    {
        if (downC < 0) return;
        int u = downU, i = downC, part = downPart;
        downU = downC = -1;
        pan.Stop();
        Capture = false;
        GCtl c = G1000.Controls[i];
        if (c.Is == GCtl.Kind.Held) Send(c.Event, u, 0);   // always: a key of the sim must not stay down
        else if (clicked && !wasDragged && (c.Is == GCtl.Kind.Knob || c.Is == GCtl.Kind.Stick && part == 2))
        {
            if (part == 2 && c.Push != null) Send(c.Push, u, 1);
            else if (part == 1 || c.H <= 0) Turn(u, i, part, downAt.X - UX(u) < c.X ? -1 : 1);
        }
        Redraw(u, i);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int u, i, part;
        if (downC >= 0 || downL >= 0 || !Ready) return;
        if (!At(e.Location, out u, out i, out part))
        {
            int low = LowerAt(e.Location);
            if (low >= 0) WheelLower(low, e.Delta);
            return;
        }
        GCtl c = G1000.Controls[i];
        if (c.Is != GCtl.Kind.Knob && c.Is != GCtl.Kind.Stick) return;
        SetHot(u, i, part);
        wheel += e.Delta;
        int n = wheel / 120;
        wheel -= n * 120;
        if (n != 0) Turn(u, i, c.Is == GCtl.Kind.Stick ? 2 : part, n);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (downC < 0) SetHot(-1, -1, 0);
        if (downL < 0) SetHotLower(-1);
    }

    // ---------------------------------------------------------------- settings
    // until it has its own, the window opens where the A320's was
    void LoadSettings()
    {
        Rectangle b = new Rectangle(100, 100, 1440, 850);
        string at = Settings.Get(Keys_ + "bounds") ?? Settings.Get("bounds"), full = Settings.Get(Keys_ + "fullscreen") ?? Settings.Get("fullscreen");
        if (at != null)
        {
            string[] n = at.Split(',');
            int x, y, w, h;
            if (n.Length == 4 && int.TryParse(n[0], out x) && int.TryParse(n[1], out y) && int.TryParse(n[2], out w) && int.TryParse(n[3], out h))
            {
                Rectangle r = new Rectangle(x, y, w, h);
                if (OnScreen(r)) b = r;
            }
        }
        Bounds = b;
        normalBounds = b;
        if (full == "1") Load += delegate { SetFullScreen(true); };
    }

    void SaveSettings()
    {
        Rectangle b = fullScreen ? normalBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
        Settings.Set(Keys_ + "bounds", b.X + "," + b.Y + "," + b.Width + "," + b.Height, Keys_ + "fullscreen", fullScreen ? "1" : "0");
    }
}

// ========================================================================================== a380
// The panel of the FlyByWire A380X: its four displays (PFD, ND, E/WD, SD; upright, 3:4) in a row, and under them the
// thrust levers over the ENG MASTER switches; left of them the overhead switches over the trims, and the speed brake; right
// of them the flaps, and the landing gear panel over ENG START and the parking brake. The MFD has no slot: the A380X draws both of its MFDs as one wide picture, which pops out as one window.
//   thrust levers   THROTTLE1 .. 4_AXIS_SET_EX1, through the detents of FBW's throttle configuration; while the 1-4
//                   lamp is lit (on at start, a click toggles it) any lever moves all four, to the same angle
//   reverse levers  on levers 2 and 3, the engines with a reverser: a lever taken by its handle stops at IDLE, taken
//                   by its reverse lever it goes on into reverse (THROTTLE_REVERSE_THRUST_HOLD where reverse is not on
//                   the axis: then TLA = -10 (axis + 1)). That event works on all four axes, so engines 1 and 4 are
//                   put at IDLE with it, and no lever goes forward while another is in reverse
//   red buttons     the A/THR instinctive disconnect at the ends of levers 1 and 4, L:A32NX_AUTOTHRUST_DISCONNECT while held
//   A/THR           lit while A/THR is engaged; a click pushes the FCU's A/THR key
//   ENG MASTER      FUELSYSTEM_VALVE_OPEN / CLOSE, valve 1 .. 4: a click turns an engine on, only a double click off
//   speed brake     SPOILERS_SET 0 .. 16384; pulled up at RET, or a click on GND SPLRS ARMED there, arms (SPOILERS_ARM_ON / OFF)
//   flaps           FLAPS_INCR / FLAPS_DECR, one per notch
//   pitch trim      a switch, not the A320's wheel (the A380X ignores AXIS_ELEV_TRIM_SET): ELEV_TRIM_DN / UP again and
//                   again while its upper / lower half is held
//   rudder trim     RUDDER_TRIM_LEFT / RIGHT the same way for the knob's left / right half; RESET: RUDDER_TRIM_RESET.
//                   The window shows what the cockpit's does, SEC 1's or 3's trim position
//   parking brake   PARKING_BRAKES (a toggle): dragged right for ON, left for OFF, or a click on ON / OFF
//   overhead        the lights and signs the A320's strip has, as the A380X's own switches are (Sim.A380Switch): NAV and LOGO
//                   are two switches, LAND is one without RETRACT, SEAT BELTS has AUTO. Dragged up or down
//   gear lever      GEAR_UP / GEAR_DOWN, dragged only; the lights show the nose gear, and each side's wing and body gear as
//                   one, as the A380X's do
//   AUTO BRK        RTO ARM: L:A32NX_OVHD_AUTOBRK_RTO_ARM_IS_PRESSED while held (300 ms at least); the selector:
//                   L:A32NX_AUTOBRAKES_SELECTED_MODE, dragged left or right or a click on a position's name
//   A-SKID          ANTISKID_BRAKES_TOGGLE, dragged up for ON, down for OFF
//   ENG START       TURBINE_IGNITION_SWITCH_SET1 .. 4 (CRANK: TURBINE_IGNITION_SWITCH_SET 0), worked as the selector
//   ECAM keys       a page key: L:A32NX_ECAM_SD_CURRENT_PAGE_INDEX; STS and MORE also turn the STATUS page's pages
//                   (Sim.A380Page, A380More); the others hold L:A32NX_BTN_* at 1, 100 ms at least (300 for T.O CONFIG and
//                   ALL, which are not latched). Nothing in the A380X reads EMER CANC yet
//   RMP             VHF 1 .. 3 and the squawk, by the events the A380X's ExtrasHost passes on to its RMPs: PILOT_TRANSMITTER_SET
//                   (a VHF's call key, a toggle), COMn_STBY_RADIO_SET_HZ, COMn_RADIO_SWAP, COMn_RADIO_WHOLE / FRACT_INC / DEC
//                   (standby, by the wheel); XPNDR_SET and XPNDR_IDENT_ON. A standby or squawk window clicked, then typed into
//                   by the keyboard: Enter sets it, Esc or a click elsewhere drops it
//   mouse wheel     the overhead switches, the selectors, the speed brake, the flaps and the trims a step a notch, not the
//                   parking brake, the gear, RTO ARM and A-SKID; over a lever as on the A320: 1 degree (2.5 when spun quickly) up to CL, then FLX/MCT and TOGA,
//                   stopping at IDLE, CL and FLX/MCT until it has rested; up out of reverse to IDLE, never into it
static class A380
{
    public const float W = 1920, H = 1080, DW = 480, DH = 640;      // the window; a display
    public static readonly string[] Displays = { "PFD", "ND", "E/WD", "SD" };
    public static readonly RectangleF Plate = new RectangleF(554, 646, 456, 366), MasterPlate = new RectangleF(554, 1018, 456, 56);
    // what changes with the sim's values: all of it is drawn again then
    public static readonly RectangleF Live = new RectangleF(0, 644, 1920, 436);

    // the levers: centres, and y of an angle (0 IDLE, 25 CL, 35 FLX/MCT, 45 TOGA, -20 full reverse)
    const float LX1 = 672, LDX = 92, IDLE_Y = 947, K = 5.9f, REV_K = 1.85f, HW = 44, HH = 18, REV_UP = 37, REV_H = 12;
    public static float X(int e) { return LX1 + (e - 1) * LDX; }
    public static float Y(double tla) { tla = Math.Max(-20, Math.Min(45, tla)); return (float)(IDLE_Y - tla * (tla >= 0 ? K : REV_K)); }
    public static double Tla(float y) { return y <= IDLE_Y ? Math.Min(45, (IDLE_Y - y) / K) : Math.Max(-20, (IDLE_Y - y) / REV_K); }
    public static bool HasReverse(int e) { return e == 2 || e == 3; }
    // how far a reverse lever stands above its handle: pulled in to it in reverse, and going in behind it from IDLE to CL,
    // as it is of use at IDLE only: the levers can go up further then
    static float RevUp(double tla) { return tla < -0.5 ? REV_UP - 8 : (float)(REV_UP * Math.Max(0, Math.Min(1, 1 - tla / 25))); }

    // speed brake (centre x, y of RET, travel to FULL, how far up ARMED is), flaps (centre x, y of 0, a notch), the pitch
    // trim switch and the rudder trim knob (centres), the parking brake (its pivot)
    public const float SBX = 508, SB_Y0 = 744, SB_LEN = 272, SB_ARM = 26, FLX = 1113, FL_Y0 = 688, FL_STEP = 82;
    public const float PTX = 50, PTY = 992, RTX = 238, RTY = 990, PBX = 1826, PBY = 1010;
    static readonly RectangleF ArmedBox = new RectangleF(420, 653, 118, 36), ResetBox = new RectangleF(324, 936, 44, 44), RudBox = new RectangleF(294, 1008, 104, 40);
    public static int PitchDir, RudDir;  // the trims as they are held: -1 NOSE DN / NOSE L, 1 NOSE UP / NOSE R
    public static bool Armed { get { return N("SPLR_ARMED") > 0.5; } }
    public static double Brake { get { return Math.Max(0, Math.Min(1, N("SPLR_HANDLE"))); } }
    public static int Flaps { get { return (int)Math.Max(0, Math.Min(4, Math.Round(N("FLAPS")))); } }
    public static float BrakeY { get { return (float)(SB_Y0 + Brake * SB_LEN - (Armed && Brake < 0.05 ? SB_ARM : 0)); } }
    public static float FlapsY { get { return FL_Y0 + Flaps * FL_STEP; } }

    // the overhead switches, in two rows of cells (e in At: the index + 1), their positions from the top
    public sealed class Sw
    {
        public readonly string Key, Title;
        public readonly string[] Pos;
        public Sw(string key, string title, params string[] pos) { Key = key; Title = title; Pos = pos; }
    }
    public static readonly Sw[] Switches = {
        new Sw("STROBE", "STROBE", "ON", "AUTO", "OFF"), new Sw("BEACON", "BEACON", "ON", "OFF"), new Sw("NAV", "NAV", "ON", "OFF"),
        new Sw("LOGO", "LOGO", "ON", "AUTO", "OFF"), new Sw("WING", "WING", "ON", "OFF"),
        new Sw("RWY_TURNOFF", "RWY|TURN OFF", "ON", "OFF"), new Sw("LAND", "LAND", "ON", "OFF"), new Sw("NOSE", "NOSE", "T.O", "TAXI", "OFF"),
        new Sw("SEAT_BELTS", "SEAT|BELTS", "ON", "AUTO", "OFF"), new Sw("NO_SMOKING", "NO|SMOKING", "ON", "AUTO", "OFF"),
    };
    const float SwX = 10, SwY = 650, SwW = 78, SwH = 115, SwPivot = 72;
    static PointF Pivot(int i) { return new PointF(SwX + i % 5 * SwW + 24, SwY + i / 5 * SwH + SwPivot); }

    // the landing gear panel: the gear lever (centre x, y of UP and DOWN), RTO ARM, the brake selector, the gauge, A-SKID;
    // the ENG START selector. A selector's positions: name, angle clockwise from the top, the name's centre
    public const float GLX = 1562, GUP = 716, GDN = 846;
    const float ABX = 1744, ABY = 846, BGX = 1862, BGY = 704, BGR = 46, ASX = 1846, ASY = 838, ESX = 1613, ESY = 1022;
    static readonly RectangleF RtoBox = new RectangleF(1620, 786, 54, 40);
    public sealed class Stop
    {
        public readonly string Name;
        public readonly float Angle, X, Y;
        public Stop(string n, float a, float x, float y) { Name = n; Angle = a; X = x; Y = y; }
    }
    public static readonly Stop[] BrakeStops = { new Stop("DISARM", -125, ABX - 58, ABY + 36), new Stop("BTV", -85, ABX - 52, ABY - 3),
        new Stop("LO", -45, ABX - 38, ABY - 37), new Stop("2", 0, ABX, ABY - 50), new Stop("3", 45, ABX + 36, ABY - 37), new Stop("HI", 85, ABX + 50, ABY - 3) };
    public static readonly Stop[] StartStops = { new Stop("CRANK", -60, ESX - 62, ESY - 34), new Stop("NORM", 0, ESX, ESY - 54), new Stop("IGN|START", 60, ESX + 62, ESY - 40) };

    // the ECAM control panel's keys (e in At: the index + 1): a page (from 0), or the end of the L variable held
    public sealed class Key
    {
        public readonly string Label, Var;
        public readonly int Page;
        public readonly RectangleF Box;
        public Key(string label, int page, string v, float x, float y, float w) { Label = label; Page = page; Var = v; Box = new RectangleF(x, y, w, 42); }
        public int Least { get { return Var == "TOCONFIG" || Var == "ALL" ? 300 : 100; } }      // ms held
    }
    public static readonly RectangleF EcamPlate = new RectangleF(1162, 646, 346, 220);
    public static readonly Key[] EcamKeys = MakeKeys();
    static Key[] MakeKeys()
    {
        // label, page or variable
        string[][] rows = {
            new[] { "T.O|CONFIG", "TOCONFIG", "C/L", "CL", "✓", "CHECK_LH", "✓", "CHECK_RH", "ABN|PROC", "ABNPROC", "EMER|CANC", "EMERCANC" },
            new[] { "ENG", "0", "BLEED", "2", "PRESS", "4", "EL/AC", "6", "△", "UP", "FUEL", "8", "HYD", "10", "C/B", "12" },
            new[] { "APU", "1", "COND", "3", "DOOR", "5", "EL/DC", "7", "▽", "DOWN", "WHEEL", "9", "F/CTL", "11", "ALL", "ALL" },
            new[] { "CLEAR", "CLR", "RCL|LAST", "RCL", "STS", "14", "VIDEO", "15", "MORE", "MORE", "RCL", "RCL", "CLEAR", "CLR2" } };
        List<Key> keys = new List<Key>();
        for (int i = 0; i < rows.Length; i++)
        {
            int n = rows[i].Length / 2, page;
            float step = 334f / n;
            for (int j = 0; j < n; j++)
            {
                string v = rows[i][2 * j + 1];
                bool isPage = int.TryParse(v, out page);
                keys.Add(new Key(rows[i][2 * j], isPage ? page : -1, isPage ? null : v, 1168 + j * step + 2, 672 + i * 47, step - 4));
            }
        }
        return keys.ToArray();
    }
    static bool KeyLit(Key key)
    {
        if (N("DC_ESS") < 0.5) return false;
        if (key.Page >= 0) return Math.Round(N("SD_PAGE")) == key.Page;
        return key.Var.StartsWith("CLR") ? N("ECAM_FAIL") > 0.5 : key.Var == "MORE" && N("STS_MORE") > 0.5;
    }

    // the RMP: rows of a call key, the active window, the transfer key and the standby window (1 .. 3: the VHFs), and of the
    // squawk's window and IDENT (4). e in At: a call key 1 .. 3, a transfer key 4 .. 6, a window typed into 7 .. 10, IDENT 11
    public const int RSwap = 4, RWin = 7, RIdent = 11;
    public static readonly RectangleF RmpPlate = new RectangleF(1162, 874, 346, 200);
    public static int Row = 1;                                  // the row typed into
    public static string Typed;                                 // what is typed, null when nothing is
    public static bool Bad;                                     // it cannot be set
    public static bool RmpOn { get { return Math.Round(N("RMP_STATE")) == 2; } }
    const float STBX = 1388, STBW = 114;                        // the standby windows
    static RectangleF RmpBox(int e)
    {
        if (e == RIdent) return new RectangleF(1342, 1023, 160, 37);
        if (e >= RWin) return e == RWin + 3 ? new RectangleF(1228, 1023, 110, 37) : new RectangleF(STBX, 900 + (e - RWin) * 41, STBW, 37);
        return e >= RSwap ? new RectangleF(1342, 900 + (e - RSwap) * 41, 42, 37) : new RectangleF(1168, 900 + (e - 1) * 41, 56, 37);
    }
    static int RmpAt(PointF p)
    {
        if (RmpOn && RmpPlate.Contains(p)) for (int e = 1; e <= RIdent; e++) if (RmpBox(e).Contains(p)) return e;
        return 0;
    }
    // the VHF whose standby window is at p, for the wheel (0 for none); mhz: over its left half
    public static int StandbyAt(PointF p, out bool mhz)
    {
        int e = RmpAt(p);
        mhz = p.X < STBX + STBW / 2;
        return e >= RWin && e < RWin + 3 ? e - RWin + 1 : 0;
    }
    static string Freq(string which, int n)
    {
        if (Math.Round(N(which + "M_" + n)) == 1) return "DATA";
        double v = N(which + "_" + n);
        if (v < 1 || v > uint.MaxValue) return "---.---";
        string d = (((uint)v >> 4) & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);
        return d.Substring(0, 3) + "." + d.Substring(3);
    }
    public static void TypeStop() { Typed = null; Bad = false; }
    public static void Type(char c)
    {
        if (c == '\b')
        {
            Bad = false;
            if (Typed.Length > 0) Typed = Typed.Substring(0, Typed.Length - 1);
        }
        else if (c >= '0' && c <= '9')
        {
            if (Row == 4 && c > '7') { Bad = true; return; }         // a squawk's digits are octal
            if (Row < 4 && Typed == "" && (c == '2' || c == '3')) Typed = "1";      // 1 comes by itself: 121.5 by 2 1 5
            if (Typed.Length < (Row == 4 ? 4 : 6)) Typed += c;
            Bad = false;
        }
    }
    // what is typed set (or Bad): a squawk's four digits; a frequency's three or more, 118.000 .. 136.990 in the 8.33 kHz spacing
    public static void TypeEnter()
    {
        if (string.IsNullOrEmpty(Typed)) { TypeStop(); return; }
        if (Row == 4)
        {
            if (Typed.Length < 4) { Bad = true; return; }
            Sim.AppSend("XPNDR_SET", Convert.ToInt32(Typed, 16));
        }
        else
        {
            int khz = int.Parse(Typed.PadRight(6, '0'), CultureInfo.InvariantCulture);
            if (Typed.Length < 3 || khz < 118000 || khz > 136990 || khz % 5 != 0 || khz % 25 == 20) { Bad = true; return; }
            Sim.AppSend("COM" + (Row == 1 ? "" : Row.ToString()) + "_STBY_RADIO_SET_HZ", khz * 1000.0);
        }
        TypeStop();
    }

    static void DrawRmp(Graphics g, int hot, bool pressed)
    {
        bool on = RmpOn;
        Color dark = Color.FromArgb(24, 26, 31), keyEdge = Color.FromArgb(84, 92, 104);
        for (int e = 1; e <= RIdent; e++)
        {
            RectangleF b = RmpBox(e);
            float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2 + 1;
            bool mine = hot == e, window = e >= RWin && e < RIdent;
            if (window)
            {
                int row = e - RWin + 1;
                bool typing = Typed != null && Row == row;
                Box(g, b, 3, Well, mine || typing ? Cyan : on && Row == row ? Dim : Edge, mine || typing ? 2 : 1.2f);
                string t = "";
                if (typing)
                {
                    t = Typed.PadRight(row == 4 ? 4 : 6, '_');
                    if (row < 4) t = t.Substring(0, 3) + "." + t.Substring(3);
                }
                else if (on) t = row < 4 ? Freq("STBY", row) : ((int)N("XPDR")).ToString("X4", CultureInfo.InvariantCulture);
                Text(g, t, cx, cy, row == 4 ? 23 : 22, typing ? Bad ? Amber : Cyan : row == 4 ? Green : Ink);
                continue;
            }
            bool lit = on && (e <= 3 ? N("TX_" + e) > 0.5 : e == RIdent && N("IDENT") > 0.5);
            Box(g, b, 4, mine && pressed ? Color.FromArgb(40, 45, 54) : dark, mine ? Cyan : keyEdge, mine ? 2 : 1.2f);
            float py = cy + (mine && pressed ? 1 : 0);
            if (e <= 3) Text(g, "VHF" + e, cx, py - 2, 16, Ink);
            else if (e < RWin)
            {
                Line(g, Ink, 2, cx - 7, py - 4, cx + 7, py - 4); Line(g, Ink, 2, cx - 7, py - 4, cx - 3, py - 8);
                Line(g, Ink, 2, cx - 7, py + 4, cx + 7, py + 4); Line(g, Ink, 2, cx + 7, py + 4, cx + 3, py + 8);
            }
            else Text(g, "IDENT", cx, py - 2, 15, Ink);
            if (lit) Line(g, Green, 3, b.X + 7, b.Bottom - 5, b.Right - 7, b.Bottom - 5);
        }
        for (int n = 1; n <= 3; n++)
        {
            RectangleF b = new RectangleF(1228, 900 + (n - 1) * 41, 110, 37);
            Box(g, b, 3, Well, Edge, 1.2f);
            if (on) Text(g, Freq("ACT", n), b.X + b.Width / 2, b.Y + 19.5f, 22, Green);
        }
        // the transponder on standby, as the MFD's SURV page has it
        bool auto = N("XPDR_STATE") >= 3;
        Text(g, "SQWK", 1196, on && !auto ? 1034 : 1042, 14, Ink);
        if (on && !auto) Text(g, "STBY", 1196, 1050, 12, Amber);
        Text(g, on ? "RMP" : "RMP 1 OFF", on ? 1202 : 1217, 887, 13, on ? Ink : Amber);
    }

    // the position (from the left or the top) of what has few of them; e: the switch
    public static int Pos(Part part, int e)
    {
        switch (part)
        {
            case Part.AutoBrake: return Clip(N("AB_MODE"), 5);
            case Part.EngStart: return Clip(N("ENG_MODE"), 2);
            case Part.Gear: return N("GEAR_HANDLE") > 0.5 ? 1 : 0;
            case Part.ASkid: return N("ANTISKID") > 0.5 ? 0 : 1;
            case Part.Switch:
            {
                Sw w = Switches[e - 1];
                double v = N("SW_" + w.Key);
                return w.Pos.Length == 2 ? v > 0.5 ? 0 : 1 : Clip(v, 2);      // two positions: what the sim keeps is the light
            }
        }
        return 0;
    }
    public static int Last(Part part, int e) { return part == Part.AutoBrake ? 5 : part == Part.EngStart ? 2 : part == Part.Switch ? Switches[e - 1].Pos.Length - 1 : 1; }
    static int Clip(double v, int max) { return (int)Math.Max(0, Math.Min(max, Math.Round(v))); }
    static int StopAt(Stop[] stops, PointF p)
    {
        for (int i = 0; i < stops.Length; i++) if (Near(p, stops[i].X, stops[i].Y, 5 + 4 * stops[i].Name.Length, 11)) return i + 1;
        return 0;
    }
    static int SwitchAt(PointF p)
    {
        int col = (int)Math.Floor((p.X - SwX) / SwW), row = (int)Math.Floor((p.Y - SwY) / SwH);
        return col >= 0 && col < 5 && row >= 0 && row < 2 ? row * 5 + col + 1 : 0;
    }

    static bool Near(PointF p, float x, float y, float w, float h) { return Math.Abs(p.X - x) <= w && Math.Abs(p.Y - y) <= h; }

    public enum Part { None, Lever, Reverse, Disconnect, Sync, Athr, Master, SpeedBrake, Armed, Flaps, PitchTrim, RudderTrim, RudderReset, ParkBrake, ParkOff, ParkOn,
        Switch, Gear, Rto, AutoBrake, ASkid, EngStart, Ecam, Rmp }
    static readonly RectangleF AthrLamp = new RectangleF(560, 1024, 57, 44), SyncLamp = new RectangleF(621, 1024, 57, 44);
    static RectangleF Button(int e, double tla) { return new RectangleF(e == 1 ? X(1) - HW - 13 : X(4) + HW - 1, Y(tla) - 10, 14, 20); }
    static RectangleF MasterBox(int e) { return new RectangleF(684 + (e - 1) * 64, 1024, 60, 44); }

    public static double N(string key)
    {
        object o;
        return Feed.Values.TryGetValue(key, out o) && o is double && !double.IsNaN((double)o) ? (double)o : 0;
    }
    public static double Lever(int e) { return N("TLA_" + e); }

    // the control at p; e: its engine
    public static Part At(PointF p, out int e)
    {
        for (e = 1; e <= 4; e += 3) if (RectangleF.Inflate(Button(e, Lever(e)), 3, 3).Contains(p)) return Part.Disconnect;
        for (e = 1; e <= 4; e++)
        {
            if (Math.Abs(p.X - X(e)) > HW) continue;
            float y = Y(Lever(e));
            if (Math.Abs(p.Y - y) <= HH + 2 || p.Y > y && p.Y < y + 46) return Part.Lever;
            if (HasReverse(e) && p.Y > y - RevUp(Lever(e)) - REV_H - 3 && p.Y < y) return Part.Reverse;
        }
        for (e = 1; e <= 4; e++) if (MasterBox(e).Contains(p)) return Part.Master;
        e = 0;
        if (SyncLamp.Contains(p)) return Part.Sync;
        if (AthrLamp.Contains(p)) return Part.Athr;
        if (ArmedBox.Contains(p)) return Part.Armed;
        if (Near(p, SBX, BrakeY, 36, 28)) return Part.SpeedBrake;
        if (Near(p, FLX, FlapsY, 40, 26)) return Part.Flaps;
        if (Near(p, PTX, PTY, 34, 54)) return Part.PitchTrim;
        if (ResetBox.Contains(p)) return Part.RudderReset;
        if (Near(p, RTX, RTY, 52, 44)) return Part.RudderTrim;
        if (Near(p, PBX, PBY - 70, 20, 10)) return Part.ParkOff;
        if (Near(p, PBX + 70, PBY, 16, 13)) return Part.ParkOn;
        if (Near(p, PBX, PBY, 54, 54)) return Part.ParkBrake;
        if (RtoBox.Contains(p)) return Part.Rto;
        if (Near(p, GLX, Pos(Part.Gear, 0) == 1 ? GDN : GUP, 36, 24)) return Part.Gear;
        if (Near(p, ASX, ASY, 24, 36)) return Part.ASkid;
        e = SwitchAt(p);
        if (e > 0) return Part.Switch;
        for (e = EcamKeys.Length; e > 0; e--) if (EcamKeys[e - 1].Box.Contains(p)) return Part.Ecam;
        e = RmpAt(p);
        if (e > 0) return Part.Rmp;
        return Selector(p, out e);
    }

    // a selector's knob (e 0), or the name of one of its positions (e: which, from 1)
    static Part Selector(PointF p, out int e)
    {
        e = StopAt(BrakeStops, p);
        if (e > 0 || Near(p, ABX, ABY, 32, 32)) return Part.AutoBrake;
        e = StopAt(StartStops, p);
        return e > 0 || Near(p, ESX, ESY, 38, 38) ? Part.EngStart : Part.None;
    }

    // what the mouse wheel works at p besides the thrust levers: a lever over its whole track
    public static Part WheelAt(PointF p, out int e)
    {
        e = SwitchAt(p);
        if (e > 0) return Part.Switch;
        Part s = Selector(p, out e);
        e = 0;
        if (s != Part.None) return s;
        if (Near(p, SBX, SB_Y0 + SB_LEN / 2 - 13, 36, SB_LEN / 2 + 40)) return Part.SpeedBrake;
        if (Near(p, FLX, FL_Y0 + 2 * FL_STEP, 40, 2 * FL_STEP + 30)) return Part.Flaps;
        return Near(p, PTX, PTY, 34, 54) ? Part.PitchTrim : Near(p, RTX, RTY, 52, 44) ? Part.RudderTrim : Part.None;
    }

    // the lever whose track is at p, for the mouse wheel (0 for none)
    public static int TrackAt(PointF p)
    {
        if (p.Y < Plate.Top || p.Y > Plate.Bottom) return 0;
        for (int e = 1; e <= 4; e++) if (Math.Abs(p.X - X(e)) <= HW) return e;
        return 0;
    }

    // ---------------------------------------------------------------- drawing
    static readonly Color Blue = Color.FromArgb(62, 78, 97), BlueDark = Color.FromArgb(43, 54, 68), Edge = Color.FromArgb(96, 113, 134),
        Ink = Color.FromArgb(226, 232, 238), Well = Color.FromArgb(12, 14, 18), Cyan = Color.FromArgb(0x20, 0xCE, 0xFF),
        Green = Color.FromArgb(58, 232, 84), Amber = Color.FromArgb(255, 176, 32), Dim = Color.FromArgb(92, 102, 114);

    internal static GraphicsPath Round(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    internal static void Box(Graphics g, RectangleF r, float rad, Color fill, Color edge, float w)
    {
        using (GraphicsPath p = Round(r, rad))
        {
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
            if (w > 0) using (Pen e = new Pen(edge, w)) g.DrawPath(e, p);
        }
    }
    internal static void Line(Graphics g, Color c, float w, float x1, float y1, float x2, float y2) { using (Pen p = new Pen(c, w)) g.DrawLine(p, x1, y1, x2, y2); }
    static void Text(Graphics g, string s, float x, float y, float size, Color c) { G1000.Text(g, s, x, y, size, c); }

    static void PlateBox(Graphics g, RectangleF r)
    {
        using (GraphicsPath p = Round(r, 10))
        using (LinearGradientBrush b = new LinearGradientBrush(new PointF(0, r.Top - 1), new PointF(0, r.Bottom + 1), Blue, BlueDark))
        using (Pen e = new Pen(Edge, 1.5f)) { g.FillPath(b, p); g.DrawPath(e, p); }
        foreach (float x in new[] { r.Left + 13, r.Right - 13 })
            foreach (float y in new[] { r.Top + 13, r.Bottom - 13 })
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 37, 47))) g.FillEllipse(b, x - 5, y - 5, 10, 10);
                Line(g, Edge, 1.5f, x - 3, y - 3, x + 3, y + 3);
            }
    }

    // what does not move: the slots' frames, the plates, the tracks, the scales
    public static void DrawBack(Graphics g)
    {
        for (int i = 0; i < 4; i++)
        {
            RectangleF r = new RectangleF(i * DW, 0, DW, DH);
            using (Pen p = new Pen(Color.FromArgb(0x5A, 0x62, 0x6E), 1.5f)) g.DrawRectangle(p, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            Text(g, Displays[i], r.X + DW / 2, DH / 2 - 16, 40, Dim);
            G1000.Text(g, "팝업창을 여기에 놓으세요", r.X + DW / 2, DH / 2 + 24, 17, Dim, "Malgun Gothic", FontStyle.Regular);
        }
        PlateBox(g, new RectangleF(6, 646, 398, 236));           // overhead
        PlateBox(g, new RectangleF(6, 890, 398, 184));           // trims
        PlateBox(g, new RectangleF(412, 646, 134, 428));         // speed brake
        PlateBox(g, new RectangleF(1018, 646, 136, 428));        // flaps
        PlateBox(g, EcamPlate);
        Text(g, "ECAM", EcamPlate.X + EcamPlate.Width / 2, 660, 13, Ink);
        PlateBox(g, RmpPlate);
        Text(g, "ACTIVE", 1283, 887, 12, Ink); Text(g, "STBY", 1445, 887, 12, Ink);
        PlateBox(g, new RectangleF(1516, 646, 398, 264));        // landing gear
        PlateBox(g, new RectangleF(1516, 918, 195, 156));        // ENG START
        PlateBox(g, new RectangleF(1719, 918, 195, 156));        // parking brake
        SideBack(g);
        PlateBox(g, Plate);
        PlateBox(g, MasterPlate);
        for (int e = 1; e <= 4; e++) Box(g, new RectangleF(X(e) - 9, 660, 18, 344), 6, Well, Edge, 1);
        {
            float x = X(1) - HW - 20, tx = x - 26;
            Line(g, Ink, 2, x, Y(45), x, Y(-20));
            foreach (double d in new double[] { 45, 35, 25, 0, -20 }) Line(g, Ink, 2, x, Y(d), x - 9, Y(d));
            Text(g, "TO", tx, Y(45) - 7, 13, Ink); Text(g, "GA", tx, Y(45) + 6, 13, Ink);
            Text(g, "FLX", tx, Y(35) - 6, 13, Ink); Text(g, "MCT", tx, Y(35) + 7, 13, Ink);
            Text(g, "CL", tx, Y(25), 15, Ink);
            Text(g, "A/THR", tx - 4, Y(12.5) - 20, 12, Ink);
            Text(g, "0", tx + 6, Y(0), 15, Ink);
            Text(g, "REV", tx, Y(-20), 13, Ink);
        }
    }

    // a lever's scale at x, its ticks and labels on its left
    static void Scale(Graphics g, float x, float y0, float step, string[] labels)
    {
        Line(g, Ink, 2, x, y0, x, y0 + step * (labels.Length - 1));
        for (int i = 0; i < labels.Length; i++)
        {
            float y = y0 + i * step;
            Line(g, Ink, 2, x, y, x - (labels[i] == "" ? 6 : 10), y);
            if (labels[i] != "") Text(g, labels[i], x - 30, y, 14, Ink);
        }
    }

    // what does not move of the trims, the speed brake, the flaps and the parking brake
    static void SideBack(Graphics g)
    {
        Text(g, "PITCH TRIM", 88, 908, 15, Ink);
        Text(g, "NOSE DN", PTX + 74, PTY - 40, 13, Ink); Text(g, "NOSE UP", PTX + 74, PTY + 40, 13, Ink);
        Box(g, new RectangleF(PTX - 32, PTY - 54, 64, 108), 7, Well, Ink, 1.5f);
        Line(g, Ink, 1.5f, 172, 906, 172, 1058);
        Text(g, "RUDDER TRIM", RTX, 908, 15, Ink);
        Text(g, "NOSE", RTX - 42, 932, 12, Ink); Text(g, "L", RTX - 42, 946, 12, Ink);
        Text(g, "NOSE", RTX + 42, 932, 12, Ink); Text(g, "R", RTX + 42, 946, 12, Ink);
        Text(g, "RESET", ResetBox.X + 22, 924, 12, Ink);
        Box(g, RudBox, 6, Color.FromArgb(30, 34, 40), Edge, 1.5f);
        Box(g, RectangleF.Inflate(RudBox, -7, -6), 3, Color.FromArgb(12, 9, 6), Edge, 0);

        Box(g, new RectangleF(SBX - 17, SB_Y0 - SB_ARM - 14, 34, SB_LEN + SB_ARM + 28), 17, Well, Edge, 1.2f);
        Scale(g, SBX - 46, SB_Y0, SB_LEN / 4, new[] { "RET", "", "1/2", "", "FULL" });
        {
            Line(g, Ink, 2, SBX - 46, SB_Y0, SBX - 46, SB_Y0 - SB_ARM - 24);
            Line(g, Ink, 2, SBX - 46, SB_Y0 - SB_ARM - 26, SBX - 46 - 5, SB_Y0 - SB_ARM - 16);
            Line(g, Ink, 2, SBX - 46, SB_Y0 - SB_ARM - 26, SBX - 46 + 5, SB_Y0 - SB_ARM - 16);
        }
        Text(g, "SPEED BRAKE", 479, 1058, 15, Ink);

        Box(g, new RectangleF(FLX - 19, FL_Y0 - 24, 38, 4 * FL_STEP + 48), 10, Well, Edge, 1.2f);
        Scale(g, FLX - 44, FL_Y0, FL_STEP, new[] { "0", "1", "2", "3", "FULL" });
        Text(g, "FLAPS", 1086, 1058, 15, Ink);

        Text(g, "PARK BRK", 1766, 938, 15, Ink);
        using (Pen p = new Pen(Ink, 2)) g.DrawArc(p, PBX - 55, PBY - 55, 110, 110, -90, 90);
        Line(g, Ink, 2, PBX, PBY - 59, PBX, PBY - 50); Line(g, Ink, 2, PBX + 50, PBY, PBX + 59, PBY);

        // overhead
        for (int i = 0; i < Switches.Length; i++)
        {
            PointF c = Pivot(i);
            string[] t = Switches[i].Title.Split('|');
            for (int j = 0; j < t.Length; j++) Text(g, t[j], SwX + i % 5 * SwW + SwW / 2, c.Y - (t.Length == 1 ? 50 : 56 - 13 * j), 12, Ink);
            Bezel(g, c.X, c.Y);
        }
        Line(g, Edge, 1.2f, 20, SwY + SwH, 390, SwY + SwH);
        Line(g, Edge, 1.2f, SwX + 3 * SwW, SwY + SwH + 8, SwX + 3 * SwW, SwY + 2 * SwH - 6);     // lights | signs

        // landing gear
        Line(g, Edge, 1.2f, 1610, 660, 1610, 896); Line(g, Edge, 1.2f, 1812, 660, 1812, 896); Line(g, Edge, 1.2f, 1618, 752, 1804, 752);
        Text(g, "UP", GLX, 672, 15, Ink); Text(g, "DOWN", GLX, 892, 15, Ink);
        Box(g, new RectangleF(GLX - 11, GUP - 16, 22, GDN - GUP + 32), 8, Well, Edge, 1.2f);
        foreach (int s in new[] { -1, 1 })
        {
            float y = s < 0 ? GUP + 50 : GDN - 50, tip = s < 0 ? GUP + 6 : GDN - 6;
            Line(g, Ink, 2, GLX + 38, y, GLX + 38, tip); Line(g, Ink, 2, GLX + 38, tip, GLX + 33, tip - s * 9); Line(g, Ink, 2, GLX + 38, tip, GLX + 43, tip - s * 9);
        }
        Text(g, "L/G", 1642, 676, 15, Ink);
        Text(g, "AUTO BRK", 1662, 765, 13, Ink); Text(g, "LDG", ABX, 772, 12, Ink);
        Stops(g, BrakeStops, ABX, ABY, 32);
        using (SolidBrush q = new SolidBrush(Well)) g.FillEllipse(q, BGX - BGR, BGY - BGR, 2 * BGR, 2 * BGR);
        using (Pen q = new Pen(Color.FromArgb(150, 158, 168), 2)) g.DrawEllipse(q, BGX - BGR, BGY - BGR, 2 * BGR, 2 * BGR);
        using (Pen q = new Pen(Amber, 3)) g.DrawArc(q, BGX - 38, BGY - 38, 76, 76, -140, 100);
        using (Pen q = new Pen(Green, 3)) { g.DrawArc(q, BGX - 38, BGY - 38, 76, 76, 110, 60); g.DrawArc(q, BGX - 38, BGY - 38, 76, 76, 10, 60); }
        Text(g, "ACCU", BGX, BGY - 24, 9, Ink); Text(g, "BRK", BGX, BGY + 34, 9, Ink);
        Text(g, "A-SKID", BGX, 776, 13, Ink); Text(g, "ON", ASX + 32, ASY - 18, 12, Ink); Text(g, "OFF", ASX + 34, ASY + 18, 12, Ink);
        Bezel(g, ASX, ASY);

        Text(g, "ENG START", ESX, 938, 15, Ink);
        Stops(g, StartStops, ESX, ESY, 40);
    }

    static void Bezel(Graphics g, float x, float y)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(118, 124, 132))) g.FillEllipse(b, x - 13, y - 13, 26, 26);
        using (SolidBrush b = new SolidBrush(Well)) g.FillEllipse(b, x - 9, y - 9, 18, 18);
    }

    // a toggle switch: up (-1), in the middle (0) or down (1)
    static void Toggle(Graphics g, float x, float y, int at, bool hot)
    {
        float tip = y + at * 24;
        Line(g, Color.FromArgb(150, 154, 160), 8, x, y, x, tip);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(206, 208, 206))) g.FillEllipse(b, x - 9, tip - 9, 18, 18);
        using (Pen p = new Pen(hot ? Cyan : Color.FromArgb(50, 54, 60), hot ? 2 : 1.2f)) g.DrawEllipse(p, x - 9, tip - 9, 18, 18);
    }

    // a selector's scale; then its knob, with the name it points at lit
    static void Stops(Graphics g, Stop[] stops, float x, float y, float rad)
    {
        using (Pen p = new Pen(Ink, 1.5f)) g.DrawArc(p, x - rad, y - rad, 2 * rad, 2 * rad, stops[0].Angle - 90, stops[stops.Length - 1].Angle - stops[0].Angle);
    }
    static void Selector(Graphics g, Stop[] stops, float x, float y, float rad, int at, bool hot, int hotStop)
    {
        for (int i = 0; i < stops.Length; i++)
        {
            string[] t = stops[i].Name.Split('|');
            for (int j = 0; j < t.Length; j++)
                Text(g, t[j], stops[i].X, stops[i].Y + 13 * (j - (t.Length - 1) / 2f), 12, i == at || hot && hotStop == i + 1 ? Cyan : Ink);
        }
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(stops[at].Angle);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(104, 104, 102))) g.FillEllipse(b, -rad, -rad, 2 * rad, 2 * rad);
        Box(g, new RectangleF(-rad * 0.36f, -rad, rad * 0.72f, 2 * rad), 4, Color.FromArgb(172, 171, 167), hot ? Cyan : Color.FromArgb(60, 60, 60), hot ? 2 : 1.2f);
        Line(g, Color.FromArgb(20, 20, 20), 3, 0, -rad + 4, 0, rad * 0.3f);
        g.Restore(st);
    }

    static void Needle(Graphics g, double angle)      // clockwise from the top
    {
        double a = angle * Math.PI / 180;
        Line(g, Ink, 2, BGX + (float)(Math.Sin(a) * 14), BGY - (float)(Math.Cos(a) * 14), BGX + (float)(Math.Sin(a) * 37), BGY - (float)(Math.Cos(a) * 37));
    }
    static double Part01(double v) { return Math.Max(0, Math.Min(1, v)); }

    // a landing gear light: green arrow down, UNLK red on the way
    static void GearLight(Graphics g, float x, float y, string key)
    {
        double v = N("AC_SHED") > 0.5 ? N(key) : 0;
        Box(g, new RectangleF(x - 17, y - 15, 34, 30), 4, Well, Edge, 1.2f);
        if (v > 0.0001 && v < 0.9999) Text(g, "UNLK", x, y - 7, 10, Color.FromArgb(255, 70, 60));
        if (v < 0.9) return;
        using (Pen p = new Pen(Green, 2)) g.DrawPolygon(p, new[] { new PointF(x - 8, y), new PointF(x + 8, y), new PointF(x, y + 11) });
    }

    static void DrawPanels(Graphics g, Part hot, int hotE, bool pressed)
    {
        for (int i = 0; i < Switches.Length; i++)
        {
            Sw w = Switches[i];
            PointF c = Pivot(i);
            int at = Pos(Part.Switch, i + 1), n = w.Pos.Length;
            for (int j = 0; j < n; j++) Text(g, w.Pos[j], c.X + 31, c.Y + (n == 2 ? 2 * j - 1 : j - 1) * 18, 12, j == at ? Cyan : Ink);
            Toggle(g, c.X, c.Y, n == 2 ? 2 * at - 1 : at - 1, hot == Part.Switch && hotE == i + 1);
        }

        for (int i = 0; i < EcamKeys.Length; i++)
        {
            Key key = EcamKeys[i];
            RectangleF b = key.Box;
            bool on = KeyLit(key), mine = hot == Part.Ecam && hotE == i + 1;
            float cx = b.X + b.Width / 2, cy = b.Y + 20 + (mine && pressed ? 1 : 0);
            Box(g, b, 4, mine && pressed ? Color.FromArgb(40, 45, 54) : Color.FromArgb(24, 26, 31), mine ? Cyan : Color.FromArgb(84, 92, 104), mine ? 2 : 1.2f);
            string[] t = key.Label.Split('|');
            for (int j = 0; j < t.Length; j++) Text(g, t[j], cx, cy + (t.Length == 1 ? 0 : j * 13 - 6), key.Label.Length == 1 ? 20 : t[j].Length > 4 && b.Width < 40 ? 10.5f : 12, Ink);
            if (on) Line(g, Green, 3, b.X + 8, b.Bottom - 5, b.Right - 8, b.Bottom - 5);
        }

        // the gear lever, a wheel
        float y = Pos(Part.Gear, 0) == 1 ? GDN : GUP;
        bool h = hot == Part.Gear;
        Box(g, new RectangleF(GLX - 30, y - 20, 60, 40), 14, Color.FromArgb(34, 36, 41), h ? Cyan : Color.FromArgb(6, 7, 9), h ? 2 : 1.5f);
        Box(g, new RectangleF(GLX - 14, y - 17, 28, 34), 5, Color.FromArgb(92, 97, 106), Color.FromArgb(50, 54, 60), 1);
        GearLight(g, 1710, 676, "GEAR_N");
        for (int i = 0; i < 4; i++) GearLight(g, 1650 + i * 40, 724, i < 2 ? "GEAR_L" : "GEAR_R");

        h = hot == Part.Rto;
        bool rto = N("RTO_ARMED") > 0.5;
        Box(g, RtoBox, 4, h && pressed ? Color.FromArgb(34, 38, 46) : Well, h ? Cyan : Ink, h ? 2 : 1.2f);
        Text(g, "RTO", RtoBox.X + 27, RtoBox.Y + 13, 13, rto ? Cyan : Dim); Text(g, "ARM", RtoBox.X + 27, RtoBox.Y + 28, 13, rto ? Cyan : Dim);
        Selector(g, BrakeStops, ABX, ABY, 28, Pos(Part.AutoBrake, 0), hot == Part.AutoBrake, hotE);
        Selector(g, StartStops, ESX, ESY, 35, Pos(Part.EngStart, 0), hot == Part.EngStart, hotE);
        Toggle(g, ASX, ASY, Pos(Part.ASkid, 0) == 0 ? -1 : 1, hot == Part.ASkid);

        // brake pressures, as the A380X's own gauge has them: the accumulator to 4000 psi, the brakes to 3000; 0 without power
        double power = N("DC_ESS") > 0.5 ? 1 : 0;
        Needle(g, -50 + 100 * Part01(power * N("BRK_ACC") / 4000));
        Needle(g, 200 + 60 * Part01(power * N("BRK_L") / 3000));
        Needle(g, 160 - 60 * Part01(power * N("BRK_R") / 3000));
    }

    // a black lever knob seen from above
    static void Knob(Graphics g, RectangleF r, bool hot)
    {
        Box(g, r, 7, Color.FromArgb(22, 23, 27), hot ? Cyan : Color.FromArgb(4, 5, 6), hot ? 2 : 1.5f);
        RectangleF t = new RectangleF(r.X + 8, r.Y + 5, r.Width - 16, r.Height - 16);
        using (GraphicsPath p = Round(t, 5))
        using (LinearGradientBrush b = new LinearGradientBrush(new PointF(0, t.Top - 1), new PointF(0, t.Bottom + 1), Color.FromArgb(86, 91, 100), Color.FromArgb(30, 32, 37))) g.FillPath(b, p);
    }

    static void DrawSides(Graphics g, Part hot, bool pressed)
    {
        // pitch trim: a ribbed roller, rocked the way it is held
        bool h = hot == Part.PitchTrim;
        RectangleF r = new RectangleF(PTX - 22, PTY - 46, 44, 92);
        Box(g, r, 6, Color.FromArgb(40, 38, 34), h ? Cyan : Color.FromArgb(70, 72, 76), h ? 2 : 1.2f);
        for (int i = 0; i < 11; i++)
        {
            float y = r.Top + 6 + i * 8 + PitchDir * 3;
            int c = 120 - Math.Abs(i - 5) * 14;
            Line(g, Color.FromArgb(c, c - 6, c - 18), 2.5f, r.Left + 4, y, r.Right - 4, y);
        }
        if (PitchDir != 0) Text(g, PitchDir < 0 ? "▲" : "▼", PTX, PTY + PitchDir * 30, 20, Cyan);
        double t = N("PITCH");
        Text(g, (t < -0.05 ? "DN " : t > 0.05 ? "UP " : "") + Math.Abs(t).ToString("0.0", CultureInfo.InvariantCulture) + "°", PTX + 76, PTY, 17, Cyan);

        // rudder trim: the pointed knob, RESET, the window
        h = hot == Part.RudderTrim;
        GraphicsState st = g.Save();
        g.TranslateTransform(RTX, RTY);
        g.RotateTransform(RudDir * 35);
        using (SolidBrush b = new SolidBrush(Color.FromArgb(104, 104, 102))) g.FillEllipse(b, -33, -33, 66, 66);
        using (GraphicsPath p = new GraphicsPath())
        using (LinearGradientBrush b = new LinearGradientBrush(new PointF(-20, 0), new PointF(20, 0), Color.FromArgb(188, 187, 183), Color.FromArgb(128, 127, 124)))
        using (Pen q = new Pen(h ? Cyan : Color.FromArgb(60, 60, 60), h ? 2 : 1.2f))
        {
            p.AddPolygon(new[] { new PointF(0, -42), new PointF(18, -24), new PointF(18, 32), new PointF(-18, 32), new PointF(-18, -24) });
            g.FillPath(b, p); g.DrawPath(q, p);
        }
        Line(g, Color.FromArgb(20, 20, 20), 3, 0, -36, 0, -14);
        g.Restore(st);
        h = hot == Part.RudderReset;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 17, 20))) g.FillEllipse(b, ResetBox);
        using (Pen q = new Pen(h ? Cyan : Ink, h ? 2 : 1.2f)) g.DrawEllipse(q, ResetBox);
        float d = h && pressed ? 14 : 11;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 61, 68))) g.FillEllipse(b, RectangleF.Inflate(ResetBox, -d, -d));
        object o;
        Text(g, Feed.Values.TryGetValue("RUD_TEXT", out o) ? (string)o : "", RudBox.X + RudBox.Width / 2, RudBox.Y + 21, 23, Amber);

        // speed brake, flaps
        h = hot == Part.Armed;
        Box(g, ArmedBox, 3, Armed ? Color.FromArgb(18, 52, 26) : Well, h ? Cyan : Ink, h ? 2 : 1.3f);
        Text(g, "GND SPLRS", 479, ArmedBox.Y + 11, 14, Armed ? Green : Ink); Text(g, "ARMED", 479, ArmedBox.Y + 26, 14, Armed ? Green : Ink);
        Knob(g, new RectangleF(SBX - 34, BrakeY - 26, 68, 52), hot == Part.SpeedBrake);
        Knob(g, new RectangleF(FLX - 38, FlapsY - 24, 76, 48), hot == Part.Flaps);

        // parking brake: OFF points up, ON right
        bool on = N("PARK") > 0.5;
        Text(g, "OFF", PBX, PBY - 70, 13, hot == Part.ParkOff ? Cyan : on ? Dim : Ink);
        Text(g, "ON", PBX + 73, PBY, 14, hot == Part.ParkOn ? Cyan : on ? Amber : Dim);
        st = g.Save();
        g.TranslateTransform(PBX, PBY);
        g.RotateTransform(on ? 90 : 0);
        h = hot == Part.ParkBrake;
        using (GraphicsPath p = new GraphicsPath())
        using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 148, 140)))
        using (Pen q = new Pen(h ? Cyan : Color.FromArgb(40, 40, 40), h ? 2 : 1.2f))
        {
            p.AddPolygon(new[] { new PointF(-14, -12), new PointF(-6, -46), new PointF(6, -46), new PointF(14, -12) });
            g.FillPath(b, p); g.DrawPath(q, p);
        }
        Box(g, new RectangleF(-52, -15, 104, 30), 6, Color.FromArgb(38, 35, 33), h ? Cyan : Color.FromArgb(170, 166, 156), 2);
        Text(g, "PULL AND TURN", 0, 1, 12, Ink);
        g.Restore(st);
    }

    static void Cylinder(Graphics g, RectangleF r, float rad, bool hot)
    {
        using (GraphicsPath p = Round(r, rad))
        using (LinearGradientBrush b = new LinearGradientBrush(new PointF(0, r.Top - 1), new PointF(0, r.Bottom + 1), Color.Black, Color.Black))
        {
            ColorBlend cb = new ColorBlend();
            cb.Colors = new[] { Color.FromArgb(30, 32, 37), Color.FromArgb(94, 99, 108), Color.FromArgb(38, 40, 46), Color.FromArgb(10, 11, 13) };
            cb.Positions = new[] { 0, 0.22f, 0.5f, 1 };
            b.InterpolationColors = cb;
            g.FillPath(b, p);
            using (Pen e = new Pen(hot ? Cyan : Color.FromArgb(5, 6, 8), hot ? 2 : 1.2f)) g.DrawPath(e, p);
        }
    }

    static string Detent(double tla)
    {
        return tla >= 44 ? "TOGA" : tla >= 34 ? "FLX/MCT" : tla >= 24 ? "CL" : tla > 0.5 ? "MAN" : tla > -0.5 ? "IDLE" : "REV";
    }

    static void Lamp(Graphics g, RectangleF r, string s, bool on, bool hot)
    {
        Box(g, r, 5, Well, hot ? Cyan : Edge, hot ? 2 : 1.5f);
        Text(g, s, r.X + r.Width / 2, r.Y + r.Height / 2 + 1, 16, on ? Green : Color.FromArgb(30, 74, 40));
    }

    // what moves; hot / hotE: the control under the pointer or being operated
    public static void Draw(Graphics g, bool sync, Part hot, int hotE, bool pressed)
    {
        DrawSides(g, hot, pressed);
        DrawPanels(g, hot, hotE, pressed);
        DrawRmp(g, hot == Part.Rmp ? hotE : 0, pressed);
        Lamp(g, SyncLamp, "1-4", sync, hot == Part.Sync);
        Lamp(g, AthrLamp, "A/THR", N("ATHR_STATUS") > 0.5, hot == Part.Athr);
        for (int e = 1; e <= 4; e++)
        {
            bool on = N("MASTER_" + e) > 0.5, h = hot == Part.Master && hotE == e;
            RectangleF m = MasterBox(e);
            Box(g, m, 5, on ? Color.FromArgb(18, 52, 26) : Well, h ? Cyan : Edge, h ? 2 : 1.5f);
            Text(g, "ENG " + e, m.X + m.Width / 2, m.Y + 14, 14, Ink);
            Text(g, on ? "ON" : "OFF", m.X + m.Width / 2, m.Y + 32, 17, on ? Green : Dim);
        }
        // the levers last: in reverse they reach over the ENG buttons
        for (int e = 1; e <= 4; e++)
        {
            double tla = Lever(e);
            float x = X(e), y = Y(tla);
            bool rev = tla < -0.5, mine = hotE == e || sync && hotE > 0;
            if (HasReverse(e))
            {
                // the reverse lever: standing off the handle, pulled in to it in reverse
                float ry = y - RevUp(tla);
                Box(g, new RectangleF(x - 26, ry, 52, y - ry), 2, Color.FromArgb(20, 21, 25), Color.FromArgb(48, 51, 58), 1);
                Cylinder(g, new RectangleF(x - 38, ry - REV_H, 76, 2 * REV_H), 6, hot == Part.Reverse && mine);
                Text(g, "REV", x, ry + 1, 12, rev ? Amber : Dim);
            }
            // the arm with the engine's number, then the handle
            using (GraphicsPath p = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 19, 23)))
            using (Pen q = new Pen(Color.FromArgb(52, 56, 64), 1))
            {
                p.AddPolygon(new[] { new PointF(x - 34, y), new PointF(x + 34, y), new PointF(x + 28, y + 45), new PointF(x - 28, y + 45) });
                g.FillPath(b, p); g.DrawPath(q, p);
            }
            Text(g, e.ToString(), x, y + 32, 19, Ink);
            if (e == 1 || e == 4)
            {
                bool on = hot == Part.Disconnect && hotE == e;
                Box(g, Button(e, tla), 4, on && pressed ? Color.FromArgb(255, 96, 84) : Color.FromArgb(206, 34, 30), on ? Cyan : Color.FromArgb(90, 10, 10), on ? 2 : 1);
            }
            Cylinder(g, new RectangleF(x - HW, y - HH, 2 * HW, 2 * HH), 9, hot == Part.Lever && mine);
            Text(g, Detent(tla), x, y + 1, 17, rev ? Amber : Cyan);
        }
    }
}

// The A380X's window, in logical units (1920 x 1080) scaled to the window with the aspect kept.
class A380Form : PanelWindow
{
    const string Keys_ = "a380.";        // its keys in MSFS_PAP.ini
    const int WheelKeep = 1500, WheelQuick = 60, WheelRest = 250;     // ms, as the A320's levers have them (Pedestal)
    float k = 1, ox, oy;                 // logical -> client pixels: x * k + ox
    Bitmap background;
    bool paintedReady, paintedConnected;
    Dictionary<string, object> painted;  // the values last drawn
    bool sync = true;                    // the 1-4 lamp: the levers move together
    ThrottleMap map;
    A380.Part hot, down;                 // the control under the pointer; the one being operated
    int hotE, downE, lost;               // their engines; frames with the button found up while operating
    float grab;                          // the pointer from the lever's middle when it was taken
    bool canReverse;                     // taken by its reverse lever, or in reverse already
    double sent = double.NaN;            // the angle last asked for
    readonly bool[] reversed = new bool[5], wasOn = new bool[5];      // per engine: put in reverse; its master at the first click
    bool holding;                        // THROTTLE_REVERSE_THRUST_HOLD is on
    int wheel, wheelE, wheelAt, wheelStop;
    double wheelTla = double.NaN;
    // the speed brake, the flaps and the parking brake as last asked for while they are dragged; the pointer when taken
    double brake;
    bool armed, park;
    int flaps;
    PointF takenAt;
    // the mouse wheel over them: the control, the position last asked for, when it last moved; until when it holds a trim
    A380.Part wheelPart;
    double wheelPos;
    int wheelIndex, wheelMoved, trimEnd;
    bool trimWheel;
    int asked, start;                    // the position last asked for of a switch, a selector or the gear lever, and at first
    int rtoAt;                           // RTO ARM pressed then, and let go but not yet sent
    bool rtoUp;
    int rmpWheel;                        // the wheel over an RMP window: how far towards the next notch, of which event
    string rmpWheelOf;
    int ecamAt;                          // an ECAM key pressed then; the variables let go but not yet put back, and when they are
    readonly Dictionary<string, int> ecamUp = new Dictionary<string, int>();

    static bool Ready { get { return Feed.Connected && A380.N("ENGINES") == 4; } }

    public A380Form()
    {
        Text = PanelApp.Name + " - A380";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        BackColor = Color.Black;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(480, 300);
        popups = new Popups(this);
        TitleStrip strip = new TitleStrip(this);
        FormClosed += delegate { strip.Dispose(); };

        ContextMenuStrip menu = new ContextMenuStrip();
        fullItem = new ToolStripMenuItem("전체 화면 (F11)", null, delegate { SetFullScreen(!fullScreen); });
        menu.Items.Add(fullItem);
        menu.Items.Add(new ToolStripMenuItem("팝업창 모두 풀기", null, delegate { popups.ReleaseAll(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("기체 선택", null, delegate { BackToPicker(); }));
        menu.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Close(); }));
        ContextMenuStrip = menu;

        LoadSettings();
        Timer frame = new Timer();
        frame.Interval = 33;
        frame.Tick += delegate
        {
            // a release that never came
            if (down != A380.Part.None && (MouseButtons & MouseButtons.Left) == 0 && ++lost > 6) Release();
            if (trimWheel && unchecked(Environment.TickCount - trimEnd) >= 0) { trimWheel = false; A380.PitchDir = A380.RudDir = 0; Redraw(); }
            if (rtoUp && unchecked(Environment.TickCount - rtoAt) >= 300) RtoOff();
            EcamOff(false);
            if (Ready != paintedReady || Feed.Connected != paintedConnected) Invalidate();
            else if (Ready && !ReferenceEquals(painted, Feed.Values)) Redraw();
        };
        frame.Start();
        Timer saveSoon = new Timer();
        saveSoon.Interval = 1000;
        saveSoon.Tick += delegate { saveSoon.Stop(); SaveSettings(); };
        Move += delegate { popups.Follow(); saveSoon.Stop(); saveSoon.Start(); };
        Resize += delegate
        {
            // maximized some other way (dragged to the top edge): full screen instead
            if (WindowState == FormWindowState.Maximized && !fullScreen && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { if (WindowState == FormWindowState.Maximized) SetFullScreen(true); });
            Relayout();
            popups.Follow();
            saveSoon.Stop(); saveSoon.Start();
        };
        Activated += delegate { popups.Raise(); };
        Deactivate += delegate { Release(); A380.TypeStop(); Redraw(); };
        FormClosing += delegate
        {
            Release();
            RtoOff();
            EcamOff(true);
            SaveSettings();
            if (ToPicker) popups.HandOver();
            popups.ReleaseAll();
        };
        FormClosed += delegate { frame.Dispose(); saveSoon.Dispose(); };
        KeyPress += (s, e) => { if (A380.Typed != null) { A380.Type(e.KeyChar); e.Handled = true; Redraw(); } };
        KeyDown += (s, e) =>
        {
            if (A380.Typed != null && (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter))
            {
                if (e.KeyCode == Keys.Enter) A380.TypeEnter(); else A380.TypeStop();
                e.Handled = e.SuppressKeyPress = true;
                Redraw();
            }
            else if (e.KeyCode == Keys.F11) SetFullScreen(!fullScreen);
            else if (e.KeyCode == Keys.Escape && fullScreen) SetFullScreen(false);
        };
        Relayout();
    }

    // ---------------------------------------------------------------- layout
    protected override void Relayout()
    {
        Size c = ClientSize;
        if (c.Width < 1 || c.Height < 1) return;
        k = Math.Min(c.Width / A380.W, c.Height / A380.H);
        ox = (float)Math.Round((c.Width - A380.W * k) / 2);
        oy = (float)Math.Round((c.Height - A380.H * k) / 2);
        if (background != null) { background.Dispose(); background = null; }
        Invalidate();
    }

    public override bool SlotShown(int i) { return true; }
    public override Rectangle SlotScreenRect(int i)
    {
        Rectangle r = ClientRect(new RectangleF(i * A380.DW, 0, A380.DW, A380.DH));
        return new Rectangle(PointToScreen(r.Location), r.Size);
    }

    // The pop-outs' own titles: A380X_PFD_1, WASMINSTRUMENT (the ND, whose terrain picture comes first in its screen),
    // A380X_EWD and SD.
    public override int SlotFor(string title)
    {
        string[] w = TitleWords(title);
        if (Array.IndexOf(w, "PFD") >= 0) return 0;
        if (Array.IndexOf(w, "ND") >= 0 || Array.IndexOf(w, "WASMINSTRUMENT") >= 0) return 1;
        if (Array.IndexOf(w, "EWD") >= 0 || Array.IndexOf(w, "E/WD") >= 0) return 2;
        return Array.IndexOf(w, "SD") >= 0 || Array.IndexOf(w, "SDV2") >= 0 ? 3 : -1;
    }

    Rectangle ClientRect(RectangleF r)
    {
        int x0 = Px(ox + r.Left * k), y0 = Px(oy + r.Top * k);
        return new Rectangle(x0, y0, Px(ox + r.Right * k) - x0, Px(oy + r.Bottom * k) - y0);
    }
    void Redraw() { Invalidate(ClientRect(A380.Live)); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (background == null)
        {
            background = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
            using (Graphics b = Graphics.FromImage(background))
            {
                b.Clear(Color.Black);
                G1000.Quality(b);
                b.TranslateTransform(ox, oy);
                b.ScaleTransform(k, k);
                A380.DrawBack(b);
            }
        }
        painted = Feed.Values;
        g.DrawImageUnscaled(background, 0, 0);
        G1000.Quality(g);
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(k, k);
        bool busy = down != A380.Part.None;
        A380.Draw(g, sync, busy ? down : hot, busy ? downE : hotE, busy);
        g.ResetTransform();
        paintedConnected = Feed.Connected;
        paintedReady = Ready;
        if (paintedReady) return;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(0xD8, 0, 0, 0))) g.FillRectangle(b, ClientRectangle);
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(k, k);
        G1000.Text(g, paintedConnected ? "WAITING FOR THE A380X" : "WAITING FOR MSFS2020", A380.W / 2, 820, 40, Color.WhiteSmoke);
        G1000.Text(g, PanelApp.Name + " - A380 (FlyByWire A380X)", A380.W / 2, 870, 22, Color.FromArgb(0x20, 0xCE, 0xFF));
        g.ResetTransform();
    }

    // ---------------------------------------------------------------- the thrust levers
    static bool Reversing { get { for (int e = 1; e <= 4; e++) if (A380.Lever(e) < -0.5) return true; return false; } }

    // a lever is taken (dragged, or first turned by the wheel): what the levers are at now
    void Take()
    {
        map = ThrottleMap.Load("flybywire-aircraft-a380-842", 4);
        for (int e = 1; e <= 4; e++) reversed[e] = A380.Lever(e) < -0.5;
        holding = !map.ReverseOnAxis && Reversing;
        sent = double.NaN;
    }

    // lever e to an angle, all four when they move together
    void Thrust(int e, double tla)
    {
        if (!sync)
        {
            // reverse only with the other levers back at IDLE, and no lever forward while another is in reverse
            bool forward = false, back = false;
            for (int i = 1; i <= 4; i++) if (i != e) { forward |= A380.Lever(i) > 1; back |= reversed[i]; }
            if (tla < 0 && forward || tla > 0 && back) tla = 0;
        }
        if (Math.Abs(tla - sent) < 0.05) return;
        sent = tla;
        for (int i = 1; i <= 4; i++) if (sync || i == e) reversed[i] = tla < -0.25 && A380.HasReverse(i);
        bool any = reversed[2] || reversed[3];
        if (!map.ReverseOnAxis && any != holding)
        {
            holding = any;
            Sim.AppSend("THROTTLE_REVERSE_THRUST_HOLD", any ? 1 : 0);      // 0: FBW puts all the axes back to IDLE
            if (any) for (int i = 1; i <= 4; i++) if (!reversed[i]) Axis(i, -1);
        }
        for (int i = 1; i <= 4; i++)
        {
            if (!sync && i != e) continue;
            double t = reversed[i] ? tla : Math.Max(0, tla);
            if (holding) Axis(i, -t / 10 - 1);                             // reverse: TLA = -10 (axis + 1)
            else if (!map.TogaOnAxis && t >= 40) Sim.AppSend("THROTTLE" + i + "_FULL", 0);
            else Axis(i, map.ToAxis(i, map.TogaOnAxis ? t : Math.Min(35, t)));
        }
    }
    static void Axis(int e, double a) { Sim.AppSend("THROTTLE" + e + "_AXIS_SET_EX1", Math.Round(Math.Max(-1, Math.Min(1, a)) * 16384)); }

    void DragLever(PointF p)
    {
        double t = A380.Tla(p.Y - grab);
        foreach (double d in new double[] { -20, -6, 0, 25, 35, 45 }) if (Math.Abs(t - d) < 1.6) { t = d; break; }
        if (t < 0 && !(canReverse && A380.HasReverse(downE))) t = 0;
        Thrust(downE, t);
    }

    // ---------------------------------------------------------------- speed brake, flaps, trims, parking brake
    static void Arm() { Sim.AppSend("SPOILERS_ARM_ON", 0); Sim.AppSend("SPOILERS_SET", 0); }

    void DragBrake(float y)
    {
        if (y < A380.SB_Y0 - A380.SB_ARM / 2)            // pulled up at RET
        {
            if (!armed) Arm();
            armed = true; brake = 0;
            return;
        }
        double h = Math.Max(0, Math.Min(1, (y - A380.SB_Y0) / A380.SB_LEN)), q = Math.Round(h * 4) / 4;
        if (Math.Abs(h - q) < 0.04) h = q;               // the marks
        if (armed) { armed = false; Sim.AppSend("SPOILERS_ARM_OFF", 0); }
        if (Math.Abs(h - brake) > 0.004) { brake = h; Sim.AppSend("SPOILERS_SET", Math.Round(h * 16384)); }
    }

    void SetFlaps(int n)
    {
        n = Math.Max(0, Math.Min(4, n));
        while (flaps < n) { flaps++; Sim.AppSend("FLAPS_INCR", 0); }
        while (flaps > n) { flaps--; Sim.AppSend("FLAPS_DECR", 0); }
    }

    // a trim held to d (-1 NOSE DN / NOSE L, 1 NOSE UP / NOSE R), for ms or until let go (0). The A380X takes its events
    // as a switch closed for one frame, so they are sent as often as they can be.
    void Trim(bool pitch, int d, int ms)
    {
        if (ms == 0 && d == (pitch ? A380.PitchDir : A380.RudDir) && !trimWheel) return;
        A380.PitchDir = pitch ? d : 0;
        A380.RudDir = pitch ? 0 : d;
        trimWheel = ms > 0;
        trimEnd = unchecked(Environment.TickCount + ms);
        string ev = pitch ? d < 0 ? "ELEV_TRIM_DN" : "ELEV_TRIM_UP" : d < 0 ? "RUDDER_TRIM_LEFT" : "RUDDER_TRIM_RIGHT";
        if (ms > 0) Sim.AppKeep(ev, 0, 0, ms);
        else { Sim.AppSend(ev, 0); Sim.AppHold(ev, 0, 0); }     // once at least, however short the click
        Redraw();
    }

    void SetPark(bool on) { if (on != park) { park = on; Sim.AppSend("PARKING_BRAKES", 0); } }

    // ---------------------------------------------------------------- overhead, landing gear panel, ENG START
    // a switch, a selector or the gear lever put to position to (asked: where it was put last)
    void Put(A380.Part part, int e, int to)
    {
        to = Math.Max(0, Math.Min(A380.Last(part, e), to));
        if (to == asked) return;
        asked = to;
        switch (part)
        {
            case A380.Part.Switch: Sim.A380Switch(A380.Switches[e - 1].Key, to, A380.N("SEAT_SIGN") > 0.5); break;
            case A380.Part.AutoBrake: Sim.AppSend(Sim.AutoBrakeVar, to); break;
            case A380.Part.EngStart: Sim.A380EngMode(to); break;
            case A380.Part.Gear: Sim.AppSend(to == 1 ? "GEAR_DOWN" : "GEAR_UP", 0); break;
            case A380.Part.ASkid: Sim.AppSend("ANTISKID_BRAKES_TOGGLE", 0); break;
        }
    }

    void RtoOff() { if (rtoUp) { rtoUp = false; Sim.AppSend(Sim.RtoVar, 0); } }

    // a key or a window of the RMP clicked
    void RmpDown(int e)
    {
        if (e < A380.RSwap) Sim.AppSend("PILOT_TRANSMITTER_SET", e - 1);
        else if (e < A380.RWin)
        {
            int n = e - A380.RSwap + 1;
            if (A380.Typed != null && A380.Row == n) A380.TypeEnter();      // what is typed goes to standby first; the next click swaps
            else Sim.AppSend(n == 1 ? "COM_STBY_RADIO_SWAP" : "COM" + n + "_RADIO_SWAP", 0);
        }
        else if (e < A380.RIdent) { A380.Row = e - A380.RWin + 1; A380.Typed = ""; A380.Bad = false; }
        else Sim.AppSend("XPNDR_IDENT_ON", 1);
    }

    // an ECAM key pressed; let go; the variables whose time has come (or all of them) put back to 0
    void EcamDown(A380.Key key)
    {
        if (key.Page >= 0) { Sim.A380Page(key.Page); return; }
        if (key.Var == "MORE") { Sim.A380More(); return; }
        ecamUp.Remove(key.Var);
        ecamAt = Environment.TickCount;
        Sim.AppSend(Sim.Btn + key.Var, 1);
    }
    void EcamLetGo(A380.Key key)
    {
        if (key.Page < 0 && key.Var != "MORE") ecamUp[key.Var] = unchecked(ecamAt + key.Least);
        EcamOff(false);
    }
    void EcamOff(bool all)
    {
        if (ecamUp.Count == 0) return;
        foreach (string v in new List<string>(ecamUp.Keys))
            if (all || unchecked(Environment.TickCount - ecamUp[v]) >= 0) { ecamUp.Remove(v); Sim.AppSend(Sim.Btn + v, 0); }
    }

    // a notch of the wheel (d 1 up, -1 down) over one of them
    void WheelSide(A380.Part part, int e, int delta)
    {
        int now = Environment.TickCount, since = unchecked(now - wheelAt);
        if (part != wheelPart || e != wheelIndex || since > WheelKeep)
        {
            wheelPart = part;
            wheelIndex = e;
            asked = A380.Pos(part, e);
            wheel = wheelStop = 0;
            wheelPos = part == A380.Part.Flaps ? A380.Flaps : A380.Armed && A380.Brake < 0.05 ? -0.25 : A380.Brake;
            since = WheelKeep;
            wheelMoved = unchecked(now - 1000);
        }
        wheelE = 0;
        if ((long)wheel * delta < 0) wheel = 0;
        wheel += delta;
        int d = Math.Sign(wheel / 120);
        wheel %= 120;
        if (d == 0) return;
        wheelAt = now;
        if (part == A380.Part.PitchTrim) { Trim(true, -d, 200); return; }      // up: nose down, as the switch's top
        if (part == A380.Part.RudderTrim) { Trim(false, d, 150); return; }
        // few positions: one per 150 ms, and at RET the speed brake stops until the wheel has rested
        if (unchecked(now - wheelMoved) < 150 || wheelStop == d && since < WheelRest) return;
        wheelStop = 0;
        if (part == A380.Part.Switch || part == A380.Part.AutoBrake || part == A380.Part.EngStart)
        {
            // up: a switch up, a selector to the right
            int was = asked;
            Put(part, e, asked + (part == A380.Part.Switch ? -d : d));
            if (asked == was) return;
        }
        else if (part == A380.Part.Flaps)
        {
            flaps = (int)wheelPos;
            SetFlaps(flaps - d);
            if (flaps == (int)wheelPos) return;
            wheelPos = flaps;
        }
        else
        {
            double to = Math.Max(-0.25, Math.Min(1, d > 0 ? Math.Ceiling(wheelPos * 4 - 0.1) / 4 - 0.25 : Math.Floor(wheelPos * 4 + 0.1) / 4 + 0.25));
            if (to == wheelPos) return;
            if (to < 0) Arm();
            else if (wheelPos < 0) Sim.AppSend("SPOILERS_ARM_OFF", 0);
            else Sim.AppSend("SPOILERS_SET", to * 16384);
            wheelPos = to;
            if (to == 0) wheelStop = d;
        }
        wheelMoved = now;
    }

    // ---------------------------------------------------------------- the mouse
    PointF Logical(Point c) { return new PointF((c.X - ox) / k, (c.Y - oy) / k); }

    void SetHot(A380.Part part, int e)
    {
        if (part == hot && e == hotE) return;
        hot = part; hotE = e;
        Cursor = part != A380.Part.None ? Cursors.Hand : Cursors.Default;
        Redraw();
    }

    protected override void OnMouseDown(MouseEventArgs m)
    {
        base.OnMouseDown(m);
        if (m.Button != MouseButtons.Left || down != A380.Part.None || !Ready) return;
        PointF p = Logical(m.Location);
        int e;
        A380.Part part = A380.At(p, out e);
        if (part != A380.Part.Rmp && A380.Typed != null) { A380.TypeStop(); Redraw(); }
        if (part == A380.Part.None) return;
        down = part; downE = e;
        lost = 0;
        Capture = true;
        wheelE = 0;
        wheelPart = A380.Part.None;
        takenAt = p;
        park = A380.N("PARK") > 0.5;
        switch (part)
        {
            case A380.Part.SpeedBrake:
                armed = A380.Armed; brake = A380.Brake;
                grab = p.Y - A380.BrakeY;
                break;
            case A380.Part.Armed:                         // only with the lever at RET
                if (A380.Armed) Sim.AppSend("SPOILERS_ARM_OFF", 0); else if (A380.Brake < 0.02) Arm();
                break;
            case A380.Part.Switch: case A380.Part.Gear: case A380.Part.ASkid: start = asked = A380.Pos(part, e); break;
            case A380.Part.AutoBrake: case A380.Part.EngStart:
                start = asked = A380.Pos(part, e);
                if (e > 0) Put(part, 0, e - 1);           // a position's name
                break;
            case A380.Part.Rto: rtoUp = false; rtoAt = Environment.TickCount; Sim.AppSend(Sim.RtoVar, 1); break;
            case A380.Part.Rmp: RmpDown(e); break;
            case A380.Part.Ecam: EcamDown(A380.EcamKeys[e - 1]); break;
            case A380.Part.Flaps: flaps = A380.Flaps; grab = p.Y - A380.FlapsY; break;
            case A380.Part.PitchTrim: Trim(true, p.Y < A380.PTY ? -1 : 1, 0); break;
            case A380.Part.RudderTrim: Trim(false, p.X < A380.RTX ? -1 : 1, 0); break;
            case A380.Part.RudderReset: Sim.AppSend("RUDDER_TRIM_RESET", 0); break;
            case A380.Part.ParkOff: SetPark(false); break;
            case A380.Part.ParkOn: SetPark(true); break;
            case A380.Part.Lever: case A380.Part.Reverse:
                grab = p.Y - A380.Y(A380.Lever(e));
                Take();
                canReverse = part == A380.Part.Reverse || reversed[e];
                break;
            case A380.Part.Disconnect: Sim.AppSend(Sim.AthrDiscVar, 1); break;
            case A380.Part.Sync: sync = !sync; break;
            case A380.Part.Athr: Sim.AppSend("A32NX.FCU_ATHR_PUSH", 0); break;
            case A380.Part.Master:
                // off only by the second click of a double click, and only if it was on at the first
                if (m.Clicks >= 2) { if (wasOn[e]) Sim.AppSend("FUELSYSTEM_VALVE_CLOSE", e); wasOn[e] = false; }
                else
                {
                    wasOn[e] = A380.N("MASTER_" + e) > 0.5;
                    if (!wasOn[e]) Sim.AppSend("FUELSYSTEM_VALVE_OPEN", e);
                }
                break;
        }
        Redraw();
    }

    protected override void MouseMoved(Point c, bool leftDown)
    {
        PointF p = Logical(c);
        if (down != A380.Part.None)
        {
            if (!leftDown) { Release(); return; }     // the release was missed
            lost = 0;
            switch (down)
            {
                case A380.Part.Lever: case A380.Part.Reverse: DragLever(p); break;
                case A380.Part.SpeedBrake:
                    if (Math.Abs(p.Y - takenAt.Y) > 2) takenAt.Y = -1000;     // moved: from now on it follows, back to where it was too
                    if (takenAt.Y < 0) DragBrake(p.Y - grab);
                    break;
                case A380.Part.Switch: Put(down, downE, start + (int)Math.Round((p.Y - takenAt.Y) / 24)); break;
                case A380.Part.AutoBrake: case A380.Part.EngStart:
                    if (downE == 0) Put(down, 0, start + (int)Math.Round((p.X - takenAt.X) / 30));
                    break;
                case A380.Part.Gear: if (Math.Abs(p.Y - takenAt.Y) > 40) Put(down, 0, p.Y > takenAt.Y ? 1 : 0); break;
                case A380.Part.ASkid: if (Math.Abs(p.Y - takenAt.Y) > 14) Put(down, 0, p.Y > takenAt.Y ? 1 : 0); break;
                case A380.Part.Flaps: SetFlaps((int)Math.Round((p.Y - grab - A380.FL_Y0) / A380.FL_STEP)); break;
                case A380.Part.PitchTrim: Trim(true, p.Y < A380.PTY ? -1 : 1, 0); break;
                case A380.Part.RudderTrim: Trim(false, p.X < A380.RTX ? -1 : 1, 0); break;
                case A380.Part.ParkBrake: if (Math.Abs(p.X - takenAt.X) > 18) SetPark(p.X > takenAt.X); break;
            }
            return;
        }
        int e = 0;
        SetHot(Ready ? A380.At(p, out e) : A380.Part.None, e);
    }

    protected override void OnMouseUp(MouseEventArgs m)
    {
        base.OnMouseUp(m);
        if (m.Button == MouseButtons.Left) Release();
    }

    void Release()
    {
        if (down == A380.Part.None) return;
        if (down == A380.Part.Disconnect) Sim.AppSend(Sim.AthrDiscVar, 0);   // always: held long it locks A/THR out
        if (down == A380.Part.PitchTrim || down == A380.Part.RudderTrim) { Sim.AppHold(null); A380.PitchDir = A380.RudDir = 0; }
        if (down == A380.Part.Rto) rtoUp = true;                              // sent once it has been down 300 ms (the frame timer)
        if (down == A380.Part.Ecam) EcamLetGo(A380.EcamKeys[downE - 1]);
        down = A380.Part.None;
        downE = 0;
        Capture = false;
        Redraw();
    }

    protected override void OnMouseLeave(EventArgs m)
    {
        base.OnMouseLeave(m);
        if (down == A380.Part.None) SetHot(A380.Part.None, 0);
    }

    protected override void OnMouseWheel(MouseEventArgs m)
    {
        base.OnMouseWheel(m);
        bool mhz = false;
        int vhf = down == A380.Part.None && Ready ? A380.StandbyAt(Logical(m.Location), out mhz) : 0;
        if (vhf > 0)
        {
            A380.TypeStop();
            string ev = "COM" + (vhf == 1 ? "" : vhf.ToString()) + (mhz ? "_RADIO_WHOLE_" : "_RADIO_FRACT_") + (m.Delta > 0 ? "INC" : "DEC");
            if (ev != rmpWheelOf) { rmpWheelOf = ev; rmpWheel = 0; }
            rmpWheel += Math.Abs(m.Delta);
            for (; rmpWheel >= 120; rmpWheel -= 120) Sim.AppSend(ev, 0);
            Redraw();
            return;
        }
        int e = down == A380.Part.None && Ready ? A380.TrackAt(Logical(m.Location)) : 0, now = Environment.TickCount;
        if (e == 0)
        {
            A380.Part side = down == A380.Part.None && Ready ? A380.WheelAt(Logical(m.Location), out e) : A380.Part.None;
            if (side != A380.Part.None) WheelSide(side, e, m.Delta);
            return;
        }
        wheelPart = A380.Part.None;
        int since = unchecked(now - wheelAt);
        if (e != wheelE || since > WheelKeep)
        {
            wheelE = e;
            wheel = wheelStop = 0;
            wheelTla = A380.Lever(e);      // from here on what was asked for: the sim's reading lags behind
            since = WheelKeep;
            Take();
        }
        if ((long)wheel * m.Delta < 0) wheel = 0;     // turned back
        wheel += m.Delta;
        int n = wheel / 120, d = Math.Sign(n);
        wheel -= n * 120;
        for (n = Math.Abs(n); n > 0; n--)
        {
            wheelAt = now;
            if (wheelStop == d && since < WheelRest) return;
            double step = since < WheelQuick ? 2.5 : 1, from = wheelTla, to;
            if (d > 0) to = from < -0.5 ? 0 : from < 24.8 ? Math.Min(25, (Math.Floor(from / step + 0.01) + 1) * step) : from < 34.8 ? 35 : 45;
            else to = from > 35.2 ? 35 : from > 25.2 ? 25 : from > 0.2 ? Math.Max(0, (Math.Ceiling(from / step - 0.01) - 1) * step) : from;
            wheelStop = to == 0 || to == 25 || to == 35 ? d : 0;
            if (Math.Abs(to - from) < 0.05) return;
            Thrust(e, to);
            wheelTla = sent;
            since = 0;
        }
    }

    // ---------------------------------------------------------------- settings
    // until it has its own, the window opens where the A320's was
    void LoadSettings()
    {
        Rectangle b = new Rectangle(100, 100, 1440, 850);
        string at = Settings.Get(Keys_ + "bounds") ?? Settings.Get("bounds"), full = Settings.Get(Keys_ + "fullscreen") ?? Settings.Get("fullscreen");
        if (at != null)
        {
            string[] n = at.Split(',');
            int x, y, w, h;
            if (n.Length == 4 && int.TryParse(n[0], out x) && int.TryParse(n[1], out y) && int.TryParse(n[2], out w) && int.TryParse(n[3], out h))
            {
                Rectangle r = new Rectangle(x, y, w, h);
                if (OnScreen(r)) b = r;
            }
        }
        Bounds = b;
        normalBounds = b;
        if (full == "1") Load += delegate { SetFullScreen(true); };
    }

    void SaveSettings()
    {
        Rectangle b = fullScreen ? normalBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
        Settings.Set(Keys_ + "bounds", b.X + "," + b.Y + "," + b.Width + "," + b.Height, Keys_ + "fullscreen", fullScreen ? "1" : "0");
    }
}

// ========================================================================================= a320v2
// The A320v2's panel: another layout of the A320's controls for the same aircraft, the FlyByWire A32NX. The displays are
// on the left (2 x 2), as in the A320's four-display layout; on the right everything has one fixed place, top to bottom:
//   lights          EXT LT and INT LT in one row (Overhead's switches)
//   RMP 1           ACTIVE, STBY, the transfer key, VHF 1 .. 3 | the ECAM control panel as in the cockpit, with CLR, STS
//                   and RCL | landing gear, autobrake, brakes
//   thrust levers   with the detents' names and the pitch trim on their left only, between the speed brake and the flaps
//   weather radar   (under the speed brake) | parking brake | ENG 1, ENG MODE, ENG 2 over the rudder trim | ATC and TCAS
// What the A320's panel has too is worked by the same code (Pedestal, Overhead): a point here is turned into its units
// (ToPed, ToSwitch), and its parts are drawn through a painter shifted and scaled to their place here (Sub). A320v2 has
// the places, and the controls that only this panel has:
//   selectors (Dials)  the weather radar's, the ATC's and the TCAS's, each the L variable that the cockpit's own one
//                   sets: dragged left or right, a click on a position's name, or a position a notch of the wheel.
//                   The A32NX reads the ATC and TCAS ones; the radar's only move the cockpit's switches
//   IDENT           XPNDR_IDENT_ON
//   ECAM keys       Sim.AppEcp, as the strip's; EMER CANC under its guard
// The art that does not move is v2_base (A320Art.V2Base), drawn from the same places.
static class A320v2
{
    public const float W = 1920, H = 1080, DISP = 1080;         // the displays take the square on the left
    // tops of the rows, and the places of the parts taken over from the A320's panel: PX, PY there are at X, Y here
    public const float ROW2 = 138, ROW3 = 394, ROW4 = 839, SIDE = 762;       // SIDE: under the speed brake and the flaps
    public sealed class Place
    {
        public readonly float PX, PY, X, Y, S;
        public Place(float px, float py, float x, float y, float s) { PX = px; PY = py; X = x; Y = y; S = s; }
        public PointF Back(PointF p) { return new PointF(PX + (p.X - X) / S, PY + (p.Y - Y) / S); }
    }
    public static readonly Place Thrust = new Place(8, 8, 1256, ROW3, 592 / 624f), Gear = new Place(326, 822, 1624, 144, 0.95f),
        Rud = new Place(242, 604, 1563, 1023, 0.98f), Park = new Place(72, 760, 1291, 972, 0.95f), Mode = new Place(320, 72, 1510, 903, 74 / 84f);
    public static readonly Pedestal.ThrustShape Shape = new Pedestal.ThrustShape(346, 6.34f, 437, 461, 40, 441, 240, false, 31, 0);
    public const float SYNC_Y = 70, ATHR_Y = 112;       // the lamps, in Thrust's units
    // the columns: the left one (speed brake, radar), the thrust levers', the right one (flaps, the ATC's arm); the boxes
    // under the thrust levers: parking brake, ENG with the rudder trim, ATC
    public const float COL1 = 1088, COL1_W = 154, COL2 = 1250, COL2_W = 500, COL3 = 1758, COL3_W = COL1_W,
        PARK_X = 1250, PARK_W = 136, ENG_X = 1394, ENG_W = 232, ATC_X = 1634;
    // speed brake and flaps: their slots' x, the first position's y and the travel; the ARMED light
    public const float SB_X = 1160, FL_X = 1850, SLOT_Y = 476, SLOT_LEN = 246, ARM_X = 1095, ARM_Y = SLOT_Y + 22, ARM_W = 30, ARM_H = 176;
    const float PedLen = 172, PedSlotY = 598, PedSbX = 398, PedFlX = 584;        // the A320 panel's (Pedestal)
    // ENG 1 / 2: centre x, top, size (one word: ON or OFF); the line under them; the rudder trim's window
    public const float ENG1_X = 1424, ENG2_X = 1596, ENG_Y = 924, LAMP_W = 46, LAMP_H = 27, ENG_LINE = 970,
        RUD_X = 1407, RUD_Y = 1004, RUD_W = 88, RUD_H = 38;
    // RMP: the windows' left, tops and size, the transfer key's centre, the VHF keys'
    public const float RW_X = 1111, RW_ACT = 168, RW_STBY = 256, RW_W = 140, RW_H = 44, SWAP_X = 1206, SWAP_Y = 233, SWAP_S = 0.8f,
        VHF_X = 1123, VHF_DX = 58, VHF_Y = 344, VHF_W = 54;
    // the transponder's window; IDENT's centre and radius
    public const float XP_X = 1788, XP_Y = SIDE + 28, XP_W = 94, XP_H = 34, ID_X = 1674, ID_Y = 943, ID_R = 9;

    // The lights: Overhead's switches at SW_S, their pivots at SW_Y; the two LAND switches are one here, which shows the left
    // one's position and moves both.
    public const float SW_S = 1.1f, SW_Y = 92;
    public sealed class Light
    {
        public readonly int I, Also;            // the switch (Overhead.Switches), and the one that moves with it or -1
        public readonly string Title;
        public readonly float Cx, Left, Right;  // the title's centre; the cell
        public readonly Place Place;
        public Light(string key, float cx, float left, float right, float dx = 17, string title = null, string also = null)
        {
            I = Find(key); Also = also == null ? -1 : Find(also);
            Overhead.Sw s = Overhead.Switches[I];
            Title = title ?? s.Title; Cx = cx; Left = left; Right = right;
            Place = new Place(s.X, s.Y, cx - dx, SW_Y, SW_S);
        }
        static int Find(string key) { return Array.FindIndex(Overhead.Switches, s => s.Key == key); }
    }
    public static readonly Light[] Lights = {
        new Light("STROBE", 1130, 1090, 1171), new Light("BEACON", 1212, 1171, 1253), new Light("WING", 1294, 1253, 1337),
        new Light("NAV_LOGO", 1382, 1337, 1427), new Light("RWY_TURNOFF", 1474, 1427, 1520), new Light("LAND_L", 1578, 1520, 1634, 33, "LAND", "LAND_R"),
        new Light("NOSE", 1676, 1634, 1718), new Light("SEAT_BELTS", 1772, 1730, 1815), new Light("NO_PED", 1862, 1815, 1910) };

    // the ECAM keys: Overhead's own (images and names) and CLR, STS, RCL, where the cockpit's panel has them
    public const float KEY_W = 48, KEY_H = 45;
    static Overhead.Key K(string id, string label, string light, int col, int row) { return new Overhead.Key(id, label, light, 1317 + col * 52, ROW2 + 54 + row * 51); }
    public static readonly Overhead.Key[] Keys = {
        K("TO_CONFIG", "T.O|CONFIG", null, 1, 0), K("EMER_CANC", "EMER|CANC", null, 4, 0),
        K("ENG", "ENG", "ENG", 0, 1), K("BLEED", "BLEED", "BLEED", 1, 1), K("PRESS", "PRESS", "PRESS", 2, 1),
        K("ELEC", "ELEC", "ELEC", 3, 1), K("HYD", "HYD", "HYD", 4, 1), K("FUEL", "FUEL", "FUEL", 5, 1),
        K("APU", "APU", "APU", 0, 2), K("COND", "COND", "COND", 1, 2), K("DOOR", "DOOR", "DOOR", 2, 2),
        K("WHEEL", "WHEEL", "BRAKES", 3, 2), K("FCTL", "F CTL", "FLT_CTL", 4, 2), K("ALL", "ALL", null, 5, 2),
        K("CLR", "CLR", "CLR_1", 0, 3), K("STS", "STS", "STS", 2, 3), K("RCL", "RCL", null, 3, 3), K("CLR", "CLR", "CLR_2", 5, 3) };

    // a selector: a knob with a name at each position's angle, or a toggle that lies to the left or right (Angles null)
    public sealed class Dial
    {
        public readonly string Value, Var, Title;      // the value it shows, the L variable it sets
        public readonly float X, Y, S, TitleDy;        // its centre and scale; its title, that far under it (in its own units)
        public readonly float[] Angles;
        public readonly string[] Names;
        public Dial(string value, string var, string title, float titleDy, float x, float y, float s, float[] angles, params string[] names)
        { Value = value; Var = var; Title = title; TitleDy = titleDy; X = x; Y = y; S = s; Angles = angles; Names = names; }
    }
    public const float KNOB_R = 18, TOGGLE_R = 11;       // in a selector's own units
    const float WXR = 1165, WXR_S = 1.16f, ATC_S = 1.12f, TCAS_S = 1.14f;
    static readonly float[] Two = { -70, 70 }, Three = { -70, 0, 70 };
    public static readonly Dial[] Dials = {
        new Dial("WXR_SCAN", Sim.WxrScanVar, "MULTISCAN", -19, WXR, 803, WXR_S, null, "MAN", "AUTO"),
        new Dial("WXR_GCS", Sim.WxrGcsVar, "GCS", -19, WXR, 855, WXR_S, null, "OFF", "AUTO"),
        new Dial("WXR_MODE", Sim.WxrModeVar, "MODE", -42, WXR, 935, WXR_S, new float[] { -80, -32, 32, 80 }, "WX", "WX+T", "TURB", "MAP"),
        new Dial("WXR_SYS", Sim.WxrSysVar, "SYS", -19, WXR, 996, WXR_S, null, "1", "OFF", "2"),
        new Dial("WXR_PWS", Sim.WxrPwsVar, "PWS", -18, WXR, 1054, WXR_S, null, "OFF", "AUTO"),
        new Dial("ATC_MODE", Sim.AtcModeVar, "MODE", 30, 1704, 890, ATC_S, Three, "STBY", "AUTO", "ON"),
        new Dial("ATC_SYS", Sim.AtcSysVar, "SYS", 30, 1835, 930, ATC_S, Two, "1", "2"),
        new Dial("ATC_ALT", Sim.AtcAltVar, "ALT RPTG", 30, 1835, 865, ATC_S, Two, "OFF", "ON"),
        new Dial("TCAS_TFC", Sim.TcasTfcVar, "", 0, 1704, 1040, TCAS_S, Pedestal.TfcAngles, Pedestal.TfcLabels),
        new Dial("TCAS_MODE", Sim.TcasModeVar, "", 0, 1839, 1040, TCAS_S, Three, "STBY", "TA", "TA/RA"),
    };

    static readonly Color Amber = Color.FromArgb(0xFF, 0xB0, 0x20), Bad = Color.FromArgb(0xFF, 0x30, 0x30), Cyan = Color.FromArgb(0x20, 0xCE, 0xFF),
        Green = Color.FromArgb(0x3A, 0xE8, 0x54), DarkGreen = Color.FromArgb(0x24, 0x30, 0x24), Off = Color.FromArgb(226, 232, 238), Lit = Color.FromArgb(255, 226, 170),
        Held = Color.FromArgb(90, 255, 255, 255);

    // ---------------------------------------------------------------- what is under a point
    public enum Kind { None, Ped, Switch, Key, Dial, Ident }
    public struct Hit
    {
        public Kind Kind;
        public int I;                    // the light switch, key or dial
        public Pedestal.Ctl Ctl;         // Ped: which of the A320 panel's controls
        public Hit(Kind kind, int i) { Kind = kind; I = i; Ctl = Pedestal.Ctl.None; }
        public Hit(Pedestal.Ctl c) { Kind = c == Pedestal.Ctl.None ? Kind.None : Kind.Ped; I = 0; Ctl = c; }
        public bool Same(Hit o) { return o.Kind == Kind && o.I == I && o.Ctl == Ctl; }
    }

    static bool In(PointF p, float x, float y, float w, float h) { return p.X >= x && p.X <= x + w && p.Y >= y && p.Y <= y + h; }
    static double Num(Dictionary<string, object> v, string key)
    {
        object o;
        if (v == null || !v.TryGetValue(key, out o) || !(o is double)) return 0;
        return double.IsNaN((double)o) ? 0 : (double)o;
    }
    static double Brake(Dictionary<string, object> v) { return Pedestal.Clamp(Num(v, "SPLR_HANDLE"), 0, 1); }
    // the levers' y; armed, the speed brake stands a little above RET
    static float BrakeY(double h, bool armed) { return (float)(SLOT_Y + h * SLOT_LEN - (armed && h < 0.05 ? 8 : 0)); }
    static float FlapsY(double at) { return (float)(SLOT_Y + Pedestal.Clamp(Math.Round(at), 0, 4) * SLOT_LEN / 4); }

    public static Hit At(PointF p, Dictionary<string, object> v)
    {
        if (p.X < DISP) return new Hit();
        for (int i = 0; i < Lights.Length; i++)
            if (p.X >= Lights[i].Left && p.X < Lights[i].Right && Math.Abs(p.Y - SW_Y) <= 36) return new Hit(Kind.Switch, i);
        for (int i = 0; i < Keys.Length; i++)
        {
            float up = Keys[i].Id == "EMER_CANC" && CoverOpen ? 17 : 0;
            if (In(p, Keys[i].X - KEY_W / 2 - 1.5f, Keys[i].Y - KEY_H / 2 - 1.5f - up, KEY_W + 3, KEY_H + 3 + up)) return new Hit(Kind.Key, i);
        }
        for (int i = 0; i < Dials.Length; i++) if (NameAt(Dials[i], p) > -2) return new Hit(Kind.Dial, i);
        if (In(p, ID_X - ID_R - 4, ID_Y - ID_R - 3, 82, 2 * ID_R + 6)) return new Hit(Kind.Ident, 0);
        return new Hit(PedAt(p, v));
    }

    static Pedestal.Ctl PedAt(PointF p, Dictionary<string, object> v)
    {
        int kind = (int)Math.Round(Num(v, "RMP_KIND"));
        if (In(p, RW_X, RW_ACT, RW_W, RW_H)) return kind == 0 ? Pedestal.Ctl.ComAct : Pedestal.Ctl.None;
        if (In(p, RW_X, RW_STBY, RW_W, RW_H)) return kind != 3 ? Pedestal.Ctl.ComStby : Pedestal.Ctl.None;
        if (In(p, SWAP_X - 21, SWAP_Y - 15, 42, 30)) return Pedestal.Ctl.ComSwap;
        for (int i = 0; i < 3; i++) if (In(p, VHF_X + i * VHF_DX - VHF_W / 2 - 1, VHF_Y - 16, VHF_W + 2, 32)) return Pedestal.Ctl.RmpVhf1 + i;
        if (In(p, 1620, ROW2, 292, 248)) return Pedestal.HitTest(2, Gear.Back(p), v);
        if (In(p, XP_X - 3, XP_Y - 3, XP_W + 6, XP_H + 6)) return Pedestal.Ctl.Xpdr;
        if (In(p, COL2, ROW3, COL2_W, ROW4 - 8 - ROW3))
        {
            PointF q = Thrust.Back(p);
            if (In(q, 10, Shape.TrimTop, 102, Shape.TrimBot - Shape.TrimTop)) return Pedestal.Ctl.TrimL;
            q.X -= Shape.LeversDx;
            if (Math.Abs(q.X - 214) <= 60 && Math.Abs(q.Y - Shape.Y(Num(v, "TLA_1"))) <= 24) return Pedestal.Ctl.Thrust1;
            if (Math.Abs(q.X - 426) <= 60 && Math.Abs(q.Y - Shape.Y(Num(v, "TLA_2"))) <= 24) return Pedestal.Ctl.Thrust2;
            if (In(q, 280, SYNC_Y - 4, 80, 32)) return Pedestal.Ctl.SyncLamp;
            if (In(q, 280, ATHR_Y - 4, 80, 32)) return Pedestal.Ctl.AthrLamp;
            return Pedestal.Ctl.None;
        }
        if (In(p, ENG_X, ROW4, ENG_W, ENG_LINE - ROW4))
        {
            if (Math.Abs(p.X - ENG1_X) <= LAMP_W / 2 + 4 && In(p, p.X, ENG_Y - 4, 0, LAMP_H + 8)) return Pedestal.Ctl.Master1;
            if (Math.Abs(p.X - ENG2_X) <= LAMP_W / 2 + 4 && In(p, p.X, ENG_Y - 4, 0, LAMP_H + 8)) return Pedestal.Ctl.Master2;
            return Pedestal.Dist(p, Mode.X, Mode.Y) <= 41 ? Pedestal.Ctl.ModeKnob : Pedestal.Ctl.None;
        }
        if (In(p, ENG_X, ENG_LINE, ENG_W, 1072 - ENG_LINE))
        {
            if (In(p, RUD_X - 3, RUD_Y - 3, RUD_W + 6, RUD_H + 6)) return Pedestal.Ctl.RudderTrim;
            // the knob, and NOSE L and NOSE R beside it
            return Math.Abs(p.X - Rud.X) <= 62 && Math.Abs(p.Y - Rud.Y - 6) <= 42 ? Pedestal.Ctl.RudKnob : Pedestal.Ctl.None;
        }
        if (In(p, PARK_X, ROW4, PARK_W, 1072 - ROW4)) return Pedestal.Dist(Park.Back(p), 72, 760) <= 66 ? Pedestal.Ctl.ParkBrake : Pedestal.Ctl.None;
        double h = Brake(v);
        bool armed = Num(v, "SPLR_ARMED") > 0.5;
        if (Math.Abs(p.X - SB_X) <= 43 && Math.Abs(p.Y - BrakeY(h, armed)) <= 20) return Pedestal.Ctl.SpeedBrake;
        if (h < 0.05 && In(p, ARM_X - 3, ARM_Y - 3, ARM_W + 6, ARM_H + 6)) return Pedestal.Ctl.SbArmed;    // the ARMED light, with the lever at RET
        if (Math.Abs(p.X - FL_X) <= 43 && Math.Abs(p.Y - FlapsY(Num(v, "FLAPS_HANDLE"))) <= 20) return Pedestal.Ctl.Flaps;
        return Pedestal.Ctl.None;
    }

    // p in the units Pedestal works control c in
    static PointF ToPed(Pedestal.Ctl c, PointF p)
    {
        switch (c)
        {
            case Pedestal.Ctl.Thrust1: case Pedestal.Ctl.Thrust2: { PointF q = Thrust.Back(p); return new PointF(q.X, Shape.ToA320(q.Y)); }
            case Pedestal.Ctl.TrimL: return Thrust.Back(p);
            case Pedestal.Ctl.ModeKnob: return Mode.Back(p);
            case Pedestal.Ctl.RudderTrim: case Pedestal.Ctl.RudKnob: return Rud.Back(p);
            case Pedestal.Ctl.ParkBrake: return Park.Back(p);
            case Pedestal.Ctl.SpeedBrake: return new PointF(PedSbX + p.X - SB_X, PedSlotY + (p.Y - SLOT_Y) * PedLen / SLOT_LEN);
            case Pedestal.Ctl.Flaps: return new PointF(PedFlX + p.X - FL_X, PedSlotY + (p.Y - SLOT_Y) * PedLen / SLOT_LEN);
            case Pedestal.Ctl.ComStby: return new PointF(A320Art.RAD_STBY_X + p.X - RW_X - RW_W / 2, p.Y);     // the wheel: MHz left of the middle
            default: return Gear.Back(p);     // the gear panel's; the push buttons do not look at it
        }
    }

    public static Cursor CursorAt(PointF p, Dictionary<string, object> v)
    {
        Hit h = At(p, v);
        switch (h.Kind)
        {
            case Kind.None: return Cursors.Default;
            case Kind.Ped: return Pedestal.CursorOf(h.Ctl) ?? Cursors.Default;
            case Kind.Switch: return Cursors.SizeNS;
            case Kind.Dial: return Cursors.SizeWE;
            default: return Cursors.Hand;
        }
    }

    // ---------------------------------------------------------------- the controls under the mouse
    static Hit down;
    static Dictionary<string, object> downValues;
    static float grabX;
    static int startPos, cmdPos;
    public static bool Busy { get { return down.Kind != Kind.None; } }

    // left button down at p: true when it took a control
    public static bool Begin(PointF p, Dictionary<string, object> v, int clicks)
    {
        Hit h = At(p, v);
        Sim.AppTrace("down v2 at " + p.X.ToString("0", CultureInfo.InvariantCulture) + "," + p.Y.ToString("0", CultureInfo.InvariantCulture) + ": " +
            (h.Kind == Kind.Ped ? h.Ctl.ToString() : h.Kind == Kind.Switch ? Lights[h.I].Title : h.Kind == Kind.Key ? Keys[h.I].Id : h.Kind == Kind.Dial ? Dials[h.I].Value : h.Kind.ToString()));
        if (h.Kind == Kind.None) return false;
        if (h.Kind == Kind.Key && !PressKey(h.I, p)) return false;
        down = h;
        downValues = v;
        wheelDial = -1;
        if (h.Kind == Kind.Ped) Pedestal.Begin(h.Ctl, ToPed(h.Ctl, p), v, clicks);
        else if (h.Kind == Kind.Switch) Overhead.Grab(Lights[h.I].I, Lights[h.I].Also, Lights[h.I].Place.Back(p).Y, v);
        else if (h.Kind == Kind.Dial)
        {
            // on a position's name it goes there at once; then dragged sideways
            grabX = p.X;
            cmdPos = Shown(h.I, Num(v, Dials[h.I].Value));
            int at = NameAt(Dials[h.I], p);
            if (at >= 0) Turn(h.I, at);
            startPos = cmdPos;
        }
        return true;
    }

    public static void Drag(PointF p)
    {
        if (down.Kind == Kind.Ped) Pedestal.DragControl(ToPed(down.Ctl, p));
        else if (down.Kind == Kind.Switch) Overhead.DragControl(Lights[down.I].Place.Back(p));
        else if (down.Kind == Kind.Dial)
        {
            Dial d = Dials[down.I];
            Turn(down.I, startPos + (int)Math.Round((p.X - grabX) / (d.Angles == null ? 20 : 30)));
        }
    }

    // let go at p, or lost (released false)
    public static void End(PointF p, bool released)
    {
        Hit h = down;
        if (h.Kind == Kind.None) return;
        down = new Hit();
        bool over = released && At(p, downValues).Same(h);
        if (h.Kind == Kind.Ped) Pedestal.Release(released, over);
        else if (h.Kind == Kind.Switch) Overhead.EndControl();
        else if (h.Kind == Kind.Key) { coverAt = Environment.TickCount; Sim.AppEcp(Keys[h.I].Id, false); }
        else if (h.Kind == Kind.Ident && over) Sim.AppSend("XPNDR_IDENT_ON", 0);     // as the cockpit's key sends it
    }

    static int wheelDial = -1, wheelAcc, wheelMoved;
    public static void Wheel(PointF p, int delta, Dictionary<string, object> v)
    {
        if (Busy) return;
        // a lever takes it over its whole slot
        PointF q = Thrust.Back(p);
        q.X -= Shape.LeversDx;
        Pedestal.Ctl c = Pedestal.Ctl.None;
        if (In(q, 154, 36, 120, Shape.Bottom - 36)) c = Pedestal.Ctl.Thrust1;
        else if (In(q, 366, 36, 120, Shape.Bottom - 36)) c = Pedestal.Ctl.Thrust2;
        else if (In(p, COL1, SLOT_Y - 28, COL1_W, SLOT_LEN + 46)) c = Pedestal.Ctl.SpeedBrake;
        else if (In(p, COL3, SLOT_Y - 28, COL3_W, SLOT_LEN + 46)) c = Pedestal.Ctl.Flaps;
        Hit h = c != Pedestal.Ctl.None ? new Hit(c) : At(p, v);
        if (h.Kind == Kind.Switch) Overhead.Step(Lights[h.I].I, Lights[h.I].Also, delta > 0, v);
        else if (h.Kind == Kind.Dial)
        {
            // up: to the right, a position a notch and no more than one in 150 ms
            int now = Environment.TickCount;
            if (h.I != wheelDial || (long)wheelAcc * delta < 0) wheelAcc = 0;
            if (h.I != wheelDial) { wheelDial = h.I; wheelMoved = unchecked(now - 1000); }
            wheelAcc += delta;
            int d = Math.Sign(wheelAcc / 120);
            wheelAcc %= 120;
            if (d == 0 || unchecked(now - wheelMoved) < 150) return;
            cmdPos = Shown(h.I, Num(v, Dials[h.I].Value));
            if (Turn(h.I, cmdPos + d)) wheelMoved = now;
        }
        else if (h.Kind == Kind.Ped)
        {
            c = h.Ctl == Pedestal.Ctl.RudderTrim ? Pedestal.Ctl.RudKnob : h.Ctl;
            switch (c)
            {
                case Pedestal.Ctl.Thrust1: case Pedestal.Ctl.Thrust2: case Pedestal.Ctl.SpeedBrake: case Pedestal.Ctl.Flaps:
                case Pedestal.Ctl.ModeKnob: case Pedestal.Ctl.TrimL: case Pedestal.Ctl.RudKnob: case Pedestal.Ctl.ComStby:
                    Pedestal.WheelOn(c, ToPed(c, p), delta, v); break;
            }
        }
    }

    // ---- selectors
    // the position whose name is at p; -1 on the knob itself, -2 away from the selector
    static int NameAt(Dial d, PointF p)
    {
        float dx = (p.X - d.X) / d.S, dy = (p.Y - d.Y) / d.S;
        if (d.Angles == null)
        {
            if (Math.Abs(dy) > 15 || dx < -52 || dx > 56) return -2;
            return d.Names.Length == 2 ? dx < 0 ? 0 : 1 : dx < -9 ? 0 : dx > 9 ? 2 : 1;
        }
        float r = Pedestal.Dist(p, d.X, d.Y) / d.S;
        if (r < KNOB_R + 2) return -1;
        double a = Math.Atan2(dx, -dy) * 180 / Math.PI;
        int best = 0;
        for (int i = 1; i < d.Angles.Length; i++) if (Math.Abs(a - d.Angles[i]) < Math.Abs(a - d.Angles[best])) best = i;
        // as far as its name reaches: beside the knob by its length, above it by its height
        float reach = KNOB_R + (Math.Abs(d.Angles[best]) >= 60 ? 12 + 7 * d.Names[best].Length : 24);
        return Math.Abs(a - d.Angles[best]) <= 30 && r <= reach ? best : -2;
    }

    // the position shown: the sim's, or for up to 1.5 s after a move the one asked for (the sim takes a frame or two)
    static readonly int[] asked = new int[Dials.Length], askedAt = new int[Dials.Length];      // asked: the position + 1, 0 for none
    static int Shown(int i, double sim)
    {
        int at = (int)Pedestal.Clamp(Math.Round(sim), 0, Dials[i].Names.Length - 1);
        if (asked[i] > 0 && (at == asked[i] - 1 || unchecked(Environment.TickCount - askedAt[i]) > 1500)) asked[i] = 0;
        return asked[i] > 0 ? asked[i] - 1 : at;
    }
    static bool Turn(int i, int to)
    {
        to = Math.Max(0, Math.Min(Dials[i].Names.Length - 1, to));
        if (to == cmdPos) return false;
        cmdPos = to;
        asked[i] = to + 1;
        askedAt[i] = Environment.TickCount;
        Sim.AppSend(Dials[i].Var, to);
        return true;
    }

    // ---- ECAM keys; EMER CANC's guard as on the strip (Overhead): lifted by a click, put down by a click on it or 5 s
    // after it was last used
    static bool CoverOpen;
    static int coverAt;
    // a key clicked: true when it is held down, false for the guard
    static bool PressKey(int i, PointF p)
    {
        coverAt = Environment.TickCount;
        if (Keys[i].Id == "EMER_CANC" && (!CoverOpen || p.Y < Keys[i].Y - KEY_H / 2))
        {
            CoverOpen = !CoverOpen;
            Sim.AppTrace("EMER CANC guard " + (CoverOpen ? "lifted" : "put down"));
            return false;
        }
        Sim.AppEcp(Keys[i].Id, true);
        return true;
    }

    // something drawn waits on a timeout: repainted each frame until it is over
    public static bool Waiting { get { return CoverOpen || Pedestal.Waiting || Overhead.Waiting || Array.Exists(asked, a => a > 0); } }

    // ---------------------------------------------------------------- drawing: what moves or lights; the rest is v2_base
    public static void Draw(Graphics g, Art art, float k, float ox, float oy, Dictionary<string, object> v, HashSet<string> reads)
    {
        Func<Place, float, Painter> sub = delegate (Place a, float x0)
        {
            Painter q = new Painter(g, art, k * a.S, ox + a.X * k - (a.PX + x0) * k * a.S, oy + a.Y * k - a.PY * k * a.S, v);
            q.Reads = reads;
            return q;
        };
        const float PED = PanelForm.PED_X;      // Pedestal draws the column there
        Painter p = new Painter(g, art, k, ox, oy, v);
        p.Reads = reads;
        foreach (Light a in Lights) Overhead.DrawLever(sub(a.Place, 0), a.I);

        // RMP 1
        Window(p, 1, p.S("RMP_ACT_TEXT"), RW_X, RW_ACT, RW_W, RW_H, 33);
        Window(p, 2, p.S("RMP_STBY_TEXT"), RW_X, RW_STBY, RW_W, RW_H, 33);
        p.N("RMP_KIND");                         // what a click on a window does
        int mode = (int)Math.Round(p.N("RMP_MODE"));
        for (int i = 0; i < 3; i++)
        {
            float x = VHF_X + i * VHF_DX;
            if (mode == i + 1) p.Img("rmp_led", x - 7, VHF_Y - 26.5f, 14, 9);
            if (Pedestal.Active == Pedestal.Ctl.RmpVhf1 + i) p.Img("v2_vhf" + (i + 1) + "_dn", x - VHF_W / 2, VHF_Y - 15, VHF_W, 30);
        }
        if (Pedestal.Active == Pedestal.Ctl.ComSwap) p.Img("rmp_xfer_dn", SWAP_X - 24 * SWAP_S, SWAP_Y - 16 * SWAP_S, 48 * SWAP_S, 32 * SWAP_S);

        // ECAM
        if (CoverOpen && down.Kind != Kind.Key && unchecked(Environment.TickCount - coverAt) > 5000) CoverOpen = false;
        float ks = KEY_W / Overhead.KEY_W;
        for (int i = 0; i < Keys.Length; i++)
        {
            Overhead.Key key = Keys[i];
            bool dn = down.Kind == Kind.Key && down.I == i;
            float x = key.X - KEY_W / 2, y = key.Y - KEY_H / 2;
            p.Img(Overhead.KeyImage(key, dn), x, y, KEY_W, KEY_H);
            if (key.Light != null && p.N("ECP_" + key.Light) > 0)
                for (int b = 0; b < 3; b++)
                    p.Rect(key.X - Overhead.BAR_W * ks / 2, y + (Overhead.BAR_Y + b * Overhead.BAR_GAP + (dn ? 1 : 0)) * ks, Overhead.BAR_W * ks, Overhead.BAR_T * ks, Lit);
            if (key.Id != "EMER_CANC") continue;
            if (CoverOpen) p.Img("ecp_cover_up", x - 2.5f, y - 16, KEY_W + 5, 15);
            else p.Img("ecp_cover", x - 2.5f, y - 2.5f, KEY_W + 5, KEY_H + 5);
        }
        Pedestal.GearPanel(sub(Gear, PED));

        // thrust levers, their lamps, pitch trim
        Painter t = sub(Thrust, PED);
        Pedestal.Trim(t, Shape);
        Pedestal.Levers(t, Shape);
        t = sub(Thrust, PED - Shape.LeversDx);      // the lamps go with the levers
        Pedestal.Lamp(t, SYNC_Y, "1+2", Pedestal.SyncOn);
        Pedestal.Lamp(t, ATHR_Y, "A/THR", t.N("ATHR_STATUS") > 0.5);

        // speed brake with its ARMED light, flaps
        bool armed = p.B("SPLR_ARMED");
        for (int i = 0; i < 5; i++) p.Text("ARMED"[i].ToString(), ARM_X, ARM_Y + 5 + i * 34, ARM_W, 30, 24, armed ? Green : DarkGreen, 1);
        if (Pedestal.Active == Pedestal.Ctl.SbArmed) p.Frame(ARM_X + 1, ARM_Y + 1, ARM_W - 2, ARM_H - 2, 3, Held, 2, false);
        p.Img("sb_handle", SB_X - 42, BrakeY(Pedestal.Clamp(p.N("SPLR_HANDLE"), 0, 1), armed) - 18, 84, 36);
        p.Img("flap_handle", FL_X - 42, FlapsY(p.N("FLAPS_HANDLE")) - 18, 84, 36);

        // ENG 1, ENG MODE, ENG 2; rudder trim; parking brake
        for (int e = 1; e <= 2; e++)
        {
            bool on = p.B("ENG_MASTER_" + e);
            p.Text(on ? "ON" : "OFF", (e == 1 ? ENG1_X : ENG2_X) - LAMP_W / 2, ENG_Y, LAMP_W, LAMP_H, 19, on ? Green : Off, 1);
        }
        Pedestal.ModeKnob(sub(Mode, PED));
        p.Text(p.S("RUD_TRIM_TEXT"), RUD_X, RUD_Y, RUD_W, RUD_H, 27, Amber, 1);
        Pedestal.RudKnob(sub(Rud, PED));
        Pedestal.ParkBrake(sub(Park, PED));

        // transponder, IDENT, selectors
        Window(p, 3, p.S("XPDR_TEXT"), XP_X, XP_Y, XP_W, XP_H, 27);
        if (down.Kind == Kind.Ident) p.Frame(ID_X - ID_R, ID_Y - ID_R, 2 * ID_R, 2 * ID_R, ID_R, Cyan, 2, false);
        for (int i = 0; i < Dials.Length; i++)
        {
            Dial d = Dials[i];
            int at = Shown(i, p.N(d.Value));
            float r = KNOB_R * d.S, bw = 35 * d.S, bh = 58 * d.S;
            if (d.Angles != null) p.ImgRot("tcas_knob", d.X - r, d.Y - r, 2 * r, 2 * r, d.Angles[at]);
            else if (at > 0 && at < d.Names.Length - 1) p.Img("ovhd_ball_1", d.X - bw / 2, d.Y - bh / 2, bw, bh);
            else p.ImgRot("ovhd_ball_0", d.X - bw / 2, d.Y - bh / 2, bw, bh, at == 0 ? -90 : 90);
        }
    }

    // a window a number is typed into (Pedestal's field 1 ACTIVE, 2 STBY, 3 XPDR): its value, or while typed the digits so far
    static void Window(Painter p, int field, string value, float x, float y, float w, float h, float size)
    {
        string typed = Pedestal.ComEntryText(field);
        p.Text(typed ?? value, x, y, w, h, size, typed != null && Pedestal.ComBad ? Bad : Amber, 1);
        if (typed != null) p.Frame(x - 3, y - 3, w + 6, h + 6, 5, Cyan, 2, false);
    }
}

// The A320v2's artwork that does not move: v2_base, the right part of the window (from A320v2.DISP on), and its VHF keys
// held down. The ECAM keys it adds are drawn as the strip's.
static partial class A320Art
{
    static void V2All()
    {
        foreach (Overhead.Key k in A320v2.Keys) if (!images.ContainsKey(Overhead.KeyImage(k, false))) { EcpKey(k, false); EcpKey(k, true); }
        for (int i = 1; i <= 3; i++)
        {
            Bitmap b = Bmp(A320v2.VHF_W, RMP_KH); Graphics g = Gfx(b);
            RmpKey(g, "VHF " + i, A320v2.VHF_W / 2, RMP_KH / 2, A320v2.VHF_W, true);
            Save(g, b, "v2_vhf" + i + "_dn");
        }
        V2Base();
    }

    // what draw draws in a place's own units, put where the A320v2 has it
    static void PutAt(Graphics g, A320v2.Place a, Action draw)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(a.X, a.Y);
        g.ScaleTransform(a.S, a.S);
        g.TranslateTransform(-a.PX, -a.PY);
        draw();
        g.Restore(st);
    }

    static void V2Base()
    {
        Bitmap b = Bmp(A320v2.W - A320v2.DISP, A320v2.H); Graphics g = Gfx(b);
        g.TranslateTransform(-A320v2.DISP, 0);
        using (SolidBrush s = Br(Overhead.Back)) g.FillRectangle(s, A320v2.DISP, 0, A320v2.W - A320v2.DISP, A320v2.H);

        // lights
        PanelPlate(g, 1088, 8, 632, 122, Panel);
        PanelPlate(g, 1728, 8, 184, 122, Panel);
        Text(g, "EXT LT", 1100, 21, 14, Engrave, 0);
        Text(g, "INT LT", 1740, 21, 14, Engrave, 0);
        foreach (A320v2.Light a in A320v2.Lights)
        {
            // the title closer to the lever than the strip has it, to be larger
            Overhead.Sw s = Overhead.Switches[a.I];
            string[] title = a.Title.Split('|');
            for (int i = 0; i < title.Length; i++)
                Text(g, title[i], a.Cx, A320v2.SW_Y + (-46 - 14 * (title.Length - 1 - i)) * A320v2.SW_S, OvhdTitle * A320v2.SW_S, Engrave, 1);
            PutAt(g, a.Place, delegate { SwitchSeat(g, s, false); });
        }

        // RMP 1 | ECAM | landing gear
        float t = A320v2.ROW2, h = 248;
        PanelPlate(g, 1088, t, 186, h, Panel);
        Text(g, "ACTIVE", 1181, t + 16, 14, Engrave, 1);
        Text(g, "STBY", 1136, t + 99, 14, Engrave, 1);
        Lcd(g, A320v2.RW_X, A320v2.RW_ACT, A320v2.RW_W, A320v2.RW_H);
        Lcd(g, A320v2.RW_X, A320v2.RW_STBY, A320v2.RW_W, A320v2.RW_H);
        PutAt(g, new A320v2.Place(0, 0, A320v2.SWAP_X, A320v2.SWAP_Y, A320v2.SWAP_S), delegate { RmpTransfer(g, 0, 0, false); });
        for (int i = 0; i < 3; i++)
        {
            float x = A320v2.VHF_X + i * A320v2.VHF_DX;
            RmpKey(g, "VHF " + (i + 1), x, A320v2.VHF_Y, A320v2.VHF_W, false);
            RmpLed(g, Color.FromArgb(255, 62, 66, 74), x, A320v2.VHF_Y - 22);
        }
        PanelPlate(g, 1282, t, 330, h, Panel);
        Text(g, "ECAM", 1447, t + 17, 16, Engrave, 1);
        foreach (Overhead.Key k in A320v2.Keys)
            if (k.Id == "CLR" || k.Id == "STS")       // a rim round them, as on the panel
                using (GraphicsPath p = Rounded(k.X - 26.5f, k.Y - 25, 53, 50, 6)) using (Pen e = P(Color.FromArgb(255, 150, 156, 166), 1.5f)) g.DrawPath(e, p);
        PanelPlate(g, 1620, t, 292, h, Panel);
        PutAt(g, A320v2.Gear, delegate { GearBase(g); });

        // speed brake | thrust levers | flaps
        t = A320v2.ROW3; h = A320v2.SIDE - 8 - t;
        float c1 = A320v2.COL1 + A320v2.COL1_W / 2, c3 = A320v2.COL3 + A320v2.COL3_W / 2;
        PanelPlate(g, A320v2.COL1, t, A320v2.COL1_W, h, Panel);
        PanelPlate(g, A320v2.COL2, t, A320v2.COL2_W, A320v2.ROW4 - 8 - t, Panel);
        PanelPlate(g, A320v2.COL3, t, A320v2.COL3_W, h, Panel);
        PutAt(g, A320v2.Thrust, delegate { ThrustBase(g, A320v2.Shape); });
        Text(g, "SPD BRK", c1, t + 34, 21, Engrave, 1);
        Text(g, "FLAPS", c3, t + 34, 21, Engrave, 1);
        float sx = A320v2.SB_X, fx = A320v2.FL_X, y0 = A320v2.SLOT_Y, len = A320v2.SLOT_LEN;
        Lcd(g, A320v2.ARM_X, A320v2.ARM_Y, A320v2.ARM_W, A320v2.ARM_H);
        SlotRect(g, sx, y0 - 14, y0 + len + 12, 30);
        SlotRect(g, fx, y0 - 14, y0 + len + 12, 30);
        string[] sl = { "RET", "", "1/2", "", "FULL" }, fl = { "0", "1", "2", "3", "FULL" };
        for (int i = 0; i < 5; i++)
        {
            float y = y0 + len * i / 4;
            Line(g, Engrave, 2, sx + 20, y, sx + 39, y);        // the names clear of the handles
            if (sl[i] != "") Text(g, sl[i], sx + (i == 0 ? 39 : 45), y - (i == 0 ? 30 : 0), 16, Engrave, 0);
            Line(g, Engrave, 2, fx - 41, y, fx - 21, y);
            Text(g, fl[i], fx - 52, y, i == 4 ? 17 : 22, Engrave, 2);
        }

        // weather radar | parking brake | ENG and rudder trim
        t = A320v2.ROW4; h = 1072 - t;
        PanelPlate(g, A320v2.COL1, A320v2.SIDE, A320v2.COL1_W, 1072 - A320v2.SIDE, Panel);
        PanelPlate(g, A320v2.PARK_X, t, A320v2.PARK_W, h, Panel);
        Text(g, "PARKING BRK", A320v2.PARK_X + A320v2.PARK_W / 2, t + 22, 16, Engrave, 1);
        PutAt(g, A320v2.Park, delegate { ParkDial(g); });
        PanelPlate(g, A320v2.ENG_X, t, A320v2.ENG_W, h, Panel);
        foreach (int e in new[] { 1, 2 })
        {
            float x = e == 1 ? A320v2.ENG1_X : A320v2.ENG2_X;
            Text(g, "ENG " + e, x, A320v2.ENG_Y - 13, 15, Engrave, 1);
            Lcd(g, x - A320v2.LAMP_W / 2, A320v2.ENG_Y, A320v2.LAMP_W, A320v2.LAMP_H);
        }
        float mx = A320v2.Mode.X, my = A320v2.Mode.Y;
        foreach (float a in new[] { -MODE_ANG, 0, MODE_ANG }) RadTick(g, Engrave, 2.2f, mx, my, a, 31, 39);
        Text(g, "NORM", mx, my - 49, 14, Engrave, 1);
        Text(g, "CRANK", mx - 32, my - 40, 14, Engrave, 2);
        Text(g, "IGN", mx + 32, my - 50, 13, Engrave, 0); Text(g, "START", mx + 32, my - 37, 13, Engrave, 0);
        Text(g, "ENG MODE", mx, my + 48, 14, Engrave, 1);
        Line(g, Engrave, 1.5f, A320v2.ENG_X + 12, A320v2.ENG_LINE, A320v2.ENG_X + A320v2.ENG_W - 12, A320v2.ENG_LINE);
        Text(g, "RUD TRIM", mx, A320v2.ENG_LINE + 16, 16, Engrave, 1);
        Lcd(g, A320v2.RUD_X, A320v2.RUD_Y, A320v2.RUD_W, A320v2.RUD_H);
        PutAt(g, A320v2.Rud, delegate { RudSeat(g); });
        foreach (int side in new[] { -1, 1 })
        {
            float x = A320v2.Rud.X + side * 41.5f;
            Text(g, "NOSE", x, A320v2.Rud.Y + 25, 13, Engrave, 1); Text(g, side < 0 ? "L" : "R", x, A320v2.Rud.Y + 39, 13, Engrave, 1);
        }

        // ATC and TCAS: a plate with an arm up under the flaps, where the code's window and IDENT are
        float r = A320v2.SIDE, x0 = A320v2.ATC_X, xa = A320v2.COL3, x1 = xa + A320v2.COL3_W, d = 20, cx = 1771;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddArc(xa, r, d, d, 180, 90); p.AddArc(x1 - d, r, d, d, 270, 90); p.AddArc(x1 - d, 1072 - d, d, d, 0, 90);
            p.AddArc(x0, 1072 - d, d, d, 90, 90); p.AddArc(x0, t, d, d, 180, 90); p.AddLine(xa, t, xa, t);
            p.CloseFigure();
            using (SolidBrush s = Br(Panel)) g.FillPath(s, p);
            using (Pen e = P(PanelEdge, 2)) g.DrawPath(e, p);
        }
        Text(g, "ATC", c3, r + 15, 15, Engrave, 1);
        Lcd(g, A320v2.XP_X, A320v2.XP_Y, A320v2.XP_W, A320v2.XP_H);
        Light(g, A320v2.ID_X, A320v2.ID_Y, A320v2.ID_R, Color.FromArgb(196, 192, 180));
        Text(g, "IDENT", A320v2.ID_X + 17, A320v2.ID_Y + 1, 14, Engrave, 0);
        Line(g, PanelEdge, 1.5f, x0 + 12, 977, x1 - 12, 977);
        Text(g, "ATC FAIL", A320v2.ID_X + 17, 964, 13, Engrave, 0);
        Light(g, A320v2.ID_X, 963, 7, Color.FromArgb(58, 44, 30));     // lights only in the cockpit's lamp test: always dark here
        Text(g, "TCAS", cx, 993, 15, Engrave, 1);
        foreach (A320v2.Dial q in A320v2.Dials) { A320v2.Dial s = q; PutAt(g, new A320v2.Place(s.X, s.Y, s.X, s.Y, s.S), delegate { DialBase(g, s); }); }
        Save(g, b, "v2_base");
    }

    static void Light(Graphics g, float x, float y, float r, Color c)
    {
        using (SolidBrush s = Br(c)) g.FillEllipse(s, x - r, y - r, 2 * r, 2 * r);
        using (Pen e = P(Color.FromArgb(255, 24, 26, 30), 2)) g.DrawEllipse(e, x - r, y - r, 2 * r, 2 * r);
    }

    // a selector's seat, title and names
    static void DialBase(Graphics g, A320v2.Dial d)
    {
        bool toggle = d.Angles == null;
        float r = toggle ? A320v2.TOGGLE_R : A320v2.KNOB_R;
        if (d.Title != "") Text(g, d.Title, d.X, d.Y + d.TitleDy, d.TitleDy < 0 ? 12 : 11, Engrave, 1);
        using (SolidBrush s = Br(toggle ? Color.FromArgb(255, 14, 16, 20) : Color.FromArgb(255, 24, 26, 30))) g.FillEllipse(s, d.X - r, d.Y - r, 2 * r, 2 * r);
        using (Pen e = P(PanelEdge, toggle ? 1.5f : 2)) g.DrawEllipse(e, d.X - r, d.Y - r, 2 * r, 2 * r);
        if (toggle)
        {
            // clear of the lever, whichever way it lies; a middle position's name under it
            Text(g, d.Names[0], d.X - 26, d.Y, 12, Engrave, 2);
            Text(g, d.Names[d.Names.Length - 1], d.X + 29, d.Y, 12, Engrave, 0);
            if (d.Names.Length == 3) Text(g, d.Names[1], d.X, d.Y + 17, 10, Engrave, 1);
            return;
        }
        for (int i = 0; i < d.Angles.Length; i++)
        {
            float a = d.Angles[i];
            bool side = Math.Abs(a) >= 60;
            RadTick(g, Engrave, 2, d.X, d.Y, a, r + 1, r + 6);
            PointF p = Pol(d.X, d.Y, a, side ? r + 8 : r + 15);
            Text(g, d.Names[i], p.X + (side || a == 0 ? 0 : a < 0 ? -6 : 6), p.Y, 12, Engrave, side ? (a < 0 ? 2 : 0) : 1);
        }
    }
}

// The A320v2's window, in logical units (1920 x 1080) scaled to the window with the aspect kept.
class A320v2Form : PanelWindow
{
    const string Keys_ = "a320v2.";      // its keys in MSFS_PAP.ini
    const float CELL = A320v2.DISP / 2;
    readonly Art art = new Art(true);
    float k = 1, ox, oy;                 // logical -> client pixels: x * k + ox
    Bitmap background;
    // the controls are drawn again only when a value they show has changed (reads: the ones read when last drawn from
    // drawnFrom), while the mouse or the keyboard is used (touched), or while something waits on a timeout
    Dictionary<string, object> drawnFrom;
    readonly HashSet<string> reads = new HashSet<string>();
    bool paintedConnected, touched;
    int lost;                            // frames with the button found up while a control is held

    public A320v2Form()
    {
        Text = PanelApp.Name + " - A320v2";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        BackColor = Color.Black;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(480, 300);
        popups = new Popups(this);
        TitleStrip strip = new TitleStrip(this);
        FormClosed += delegate { strip.Dispose(); };

        ContextMenuStrip menu = new ContextMenuStrip();
        fullItem = new ToolStripMenuItem("전체 화면 (F11)", null, delegate { SetFullScreen(!fullScreen); });
        menu.Items.Add(fullItem);
        menu.Items.Add(new ToolStripMenuItem("팝업창 모두 풀기", null, delegate { popups.ReleaseAll(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("기체 선택", null, delegate { BackToPicker(); }));
        menu.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Close(); }));
        ContextMenuStrip = menu;

        LoadSettings();
        Timer frame = new Timer();
        frame.Interval = 33;
        frame.Tick += delegate
        {
            // a release that never came (the rudder trim must not keep turning)
            if (A320v2.Busy && (MouseButtons & MouseButtons.Left) == 0 && ++lost > 10) Release(Point.Empty, false);
            Dictionary<string, object> v = Feed.Values;
            if (Feed.Connected != paintedConnected) Invalidate();
            else if (touched || A320v2.Waiting || !ReferenceEquals(v, drawnFrom) && PanelForm.Changed(reads, drawnFrom, v)) Redraw();
            else drawnFrom = v;          // what it shows holds for these values too
            touched = false;
        };
        frame.Start();
        // the window's place is saved a moment after it last changed, not only on closing
        Timer saveSoon = new Timer();
        saveSoon.Interval = 1000;
        saveSoon.Tick += delegate { saveSoon.Stop(); SaveSettings(); };
        Move += delegate { popups.Follow(); saveSoon.Stop(); saveSoon.Start(); };
        Resize += delegate
        {
            // maximized some other way (dragged to the top edge): full screen instead
            if (WindowState == FormWindowState.Maximized && !fullScreen && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { if (WindowState == FormWindowState.Maximized) SetFullScreen(true); });
            Relayout();
            popups.Follow();
            saveSoon.Stop(); saveSoon.Start();
        };
        Activated += delegate { popups.Raise(); };
        Deactivate += delegate { Release(Point.Empty, false); Pedestal.ComCancel(); touched = true; };
        FormClosing += delegate
        {
            Release(Point.Empty, false);
            Pedestal.ComCancel();
            SaveSettings();
            if (ToPicker) popups.HandOver();
            popups.ReleaseAll();
        };
        FormClosed += delegate { frame.Dispose(); saveSoon.Dispose(); };
        KeyPress += (s, e) => { if (Pedestal.ComEditing) { Pedestal.ComKey(e.KeyChar); e.Handled = true; } };
        KeyDown += (s, e) =>
        {
            if (Pedestal.ComEditing && (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter))
            {
                if (e.KeyCode == Keys.Enter) Pedestal.ComEnter(); else Pedestal.ComCancel();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape && A320v2.Busy) Release(Point.Empty, false);
            else if (e.KeyCode == Keys.F11) SetFullScreen(!fullScreen);
            else if (e.KeyCode == Keys.Escape && fullScreen) SetFullScreen(false);
        };
        Relayout();
    }

    // ---------------------------------------------------------------- layout
    protected override void Relayout()
    {
        Size c = ClientSize;
        if (c.Width < 1 || c.Height < 1) return;
        k = Math.Min(c.Width / A320v2.W, c.Height / A320v2.H);
        ox = (float)Math.Round((c.Width - A320v2.W * k) / 2);
        oy = (float)Math.Round((c.Height - A320v2.H * k) / 2);
        art.ClearScaled();
        if (background != null) { background.Dispose(); background = null; }
        Invalidate();
    }

    public override string Displays { get { return "A32NX"; } }      // the A320's: each takes the other's pop-outs
    public override bool SlotShown(int i) { return true; }
    public override int SlotFor(string title) { return PanelForm.DisplayOf(title); }
    // 2 logical px inside the dividing lines
    public override Rectangle SlotScreenRect(int i)
    {
        int col = i % 2, row = i / 2;
        int x0 = Px(ox + (col * CELL + 2 * col) * k), x1 = Px(ox + ((col + 1) * CELL - 2 * (1 - col)) * k);
        int y0 = Px(oy + (row * CELL + 2 * row) * k), y1 = Px(oy + ((row + 1) * CELL - 2 * (1 - row)) * k);
        return new Rectangle(PointToScreen(new Point(x0, y0)), new Size(x1 - x0, y1 - y0));
    }

    PointF Logical(Point c) { return new PointF((c.X - ox) / k, (c.Y - oy) / k); }

    void Redraw()
    {
        int x0 = Px(ox + A320v2.DISP * k), y0 = Px(oy);
        Invalidate(new Rectangle(x0, y0, Px(ox + A320v2.W * k) - x0, Px(oy + A320v2.H * k) - y0));
    }

    // ---------------------------------------------------------------- drawing
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (background == null) background = MakeBackground();
        g.DrawImageUnscaled(background, 0, 0);
        Dictionary<string, object> v = Feed.Values;
        paintedConnected = Feed.Connected;
        drawnFrom = v;
        reads.Clear();
        A320v2.Draw(g, art, k, ox, oy, v, reads);
        if (paintedConnected) return;
        Painter p = new Painter(g, art, k, ox, oy, v);
        float w = A320v2.W, my = A320v2.H / 2;
        p.Rect(0, 0, w, A320v2.H, Color.FromArgb(0xE6, 0, 0, 0));
        p.Img("idle_logo", (w - 200) / 2, my - 260, 200, 200);
        p.Text("WAITING FOR MSFS2020", 0, my - 40, w, 60, 42, Color.FromArgb(0xF5, 0xF5, 0xF5), 1);
        p.Text(PanelApp.Name + " - A320v2 (FlyByWire A32NX)", 0, my + 70, w, 40, 22, Color.FromArgb(0x20, 0xCE, 0xFF), 1);
    }

    Bitmap MakeBackground()
    {
        Bitmap b = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.Black);
            Painter p = new Painter(g, art, k, ox, oy, null);
            // the slots' names and a hint, hidden once the pop-outs sit on them
            Color dim = Color.FromArgb(0x3A, 0x40, 0x48), line = Color.FromArgb(0x5A, 0x62, 0x6E);
            string[] names = { "PFD", "ND", "E/WD", "SD" };
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 * CELL, y = i / 2 * CELL + CELL / 2;
                p.Text(names[i], x, y - 50, CELL, 70, 56, dim, 1);
                p.Text("팝업창을 여기로 끌어다 놓으세요", x, y + 22, CELL, 36, 22, dim, 1, "Malgun Gothic");
            }
            p.Rect(CELL - 1, 0, 2, A320v2.H, line);
            p.Rect(0, CELL - 1, A320v2.DISP, 2, line);
            p.Img("v2_base", A320v2.DISP, 0, A320v2.W - A320v2.DISP, A320v2.H, true);
        }
        return b;
    }

    // ---------------------------------------------------------------- the mouse
    protected override void InputSeen() { touched = true; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Pedestal.ComCancel();            // what is being typed is dropped by any click
        if (e.Button != MouseButtons.Left || A320v2.Busy || !Feed.Connected) return;
        if (!A320v2.Begin(Logical(e.Location), Feed.Values, e.Clicks)) return;
        lost = 0;
        Capture = true;
    }

    protected override void MouseMoved(Point c, bool leftDown)
    {
        if (A320v2.Busy)
        {
            if (!leftDown) { Release(c, false); return; }        // the release was missed
            lost = 0;
            A320v2.Drag(Logical(c));
            return;
        }
        Cursor want = Feed.Connected ? A320v2.CursorAt(Logical(c), Feed.Values) : Cursors.Default;
        if (Cursor != want) Cursor = want;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Release(e.Location, true);
    }

    void Release(Point c, bool released)
    {
        if (!A320v2.Busy) return;
        A320v2.End(Logical(c), released);
        Capture = false;
        touched = true;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Feed.Connected) A320v2.Wheel(Logical(e.Location), e.Delta, Feed.Values);
    }

    // ---------------------------------------------------------------- settings
    // until it has its own, the window opens where the A320's was
    void LoadSettings()
    {
        Rectangle b = new Rectangle(100, 100, 1440, 850);
        string at = Settings.Get(Keys_ + "bounds") ?? Settings.Get("bounds"), full = Settings.Get(Keys_ + "fullscreen") ?? Settings.Get("fullscreen");
        if (at != null)
        {
            string[] n = at.Split(',');
            int x, y, w, h;
            if (n.Length == 4 && int.TryParse(n[0], out x) && int.TryParse(n[1], out y) && int.TryParse(n[2], out w) && int.TryParse(n[3], out h))
            {
                Rectangle r = new Rectangle(x, y, w, h);
                if (OnScreen(r)) b = r;
            }
        }
        Bounds = b;
        normalBounds = b;
        if (full == "1") Load += delegate { SetFullScreen(true); };
    }

    void SaveSettings()
    {
        Rectangle b = fullScreen ? normalBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
        Settings.Set(Keys_ + "bounds", b.X + "," + b.Y + "," + b.Width + "," + b.Height, Keys_ + "fullscreen", fullScreen ? "1" : "0");
    }
}

// =========================================================================================== b747
// The panel of the Boeing 747-8 with the Working Title avionics: the Salty 747-8i, and the sim's own it is made from. The
// displays are on the left (2 x 2): PFD, ND, the upper EICAS, the lower EICAS. On the right the exterior lights
// in one row, under them the yoke's stabilizer trim switch and autopilot disengage button, the captain's radio and the landing gear and autobrake panel, then the levers, as on the 747's
// pedestal, and at the bottom the parking brake over the seat belts, the rudder trim's scale over the aileron trim and the
// rudder trim knob, and the TCAS panel:
//   lights          *_LIGHTS_SET / STROBES_SET with a light's index: a click changes a switch, or it is dragged up or down
//   landing gear    GEAR_UP / GEAR_DOWN, dragged; as in the cockpit not to UP on the ground
//   autobrake       SET_AUTOBRAKE_CONTROL 0 RTO, 1 OFF and DISARM, 2 .. 5 for 1 .. 4, 6 MAX AUTO: a click on a position's
//                   name, or the knob dragged left or right. The sim does not tell DISARM from OFF, so the panel keeps it
//   radio           VHF L, C and R are COM 1 .. 3: the VHF key shows the next (the panel's own choice, not the cockpit's
//                   display), the wheel tunes standby (COM_STBY_RADIO_SET_HZ, COM2 / COM3_STBY_RADIO_SET_HZ), the key at
//                   the left swaps it with active, MIC chooses the one to transmit on (PILOT_TRANSMITTER_SET 0 .. 2)
//   seat belts      L:WT_SEAT_BELTS_MODE 0 OFF, 1 AUTO, 2 ON: as the autobrake. The avionics only toggle the signs when what
//                   the mode asks for changes, so signs once out of step stay the wrong way round, by the cockpit's knob
//                   too. BeltTick puts them right: a mode there is not (3) counts as one change more. The cockpit's knob
//                   turns only by its input event, AIRLINER_Knob_Seatbelts, sent along with the mode.
//   stab trim       the yoke's switch by its input event, HANDLING_ElevatorTrim_1 (0 nose down, 1 let go, 2 nose up), every
//                   frame while held: it moves the trim itself, about half a degree a second. The value is the EICAS's
//   A/P disengage   AUTOPILOT_OFF, as the yoke's button; the avionics take it as cancelling the warning with the autopilot off
//   rudder trim     RUDDER_TRIM_SET_EX1 (this aircraft takes RUDDER_TRIM_SET as -1 .. 1: full travel), -16384 .. 16384 for 10 units NOSE LEFT .. 10 NOSE RIGHT: a tenth by a click on the knob's
//                   left or right half, and on while held; a click on the scale centres it
//                   The cockpit's knob is a switch that springs back, HANDLING_RudderTrim_1 (0 left, 1 let go, 2 right):
//                   turned along with the panel's, and sent every frame, as it lets itself go within 0.1 s otherwise. It trims
//                   too, slowly, so the panel's value is sent once more at the end.
//   aileron trim    the same with AILERON_TRIM_SET_EX1 and HANDLING_AileronsTrim_1: + is the right wing down. The cockpit has
//                   two switches for it, drawn here and turned together; a click on the value centres it
//   parking brake   PARKING_BRAKE_SET 1 / 0: a click changes it, or the handle is pulled down (set) or pushed up
//   TCAS            ABV, N, BLW and the transponder's mode by the cockpit's knobs, AIRLINER_Atc_airspace_selector_knob (0 .. 2)
//                   and AIRLINER_ATC_Mode (0 STBY, 1 XPNDR, 2 TA, 3 TA/RA, 4 ALT RPTG OFF), which set the variables the
//                   avionics read and the transponder: as the autobrake. A click on the squawk's window, four digits 0 .. 7
//                   and Enter set it (XPNDR_SET with the code as BCO16)
//   fuel control    FUELSYSTEM_VALVE_OPEN / CLOSE, valve 5 .. 8: a click only to RUN; to CUTOFF a double click or dragged
//                   down (a stray click must not stop an engine)
//   speed brake     SPOILERS_SET 0 .. 16384, the lever itself (L:WT_SPEEDBRAKE_LEVER_POS): DN, the armed range 410 .. 1230
//                   (ARM at its middle), and from there to UP. The avionics arm the spoilers by where the lever is, and
//                   move it themselves: to UP with reverse on the ground, to DN with thrust on the ground
//   thrust levers   THROTTLE1 .. 4_SET, 0 .. 16384 from IDLE to full. The 747 has no detents between them. While the 1-4
//                   lamp is lit (on at start, a click toggles it) any lever moves all four
//   reverse levers  one per lever, in front of its handle, pulled back towards it with the lever at IDLE: the same event, 0 .. -4096:
//                   the avionics end the lever's way there (THROTTLE LOWER LIMIT, -25 %). A click on one in reverse
//                   puts it back. A quadrant's buttons do it as well (ReverseButtons). In the
//                   air, or with the engine stopped, the avionics hold them at the interlock, a tenth of the way
//   flaps           FLAPS_INCR / FLAPS_DECR, one per notch: 0 1 5 10 20 25 30
//   mouse wheel     a lever 2 % a notch (5 when spun quickly), stopping at IDLE; out of reverse to IDLE, never into it; the
//                   speed brake DN, ARM and then a quarter a notch; the flaps, the lights, the gear lever and the
//                   autobrake, the seat belts, the parking brake and TCAS a position a notch, the trims 0.2 and the stabilizer trim a moment; not the fuel control; standby 1 MHz left of its point, a channel (25 kHz spun quickly) right of it
// The levers are drawn where the sim has them. While the autothrottle drives them the avionics take a lever's movement
// only as an override: it goes on moving them until it has been pushed far enough.
static class B747
{
    public const float W = 1920, H = 1080, DISP = 1080;             // the displays take the square on the left
    public static readonly string[] Displays = { "PFD", "ND", "EICAS", "LOWER EICAS" };
    public static readonly RectangleF Live = new RectangleF(DISP, 0, W - DISP, H);     // what changes with the sim's values
    static readonly RectangleF LightPlate = new RectangleF(1088, 8, 824, 142), YokePlate = new RectangleF(1088, 158, 124, 170), RadioPlate = new RectangleF(1220, 158, 336, 170),
        GearPlate = new RectangleF(1564, 158, 348, 170), Plate = new RectangleF(1088, 336, 824, 498),
        CabinPlate = new RectangleF(1088, 842, 200, 230), TrimPlate = new RectangleF(1296, 842, 330, 230), TcasPlate = new RectangleF(1634, 842, 278, 230);

    // the exterior lights, as on the overhead: OFF is up and ON down, and BEACON has LWR, OFF and BOTH. One switch works the
    // left and the right light where the cockpit has a switch for each. Vars: what tells that it is on (any of them)
    public sealed class Light
    {
        public readonly string Name, Event;
        public readonly string[] Vars;
        public readonly int[] Index;       // the lights it sets; 0 is all of the kind
        public readonly float X;
        public Light(string name, float x, string ev, int[] index, params string[] vars) { Name = name; X = x; Event = ev; Index = index; Vars = vars; }
        public bool Three { get { return Name == "BEACON"; } }
        public int Last { get { return Three ? 2 : 1; } }
        public int Pos
        {
            get
            {
                if (Three) return N(Vars[0]) < 0.5 ? 1 : N(Vars[1]) > 0.5 ? 2 : 0;
                foreach (string v in Vars) if (N(v) > 0.5) return 1;
                return 0;
            }
        }
        public void Set(int pos)
        {
            foreach (int i in Index) Sim.AppSend(Event + ":" + i, (Three ? pos == 2 || pos == 0 && i == 1 : pos == 1) ? 1 : 0);
        }
    }
    public static readonly Light[] Lights = {
        new Light("OUTBD", 1136, "LANDING_LIGHTS_SET", new[] { 1, 4 }, "LAND_1", "LAND_4"), new Light("INBD", 1224, "LANDING_LIGHTS_SET", new[] { 2, 3 }, "LAND_2", "LAND_3"),
        new Light("RWY|TURNOFF", 1316, "TAXI_LIGHTS_SET", new[] { 1, 2 }, "TAXI_1", "TAXI_2"), new Light("TAXI", 1404, "TAXI_LIGHTS_SET", new[] { 3 }, "TAXI_3"),
        new Light("BEACON", 1516, "BEACON_LIGHTS_SET", new[] { 1, 2 }, "BEACON_1", "BEACON_2"), new Light("NAV", 1606, "NAV_LIGHTS_SET", new[] { 0 }, "NAV"),
        new Light("STROBE", 1692, "STROBES_SET", new[] { 0 }, "STROBE"), new Light("WING", 1778, "WING_LIGHTS_SET", new[] { 0 }, "WING"),
        new Light("LOGO", 1864, "LOGO_LIGHTS_SET", new[] { 0 }, "LOGO") };
    const float LightY = 96, LightR = 23;

    // the thrust levers: centres, y of IDLE, the way up to full; a reverse lever stands REV_UP over the handle, and is pulled
    // back REV_LEN towards it
    const float LX1 = 1320, LDX = 118, IDLE_Y = 668, TRAVEL = 210, HW = 54, HH = 32, REV_UP = 96, REV_LEN = 46, REV_HW = 43, REV_HH = 19;
    public const double Interlock = 0.1, FullReverse = 4096;      // the event's value at full reverse: a quarter of the forward one
    static float X(int e) { return LX1 + (e - 1) * LDX; }
    public static float LeverY(int e) { return (float)(IDLE_Y - Math.Max(0, Lever(e)) * TRAVEL); }
    public static float ReverseY(int e) { return (float)(LeverY(e) - REV_UP + Math.Max(0, -Lever(e)) * REV_LEN); }
    public static double LeverAt(float y) { return Clamp((IDLE_Y - y) / TRAVEL); }
    public static double ReverseAt(float y) { return Clamp((y - IDLE_Y + REV_UP) / REV_LEN); }
    static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }

    // a lever: 0 IDLE .. 1 full, and 0 .. -1 its reverse lever's travel, which is a quarter of the forward one in the sim
    public static double Lever(int e) { double v = N("LEVER_" + e) / 100; return v >= 0 ? Math.Min(1, v) : Math.Max(-1, v * 4); }

    // speed brake (centre x, its names' x, y of DN, of the end of the armed range and of UP), flaps (centre x, y of each position)
    const float SBX = 1216, SBT = 1148, SB_Y0 = 412, SB_YA = 474, SB_Y1 = 760, FLX = 1812;
    public const double ArmFrom = 410, ArmAt = 820, ArmTo = 1230, Up = 16384;
    static readonly string[] FlapNames = { "0", "1", "5", "10", "20", "25", "30" };
    static readonly float[] FlapY = { 400, 444, 492, 548, 630, 713, 790 };
    public static readonly int LastFlap = FlapNames.Length - 1;
    public static double Brake { get { return Math.Max(0, Math.Min(Up, N("SPEEDBRAKE"))); } }
    static float YOf(double raw) { return (float)(raw <= ArmTo ? SB_Y0 + raw / ArmTo * (SB_YA - SB_Y0) : SB_YA + (raw - ArmTo) / (Up - ArmTo) * (SB_Y1 - SB_YA)); }
    public static float BrakeY { get { return YOf(Brake); } }
    public static double BrakeAt(float y) { return y <= SB_YA ? Math.Max(0, (y - SB_Y0) / (SB_YA - SB_Y0) * ArmTo) : Math.Min(Up, ArmTo + (y - SB_YA) / (SB_Y1 - SB_YA) * (Up - ArmTo)); }
    public static double Quarter(int i) { return ArmTo + i * (Up - ArmTo) / 4; }
    public static int Flaps { get { return (int)Math.Max(0, Math.Min(LastFlap, Math.Round(N("FLAPS")))); } }
    public static float FlapsY { get { return FlapY[Flaps]; } }
    public static int FlapsAt(float y)
    {
        int at = 0;
        for (int i = 1; i <= LastFlap; i++) if (Math.Abs(y - FlapY[i]) < Math.Abs(y - FlapY[at])) at = i;
        return at;
    }

    // the landing gear lever (centre x, y of UP and of DN); the autobrake knob, its positions clockwise, their names' places
    const float GX = 1600, GUP = 192, GDN = 294, AX = 1812, AY = 258, AR = 32;
    public static bool GearDown { get { return N("GEAR") > 0.5; } }
    public static float GearY { get { return GearDown ? GDN : GUP; } }
    public static bool GearAt(float y) { return y > (GUP + GDN) / 2; }
    static readonly string[] AutoNames = { "RTO", "OFF", "DISARM", "1", "2", "3", "4", "MAX|AUTO" };
    static readonly float[] AutoAngle = { -138, -98, -62, -34, -11, 12, 36, 84 };
    static readonly PointF[] AutoAt = { new PointF(1760, 310), new PointF(1735, 268), new PointF(1730, 225), new PointF(1774, 201),
        new PointF(1799, 191), new PointF(1826, 191), new PointF(1853, 204), new PointF(1884, 251) };
    public static bool Disarm;           // DISARM was chosen last, not OFF
    public static int AutoBrake
    {
        get
        {
            int v = (int)Math.Max(0, Math.Min(6, N("AUTOBRAKE")));
            return v == 0 ? 0 : v == 1 ? (Disarm ? 2 : 1) : v + 1;
        }
        set { Disarm = value == 2; Sim.AppSend("SET_AUTOBRAKE_CONTROL", value == 0 ? 0 : value <= 2 ? 1 : value - 1); }
    }

    // the radio: the one shown (1 .. 3: VHF L, C, R), its window with active over standby, the keys
    public static int Radio = 1;
    static readonly string[] Sides = { "L", "C", "R" };
    static readonly RectangleF Window = new RectangleF(1270, 168, 278, 88), SwapKey = new RectangleF(1229, 191, 34, 40), VhfKey = new RectangleF(1229, 274, 52, 38);
    const float FX = 1460, ACT_Y = 191, STBY_Y = 234, LED_X = 1296, LED_DX = 21;
    static RectangleF MicKey(int n) { return new RectangleF(1386 + (n - 1) * 55, 274, 52, 38); }
    public static bool Mhz(PointF p) { return p.X < FX; }
    // the standby frequency or the squawk typed by the keyboard: what is typed (null when nothing is), and that it cannot be set
    public static string Typed;
    public static bool Bad, TypedCode;      // TypedCode: it is the squawk that is typed
    public static void TypeStart(bool code) { Typed = ""; Bad = false; TypedCode = code; }
    public static void TypeStop() { Typed = null; Bad = false; }
    public static void Type(char c)
    {
        if (c == '\b') { if (Typed.Length > 0) Typed = Typed.Substring(0, Typed.Length - 1); }
        else if (TypedCode) { if (c < '0' || c > '7') return; if (Typed.Length < 4) Typed += c; }
        else if (c >= '0' && c <= '9')
        {
            if (Typed == "" && (c == '2' || c == '3')) Typed = "1";      // 1 comes by itself: 121.5 by 2 1 5
            if (Typed.Length < 6) Typed += c;
        }
        else return;
        Bad = false;
    }
    // three digits or more, 118.000 .. 136.990 in the 8.33 kHz spacing; the same limits as the A380's (A380.TypeEnter)
    public static void TypeEnter()
    {
        if (Typed == "") { TypeStop(); return; }
        if (TypedCode)
        {
            if (Typed.Length < 4) { Bad = true; return; }
            Sim.AppSend("XPNDR_SET", Convert.ToInt32(Typed, 16));      // BCO16: 1200 is 0x1200
            TypeStop();
            return;
        }
        int khz = int.Parse(Typed.PadRight(6, '0'), CultureInfo.InvariantCulture);
        if (Typed.Length < 3 || khz < 118000 || khz > 136990 || khz % 5 != 0 || khz % 25 == 20) { Bad = true; return; }
        SetStandby(khz);
        TypeStop();
    }
    public static void SetStandby(int khz) { Sim.AppSend(Radio == 1 ? "COM_STBY_RADIO_SET_HZ" : "COM" + Radio + "_STBY_RADIO_SET_HZ", khz * 1000.0); }
    static string TypedText { get { string s = Typed.PadRight(6, '_'); return s.Substring(0, 3) + "." + s.Substring(3); } }
    public static int Standby { get { return (int)Math.Round(N("STBY_" + Radio)); } }
    static string Freq(string key) { double f = N(key); return f < 1 ? "---.---" : (f / 1000).ToString("000.000", CultureInfo.InvariantCulture); }
    // the channel d notches from khz: by 1 MHz, by 25 kHz, or by the names of the 8.33 kHz channels (every 5 but x20, x45, x70, x95)
    public static int Tuned(int khz, int d, bool mhz, bool quick)
    {
        int m = Math.Max(118, Math.Min(136, khz / 1000)), part = khz % 1000;
        if (mhz) m = 118 + (m - 118 + d + 19) % 19;
        else if (quick) part = ((d > 0 ? part / 25 + 1 : (part + 24) / 25 - 1) * 25 + 1000) % 1000;
        else
        {
            part = part / 5 * 5;
            do part = (part + 5 * d + 1000) % 1000; while (part % 25 == 20);
        }
        return m * 1000 + part;
    }

    // the parking brake handle (centre x, y of off and of set), the seat belt selector (OFF, AUTO, ON), the rudder trim's scale and knob, the fuel control switches
    const float PX = 1238, POFF = 882, PSET = 914, SX = 1188, SY = 1034, SR = 28, TX = 1540, TY = 1013, TR = 43, TC = 1461, TU = 13.5f, FUEL_Y = 796;
    static readonly string[] SeatNames = { "OFF", "AUTO", "ON" };
    static readonly float[] SeatAngle = { -65, 0, 65 };
    static readonly PointF[] SeatAt = { new PointF(1130, 1015), new PointF(1188, 985), new PointF(1241, 1015) };
    public static bool Parked { get { return N("PARK") > 0.5; } }
    static float ParkY { get { return Parked ? PSET : POFF; } }
    public static int Seat
    {
        get { return beltsTo >= 0 ? beltsTo : (int)Math.Max(0, Math.Min(2, Math.Round(N("SEAT")))); }
        set { beltsTo = value; beltsTries = 3; }
    }
    // the mode asked for (-1: none, or it is there), the modes still to be sent on the way, and when the next may be
    static int beltsTo = -1, beltsTries, beltsAt;
    static readonly Queue<int> beltsWay = new Queue<int>();
    // are the signs the wrong way round? At AUTO only what is sure is taken: on with the gear down or flaps out
    static bool SignsWrong
    {
        get
        {
            double mode = Math.Round(N("SEAT"));
            bool on = N("SIGNS") > 0.5;
            return mode == 0 ? on : mode == 2 ? !on : mode == 1 && !on && (GearDown || Flaps > 0);
        }
    }
    // Every frame: the mode asked for, one step at a time, as the avionics have to see each. Signs the wrong way round:
    // by 3, which toggles them once, to the mode (OFF or ON) that wants them as they are, which toggles them back.
    public static void BeltTick()
    {
        int now = Environment.TickCount;
        if (beltsTo < 0 || unchecked(now - beltsAt) < 0) return;
        if (beltsWay.Count == 0)
        {
            bool wrong = SignsWrong;
            if (!wrong && Math.Round(N("SEAT")) == beltsTo || beltsTries-- <= 0) { beltsTo = -1; return; }
            int by = N("SIGNS") > 0.5 ? 2 : 0;
            if (wrong) { beltsWay.Enqueue(3); beltsWay.Enqueue(by); }
            if (!wrong || by != beltsTo) beltsWay.Enqueue(beltsTo);
        }
        int step = beltsWay.Dequeue();
        Sim.AppSend(Sim.BeltsVar, step);
        if (step == beltsTo) Sim.AppSend("B:AIRLINER_Knob_Seatbelts", step);      // the cockpit's knob, not by the steps on the way
        beltsAt = unchecked(now + (beltsWay.Count > 0 ? 400 : 700));
    }
    static readonly RectangleF TrimScale = new RectangleF(1306, 852, 310, 96);
    // the rudder or the aileron trim, in units, + to the right, and the cockpit's control for it, which works on its own as well:
    // it springs back by itself, so it is sent every frame while the panel's is held, and let go afterwards
    public sealed class Trimmer
    {
        readonly string key, event_, input;
        const int Shown = 350;                 // ms a click or a notch keeps it turned
        double to;                             // the trim last asked for
        int taken, stepped, turned;            // when it was taken, last moved the trim, was last turned
        public int Dir;                        // the way the panel turns it: -1 left, 1 right
        public Trimmer(string key, string ev, string input) { this.key = key; event_ = ev; this.input = "B:" + input; }
        public double Units { get { return Math.Max(-10, Math.Min(10, N(key))); } }
        // the way it is drawn turned: the panel's, else the cockpit's
        public int Shows { get { return Dir != 0 || !Feed.Values.ContainsKey(key + "_SW") ? Dir : Math.Max(-1, Math.Min(1, (int)Math.Round(N(key + "_SW")) - 1)); } }
        public void Start() { to = Units; }      // from here on what was asked for: the sim's reading lags behind
        public void Take(int dir) { Start(); Turn(dir); }
        public void Turn(int dir) { taken = Environment.TickCount; Nudge(dir, 0.1); }
        public void Nudge(int dir, double by)
        {
            turned = Environment.TickCount;
            if (dir != Dir) { Dir = dir; for (int i = 0; i < 2; i++) Sim.AppSend(input, dir + 1); }      // the second starts its timer
            Set(to + dir * by);
        }
        public void Zero() { Start(); Set(0); }
        void Set(double units)
        {
            units = Math.Max(-10, Math.Min(10, Math.Round(units, 1)));
            if (Math.Abs(units - to) < 0.001) return;
            to = units;
            Send();
        }
        void Send() { Sim.AppSend(event_, Math.Round(to / 10 * 16384)); }
        // every frame; a unit a second while it is held, two after three seconds. True: it was let go
        public bool Tick(bool held)
        {
            if (Dir == 0) return false;
            int now = Environment.TickCount, since = unchecked(now - taken);
            if (!held && unchecked(now - turned) >= Shown) { LetGo(); return true; }
            Sim.AppSend(input, Dir + 1);
            if (held && since > 350 && unchecked(now - stepped) >= (since < 3000 ? 95 : 45)) { stepped = now; Set(to + Dir * 0.1); }
            return false;
        }
        // the button is up: after a click it stays turned for a moment, else it goes at once
        public void Released() { turned = unchecked(Environment.TickCount - (Environment.TickCount - taken > Shown ? Shown : 0)); }
        public void LetGo()
        {
            if (Dir == 0) return;
            Dir = 0;
            Sim.AppSend(input, 1);
            Send();
        }
    }
    public static readonly Trimmer Rudder = new Trimmer("TRIM", "RUDDER_TRIM_SET_EX1", "HANDLING_RudderTrim_1"), Roll = new Trimmer("ROLL", "AILERON_TRIM_SET_EX1", "HANDLING_AileronsTrim_1");

    // the aileron trim's two switches (centre x, their y), which move together, and the readout under the side that is down
    const float RX = 1376, RY1 = 1002, RY2 = 1037, RR = 13, RL = 1322, RD = 1430, ROLL_Y = 1053;

    // the yoke's stabilizer trim switch (its box) and autopilot disengage button (centre). The switch springs back by itself, as
    // the trims' (Trimmer), but trims by itself as well while it is held
    static readonly RectangleF StabBox = new RectangleF(1101, 200, 46, 88);
    const float DX = 1181, DY = 252, DR = 21;
    public static int StabDir, StabUntil;      // -1 nose down, 1 nose up; at least until when
    // how they are drawn: a click shows for LookFor ms, longer than it works
    const int LookFor = 260;
    static int stabLook, stabLookUntil, apLookUntil, look;
    static bool apHeld, apLook;
    static float stabAt;                 // where the switch is drawn: -1 up (nose down) .. 1 down
    static int StabShows
    {
        get
        {
            if (StabDir != 0) return StabDir;
            if (stabLook != 0) return stabLook;
            return Feed.Values.ContainsKey("STAB_SW") ? Math.Max(-1, Math.Min(1, (int)Math.Round(N("STAB_SW")) - 1)) : 0;
        }
    }
    public static void DisengagePress() { apHeld = apLook = true; apLookUntil = unchecked(Environment.TickCount + LookFor); }
    public static void DisengageUp() { apHeld = false; }
    // every frame: true when one of them is to be drawn otherwise
    public static bool Looks()
    {
        int now = Environment.TickCount;
        if (stabLook != 0 && StabDir == 0 && unchecked(now - stabLookUntil) >= 0) stabLook = 0;
        if (apLook && !apHeld && unchecked(now - apLookUntil) >= 0) apLook = false;
        int is_ = StabShows * 2 + (apLook ? 1 : 0);
        float to = StabShows, was = stabAt;
        stabAt = Math.Abs(to - stabAt) < 0.04f ? to : stabAt + (to - stabAt) * 0.55f;
        if (is_ == look) return stabAt != was;
        look = is_;
        return true;
    }
    public static void StabTurn(int dir)
    {
        StabUntil = unchecked(Environment.TickCount + 120);
        stabLook = dir;
        stabLookUntil = unchecked(Environment.TickCount + LookFor);
        if (dir == StabDir) return;
        StabDir = dir;
        Sim.AppSend("B:HANDLING_ElevatorTrim_1", dir + 1);
    }
    // every frame: held on, or let go
    public static bool StabTick(bool held)
    {
        if (StabDir == 0) return false;
        if (!held && unchecked(Environment.TickCount - StabUntil) >= 0) { StabLetGo(); return true; }
        Sim.AppSend("B:HANDLING_ElevatorTrim_1", StabDir + 1);
        return false;
    }
    public static void StabLetGo()
    {
        if (StabDir == 0) return;
        StabDir = 0;
        Sim.AppSend("B:HANDLING_ElevatorTrim_1", 1);
    }
    // in the units of the EICAS
    static double StabUnits { get { return Math.Max(0, Math.Min(15, (N("STAB") + 9.5454) / 24.5454 * 15)); } }

    // TCAS: the airspace selector (centre, positions ABV, N, BLW), the squawk's window, the mode knob
    const float TAX = 1704, TAY = 918, TAR = 26, MX = 1773, MY = 1026, MR = 32;
    static readonly string[] AirNames = { "ABV", "N", "BLW" }, ModeNames = { "STBY", "XPNDR", "TA", "TA/RA", "ALT RPTG|OFF" };
    static readonly float[] ModeAngle = { -80, -40, 0, 40, 80 };
    static readonly PointF[] AirAt = { new PointF(1656, 900), new PointF(1704, 874), new PointF(1752, 900) },
        ModeAt = { new PointF(1704, 1018), new PointF(1715, 987), new PointF(1773, 970), new PointF(1833, 987), new PointF(1854, 1012) };
    static readonly RectangleF CodeWindow = new RectangleF(1774, 876, 128, 60);
    public static int Airspace { get { return (int)Math.Max(0, Math.Min(2, Math.Round(N("AIRSPACE")))); } }
    // the avionics keep 0 for STBY and for ALT RPTG OFF: the transponder's own state tells them apart
    public static int Mode { get { int m = (int)Math.Max(0, Math.Min(3, Math.Round(N("XPDR")))); return m > 0 ? m : N("XPDR_STATE") < 1.5 ? 0 : 4; } }
    static float FuelX(int e) { return X(e) - 14; }
    public static bool Run(int e) { return N("FUEL_" + e) > 0.5; }

    public static double N(string key)
    {
        object o;
        return Feed.Values.TryGetValue(key, out o) && o is double && !double.IsNaN((double)o) ? (double)o : 0;
    }
    // four engines and the 747-8's span (224 ft): the A380 has four as well
    public static bool Found { get { return N("ENGINES") == 4 && Math.Abs(N("SPAN") - 224) < 8; } }

    public enum Part { None, Lever, Reverse, Sync, SpeedBrake, Flaps, Light, Gear, AutoBrake, Swap, Vhf, Mic, Tune, Seat, Trim, TrimZero, Fuel, Park, TypeIn, Roll, RollZero, Airspace, Mode, Code, Stab, Disengage }
    static readonly RectangleF SyncLamp = new RectangleF(1473, 342, 48, 36);
    static bool Near(PointF p, float x, float y, float w, float h) { return Math.Abs(p.X - x) <= w && Math.Abs(p.Y - y) <= h; }

    // the light switch at p (from 1), 0 for none; whether p is on its upper half
    static int LightAt(PointF p)
    {
        for (int i = 0; i < Lights.Length; i++) if (Near(p, Lights[i].X, LightY, 38, 44)) return i + 1;
        return 0;
    }
    public static bool Upper(PointF p) { return p.Y < LightY; }

    // the gear and radio panels' control at p; e: an autobrake position (from 1; 0 the knob), a radio (0 the VHF key)
    static Part RowAt(PointF p, out int e)
    {
        e = 0;
        if (Near(p, GX, GearY, 28, 28)) return Part.Gear;
        if (Near(p, AX, AY, AR, AR)) return Part.AutoBrake;
        for (int i = 0; i < AutoAt.Length; i++) if (Near(p, AutoAt[i].X, AutoAt[i].Y, i == 2 ? 27 : i == 7 ? 20 : i < 2 ? 18 : 12, i == 7 ? 19 : 13)) { e = i + 1; return Part.AutoBrake; }
        if (StabBox.Contains(p)) { e = p.Y < StabBox.Y + StabBox.Height / 2 ? 1 : 2; return Part.Stab; }
        if (Near(p, DX, DY, DR, DR)) return Part.Disengage;
        if (SwapKey.Contains(p)) return Part.Swap;
        if (VhfKey.Contains(p)) return Part.Vhf;
        for (e = 1; e <= 3; e++)
        {
            if (Near(p, LED_X + (e - 1) * LED_DX, 293, 10, 20)) return Part.Vhf;
            if (MicKey(e).Contains(p)) return Part.Mic;
        }
        e = 0;
        if (Near(p, PX, ParkY, 22, 34)) return Part.Park;
        if (Near(p, SX, SY, SR, SR)) return Part.Seat;
        for (int i = 0; i < 3; i++) if (Near(p, SeatAt[i].X, SeatAt[i].Y, 22, 12)) { e = i + 1; return Part.Seat; }
        if (Near(p, TX, TY, TR, TR)) { e = p.X < TX ? 1 : 2; return Part.Trim; }
        if (TrimScale.Contains(p)) return Part.TrimZero;
        if (Near(p, RX, (RY1 + RY2) / 2, 32, 38)) { e = p.X < RX ? 1 : 2; return Part.Roll; }
        if (RollText != "" && Near(p, RollX, ROLL_Y, 20, 12)) return Part.RollZero;
        if (CodeWindow.Contains(p)) return Part.Code;
        if (Near(p, TAX, TAY, TAR, TAR)) return Part.Airspace;
        for (int i = 0; i < 3; i++) if (Near(p, AirAt[i].X, AirAt[i].Y, 20, 12)) { e = i + 1; return Part.Airspace; }
        if (Near(p, MX, MY, MR, MR)) return Part.Mode;
        for (int i = 0; i < 5; i++) if (Near(p, ModeAt[i].X, ModeAt[i].Y + (i == 4 ? 7 : 0), i == 4 ? 31 : i == 2 ? 14 : 25, i == 4 ? 16 : 12)) { e = i + 1; return Part.Mode; }
        if (p.Y <= 213 && Window.Contains(p)) return Part.TypeIn;
        if (p.Y > 213 && Window.Contains(p)) { e = Mhz(p) ? 1 : 2; return Part.Tune; }
        return Part.None;
    }

    // the control at p; e: its engine, or the light switch; else as RowAt has it
    public static Part At(PointF p, out int e)
    {
        e = LightAt(p);
        if (e > 0) return Part.Light;
        if (!Plate.Contains(p)) return RowAt(p, out e);
        for (e = 1; e <= 4; e++)
        {
            if (Near(p, X(e), LeverY(e), HW, HH + 2)) return Part.Lever;
            if (Near(p, X(e), ReverseY(e), REV_HW, REV_HH + 2) && Lever(e) < 0.01) return Part.Reverse;
        }
        for (e = 1; e <= 4; e++) if (Near(p, FuelX(e), FUEL_Y, 24, 34)) return Part.Fuel;
        e = 0;
        if (SyncLamp.Contains(p)) return Part.Sync;
        if (Near(p, SBX, BrakeY, 26, 66)) return Part.SpeedBrake;
        return Near(p, FLX, FlapsY, 42, 30) ? Part.Flaps : Part.None;
    }

    // what the mouse wheel works at p: a lever over its whole track
    public static Part WheelAt(PointF p, out int e)
    {
        e = LightAt(p);
        if (e > 0) return Part.Light;
        if (!Plate.Contains(p))
        {
            Part part = RowAt(p, out e);
            if (GearPlate.Contains(p)) { e = 0; return p.X < 1636 ? Part.Gear : p.X > 1702 ? Part.AutoBrake : Part.None; }
            if (CabinPlate.Contains(p)) { e = 0; return p.Y < 955 ? Part.Park : Part.Seat; }
            if (YokePlate.Contains(p)) { e = 0; return p.X < StabBox.Right + 6 ? Part.Stab : Part.None; }
            if (TrimPlate.Contains(p)) { e = 0; return p.Y > 955 && p.X < 1453 ? Part.Roll : Part.Trim; }
            if (TcasPlate.Contains(p)) { e = 0; return p.Y > 955 ? Part.Mode : p.X < CodeWindow.Left ? Part.Airspace : Part.None; }
            return part == Part.Tune ? part : Part.None;
        }
        if (p.Y > Plate.Top && p.Y < 820)
        {
            if (p.Y < 738) for (e = 1; e <= 4; e++) if (Math.Abs(p.X - X(e)) <= HW) return Part.Lever;
            e = 0;
            if (Math.Abs(p.X - SBX) <= 40) return Part.SpeedBrake;
            if (Math.Abs(p.X - FLX) <= 60) return Part.Flaps;
        }
        return Part.None;
    }

    // ---------------------------------------------------------------- drawing: the 747-8's dark brown pedestal, its lit
    // cream lettering, ivory spools for the thrust and reverse levers, and grey handles for the speed brake and the flaps
    static readonly Color Brown = Color.FromArgb(86, 60, 46), Edge = Color.FromArgb(124, 94, 76),
        Ink = Color.FromArgb(245, 234, 184), Well = Color.FromArgb(12, 11, 11), Cyan = Color.FromArgb(0x20, 0xCE, 0xFF),
        Green = Color.FromArgb(58, 232, 84), Amber = Color.FromArgb(255, 176, 32), Dim = Color.FromArgb(92, 102, 114),
        Black = Color.FromArgb(17, 17, 19), BlackEdge = Color.FromArgb(52, 51, 53);

    static void Text(Graphics g, string s, float x, float y, float size, Color c) { G1000.Text(g, s, x, y, size, c); }
    static void Blend(Graphics g, GraphicsPath p, float x0, float y0, float x1, float y1, params Color[] c)
    {
        using (LinearGradientBrush b = new LinearGradientBrush(new PointF(x0, y0), new PointF(x1, y1), c[0], c[c.Length - 1]))
        {
            ColorBlend cb = new ColorBlend(c.Length);
            cb.Colors = c;
            float[] at = new float[c.Length];
            for (int i = 0; i < at.Length; i++) at[i] = i / (at.Length - 1f);
            cb.Positions = at;
            b.InterpolationColors = cb;
            g.FillPath(b, p);
        }
    }
    static void Outline(Graphics g, GraphicsPath p, bool hot, Color c) { using (Pen e = new Pen(hot ? Cyan : c, hot ? 2.5f : 1.2f)) g.DrawPath(e, p); }

    // a slot a lever runs in, with its worn steel edges
    static void Slot(Graphics g, float x, float y0, float y1, float w)
    {
        A380.Box(g, new RectangleF(x - w / 2, y0, w, y1 - y0), 5, Color.FromArgb(10, 10, 11), Color.FromArgb(70, 73, 78), 2);
        A380.Line(g, Color.FromArgb(104, 108, 114), 1, x + w / 2 + 1.5f, y0 + 6, x + w / 2 + 1.5f, y1 - 6);
    }
    // a tick of a knob's scale
    static void Tick(Graphics g, float x, float y, float angle, float from, float to)
    {
        float sx = (float)Math.Sin(angle * Math.PI / 180), sy = -(float)Math.Cos(angle * Math.PI / 180);
        A380.Line(g, Ink, 2, x + sx * from, y + sy * from, x + sx * to, y + sy * to);
    }
    // the double bar that marks a position
    static void Bars(Graphics g, float x, float y, float w, Color c)
    {
        A380.Line(g, c, 2.5f, x - w / 2, y - 3, x + w / 2, y - 3);
        A380.Line(g, c, 2.5f, x - w / 2, y + 3, x + w / 2, y + 3);
    }

    static void Panel(Graphics g, RectangleF r, float rad) { A380.Box(g, r, rad, Brown, Edge, 1.2f); }

    // what does not move: the slots for the displays, the plates, the tracks, the scales
    public static void DrawBack(Graphics g)
    {
        const float cell = DISP / 2;
        Color line = Color.FromArgb(0x5A, 0x62, 0x6E);
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 * cell + cell / 2, y = i / 2 * cell + cell / 2;
            Text(g, Displays[i], x, y - 18, 44, Dim);
            G1000.Text(g, "팝업창을 여기에 놓으세요", x, y + 26, 19, Dim, "Malgun Gothic", FontStyle.Regular);
        }
        A380.Line(g, line, 2, cell, 0, cell, H);
        A380.Line(g, line, 2, 0, cell, DISP, cell);

        foreach (RectangleF plate in new[] { LightPlate, YokePlate, RadioPlate, CabinPlate, GearPlate, TcasPlate, TrimPlate }) Panel(g, plate, 8);
        Text(g, "LANDING", (Lights[0].X + Lights[1].X) / 2, 24, 14, Ink);
        A380.Line(g, Ink, 1.5f, 1104, 24, 1142, 24); A380.Line(g, Ink, 1.5f, 1104, 24, 1104, 32);
        A380.Line(g, Ink, 1.5f, 1218, 24, 1256, 24); A380.Line(g, Ink, 1.5f, 1256, 24, 1256, 32);
        A380.Line(g, Edge, 2, 1458, 20, 1458, 138);
        foreach (Light l in Lights)
        {
            string[] t = l.Name.Split('|');
            for (int j = 0; j < t.Length; j++) Text(g, t[j], l.X, 42 - 16 * (t.Length - 1 - j), 14, Ink);
            using (SolidBrush b = new SolidBrush(Well)) g.FillEllipse(b, l.X - LightR, LightY - LightR, 2 * LightR, 2 * LightR);
            using (Pen e = new Pen(Ink, 3)) g.DrawEllipse(e, l.X - LightR, LightY - LightR, 2 * LightR, 2 * LightR);
        }

        A380.Box(g, new RectangleF(GX - 13, GUP - 22, 26, GDN - GUP + 44), 13, Color.FromArgb(8, 8, 9), Color.FromArgb(28, 25, 23), 2);
        Text(g, "UP", 1672, 174, 17, Ink); Text(g, "RETRACT", 1672, 193, 12, Ink); Text(g, "270K-.82M", 1672, 206, 12, Ink);
        Text(g, "DN", 1672, 240, 17, Ink); Text(g, "EXTEND", 1672, 259, 12, Ink); Text(g, "270K-.82M", 1672, 272, 12, Ink);
        Text(g, "EXTENDED", 1672, 294, 12, Ink); Text(g, "320K-.82M", 1672, 307, 12, Ink);
        Text(g, "AUTOBRAKE", AX, 172, 15, Ink);
        for (int i = 0; i < AutoAngle.Length; i++)
        {
            double a = AutoAngle[i] * Math.PI / 180;
            float sx = (float)Math.Sin(a), sy = -(float)Math.Cos(a);
            A380.Line(g, Ink, 2, AX + sx * (AR + 5), AY + sy * (AR + 5), AX + sx * (AR + 15), AY + sy * (AR + 15));
        }
        Text(g, "STAB TRIM", 1124, 172, 12, Ink);
        Text(g, "ACT", 1246, 180, 13, Ink); Text(g, "STBY", 1246, 245, 13, Ink);
        A380.Box(g, Window, 5, Color.FromArgb(14, 10, 8), Color.FromArgb(24, 21, 19), 3);
        A380.Line(g, Edge, 1.5f, 1351, 272, 1351, 314);
        Text(g, "MIC", 1369, 294, 12, Ink);

        // the seat belt selector and the rudder trim
        Text(g, "SEATBELTS", SX, 969, 14, Ink);
        foreach (float a in SeatAngle)
        {
            float sx = (float)Math.Sin(a * Math.PI / 180), sy = -(float)Math.Cos(a * Math.PI / 180);
            A380.Line(g, Ink, 2, SX + sx * (SR + 3), SY + sy * (SR + 3), SX + sx * (SR + 12), SY + sy * (SR + 12));
        }
        A380.Line(g, Edge, 1.5f, CabinPlate.Left + 10, 955, CabinPlate.Right - 10, 955);
        A380.Line(g, Edge, 1.5f, 1453, 960, 1453, TrimPlate.Bottom - 10);
        A380.Box(g, TrimScale, 4, Color.FromArgb(38, 38, 40), Color.FromArgb(18, 17, 16), 3);
        Text(g, "RUDDER TRIM", TC, 864, 13, Color.White);
        for (int i = -10; i <= 10; i++)
        {
            A380.Line(g, Color.White, 1.5f, TC + i * TU, i % 5 == 0 ? 891 : 897, TC + i * TU, 906);
            if (i % 5 == 0) Text(g, Math.Abs(i).ToString(), TC + i * TU, 882, 13, Color.White);
        }
        Text(g, "NOSE LEFT", 1354, 938, 12, Color.White); Text(g, "UNITS", TC, 938, 12, Color.White); Text(g, "NOSE RIGHT", 1564, 938, 12, Color.White);
        Text(g, "NOSE", TX - 65, 1006, 12, Ink); Text(g, "LEFT", TX - 65, 1020, 12, Ink); Text(g, "NOSE", TX + 64, 1006, 12, Ink); Text(g, "RIGHT", TX + 64, 1020, 12, Ink);

        // TCAS: the ticks of its two knobs, the squawk's window; the aileron trim's names
        Text(g, "TCAS", TAX, 857, 14, Ink);
        foreach (float a in SeatAngle) Tick(g, TAX, TAY, a, TAR + 3, TAR + 10);
        foreach (float a in ModeAngle) Tick(g, MX, MY, a, MR + 3, MR + 11);
        A380.Box(g, CodeWindow, 5, Color.FromArgb(14, 10, 8), Color.FromArgb(24, 21, 19), 3);
        Text(g, "AILERON", RX, 967, 14, Ink);
        string[] left = { "LEFT", "WING", "DOWN" }, right = { "RIGHT", "WING", "DOWN" };
        for (int i = 0; i < 3; i++) { Text(g, left[i], RL, 1003 + 14 * i, 12, Ink); Text(g, right[i], RD, 1003 + 14 * i, 12, Ink); }
        foreach (float y in new[] { 977f, 1057f }) A380.Box(g, new RectangleF(RX - 30, y, 60, 5), 2, Color.FromArgb(10, 10, 11), Color.FromArgb(34, 26, 21), 1);

        // the parking brake: its placard and the handle's slot
        A380.Box(g, new RectangleF(1102, 856, 96, 66), 4, Color.FromArgb(70, 48, 37), Edge, 1.2f);
        Text(g, "PARKING", 1150, 870, 15, Ink); Text(g, "BRAKE", 1150, 889, 15, Ink); Text(g, "PULL", 1150, 908, 15, Ink);
        A380.Box(g, new RectangleF(PX - 6, 866, 12, 82), 6, Color.FromArgb(10, 10, 11), Color.FromArgb(52, 35, 27), 2);

        // the quadrant
        Panel(g, Plate, 14);
        foreach (float x in new[] { 1256f, 1738f }) A380.Line(g, Color.FromArgb(52, 35, 27), 2, x, Plate.Top + 10, x, Plate.Bottom - 10);

        Slot(g, SBX, SB_Y0 - 30, SB_Y1 + 30, 14);
        Text(g, "DN", SBT, SB_Y0 - 16, 18, Ink); Bars(g, SBT, SB_Y0, 44, Ink);
        Text(g, "FLIGHT", SBT, YOf(Quarter(2)) - 17, 18, Ink); Bars(g, SBT, YOf(Quarter(2)), 58, Ink); Text(g, "DETENT", SBT, YOf(Quarter(2)) + 19, 18, Ink);
        Text(g, "UP", SBT, SB_Y1 - 16, 18, Ink); Bars(g, SBT, SB_Y1, 44, Ink);

        for (int e = 1; e <= 4; e++) Slot(g, X(e), IDLE_Y - TRAVEL - 20, IDLE_Y + 60, 18);
        foreach (int e in new[] { 1, 3 })
        {
            // the scale between two levers, 0 at IDLE to 5 at full
            float l = X(e) + 16, r = X(e + 1) - 16;
            for (int i = 0; i <= 25; i++)
            {
                float y = IDLE_Y - i * TRAVEL / 25, w = i % 5 == 0 ? 20 : 10;
                A380.Line(g, Ink, 2, l, y, l + w, y); A380.Line(g, Ink, 2, r - w, y, r, y);
                if (i % 5 == 0) Text(g, (i / 5).ToString(), (l + r) / 2, y + 1, 21, Ink);
            }
        }

        // the fuel control switches under the levers
        A380.Line(g, Ink, 1.5f, 1270, FUEL_Y - 49, 1426, FUEL_Y - 49); A380.Line(g, Ink, 1.5f, 1568, FUEL_Y - 49, 1724, FUEL_Y - 49);
        Text(g, "FUEL CONTROL", 1497, FUEL_Y - 48, 15, Ink);
        for (int e = 1; e <= 4; e++)
        {
            float x = FuelX(e);
            using (SolidBrush b = new SolidBrush(Well)) g.FillEllipse(b, x - 18, FUEL_Y - 12, 36, 36);
            using (Pen ring = new Pen(Ink, 3)) g.DrawEllipse(ring, x - 18, FUEL_Y - 12, 36, 36);
            Text(g, e.ToString(), x - 28, FUEL_Y - 18, 14, Ink);
        }

        // the flap gate: steel with a step at each position
        Text(g, "FLAPS", 1862, 356, 18, Ink);
        using (GraphicsPath p = new GraphicsPath())
        {
            List<PointF> q = new List<PointF> { new PointF(1756, FlapY[0] - 26), new PointF(1790, FlapY[0] - 26) };
            for (int i = 0; i <= LastFlap; i++)
            {
                float end = i < LastFlap ? FlapY[i + 1] - 18 : FlapY[i] + 26;
                q.Add(new PointF(1790, FlapY[i] - 14)); q.Add(new PointF(1782, FlapY[i] - 14));
                q.Add(new PointF(1782, FlapY[i] + 14)); q.Add(new PointF(1790, FlapY[i] + 14)); q.Add(new PointF(1790, end));
            }
            q.Add(new PointF(1756, FlapY[LastFlap] + 26));
            p.AddPolygon(q.ToArray());
            Blend(g, p, 1755, 0, 1791, 0, Color.FromArgb(38, 40, 44), Color.FromArgb(78, 82, 89), Color.FromArgb(52, 55, 60));
            Outline(g, p, false, Color.FromArgb(18, 18, 20));
        }
        Slot(g, 1802, FlapY[0] - 26, FlapY[LastFlap] + 26, 12);
        for (int i = 0; i <= LastFlap; i++) { Text(g, FlapNames[i], 1768, FlapY[i], 14, Ink); Bars(g, 1868, FlapY[i], 18, Ink); }
    }

    // an ivory spool: wide at its ends, narrow in the middle
    static void Spool(Graphics g, float x, float y, float w, float h, bool hot)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            float waist = h * 0.68f, lip = w * 0.16f;
            p.AddBezier(x - w + lip, y - h, x - w * 0.5f, y - h * 0.98f, x - w * 0.45f, y - waist, x, y - waist);
            p.AddBezier(x, y - waist, x + w * 0.45f, y - waist, x + w * 0.5f, y - h * 0.98f, x + w - lip, y - h);
            p.AddBezier(x + w - lip, y - h, x + w * 1.04f, y - h * 0.8f, x + w * 1.04f, y + h * 0.8f, x + w - lip, y + h);
            p.AddBezier(x + w - lip, y + h, x + w * 0.5f, y + h * 0.98f, x + w * 0.45f, y + waist, x, y + waist);
            p.AddBezier(x, y + waist, x - w * 0.45f, y + waist, x - w * 0.5f, y + h * 0.98f, x - w + lip, y + h);
            p.AddBezier(x - w + lip, y + h, x - w * 1.04f, y + h * 0.8f, x - w * 1.04f, y - h * 0.8f, x - w + lip, y - h);
            p.CloseFigure();
            Blend(g, p, 0, y - h - 1, 0, y + h + 1, Color.FromArgb(206, 200, 186), Color.FromArgb(236, 231, 219), Color.FromArgb(198, 191, 177), Color.FromArgb(128, 121, 110));
            Outline(g, p, hot, Color.FromArgb(70, 65, 58));
        }
        A380.Line(g, Color.FromArgb(70, 60, 54, 46), 1.5f, x - w * 0.72f, y - h * 0.78f, x - w * 0.72f, y + h * 0.78f);
        A380.Line(g, Color.FromArgb(70, 60, 54, 46), 1.5f, x + w * 0.72f, y - h * 0.78f, x + w * 0.72f, y + h * 0.78f);
    }

    static void DrawLight(Graphics g, Light l, bool hot)
    {
        int at = l.Pos;
        string[] names = l.Three ? new[] { "LWR", "OFF", "BOTH" } : new[] { "OFF", "ON" };
        for (int i = 0; i < names.Length; i++)
        {
            Color c = i != at ? Ink : names[i] == "OFF" ? Cyan : Green;
            if (l.Three && i == 1) Text(g, names[i], l.X - 41, LightY, 13, c);
            else Text(g, names[i], l.X, i == 0 ? 60 : 134, 13, c);
        }
        float d = l.Three ? at - 1 : at == 1 ? 1 : -1, tip = LightY + d * 19;
        A380.Line(g, Color.FromArgb(112, 113, 114), 8, l.X, LightY, l.X, tip);
        using (GraphicsPath p = A380.Round(new RectangleF(l.X - 8, tip - 11, 16, 22), 5))
        {
            Blend(g, p, l.X - 9, 0, l.X + 9, 0, Color.FromArgb(198, 198, 192), Color.FromArgb(150, 150, 146), Color.FromArgb(96, 96, 94));
            Outline(g, p, hot, Color.FromArgb(34, 32, 30));
        }
    }

    // a black key of the radio
    static void Key(Graphics g, RectangleF r, bool hot)
    {
        using (GraphicsPath p = A380.Round(r, 5)) { Blend(g, p, 0, r.Top - 1, 0, r.Bottom + 1, Color.FromArgb(44, 43, 45), Color.FromArgb(18, 18, 20)); Outline(g, p, hot, Color.FromArgb(8, 8, 9)); }
    }

    // a selector: a black skirt and a grey pointer
    static void Pointer(Graphics g, float x, float y, float rad, float angle, bool hot)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(-rad + 4, -rad + 4, 2 * rad - 8, 2 * rad - 8);
            Blend(g, p, -rad, 0, rad, 0, Color.FromArgb(58, 56, 54), Color.FromArgb(28, 27, 26));
            Outline(g, p, hot, Color.FromArgb(14, 13, 12));
        }
        float w = rad / 3;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddPolygon(new[] { new PointF(0, -rad), new PointF(w - 2, -rad + 12), new PointF(w, rad - 7), new PointF(-w, rad - 7), new PointF(2 - w, -rad + 12) });
            Blend(g, p, -w - 1, 0, w + 1, 0, Color.FromArgb(196, 195, 190), Color.FromArgb(158, 156, 151), Color.FromArgb(104, 102, 98));
            Outline(g, p, false, Color.FromArgb(34, 32, 30));
        }
        A380.Line(g, Color.White, 2.5f, 0, -rad + 3, 0, -4);
        g.Restore(st);
    }

    // the rudder trim knob: round, grey, with its name on a black strip; turned while it is held
    static void TrimKnob(Graphics g, bool hot)
    {
        GraphicsState st = g.Save();
        g.TranslateTransform(TX, TY);
        g.RotateTransform(Rudder.Shows * 28);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(-TR, -TR, 2 * TR, 2 * TR);
            Blend(g, p, -TR, 0, TR, 0, Color.FromArgb(166, 165, 158), Color.FromArgb(134, 133, 127), Color.FromArgb(96, 95, 91));
            Outline(g, p, hot, Color.FromArgb(36, 34, 32));
        }
        using (SolidBrush b = new SolidBrush(Black)) g.FillRectangle(b, -7, -TR + 6, 14, 2 * TR - 10);
        A380.Line(g, Ink, 3, 0, -TR + 1, 0, -TR + 8);
        g.RotateTransform(90);
        Text(g, "RUDDER", 3, 1, 12, Ink);
        g.Restore(st);
    }

    // the fuel control switches: black balls, up at RUN
    static void DrawFuel(Graphics g, Part hot, int hotE)
    {
        for (int e = 1; e <= 4; e++)
        {
            bool run = Run(e);
            float x = FuelX(e), y = run ? FUEL_Y - 10 : FUEL_Y + 10;
            Text(g, "RUN", x + 36, FUEL_Y - 18, 13, run ? Green : Ink);
            Text(g, "CUTOFF", x + 47, FUEL_Y + 18, 13, run ? Ink : Amber);
            A380.Line(g, Color.FromArgb(70, 70, 74), 10, x, FUEL_Y + 6, x, y);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(x - 17, y - 17, 34, 34);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterPoint = new PointF(x - 5, y - 7);
                    b.CenterColor = Color.FromArgb(92, 92, 96);
                    b.SurroundColors = new[] { Color.FromArgb(18, 18, 20) };
                    g.FillPath(b, p);
                }
                Outline(g, p, hot == Part.Fuel && hotE == e, Color.FromArgb(6, 6, 7));
            }
        }
    }

    static void DrawRow(Graphics g, Part hot, int hotE)
    {
        // the gear lever: a round grey knob
        float y = GearY;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(GX - 27, y - 27, 54, 54);
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterPoint = new PointF(GX - 8, y - 10);
                b.CenterColor = Color.FromArgb(206, 206, 202);
                b.SurroundColors = new[] { Color.FromArgb(104, 104, 102) };
                g.FillPath(b, p);
            }
            Outline(g, p, hot == Part.Gear, Color.FromArgb(38, 36, 34));
        }

        // the autobrake: a black skirt and a grey pointer
        int at = AutoBrake;
        for (int i = 0; i < AutoNames.Length; i++)
        {
            string[] t = AutoNames[i].Split('|');
            for (int j = 0; j < t.Length; j++)
                Text(g, t[j], AutoAt[i].X, AutoAt[i].Y + 14 * j, 14, i == at || hot == Part.AutoBrake && hotE == i + 1 ? Cyan : Ink);
        }
        Pointer(g, AX, AY, AR, AutoAngle[at], hot == Part.AutoBrake && hotE == 0);

        // the seat belts, the rudder trim
        at = Seat;
        for (int i = 0; i < 3; i++) Text(g, SeatNames[i], SeatAt[i].X, SeatAt[i].Y, 14, i == at || hot == Part.Seat && hotE == i + 1 ? Cyan : Ink);
        Pointer(g, SX, SY, SR, SeatAngle[at], hot == Part.Seat && hotE == 0);
        float tx = TC + (float)Rudder.Units * TU;
        using (SolidBrush w = new SolidBrush(Color.White)) g.FillPolygon(w, new[] { new PointF(tx, 909), new PointF(tx - 9, 927), new PointF(tx + 9, 927) });
        if (hot == Part.TrimZero) A380.Box(g, TrimScale, 4, Color.Transparent, Cyan, 2);
        TrimKnob(g, hot == Part.Trim);
        DrawTcas(g, hot, hotE);
        DrawRoll(g, hot);
        DrawYoke(g, hot, hotE);

        // the parking brake: a silver handle, wide at the top; pulled down when set
        y = ParkY;
        bool parked = Parked;
        Text(g, parked ? "SET" : "OFF", 1150, 939, 16, parked ? Amber : Cyan);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddArc(PX - 17, y - 32, 34, 34, 180, 180);
            p.AddBezier(PX + 17, y - 15, PX + 16, y + 8, PX + 6, y + 12, PX + 5, y + 30);
            p.AddArc(PX - 5, y + 25, 10, 10, 0, 180);
            p.AddBezier(PX - 5, y + 30, PX - 6, y + 12, PX - 16, y + 8, PX - 17, y - 15);
            p.CloseFigure();
            Blend(g, p, PX - 18, 0, PX + 18, 0, Color.FromArgb(120, 121, 124), Color.FromArgb(222, 223, 226), Color.FromArgb(168, 169, 172), Color.FromArgb(92, 93, 96));
            Outline(g, p, hot == Part.Park, Color.FromArgb(40, 38, 36));
        }

        // the radio
        Color lit = Color.FromArgb(255, 150, 60);
        G1000.Text(g, "VHF" + Sides[Radio - 1], 1322, ACT_Y, 32, lit, "Consolas", FontStyle.Bold);
        G1000.Text(g, Freq("COM_" + Radio), FX, ACT_Y, 38, lit, "Consolas", FontStyle.Bold);
        bool typing = Typed != null && !TypedCode;
        if (typing) A380.Box(g, new RectangleF(FX - 86, STBY_Y - 20, 172, 40), 4, Color.Transparent, Bad ? Color.Red : Cyan, 2);
        G1000.Text(g, typing ? TypedText : Freq("STBY_" + Radio), FX, STBY_Y, 38, !typing ? lit : Bad ? Color.Red : Cyan, "Consolas", FontStyle.Bold);
        if (!typing && hot == Part.TypeIn) A380.Line(g, Cyan, 2.5f, FX - 72, 251, FX + 72, 251);
        if (!typing && hot == Part.Tune) A380.Line(g, Cyan, 2.5f, hotE == 1 ? FX - 72 : FX + 11, 251, hotE == 1 ? FX - 11 : FX + 72, 251);
        Key(g, SwapKey, hot == Part.Swap);
        A380.Line(g, Ink, 2.5f, 1246, 199, 1246, 223);
        A380.Line(g, Ink, 2.5f, 1240, 205, 1246, 198); A380.Line(g, Ink, 2.5f, 1252, 205, 1246, 198);
        A380.Line(g, Ink, 2.5f, 1240, 217, 1246, 224); A380.Line(g, Ink, 2.5f, 1252, 217, 1246, 224);
        Key(g, VhfKey, hot == Part.Vhf && hotE == 0);
        Text(g, "VHF", VhfKey.X + 26, VhfKey.Y + 19, 16, Ink);
        for (int n = 1; n <= 3; n++)
        {
            float x = LED_X + (n - 1) * LED_DX;
            Text(g, Sides[n - 1], x, 284, 15, hot == Part.Vhf && hotE == n ? Cyan : Ink);
            A380.Box(g, new RectangleF(x - 4, 296, 8, 14), 2, n == Radio ? Green : Color.FromArgb(24, 30, 22), Color.FromArgb(14, 13, 12), 1);
            bool mic = N("MIC_" + n) > 0.5;
            RectangleF r = MicKey(n);
            Key(g, r, hot == Part.Mic && hotE == n);
            Text(g, "VHF " + Sides[n - 1], r.X + 26, r.Y + 14, 13, mic ? Green : Ink);
            A380.Box(g, new RectangleF(r.X + 10, r.Bottom - 10, 32, 5), 2, mic ? Green : Color.FromArgb(24, 30, 22), Color.FromArgb(10, 10, 10), 1);
        }
    }

    // the airspace selector, the squawk, the transponder's mode
    static void DrawTcas(Graphics g, Part hot, int hotE)
    {
        int at = Airspace;
        for (int i = 0; i < 3; i++) Text(g, AirNames[i], AirAt[i].X, AirAt[i].Y, 14, i == at || hot == Part.Airspace && hotE == i + 1 ? Cyan : Ink);
        Pointer(g, TAX, TAY, TAR, SeatAngle[at], hot == Part.Airspace && hotE == 0);
        at = Mode;
        for (int i = 0; i < 5; i++)
        {
            string[] t = ModeNames[i].Split('|');
            for (int j = 0; j < t.Length; j++) Text(g, t[j], ModeAt[i].X, ModeAt[i].Y + 14 * j, 13, i == at || hot == Part.Mode && hotE == i + 1 ? Cyan : Ink);
        }
        Pointer(g, MX, MY, MR, ModeAngle[at], hot == Part.Mode && hotE == 0);
        bool typing = Typed != null && TypedCode;
        float x = CodeWindow.X + CodeWindow.Width / 2, y = CodeWindow.Y + CodeWindow.Height / 2;
        if (typing) A380.Box(g, new RectangleF(x - 58, y - 25, 116, 50), 4, Color.Transparent, Bad ? Color.Red : Cyan, 2);
        G1000.Text(g, typing ? Typed.PadRight(4, '_') : ((int)Math.Round(N("CODE"))).ToString("0000"), x, y, 46, !typing ? Color.FromArgb(255, 150, 60) : Bad ? Color.Red : Cyan, "Consolas", FontStyle.Bold);
        if (!typing && hot == Part.Code) A380.Line(g, Cyan, 2.5f, x - 52, y + 25, x + 52, y + 25);
    }

    // the yoke's switch: a pair of ribbed thumb pads that slide up or down in their well with the finger and spring back to the
    // middle; arrows in the well behind them, and the name of the way it trims, light up. The disengage button sinks into a lit
    // ring; its name is green while the autopilot is on, amber while the warning that it went off can be cancelled
    static void DrawYoke(Graphics g, Part hot, int hotE)
    {
        int dir = StabShows;
        RectangleF r = StabBox;
        float cx = r.X + r.Width / 2, mid = r.Y + r.Height / 2;
        Text(g, "NOSE DN", cx, 190, dir < 0 ? 13 : 12, dir < 0 ? Cyan : Ink);
        Text(g, "NOSE UP", cx, 299, dir > 0 ? 13 : 12, dir > 0 ? Cyan : Ink);
        A380.Box(g, r, 8, Color.FromArgb(6, 6, 7), Color.FromArgb(58, 56, 56), 1.5f);
        const float half = 20;               // of the pads' height
        float y = mid + stabAt * (r.Height / 2 - half - 3);
        // the arrows at the ends of the well; moved, those behind the pads point the way it went
        for (int way = -1; way <= 1; way += 2)
        {
            if (dir == way) continue;
            Color c0 = dir == 0 && hot == Part.Stab && hotE == (way < 0 ? 1 : 2) ? Cyan : Color.FromArgb(120, 118, 112);
            if (dir == 0) Arrow(g, cx, mid + way * 33, way, c0);
            else for (int i = 0; i < 2; i++) Arrow(g, cx, mid + way * (15 + 16 * i), dir, Cyan);
        }
        for (int i = 0; i < 2; i++)
        {
            RectangleF pad = new RectangleF(r.X + 4 + i * 19.5f, y - half, 18.5f, 2 * half);
            using (GraphicsPath p = A380.Round(pad, 4))
            {
                Blend(g, p, 0, y - half - 1, 0, y + half + 1, Color.FromArgb(168, 167, 168), Color.FromArgb(104, 103, 105), Color.FromArgb(52, 51, 53));
                Outline(g, p, dir != 0, Color.FromArgb(8, 8, 9));
            }
            for (int k = -2; k <= 2; k++)
            {
                A380.Line(g, Color.FromArgb(34, 34, 36), 2, pad.X + 3.5f, y + k * 7, pad.Right - 3.5f, y + k * 7);
                A380.Line(g, Color.FromArgb(196, 195, 196), 1, pad.X + 3.5f, y + k * 7 + 1.7f, pad.Right - 3.5f, y + k * 7 + 1.7f);
            }
        }
        Text(g, StabUnits.ToString("0.0", CultureInfo.InvariantCulture), cx, 316, 17, dir != 0 ? Color.White : Cyan);
        bool warn = N("AP_WARN") > 0.5;
        Color c = N("AP") > 0.5 ? Green : warn ? Amber : Ink;
        Text(g, "A/P", DX, 206, 13, c); Text(g, "DISENG", DX, 221, 13, c);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(DX - DR, DY - DR, 2 * DR, 2 * DR);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(6, 6, 7))) g.FillPath(b, p);
            using (Pen e = new Pen(apLook ? Amber : hot == Part.Disengage ? Cyan : Color.FromArgb(70, 68, 68), apLook ? 4 : hot == Part.Disengage ? 2.5f : 1.2f)) g.DrawPath(e, p);
        }
        // its cap: standing out over the collar, or down in it
        float cap = apLook ? DR - 9 : DR - 5, cy = apLook ? DY + 2 : DY - 1;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(DX - cap, cy - cap, 2 * cap, 2 * cap);
            if (apLook) Blend(g, p, 0, cy - cap - 1, 0, cy + cap + 1, Color.FromArgb(8, 8, 9), Color.FromArgb(40, 40, 42));
            else Blend(g, p, 0, cy - cap - 1, 0, cy + cap + 1, Color.FromArgb(128, 127, 129), Color.FromArgb(66, 65, 67), Color.FromArgb(30, 30, 32));
            Outline(g, p, false, Color.FromArgb(8, 8, 9));
        }
    }

    // a small arrow head pointing up (-1) or down (1)
    static void Arrow(Graphics g, float x, float y, int way, Color c)
    {
        A380.Line(g, c, 3, x - 8, y - way * 3, x, y + way * 4);
        A380.Line(g, c, 3, x + 8, y - way * 3, x, y + way * 4);
    }

    static string RollText { get { double u = Math.Round(Math.Abs(Roll.Units), 1); return u < 0.1 ? "" : u.ToString("0.0", CultureInfo.InvariantCulture); } }
    static float RollX { get { return Roll.Units < 0 ? RL : RD; } }
    // the aileron trim: two small black switches in lit rings, turned together to the side that goes down
    static void DrawRoll(Graphics g, Part hot)
    {
        foreach (float y in new[] { RY1, RY2 })
        {
            using (Pen ring = new Pen(Ink, 2.5f)) { g.DrawArc(ring, RX - RR - 4, y - RR - 4, 2 * RR + 8, 2 * RR + 8, 130, 100); g.DrawArc(ring, RX - RR - 4, y - RR - 4, 2 * RR + 8, 2 * RR + 8, -50, 100); }
            GraphicsState st = g.Save();
            g.TranslateTransform(RX, y);
            g.RotateTransform(Roll.Shows * 35);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(-RR, -RR, 2 * RR, 2 * RR);
                Blend(g, p, -RR - 1, 0, RR + 1, 0, Color.FromArgb(62, 61, 62), Color.FromArgb(24, 24, 26));
                Outline(g, p, hot == Part.Roll, Color.FromArgb(8, 8, 9));
            }
            A380.Line(g, Color.White, 2.5f, 0, -RR + 2, 0, -1);
            g.Restore(st);
        }
        if (RollText != "") Text(g, RollText, RollX, ROLL_Y, 17, hot == Part.RollZero ? Color.White : Cyan);
    }

    // what moves; hot / hotE: the control under the pointer or being operated
    public static void Draw(Graphics g, bool sync, Part hot, int hotE)
    {
        for (int i = 0; i < Lights.Length; i++) DrawLight(g, Lights[i], hot == Part.Light && hotE == i + 1);
        DrawRow(g, hot, hotE);
        DrawFuel(g, hot, hotE);

        // the speed brake: a grey blade with its name down it
        Color arm = N("ARMED") > 0.5 ? Green : Ink;
        Bars(g, SBT, YOf(ArmAt), 44, arm); Text(g, "ARM", SBT, YOf(ArmAt) + 18, 18, arm);
        float y = BrakeY;
        using (GraphicsPath p = A380.Round(new RectangleF(SBX - 22, y - 66, 44, 132), 10))
        {
            Blend(g, p, SBX - 23, 0, SBX + 23, 0, Color.FromArgb(150, 148, 142), Color.FromArgb(214, 212, 204), Color.FromArgb(186, 183, 175), Color.FromArgb(122, 119, 113));
            Outline(g, p, hot == Part.SpeedBrake, Color.FromArgb(40, 38, 35));
        }
        foreach (float d in new[] { -54f, 54f }) using (SolidBrush b = new SolidBrush(Black)) g.FillEllipse(b, SBX - 5, y + d - 7, 10, 14);
        GraphicsState st = g.Save();
        g.TranslateTransform(SBX, y);
        g.RotateTransform(90);
        Text(g, "SPEED BRAKE", 0, 0, 12, Black);
        g.Restore(st);

        // the flaps: a grey wedge beside the gate
        int at = Flaps;
        for (int i = 0; i <= LastFlap; i++) Text(g, FlapNames[i], 1892, FlapY[i], 19, i == at ? Cyan : Ink);
        y = FlapsY;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddPolygon(new[] { new PointF(FLX - 34, y - 24), new PointF(FLX + 36, y - 28), new PointF(FLX + 40, y + 22), new PointF(FLX - 30, y + 28) });
            Blend(g, p, 0, y - 29, 0, y + 29, Color.FromArgb(226, 222, 212), Color.FromArgb(204, 200, 189), Color.FromArgb(146, 141, 131));
            Outline(g, p, hot == Part.Flaps, Color.FromArgb(48, 44, 40));
            A380.Line(g, Color.FromArgb(120, 90, 85, 77), 2, FLX - 32, y + 10, FLX + 39, y + 5);
        }

        A380.Box(g, SyncLamp, 5, Well, hot == Part.Sync ? Cyan : Edge, hot == Part.Sync ? 2 : 1.5f);
        foreach (int row in new[] { 0, 1 }) Text(g, row == 0 ? "THR" : "1-4", SyncLamp.X + SyncLamp.Width / 2, SyncLamp.Y + 11 + 15 * row, 14, sync ? Green : Color.FromArgb(30, 74, 40));

        for (int e = 1; e <= 4; e++)
        {
            double v = Lever(e);
            bool mine = hotE == e || sync && hotE > 0, rev = v < -0.005;
            float x = X(e), ry = ReverseY(e);
            y = LeverY(e);
            // the reverse lever's black arm and its spool, then the lever's own black body, which shows where it is
            A380.Box(g, new RectangleF(x - 14, ry, 28, y - ry), 4, Color.FromArgb(32, 32, 35), Color.FromArgb(86, 86, 91), 1.5f);
            Spool(g, x, ry, REV_HW, REV_HH, hot == Part.Reverse && mine);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(new[] { new PointF(x - 45, y), new PointF(x + 45, y), new PointF(x + 41, y + 62), new PointF(x + 33, y + 68), new PointF(x - 33, y + 68), new PointF(x - 41, y + 62) });
                Blend(g, p, x - 46, 0, x + 46, 0, Color.FromArgb(14, 14, 15), Color.FromArgb(34, 34, 37), Color.FromArgb(14, 14, 15));
                Outline(g, p, false, BlackEdge);
            }
            Text(g, rev ? "REV" : v < 0.005 ? "IDLE" : Math.Round(v * 100) + "%", x, y + (rev ? 41 : 50), rev ? 14 : 18, rev ? Amber : Cyan);
            if (rev) Text(g, -v < Interlock + 0.005 ? "IDLE" : Math.Round(-v * 100) + "%", x, y + 57, 15, Amber);
            Spool(g, x, y, HW, HH, hot == Part.Lever && mine);
            G1000.Text(g, e.ToString(), x, y, 28, Black, "Segoe Print", FontStyle.Bold);
        }
    }
}

// Reverse by the buttons of a throttle quadrant, one for the left engines (1, 2) and one for the right (3, 4): full reverse
// while a button is held, IDLE when it is let go. The panel reads them itself (winmm, which needs no focus), as the 747's
// avionics know nothing of THROTTLE_REVERSE_THRUST_HOLD, what the sim's own setting for such a button sends: it cannot tell
// left from right, and their levers do not come back from it. Should that setting still be there, what it does is undone: the
// other side is kept out of reverse while one button is held, and both are brought back afterwards. The buttons are chosen in the panel's menu and kept in
// MSFS_PAP.ini as b747.reverse = <vendor:product:button> of the left and of the right, with a comma between. With a TCA Boeing
// quadrant and nothing chosen yet the panel asks for them by itself, once a start and on the ground.
static class ReverseButtons
{
    [StructLayout(LayoutKind.Sequential)] struct JoyInfo { public int Size, Flags; public uint X, Y, Z, R, U, V, Buttons, Number, Pov, R1, R2; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct JoyCaps
    {
        public ushort Vendor, Product;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 19)] public uint[] Rest;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string RegKey;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Vxd;
    }
    [DllImport("winmm.dll")] static extern int joyGetPosEx(int id, ref JoyInfo i);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int joyGetDevCapsW(IntPtr id, ref JoyCaps c, int size);

    const string Key = "b747.reverse";
    const int ScanEvery = 3000, SendEvery = 100, LearnFor = 30000, FreeFor = 2000;
    const string Boeing = "044F:040A", Boeing34 = "044F:040B";
    static readonly Dictionary<int, string> found = new Dictionary<int, string>();      // the controllers there are: vendor:product
    static int scanned;
    static bool everScanned;

    // the buttons that are down, a bit each, by controller
    static Dictionary<string, uint> Devices()
    {
        int now = Environment.TickCount;
        if (!everScanned || unchecked(now - scanned) >= ScanEvery)
        {
            everScanned = true;
            scanned = now;
            found.Clear();
            for (int id = 0; id < 16; id++)
            {
                JoyCaps c = new JoyCaps();
                if (joyGetDevCapsW((IntPtr)id, ref c, Marshal.SizeOf(typeof(JoyCaps))) == 0) found[id] = c.Vendor.ToString("X4") + ":" + c.Product.ToString("X4");
            }
        }
        Dictionary<string, uint> all = new Dictionary<string, uint>();
        foreach (KeyValuePair<int, string> d in found)
        {
            JoyInfo i = new JoyInfo();
            i.Size = Marshal.SizeOf(typeof(JoyInfo));
            i.Flags = 0x80;                 // JOY_RETURNBUTTONS
            if (joyGetPosEx(d.Key, ref i) != 0) continue;
            uint b;
            all.TryGetValue(d.Value, out b);
            all[d.Value] = b | i.Buttons;
        }
        return all;
    }
    static Func<Dictionary<string, uint>> source = Devices;

    static string[] chosen;                 // left, right; null when there are none
    static readonly bool[] held = new bool[2];
    static readonly int[] sentAt = new int[2];      // when it was last sent
    static bool freeing, asked, decided;      // the levers are being brought back; the panel has asked; the ini has a word on it
    static int freeSince, idleAt;
    public static bool Set { get { return chosen != null; } }
    public static void Load()
    {
        string v = Settings.Get(Key);
        decided = v != null;
        string[] n = v == null ? new string[0] : v.Split(',');
        chosen = n.Length == 2 && n[0] != "" && n[1] != "" ? n : null;
    }
    public static void Clear() { LetGo(); chosen = null; decided = true; Settings.Set(Key, ""); }

    // choosing them: 1 waits for the left button, 2 for the right, 0 not at all
    public static int Learning;
    static string first;
    static bool justChosen;                 // the button just chosen is still down: it works from the next time on
    static int learnAt;
    static Dictionary<string, uint> before;
    public static void Learn() { LetGo(); Learning = 1; first = null; before = null; learnAt = Environment.TickCount; }
    public static void LearnStop() { Learning = 0; }

    static bool Down(Dictionary<string, uint> all, string button)
    {
        int i = button.LastIndexOf(':'), n;
        uint b;
        return i > 0 && int.TryParse(button.Substring(i + 1), out n) && n >= 0 && n < 32 && all.TryGetValue(button.Substring(0, i), out b) && (b >> n & 1) != 0;
    }

    // every frame; true when the prompt is to be drawn otherwise
    public static bool Tick(bool ready)
    {
        if (Learning == 0 && chosen == null)
        {
            if (decided || asked || !ready || B747.N("GROUND") < 0.5) return false;
            Dictionary<string, uint> there = source();
            if (!there.ContainsKey(Boeing) && !there.ContainsKey(Boeing34)) { asked = true; return false; }
            asked = true;
            Learn();
            return true;
        }
        Dictionary<string, uint> all = source();
        if (Learning > 0) return LearnTick(all);
        int now = Environment.TickCount;
        if (justChosen)
        {
            justChosen = Down(all, chosen[0]) || Down(all, chosen[1]);
            if (!justChosen) { freeing = true; freeSince = now; }
            return false;
        }
        for (int side = 0; side < 2; side++)
        {
            bool down = ready && Down(all, chosen[side]);
            if (down && !held[side])
            {
                // as the levers themselves, only from IDLE
                if (Lever(side) > 0.03) continue;
                held[side] = true;
                sentAt[side] = unchecked(now - SendEvery);
            }
            else if (!down && held[side]) { held[side] = false; Send(side, 0); freeing = true; freeSince = now; }
            // again and again, as the quadrant's own axis at IDLE sends 0 when it trembles; not against a lever pushed forward
            if (held[side] && Lever(side) <= 0.03 && unchecked(now - sentAt[side]) >= SendEvery) { sentAt[side] = now; Send(side, -B747.FullReverse); }
        }
        // a side without its button out of reverse, whatever put it there
        if (freeing && !held[0] && !held[1] && unchecked(now - freeSince) >= FreeFor) freeing = false;
        if (ready && (freeing || held[0] || held[1]) && unchecked(now - idleAt) >= SendEvery)
            for (int side = 0; side < 2; side++) if (!held[side] && Lowest(side) < -0.005) { idleAt = now; Send(side, 0); }
        return false;
    }

    static double Lever(int side) { return Math.Max(B747.Lever(side * 2 + 1), B747.Lever(side * 2 + 2)); }
    static double Lowest(int side) { return Math.Min(B747.Lever(side * 2 + 1), B747.Lever(side * 2 + 2)); }
    static void Send(int side, double raw) { for (int e = side * 2 + 1; e <= side * 2 + 2; e++) Sim.AppSend("THROTTLE" + e + "_SET", raw); }

    // the panel closes, or the buttons are changed
    public static void LetGo()
    {
        for (int side = 0; side < 2; side++) if (held[side]) { held[side] = false; Send(side, 0); }
    }

    static bool LearnTick(Dictionary<string, uint> all)
    {
        if (unchecked(Environment.TickCount - learnAt) > LearnFor) { Learning = 0; return true; }
        string pressed = null;
        if (before != null)
            foreach (KeyValuePair<string, uint> d in all)
            {
                uint was;
                if (!before.TryGetValue(d.Key, out was)) continue;      // just plugged in
                uint fresh = d.Value & ~was;
                for (int n = 0; n < 32 && pressed == null; n++) if ((fresh >> n & 1) != 0) pressed = d.Key + ":" + n;
            }
        before = all;
        if (pressed == null) return false;
        learnAt = Environment.TickCount;
        if (Learning == 1) { first = pressed; Learning = 2; return true; }
        chosen = new[] { first, pressed };
        decided = true;
        Settings.Set(Key, first + "," + pressed);
        justChosen = true;
        Learning = 0;
        return true;
    }

    // the prompt over the panel while they are chosen
    public static void Draw(Graphics g)
    {
        if (Learning == 0) return;
        A380.Box(g, new RectangleF(1180, 450, 640, 150), 12, Color.FromArgb(244, 16, 18, 22), Color.FromArgb(0x20, 0xCE, 0xFF), 2.5f);
        G1000.Text(g, Learning == 1 ? "왼쪽 리버스 버튼을 누르세요 (1, 2번 엔진)" : "오른쪽 리버스 버튼을 누르세요 (3, 4번 엔진)", 1500, 505, 27, Color.White, "Malgun Gothic", FontStyle.Bold);
        G1000.Text(g, "Esc: 취소", 1500, 556, 19, Color.FromArgb(170, 178, 188), "Malgun Gothic", FontStyle.Regular);
    }
}

// The 747's window, in logical units (1920 x 1080) scaled to the window with the aspect kept.
class B747Form : PanelWindow
{
    const string Keys_ = "b747.";        // its keys in MSFS_PAP.ini
    const int WheelKeep = 1500, WheelQuick = 60, WheelRest = 250;     // ms, as the A320's levers have them (Pedestal)
    float k = 1, ox, oy;                 // logical -> client pixels: x * k + ox
    Bitmap background;
    bool paintedReady, paintedConnected;
    Dictionary<string, object> painted;  // the values last drawn
    bool sync = true;                    // the 1-4 lamp: the levers move together
    B747.Part hot, down;                 // the control under the pointer; the one being operated
    int hotE, downE, lost;               // their engines; frames with the button found up while operating
    bool clickUp;                        // a light switch pressed on its upper half
    float grab, takenX, takenY;          // the pointer from the control's middle, and where it was, when it was taken
    bool moved;                          // it has been dragged since
    double sent;                         // the lever or speed brake position last asked for
    int flaps;                           // the flap position last asked for
    int light;                           // a light switch's position last asked for; or the autobrake's, the seat belts', the gear lever's (1 DN), a fuel switch's (1 RUN), the parking brake's (1 set), a TCAS knob's
    bool wasRun;                         // the fuel switch was at RUN at the first click
    int khz;                             // the standby frequency last asked for
    // the mouse wheel: the control, how far towards the next notch, when it last turned and moved, the way it is stopped
    B747.Part wheelPart;
    int wheelE, wheel, wheelAt, wheelMoved, wheelStop;

    static bool Ready { get { return Feed.Connected && B747.Found; } }

    public B747Form()
    {
        Text = PanelApp.Name + " - B747";
        if (PanelApp.AppIcon != null) Icon = PanelApp.AppIcon;
        BackColor = Color.Black;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(480, 300);
        popups = new Popups(this);
        TitleStrip strip = new TitleStrip(this);
        FormClosed += delegate { strip.Dispose(); };

        ContextMenuStrip menu = new ContextMenuStrip();
        fullItem = new ToolStripMenuItem("전체 화면 (F11)", null, delegate { SetFullScreen(!fullScreen); });
        menu.Items.Add(fullItem);
        menu.Items.Add(new ToolStripMenuItem("팝업창 모두 풀기", null, delegate { popups.ReleaseAll(); }));
        menu.Items.Add(new ToolStripMenuItem("리버스 버튼 지정...", null, delegate { ReverseButtons.Learn(); Activate(); Redraw(); }));
        ToolStripMenuItem noButtons = new ToolStripMenuItem("리버스 버튼 지정 해제", null, delegate { ReverseButtons.Clear(); });
        menu.Items.Add(noButtons);
        menu.Opening += delegate { noButtons.Enabled = ReverseButtons.Set; };
        ReverseButtons.Load();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("기체 선택", null, delegate { BackToPicker(); }));
        menu.Items.Add(new ToolStripMenuItem("끝내기", null, delegate { Close(); }));
        ContextMenuStrip = menu;

        LoadSettings();
        Timer frame = new Timer();
        frame.Interval = 33;
        frame.Tick += delegate
        {
            if (Ready) B747.BeltTick();
            if (ReverseButtons.Tick(Ready)) Redraw();
            // the trims: held, or let go
            if (B747.Rudder.Tick(down == B747.Part.Trim) | B747.Roll.Tick(down == B747.Part.Roll) | B747.StabTick(down == B747.Part.Stab) | B747.Looks()) Redraw();
            // a release that never came
            if (down != B747.Part.None && (MouseButtons & MouseButtons.Left) == 0 && ++lost > 6) Release();
            if (Ready != paintedReady || Feed.Connected != paintedConnected) Invalidate();
            else if (Ready && !ReferenceEquals(painted, Feed.Values)) Redraw();
        };
        frame.Start();
        Timer saveSoon = new Timer();
        saveSoon.Interval = 1000;
        saveSoon.Tick += delegate { saveSoon.Stop(); SaveSettings(); };
        Move += delegate { popups.Follow(); saveSoon.Stop(); saveSoon.Start(); };
        Resize += delegate
        {
            // maximized some other way (dragged to the top edge): full screen instead
            if (WindowState == FormWindowState.Maximized && !fullScreen && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { if (WindowState == FormWindowState.Maximized) SetFullScreen(true); });
            Relayout();
            popups.Follow();
            saveSoon.Stop(); saveSoon.Start();
        };
        Activated += delegate { popups.Raise(); };
        Deactivate += delegate { Release(); B747.TypeStop(); Redraw(); };
        FormClosing += delegate
        {
            Release();
            ReverseButtons.LearnStop();
            ReverseButtons.LetGo();
            B747.Rudder.LetGo();
            B747.Roll.LetGo();
            B747.StabLetGo();
            B747.TypeStop();
            SaveSettings();
            if (ToPicker) popups.HandOver();
            popups.ReleaseAll();
        };
        FormClosed += delegate { frame.Dispose(); saveSoon.Dispose(); };
        KeyPress += (s, e) => { if (B747.Typed != null) { B747.Type(e.KeyChar); e.Handled = true; Redraw(); } };
        KeyDown += (s, e) =>
        {
            if (B747.Typed != null && (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter))
            {
                if (e.KeyCode == Keys.Enter) B747.TypeEnter(); else B747.TypeStop();
                e.Handled = e.SuppressKeyPress = true;
                Redraw();
            }
            else if (e.KeyCode == Keys.Escape && ReverseButtons.Learning > 0) { ReverseButtons.LearnStop(); e.Handled = true; Redraw(); }
            else if (e.KeyCode == Keys.F11) SetFullScreen(!fullScreen);
            else if (e.KeyCode == Keys.Escape && fullScreen) SetFullScreen(false);
        };
        Relayout();
    }

    // ---------------------------------------------------------------- layout
    protected override void Relayout()
    {
        Size c = ClientSize;
        if (c.Width < 1 || c.Height < 1) return;
        k = Math.Min(c.Width / B747.W, c.Height / B747.H);
        ox = (float)Math.Round((c.Width - B747.W * k) / 2);
        oy = (float)Math.Round((c.Height - B747.H * k) / 2);
        if (background != null) { background.Dispose(); background = null; }
        Invalidate();
    }

    public override bool SlotShown(int i) { return true; }
    // 2 logical px inside the dividing lines
    public override Rectangle SlotScreenRect(int i)
    {
        const float cell = B747.DISP / 2;
        int col = i % 2, row = i / 2;
        Rectangle r = ClientRect(RectangleF.FromLTRB(col * (cell + 2), row * (cell + 2), (col + 1) * cell - 2 * (1 - col), (row + 1) * cell - 2 * (1 - row)));
        return new Rectangle(PointToScreen(r.Location), r.Size);
    }

    // The pop-outs' titles: the instrument's name and its index, WTB748_PFD_1 and WTB748_MFD_1 .. 4: the captain's ND, the
    // first officer's (no slot), the upper and the lower EICAS.
    public override int SlotFor(string title)
    {
        string[] w = TitleWords(title);
        if (Array.IndexOf(w, "PFD") >= 0) return 0;
        int m = Array.IndexOf(w, "MFD");
        if (m < 0 || m + 1 >= w.Length) return -1;
        return w[m + 1] == "1" ? 1 : w[m + 1] == "3" ? 2 : w[m + 1] == "4" ? 3 : -1;
    }

    Rectangle ClientRect(RectangleF r)
    {
        int x0 = Px(ox + r.Left * k), y0 = Px(oy + r.Top * k);
        return new Rectangle(x0, y0, Px(ox + r.Right * k) - x0, Px(oy + r.Bottom * k) - y0);
    }
    void Redraw() { Invalidate(ClientRect(B747.Live)); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (background == null)
        {
            background = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
            using (Graphics b = Graphics.FromImage(background))
            {
                b.Clear(Color.Black);
                G1000.Quality(b);
                b.TranslateTransform(ox, oy);
                b.ScaleTransform(k, k);
                B747.DrawBack(b);
            }
        }
        painted = Feed.Values;
        g.DrawImageUnscaled(background, 0, 0);
        G1000.Quality(g);
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(k, k);
        bool busy = down != B747.Part.None;
        B747.Draw(g, sync, busy ? down : hot, busy ? downE : hotE);
        ReverseButtons.Draw(g);
        g.ResetTransform();
        paintedConnected = Feed.Connected;
        paintedReady = Ready;
        if (paintedReady) return;
        using (SolidBrush b = new SolidBrush(Color.FromArgb(0xD8, 0, 0, 0))) g.FillRectangle(b, ClientRectangle);
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(k, k);
        G1000.Text(g, paintedConnected ? "WAITING FOR THE 747-8" : "WAITING FOR MSFS2020", B747.W / 2, 520, 42, Color.WhiteSmoke);
        G1000.Text(g, PanelApp.Name + " - B747 (Salty 747-8i)", B747.W / 2, 574, 22, Color.FromArgb(0x20, 0xCE, 0xFF));
        g.ResetTransform();
    }

    // ---------------------------------------------------------------- the levers
    // lever e, or all four when they move together, to v: 0 .. 1 forward, 0 .. -1 reverse
    void Thrust(int e, double v)
    {
        if (Math.Abs(v - sent) < 0.002) return;
        sent = v;
        SendThrust(e, v);
    }
    void SendThrust(int e, double v)
    {
        for (int i = 1; i <= 4; i++) if (sync || i == e) Sim.AppSend("THROTTLE" + i + "_SET", Math.Round(v * (v < 0 ? B747.FullReverse : 16384)));
    }

    // a reverse lever goes only with the levers it moves at IDLE
    bool AtIdle(int e)
    {
        for (int i = 1; i <= 4; i++) if ((sync || i == e) && B747.Lever(i) > 0.01) return false;
        return true;
    }

    static double Snap(double v, double range, params double[] at)
    {
        foreach (double a in at) if (Math.Abs(v - a) < range) return a;
        return v;
    }

    void SetBrake(double raw)
    {
        if (raw < B747.ArmFrom) raw = 0;
        else if (raw <= B747.ArmTo) raw = B747.ArmAt;
        else raw = Snap(raw, 350, B747.Quarter(1), B747.Quarter(2), B747.Quarter(3), B747.Up);
        if (raw != sent && (Math.Abs(raw - sent) > 60 || raw == 0 || raw == B747.Up)) { sent = raw; Sim.AppSend("SPOILERS_SET", Math.Round(raw)); }
    }

    void SetFlaps(int n)
    {
        n = Math.Max(0, Math.Min(B747.LastFlap, n));
        while (flaps < n) { flaps++; Sim.AppSend("FLAPS_INCR", 0); }
        while (flaps > n) { flaps--; Sim.AppSend("FLAPS_DECR", 0); }
    }

    void SetLight(int e, int to)
    {
        B747.Light l = B747.Lights[e - 1];
        to = Math.Max(0, Math.Min(l.Last, to));
        if (to == light) return;
        light = to;
        l.Set(to);
    }

    // as the cockpit's lever, not to UP on the ground
    void SetGear(int to)
    {
        if (to == light || to == 0 && B747.N("GROUND") > 0.5) return;
        light = to;
        Sim.AppSend(to == 1 ? "GEAR_DOWN" : "GEAR_UP", 0);
    }

    void SetSeat(int to)
    {
        to = Math.Max(0, Math.Min(2, to));
        light = to;
        B747.Seat = to;
    }

    void SetPark(int to)
    {
        if (to == light) return;
        light = to;
        Sim.AppSend("PARKING_BRAKE_SET", to);
    }

    void SetFuel(int e, int to)
    {
        if (to == light) return;
        light = to;
        Sim.AppSend(to == 1 ? "FUELSYSTEM_VALVE_OPEN" : "FUELSYSTEM_VALVE_CLOSE", e + 4);
    }

    // the TCAS panel's knobs, by the cockpit's, which set what goes with a position
    void SetTcas(B747.Part part, int to)
    {
        to = Math.Max(0, Math.Min(part == B747.Part.Mode ? 4 : 2, to));
        if (to == light) return;
        light = to;
        Sim.AppSend(part == B747.Part.Mode ? "B:AIRLINER_ATC_Mode" : "B:AIRLINER_Atc_airspace_selector_knob", to);
    }

    void SetAuto(int to)
    {
        to = Math.Max(0, Math.Min(7, to));
        if (to == light) return;
        light = to;
        B747.AutoBrake = to;
        Redraw();
    }

    // ---------------------------------------------------------------- the mouse
    PointF Logical(Point c) { return new PointF((c.X - ox) / k, (c.Y - oy) / k); }

    void SetHot(B747.Part part, int e)
    {
        if (part == hot && e == hotE) return;
        hot = part; hotE = e;
        Cursor = part != B747.Part.None ? Cursors.Hand : Cursors.Default;
        Redraw();
    }

    protected override void OnMouseDown(MouseEventArgs m)
    {
        base.OnMouseDown(m);
        if (m.Button != MouseButtons.Left || down != B747.Part.None || !Ready) return;
        PointF p = Logical(m.Location);
        int e;
        B747.Part part = B747.At(p, out e);
        bool typing = B747.Typed != null;
        if (typing)
        {
            if (!B747.TypedCode && part == B747.Part.Swap) B747.TypeEnter();      // what is typed goes to standby first; the next click swaps
            else if (B747.TypedCode ? part != B747.Part.Code : part != B747.Part.Tune && part != B747.Part.TypeIn) { B747.TypeStop(); typing = false; }
            Redraw();
        }
        if (part == B747.Part.None) return;
        down = part; downE = e;
        lost = 0;
        moved = false;
        takenX = p.X; takenY = p.Y;
        Capture = true;
        wheelPart = B747.Part.None;
        switch (part)
        {
            case B747.Part.Lever: grab = p.Y - B747.LeverY(e); sent = B747.Lever(e); break;
            case B747.Part.Reverse: grab = p.Y - B747.ReverseY(e); sent = B747.Lever(e); break;
            case B747.Part.Sync: sync = !sync; break;
            case B747.Part.SpeedBrake: grab = p.Y - B747.BrakeY; sent = B747.Brake; break;
            case B747.Part.Flaps: grab = p.Y - B747.FlapsY; flaps = B747.Flaps; break;
            case B747.Part.Light: light = B747.Lights[e - 1].Pos; clickUp = B747.Upper(p); break;
            case B747.Part.Gear: grab = p.Y - B747.GearY; light = B747.GearDown ? 1 : 0; break;
            case B747.Part.AutoBrake: light = B747.AutoBrake; if (e > 0) SetAuto(e - 1); break;
            case B747.Part.Park: light = B747.Parked ? 1 : 0; break;
            case B747.Part.Seat: light = B747.Seat; if (e > 0) SetSeat(e - 1); break;
            case B747.Part.Trim: B747.Rudder.Take(e == 1 ? -1 : 1); break;
            case B747.Part.TrimZero: B747.Rudder.Zero(); break;
            case B747.Part.Roll: B747.Roll.Take(e == 1 ? -1 : 1); break;
            case B747.Part.RollZero: B747.Roll.Zero(); break;
            case B747.Part.Stab: B747.StabTurn(e == 1 ? -1 : 1); break;
            case B747.Part.Disengage: B747.DisengagePress(); Sim.AppSend("AUTOPILOT_OFF", 0); break;
            case B747.Part.Airspace: light = B747.Airspace; if (e > 0) SetTcas(part, e - 1); break;
            case B747.Part.Mode: light = B747.Mode; if (e > 0) SetTcas(part, e - 1); break;
            case B747.Part.Code: if (!typing) B747.TypeStart(true); break;
            case B747.Part.Fuel:
                light = B747.Run(e) ? 1 : 0;
                if (m.Clicks >= 2) { if (wasRun) SetFuel(e, 0); wasRun = false; }
                else { wasRun = light == 1; SetFuel(e, 1); }
                break;
            case B747.Part.Tune: case B747.Part.TypeIn: if (!typing) B747.TypeStart(false); break;
            case B747.Part.Swap: if (!typing) Sim.AppSend(B747.Radio == 1 ? "COM_STBY_RADIO_SWAP" : "COM" + B747.Radio + "_RADIO_SWAP", 0); break;
            case B747.Part.Vhf: B747.Radio = e > 0 ? e : B747.Radio % 3 + 1; break;
            case B747.Part.Mic: Sim.AppSend("PILOT_TRANSMITTER_SET", e - 1); break;
        }
        Redraw();
    }

    protected override void MouseMoved(Point c, bool leftDown)
    {
        PointF p = Logical(c);
        if (down != B747.Part.None)
        {
            if (!leftDown) { Release(); return; }     // the release was missed
            lost = 0;
            if (down == B747.Part.AutoBrake || down == B747.Part.Seat || down == B747.Part.Airspace || down == B747.Part.Mode)
            {
                // the knob: a position every 20 px to the side
                if (downE == 0 && Math.Abs(p.X - takenX) >= 20)
                {
                    int to = light + Math.Sign(p.X - takenX);
                    if (down == B747.Part.Seat) SetSeat(to); else if (down == B747.Part.AutoBrake) SetAuto(to); else SetTcas(down, to);
                    takenX = p.X;
                }
                return;
            }
            // a trim held: turned the other way when the pointer goes back
            if (down == B747.Part.Trim || down == B747.Part.Roll || down == B747.Part.Stab)
            {
                bool stab = down == B747.Part.Stab;
                float at = stab ? p.Y : p.X, far = stab ? takenY : takenX;
                int dir = downE == 1 ? -1 : 1;
                if ((at - far) * dir > 0) far = at;
                else if ((far - at) * dir >= 10)
                {
                    far = at;
                    downE = 3 - downE;
                    if (stab) B747.StabTurn(-dir); else (down == B747.Part.Trim ? B747.Rudder : B747.Roll).Turn(-dir);
                    Redraw();
                }
                if (stab) takenY = far; else takenX = far;
                return;
            }
            if (Math.Abs(p.Y - takenY) > 2) moved = true;     // from now on it follows, back to where it was too
            if (!moved) return;
            float y = p.Y - grab;
            switch (down)
            {
                case B747.Part.Lever: Thrust(downE, Snap(B747.LeverAt(y), 0.012, 0, 1)); break;
                case B747.Part.Reverse: if (AtIdle(downE)) Thrust(downE, -Snap(B747.ReverseAt(y), 0.05, 0, B747.Interlock, 1)); break;
                case B747.Part.SpeedBrake: SetBrake(B747.BrakeAt(y)); break;
                case B747.Part.Light:
                    // a position every 16 px, from where it was when last moved
                    if (Math.Abs(p.Y - takenY) >= 16) { SetLight(downE, light + Math.Sign(p.Y - takenY)); takenY = p.Y; }
                    break;
                case B747.Part.Flaps: SetFlaps(B747.FlapsAt(y)); break;
                case B747.Part.Gear: SetGear(B747.GearAt(y) ? 1 : 0); break;
                case B747.Part.Park:
                    if (Math.Abs(p.Y - takenY) >= 14) { SetPark(p.Y > takenY ? 1 : 0); takenY = p.Y; }
                    break;
                case B747.Part.Fuel:
                    if (Math.Abs(p.Y - takenY) >= 18) { SetFuel(downE, p.Y < takenY ? 1 : 0); takenY = p.Y; }
                    break;
            }
            return;
        }
        int e = 0;
        SetHot(Ready ? B747.At(p, out e) : B747.Part.None, e);
    }

    protected override void OnMouseUp(MouseEventArgs m)
    {
        base.OnMouseUp(m);
        if (m.Button != MouseButtons.Left) return;
        // a click on a light switch: to its other position, BEACON one towards where it was clicked
        if (down == B747.Part.Light && !moved) SetLight(downE, B747.Lights[downE - 1].Three ? light + (clickUp ? -1 : 1) : 1 - light);
        if (down == B747.Part.Park && !moved) SetPark(1 - light);
        // out of reverse: by a click, or dragged back, which is sent once more in case the last one was lost
        if (down == B747.Part.Reverse && B747.Lever(downE) < -0.005 && (!moved || sent == 0)) { sent = 0; SendThrust(downE, 0); }
        Release();
    }

    void Release()
    {
        if (down == B747.Part.None) return;
        B747.DisengageUp();
        if (down == B747.Part.Trim) B747.Rudder.Released();
        if (down == B747.Part.Roll) B747.Roll.Released();
        down = B747.Part.None;
        downE = 0;
        Capture = false;
        Redraw();
    }

    protected override void OnMouseLeave(EventArgs m)
    {
        base.OnMouseLeave(m);
        if (down == B747.Part.None) SetHot(B747.Part.None, 0);
    }

    protected override void OnMouseWheel(MouseEventArgs m)
    {
        base.OnMouseWheel(m);
        if (down != B747.Part.None || !Ready) return;
        int e, now = Environment.TickCount, since = unchecked(now - wheelAt);
        B747.Part part = B747.WheelAt(Logical(m.Location), out e);
        if (part == B747.Part.None) return;
        if (part != wheelPart || e != wheelE || since > WheelKeep)
        {
            // from here on what was asked for: the sim's reading lags behind
            wheelPart = part; wheelE = e;
            wheel = wheelStop = 0;
            sent = part == B747.Part.Lever ? B747.Lever(e) : B747.Brake;
            flaps = B747.Flaps;
            if (part == B747.Part.Light) light = B747.Lights[e - 1].Pos;
            else if (part == B747.Part.Gear) light = B747.GearDown ? 1 : 0;
            else if (part == B747.Part.AutoBrake) light = B747.AutoBrake;
            else if (part == B747.Part.Seat) light = B747.Seat;
            else if (part == B747.Part.Park) light = B747.Parked ? 1 : 0;
            else if (part == B747.Part.Trim) B747.Rudder.Start();
            else if (part == B747.Part.Roll) B747.Roll.Start();
            else if (part == B747.Part.Airspace) light = B747.Airspace;
            else if (part == B747.Part.Mode) light = B747.Mode;
            else if (part == B747.Part.Tune) khz = B747.Standby;
            since = WheelKeep;
            wheelMoved = unchecked(now - 1000);
        }
        if ((long)wheel * m.Delta < 0) wheel = 0;     // turned back
        wheel += m.Delta;
        int n = wheel / 120, d = Math.Sign(n);
        wheel -= n * 120;
        if (d == 0) return;
        wheelAt = now;
        if (part == B747.Part.Lever)
        {
            for (n = Math.Abs(n); n > 0; n--)
            {
                if (wheelStop == d && since < WheelRest) return;
                double step = since < WheelQuick ? 0.05 : 0.02, to;
                if (sent < -0.002) to = d > 0 ? 0 : sent;
                else to = Math.Max(0, Math.Min(1, d > 0 ? (Math.Floor(sent / step + 0.01) + 1) * step : (Math.Ceiling(sent / step - 0.01) - 1) * step));
                wheelStop = to == 0 ? d : 0;
                Thrust(e, to);
                since = 0;
            }
            return;
        }
        if (part == B747.Part.Tune)
        {
            B747.TypeStop();
            for (n = Math.Abs(n); n > 0; n--) khz = B747.Tuned(khz, d, e == 1, since < WheelQuick);
            B747.SetStandby(khz);
            return;
        }
        if (part == B747.Part.Stab) { B747.StabTurn(-d); return; }      // up is the switch's upper half, nose down
        if (part == B747.Part.Trim || part == B747.Part.Roll) { (part == B747.Part.Trim ? B747.Rudder : B747.Roll).Nudge(d, Math.Abs(n) * 0.2); return; }
        // few positions: one per 150 ms; up is towards the top, DN, flaps 0 and a light's OFF
        if (unchecked(now - wheelMoved) < 150) return;
        wheelMoved = now;
        if (part == B747.Part.Flaps) { SetFlaps(flaps - d); return; }
        if (part == B747.Part.Light) { SetLight(e, light - d); return; }
        if (part == B747.Part.Gear) { SetGear(d > 0 ? 0 : 1); return; }
        if (part == B747.Part.AutoBrake) { SetAuto(light + d); return; }
        if (part == B747.Part.Seat) { SetSeat(light + d); return; }
        if (part == B747.Part.Airspace || part == B747.Part.Mode) { SetTcas(part, light + d); return; }
        if (part == B747.Part.Park) { SetPark(d > 0 ? 0 : 1); return; }
        double[] stops = { 0, B747.ArmAt, B747.Quarter(1), B747.Quarter(2), B747.Quarter(3), B747.Up };
        if (d < 0) { foreach (double s in stops) if (s > sent + 60) { SetBrake(s); return; } }
        else for (int i = stops.Length - 1; i >= 0; i--) if (stops[i] < sent - 60) { SetBrake(stops[i]); return; }
    }

    // ---------------------------------------------------------------- settings
    // until it has its own, the window opens where the A320's was
    void LoadSettings()
    {
        Rectangle b = new Rectangle(100, 100, 1440, 850);
        string at = Settings.Get(Keys_ + "bounds") ?? Settings.Get("bounds"), full = Settings.Get(Keys_ + "fullscreen") ?? Settings.Get("fullscreen");
        if (at != null)
        {
            string[] n = at.Split(',');
            int x, y, w, h;
            if (n.Length == 4 && int.TryParse(n[0], out x) && int.TryParse(n[1], out y) && int.TryParse(n[2], out w) && int.TryParse(n[3], out h))
            {
                Rectangle r = new Rectangle(x, y, w, h);
                if (OnScreen(r)) b = r;
            }
        }
        Bounds = b;
        normalBounds = b;
        if (full == "1") Load += delegate { SetFullScreen(true); };
    }

    void SaveSettings()
    {
        Rectangle b = fullScreen ? normalBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
        Settings.Set(Keys_ + "bounds", b.X + "," + b.Y + "," + b.Width + "," + b.Height, Keys_ + "fullscreen", fullScreen ? "1" : "0");
    }
}
