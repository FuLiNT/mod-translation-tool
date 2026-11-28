using System.Drawing.Drawing2D;

namespace ModTranslationTool;

/// <summary>Hedef denetimin etrafında renkli halka çizer. Pencerenin kendisi halka biçimli bir Region'dır: iç kısım ve dışı fareyi altındaki pencereye geçirir.</summary>
sealed class RehberHalka : Form
{
    const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
    readonly Form sahip;

    public RehberHalka(Form sahip)
    {
        this.sahip = sahip;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; Location = sahip.Location;
        Owner = sahip; TopMost = sahip.TopMost;
        Renk();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW; return cp; } }

    public static Color HalkaRengi(Palet p) => p.Koyu ? Color.FromArgb(251, 191, 36) : Color.FromArgb(217, 119, 6);

    public void Renk() => BackColor = HalkaRengi(Tema.Palet);

    public void Yerlestir(Rectangle hedefEkran)
    {
        int pay = Tema.Olcek(sahip, 5), kalin = Math.Max(2, Tema.Olcek(sahip, 3)), yr = Tema.Olcek(sahip, 9);
        var r = Rectangle.Inflate(hedefEkran, pay + kalin, pay + kalin);
        Bounds = r;
        using var dis = Tema.Yuvarlak(new Rectangle(0, 0, r.Width, r.Height), yr + kalin);
        using var ic = Tema.Yuvarlak(new Rectangle(kalin, kalin, r.Width - 2 * kalin, r.Height - 2 * kalin), yr);
        var reg = new Region(dis);
        reg.Exclude(ic);
        Region = reg;
    }
}

/// <summary>Açıklama balonu: sayaç, başlık, metin, rozetler/çözüm, Geri/İleri/Atla/Kapat.</summary>
sealed class RehberBalon : Form
{
    readonly Form sahip;
    readonly Label lblSayac = new() { AutoSize = true, Tag = "sayac", Margin = new Padding(0, 0, 0, 2) };
    readonly Label lblBaslik = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
    readonly Label lblMetin = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    readonly FlowLayoutPanel akis = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    readonly FlowLayoutPanel rozetAlani = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
    readonly TableLayoutPanel dugmeSatiri = new() { AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 12, 0, 0) };
    readonly FlowLayoutPanel solDugme = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left };
    readonly FlowLayoutPanel sagDugme = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Right };
    readonly ModernButton bGeri = new() { Margin = new Padding(0, 0, 8, 0) };
    readonly ModernButton bIleri = new() { Stil = ButonStil.Birincil, Margin = new Padding(0) };
    readonly ModernButton bAtla = new() { Margin = new Padding(0, 0, 8, 0) };
    readonly ModernButton bKapat = new() { Margin = new Padding(0) };
    int ic;   // iç genişlik (px)

    public event Action? Geri, Ileri, Atla, Kapat;

    public RehberBalon(Form sahip)
    {
        this.sahip = sahip;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None; Location = sahip.Location; KeyPreview = true;
        Owner = sahip; TopMost = sahip.TopMost;
        Font = Tema.Yazi();
        lblBaslik.Font = Tema.Yazi(12.5f, FontStyle.Bold);
        lblSayac.Font = Tema.Yazi(9f, FontStyle.Bold);

        dugmeSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); dugmeSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        solDugme.Controls.AddRange(new Control[] { bAtla, bKapat });
        sagDugme.Controls.AddRange(new Control[] { bGeri, bIleri });
        dugmeSatiri.Controls.Add(solDugme, 0, 0); dugmeSatiri.Controls.Add(sagDugme, 1, 0);
        akis.Controls.AddRange(new Control[] { lblSayac, lblBaslik, lblMetin, rozetAlani, dugmeSatiri });
        Controls.Add(akis);

        bGeri.Click += (_, _) => Geri?.Invoke();
        bIleri.Click += (_, _) => Ileri?.Invoke();
        bAtla.Click += (_, _) => Atla?.Invoke();
        bKapat.Click += (_, _) => Kapat?.Invoke();
        _ = Handle;   // doğru DPI için tutamacı konumlandırdıktan sonra oluştur
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Enter or Keys.Right: Ileri?.Invoke(); return true;
            case Keys.Left or Keys.Back: Geri?.Invoke(); return true;
            case Keys.Escape: Kapat?.Invoke(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    int S(int v) => Tema.Olcek(sahip, v);

    public void Guncelle(RehberAdim adim, int sira, int toplam, IReadOnlyList<RehberRozet> rozetler)
    {
        SuspendLayout();
        ic = S(380);
        akis.Location = new Point(S(18), S(14));
        akis.MinimumSize = new Size(ic, 0); akis.MaximumSize = new Size(ic, 0);
        lblSayac.Text = Yerel.T("g.counter", sira + 1, toplam);
        lblBaslik.Text = Yerel.T(adim.BaslikAnahtari);
        lblMetin.Text = Yerel.T(adim.MetinAnahtari);
        foreach (var l in new[] { lblBaslik, lblMetin }) l.MaximumSize = new Size(ic, 0);
        bGeri.Text = Yerel.T("g.btn.back"); bAtla.Text = Yerel.T("g.btn.skip"); bKapat.Text = Yerel.T("g.btn.close");
        bIleri.Text = Yerel.T(sira == toplam - 1 ? "g.btn.finish" : "g.btn.next");
        bGeri.Enabled = sira > 0;
        bAtla.Visible = sira < toplam - 1;
        dugmeSatiri.MinimumSize = new Size(ic, 0);
        Rozetler(rozetler);
        ResumeLayout(true);
        Boyutla();
        Boya();
        ActiveControl = bIleri;
    }

    /// <summary>Yalnızca rozet alanını yeniler (arka plan denetimi bitince).</summary>
    public void Rozetler(IReadOnlyList<RehberRozet> rozetler)
    {
        SuspendLayout();
        foreach (Control c in rozetAlani.Controls.Cast<Control>().ToList()) { rozetAlani.Controls.Remove(c); c.Dispose(); }
        rozetAlani.Visible = rozetler.Count > 0;
        foreach (var r in rozetler)
        {
            var etiket = r.Durum switch { RozetDurum.Tamam => "ok", RozetDurum.Uyari => "uyari", RozetDurum.Hata => "hata", _ => "bekle" };
            var simge = r.Durum switch { RozetDurum.Tamam => "✔", RozetDurum.Uyari => "⚠", RozetDurum.Hata => "✖", _ => "…" };
            rozetAlani.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(ic, 0), Tag = etiket, Text = simge + "  " + r.Metin, Margin = new Padding(0, S(5), 0, 0), Font = Tema.Yazi(9.5f, r.Durum == RozetDurum.Uyari && r.Cozum == null ? FontStyle.Regular : FontStyle.Bold) });
            if (r.Cozum != null)
                rozetAlani.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(ic, 0), Tag = "soluk", Text = r.Cozum, Margin = new Padding(S(22), S(1), 0, 0) });
            if (r.Komut != null) rozetAlani.Controls.Add(KomutSatiri(r.Komut));
        }
        ResumeLayout(true);
        Boyutla();
        Boya();
    }

    Control KomutSatiri(string komut)
    {
        var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(S(22), S(4), 0, 0) };
        var kopya = new ModernButton { Text = Yerel.T("g.copy"), Margin = new Padding(0) };
        int kw = kopya.GetPreferredSize(Size.Empty).Width + Math.Max(S(4), 6);
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ic - S(22) - S(12) - kw)); t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var kutu = new TextBox { ReadOnly = true, Text = komut, Font = Tema.Mono(9.5f), BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill, Margin = new Padding(0, S(3), S(6), S(3)) };
        kopya.Click += (_, _) =>
        {
            try { Clipboard.SetText(komut); kopya.Text = Yerel.T("g.copied"); } catch { }
        };
        t.Controls.Add(kutu, 0, 0); t.Controls.Add(kopya, 1, 0);
        return t;
    }

    void Boyutla()
    {
        var tercih = akis.GetPreferredSize(new Size(ic, 0));
        ClientSize = new Size(ic + S(36), tercih.Height + S(28));
        using var yol = Tema.Yuvarlak(new Rectangle(0, 0, Width, Height), S(8));
        Region = new Region(yol);
        Invalidate();
    }

    public void Boya()
    {
        var p = Tema.Palet;
        BackColor = p.Yuzey; ForeColor = p.Metin;
        void Yap(Control c)
        {
            switch (c)
            {
                case ModernButton: return;
                case TextBox t: t.BackColor = p.Girdi; t.ForeColor = p.Metin; break;
                case Label l:
                    l.BackColor = p.Yuzey;
                    l.ForeColor = (l.Tag as string) switch
                    {
                        "sayac" => HalkaVurgu(p), "soluk" or "bekle" => p.Soluk, "ok" => p.Basari, "uyari" => p.Uyari, "hata" => p.Hata, _ => p.Metin
                    };
                    break;
                default: c.BackColor = p.Yuzey; c.ForeColor = p.Metin; break;
            }
            foreach (Control ch in c.Controls) Yap(ch);
        }
        foreach (Control c in Controls) Yap(c);
        Tema.BaslikCubugu(Handle);
        Invalidate(true);
    }

    static Color HalkaVurgu(Palet p) => RehberHalka.HalkaRengi(p);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        int kalin = Math.Max(2, S(2));
        using var yol = Tema.Yuvarlak(new Rectangle(kalin / 2, kalin / 2, Width - kalin, Height - kalin), S(8));
        using var kalem = new Pen(HalkaVurgu(Tema.Palet), kalin);
        g.DrawPath(kalem, yol);
    }
}

/// <summary>Turu yöneten oturum: halka + balon, adım gezintisi, konum/dil/tema güncellemesi, arka plan ön koşul denetimi.</summary>
sealed class RehberOturumu
{
    readonly Form ana;
    readonly Func<string, Rectangle?> hedef;
    readonly Func<(string mods, string katalog, string model)> girdi;
    readonly Func<RehberAdim, List<RehberRozet>?>? rozetSaglayici;   // yalnızca ekran görüntüsü / test için
    RehberHalka? halka; RehberBalon? balon;
    OllamaDurum? ollama;
    int idx, sira;
    public bool Aktif { get; private set; }
    public event Action<bool>? Kapandi;   // true = Bitir ile tamamlandı

    public RehberOturumu(Form ana, Func<string, Rectangle?> hedef, Func<(string, string, string)> girdi, Func<RehberAdim, List<RehberRozet>?>? rozetSaglayici = null)
    {
        this.ana = ana; this.hedef = hedef; this.girdi = girdi; this.rozetSaglayici = rozetSaglayici;
    }

    public int Adim => idx;

    public void Baslat(int ilk = 0)
    {
        if (Aktif) { Goster(ilk); return; }
        Aktif = true;
        halka = new RehberHalka(ana); balon = new RehberBalon(ana);
        balon.Ileri += Ileri; balon.Geri += GeriGit; balon.Atla += () => Goster(Rehber.Adimlar.Count - 1); balon.Kapat += () => Kapat(false);
        ana.LocationChanged += Konumla; ana.SizeChanged += Konumla;
        ana.FormClosing += AnaKapaniyor;
        Tema.Degisti += Yenile;
        if (rozetSaglayici == null) OllamaYenidenDenetle(); else ollama = new OllamaDurum(true, true, false, RehberDenetim.VarsayilanModel);
        Goster(ilk);
    }

    void AnaKapaniyor(object? s, FormClosingEventArgs e) => Kapat(false);

    void Ileri() { if (idx >= Rehber.Adimlar.Count - 1) Kapat(true); else Goster(idx + 1); }
    void GeriGit() { if (idx > 0) Goster(idx - 1); }

    public void Kapat(bool bitti)
    {
        if (!Aktif) return;
        Aktif = false;
        ana.LocationChanged -= Konumla; ana.SizeChanged -= Konumla;
        ana.FormClosing -= AnaKapaniyor;
        Tema.Degisti -= Yenile;
        sira++;
        halka?.Dispose(); balon?.Dispose(); halka = null; balon = null;
        Kapandi?.Invoke(bitti);
        if (!ana.IsDisposed) ana.Activate();
    }

    /// <summary>Ollama durumunu arka planda yeniden denetler (yalnızca localhost:11434'e kısa GET).</summary>
    public void OllamaYenidenDenetle()
    {
        ollama = null;
        var (_, _, model) = girdi();
        Task.Run(() => RehberDenetim.OllamaDenetleAsync(model)).ContinueWith(t =>
        {
            if (ana.IsDisposed || !ana.IsHandleCreated) return;
            ana.BeginInvoke(() =>
            {
                ollama = t.Status == TaskStatus.RanToCompletion ? t.Result : new OllamaDurum(false, false, false, model);
                if (Aktif && Rehber.Adimlar[idx].Kosul == RehberKosul.Ollama) Goster(idx);
            });
        });
    }

    public Task<OllamaDurum> OllamaDurumuAsync() => RehberDenetim.OllamaDenetleAsync(girdi().model);

    void Goster(int i)
    {
        if (balon == null) return;
        idx = Math.Max(0, Math.Min(i, Rehber.Adimlar.Count - 1));
        var adim = Rehber.Adimlar[idx];
        var g = girdi();
        int bu = ++sira;
        var hazir = rozetSaglayici?.Invoke(adim);
        balon.Guncelle(adim, idx, Rehber.Adimlar.Count, hazir ?? (adim.Kosul == RehberKosul.Ollama ? RehberDenetim.OllamaRozetleri(ollama, g.model).Append(new RehberRozet(RozetDurum.Uyari, Yerel.T("g.b.gpu"))).ToList() : new List<RehberRozet>()));
        if (hazir == null && adim.Kosul is RehberKosul.ModsKlasoru or RehberKosul.KatalogYazilabilir)
        {
            var o = ollama; var kosul = adim.Kosul;
            Task.Run(() => RehberDenetim.Rozetler(kosul, g.mods, g.katalog, o, g.model)).ContinueWith(t =>
            {
                if (ana.IsDisposed || !ana.IsHandleCreated || t.Status != TaskStatus.RanToCompletion) return;
                ana.BeginInvoke(() => { if (Aktif && bu == sira && balon != null) { balon.Rozetler(t.Result); Konumla(); } });
            });
        }
        if (!balon.Visible) { halka?.Show(ana); balon.Show(ana); }
        Konumla();
    }

    void Konumla(object? s = null, EventArgs? e = null)
    {
        if (!Aktif || balon == null || halka == null) return;
        if (ana.WindowState == FormWindowState.Minimized) return;
        var adim = Rehber.Adimlar[idx];
        var h = adim.Hedef != null ? hedef(adim.Hedef) : null;
        var sinir = Rectangle.Intersect(ana.Bounds, Screen.FromControl(ana).WorkingArea);
        sinir.Inflate(-Tema.Olcek(ana, 8), -Tema.Olcek(ana, 8));
        if (h is { } r) { halka.Yerlestir(r); if (!halka.Visible) halka.Show(ana); } else halka.Hide();
        balon.Location = Rehber.BalonKonumu(h, balon.Size, sinir, Tema.Olcek(ana, 18));
        balon.BringToFront();
    }

    /// <summary>Dil veya tema değişince metin, renk ve konumu yeniler.</summary>
    public void Yenile()
    {
        if (!Aktif || balon == null || halka == null) return;
        halka.Renk();
        Goster(idx);
    }
}

/// <summary>Açılışta rehber önerisi: Rehberi başlat / Şimdi değil / Bir daha gösterme.</summary>
sealed class RehberOneriForm : TemaForm
{
    public RehberSecim Secim { get; private set; } = RehberSecim.SimdiDegil;

    public RehberOneriForm()
    {
        Text = Yerel.T("g.offer.title");
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        var kok = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Padding = new Padding(20, 18, 20, 16) };
        kok.Controls.Add(new Label { Text = Yerel.T("g.offer.title"), AutoSize = true, Font = Tema.Yazi(13f, FontStyle.Bold), Margin = new Padding(0, 0, 0, 6) });
        kok.Controls.Add(new Label { Text = Yerel.T("g.offer.text"), AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(0, 0, 0, 16) });
        var d = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), FlowDirection = FlowDirection.LeftToRight };
        ModernButton B(string anahtar, RehberSecim s, bool birincil)
        {
            var b = new ModernButton { Text = Yerel.T(anahtar), Margin = new Padding(0, 0, 8, 0), Stil = birincil ? ButonStil.Birincil : ButonStil.Ikincil };
            b.Click += (_, _) => { Secim = s; DialogResult = DialogResult.OK; Close(); };
            return b;
        }
        var bas = B("g.offer.start", RehberSecim.Baslat, true);
        d.Controls.AddRange(new Control[] { bas, B("g.offer.later", RehberSecim.SimdiDegil, false), B("g.offer.never", RehberSecim.BirDahaGosterme, false) });
        kok.Controls.Add(d);
        Controls.Add(kok);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AcceptButton = bas;
        CancelButton = null;
    }
}

/// <summary>Adım listesi: bir adım seçip rehberi oradan başlatır (atlamak için).</summary>
sealed class RehberListeForm : TemaForm
{
    readonly TemaListView lv = new() { View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.None, MultiSelect = false, Dock = DockStyle.Fill };
    public int Secilen { get; private set; } = -1;

    public RehberListeForm()
    {
        Text = Yerel.T("g.steps.title");
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(460, 420);
        lv.Columns.Add("", 420);
        for (int i = 0; i < Rehber.Adimlar.Count; i++)
            lv.Items.Add(new ListViewItem($"{i + 1}.  {Yerel.T(Rehber.Adimlar[i].BaslikAnahtari)}"));
        lv.Items[0].Selected = true;
        void Git() { if (lv.SelectedIndices.Count > 0) { Secilen = lv.SelectedIndices[0]; DialogResult = DialogResult.OK; Close(); } }
        lv.DoubleClick += (_, _) => Git();
        var git = new ModernButton { Text = Yerel.T("g.steps.go"), Stil = ButonStil.Birincil, Margin = new Padding(0, 0, 8, 0) };
        git.Click += (_, _) => Git();
        var kapat = new ModernButton { Text = Yerel.T("g.steps.close"), Margin = new Padding(0) };
        kapat.Click += (_, _) => Close();
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 10, 12, 12) };
        alt.Controls.Add(kapat); alt.Controls.Add(git);
        var kart = new KartPanel { Dock = DockStyle.Fill, Padding = new Padding(1), Yaricap = 0, Margin = new Padding(0) };
        kart.Controls.Add(lv);
        var kapsa = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 12, 12, 0) };
        kapsa.Controls.Add(kart);
        Controls.Add(kapsa); Controls.Add(alt);
        AcceptButton = git;
    }
}
