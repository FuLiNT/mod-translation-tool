using System.Drawing.Drawing2D;

namespace ModTranslationTool;

/// <summary>Durumu renkten bağımsız anlatan küçük şekiller (renk körü için): tik, yarım daire, elmas, "i", çarpı, çizgi.</summary>
static class DurumSimgesi
{
    /// <summary>Durum kimliğinden şekil adı; tanınmayanlar için çizgi.</summary>
    static readonly HashSet<string> Sekiller = new() { "tik", "yarim", "elmas", "bilgi", "carpi", "unlem", "cizgi" };

    public static string Sekil(string kimlik) => Sekiller.Contains(kimlik) ? kimlik : kimlik switch
    {
        "Hazır" or "basari" => "tik", "Kısmi" => "yarim", "Yeni" => "elmas", "Jar'da var" or "bilgi" => "bilgi",
        "hata" => "carpi", "uyari" => "unlem", _ => "cizgi"
    };

    public static void Ciz(Graphics g, string kimlik, Rectangle r, Color c)
    {
        var eski = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = Math.Max(1.4f, r.Width / 9f);
        using var pen = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var br = new SolidBrush(c);
        var d = Rectangle.Inflate(r, -1, -1);
        float x = d.X, y = d.Y, s = d.Width;
        switch (Sekil(kimlik))
        {
            case "tik":
                g.DrawEllipse(pen, d);
                g.DrawLines(pen, new[] { new PointF(x + s * .27f, y + s * .52f), new PointF(x + s * .44f, y + s * .68f), new PointF(x + s * .74f, y + s * .34f) });
                break;
            case "yarim":
                g.DrawEllipse(pen, d); g.FillPie(br, d, 90, 180);
                break;
            case "elmas":
                g.FillPolygon(br, new[] { new PointF(x + s / 2, y), new PointF(x + s, y + s / 2), new PointF(x + s / 2, y + s), new PointF(x, y + s / 2) });
                break;
            case "bilgi":
                g.DrawEllipse(pen, d);
                g.FillEllipse(br, x + s / 2 - w / 2, y + s * .24f, w, w);
                g.DrawLine(pen, x + s / 2, y + s * .44f, x + s / 2, y + s * .74f);
                break;
            case "carpi":
                g.DrawEllipse(pen, d);
                g.DrawLine(pen, x + s * .32f, y + s * .32f, x + s * .68f, y + s * .68f);
                g.DrawLine(pen, x + s * .68f, y + s * .32f, x + s * .32f, y + s * .68f);
                break;
            case "unlem":
                g.DrawPolygon(pen, new[] { new PointF(x + s / 2, y), new PointF(x + s, y + s), new PointF(x, y + s) });
                g.DrawLine(pen, x + s / 2, y + s * .38f, x + s / 2, y + s * .64f);
                g.FillEllipse(br, x + s / 2 - w / 2, y + s * .74f, w, w);
                break;
            default:
                g.DrawEllipse(pen, d);
                g.DrawLine(pen, x + s * .28f, y + s / 2, x + s * .72f, y + s / 2);
                break;
        }
        g.SmoothingMode = eski;
    }
}

/// <summary>Hover/odak geçişlerini Timer ile yumuşatan küçük yardımcı (sistem animasyonları kapalıysa anında).</summary>
sealed class GecisAnim : IDisposable
{
    readonly System.Windows.Forms.Timer zaman = new() { Interval = 16 };
    readonly Action yenile;
    float t, hedef;
    public float T => t;

    public GecisAnim(Action yenile)
    {
        this.yenile = yenile;
        zaman.Tick += (_, _) =>
        {
            t += Math.Sign(hedef - t) * .2f;
            if (Math.Abs(hedef - t) < .2f) { t = hedef; zaman.Stop(); }
            yenile();
        };
    }

    static bool Animasyonlu { get { try { return SystemInformation.UIEffectsEnabled && !Tema.YuksekKontrastMu; } catch { return false; } } }

    public void Hedef(float h)
    {
        hedef = h;
        if (!Animasyonlu) { t = h; zaman.Stop(); yenile(); return; }
        if (Math.Abs(t - h) > .001f) zaman.Start();
    }

    public void Dispose() => zaman.Dispose();
}

/// <summary>Yuvarlak "hap" rozet: şekil + metin; renk ile birlikte şekil de durumu söyler.</summary>
sealed class RozetEtiket : Control
{
    string metin = "", sekil = "bilgi";
    public Func<Palet, Color> Renk { get; set; } = p => p.Bilgi;
    public string Metin { get => metin; set { metin = value; AccessibleName = value; Invalidate(); UpdateBoyut(); } }
    public string Sekil { get => sekil; set { sekil = value; Invalidate(); } }

    public RozetEtiket()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false; AccessibleRole = AccessibleRole.StaticText; Height = 28; Margin = new Padding(0);
    }

    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateBoyut(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateBoyut(); }

    void UpdateBoyut()
    {
        if (!IsHandleCreated && Parent == null) return;
        var t = TextRenderer.MeasureText(metin, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        Size = new Size(t.Width + Tema.Olcek(this, 46), Math.Max(Tema.Olcek(this, 26), t.Height + Tema.Olcek(this, 8)));
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(metin, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        return new Size(t.Width + Tema.Olcek(this, 46), Math.Max(Tema.Olcek(this, 26), t.Height + Tema.Olcek(this, 8)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics; var renk = Renk(p);
        var zemin = Parent?.BackColor ?? p.Arka;
        g.Clear(zemin); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        var rz = Tema.Karistir(zemin, renk, p.Koyu ? .22 : .16); renk = Tema.RozetMetni(renk, rz);
        using (var path = Tema.Yuvarlak(r, r.Height / 2))
        using (var fb = new SolidBrush(rz)) using (var pen = new Pen(Tema.Karistir(zemin, renk, .55)))
        { g.FillPath(fb, path); g.DrawPath(pen, path); }
        int ik = Tema.Olcek(this, 14);
        DurumSimgesi.Ciz(g, Sekil, new Rectangle(Tema.Olcek(this, 11), (Height - ik) / 2, ik, ik), renk);
        g.SmoothingMode = SmoothingMode.None;
        TextRenderer.DrawText(g, metin, Font, new Rectangle(Tema.Olcek(this, 11) + ik + Tema.Olcek(this, 6), 0, Width - ik - Tema.Olcek(this, 28), Height), renk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Yüzde gösteren halka (çeviri ilerlemesi). Renk + sayı birlikte bilgi verir.</summary>
sealed class HalkaIlerleme : Control
{
    int deger;
    public int Deger { get => deger; set { deger = Math.Clamp(value, 0, 100); AccessibleDescription = $"{deger}%"; Invalidate(); } }

    public HalkaIlerleme()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false; AccessibleRole = AccessibleRole.ProgressBar; Margin = new Padding(0, 0, 12, 0);
        Size = new Size(54, 54);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Arka); g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = Math.Max(4f, Width / 9f);
        var r = new RectangleF(w / 2 + 1, w / 2 + 1, Width - w - 3, Height - w - 3);
        using (var pen = new Pen(Tema.Karistir(p.Yuzey2, p.Kenarlik, .6), w)) g.DrawEllipse(pen, r);
        if (deger > 0)
            using (var pen = new Pen(deger >= 100 ? p.Basari : p.Vurgu, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, r, -90, 360f * deger / 100f - (deger >= 100 ? .01f : 0));
        g.SmoothingMode = SmoothingMode.None;
        using var f = Tema.Yazi(9f, FontStyle.Bold);
        TextRenderer.DrawText(g, deger + "%", f, ClientRectangle, p.Metin, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Başlıktaki uygulama logosu (koddan üretilen simge).</summary>
sealed class LogoKutu : Control
{
    Bitmap? bmp; int px;
    public LogoKutu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        TabStop = false; AccessibleRole = AccessibleRole.Graphic; Margin = new Padding(0, 0, 12, 0);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int s = Tema.Olcek(this, 44); Size = new Size(s, s); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Tema.Palet.Arka);
        if (bmp == null || px != Width) { bmp?.Dispose(); px = Width; bmp = Simge.Logo(Math.Max(16, Width)); }
        e.Graphics.DrawImage(bmp, 0, 0, Width, Height);
    }
    protected override void Dispose(bool disposing) { if (disposing) bmp?.Dispose(); base.Dispose(disposing); }
}

enum ToastTur { Basari, Hata, Bilgi }

/// <summary>Formun içinde kısa süreli bildirim: kapanır (tık/Esc/süre), ekran okuyucuya duyurulur, odak çalmaz.</summary>
sealed class ToastPanel : Control
{
    readonly System.Windows.Forms.Timer sure = new();
    ToastTur tur;
    string metin = "";
    public bool Gorunur => Visible;

    public ToastPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        SetStyle(ControlStyles.Selectable, false);
        Visible = false; TabStop = false; AccessibleRole = AccessibleRole.Alert; Cursor = Cursors.Hand;
        sure.Tick += (_, _) => Gizle();
    }

    protected override void Dispose(bool disposing) { if (disposing) sure.Dispose(); base.Dispose(disposing); }

    public void Goster(string mesaj, ToastTur t)
    {
        metin = mesaj; tur = t;
        var f = Parent; if (f == null) return;
        int w = Math.Min(Tema.Olcek(this, 420), Math.Max(240, f.ClientSize.Width - 40));
        var olcu = TextRenderer.MeasureText(mesaj, Font, new Size(w - Tema.Olcek(this, 84), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        int h = Math.Max(Tema.Olcek(this, 54), olcu.Height + Tema.Olcek(this, 26));
        Size = new Size(w, h);
        Location = new Point(f.ClientSize.Width - w - Tema.Olcek(this, 24), f.ClientSize.Height - h - Tema.Olcek(this, 24));
        Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        AccessibleName = (t == ToastTur.Hata ? Yerel.T("a.toast.error") : t == ToastTur.Basari ? Yerel.T("a.toast.ok") : Yerel.T("a.toast.info")) + ": " + mesaj;
        Visible = true; BringToFront(); Invalidate();
        sure.Stop(); sure.Interval = t == ToastTur.Hata ? 8000 : 4500; sure.Start();
        Erisim.Duyur(this, AccessibleName);
    }

    public void Gizle() { sure.Stop(); Visible = false; }

    protected override void OnClick(EventArgs e) { Gizle(); base.OnClick(e); }

    Color Renk(Palet p) => tur == ToastTur.Hata ? p.Hata : tur == ToastTur.Basari ? p.Basari : p.Bilgi;

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics; var renk = Renk(p);
        g.Clear(Parent?.BackColor ?? p.Arka); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Tema.Yuvarlak(r, Tema.Olcek(this, 8)))
        {
            using var fb = new SolidBrush(Tema.Karistir(p.Yuzey, renk, p.Koyu ? .14 : .08)); using var pen = new Pen(renk, 1.5f);
            g.FillPath(fb, path); g.DrawPath(pen, path);
        }
        int ik = Tema.Olcek(this, 20);
        DurumSimgesi.Ciz(g, tur == ToastTur.Hata ? "hata" : tur == ToastTur.Basari ? "basari" : "bilgi", new Rectangle(Tema.Olcek(this, 14), (Height - ik) / 2, ik, ik), renk);
        g.SmoothingMode = SmoothingMode.None;
        TextRenderer.DrawText(g, metin, Font, new Rectangle(Tema.Olcek(this, 44), 0, Width - Tema.Olcek(this, 84), Height), p.Metin,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "✕", Font, new Rectangle(Width - Tema.Olcek(this, 34), 0, Tema.Olcek(this, 28), Height), p.Soluk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}
