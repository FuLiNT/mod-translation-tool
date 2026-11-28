using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ModTranslationTool;

/// <summary>Geliştirici bayrağı: --ekran-goruntusu &lt;klasör&gt;. Sahte verilerle tüm formları koyu/açık temada PNG'ye kaydeder.</summary>
static class EkranGoruntusu
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect r);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }

    public static int Calistir(string klasor)
    {
        Directory.CreateDirectory(klasor);
        var gecici = Path.Combine(Path.GetTempPath(), "tca-demo-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var res = DemoSonuclar();
            var cat = new Catalog(gecici);
            var varyantlar = new (string etiket, string mod, bool hc, int olcek)[]
            {
                ("koyu", Tema.Koyu, false, 100), ("acik", Tema.Acik, false, 100), ("yuksek", Tema.Koyu, true, 100),
                ("koyu-150", Tema.Koyu, false, 150), ("acik-150", Tema.Acik, false, 150),
            };
            foreach (var arayuz in Yerel.Diller.Select(d => d.kod))
            foreach (var (mod, modAd, hc, olcek) in varyantlar.Select(v => (v.etiket, v.mod, v.hc, v.olcek)))
            {
                Yerel.Kod = arayuz;
                Tema.YuksekKontrastZorla = hc;
                Tema.OlcekAyarla(olcek);
                Tema.Ayarla(modAd);
                var formlar = new (string ad, Func<Form> yap)[]
                {
                    ("ana", () => new MainForm(true)),
                    ("ana-bos", () => { var f = new MainForm(true); f.DemoBos(); return f; }),
                    ("ana-toast", () => { var f = new MainForm(true); f.DemoOdak(); f.DemoToast(ToastTur.Basari); return f; }),
                    ("ana-hata", () => { var f = new MainForm(true); f.DemoToast(ToastTur.Hata); return f; }),
                    ("ceviri", () => new CeviriForm(res, cat, "1.21.1", Path.Combine(gecici, "sozluk.md"))),
                    ("onizleme", () => new OnizlemeForm(res, cat, "1.21.1")),
                    ("denetim", () => new DenetimForm(DemoBulgular(), cat)),
                    ("katalog", () => new KatalogForm(cat, new HashSet<string>(), DemoKatalog())),
                    ("hazirlik", () => { var f = new HazirlikForm(cat, DemoOrnekler()); f.DemoSatirlar(DemoHazirlik()); return f; }),
                    ("otomatik", () => { var f = new OtomatikForm(new Ayar { OtoModel = "qwen2.5:14b" }, "", "", "1.21.1"); f.Demo(); return f; }),
                };
                foreach (var (ad, yap) in formlar)
                {
                    using var f = yap();
                    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(30, 30);
                    f.TopMost = true; f.Show(); f.Activate();
                    for (int i = 0; i < 8; i++) { Application.DoEvents(); Thread.Sleep(60); }
                    var yol = Path.Combine(klasor, $"{ad}-{arayuz}-{mod}.png");
                    Yakala(f, yol);
                    f.Close();
                }
                if (olcek == 100 && !hc) RehberKareleri(klasor, arayuz, mod);
            }
        }
        finally { Tema.YuksekKontrastZorla = false; Tema.OlcekAyarla(100); Tema.Ayarla(Tema.Sistem); Yerel.Kod = Yerel.Varsayilan; try { if (Directory.Exists(gecici)) Directory.Delete(gecici, true); } catch { } }
        return 0;
    }

    /// <summary>Rehberin seçili adımlarını ana pencere üzerinde (halka + balon dahil) ekrandan yakalar: rehber-&lt;adım&gt;-&lt;dil&gt;-&lt;tema&gt;.png.</summary>
    static void RehberKareleri(string klasor, string arayuz, string mod)
    {
        using var f = new MainForm(true);
        f.StartPosition = FormStartPosition.Manual; f.Location = new Point(30, 30);
        f.TopMost = true; f.Show(); f.Activate();
        for (int i = 0; i < 8; i++) { Application.DoEvents(); Thread.Sleep(60); }
        var oturum = f.DemoRehber();
        foreach (var i in new[] { 0, 1, 3, 4, 5, 6, 8, 9, 10 })
        {
            oturum.Baslat(i);
            for (int k = 0; k < 8; k++) { Application.DoEvents(); Thread.Sleep(60); }
            var yol = Path.Combine(klasor, $"rehber-{i + 1:00}-{Rehber.Adimlar[i].Anahtar}-{arayuz}-{mod}.png");
            EkrandanYakala(f.Bounds, yol);
        }
        oturum.Kapat(false);
        f.Close();
    }

    static void EkrandanYakala(Rectangle r, string yol)
    {
        using var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        bmp.Save(yol, ImageFormat.Png);
    }

    static void Yakala(Form f, string yol)
    {
        GetWindowRect(f.Handle, out var r);
        int w = r.R - r.L, h = r.B - r.T;
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            try { PrintWindow(f.Handle, dc, 2); } finally { g.ReleaseHdc(dc); }
        }
        bmp.Save(yol, ImageFormat.Png);
    }

    static MatchResult Sonuc(string ns, string jar, (string k, string en)[] satirlar, int cevrilen)
    {
        var json = JsonSerializer.Serialize(satirlar.ToDictionary(x => x.k, x => x.en));
        var r = new MatchResult { Src = new LangSource { Ns = ns, JarName = jar, Sha1 = "a1b2c3d4e5f6", Format = LangFormat.Json, EnText = json } };
        int i = 0;
        foreach (var (k, _) in satirlar)
        {
            if (i < cevrilen) r.Tr[k] = TrOrnek(k);
            else r.Missing.Add(k);
            i++;
        }
        return r;
    }

    static string TrOrnek(string k) => k switch
    {
        "item.create.wrench" => "Anahtar",
        "block.create.cogwheel" => "Dişli",
        "block.create.large_cogwheel" => "Büyük Dişli",
        "item.create.goggles" => "Mühendis Gözlüğü",
        _ => "Örnek çeviri"
    };

    static List<MatchResult> DemoSonuclar() => new()
    {
        Sonuc("create", "create-1.21.1-6.0.4.jar", new[]
        {
            ("item.create.wrench", "Wrench"), ("block.create.cogwheel", "Cogwheel"), ("block.create.large_cogwheel", "Large Cogwheel"),
            ("item.create.goggles", "Engineer's Goggles"), ("create.tooltip.speed", "Rotation Speed: %s RPM"),
            ("create.gui.goggles.kinetic_stats", "Kinetic Stats:"), ("create.ponder.shared.rpm32", "32 RPM")
        }, 4),
        Sonuc("mekanism", "Mekanism-1.21.1-10.7.8.jar", new[]
        {
            ("item.mekanism.configurator", "Configurator"), ("block.mekanism.steel_casing", "Steel Casing"), ("mekanism.gui.energy", "Energy: %s")
        }, 2)
    };

    static bool Tr => Yerel.Kod == "tr";

    static List<Finding> DemoBulgular() => new()
    {
        new(Audit.Untranslated, "create", "create.tooltip.speed", "Rotation Speed: %s RPM", "Rotation Speed: %s RPM", Yerel.T("audit.d.same")),
        new(Audit.Token, "mekanism", "mekanism.gui.energy", "Energy: %s", "Enerji:", Tr ? "%s eksik" : "missing %s"),
        new(Audit.TooLong, "ae2", "gui.ae2.TerminalStyle", "Customize the terminal appearance", "Terminalin görünümünü kendi zevkinize ve ihtiyaçlarınıza göre uyarlayarak özelleştirin", Tr ? "2.4x uzun" : "2.4x longer"),
        new(Audit.Glossary, "botania", "item.botania.mana_tablet", "Mana Tablet", "Mana Tableti", Tr ? "Sözlük: Mana Levhası" : "Glossary: Mana Tablet"),
        new(Audit.Spacing, "thermal", "tooltip.thermal.energy", "Energy", " Enerji", Tr ? "Baştaki boşluk" : "Leading space"),
    };

    static List<CatalogEntry> DemoKatalog() => new()
    {
        new("create", "a1b2c3d4e5", "create-1.21.1-6.0.4.jar", "create", "6.0.4", "1.21.1", "2026-11-20", 2316, 2316, 120000, ""),
        new("mekanism", "b2c3d4e5f6", "Mekanism-1.21.1-10.7.8.jar", "mekanism", "10.7.8", "1.21.1", "2026-11-21", 2740, 2100, 98000, ""),
        new("ae2", "c3d4e5f6a1", "appliedenergistics2-19.2.5.jar", "ae2", "19.2.5", "1.21.1", "2026-11-22", 1692, 1480, 70000, ""),
        new("botania", "d4e5f6a1b2", "Botania-1.21.1-452.jar", "botania", "452", "1.21.1", "2026-11-22", 1980, 1980, 80000, ""),
    };

    static List<PrismInstance> DemoOrnekler() => new()
    {
        new PrismInstance { Name = "All the Mods 10", Mc = "1.21.1", Loader = "neoforge" },
        new PrismInstance { Name = "Prominence II", Mc = "1.20.1", Loader = "fabric" },
        new PrismInstance { Name = "Create Astral", Mc = "1.20.1", Loader = "forge" },
    };

    static List<HazirlikSatir> DemoHazirlik() => new()
    {
        new("All the Mods 10", "1.21.1", "neoforge", 412, 188, 120, 104, 48210, 96340),
        new("Prominence II", "1.20.1", "fabric", 238, 201, 20, 17, 3120, 54200),
    };
}
