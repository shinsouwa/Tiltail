// Как выглядит стрелка: из Windows (файл курсора пользователя) или нарисованная Tiltail.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Размер 100% = обычный размер курсора Windows. (0,0) = точка клика
class Look {
    public Func<GraphicsPath> Path;            // нарисованная стрелка
    public Sprite Img; public float Unit;      // или картинка; Unit = сколько единиц в одной её точке
    public float K = 1;                        // во сколько раз Windows увеличивает курсоры из-за масштаба экрана
    public float[] Ends;                       // крайние точки формы: x, y, x, y...
    public double Bx = 0.5, By = 0.87;         // куда смотрит «тело» от точки клика
    public RectangleF Box { get { float l = 999, t = 999, r = -999, b = -999; for (int i = 0; i < Ends.Length; i += 2) { l = Math.Min(l, Ends[i]); r = Math.Max(r, Ends[i]); t = Math.Min(t, Ends[i + 1]); b = Math.Max(b, Ends[i + 1]); } return RectangleF.FromLTRB(l, t, r, b); } }

    public static Look Drawn(Func<GraphicsPath> make, float k) {
        var o = new Look { Path = make, K = k };
        using (var p = make()) using (var w = new Pen(Color.Black, 2.5f) { LineJoin = LineJoin.Round }) { p.Widen(w, null, 0.1f); o.Edges(p.PathPoints); }
        return o;
    }
    public static Look Picture(Sprite s, int baseSize) {
        float u = baseSize / (float)s.W, k = baseSize / 32f; var o = new Look { Img = s, Unit = u / k, K = k }; var pts = new List<PointF>(); double sx = 0, sy = 0, sum = 0;
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) {
            int a = s.Px[y * s.W + x] >> 24 & 255; if (a == 0) continue; sum += a; sx += a * (x + .5 - s.HX); sy += a * (y + .5 - s.HY);
            if (a > 3) { pts.Add(new PointF((x - s.HX) * o.Unit, (y - s.HY) * o.Unit)); pts.Add(new PointF((x + 1 - s.HX) * o.Unit, (y + 1 - s.HY) * o.Unit)); }
        }
        if (pts.Count == 0) return null; o.Edges(pts); sx /= sum; sy /= sum; double d = Math.Sqrt(sx * sx + sy * sy);
        // обычная стрелка или точка клика посередине: оставляем привычное направление; иначе берём настоящее
        if (d > 0.12 * Math.Max(s.R - s.L, s.B - s.T) && (sx * 0.5 + sy * 0.87) / d < 0.93) { o.Bx = sx / d; o.By = sy / d; }
        return o;
    }
    void Edges(IList<PointF> pts) {   // 24 самые дальние точки по кругу: по ним видно, поместится ли стрелка в картинку
        Ends = new float[48];
        for (int i = 0; i < 24; i++) {
            double a = i * Math.PI / 12, c = Math.Cos(a), s = Math.Sin(a), best = double.MinValue;
            foreach (var p in pts) { double v = p.X * c + p.Y * s; if (v > best) { best = v; Ends[i * 2] = p.X; Ends[i * 2 + 1] = p.Y; } }
        }
    }
}

static class Looks {
    public const int Windows = 0, Dart = 1, Classic = 2;
    static volatile Look[] all = { Look.Drawn(MakeDart, 1), Look.Drawn(MakeDart, 1), Look.Drawn(MakeClassic, 1) };
    public static Look Get(int i) { return all[i]; }

    [DllImport("user32.dll")] static extern IntPtr CreateIconFromResourceEx(byte[] b, int n, bool icon, int ver, int w, int h, int fl);
    static string File_() { using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")) return Environment.ExpandEnvironmentVariables((k == null ? null : k.GetValue("Arrow") as string) ?? ""); }
    // Меняется, когда человек ставит другой курсор или его размер
    public static string Stamp() {
        try { string f = File_(); using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")) return f + "|" + (k == null ? null : k.GetValue("CursorBaseSize")) + "|" + (File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks : 0); } catch (Exception) { return ""; }
    }
    // Вызывать, когда на экране обычные курсоры, а не наши
    public static void Load() { Load(0); }
    public static void Load(int known) {
        Sprite now = Sprite.Grab(Native.LoadCursor(IntPtr.Zero, (IntPtr)32512)); int size = known > 0 ? known : now == null ? 32 : now.W; Look sys = null;
        try { string f = File_(); if (File.Exists(f)) { var s = Read(File.ReadAllBytes(f)); if (s != null) sys = Look.Picture(s, size); } } catch (Exception) { }
        if (sys == null && now != null) sys = Look.Picture(Sharp(now), size);
        float k = size / 32f; var dart = Look.Drawn(MakeDart, k); all = new[] { sys ?? dart, dart, Look.Drawn(MakeClassic, k) };
    }
    // Самая подходящая картинка из файла .cur или первый кадр .ani
    public static Sprite Read(byte[] b) {
        int at = 0;
        if (b.Length > 12 && b[0] == 'R' && b[1] == 'I') {
            at = -1; for (int i = 12; i + 8 < b.Length; i++) if (b[i] == 'i' && b[i + 1] == 'c' && b[i + 2] == 'o' && b[i + 3] == 'n') { at = i + 8; break; }
            if (at < 0) return null;
        }
        int n = BitConverter.ToUInt16(b, at + 4), best = -1, bw = 0, bb = 0;
        for (int i = 0; i < n; i++) {   // не меньше 96 точек, но и не огромную: дальше разницы не видно
            int e = at + 6 + 16 * i, w = b[e] == 0 ? 256 : b[e], o = at + BitConverter.ToInt32(b, e + 12), bpp = b[o] == 0x89 ? 32 : BitConverter.ToUInt16(b, o + 14);
            bool better = best < 0 || (w == bw ? bpp > bb : bw < 96 ? w > bw : w >= 96 && w < bw); if (better) { best = e; bw = w; bb = bpp; }
        }
        if (best < 0) return null;
        int len = BitConverter.ToInt32(b, best + 8), off = at + BitConverter.ToInt32(b, best + 12), h = b[best + 1] == 0 ? 256 : b[best + 1]; var d = new byte[len + 4];
        Array.Copy(b, best + 4, d, 0, 4); Array.Copy(b, off, d, 4, len); IntPtr c = CreateIconFromResourceEx(d, d.Length, false, 0x30000, bw, h, 0); if (c == IntPtr.Zero) return null;
        var s = Sprite.Grab(c); Native.DestroyCursor(c); return s == null ? null : Sharp(s);
    }
    // Маленькую картинку увеличивает, сохраняя чёткие края: иначе при наклоне она мылится
    public static Sprite Sharp(Sprite s) {
        if (s.W >= 96) return s; int f = (int)Math.Ceiling(128.0 / s.W), w = s.W * f, h = s.H * f; var o = new Sprite { W = w, H = h, HX = s.HX * f, HY = s.HY * f, Px = new int[w * h] };
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            double u = (x + .5) / f - .5, v = (y + .5) / f - .5; int ix = (int)Math.Floor(u), iy = (int)Math.Floor(v); double fx = u - ix, fy = v - iy; int res = 0, al = 0;
            for (int sh = 24; sh >= 0; sh -= 8) {
                double sum = 0; int lo = 255, hi = 0;
                for (int j = -1; j < 3; j++) for (int i = -1; i < 3; i++) {
                    int c = At(s, ix + i, iy + j) >> sh & 255; sum += c * Cubic(i - fx) * Cubic(j - fy);
                    if (i >= 0 && i < 2 && j >= 0 && j < 2) { lo = Math.Min(lo, c); hi = Math.Max(hi, c); }
                }
                double r = hi - lo, t = r < 1 ? 0 : Math.Max(0, Math.Min(1, (sum - lo) / r)); if (r > 0) t = Math.Max(0, Math.Min(1, (t - .5) * (1 + r / 255.0 * 1.6) + .5));
                int q = (int)Math.Round(lo + r * t); if (sh == 24) al = q; else q = Math.Min(q, al); res |= q << sh;
            }
            o.Px[y * w + x] = res;
        }
        o.Measure(); return o;
    }
    static int At(Sprite s, int x, int y) { return x < 0 || y < 0 || x >= s.W || y >= s.H ? 0 : s.Px[y * s.W + x]; }
    static double Cubic(double x) { x = Math.Abs(x); return x < 1 ? 1.5 * x * x * x - 2.5 * x * x + 1 : x < 2 ? -.5 * x * x * x + 2.5 * x * x - 4 * x + 2 : 0; }

    // ---------- стрелки Tiltail: x вдоль оси, y поперёк, радиус скругления ----------
    static GraphicsPath MakeDart() { return Poly(64, 0, 0, 1.3, 18, -7.7, 2.6, 11.9, 0, 1.2, 18, 7.7, 2.6); }
    static GraphicsPath MakeClassic() { return Poly(64, 0, 0, 1.2, 14.6, -7.2, 2.4, 12.2, -2.1, .8, 19.6, -2.1, 1.6, 19.6, 2.1, 1.6, 12.2, 2.1, .8, 14.6, 7.2, 2.4); }
    static GraphicsPath Poly(float turn, params double[] a) {
        var p = new GraphicsPath(); int n = a.Length / 3; PointF prev = PointF.Empty;
        for (int i = 0; i < n; i++) {
            double x = a[i * 3], y = a[i * 3 + 1], r = a[i * 3 + 2]; int q = (i + n - 1) % n, w = (i + 1) % n;
            double ax = a[q * 3] - x, ay = a[q * 3 + 1] - y, bx = a[w * 3] - x, by = a[w * 3 + 1] - y, la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by); r = Math.Min(r, Math.Min(la, lb) * .48);
            var s = P(x + ax / la * r, y + ay / la * r); var e = P(x + bx / lb * r, y + by / lb * r); const double k = .4;
            if (i > 0) p.AddLine(prev, s); p.AddBezier(s, P(x + ax / la * r * k, y + ay / la * r * k), P(x + bx / lb * r * k, y + by / lb * r * k), e); prev = e;
        }
        p.CloseFigure(); using (var m = new Matrix()) { m.Rotate(turn); p.Transform(m); } return p;
    }
    static PointF P(double x, double y) { return new PointF((float)x, (float)y); }
}
