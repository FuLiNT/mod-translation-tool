using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class PaylasimTestleri
{
    const string Sha1A = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string Sha1B = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    const string Sha1C = "cccccccccccccccccccccccccccccccccccccccc";

    static readonly string EnA = "{\n  \"item.a.sword\": \"Mystic Sword of Wonders\",\n  \"item.a.bow\": \"Hunter's Longbow\",\n  \"msg.a.hello\": \"Hello %s, welcome!\",\n  \"msg.a.same\": \"Wither\"\n}";
    static readonly string TrA = "{\n  \"item.a.sword\": \"Gizemli Harikalar Kılıcı\",\n  \"item.a.bow\": \"Avcı Uzun Yayı\",\n  \"msg.a.hello\": \"Merhaba %s, hoş geldin!\",\n  \"msg.a.same\": \"Wither\"\n}";

    /// <summary>Kataloğa doğrudan (yerel yerleşimle) bir kayıt yazar.</summary>
    static void Kayit(string katKok, string ns, string sha, string en, string tr, string? lisans, string modid = "m")
    {
        var d = Path.Combine(katKok, Dil.StoreFolder, ns, sha);
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "en_us.json"), en, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(d, Dil.Code + ".json"), tr, new UTF8Encoding(false));
        var meta = new Dictionary<string, object> { ["jar"] = ns + ".jar", ["modid"] = modid, ["surum"] = "1", ["mc"] = "1.20.1", ["tarih"] = "2026-01-01", ["anahtar"] = 1, ["cevrilen"] = 1 };
        if (lisans != null) meta["lisans"] = lisans;
        File.WriteAllText(Path.Combine(d, "meta.json"), JsonSerializer.Serialize(meta), new UTF8Encoding(false));
    }

    static string Jar(string yol, Dictionary<string, string> dosyalar)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
        if (File.Exists(yol)) File.Delete(yol);
        using var z = ZipFile.Open(yol, ZipArchiveMode.Create);
        foreach (var (ad, ic) in dosyalar)
        {
            using var w = new StreamWriter(z.CreateEntry(ad).Open(), new UTF8Encoding(false));
            w.Write(ic);
        }
        return yol;
    }

    static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    /// <summary>Geçerli manifestli paylaşım zip'i üretir (ad alanı dosyaları ham metin olarak verilir).</summary>
    static string Paylasim(string yol, Dictionary<string, string> dosyalar, int? satir = null, string dil = "tr_tr", Action<ZipArchive>? ekstra = null)
    {
        int toplam = 0;
        foreach (var ic in dosyalar.Values) using (var doc = JsonDocument.Parse(ic)) toplam += doc.RootElement.GetProperty("girdiler").EnumerateObject().Count();
        var ozet = string.Join(",", dosyalar.Select(x => $"\"{x.Key}\":\"{Hex(SHA256.HashData(Encoding.UTF8.GetBytes(x.Value)))}\""));
        var man = $"{{\"bicimSurumu\":1,\"dil\":\"{dil}\",\"olusturma\":\"2026-01-01T00:00:00Z\",\"aracSurumu\":\"1.0.0\",\"motor\":\"test\",\"makineCevirisi\":true,\"toplamAdAlani\":{dosyalar.Count},\"toplamSatir\":{satir ?? toplam},\"dosyalar\":{{{ozet}}}}}";
        using var z = ZipFile.Open(yol, ZipArchiveMode.Create);
        void Ekle(string ad, string ic) { using var w = new StreamWriter(z.CreateEntry(ad).Open(), new UTF8Encoding(false)); w.Write(ic); }
        Ekle("manifest.json", man);
        foreach (var (ad, ic) in dosyalar) Ekle(ad, ic);
        ekstra?.Invoke(z);
        return yol;
    }

    static string NsJson(string sha, params (string k, string en, string t)[] satirlar) =>
        "{\"modid\":\"m\",\"jarSha1\":\"" + sha + "\",\"lisans\":\"MIT\",\"girdiler\":{" +
        string.Join(",", satirlar.Select(s => $"{JsonSerializer.Serialize(s.k)}:{{\"h\":\"{PaylasimKatalogu.HashEn(s.en)}\",\"t\":{JsonSerializer.Serialize(s.t)}}}")) + "}}";

    static string ZipMetni(string zip)
    {
        var sb = new StringBuilder();
        using var z = ZipFile.OpenRead(zip);
        foreach (var e in z.Entries) { using var r = new StreamReader(e.Open(), Encoding.UTF8); sb.Append(e.FullName).Append('\n').Append(r.ReadToEnd()); }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ lisans

    static ZipArchive Bellek(Dictionary<string, string> dosyalar)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var (ad, ic) in dosyalar) { using var w = new StreamWriter(z.CreateEntry(ad).Open(), new UTF8Encoding(false)); w.Write(ic); }
        ms.Position = 0;
        return new ZipArchive(ms, ZipArchiveMode.Read);
    }

    [Fact]
    public void Lisans_ModsToml_FabricQuiltMcmodVeBilinmiyor()
    {
        using (var z = Bellek(new() { ["META-INF/mods.toml"] = "modLoader=\"javafml\"\nlicense=\"MIT\"\n[[mods]]\nmodId=\"x\"\n" })) Assert.Equal("MIT", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["META-INF/neoforge.mods.toml"] = "license = 'Apache-2.0'\n" })) Assert.Equal("Apache-2.0", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["fabric.mod.json"] = "{\"id\":\"x\",\"license\":\"LGPL-3.0-only\"}" })) Assert.Equal("LGPL-3.0-only", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["fabric.mod.json"] = "{\"id\":\"x\",\"license\":[\"MIT\",\"CC0-1.0\"]}" })) Assert.Equal("MIT, CC0-1.0", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["quilt.mod.json"] = "{\"quilt_loader\":{\"metadata\":{\"license\":{\"id\":\"MPL-2.0\",\"url\":\"x\"}}}}" })) Assert.Equal("MPL-2.0", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["mcmod.info"] = "[{\"modid\":\"x\",\"version\":\"1\"}]" })) Assert.Equal("bilinmiyor", JarLisans.Oku(z));
        using (var z = Bellek(new() { ["x.txt"] = "-" })) Assert.Equal("bilinmiyor", JarLisans.Oku(z));
    }

    [Theory]
    [InlineData("MIT", true)] [InlineData("Apache-2.0", true)] [InlineData("BSD-3-Clause", true)] [InlineData("LGPL-3.0-only", true)]
    [InlineData("GNU General Public License v3", true)] [InlineData("AGPL-3.0", true)] [InlineData("MPL-2.0", true)] [InlineData("CC0-1.0", true)]
    [InlineData("CC-BY-4.0", true)] [InlineData("Unlicense", true)] [InlineData("ISC", true)]
    [InlineData("All Rights Reserved", false)] [InlineData("ARR", false)] [InlineData("bilinmiyor", false)] [InlineData("", false)]
    [InlineData("Custom license", false)] [InlineData("CC-BY-NC-ND-4.0", false)] [InlineData("Permit", false)]
    public void Lisans_IzinliListe(string lisans, bool beklenen) => Assert.Equal(beklenen, JarLisans.Izinli(lisans));

    [Fact]
    public void JarTaramasi_LisansiOkurVeMetaJsonaYazar_YerleskeUyumlu()
    {
        using var g = new Gecici();
        Jar(Path.Combine(g.Yol, "game", "mods", "a.jar"), new() { ["assets/a/lang/en_us.json"] = EnA, ["META-INF/mods.toml"] = "license=\"MIT\"\n[[mods]]\nmodId=\"a\"\nversion=\"1.0\"\n" });
        var cat = new Catalog(Path.Combine(g.Yol, "kat"));
        var res = Islem.Tara(Path.Combine(g.Yol, "game", "mods"), cat);
        var r = res.Single();
        Assert.Equal("MIT", r.Src.Lisans);
        var tr = LangData.Parse(TrA, LangFormat.Json)!;
        cat.Import(r, tr, "1.20.1");
        var dir = Path.Combine(g.Yol, "kat", "store", "a", r.Src.Sha1);
        Assert.True(File.Exists(Path.Combine(dir, "en_us.json")) && File.Exists(Path.Combine(dir, "tr_tr.json")) && File.Exists(Path.Combine(dir, "meta.json")));
        using var meta = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "meta.json")));
        Assert.Equal("MIT", meta.RootElement.GetProperty("lisans").GetString());
        Assert.Equal("a", meta.RootElement.GetProperty("modid").GetString());
    }

    [Fact]
    public void LisansGuncelle_EskiMetaJsonaLisansEkler()
    {
        using var g = new Gecici();
        var jar = Jar(Path.Combine(g.Yol, "game", "mods", "a.jar"), new() { ["assets/a/lang/en_us.json"] = EnA, ["fabric.mod.json"] = "{\"id\":\"a\",\"license\":\"MPL-2.0\"}" });
        var sha = ShaCache.Get(jar);
        var kat = Path.Combine(g.Yol, "kat");
        Kayit(kat, "a", sha, EnA, TrA, null, "a");
        Kayit(kat, "a", Sha1B, EnA, TrA, null, "a");   // aynı modun eski sürümü: modid ile eşleşir
        Kayit(kat, "z", Sha1C, EnA, TrA, null, "zzz");   // jar'ı yok
        var (up, jars, none) = PaylasimKatalogu.LisansGuncelle(Path.Combine(g.Yol, "game", "mods"), new Catalog(kat));
        Assert.Equal(2, up); Assert.Equal(1, jars); Assert.Equal(1, none);
        using var m = JsonDocument.Parse(File.ReadAllText(Path.Combine(kat, "store", "a", sha, "meta.json")));
        Assert.Equal("MPL-2.0", m.RootElement.GetProperty("lisans").GetString());
        Assert.False(JsonDocument.Parse(File.ReadAllText(Path.Combine(kat, "store", "z", Sha1C, "meta.json"))).RootElement.TryGetProperty("lisans", out _));
    }

    // ------------------------------------------------------------------ dışa aktarma

    static string KaynakKatalog(Gecici g)
    {
        var kat = Path.Combine(g.Yol, "kaynak");
        Kayit(kat, "a", Sha1A, EnA, TrA, "MIT", "moda");
        Kayit(kat, "b", Sha1B, "{\"x\":\"Secret Words Here\"}", "{\"x\":\"Gizli Sözler Burada\"}", "All Rights Reserved", "modb");
        Kayit(kat, "c", Sha1C, "{\"y\":\"Unknown Thing\"}", "{\"y\":\"Bilinmeyen Şey\"}", null, "modc");
        return kat;
    }

    [Fact]
    public void DisaAktar_VarsayilanIzinli_IngilizceMetinYok_AtlananlarRaporlanir()
    {
        using var g = new Gecici();
        var kat = KaynakKatalog(g);
        var zip = Path.Combine(g.Yol, "cikis.zip");
        var r = PaylasimKatalogu.DisaAktar(kat, zip, false, null, "gemma3:12b", true);
        Assert.Equal(1, r.AdAlani); Assert.Equal(3, r.Satir); Assert.Equal(1, r.AynıMetin);   // "Wither" = "Wither" İngilizce kopyası yazılmaz
        Assert.Equal(2, r.AtlananAdAlani);
        Assert.Contains(r.Atlananlar, x => x.ns == "b" && x.lisans == "All Rights Reserved");
        Assert.Contains(r.Atlananlar, x => x.ns == "c" && x.lisans == "bilinmiyor");
        Assert.True(r.ZipBoyut > 0);

        var metin = ZipMetni(zip);
        foreach (var en in new[] { "Mystic Sword of Wonders", "Hunter's Longbow", "Hello %s", "welcome", "Wither", "Secret Words", "Unknown Thing" })
            Assert.DoesNotContain(en, metin);
        Assert.Contains("Gizemli Harikalar Kılıcı", metin);
        Assert.Contains(PaylasimKatalogu.HashEn("Mystic Sword of Wonders"), metin);
        Assert.Equal(32, PaylasimKatalogu.HashEn("x").Length);
        Assert.NotEqual(PaylasimKatalogu.HashEn("x"), PaylasimKatalogu.HashEn("x "));   // boşluklar olduğu gibi

        var (man, dosyalar) = PaylasimKatalogu.Oku(zip);
        Assert.Equal("tr_tr", man.Dil); Assert.Equal("gemma3:12b", man.Motor); Assert.True(man.MakineCevirisi); Assert.Equal(3, man.ToplamSatir);
        Assert.Equal("a/" + Sha1A + ".json", dosyalar.Single().Yol);
        Assert.Equal("MIT", dosyalar.Single().Lisans); Assert.Equal("1.20.1", dosyalar.Single().Mc); Assert.Equal("moda", dosyalar.Single().ModId);
    }

    [Fact]
    public void DisaAktar_AnahtarIngilizceCumleyse_AnahtarHashlenir_VeIceAktarCalisir()
    {
        using var g = new Gecici();
        var kat = Path.Combine(g.Yol, "k");
        var en = "{\"Open the Secret Door\":\"Open the Secret Door\",\"Closing time is near\":\"The Closing time is near\"}";
        var tr = "{\"Open the Secret Door\":\"Gizli Kapıyı Aç\",\"Closing time is near\":\"Kapanış vakti yakın\"}";
        Kayit(kat, "p", Sha1A, en, tr, "MIT");
        var zip = Path.Combine(g.Yol, "p.zip");
        PaylasimKatalogu.DisaAktar(kat, zip);
        var metin = ZipMetni(zip);
        Assert.DoesNotContain("Secret Door", metin); Assert.DoesNotContain("Closing time", metin);
        Assert.Contains("~" + PaylasimKatalogu.HashEn("Open the Secret Door"), metin);

        var mods = Path.Combine(g.Yol, "game", "mods");
        Jar(Path.Combine(mods, "p.jar"), new() { ["assets/p/lang/en_us.json"] = en });
        var hedef = Path.Combine(g.Yol, "hedef"); Directory.CreateDirectory(hedef);
        var r = PaylasimKatalogu.IceAktar(hedef, zip, mods, false);
        Assert.Equal(2, r.Eklenen);
        Assert.Equal("Gizli Kapıyı Aç", Islem.Tara(mods, new Catalog(hedef)).Single().Tr["Open the Secret Door"]);
    }

    [Fact]
    public void DisaAktar_Hepsi_UyariVerir_NsFiltresiCalisir()
    {
        using var g = new Gecici();
        var kat = KaynakKatalog(g);
        var r = PaylasimKatalogu.DisaAktar(kat, Path.Combine(g.Yol, "h.zip"), true);
        Assert.Equal(3, r.AdAlani); Assert.Empty(r.Atlananlar);
        Assert.Contains(r.Uyarilar, u => u.Contains("WARNING"));
        var r2 = PaylasimKatalogu.DisaAktar(kat, Path.Combine(g.Yol, "h2.zip"), true, new[] { "b" });
        Assert.Equal(1, r2.AdAlani);
    }

    [Fact]
    public void DisaAktar_KatalogaYazmaz_YerelDosyalarDegismez()
    {
        using var g = new Gecici();
        var kat = KaynakKatalog(g);
        string Imza() => string.Join("|", Directory.GetFiles(kat, "*", SearchOption.AllDirectories).OrderBy(x => x).Select(f => f + new FileInfo(f).Length + File.GetLastWriteTimeUtc(f).Ticks));
        var once = Imza();
        PaylasimKatalogu.DisaAktar(kat, Path.Combine(g.Yol, "o.zip"), true);
        Assert.Equal(once, Imza());
    }

    [Fact]
    public void DisaAktar_DigerDil_StoreDilKlasoru()
    {
        using var g = new Gecici();
        Dil.Code = "de_de";
        var kat = Path.Combine(g.Yol, "k");
        Kayit(kat, "a", Sha1A, EnA, TrA, "MIT");
        Assert.True(Directory.Exists(Path.Combine(kat, "store-de_de")));
        var r = PaylasimKatalogu.DisaAktar(kat, Path.Combine(g.Yol, "d.zip"));
        Assert.Equal(1, r.AdAlani);
        Assert.Equal("de_de", PaylasimKatalogu.Oku(Path.Combine(g.Yol, "d.zip")).manifest.Dil);
        Dil.Code = "tr_tr";
        Assert.Equal(0, PaylasimKatalogu.DisaAktar(kat, Path.Combine(g.Yol, "t.zip")).AdAlani);   // tr_tr deposu boş
    }

    // ------------------------------------------------------------------ doğrulama

    [Fact]
    public void Dogrulama_BozukZipManifestVeOzetReddedilir()
    {
        using var g = new Gecici();
        var iyi = Paylasim(Path.Combine(g.Yol, "iyi.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "Hello world", "Merhaba dünya")) });
        Assert.Single(PaylasimKatalogu.Oku(iyi).dosyalar);

        var cop = Path.Combine(g.Yol, "cop.zip"); File.WriteAllText(cop, "bu bir zip değil");
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(cop));
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(Path.Combine(g.Yol, "yok.zip")));

        // manifest yok
        var mY = Path.Combine(g.Yol, "my.zip");
        using (var z = ZipFile.Open(mY, ZipArchiveMode.Create)) { using var w = new StreamWriter(z.CreateEntry("a/" + Sha1A + ".json").Open()); w.Write(NsJson(Sha1A, ("k", "x", "y"))); }
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(mY));

        // içerik değiştirilmiş: özet uyuşmaz
        var degis = Path.Combine(g.Yol, "degis.zip");
        File.Copy(iyi, degis);
        using (var z = ZipFile.Open(degis, ZipArchiveMode.Update))
        {
            z.GetEntry("a/" + Sha1A + ".json")!.Delete();
            using var w = new StreamWriter(z.CreateEntry("a/" + Sha1A + ".json").Open()); w.Write(NsJson(Sha1A, ("k", "Hello world", "KÖTÜ")));
        }
        var ex = Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(degis));
        Assert.Contains("Digest", ex.Message);

        // satır sayısı manifestle uyuşmuyor, bilinmeyen dil, ekstra dosya
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(Paylasim(Path.Combine(g.Yol, "s.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", "y")) }, satir: 5)));
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(Paylasim(Path.Combine(g.Yol, "d.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", "y")) }, dil: "../kotu")));
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(Paylasim(Path.Combine(g.Yol, "e.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", "y")) },
            ekstra: z => { using var w = new StreamWriter(z.CreateEntry("a/calistir.exe").Open()); w.Write("MZ"); })));
    }

    [Fact]
    public void Sinirlar_YolGecisiZipBombasiDosyaSayisiVeUzunMetin()
    {
        using var g = new Gecici();
        // yol geçişi
        var yg = Paylasim(Path.Combine(g.Yol, "yg.zip"), new() { ["../a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", "y")) });
        Assert.Contains("Unsafe", Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(yg)).Message);
        var yg2 = Paylasim(Path.Combine(g.Yol, "yg2.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", "y")) },
            ekstra: z => { using var w = new StreamWriter(z.CreateEntry("a\\..\\x.json").Open()); w.Write("{}"); });
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(yg2));

        // zip bombası: çok büyük açılmış boyut / yüksek sıkıştırma oranı
        var bomba = Path.Combine(g.Yol, "bomba.zip");
        using (var z = ZipFile.Open(bomba, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(z.CreateEntry("manifest.json").Open())) w.Write("{}");
            using var s = z.CreateEntry("a/" + Sha1A + ".json", CompressionLevel.SmallestSize).Open();
            var blok = new byte[1024 * 1024];
            for (int i = 0; i < 70; i++) s.Write(blok);   // 70 MB sıfır: KB'lara sıkışır
        }
        Assert.True(new FileInfo(bomba).Length < 2 * 1024 * 1024);
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(bomba));

        // çok fazla dosya
        var cok = Path.Combine(g.Yol, "cok.zip");
        using (var z = ZipFile.Open(cok, ZipArchiveMode.Create))
            for (int i = 0; i <= PaylasimKatalogu.MaxDosyaSayisi; i++) z.CreateEntry($"n{i}/{Sha1A}.json");
        Assert.Contains("Too many", Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(cok)).Message);

        // tek metin uzunluğu
        var uzun = Paylasim(Path.Combine(g.Yol, "uzun.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("k", "x", new string('a', PaylasimKatalogu.MaxMetinUzunlugu + 1))) });
        Assert.Contains("too long", Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(uzun)).Message);

        // geçersiz hash
        var hh = Paylasim(Path.Combine(g.Yol, "hh.zip"), new() { ["a/" + Sha1A + ".json"] = "{\"modid\":\"m\",\"jarSha1\":\"" + Sha1A + "\",\"girdiler\":{\"k\":{\"h\":\"zz\",\"t\":\"y\"}}}" });
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.Oku(hh));
    }

    // ------------------------------------------------------------------ içe aktarma

    static string KullaniciMods(Gecici g, string enJson)
    {
        var mods = Path.Combine(g.Yol, "game", "mods");
        Jar(Path.Combine(mods, "a.jar"), new() { ["assets/a/lang/en_us.json"] = enJson, ["META-INF/mods.toml"] = "license=\"MIT\"\n[[mods]]\nmodId=\"a\"\n" });
        return mods;
    }

    [Fact]
    public void IceAktar_HashEslesmesi_EslesenEklenir_MetniDegisenAtlanir()
    {
        using var g = new Gecici();
        var zip = Path.Combine(g.Yol, "p.zip");
        PaylasimKatalogu.DisaAktar(KaynakKatalog(g), zip);

        // kullanıcının jar'ında "bow" metni değişmiş (örn. yeni sürüm), diğerleri aynı
        var enKullanici = EnA.Replace("Hunter's Longbow", "Hunter's Longbow II");
        var mods = KullaniciMods(g, enKullanici);
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);
        var r = PaylasimKatalogu.IceAktar(hedef, zip, mods, false);
        Assert.Equal(2, r.Eklenen);          // sword + hello
        Assert.Equal(2, r.Eslesen);
        Assert.Equal(1, r.MetinDegismis);    // bow
        Assert.Equal(0, r.Reddedilen);
        // kataloğa yerel yerleşimle yazıldı ve Match artık bulur
        var cat = new Catalog(hedef);
        var m = Islem.Tara(mods, cat).Single();
        Assert.Equal("Gizemli Harikalar Kılıcı", m.Tr["item.a.sword"]);
        Assert.Equal("Merhaba %s, hoş geldin!", m.Tr["msg.a.hello"]);
        Assert.DoesNotContain("item.a.bow", m.Tr.Keys);
        Assert.Contains("MIT", File.ReadAllText(Directory.GetFiles(Path.Combine(hedef, "store", "a"), "meta.json", SearchOption.AllDirectories).Single()));
    }

    [Fact]
    public void IceAktar_YerTutucuUyusmazligiReddedilir()
    {
        using var g = new Gecici();
        var zip = Paylasim(Path.Combine(g.Yol, "p.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A,
            ("msg.a.hello", "Hello %s, welcome!", "Merhaba, hoş geldin!"),            // %s eksik
            ("item.a.sword", "Mystic Sword of Wonders", "Gizemli Kılıç")) });
        var mods = KullaniciMods(g, EnA);
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);
        var r = PaylasimKatalogu.IceAktar(hedef, zip, mods, false);
        Assert.Equal(1, r.Reddedilen); Assert.Equal(1, r.Eklenen); Assert.Equal(2, r.Eslesen);
        var m = Islem.Tara(mods, new Catalog(hedef)).Single();
        Assert.DoesNotContain("msg.a.hello", m.Tr.Keys);
        Assert.Contains("msg.a.hello", m.Missing);
    }

    [Fact]
    public void IceAktar_SozlukZorlamasiVarsaAykiriSatirReddedilir()
    {
        using var g = new Gecici();
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);
        File.WriteAllText(Path.Combine(hedef, "sozluk.md"), "| İngilizce | Türkçe |\n|---|---|\n| Sword | Kılıç |\n", new UTF8Encoding(false));
        var zip = Paylasim(Path.Combine(g.Yol, "p.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("item.a.sword", "Mystic Sword of Wonders", "Gizemli Hançer")) });
        var r = PaylasimKatalogu.IceAktar(hedef, zip, KullaniciMods(g, EnA), false);
        Assert.Equal(1, r.Reddedilen); Assert.Equal(0, r.Eklenen);
    }

    [Fact]
    public void IceAktar_Deneme_HicbirSeyYazmaz_YedekBile()
    {
        using var g = new Gecici();
        var zip = Path.Combine(g.Yol, "p.zip");
        PaylasimKatalogu.DisaAktar(KaynakKatalog(g), zip);
        var mods = KullaniciMods(g, EnA);
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);
        Kayit(hedef, "baska", Sha1C, "{\"q\":\"Other Text\"}", "{\"q\":\"Başka Metin\"}", "MIT");   // dolu katalog: yedek alınırdı
        string Imza() => string.Join("|", Directory.GetFileSystemEntries(hedef, "*", SearchOption.AllDirectories).OrderBy(x => x).Select(f => f + (File.Exists(f) ? new FileInfo(f).Length + "/" + File.GetLastWriteTimeUtc(f).Ticks : "")));
        var once = Imza();
        var r = PaylasimKatalogu.IceAktar(hedef, zip, mods, true);
        Assert.True(r.Deneme); Assert.Equal(3, r.Eklenen); Assert.Equal(3, r.Eslesen);
        Assert.Equal(once, Imza());
        Assert.False(Directory.Exists(Path.Combine(hedef, "yedekler")));
        // gerçek çalıştırma otomatik yedek alır
        var r2 = PaylasimKatalogu.IceAktar(hedef, zip, mods, false);
        Assert.Equal(3, r2.Eklenen);
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(hedef, "yedekler"), "otomatik-tr_tr-*.zip"));
    }

    [Fact]
    public void IceAktar_BozukPaylasimKataloguDegistirmez_DilUyusmazligiReddedilir()
    {
        using var g = new Gecici();
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);
        var mods = KullaniciMods(g, EnA);
        var cop = Path.Combine(g.Yol, "cop.zip"); File.WriteAllText(cop, "xx");
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef, cop, mods, false));
        Assert.Empty(Directory.GetFileSystemEntries(hedef));

        var de = Paylasim(Path.Combine(g.Yol, "de.zip"), new() { ["a/" + Sha1A + ".json"] = NsJson(Sha1A, ("item.a.sword", "Mystic Sword of Wonders", "Mystisches Schwert")) }, dil: "de_de");
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef, de, mods, false));   // seçili dil tr_tr
        var r = PaylasimKatalogu.IceAktar(hedef, de, mods, false, dilManifestten: true);        // --dil verilmediyse manifestin dili
        Assert.Equal("de_de", Dil.Code); Assert.Equal(1, r.Eklenen);
        Assert.True(Directory.Exists(Path.Combine(hedef, "store-de_de", "a")));
        Assert.False(Directory.Exists(Path.Combine(hedef, "store")));
    }

    sealed class SahteHandler : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, HttpResponseMessage> yanit;
        public List<Uri> Istekler { get; } = new();
        public SahteHandler(Func<HttpRequestMessage, HttpResponseMessage> yanit) { this.yanit = yanit; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { Istekler.Add(request.RequestUri!); return Task.FromResult(yanit(request)); }
    }

    [Fact]
    public void IceAktar_Url_YalnizcaHttps_IndirmeSonrasiAyniDogrulama()
    {
        using var g = new Gecici();
        var zip = Path.Combine(g.Yol, "p.zip");
        PaylasimKatalogu.DisaAktar(KaynakKatalog(g), zip);
        var bayt = File.ReadAllBytes(zip);
        var mods = KullaniciMods(g, EnA);
        var hedef = Path.Combine(g.Yol, "hedefkat"); Directory.CreateDirectory(hedef);

        var h0 = new SahteHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bayt) });
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef, "http://example.test/p.zip", mods, false, handler: h0));
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef, "ftp://example.test/p.zip", mods, false, handler: h0).ToString());
        Assert.Empty(h0.Istekler);   // https dışı hiçbir istek gitmez

        var h1 = new SahteHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bayt) });
        var r = PaylasimKatalogu.IceAktar(hedef, "https://example.test/p.zip", mods, false, handler: h1);
        Assert.Equal(3, r.Eklenen);
        Assert.Equal("https", h1.Istekler.Single().Scheme);

        // bozuk indirme reddedilir, hata kodu da
        var hedef2 = Path.Combine(g.Yol, "hedefkat2"); Directory.CreateDirectory(hedef2);
        var h2 = new SahteHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 }) });
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef2, "https://example.test/x.zip", mods, false, handler: h2));
        var h3 = new SahteHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Throws<PaylasimHata>(() => PaylasimKatalogu.IceAktar(hedef2, "https://example.test/x.zip", mods, false, handler: h3));
        Assert.Empty(Directory.GetFileSystemEntries(hedef2));
    }
}
