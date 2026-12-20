// Copyright (c) 2026 github.com/tr43wq. All rights reserved. Free to use; see LICENSE for the terms.
// MSFS_PAP (MSFS Panel and Pedestal): a stand-alone panel window for aircraft in MSFS 2020. The whole app is this
// one file; build.cmd compiles it (C# 5, .NET Framework 4, x64) into a single exe, MSFS_PAP.exe, that carries the
// SimConnect libraries. It opens the panel of the aircraft opened last, or first a picker of the aircraft it has
// panels for (only the A320 so far); a panel goes back to the picker from its menu or from the button strip of
// full screen. The start (PanelApp .. AircraftPicker) and Native are common to all aircraft; the rest is the A320's.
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
//   window           Feed, PanelForm, Ghost, TitleStrip, Art, Painter, Pedestal (drawing the column)
//   controls         Pedestal (the controls under the mouse), ThrottleMap
//   overhead         Overhead: the overhead strip's switches and keys
//   pop-out windows  Popups, DragOut, Native
//   sim              Vars, Sim: SimConnect, the values read and the commands sent
//   art              A320Art: the images of the column and the overhead strip, drawn when the app starts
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
// as PanelForm, Feed / Sim and A320Art are the A320's) and an entry here.
static class Aircrafts
{
    public static readonly Aircraft[] All =
    {
        new Aircraft
        {
            Maker = "AIRBUS", Model = "A320", Addon = "FlyByWire A32NX", Platform = "MSFS 2020",
            Open = delegate
            {
                Feed.Start();
                PanelForm f = new PanelForm();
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
        Write(g, a.Model, x - 3, r.Top + 82, 56, Ink, false, Num, false);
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

    public static void Start()
    {
        if (thread != null) return;
        Sim.AppInit();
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

// The layout works in logical units (1920 x 1080 for the full layout), scaled to the window with the aspect kept.
class PanelForm : Form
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
    readonly Popups popups;
    readonly ToolStripMenuItem fullItem, sideItem;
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
    bool fullScreen;
    Rectangle normalBounds;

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
    void Relayout()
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
    public bool SlotShown(int i) { int col, row; return SlotCell(i, out col, out row); }

    // a display slot in screen pixels, 2 logical px inside the dividing lines; empty if it is not shown
    public Rectangle SlotScreenRect(int i)
    {
        int col, row;
        if (!SlotCell(i, out col, out row)) return Rectangle.Empty;
        float x = DispX + col * CellW, y = row * CELL_H;
        int x0 = Px(ox + (x + (col > 0 ? 2 : 0)) * k), x1 = Px(ox + (x + CellW - (col < GridCols - 1 ? 2 : 0)) * k);
        int y0 = Px(oy + (y + (row > 0 ? 2 : 0)) * k), y1 = Px(oy + (y + CELL_H - (row < GridRows - 1 ? 2 : 0)) * k);
        Point p = PointToScreen(new Point(x0, y0));
        return new Rectangle(p.X, p.Y, x1 - x0, y1 - y0);
    }
    public bool IsShown { get { return Visible && WindowState != FormWindowState.Minimized; } }
    public bool FullScreen { get { return fullScreen; } }
    static int Px(float v) { return (int)Math.Round(v); }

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
    static bool Changed(HashSet<string> keys, Dictionary<string, object> a, Dictionary<string, object> b)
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

    // Moves come here from WndProc with the button state the message carries. The carried panel follows the
    // pointer both ways: up and down it takes another place in the column; held near the other end of the
    // window (its centre in the far third) it takes the whole column to that side.
    void MouseMoved(Point c, bool leftDown)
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

    // the wheel over an overhead switch moves it one position
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        PointF l = Logical(e.Location);
        if (InStrip(l) && Feed.Connected && e.Delta != 0) Overhead.Wheel(StripLocal(l), e.Delta > 0, Feed.Values);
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

    // ---------------------------------------------------------------- window state
    // Full screen: no title bar, the whole monitor including the taskbar's strip. The window is kept on top
    // (with the snapped pop-outs above it), else the taskbar comes back over it whenever another window,
    // such as the sim, is clicked.
    void SetFullScreen(bool on)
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
        if ((m.Msg >= 0x0100 && m.Msg <= 0x0109) || (m.Msg >= 0x0200 && m.Msg <= 0x020E) || m.Msg == 0x02A3) touched = true;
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
        // keep the window on a connected screen
        bool onScreen = false;
        foreach (Screen s in Screen.AllScreens) if (s.WorkingArea.IntersectsWith(b)) onScreen = true;
        if (!onScreen || b.Width < 200 || b.Height < 150) b = new Rectangle(100, 100, 1280, 720);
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

    // closed to go back to the aircraft picker (Aircrafts reads it once the window has closed)
    public bool ToPicker { get; private set; }
    public void BackToPicker() { ToPicker = true; Close(); }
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
    readonly PanelForm panel;
    readonly Timer timer = new Timer();
    readonly Rectangle[] buttons = new Rectangle[3];  // 0 window mode, 1 close, 2 back to the aircraft picker
    int hot = -1, rest, away;

    public TitleStrip(PanelForm panel)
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
        Rectangle band = new Rectangle(b.Left, b.Top, b.Width, Math.Max(28, (int)Math.Round(b.Height * 0.037)));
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
    readonly Dictionary<string, Bitmap> source = A320Art.RenderAll();
    readonly Dictionary<string, Bitmap> scaled = new Dictionary<string, Bitmap>();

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
    const float GEAR_LX = 366, GEAR_UP_Y = 984, GEAR_DN_Y = 1040, PB_X = 220, PB_Y = 760, PB_KNOB = 120, BG_X = 498, BG_Y = 1010, BG_R = 44;
    const float RUD_X = 92, RUD_Y = 580, RK_X = 242, RK_Y = 604, RK_R = 26, RK_S = 60, RK_TURN = 35;
    const float RAD_Y = 846, RAD_H = 40, RAD_W = 110, RAD_ACT_X = 76, RAD_STBY_X = 248, RAD_SW_X = 162, RAD_SW_W = 48;
    const float RMP_KW = 60, RMP_KH = 30, RMP_X0 = 52, RMP_DX = 73, RMP_Y1 = 916, RMP_Y2 = 962;
    // the STBY NAV row under them: NAV, VOR, ILS, GLS, MLS, ADF (key width, first centre, step, centre y)
    internal const float NAV_KW = 42, NAV_X0 = 42, NAV_DX = 48, RMP_Y3 = 1026;
    // section 2, left of the parking brake: the TCAS panel's TRAFFIC selector (THRT, ALL, ABV, BLW): centre, the
    // pointer knob's size, the angles of its positions (degrees clockwise from up)
    internal const float TFC_X = 85, TFC_Y = 764, TK_S = 50;   // TK_S: the knob (and its seat), its legends round it
    // the transponder (XPDR) code window over the TRAFFIC selector, its legend above it: centre x, top, width, height
    internal const float XP_X = 85, XP_Y = 668, XP_W = 110, XP_H = 40;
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

    static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }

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

    // thrust lever y: same piecewise mapping as A320Art.ThrY() (REV FULL -20 .. TOGA 45)
    static float ThrY(double t)
    {
        t = Clamp(t, THR_REV_TLA, 45);
        return (float)(t >= 0 ? THR_Y0 - t * THR_K : THR_Y0 + t / THR_REV_TLA * (THR_REV_Y - THR_Y0));
    }

    // the moving parts of panel s; the caller sets p.Dy to where the panel is
    public static void Draw(Painter p, int s)
    {
        if (s == 0) Thrust(p); else if (s == 1) Middle(p); else Lower(p);
        DrawGrip(p, s);
    }

    static void Thrust(Painter p)
    {
        // thrust levers with their detent text
        for (int e = 1; e <= 2; e++)
        {
            float x = e == 1 ? THR_LX : THR_RX, y = ThrY(p.N("TLA_" + e));
            p.Img("thr_handle", OX + x - 60, y - 22, 120, 44);
            p.Text(p.S("TLA_" + e + "_TEXT"), OX + x - 60, y - 11, 120, 22, 16, Cyan, 1);
        }
        // ENG MODE selector: 0 CRANK, 1 NORM, 2 IGN START
        int mode = (int)Math.Round(p.N("ENG_MODE"));
        p.ImgRot("mode_knob", OX + 320 - 42, 72 - 42, 84, 84, mode == 0 ? -50 : (mode == 2 ? 50 : 0));
        // lamps: 1+2 (the levers move together, this app's setting) and A/THR (lit while A/THR is engaged, armed or active)
        Lamp(p, SYNC_Y, "1+2", SyncOn);
        Lamp(p, ATHR_Y, "A/THR", p.N("ATHR_STATUS") > 0.5);
        Trim(p);
        // ENG MASTER 1 / 2: square lamps, ON (green) over OFF (white), the one that holds lit
        for (int e = 1; e <= 2; e++)
        {
            bool on = p.B("ENG_MASTER_" + e);
            float x0 = OX + (e == 1 ? ENGM_LX : ENGM_RX) - ENGM_S / 2, y0 = ENGM_Y - ENGM_S / 2;
            p.Text("ON", x0, y0, ENGM_S, ENGM_S / 2, 16, on ? Green : DarkGreen, 1);
            p.Text("OFF", x0, y0 + ENGM_S / 2, ENGM_S, ENGM_S / 2, 16, on ? OffDark : OffLit, 1);
        }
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

    static void Lamp(Painter p, float y, string word, bool on)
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
        // rudder trim
        p.Text(p.S("RUD_TRIM_TEXT"), OX + RUD_X - 62, RUD_Y, 124, 48, 32, Lcd, 1);
        p.ImgRot("rud_knob", OX + RK_X - RK_S / 2, RK_Y - RK_S / 2, RK_S, RK_S, rudDir * RK_TURN);
        // parking brake: needle at 0 deg = OFF, 90 deg = ON
        p.ImgRot("park_knob", OX + PB_X - PB_KNOB / 2, PB_Y - PB_KNOB / 2, PB_KNOB, PB_KNOB, p.B("PARK_BRK") ? 90 : 0);
        // TCAS TRAFFIC: the selector's pointer
        p.ImgRot("tcas_knob", OX + TFC_X - TK_S / 2, TFC_Y - TK_S / 2, TK_S, TK_S, TfcAngles[TrafficPos(p.N("TCAS_TFC"))]);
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
    // read against the fixed index at TRIM_C. The window shows six degrees; what turns past it is clipped.
    static void Trim(Painter p)
    {
        float wt = TRIM_TOP + 3, wb = TRIM_BOT - 3, mh = 9, lh = TRIM_LBL_H;
        double t = p.N("TRIM_SCALE");
        float gap = TRIM_MARK_GAP, y0 = wt - mh;
        int count = (int)Math.Ceiling((wb - wt + mh) / gap) + 1;
        float span = count * gap, cw = TRIM_COV_X1 - TRIM_COV_X0;
        foreach (string side in new[] { "l", "r" })
        {
            bool left = side == "l";
            float wheel = left ? TRIM_WL : TRIM_WR;
            p.Clip(OX + (left ? TRIM_COV_X0 : 640 - TRIM_COV_X0 - cw), wt, cw, wb - wt);
            // rim marks, one per degree, wrapping round
            for (int i = 0; i < count; i++)
            {
                double y = y0 + (((i * gap + TRIM_C - mh / 2 - y0) + t * TRIM_K) % span + span) % span;
                p.Img("trim_mark", OX + wheel - 13, (float)y, 26, mh);
            }
            // scale line from the NOSE UP 13.5 stop to the NOSE DN 4 stop, the green takeoff range over it
            float u = At(TRIM_UP, t), d = At(TRIM_DN, t);
            if (d - u > 1) p.Rect(OX + Mx(left, TRIM_LINE_X - 1, 2), u, 2, d - u, ScaleLine);
            u = At(TRIM_BAND_UP, t); d = At(TRIM_BAND_DN, t);
            if (d - u > 1) p.Rect(OX + Mx(left, TRIM_LINE_X - TRIM_BAND_W / 2, TRIM_BAND_W), u, TRIM_BAND_W, d - u, TakeoffBand);
            // end marks and the numbers
            float lx = OX + Mx(left, TRIM_NUM_X, TRIM_LBL_W);
            p.Img("trim_end_" + side + "_up", lx, At(TRIM_UP, t) - TRIM_END_TICK_UP, TRIM_LBL_W, TRIM_END_H);
            p.Img("trim_end_" + side + "_dn", lx, At(TRIM_DN, t) - TRIM_END_TICK_DN, TRIM_LBL_W, TRIM_END_H);
            for (int deg = (int)TRIM_DN + 1; deg <= 13; deg++)
            {
                float y = At(deg, t);
                if (y + lh / 2 > wt && y - lh / 2 < wb)
                    p.Img("trim_lbl_" + side + "_" + (deg < 0 ? "m" + (-deg) : deg.ToString(CultureInfo.InvariantCulture)), lx, y - lh / 2, TRIM_LBL_W, lh);
            }
            p.NoClip();
        }
    }
    static float At(double deg, double trim) { return (float)(TRIM_C - (deg - trim) * TRIM_K); }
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
//   pitch trim      AXIS_ELEV_TRIM_SET from the trim wheel percentage (0 % = 4 DN .. 100 % = 13.5 UP)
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
// Positions are in ped_base units of the panel that was grabbed (the column's own coordinates).

static partial class Pedestal
{
    enum Ctl { None, Thrust1, Thrust2, SyncLamp, AthrLamp, ModeKnob, TrimL, TrimR, Master1, Master2, RudderTrim, RudKnob, ParkBrake, TcasTraffic, SpeedBrake, SbArmed, Xpdr, Flaps, ComSwap, ComAct, ComStby, AbLo, AbMed, AbMax, RmpVhf1, RmpVhf2, RmpVhf3, RmpLoad, RmpHf1, RmpHf2, RmpAm, RmpNav, RmpVor, RmpIls, RmpGls, RmpMls, RmpAdf, BrkFan, AntiSkid, Gear }

    static Ctl active = Ctl.None;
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
    static float Dist(PointF p, float x, float y) { return (float)Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y)); }
    static readonly float[] AbX = { 360, 432, 504 };   // the gear lights' and autobrake keys' centres

    // the control of panel s under p
    static Ctl HitTest(int s, PointF p, Dictionary<string, object> v)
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
        switch (HitTest(s, p, v))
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
        active = c;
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
                thr = ThrottleMap.Load();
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
        return true;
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
                if (m != cmdInt)
                {
                    cmdInt = m;
                    Sim.AppSend("L:XMLVAR_ENG_MODE_SEL", m);
                    if (m == 0) Sim.AppSend("TURBINE_IGNITION_SWITCH_SET", 0);   // CRANK
                    else { Sim.AppSend("TURBINE_IGNITION_SWITCH_SET1", m); Sim.AppSend("TURBINE_IGNITION_SWITCH_SET2", m); }
                }
                break;
            }
            case Ctl.TrimL: case Ctl.TrimR:
            {
                // the scale turns with the pointer: one degree per TRIM_K down is one degree more nose up
                double target = Clamp(Val(startValues, "TRIM_SCALE") + dy / TRIM_K, TRIM_DN, TRIM_UP);
                double pct = TrimPercent(target);
                if (double.IsNaN(cmdNum) || Math.Abs(pct - cmdNum) > 0.05)
                {
                    cmdNum = pct;
                    Sim.AppSend("AXIS_ELEV_TRIM_SET", pct / 100 * 16383 * 2 - 16383);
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
    public static void EndControl(PointF p, bool released)
    {
        Ctl c = active;
        active = Ctl.None;
        Sim.AppHold(null);
        rudDir = 0;   // the rudder trim knob springs back
        Sim.AppTrace("end " + c + (released ? " released" : " lost"));
        if (!released || HitTest(PanelOf(c), p, startValues) != c) return;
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
    readonly double[][] det = new double[3][];
    static readonly string[] Names = { "reverse", "reverse_idle", "idle", "climb", "flex_mct", "toga" };
    static readonly double[] Tla = { -20, -6, 0, 25, 35, 45 };
    static readonly double[] Defaults = { -1, -0.95, -0.85, -0.75, -0.55, -0.45, -0.05, 0.05, 0.45, 0.55, 0.95, 1 };

    public static ThrottleMap Load()
    {
        ThrottleMap m = new ThrottleMap();
        for (int k = 1; k <= 2; k++) m.det[k] = (double[])Defaults.Clone();
        string[] files = {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft Flight Simulator\Packages\flybywire-aircraft-a320-neo\work\ThrottleConfiguration.ini"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\Microsoft.FlightSimulator_8wekyb3d8bbwe\LocalState\packages\flybywire-aircraft-a320-neo\work\ThrottleConfiguration.ini") };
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
                        if (!int.TryParse(section.Substring(14), out k) || k < 1 || k > 2) continue;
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
    static int active = -1, startPos, cmdPos;
    static float grabY;

    // left button down at l: true when it grabbed a switch or holds a key down
    public static bool BeginControl(PointF l, Dictionary<string, object> v)
    {
        int i = At(l), ki = i < 0 ? KeyAt(l) : -1;
        Sim.AppTrace("down overhead at " + l.X + "," + l.Y + ": " + (i >= 0 ? Switches[i].Key : ki >= 0 ? Keys[ki].Id : "none"));
        if (ki >= 0) return PressKey(ki, l);
        if (i < 0) return false;
        active = i;
        grabY = l.Y;
        startPos = cmdPos = Shown(i, Num(v, "SW_" + Switches[i].Key));
        return true;
    }

    public static void DragControl(PointF l)
    {
        if (active < 0) return;
        int to = Math.Max(0, Math.Min(Switches[active].Pos.Length - 1, startPos + (int)Math.Round((l.Y - grabY) / POS_STEP)));
        if (to != cmdPos) { Move(active, cmdPos, to); cmdPos = to; }
    }

    public static void EndControl() { active = -1; ReleaseKey(); }

    public static void Wheel(PointF l, bool up, Dictionary<string, object> v)
    {
        int i = At(l);
        if (i < 0 || i == active) return;
        Sw s = Switches[i];
        int from = Shown(i, Num(v, "SW_" + s.Key)), to = Math.Max(0, Math.Min(s.Pos.Length - 1, from + (up ? -1 : 1)));
        if (to != from) Move(i, from, to);
    }

    static void Move(int i, int from, int to)
    {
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

    // the levers, the keys and the grip; the rest is ovhd_base, in the window's background
    public static void Draw(Painter p)
    {
        for (int i = 0; i < Switches.Length; i++)
        {
            Sw s = Switches[i];
            int pos = Shown(i, p.N("SW_" + s.Key));
            if (s.Pos.Length == 2 && pos == 1) pos = 2;
            p.Img(LeverImage(s.Kind, pos), s.X - LEVER_W / 2, s.Y - LEVER_H / 2, LEVER_W, LEVER_H);
        }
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
    readonly PanelForm form;
    readonly IntPtr[] slot = new IntPtr[4];
    readonly Dictionary<IntPtr, long> savedStyle = new Dictionary<IntPtr, long>();
    readonly Dictionary<IntPtr, Native.RECT> released = new Dictionary<IntPtr, Native.RECT>();
    readonly Dictionary<uint, bool> simPid = new Dictionary<uint, bool>();
    readonly Dictionary<IntPtr, Size> looseSize = new Dictionary<IntPtr, Size>();   // window size before snapping
    readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();       // placed by title only the first time
    readonly HashSet<IntPtr> floating = new HashSet<IntPtr>();   // loose ones we keep above the full-screen panel
    readonly Dictionary<IntPtr, Rectangle> lastGood = new Dictionary<IntPtr, Rectangle>(); // loose, last place not on a taken slot
    readonly Dictionary<IntPtr, int> pulledFrom = new Dictionary<IntPtr, int>();         // pulled out of this slot, not yet set down
    readonly DragOut drag;
    IntPtr carried = IntPtr.Zero;                                // pulled out, following the pointer
    // A panel closed to go back to the aircraft picker hands its slots on (HandOver): the next panel snaps those
    // pop-outs into the same slots again as soon as it is shown (handedOn, taken by it).
    static IntPtr[] handover;
    IntPtr[] handedOn;

    public Popups(PanelForm form)
    {
        this.form = form;
        handedOn = handover;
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
            int i = SlotFor(TitleOf(h));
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

    // slot named by a title word: PFD 0, ND 1, EWD (E/WD) 2, SD 3; -1 for none
    static int SlotFor(string title)
    {
        foreach (string w in Regex.Split(title.ToUpperInvariant(), "[^A-Z0-9/]+"))
        {
            if (w == "PFD") return 0;
            if (w == "ND") return 1;
            if (w == "EWD" || w == "E/WD") return 2;
            if (w == "SD") return 3;
        }
        return -1;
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
        long style = Native.GetWindowLongPtr(h, Native.GWL_STYLE).ToInt64();
        long bare = style & ~Native.FRAME;
        bool restyle = bare != style;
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
    public void HandOver() { handover = (IntPtr[])slot.Clone(); }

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
    };
    public const int Count = 73;   // the rows of List (AppInit checks it): raise it with a row added
}

[StructLayout(LayoutKind.Sequential)]
struct NumData
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = Vars.Count)]
    public double[] v;
}

enum Def { Num }
enum Req { Num, InputEvents }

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
    internal static void AppInit()
    {
        if (Vars.List.GetLength(0) != Vars.Count) throw new InvalidOperationException("Vars.Count mismatch");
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
        return sc != null && haveData;
    }
    internal static Dictionary<string, object> AppCompute() { return Compute(); }
    // the feed is ending (its panel closed): what is queued is sent, an ECP key still down is let go at once, and
    // the connection is closed; nothing is left to be sent when it opens again
    internal static void AppEnd()
    {
        held = null;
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
    // A held event (the rudder trim knob turned and held) repeats every 25 ms until AppHold(null).
    // With MSFS_PAP_DRYRUN set to a file, commands are written there instead of being sent, and the sim's pop-outs
    // are left alone (Popups).
    static readonly string[] EventNames = {
        "THROTTLE1_AXIS_SET_EX1", "THROTTLE2_AXIS_SET_EX1", "THROTTLE1_FULL", "THROTTLE2_FULL", "THROTTLE_REVERSE_THRUST_HOLD",
        "FLAPS_INCR", "FLAPS_DECR", "SPOILERS_SET", "SPOILERS_ARM_ON", "SPOILERS_ARM_OFF", "GEAR_UP", "GEAR_DOWN", "PARKING_BRAKES",
        "A32NX.AUTOBRAKE_BUTTON_LO", "A32NX.AUTOBRAKE_BUTTON_MED", "A32NX.AUTOBRAKE_BUTTON_MAX", "A32NX.FCU_ATHR_PUSH",
        "FUELSYSTEM_VALVE_OPEN", "FUELSYSTEM_VALVE_CLOSE",
        "TURBINE_IGNITION_SWITCH_SET", "TURBINE_IGNITION_SWITCH_SET1", "TURBINE_IGNITION_SWITCH_SET2",
        "RUDDER_TRIM_LEFT", "RUDDER_TRIM_RIGHT", "RUDDER_TRIM_RESET", "RUDDER_TRIM_SET", "AXIS_ELEV_TRIM_SET", "ANTISKID_BRAKES_TOGGLE",
        "COM_RADIO_SET_HZ", "COM_STBY_RADIO_SET_HZ", "COM2_RADIO_SET_HZ", "COM3_RADIO_SET_HZ",
        "NAV1_RADIO_SET_HZ", "NAV3_RADIO_SET_HZ", "ADF_ACTIVE_SET", "VOR1_SET",
        "BEACON_LIGHTS_SET", "WING_LIGHTS_SET", "TAXI_LIGHTS_SET", "NAV_LIGHTS_SET", "LOGO_LIGHTS_SET", "LANDING_LIGHTS_SET",
        "CABIN_SEATBELTS_ALERT_SWITCH_TOGGLE", "XPNDR_SET" };
    const string ModeSelVar = "L:XMLVAR_ENG_MODE_SEL";
    const string NoPedVar = "L:XMLVAR_SWITCH_OVHD_INTLT_NOSMOKING_Position";
    const string NavLogoVar = "L:A32NX_LIGHTS_NAV_LOGO", NoseVar = "L:LIGHTING_LANDING_1";
    const string SdPageVar = "L:A32NX_ECAM_SD_CURRENT_PAGE_INDEX", EcpWarnWordVar = "L:A32NX_ECP_WARNING_SWITCH_WORD";
    const string EcpAllVar = "L:A32NX_ECP_DISCRETE_OUT_ALL", EcpEmerCancVar = "L:A32NX_ECP_DISCRETE_OUT_EMER_CANC";
    static readonly string[] WritableVars = { ModeSelVar, NoPedVar, NavLogoVar, NoseVar, SdPageVar, EcpWarnWordVar, EcpAllVar, EcpEmerCancVar,
        RmpModeVar, RmpStby2Var, RmpStby3Var, Rmp2Stby3Var, AtsuRmpVar, BrkFanVar,
        RmpNavVar, RmpVorActVar, RmpVorStbyVar, RmpVorCrsVar, RmpIlsActVar, RmpIlsStbyVar, RmpIlsCrsVar, RmpAdfActVar, RmpAdfStbyVar,
        LsCourseVar, TcasTfcVar };
    internal const string BrkFanVar = "L:A32NX_BRAKE_FAN_BTN_PRESSED";   // BRK FAN (Pedestal)
    // the TCAS panel's TRAFFIC selector (Pedestal), as the cockpit's selector keeps it
    internal const string TcasTfcVar = "L:A32NX_SWITCH_TCAS_Traffic_Position";
    enum Ev { First = 100 }
    enum Priority : uint { Highest = 1 }            // SIMCONNECT_GROUP_PRIORITY_HIGHEST
    enum WriteDef { First = 10 }                    // + the index in WritableVars
    [StructLayout(LayoutKind.Sequential)] struct OneNumber { public double v; }
    static readonly Dictionary<string, uint> eventId = new Dictionary<string, uint>();
    static readonly Queue<KeyValuePair<string, double>> commands = new Queue<KeyValuePair<string, double>>();
    static volatile string held;
    static DateTime heldLast;
    static readonly string dryRun = Environment.GetEnvironmentVariable(PanelApp.Name + "_DRYRUN");
    internal static bool DryRun { get { return dryRun != null; } }
    // input events (SimConnect thread only): name -> hash, and the commands waiting for the list
    static readonly Dictionary<string, ulong> inputHash = new Dictionary<string, ulong>();
    static readonly List<KeyValuePair<string, double>> inputWaiting = new List<KeyValuePair<string, double>>();
    static DateTime inputAsked, inputWaitSince;

    internal static void AppSend(string name, double data) { lock (commands) commands.Enqueue(new KeyValuePair<string, double>(name, data)); }
    internal static void AppHold(string name) { held = name; }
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
        string h = held;
        if (h != null && (DateTime.Now - heldLast).TotalMilliseconds >= 25) { heldLast = DateTime.Now; Command(h, 0); }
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
    //   EMER CANC   held on the panel's hardwired output, which the warning system reads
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
        for (int i = 0; i < Vars.Count; i++)
            s.AddToDataDefinition(Def.Num, Vars.List[i, 1], Vars.List[i, 2], SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
        s.RegisterDataDefineStruct<NumData>(Def.Num);
        MapCommands(s);
        s.RequestDataOnSimObject(Req.Num, Def.Num, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0);
    }

    static void OnData(SimConnect s, SIMCONNECT_RECV_SIMOBJECT_DATA d)
    {
        if (d.dwRequestID == (uint)Req.Num) { num = ((NumData)d.dwData[0]).v; haveData = true; }
    }

    static void CloseSim()
    {
        try { if (sc != null) sc.Dispose(); } catch { }
        sc = null; haveData = false;
    }

    // ------------------------------------------------------------ derived values
    internal static double V(string n) { return num[idx[n]]; }

    // FlyByWire ARINC 429 word: SSM in bits 32-33, float32 value in the low 32 bits.
    // Returns NaN unless the SSM is "normal operation".
    internal static double A(string n)
    {
        double raw = num[idx[n]];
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
    public static Dictionary<string, Bitmap> RenderAll()
    {
        images = new Dictionary<string, Bitmap>();
        Idle();
        PedestalAll();
        OverheadAll();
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
    public const float THR_Y0 = 398, THR_K = 7.5f, THR_LX = 214, THR_RX = 426;   // y(tla) = THR_Y0 - tla * THR_K
    public const float SB_X = 398, SB_Y0 = 598, SB_LEN = 172;                  // y = SB_Y0 + handle * SB_LEN
    public const float FL_X = 584, FL_Y0 = 598, FL_STEP = 43;                  // y = FL_Y0 + index * FL_STEP
    public const float GEAR_LX = 366, GEAR_UP_Y = 984, GEAR_DN_Y = 1040;
    // section 2 left: rudder trim LCD (centre x, top) and its knob (centre, seat radius, image size, turn while
    // held), parking brake dial (centre). The parking brake knob image is drawn at PB_KNOB_ART and shown at
    // PB_KNOB; its needle tip reaches the dial ticks at that size.
    public const float RUD_X = 92, RUD_Y = 580, RK_X = 242, RK_Y = 604, RK_R = 26, RK_S = 60, RK_TURN = 35;
    // Left of it the transponder (XPDR) code window and under that the TCAS panel's TRAFFIC selector (Pedestal
    // places both); the parking brake's legend is above its dial.
    public const float PB_X = 220, PB_Y = 760, PB_DIAL_R = 65, PB_KNOB = 120, PB_KNOB_ART = 150;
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
    public const float THR_REV_Y = 500, THR_REV_TLA = -20;
    static float ThrY(float t) { return t >= 0 ? THR_Y0 - t * THR_K : THR_Y0 + t / THR_REV_TLA * (THR_REV_Y - THR_Y0); }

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
    // the takeoff range. It is read against a fixed white index at TRIM_C. A scale value d sits at
    // y = TRIM_C - (d - trim) * TRIM_K (placed by the app, which clips the parts to the window
    // TRIM_TOP..TRIM_BOT, TRIM_COV_X0..TRIM_COV_X1); the rim marks scroll at the same rate.
    // The window shows six degrees (TRIM_BOT - TRIM_TOP - 6 = 6 * TRIM_K).
    public const float TRIM_WL = 34, TRIM_WR = 606, TRIM_TOP = 138, TRIM_BOT = 504, TRIM_C = 321, TRIM_K = 60;
    public const float TRIM_UP = 13.5f, TRIM_DN = -4, TRIM_MARK_GAP = 60, TRIM_COV_X0 = 10, TRIM_COV_X1 = 112;
    // green takeoff range on the scale line (deg, + up), as on the aircraft's pedestal scale
    public const float TRIM_BAND_UP = 3.71f, TRIM_BAND_DN = -2.5f;
    // x of the scale parts, left wheel (the right wheel mirrors them about the panel centre):
    // number labels TRIM_LBL_W x TRIM_LBL_H from TRIM_NUM_X with their tick ending on the line, the line, the index tip
    // trim_end_<side>_up / _dn: the travel stop legends, TRIM_LBL_W x TRIM_END_H, tick at TRIM_END_TICK_UP / _DN
    public const float TRIM_END_H = 48, TRIM_END_TICK_UP = 40, TRIM_END_TICK_DN = 16;
    public const float TRIM_NUM_X = 58, TRIM_LBL_W = 34, TRIM_LBL_H = 36, TRIM_LINE_X = 92, TRIM_BAND_W = 4, TRIM_IDX_X = 96;

    static void TrimWheelAndScale(Graphics g, int side)
    {
        float c = side < 0 ? TRIM_WL : TRIM_WR;
        // wheel seen edge-on in its well: dark rim, lighter in the middle where it bulges
        using (GraphicsPath well = Rounded(c - 20, TRIM_TOP - 4, 40, TRIM_BOT - TRIM_TOP + 8, 12)) using (SolidBrush s = Br(SlotCol)) g.FillPath(s, well);
        using (GraphicsPath body = Rounded(c - 16, TRIM_TOP, 32, TRIM_BOT - TRIM_TOP, 10))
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
        PointF[] tri = { new PointF(ix, TRIM_C), new PointF(ix - iw, TRIM_C - 7), new PointF(ix - iw, TRIM_C + 7) };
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
        using (GraphicsPath p = Rounded(x, y, w, h, 10))
        {
            using (SolidBrush b = Br(fill)) g.FillPath(b, p);
            using (Pen e = P(PanelEdge, 2)) g.DrawPath(e, p);
        }
        foreach (PointF s in new PointF[] { new PointF(x + 14, y + 14), new PointF(x + w - 14, y + 14), new PointF(x + 14, y + h - 14), new PointF(x + w - 14, y + h - 14) })
        {
            using (SolidBrush b = Br(Color.FromArgb(255, 30, 34, 40))) g.FillEllipse(b, s.X - 6, s.Y - 6, 12, 12);
            using (Pen p = P(Color.FromArgb(255, 110, 120, 136), 1.5f)) { g.DrawEllipse(p, s.X - 6, s.Y - 6, 12, 12); g.DrawLine(p, s.X - 4, s.Y, s.X + 4, s.Y); }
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

        // thrust lever scale: 0 at the REV FULL stop, 45 at the CL detent
        for (int t = 0; t <= 45; t++)
        {
            float y = THR_REV_Y + (ThrY(25) - THR_REV_Y) * t / 45f;
            bool five = t % 5 == 0;
            Line(g, Engrave, 1.5f, 296 - (five ? 8 : 0), y, 306, y);
            Line(g, Engrave, 1.5f, 334, y, 344 + (five ? 8 : 0), y);
            if (five) Text(g, t.ToString(), 320, y, 15, Engrave, 1);
        }
        SlotRect(g, THR_LX, 44, S1_Y + S1_H - 8, 64);
        SlotRect(g, THR_RX, 44, S1_Y + S1_H - 8, 64);
        foreach (int side in new int[] { -1, 1 })
        {
            float slot = side < 0 ? THR_LX : THR_RX;
            float tx = slot + side * 74;          // detent labels
            float ax = slot + side * 40;          // detent arrows
            int al = side < 0 ? 2 : 0;
            float lx = side < 0 ? tx + 8 : tx - 8;
            Text(g, "TO", lx, ThrY(45) - 8, 14, Engrave, al); Text(g, "GA", lx, ThrY(45) + 7, 14, Engrave, al);
            Text(g, "FLX", lx, ThrY(35) - 8, 14, Engrave, al); Text(g, "MCT", lx, ThrY(35) + 7, 14, Engrave, al);
            Text(g, "CL", lx, ThrY(25), 15, Engrave, al);
            Text(g, "0", lx, ThrY(0), 16, Engrave, al);
            foreach (int d in new int[] { 45, 35, 25, 0 })
                Tri(g, Engrave, ax, ThrY(d), ax + side * 9, ThrY(d) - 6, ax + side * 9, ThrY(d) + 6);
            // A/THR range bracket, from the 0 detent up to FLX
            float bx = slot + side * 54;
            Line(g, Engrave, 1.5f, bx, ThrY(35), bx, ThrY(0));
            Line(g, Engrave, 1.5f, bx, ThrY(35), bx - side * 6, ThrY(35));
            Line(g, Engrave, 1.5f, bx, ThrY(0), bx - side * 6, ThrY(0));
            string[] ath = { "A", "/", "T", "H", "R" };
            for (int i = 0; i < ath.Length; i++) Text(g, ath[i], bx + side * 14, ThrY(21) + i * 15, 14, Engrave, 1);
            // reverse zone
            float rx = side < 0 ? slot - 76 : slot + 40, ry = ThrY(0) + 10;
            using (Pen p = P(RevRed, 2)) g.DrawRectangle(p, rx, ry, 36, 58);
            for (int i = 0; i < 5; i++) Line(g, RevRed, 2, rx + 2, ry + 8 + i * 11, rx + 18, ry + 2 + i * 11);
            Text(g, "R", rx + 26, ry + 12, 13, RevRed, 1); Text(g, "E", rx + 26, ry + 28, 13, RevRed, 1); Text(g, "V", rx + 26, ry + 44, 13, RevRed, 1);
            Text(g, "FULL", rx + 18, ry + 68, 12, RevRed, 1);
        }
        Text(g, "1", THR_LX, 28, 15, Engrave, 1);
        Text(g, "2", THR_RX, 28, 15, Engrave, 1);
        // pitch trim wheels and THS scales on both sides
        TrimWheelAndScale(g, -1);
        TrimWheelAndScale(g, 1);

        // ===== section 2: rudder trim, parking brake (left) | speed brake + flaps (right)
        PanelBox(g, 8, S2_Y, 624, S2_H, Panel);
        Line(g, PanelEdge, 2, 320, S2_Y + 12, 320, S2_Y + S2_H - 12);
        Text(g, "RUD TRIM", 164, S2_Y + 22, 18, Engrave, 1);
        Lcd(g, RUD_X - 62, RUD_Y, 124, 48);
        // the knob's seat, ticks at its rest and at either turn, NOSE L / NOSE R on its sides
        using (SolidBrush s = Br(Color.FromArgb(255, 24, 26, 30))) g.FillEllipse(s, RK_X - RK_R, RK_Y - RK_R, 2 * RK_R, 2 * RK_R);
        using (Pen e = P(PanelEdge, 1.5f)) g.DrawEllipse(e, RK_X - RK_R, RK_Y - RK_R, 2 * RK_R, 2 * RK_R);
        foreach (float a in new[] { -RK_TURN, 0, RK_TURN }) RadTick(g, a == 0 ? White : Engrave, 2, RK_X, RK_Y, a, RK_R + 2, RK_R + 7);
        Text(g, "NOSE", RK_X - 50, RUD_Y + 16, 12, Engrave, 1); Text(g, "L", RK_X - 50, RUD_Y + 32, 12, Engrave, 1);
        Text(g, "NOSE", RK_X + 50, RUD_Y + 16, 12, Engrave, 1); Text(g, "R", RK_X + 50, RUD_Y + 32, 12, Engrave, 1);
        Line(g, Engrave, 1.5f, 28, RUD_Y + 60, 300, RUD_Y + 60);
        // XPDR, the transponder code window (Pedestal writes the code), where the parking brake's legend was; that
        // legend above its dial
        Text(g, "XPDR", Pedestal.XP_X, Pedestal.XP_Y - 12, 15, Engrave, 1);
        Lcd(g, Pedestal.XP_X - Pedestal.XP_W / 2, Pedestal.XP_Y, Pedestal.XP_W, Pedestal.XP_H);
        Text(g, "PARKING BRK", PB_X + 12, RUD_Y + 76, 18, Engrave, 1);
        Text(g, "PULL & TURN", PB_X + 12, RUD_Y + 95, 12, Engrave, 1);
        // dial: OFF at 0 deg (up), ON at 90 deg (right)
        ArcDeg(g, Engrave, 2, PB_X, PB_Y, PB_DIAL_R, 0, 90);
        RadTick(g, White, 4, PB_X, PB_Y, 0, PB_DIAL_R - 6, PB_DIAL_R + 10);
        RadTick(g, White, 4, PB_X, PB_Y, 90, PB_DIAL_R - 6, PB_DIAL_R + 10);
        Text(g, "OFF", PB_X - 10, PB_Y - PB_DIAL_R - 4, 16, White, 2);
        Text(g, "ON", PB_X + PB_DIAL_R + 4, PB_Y + 20, 16, White, 0);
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
        Save(g, b, "ped_base");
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
        foreach (Overhead.Sw s in Overhead.Switches)
        {
            string[] title = s.Title.Split('|');
            float top = s.Y - Overhead.LEVER_DY;
            for (int i = 0; i < title.Length; i++) Text(g, title[i], s.Cx, top + (title.Length == 1 ? 11 : 5 + 14.5f * i), OvhdTitle, Engrave, 1);
            // the bezel, and a tick from it to each position's name
            float r = Overhead.BEZEL_R;
            using (SolidBrush f = Br(Color.FromArgb(255, 14, 16, 20))) g.FillEllipse(f, s.X - r, s.Y - r, 2 * r, 2 * r);
            using (Pen p = P(PanelEdge, 1.5f)) g.DrawEllipse(p, s.X - r, s.Y - r, 2 * r, 2 * r);
            using (Pen p = P(Color.FromArgb(255, 34, 38, 44), 1)) g.DrawEllipse(p, s.X - r + 3.5f, s.Y - r + 3.5f, 2 * r - 7, 2 * r - 7);
            for (int i = 0; i < s.Pos.Length; i++)
            {
                float y = Overhead.PosY(s, i);
                if (s.Kind == Overhead.Kind.Land) { if (s.Cx == Overhead.C0) Text(g, s.Pos[i], (Overhead.C0 + Overhead.C1) / 2, y, OvhdPos, Engrave, 1); continue; }
                Line(g, Engrave, 1.2f, s.X + r + 2, y, s.X + r + 6, y);
                Text(g, s.Pos[i], s.X + r + 8, y, OvhdPos, Engrave, 0);
            }
        }
        Save(g, b, "ovhd_base");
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
