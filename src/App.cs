// Tiltail: настройки, значок у часов, запуск.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Tiltail")]
[assembly: AssemblyProduct("Tiltail")]
[assembly: AssemblyDescription("A living mouse cursor for Windows")]
[assembly: AssemblyVersion("0.7.1.0")]

// Всё, что запоминается. Лежит рядом с программой в settings.txt
class Settings {
    public List<Preset> Own = new List<Preset>(Preset.Starters());
    public int Cur;                                   // 0 = «По умолчанию», дальше свои
    public int[] Live = (int[])Preset.Default.V.Clone();
    public bool On = true, Blur = true, Pause = true, One = false, Hints = true, Ru = Tr.Ru; public int Arrow = Looks.Windows;
    readonly string path;
    public Settings(string file) { path = file; }

    public int Count { get { return Own.Count + 1; } }
    public Preset At(int i) { return i == 0 ? Preset.Default : Own[i - 1]; }
    public bool Changed { get { return !Preset.Same(Live, At(Cur).V); } }
    public void Pick(int i) { Cur = i; Live = (int[])At(i).V.Clone(); }
    public void Delete(int i) { if (i <= 0 || i > Own.Count) return; Own.RemoveAt(i - 1); Pick(0); }   // нулевой удалить нельзя
    public static string Clean(string n) {
        var b = new StringBuilder(); foreach (char c in n.Trim()) if (!char.IsControl(c) && c != '|') b.Append(c);
        string s = b.ToString().Trim(); return s.Length > 24 ? s.Substring(0, 24).Trim() : s;
    }
    public int Find(string n) { for (int i = 0; i < Count; i++) if (string.Equals(At(i).Title, Preset.Shown(n), StringComparison.CurrentCultureIgnoreCase)) return i; return -1; }
    // false = так назвать нельзя
    public bool SaveAs(string name) {
        name = Clean(name); int i = Find(name); if (name.Length == 0 || i == 0) return false;
        var v = (int[])Live.Clone();
        if (i > 0) { Own[i - 1].V = v; Cur = i; } else { Own.Add(new Preset { Name = name, V = v }); Cur = Own.Count; }
        return true;
    }
    static string Join(int[] v) { return string.Join(" ", Array.ConvertAll(v, x => x.ToString())); }
    static bool Parse(string s, out int[] v) {
        var p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); v = new int[8]; if (p.Length != 8) return false;
        for (int i = 0; i < 8; i++) { if (!int.TryParse(p[i], out v[i])) return false; v[i] = Math.Max(Preset.Min[i], Math.Min(Preset.Max[i], v[i])); }
        return true;
    }
    public bool Save() {
        var b = new StringBuilder("Tiltail 1\n");
        b.Append("on=" + (On ? 1 : 0) + "\nblur=" + (Blur ? 1 : 0) + "\npause=" + (Pause ? 1 : 0) + "\none=" + (One ? 1 : 0) + "\nhints=" + (Hints ? 1 : 0) + "\narrow=" + Arrow + "\nlang=" + (Ru ? "ru" : "en") + "\ncurrent=" + Cur + "\nlive=" + Join(Live) + "\n");
        foreach (var p in Own) b.Append("preset=" + Join(p.V) + "|" + p.Name + "\n");
        try {
            string tmp = path + ".new"; File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(true));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            return true;
        } catch (Exception) { return false; }
    }
    // Настойчивое сохранение перед выходом
    public bool SaveHard() { for (int i = 0; i < 8; i++) { if (Save()) return true; Thread.Sleep(15 * (i + 1)); } return false; }
    public void Load() {
        if (!File.Exists(path)) return;
        try {
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0 || !lines[0].StartsWith("Tiltail")) throw new FormatException();
            var own = new List<Preset>(); int cur = 0; int[] v; Ru = true;   // до версии 0.7 окно было только на русском
            foreach (var l in lines) {
                int e = l.IndexOf('='); if (e < 0) continue; string k = l.Substring(0, e), x = l.Substring(e + 1);
                if (k == "on") On = x != "0"; else if (k == "blur") Blur = x != "0"; else if (k == "pause") Pause = x != "0"; else if (k == "one") One = x != "0"; else if (k == "hints") Hints = x != "0"; else if (k == "lang") Ru = x != "en"; else if (k == "arrow") { int.TryParse(x, out Arrow); if (Arrow < 0 || Arrow > 2) Arrow = 0; } else if (k == "current") int.TryParse(x, out cur);
                else if (k == "live") { if (Parse(x, out v)) Live = v; }
                else if (k == "preset") {
                    int bar = x.IndexOf('|'); if (bar <= 0 || !Parse(x.Substring(0, bar), out v)) continue;
                    string n = Clean(x.Substring(bar + 1)); if (n.Length > 0) own.Add(new Preset { Name = n, V = v });
                }
            }
            Own = own; Cur = cur >= 0 && cur <= own.Count ? cur : 0;
        } catch (Exception) { try { File.Copy(path, path + ".broken", true); } catch { } }   // испорченный файл не теряем
    }
}

static class Autostart {
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Line { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }
    public static bool On {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && string.Equals(k.GetValue("Tiltail") as string, Line, StringComparison.OrdinalIgnoreCase); }
        set { using (var k = Registry.CurrentUser.CreateSubKey(Key)) { if (value) k.SetValue("Tiltail", Line); else k.DeleteValue("Tiltail", false); } }
    }
}

static class Art {
    // Значок: чёрная плитка, наклонённая стрелка и её хвост
    public static Bitmap Tile(int n) {
        var b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b)) using (var p = new Painter(1)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var path = Round(new RectangleF(0, 0, n, n), n * 0.24f)) using (var br = new LinearGradientBrush(new PointF(0, 0), new PointF(0, n), Color.FromArgb(48, 48, 54), Color.FromArgb(8, 8, 10))) g.FillPath(br, path);
            var ph = new Physics { Angle = -14 }; float z = n / 32f;
            for (int i = 14; i > 0; i--) p.DrawTail(g, ph, (9.5f - i * 0.62f) * z, (7.5f + i * 0.10f) * z, z * 0.98f, (int)(26 * (1 - i / 15.0)));
            p.Draw(g, ph, 9.5f * z, 7.5f * z, z * 0.98f);
        }
        return b;
    }
    public static GraphicsPath Round(RectangleF r, float d) {
        var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height) / 2) * 2;
        if (d < 0.5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    public static void WriteIco(string file) {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 }; var data = new List<byte[]>();
        foreach (int n in sizes) using (var b = Tile(n)) using (var m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); data.Add(m.ToArray()); }
        using (var w = new BinaryWriter(File.Create(file))) {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) {
                w.Write((byte)(sizes[i] & 255)); w.Write((byte)(sizes[i] & 255)); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(data[i].Length); w.Write(off); off += data[i].Length;
            }
            foreach (var d in data) w.Write(d);
        }
    }
}

// Невидимая форма: держит значок у часов
class App : Form {
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
    public readonly Engine En; public readonly Settings S; public readonly Icon Ico;
    readonly NotifyIcon tray; readonly TrailWindow tw = new TrailWindow(); readonly MenuItem onItem, blurItem, openItem, quitItem; string stamp = Looks.Stamp(); SettingsWindow win; bool closing, warned;

    public App(Engine e, Settings s) {
        En = e; S = s; En.TrailWnd = tw.Handle; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.FixedToolWindow; Text = "Tiltail";
        Ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        onItem = new MenuItem("", delegate { Toggle(); }); blurItem = new MenuItem("", delegate { ToggleBlur(); });
        openItem = new MenuItem("", delegate { Open(); }) { DefaultItem = true }; quitItem = new MenuItem("", delegate { Quit(); });
        tray = new NotifyIcon { Icon = new Icon(Ico, SystemInformation.SmallIconSize), Visible = true };
        tray.ContextMenu = new ContextMenu(new[] { openItem, new MenuItem("-"), onItem, blurItem, new MenuItem("-"), quitItem });
        tray.MouseClick += delegate(object o, MouseEventArgs a) { if (a.Button == MouseButtons.Left) Open(); };
        later.Tick += delegate { SaveNow(); }; Push();
    }
    public void Tell(string s) { tray.ShowBalloonTip(5000, "Tiltail", s, ToolTipIcon.Info); }
    // Передаёт настройки курсору
    public void Push() {
        Tr.Ru = S.Ru; openItem.Text = Tr.T("Настройки", "Settings"); onItem.Text = Tr.T("Включён", "Enabled"); blurItem.Text = Tr.T("След", "Trail"); quitItem.Text = Tr.T("Закрыть Tiltail", "Quit Tiltail");
        En.Cfg = Config.From(S.Live, Looks.Get(S.Arrow)); En.On = S.On; En.Blur = S.Blur; En.PauseInGames = S.Pause; En.Hints = S.Hints; En.One = S.One;
        onItem.Checked = S.On; blurItem.Checked = S.Blur; tray.Text = "Tiltail: " + (S.On ? S.At(S.Cur).Title : Tr.T("выключен", "off"));
        if (win != null) win.Redraw();
    }
    // Сохраняем, когда человек закончил крутить. Файл на миг может держать антивирус, поэтому пробуем несколько раз
    readonly System.Windows.Forms.Timer later = new System.Windows.Forms.Timer(); int tries;
    public void Keep() { tries = 0; later.Stop(); later.Interval = 400; later.Start(); }
    void SaveNow() {
        later.Stop(); if (S.Save()) return;
        if (++tries < 8) { later.Interval = 60 * tries; later.Start(); } else Warn();
    }
    void Warn() { if (!warned) { warned = true; Tell(Tr.T("Не получилось сохранить настройки в папку программы.", "Could not save settings to the program folder.")); } }
    // Человек поставил другой курсор в Windows: перечитываем его
    void Fresh() {
        string now = Looks.Stamp(); if (now == stamp || closing) return; stamp = now;
        En.On = false; Thread.Sleep(60); Native.RestoreCursors(); Looks.Load(); Push();
    }
    protected override void WndProc(ref Message m) { base.WndProc(ref m); if (m.Msg == 0x1A && tray != null && IsHandleCreated) BeginInvoke((Action)Fresh); }
    public void Toggle() { S.On = !S.On; Push(); Keep(); }
    public void ToggleBlur() { S.Blur = !S.Blur; Push(); Keep(); }
    public void Open() {
        Fresh();
        if (win == null) { win = new SettingsWindow(this); win.FormClosed += delegate { win.Dispose(); win = null; Trim(); }; win.Show(); }
        if (win.WindowState == FormWindowState.Minimized) win.WindowState = FormWindowState.Normal;
        win.Activate();
    }
    static void Trim() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1)); }
    public void Quit() { if (closing) return; closing = true; if (win != null) win.Close(); tray.Visible = false; later.Stop(); S.SaveHard(); En.Stop(); Application.ExitThread(); }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
}

static class Program {
    [STAThread] static int Main(string[] a) {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        if (a.Length == 2 && a[0] == "--guard") {   // страховка: ждёт конца программы и возвращает обычный курсор
            try { Process.GetProcessById(int.Parse(a[1])).WaitForExit(); } catch (ArgumentException) { }
            Native.RestoreCursors(); return 0;
        }
        bool first;
        using (var mx = new Mutex(true, "Tiltail-single", out first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Tiltail-show")) {
            if (!first) { show.Set(); return 0; }   // уже запущена: просто открываем её окно
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var s = new Settings(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "settings.txt")); s.Load();
            Native.RestoreCursors(); Looks.Load(); Tr.Ru = s.Ru; var en = new Engine(); AppDomain.CurrentDomain.ProcessExit += delegate { Native.RestoreCursors(); };
            var app = new App(en, s); en.Start(); IntPtr h = app.Handle;
            ThreadPool.RegisterWaitForSingleObject(show, delegate { try { app.BeginInvoke((Action)app.Open); } catch (InvalidOperationException) { } }, null, -1, false);
            if (Array.IndexOf(a, "--tray") < 0) app.BeginInvoke((Action)app.Open);
            Application.Run(); GC.KeepAlive(mx);
        }
        return 0;
    }
}
