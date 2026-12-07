using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

static class Program {
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new Tray()); }
}

static class Cap {
    [DllImport("user32")] public static extern void mouse_event(uint f, int dx, int dy, int d, IntPtr e);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
    public static Bitmap Grab() => GrabRect(SystemInformation.VirtualScreen);
    public static Bitmap GrabRect(Rectangle r) {
        var b = new Bitmap(r.Width, r.Height); using var g = Graphics.FromImage(b); g.CopyFromScreen(r.Location, Point.Empty, r.Size); return b;
    }
}

// ---------- Tray + Hotkeys ----------
class Hot : Form {
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    public event Action<int> Pressed;
    public Hot() { _ = Handle; }
    protected override void SetVisibleCore(bool v) => base.SetVisibleCore(false);
    public void Reg(int id, uint mod, Keys k) => RegisterHotKey(Handle, id, mod, (uint)k);
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) Pressed?.Invoke(m.WParam.ToInt32()); base.WndProc(ref m); }
}

class Tray : ApplicationContext {
    NotifyIcon ni = new() { Icon = SystemIcons.Application, Visible = true, Text = "SnapLite" };
    Hot hot = new();
    public Tray() {
        hot.Pressed += id => { if (id == 5) Scroll(); else if (id == 6) Record(); else Capture(id == 2 ? "full" : id == 3 ? "window" : "region", 0); };
        hot.Reg(1, 6, Keys.D1); hot.Reg(2, 6, Keys.D2); hot.Reg(3, 6, Keys.D3); hot.Reg(5, 6, Keys.D4); hot.Reg(6, 6, Keys.D5); hot.Reg(4, 0, Keys.PrintScreen);
        var m = new ContextMenuStrip();
        m.Items.Add("Bereich (Strg+Shift+1 / Druck)", null, (s, e) => Capture("region", 0));
        m.Items.Add("Vollbild (Strg+Shift+2)", null, (s, e) => Capture("full", 0));
        m.Items.Add("Fenster (Strg+Shift+3)", null, (s, e) => Capture("window", 0));
        m.Items.Add("Scrolling-Capture (Strg+Shift+4)", null, (s, e) => Scroll());
        m.Items.Add("Video / GIF aufnehmen (Strg+Shift+5)", null, (s, e) => Record());
        m.Items.Add("Bereich mit 5 s Verzögerung", null, (s, e) => Capture("region", 5));
        m.Items.Add("Bild öffnen…", null, (s, e) => { using var d = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.bmp" }; if (d.ShowDialog() == DialogResult.OK) new Editor(new Bitmap(d.FileName)).Show(); });
        m.Items.Add("Beenden", null, (s, e) => { ni.Visible = false; Application.Exit(); });
        ni.ContextMenuStrip = m; ni.DoubleClick += (s, e) => Capture("region", 0);
    }
    async void Capture(string mode, int delay) {
        await Task.Delay(delay * 1000 + 250);
        using var shot = Cap.Grab(); Rectangle r = new(0, 0, shot.Width, shot.Height);
        if (mode != "full") { using var o = new Overlay(shot, mode == "window"); if (o.ShowDialog() != DialogResult.OK) return; r = o.Result; }
        if (r.Width < 2 || r.Height < 2) return;
        var crop = shot.Clone(r, PixelFormat.Format32bppArgb);
        Clipboard.SetImage(crop); new Editor(crop).Show();
    }
    static Rectangle? Pick() {
        using var shot = Cap.Grab(); using var o = new Overlay(shot, false);
        if (o.ShowDialog() != DialogResult.OK || o.Result.Width < 8 || o.Result.Height < 8) return null;
        var r = o.Result; r.Offset(SystemInformation.VirtualScreen.Location); return r;
    }
    async void Scroll() {
        await Task.Delay(250); var rr = Pick(); if (rr == null) return; var r = rr.Value;
        await Task.Delay(400);
        Cursor.Position = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        var parts = new List<Bitmap>(); var prev = Cap.GrabRect(r); parts.Add((Bitmap)prev.Clone());
        for (int i = 0; i < 60; i++) {
            if ((Cap.GetAsyncKeyState(0x1B) & 0x8000) != 0) break;
            Cap.mouse_event(0x800, 0, 0, -120, IntPtr.Zero);
            await Task.Delay(400);
            var cur = Cap.GrabRect(r); int d = Stitch.Offset(prev, cur);
            if (d <= 0) { cur.Dispose(); break; }
            parts.Add(cur.Clone(new Rectangle(0, cur.Height - d, cur.Width, d), PixelFormat.Format32bppArgb));
            prev.Dispose(); prev = cur;
        }
        prev.Dispose();
        var res = new Bitmap(r.Width, parts.Sum(p => p.Height));
        using (var g = Graphics.FromImage(res)) { int y = 0; foreach (var p in parts) { g.DrawImage(p, 0, y, p.Width, p.Height); y += p.Height; p.Dispose(); } }
        Clipboard.SetImage(res); new Editor(res).Show();
    }
    async void Record() {
        await Task.Delay(250); var rr = Pick(); if (rr == null) return; var r = rr.Value;
        r.Width &= ~1; r.Height &= ~1; await Task.Delay(300); new Recorder(r).Show();
    }
}

// Findet die Verschiebung d (neu[y] = alt[y+d]); 0 = unverändert / nichts gefunden
static class Stitch {
    static int[] Px(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var a = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a;
    }
    public static int Offset(Bitmap p, Bitmap c) {
        int w = p.Width, h = p.Height; var A = Px(p); var B = Px(c);
        bool Match(int d) {
            for (int y = h / 4; y < h - d; y += 3) for (int x = 0; x < w; x += 5)
                if (((A[(y + d) * w + x] ^ B[y * w + x]) & 0xF8F8F8) != 0) return false;
            return true;
        }
        if (Match(0)) return 0;
        for (int d = 1; d <= h / 2; d++) if (Match(d)) return d;
        return 0;
    }
}

// ---------- Video / GIF ----------
class Recorder : Form {
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    Rectangle r; string dir = Path.Combine(Path.GetTempPath(), "SnapLite_" + Guid.NewGuid().ToString("N"));
    List<long> ts = new(); System.Diagnostics.Stopwatch sw = new(); System.Windows.Forms.Timer tm = new() { Interval = 100 };
    Label lb = new() { Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter }; Button bt = new() { Text = "■ Stopp && speichern", Dock = DockStyle.Fill }; bool busy;
    public Recorder(Rectangle region) {
        r = region; Directory.CreateDirectory(dir); Text = "SnapLite Aufnahme"; TopMost = true; FormBorderStyle = FormBorderStyle.FixedToolWindow;
        Size = new Size(260, 100); StartPosition = FormStartPosition.Manual; Location = new Point(r.X, r.Y > 120 ? r.Y - 110 : r.Bottom + 10);
        Controls.Add(bt); Controls.Add(lb); lb.Text = "● 00:00";
        tm.Tick += (s, e) => {
            using var b = Cap.GrabRect(r); b.Save(Path.Combine(dir, $"{ts.Count:D5}.jpg"), ImageFormat.Jpeg);
            ts.Add(sw.ElapsedMilliseconds); lb.Text = $"● {sw.Elapsed:mm\\:ss}  ({ts.Count} Bilder)";
        };
        bt.Click += (s, e) => Stop(); sw.Start(); tm.Start();
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowDisplayAffinity(Handle, 0x11); }
    protected override void OnFormClosed(FormClosedEventArgs e) { tm.Stop(); try { Directory.Delete(dir, true); } catch { } base.OnFormClosed(e); }
    async void Stop() {
        if (busy) return; busy = true; tm.Stop(); sw.Stop();
        if (ts.Count < 2) { MessageBox.Show("Aufnahme zu kurz."); Close(); return; }
        using var d = new SaveFileDialog { Filter = "GIF|*.gif|MP4 (ffmpeg.exe nötig)|*.mp4", FileName = $"SnapLite_{DateTime.Now:yyyyMMdd_HHmmss}" };
        if (d.ShowDialog(this) == DialogResult.OK) {
            bt.Enabled = false; lb.Text = "Speichere…"; string path = d.FileName;
            string err = await Task.Run(() => Encode(path));
            if (err != null) MessageBox.Show(err); else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        Close();
    }
    string Encode(string path) {
        try {
            if (path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) {
                double fps = Math.Max(1, ts.Count * 1000.0 / ts[^1]);
                string local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"); string ff = File.Exists(local) ? local : "ffmpeg";
                var psi = new System.Diagnostics.ProcessStartInfo(ff, $"-y -framerate {fps.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} -i %05d.jpg -c:v libx264 -pix_fmt yuv420p \"{path}\"") { WorkingDirectory = dir, CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true };
                using var p = System.Diagnostics.Process.Start(psi); p.StandardError.ReadToEnd(); p.WaitForExit();
                return p.ExitCode == 0 ? null : "ffmpeg meldete einen Fehler.";
            }
            using var gif = AnimatedGif.AnimatedGif.Create(path, 100);
            for (int i = 0; i < ts.Count; i++) {
                int dl = (int)Math.Max(20, (i + 1 < ts.Count ? ts[i + 1] : ts[i] + 100) - ts[i]);
                using var img = Image.FromFile(Path.Combine(dir, $"{i:D5}.jpg")); int w = Math.Min(img.Width, 800), h = Math.Max(1, img.Height * w / img.Width);
                using var sm = new Bitmap(img, w, h); gif.AddFrame(sm, dl);
            }
            return null;
        } catch (Exception ex) { return ex is System.ComponentModel.Win32Exception ? "ffmpeg.exe nicht gefunden. Lege sie neben SnapLite.exe oder speichere als GIF." : ex.Message; }
    }
}

// ---------- Auswahl-Overlay (Bereich / Fenster) ----------
class Overlay : Form {
    [DllImport("user32")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    struct RECT { public int L, T, R, B; }
    Bitmap shot; bool win; List<Rectangle> wins = new(); Point a, b; bool drag; Rectangle hover;
    public Rectangle Result;
    public Overlay(Bitmap s, bool windowMode) {
        shot = s; win = windowMode; DoubleBuffered = true; FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual; Bounds = SystemInformation.VirtualScreen; TopMost = true; ShowInTaskbar = false; Cursor = Cursors.Cross;
        var off = SystemInformation.VirtualScreen.Location;
        if (win) EnumWindows((h, l) => {
            if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLength(h) == 0) return true;
            DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (cloaked != 0) return true;
            DwmGetWindowAttribute(h, 9, out RECT r, 16);
            var rc = Rectangle.FromLTRB(r.L - off.X, r.T - off.Y, r.R - off.X, r.B - off.Y);
            if (rc.Width > 10 && rc.Height > 10) wins.Add(rc); return true; }, IntPtr.Zero);
    }
    Rectangle Sel => Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.DrawImage(shot, 0, 0, shot.Width, shot.Height);
        var r = win ? hover : (drag ? Sel : Rectangle.Empty);
        using var dim = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
        g.FillRectangle(dim, ClientRectangle);
        if (r.Width > 0) { g.DrawImage(shot, r, r, GraphicsUnit.Pixel); using var p = new Pen(Color.DeepSkyBlue, 2); g.DrawRectangle(p, r);
            g.DrawString($"{r.Width} × {r.Height}", Font, Brushes.White, r.X + 4, Math.Max(0, r.Y - 18)); }
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
        if (win) { if (hover.Width > 0) { Result = hover; DialogResult = DialogResult.OK; } } else { a = b = e.Location; drag = true; }
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (win) { hover = wins.FirstOrDefault(w => w.Contains(e.Location)); Invalidate(); }
        else if (drag) { b = e.Location; Invalidate(); }
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (drag) { Result = Sel; DialogResult = DialogResult.OK; } }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; }
}

// ---------- Annotationen ----------
class Shape {
    public string Kind; public Point A, B; public List<Point> Pts = new(); public Color C; public float W; public string Text; public int N; public Rectangle Hb;
    public Shape Copy() { var s = (Shape)MemberwiseClone(); s.Pts = new List<Point>(Pts); return s; }
    public Rectangle R => Rectangle.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y));
    public Rectangle Bounds => R;
    public bool HasEnds => Kind is "Line" or "Arrow" or "Rect" or "Ellipse" or "Blur";
    public void Move(int dx, int dy) {
        A = new Point(A.X + dx, A.Y + dy); B = new Point(B.X + dx, B.Y + dy);
        for (int i = 0; i < Pts.Count; i++) Pts[i] = new Point(Pts[i].X + dx, Pts[i].Y + dy);
    }
    public Rectangle Box() {
        if (Kind is "Pen" or "Highlight" && Pts.Count > 0) return Rectangle.FromLTRB(Pts.Min(p => p.X), Pts.Min(p => p.Y), Pts.Max(p => p.X), Pts.Max(p => p.Y));
        return Kind is "Text" or "Step" ? Hb : R;
    }
    static double Dist(Point p, Point a, Point b) {
        double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy; double t = l == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l, 0, 1);
        double x = a.X + t * dx - p.X, y = a.Y + t * dy - p.Y; return Math.Sqrt(x * x + y * y);
    }
    public bool Hit(Point p) {
        double t = W + 6;
        switch (Kind) {
            case "Pen": case "Highlight": for (int i = 1; i < Pts.Count; i++) if (Dist(p, Pts[i - 1], Pts[i]) <= t + (Kind == "Highlight" ? W * 2 : 0)) return true; return false;
            case "Line": case "Arrow": return Dist(p, A, B) <= t;
            case "Rect": case "Ellipse": { var o = R; o.Inflate((int)t, (int)t); var i = R; i.Inflate(-(int)t, -(int)t); return o.Contains(p) && !(i.Width > 0 && i.Height > 0 && i.Contains(p)); }
            case "Blur": return R.Contains(p);
            default: { var h = Hb; h.Inflate(4, 4); return h.Contains(p); }
        }
    }
    public void Draw(Graphics g, Bitmap img) {
        switch (Kind) {
            case "Pen": if (Pts.Count > 1) { using var p = new Pen(C, W) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLines(p, Pts.ToArray()); } break;
            case "Highlight": if (Pts.Count > 1) { using var p = new Pen(Color.FromArgb(110, C), W * 5) { LineJoin = LineJoin.Round }; g.DrawLines(p, Pts.ToArray()); } break;
            case "Line": { using var p = new Pen(C, W); g.DrawLine(p, A, B); } break;
            case "Arrow": { using var p = new Pen(C, W) { CustomEndCap = new AdjustableArrowCap(4, 5) }; g.DrawLine(p, A, B); } break;
            case "Rect": { using var p = new Pen(C, W); g.DrawRectangle(p, R); } break;
            case "Ellipse": { using var p = new Pen(C, W); g.DrawEllipse(p, R); } break;
            case "Text": { using var f = new Font("Segoe UI", 8 + W * 2, FontStyle.Bold); using var br = new SolidBrush(C); g.DrawString(Text, f, br, A); var sz = g.MeasureString(Text, f); Hb = new Rectangle(A.X, A.Y, (int)sz.Width, (int)sz.Height); } break;
            case "Step": { Hb = new Rectangle(A.X - 14, A.Y - 14, 28, 28); using var br = new SolidBrush(C); g.FillEllipse(br, Hb); using var f = new Font("Segoe UI", 11, FontStyle.Bold);
                g.DrawString(N.ToString(), f, Brushes.White, new RectangleF(Hb.X, Hb.Y, 28, 28), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }); } break;
            case "Blur": { var r = Rectangle.Intersect(R, new Rectangle(0, 0, img.Width, img.Height)); if (r.Width < 2 || r.Height < 2) break;
                using var small = new Bitmap(Math.Max(1, r.Width / 12), Math.Max(1, r.Height / 12)); using (var sg = Graphics.FromImage(small)) { sg.InterpolationMode = InterpolationMode.HighQualityBilinear; sg.DrawImage(img, new Rectangle(0, 0, small.Width, small.Height), r, GraphicsUnit.Pixel); }
                var old = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(small, r); g.InterpolationMode = old; } break;
            case "Crop": { using var p = new Pen(Color.White, 1) { DashStyle = DashStyle.Dash }; g.DrawRectangle(p, R); } break;
        }
    }
}

class Snap { public Bitmap Img; public List<Shape> Shapes; public int Step; }

class Canvas : Control {
    public Bitmap Img; public List<Shape> Shapes = new(); public Color Col = Color.Red; public float W = 3;
    string tool = "Arrow"; Shape cur, sel; int step = 1, handle; Stack<Snap> undo = new(); Point last; bool dragging, pushed;
    public string Tool { get => tool; set { tool = value; if (value != "Select") sel = null; Cursor = value == "Select" ? Cursors.Default : Cursors.Cross; Invalidate(); } }
    public Canvas(Bitmap b) { Img = b; DoubleBuffered = true; Size = b.Size; Cursor = Cursors.Cross; }
    public void Render(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawImage(Img, 0, 0, Img.Width, Img.Height); foreach (var s in Shapes) s.Draw(g, Img); cur?.Draw(g, Img); }
    protected override void OnPaint(PaintEventArgs e) {
        Render(e.Graphics);
        if (sel == null) return;
        var b = sel.Box(); b.Inflate(4, 4); using var p = new Pen(Color.DeepSkyBlue, 1) { DashStyle = DashStyle.Dash }; e.Graphics.DrawRectangle(p, b);
        if (sel.HasEnds) foreach (var q in new[] { sel.A, sel.B }) { e.Graphics.FillRectangle(Brushes.White, q.X - 4, q.Y - 4, 8, 8); e.Graphics.DrawRectangle(Pens.DeepSkyBlue, q.X - 4, q.Y - 4, 8, 8); }
    }
    public Bitmap Export() { cur = null; var b = new Bitmap(Img.Width, Img.Height); using var g = Graphics.FromImage(b); Render(g); return b; }
    public void Push() => undo.Push(new Snap { Img = Img, Shapes = Shapes.Select(s => s.Copy()).ToList(), Step = step });
    public void Undo() { if (undo.Count == 0) return; var s = undo.Pop(); Img = s.Img; Shapes = s.Shapes; step = s.Step; sel = null; Size = Img.Size; Invalidate(); }
    public void DeleteSel() { if (sel == null) return; Push(); Shapes.Remove(sel); sel = null; Invalidate(); }
    public void Restyle() { if (sel == null) return; Push(); sel.C = Col; sel.W = W; Invalidate(); }
    void SetImg(Bitmap n) { Img = n; Shapes.Clear(); sel = null; step = 1; Size = n.Size; Invalidate(); }
    // Effekte
    public void Border() { Push(); var src = Export(); int b = Math.Max(1, (int)W); var n = new Bitmap(src.Width + 2 * b, src.Height + 2 * b); using (var g = Graphics.FromImage(n)) { g.Clear(Col); g.DrawImage(src, b, b, src.Width, src.Height); } SetImg(n); }
    public void Shadow() {
        Push(); var src = Export(); int pad = 28, w2 = src.Width + 2 * pad, h2 = src.Height + 2 * pad; var n = new Bitmap(w2, h2);
        using (var g = Graphics.FromImage(n)) {
            g.Clear(Color.White);
            using (var sh = new Bitmap(Math.Max(1, w2 / 8), Math.Max(1, h2 / 8))) {
                using (var sg = Graphics.FromImage(sh)) { sg.Clear(Color.White); using var br = new SolidBrush(Color.FromArgb(150, 0, 0, 0)); sg.FillRectangle(br, (pad + 6) / 8, (pad + 8) / 8, src.Width / 8, src.Height / 8); }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(sh, 0, 0, w2, h2);
            }
            g.InterpolationMode = InterpolationMode.Default; g.DrawImage(src, pad, pad, src.Width, src.Height);
        }
        SetImg(n);
    }
    public void Stamp() { Push(); Shapes.Add(new Shape { Kind = "Text", A = new Point(8, Math.Max(0, Img.Height - 6 - (int)((8 + W * 2) * 1.9))), C = Col, W = W, Text = DateTime.Now.ToString("dd.MM.yyyy HH:mm") }); Invalidate(); }

    static bool Near(Point p, Point q) => Math.Abs(p.X - q.X) <= 6 && Math.Abs(p.Y - q.Y) <= 6;
    protected override void OnMouseDown(MouseEventArgs e) {
        if (tool == "Select") {
            handle = 0;
            if (sel != null && sel.HasEnds) { if (Near(e.Location, sel.A)) handle = 1; else if (Near(e.Location, sel.B)) handle = 2; }
            if (handle == 0) { sel = Shapes.LastOrDefault(s => s.Hit(e.Location)); if (sel != null) handle = 3; }
            dragging = handle != 0; pushed = false; last = e.Location; Invalidate(); return;
        }
        var n = new Shape { Kind = tool, A = e.Location, B = e.Location, C = Col, W = W };
        if (tool == "Text") { var t = Ask(""); if (string.IsNullOrEmpty(t)) return; Push(); n.Text = t; Shapes.Add(n); Invalidate(); return; }
        if (tool == "Step") { Push(); n.N = step++; Shapes.Add(n); Invalidate(); return; }
        n.Pts.Add(e.Location); cur = n;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (tool == "Select") {
            if (dragging && sel != null) {
                if (!pushed) { Push(); pushed = true; }
                if (handle == 1) sel.A = e.Location; else if (handle == 2) sel.B = e.Location; else sel.Move(e.X - last.X, e.Y - last.Y);
                last = e.Location; Invalidate();
            } else Cursor = Shapes.Any(s => s.Hit(e.Location)) ? Cursors.SizeAll : Cursors.Default;
            return;
        }
        if (cur == null) return; cur.B = e.Location; if (cur.Kind is "Pen" or "Highlight") cur.Pts.Add(e.Location); Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (tool == "Select") { dragging = false; return; }
        if (cur == null) return; var s = cur; cur = null;
        if (s.Kind == "Crop") { var r = Rectangle.Intersect(s.Bounds, new Rectangle(0, 0, Img.Width, Img.Height)); if (r.Width > 4 && r.Height > 4) { Push(); var full = Export(); Shapes.Clear(); step = 1; Img = full.Clone(r, PixelFormat.Format32bppArgb); Size = Img.Size; } }
        else { Push(); Shapes.Add(s); }
        Invalidate();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e) {
        if (tool == "Select" && sel != null && sel.Kind == "Text") { var t = Ask(sel.Text); if (!string.IsNullOrEmpty(t)) { Push(); sel.Text = t; Invalidate(); } }
    }
    static string Ask(string def) {
        using var f = new Form { Text = "Text", Size = new Size(320, 120), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var t = new TextBox { Left = 10, Top = 10, Width = 280, Text = def }; var ok = new Button { Text = "OK", Left = 215, Top = 40, DialogResult = DialogResult.OK };
        f.Controls.AddRange(new Control[] { t, ok }); f.AcceptButton = ok; return f.ShowDialog() == DialogResult.OK ? t.Text : null;
    }
}

// ---------- Editor ----------
class Editor : Form {
    Canvas cv;
    public Editor(Bitmap bmp) {
        Text = "SnapLite Editor"; Size = new Size(1150, 750); KeyPreview = true; cv = new Canvas(bmp);
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(45, 45, 45) }; host.Controls.Add(cv);
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden }; var tools = new List<ToolStripButton>();
        foreach (var (k, label) in new[] { ("Select", "Auswahl"), ("Pen", "Stift"), ("Highlight", "Marker"), ("Line", "Linie"), ("Arrow", "Pfeil"), ("Rect", "Rechteck"), ("Ellipse", "Ellipse"), ("Text", "Text"), ("Step", "Nummer"), ("Blur", "Verpixeln"), ("Crop", "Zuschneiden") }) {
            var b = new ToolStripButton(label); tools.Add(b); b.Click += (s, e) => { cv.Tool = k; tools.ForEach(x => x.Checked = x == b); }; ts.Items.Add(b);
            if (k == "Arrow") b.Checked = true;
        }
        ts.Items.Add(new ToolStripSeparator());
        var col = new ToolStripButton("Farbe") { ForeColor = Color.Red }; col.Click += (s, e) => { using var d = new ColorDialog { Color = cv.Col }; if (d.ShowDialog() == DialogResult.OK) { cv.Col = d.Color; col.ForeColor = d.Color; cv.Restyle(); } };
        var w = new ToolStripComboBox { Width = 45 }; w.Items.AddRange(new object[] { "2", "3", "5", "8", "12" }); w.Text = "3"; w.TextChanged += (s, e) => { if (float.TryParse(w.Text, out var v)) { cv.W = v; cv.Restyle(); } };
        ts.Items.AddRange(new ToolStripItem[] { col, w, new ToolStripSeparator() });
        var fx = new ToolStripDropDownButton("Effekte"); fx.DropDownItems.Add("Schatten", null, (s, e) => cv.Shadow()); fx.DropDownItems.Add("Rahmen (Farbe/Stärke)", null, (s, e) => cv.Border()); fx.DropDownItems.Add("Zeitstempel", null, (s, e) => cv.Stamp());
        ts.Items.Add(fx); ts.Items.Add("Text erkennen (OCR)", null, (s, e) => Ocr()); ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add("Rückgängig", null, (s, e) => cv.Undo()); ts.Items.Add("Löschen", null, (s, e) => cv.DeleteSel()); ts.Items.Add("Kopieren", null, (s, e) => Copy());
        ts.Items.Add("Speichern", null, (s, e) => Save()); ts.Items.Add("Drucken", null, (s, e) => Print());
        Controls.Add(host); Controls.Add(ts);
        KeyDown += (s, e) => {
            if (e.Control && e.KeyCode == Keys.Z) cv.Undo(); else if (e.Control && e.KeyCode == Keys.C) Copy();
            else if (e.Control && e.KeyCode == Keys.S) Save(); else if (e.Control && e.KeyCode == Keys.P) Print(); else if (e.KeyCode == Keys.Delete) cv.DeleteSel();
        };
    }
    async void Ocr() {
        try {
            using var bmp = cv.Export(); using var ms = new MemoryStream(); bmp.Save(ms, ImageFormat.Png); ms.Position = 0;
            var dec = await BitmapDecoder.CreateAsync(ms.AsRandomAccessStream());
            using var sb = await dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            var eng = OcrEngine.TryCreateFromUserProfileLanguages();
            if (eng == null) { MessageBox.Show("Keine OCR-Sprache installiert (Windows-Einstellungen → Zeit & Sprache)."); return; }
            var res = await eng.RecognizeAsync(sb);
            if (string.IsNullOrWhiteSpace(res.Text)) { MessageBox.Show("Kein Text erkannt."); return; }
            using var f = new Form { Text = "Erkannter Text", Size = new Size(520, 420), StartPosition = FormStartPosition.CenterParent };
            var tb = new TextBox { Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Text = res.Text.ReplaceLineEndings("\r\n") }; var btn = new Button { Text = "Alles kopieren", Dock = DockStyle.Bottom, Height = 32 };
            btn.Click += (s, e) => Clipboard.SetText(tb.Text); f.Controls.Add(tb); f.Controls.Add(btn); tb.SelectionStart = 0; f.ShowDialog(this);
        } catch (Exception ex) { MessageBox.Show("OCR-Fehler: " + ex.Message); }
    }
    void Print() {
        using var bmp = cv.Export();
        var pd = new System.Drawing.Printing.PrintDocument(); pd.DefaultPageSettings.Landscape = bmp.Width > bmp.Height;
        pd.PrintPage += (s, e) => {
            var m = e.MarginBounds; float nat = 100f / bmp.HorizontalResolution;
            float k = Math.Min(1f, Math.Min(m.Width / (bmp.Width * nat), m.Height / (bmp.Height * nat)));
            e.Graphics.DrawImage(bmp, m.Left, m.Top, bmp.Width * nat * k, bmp.Height * nat * k); e.HasMorePages = false;
        };
        using var dlg = new PrintPreviewDialog { Document = pd, WindowState = FormWindowState.Maximized }; dlg.ShowDialog(this);
    }
    void Copy() { using var b = cv.Export(); Clipboard.SetImage(b); }
    void Save() {
        using var d = new SaveFileDialog { Filter = "PNG|*.png|JPEG|*.jpg|BMP|*.bmp", FileName = $"SnapLite_{DateTime.Now:yyyyMMdd_HHmmss}" };
        if (d.ShowDialog() != DialogResult.OK) return; using var b = cv.Export();
        var f = Path.GetExtension(d.FileName).ToLower() switch { ".jpg" => ImageFormat.Jpeg, ".bmp" => ImageFormat.Bmp, _ => ImageFormat.Png }; b.Save(d.FileName, f);
    }
}
