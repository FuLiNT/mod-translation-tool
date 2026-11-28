using System.Text;
using System.Text.Json;

namespace ModTranslationTool;

public sealed class Ayar
{
    public string ModsDir { get; set; } = "";
    public string Katalog { get; set; } = AppContext.BaseDirectory;
    public string Mc { get; set; } = "1.20.1";
    public string Dil { get; set; } = "tr_tr";
    public string ArayuzDili { get; set; } = "";           // "" = henüz seçilmedi (Windows diline göre belirlenir) | en | tr | ...
    public string OtoMotor { get; set; } = "ollama";
    public string OtoUrl { get; set; } = "";
    public string OtoModel { get; set; } = "";
    public int OtoParti { get; set; } = 40;
    public string OtoAnahtarSifreli { get; set; } = "";   // yalnızca DPAPI (CurrentUser) ile şifreli; düz metin saklanmaz
    public string TemaMod { get; set; } = "sistem";        // sistem | acik | koyu
    public int YaziYuzde { get; set; } = 100;               // arayüz/yazı ölçeği: 100 | 125 | 150

    /// <summary>Ölçeği desteklenen değerlere oturtur (bozuk ayar dosyasına karşı).</summary>
    public void OlcekDuzelt() => YaziYuzde = Tema.OlcekNormalles(YaziYuzde);

    public bool RehberGizle { get; set; }                   // "Bir daha gösterme" seçildi / rehber tamamlandı
    public int RehberTeklifSayisi { get; set; }             // rehber kaç kez önerildi

    static string VarsayilanYol => AppYollari.Dosya("ayar.json");

    /// <summary>Açılışta rehber önerilmeli mi? Gizlenmediyse ve en çok <see cref="Rehber.EnCokTeklif"/> kez önerildiyse.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RehberOnerilmeli => !RehberGizle && RehberTeklifSayisi < Rehber.EnCokTeklif;

    /// <summary>Öneri kutusunun sonucunu ayara işler (kaydetmez).</summary>
    public void RehberSecimi(RehberSecim s)
    {
        RehberTeklifSayisi++;
        if (s != RehberSecim.SimdiDegil) RehberGizle = true;
    }

    public static Ayar Yukle(string? yol = null)
    {
        try { var a = JsonSerializer.Deserialize<Ayar>(File.ReadAllText(yol ?? VarsayilanYol)) ?? new Ayar(); a.OlcekDuzelt(); return a; }
        catch { return new Ayar(); }
    }

    public void Kaydet(string? yol = null)
    {
        try
        {
            yol ??= VarsayilanYol;
            Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
            File.WriteAllText(yol, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}

/// <summary>Ana penceredeki klavye kısayolları (çakışma testi ve yardım penceresi bu tablodan beslenir).</summary>
public static class Kisayollar
{
    public static readonly (Keys Tus, string Kimlik, string Gosterim)[] Liste =
    {
        (Keys.Control | Keys.D1, "scan", "Ctrl+1"), (Keys.F5, "scan", "F5"), (Keys.Control | Keys.D2, "auto", "Ctrl+2"),
        (Keys.Control | Keys.D3, "audit", "Ctrl+3"), (Keys.Control | Keys.D4, "install", "Ctrl+4"),
        (Keys.F1, "help", "F1"), (Keys.Control | Keys.L, "log", "Ctrl+L"), (Keys.Control | Keys.T, "theme", "Ctrl+T"),
        (Keys.Control | Keys.Oemplus, "zoomin", "Ctrl+Plus"), (Keys.Control | Keys.Add, "zoomin", "Ctrl+Num+"),
        (Keys.Control | Keys.OemMinus, "zoomout", "Ctrl+Minus"), (Keys.Control | Keys.Subtract, "zoomout", "Ctrl+Num-"),
        (Keys.Control | Keys.D0, "zoomreset", "Ctrl+0"), (Keys.Control | Keys.O, "mods", "Ctrl+O"),
        (Keys.Control | Keys.Shift | Keys.O, "cat", "Ctrl+Shift+O"), (Keys.Escape, "close", "Esc"),
    };

    /// <summary>Aynı tuş birden fazla eyleme bağlanmış mı? (test)</summary>
    public static IEnumerable<Keys> Cakisanlar() => Liste.GroupBy(x => x.Tus).Where(g => g.Count() > 1).Select(g => g.Key);

    /// <summary>Yardım penceresi metni: tek satırda eylem başına tüm tuşlar.</summary>
    public static string Metin() => string.Join("\r\n",
        Liste.GroupBy(x => x.Kimlik).Select(g => $"{string.Join(" / ", g.Select(x => x.Gosterim)),-24}{Yerel.T("k." + g.Key)}")) + "\r\n\r\n" + Yerel.T("k.alt");
}

sealed class MainForm : TemaForm
{
    static string T(string k, params object[] a) => Yerel.T(k, a);

    readonly TextBox txtMods = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 5, 0, 5) };
    readonly TextBox txtKatalog = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 5, 0, 5) };
    readonly ComboBox cmbMc = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 110, Margin = new Padding(0, 4, 16, 4) };
    readonly ModernButton btnTara = new() { Stil = ButonStil.Birincil, Margin = new Padding(0, 0, 0, 0) };
    readonly Button btnPaket = new() { Enabled = false };
    readonly Button btnEksik = new() { Enabled = false };
    readonly Button btnIce = new() { Enabled = false };
    readonly ModernButton btnKur = new() { Stil = ButonStil.Birincil, Enabled = false, Margin = new Padding(0) };
    readonly ModernButton btnDenetle = new() { Stil = ButonStil.Birincil, Enabled = false, Margin = new Padding(0) };
    readonly Button btnKatalog = new();
    readonly ToolStripMenuItem mnuPaylasim = new();
    readonly Button btnHazirlik = new();
    readonly ModernButton btnOtomatik = new() { Stil = ButonStil.Birincil, Margin = new Padding(0) };
    readonly TemaComboBox cmbDil = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330, Margin = new Padding(0, 4, 16, 4) };
    readonly TemaComboBox cmbArayuz = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Margin = new Padding(0, 0, 12, 0) };
    readonly Button btnCeviri = new() { Enabled = false };
    readonly Button btnOnizleme = new() { Enabled = false };
    readonly Button btnGorev = new() { Enabled = false };
    readonly Button btnKaldir = new() { Enabled = false };
    readonly TemaComboBox cmbInst = new() { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 4, 0, 4) };
    readonly TemaCheckBox chkLang = new() { Checked = true, Anchor = AnchorStyles.Left, AutoSize = true };
    List<PrismInstance> instances = new();
    readonly TemaListView lv = new() { RozetKolon = 2, DolguKolon = 1 };
    readonly Label lblOzet = new() { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Tag = "soluk", Height = 26 };
    readonly TextBox txtLog = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle };
    readonly TemaProgressBar bar = new() { Dock = DockStyle.Top, Height = 6, Margin = new Padding(0, 0, 0, 14) };
    readonly OzetKart kHazir = new() { Renk = p => p.Basari };
    readonly OzetKart kKismi = new() { Renk = p => p.Uyari };
    readonly OzetKart kYeni = new() { Renk = p => p.Hata };
    readonly OzetKart kJar = new() { Renk = p => p.Bilgi };
    readonly OzetKart kEksik = new() { Renk = p => p.Vurgu };
    readonly ModernButton btnDiger = new() { Margin = new Padding(0) };
    readonly ModernButton btnTema = new() { Margin = new Padding(0) };
    readonly ModernButton btnYardim = new() { Margin = new Padding(0) };
    readonly ContextMenuStrip yardimMenu = Tema.Menu();
    RehberOturumu? rehber;
    readonly ModernButton btnGunluk = new() { Margin = new Padding(0) };
    readonly ModernButton bMods = new() { Margin = new Padding(10, 2, 0, 2) };
    readonly ModernButton bKat = new() { Margin = new Padding(10, 2, 0, 2) };
    readonly Label lblBaslik = new() { AutoSize = true, Font = Tema.Yazi(17f, FontStyle.Bold), Margin = new Padding(0) };
    readonly Label lblAlt = new() { AutoSize = true, Tag = "soluk", Margin = new Padding(1, 2, 0, 0) };
    readonly Label lblInst = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 18, 0) };
    readonly Label lblModsEt = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 18, 0) };
    readonly Label lblKatEt = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 18, 0) };
    readonly Label lblSurumDilEt = new() { UseMnemonic = false, AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 18, 0) };
    readonly Label lblMc = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 8, 0) };
    readonly Label lblDil = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 8, 0) };
    readonly RozetEtiket rozetKatman = new() { Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 0) };
    readonly LogoKutu logo = new() { Anchor = AnchorStyles.Left };
    readonly HalkaIlerleme halka = new() { Anchor = AnchorStyles.Left };
    readonly ToastPanel toast = new();
    readonly ToolTip ipucu = new() { AutoPopDelay = 9000, InitialDelay = 500, ReshowDelay = 200 };
    readonly ModernButton btnOlcek = new() { Margin = new Padding(8, 0, 0, 0) };
    KartPanel listeKartRef = null!;
    readonly Label lblArayuz = new() { AutoSize = true, Anchor = AnchorStyles.Left, Tag = "soluk", Margin = new Padding(0, 0, 8, 0) };
    readonly Label lblGunluk = new() { AutoSize = true, Anchor = AnchorStyles.Left, Font = Tema.Yazi(10.5f, FontStyle.Bold) };
    readonly Panel logAlani = new() { Dock = DockStyle.Fill };
    readonly ContextMenuStrip menu = Tema.Menu();
    readonly bool demo;
    bool logAcik = true, yukleniyor;
    TableLayoutPanel gunlukBasPanel = null!;

    List<MatchResult> results = new();
    readonly Ayar ayar;

    public MainForm() : this(false) { }

    public MainForm(bool demo)
    {
        this.demo = demo;
        ayar = demo ? new Ayar { ModsDir = @"C:\Games\Pack\minecraft\mods", Katalog = @"C:\Catalog", Mc = "1.21.1", YaziYuzde = Tema.YaziYuzde } : Ayar.Yukle();
        if (!demo)
        {
            Tema.Ayarla(ayar.TemaMod);
            Yerel.Kod = Yerel.Baslangic(ayar.ArayuzDili);   // ilk açılış: kayıtlı seçim yoksa her zaman en
        }
        var calisma = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        float os = Tema.YaziOlcegi;
        ClientSize = new Size(Math.Min((int)(1180 * Math.Min(os, 1.25f)), calisma.Width - 40), Math.Min((int)(860 * Math.Min(os, 1.25f)), calisma.Height - 80));
        MinimumSize = new Size(Math.Min((int)(960 * Math.Min(os, 1.25f)), calisma.Width - 20), Math.Min((int)(700 * Math.Min(os, 1.25f)), calisma.Height - 40));
        AutoScroll = true; AutoScrollMinSize = new Size((int)(940 * os), (int)(740 * os));   // büyük ölçekte içerik kesilmez, kaydırılır
        StartPosition = FormStartPosition.CenterScreen;

        if (Diller.Bul(ayar.Dil) != null) Dil.Code = ayar.Dil;
        txtMods.Text = ayar.ModsDir; txtKatalog.Text = ayar.Katalog;
        cmbMc.Items.AddRange(PackFormats.Versions); cmbMc.Text = ayar.Mc;
        txtLog.Font = Tema.Mono(9.5f);

        // ---------- başlık ----------
        var ust = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 14) };
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var basliklar = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill, Margin = new Padding(0) };
        basliklar.Controls.Add(lblBaslik);
        basliklar.Controls.Add(lblAlt);
        logo.Anchor = AnchorStyles.Left; logo.Size = new Size(48, 48);
        ust.Controls.Add(logo, 0, 0);
        ust.Controls.Add(basliklar, 1, 0);
        var sag = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right | AnchorStyles.Top, Margin = new Padding(0) };
        lblArayuz.Anchor = AnchorStyles.None; lblArayuz.Margin = new Padding(0, 9, 8, 0);
        cmbArayuz.Margin = new Padding(0, 4, 12, 0);
        btnTema.Margin = new Padding(0, 0, 0, 0);
        btnYardim.Margin = new Padding(8, 0, 0, 0);
        sag.Controls.AddRange(new Control[] { lblArayuz, cmbArayuz, btnTema, btnOlcek, btnYardim });
        ust.Controls.Add(sag, 2, 0);
        YardimMenusuKur();

        // ---------- ayar kartı ----------
        var kart = new KartPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 14) };
        var g = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 5 };
        g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        g.Controls.Add(lblInst, 0, 0); g.Controls.Add(cmbInst, 1, 0); g.SetColumnSpan(cmbInst, 2);
        g.Controls.Add(lblModsEt, 0, 1); g.Controls.Add(txtMods, 1, 1); g.Controls.Add(bMods, 2, 1);
        g.Controls.Add(lblKatEt, 0, 2); g.Controls.Add(txtKatalog, 1, 2); g.Controls.Add(bKat, 2, 2);
        var sd = new TableLayoutPanel { AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0), Anchor = AnchorStyles.Left };
        sd.Controls.Add(lblMc, 0, 0); sd.Controls.Add(cmbMc, 1, 0); sd.Controls.Add(lblDil, 2, 0); sd.Controls.Add(cmbDil, 3, 0); sd.Controls.Add(rozetKatman, 4, 0);
        g.Controls.Add(lblSurumDilEt, 0, 3); g.Controls.Add(sd, 1, 3); g.SetColumnSpan(sd, 2);
        g.Controls.Add(chkLang, 1, 4); g.SetColumnSpan(chkLang, 2);
        kart.Controls.Add(g);

        DilListesiDoldur();
        cmbDil.SelectedIndexChanged += (_, _) =>
        {
            if (yukleniyor || cmbDil.SelectedIndex < 0) return;
            Dil.Code = Diller.Tum[cmbDil.SelectedIndex].Kod;
            DilEtiketleri();
            results = new(); lv.Items.Clear(); lblOzet.Text = ""; KartlariSifirla(); Busy(false);
            Log(T("m.msg.targetchanged", Dil.Info?.EkranAdi ?? Dil.Code, Dil.Code, Dil.StoreFolder));
            if (Dil.Info is { Katman: Katman.Dusuk }) Log(T("m.msg.lowtier"));
        };

        instances = demo ? DemoOrnekler() : Prism.Instances();
        cmbInst.Items.Add(T("m.manual"));
        foreach (var i in instances) cmbInst.Items.Add(i);
        cmbInst.SelectedIndex = 0;
        cmbInst.SelectedIndexChanged += (_, _) =>
        {
            if (cmbInst.SelectedItem is PrismInstance pi)
            {
                txtMods.Text = pi.ModsDir; if (pi.Mc.Length > 0) cmbMc.Text = pi.Mc;
                results = new(); lv.Items.Clear(); lblOzet.Text = ""; KartlariSifirla(); Busy(false);
            }
        };

        // arayüz dili seçimi (English / Türkçe / ileride eklenen sözlükler)
        foreach (var (kod, ad) in Yerel.Diller) cmbArayuz.Items.Add(ad);
        cmbArayuz.SelectedIndex = Math.Max(0, Yerel.Diller.ToList().FindIndex(x => x.kod == Yerel.Kod));
        cmbArayuz.SelectedIndexChanged += (_, _) =>
        {
            if (cmbArayuz.SelectedIndex < 0) return;
            Yerel.Kod = Yerel.Diller[cmbArayuz.SelectedIndex].kod;
            ayar.ArayuzDili = Yerel.Kod;
            if (!demo) ayar.Kaydet();
            MetinleriUygula();
        };

        // ---------- adım şeridi ----------
        var adimlar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
        adimlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); adimlar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var akis = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
        Label Ok() => new() { Text = "›", AutoSize = false, Size = new Size(26, 36), TextAlign = ContentAlignment.MiddleCenter, Font = Tema.Yazi(15f), Tag = "soluk", Margin = new Padding(0) };
        akis.Controls.AddRange(new Control[] { btnTara, Ok(), btnOtomatik, Ok(), btnDenetle, Ok(), btnKur });
        adimlar.Controls.Add(akis, 0, 0);
        btnDiger.Anchor = AnchorStyles.Right;
        adimlar.Controls.Add(btnDiger, 1, 0);

        // ---------- eylem bağlama ----------
        void Bagla(Button b, Action a) { b.Tag = a; b.Click += (_, _) => a(); }
        Bagla(btnOtomatik, async () =>
        {
            if (!Directory.Exists(txtMods.Text) || !Directory.Exists(txtKatalog.Text)) { Log(T("m.msg.choosefolders")); Bildir(T("m.toast.folders"), ToastTur.Hata); return; }
            using (var f = new OtomatikForm(ayar, txtMods.Text, txtKatalog.Text, cmbMc.Text)) f.ShowDialog(this);
            ayar.Kaydet();
            await TaraAsync();
        });
        Bagla(btnHazirlik, () =>
        {
            using var f = new HazirlikForm(new Catalog(txtKatalog.Text), instances);
            f.ShowDialog(this);
        });
        Bagla(btnCeviri, async () => await CeviriAsync());
        Bagla(btnOnizleme, async () => await OnizlemeAsync());
        Bagla(btnGorev, () => Gorev());
        Bagla(btnKaldir, () => Kaldir());
        Bagla(btnKatalog, async () => await KatalogAsync());
        Bagla(btnKur, () => Kur());
        Bagla(btnDenetle, async () => await DenetleAsync());
        Bagla(btnTara, async () => await TaraAsync());
        Bagla(btnPaket, () => Paketle());
        Bagla(btnEksik, () => Eksik());
        Bagla(btnIce, async () => await IceAsync());
        bMods.Click += (_, _) => Pick(txtMods);
        bKat.Click += (_, _) => Pick(txtKatalog);

        // ---------- "Diğer işlemler" menüsü ----------
        void Oge(Button b)
        {
            var it = new ToolStripMenuItem(b.Text) { Tag = b };
            it.Click += (_, _) => ((Action)b.Tag!)();
            menu.Items.Add(it);
        }
        MetinleriUygula();   // düğme metinleri menü öğeleri oluşmadan önce hazır olmalı
        Oge(btnPaket); Oge(btnEksik); Oge(btnIce);
        menu.Items.Add(new ToolStripSeparator());
        Oge(btnCeviri); Oge(btnOnizleme); Oge(btnGorev);
        menu.Items.Add(new ToolStripSeparator());
        Oge(btnKatalog); Oge(btnHazirlik); Oge(btnKaldir);
        menu.Items.Add(new ToolStripSeparator());
        mnuPaylasim.Text = T("m.btn.share");
        mnuPaylasim.Click += async (_, _) =>
        {
            using var pf = new PaylasimForm(txtKatalog.Text, txtMods.Text, cmbMc.Text);
            pf.ShowDialog(this);
            if (pf.Changed && results.Count > 0) await TaraAsync();
        };
        menu.Items.Add(mnuPaylasim);
        btnDiger.Click += (_, _) =>
        {
            foreach (var o in menu.Items.OfType<ToolStripMenuItem>()) { if (o.Tag is Button tb) o.Enabled = tb.Enabled; }
            Tema.MenuUygula(menu);
            menu.Show(btnDiger, new Point(btnDiger.Width, btnDiger.Height + 4), ToolStripDropDownDirection.BelowLeft);
        };

        // ---------- özet kartları ----------
        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0, 0, 0, 14) };
        for (int i = 0; i < 5; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        var kl = new[] { kHazir, kKismi, kYeni, kJar, kEksik };
        for (int i = 0; i < kl.Length; i++) { kl[i].Dock = DockStyle.Fill; kl[i].Margin = new Padding(i == 0 ? 0 : 6, 0, i == kl.Length - 1 ? 0 : 6, 0); kartlar.Controls.Add(kl[i], i, 0); }

        // ---------- liste ----------
        lv.Columns.Add("", 170); lv.Columns.Add("", 290); lv.Columns.Add("", 110);
        lv.Columns.Add("", 70, HorizontalAlignment.Right); lv.Columns.Add("", 70, HorizontalAlignment.Right); lv.Columns.Add("", 70, HorizontalAlignment.Right);
        lv.Columns.Add("", 60, HorizontalAlignment.Right); lv.Columns.Add("", 90, HorizontalAlignment.Right); lv.Columns.Add("", 90, HorizontalAlignment.Right);
        lv.SutunOlcekle(Tema.YaziOlcegi);   // başlangıç ölçeği
        lv.SatirRengi = it =>
        {
            var p = Tema.Palet; var d = Yerel.DurumKimligi(it.SubItems[2].Text);
            return d == "Hazır" ? Tema.Karistir(p.Yuzey, p.Basari, p.Koyu ? .10 : .07)
                 : d == "Kısmi" ? Tema.Karistir(p.Yuzey, p.Uyari, p.Koyu ? .10 : .08)
                 : d == "Yeni" ? Tema.Karistir(p.Yuzey, p.Hata, p.Koyu ? .10 : .06) : null;
        };
        var listeKart = new KartPanel { Dock = DockStyle.Fill, Padding = new Padding(2), Yaricap = 0, Golge = false, Margin = new Padding(0, 0, 0, 6) };
        listeKartRef = listeKart;
        listeKart.Controls.Add(lv);
        lv.GotFocus += (_, _) => listeKart.Odak = true;
        lv.LostFocus += (_, _) => listeKart.Odak = false;
        var ozetSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
        ozetSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ozetSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        halka.Anchor = AnchorStyles.Left;
        ozetSatiri.Controls.Add(halka, 0, 0); ozetSatiri.Controls.Add(lblOzet, 1, 0);
        lblOzet.Height = 54;
        var listeAlani = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        listeAlani.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); listeAlani.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        listeAlani.Controls.Add(listeKart, 0, 0); listeAlani.Controls.Add(ozetSatiri, 0, 1);

        // ---------- günlük ----------
        var gunlukBas = new TableLayoutPanel { Dock = DockStyle.Top, Height = 40, ColumnCount = 2, RowCount = 1 };
        gunlukBasPanel = gunlukBas;
        gunlukBas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); gunlukBas.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        gunlukBas.Controls.Add(lblGunluk, 0, 0);
        btnGunluk.Anchor = AnchorStyles.Right; btnGunluk.Margin = new Padding(0, 3, 0, 3);
        gunlukBas.Controls.Add(btnGunluk, 1, 0);
        logAlani.Controls.Add(txtLog); logAlani.Controls.Add(gunlukBas);
        void LogAyarla() { logAcik = !logAcik; txtLog.Visible = logAcik; GunlukDugmesi(); logAlani.Height = gunlukBas.Height + (logAcik ? Tema.Olcek(this, 130) : 0); }
        btnGunluk.Click += (_, _) => LogAyarla();
        logAlani.Height = gunlukBas.Height + Tema.Olcek(this, 130);
        btnTema.Click += (_, _) => TemaDegistir();
        btnOlcek.Click += (_, _) => OlcekDegistir(Tema.SonrakiOlcek(ayar.YaziYuzde));

        // ---------- ana yerleşim ----------
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(20, 16, 20, 14) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++) root.RowStyles.Add(i == 5 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        root.Controls.Add(ust, 0, 0); root.Controls.Add(kart, 0, 1); root.Controls.Add(adimlar, 0, 2); root.Controls.Add(bar, 0, 3);
        root.Controls.Add(kartlar, 0, 4); root.Controls.Add(listeAlani, 0, 5); root.Controls.Add(logAlani, 0, 6);
        Controls.Add(root);
        Controls.Add(toast); toast.Font = Tema.Yazi(10f);

        bool hcOnceki = Tema.YuksekKontrastMu;
        Microsoft.Win32.UserPreferenceChangedEventHandler sysDeg = (_, _) =>
        {
            bool hc = Tema.YuksekKontrastMu;
            if ((Tema.Mod == Tema.Sistem || hc != hcOnceki) && IsHandleCreated) { hcOnceki = hc; BeginInvoke(() => Tema.Ayarla(Tema.Mod)); }
        };
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += sysDeg;
        FormClosed += (_, _) => Microsoft.Win32.SystemEvents.UserPreferenceChanged -= sysDeg;
        FormClosing += (_, _) =>
        {
            if (demo) return;
            ayar.ModsDir = txtMods.Text; ayar.Katalog = txtKatalog.Text; ayar.Mc = cmbMc.Text; ayar.Dil = Dil.Code; ayar.ArayuzDili = Yerel.Kod; ayar.Kaydet();
        };
        ActiveControl = btnTara;
        GlifleriKur(); TabSirasi();
        MetinleriUygula();
        if (demo) DemoVeri();
        else Shown += (_, _) => BeginInvoke(RehberOner);
    }

    // ---------- erişilebilirlik / cila ----------
    void GlifleriKur()
    {
        // Segoe Fluent Icons / MDL2 kod noktaları; yazı tipi yoksa sade Unicode yedek
        void G(ModernButton b, string glif, string yedek) { b.Glif = glif; b.YedekGlif = yedek; }
        G(btnTara, "", "⟳"); G(btnOtomatik, "", "⚡"); G(btnDenetle, "", "✔"); G(btnKur, "", "↓");
        G(btnDiger, "", "⋯"); G(btnYardim, "", "?"); G(bMods, "", "…"); G(bKat, "", "…");
        G(btnOlcek, "", ""); G(btnGunluk, "", "");
    }

    /// <summary>Mantıklı Tab sırası: ayarlar → adımlar → liste → günlük → üst çubuk (dil/tema/yardım).</summary>
    void TabSirasi()
    {
        int i = 0;
        foreach (var c in new Control[] { cmbInst, txtMods, bMods, txtKatalog, bKat, cmbMc, cmbDil, chkLang, btnTara, btnOtomatik, btnDenetle, btnKur, btnDiger, lv, txtLog, btnGunluk, cmbArayuz, btnTema, btnOlcek, btnYardim })
        { c.TabIndex = i++; c.TabStop = c is not Label; }
        txtLog.TabStop = true; kHazir.TabStop = kKismi.TabStop = kYeni.TabStop = kJar.TabStop = kEksik.TabStop = false;
        foreach (Control c in Controls) if (c is TableLayoutPanel root && root.Controls.Count > 0) root.Controls[0].TabIndex = 99;   // üst çubuk (dil/tema/yardım) en sona
    }

    /// <summary>Tüm ana denetimlere ad/açıklama/rol ve düğmelere ipucu verir (dil değişince yenilenir).</summary>
    void ErisimYenile()
    {
        void A(Control c, string adKey, string? ipKey = null, AccessibleRole? rol = null)
        {
            var ad = T(adKey);
            Erisim.Ata(c, ad, ipKey != null ? T(ipKey) : ad, rol ?? (c is Button ? AccessibleRole.PushButton : null));
            ipucu.SetToolTip(c, ipKey != null ? T(ipKey) : ad);
        }
        void B(ModernButton b, string ipKey) { Erisim.Ata(b, b.Text, T(ipKey), AccessibleRole.PushButton); ipucu.SetToolTip(b, T(ipKey)); }
        B(btnTara, "t.scan"); B(btnOtomatik, "t.auto"); B(btnDenetle, "t.audit"); B(btnKur, "t.install"); B(btnDiger, "t.more"); B(btnYardim, "t.help");
        A(btnTema, "a.theme", "t.theme"); btnTema.AccessibleName = T("a.theme") + ": " + Tema.Etiket(ayar.TemaMod);
        A(btnOlcek, "a.scale", "t.scale"); btnOlcek.AccessibleName = T("a.scale") + ": " + ayar.YaziYuzde + "%";
        A(bMods, "a.browse.mods", "t.browse.mods", AccessibleRole.PushButton); A(bKat, "a.browse.cat", "t.browse.cat", AccessibleRole.PushButton);
        A(btnGunluk, "a.log", "t.log", AccessibleRole.PushButton); btnGunluk.AccessibleName = btnGunluk.Text;
        A(txtMods, "a.mods", "t.browse.mods"); A(txtKatalog, "a.cat", "t.browse.cat"); A(cmbMc, "a.mc"); A(cmbDil, "a.dil"); A(cmbInst, "a.inst");
        A(cmbArayuz, "a.uilang"); A(lv, "a.list"); A(txtLog, "a.log", null, AccessibleRole.Text); A(chkLang, "a.lang");
        A(bar, "a.bar", null, AccessibleRole.ProgressBar); A(halka, "a.ring", null, AccessibleRole.ProgressBar);
        A(rozetKatman, "a.tier", "t.tier"); rozetKatman.AccessibleName = T("a.tier") + ": " + rozetKatman.Metin;
        A(logo, "a.logo", null, AccessibleRole.Graphic); logo.AccessibleDescription = "";
        lblOzet.AccessibleName = T("a.summary") + ": " + lblOzet.Text; lblOzet.AccessibleRole = AccessibleRole.StatusBar;
        foreach (var it in menu.Items.OfType<ToolStripMenuItem>()) it.AccessibleName = Erisim.Temiz(it.Text ?? "");
        foreach (var it in yardimMenu.Items.OfType<ToolStripMenuItem>()) it.AccessibleName = Erisim.Temiz(it.Text ?? "");
        btnOlcek.Text = T("m.scale", ayar.YaziYuzde);
    }

    /// <summary>Başarı/hata/bilgi bildirimi: görünür toast + günlük + ekran okuyucu duyurusu.</summary>
    internal void Bildir(string metin, ToastTur tur = ToastTur.Bilgi)
    {
        if (InvokeRequired) { BeginInvoke(() => Bildir(metin, tur)); return; }
        toast.Font = Tema.Yazi(10f);
        toast.Goster(metin, tur);
    }

    /// <summary>Canlı durum alanı: özet etiketini günceller ve ekran okuyucuya bildirir.</summary>
    void Durum(string metin)
    {
        lblOzet.Text = metin;
        Erisim.Duyur(lblOzet, T("a.summary") + ": " + metin);
    }

    void TemaDegistir()
    {
        ayar.TemaMod = Tema.Sonraki(ayar.TemaMod);
        Tema.Ayarla(ayar.TemaMod); TemaEtiket();
        if (!demo) ayar.Kaydet();
        ErisimYenile();
    }

    internal void OlcekDegistir(int yuzde)
    {
        yuzde = Tema.OlcekNormalles(yuzde);
        if (yuzde == ayar.YaziYuzde && yuzde == Tema.YaziYuzde) return;
        ayar.YaziYuzde = yuzde;
        var calisma = Screen.FromControl(this).WorkingArea;
        Tema.OlcekAyarla(yuzde, this, menu, yardimMenu);
        float os = Tema.YaziOlcegi;
        AutoScrollMinSize = new Size((int)(940 * os), (int)(740 * os));
        MinimumSize = new Size(Math.Min((int)(960 * Math.Min(os, 1.25f)), calisma.Width - 20), Math.Min((int)(700 * Math.Min(os, 1.25f)), calisma.Height - 40));
        if (!demo) ayar.Kaydet();
        ErisimYenile(); PerformLayout(); Invalidate(true);
        Bildir(T("m.toast.scale", yuzde), ToastTur.Bilgi);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        string? k = null;
        foreach (var (tus, kimlik, _) in Kisayollar.Liste) if (tus == keyData) { k = kimlik; break; }
        if (k == null) return base.ProcessCmdKey(ref msg, keyData);
        void Tikla(Button b) { if (b.Enabled) b.PerformClick(); }
        switch (k)
        {
            case "scan": Tikla(btnTara); break;
            case "auto": Tikla(btnOtomatik); break;
            case "audit": Tikla(btnDenetle); break;
            case "install": Tikla(btnKur); break;
            case "help": RehberBaslat(0); break;
            case "log": btnGunluk.PerformClick(); break;
            case "theme": btnTema.PerformClick(); break;
            case "zoomin": OlcekDegistir(Tema.OlcekSecenekleri.FirstOrDefault(x => x > ayar.YaziYuzde, ayar.YaziYuzde)); break;
            case "zoomout": OlcekDegistir(Tema.OlcekSecenekleri.LastOrDefault(x => x < ayar.YaziYuzde, ayar.YaziYuzde)); break;
            case "zoomreset": OlcekDegistir(100); break;
            case "mods": bMods.PerformClick(); break;
            case "cat": bKat.PerformClick(); break;
            case "close":
                if (toast.Gorunur) { toast.Gizle(); break; }
                return base.ProcessCmdKey(ref msg, keyData);
        }
        return true;
    }

    void HakkindaGoster() => MessageBox.Show(this, T("m.about.text", Surum), T("g.help.about"), MessageBoxButtons.OK, MessageBoxIcon.Information);

    /// <summary>Uygulama sürümü (csproj Version).</summary>
    public static string Surum => typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    void KisayolGoster() => MessageBox.Show(this, Kisayollar.Metin(), T("k.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);

    // ---------- kullanım rehberi ----------
    void YardimMenusuKur()
    {
        void Oge(string k, Action a) { var it = new ToolStripMenuItem { Tag = k }; it.Click += (_, _) => a(); yardimMenu.Items.Add(it); }
        Oge("g.help.start", () => RehberBaslat(0));
        Oge("g.help.steps", RehberListesi);
        Oge("g.help.keys", KisayolGoster);
        Oge("g.help.ollama", OllamaDurumunuGoster);
        Oge("g.help.about", HakkindaGoster);
        btnYardim.Click += (_, _) =>
        {
            Tema.MenuUygula(yardimMenu);
            yardimMenu.Show(btnYardim, new Point(btnYardim.Width, btnYardim.Height + 4), ToolStripDropDownDirection.BelowLeft);
        };
    }

    Rectangle? Ekran(params Control[] c)
    {
        Rectangle? r = null;
        foreach (var x in c) { if (!x.IsHandleCreated || !x.Visible) continue; var b = x.RectangleToScreen(x.ClientRectangle); r = r == null ? b : Rectangle.Union(r.Value, b); }
        return r;
    }

    Rectangle? RehberHedef(string ad) => ad switch
    {
        "mods" => Ekran(lblInst, cmbInst, lblModsEt, txtMods, bMods),
        "catalog" => Ekran(lblKatEt, txtKatalog, bKat),
        "lang" => Ekran(lblSurumDilEt, cmbMc, cmbDil, rozetKatman),
        "scan" => Ekran(btnTara),
        "list" => ListeHedefi(),
        "auto" => Ekran(btnOtomatik),
        "audit" => Ekran(btnDenetle),
        "install" => Ekran(btnKur),
        "more" => Ekran(btnDiger),
        _ => null
    };

    Rectangle? ListeHedefi()
    {
        var k = Ekran(kHazir, kKismi, kYeni, kJar, kEksik);
        var l = Ekran(lv);
        if (k == null || l == null) return k;
        var lr = l.Value; lr.Height = Math.Min(lr.Height, Tema.Olcek(this, 96));
        return Rectangle.Union(k.Value, lr);
    }

    (string, string, string) RehberGirdisi() =>
        (txtMods.Text, txtKatalog.Text, ayar.OtoMotor == "ollama" && ayar.OtoModel.Length > 0 ? ayar.OtoModel : RehberDenetim.VarsayilanModel);

    RehberOturumu RehberOturum()
    {
        if (rehber != null) return rehber;
        rehber = new RehberOturumu(this, RehberHedef, RehberGirdisi);
        return rehber;
    }

    void RehberBaslat(int ilk)
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        RehberOturum().Baslat(ilk);
    }

    void RehberOner()
    {
        if (!ayar.RehberOnerilmeli) return;
        using var f = new RehberOneriForm();
        f.ShowDialog(this);
        ayar.RehberSecimi(f.Secim);
        ayar.Kaydet();
        if (f.Secim == RehberSecim.Baslat) RehberBaslat(0);
    }

    void RehberListesi()
    {
        using var f = new RehberListeForm();
        if (f.ShowDialog(this) == DialogResult.OK && f.Secilen >= 0) RehberBaslat(f.Secilen);
    }

    async void OllamaDurumunuGoster()
    {
        var (_, _, model) = RehberGirdisi();
        Log(T("g.status.checking"));
        var o = await RehberDenetim.OllamaDenetleAsync(model);
        var satirlar = RehberDenetim.OllamaRozetleri(o, model).Select(r =>
            (r.Durum == RozetDurum.Tamam ? "✔  " : r.Durum == RozetDurum.Hata ? "✖  " : "⚠  ") + r.Metin
            + (r.Cozum != null ? "\r\n     " + r.Cozum : "") + (r.Komut != null ? "\r\n     " + r.Komut : ""));
        var metin = string.Join("\r\n\r\n", satirlar);
        Log(T("g.status.title") + ": " + metin.Replace("\r\n\r\n", " | ").Replace("\r\n     ", " "));
        MessageBox.Show(this, metin, T("g.status.title"));
    }

    /// <summary>Ekran görüntüsü bayrağı için: sahte ön koşul rozetleriyle rehber oturumu.</summary>
    internal RehberOturumu DemoRehber()
    {
        rehber = new RehberOturumu(this, RehberHedef, RehberGirdisi, adim => adim.Kosul switch
        {
            RehberKosul.ModsKlasoru => new() { new RehberRozet(RozetDurum.Tamam, T("g.b.mods.ok")) },
            RehberKosul.KatalogYazilabilir => new() { new RehberRozet(RozetDurum.Tamam, T("g.b.cat.ok")) },
            RehberKosul.Ollama => RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", new OllamaDurum(true, true, false, RehberDenetim.VarsayilanModel)),
            _ => new List<RehberRozet>()
        });
        return rehber;
    }

    /// <summary>Tüm sabit metinleri geçerli arayüz dilinden (Yerel) yeniden yazar; dil değişince de çağrılır.</summary>
    void MetinleriUygula()
    {
        Text = T("m.title.window");
        lblBaslik.Text = T("m.title"); lblAlt.Text = T("m.subtitle");
        lblArayuz.Text = T("m.lbl.uilang");
        lblInst.Text = T("m.lbl.instance"); lblModsEt.Text = T("m.lbl.mods"); lblKatEt.Text = T("m.lbl.catalog");
        lblSurumDilEt.Text = T("m.lbl.verdil"); lblMc.Text = T("m.lbl.mc"); lblDil.Text = T("m.lbl.target");
        bMods.Text = bKat.Text = T("m.btn.browse");
        btnTara.Text = T("m.btn.scan"); btnOtomatik.Text = T("m.btn.auto"); btnDenetle.Text = T("m.btn.audit"); btnKur.Text = T("m.btn.install");
        btnDiger.Text = T("m.btn.more");
        btnPaket.Text = T("m.btn.pack"); btnEksik.Text = T("m.btn.export"); btnIce.Text = T("m.btn.import");
        btnCeviri.Text = T("m.btn.parts"); btnOnizleme.Text = T("m.btn.preview"); btnGorev.Text = T("m.btn.extra");
        mnuPaylasim.Text = T("m.btn.share");
        btnKatalog.Text = T("m.btn.catalog"); btnHazirlik.Text = T("m.btn.readiness"); btnKaldir.Text = T("m.btn.uninstall");
        lblGunluk.Text = T("m.log");
        GunlukDugmesi();
        kHazir.Baslik = Yerel.Durum("Hazır"); kKismi.Baslik = Yerel.Durum("Kısmi"); kYeni.Baslik = Yerel.Durum("Yeni"); kJar.Baslik = Yerel.Durum("Jar'da var");
        kEksik.Baslik = T("m.card.missing");
        kHazir.Sekil = "Hazır"; kKismi.Sekil = "Kısmi"; kYeni.Sekil = "Yeni"; kJar.Sekil = "Jar'da var"; kEksik.Sekil = "uyari";
        lv.BosBaslik = T("m.empty.title"); lv.BosAdimlar = new[] { T("m.empty.1"), T("m.empty.2"), T("m.empty.3") };
        lv.Invalidate();
        foreach (var k in new[] { kHazir, kKismi, kYeni, kJar, kEksik }) k.Invalidate();
        string[] kolon = { "col.ns", "col.jar", "col.status", "col.ready", "col.missing", "col.total", "col.new", "col.changed", "col.removed" };
        for (int i = 0; i < kolon.Length && i < lv.Columns.Count; i++) lv.Columns[i].Text = T(kolon[i]);
        if (cmbInst.Items.Count > 0 && cmbInst.Items[0] is string) cmbInst.Items[0] = T("m.manual");
        foreach (var it in menu.Items.OfType<ToolStripMenuItem>()) if (it.Tag is Button b) it.Text = b.Text;
        btnYardim.Text = T("g.help");
        foreach (var it in yardimMenu.Items.OfType<ToolStripMenuItem>()) it.Text = T((string)it.Tag!);
        DilListesiDoldur();
        TemaEtiket();
        rehber?.Yenile();
        if (results.Count > 0) Doldur(); else if (demo && lv.Items.Count > 0) DemoSatirlariDoldur();
        if (demo && lv.Items.Count > 0) DemoMetinleri();
        ErisimYenile();
    }

    void GunlukDugmesi() => btnGunluk.Text = T(logAcik ? "m.log.hide" : "m.log.show");

    void DilListesiDoldur()
    {
        var secili = Dil.Code;
        yukleniyor = true;
        try
        {
            cmbDil.Items.Clear();
            foreach (var d in Diller.Tum) cmbDil.Items.Add($"{d.EkranAdi} · {d.Kod}");
            cmbDil.SelectedIndex = Math.Max(0, Diller.Tum.ToList().FindIndex(x => x.Kod == secili));
        }
        finally { yukleniyor = false; }
        DilEtiketleri();
    }

    void DilEtiketleri()
    {
        var d = Dil.Info;
        chkLang.Text = T("m.chk.setlang", d?.YerelAd ?? Dil.Code);
        rozetKatman.Visible = d != null;
        if (d != null)
        {
            rozetKatman.Metin = T("m.tier", Diller.KatmanAdi(d.Katman));
            rozetKatman.Renk = d.Katman == Katman.Yuksek ? (p => p.Basari) : d.Katman == Katman.Orta ? (p => p.Uyari) : (p => p.Hata);
            rozetKatman.Sekil = d.Katman == Katman.Yuksek ? "tik" : d.Katman == Katman.Orta ? "yarim" : "unlem";
            rozetKatman.AccessibleName = T("a.tier") + ": " + rozetKatman.Metin;
        }
    }

    void TemaEtiket() => btnTema.Text = (Tema.Palet.Koyu ? "☾  " : "☀  ") + Tema.Etiket(ayar.TemaMod);

    void KartlariSifirla() { foreach (var k in new[] { kHazir, kKismi, kYeni, kJar, kEksik }) k.Deger = "–"; }

    static List<PrismInstance> DemoOrnekler() => new()
    {
        new PrismInstance { Name = "All the Mods 10", Mc = "1.21.1", Loader = "neoforge", GameDir = @"C:\Games\PackA\minecraft" },
        new PrismInstance { Name = "Prominence II", Mc = "1.20.1", Loader = "fabric", GameDir = @"C:\Games\PackB\minecraft" }
    };

    static readonly (string ns, string jar, string d, int h, int e, int t, int y, int dg, int s)[] DemoSatirlar =
    {
        ("create", "create-1.21.1-6.0.4.jar", "Yeni", 0, 2316, 2316, 2316, 0, 0),
        ("mekanism", "Mekanism-1.21.1-10.7.8.jar", "Kısmi", 2100, 640, 2740, 640, 0, 0),
        ("ae2", "appliedenergistics2-19.2.5.jar", "Kısmi", 1480, 212, 1692, 180, 32, 4),
        ("thermal", "thermal_foundation-1.21.1-4.0.5.jar", "Hazır", 806, 0, 806, 0, 0, 0),
        ("farmersdelight", "FarmersDelight-1.21.1-1.2.7.jar", "Hazır", 540, 0, 540, 0, 0, 0),
        ("jei", "jei-1.21.1-neoforge-19.21.0.jar", "Jar'da var", 0, 0, 312, 0, 0, 0),
        ("modernfix", "modernfix-neoforge-5.20.jar", "Gerekmiyor", 0, 0, 18, 0, 0, 0),
        ("immersiveengineering", "ImmersiveEngineering-1.21.1-12.0.jar", "Yeni", 0, 1720, 1720, 1720, 0, 0),
        ("botania", "Botania-1.21.1-452.jar", "Hazır", 1980, 0, 1980, 0, 0, 0),
    };

    void DemoSatirlariDoldur()
    {
        lv.BeginUpdate(); lv.Items.Clear();
        foreach (var s in DemoSatirlar)
            lv.Items.Add(new ListViewItem(new[] { s.ns, s.jar, Yerel.Durum(s.d), s.h.ToString(), s.e.ToString(), s.t.ToString(), s.y.ToString(), s.dg.ToString(), s.s.ToString() }));
        lv.EndUpdate();
        lv.Items[3].Selected = true;
    }

    void DemoMetinleri()
    {
        var ozet = T("summary.scan", 9, 3, 2, 2, 1, 1, "6 906", "4 888");
        lblOzet.Text = ozet; halka.Deger = 59;
        txtLog.Text = T("scan.running") + "\r\n" + T("m.demo.found", 9) + "\r\n" + T("m.msg.scandone", T("summary.scan.short", 9, 3, 2, 2)) + "\r\n" +
                      T("m.msg.packok", "Mod-Translation-tr_tr.zip", 9, 34, Dil.Info?.YerelAd ?? Dil.Code) + "\r\n";
    }

    /// <summary>Ekran görüntüsü: tarama yapılmamış boş durum.</summary>
    internal void DemoBos()
    {
        lv.Items.Clear(); lblOzet.Text = ""; halka.Deger = 0; KartlariSifirla(); txtLog.Clear();
        foreach (var b in new Button[] { btnPaket, btnEksik, btnIce, btnCeviri, btnOnizleme, btnGorev, btnKaldir, btnDenetle, btnKur }) b.Enabled = false;
        lv.Invalidate();
    }

    /// <summary>Ekran görüntüsü: başarı bildirimi açık.</summary>
    internal void DemoToast(ToastTur tur) => Bildir(tur == ToastTur.Hata ? T("m.toast.error") : T("m.toast.scan", T("summary.scan.short", 9, 3, 2, 2)), tur);

    /// <summary>Ekran görüntüsü: Tab ile ilk düğmeye odak halkası.</summary>
    internal void DemoOdak() { btnOtomatik.Focus(); }

    /// <summary>Ekran görüntüsü bayrağı için: gerçek örnek/dosya gerektirmeyen sahte veriyle doldurur.</summary>
    void DemoVeri()
    {
        cmbInst.SelectedIndex = 1;
        txtMods.Text = instances[0].ModsDir; cmbMc.Text = "1.21.1";
        DemoSatirlariDoldur();
        kHazir.Deger = "3"; kKismi.Deger = "2"; kYeni.Deger = "2"; kJar.Deger = "1"; kEksik.Deger = "4 888";
        DemoMetinleri();
        foreach (var b in new Button[] { btnPaket, btnEksik, btnIce, btnCeviri, btnOnizleme, btnGorev, btnKaldir }) b.Enabled = true;
        btnDenetle.Enabled = btnKur.Enabled = true;
    }

    void Log(string s)
    {
        if (InvokeRequired) { BeginInvoke(() => Log(s)); return; }
        txtLog.AppendText(s + Environment.NewLine);
    }

    static void Pick(TextBox t)
    {
        using var d = new FolderBrowserDialog { SelectedPath = t.Text };
        if (d.ShowDialog() == DialogResult.OK) t.Text = d.SelectedPath;
    }

    void Busy(bool b)
    {
        btnTara.Enabled = !b;
        btnPaket.Enabled = btnEksik.Enabled = btnIce.Enabled = !b && results.Count > 0;
        btnKur.Enabled = !b && results.Count > 0 && cmbInst.SelectedItem is PrismInstance;
        btnDenetle.Enabled = btnCeviri.Enabled = btnOnizleme.Enabled = btnGorev.Enabled = !b && results.Count > 0;
        btnKaldir.Enabled = !b && cmbInst.SelectedItem is PrismInstance;
        bar.Belirsiz = b;
        UseWaitCursor = b;
        lv.BosBaslik = T(b ? "m.empty.busy" : "m.empty.title");
        lv.BosAdimlar = b ? Array.Empty<string>() : new[] { T("m.empty.1"), T("m.empty.2"), T("m.empty.3") };
        lv.Invalidate();
        Erisim.Duyur(bar, T("a.bar") + (b ? ": " + T("scan.running") : ""));
    }

    async Task TaraAsync()
    {
        if (!Directory.Exists(txtMods.Text)) { Bildir(T("m.toast.modsinvalid"), ToastTur.Hata); MessageBox.Show(this, T("m.msg.modsinvalid"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information); txtMods.Focus(); return; }
        Busy(true); Log(T("scan.running"));
        string mods = txtMods.Text, kat = txtKatalog.Text;
        try
        {
            results = await Task.Run(() => Islem.Tara(mods, new Catalog(kat), Log));
            Doldur();
            Log(T("m.msg.scandone", Islem.Ozet(results)));
            Bildir(T("m.toast.scan", Islem.Ozet(results)), ToastTur.Basari);
        }
        catch (Exception ex) { Log(T("m.msg.error", ex.Message)); Bildir(T("m.toast.error"), ToastTur.Hata); }
        Busy(false);
    }

    void Doldur()
    {
        lv.BeginUpdate(); lv.Items.Clear();
        foreach (var r in results.OrderBy(x => x.Status == "Hazır" ? 3 : x.Status == "Kısmi" ? 1 : x.Status == "Yeni" ? 0 : 2).ThenBy(x => x.Src.Ns))
        {
            var it = new ListViewItem(new[] { r.Src.Ns, r.Src.JarName, Yerel.Durum(r.Status), r.Tr.Count.ToString(), r.Missing.Count.ToString(), r.Total.ToString(),
                r.Added.ToString(), r.Changed.ToString(), r.Removed.ToString() });
            lv.Items.Add(it);
        }
        lv.EndUpdate();
        Durum(Islem.Ozet(results));
        int cevrilen = results.Sum(x => x.Tr.Count), eksik = results.Sum(x => x.Missing.Count);
        halka.Deger = cevrilen + eksik == 0 ? 0 : (int)Math.Round(100.0 * cevrilen / (cevrilen + eksik));
        int Say(string s) => results.Count(x => x.Status == s);
        kHazir.Deger = Say("Hazır").ToString(); kKismi.Deger = Say("Kısmi").ToString(); kYeni.Deger = Say("Yeni").ToString();
        kJar.Deger = Say("Jar'da var").ToString(); kEksik.Deger = results.Sum(x => x.Missing.Count).ToString("N0");
    }

    void Paketle()
    {
        using var d = new SaveFileDialog { Filter = T("m.filter.zip"), FileName = Dil.PackPrefix + ".zip" };
        if (d.ShowDialog() != DialogResult.OK) return;
        try
        {
            int n = Islem.Paketle(results, d.FileName, cmbMc.Text);
            Log(T("m.msg.packok", d.FileName, n, PackFormats.For(cmbMc.Text), Dil.Info?.YerelAd ?? Dil.Code));
            Bildir(T("m.toast.pack", n), ToastTur.Basari);
        }
        catch (Exception ex) { Log(T("m.msg.error", ex.Message)); Bildir(T("m.toast.error"), ToastTur.Hata); }
    }

    void Kaldir()
    {
        if (cmbInst.SelectedItem is not PrismInstance pi) return;
        if (Prism.IsRunning(pi.GameDir)) { MessageBox.Show(T("m.msg.running")); return; }
        if (MessageBox.Show(T("m.msg.uninstallask", pi.Name, Prism.PackPrefix),
                T("m.btn.uninstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { Log(T("m.msg.removed", Prism.RemovePacks(pi.GameDir, true))); }
        catch (Exception ex) { Log(T("m.msg.error", ex.Message)); }
    }

    void Gorev()
    {
        if (!results.Any(r => r.Src.Kind != SourceKind.Lang && !(r.Src.Kind == SourceKind.PatchouliJson && r.Src.ToPack)))
        { MessageBox.Show(T("m.msg.noextra")); return; }
        using var d = new FolderBrowserDialog { Description = T("m.msg.pickextradir") };
        if (d.ShowDialog() != DialogResult.OK) return;
        var (files, strings) = Islem.GorevCiktisi(results, d.SelectedPath);
        Log(T("m.msg.extradone", files, strings, d.SelectedPath));
    }

    async Task CeviriAsync()
    {
        using var f = new CeviriForm(results, new Catalog(txtKatalog.Text), cmbMc.Text, Dil.GlossaryPath(txtKatalog.Text), Dil.StyleNote(txtKatalog.Text));
        f.ShowDialog(this);
        if (f.Changed) { Doldur(); Log(T("m.msg.afterchunks", Islem.Ozet(results))); }
        await Task.CompletedTask;
    }

    async Task OnizlemeAsync()
    {
        using var f = new OnizlemeForm(results, new Catalog(txtKatalog.Text), cmbMc.Text);
        f.ShowDialog(this);
        if (f.Changed) { Doldur(); }
        await Task.CompletedTask;
    }

    async Task KatalogAsync()
    {
        var used = results.Select(r => r.Src.Ns + "|" + r.Src.Sha1).ToHashSet();
        using var f = new KatalogForm(new Catalog(txtKatalog.Text), used);
        f.ShowDialog(this);
        if (f.Changed && results.Count > 0) await TaraAsync();
    }

    async Task DenetleAsync()
    {
        var gl = Dil.GlossaryPath(txtKatalog.Text);
        var snapshot = results;
        Busy(true);
        var findings = await Task.Run(() => Audit.Run(snapshot, gl));
        Busy(false);
        Log(T("m.msg.auditprefix", Audit.Ozet(findings)));
        if (findings.Count == 0) { MessageBox.Show(Audit.Ozet(findings)); return; }
        using var f = new DenetimForm(findings, new Catalog(txtKatalog.Text));
        f.ShowDialog(this);
        if (f.Changed) await TaraAsync();
    }

    void Kur()
    {
        if (cmbInst.SelectedItem is not PrismInstance pi) return;
        if (Prism.IsRunning(pi.GameDir)) { MessageBox.Show(T("m.msg.running")); return; }
        var name = $"{Prism.PackPrefix}-{DateTime.Now:yyyyMMdd-HHmm}.zip";
        var ask = T("m.msg.installask", pi.Name, name, Prism.PackPrefix) +
                  (chkLang.Checked ? T("m.msg.installask.lang", Dil.Info?.YerelAd ?? Dil.Code) : "") +
                  T("m.msg.installask.end");
        if (MessageBox.Show(ask, T("m.btn.install"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            var rp = Path.Combine(pi.GameDir, "resourcepacks");
            Directory.CreateDirectory(rp);
            Prism.RemovePacks(pi.GameDir, false);
            int n = Islem.Paketle(results, Path.Combine(rp, name), cmbMc.Text);
            var opt = Prism.EnableTurkish(pi.GameDir, name, chkLang.Checked, PackFormats.LegacyPackNames(cmbMc.Text));
            Log(T("m.msg.installed", Path.Combine(rp, name), n, opt));
            Bildir(T("m.toast.installed"), ToastTur.Basari);
        }
        catch (Exception ex) { Log(T("m.msg.error", ex.Message)); Bildir(T("m.toast.error"), ToastTur.Hata); }
    }

    void Eksik()
    {
        using var d = new FolderBrowserDialog { Description = T("m.msg.pickmissingdir") };
        if (d.ShowDialog() != DialogResult.OK) return;
        var (n, k) = Islem.EksikleriDisaAktar(results, d.SelectedPath);
        Log(T("m.msg.missingdone", n, k, d.SelectedPath));
    }

    async Task IceAsync()
    {
        using var d = new FolderBrowserDialog { Description = T("m.msg.pickimport", Dil.Code) };
        if (d.ShowDialog() != DialogResult.OK) return;
        Busy(true);
        string dir = d.SelectedPath, kat = txtKatalog.Text, mc = cmbMc.Text, mods = txtMods.Text;
        try
        {
            var rep = await Task.Run(() =>
            {
                var cat = new Catalog(kat);
                var r = Islem.IceAktar(results, cat, dir, mc);
                if (r.Lines.Count > 0)
                    File.WriteAllLines(Path.Combine(kat, "import-rapor.txt"), r.Lines, new UTF8Encoding(false));
                return r;
            });
            Log(T("m.msg.imported", rep.Namespaces, rep.Accepted, rep.Rejected) + (rep.Rejected > 0 ? T("m.msg.importdetail") : ""));
            results = await Task.Run(() => Islem.Tara(mods, new Catalog(kat), Log));
            Doldur();
        }
        catch (Exception ex) { Log(T("m.msg.error", ex.Message)); }
        Busy(false);
    }
}
