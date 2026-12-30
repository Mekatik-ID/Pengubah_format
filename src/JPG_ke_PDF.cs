using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class Jpg {
    public int W, H, C, Rot; public double Dx, Dy; public bool Adobe;
    public static Jpg Read(byte[] b) {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) throw new Exception("Bukan file JPG.");
        var r = new Jpg(); int p = 2;
        while (p + 4 < b.Length) {
            if (b[p] != 0xFF || b[p+1] == 0xFF) { p++; continue; }
            int m = b[p+1];
            if (m == 1 || (m >= 0xD0 && m <= 0xD8)) { p += 2; continue; }
            if (m == 0xDA || m == 0xD9) break;
            int len = b[p+2]*256 + b[p+3], d = p + 4;
            if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) {
                if (m > 0xC2 || b[d] != 8) throw new Exception("Jenis JPG ini tidak didukung.");
                r.H = b[d+1]*256 + b[d+2]; r.W = b[d+3]*256 + b[d+4]; r.C = b[d+5];
            } else if (m == 0xE0 && len >= 14 && b[d] == 'J') {
                double k = b[d+7] == 1 ? 1 : b[d+7] == 2 ? 2.54 : 0;
                if (k > 0) { r.Dx = (b[d+8]*256 + b[d+9])*k; r.Dy = (b[d+10]*256 + b[d+11])*k; }
            } else if (m == 0xE1 && len >= 16 && b[d] == 'E') {
                try { r.Exif(b, d + 6); } catch (IndexOutOfRangeException) { }
            } else if (m == 0xEE && b[d] == 'A') r.Adobe = true;
            p += 2 + len;
        }
        if (r.W == 0 || r.H == 0) throw new Exception("Ukuran gambar tidak terbaca.");
        return r;
    }
    void Exif(byte[] b, int t) {
        bool le = b[t] == 'I';
        Func<int,int,int> u = (o, n) => { int v = 0; for (int i = 0; i < n; i++) v = v*256 + b[o + (le ? n-1-i : i)]; return v; };
        int ifd = t + u(t+4, 4), count = u(ifd, 2), unit = 2; double x = 0, y = 0;
        for (int e = 0; e < count; e++) {
            int o = ifd + 2 + 12*e, tag = u(o, 2);
            if (tag == 0x112) { int v = u(o+8, 2); Rot = v == 3 ? 180 : v == 6 ? 90 : v == 8 ? 270 : 0; }
            if (tag == 0x128) unit = u(o+8, 2);
            if (tag == 0x11A || tag == 0x11B) {
                int q = t + u(o+8, 4), den = u(q+4, 4);
                if (den != 0) { if (tag == 0x11A) x = (double)u(q, 4)/den; else y = (double)u(q, 4)/den; }
            }
        }
        if (Dx == 0) { double k = unit == 3 ? 2.54 : 1; Dx = x*k; Dy = y*k; }
    }
}

static class Pdf {
    static void T(Stream s, string t) { var a = Encoding.ASCII.GetBytes(t); s.Write(a, 0, a.Length); }
    static string N(double v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
    public static void Save(IList<string> files, string output) {
        string tmp = output + ".tmp";
        try {
            using (var s = File.Create(tmp)) {
                int n = files.Count; var off = new long[3 + 3*n];
                T(s, "%PDF-1.4\n"); off[1] = s.Position;
                T(s, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"); off[2] = s.Position;
                var kids = new StringBuilder();
                for (int i = 0; i < n; i++) kids.Append((3+3*i) + " 0 R ");
                T(s, "2 0 obj\n<< /Type /Pages /Count " + n + " /Kids [" + kids + "] >>\nendobj\n");
                for (int i = 0; i < n; i++) {
                    byte[] data = File.ReadAllBytes(files[i]); Jpg f;
                    try { f = Jpg.Read(data); } catch (Exception e) { throw new Exception(files[i] + ": " + e.Message); }
                    double w = f.W*72/(f.Dx > 1 ? f.Dx : 96), h = f.H*72/(f.Dy > 1 ? f.Dy : 96);
                    double fit = Math.Min(1.0, 14400/Math.Max(w, h)); w *= fit; h *= fit;
                    int pg = 3+3*i, ct = pg+1, im = pg+2;
                    off[pg] = s.Position;
                    T(s, pg + " 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(w) + " " + N(h) + "] /Rotate " + f.Rot + " /Resources << /XObject << /I " + im + " 0 R >> >> /Contents " + ct + " 0 R >>\nendobj\n");
                    string draw = "q " + N(w) + " 0 0 " + N(h) + " 0 0 cm /I Do Q";
                    off[ct] = s.Position;
                    T(s, ct + " 0 obj\n<< /Length " + draw.Length + " >>\nstream\n" + draw + "\nendstream\nendobj\n");
                    string cs = f.C == 1 ? "/DeviceGray" : f.C == 4 ? "/DeviceCMYK" : "/DeviceRGB";
                    string dec = f.C == 4 && f.Adobe ? " /Decode [1 0 1 0 1 0 1 0]" : "";
                    off[im] = s.Position;
                    T(s, im + " 0 obj\n<< /Type /XObject /Subtype /Image /Width " + f.W + " /Height " + f.H + " /ColorSpace " + cs + dec + " /BitsPerComponent 8 /Filter /DCTDecode /Length " + data.Length + " >>\nstream\n");
                    s.Write(data, 0, data.Length);
                    T(s, "\nendstream\nendobj\n");
                }
                long xref = s.Position;
                T(s, "xref\n0 " + off.Length + "\n0000000000 65535 f \n");
                for (int i = 1; i < off.Length; i++) T(s, off[i].ToString("D10") + " 00000 n \n");
                T(s, "trailer\n<< /Size " + off.Length + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF");
            }
            if (File.Exists(output)) File.Delete(output);
            File.Move(tmp, output);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}

class App : Form {
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    const float VW = 1448, VH = 1036;
    List<string> files = new List<string>(); HashSet<int> sel = new HashSet<int>();
    bool merge = true; int top, hover = -1; float k = 1, ox, oy;
    string status = "Seret file JPG ke sini, atau klik Tambah.";
    Image logo;
    // 0-4 tombol samping, 5 buat, 6 pilih, 7 gabung, 8 minimize, 9 maximize, 10 tutup
    RectangleF[] hit = {
        R(1144,116,280,104), R(1144,240,280,100), R(1144,359,280,95), R(1144,471,280,92), R(1144,579,280,90),
        R(1144,735,282,104), R(414,630,364,86), R(44,900,420,64), R(1165,8,70,70), R(1268,8,70,70), R(1362,8,70,70) };

    static RectangleF R(float x, float y, float w, float h) { return new RectangleF(x, y, w, h); }
    static Color Hex(int v) { return Color.FromArgb(255, Color.FromArgb(v)); }

    App() {
        Text = "JPG ke PDF"; FormBorderStyle = FormBorderStyle.None; DoubleBuffered = true;
        AllowDrop = true; KeyPreview = true; BackColor = Hex(0x17214f); ResizeRedraw = true;
        using (var st = GetType().Assembly.GetManifestResourceStream("logo.png")) logo = new Bitmap(Image.FromStream(st));
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        float dpi; using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
        var wa = Screen.PrimaryScreen.WorkingArea;
        float s = Math.Min(0.6f*dpi, Math.Min(wa.Width*0.95f/VW, wa.Height*0.95f/VH));
        ClientSize = new Size((int)(VW*s), (int)(VH*s));
        StartPosition = FormStartPosition.CenterScreen; MaximizedBounds = wa;
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x20000; return c; } }

    static GraphicsPath Round(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad*2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right-d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90); p.AddArc(r.X, r.Bottom-d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    static void Box(Graphics g, RectangleF r, float rad, int c1, int c2) {
        using (var p = Round(r, rad))
        using (var b = new LinearGradientBrush(r, Hex(c1), Hex(c2), 25f)) g.FillPath(b, p);
    }
    static void Shadow(Graphics g, RectangleF r, float rad) {
        using (var b = new SolidBrush(Color.FromArgb(16, 40, 60, 180)))
            for (int i = 3; i <= 12; i += 3) { var q = r; q.Inflate(i/3f, i/3f); q.Offset(0, i/2f+2); using (var p = Round(q, rad)) g.FillPath(b, p); }
    }
    static void Str(Graphics g, string t, float size, bool bold, int color, RectangleF r, StringAlignment a) {
        using (var f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(Hex(color)))
        using (var sf = new StringFormat(StringFormatFlags.NoWrap)) {
            sf.Alignment = a; sf.LineAlignment = StringAlignment.Center; sf.Trimming = StringTrimming.EllipsisPath;
            g.DrawString(t, f, b, r, sf);
        }
    }
    static void Poly(Graphics g, int color, params float[] v) {
        var pts = new PointF[v.Length/2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(v[2*i], v[2*i+1]);
        using (var b = new SolidBrush(Hex(color))) g.FillPolygon(b, pts);
    }
    static void Line(Graphics g, Color c, float w, float x1, float y1, float x2, float y2) {
        using (var p = new Pen(c, w)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, x1, y1, x2, y2); }
    }
    static void Photo(Graphics g, float x, float y, float angle) {
        var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(angle);
        Shadow(g, R(0,0,180,148), 14); Box(g, R(0,0,180,148), 14, 0xffffff, 0xeef2ff);
        Box(g, R(14,14,152,120), 6, 0x8fd0ff, 0x3d9bff);
        Poly(g, 0x0a66e8, 14,134, 68,66, 108,112, 130,92, 166,134);
        g.FillEllipse(Brushes.White, 108, 34, 28, 28); g.Restore(st);
    }

    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        k = Math.Min(ClientSize.Width/VW, ClientSize.Height/VH);
        ox = (ClientSize.Width - VW*k)/2; oy = (ClientSize.Height - VH*k)/2;
        g.TranslateTransform(ox, oy); g.ScaleTransform(k, k);
        // judul
        Box(g, R(0,0,VW,110), 2, 0x0b3f86, 0x1c2560);
        Poly(g, 0x2f6fe8, 822,84, 900,0, 950,0, 872,84); Poly(g, 0x6a4cf0, 886,84, 964,0, 1074,0, 998,84);
        g.DrawImage(logo, 20, 10, 66, 66);
        Str(g, "JPG ke PDF (tanpa kompres)", 38, true, 0xffffff, R(112,10,700,64), StringAlignment.Near);
        for (int i = 8; i <= 10; i++) if (hover == i) Box(g, hit[i], 12, i == 10 ? 0xe5364b : 0x34478f, i == 10 ? 0xc81e3c : 0x34478f);
        using (var p = new Pen(Color.White, 3)) {
            g.DrawLine(p, 1186,43, 1216,43); g.DrawRectangle(p, 1288,28, 29,29);
            g.DrawLine(p, 1383,29, 1411,57); g.DrawLine(p, 1411,29, 1383,57);
        }
        Box(g, R(0,82,VW,VH-82), 26, 0xf1f5ff, 0xc3d0ff);
        // area seret
        var zone = R(20,98,1098,768); Shadow(g, zone, 30); Box(g, zone, 30, 0xf7f9ff, 0xdfe5ff);
        var clip = g.Save(); using (var zp = Round(zone, 30)) g.SetClip(zp, CombineMode.Intersect);
        using (var b = new SolidBrush(Color.FromArgb(55, 70,140,255))) g.FillClosedCurve(b, new[]{ new PointF(0,720), new PointF(150,660), new PointF(450,790), new PointF(760,850), new PointF(500,920), new PointF(0,920) });
        using (var b = new SolidBrush(Color.FromArgb(50, 140,90,255))) g.FillClosedCurve(b, new[]{ new PointF(500,900), new PointF(800,830), new PointF(1010,790), new PointF(1150,680), new PointF(1160,900) });
        g.Restore(clip);
        using (var p = new Pen(Hex(0x8c9cf0), 3)) using (var path = Round(R(38,114,1062,734), 22)) { p.DashStyle = DashStyle.Dash; g.DrawPath(p, path); }
        if (files.Count == 0) DrawEmpty(g); else DrawList(g);
        // tombol samping
        string[] names = { "Tambah...", "Naik", "Turun", "Hapus", "Kosongkan" };
        for (int i = 0; i < 5; i++) {
            var r = hit[i]; Shadow(g, r, 24); Box(g, r, 24, hover == i ? 0xffffff : 0xf8faff, hover == i ? 0xeef2ff : 0xd9e1ff);
            float x = r.X + 34, y = r.Y + r.Height/2;
            if (i == 0) { Box(g, R(x,y-28,36,20), 5, 0x0a66e8, 0x0a66e8); Box(g, R(x,y-18,60,44), 8, 0x2b9bff, 0x0756e0);
                g.FillEllipse(Brushes.White, x+38, y+6, 28, 28); Line(g, Hex(0x0a66e8), 4, x+45,y+20, x+59,y+20); Line(g, Hex(0x0a66e8), 4, x+52,y+13, x+52,y+27); }
            if (i == 1) Poly(g, 0x0a66ff, x+28,y-24, x+52,y+2, x+37,y+2, x+37,y+24, x+19,y+24, x+19,y+2, x+4,y+2);
            if (i == 2) Poly(g, 0x0a66ff, x+28,y+24, x+52,y-2, x+37,y-2, x+37,y-24, x+19,y-24, x+19,y-2, x+4,y-2);
            if (i == 3) { Box(g, R(x+4,y-24,48,48), 10, 0xff7580, 0xe93458); Line(g, Color.White, 6, x+16,y, x+40,y); }
            if (i == 4) { Box(g, R(x+10,y-14,36,40), 7, 0x2b55c8, 0x14308f); Line(g, Hex(0x14308f), 7, x+5,y-20, x+51,y-20); Line(g, Hex(0x14308f), 6, x+21,y-27, x+35,y-27); }
            Str(g, names[i], 31, true, 0x13225c, R(r.X+110, r.Y, 170, r.Height), StringAlignment.Near);
        }
        Line(g, Hex(0x9fadf0), 2, 1148,702, 1420,702);
        var m = hit[5]; Shadow(g, m, 30); Box(g, m, 30, hover == 5 ? 0x9a3cff : 0x8423ea, hover == 5 ? 0x3d4cff : 0x2b2fd8);
        Box(g, R(1178,759,44,56), 7, 0xffffff, 0xe6e6ff);
        for (int i = 0; i < 3; i++) Line(g, Hex(0x6a35e0), 4, 1188,782+i*11, 1211,782+i*11);
        Str(g, "BUAT PDF  ›", 33, true, 0xffffff, R(1232,735,190,104), StringAlignment.Center);
        // bar bawah
        var bar = R(20,882,1404,134); Shadow(g, bar, 28); Box(g, bar, 28, 0xf6f8ff, 0xc9c4ff);
        Poly(g, 0xa9b4ff, 1300,975, 1350,915, 1366,915, 1316,975); Poly(g, 0xa9b4ff, 1340,975, 1390,915, 1406,915, 1356,975);
        using (var b = new SolidBrush(Hex(merge ? 0x0a72f0 : 0xffffff))) g.FillEllipse(b, 52,905, 54,54);
        using (var p = new Pen(Hex(0x0a72f0), 3)) g.DrawEllipse(p, 52,905, 54,54);
        if (merge) { Line(g, Color.White, 6, 66,933, 76,943); Line(g, Color.White, 6, 76,943, 93,922); }
        Str(g, "Gabung jadi 1 PDF", 32, true, 0x0b1440, R(132,904,500,56), StringAlignment.Near);
        using (var b = new SolidBrush(Hex(0x435699))) g.FillEllipse(b, 138,968, 24,24);
        Str(g, "i", 19, true, 0xffffff, R(130,965,40,28), StringAlignment.Center);
        Str(g, status, 24, false, 0x34447c, R(170,962,1100,36), StringAlignment.Near);
    }

    void DrawEmpty(Graphics g) {
        Photo(g, 330,250, -10); Photo(g, 394,264, 6);
        Poly(g, 0x0a66ff, 556,348, 600,316, 640,320, 640,292, 692,340, 640,386, 640,356, 600,354, 562,374);
        Shadow(g, R(712,234,146,192), 16); Box(g, R(712,234,146,192), 16, 0xffffff, 0xe8ecff);
        Poly(g, 0xb9c6f5, 818,234, 858,278, 818,278);
        Box(g, R(720,354,128,58), 10, 0xf0303c, 0xc80f2c);
        Str(g, "PDF", 40, true, 0xffffff, R(720,354,128,58), StringAlignment.Center);
        Str(g, "Seret file JPG ke sini", 50, true, 0x0b1a50, R(40,462,1056,68), StringAlignment.Center);
        Str(g, "atau klik tombol di sebelah kanan", 32, false, 0x34447c, R(40,526,1056,46), StringAlignment.Center);
        Line(g, Hex(0xaab6ee), 2, 392,594, 544,594); Line(g, Hex(0xaab6ee), 2, 648,594, 800,594);
        Str(g, "atau", 28, false, 0x5565a8, R(544,574,104,40), StringAlignment.Center);
        Shadow(g, hit[6], 42); Box(g, hit[6], 42, hover == 6 ? 0x2b86ff : 0x0866f5, hover == 6 ? 0x8a55ff : 0x6a35f0);
        Box(g, R(482,656,26,16), 4, 0xffffff, 0xffffff); Box(g, R(482,664,50,34), 5, 0xffffff, 0xdde4ff);
        Str(g, "Pilih File...", 33, true, 0xffffff, R(544,630,220,86), StringAlignment.Near);
        Str(g, "Dukung beberapa file sekaligus", 25, false, 0x435699, R(40,732,1056,36), StringAlignment.Center);
    }
    const int Rows = 12, RowH = 58;
    void DrawList(Graphics g) {
        for (int i = top; i < files.Count && i < top + Rows; i++) {
            var r = R(58, 132 + (i-top)*RowH, 1022, RowH-8);
            bool on = sel.Contains(i);
            Box(g, r, 12, on ? 0x2b76f5 : 0xffffff, on ? 0x6a45f0 : 0xf0f3ff);
            Str(g, (i+1) + ".  " + Path.GetFileName(files[i]), 26, false, on ? 0xffffff : 0x13225c, R(r.X+18, r.Y, r.Width-36, r.Height), StringAlignment.Near);
        }
    }

    PointF V(Point p) { return new PointF((p.X-ox)/k, (p.Y-oy)/k); }
    int Hit(PointF p) { for (int i = 0; i < hit.Length; i++) if (hit[i].Contains(p) && (i != 6 || files.Count == 0)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) {
        int h = Hit(V(e.Location));
        if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }
    protected override void OnMouseWheel(MouseEventArgs e) { Scroll_(-Math.Sign(e.Delta)*2); }
    void Scroll_(int d) { top = Math.Max(0, Math.Min(files.Count - Rows, top + d)); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return;
        var p = V(e.Location); int h = Hit(p);
        if (h == 0 || h == 6) Pick();
        else if (h == 1) Move_(-1);
        else if (h == 2) Move_(1);
        else if (h == 3) Delete_();
        else if (h == 4) { files.Clear(); sel.Clear(); Update_(); }
        else if (h == 5) Make();
        else if (h == 7) merge = !merge;
        else if (h == 8) WindowState = FormWindowState.Minimized;
        else if (h == 9) WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        else if (h == 10) Close();
        else if (p.Y < 90) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
        else if (files.Count > 0 && p.X > 58 && p.X < 1080 && p.Y >= 132) {
            int i = top + (int)((p.Y-132)/RowH);
            if (i < files.Count && i < top + Rows) {
                if ((ModifierKeys & Keys.Control) == 0) { sel.Clear(); sel.Add(i); }
                else if (!sel.Remove(i)) sel.Add(i);
            }
        }
        Invalidate();
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Delete) Delete_();
        if (e.Control && e.KeyCode == Keys.A) { for (int i = 0; i < files.Count; i++) sel.Add(i); Invalidate(); }
    }
    protected override void OnDragEnter(DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; }
    protected override void OnDragDrop(DragEventArgs e) { Add((string[])e.Data.GetData(DataFormats.FileDrop)); }

    void Pick() {
        using (var d = new OpenFileDialog { Filter = "JPG|*.jpg;*.jpeg", Multiselect = true })
            if (d.ShowDialog(this) == DialogResult.OK) Add(d.FileNames);
    }
    void Add(string[] paths) {
        var list = new List<string>(paths);
        list.RemoveAll(p => !Regex.IsMatch(p, @"\.jpe?g$", RegexOptions.IgnoreCase) || !File.Exists(p));
        Func<string,string> key = s => Regex.Replace(s, @"\d+", x => x.Value.PadLeft(12, '0'));
        list.Sort((a, b) => string.Compare(key(a), key(b), StringComparison.OrdinalIgnoreCase));
        files.AddRange(list); Update_();
    }
    void Update_() {
        long total = 0;
        foreach (var f in files) if (File.Exists(f)) total += new FileInfo(f).Length;
        status = files.Count == 0 ? "Seret file JPG ke sini, atau klik Tambah." : files.Count + " file, total " + (total/1048576.0).ToString("0.##") + " MB";
        Scroll_(0);
    }
    void Move_(int d) {
        if (sel.Count != 1) return;
        int i = new List<int>(sel)[0], j = i + d;
        if (j < 0 || j >= files.Count) return;
        var t = files[i]; files[i] = files[j]; files[j] = t; sel.Clear(); sel.Add(j);
        if (j < top) top = j; if (j >= top + Rows) top = j - Rows + 1;
    }
    void Delete_() {
        var idx = new List<int>(sel); idx.Sort(); idx.Reverse();
        foreach (int i in idx) files.RemoveAt(i);
        sel.Clear(); Update_();
    }
    void Make() {
        if (files.Count == 0) { MessageBox.Show(this, "Tambahkan file JPG dulu."); return; }
        try {
            string msg;
            if (merge) {
                using (var d = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = Path.GetFileNameWithoutExtension(files[0]) + ".pdf" }) {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    Cursor = Cursors.WaitCursor; Pdf.Save(files, d.FileName);
                    msg = "Selesai: " + (new FileInfo(d.FileName).Length/1048576.0).ToString("0.##") + " MB";
                }
            } else {
                Cursor = Cursors.WaitCursor;
                foreach (var f in files) {
                    string bas = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f)), o = bas + ".pdf";
                    for (int n = 1; File.Exists(o); n++) o = bas + " (" + n + ").pdf";
                    Pdf.Save(new[] { f }, o);
                }
                msg = "Selesai: " + files.Count + " PDF disimpan di folder asal JPG.";
            }
            status = msg; Invalidate(); MessageBox.Show(this, msg);
        } catch (Exception ex) { status = "Gagal."; MessageBox.Show(this, "Gagal: " + ex.Message); }
        finally { Cursor = Cursors.Default; }
    }

    [STAThread] static void Main() {
        SetProcessDPIAware(); Application.EnableVisualStyles(); Application.Run(new App());
    }
}
