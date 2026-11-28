using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace ModTranslationTool;

enum ButonStil { Ikincil, Birincil }

/// <summary>Düz, yuvarlatılmış köşeli düğme: simge + metin, erişim tuşu (&amp;), yumuşak hover geçişi, belirgin odak halkası.</summary>
sealed class ModernButton : Button
{
    bool basili;
    readonly GecisAnim hover;
    string glif = "", yedek = "";
    Font? simgeFont;
    [DefaultValue(ButonStil.Ikincil)] public ButonStil Stil { get; set; } = ButonStil.Ikincil;
    /// <summary>Segoe Fluent Icons / MDL2 Assets kod noktası (örn. "").</summary>
    [DefaultValue("")] public string Glif { get => glif; set { glif = value; Invalidate(); } }
    /// <summary>Simge yazı tipi yoksa kullanılacak sade Unicode simgesi.</summary>
    [DefaultValue("")] public string YedekGlif { get => yedek; set { yedek = value; Invalidate(); } }

    string Simge => Tema.SimgeYaziVarMi ? glif : yedek;

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; Cursor = Cursors.Hand; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowOnly;
        Margin = new Padding(4); TabStop = true; UseVisualStyleBackColor = false; UseMnemonic = true;
        Font = Tema.Yazi();
        hover = new GecisAnim(() => Invalidate());
    }

    protected override void Dispose(bool disposing) { if (disposing) { hover.Dispose(); simgeFont?.Dispose(); } base.Dispose(disposing); }

    Font SimgeFontu()
    {
        float pt = Font.SizeInPoints * 1.08f;
        if (simgeFont == null || Math.Abs(simgeFont.SizeInPoints - pt) > .01f || simgeFont.Name != Tema.SimgeAdi())
        { simgeFont?.Dispose(); simgeFont = new Font(Tema.SimgeAdi(), pt, FontStyle.Regular, GraphicsUnit.Point); }
        return simgeFont;
    }

    int SimgeGenisligi() => Simge.Length == 0 ? 0 : TextRenderer.MeasureText(Simge, SimgeFontu(), new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Tema.Olcek(this, 8);

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.Default);
        return new Size(t.Width + SimgeGenisligi() + Tema.Olcek(this, 38), Math.Max(Tema.Olcek(this, 34), t.Height + Tema.Olcek(this, 14)));
    }

    protected override void OnMouseEnter(EventArgs e) { hover.Hedef(1); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { basili = false; hover.Hedef(0); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { basili = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { basili = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { basili = false; hover.Hedef(0); Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { basili = true; Invalidate(); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { basili = false; Invalidate(); base.OnKeyUp(e); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Invalidate(); }
    protected override void OnChangeUICues(UICuesEventArgs e) { base.OnChangeUICues(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics; float t = hover.T;
        var pbg = Parent?.BackColor ?? p.Arka;
        g.Clear(pbg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg, fg, border;
        if (Stil == ButonStil.Birincil)
        {
            bg = !Enabled ? Tema.Karistir(p.Vurgu, pbg, .65) : basili ? Tema.Karistir(p.Vurgu, Color.Black, .22) : Tema.Karistir(p.Vurgu, p.VurguHover, t);
            fg = Enabled ? p.VurguMetin : Tema.Karistir(p.VurguMetin, pbg, .35);
            border = bg;
        }
        else
        {
            bg = !Enabled ? Tema.Karistir(p.Yuzey, pbg, .5) : basili ? Tema.Karistir(p.Yuzey2, p.Vurgu, .28) : Tema.Karistir(p.Yuzey, Tema.Karistir(p.Yuzey, p.Vurgu, .12), t);
            fg = Enabled ? p.Metin : Tema.Karistir(p.Soluk, pbg, .35);
            border = !Enabled ? Tema.Karistir(p.Kenarlik, pbg, .4) : basili ? Tema.Karistir(p.Kenarlik, p.Vurgu, .7) : Tema.Karistir(p.Kenarlik, Tema.Karistir(p.Kenarlik, p.Vurgu, .7), t);
        }
        bool odak = Focused && ShowFocusCues;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Tema.Yuvarlak(r, Tema.Olcek(this, 7)))
        using (var fb = new SolidBrush(bg)) using (var pen = new Pen(border))
        {
            g.FillPath(fb, path); g.DrawPath(pen, path);
            if (odak)
            {   // dışta metin renginde 2 px halka, içinde zeminden ayıran ince çizgi: hem açık hem koyu düğmede görünür
                using var dis = new Pen(p.Metin, 2f);
                var rr = Rectangle.Inflate(r, -1, -1);
                using var pd = Tema.Yuvarlak(rr, Tema.Olcek(this, 6));
                g.DrawPath(dis, pd);
                using var ic = new Pen(Tema.Karistir(bg, pbg, .5), 1f);
                using var pi = Tema.Yuvarlak(Rectangle.Inflate(r, -3, -3), Tema.Olcek(this, 4));
                g.DrawPath(ic, pi);
            }
        }
        g.SmoothingMode = SmoothingMode.None;
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding
                    | (ShowKeyboardCues ? 0 : TextFormatFlags.HidePrefix);
        var ts = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), flags);
        int sw = SimgeGenisligi(), toplam = Math.Min(ts.Width + sw, Width - Tema.Olcek(this, 12));
        int x = Math.Max(Tema.Olcek(this, 6), (Width - toplam) / 2);
        if (sw > 0)
            TextRenderer.DrawText(g, Simge, SimgeFontu(), new Rectangle(x, 0, sw, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x + sw, 0, Math.Max(10, toplam - sw), Height), fg, flags);
    }
}

/// <summary>Yüzey rengi + ince kenarlıklı yuvarlatılmış kart; isteğe bağlı hafif gölge ve odak halkası.</summary>
sealed class KartPanel : Panel
{
    public int Yaricap { get; set; } = 8;
    /// <summary>Alt/sağ kenarda ince gölge (yüksek kontrastta kapalı).</summary>
    public bool Golge { get; set; } = true;
    /// <summary>İçindeki bir denetim odaktayken vurgulu kenarlık.</summary>
    public bool Odak { get => odak; set { if (odak != value) { odak = value; Invalidate(); } } }
    bool odak;

    int Sh => Golge && !Tema.YuksekKontrastMu ? Tema.Olcek(this, 3) : 0;

    public KartPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.Palet.Yuzey; Padding = new Padding(12);
    }

    public override Rectangle DisplayRectangle { get { var r = base.DisplayRectangle; r.Width = Math.Max(0, r.Width - Sh); r.Height = Math.Max(0, r.Height - Sh); return r; } }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var s = base.GetPreferredSize(proposedSize);
        return new Size(s.Width + Sh, s.Height + Sh);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics; int sh = Sh;
        var zemin = Parent?.BackColor ?? p.Arka;
        g.Clear(zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int rad = Tema.Olcek(this, Yaricap);
        var r = new Rectangle(0, 0, Width - 1 - sh, Height - 1 - sh);
        if (sh > 0)
            for (int i = sh; i >= 1; i--)
            {
                using var sp = Tema.Yuvarlak(new Rectangle(i, i, Width - 1 - sh, Height - 1 - sh), rad);
                using var sb = new SolidBrush(Tema.Karistir(zemin, Color.Black, (p.Koyu ? .22 : .07) * (sh - i + 1) / sh));
                g.FillPath(sb, sp);
            }
        using var path = Tema.Yuvarlak(r, rad);
        using var fb = new SolidBrush(p.Yuzey); using var pen = new Pen(odak ? p.Vurgu : p.Kenarlik, odak ? 2f : 1f);
        g.FillPath(fb, path); g.DrawPath(pen, path);
    }
}

/// <summary>Küçük özet kartı: renkli sol şerit, durum şekli, başlık ve büyük sayı.</summary>
sealed class OzetKart : Control
{
    string baslik = "", deger = "–", sekil = "";
    public Func<Palet, Color> Renk { get; set; } = p => p.Metin;
    public string Baslik { get => baslik; set { baslik = value; Guncelle(); } }
    public string Deger { get => deger; set { deger = value; Guncelle(); } }
    /// <summary>DurumSimgesi şekil adı/kimliği (boşsa çizilmez).</summary>
    public string Sekil { get => sekil; set { sekil = value; Invalidate(); } }

    void Guncelle() { AccessibleName = baslik + ": " + deger; Invalidate(); }

    public OzetKart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Height = 74; Margin = new Padding(4); TabStop = false; AccessibleRole = AccessibleRole.StaticText;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics; var renk = Renk(p);
        var zemin = Parent?.BackColor ?? p.Arka;
        g.Clear(zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int sh = Tema.YuksekKontrastMu ? 0 : Tema.Olcek(this, 2);
        var r = new Rectangle(0, 0, Width - 1 - sh, Height - 1 - sh);
        int rad = Tema.Olcek(this, 8);
        for (int i = sh; i >= 1; i--)
        {
            using var sp = Tema.Yuvarlak(new Rectangle(i, i, Width - 1 - sh, Height - 1 - sh), rad);
            using var sb = new SolidBrush(Tema.Karistir(zemin, Color.Black, (p.Koyu ? .22 : .06) * (sh - i + 1) / sh));
            g.FillPath(sb, sp);
        }
        using (var path = Tema.Yuvarlak(r, rad))
        {
            using var fb = new SolidBrush(p.Yuzey); using var pen = new Pen(p.Kenarlik);
            g.FillPath(fb, path); g.DrawPath(pen, path);
            g.SetClip(path);
            using var sb = new SolidBrush(renk);
            g.FillRectangle(sb, 0, 0, Tema.Olcek(this, 4), Height);
            g.ResetClip();
        }
        int pad = Tema.Olcek(this, 14), ik = sekil.Length > 0 ? Tema.Olcek(this, 14) : 0, ikBosluk = ik > 0 ? Tema.Olcek(this, 6) : 0;
        using var big = Tema.Yazi(18f, FontStyle.Bold); using var small = Tema.Yazi(9f);
        int satirY = Tema.Olcek(this, 8), satirH = Math.Max(Tema.Olcek(this, 20), small.Height + 2);
        if (ik > 0) DurumSimgesi.Ciz(g, sekil, new Rectangle(pad, satirY + (satirH - ik) / 2, ik, ik), renk);
        g.SmoothingMode = SmoothingMode.None;
        TextRenderer.DrawText(g, Baslik, small, new Rectangle(pad + ik + ikBosluk, satirY, Width - pad - ik - ikBosluk - 6 - sh, satirH), p.Soluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        int degY = satirY + satirH;
        TextRenderer.DrawText(g, Deger, big, new Rectangle(pad, degY, Width - pad - 6 - sh, Height - degY - sh - 2), renk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
}

/// <summary>Temaya uygun ince ilerleme çubuğu (belirsiz modda kayan şerit).</summary>
sealed class TemaProgressBar : Control
{
    int min, max = 100, val;
    readonly System.Windows.Forms.Timer zamanlayici = new() { Interval = 25 };
    int faz;
    bool belirsiz;
    public int Minimum { get => min; set { min = value; Invalidate(); } }
    public int Maximum { get => max; set { max = Math.Max(value, min + 1); Invalidate(); } }
    public int Value { get => val; set { val = Math.Clamp(value, min, max); AccessibleDescription = (int)(100.0 * (val - min) / Math.Max(1, max - min)) + "%"; Invalidate(); } }
    public bool Belirsiz
    {
        get => belirsiz;
        set { belirsiz = value; if (value) zamanlayici.Start(); else zamanlayici.Stop(); Invalidate(); }
    }

    public TemaProgressBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        Height = 8; TabStop = false; AccessibleRole = AccessibleRole.ProgressBar;
        zamanlayici.Tick += (_, _) => { faz = (faz + 12) % 1000; Invalidate(); };
    }

    protected override void Dispose(bool disposing) { if (disposing) zamanlayici.Dispose(); base.Dispose(disposing); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Arka);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        int rad = Math.Max(1, Height / 2);
        using (var path = Tema.Yuvarlak(r, rad)) using (var fb = new SolidBrush(p.Yuzey2)) using (var pen = new Pen(p.Kenarlik))
        { g.FillPath(fb, path); g.DrawPath(pen, path); }
        Rectangle dolu;
        if (belirsiz)
        {
            int w = Width / 4, x = (int)((Width + w) * (faz / 1000.0)) - w;
            dolu = Rectangle.Intersect(new Rectangle(x, 0, w, Height - 1), r);
        }
        else dolu = new Rectangle(0, 0, (int)((Width - 1) * (double)(val - min) / Math.Max(1, max - min)), Height - 1);
        if (dolu.Width > 1)
        {
            using var clip = Tema.Yuvarlak(r, rad);
            g.SetClip(clip);
            using var path2 = Tema.Yuvarlak(dolu, rad); using var fb2 = new SolidBrush(p.Vurgu);
            g.FillPath(fb2, path2);
            g.ResetClip();
        }
    }
}

/// <summary>Kendi onay kutusunu çizen CheckBox (koyu temada da düzgün görünür).</summary>
sealed class TemaCheckBox : CheckBox
{
    public TemaCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; AutoSize = true;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Font);
        return new Size(t.Width + Tema.Olcek(this, 30), Math.Max(Tema.Olcek(this, 24), t.Height + 6));
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int s = Tema.Olcek(this, 18), y = (Height - s) / 2;
        var box = new Rectangle(1, y, s, s);
        using (var path = Tema.Yuvarlak(box, Tema.Olcek(this, 4)))
        {
            using var fb = new SolidBrush(Checked ? p.Vurgu : p.Girdi);
            using var pen = new Pen(Checked ? p.Vurgu : Focused ? p.Vurgu : p.Kenarlik, Focused ? 2f : 1f);
            g.FillPath(fb, path); g.DrawPath(pen, path);
        }
        if (Checked)
        {
            using var pen = new Pen(p.VurguMetin, Math.Max(2f, s / 8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new[] { new PointF(box.X + s * .26f, box.Y + s * .54f), new PointF(box.X + s * .44f, box.Y + s * .72f), new PointF(box.X + s * .76f, box.Y + s * .30f) });
        }
        if (Focused && ShowFocusCues)
        {   // odak halkası: onay kutusunun çevresinde 2 px
            using var fp = new Pen(p.Metin, 2f); using var pf = Tema.Yuvarlak(Rectangle.Inflate(box, 3, 3), Tema.Olcek(this, 6));
            g.DrawPath(fp, pf);
        }
        g.SmoothingMode = SmoothingMode.None;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(s + Tema.Olcek(this, 12), 0, Width - s - 12, Height), Enabled ? p.Metin : p.Soluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

/// <summary>Sahip çizimli ListView: modern başlık, zebra/duruma göre satır rengi, seçili satır vurgusu, şekilli rozet sütunu, boş durum yönlendirmesi.</summary>
sealed class TemaListView : ListView
{
    /// <summary>Rozet olarak çizilecek sütun (-1: yok). Metin Tema.DurumRengi ile renklenir; renk yanında şekil çizilir.</summary>
    public int RozetKolon { get; set; } = -1;
    /// <summary>Satıra özel arka plan jetonu (null: zebra).</summary>
    public Func<ListViewItem, Color?>? SatirRengi { get; set; }
    public Func<string, Color>? RozetRengi { get; set; }
    /// <summary>Pencere genişledikçe uzayan sütun (-1: sonuncu).</summary>
    public int DolguKolon { get; set; } = -1;
    /// <summary>Liste boşken gösterilen yönlendirme (başlık + satırlar). Boş başlık: gösterilmez.</summary>
    public string BosBaslik { get; set; } = "";
    public string[] BosAdimlar { get; set; } = Array.Empty<string>();
    Bitmap? bosLogo;

    public TemaListView()
    {
        OwnerDraw = true; View = View.Details; FullRowSelect = true; HideSelection = false; GridLines = false;
        BorderStyle = BorderStyle.None; DoubleBuffered = true; Dock = DockStyle.Fill;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SatirYuksekligi();
    }

    protected override void Dispose(bool disposing) { if (disposing) bosLogo?.Dispose(); base.Dispose(disposing); }

    /// <summary>Satır yüksekliği için 1 piksel genişliğinde görüntü listesi (yazı ölçeğine göre).</summary>
    public void SatirYuksekligi()
    {
        if (!IsHandleCreated) return;
        var eski = SmallImageList;
        SmallImageList = new ImageList { ImageSize = new Size(1, Math.Max(Tema.Olcek(this, 30), (int)(Font.Height * 1.9))) };
        eski?.Dispose();
    }

    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); SatirYuksekligi(); }

    /// <summary>Yazı ölçeği değişince sütun genişliklerini orantılı değiştirir (dolgu sütunu hariç; o zaten uzar).</summary>
    public void SutunOlcekle(float oran)
    {
        if (Math.Abs(oran - 1f) < .001f) return;
        int k = DolguKolon >= 0 && DolguKolon < Columns.Count ? DolguKolon : Columns.Count - 1;
        for (int i = 0; i < Columns.Count; i++) if (i != k) Columns[i].Width = (int)Math.Round(Columns[i].Width * oran);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F && Items.Count == 0 && BosBaslik.Length > 0 && IsHandleCreated) BosCiz();   // WM_PAINT
    }

    void BosCiz()
    {
        var p = Tema.Palet;
        using var g = CreateGraphics();
        int ust = Math.Max(Tema.Olcek(this, 34), Font.Height + 14) + 4;
        var alan = new Rectangle(0, ust, ClientSize.Width, Math.Max(0, ClientSize.Height - ust));
        if (alan.Height < 60) return;
        using (var b = new SolidBrush(p.Yuzey)) g.FillRectangle(b, alan);
        bool dar = alan.Height < Tema.Olcek(this, 130);
        using var bas = Tema.Yazi(dar ? 11f : 12.5f, FontStyle.Bold); using var norm = Tema.Yazi(dar ? 9.5f : 10f);
        int satirH = norm.Height + Tema.Olcek(this, dar ? 1 : 6);
        int metinH = bas.Height + Tema.Olcek(this, 8) + satirH * BosAdimlar.Length;
        int logo = Math.Min(Tema.Olcek(this, 56), alan.Height - metinH - Tema.Olcek(this, 24));
        if (logo < Tema.Olcek(this, 28)) logo = 0;   // yer dar: yalnızca metin
        int toplam = (logo > 0 ? logo + Tema.Olcek(this, 12) : 0) + metinH;
        int y = alan.Y + Math.Max(dar ? 0 : 4, (alan.Height - toplam) / 2);
        if (logo > 0)
        {
            if (bosLogo == null || bosLogo.Width != logo) { bosLogo?.Dispose(); bosLogo = Simge.Logo(Math.Max(16, logo)); }
            g.DrawImage(bosLogo, (ClientSize.Width - logo) / 2, y, logo, logo);
            y += logo + Tema.Olcek(this, 12);
        }
        TextRenderer.DrawText(g, BosBaslik, bas, new Rectangle(0, y, ClientSize.Width, bas.Height + 4), p.Metin, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        y += bas.Height + Tema.Olcek(this, 8);
        foreach (var s in BosAdimlar)
        {
            TextRenderer.DrawText(g, s, norm, new Rectangle(Tema.Olcek(this, 20), y, ClientSize.Width - Tema.Olcek(this, 40), satirH), p.Soluk, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            y += satirH;
        }
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        using (var b = new SolidBrush(p.Yuzey2)) g.FillRectangle(b, e.Bounds);
        using (var pen = new Pen(p.Kenarlik)) g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                 (e.Header!.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
        var tr = Rectangle.Inflate(e.Bounds, -Tema.Olcek(this, 10), 0);
        using var f = Tema.Yazi(9f, FontStyle.Bold);
        TextRenderer.DrawText(g, e.Header.Text, f, tr, p.Soluk, fl);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e) { /* alt öğeler OnDrawSubItem'de çizilir */ }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        var item = e.Item!;
        var bounds = e.Bounds;
        if (e.ColumnIndex == 0) bounds = new Rectangle(bounds.X, bounds.Y, Columns[0].Width, bounds.Height);
        Color bg = item.Selected ? Tema.SecimZemini(p)
                 : SatirRengi?.Invoke(item) ?? (item.Index % 2 == 1 ? Tema.Karistir(p.Yuzey, p.Yuzey2, .55) : p.Yuzey);
        using (var b = new SolidBrush(bg)) g.FillRectangle(b, bounds);
        using (var pen = new Pen(Tema.Karistir(bg, p.Kenarlik, .45))) g.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
        var text = e.SubItem!.Text;
        int pad = Tema.Olcek(this, 10);
        var tr = Rectangle.Inflate(bounds, -pad, 0);
        var align = Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
        var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | align;
        if (e.ColumnIndex == RozetKolon && text.Length > 0)
        {
            var renk = (RozetRengi ?? (s => Tema.DurumRengi(s, p)))(text);
            var kimlik = Yerel.DurumKimligi(text);
            var ts = TextRenderer.MeasureText(g, text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int ik = Tema.Olcek(this, 13), bosluk = Tema.Olcek(this, 6);
            int w = Math.Min(ts.Width + ik + bosluk + Tema.Olcek(this, 20), bounds.Width - Tema.Olcek(this, 8));
            int h = Math.Min(Math.Max(Tema.Olcek(this, 22), ts.Height + 6), bounds.Height - 4);
            var rr = new Rectangle(bounds.X + Tema.Olcek(this, 6), bounds.Y + (bounds.Height - h) / 2, w, h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rozetZemin = Tema.Karistir(bg, renk, p.Koyu ? .22 : .16);
            renk = Tema.RozetMetni(renk, rozetZemin);
            using (var path = Tema.Yuvarlak(rr, h / 2)) using (var fb = new SolidBrush(rozetZemin))
                g.FillPath(fb, path);
            DurumSimgesi.Ciz(g, kimlik, new Rectangle(rr.X + Tema.Olcek(this, 8), rr.Y + (h - ik) / 2, ik, ik), renk);
            g.SmoothingMode = SmoothingMode.None;
            int tx = rr.X + Tema.Olcek(this, 8) + ik + bosluk;
            TextRenderer.DrawText(g, text, Font, new Rectangle(tx, rr.Y, Math.Max(4, rr.Right - tx - Tema.Olcek(this, 4)), h), renk, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
        else TextRenderer.DrawText(g, text, Font, tr, item.Selected ? p.Metin : item.ForeColor == SystemColors.WindowText || item.ForeColor == Color.Empty ? p.Metin : item.ForeColor, fl);
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); SonSutunuDoldur(); Invalidate(); }
    protected override void OnClientSizeChanged(EventArgs e) { base.OnClientSizeChanged(e); SonSutunuDoldur(); }

    void SonSutunuDoldur()
    {
        if (Columns.Count == 0 || !IsHandleCreated) return;
        int k = DolguKolon >= 0 && DolguKolon < Columns.Count ? DolguKolon : Columns.Count - 1;
        int onceki = 0;
        for (int i = 0; i < Columns.Count; i++) if (i != k) onceki += Columns[i].Width;
        int w = Math.Max(Tema.Olcek(this, 80), ClientSize.Width - onceki);
        if (Columns[k].Width != w) Columns[k].Width = w;
    }

    protected override void OnColumnWidthChanged(ColumnWidthChangedEventArgs e) { base.OnColumnWidthChanged(e); if (e.ColumnIndex != (DolguKolon >= 0 ? DolguKolon : Columns.Count - 1)) SonSutunuDoldur(); }
}

/// <summary>Kapalı durumunu kendi çizen ComboBox (yuvarlak kenarlık, ok işareti); açılır liste temalı çizilir.</summary>
sealed class TemaComboBox : ComboBox
{
    bool hover;
    public TemaComboBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 26; FlatStyle = FlatStyle.Flat; Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var p = Tema.Palet;
        if (e.Index < 0) return;
        bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var b = new SolidBrush(sel ? Tema.Karistir(p.Yuzey, p.Vurgu, .35) : p.Yuzey)) e.Graphics.FillRectangle(b, e.Bounds);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), p.Metin,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Palet; var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Arka);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        var bg = !Enabled ? Tema.Karistir(p.Girdi, p.Arka, .5) : p.Girdi;
        bool odak = Focused || DroppedDown;
        var border = odak ? p.Vurgu : hover ? Tema.Karistir(p.Kenarlik, p.Vurgu, .6) : p.Kenarlik;
        using (var path = Tema.Yuvarlak(r, Tema.Olcek(this, 6))) using (var fb = new SolidBrush(bg)) using (var pen = new Pen(border, odak ? 2f : 1f))
        { g.FillPath(fb, path); g.DrawPath(pen, path); }
        // ok işareti
        int cx = Width - Tema.Olcek(this, 16), cy = Height / 2, s = Tema.Olcek(this, 4);
        using (var pen = new Pen(Enabled ? p.Soluk : p.Kenarlik, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(pen, new[] { new PointF(cx - s, cy - s / 2f), new PointF(cx, cy + s / 2f), new PointF(cx + s, cy - s / 2f) });
        g.SmoothingMode = SmoothingMode.None;
        if (DropDownStyle == ComboBoxStyle.DropDownList)
        {
            var txt = SelectedItem != null ? GetItemText(SelectedItem) : Text;
            TextRenderer.DrawText(g, txt, Font, new Rectangle(Tema.Olcek(this, 10), 0, Width - Tema.Olcek(this, 32), Height), Enabled ? p.Metin : p.Soluk,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }
}
