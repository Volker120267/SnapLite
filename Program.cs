using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

static class Program {
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new Tray()); }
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
        hot.Pressed += id => Capture(id == 2 ? "full" : id == 3 ? "window" : "region", 0);
        hot.Reg(1, 6, Keys.D1); hot.Reg(2, 6, Keys.D2); hot.Reg(3, 6, Keys.D3); hot.Reg(4, 0, Keys.PrintScreen);
        var m = new ContextMenuStrip();
        m.Items.Add("Bereich (Strg+Shift+1 / Druck)", null, (s, e) => Capture("region", 0));
        m.Items.Add("Vollbild (Strg+Shift+2)", null, (s, e) => Capture("full", 0));
        m.Items.Add("Fenster (Strg+Shift+3)", null, (s, e) => Capture("window", 0));
        m.Items.Add("Bereich mit 5 s Verzögerung", null, (s, e) => Capture("region", 5));
        m.Items.Add("Bild öffnen…", null, (s, e) => { using var d = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.bmp" }; if (d.ShowDialog() == DialogResult.OK) new Editor(new Bitmap(d.FileName)).Show(); });
        m.Items.Add("Beenden", null, (s, e) => { ni.Visible = false; Application.Exit(); });
        ni.ContextMenuStrip = m; ni.DoubleClick += (s, e) => Capture("region", 0);
    }
    static Bitmap Grab() {
        var r = SystemInformation.VirtualScreen; var b = new Bitmap(r.Width, r.Height);
        using var g = Graphics.FromImage(b); g.CopyFromScreen(r.Location, Point.Empty, r.Size); return b;
    }
    async void Capture(string mode, int delay) {
        await Task.Delay(delay * 1000 + 250);
        using var shot = Grab(); Rectangle r = new(0, 0, shot.Width, shot.Height);
        if (mode != "full") { using var o = new Overlay(shot, mode == "window"); if (o.ShowDialog() != DialogResult.OK) return; r = o.Result; }
        if (r.Width < 2 || r.Height < 2) return;
        var crop = shot.Clone(r, PixelFormat.Format32bppArgb);
        Clipboard.SetImage(crop); new Editor(crop).Show();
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
    public string Kind; public Point A, B; public List<Point> Pts = new(); public Color C; public float W; public string Text; public int N;
    Rectangle R => Rectangle.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y));
    public void Draw(Graphics g, Bitmap img) {
        switch (Kind) {
            case "Pen": if (Pts.Count > 1) { using var p = new Pen(C, W) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLines(p, Pts.ToArray()); } break;
            case "Highlight": if (Pts.Count > 1) { using var p = new Pen(Color.FromArgb(110, C), W * 5) { LineJoin = LineJoin.Round }; g.DrawLines(p, Pts.ToArray()); } break;
            case "Line": { using var p = new Pen(C, W); g.DrawLine(p, A, B); } break;
            case "Arrow": { using var p = new Pen(C, W) { CustomEndCap = new AdjustableArrowCap(4, 5) }; g.DrawLine(p, A, B); } break;
            case "Rect": { using var p = new Pen(C, W); g.DrawRectangle(p, R); } break;
            case "Ellipse": { using var p = new Pen(C, W); g.DrawEllipse(p, R); } break;
            case "Text": { using var f = new Font("Segoe UI", 8 + W * 2, FontStyle.Bold); using var br = new SolidBrush(C); g.DrawString(Text, f, br, A); } break;
            case "Step": { using var br = new SolidBrush(C); g.FillEllipse(br, A.X - 14, A.Y - 14, 28, 28); using var f = new Font("Segoe UI", 11, FontStyle.Bold);
                g.DrawString(N.ToString(), f, Brushes.White, new RectangleF(A.X - 14, A.Y - 14, 28, 28), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }); } break;
            case "Blur": { var r = Rectangle.Intersect(R, new Rectangle(0, 0, img.Width, img.Height)); if (r.Width < 2 || r.Height < 2) break;
                using var small = new Bitmap(Math.Max(1, r.Width / 12), Math.Max(1, r.Height / 12)); using (var sg = Graphics.FromImage(small)) { sg.InterpolationMode = InterpolationMode.HighQualityBilinear; sg.DrawImage(img, new Rectangle(0, 0, small.Width, small.Height), r, GraphicsUnit.Pixel); }
                var old = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(small, r); g.InterpolationMode = old; } break;
            case "Crop": { using var p = new Pen(Color.White, 1) { DashStyle = DashStyle.Dash }; g.DrawRectangle(p, R); } break;
        }
    }
    public Rectangle Bounds => R;
}

class Canvas : Control {
    public Bitmap Img; public List<Shape> Shapes = new(); public string Tool = "Arrow"; public Color Col = Color.Red; public float W = 3; Shape cur; int step = 1;
    public Canvas(Bitmap b) { Img = b; DoubleBuffered = true; Size = b.Size; }
    public void Render(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawImage(Img, 0, 0, Img.Width, Img.Height); foreach (var s in Shapes) s.Draw(g, Img); cur?.Draw(g, Img); }
    protected override void OnPaint(PaintEventArgs e) => Render(e.Graphics);
    public Bitmap Export() { cur = null; var b = new Bitmap(Img.Width, Img.Height); using var g = Graphics.FromImage(b); Render(g); return b; }
    public void Undo() { if (Shapes.Count > 0) { if (Shapes[^1].Kind == "Step") step--; Shapes.RemoveAt(Shapes.Count - 1); Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) {
        var s = new Shape { Kind = Tool, A = e.Location, B = e.Location, C = Col, W = W };
        if (Tool == "Text") { var t = Ask(); if (string.IsNullOrEmpty(t)) return; s.Text = t; Shapes.Add(s); Invalidate(); return; }
        if (Tool == "Step") { s.N = step++; Shapes.Add(s); Invalidate(); return; }
        s.Pts.Add(e.Location); cur = s;
    }
    protected override void OnMouseMove(MouseEventArgs e) { if (cur == null) return; cur.B = e.Location; if (cur.Kind is "Pen" or "Highlight") cur.Pts.Add(e.Location); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (cur == null) return; var s = cur; cur = null;
        if (s.Kind == "Crop") { var r = Rectangle.Intersect(s.Bounds, new Rectangle(0, 0, Img.Width, Img.Height)); if (r.Width > 4 && r.Height > 4) { var full = Export(); Shapes.Clear(); step = 1; Img = full.Clone(r, PixelFormat.Format32bppArgb); Size = Img.Size; } }
        else Shapes.Add(s);
        Invalidate();
    }
    static string Ask() {
        using var f = new Form { Text = "Text", Size = new Size(320, 120), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var t = new TextBox { Left = 10, Top = 10, Width = 280 }; var ok = new Button { Text = "OK", Left = 215, Top = 40, DialogResult = DialogResult.OK };
        f.Controls.AddRange(new Control[] { t, ok }); f.AcceptButton = ok; return f.ShowDialog() == DialogResult.OK ? t.Text : null;
    }
}

// ---------- Editor ----------
class Editor : Form {
    Canvas cv;
    public Editor(Bitmap bmp) {
        Text = "SnapLite Editor"; Size = new Size(1100, 750); KeyPreview = true; cv = new Canvas(bmp);
        var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(45, 45, 45) }; host.Controls.Add(cv);
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden }; var tools = new List<ToolStripButton>();
        foreach (var t in new[] { "Pen", "Highlight", "Line", "Arrow", "Rect", "Ellipse", "Text", "Step", "Blur", "Crop" }) {
            var b = new ToolStripButton(t); tools.Add(b); b.Click += (s, e) => { cv.Tool = t; tools.ForEach(x => x.Checked = x == b); }; ts.Items.Add(b);
            if (t == "Arrow") b.Checked = true;
        }
        ts.Items.Add(new ToolStripSeparator());
        var col = new ToolStripButton("Farbe") { ForeColor = Color.Red }; col.Click += (s, e) => { using var d = new ColorDialog { Color = cv.Col }; if (d.ShowDialog() == DialogResult.OK) { cv.Col = d.Color; col.ForeColor = d.Color; } };
        var w = new ToolStripComboBox { Width = 45 }; w.Items.AddRange(new object[] { "2", "3", "5", "8", "12" }); w.Text = "3"; w.TextChanged += (s, e) => { if (float.TryParse(w.Text, out var v)) cv.W = v; };
        ts.Items.AddRange(new ToolStripItem[] { col, w, new ToolStripSeparator() });
        ts.Items.Add("Rückgängig", null, (s, e) => cv.Undo()); ts.Items.Add("Kopieren", null, (s, e) => Copy()); ts.Items.Add("Speichern", null, (s, e) => Save()); ts.Items.Add("Drucken", null, (s, e) => Print());
        Controls.Add(host); Controls.Add(ts);
        KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.Z) cv.Undo(); else if (e.Control && e.KeyCode == Keys.C) Copy(); else if (e.Control && e.KeyCode == Keys.S) Save(); else if (e.Control && e.KeyCode == Keys.P) Print(); };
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
