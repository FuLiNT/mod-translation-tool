using System.IO.Compression;
using System.Text.RegularExpressions;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class DilTablosuTestleri
{
    [Theory]
    [InlineData("de_de", true, false)]
    [InlineData("DE_DE", true, false)]     // büyük harf normalleştirilir
    [InlineData("tr_tr", true, false)]
    [InlineData("xx_yy", true, true)]      // biçim geçerli ama Minecraft tanımıyor: kabul + uyarı
    [InlineData("german", false, false)]
    [InlineData("..\\evil", false, false)] // klasör adına girdiği için yol karakterleri reddedilir
    [InlineData("", false, false)]
    public void Dogrula_KodBicimiVeBilinmeyenUyarisi(string kod, bool gecerli, bool uyari)
    {
        using var g = new Gecici();
        var r = Diller.Dogrula(kod);
        Assert.Equal(gecerli, r.Gecerli);
        Assert.Equal(uyari, r.Uyari != null);
        Assert.Equal(!gecerli, r.Hata != null);
    }

    [Fact]
    public void KaliteKatmanlari_IstenenListelerle_Ayni()
    {
        var yuksek = new[] { "de_de", "fr_fr", "es_es", "es_mx", "it_it", "pt_br", "pt_pt", "ru_ru", "pl_pl", "nl_nl", "ja_jp", "ko_kr", "zh_cn", "zh_tw", "tr_tr", "uk_ua" };
        var orta = new[] { "sv_se", "cs_cz", "hu_hu", "ro_ro", "fi_fi", "da_dk", "nb_no", "el_gr", "bg_bg", "id_id", "th_th", "vi_vn", "ar_sa", "he_il", "hi_in" };
        Assert.Equal(yuksek.OrderBy(x => x), Diller.Tum.Where(d => d.Katman == Katman.Yuksek).Select(d => d.Kod).OrderBy(x => x));
        Assert.Equal(orta.OrderBy(x => x), Diller.Tum.Where(d => d.Katman == Katman.Orta).Select(d => d.Kod).OrderBy(x => x));
        Assert.True(Diller.Tum.Count(d => d.Katman == Katman.Dusuk) >= 20);
    }

    [Fact]
    public void Tablo_TekilKucukHarfKodlar_RtlVeCjkIsaretleri()
    {
        Assert.Equal(Diller.Tum.Count, Diller.Tum.Select(d => d.Kod).Distinct().Count());
        Assert.All(Diller.Tum, d => { Assert.Equal(d.Kod, d.Kod.ToLowerInvariant()); Assert.True(Diller.Dogrula(d.Kod).Gecerli); Assert.NotEmpty(d.IngilizceAd); Assert.NotEmpty(d.YerelAd); });
        Assert.Equal(new[] { "ar_sa", "fa_ir", "he_il" }, Diller.Tum.Where(d => d.Rtl).Select(d => d.Kod).OrderBy(x => x));
        Assert.True(Diller.Bul("ja_jp")!.Cjk && Diller.Bul("ko_kr")!.Cjk && Diller.Bul("zh_cn")!.Cjk);
        Assert.False(Diller.Bul("de_de")!.Cjk);
        Assert.Contains("Japanese", Diller.Bul("ja_jp")!.EkranAdi);
        Assert.Contains("日本語", Diller.Bul("ja_jp")!.EkranAdi);
    }

    [Fact]
    public void DepoVeSozlukYolu_TrGeriUyumlu_DigerleriKodluDir()
    {
        using var g = new Gecici();
        Assert.Equal("store", Diller.Bul("tr_tr")!.DepoKlasoru);
        Assert.Equal("sozluk.md", Diller.Bul("tr_tr")!.SozlukDosyasi);
        Assert.Equal("store-de_de", Diller.Bul("de_de")!.DepoKlasoru);
        Assert.Equal("sozluk.de_de.md", Diller.Bul("de_de")!.SozlukDosyasi);
        Assert.Equal("uslup.de_de.txt", Diller.Bul("de_de")!.UslupDosyasi);
        Assert.Equal("de_de", Diller.Bul("de_de")!.CeviriKodu);
        Assert.Equal("store", Dil.StoreFolder); Assert.Equal("sozluk.md", Dil.GlossaryFile); Assert.Equal("Mod-Translation-tr_tr", Dil.PackPrefix); Assert.Equal("Turkce-Ceviri", Dil.LegacyPackPrefix);
        Dil.Code = "fr_fr";
        Assert.Equal("store-fr_fr", Dil.StoreFolder); Assert.Equal("sozluk.fr_fr.md", Dil.GlossaryFile);
        Assert.EndsWith("store-fr_fr", new Catalog(g.Yol).StoreDir);
    }

    [Fact]
    public void Katalog_HedefDilDeposundanOkur_OrnekHavuzuKarismaz()
    {
        using var g = new Gecici();
        var src = Kaynak.Lang("m", "aaa", "a=Hello\n");
        var tr = new Catalog(g.Yol); tr.Import(tr.Match(src), LangData.Parse("a=Merhaba\n", LangFormat.Lang)!, "1.20.1");
        Dil.Code = "de_de";
        var de = new Catalog(g.Yol); de.Import(de.Match(src), LangData.Parse("a=Hallo\n", LangFormat.Lang)!, "1.20.1");
        Assert.Equal(new[] { "Hallo" }, de.AllPairs().Select(p => p.tr).ToArray());
        Dil.Code = "tr_tr";
        Assert.Equal(new[] { "Merhaba" }, new Catalog(g.Yol).AllPairs().Select(p => p.tr).ToArray());
    }
}

public class SozlukOlusturmaTestleri
{
    const string TrSozluk = "# Türkçe Terim Sözlüğü\n| İngilizce | Türkçe |\n|---|---|\n| Tier | Seviye |\n| Wither | Wither (çevrilmez) |\n" +
                            "| Raid / Raid Den (Pixelmon) | Raid / Raid Yuvası (çevrilmez, Yuva eklenir) |\n| Skyroot, Ambrosium (Aether) | Çevrilmez (özel ad) |\n| Ore | Cevher |\n";

    [Fact]
    public void YoksaIlkKullanimdaOlusur_KorunanAdlarCevrilmezSatirlarindanTuretilir()
    {
        using var g = new Gecici();
        g.Dosya("sozluk.md", TrSozluk);
        Dil.Code = "de_de";
        var yol = Dil.GlossaryPath(g.Yol);
        Assert.EndsWith("sozluk.de_de.md", yol);
        var s = File.ReadAllText(yol);
        Assert.Contains("# Glossary – German (de_de)", s);
        foreach (var ad in new[] { "Wither", "Creeper", "Enderman", "Blaze", "Ghast", "Piglin", "Raid", "Raid Den", "Skyroot", "Ambrosium" })
            Assert.Contains($"| {ad} | {ad} |", s);
        Assert.DoesNotContain("| Tier |", s);       // çevrilebilir terim korunan ad değildir
        Assert.DoesNotContain("| Ore |", s);
        Assert.DoesNotContain("Seviye", s);
    }

    [Fact]
    public void SozlukMevcutsaUzerineYazilmaz_TrIcinHicbirSeyOlusmaz()
    {
        using var g = new Gecici();
        g.Dosya("sozluk.de_de.md", "| English | German |\n|---|---|\n| Ore | Erz |\n");
        Dil.Code = "de_de";
        Dil.GlossaryPath(g.Yol);
        Assert.Contains("| Ore | Erz |", File.ReadAllText(Path.Combine(g.Yol, "sozluk.de_de.md")));
        Dil.Code = "tr_tr";
        Dil.GlossaryPath(g.Yol);
        Assert.False(File.Exists(Path.Combine(g.Yol, "sozluk.md")));   // kullanıcının sozluk.md'sine dokunulmaz / oluşturulmaz
    }

    [Fact]
    public void OtomatikOlusanSozluk_SozlukUyarKorunanAdiZorlar_PromptaGirer()
    {
        using var g = new Gecici();
        Dil.Code = "es_es";
        var yol = Dil.GlossaryPath(g.Yol);
        var kurallar = Otomatik.KurallariCikar(yol);
        Assert.Contains(kurallar, k => k.tr == "Creeper");
        Assert.True(Otomatik.SozlukUyar("Charged Creeper", "Creeper cargado", kurallar));
        Assert.False(Otomatik.SozlukUyar("Charged Creeper", "Enredadera cargada", kurallar));   // korunan ad çevrilemez
        Assert.Contains(CeviriParca.Sozluk(yol), l => l.Contains("| Wither | Wither |"));
        Assert.DoesNotContain(CeviriParca.Sozluk(yol), l => l.Contains("| English |"));   // başlık satırı istemde yok
    }

    [Fact]
    public void TrSozlugundakiKurallarDegismedi()
    {
        using var g = new Gecici();
        var yol = g.Dosya("sozluk.md", TrSozluk);
        Assert.Equal(Path.Combine(g.Yol, "sozluk.md"), Dil.GlossaryPath(g.Yol));
        var k = Otomatik.KurallariCikar(yol);   // Tier, Wither, Ore (+ virgüllü liste satırı); '/' içeren çok-terimli satırlar zorlanmaz
        Assert.True(k.Count >= 3);
        Assert.DoesNotContain(k, x => x.en.ToString().Contains("Raid"));
    }
}

public class IstemTestleri
{
    static List<EksikSatir> Parca(string en = "Hello %s")
    {
        var cat = new Catalog(Path.Combine(Path.GetTempPath(), "tca-yok-" + Guid.NewGuid().ToString("N")[..6]));
        var r = cat.Match(Kaynak.Lang("m", "aaa", "a=" + en + "\n"));
        return Islem.EksikListe(new List<MatchResult> { r });
    }

    [Fact]
    public void Prompt_DilAdiHedefeGore_TurkceKuraliYalnizcaTrTrde()
    {
        using var g = new Gecici();
        var tr = CeviriParca.Prompt(Parca(), null);
        Assert.Contains("from English to Turkish", tr);
        Assert.Contains("\"sen\"", tr);                      // nötr/emir kipi kuralı
        Assert.Contains("imperative", tr);
        Dil.Code = "de_de";
        var de = CeviriParca.Prompt(Parca(), null);
        Assert.Contains("from English to German", de);
        Assert.DoesNotContain("Turkish", de);
        Assert.DoesNotContain("\"sen\"", de);
        Assert.DoesNotContain("Tıkla", de);
        Assert.DoesNotContain("imperative", de);
        Assert.Contains("%1$s", de); Assert.Contains("⟦KEEP: %s⟧", de);
    }

    [Fact]
    public void OtomatikPrompt_DilParametreli_UslupNotuYalnizcaVerilirse()
    {
        using var g = new Gecici();
        var ornek = new List<(string, string)> { ("Sword", "Schwert") };
        Dil.Code = "ja_jp";
        Assert.Contains("English to Japanese", Otomatik.Sistem());
        var p = Otomatik.Prompt(Parca(), null, ornek, false);
        Assert.Contains("English to Japanese", p); Assert.Contains("Sword => Schwert", p);
        Assert.DoesNotContain("Style note", p); Assert.DoesNotContain("Turkish", p);
        Assert.Contains("spaces around placeholders", p);           // CJK notu
        var p2 = Otomatik.Prompt(Parca(), null, ornek, true, "Use short, neutral address; not formal.");
        Assert.Contains("Style note for Japanese: Use short, neutral address; not formal.", p2);
        Assert.Contains("WARNING", p2);
        Dil.Code = "ar_sa";
        Assert.Contains("right to left", Otomatik.Prompt(Parca(), null, ornek, false));
        Dil.Code = "tr_tr";
        var t = Otomatik.Prompt(Parca(), null, ornek, false);
        Assert.Contains("English to Turkish", t); Assert.Contains("\"sen\"", t);
    }

    [Fact]
    public void UslupDosyasi_OkunurYoksaBos()
    {
        using var g = new Gecici();
        Dil.Code = "de_de";
        Assert.Equal("", Dil.StyleNote(g.Yol));
        g.Dosya("uslup.de_de.txt", "# yorum\nDu statt Sie verwenden.\n\nKurz halten.\n");
        Assert.Equal("Du statt Sie verwenden. Kurz halten.", Dil.StyleNote(g.Yol));
    }

    [Fact]
    public void YanitAyristir_YeniVeEskiBicimiKabulEder()
    {
        Assert.Equal("Hallo", Otomatik.YanitAyristir("{\"translations\":[{\"id\":1,\"translation\":\"Hallo\"}]}")[1]);
        Assert.Equal("Merhaba", Otomatik.YanitAyristir("{\"cevaplar\":[{\"id\":1,\"tr\":\"Merhaba\"}]}")[1]);
        foreach (var isaret in new[] { "KORU", "KEEP" })   // eski ve yeni uyarı işareti cevaptan temizlenir
        {
            var (map, _, _) = CeviriParca.ParseReply($"1|Hallo %s  ⟦{isaret}: %s⟧", Parca());
            Assert.Equal("Hallo %s", map.Values.Single().Values["a"]);
        }
    }
}

public class YerTutucuDogrulamaTestleri
{
    [Theory]
    [InlineData("%1$s hit %2$s", "%2$s wurde von %1$s getroffen", true)]    // numaralı: yer değiştirebilir
    [InlineData("%1$s hit %2$s", "%1$s wurde getroffen", false)]            // biri eksik
    [InlineData("%s: %d", "%s: %d Stück", true)]
    [InlineData("%s: %d", "%d: %s", false)]                                 // numarasız dizi sırası korunur
    [InlineData("%s %s", "%s und %s", true)]
    [InlineData("%1$s §a%2$d", "§a%2$d von %1$s", true)]
    [InlineData("<b>Hi</b> %s", "%s <b>Hallo</b>", true)]
    public void Tokens_SiraBagimsizKume_NumarasizSiraKorunur(string en, string tr, bool esit) =>
        Assert.Equal(esit, LangData.Tokens(en) == LangData.Tokens(tr));

    [Theory]
    [InlineData("Energy: %s RF", "‏%s :الطاقة RF‏")]
    [InlineData("Energy: %s RF", "‏الطاقة: %s RF")]
    [InlineData("§aHello %1$s", "‎§a‏مرحبا %1$s")]
    public void Rtl_YonIsaretleriYerTutucuKarsilastirmasiniBozmaz(string en, string tr)
    {
        Assert.Equal(LangData.Tokens(en), LangData.Tokens(tr));
        Assert.True(LangData.HasLetters(tr));
    }

    [Fact]
    public void Rtl_DenetimBasSonYonIsaretlerineVeBoslukFarkinaTakilmaz()
    {
        using var g = new Gecici();
        Dil.Code = "ar_sa";
        var cat = new Catalog(g.Yol);
        var src = Kaynak.Lang("m", "aaa", "a=Energy: %s RF\nb=Tooltip\n");
        cat.Import(cat.Match(src), LangData.Parse("a=‏الطاقة: %s RF‏\nb=تلميح\n", LangFormat.Lang)!, "1.20.1");
        var f = Audit.Run(new List<MatchResult> { cat.Match(src) }, null);
        Assert.DoesNotContain(f, x => x.Kind == Audit.Token);
        Assert.DoesNotContain(f, x => x.Kind == Audit.Spacing);
        Assert.False(MinecraftText.Supported("ar_sa"));   // Latin dışı yazıda piksel genişliği tahmini kapalı
    }
}

public class YerelTestleri
{
    static readonly Regex ArgRx = new(@"\{(\d+)\}", RegexOptions.Compiled);

    [Fact]
    public void VarsayilanIngilizce_EnVeTrAyniAnahtarKumesi()
    {
        Assert.Equal("en", Yerel.Varsayilan);
        var en = Yerel.Anahtarlar("en").OrderBy(x => x).ToList();
        var tr = Yerel.Anahtarlar("tr").OrderBy(x => x).ToList();
        Assert.True(en.Count > 150);
        Assert.Equal(en, tr);
        Assert.Contains(Yerel.Diller, d => d.kod == "en" && d.ad == "English");
        Assert.Contains(Yerel.Diller, d => d.kod == "tr" && d.ad == "Türkçe");
        Assert.Equal("en", Yerel.Diller[0].kod);
    }

    [Fact]
    public void EnVeTr_AyniFormatYerTutuculariniKullanir()
    {
        foreach (var k in Yerel.Anahtarlar("en"))
        {
            var a = ArgRx.Matches(Yerel.Metin("en", k)).Select(m => m.Value).Distinct().OrderBy(x => x);
            var b = ArgRx.Matches(Yerel.Metin("tr", k)).Select(m => m.Value).Distinct().OrderBy(x => x);
            Assert.True(a.SequenceEqual(b), $"anahtar {k}: {{n}} yer tutucuları uyuşmuyor");
        }
    }

    [Fact]
    public void EksikAnahtarIngilizceyeDuser_HicYoksaAnahtarDoner()
    {
        using var g = new Gecici();
        Assert.Equal("Scanning…", Yerel.Metin("de", "scan.running"));        // sözlüğü olmayan dil → İngilizce
        Assert.Equal("totally.unknown.key", Yerel.Metin("tr", "totally.unknown.key"));
        Yerel.Kod = "xx"; Assert.Equal("en", Yerel.Kod);                       // bilinmeyen kod → İngilizce
        Assert.Equal("Scanning…", Yerel.T("scan.running"));
        Yerel.Kod = "tr"; Assert.Equal("Taranıyor…", Yerel.T("scan.running"));
        Assert.Equal("5 kayıt silindi.", Yerel.T("k.msg.deleted", 5));
    }

    [Fact]
    public void Baslangic_KayitliyaGore_YoksaHerZamanIngilizce()
    {
        Assert.Equal("en", Yerel.Baslangic("", "tr"));      // Windows dili izlenmez
        Assert.Equal("en", Yerel.Baslangic("", "en"));
        Assert.Equal("en", Yerel.Baslangic(null, "de"));      // sözlüğü olmayan Windows dili → İngilizce
        Assert.Equal("en", Yerel.Baslangic("en", "tr"));      // kayıtlı seçim Windows dilinden önce gelir
        Assert.Equal("tr", Yerel.Baslangic("tr", "en"));
        Assert.Equal("en", Yerel.Baslangic("zz", "en"));
    }

    [Fact]
    public void DugmeEtiketleri_TrdeEskiMetinlerle_EnDeDogalKisaMetinler()
    {
        Assert.Equal("1   &Tara ve eşleştir", Yerel.Metin("tr", "m.btn.scan"));
        Assert.Equal("2   Otomatik &çevir…", Yerel.Metin("tr", "m.btn.auto"));
        Assert.Equal("3   &Denetle", Yerel.Metin("tr", "m.btn.audit"));
        Assert.Equal("4   Örneğe &kur", Yerel.Metin("tr", "m.btn.install"));
        Assert.Equal("Diğer işle&mler  ▾", Yerel.Metin("tr", "m.btn.more"));
        Assert.Equal("1   &Scan && match", Yerel.Metin("en", "m.btn.scan"));
        Assert.Equal("2   Auto-&translate…", Yerel.Metin("en", "m.btn.auto"));
        Assert.Equal("3   &Audit", Yerel.Metin("en", "m.btn.audit"));
        Assert.Equal("4   &Install to instance", Yerel.Metin("en", "m.btn.install"));
        Assert.StartsWith("&Other actions", Yerel.Metin("en", "m.btn.more"));
    }

    [Fact]
    public void DurumKimligi_HerArayuzDilindeKimligeDoner()
    {
        using var g = new Gecici();
        foreach (var id in new[] { "Hazır", "Kısmi", "Yeni", "Jar'da var", "Gerekmiyor" })
        {
            Yerel.Kod = "en"; Assert.Equal(id, Yerel.DurumKimligi(Yerel.Durum(id)));
            Yerel.Kod = "tr"; Assert.Equal(id, Yerel.DurumKimligi(Yerel.Durum(id)));
        }
        Yerel.Kod = "en";
        Assert.Equal("Ready", Yerel.Durum("Hazır"));
    }

    [Fact]
    public void TumArayuzMetniKodundaKullanilanAnahtarlarlaTanimli()
    {
        // Kaynakta T("...") ile geçen her anahtar İngilizce sözlükte olmalı (yazım hatası → ham anahtar görünür).
        var kok = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(kok);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Source"))) dir = dir.Parent;
        if (dir == null) return;   // kaynak ağacı yoksa (CI dışı) atla
        var rx = new Regex(@"(?:Yerel\.T|\bT)\(""([a-z][\w.]*\.[\w.]+)""", RegexOptions.Compiled);
        var en = Yerel.Anahtarlar("en").ToHashSet();
        var eksik = new List<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(dir.FullName, "Source"), "*.cs").Where(f => !Path.GetFileName(f).StartsWith("Yerel")))
            foreach (Match m in rx.Matches(File.ReadAllText(f)))
                if (!en.Contains(m.Groups[1].Value)) eksik.Add($"{Path.GetFileName(f)}: {m.Groups[1].Value}");
        Assert.Empty(eksik);
    }
}

public class PaketVeOptionsTestleri
{
    static string Mcmeta(string zip)
    {
        using var z = ZipFile.OpenRead(zip);
        using var r = new StreamReader(z.GetEntry("pack.mcmeta")!.Open());
        return r.ReadToEnd();
    }

    static List<MatchResult> Sonuclar(Gecici g, string ceviri)
    {
        var cat = new Catalog(g.Yol);
        var src = Kaynak.Lang("modx", "sha1", "a=Hello\n");
        cat.Import(cat.Match(src), LangData.Parse($"a={ceviri}\n", LangFormat.Lang)!, "1.20.1");
        return new List<MatchResult> { cat.Match(src) };
    }

    [Fact]
    public void PaketAciklamasi_TrGeriUyumlu_DigerleriIngilizceKaliteEtiketi()
    {
        using var g = new Gecici();
        var zip = Path.Combine(g.Yol, "tr.zip");
        Islem.Paketle(Sonuclar(g, "Merhaba"), zip, "1.20.1");
        Assert.Contains("\"description\": \"Türkçe çeviri\"", Mcmeta(zip));

        Dil.KaliteEtiketi = true;   // isteğe bağlı: tr_tr de İngilizce etiketi taşır
        Islem.Paketle(Sonuclar(g, "Merhaba"), zip, "1.20.1");
        Assert.Contains("Machine translation (Turkish) – not reviewed by humans", Mcmeta(zip));
        Dil.KaliteEtiketi = false;

        Dil.Code = "de_de";
        var de = Path.Combine(g.Yol, "de.zip");
        Islem.Paketle(Sonuclar(g, "Hallo"), de, "1.21.1");
        Assert.Contains("Machine translation (German) – not reviewed by humans", Mcmeta(de));
        using var z = ZipFile.OpenRead(de);
        Assert.NotNull(z.GetEntry("assets/modx/lang/de_de.lang"));

        Dil.Code = "zh_cn";
        Assert.Equal("Machine translation (Chinese (Simplified)) – not reviewed by humans", Dil.PaketAciklamasi);
        Assert.Equal("Custom text", ExplicitAciklama(g));
    }

    static string ExplicitAciklama(Gecici g)
    {
        var zip = Path.Combine(g.Yol, "x.zip");
        Islem.Paketle(Sonuclar(g, "x"), zip, "1.20.1", "Custom text");
        return Regex.Match(Mcmeta(zip), "\"description\": \"([^\"]*)\"").Groups[1].Value;
    }

    [Theory]
    [InlineData("tr_tr")] [InlineData("de_de")] [InlineData("ja_jp")] [InlineData("ar_sa")]
    public void OptionsTxt_DilKoduHedefDileGoreYazilir(string kod)
    {
        using var g = new Gecici();
        Dil.Code = kod;
        var oyun = Path.Combine(g.Yol, "oyun"); Directory.CreateDirectory(oyun);
        File.WriteAllText(Path.Combine(oyun, "options.txt"), "lang:en_us\nresourcePacks:[]\n");
        Prism.EnableTurkish(oyun, $"{Dil.PackPrefix}-1.zip", true);
        var s = File.ReadAllText(Path.Combine(oyun, "options.txt"));
        Assert.Contains($"lang:{kod}", s);
        Assert.Contains($"file/{Dil.PackPrefix}-1.zip", s);
        Assert.DoesNotContain("lang:en_us", s);
    }
}
