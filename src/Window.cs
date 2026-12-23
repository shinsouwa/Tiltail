// Окно настроек. Рисует себя целиком: живое поле сверху, пресеты и плашки-ползунки снизу.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class SettingsWindow : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int a, ref int v, int n);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, string b);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr w);

    const int LW = 940, LH = 636, Split = 380;   // размеры в условных точках при масштабе 100%
    static readonly string[] NamesRu = { "Размер", "Наклон", "Плавность", "Растяжение", "Пружина", "Сжатие", "Плотность", "Длина" }, NamesEn = { "Size", "Tilt", "Smoothness", "Stretch", "Spring", "Press", "Density", "Length" };
    static readonly string[] UnitsRu = { "%", "°", "%", "%", "%", "%", "%", " мс" }, UnitsEn = { "%", "°", "%", "%", "%", "%", "%", " ms" }, GroupsRu = { "Стрелка", "Характер", "След" }, GroupsEn = { "Arrow", "Character", "Trail" };
    static string[] Names { get { return Tr.Ru ? NamesRu : NamesEn; } } static string[] Units { get { return Tr.Ru ? UnitsRu : UnitsEn; } } static string[] Groups { get { return Tr.Ru ? GroupsRu : GroupsEn; } }
    static readonly Color Bg = Color.FromArgb(5, 5, 6), Ink = Color.FromArgb(244, 244, 245), Dim = Color.FromArgb(154, 154, 162), Soft = Color.FromArgb(141, 141, 149);

    readonly App app; readonly Settings S;
    float s = 1; IntPtr dc, dib, oldBmp; Bitmap bmp; IntPtr mem; int[] glow; int glowN; Graphics g; Font fTitle, fHead, fBold, fText, fSmall;
    readonly TextBox box = new TextBox(); readonly Cursor blank;
    readonly float[] fill = new float[8], line = new float[8], hov = new float[8];
    float pillX, pillW, scroll, scrollTo, saveT, sysT, pauseT, autoT, blurT, oneT, hintT, stripW; bool sys, auto, dirty = true, lowDirty = true, scrollToCur = true, boxOn, wasChanged;
    int drag = -1, over = -1, ask = -1; string hot = "", note = ""; double askUntil;
    readonly List<RectangleF> pills = new List<RectangleF>();
    // живое поле
    readonly float[] dx0, dy0, ox, oy, ux, uy; readonly Physics ph = new Physics(), rest = new Physics(); Painter pt; Painter[] thumb = new Painter[3]; readonly Trail tr = new Trail { Lead = 0 };
    double px = 470, py = 170, wander, last; bool inside, down; readonly List<double[]> waves = new List<double[]>(); readonly Stopwatch clock = Stopwatch.StartNew();
    Thread pump; volatile bool stop, moving, front = true; int queued;

    public SettingsWindow(App a) : this(a, a.S, 0) { }
    public SettingsWindow(App a, Settings set, float scale) {
        app = a; S = set; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = "Tiltail"; BackColor = Bg; KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        if (a != null) Icon = a.Ico;
        var p = new List<PointF>(); for (int x = 26; x < LW; x += 24) for (int y = 22; y < 342; y += 24) p.Add(new PointF(x, y));
        int n = p.Count; dx0 = new float[n]; dy0 = new float[n]; ox = new float[n]; oy = new float[n]; ux = new float[n]; uy = new float[n];
        for (int i = 0; i < n; i++) { dx0[i] = p[i].X; dy0[i] = p[i].Y; }
        blank = Blank();
        box.BorderStyle = BorderStyle.None; box.BackColor = Color.FromArgb(29, 29, 33); box.ForeColor = Ink; box.MaxLength = 24; box.Visible = false; box.TabStop = false; Controls.Add(box);
        box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSave(); } };
        box.TextChanged += delegate { note = ""; dirty = true; };
        auto = app != null && Autostart.On;
        // сначала на нужный монитор, чтобы узнать его масштаб
        var scr = Screen.FromPoint(Cursor.Position).WorkingArea; Location = new Point(scr.X + scr.Width / 2, scr.Y + scr.Height / 2);
        IntPtr h = Handle; int v = 2; DwmSetWindowAttribute(h, 33, ref v, 4); v = 0x2A2726; DwmSetWindowAttribute(h, 34, ref v, 4);
        CueText();
        Rescale(scale > 0 ? scale : GetDpiForWindow(h) / 96f);
        Location = new Point(scr.X + (scr.Width - Width) / 2, scr.Y + (scr.Height - Height) / 2);
        for (int i = 0; i < 8; i++) fill[i] = Frac(i);
        pauseT = S.Pause ? 1 : 0; oneT = S.One ? 1 : 0; hintT = S.One && S.Hints ? 1 : 0; blurT = S.Blur ? 1 : 0; autoT = auto ? 1 : 0; Step(0.001, false); pillX = pills[S.Cur].X; pillW = pills[S.Cur].Width; scroll = scrollTo;
    }
    void CueText() { SendMessage(box.Handle, 0x1501, (IntPtr)1, Tr.T("Название пресета", "Preset name")); }
    // прозрачный курсор для живого поля: там рисуется своя большая стрелка
    static readonly Cursor Hand = new Cursor(Native.LoadCursor(IntPtr.Zero, (IntPtr)32649));   // системная рука: у Cursors.Hand своя картинка, её не заменить
    static Cursor Blank() {
        var and = new byte[128]; for (int i = 0; i < 128; i++) and[i] = 255;
        IntPtr m = Native.CreateBitmap(32, 32, 1, 1, and), c = Native.CreateBitmap(32, 32, 1, 1, new byte[128]);
        var ii = new Native.ICONINFO { x = 0, y = 0, mask = m, color = c }; IntPtr h = Native.CreateIconIndirect(ref ii);
        Native.DeleteObject(m); Native.DeleteObject(c); return new Cursor(h);
    }
    // сворачивание щелчком на панели задач и тень
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x02020000; c.ClassStyle |= 0x20000; return c; } }

    static Font F(float px, params string[] names) {
        foreach (var n in names) { var f = new Font(n, px, FontStyle.Regular, GraphicsUnit.Pixel); if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return f; f.Dispose(); }
        return new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
    }
    void FreeArt() {
        foreach (IDisposable d in new IDisposable[] { g, bmp, fTitle, fHead, fBold, fText, fSmall, pt, thumb[0], thumb[1], thumb[2] }) if (d != null) d.Dispose(); thumb = new Painter[3];
        pt = null; if (dib != IntPtr.Zero) { Native.SelectObject(dc, oldBmp); Native.DeleteObject(dib); Native.DeleteDC(dc); dib = IntPtr.Zero; }
    }
    void Rescale(float k) {
        FreeArt(); s = k; int w = (int)Math.Round(LW * s), h = (int)Math.Round(LH * s); ClientSize = new Size(w, h);
        var b = new Native.BMI { size = 40, w = w, h = -h, planes = 1, bpp = 32 }; IntPtr bits;
        dc = Native.CreateCompatibleDC(IntPtr.Zero); dib = Native.CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0); oldBmp = Native.SelectObject(dc, dib); mem = bits;
        bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, bits); g = Graphics.FromImage(bmp); g.TextRenderingHint = TextRenderingHint.AntiAlias; g.SmoothingMode = SmoothingMode.AntiAlias;
        fTitle = F(23 * s, "Segoe UI Variable Display Semib", "Segoe UI Semibold"); fHead = F(16 * s, "Segoe UI Variable Display Semib", "Segoe UI Semibold");
        fBold = F(15 * s, "Segoe UI Variable Text Semibold", "Segoe UI Semibold"); fText = F(15 * s, "Segoe UI Variable Text", "Segoe UI");
        fSmall = F(13.5f * s, "Segoe UI Variable Text", "Segoe UI");
        box.Font = fText; box.SetBounds((int)((LW - 26 - 286 + 16) * s), (int)(340 * s - box.PreferredHeight / 2f), (int)(140 * s), box.PreferredHeight);
        MakeGlow(); dirty = true;
    }
    // Мягкое пятно света; лёгкий шум убирает полосы на почти чёрном
    void MakeGlow() {
        int r = (int)(260 * s), n = r * 2; glowN = n; glow = new int[n * n]; var rnd = new Random(5);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
            double d = Math.Sqrt((x - r) * (double)(x - r) + (y - r) * (double)(y - r)) / r; if (d >= 1) continue;
            double k = 1 - d; k = k * k * (3 - 2 * k); double noise = (rnd.NextDouble() - 0.5) * Math.Min(1, k * 20);
            int c = (int)Math.Max(0, Math.Round(k * 34 + noise)), cb = (int)Math.Max(c, Math.Round(k * 40 + noise)); glow[y * n + x] = c << 16 | c << 8 | cb;
        }
    }
    // Чёрный фон и пятно света под стрелкой; книзу свет плавно гаснет
    unsafe void Backdrop(int gx, int gy) {
        int w = bmp.Width, h = (int)(Split * s), fh = (int)(170 * s), bg = Bg.ToArgb() & 0xFFFFFF, n = glowN; int* m = (int*)mem; gx -= n / 2; gy -= n / 2;
        fixed (int* gl = glow) for (int y = 0; y < h; y++) {
            int* o = m + y * w; for (int x = 0; x < w; x++) o[x] = bg; int sy = y - gy; if (sy < 0 || sy >= n) continue;
            int f = Math.Min(256, (h - y) * 256 / fh), a = Math.Max(0, gx), b = Math.Min(w, gx + n); int* q = gl + sy * n - gx;
            for (int x = a; x < b; x++) { int c = q[x]; if (c != 0) o[x] = bg + (((c & 0xFF00FF) * f >> 8 & 0xFF00FF) | ((c & 0xFF00) * f >> 8 & 0xFF00)); }
        }
    }
    unsafe void Dot(float x, float y, float rad, int al) {
        int w = bmp.Width, h = (int)(Split * s), x1 = Math.Max(0, (int)(x - rad - 1)), x2 = Math.Min(w - 1, (int)(x + rad + 1)), y1 = Math.Max(0, (int)(y - rad - 1)), y2 = Math.Min(h - 1, (int)(y + rad + 1));
        for (int j = y1; j <= y2; j++) for (int i = x1; i <= x2; i++) {
            double dx = i + 0.5 - x, dy = j + 0.5 - y, k = rad + 0.5 - Math.Sqrt(dx * dx + dy * dy); if (k <= 0) continue; int a = k >= 1 ? al : (int)(al * k);
            int* p = (int*)mem + j * w + i; int c = *p, R = c >> 16 & 255, G = c >> 8 & 255, B = c & 255; R += (255 - R) * a / 255; G += (255 - G) * a / 255; B += (255 - B) * a / 255; *p = R << 16 | G << 8 | B;
        }
    }

    // ---------- движение ----------
    float Frac(int i) { return (S.Live[i] - Preset.Min[i]) / (float)(Preset.Max[i] - Preset.Min[i]); }
    static bool Ease(ref float v, float to, double dt, double speed) {
        if (Math.Abs(v - to) < 0.0015f) { if (v == to) return false; v = to; return true; }
        v += (float)((to - v) * (1 - Math.Exp(-dt * speed))); return true;
    }
    bool Off(int i) { return (i != Preset.Size && i != Preset.Smooth && i != Preset.Length && S.Live[i] == 0) || (i >= Preset.Density && !S.Blur); }
    bool Faded(int i) { return Off(i) || (i == Preset.Length && S.Live[Preset.Density] == 0); }

    public void Step(double dt, bool real) {
        double now = real ? clock.Elapsed.TotalSeconds : last + dt; last = now; bool an = dirty;
        for (int i = 0; i < 8; i++) {
            an |= Ease(ref fill[i], Frac(i), dt, drag == i ? 60 : 16); an |= Ease(ref line[i], drag == i ? 7 : over == i ? 5 : 3, dt, 22); an |= Ease(ref hov[i], over == i || drag == i ? 1 : 0, dt, 18);
        }
        an |= Ease(ref sysT, sys ? 1 : 0, dt, 14); an |= Ease(ref pauseT, S.Pause ? 1 : 0, dt, 18); an |= Ease(ref oneT, S.One ? 1 : 0, dt, 18); an |= Ease(ref hintT, S.One && S.Hints ? 1 : 0, dt, 18); an |= Ease(ref autoT, auto ? 1 : 0, dt, 18); an |= Ease(ref blurT, S.Blur ? 1 : 0, dt, 18);
        if (ask >= 0 && now > askUntil) ask = -1;
        bool changed = S.Changed; Ease(ref saveT, changed ? 1 : 0, dt, 16); bool vis = saveT > 0.97f && changed;
        if (boxOn != vis) { boxOn = vis; if (!vis) { if (box.Focused) Focus(); box.Text = ""; note = ""; } box.Visible = vis; }
        if (changed != wasChanged) { wasChanged = changed; scrollToCur = true; }   // место под полосу изменилось: держим выбранный пресет на виду
        moving = an || (saveT > 0 && saveT < 1); Pills(dt); Field(dt, now, real); Header(); Strip();
        if (an) {
            using (var b = new SolidBrush(Bg)) g.FillRectangle(b, 0, Split * s, LW * s, (LH - Split) * s);
            if (sysT < 0.99f) Bars(1 - sysT); if (sysT > 0.01f) Sys(sysT); dirty = false; lowDirty = true;
        }
    }
    string Label(int i) { return ask == i ? Tr.T("Удалить «" + S.At(i).Title + "»?", "Delete “" + S.At(i).Title + "”?") : S.At(i).Title; }
    void Pills(double dt) {
        pills.Clear(); float x = 0;
        for (int i = 0; i < S.Count; i++) { float w = Wid(Label(i), fBold) / s + 32 + (i == 0 ? 18 : i == S.Cur ? 20 : 0); pills.Add(new RectangleF(x, 322, w, 36)); x += w + 4; }
        stripW = LW - 52 - 298 * saveT; float full = LW - 52 - (S.Changed ? 298 : 0), max = Math.Max(0, x - full); var r = pills[S.Cur];
        if (scrollToCur) { scrollToCur = false; if (r.Right > scrollTo + full - 30) scrollTo = r.Right - full + 30; if (r.X < scrollTo + 30) scrollTo = r.X - 30; }
        scrollTo = Math.Max(0, Math.Min(max, scrollTo)); Ease(ref scroll, scrollTo, dt, 14); Ease(ref pillX, r.X, dt, 18); Ease(ref pillW, r.Width, dt, 18);
    }

    void Field(double dt, double now, bool real) {
        var look = Looks.Get(S.Arrow); var cf = Config.From(S.Live, look); float size = cf.Size;   // ровно как настоящий курсор на экране
        if (pt == null || pt.Look != look || Math.Abs(pt.Size - size) > 0.001f) { if (pt != null) pt.Dispose(); pt = new Painter(look, size, false); ph.Bx = look.Bx; ph.By = look.By; }
        ph.F = cf.F; double x1 = px, y1 = py;
        if (inside) { if (real) { var c = PointToClient(Cursor.Position); px = c.X / s; py = c.Y / s; } }
        else {   // мышки в поле нет: стрелка гуляет сама
            double b = Math.Pow(Math.Sin(now / 0.9) * 0.5 + 0.5, 2), k = 1 - Math.Exp(-dt * 26); wander += dt * (0.5 + 4.2 * b);
            px += (470 + 300 * Math.Sin(wander) - px) * k; py += (172 + 72 * Math.Sin(wander * 2 + 0.6) - py) * k;
        }
        ph.Step((px - x1) * s, (py - y1) * s, down, dt); double vx = (px - x1) / dt, vy = (py - y1) / dt, sp = Math.Sqrt(vx * vx + vy * vy);
        if (sp > 6000) { vx *= 6000 / sp; vy *= 6000 / sp; sp = 6000; }
        var st = S.On ? ph : rest;
        g.Flush(FlushIntention.Sync); Backdrop((int)(px * s), (int)(py * s));
        waves.RemoveAll(w => now - w[2] > 0.9); float dts = (float)Math.Min(dt, 0.02);
        for (int i = 0; i < dx0.Length; i++) {
            double ax = 0, ay = 0, lit = 0, qx = dx0[i] + ox[i] - px, qy = dy0[i] + oy[i] - py, r = Math.Sqrt(qx * qx + qy * qy) + 0.01;
            if (r < 120 && S.On) { double f = 1 - r / 120, pw = f * f * (900 + sp * 1.6); ax = qx / r * pw + vx * f * 1.1; ay = qy / r * pw + vy * f * 1.1; lit = f; }
            foreach (var w in waves) {   // волна от клика
                double wx = dx0[i] - w[0], wy = dy0[i] - w[1], wr = Math.Sqrt(wx * wx + wy * wy) + 0.01, e = (now - w[2]) / 0.9, b = Math.Max(0, 1 - Math.Abs(wr - e * 330) / 38) * (1 - e);
                if (b > 0) { ax += wx / wr * b * 2600; ay += wy / wr * b * 2600; if (b > lit) lit = b; }
            }
            ux[i] += (float)(ax - ox[i] * 150 - ux[i] * 13) * dts; uy[i] += (float)(ay - oy[i] * 150 - uy[i] * 13) * dts; ox[i] += ux[i] * dts; oy[i] += uy[i] * dts;
            double m = Math.Min(1, Math.Sqrt(ox[i] * ox[i] + oy[i] * oy[i]) / 14), fd = Math.Min(1, (350 - dy0[i]) / 90); int al = (int)(255 * (0.13 + 0.6 * Math.Max(lit * 0.7, m)) * fd); if (al < 2) continue;
            Dot((dx0[i] + ox[i]) * s, (dy0[i] + oy[i]) * s, (float)(1 + m * 0.9) * s, Math.Min(255, al));
        }
        g.SetClip(new RectangleF(0, 0, LW * s, Split * s)); g.InterpolationMode = InterpolationMode.NearestNeighbor;
        pt.Render(st); tr.Opacity = S.On && S.Blur ? cf.Opacity : 0; tr.Length = cf.Length; tr.Add(now, (int)Math.Round(px * s), (int)Math.Round(py * s), pt.TakeSprite(), (IntPtr)1);
        if (tr.Compose()) unsafe { using (var t = new Bitmap(tr.W, tr.H, tr.Stride * 4, PixelFormat.Format32bppPArgb, (IntPtr)tr.Bits)) g.DrawImage(t, new Rectangle(tr.X, tr.Y, tr.W, tr.H)); }
        pt.Draw(g, st, (float)(px * s), (float)(py * s), 1); g.ResetClip();
    }

    // ---------- рисование ----------
    static Color A(Color c, double a) { return Color.FromArgb((int)(Math.Max(0, Math.Min(1, a)) * c.A), c); }
    static Color W(int a) { return Color.FromArgb(a, 255, 255, 255); }
    static Color Mix(Color a, Color b, double k) { return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k)); }
    static readonly StringFormat Fmt = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces };
    float Wid(string t, Font f) { return g.MeasureString(t, f, PointF.Empty, Fmt).Width; }
    // y задаёт середину строки; right = прижать к правому краю
    void Txt(string t, Font f, Color c, float x, float y, bool right) { float w = right ? Wid(t, f) : 0; using (var b = new SolidBrush(c)) g.DrawString(t, f, b, x * s - w, y * s - f.GetHeight(g) / 2, Fmt); }
    void Box(RectangleF r, float d, Color c) { using (var p = Art.Round(new RectangleF(r.X * s, r.Y * s, r.Width * s, r.Height * s), d * s)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    Pen P(Color c, float w) { return new Pen(c, w * s) { StartCap = LineCap.Round, EndCap = LineCap.Round }; }
    void Ln(Pen p, float x, float y, float x2, float y2) { g.DrawLine(p, x * s, y * s, x2 * s, y2 * s); }

    static RectangleF HeadBtn(int i) { return new RectangleF(LW - 56 - (3 - i) * 44, 18, 38, 38); }
    void Header() {
        Txt("Tiltail", fTitle, Ink, 26, 37, false);
        for (int i = 0; i < 4; i++) {
            var r = HeadBtn(i); bool h = hot == "h" + i, lit = h || (i == 0 && S.On) || (i == 1 && sys); if (h) Box(r, 19, W(24)); float x = r.X + 10, y = r.Y + 10;
            using (var p = P(lit ? Color.White : i == 0 ? Color.FromArgb(95, 95, 102) : Color.FromArgb(167, 167, 174), 1.6f)) {
                if (i == 0) { Ln(p, x + 9, y + 2, x + 9, y + 8); g.DrawArc(p, (x + 3) * s, (y + 3.5f) * s, 12 * s, 12 * s, -48, 276); }
                else if (i == 1) { Ln(p, x + 2, y + 5, x + 9, y + 5); Ln(p, x + 14, y + 5, x + 16, y + 5); Ln(p, x + 2, y + 13, x + 4, y + 13); Ln(p, x + 9, y + 13, x + 16, y + 13); g.DrawEllipse(p, (x + 9.3f) * s, (y + 2.8f) * s, 4.4f * s, 4.4f * s); g.DrawEllipse(p, (x + 4.3f) * s, (y + 10.8f) * s, 4.4f * s, 4.4f * s); }
                else if (i == 2) Ln(p, x + 4, y + 9, x + 14, y + 9);
                else { Ln(p, x + 4.5f, y + 4.5f, x + 13.5f, y + 13.5f); Ln(p, x + 13.5f, y + 4.5f, x + 4.5f, y + 13.5f); }
            }
        }
    }
    RectangleF CrossRect(int i) { var p = pills[i]; return new RectangleF(26 + p.X - scroll + p.Width - 32, p.Y + 6, 24, 24); }
    static readonly RectangleF SaveBtn = new RectangleF(LW - 134, 322, 108, 36);
    void Strip() {
        g.SetClip(new RectangleF(20 * s, 316 * s, (stripW + 8) * s, 48 * s)); float x0 = 26 - scroll; Box(new RectangleF(x0 + pillX, 322, pillW, 36), 18, Ink);
        for (int i = 0; i < pills.Count; i++) {
            var r = pills[i]; bool cur = i == S.Cur; Color c = cur ? Mix(Dim, Bg, Math.Max(0, 1 - Math.Abs(pillX - r.X) / 60)) : hot == "p" + i ? Color.White : Dim; Txt(Label(i), fBold, c, x0 + r.X + 16, 340, false);
            if (i == 0) { float lx = x0 + r.Right - 26; using (var p = P(A(c, 0.6), 1.5f)) g.DrawArc(p, (lx + 2.5f) * s, 334 * s, 5 * s, 7 * s, 180, 180); Box(new RectangleF(lx, 338, 10, 7), 1.5f, A(c, 0.6)); }
            else if (cur) { var q = CrossRect(i); using (var p = P(A(c, hot == "x" ? 1 : 0.5), 1.5f)) { Ln(p, q.X + 8, q.Y + 8, q.Right - 8, q.Bottom - 8); Ln(p, q.Right - 8, q.Y + 8, q.X + 8, q.Bottom - 8); } }
        }
        // края полосы мягко тают, если пресеты не помещаются
        float rx = 28 + stripW, all = pills[pills.Count - 1].Right; if (scroll > 1) Melt(20, 30, true); if (all - scroll > stripW + 1) Melt(rx - 34, 34, false);
        g.ResetClip(); if (saveT <= 0.01f) return;
        float sh = (1 - saveT) * 14; var f = new RectangleF(LW - 312 + sh, 322, 170, 36); Box(new RectangleF(f.X - 1, f.Y - 1, f.Width + 2, f.Height + 2), 19, A(W(note != "" ? 200 : 40), saveT)); Box(f, 18, A(Color.FromArgb(29, 29, 33), saveT));
        var v = SaveBtn; v.X += sh; Box(v, 18, A(hot == "s" ? Color.FromArgb(58, 58, 64) : Color.FromArgb(38, 38, 43), saveT));
        string t = S.Find(Settings.Clean(box.Text)) > 0 ? Tr.T("Заменить", "Replace") : Tr.T("Сохранить", "Save"); Txt(t, fBold, A(Ink, saveT), v.X + v.Width / 2 - Wid(t, fBold) / s / 2, 340, false);
        if (note != "") Txt(note, fSmall, A(Ink, saveT), LW - 296, 369, false);
    }
    void Melt(float x, float w, bool left) { using (var b = new LinearGradientBrush(new RectangleF(x * s - 1, 0, w * s + 2, 10), left ? Bg : Color.FromArgb(0, Bg), left ? Color.FromArgb(0, Bg) : Bg, 0f)) g.FillRectangle(b, x * s, 316 * s, w * s, 48 * s); }
    static RectangleF Bar(int i) { float w = (LW - 96) / 3f; return new RectangleF(26 + i / 3 * (w + 22), 419 + i % 3 * 68, w, 58); }
    void Bars(double a) {
        float dy = (float)(1 - a) * 14; for (int i = 0; i < 3; i++) Txt(Groups[i], fHead, A(Ink, a), Bar(i * 3).X, 396 + dy, false);
        for (int i = 0; i < 8; i++) {
            var r = Bar(i); r.Y += dy; bool off = Faded(i); float X = r.X * s, Y = r.Y * s, H = r.Height * s, w = Math.Max(0, fill[i]) * r.Width * s;
            using (var path = Art.Round(new RectangleF(X, Y, r.Width * s, H), 13 * s)) {
                using (var b = new SolidBrush(A(Mix(Color.FromArgb(16, 16, 19), Color.FromArgb(23, 23, 27), hov[i]), a))) g.FillPath(b, path);
                if (w > 0.6f) {
                    g.SetClip(new RectangleF(X, Y, w, H)); using (var b = new LinearGradientBrush(new RectangleF(X, Y - 1, 10, H + 2), A(Color.FromArgb(42, 42, 47), a), A(Color.FromArgb(52, 52, 58), a), 90f)) g.FillPath(b, path);
                    float lh = line[i] * s; g.SetClip(new RectangleF(X, Y + H - lh, w, lh + 1)); using (var b = new LinearGradientBrush(new RectangleF(X - 1, 0, w + 2, 10), A(W(off ? 24 : 60), a), A(W(off ? 90 : 255), a), 0f)) g.FillPath(b, path);
                    g.ResetClip();
                }
            }
            Color c = off ? Color.FromArgb(110, 110, 118) : Ink; float y = r.Y + 28; Txt(Names[i], fBold, A(c, a), r.X + 18, y, false); Txt(Off(i) ? Tr.T("выкл", "off") : S.Live[i] + Units[i], fText, A(off ? c : Color.FromArgb(200, 200, 206), a), r.Right - 18, y, true);
        }
    }
    static RectangleF Row(int i) { float w = (LW - 96) / 2f; return new RectangleF(26 + i % 2 * (w + 44), 388 + i / 2 * 59, w, 58); }
    static readonly string[] SysTRu = { "Один курсор на всё", "Подсказки", "Стрелка", "Язык", "Пауза в играх", "След", "Запуск с Windows", "Закрыть Tiltail" }, SysDRu = { "Стрелка не меняется над текстом и ссылками", "Значки у кончика: край окна, текст, загрузка", "", "Окно и меню у часов", "В играх на весь экран курсор обычный", "Мягкое размытие на быстрых движениях", "Открывается тихо, у часов", "Крестик только прячет окно к часам" },
        SysTEn = { "One cursor for everything", "Hints", "Arrow", "Language", "Pause in games", "Trail", "Start with Windows", "Quit Tiltail" },
        SysDEn = { "The arrow stays over text and links", "Small marks at the tip: resize, text, loading", "", "This window and the tray menu", "Regular cursor in full-screen games", "Soft blur on fast moves", "Opens quietly in the tray", "The cross only hides this window" };
    static string ArrowName(int i) { return i == 0 ? Tr.T("Ваша, из Windows", "Yours, from Windows") : i == 1 ? Tr.T("Дротик", "Dart") : Tr.T("Классика", "Classic"); }
    // кнопки выбора справа в строке: стрелка (2) и язык (3)
    static RectangleF Seg(int row, int j) { var r = Row(row); int n = row == 2 ? 3 : 2; return new RectangleF(r.Right - (n - j) * 46 - 1, r.Y + 12, 44, 34); }
    static readonly string[] Codes = { "EN", "RU" };
    void Segs(int row, float dy, double a) {
        int n = row == 2 ? 3 : 2, cur = row == 2 ? S.Arrow : S.Ru ? 1 : 0; var f = Seg(row, 0); Box(new RectangleF(f.X - 3, f.Y - 3 + dy, n * 46 + 4, 40), 13, A(Color.FromArgb(20, 20, 23), a));
        for (int j = 0; j < n; j++) {
            var q = Seg(row, j); q.Y += dy; bool on = j == cur, h = hot == (row == 2 ? "a" : "l") + j; if (on || h) Box(q, 10, A(on && row == 3 ? Ink : on ? Color.FromArgb(92, 92, 101) : Color.FromArgb(38, 38, 43), a));
            if (row == 3) { Txt(Codes[j], fBold, A(on ? Bg : h ? Ink : Dim, a), q.X + q.Width / 2 - Wid(Codes[j], fBold) / s / 2, q.Y + 17, false); continue; }
            if (a < 0.6) continue; var look = Looks.Get(j); var b = look.Box; float k = 23 * s / Math.Max(b.Width, b.Height) / look.K;
            if (thumb[j] == null || thumb[j].Look != look) { if (thumb[j] != null) thumb[j].Dispose(); thumb[j] = new Painter(look, k, false); }
            thumb[j].Draw(g, rest, (q.X + q.Width / 2) * s - (b.X + b.Width / 2) * k * look.K, (q.Y + q.Height / 2) * s - (b.Y + b.Height / 2) * k * look.K, 1);
        }
    }
    static RectangleF QuitBtn { get { var r = Row(7); return new RectangleF(r.Right - 96, r.Y + 11, 96, 36); } }
    void Sys(double a) {
        var SysT = Tr.Ru ? SysTRu : SysTEn; var SysD = Tr.Ru ? SysDRu : SysDEn;
        for (int i = 0; i < 8; i++) {
            var r = Row(i); float dy = (float)(1 - a) * 14; r.Y += dy; Txt(SysT[i], fBold, A(Ink, a), r.X, r.Y + 19, false); Txt(i == 2 ? ArrowName(S.Arrow) : SysD[i], fSmall, A(Soft, a), r.X, r.Y + 39, false);
            if (i == 2 || i == 3) Segs(i, dy, a);
            else if (i < 7) { float k = i == 0 ? oneT : i == 1 ? hintT : i == 4 ? pauseT : i == 5 ? blurT : autoT; Box(new RectangleF(r.Right - 46, r.Y + 15, 46, 27), 13.5f, A(Mix(Color.FromArgb(38, 38, 43), Ink, k), a)); Box(new RectangleF(r.Right - 42 + 19 * k, r.Y + 19, 19, 19), 9.5f, A(Mix(Soft, Bg, k), a)); }
            else { var b = QuitBtn; b.Y += dy; Box(b, 18, A(hot == "y7" ? Color.FromArgb(58, 58, 64) : Color.FromArgb(38, 38, 43), a)); string t = Tr.T("Закрыть", "Quit"); Txt(t, fBold, A(Ink, a), b.X + b.Width / 2 - Wid(t, fBold) / s / 2, b.Y + 18, false); }
        }
    }

    // ---------- мышь и клавиши ----------
    string Hit(PointF p) {
        for (int i = 0; i < 4; i++) if (HeadBtn(i).Contains(p)) return "h" + i;
        if (saveT > 0.5f && SaveBtn.Contains(p)) return "s"; if (saveT > 0.5f && p.X > LW - 312 && p.Y > 318 && p.Y < 362) return "t";
        if (p.Y >= 318 && p.Y <= 362 && p.X >= 22 && p.X < 26 + stripW) {
            if (S.Cur > 0 && CrossRect(S.Cur).Contains(p)) return "x";
            for (int i = 0; i < pills.Count; i++) { var r = pills[i]; r.X += 26 - scroll; if (r.Contains(p)) return "p" + i; }
        }
        if (p.Y > Split) { if (sys) { for (int j = 0; j < 3; j++) { if (Seg(2, j).Contains(p)) return "a" + j; if (j < 2 && Seg(3, j).Contains(p)) return "l" + j; } for (int i = 0; i < 7; i++) if (i != 2 && i != 3 && Row(i).Contains(p)) return "y" + i; return QuitBtn.Contains(p) ? "y7" : ""; } for (int i = 0; i < 8; i++) if (Bar(i).Contains(p)) return "b" + i; return ""; }
        return p.Y < 58 ? "drag" : p.Y < 316 ? "field" : "";
    }
    void Aim(PointF p) {
        string h = Hit(p); int o = h.StartsWith("b") ? h[1] - '0' : -1; if (h != hot || o != over) { hot = h; over = o; dirty = true; }
        bool f = h == "field" && drag < 0; if (f && !inside) { px = p.X; py = p.Y; } inside = f;
        Cursor c = drag >= 0 || o >= 0 ? Cursors.SizeWE : f ? blank : h == "t" ? Cursors.IBeam : h != "" && h != "drag" ? Hand : Cursors.Default; if (Cursor != c) Cursor = c;
    }
    void SetBar(int i, float x) { var r = Bar(i); Put(i, (int)Math.Round(Preset.Min[i] + (x - r.X) / r.Width * (Preset.Max[i] - Preset.Min[i]))); }
    void Put(int i, int v) {
        v = Math.Max(Preset.Min[i], Math.Min(Preset.Max[i], v)); bool wake = i >= Preset.Density && !S.Blur; if (v == S.Live[i] && !wake) return;
        if (wake) S.Blur = true; S.Live[i] = v; Send(false);
    }
    void Send(bool keep) { dirty = true; if (app != null) { app.Push(); if (keep) app.Keep(); } }
    public void Redraw() { dirty = true; }
    public void Down(PointF p) {
        Aim(p); string h = hot; bool confirm = ask >= 0 && (h == "x" || h == "p" + ask); if (!confirm) ask = -1; if (h != "t") Focus(); dirty = true;
        if (h == "field") { down = true; waves.Add(new[] { p.X, p.Y, last }); }
        else if (h == "drag") { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
        else if (h == "h0") { S.On = !S.On; Send(true); } else if (h == "h1") sys = !sys; else if (h == "h2") WindowState = FormWindowState.Minimized; else if (h == "h3") BeginInvoke((Action)Close);
        else if (h == "s") DoSave(); else if (h == "t") { if (box.Visible) box.Focus(); }
        else if (confirm) { ask = -1; S.Delete(S.Cur); scrollToCur = true; Send(true); } else if (h == "x") { ask = S.Cur; askUntil = last + 4; scrollToCur = true; }
        else if (h.StartsWith("p")) { S.Pick(int.Parse(h.Substring(1))); scrollToCur = true; if (app != null) app.En.Kick(); ph.Kick(); Send(true); }
        else if (over >= 0) { drag = over; Capture = true; SetBar(drag, p.X); }
        else if (h == "y0") { S.One = !S.One; Send(true); }
        else if (h == "y1") { if (S.One) S.Hints = !S.Hints; else S.One = S.Hints = true; Send(true); }   // подсказки живут только на одном курсоре
        else if (h == "a0" || h == "a1" || h == "a2") { S.Arrow = h[1] - '0'; ph.Kick(); if (app != null) app.En.Kick(); Send(true); }
        else if (h == "l0" || h == "l1") { S.Ru = Tr.Ru = h == "l1"; note = ""; CueText(); scrollToCur = true; Send(true); }
        else if (h == "y4") { S.Pause = !S.Pause; Send(true); }
        else if (h == "y5") { S.Blur = !S.Blur; Send(true); } else if (h == "y7") { if (app != null) app.BeginInvoke((Action)app.Quit); }
        else if (h == "y6" && app != null) { try { Autostart.On = !auto; } catch (Exception) { app.Tell(Tr.T("Windows не дала изменить автозапуск.", "Windows did not allow changing startup.")); } auto = Autostart.On; }
    }
    void DoSave() {
        string n = Settings.Clean(box.Text); dirty = true;
        if (n.Length == 0) note = Tr.T("Впиши название", "Enter a name"); else if (!S.SaveAs(n)) note = Tr.T("Это имя занято", "This name is taken"); else { note = ""; scrollToCur = true; Send(true); return; }
        if (box.Visible) box.Focus();
    }
    public void MoveTo(PointF p) { if (drag >= 0) SetBar(drag, p.X); Aim(p); if (inside) { px = p.X; py = p.Y; } }
    public void Up() { down = false; if (drag >= 0) { drag = -1; if (app != null) app.Keep(); } }
    PointF L(MouseEventArgs e) { return new PointF(e.X / s, e.Y / s); }
    protected override void OnMouseMove(MouseEventArgs e) { MoveTo(L(e)); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Down(L(e)); }
    protected override void OnMouseUp(MouseEventArgs e) { Up(); Aim(L(e)); }
    protected override void OnMouseLeave(EventArgs e) { inside = false; down = false; if (drag < 0) { hot = ""; over = -1; dirty = true; } }
    protected override void OnMouseWheel(MouseEventArgs e) {   // над плашкой: по единичке, над пресетами: прокрутка
        if (over >= 0) { Put(over, S.Live[over] + Math.Sign(e.Delta)); if (app != null) app.Keep(); } else { var p = L(e); if (p.Y > 312 && p.Y < 368) scrollTo -= e.Delta * 0.8f; }
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { if (box.Focused) Focus(); else BeginInvoke((Action)Close); return true; } return base.ProcessCmdKey(ref m, k); }

    // ---------- вывод на экран ----------
    void Tick() {
        Interlocked.Exchange(ref queued, 0); if (IsDisposed || stop || WindowState == FormWindowState.Minimized) return;
        if (inside && !ClientRectangle.Contains(PointToClient(Cursor.Position))) inside = false;
        Step(Math.Max(0.001, Math.Min(0.04, clock.Elapsed.TotalSeconds - last)), true);
        Invalidate(new Rectangle(0, 0, Width, lowDirty ? Height : (int)(Split * s))); lowDirty = false; Update();
    }
    protected override void OnPaint(PaintEventArgs e) {
        g.Flush(FlushIntention.Sync); var r = e.ClipRectangle; IntPtr h = e.Graphics.GetHdc(); BitBlt(h, r.X, r.Y, r.Width, r.Height, dc, r.X, r.Y, 0xCC0020); e.Graphics.ReleaseHdc(h);
    }
    protected override void OnActivated(EventArgs e) { front = true; base.OnActivated(e); }
    protected override void OnDeactivate(EventArgs e) { front = false; base.OnDeactivate(e); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e); pump = new Thread(Pump) { IsBackground = true }; pump.Start();
    }
    void Pump() {   // 120 кадров в секунду, когда окном пользуются, 60 просто открытое, 30 если работаешь в другом окне
        IntPtr t = Native.CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x1F0003);
        while (!stop) {
            bool busy = inside || drag >= 0 || lowDirty || moving; long due = busy ? -80000 : front ? -160000 : -330000; if (t != IntPtr.Zero && Native.SetWaitableTimer(t, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) Native.WaitForSingleObject(t, 100); else Thread.Sleep(8);
            if (!stop && Interlocked.Exchange(ref queued, 1) == 0) try { BeginInvoke((Action)Tick); } catch (InvalidOperationException) { return; }
        }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x2E0) {   // переехали на монитор с другим масштабом
            var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); Rescale(((int)(long)m.WParam & 0xFFFF) / 96f); Location = new Point(r.l, r.t); return;
        }
        base.WndProc(ref m);
    }
    protected override void Dispose(bool d) { stop = true; if (d) { FreeArt(); tr.Dispose(); if (blank != null) blank.Dispose(); } base.Dispose(d); }

    // для проверок
    public Bitmap Shot() { g.Flush(FlushIntention.Sync); return new Bitmap(bmp); }
    public void Type(string t) { box.Text = t; } public void PressSave() { DoSave(); }
    public string Note { get { return note; } } public bool SaveShown { get { return saveT > 0.97f; } }
}
