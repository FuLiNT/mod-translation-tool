using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class PaylasimaHazirlikTestleri
{
    [Theory]
    [InlineData("scan", "tara")] [InlineData("tara", "tara")]
    [InlineData("chunk", "parca")] [InlineData("reply", "yanit")] [InlineData("pairs", "cift")]
    [InlineData("edit", "duzenle")] [InlineData("edit-bulk", "duzenle-toplu")] [InlineData("delete-translations", "ceviri-sil")]
    [InlineData("audit", "denetle")] [InlineData("pack", "paketle")] [InlineData("suggest", "oneri")]
    [InlineData("inconsistent", "tutarsiz")] [InlineData("report", "rapor")] [InlineData("install", "kur")]
    [InlineData("uninstall", "kaldir")] [InlineData("quests", "gorev")] [InlineData("samples", "ornekler")]
    [InlineData("missing", "eksik")] [InlineData("import", "ice")] [InlineData("auto", "otomatik")]
    [InlineData("cat-list", "kat-liste")] [InlineData("cat-backup", "kat-yedek")] [InlineData("cat-restore", "kat-geri")]
    [InlineData("share-export", "paylasim-disa-aktar")] [InlineData("share-import", "paylasim-ice-aktar")]
    [InlineData("license-update", "lisans-guncelle")] [InlineData("languages", "diller")]
    public void Komut_HemIngilizceHemTurkceAdKabulEdilir(string girdi, string dahili)
    {
        Assert.Contains(girdi, Cli.Verbs);
        Assert.Contains(dahili, Cli.Verbs);
        Assert.Equal(dahili, CliAlias.Normalize(new[] { girdi, "x" })[0]);
    }

    [Fact]
    public void Bayrak_IngilizceTakmaAdlarDahiliAdlaraDoner_EskileriCalisir()
    {
        var r = CliAlias.Normalize(new[] { "auto", "m", "c", "--lang=de_de", "--engine=openai", "--api-key=k", "--batch=5", "--dry-run=3", "--apply", "--ui=en", "--license=all", "--machine=no", "--overwrite" });
        Assert.Equal(new[] { "otomatik", "m", "c", "--dil=de_de", "--motor=openai", "--anahtar=k", "--parti=5", "--deneme=3", "--uygula", "--arayuz=en", "--lisans=hepsi", "--makine=hayir", "--uzerine-yaz" }, r);
        var eski = new[] { "tara", "m", "c", "--dil=de_de", "--deneme" };
        Assert.Equal(eski, CliAlias.Normalize(eski));
        Assert.Equal("--dry-run".Length > 0 ? "--deneme" : "", CliAlias.Normalize(new[] { "share-import", "--dry-run" })[1]);
    }

    [Fact]
    public void Scan_BosModsKlasoru_IngilizceAdlaCalisir_TurkceAdlaAyni()
    {
        using var g = new Gecici();
        var mods = Path.Combine(g.Yol, "mods"); Directory.CreateDirectory(mods);
        var kat = Path.Combine(g.Yol, "katalog"); Directory.CreateDirectory(kat);
        var eski = Console.Out;
        try
        {
            var a = new StringWriter(); Console.SetOut(a);
            Assert.Equal(0, Cli.Run(new[] { "scan", mods, kat, "--ui=en" }));
            var b = new StringWriter(); Console.SetOut(b);
            Assert.Equal(0, Cli.Run(new[] { "tara", mods, kat, "--arayuz=en" }));
            Assert.Equal(a.ToString(), b.ToString());
        }
        finally { Console.SetOut(eski); }
    }

    [Fact]
    public void Yerel_VarsayilanHerZamanIngilizce_KayitliSecimKorunur()
    {
        Assert.Equal("en", Yerel.Baslangic(null, "tr"));
        Assert.Equal("en", Yerel.Baslangic("", "tr"));
        Assert.Equal("tr", Yerel.Baslangic("tr", "en"));
        Assert.Equal("en", new Ayar().ArayuzDili == "" ? Yerel.Baslangic(new Ayar().ArayuzDili) : "x");
    }

    [Fact]
    public void Kaldir_EskiVeYeniPaketOnekleriniTanir()
    {
        using var g = new Gecici();
        var rp = Path.Combine(g.Yol, "resourcepacks"); Directory.CreateDirectory(rp);
        File.WriteAllText(Path.Combine(rp, "Turkce-Ceviri-1.zip"), "x");
        File.WriteAllText(Path.Combine(rp, "Mod-Translation-tr_tr-1.zip"), "x");
        File.WriteAllText(Path.Combine(rp, "Baska.zip"), "x");
        Assert.Equal(2, Prism.RemovePacks(g.Yol, false));
        Assert.True(File.Exists(Path.Combine(rp, "Baska.zip")));
    }

    [Fact]
    public void Ayarlar_EskiKlasordenBirKezKopyalanir_EskisiSilinmez()
    {
        using var g = new Gecici();
        var eskiKlasor = Path.Combine(g.Yol, AppYollari.EskiKlasorAdi); Directory.CreateDirectory(eskiKlasor);
        File.WriteAllText(Path.Combine(eskiKlasor, "ayar.json"), "{\"Mc\":\"1.21.1\"}");
        var yol = AppYollari.Dosya("ayar.json", g.Yol);
        Assert.Equal(Path.Combine(g.Yol, AppYollari.KlasorAdi, "ayar.json"), yol);
        Assert.Contains("1.21.1", File.ReadAllText(yol));
        File.WriteAllText(yol, "{\"Mc\":\"yeni\"}");
        AppYollari.Dosya("ayar.json", g.Yol);                       // ikinci çağrı üzerine yazmaz
        Assert.Contains("yeni", File.ReadAllText(yol));
        Assert.True(File.Exists(Path.Combine(eskiKlasor, "ayar.json")));
    }

    [Fact]
    public void Surum_Ve_PencereBasligi()
    {
        Assert.Equal("1.0.0", MainForm.Surum);
        Assert.Equal("Mod Translation Tool", Yerel.Metin("en", "m.title.window"));
        Assert.Contains("{0}", Yerel.Metin("en", "m.about.text"));
        Assert.Contains("scan", Yerel.Metin("en", "cli.help"));
    }
}