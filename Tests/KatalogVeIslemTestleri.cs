using System.IO.Compression;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class KatalogTestleri : IDisposable
{
    readonly Gecici g = new();
    public void Dispose() => g.Dispose();

    Catalog Kat() => new(g.Yol);

    static MatchResult Cevir(Catalog cat, LangSource s, string trLang, string mc = "1.20.1")
    {
        var r = cat.Match(s);
        cat.Import(r, LangData.Parse(trLang, s.Format)!, mc);
        return cat.Match(s);
    }

    [Fact]
    public void Import_GecerliSatiriKabulEder_YerTutucuHatalisiniReddeder()
    {
        var cat = Kat();
        var s = Kaynak.Lang("m", "aaa", "a=Hello %s\nb=Open\n");
        var r = cat.Match(s);
        var (kabul, red, _) = cat.Import(r, LangData.Parse("a=Merhaba\nb=Aç\n", LangFormat.Lang)!, "1.20.1");
        Assert.Equal((1, 1), (kabul, red));
        Assert.Equal("Aç", r.Tr["b"]);          // nesne güncellenir
        Assert.Equal(new[] { "a" }, r.Missing);
    }

    [Fact]
    public void Match_AyniSha1deHazir_DegisenSurumdeSurumFarkiniRaporlar()
    {
        var cat = Kat();
        Cevir(cat, Kaynak.Lang("m", "aaa", "a=Hello\nb=World\nd=Gone\n"), "a=Merhaba\nb=Dünya\nd=Gitti\n");
        var yeni = cat.Match(Kaynak.Lang("m", "bbb", "a=Hello\nb=Planet\nc=Brand new\n"));
        Assert.Equal("Merhaba", yeni.Tr["a"]);
        Assert.Equal(new[] { "b", "c" }, yeni.Missing);
        Assert.Equal(1, yeni.Changed);   // b: metni değişti
        Assert.Equal(1, yeni.Added);     // c: yeni anahtar
        Assert.Equal(1, yeni.Removed);   // d: silindi
        Assert.Equal("Kısmi", yeni.Status);
    }

    [Fact]
    public void Match_JardaTurkceOlanVeNotrSatirlarEksikSayilmaz()
    {
        var cat = Kat();
        var s = Kaynak.Lang("m", "aaa", "a=Hello\nb=%d\nc=World\n");
        s.JarTr = LangData.Parse("a=Selam\n", LangFormat.Lang);
        var r = cat.Match(s);
        Assert.Equal(1, r.FromJar);
        Assert.Equal(1, r.Neutral);
        Assert.Equal(new[] { "c" }, r.Missing);
    }

    [Fact]
    public void Update_YerTutucuyuBozanDuzenlemeyiReddeder()
    {
        var cat = Kat();
        var r = Cevir(cat, Kaynak.Lang("m", "aaa", "a=Hello %s\n"), "a=Merhaba %s\n");
        Assert.Equal((0, 1), Assert.IsType<(int, int, List<string>)>(cat.Update(r, new() { ["a"] = "Merhaba" }, "1.20.1")).ToTuple2());
        var (kabul, _, _) = cat.Update(r, new() { ["a"] = "Selam %s" }, "1.20.1");
        Assert.Equal(1, kabul);
        Assert.Equal("Selam %s", cat.Match(Kaynak.Lang("m", "aaa", "a=Hello %s\n")).Tr["a"]);
    }

    [Fact]
    public void RemoveKeys_SatiriTekrarEksikYapar()
    {
        var cat = Kat();
        var s = Kaynak.Lang("m", "aaa", "a=Hello\nb=World\n");
        Cevir(cat, s, "a=Merhaba\nb=Dünya\n");
        Assert.Equal(1, cat.RemoveKeys("m", new[] { ("a", "Hello") }));
        Assert.Equal(new[] { "a" }, cat.Match(s).Missing);
    }

    [Fact]
    public void OrtakMetin_BaskaAdAlanindaCevrilmisAyniMetniOnerir()
    {
        var cat = Kat();
        Cevir(cat, Kaynak.Lang("foo", "1", "item.name=Iron Ingot\n"), "item.name=Demir Külçesi\n");
        var bar = cat.Match(Kaynak.Lang("bar", "2", "other.name=Iron Ingot\n"));
        var oneri = Islem.OrtakOneriler(new List<MatchResult> { bar }, cat);
        var o = Assert.Single(oneri);
        Assert.Equal("Demir Külçesi", o.tr);
    }

    [Fact]
    public void Tutarsizlik_AyniMetninFarkliCevirileriniBulur()
    {
        var cat = Kat();
        Cevir(cat, Kaynak.Lang("foo", "1", "a=Iron Ingot\n"), "a=Demir Külçesi\n");
        Cevir(cat, Kaynak.Lang("bar", "2", "b=Iron Ingot\n"), "b=Demir Çubuk\n");
        var t = Assert.Single(Tutarsizlik.Bul(cat));
        Assert.Equal(2, t.Ceviriler.Count);
    }

    [Fact]
    public void Hedefdil_AyriKatalogKlasoruKullanir_DosyaAdiDilKodudur()
    {
        Dil.Code = "de_de";
        var cat = Kat();
        Assert.EndsWith("store-de_de", cat.StoreDir);
        var s = Kaynak.Lang("m", "aaa", "a=Hello\n");
        cat.Import(cat.Match(s), LangData.Parse("a=Hallo\n", LangFormat.Lang)!, "1.20.1");
        Assert.True(File.Exists(Path.Combine(cat.StoreDir, "m", "aaa", "de_de.lang")));
        Dil.Code = "tr_tr";
        Assert.Equal(new[] { "a" }, Kat().Match(s).Missing);   // Türkçe katalog etkilenmedi
    }

    [Fact]
    public void YedekGeriYukle_DosyaSayisiKorunur_ZipSlipEngellenir()
    {
        var cat = Kat();
        Cevir(cat, Kaynak.Lang("m", "aaa", "a=Hello\n"), "a=Merhaba\n");
        var zip = Path.Combine(g.Yol, "y.zip");
        var n = KatalogYonetim.Backup(cat, zip);
        Assert.True(n >= 3);
        var hedef = new Catalog(Path.Combine(g.Yol, "hedef"));
        var (eklenen, atlanan) = KatalogYonetim.Restore(hedef, zip, false);
        Assert.Equal((n, 0), (eklenen, atlanan));
        Assert.Equal((0, n), KatalogYonetim.Restore(hedef, zip, false));   // ikinci kez: hepsi atlanır

        var kotu = Path.Combine(g.Yol, "kotu.zip");
        using (var z = ZipFile.Open(kotu, ZipArchiveMode.Create))
            using (var w = new StreamWriter(z.CreateEntry("../kacak.txt").Open())) w.Write("x");
        var (e2, a2) = KatalogYonetim.Restore(hedef, kotu, true);
        Assert.Equal((0, 1), (e2, a2));
        Assert.False(File.Exists(Path.Combine(g.Yol, "hedef", "kacak.txt")));
        Assert.False(File.Exists(Path.Combine(g.Yol, "kacak.txt")));
    }

    [Fact]
    public void OtomatikYedek_OnDakikaIcindeTekrarAlinmaz_Katalog_BosIseAlinmaz()
    {
        var cat = Kat();
        Assert.Null(KatalogYonetim.AutoBackup(cat));          // boş katalog
        Cevir(cat, Kaynak.Lang("m", "aaa", "a=Hello\n"), "a=Merhaba\n");
        var ilk = KatalogYonetim.AutoBackup(cat);
        Assert.NotNull(ilk);
        Assert.True(File.Exists(ilk));
        Assert.Null(KatalogYonetim.AutoBackup(cat));          // 10 dakika dolmadı
    }

    [Fact]
    public void Liste_MetaVeSayilariOkur()
    {
        var cat = Kat();
        Cevir(cat, Kaynak.Lang("m", "aaa", "a=Hello\nb=World\n"), "a=Merhaba\n");
        var e = Assert.Single(KatalogYonetim.Entries(cat));
        Assert.Equal((2, 1), (e.Keys, e.Translated));
        Assert.Equal("1.20.1", e.Mc);
    }
}

static class TupleYardim
{
    public static (int, int) ToTuple2(this (int a, int b, List<string> n) t) => (t.a, t.b);
}

public class IslemTestleri : IDisposable
{
    readonly Gecici g = new();
    public void Dispose() => g.Dispose();

    [Theory]
    [InlineData("1.12.2", 3)]
    [InlineData("1.16.1", 5)]
    [InlineData("1.16.5", 6)]
    [InlineData("1.18.2", 8)]
    [InlineData("1.19.2", 9)]
    [InlineData("1.19.3", 12)]
    [InlineData("1.19.4", 13)]
    [InlineData("1.20.1", 15)]
    [InlineData("1.20.4", 22)]
    [InlineData("1.20.6", 32)]
    [InlineData("1.21.1", 34)]
    [InlineData("1.21.4", 46)]
    [InlineData("1.21.8", 64)]
    [InlineData("26.1", 97)]
    [InlineData("26.3", 97)]
    public void PackFormat_SurumeGore(string v, int beklenen) => Assert.Equal(beklenen, PackFormats.For(v));

    [Fact]
    public void YeniSurumSemasi_26x_LegacyDegildirVePackMcmetaAralikYazar()
    {
        Assert.False(PackFormats.LegacyPackNames("26.3"));
        Assert.True(PackFormats.Yeni("26.1"));
        Assert.False(PackFormats.Yeni("1.21.8"));
        var cat = new Catalog(g.Yol);
        var s = Kaynak.Lang("m", "aaa", "a=Hello\n");
        cat.Import(cat.Match(s), LangData.Parse("a=Merhaba\n", LangFormat.Lang)!, "26.3");
        var zip = Path.Combine(g.Yol, "p26.zip");
        Islem.Paketle(new List<MatchResult> { cat.Match(s) }, zip, "26.3");
        using var z = ZipFile.OpenRead(zip);
        using var r = new StreamReader(z.GetEntry("pack.mcmeta")!.Open());
        var t = r.ReadToEnd();
        Assert.Contains("\"pack_format\": 97", t);
        Assert.Contains("\"min_format\": 97", t);
        Assert.Contains("\"max_format\": 120", t);
    }

    [Fact]
    public void Oncelik_EsyaAdlariUzunMetinlerdenOnceGelir()
    {
        Assert.True(Islem.Priority("item.iron.name", "Iron") < Islem.Priority("gui.title", "Title"));
        Assert.True(Islem.Priority("gui.title", "Title") < Islem.Priority("misc.hello", "Hi"));
        Assert.True(Islem.Priority("misc.hello", "Hi") < Islem.Priority("misc.long", new string('x', 200)));
    }

    [Fact]
    public void Oncelik_UzunMetinAnahtariNeOlursaOlsunEnSonaGelir_KisaMetinOnceKalirMetninUzunuSonra()
    {
        var uzun = new string('x', 200);
        Assert.Equal(3, Islem.Priority("patchouli.guide.page.1", uzun));          // "guide" içindeki "gui" artık öne almaz
        Assert.Equal(3, Islem.Priority("config.mekanism.longdesc", uzun));
        Assert.Equal(1, Islem.Priority("gui.title", "Title"));
        Assert.Equal(2, Islem.Priority("gui.title", new string('x', 100)));        // UI ama uzunca: kısa/orta sınıfın arkasına
        var cat = new Catalog(g.Yol);
        var s = Kaynak.Lang("m", "aaa", $"tooltip.long={uzun}\nitem.a.name=Iron\nmisc.short=Hi\nmisc.mid={new string('y', 120)}\n");
        var sira = Islem.EksikListe(new List<MatchResult> { cat.Match(s) }).Select(x => x.Key).ToList();
        Assert.Equal(new[] { "item.a.name", "misc.short", "misc.mid", "tooltip.long" }, sira);
    }

    [Fact]
    public void Paketle_LangDosyasiVePackMcmetaYazar_SnbtKaynaklariPaketeGirmez()
    {
        var cat = new Catalog(g.Yol);
        var s = Kaynak.Lang("m", "aaa", "a=Hello\n");
        cat.Import(cat.Match(s), LangData.Parse("a=Merhaba\n", LangFormat.Lang)!, "1.20.1");
        var snbt = Kaynak.Lang("ftbquests", "bbb", "{\"x\":\"Hello\"}", LangFormat.Json);
        snbt.Kind = SourceKind.SnbtInline;
        var res = new List<MatchResult> { cat.Match(s), new() { Src = snbt, Tr = new() { ["x"] = "Selam" } } };
        var zip = Path.Combine(g.Yol, "p.zip");
        Assert.Equal(1, Islem.Paketle(res, zip, "1.20.1"));
        using var z = ZipFile.OpenRead(zip);
        Assert.NotNull(z.GetEntry("assets/m/lang/tr_tr.lang"));
        Assert.Null(z.GetEntry("assets/ftbquests/lang/tr_tr.json"));
        using var r = new StreamReader(z.GetEntry("pack.mcmeta")!.Open());
        Assert.Contains("\"pack_format\": 15", r.ReadToEnd());
    }

    [Fact]
    public void Paketle_JarIciPatchouliKitabiniKaynakPaketineEkler()
    {
        var mods = Path.Combine(g.Yol, "mods"); Directory.CreateDirectory(mods);
        using (var z = ZipFile.Open(Path.Combine(mods, "foo.jar"), ZipArchiveMode.Create))
        {
            void Ekle(string ad, string icerik) { using var w = new StreamWriter(z.CreateEntry(ad).Open()); w.Write(icerik); }
            Ekle("assets/foo/patchouli_books/guide/en_us/entries/e.json", "{\"name\":\"Iron Basics\",\"pages\":[{\"type\":\"patchouli:text\",\"text\":\"Smelt $(item)iron$().\"}]}");
        }
        var cat = new Catalog(Path.Combine(g.Yol, "kat"));
        var res = Islem.Tara(mods, cat, null, false);
        var r = Assert.Single(res);
        Assert.Equal(SourceKind.PatchouliJson, r.Src.Kind);
        var tr = new LangData(LangFormat.Json);
        foreach (var k in r.Src.En!.Keys) tr.Set(k, r.Src.En.Values[k].Replace("Iron Basics", "Demir").Replace("Smelt", "Erit").Replace("iron", "demir"));
        cat.Import(r, tr, "1.20.1");
        var zipYol = Path.Combine(g.Yol, "p.zip");
        Islem.Paketle(Islem.Tara(mods, cat, null, false), zipYol, "1.20.1");
        using var pz = ZipFile.OpenRead(zipYol);
        var e = pz.GetEntry("assets/foo/patchouli_books/guide/tr_tr/entries/e.json");
        Assert.NotNull(e);
        using var rd = new StreamReader(e!.Open());
        var s = rd.ReadToEnd();
        Assert.Contains("\"name\":\"Demir\"", s);
        Assert.Contains("Erit $(item)demir$()", s);
    }

    [Fact]
    public void FtbQuests_TaraCevirGorevDosyasiUret_OzgunDosyaDegismez()
    {
        var oyun = Path.Combine(g.Yol, "game");
        var quests = Path.Combine(oyun, "config", "ftbquests", "quests");
        var ch = g.Dosya("game/config/ftbquests/quests/chapters/c.snbt",
            "{\n\tid: \"AAAA\"\n\ttitle: \"Getting Started\"\n\tquests: [{ id: \"BBBB\" title: \"Gather &aWood&r\" x: 1.0d }]\n}");
        var oz = File.ReadAllText(ch);
        var src = JarScanner.ScanFtbQuests(oyun).Single();
        Assert.Equal(SourceKind.SnbtInline, src.Kind);
        var cat = new Catalog(Path.Combine(g.Yol, "kat"));
        var r = cat.Match(src);
        Assert.Equal(2, r.Missing.Count);
        var tr = new LangData(LangFormat.Json);
        foreach (var k in src.En!.Keys) tr.Set(k, src.En.Values[k].Replace("Getting Started", "Başlangıç").Replace("Gather", "Topla").Replace("Wood", "Odun"));
        Assert.Equal(2, cat.Import(r, tr, "1.20.1").accepted);
        var cikti = Path.Combine(g.Yol, "cikti");
        var (dosya, metin) = Islem.GorevCiktisi(new List<MatchResult> { cat.Match(src) }, cikti);
        Assert.Equal((1, 2), (dosya, metin));
        var yeni = File.ReadAllText(Path.Combine(cikti, "chapters", "c.snbt"));
        Assert.Contains("title: \"Başlangıç\"", yeni);
        Assert.Contains("title: \"Topla &aOdun&r\"", yeni);
        Assert.Contains("x: 1.0d", yeni);
        Assert.Equal(oz, File.ReadAllText(ch));
    }

    [Fact]
    public void FtbQuests_BolunmusDilKlasoru_MevcutTurkceyiEksikSaymaz_EksikleriYazar()
    {
        var oyun = Path.Combine(g.Yol, "game");
        g.Dosya("game/config/ftbquests/quests/lang/en_us/chapters/a.snbt", "{\n\tquest.A1.title: \"Wood\"\n\tquest.A2.title: \"Stone\"\n}");
        g.Dosya("game/config/ftbquests/quests/lang/en_us/chapter.snbt", "{\n\tchapter.C1.title: \"Start\"\n}");
        g.Dosya("game/config/ftbquests/quests/lang/tr_tr/chapters/a.snbt", "{\n\tquest.A1.title: \"Odun\"\n}");   // yalnızca A1 çevrilmiş
        var src = JarScanner.ScanFtbQuests(oyun).Single();
        Assert.Equal(SourceKind.SnbtLang, src.Kind);
        var cat = new Catalog(Path.Combine(g.Yol, "kat"));
        var r = cat.Match(src);
        Assert.Equal(1, r.FromJar);                                   // A1 hazır
        Assert.Equal(2, r.Missing.Count);                             // A2 ve C1
        var tr = new LangData(LangFormat.Json);
        tr.Set("chapters/a.snbt::quest.A2.title", "Taş"); tr.Set("chapter.snbt::chapter.C1.title", "Başla");
        Assert.Equal(2, cat.Import(r, tr, "1.21.1").accepted);
        var cikti = Path.Combine(g.Yol, "cikti");
        Islem.GorevCiktisi(new List<MatchResult> { cat.Match(src) }, cikti);
        var a = File.ReadAllText(Path.Combine(cikti, "lang", "tr_tr", "chapters", "a.snbt"));
        Assert.Contains("quest.A2.title: \"Taş\"", a);
        Assert.Contains("quest.A1.title: \"Wood\"", a);                // çevrilmemiş (zaten tr_tr'de var) satır İngilizce kalır; özgün tr dosyası ayrıca korunur
        Assert.Contains("\"Başla\"", File.ReadAllText(Path.Combine(cikti, "lang", "tr_tr", "chapter.snbt")));
    }

    [Fact]
    public void CeviriParca_PromptVeYanitDonguSayiyaGoreEslesir()
    {
        var cat = new Catalog(g.Yol);
        var s = Kaynak.Lang("m", "aaa", "a=Hello %s\nb=Open\n");
        var r = cat.Match(s);
        var parca = Islem.EksikListe(new List<MatchResult> { r }).ToList();
        var prompt = CeviriParca.Prompt(parca, null);
        Assert.Contains("⟦KEEP: %s⟧", prompt);
        var (map, okunan, bilinmeyen) = CeviriParca.ParseReply("1|Merhaba %s  ⟦KORU: %s⟧\n2|Aç\n9|yok\nçöp satır", parca);   // 1 = a, 2 = b
        Assert.Equal((2, 1), (okunan, bilinmeyen));
        Assert.Equal("Merhaba %s", map[r].Values["a"]);
        Assert.Equal("Aç", map[r].Values["b"]);
    }
}

public class PrismVeAuditTestleri : IDisposable
{
    readonly Gecici g = new();
    public void Dispose() => g.Dispose();

    [Fact]
    public void PaketiEtkinlestirVeKaldir_DigerPaketlereDokunmaz()
    {
        var oyun = Path.Combine(g.Yol, "oyun");
        Directory.CreateDirectory(Path.Combine(oyun, "resourcepacks"));
        File.WriteAllText(Path.Combine(oyun, "options.txt"), "lang:en_us\nresourcePacks:[\"vanilla\",\"file/Baska.zip\"]\nfov:70.0\n");
        File.WriteAllText(Path.Combine(oyun, "resourcepacks", "Baska.zip"), "x");
        File.WriteAllText(Path.Combine(oyun, "resourcepacks", "Turkce-Ceviri-1.zip"), "x");
        Prism.EnableTurkish(oyun, "Turkce-Ceviri-1.zip", true);
        var o = File.ReadAllText(Path.Combine(oyun, "options.txt"));
        Assert.Contains("lang:tr_tr", o);
        Assert.Contains("file/Turkce-Ceviri-1.zip", o);
        Assert.Contains("fov:70.0", o);
        Assert.True(File.Exists(Path.Combine(oyun, "options.txt.bak")));

        Assert.Equal(1, Prism.RemovePacks(oyun, true));
        o = File.ReadAllText(Path.Combine(oyun, "options.txt"));
        Assert.Contains("lang:en_us", o);
        Assert.DoesNotContain("Turkce-Ceviri", o);
        Assert.Contains("file/Baska.zip", o);
        Assert.True(File.Exists(Path.Combine(oyun, "resourcepacks", "Baska.zip")));
    }

    [Fact]
    public void EskiSurumlerdePaketAdiFileOnEkiOlmadanYazilir_KaldirmaIkisiniDeTemizler()
    {
        Assert.True(PackFormats.LegacyPackNames("1.12.2"));
        Assert.False(PackFormats.LegacyPackNames("1.13.2"));
        Assert.False(PackFormats.LegacyPackNames("1.20.1"));
        var oyun = Path.Combine(g.Yol, "eski");
        g.Dosya("eski/options.txt", "lang:en_us\nresourcePacks:[\"Baska.zip\"]\n");
        Prism.EnableTurkish(oyun, "Turkce-Ceviri-1.zip", true, legacyNames: true);
        var o = File.ReadAllText(Path.Combine(oyun, "options.txt"));
        Assert.Contains("resourcePacks:[\"Baska.zip\",\"Turkce-Ceviri-1.zip\"]", o);
        Assert.DoesNotContain("file/", o);
        Prism.RemovePacks(oyun, true);
        o = File.ReadAllText(Path.Combine(oyun, "options.txt"));
        Assert.Contains("resourcePacks:[\"Baska.zip\"]", o);
        Assert.Contains("lang:en_us", o);
    }

    [Fact]
    public void OyunCalisiyorMu_KilitliLogDosyasindanAnlar()
    {
        var oyun = Path.Combine(g.Yol, "oyun");
        Assert.False(Prism.IsRunning(oyun));                       // log yok
        var log = g.Dosya("oyun/logs/latest.log", "x");
        Assert.False(Prism.IsRunning(oyun));                       // log var, kilitli değil
        using var kilit = new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(Prism.IsRunning(oyun));                        // başka süreç gibi kilitli
    }

    static List<MatchResult> Sonuc(string key, string en, string tr)
    {
        var cat = new Catalog(Path.Combine(Path.GetTempPath(), "tca-audit-" + Guid.NewGuid().ToString("N")[..6]));
        var s = Kaynak.Lang("m", "aaa", $"{key}={en}\n");
        cat.Import(cat.Match(s), LangData.Parse($"{key}={tr}\n", LangFormat.Lang)!, "1.20.1");
        // yer tutucu denetimini sınamak için Import'u atlayıp doğrudan Tr'ye yaz
        var r = cat.Match(s);
        if (r.Tr.Count == 0) r.Tr[key] = tr;
        return new List<MatchResult> { r };
    }

    [Fact]
    public void Denetim_BozukKarakterIngilizceKalmisVeUzunMetniBulur()
    {
        var kinds = (string key, string en, string tr) => Audit.Run(Sonuc(key, en, tr), null).Select(f => f.Kind).ToList();
        Assert.Contains(Audit.Mojibake, kinds("a", "Stored", "Depolandı".Replace("ı", "Ä±")));
        Assert.Contains(Audit.Untranslated, kinds("a", "Sneak and right-click to store", "Sneak and right-click to store"));
        Assert.Contains(Audit.TooLong, kinds("a", "Open the chest", "Sandığı açmak için üzerine sağ tıklayarak hemen açabilirsiniz"));
        Assert.Contains(Audit.Token, kinds("a", "Hello %s", "Merhaba"));
        Assert.Empty(kinds("a", "Open", "Aç"));
    }

    [Fact]
    public void Denetim_YaziTasmasi_ArayuzAnahtarlarindaDahaDuyarli_CjkDillerdeKapali()
    {
        var f = Audit.Run(Sonuc("gui.button.cancel", "Cancel", "İptal etmek istiyorum"), null);
        Assert.Contains(f, x => x.Kind == Audit.Overflow);
        Assert.DoesNotContain(Audit.Run(Sonuc("misc.x", "Cancel", "Vazgeç"), null), x => x.Kind == Audit.Overflow);
        Dil.Code = "ja_jp";
        Assert.DoesNotContain(Audit.Run(Sonuc("gui.button.cancel", "Cancel", "İptal etmek istiyorum"), null), x => x.Kind == Audit.Overflow);
    }

    [Fact]
    public void MinecraftYaziGenisligi()
    {
        Assert.Equal(2, MinecraftText.Width("i"));
        Assert.Equal(24, MinecraftText.Width("Hello"));            // 6+6+3+3+6
        Assert.Equal(MinecraftText.Width("Hi"), MinecraftText.Width("§aHi"));   // renk kodu sayılmaz
        Assert.Equal(MinecraftText.Width("Hello"), MinecraftText.Width("Hi\nHello"));   // en geniş satır
        Assert.Null(MinecraftText.Overflow("gui.x", "Cancel", "Cancel"));
        Assert.NotNull(MinecraftText.Overflow("gui.x", "Cancel", "İptal etmek istiyorum"));
        Assert.False(MinecraftText.Supported("zh_cn"));
        Assert.True(MinecraftText.Supported("tr_tr"));
    }
}
