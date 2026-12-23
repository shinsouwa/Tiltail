// Tiltail: живой курсор. На лету меняет картинку настоящего курсора Windows; файлы курсоров не трогает.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Native {
    [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { public bool fIcon; public int x, y; public IntPtr mask, color; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cb, flags; public IntPtr h; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cb; public RECT mon, work; public int flags; }
    [StructLayout(LayoutKind.Sequential)] public struct BMI { public int size, w, h; public short planes, bpp; public int comp, img, xp, yp, used, imp, pad; }
    [DllImport("user32.dll")] public static extern IntPtr CreateIconIndirect(ref ICONINFO i);
    [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
    [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr inst, IntPtr id);
    [DllImport("gdi32.dll")] public static extern int SetBitmapBits(IntPtr h, int n, byte[] d);
    [DllImport("user32.dll")] public static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetSystemCursor(IntPtr h, uint id);
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr w, uint f);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(XY p, uint f);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(XY p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr w, uint f);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr w, int i);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint a, bool inh, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr p, int f, StringBuilder s, ref int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr w, StringBuilder s, int n);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateBitmap(int w, int h, uint p, uint b, byte[] d);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint use, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("gdi32.dll")] public static extern bool GdiFlush();
    [DllImport("kernel32.dll")] public static extern IntPtr CreateWaitableTimerExW(IntPtr a, IntPtr n, uint f, uint acc);
    [DllImport("kernel32.dll")] public static extern bool SetWaitableTimer(IntPtr h, ref long due, int per, IntPtr a, IntPtr b, bool r);
    [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);

    [StructLayout(LayoutKind.Sequential)] public struct XY { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPDATA { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte op, flags, alpha, fmt; }
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] public static extern int GetObject(IntPtr h, int n, out BITMAPDATA b);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr h, int cx, int cy, int step, IntPtr br, int fl);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr w, IntPtr scr, ref XY pos, ref XY size, IntPtr src, ref XY at, int key, ref BLEND b, int fl);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int fl);
    public static void RestoreCursors() { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); }
}

// Язык окна и меню
static class Tr {
    public static volatile bool Ru = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
    public static string T(string ru, string en) { return Ru ? ru : en; }
}

// Пресет: восемь чисел, ровно те, что на ползунках окна
class Preset {
    public const int Size = 0, Tilt = 1, Smooth = 2, Stretch = 3, Spring = 4, Press = 5, Density = 6, Length = 7;
    public string Name; public int[] V;
    public static readonly int[] Min = { 60, 0, 0, 0, 0, 0, 0, 5 }, Max = { 200, 60, 100, 40, 100, 40, 100, 60 };
    public static readonly Preset Default = new Preset { Name = "По умолчанию", V = new[] { 120, 35, 85, 12, 10, 12, 70, 25 } };
    static readonly string[] Known = { "По умолчанию", "Default", "Мягкий", "Soft", "Средний", "Medium", "Желе", "Jelly" };
    // Имена встроенных пресетов переводятся, свои остаются как есть
    public static string Shown(string n) { int i = Array.FindIndex(Known, x => string.Equals(x, n, StringComparison.CurrentCultureIgnoreCase)); return i < 0 ? n : Known[Tr.Ru ? i & ~1 : i | 1]; }
    public string Title { get { return Shown(Name); } }
    public static Preset[] Starters() {
        return new[] {
            new Preset { Name = "Мягкий", V = new[] { 120, 16, 85, 10, 30, 10, 70, 25 } },
            new Preset { Name = "Средний", V = new[] { 120, 30, 87, 20, 70, 18, 70, 25 } },
            new Preset { Name = "Желе", V = new[] { 120, 48, 97, 34, 92, 28, 70, 25 } } };
    }
    public static bool Same(int[] a, int[] b) { for (int i = 0; i < 8; i++) if (a[i] != b[i]) return false; return true; }
}

// Настройка ощущений для физики
class Feel {
    public string Name;
    public double MaxTilt, TiltW, TiltZ, TiltRef = 800;   // предел наклона (градусы), быстрота и гашение пружины
    public double MaxStretch, StretchW, StretchZ, Press, PressW = 42, PressZ;
    public static Feel From(string name, int[] v) {
        double w = 60 - 0.40 * v[Preset.Smooth], z = Math.Max(0.12, 1.1 - v[Preset.Spring] / 100.0);
        return new Feel { Name = name, MaxTilt = v[Preset.Tilt], TiltW = w, TiltZ = z, MaxStretch = v[Preset.Stretch] / 100.0, StretchW = w * 30 / 26, StretchZ = 0.9 * z,
                          Press = v[Preset.Press] / 100.0, PressZ = Math.Max(0.15, 0.7 * z) };
    }
}

class Config {
    public Feel F; public Look Look; public float Size; public double Opacity, Length;
    public static Config From(int[] v) { return From(v, Looks.Get(Looks.Dart)); }
    public static Config From(int[] v, Look look) { return new Config { Look = look, F = Feel.From("", v), Size = v[Preset.Size] / 100f, Opacity = v[Preset.Density] / 100.0, Length = v[Preset.Length] / 1000.0 }; }
}

class Physics {
    public Feel F = Feel.From("", Preset.Default.V);
    public double Angle, VAngle, E1, VE1, E2, VE2, Sq, VSq;
    double vx, vy;
    public double Bx = 0.5, By = 0.87;         // куда смотрит «тело» стрелки от кончика

    static void Spring(ref double x, ref double v, double target, double w, double z, double h) {
        v += (w * w * (target - x) - 2 * z * w * v) * h;
        x += v * h;
    }
    public void Kick() { VAngle += 500; VSq += 4; }

    // dx, dy: на сколько точек сдвинулась мышь за dt секунд
    public void Step(double dx, double dy, bool down, double dt) {
        if (dt <= 0) return;
        double ix = dx / dt, iy = dy / dt, k = 1 - Math.Exp(-dt / 0.022);
        vx += (ix - vx) * k; vy += (iy - vy) * k;
        double sp = Math.Sqrt(vx * vx + vy * vy);
        double tilt = -F.MaxTilt * Math.Tanh((By * vx - Bx * vy) / F.TiltRef);   // вправо: ложится влево
        double s = F.MaxStretch * Math.Tanh(sp / 2600), t1 = 0, t2 = 0;
        if (sp > 1) { t1 = s * (vx * vx - vy * vy) / (sp * sp); t2 = s * 2 * vx * vy / (sp * sp); }
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.001)); double h = dt / n;
        for (int i = 0; i < n; i++) {
            Spring(ref Angle, ref VAngle, tilt, F.TiltW, F.TiltZ, h);
            Spring(ref E1, ref VE1, t1, F.StretchW, F.StretchZ, h);
            Spring(ref E2, ref VE2, t2, F.StretchW, F.StretchZ, h);
            Spring(ref Sq, ref VSq, down ? F.Press : 0, F.PressW, F.PressZ, h);
        }
        double m = Math.Sqrt(E1 * E1 + E2 * E2);
        if (m > 0.45) { E1 *= 0.45 / m; E2 *= 0.45 / m; }
        Angle = Math.Max(-70, Math.Min(70, Angle));
        Sq = Math.Max(-0.3, Math.Min(0.5, Sq));
    }
    public bool Quiet {
        get {
            return Math.Abs(Angle) < 0.15 && Math.Abs(VAngle) < 2 && Math.Abs(E1) + Math.Abs(E2) < 0.003 &&
                   Math.Abs(VE1) + Math.Abs(VE2) < 0.03 && Math.Abs(Sq) < 0.003 && Math.Abs(VSq) < 0.03;
        }
    }
    public void Reset() { Angle = VAngle = E1 = VE1 = E2 = VE2 = Sq = VSq = vx = vy = 0; }
}

// Маленькие значки у кончика стрелки: заменяют смысл обычных курсоров. Координаты в точках стрелки, (0,0) = точка клика
static class Hint {
    public const int None = 0, WE = 1, NS = 2, NWSE = 3, NESW = 4, Move = 5, Text = 6, Link = 7, Load = 8, No = 9;
    public static GraphicsPath Make(int kind, float spin) {
        var p = new GraphicsPath();
        if (kind == WE) Arrows(p, -11, 0.5, 5.5, 2.4, 0, 180);
        else if (kind == NS) Arrows(p, 1.5, -8.9, 5.2, 2.4, 90, 270);
        else if (kind == NWSE) Arrows(p, -7, -7, 5.5, 2.4, 45, 225);
        else if (kind == NESW) Arrows(p, 8, -6.5, 5.5, 2.4, 135, 315);
        else if (kind == Move) Arrows(p, -8.5, -7, 6.2, 2, 0, 90, 180, 270);
        else if (kind == Text) p.AddLine(-4.5f, -6, -4.5f, 8);
        else if (kind == Link) p.AddArc(-7, -7, 14, 14, 170, 110);
        else if (kind == Load) p.AddArc(-10.4f, -10.4f, 8.8f, 8.8f, spin, 250);
        else if (kind == No) { p.AddEllipse(-11.5f, -11.5f, 10, 10); p.StartFigure(); p.AddLine(-10, -3, -3, -10); }
        return p;
    }
    static void Arrows(GraphicsPath p, double cx, double cy, double half, double head, params double[] degs) {
        foreach (double deg in degs) {
            double q = deg * Math.PI / 180, c = Math.Cos(q), n = Math.Sin(q), x = cx + c * half, y = cy + n * half;
            p.StartFigure(); p.AddLine((float)cx, (float)cy, (float)x, (float)y);
            p.StartFigure(); p.AddLines(new[] { new PointF((float)(x - head * (c - n)), (float)(y - head * (n + c))), new PointF((float)x, (float)y), new PointF((float)(x - head * (c + n)), (float)(y - head * (n - c))) });
        }
    }
    public static float Width(int kind) { return kind == Text ? 1.1f : 1.4f; }
}

class Painter : IDisposable {
    // Маленькая картинка и точка клика ближе к углу: так видеокарта не «отбрасывает» стрелку далеко при смене курсоров
    public readonly int N, HX, HY;
    public readonly float Size;                // 1.0 = как исходная стрелка
    readonly IntPtr dib, mask, bits; readonly int[] px; readonly byte[] and; readonly Bitmap bmp; readonly Graphics g;
    // свои у каждого: курсор и окно рисуют одновременно, из разных потоков
    readonly GraphicsPath path; readonly Bitmap pic; GCHandle pin; readonly Pen pen = new Pen(Color.White, 2.5f) { LineJoin = LineJoin.Round };
    public readonly Look Look; readonly float z;   // z = размер с учётом масштаба экрана

    public readonly bool Hints; public int Kind; public float Grow, Spin;   // какая подсказка, насколько выросла (0..1), поворот колечка
    public Painter(float size) : this(Looks.Get(Looks.Dart), size, false) { }
    public Painter(Look look, float size, bool hints) {
        Look = look; Size = size; z = size * look.K; Hints = hints; 
        N = Math.Max(48, (int)Math.Ceiling(64 * z / 1.2 / 16 - 0.001) * 16) + (hints ? 16 : 0); HX = (int)Math.Round(N * 28 / 64.0); HY = hints ? Math.Max(N / 4, (int)Math.Ceiling(16 * z) + 2) : N / 4;
        // большой курсор или точка клика не в углу: картинка просторнее
        double l = 0, t = 0, r = 0, d = 0;
        for (int i = 0; i < look.Ends.Length; i += 2) for (int q = -70; q <= 70; q += 5) { double c = Math.Cos(q * Math.PI / 180), n = Math.Sin(q * Math.PI / 180), x = (look.Ends[i] * c - look.Ends[i + 1] * n) * z * 1.06, y = (look.Ends[i] * n + look.Ends[i + 1] * c) * z * 1.06; l = Math.Max(l, -x); r = Math.Max(r, x); t = Math.Max(t, -y); d = Math.Max(d, y); }
        if (l > HX - 3 || t > HY - 3 || r > N - HX - 3 || d > N - HY - 3) {
            HX = Math.Max(HX, (int)Math.Ceiling(l) + 3); HY = Math.Max(HY, (int)Math.Ceiling(t) + 3); N = Math.Min(256, (int)Math.Ceiling(Math.Max(N, Math.Max(HX + r, HY + d) + 3) / 16) * 16);
        }
        if (look.Path != null) path = look.Path(); else { pin = GCHandle.Alloc(look.Img.Px, GCHandleType.Pinned); pic = new Bitmap(look.Img.W, look.Img.H, look.Img.W * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()); }
        px = new int[N * N]; and = new byte[N * N / 8];
        var b = new Native.BMI { size = 40, w = N, h = -N, planes = 1, bpp = 32 };
        dib = Native.CreateDIBSection(IntPtr.Zero, ref b, 0, out bits, IntPtr.Zero, 0);
        bmp = new Bitmap(N, N, N * 4, PixelFormat.Format32bppArgb, bits);
        g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
        mask = Native.CreateBitmap(N, N, 1, 1, new byte[N * N / 8]);
    }
    // fit < 1 ослабляет растяжение и отдачу, чтобы стрелка помещалась в картинку
    float[] Shape(Physics p, double zoom, double fit) {
        double a = p.Angle * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), k = z * zoom * (1 - (p.Sq < 0 ? p.Sq * fit : p.Sq));
        // сначала поворот вокруг кончика, потом растяжение вдоль движения
        double m11 = 1 + p.E1 * fit, m12 = p.E2 * fit, m22 = 1 - p.E1 * fit;
        return new[] { (float)(k * (m11 * c + m12 * s)), (float)(k * (m12 * c + m22 * s)), (float)(k * (-m11 * s + m12 * c)), (float)(k * (-m12 * s + m22 * c)) };
    }
    bool Fits(float[] m) {
        var Ends = Look.Ends;
        for (int i = 0; i < Ends.Length; i += 2) {
            float x = HX + Ends[i] * m[0] + Ends[i + 1] * m[2], y = HY + Ends[i] * m[1] + Ends[i + 1] * m[3];
            if (x < 3 || y < 3 || x > N - 3 || y > N - 3) return false;
        }
        return true;
    }
    public void Draw(Graphics t, Physics p, float cx, float cy, float zoom) { Draw(t, Shape(p, zoom, 1), cx, cy); }
    void Draw(Graphics t, float[] s, float cx, float cy) {
        using (var m = new Matrix(s[0], s[1], s[2], s[3], cx, cy)) {
            t.Transform = m;
            if (pic == null) { t.DrawPath(pen, path); t.FillPath(Brushes.Black, path); }
            else { var im = t.InterpolationMode; t.InterpolationMode = InterpolationMode.HighQualityBicubic; float u = Look.Unit; t.DrawImage(pic, new RectangleF(-Look.Img.HX * u, -Look.Img.HY * u, Look.Img.W * u, Look.Img.H * u), new RectangleF(0, 0, Look.Img.W, Look.Img.H), GraphicsUnit.Pixel); t.InterpolationMode = im; }
            t.ResetTransform();
        }
    }
    // Полупрозрачный белый силуэт для хвоста на значке
    public void DrawTail(Graphics t, Physics p, float cx, float cy, float zoom, int alpha) {
        float[] s = Shape(p, zoom, 1); using (var m = new Matrix(s[0], s[1], s[2], s[3], cx, cy)) using (var b = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255))) { t.Transform = m; if (path != null) t.FillPath(b, path); t.ResetTransform(); }
    }
    public void Render(Physics p) {
        double fit = 1; float[] s = Shape(p, 1, fit);
        while (!Fits(s) && fit > 0.02) { fit *= 0.85; s = Shape(p, 1, fit); }
        g.Clear(Color.Transparent); if (Hints && Kind != Hint.None && Grow > 0.02f) DrawHint(); Draw(g, s, HX, HY); g.Flush(FlushIntention.Sync); Native.GdiFlush();
        Marshal.Copy(bits, px, 0, px.Length);
    }
    // Подсказка стоит ровно, даже когда стрелка наклонена, и вырастает из кончика
    void DrawHint() {
        float k = z * Grow, w = Hint.Width(Kind);
        using (var m = new Matrix(k, 0, 0, k, HX, HY)) using (var p = Hint.Make(Kind, Spin)) using (var rim = Line(Color.White, w + 1.7f)) using (var ink = Line(Color.Black, w)) {
            g.Transform = m; g.DrawPath(rim, p); g.DrawPath(ink, p); g.ResetTransform();
        }
    }
    static Pen Line(Color c, float w) { return new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; }
    static readonly Physics calm = new Physics();
    // Спокойная стрелка без подсказки: чтобы курсор, которого сейчас нет на экране, не появился потом со старым кадром
    public bool Rest(uint id) {
        float gr = Grow; Grow = 0; IntPtr h = MakeCursor(calm); Grow = gr; if (h == IntPtr.Zero) return false;
        if (Native.SetSystemCursor(h, id)) return true; Native.DestroyCursor(h); return false;
    }
    IntPtr MakeCursor(Physics p) {
        Render(p);
        // честная маска прозрачности, как у обычных курсоров
        Array.Clear(and, 0, and.Length);
        for (int i = 0; i < px.Length; i++) if ((px[i] >> 24 & 255) == 0) and[i >> 3] |= (byte)(0x80 >> (i & 7));
        Native.SetBitmapBits(mask, and.Length, and);
        var ii = new Native.ICONINFO { fIcon = false, x = HX, y = HY, mask = mask, color = dib };
        return Native.CreateIconIndirect(ref ii);
    }
    // картинка живой стрелки для следа; кольцо из 32 буферов, чтобы не мусорить памятью
    readonly Sprite[] ring = new Sprite[32]; int ri;
    public Sprite TakeSprite() {
        ri = (ri + 1) % ring.Length; var s = ring[ri] ?? (ring[ri] = new Sprite { W = N, H = N, HX = HX, HY = HY, Px = new int[N * N] });
        for (int i = 0; i < px.Length; i++) { int c = px[i], a = c >> 24 & 255; s.Px[i] = a == 0 ? 0 : a << 24 | (c >> 16 & 255) * a / 255 << 16 | (c >> 8 & 255) * a / 255 << 8 | (c & 255) * a / 255; }
        s.Measure(); return s;
    }
    public bool TouchesEdge() {
        for (int i = 0; i < N; i++) foreach (int c in new[] { px[i], px[(N - 1) * N + i], px[i * N], px[i * N + N - 1] }) if ((c >> 24 & 255) > 6) return true;   // еле заметный край тени не в счёт
        return false;
    }
    public bool Skipped;
    public bool Apply(Physics p, uint id, IntPtr shown) {
        IntPtr h = MakeCursor(p);
        if (h == IntPtr.Zero) return false;
        // последняя проверка перед самой заменой: на экране всё ещё тот же курсор?
        if (!Engine.Shown(shown)) { Native.DestroyCursor(h); Skipped = true; return true; }
        Skipped = false;
        if (Native.SetSystemCursor(h, id)) return true;   // Windows сама забирает и удаляет h
        Native.DestroyCursor(h); return false;
    }
    public void Dispose() { g.Dispose(); bmp.Dispose(); pen.Dispose(); if (path != null) path.Dispose(); if (pic != null) { pic.Dispose(); pin.Free(); } Native.DeleteObject(dib); Native.DeleteObject(mask); }
}

// Картинка курсора для следа: предумноженная прозрачность, точка клика, границы непрозрачной части
class Sprite {
    public int W, H, HX, HY, L, T, R, B; public int[] Px; public double Area;
    public void Measure() {
        L = W; T = H; R = B = 0; long sum = 0; for (int i = 0; i < Px.Length; i++) sum += Px[i] >> 24 & 255; Area = sum / 255.0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Px[y * W + x] != 0) { if (x < L) L = x; if (x >= R) R = x + 1; if (y < T) T = y; if (y >= B) B = y + 1; }
    }
    // Средняя толщина картинки вдоль движения: у тонкой палочки след иначе был бы почти прозрачным
    public double Cover(double ux, double uy) {
        double across = Math.Abs(ux) * (B - T) + Math.Abs(uy) * (R - L);
        return Math.Max(2.8, Math.Min(90, Area / Math.Max(1, across) * 1.1));
    }
    // Снимает картинку с любого чужого курсора: рисуем на чёрном и на белом, разница даёт прозрачность
    public static Sprite Grab(IntPtr cur) {
        Native.ICONINFO i; if (cur == IntPtr.Zero || !Native.GetIconInfo(cur, out i)) return null;
        Native.BITMAPDATA d; bool color = i.color != IntPtr.Zero;
        int got = Native.GetObject(color ? i.color : i.mask, Marshal.SizeOf(typeof(Native.BITMAPDATA)), out d);
        if (color) Native.DeleteObject(i.color); if (i.mask != IntPtr.Zero) Native.DeleteObject(i.mask);
        int w = d.w, h = color ? d.h : d.h / 2; if (got == 0 || w < 1 || h < 1 || w > 256 || h > 256) return null;
        var b = new Native.BMI { size = 40, w = w, h = -h, planes = 1, bpp = 32 }; IntPtr bits;
        IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero), dib = Native.CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) { Native.DeleteDC(dc); return null; }
        IntPtr old = Native.SelectObject(dc, dib); var bl = new int[w * h]; var wh = new int[w * h];
        Marshal.Copy(bl, 0, bits, bl.Length); Native.DrawIconEx(dc, 0, 0, cur, w, h, 0, IntPtr.Zero, 3); Native.GdiFlush(); Marshal.Copy(bits, bl, 0, bl.Length);
        for (int k = 0; k < wh.Length; k++) wh[k] = 0xFFFFFF;
        Marshal.Copy(wh, 0, bits, wh.Length); Native.DrawIconEx(dc, 0, 0, cur, w, h, 0, IntPtr.Zero, 3); Native.GdiFlush(); Marshal.Copy(bits, wh, 0, wh.Length);
        Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc);
        for (int k = 0; k < bl.Length; k++) {
            int a = 255 - ((wh[k] >> 8 & 255) - (bl[k] >> 8 & 255)); a = Math.Max(0, Math.Min(255, a));
            bl[k] = a << 24 | Math.Min(a, bl[k] >> 16 & 255) << 16 | Math.Min(a, bl[k] >> 8 & 255) << 8 | Math.Min(a, bl[k] & 255);
        }
        var s = new Sprite { W = w, H = h, HX = i.x, HY = i.y, Px = bl }; s.Measure(); return s.R > s.L ? s : null;   // невидимый курсор следа не оставляет
    }
}

// Мягкий сплошной смаз за курсором. Рисуется в отдельном прозрачном окне, сам курсор не подменяет.
unsafe class Trail : IDisposable {
    public double Length = 0.025, Opacity = 0.70, MinSpeed = 1250, Lead = 0.0045;   // длина (с), плотность, порог (точек/с, около 29 см/с), упреждение (с)
    const int Max = 1000;
    struct Pt { public double t; public int x, y; public Sprite s; }
    readonly List<Pt> h = new List<Pt>(64); IntPtr kind;
    ulong[] a = new ulong[0], b = new ulong[0];
    IntPtr dc, dib, oldBmp, bits; int cw, ch; bool shown; double level;
    public int X, Y, W, H, Drawn; public IntPtr Wnd;
    public int* Bits { get { return (int*)bits; } } public int Stride { get { return cw; } }

    public void Clear() { h.Clear(); level = 0; Hide(); }
    void Hide() { if (shown) { shown = false; Native.SetWindowPos(Wnd, IntPtr.Zero, 0, 0, 0, 0, 0x4097); } }
    public void Add(double t, int x, int y, Sprite s, IntPtr cursor) {
        // курсор сменился (стрелка, палочка, рука): весь след сразу перенимает новую форму
        if (cursor != kind) { kind = cursor; for (int i = 0; i < h.Count; i++) { var o = h[i]; o.s = s; h[i] = o; } }
        if (h.Count > 0) {
            var l = h[h.Count - 1];
            if (Math.Abs(x - l.x) + Math.Abs(y - l.y) > 900) h.Clear();   // курсор перепрыгнул, а не проехал
        }
        h.Add(new Pt { t = t, x = x, y = y, s = s });
        while (h.Count > 1 && h[1].t < t - Length) h.RemoveAt(0);
    }
    // Где курсор окажется, пока след дойдёт до экрана. При торможении упреждение гаснет, чтобы след не выскакивал вперёд
    bool Ahead(out Pt e) {
        int n = h.Count; e = new Pt(); if (n < 4) return false;
        Pt c = h[n - 1], m = c, o = c; int i = n - 2;
        for (; i >= 0; i--) { m = h[i]; if (c.t - m.t >= 0.0045) break; }
        for (; i >= 0; i--) { o = h[i]; if (m.t - o.t >= 0.0045) break; }
        if (c.t - m.t < 0.003 || m.t - o.t < 0.003) return false;
        double vx = (c.x - m.x) / (c.t - m.t), vy = (c.y - m.y) / (c.t - m.t), wx = (m.x - o.x) / (m.t - o.t), wy = (m.y - o.y) / (m.t - o.t);
        double v = Math.Sqrt(vx * vx + vy * vy), w = Math.Sqrt(wx * wx + wy * wy); if (v < 200 || w < 200) return false;
        double turn = Math.Max(0, (vx * wx + vy * wy) / (v * w)), slow = Math.Min(1, v / w), k = Lead * turn * turn * slow * slow;
        e = c; e.t = c.t + k; e.x = (int)Math.Round(c.x + vx * k); e.y = (int)Math.Round(c.y + vy * k);
        return e.x != c.x || e.y != c.y;
    }
    // Складывает смаз в картинку. false = рисовать нечего
    public bool Compose() {
        Pt e; bool ext = Ahead(out e); if (ext) h.Add(e);
        try { return Build(); } finally { if (ext) h.RemoveAt(h.Count - 1); }
    }
    bool Build() {
        int n = h.Count; if (n < 2) { level = 0; return false; }
        double now = h[n - 1].t, path = 0; int l = int.MaxValue, t = l, r = int.MinValue, bt = r, first = n - 1;
        for (int i = n - 1; i >= 0; i--) {
            var p = h[i]; if (p.s == null) break;
            int nl = Math.Min(l, p.x - p.s.HX + p.s.L), nt = Math.Min(t, p.y - p.s.HY + p.s.T), nr = Math.Max(r, p.x - p.s.HX + p.s.R), nb = Math.Max(bt, p.y - p.s.HY + p.s.B);
            // каждый отрезок рисуется картинкой более нового конца, поэтому учитываем и её у старого конца
            if (i < n - 1) { var q = h[i + 1].s; nl = Math.Min(nl, p.x - q.HX + q.L); nt = Math.Min(nt, p.y - q.HY + q.T); nr = Math.Max(nr, p.x - q.HX + q.R); nb = Math.Max(nb, p.y - q.HY + q.B); }
            if (nr - nl > Max || nb - nt > Max) break;
            l = nl; t = nt; r = nr; bt = nb; first = i;
            if (i < n - 1) path += Math.Sqrt((double)(h[i + 1].x - p.x) * (h[i + 1].x - p.x) + (double)(h[i + 1].y - p.y) * (h[i + 1].y - p.y));
        }
        double want = (path / Math.Max(Length, now - h[0].t) / MinSpeed - 0.7) / 0.6; want = Math.Max(0, Math.Min(1, want));   // плавно проявляется около порога
        level += (want - level) * 0.5; if (Opacity <= 0) return false; if (first >= n - 1 || path < 3 || level < 0.02) return false;
        X = l; Y = t; W = r - l; H = bt - t; if (W < 1 || H < 1) return false;
        int m = W * H; if (a.Length < m) { a = new ulong[m + m / 4]; b = new ulong[a.Length]; } else { Array.Clear(a, 0, m); Array.Clear(b, 0, m); }
        double perPx = Opacity * level * 65536;
        for (int i = first; i < n - 1; i++) {
            Pt p = h[i], q = h[i + 1]; double dx = q.x - p.x, dy = q.y - p.y, len = Math.Sqrt(dx * dx + dy * dy); if (len < 0.5) continue;
            int steps = (int)Math.Ceiling(len) * (q.s.R - q.s.L > 44 ? 1 : 2); double each = perPx / q.s.Cover(dx / len, dy / len) * len / steps; Sprite s = q.s; int sw = s.R - s.L;
            for (int k = 0; k < steps; k++) {
                double u = (k + 0.5) / steps, age = (now - (p.t + (q.t - p.t) * u)) / Length; if (age >= 1) continue;
                uint w = (uint)(each * (1 - age)); if (w == 0) continue;
                int ox = (int)Math.Floor(p.x + dx * u + 0.5) - s.HX - X, oy = (int)Math.Floor(p.y + dy * u + 0.5) - s.HY - Y;
                fixed (int* src = s.Px) fixed (ulong* pa = a, pb = b) for (int y = s.T; y < s.B; y++) {
                    int row = oy + y; if (row < 0 || row >= H || ox + s.L < 0 || ox + s.R > W) continue;
                    int* sp = src + y * s.W + s.L; ulong* da = pa + row * W + ox + s.L; ulong* db = pb + row * W + ox + s.L;
                    for (int x = 0; x < sw; x++) { uint c = (uint)sp[x]; if (c == 0) continue; da[x] += ((c & 255) | (ulong)(c >> 16 & 255) << 32) * w; db[x] += ((c >> 8 & 255) | (ulong)(c >> 24) << 32) * w; }
                }
            }
        }
        if (!Canvas(W, H)) return false;
        double cap = 255.0 * 65536 * Opacity;
        for (int y = 0; y < H; y++) {
            int* o = (int*)bits + y * cw;
            for (int x = 0; x < W; x++) {
                ulong pa = a[y * W + x], pb = b[y * W + x]; uint al = (uint)(pb >> 32); if (al == 0) { o[x] = 0; continue; }
                double k = al > cap ? cap / al : 1; k /= 65536;
                o[x] = (int)(al * k) << 24 | (int)((uint)(pa >> 32) * k) << 16 | (int)((uint)pb * k) << 8 | (int)((uint)pa * k);
            }
        }
        return true;
    }
    bool Canvas(int w, int hh) {
        if (dib != IntPtr.Zero && w <= cw && hh <= ch) return true;
        int nw = Math.Max(cw, (w + 127) / 128 * 128), nh = Math.Max(ch, (hh + 127) / 128 * 128); Free();
        var i = new Native.BMI { size = 40, w = nw, h = -nh, planes = 1, bpp = 32 };
        dc = Native.CreateCompatibleDC(IntPtr.Zero); dib = Native.CreateDIBSection(dc, ref i, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) { Free(); return false; }
        oldBmp = Native.SelectObject(dc, dib); cw = nw; ch = nh; return true;
    }
    void Free() {
        if (dib != IntPtr.Zero) { Native.SelectObject(dc, oldBmp); Native.DeleteObject(dib); } if (dc != IntPtr.Zero) Native.DeleteDC(dc);
        dc = dib = IntPtr.Zero; cw = ch = 0;
    }
    public void Show() {
        if (Wnd == IntPtr.Zero) return;
        if (!Compose()) { Hide(); if (h.Count > 0 && cw * ch > 512 * 512 && level < 0.02) { Free(); a = b = new ulong[0]; } return; }
        var pos = new Native.XY { x = X, y = Y }; var size = new Native.XY { x = W, y = H }; var at = new Native.XY(); var bl = new Native.BLEND { alpha = 255, fmt = 1 };
        Native.UpdateLayeredWindow(Wnd, IntPtr.Zero, ref pos, ref size, dc, ref at, 0, ref bl, 2); Drawn++;
        if (!shown) { shown = true; Native.SetWindowPos(Wnd, (IntPtr)(-1), 0, 0, 0, 0, 0x4053); }
    }
    public void Dispose() { Hide(); Free(); }
}

class TrailWindow : NativeWindow {
    public TrailWindow() { CreateHandle(new CreateParams { Caption = "TiltailTrail", Style = unchecked((int)0x80000000), ExStyle = 0x080800A8, Width = 1, Height = 1 }); }
}

class Engine {
    volatile bool stop; volatile Config cfg = Config.From(Preset.Default.V); volatile bool on = true; volatile bool pause = true; volatile bool blur = true; public IntPtr TrailWnd; volatile bool kick;
    volatile bool one, hints = true;
    public bool One { get { return one; } set { one = value; } }          // одна стрелка вместо палочки, руки, стрелок размера и т.д.
    public bool Hints { get { return hints; } set { hints = value; } }    // значки у кончика
    public Func<double, double[]> Demo;        // для самопроверки: поддельные движения вместо мыши
    public StringBuilder Log; public int Frames, Fails, Silent; public double WorkMs, MaxMs;
    Thread th;
    public Config Cfg { get { return cfg; } set { cfg = value; } }
    public bool PauseInGames { get { return pause; } set { pause = value; } }
    public void Kick() { kick = true; }
    public bool On { get { return on; } set { on = value; } }
    public bool Blur { get { return blur; } set { blur = value; } }
    public void Start() { th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; th.Start(); }
    public void Stop() { stop = true; if (th != null) th.Join(1000); Native.RestoreCursors(); }

    static readonly IntPtr ArrowId = Native.LoadCursor(IntPtr.Zero, (IntPtr)32512);
    // Курсоры, которые заменяет «Один курсор на всё», и их подсказки. Прицел и прочие редкие не трогаем
    public static readonly uint[] Ids = { 32512, 32513, 32514, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650 };
    public static readonly int[] Kinds = { Hint.None, Hint.Text, Hint.Load, Hint.NWSE, Hint.NESW, Hint.WE, Hint.NS, Hint.Move, Hint.No, Hint.Link, Hint.Load };
    public static bool Shown(IntPtr h) {
        var c = new Native.CURSORINFO(); c.cb = Marshal.SizeOf(typeof(Native.CURSORINFO));
        return Native.GetCursorInfo(ref c) && (c.flags & 1) != 0 && c.h == h;
    }
    // чёрно-белый курсор на месте стрелки = другая программа подставила невидимую пустышку
    static bool ArrowIsMono() {
        Native.ICONINFO i; if (!Native.GetIconInfo(ArrowId, out i)) return false;
        bool mono = i.color == IntPtr.Zero; if (!mono) Native.DeleteObject(i.color); if (i.mask != IntPtr.Zero) Native.DeleteObject(i.mask);
        return mono;
    }
    // Полноэкранные программы, которые не игры: в них курсор остаётся живым
    static readonly HashSet<string> NotGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "firefox", "chrome", "msedge", "opera", "opera_gx", "browser", "brave", "vivaldi", "chromium", "waterfox", "librewolf", "zen", "floorp", "thorium", "arc", "iexplore", "msedgewebview2",
        "vlc", "mpv", "mpvnet", "PotPlayer", "PotPlayer64", "PotPlayerMini", "PotPlayerMini64", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "KMPlayer", "KMPlayer64", "GOM", "GOM64", "SMPlayer", "wmplayer", "Microsoft.Media.Player", "Video.UI", "kodi", "Plex", "Stremio", "stremio-shell-ng", "ApplicationFrameHost",
        "Discord", "DiscordPTB", "DiscordCanary", "Telegram", "AyuGram", "WhatsApp", "Zoom", "ms-teams", "Teams", "Skype", "Slack", "Spotify", "claude",
        "explorer", "SnippingTool", "ScreenClippingHost", "ShareX", "Lightshot", "Greenshot", "NVIDIA Overlay", "obs64", "mstsc", "POWERPNT", "Photos", "Tiltail" };
    public static bool IsGame(bool caption, Native.RECT r, Native.RECT m, string cls, string exe) {
        if (caption) return false;   // есть заголовок = обычное или развёрнутое окно
        if (r.l > m.l + 1 || r.t > m.t + 1 || r.r < m.r - 1 || r.b < m.b - 1) return false;
        // рабочий стол и служебные окна Windows тоже во весь экран, но это не игры
        if (cls == "Progman" || cls == "WorkerW" || cls == "XamlExplorerHostIslandWindow" || cls == "Windows.UI.Core.CoreWindow" || cls == "ForegroundStaging") return false;
        return !NotGames.Contains(exe);
    }
    static string ExeOf(IntPtr w) {
        uint pid; Native.GetWindowThreadProcessId(w, out pid); IntPtr p = Native.OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return "";
        var s = new StringBuilder(1024); int n = s.Capacity; bool ok = Native.QueryFullProcessImageName(p, 0, s, ref n); Native.CloseHandle(p);
        return ok ? Path.GetFileNameWithoutExtension(s.ToString()) : "";
    }
    static bool GameWindow(IntPtr w, IntPtr mon) {
        Native.RECT r; if (w == IntPtr.Zero || Native.MonitorFromWindow(w, 2) != mon || !Native.GetWindowRect(w, out r)) return false;
        int st = Native.GetWindowLong(w, -16); if ((st & 0x10000000) == 0) return false;
        var mi = new Native.MONITORINFO(); mi.cb = Marshal.SizeOf(typeof(Native.MONITORINFO)); if (!Native.GetMonitorInfo(mon, ref mi)) return false;
        bool cap = (st & 0xC00000) == 0xC00000; if (!IsGame(cap, r, mi.mon, "", "")) return false;   // почти всегда выходим здесь, не спрашивая имя программы
        var s = new StringBuilder(64); Native.GetClassName(w, s, 64); return IsGame(cap, r, mi.mon, s.ToString(), ExeOf(w));
    }
    // Игра на том мониторе, где сейчас курсор: на соседнем мониторе он остаётся живым
    static bool GameHere(int x, int y) {
        var p = new Native.XY { x = x, y = y }; IntPtr mon = Native.MonitorFromPoint(p, 2);
        return GameWindow(Native.GetForegroundWindow(), mon) || GameWindow(Native.GetAncestor(Native.WindowFromPoint(p), 2), mon);
    }
    public int Restarts;
    void Loop() {
        while (!stop) {
            try { Run(); }
            catch (Exception e) {   // сбой не должен оставлять без живого курсора: записываем и запускаемся снова
                Restarts++; try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Tiltail-error.txt"), DateTime.Now + "  #" + Restarts + "\r\n" + e); } catch { }
            }
            finally { Native.RestoreCursors(); }
            if (!stop) Thread.Sleep(Math.Min(5000, 200 * Restarts));
        }
    }
    void Run() {
        IntPtr timer = Native.CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x1F0003);
        var ph = new Physics(); var clock = Stopwatch.StartNew();
        var ci = new Native.CURSORINFO(); ci.cb = Marshal.SizeOf(typeof(Native.CURSORINFO));
        Native.GetCursorInfo(ref ci);
        int lx = ci.x, ly = ci.y; double last = 0, lastFs = -1, pressUntil = 0, lastLog = -1; bool fs = false, applied = false, still = false;
        bool ownMono = ArrowIsMono(); double la = 999, l1 = 0, l2 = 0, lq = 0;
        Sprite live = null; var others = new Dictionary<IntPtr, Sprite>(); double flush = 0;
        Config used = null; Painter pt = null;
        var own = new Dictionary<IntPtr, int>(); bool loaded = false, stale = false; int at = -1, kind = 0, lk = 0, step = 0, ls = 0; double grow = 0, lg = 0, speed = 0;
        using (var tr = new Trail { Wnd = TrailWnd }) try { while (!stop) {
            long due = still ? -100000 : -50000;   // 5 мс в движении, 10 мс в покое
            if (timer == IntPtr.Zero || !Native.SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) Thread.Sleep(5);
            else Native.WaitForSingleObject(timer, 100);
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(now - last, 0.05); last = now;
            ci.cb = Marshal.SizeOf(typeof(Native.CURSORINFO));   // Windows 11 обнуляет размер после каждого чтения
            if (!Native.GetCursorInfo(ref ci)) continue;   // экран блокировки и т.п.
            if (now - lastFs > 0.25) {
                fs = pause && Demo == null && GameHere(ci.x, ci.y); lastFs = now;
                own.Clear(); for (int i = 0; i < Ids.Length; i++) { IntPtr c = Native.LoadCursor(IntPtr.Zero, (IntPtr)(int)Ids[i]); if (c != IntPtr.Zero) own[c] = i; }
            }
            bool all = one, tips = all && hints;
            double dx = ci.x - lx, dy = ci.y - ly; lx = ci.x; ly = ci.y;
            Config cf = cfg;
            if (cf != used || pt.Hints != tips) {   // подвинули ползунок, выбрали пресет или переключили подсказки
                if (pt == null || pt.Size != cf.Size || pt.Look != cf.Look || pt.Hints != tips) { if (pt != null) pt.Dispose(); pt = new Painter(cf.Look, cf.Size, tips); ph.Bx = cf.Look.Bx; ph.By = cf.Look.By; live = null; stale = true; }
                used = cf; ph.F = cf.F; tr.Opacity = cf.Opacity; tr.Length = cf.Length; still = false; la = 999;
            }
            if (!on || fs) { if (applied || loaded) { Native.RestoreCursors(); applied = loaded = false; grow = 0; at = -1; live = null; ph.Reset(); } tr.Clear(); still = true; continue; }
            if (loaded && !all) { Native.RestoreCursors(); loaded = applied = still = false; la = 999; others.Clear(); }   // режим выключили: возвращаем палочку, руку и остальные
            if (all && (!loaded || stale)) { foreach (uint id in Ids) pt.Rest(id); loaded = true; still = false; la = 999; others.Clear(); }
            stale = false;
            int was = at; if ((ci.flags & 1) == 0) at = -1; else if (!all) at = ci.h == ArrowId ? 0 : -1; else if (!own.TryGetValue(ci.h, out at)) at = -1;
            if (at != was) { still = false; la = 999; if (tips && was > 0 && grow > 0) pt.Rest(Ids[was]); }
            speed += (Math.Sqrt(dx * dx + dy * dy) / Math.Max(dt, 0.001) - speed) * (1 - Math.Exp(-dt / 0.03));
            // подсказка: старая прячется, новая вырастает. На быстрых пролётах над текстом и ссылками не мельтешит
            int want = tips && at >= 0 ? Kinds[at] : Hint.None; if ((want == Hint.Text || want == Hint.Link) && speed > 1500 && kind != want) want = Hint.None;
            if (at < 0) { grow = 0; kind = Hint.None; }
            if (kind != want) { grow -= dt / 0.05; if (grow <= 0) { grow = 0; kind = want; } } else if (kind != Hint.None && grow < 1) grow = Math.Min(1, grow + dt / 0.11);
            bool busy = kind != want || (kind != Hint.None && (grow < 1 || kind == Hint.Load)); if (busy) still = false;
            if (kind == Hint.Load) step = (int)(now * 45); pt.Kind = kind; pt.Grow = (float)(1 - (1 - grow) * (1 - grow)); pt.Spin = step * 8 % 360;
            bool down = (Native.GetAsyncKeyState(1) | Native.GetAsyncKeyState(2) | Native.GetAsyncKeyState(4)) < 0;
            if (Demo != null) { var d = Demo(now); dx = d[0] * dt; dy = d[1] * dt; down = d[2] > 0; }
            if (down) pressUntil = Math.Max(pressUntil, now + 0.06);   // быстрый клик тоже должен быть виден
            if (kick) { kick = false; ph.Kick(); }
            ph.Step(dx, dy, down || now < pressUntil, dt);
            if (!blur || cf.Opacity <= 0) tr.Clear();
            else {
                if (now > flush) { others.Clear(); flush = now + 2; }   // вдруг программа перерисовала свой курсор
                Sprite sp = null;
                if ((ci.flags & 1) != 0) { if (at >= 0 && live != null) sp = live; else if (!others.TryGetValue(ci.h, out sp)) others[ci.h] = sp = Sprite.Grab(ci.h); }
                tr.Add(now, ci.x, ci.y, sp, at >= 0 ? ArrowId : ci.h); tr.Show();
            }
            bool quiet = ph.Quiet && dx == 0 && dy == 0 && !down && !busy;
            if (quiet && still && applied) continue;               // всё улеглось: ничего не перерисовываем
            // меняем только тот курсор, который сейчас на экране; чужие не трогаем вообще
            if (at < 0 || (!ownMono && ArrowIsMono())) { Silent++; still = false; la = 999; if (quiet) ph.Reset(); continue; }
            if (quiet) ph.Reset();
            else if (Math.Abs(ph.Angle - la) < 0.35 && Math.Abs(ph.E1 - l1) + Math.Abs(ph.E2 - l2) < 0.006 && Math.Abs(ph.Sq - lq) < 0.006 && Math.Abs(grow - lg) < 0.04 && kind == lk && step == ls) { still = false; continue; }   // разницы не видно: лишний раз не меняем
            double t0 = clock.Elapsed.TotalMilliseconds;
            if (!pt.Apply(ph, Ids[at], ci.h)) Fails++; else if (pt.Skipped) { Silent++; still = false; la = 999; continue; } else { applied = true; if (blur) live = pt.TakeSprite(); else live = null; la = ph.Angle; l1 = ph.E1; l2 = ph.E2; lq = ph.Sq; lg = grow; lk = kind; ls = step; }
            double w = clock.Elapsed.TotalMilliseconds - t0; WorkMs += w; if (w > MaxMs) MaxMs = w; Frames++;
            still = quiet;
            if (Log != null && now - lastLog > 0.05) { lastLog = now; Log.AppendFormat("{0:F2} pos {1},{2} cur {3} angle {4:F1} e {5:F2},{6:F2} sq {7:F2}\r\n", now, ci.x, ci.y, ci.h, ph.Angle, ph.E1, ph.E2, ph.Sq); }
        } } finally { if (pt != null) pt.Dispose(); }
    }
}

