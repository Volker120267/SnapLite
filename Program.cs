using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

static class Program {
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); ToolStripManager.Renderer = new DarkRenderer(); Application.Run(new Tray()); }
}

static class Theme {
    public static readonly Color Bg = Color.FromArgb(30, 30, 34), Panel = Color.FromArgb(44, 44, 50), Hi = Color.FromArgb(64, 64, 74), Acc = Color.FromArgb(0, 120, 212), Fg = Color.FromArgb(236, 236, 240);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    public static void Apply(Form f) {
        f.BackColor = Bg; f.ForeColor = Fg; Walk(f);
        void Dark() { int v = 1; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); }
        if (f.IsHandleCreated) Dark(); f.HandleCreated += (s, e) => Dark();
    }
    static void Walk(Control c) {
        switch (c) {
            case Button b: b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.UseVisualStyleBackColor = false; b.BackColor = Hi; b.ForeColor = Fg; b.FlatAppearance.MouseOverBackColor = Acc; b.Cursor = Cursors.Hand; b.Padding = new Padding(6, 2, 6, 2); break;
            case TextBox t: t.BackColor = Panel; t.ForeColor = Fg; t.BorderStyle = BorderStyle.FixedSingle; break;
            case ListView l: l.BackColor = Panel; l.ForeColor = Fg; l.BorderStyle = BorderStyle.None; break;
            case ToolStrip ts: ts.BackColor = Bg; ts.ForeColor = Fg; break;
        }
        foreach (Control ch in c.Controls) Walk(ch);
    }
}

class DarkColors : ProfessionalColorTable {
    static Color B => Theme.Bg; static Color H => Theme.Hi; static Color A => Theme.Acc;
    public override Color ToolStripGradientBegin => B; public override Color ToolStripGradientMiddle => B; public override Color ToolStripGradientEnd => B;
    public override Color ToolStripDropDownBackground => B; public override Color ToolStripBorder => B;
    public override Color ImageMarginGradientBegin => B; public override Color ImageMarginGradientMiddle => B; public override Color ImageMarginGradientEnd => B;
    public override Color MenuBorder => H; public override Color MenuItemBorder => H; public override Color MenuItemSelected => H;
    public override Color MenuItemSelectedGradientBegin => H; public override Color MenuItemSelectedGradientEnd => H;
    public override Color MenuItemPressedGradientBegin => H; public override Color MenuItemPressedGradientMiddle => H; public override Color MenuItemPressedGradientEnd => H;
    public override Color ButtonSelectedGradientBegin => H; public override Color ButtonSelectedGradientMiddle => H; public override Color ButtonSelectedGradientEnd => H;
    public override Color ButtonSelectedHighlight => H; public override Color ButtonSelectedBorder => H;
    public override Color ButtonPressedGradientBegin => A; public override Color ButtonPressedGradientMiddle => A; public override Color ButtonPressedGradientEnd => A;
    public override Color ButtonPressedBorder => A; public override Color ButtonPressedHighlight => A;
    public override Color ButtonCheckedGradientBegin => A; public override Color ButtonCheckedGradientMiddle => A; public override Color ButtonCheckedGradientEnd => A; public override Color ButtonCheckedHighlight => A;
    public override Color CheckBackground => A; public override Color CheckSelectedBackground => A; public override Color CheckPressedBackground => A;
    public override Color SeparatorDark => H; public override Color SeparatorLight => H;
}

class DarkRenderer : ToolStripProfessionalRenderer {
    public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Theme.Fg : Color.Gray; base.OnRenderItemText(e); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Fg; base.OnRenderArrow(e); }
}

// Funktionsleiste: erscheint, wenn die Maus oben in der Bildschirmmitte anstößt
class DockBar : Form {
    System.Windows.Forms.Timer poll = new() { Interval = 60 }, anim = new() { Interval = 15 };
    bool shown; int away, targetTop; public bool Active = true;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; return cp; } }
    public DockBar(Action<string> run) {
        FormBorderStyle = FormBorderStyle.None; TopMost = true; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(10, 6, 10, 12);
        var fl = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        foreach (var (k, l) in new[] { ("region", "Bereich"), ("full", "Vollbild"), ("window", "Fenster"), ("scroll", "Scrolling"), ("record", "Video / GIF"), ("history", "Verlauf"), ("settings", "Einstellungen") }) {
            var key = k; var b = new Button { Text = l, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(3) };
            b.Click += (s, e) => { Slide(false, true); run(key); }; fl.Controls.Add(b);
        }
        Controls.Add(fl); Theme.Apply(this);
        poll.Tick += (s, e) => {
            if (!Active || App.Busy) { if (shown) Slide(false, true); return; }
            if (Control.MouseButtons != MouseButtons.None) return;
            var p = Control.MousePosition; var a = Screen.PrimaryScreen.Bounds;
            bool zone = p.Y <= a.Top + 1 && Math.Abs(p.X - (a.Left + a.Width / 2)) <= 350;
            var bb = Bounds; bb.Inflate(10, 10); bool inBar = shown && bb.Contains(p);
            if (!shown) { if (zone) Slide(true); } else if (inBar || zone) away = 0; else if (++away > 10) Slide(false);
        };
        anim.Tick += (s, e) => {
            int y = Top; if (y < targetTop) y = Math.Min(targetTop, y + 14); else if (y > targetTop) y = Math.Max(targetTop, y - 14);
            Top = y; if (y == targetTop) { anim.Stop(); if (!shown) Hide(); }
        };
        poll.Start();
    }
    void Slide(bool show, bool instant = false) {
        shown = show; away = 0; var a = Screen.PrimaryScreen.Bounds;
        if (show) { Size = GetPreferredSize(Size.Empty); if (!Visible) { Location = new Point(a.Left + (a.Width - Width) / 2, a.Top - Height); Show(); } targetTop = a.Top; }
        else { targetTop = a.Top - Height; if (instant) { anim.Stop(); Hide(); return; } }
        anim.Start();
    }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e); if (Width < 40 || Height < 40) return;
        using var gp = new GraphicsPath(); int r = 18; gp.AddLine(0, 0, Width, 0); gp.AddArc(Width - r, Height - r, r, r, 0, 90); gp.AddArc(0, Height - r, r, r, 90, 90); gp.CloseFigure(); Region = new Region(gp);
    }
}

static class App {
    public static bool Busy;
    public static Settings S = Settings.Load();
    public static Icon AppIcon { get { try { return Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application; } catch { return SystemIcons.Application; } } }
    public static void Store(Bitmap b) {
        try { Clipboard.SetImage(b); } catch { }
        if (S.AutoSave) { try { Directory.CreateDirectory(S.SaveDir); b.Save(Path.Combine(S.SaveDir, $"SnapLite_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png"), ImageFormat.Png); } catch { } }
        new Editor(b).Show();
    }
    public static void ApplyAutostart() {
        try {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true); if (k == null) return;
            if (S.Autostart) k.SetValue("SnapLite", "\"" + Environment.ProcessPath + "\""); else k.DeleteValue("SnapLite", false);
        } catch { }
    }
}

class Settings {
    public string SaveDir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SnapLite");
    public bool AutoSave { get; set; } = true;
    public bool Autostart { get; set; }
    public bool Bar { get; set; } = true;
    public Dictionary<string, string> Hotkeys { get; set; } = Defaults();
    public static Dictionary<string, string> Defaults() => new() { ["region"] = "Ctrl+Shift+1", ["full"] = "Ctrl+Shift+2", ["window"] = "Ctrl+Shift+3", ["scroll"] = "Ctrl+Shift+4", ["record"] = "Ctrl+Shift+5", ["quick"] = "PrintScreen" };
    static string P => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SnapLite", "settings.json");
    public static Settings Load() {
        Settings x; try { x = System.Text.Json.JsonSerializer.Deserialize<Settings>(File.ReadAllText(P)) ?? new(); } catch { x = new(); }
        x.Hotkeys ??= new(); foreach (var kv in Defaults()) x.Hotkeys.TryAdd(kv.Key, kv.Value); return x;
    }
    public void Save() { try { Directory.CreateDirectory(Path.GetDirectoryName(P)); File.WriteAllText(P, System.Text.Json.JsonSerializer.Serialize(this, new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); } catch { } }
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
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
    public event Action<int> Pressed;
    public Hot() { _ = Handle; }
    protected override void SetVisibleCore(bool v) => base.SetVisibleCore(false);
    public bool Reg(int id, uint mod, Keys k) => RegisterHotKey(Handle, id, mod | 0x4000, (uint)k);
    public void UnregAll() { for (int i = 1; i <= 6; i++) UnregisterHotKey(Handle, i); }
    public static bool Parse(string s, out uint mod, out Keys key) {
        mod = 0; key = Keys.None;
        foreach (var raw in s.Split('+')) {
            var p = raw.Trim();
            switch (p) {
                case "Ctrl": mod |= 2; break; case "Shift": mod |= 4; break; case "Alt": mod |= 1; break; case "Win": mod |= 8; break;
                default: if (p.Length == 1 && char.IsDigit(p[0])) p = "D" + p; if (!Enum.TryParse<Keys>(p, out key)) return false; break;
            }
        }
        return key != Keys.None;
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) Pressed?.Invoke(m.WParam.ToInt32()); base.WndProc(ref m); }
}

class Tray : ApplicationContext {
    public static readonly (string, string)[] Acts = { ("region", "Bereich"), ("full", "Vollbild"), ("window", "Fenster"), ("scroll", "Scrolling-Capture"), ("record", "Video / GIF"), ("quick", "Schnell-Bereich") };
    NotifyIcon ni = new() { Icon = App.AppIcon, Visible = true, Text = "SnapLite" };
    Hot hot = new(); DockBar bar;
    public Tray() {
        hot.Pressed += id => Run(Acts[id - 1].Item1); ApplyHotkeys(); bar = new DockBar(Run) { Active = App.S.Bar };
        var m = new ContextMenuStrip();
        foreach (var (k, l) in Acts.Take(5)) { var key = k; m.Items.Add(l, null, (s, e) => Run(key)); }
        m.Items.Add("Bereich mit 5 s Verzögerung", null, (s, e) => Capture("region", 5));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Verlauf…", null, (s, e) => new History().Show());
        m.Items.Add("Bild öffnen…", null, (s, e) => { using var d = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.bmp" }; if (d.ShowDialog() == DialogResult.OK) new Editor(new Bitmap(d.FileName)).Show(); });
        m.Items.Add("Einstellungen…", null, (s, e) => Run("settings"));
        m.Items.Add("Beenden", null, (s, e) => { ni.Visible = false; bar.Dispose(); Application.Exit(); });
        ni.ContextMenuStrip = m; ni.DoubleClick += (s, e) => Run("region");
    }
    void Run(string a) { switch (a) { case "full": Capture("full", 0); break; case "window": Capture("window", 0); break; case "scroll": Scroll(); break; case "record": Record(); break; case "history": new History().Show(); break; case "settings": { using var f = new SettingsForm(); if (f.ShowDialog() == DialogResult.OK) { ApplyHotkeys(); bar.Active = App.S.Bar; } } break; default: Capture("region", 0); break; } }
    void ApplyHotkeys() {
        hot.UnregAll(); var bad = new List<string>();
        for (int i = 0; i < Acts.Length; i++)
            if (App.S.Hotkeys.TryGetValue(Acts[i].Item1, out var hk) && Hot.Parse(hk, out var mod, out var key) && !hot.Reg(i + 1, mod, key)) bad.Add(hk);
        if (bad.Count > 0) ni.ShowBalloonTip(4000, "SnapLite", "Hotkey bereits belegt: " + string.Join(", ", bad), ToolTipIcon.Warning);
    }
    async void Capture(string mode, int delay) {
        await Task.Delay(delay * 1000 + 250);
        using var shot = Cap.Grab(); Rectangle r = new(0, 0, shot.Width, shot.Height);
        if (mode != "full") { using var o = new Overlay(shot, mode == "window"); if (o.ShowDialog() != DialogResult.OK) return; r = o.Result; }
        if (r.Width < 2 || r.Height < 2) return;
        var crop = shot.Clone(r, PixelFormat.Format32bppArgb);
        App.Store(crop);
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
        App.Store(res);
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
    Rectangle r; string dir = Path.Combine(Path.GetTempPath(), "SnapLite_" + Guid.NewGuid().ToString("N")), wav;
    List<long> ts = new(); System.Diagnostics.Stopwatch sw = new(); System.Windows.Forms.Timer tm = new() { Interval = 100 };
    Label lb = new() { Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleCenter, Text = "Bereit" };
    CheckBox cbCur = new() { Text = "Mauszeiger aufnehmen", Dock = DockStyle.Top, Checked = true, Height = 22 };
    CheckBox cbAud = new() { Text = "Systemton aufnehmen (nur MP4)", Dock = DockStyle.Top, Height = 22 };
    Button bt = new() { Text = "● Start", Dock = DockStyle.Fill };
    bool busy, started; NAudio.Wave.WasapiLoopbackCapture acap; NAudio.Wave.WaveFileWriter aw; readonly object lk = new();
    public Recorder(Rectangle region) {
        r = region; Directory.CreateDirectory(dir); wav = Path.Combine(dir, "a.wav"); Text = "SnapLite Aufnahme"; Icon = App.AppIcon; TopMost = true; FormBorderStyle = FormBorderStyle.FixedToolWindow;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(12); StartPosition = FormStartPosition.Manual;
        var tl = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, MinimumSize = new Size(Font.Height * 18, 0) };
        foreach (Control c in new Control[] { lb, cbCur, cbAud, bt }) { c.AutoSize = true; c.Dock = DockStyle.Fill; c.Margin = new Padding(4); tl.Controls.Add(c); }
        Controls.Add(tl);
        tm.Tick += (s, e) => {
            using var b = Cap.GrabRect(r);
            if (cbCur.Checked) { using var g = Graphics.FromImage(b); var p = MousePosition; var cs = Cursors.Arrow.Size; Cursors.Arrow.Draw(g, new Rectangle(p.X - r.X, p.Y - r.Y, cs.Width, cs.Height)); }
            b.Save(Path.Combine(dir, $"{ts.Count:D5}.jpg"), ImageFormat.Jpeg);
            ts.Add(sw.ElapsedMilliseconds); lb.Text = $"● {sw.Elapsed:mm\\:ss}  ({ts.Count} Bilder)";
        };
        bt.Click += (s, e) => { if (!started) Begin(); else Stop(); }; Theme.Apply(this);
    }
    void Begin() {
        started = true; cbCur.Enabled = cbAud.Enabled = false; bt.Text = "■ Stopp && speichern";
        if (cbAud.Checked) {
            try {
                acap = new NAudio.Wave.WasapiLoopbackCapture(); aw = new NAudio.Wave.WaveFileWriter(wav, acap.WaveFormat);
                acap.DataAvailable += (s, e) => { lock (lk) { aw?.Write(e.Buffer, 0, e.BytesRecorded); } };
                acap.StartRecording();
            } catch { acap = null; }
        }
        sw.Start(); tm.Start();
    }
    void StopAudio() {
        try { acap?.StopRecording(); } catch { }
        lock (lk) { aw?.Dispose(); aw = null; }
        try { acap?.Dispose(); } catch { } acap = null;
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowDisplayAffinity(Handle, 0x11); }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Location = new Point(Math.Max(0, r.X), r.Y > Height + 20 ? r.Y - Height - 10 : r.Bottom + 10); }
    protected override void OnFormClosed(FormClosedEventArgs e) { tm.Stop(); StopAudio(); try { Directory.Delete(dir, true); } catch { } base.OnFormClosed(e); }
    async void Stop() {
        if (busy) return; busy = true; tm.Stop(); sw.Stop(); StopAudio();
        if (ts.Count < 2) { MessageBox.Show("Aufnahme zu kurz."); Close(); return; }
        using var d = new SaveFileDialog { Filter = "GIF|*.gif|MP4|*.mp4", InitialDirectory = Directory.Exists(App.S.SaveDir) ? App.S.SaveDir : "", FileName = $"SnapLite_{DateTime.Now:yyyyMMdd_HHmmss}" };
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
                bool audio = File.Exists(wav) && new FileInfo(wav).Length > 4000;
                string args = $"-y -framerate {fps.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} -i %05d.jpg" + (audio ? " -i a.wav -af apad -c:a aac -shortest" : "") + $" -c:v libx264 -pix_fmt yuv420p \"{path}\"";
                var psi = new System.Diagnostics.ProcessStartInfo(ff, args) { WorkingDirectory = dir, CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true };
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
        shot = s; win = windowMode; App.Busy = true; DoubleBuffered = true; FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual; Bounds = SystemInformation.VirtualScreen; TopMost = true; ShowInTaskbar = false; Cursor = Cursors.Cross;
        var off = SystemInformation.VirtualScreen.Location;
        if (win) EnumWindows((h, l) => {
            if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLength(h) == 0) return true;
            DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (cloaked != 0) return true;
            DwmGetWindowAttribute(h, 9, out RECT r, 16);
            var rc = Rectangle.FromLTRB(r.L - off.X, r.T - off.Y, r.R - off.X, r.B - off.Y);
            if (rc.Width > 10 && rc.Height > 10) wins.Add(rc); return true; }, IntPtr.Zero);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { App.Busy = false; base.OnFormClosed(e); }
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
    public bool HasEnds => Kind is "Line" or "Arrow" or "Rect" or "Ellipse" or "Blur" or "Bubble" or "Zoom" or "Spot";
    public void Move(int dx, int dy) {
        A = new Point(A.X + dx, A.Y + dy); B = new Point(B.X + dx, B.Y + dy);
        for (int i = 0; i < Pts.Count; i++) Pts[i] = new Point(Pts[i].X + dx, Pts[i].Y + dy);
    }
    public Rectangle Box() {
        if (Kind is "Pen" or "Highlight" && Pts.Count > 0) return Rectangle.FromLTRB(Pts.Min(p => p.X), Pts.Min(p => p.Y), Pts.Max(p => p.X), Pts.Max(p => p.Y));
        return Kind is "Text" or "Step" or "Icon" ? Hb : R;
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
            case "Blur": case "Bubble": case "Zoom": case "Spot": return R.Contains(p);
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
            case "Icon": { using var f = new Font("Segoe UI Symbol", 20 + W * 4, FontStyle.Bold); using var br = new SolidBrush(C); g.DrawString(Text, f, br, A); var sz = g.MeasureString(Text, f); Hb = new Rectangle(A.X, A.Y, (int)sz.Width, (int)sz.Height); } break;
            case "Bubble": {
                var r = R; int rad = 14; using var gp = new GraphicsPath();
                gp.AddArc(r.X, r.Y, rad, rad, 180, 90); gp.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90); gp.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90); gp.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90); gp.CloseFigure();
                using var tail = new GraphicsPath(); tail.AddPolygon(new[] { new Point(r.X + 22, r.Bottom - 2), new Point(r.X + 48, r.Bottom - 2), new Point(r.X + 12, r.Bottom + 22) });
                using var fill = new SolidBrush(Color.White); using var p = new Pen(C, W) { LineJoin = LineJoin.Round }; using var wp = new Pen(Color.White, W + 2);
                g.FillPath(fill, tail); g.FillPath(fill, gp); g.DrawPath(p, gp); g.DrawLine(wp, r.X + 24, r.Bottom, r.X + 46, r.Bottom);
                g.DrawLine(p, r.X + 22, r.Bottom, r.X + 12, r.Bottom + 22); g.DrawLine(p, r.X + 48, r.Bottom, r.X + 12, r.Bottom + 22);
                using var f = new Font("Segoe UI", 11); g.DrawString(Text ?? "", f, Brushes.Black, new RectangleF(r.X + 6, r.Y + 4, r.Width - 12, r.Height - 8), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            } break;
            case "Zoom": {
                var r = R; int d = Math.Max(Math.Max(r.Width, r.Height), 40); int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                var cr = new Rectangle(cx - d / 2, cy - d / 2, d, d); var src = new Rectangle(cx - d / 4, cy - d / 4, d / 2, d / 2);
                var st = g.Save(); using (var gp = new GraphicsPath()) { gp.AddEllipse(cr); g.SetClip(gp); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, cr, src, GraphicsUnit.Pixel); } g.Restore(st);
                using var p = new Pen(C, W); g.DrawEllipse(p, cr);
            } break;
            case "Spot": { using var rg = new Region(new Rectangle(0, 0, img.Width, img.Height)); rg.Exclude(R); using var br = new SolidBrush(Color.FromArgb(150, 0, 0, 0)); g.FillRegion(br, rg); } break;
            case "Crop": { using var p = new Pen(Color.White, 1) { DashStyle = DashStyle.Dash }; g.DrawRectangle(p, R); } break;
        }
    }
}

class Snap { public Bitmap Img; public List<Shape> Shapes; public int Step; }

class Canvas : Control {
    public Bitmap Img; public List<Shape> Shapes = new(); public Color Col = Color.Red; public float W = 3; public string StampText = "✔";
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
    public void Stamp() {
        Push(); var txt = DateTime.Now.ToString("dd.MM.yyyy HH:mm"); SizeF sz;
        using (var f = new Font("Segoe UI", 8 + W * 2, FontStyle.Bold)) using (var g = Graphics.FromImage(Img)) sz = g.MeasureString(txt, f);
        Shapes.Add(new Shape { Kind = "Text", A = new Point(Math.Max(0, Math.Min(8, Img.Width - (int)sz.Width - 2)), Math.Max(0, Img.Height - (int)sz.Height - 8)), C = Col, W = W, Text = txt }); Invalidate();
    }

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
        if (tool == "Icon") { Push(); n.Text = StampText; Shapes.Add(n); Invalidate(); return; }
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
        else {
            if (s.Kind == "Bubble") { if (s.R.Width < 30 || s.R.Height < 20) s.B = new Point(s.A.X + 180, s.A.Y + 60); var t = Ask(""); if (string.IsNullOrEmpty(t)) { Invalidate(); return; } s.Text = t; }
            Push(); Shapes.Add(s);
        }
        Invalidate();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e) {
        if (tool == "Select" && sel != null && (sel.Kind is "Text" or "Bubble")) { var t = Ask(sel.Text); if (!string.IsNullOrEmpty(t)) { Push(); sel.Text = t; Invalidate(); } }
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
        Text = "SnapLite Editor"; Icon = App.AppIcon; Size = new Size(1150, 750); WindowState = FormWindowState.Maximized; KeyPreview = true; cv = new Canvas(bmp);
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(24, 24, 27) }; host.Controls.Add(cv);
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(8, 6, 8, 6), Font = new Font("Segoe UI", 12f) }; var tools = new List<ToolStripButton>();
        foreach (var (k, label) in new[] { ("Select", "Auswahl"), ("Pen", "Stift"), ("Highlight", "Marker"), ("Line", "Linie"), ("Arrow", "Pfeil"), ("Rect", "Rechteck"), ("Ellipse", "Ellipse"), ("Text", "Text"), ("Step", "Nummer"), ("Blur", "Verpixeln"), ("Crop", "Zuschneiden") }) {
            var b = new ToolStripButton(label); tools.Add(b); b.Click += (s, e) => { cv.Tool = k; tools.ForEach(x => x.Checked = x == b); }; ts.Items.Add(b);
            if (k == "Arrow") b.Checked = true;
        }
        var more = new ToolStripDropDownButton("Mehr");
        void T(string k, string label, string stamp = null) => more.DropDownItems.Add(label, null, (s, e) => { if (stamp != null) cv.StampText = stamp; cv.Tool = k; tools.ForEach(x => x.Checked = false); });
        T("Bubble", "Sprechblase"); T("Zoom", "Lupe"); T("Spot", "Spotlight (Rest abdunkeln)");
        foreach (var st in new[] { "✔", "✘", "❗", "❓", "★", "➜" }) T("Icon", "Stempel " + st, st);
        ts.Items.Add(more);
        ts.Items.Add(new ToolStripSeparator());
        var col = new ToolStripButton("Farbe") { ForeColor = Color.Red }; col.Click += (s, e) => { using var d = new ColorDialog { Color = cv.Col }; if (d.ShowDialog() == DialogResult.OK) { cv.Col = d.Color; col.ForeColor = d.Color; cv.Restyle(); } };
        var w = new ToolStripComboBox { Width = 70 }; w.ComboBox.FlatStyle = FlatStyle.Flat; w.ComboBox.BackColor = Theme.Panel; w.ComboBox.ForeColor = Theme.Fg; w.Items.AddRange(new object[] { "2", "3", "5", "8", "12" }); w.Text = "3"; w.TextChanged += (s, e) => { if (float.TryParse(w.Text, out var v)) { cv.W = v; cv.Restyle(); } };
        ts.Items.AddRange(new ToolStripItem[] { col, w, new ToolStripSeparator() });
        var fx = new ToolStripDropDownButton("Effekte"); fx.DropDownItems.Add("Schatten", null, (s, e) => cv.Shadow()); fx.DropDownItems.Add("Rahmen (Farbe/Stärke)", null, (s, e) => cv.Border()); fx.DropDownItems.Add("Zeitstempel", null, (s, e) => cv.Stamp());
        ts.Items.Add(fx); ts.Items.Add("Text erkennen (OCR)", null, (s, e) => Ocr()); ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add("Rückgängig", null, (s, e) => cv.Undo()); ts.Items.Add("Löschen", null, (s, e) => cv.DeleteSel()); ts.Items.Add("Kopieren", null, (s, e) => Copy());
        ts.Items.Add("Speichern", null, (s, e) => Save()); ts.Items.Add("Drucken", null, (s, e) => Print());
        Controls.Add(host); Controls.Add(ts); Theme.Apply(this);
        foreach (ToolStripItem it in ts.Items) it.Padding = new Padding(6);
        void Center() { if (!host.HorizontalScroll.Visible) cv.Left = Math.Max(0, (host.ClientSize.Width - cv.Width) / 2); if (!host.VerticalScroll.Visible) cv.Top = Math.Max(0, (host.ClientSize.Height - cv.Height) / 2); }
        host.Resize += (s, e) => Center(); cv.SizeChanged += (s, e) => Center(); Shown += (s, e) => Center();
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
        using var d = new SaveFileDialog { Filter = "PNG|*.png|JPEG|*.jpg|BMP|*.bmp", InitialDirectory = Directory.Exists(App.S.SaveDir) ? App.S.SaveDir : "", FileName = $"SnapLite_{DateTime.Now:yyyyMMdd_HHmmss}" };
        if (d.ShowDialog() != DialogResult.OK) return; using var b = cv.Export();
        var f = Path.GetExtension(d.FileName).ToLower() switch { ".jpg" => ImageFormat.Jpeg, ".bmp" => ImageFormat.Bmp, _ => ImageFormat.Png }; b.Save(d.FileName, f);
    }
}


// ---------- Verlauf ----------
class History : Form {
    ListView lv = new() { Dock = DockStyle.Fill, View = View.LargeIcon, MultiSelect = true };
    ImageList il = new() { ImageSize = new Size(160, 100), ColorDepth = ColorDepth.Depth32Bit };
    TextBox q = new() { Dock = DockStyle.Top, PlaceholderText = "Suchen (Name oder Datum, z. B. 20261207)…" };
    int ver; static readonly string[] Ext = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".mp4" };
    public History() {
        Text = "SnapLite Verlauf"; Icon = App.AppIcon; Size = new Size(960, 680); lv.LargeImageList = il;
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6) };
        var open = new Button { Text = "Ordner öffnen", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink }; var del = new Button { Text = "Löschen", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        open.Click += (s, e) => { Directory.CreateDirectory(App.S.SaveDir); System.Diagnostics.Process.Start("explorer.exe", App.S.SaveDir); };
        del.Click += (s, e) => Del(); bar.Controls.AddRange(new Control[] { open, del });
        Controls.Add(lv); Controls.Add(bar); Controls.Add(q);
        q.TextChanged += (s, e) => Load(); lv.DoubleClick += (s, e) => OpenSel(); lv.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) Del(); };
        Theme.Apply(this); Load();
    }
    async void Load() {
        int my = ++ver; string term = q.Text.Trim().ToLower(), dir = App.S.SaveDir;
        var list = await Task.Run(() => !Directory.Exists(dir) ? new List<string>() : Directory.GetFiles(dir).Where(f => Ext.Contains(Path.GetExtension(f).ToLower()) && Path.GetFileName(f).ToLower().Contains(term)).OrderByDescending(f => File.GetCreationTime(f)).Take(300).ToList());
        var thumbs = await Task.Run(() => list.Select(Thumb).ToList());
        if (my != ver || IsDisposed) return;
        lv.BeginUpdate(); lv.Items.Clear(); il.Images.Clear();
        for (int i = 0; i < list.Count; i++) { il.Images.Add(thumbs[i]); lv.Items.Add(new ListViewItem(Path.GetFileName(list[i]), i) { Tag = list[i] }); thumbs[i].Dispose(); }
        lv.EndUpdate();
    }
    static Bitmap Thumb(string f) {
        var t = new Bitmap(160, 100); using var g = Graphics.FromImage(t); g.Clear(Color.FromArgb(60, 60, 60));
        try {
            if (f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) { g.DrawString("▶ MP4", SystemFonts.DefaultFont, Brushes.White, 55, 42); return t; }
            using var img = Image.FromFile(f); float k = Math.Min(160f / img.Width, 100f / img.Height); int w = (int)(img.Width * k), h = (int)(img.Height * k);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(img, (160 - w) / 2, (100 - h) / 2, w, h);
        } catch { }
        return t;
    }
    void OpenSel() {
        if (lv.SelectedItems.Count == 0) return; var f = (string)lv.SelectedItems[0].Tag;
        if (f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f) { UseShellExecute = true }); return; }
        using var img = Image.FromFile(f); new Editor(new Bitmap(img)).Show();
    }
    void Del() {
        if (lv.SelectedItems.Count == 0 || MessageBox.Show($"{lv.SelectedItems.Count} Datei(en) endgültig löschen?", "Löschen", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        foreach (ListViewItem it in lv.SelectedItems) try { File.Delete((string)it.Tag); } catch { }
        Load();
    }
}

// ---------- Einstellungen ----------
class SettingsForm : Form {
    public SettingsForm() {
        Text = "SnapLite Einstellungen"; Icon = App.AppIcon; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterScreen; MaximizeBox = false; MinimizeBox = false;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(14);
        var st = App.S; var boxes = new Dictionary<string, TextBox>(); int fh = Font.Height;
        var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, Dock = DockStyle.Fill };
        int row = 0;
        void Add(Control c, int col, int r, int span = 1) { c.Margin = new Padding(4); t.Controls.Add(c, col, r); if (span > 1) t.SetColumnSpan(c, span); }
        Add(new Label { Text = "Tastenkürzel (Feld anklicken, dann Kombination drücken):", AutoSize = true }, 0, row++, 3);
        foreach (var (k, l) in Tray.Acts) {
            Add(new Label { Text = l, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            var tb = new TextBox { ReadOnly = true, Text = st.Hotkeys[k], Width = fh * 14, Anchor = AnchorStyles.Left | AnchorStyles.Right };
            tb.KeyDown += (s, e) => {
                var kc = e.KeyCode; e.SuppressKeyPress = true; e.Handled = true;
                if (kc is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return;
                var parts = new List<string>(); if (e.Control) parts.Add("Ctrl"); if (e.Shift) parts.Add("Shift"); if (e.Alt) parts.Add("Alt");
                var ks = kc.ToString(); if (ks.Length == 2 && ks[0] == 'D' && char.IsDigit(ks[1])) ks = ks.Substring(1); parts.Add(ks); tb.Text = string.Join("+", parts);
            };
            boxes[k] = tb; Add(tb, 1, row, 2); row++;
        }
        Add(new Label { Text = "Speicherordner / Verlauf", AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        var dir = new TextBox { Text = st.SaveDir, Width = fh * 12, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        var br = new Button { Text = "…", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        br.Click += (s, e) => { using var d = new FolderBrowserDialog { SelectedPath = dir.Text }; if (d.ShowDialog() == DialogResult.OK) dir.Text = d.SelectedPath; };
        Add(dir, 1, row); Add(br, 2, row); row++;
        var auto = new CheckBox { Text = "Aufnahmen automatisch im Ordner speichern", AutoSize = true, Checked = st.AutoSave }; Add(auto, 0, row++, 3);
        var boot = new CheckBox { Text = "Mit Windows starten", AutoSize = true, Checked = st.Autostart }; Add(boot, 0, row++, 3);
        var cbBar = new CheckBox { Text = "Funktionsleiste am oberen Bildschirmrand", AutoSize = true, Checked = st.Bar }; Add(cbBar, 0, row++, 3);
        var def = new Button { Text = "Standard-Hotkeys", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        def.Click += (s, e) => { foreach (var kv in Settings.Defaults()) boxes[kv.Key].Text = kv.Value; };
        var ok = new Button { Text = "Speichern", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var cancel = new Button { Text = "Abbrechen", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, DialogResult = DialogResult.Cancel };
        ok.Click += (s, e) => {
            foreach (var kv in boxes) st.Hotkeys[kv.Key] = kv.Value.Text;
            st.SaveDir = dir.Text; st.AutoSave = auto.Checked; st.Autostart = boot.Checked; st.Bar = cbBar.Checked; st.Save(); App.ApplyAutostart(); DialogResult = DialogResult.OK;
        };
        var bar = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Anchor = AnchorStyles.Right };
        bar.Controls.AddRange(new Control[] { def, ok, cancel }); Add(bar, 0, row, 3);
        Controls.Add(t); AcceptButton = ok; CancelButton = cancel; Theme.Apply(this);
    }
}
