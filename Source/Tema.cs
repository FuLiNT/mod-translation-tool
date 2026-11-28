using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ModTranslationTool;

/// <summary>Bir temanın renk jetonları (açık/koyu varyant).</summary>
public sealed record Palet(
    bool Koyu, Color Arka, Color Yuzey, Color Yuzey2, Color Girdi, Color Kenarlik,
    Color Metin, Color Soluk, Color Vurgu, Color VurguHover, Color VurguMetin,
    Color Basari, Color Uyari, Color Hata, Color Bilgi);

/// <summary>Merkezi tema: jetonlar, Windows temasını izleme, ayar kaydı, özyinelemeli uygulama, başlık çubuğu.</summary>
public static class Tema
{
    public const string Sistem = "sistem", Acik = "acik", Koyu = "koyu";
    const string KayitAnahtari = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    public static readonly Palet AcikPalet = new(false,
        Arka: C(0xF3F4F7), Yuzey: C(0xFFFFFF), Yuzey2: C(0xEEF0F4), Girdi: C(0xFFFFFF), Kenarlik: C(0xD9DDE3),
        Metin: C(0x1F2328), Soluk: C(0x5B6577), Vurgu: C(0x2563EB), VurguHover: C(0x1D4ED8), VurguMetin: C(0xFFFFFF),
        Basari: C(0x0F5F2D), Uyari: C(0x8F3F07), Hata: C(0x9B1818), Bilgi: C(0x0A5A6E));

    public static readonly Palet KoyuPalet = new(true,
        Arka: C(0x14161B), Yuzey: C(0x1E2128), Yuzey2: C(0x282C35), Girdi: C(0x16181E), Kenarlik: C(0x353A46),
        Metin: C(0xE6E8EB), Soluk: C(0x9AA3AF), Vurgu: C(0x60A5FA), VurguHover: C(0x93C5FD), VurguMetin: C(0x0B1220),
        Basari: C(0x6EE7A0), Uyari: C(0xFCD34D), Hata: C(0xFEC3C3), Bilgi: C(0x67E8F9));

    /// <summary>Klasik yüksek kontrast görünümünü taklit eden sabit palet (ekran görüntüsü/test için; gerçek HC sistem renklerinden üretilir).</summary>
    public static readonly Palet YuksekKontrastSahte = new(true,
        Arka: C(0x000000), Yuzey: C(0x000000), Yuzey2: C(0x0A0A0A), Girdi: C(0x000000), Kenarlik: C(0xFFFFFF),
        Metin: C(0xFFFFFF), Soluk: C(0x3FF23F), Vurgu: C(0x1AEBFF), VurguHover: C(0xFFFF00), VurguMetin: C(0x000000),
        Basari: C(0x3FF23F), Uyari: C(0xFFFF00), Hata: C(0xFF9090), Bilgi: C(0x1AEBFF));

    /// <summary>Windows yüksek kontrast teması etkinken sistem renklerinden palet üretir.</summary>
    public static Palet YuksekKontrastPaleti()
    {
        Color Al(Color c) => Color.FromArgb(255, c.R, c.G, c.B);
        var pencere = Al(SystemColors.Window); var yazi = Al(SystemColors.WindowText);
        var vurgu = Al(SystemColors.Highlight); var vurguMetin = Al(SystemColors.HighlightText);
        var soluk = Kontrast.Ayarla(Al(SystemColors.GrayText), pencere);
        var link = Kontrast.Ayarla(Al(SystemColors.HotTrack), pencere);
        return new Palet(Kontrast.Parlaklik(pencere) < .5,
            Arka: pencere, Yuzey: pencere, Yuzey2: Al(SystemColors.Control), Girdi: pencere, Kenarlik: yazi,
            Metin: yazi, Soluk: soluk, Vurgu: Kontrast.Ayarla(vurgu, pencere), VurguHover: vurgu, VurguMetin: vurguMetin,
            Basari: yazi, Uyari: yazi, Hata: yazi, Bilgi: link);
    }

    /// <summary>Test/ekran görüntüsü: yüksek kontrastı sistem ayarından bağımsız zorlar.</summary>
    public static bool YuksekKontrastZorla { get; set; }

    public static bool YuksekKontrastMu
    {
        get { try { return YuksekKontrastZorla || SystemInformation.HighContrast; } catch { return YuksekKontrastZorla; } }
    }

    /// <summary>Yazı/arayüz ölçeği yüzdesi (100, 125, 150).</summary>
    public static readonly int[] OlcekSecenekleri = { 100, 125, 150 };
    public static int YaziYuzde { get; private set; } = 100;
    public static float YaziOlcegi => YaziYuzde / 100f;
    public static int OlcekNormalles(int yuzde) => OlcekSecenekleri.OrderBy(x => Math.Abs(x - yuzde)).First();
    public static int SonrakiOlcek(int yuzde) { var i = Array.IndexOf(OlcekSecenekleri, OlcekNormalles(yuzde)); return OlcekSecenekleri[(i + 1) % OlcekSecenekleri.Length]; }

    /// <summary>Ölçeği ayarlar ve açık denetim ağacındaki yazı tiplerini orantılı büyütür/küçültür.</summary>
    public static void OlcekAyarla(int yuzde, params Control[] kokler)
    {
        yuzde = OlcekNormalles(yuzde);
        float oran = (float)yuzde / YaziYuzde;
        YaziYuzde = yuzde;
        if (Math.Abs(oran - 1f) < .001f) return;
        foreach (var k in kokler) YaziOlcekle(k, oran);
        Degisti?.Invoke();
    }

    static void YaziOlcekle(Control c, float oran)
    {
        try
        {
            var f = c.Font;
            c.Font = new Font(f.FontFamily, Math.Max(6f, f.SizeInPoints * oran), f.Style, GraphicsUnit.Point);
        }
        catch { }
        foreach (Control ch in c.Controls) YaziOlcekle(ch, oran);
        if (c is SplitContainer sc) { foreach (Control ch in sc.Panel1.Controls) YaziOlcekle(ch, oran); foreach (Control ch in sc.Panel2.Controls) YaziOlcekle(ch, oran); }
        if (c is TemaListView tl) { tl.SatirYuksekligi(); tl.SutunOlcekle(oran); }
    }

    public static string Mod { get; private set; } = Sistem;
    public static Palet Palet { get; private set; } = AcikPalet;
    public static event Action? Degisti;

    /// <summary>Windows uygulama teması açık mı? Değer okunamazsa açık varsayılır. <paramref name="oku"/> test için.</summary>
    public static bool WindowsAcikMi(Func<string, string, object?>? oku = null)
    {
        try
        {
            var v = (oku ?? ((k, n) => Registry.GetValue(k, n, null)))(KayitAnahtari, "AppsUseLightTheme");
            return v is int i ? i != 0 : true;
        }
        catch { return true; }
    }

    public static string ModNormalles(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "acik" or "açık" or "light" => Acik,
        "koyu" or "dark" => Koyu,
        _ => Sistem
    };

    public static bool KoyuMu(string mod, bool sistemAcik)
    {
        mod = ModNormalles(mod);
        return mod == Koyu || (mod == Sistem && !sistemAcik);
    }

    public static Palet PaletSec(string mod, bool sistemAcik) => KoyuMu(mod, sistemAcik) ? KoyuPalet : AcikPalet;

    public static string Sonraki(string mod) => ModNormalles(mod) switch { Sistem => Acik, Acik => Koyu, _ => Sistem };

    public static string Etiket(string mod) => Yerel.T(ModNormalles(mod) switch { Acik => "theme.light", Koyu => "theme.dark", _ => "theme.system" });

    public static void Ayarla(string mod, Func<string, string, object?>? oku = null)
    {
        Mod = ModNormalles(mod);
        Palet = YuksekKontrastZorla ? YuksekKontrastSahte : SistemInformationHc() ? YuksekKontrastPaleti() : PaletSec(Mod, WindowsAcikMi(oku));
        Degisti?.Invoke();
    }

    /// <summary>Seçili satır/öğe zemini: yüzey ile vurgunun hafif karışımı (metin ve rozetler AA oranını korur).</summary>
    public static Color SecimZemini(Palet p) => Karistir(p.Yuzey, p.Vurgu, .20);

    /// <summary>Rozet/etiket metni için rengi zemine karşı en az AA (4.5:1) olacak şekilde ayarlar.</summary>
    public static Color RozetMetni(Color renk, Color zemin) => Kontrast.Ayarla(renk, zemin);

    /// <summary>İki rengi karıştırır (t=0 → a, t=1 → b).</summary>
    public static Color Karistir(Color a, Color b, double t) => Color.FromArgb(255,
        (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));

    /// <summary>Durum metnini renk jetonuna çözer: Hazır yeşil, Kısmi sarı, Yeni kırmızı, Jar'da var mavi, diğerleri soluk.</summary>
    public static Color DurumRengi(string durum, Palet? p = null)
    {
        p ??= Palet;
        return Yerel.DurumKimligi(durum) switch
        {
            "Hazır" => p.Basari,
            "Kısmi" => p.Uyari,
            "Yeni" => p.Hata,
            "Jar'da var" => p.Bilgi,
            _ => p.Soluk
        };
    }

    static string? yaziAdi;
    public static string YaziAdi
    {
        get
        {
            if (yaziAdi != null) return yaziAdi;
            try
            {
                using var fc = new InstalledFontCollection();
                var names = fc.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                yaziAdi = names.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : names.Contains("Segoe UI") ? "Segoe UI" : SystemFonts.MessageBoxFont?.Name ?? "Tahoma";
            }
            catch { yaziAdi = "Segoe UI"; }
            return yaziAdi;
        }
    }

    static bool SistemInformationHc() { try { return SystemInformation.HighContrast; } catch { return false; } }

    public static Font Yazi(float pt = 9.5f, FontStyle stil = FontStyle.Regular) => new(YaziAdi, pt * YaziOlcegi, stil, GraphicsUnit.Point);
    public static Font Mono(float pt = 9.5f)
    {
        pt *= YaziOlcegi;
        var f = new Font("Cascadia Mono", pt, FontStyle.Regular, GraphicsUnit.Point);
        if (f.Name == "Cascadia Mono") return f;
        f.Dispose();
        return new Font("Consolas", pt, FontStyle.Regular, GraphicsUnit.Point);
    }

    // ---- simge yazı tipi (Segoe Fluent Icons / Segoe MDL2 Assets; yoksa Segoe UI Symbol yedek) ----
    static string? simgeYazi; static bool simgeYaziVar;
    public static bool SimgeYaziVarMi { get { SimgeAdi(); return simgeYaziVar; } }
    public static string SimgeAdi()
    {
        if (simgeYazi != null) return simgeYazi;
        try
        {
            using var fc = new InstalledFontCollection();
            var n = fc.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            simgeYazi = n.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : n.Contains("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : n.Contains("Segoe UI Symbol") ? "Segoe UI Symbol" : "Segoe UI";
            simgeYaziVar = simgeYazi.StartsWith("Segoe Fluent") || simgeYazi.StartsWith("Segoe MDL2");
        }
        catch { simgeYazi = "Segoe UI"; }
        return simgeYazi;
    }
    public static Font SimgeFont(float pt) => new(SimgeAdi(), pt * YaziOlcegi, FontStyle.Regular, GraphicsUnit.Point);

    // ---- Win32 ----
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string? subApp, string? subIdList);

    public static void BaslikCubugu(IntPtr hwnd)
    {
        try
        {
            int koyu = Palet.Koyu ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, 20, ref koyu, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref koyu, 4);
            int cap = Palet.Arka.R | (Palet.Arka.G << 8) | (Palet.Arka.B << 16), txt = Palet.Metin.R | (Palet.Metin.G << 8) | (Palet.Metin.B << 16);
            DwmSetWindowAttribute(hwnd, 35, ref cap, 4);   // Windows 11: başlık rengi
            DwmSetWindowAttribute(hwnd, 36, ref txt, 4);
        }
        catch { }
    }

    static void DenetimTemasi(Control c)
    {
        void Yap() { try { SetWindowTheme(c.Handle, Palet.Koyu ? "DarkMode_Explorer" : "Explorer", null); } catch { } }
        if (c.IsHandleCreated) Yap(); else c.HandleCreated += (_, _) => Yap();
    }

    static void ComboTemasi(Control c)
    {
        void Yap() { try { SetWindowTheme(c.Handle, Palet.Koyu ? "DarkMode_CFD" : "CFD", null); } catch { } }
        if (c.IsHandleCreated) Yap(); else c.HandleCreated += (_, _) => Yap();
    }

    /// <summary>Teması bir denetim ağacına özyinelemeli uygular.</summary>
    public static void Uygula(Control kok)
    {
        var p = Palet;
        if (kok is Form f)
        {
            f.BackColor = p.Arka; f.ForeColor = p.Metin;
            if (f.IsHandleCreated) BaslikCubugu(f.Handle);
        }
        foreach (Control c in kok.Controls) Uygula(c, kok is Form ? p.Arka : kok.BackColor, p);
        kok.Invalidate(true);
    }

    static void Uygula(Control c, Color bg, Palet p)
    {
        var yeniBg = bg;
        switch (c)
        {
            case ModernButton or TemaProgressBar or OzetKart: break;
            case TemaListView tl: tl.BackColor = p.Yuzey; tl.ForeColor = p.Metin; DenetimTemasi(tl); break;
            case KartPanel kp: kp.BackColor = p.Yuzey; kp.ForeColor = p.Metin; yeniBg = p.Yuzey; break;
            case TemaCheckBox cb: cb.BackColor = bg; cb.ForeColor = p.Metin; break;
            case Button b:
                b.FlatStyle = FlatStyle.Flat; b.UseVisualStyleBackColor = false;
                b.BackColor = p.Yuzey2; b.ForeColor = p.Metin;
                b.FlatAppearance.BorderColor = p.Kenarlik; b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.MouseOverBackColor = Karistir(p.Yuzey2, p.Vurgu, .15);
                b.FlatAppearance.MouseDownBackColor = Karistir(p.Yuzey2, p.Vurgu, .3);
                break;
            case TextBox t:
                t.BackColor = bg == p.Yuzey ? p.Girdi : p.Yuzey; t.ForeColor = p.Metin;
                if (t.BorderStyle == BorderStyle.Fixed3D) t.BorderStyle = BorderStyle.FixedSingle;
                if (t.Multiline) { DenetimTemasi(t); if (t.ReadOnly) t.BackColor = p.Girdi; }
                break;
            case ComboBox cm:
                cm.BackColor = p.Girdi; cm.ForeColor = p.Metin;
                if (c is not TemaComboBox) cm.FlatStyle = FlatStyle.Flat;
                if (cm.DropDownStyle == ComboBoxStyle.DropDownList) ComboTemasi(cm);
                break;
            case NumericUpDown n: n.BackColor = bg == p.Yuzey ? p.Girdi : p.Yuzey; n.ForeColor = p.Metin; n.BorderStyle = BorderStyle.FixedSingle; break;
            case DataGridView g: GridUygula(g, p); DenetimTemasi(g); break;
            case CheckedListBox cl: cl.BackColor = p.Girdi; cl.ForeColor = p.Metin; cl.BorderStyle = BorderStyle.None; DenetimTemasi(cl); break;
            case ListView lv: lv.BackColor = p.Yuzey; lv.ForeColor = p.Metin; lv.BorderStyle = BorderStyle.None; DenetimTemasi(lv); break;
            case SplitContainer sc:
                sc.BackColor = p.Kenarlik; sc.Panel1.BackColor = bg; sc.Panel2.BackColor = bg; yeniBg = bg;
                break;
            case Label l:
                l.BackColor = bg;
                l.ForeColor = l.Tag as string == "soluk" ? p.Soluk : l.Tag as string == "vurgu" ? p.Vurgu : p.Metin;
                break;
            case ProgressBar: break;
            default:
                if (c is Panel or TableLayoutPanel or FlowLayoutPanel or GroupBox or TabPage) { c.BackColor = bg; c.ForeColor = p.Metin; }
                break;
        }
        foreach (Control ch in c.Controls) Uygula(ch, c is SplitContainer ? bg : yeniBg, p);
        if (c is SplitContainer s2) { foreach (Control ch in s2.Panel1.Controls) Uygula(ch, bg, p); foreach (Control ch in s2.Panel2.Controls) Uygula(ch, bg, p); }
    }

    static void GridUygula(DataGridView g, Palet p)
    {
        g.EnableHeadersVisualStyles = false;
        g.BorderStyle = BorderStyle.None; g.BackgroundColor = p.Yuzey; g.GridColor = p.Kenarlik;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.Yuzey2, ForeColor = p.Soluk, SelectionBackColor = p.Yuzey2, SelectionForeColor = p.Soluk,
            Font = Yazi(9f, FontStyle.Bold), Padding = new Padding(6, 0, 6, 0)
        };
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = Math.Max(g.ColumnHeadersHeight, 32);
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.Yuzey, ForeColor = p.Metin, SelectionBackColor = SecimZemini(p), SelectionForeColor = p.Metin,
            Padding = new Padding(6, 0, 6, 0)
        };
        g.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Karistir(p.Yuzey, p.Yuzey2, .55) };
        g.RowTemplate.Height = 28;
        g.RowHeadersVisible = false;
    }

    public static ContextMenuStrip Menu() => new() { Renderer = new TemaRenderer(), Font = Yazi(), ShowImageMargin = false, Padding = new Padding(4) };

    public static void MenuUygula(ToolStrip m)
    {
        var p = Palet;
        m.BackColor = p.Yuzey; m.ForeColor = p.Metin; m.Renderer = new TemaRenderer();
        foreach (ToolStripItem i in m.Items)
        {
            i.ForeColor = i.Enabled ? p.Metin : p.Soluk; i.BackColor = p.Yuzey;
            i.Padding = new Padding(4, 5, 4, 5);
        }
    }

    internal static GraphicsPath Yuvarlak(Rectangle r, int yaricap)
    {
        var path = new GraphicsPath();
        int d = Math.Max(1, yaricap * 2);
        if (yaricap <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static int Olcek(Control c, int v) => (int)Math.Round(v * c.DeviceDpi / 96.0);
}

sealed class TemaRenkTablosu : ProfessionalColorTable
{
    static Palet P => Tema.Palet;
    public TemaRenkTablosu() { UseSystemColors = false; }
    public override Color ToolStripDropDownBackground => P.Yuzey;
    public override Color MenuBorder => P.Kenarlik;
    public override Color MenuItemBorder => Tema.Karistir(P.Yuzey2, P.Vurgu, .35);
    public override Color MenuItemSelected => Tema.Karistir(P.Yuzey2, P.Vurgu, .18);
    public override Color MenuItemSelectedGradientBegin => Tema.Karistir(P.Yuzey2, P.Vurgu, .18);
    public override Color MenuItemSelectedGradientEnd => Tema.Karistir(P.Yuzey2, P.Vurgu, .18);
    public override Color ImageMarginGradientBegin => P.Yuzey;
    public override Color ImageMarginGradientMiddle => P.Yuzey;
    public override Color ImageMarginGradientEnd => P.Yuzey;
    public override Color SeparatorDark => P.Kenarlik;
    public override Color SeparatorLight => P.Kenarlik;
}

sealed class TemaRenderer : ToolStripProfessionalRenderer
{
    public TemaRenderer() : base(new TemaRenkTablosu()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Tema.Palet.Metin : Tema.Palet.Soluk;
        base.OnRenderItemText(e);
    }
}

/// <summary>Tüm formların tabanı: yazı tipi, DPI, başlık çubuğu ve tema uygulaması.</summary>
class TemaForm : Form
{
    public TemaForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Tema.Yazi();
        DoubleBuffered = true;
        Icon = Simge.Pencere();
        KeyPreview = true;
    }

    void Yeniden() { if (!IsDisposed && IsHandleCreated) { Tema.Uygula(this); Tema.BaslikCubugu(Handle); } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.BaslikCubugu(Handle);
    }

    protected override void OnLoad(EventArgs e)
    {
        Tema.Uygula(this);
        Erisim.Otomatik(this);
        base.OnLoad(e);
        Tema.Degisti += Yeniden;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Tema.Degisti -= Yeniden;
        base.Dispose(disposing);
    }
}
