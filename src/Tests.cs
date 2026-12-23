// Проверки окна и настроек. Экран и курсор не трогает.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;

static class Tests {
    static int bad;
    static void T(string n, bool ok, string d) { if (!ok) bad++; Console.WriteLine((ok ? "OK   " : "FAIL ") + n + "  " + d); }
    static void Run(SettingsWindow w, double sec) { for (double t = 0; t < sec; t += 0.008) w.Step(0.008, false); }
    static void Shot(SettingsWindow w, string f) { using (var b = w.Shot()) b.Save(f); }
    static bool Eq(double a, double b) { return Math.Abs(a - b) < 1e-9; }

    [STAThread] static int Main(string[] a) {
        Console.OutputEncoding = new UTF8Encoding(false); Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); string dir = a[0]; Tr.Ru = true;
        if (a.Length > 1 && a[1] == "ico") { Art.WriteIco(Path.Combine(dir, "Tiltail.ico")); return 0; }

        var f = Feel.From("", Preset.Default.V);
        T("«По умолчанию» = прежние настройки", f.MaxTilt == 35 && Eq(f.TiltW, 26) && Eq(f.TiltZ, 1) && f.TiltRef == 800 && Eq(f.MaxStretch, .12) && Eq(f.StretchW, 30) && Eq(f.StretchZ, .9) && Eq(f.Press, .12) && f.PressW == 42 && Eq(f.PressZ, .7), "");
        using (var p = new Painter(1.2f)) T("картинка курсора прежнего размера", p.N == 64 && p.HX == 28 && p.HY == 16, p.N + " " + p.HX + "," + p.HY);
        string cut = ""; foreach (float sz in new[] { .6f, .8f, 1f, 1.2f, 1.5f, 2f }) using (var p = new Painter(sz)) for (int an = -70; an <= 70; an += 10) for (int d = 0; d < 360; d += 30) {
            p.Render(new Physics { Angle = an, E1 = .45 * Math.Cos(d * .01745), E2 = .45 * Math.Sin(d * .01745), Sq = -.3 }); if (p.TouchesEdge()) cut = sz + "/" + an; }
        T("стрелка не обрезается от 60% до 200%", cut == "", cut);

        cut = ""; foreach (float sz in new[] { .6f, .8f, 1f, 1.2f, 1.25f, 1.5f, 1.77f, 2f }) using (var p = new Painter(Looks.Get(1), sz, true)) for (int k = 1; k <= 9; k++) for (int an = -70; an <= 70; an += 35) { p.Kind = k; p.Grow = 1; p.Spin = 40; p.Render(new Physics { Angle = an, E1 = .3, Sq = -.3 }); if (p.TouchesEdge()) cut += " " + sz + "/" + k; }
        T("подсказки не обрезаются от 60% до 200%", cut == "", cut);
        using (var b = new Bitmap(9 * 110, 220)) using (var g = Graphics.FromImage(b)) using (var p = new Painter(Looks.Get(1), 1.25f, true)) {   // настоящие кадры курсора: на глаз
            g.Clear(Color.FromArgb(43, 43, 48)); g.FillRectangle(Brushes.WhiteSmoke, 0, 110, 990, 110);
            for (int k = 1; k <= 9; k++) { p.Kind = k; p.Grow = 1; p.Spin = 40; p.Render(new Physics()); var sp = p.TakeSprite(); for (int j = 0; j < 2; j++) using (var t = new Bitmap(sp.W, sp.H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { var d = t.LockBits(new Rectangle(0, 0, sp.W, sp.H), System.Drawing.Imaging.ImageLockMode.WriteOnly, t.PixelFormat); System.Runtime.InteropServices.Marshal.Copy(sp.Px, 0, d.Scan0, sp.Px.Length); t.UnlockBits(d); g.DrawImageUnscaled(t, (k - 1) * 110 + 15, j * 110 + 10); } }
            b.Save(Path.Combine(dir, "hints_real.png"));
        }
        var m = new Native.RECT { l = -2560, t = 0, r = 0, b = 1440 }; var over = new Native.RECT { l = -2568, t = -8, r = 8, b = 1448 }; var part = new Native.RECT { l = -2000, t = 100, r = -500, b = 900 };
        T("игра на весь экран = пауза", Engine.IsGame(false, m, m, "Engine", "SpaceCleaner") && Engine.IsGame(false, over, m, "Engine", ""), "");
        T("видео, рабочий стол, обычное и развёрнутое окно = без паузы", !Engine.IsGame(false, m, m, "MozillaWindowClass", "Firefox") && !Engine.IsGame(false, m, m, "WorkerW", "x") && !Engine.IsGame(true, over, m, "x", "x") && !Engine.IsGame(false, part, m, "x", "x"), "");

        Looks.Load(32); int read = 0, total = 0; string bad1 = "";   // все курсоры Windows: читаются, помещаются, рисуются
        foreach (var fn in Directory.GetFiles(Environment.ExpandEnvironmentVariables(@"%SYSTEMROOT%\Cursors"), "*", SearchOption.AllDirectories)) {
            string x = Path.GetExtension(fn).ToLower(); if (x != ".cur" && x != ".ani") continue; total++;
            try { var sp = Looks.Read(File.ReadAllBytes(fn)); var lk = sp == null ? null : Look.Picture(sp, 32); if (lk == null) { bad1 += " " + Path.GetFileName(fn); continue; } read++;
                foreach (float sz in new[] { .6f, 1.2f, 2f }) using (var p = new Painter(lk, sz, true)) for (int an = -70; an <= 70; an += 35) { p.Render(new Physics { Angle = an, E1 = .3, Sq = -.3 }); if (p.TouchesEdge()) { bad1 += " край:" + Path.GetFileName(fn) + sz; break; } }
            } catch (Exception e) { bad1 += " " + Path.GetFileName(fn) + ":" + e.Message; }
        }
        T("чужие курсоры читаются и не обрезаются", bad1 == "", read + " из " + total + bad1);
        foreach (int li in new[] { 0, 2 }) using (var p = new Painter(Looks.Get(li), 2, true)) { cut = ""; for (int an = -70; an <= 70; an += 10) { p.Render(new Physics { Angle = an, E1 = .45, Sq = -.3 }); if (p.TouchesEdge()) cut += an + " "; } T("стрелка " + li + " не обрезается на 200%", cut == "", p.N + " " + p.HX + "," + p.HY + " " + cut); }
        string file = Path.Combine(dir, "t_settings.txt"); foreach (var x in new[] { file, file + ".broken" }) if (File.Exists(x)) File.Delete(x);
        var s = new Settings(file); s.Load(); T("первый запуск: 4 пресета, выбран «По умолчанию»", s.Count == 4 && s.Cur == 0 && !s.Changed, "");
        s.Delete(0); T("«По умолчанию» не удаляется", s.Count == 4, "");
        s.Live[1] = 50; T("«По умолчанию» не перезаписать", !s.SaveAs("по умолчанию") && Preset.Default.V[1] == 35, "");
        T("свой пресет сохраняется", s.SaveAs("  Мой | тест = 1 ") && s.Count == 5, "[" + s.At(4).Name + "]"); s.Blur = false; s.One = true; s.Hints = false; s.Live[0] = 150; bool sv = s.Save();
        var q = new Settings(file); q.Load(); T("всё переживает перезапуск", sv && q.Count == 5 && q.Cur == 4 && q.Live[0] == 150 && q.At(4).V[1] == 50 && !q.Blur && q.One && !q.Hints && q.Changed && q.At(4).Name == s.At(4).Name, "");
        while (q.Own.Count > 0) q.Delete(1); q.Save(); var q2 = new Settings(file); q2.Load(); T("удалённые пресеты не возвращаются", q2.Count == 1, "");
        var hs = new Settings(file); hs.Load(); hs.Live[1] = 41; bool first; var hold = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None); first = hs.Save();   // файл держит другая программа
        new System.Threading.Thread(delegate() { System.Threading.Thread.Sleep(120); hold.Dispose(); }).Start(); bool hard = hs.SaveHard(); var hr = new Settings(file); hr.Load(); T("занятый файл: сохраняется со следующих попыток", !first && hard && hr.Live[1] == 41, "");
        File.WriteAllText(file, "мусор\n\0\0"); var q3 = new Settings(file); q3.Load(); T("испорченный файл не роняет программу и не теряется", q3.Count == 4 && File.Exists(file + ".broken"), "");
        File.WriteAllText(file, "Tiltail 1\ncurrent=99\nlive=9999 -5 1 1 1 1 1 10\npreset=1 2 3|плохой\n"); var q4 = new Settings(file); q4.Load(); T("странные числа поправляются", q4.Cur == 0 && q4.Live[0] == 200 && q4.Live[1] == 0 && q4.Count == 1, "");

        var ws = new Settings(Path.Combine(dir, "t_none.txt")); var w = new SettingsWindow(null, ws, 1.25f); Run(w, 1.3); Shot(w, Path.Combine(dir, "win1.png"));
        for (int i = 0; i < 30; i++) { w.MoveTo(new PointF(120 + i * 17, 230 - i * 2)); w.Step(0.008, false); } Shot(w, Path.Combine(dir, "win2.png"));
        w.Down(new PointF(640, 170)); w.Up(); Run(w, .25); Shot(w, Path.Combine(dir, "win_wave.png"));
        w.Down(new PointF(160, 440)); w.MoveTo(new PointF(600, 440)); w.Up(); T("ползунок тянется до конца", ws.Live[0] == 200, "" + ws.Live[0]);
        w.Down(new PointF(400, 440)); w.MoveTo(new PointF(200, 440)); w.Up(); T("ползунок до нуля = выкл", ws.Live[3] == 0, "" + ws.Live[3]); Run(w, .8);
        T("появилось поле для имени", w.SaveShown, ""); w.PressSave(); T("пустое имя не принимается", ws.Count == 4 && w.Note != "", w.Note);
        w.Type("По умолчанию"); w.PressSave(); T("занятое имя не принимается", ws.Count == 4 && w.Note != "", w.Note);
        foreach (var n in new[] { "Для работы", "Вечерний", "Быстрый монтаж", "Крупный" }) { ws.Live[1] = 20 + n.Length; w.Type(n); w.PressSave(); }
        Run(w, 1.2); T("сохранилось 4 новых", ws.Count == 8 && ws.Cur == 7 && !w.SaveShown, ws.Count + " " + ws.Cur); ws.Live[2] = 40; w.Redraw(); Run(w, 1); Shot(w, Path.Combine(dir, "win3.png"));
        w.Down(new PointF(815, 37)); w.Up(); Run(w, .8); w.Down(new PointF(700, 420)); w.Up(); T("подсказки включают и один курсор", ws.One && ws.Hints, ""); w.Down(new PointF(700, 420)); w.Up(); T("подсказки выключаются отдельно", ws.One && !ws.Hints, ""); w.Down(new PointF(700, 420)); w.Up();
        w.Down(new PointF(200, 520)); w.Up(); T("пауза выключается в панели", !ws.Pause, ""); w.Down(new PointF(700, 520)); w.Up(); T("след выключается в панели", !ws.Blur, ""); Run(w, .5); Shot(w, Path.Combine(dir, "win4.png"));
        w.Down(new PointF(377, 475)); w.Up(); T("стрелка выбирается", ws.Arrow == 1, "" + ws.Arrow); w.Down(new PointF(824, 475)); w.Up(); T("язык переключается", !ws.Ru && !Tr.Ru, ""); Run(w, .5); Shot(w, Path.Combine(dir, "win_en.png"));
        ws.Live[1] = 33; w.Redraw(); w.Down(new PointF(815, 37)); w.Up(); Run(w, 1); Shot(w, Path.Combine(dir, "win_en2.png")); T("«Default» тоже занято", !ws.SaveAs("Default") && !ws.SaveAs("По умолчанию"), ""); T("встроенные имена переводятся", ws.At(0).Title == "Default" && ws.At(1).Title == "Soft" && ws.Find("Jelly") == 3, "");
        ws.Save(); var wl = new Settings(Path.Combine(dir, "t_none.txt")); wl.Load(); T("язык и стрелка запоминаются", !wl.Ru && wl.Arrow == 1, ""); File.Delete(Path.Combine(dir, "t_none.txt")); Tr.Ru = true;
        var sw = Stopwatch.StartNew(); for (int i = 0; i < 300; i++) w.Step(.008, false); double ms = sw.Elapsed.TotalMilliseconds / 300; T("отрисовка кадра быстрее 3 мс", ms < 3, ms.ToString("F2") + " ms"); w.Dispose();
        foreach (float k in new[] { 1f, 1.5f, 2f }) using (var x = new SettingsWindow(null, new Settings(Path.Combine(dir, "t_none.txt")), k)) Run(x, .1); T("масштабы экрана 100, 150, 200%", true, "");
        using (var x = new SettingsWindow(null, new Settings(Path.Combine(dir, "t_none.txt")), 1.25f)) using (var p = new Painter(Looks.Get(0), 1.2f, false)) {   // размер стрелки в превью = размер настоящего курсора
            x.MoveTo(new PointF(500, 200)); for (int i = 0; i < 250; i++) { x.MoveTo(new PointF(500, 200)); x.Step(.008, false); } p.Render(new Physics()); var sp = p.TakeSprite(); int l = 9999, r = 0, top = 9999, bot = 0, L = 9999, R = 0, U = 9999, B = 0;
            for (int i = 0; i < sp.Px.Length; i++) if ((sp.Px[i] >> 16 & 255) > 190) { L = Math.Min(L, i % sp.W); R = Math.Max(R, i % sp.W + 1); U = Math.Min(U, i / sp.W); B = Math.Max(B, i / sp.W + 1); }
            using (var b = x.Shot()) for (int yy = 180; yy < 330; yy++) for (int xx = 560; xx < 720; xx++) if (b.GetPixel(xx, yy).R > 190) { l = Math.Min(l, xx); r = Math.Max(r, xx + 1); top = Math.Min(top, yy); bot = Math.Max(bot, yy + 1); }
            T("размер в превью как у настоящего курсора", Math.Abs((r - l) - (R - L)) <= 2 && Math.Abs((bot - top) - (B - U)) <= 2, (r - l) + "x" + (bot - top) + " / " + (R - L) + "x" + (B - U));
        }
        Exception clash = null; int made = 0; bool end = false;   // курсор и окно рисуют одновременно
        var th = new System.Threading.Thread(delegate() { try { using (var p = new Painter(1.2f)) while (!end) { p.Render(new Physics { Angle = made % 60 - 30 }); p.TakeSprite(); made++; } } catch (Exception e) { clash = e; } }); th.Start();
        using (var x = new SettingsWindow(null, new Settings(Path.Combine(dir, "t_none.txt")), 1.25f)) try { Run(x, 8); } catch (Exception e) { clash = e; } end = true; th.Join();
        T("курсор и окно не мешают друг другу", clash == null && made > 1000, made + " кадров" + (clash == null ? "" : " " + clash.Message));
        Console.WriteLine("failed: " + bad); return bad;
    }
}
