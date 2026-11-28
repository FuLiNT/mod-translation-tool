using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>Jar içinden mod lisansını okur ve paylaşım politikasına göre "izinli" olup olmadığını söyler.</summary>
public static class JarLisans
{
    public const string Bilinmiyor = "bilinmiyor";

    static string? Metin(ZipArchive z, string ad)
    {
        var e = z.GetEntry(ad);
        if (e == null || e.Length > 4 * 1024 * 1024) return null;
        using var s = e.Open();
        using var r = new StreamReader(s, new UTF8Encoding(false), true);
        return r.ReadToEnd().TrimStart('\uFEFF');
    }

    static string Birlestir(JsonElement v)
    {
        switch (v.ValueKind)
        {
            case JsonValueKind.String: return v.GetString() ?? "";
            case JsonValueKind.Array: return string.Join(", ", v.EnumerateArray().Select(Birlestir).Where(x => x.Length > 0));
            case JsonValueKind.Object:
                foreach (var n in new[] { "id", "name", "spdx" })
                    if (v.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String) return p.GetString() ?? "";
                return "";
            default: return "";
        }
    }

    static readonly JsonDocumentOptions Gevsek = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>fabric.mod.json / quilt.mod.json / mods.toml / neoforge.mods.toml / mcmod.info; bulunamazsa "bilinmiyor".</summary>
    public static string Oku(ZipArchive z)
    {
        try
        {
            var t = Metin(z, "fabric.mod.json");
            if (t != null)
            {
                using var doc = JsonDocument.Parse(t, Gevsek);
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("license", out var l))
                { var s = Birlestir(l).Trim(); if (s.Length > 0) return s; }
            }
        }
        catch { }
        try
        {
            var t = Metin(z, "quilt.mod.json");
            if (t != null)
            {
                using var doc = JsonDocument.Parse(t, Gevsek);
                if (doc.RootElement.TryGetProperty("quilt_loader", out var ql) && ql.TryGetProperty("metadata", out var md) && md.TryGetProperty("license", out var l))
                { var s = Birlestir(l).Trim(); if (s.Length > 0) return s; }
            }
        }
        catch { }
        foreach (var ad in new[] { "META-INF/mods.toml", "META-INF/neoforge.mods.toml" })
        {
            try
            {
                var t = Metin(z, ad);
                if (t == null) continue;
                var m = Regex.Match(t, "(?m)^\\s*license\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')");
                var s = (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
                if (m.Success && s.Length > 0) return s;
            }
            catch { }
        }
        try
        {
            var t = Metin(z, "mcmod.info");
            if (t != null)
            {
                var m = Regex.Match(t, "\"license\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (m.Success && m.Groups[1].Value.Trim().Length > 0) return m.Groups[1].Value.Trim();
            }
        }
        catch { }
        return Bilinmiyor;
    }

    static readonly Regex[] Izinliler =
    {
        new(@"\bmit\b", RegexOptions.IgnoreCase), new(@"apache", RegexOptions.IgnoreCase), new(@"\bbsd", RegexOptions.IgnoreCase),
        new(@"gpl|general public license", RegexOptions.IgnoreCase), new(@"\bmpl|mozilla public", RegexOptions.IgnoreCase),
        new(@"\bcc0", RegexOptions.IgnoreCase), new(@"\bcc[- ]by(?!.*\b(?:nd|nc)\b)", RegexOptions.IgnoreCase),
        new(@"unlicense", RegexOptions.IgnoreCase), new(@"\bisc\b", RegexOptions.IgnoreCase)
    };

    static readonly Regex Yasak = new(@"^\s*(all[ _-]*rights[ _-]*reserved|arr)\b", RegexOptions.IgnoreCase);

    /// <summary>Varsayılan paylaşım politikası: yalnızca bilinen izinli açık kaynak lisansları (MIT, Apache, BSD, GPL ailesi, MPL, CC0, CC-BY, Unlicense, ISC).</summary>
    public static bool Izinli(string? lisans)
    {
        if (string.IsNullOrWhiteSpace(lisans) || lisans.Trim().Equals(Bilinmiyor, StringComparison.OrdinalIgnoreCase)) return false;
        if (Yasak.IsMatch(lisans)) return false;
        return Izinliler.Any(r => r.IsMatch(lisans));
    }
}

public sealed class PaylasimHata : Exception { public PaylasimHata(string m) : base(m) { } }

public sealed class PaylasimDosya
{
    public string Yol = "", Ns = "", ModId = "", JarSha1 = "", Mc = "", Lisans = "";
    public List<(string key, string h, string t)> Girdiler = new();
}

public sealed class PaylasimManifest
{
    public int BicimSurumu;
    public string Dil = "", Olusturma = "", AracSurumu = "", Motor = "";
    public bool MakineCevirisi;
    public int ToplamSatir, ToplamAdAlani;
    public Dictionary<string, string> Dosyalar = new(StringComparer.Ordinal);
}

public sealed class DisaRapor
{
    public int AdAlani, Satir, AtlananAdAlani, AynıMetin, HataliSatir;
    public long ZipBoyut;
    public List<(string mod, string lisans, string ns)> Atlananlar = new();
    public List<string> Uyarilar = new();
}

public sealed class IceRapor
{
    public bool Deneme;
    public int PaketSatir, Eslesen, Eklenen, Reddedilen, MetinDegismis, Bulunmayan;
    public List<string> Satirlar = new();
}

/// <summary>
/// Paylaşılabilir, YALNIZCA hash + çeviri içeren katalog biçimi (.zip). İngilizce metin asla yazılmaz:
/// her satır için İngilizce metnin SHA-256 özetinin ilk 16 baytı (hex) saklanır; içe aktarırken kullanıcının kendi jar'larındaki
/// İngilizce metnin özetiyle eşleşirse çeviri uygulanır.
/// </summary>
public static class PaylasimKatalogu
{
    public const int BicimSurumu = 1;
    public const int MaxDosyaSayisi = 20000;          // zip içindeki dosya sayısı
    public const long MaxTekDosya = 64L * 1024 * 1024;   // açılmış tek dosya
    public const long MaxToplamAcilmis = 768L * 1024 * 1024;
    public const long MaxZipBoyutu = 400L * 1024 * 1024;  // sıkıştırılmış zip / indirme
    public const int MaxMetinUzunlugu = 20000;           // tek çeviri metni
    public const int MaxAnahtarUzunlugu = 600;
    public const long MaxToplamSatir = 3_000_000;
    const long SikistirmaOraniSiniri = 250;              // zip bombası: açılmış/sıkıştırılmış oranı (1 MB üstü dosyalarda)

    static readonly Regex NsRx = new(@"^[A-Za-z0-9_.+\- ]{1,100}$", RegexOptions.Compiled);
    static readonly Regex ShaRx = new(@"^[0-9a-f]{40}$", RegexOptions.Compiled);
    static readonly Regex HashRx = new(@"^[0-9a-f]{32}$", RegexOptions.Compiled);
    static readonly Regex DosyaRx = new(@"^([^/\\:]+)/([0-9a-f]{40})\.json$", RegexOptions.Compiled);
    static readonly JsonSerializerOptions Girintili = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static string ToHex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    /// <summary>İngilizce metnin (UTF-8, boşluklar olduğu gibi) SHA-256 özetinin ilk 16 baytı, 32 hex karakter.</summary>
    public static string HashEn(string en) => ToHex(SHA256.HashData(Encoding.UTF8.GetBytes(en))[..16]);

    /// <summary>
    /// Bazı modlar anahtar olarak düz İngilizce cümle kullanır (anahtar = İngilizce metin). Böyle anahtarlar (boşluk içeren ya da metne eşit olanlar)
    /// İngilizce metni sızdırmasın diye "~" + hash olarak yazılır; içe aktarırken aynı dönüşüm uygulanır.
    /// </summary>
    public static string AnahtarBicimi(string key, string en) =>
        key.Length > 0 && key[0] != '~' && (key == en || key.Any(char.IsWhiteSpace)) ? "~" + HashEn(key) : key;

    static bool ExtAdAlani(string ns) => ns.StartsWith("patchouli-", StringComparison.OrdinalIgnoreCase) || ns is "ftbquests" or "ftbquests-lang" or "betikler";

    static string Tr(string s) => s.Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant();

    // ---------------------------------------------------------------- dışa aktarma

    static string MetaOku(string dir, string alan)
    {
        try
        {
            var p = Path.Combine(dir, "meta.json");
            if (!File.Exists(p)) return "";
            using var doc = JsonDocument.Parse(File.ReadAllText(p, Encoding.UTF8));
            return doc.RootElement.TryGetProperty(alan, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        }
        catch { return ""; }
    }

    public static DisaRapor DisaAktar(string katalogKok, string cikisZip, bool tumLisanslar = false, IEnumerable<string>? adAlanlari = null,
        string motor = "", bool makineCevirisi = true, Action<string>? log = null)
    {
        var cat = new Catalog(katalogKok);
        var rapor = new DisaRapor();
        var filtre = adAlanlari?.Select(x => x.Trim()).Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dosyalar = new List<(string yol, byte[] veri)>();
        var utf8 = new UTF8Encoding(false);
        foreach (var e in KatalogYonetim.Entries(cat))
        {
            if (filtre != null && filtre.Count > 0 && !filtre.Contains(e.Ns)) continue;
            var lisans = MetaOku(e.Dir, "lisans"); if (lisans.Length == 0) lisans = JarLisans.Bilinmiyor;
            var modAdi = e.Jar.Length > 0 ? e.Jar : e.ModId.Length > 0 ? e.ModId : e.Ns;
            if (!NsRx.IsMatch(e.Ns) || e.Ns.Contains("..") || !ShaRx.IsMatch(e.Sha1))
            { rapor.Uyarilar.Add($"? [{e.Ns}/{e.Sha1}]: unsupported name"); rapor.AtlananAdAlani++; continue; }
            if (!tumLisanslar && !JarLisans.Izinli(lisans))
            { rapor.Atlananlar.Add((modAdi, lisans, e.Ns)); rapor.AtlananAdAlani++; continue; }

            var en = Catalog.LoadAny(e.Dir, "en_us"); var tr = Catalog.LoadAny(e.Dir, Dil.Code);
            if (en == null || tr == null) continue;
            bool ext = ExtAdAlani(e.Ns);
            using var ms = new MemoryStream();
            int satir = 0;
            using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                w.WriteStartObject();
                w.WriteString("modid", e.ModId); w.WriteString("jarSha1", e.Sha1);
                if (e.Mc.Length > 0) w.WriteString("mc", e.Mc);
                w.WriteString("lisans", lisans);
                w.WriteStartObject("girdiler");
                foreach (var k in tr.Keys)
                {
                    if (!en.Values.TryGetValue(k, out var ev)) continue;
                    var tv = tr.Values[k];
                    if (string.IsNullOrWhiteSpace(tv) || k.Length > MaxAnahtarUzunlugu || tv.Length > MaxMetinUzunlugu) continue;
                    if (tv == ev) { rapor.AynıMetin++; continue; }                 // çeviri = İngilizce kopya: İngilizce metin sızmasın
                    if (LangData.Tokens(ev, ext) != LangData.Tokens(tv, ext)) { rapor.HataliSatir++; continue; }
                    w.WriteStartObject(AnahtarBicimi(k, ev)); w.WriteString("h", HashEn(ev)); w.WriteString("t", tv); w.WriteEndObject();
                    satir++;
                }
                w.WriteEndObject(); w.WriteEndObject();
            }
            if (satir == 0) continue;
            dosyalar.Add(($"{e.Ns}/{e.Sha1}.json", ms.ToArray()));
            rapor.AdAlani++; rapor.Satir += satir;
        }

        var manifest = new JsonObject
        {
            ["bicimSurumu"] = BicimSurumu,
            ["dil"] = Dil.Code,
            ["olusturma"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["aracSurumu"] = typeof(PaylasimKatalogu).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
            ["motor"] = motor,
            ["makineCevirisi"] = makineCevirisi,
            ["toplamAdAlani"] = rapor.AdAlani,
            ["toplamSatir"] = rapor.Satir,
        };
        var ozet = new JsonObject();
        foreach (var (yol, veri) in dosyalar) ozet[yol] = ToHex(SHA256.HashData(veri));
        manifest["dosyalar"] = ozet;

        var dizin = Path.GetDirectoryName(Path.GetFullPath(cikisZip));
        if (!string.IsNullOrEmpty(dizin)) Directory.CreateDirectory(dizin);
        if (File.Exists(cikisZip)) File.Delete(cikisZip);
        using (var z = ZipFile.Open(cikisZip, ZipArchiveMode.Create))
        {
            void Ekle(string ad, byte[] v) { using var s = z.CreateEntry(ad, CompressionLevel.SmallestSize).Open(); s.Write(v); }
            Ekle("manifest.json", utf8.GetBytes(manifest.ToJsonString(Girintili)));
            foreach (var (yol, veri) in dosyalar) Ekle(yol, veri);
        }
        rapor.ZipBoyut = new FileInfo(cikisZip).Length;
        if (tumLisanslar) rapor.Uyarilar.Add("WARNING: --lisans=hepsi exports every mod regardless of license. You are responsible for checking the licenses.");
        return rapor;
    }

    // ---------------------------------------------------------------- okuma / doğrulama

    static byte[] SinirliOku(ZipArchiveEntry e, long sinir)
    {
        using var s = e.Open();
        using var ms = new MemoryStream();
        var buf = new byte[81920]; int n; long toplam = 0;
        while ((n = s.Read(buf, 0, buf.Length)) > 0)
        {
            toplam += n;
            if (toplam > sinir) throw new PaylasimHata($"'{e.FullName}' exceeds the size limit.");
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    static string Yazi(JsonElement o, string ad) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(ad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    /// <summary>Zip'i güvenle açar: boyut/yol/bomba sınırları, manifest ve SHA-256 özetleri doğrulanır. Bozuksa <see cref="PaylasimHata"/> fırlatır.</summary>
    public static (PaylasimManifest manifest, List<PaylasimDosya> dosyalar) Oku(string zipYolu)
    {
        try
        {
            if (!File.Exists(zipYolu)) throw new PaylasimHata("File not found: " + zipYolu);
            if (new FileInfo(zipYolu).Length > MaxZipBoyutu) throw new PaylasimHata("The file is too large.");
            using var z = ZipFile.OpenRead(zipYolu);
            return Oku(z);
        }
        catch (PaylasimHata) { throw; }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or FormatException or NotSupportedException or InvalidOperationException)
        { throw new PaylasimHata("Corrupt or unsupported share file: " + ex.Message); }
    }

    static (PaylasimManifest, List<PaylasimDosya>) Oku(ZipArchive z)
    {
        if (z.Entries.Count > MaxDosyaSayisi) throw new PaylasimHata("Too many files in the archive.");
        long toplam = 0; ZipArchiveEntry? manEntry = null; var nsEntries = new List<ZipArchiveEntry>();
        foreach (var e in z.Entries)
        {
            var ad = e.FullName;
            if (ad.EndsWith('/')) continue;
            if (ad.Contains("..") || ad.Contains('\\') || ad.StartsWith('/') || ad.Contains(':') || ad.Any(char.IsControl))
                throw new PaylasimHata($"Unsafe path in archive: {ad}");
            if (e.Length > MaxTekDosya) throw new PaylasimHata($"'{ad}' is too large when extracted.");
            if (e.Length > 1024 * 1024 && e.Length / Math.Max(1, e.CompressedLength) > SikistirmaOraniSiniri) throw new PaylasimHata($"'{ad}' looks like a zip bomb.");
            toplam += e.Length;
            if (toplam > MaxToplamAcilmis) throw new PaylasimHata("The archive is too large when extracted.");
            if (ad == "manifest.json") { manEntry = e; continue; }
            var m = DosyaRx.Match(ad);
            if (!m.Success || !NsRx.IsMatch(m.Groups[1].Value)) throw new PaylasimHata($"Unexpected file in archive: {ad}");
            nsEntries.Add(e);
        }
        if (manEntry == null) throw new PaylasimHata("manifest.json is missing.");

        var man = new PaylasimManifest();
        using (var doc = JsonDocument.Parse(SinirliOku(manEntry, 32 * 1024 * 1024)))
        {
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) throw new PaylasimHata("manifest.json is invalid.");
            man.BicimSurumu = r.TryGetProperty("bicimSurumu", out var bs) && bs.TryGetInt32(out var bsv) ? bsv : 0;
            if (man.BicimSurumu != BicimSurumu) throw new PaylasimHata($"Unsupported format version: {man.BicimSurumu}.");
            man.Dil = Yazi(r, "dil");
            var dg = Diller.Dogrula(man.Dil);
            if (!dg.Gecerli) throw new PaylasimHata("Unknown target language in manifest: " + man.Dil);
            man.Dil = dg.Kod;
            man.Olusturma = Yazi(r, "olusturma"); man.AracSurumu = Yazi(r, "aracSurumu"); man.Motor = Yazi(r, "motor");
            man.MakineCevirisi = r.TryGetProperty("makineCevirisi", out var mc) && mc.ValueKind == JsonValueKind.True;
            man.ToplamSatir = r.TryGetProperty("toplamSatir", out var ts) && ts.TryGetInt32(out var tsv) ? tsv : -1;
            man.ToplamAdAlani = r.TryGetProperty("toplamAdAlani", out var ta) && ta.TryGetInt32(out var tav) ? tav : -1;
            if (!r.TryGetProperty("dosyalar", out var df) || df.ValueKind != JsonValueKind.Object) throw new PaylasimHata("manifest.json has no file digests.");
            foreach (var p in df.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String || !Regex.IsMatch(p.Value.GetString() ?? "", "^[0-9a-f]{64}$"))
                    throw new PaylasimHata($"Invalid digest for {p.Name}.");
                man.Dosyalar[p.Name] = p.Value.GetString()!;
            }
        }
        if (man.Dosyalar.Count != nsEntries.Count || nsEntries.Any(e => !man.Dosyalar.ContainsKey(e.FullName)))
            throw new PaylasimHata("The file list does not match the manifest.");

        var liste = new List<PaylasimDosya>(); long satirToplam = 0;
        foreach (var e in nsEntries)
        {
            var veri = SinirliOku(e, MaxTekDosya);
            if (ToHex(SHA256.HashData(veri)) != man.Dosyalar[e.FullName]) throw new PaylasimHata($"Digest mismatch (corrupt or modified): {e.FullName}");
            var m = DosyaRx.Match(e.FullName);
            var d = new PaylasimDosya { Yol = e.FullName, Ns = m.Groups[1].Value };
            using var doc = JsonDocument.Parse(veri);
            var r = doc.RootElement;
            d.ModId = Yazi(r, "modid"); d.JarSha1 = Yazi(r, "jarSha1"); d.Mc = Yazi(r, "mc"); d.Lisans = Yazi(r, "lisans");
            if (d.JarSha1 != m.Groups[2].Value) throw new PaylasimHata($"{e.FullName}: jarSha1 does not match the file name.");
            if (!r.TryGetProperty("girdiler", out var g) || g.ValueKind != JsonValueKind.Object) throw new PaylasimHata($"{e.FullName}: missing entries.");
            foreach (var p in g.EnumerateObject())
            {
                if (p.Name.Length > MaxAnahtarUzunlugu) throw new PaylasimHata($"{e.FullName}: key too long.");
                var h = Yazi(p.Value, "h"); var t = Yazi(p.Value, "t");
                if (!HashRx.IsMatch(h)) throw new PaylasimHata($"{e.FullName}: invalid hash.");
                if (t.Length > MaxMetinUzunlugu) throw new PaylasimHata($"{e.FullName}: text too long.");
                d.Girdiler.Add((p.Name, h, t));
                if (++satirToplam > MaxToplamSatir) throw new PaylasimHata("Too many rows.");
            }
            liste.Add(d);
        }
        if (man.ToplamSatir != satirToplam) throw new PaylasimHata($"Row count does not match the manifest ({man.ToplamSatir} vs {satirToplam}).");
        if (man.ToplamAdAlani != liste.Count) throw new PaylasimHata("Namespace count does not match the manifest.");
        return (man, liste);
    }

    // ---------------------------------------------------------------- içe aktarma

    /// <summary>https:// adresinden zip'i boyut sınırıyla geçici bir dosyaya indirir. Yalnızca kullanıcı bilerek çağırırsa kullanılır.</summary>
    public static async Task<string> IndirAsync(string url, string hedefDosya, HttpMessageHandler? handler = null, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps) throw new PaylasimHata("Only https:// URLs are accepted.");
        using var http = handler != null ? new HttpClient(handler, false) : new HttpClient();
        http.Timeout = TimeSpan.FromMinutes(10);
        using var resp = await http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) throw new PaylasimHata($"Download failed: HTTP {(int)resp.StatusCode}.");
        if (resp.Content.Headers.ContentLength > MaxZipBoyutu) throw new PaylasimHata("The download is too large.");
        await using var src = await resp.Content.ReadAsStreamAsync(ct);
        await using var dst = File.Create(hedefDosya);
        var buf = new byte[81920]; int n; long toplam = 0;
        while ((n = await src.ReadAsync(buf, ct)) > 0)
        {
            toplam += n;
            if (toplam > MaxZipBoyutu) throw new PaylasimHata("The download is too large.");
            await dst.WriteAsync(buf.AsMemory(0, n), ct);
        }
        return hedefDosya;
    }

    /// <summary>
    /// Paylaşım zip'ini (dosya yolu ya da https URL) doğrular ve kullanıcının kendi jar'larının İngilizce metin özetiyle eşleşen çevirileri
    /// <see cref="Catalog.Import"/> ile ekler. <paramref name="deneme"/>: hiçbir şey yazılmaz.
    /// </summary>
    public static IceRapor IceAktar(string katalogKok, string kaynak, string modsDir, bool deneme, bool dilManifestten = false,
        string mc = "1.20.1", Action<string>? log = null, HttpMessageHandler? handler = null)
    {
        string zipYolu = kaynak; string? gecici = null;
        try
        {
            if (kaynak.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) throw new PaylasimHata("Only https:// URLs are accepted.");
            if (kaynak.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                gecici = Path.Combine(Path.GetTempPath(), "tca-paylasim-" + Guid.NewGuid().ToString("N")[..8] + ".zip");
                zipYolu = IndirAsync(kaynak, gecici, handler).GetAwaiter().GetResult();
            }
            var (man, dosyalar) = Oku(zipYolu);
            if (dilManifestten) Dil.Code = man.Dil;
            else if (!man.Dil.Equals(Dil.Code, StringComparison.OrdinalIgnoreCase))
                throw new PaylasimHata($"The share file is for {man.Dil} but the selected target language is {Dil.Code}.");
            if (!Directory.Exists(modsDir)) throw new PaylasimHata("Mods folder not found: " + modsDir);

            var cat = new Catalog(katalogKok);
            var rapor = new IceRapor { Deneme = deneme, PaketSatir = dosyalar.Sum(d => d.Girdiler.Count) };
            var glossaryPath = Path.Combine(katalogKok, Dil.GlossaryFile);
            var gl = Audit.LoadGlossary(File.Exists(glossaryPath) ? glossaryPath : null)
                .Select(g => (rx: new Regex($@"\b{Regex.Escape(g.en)}s?\b", RegexOptions.IgnoreCase), g.trStem)).ToList();
            var sonuc = Islem.Tara(modsDir, cat, log);
            bool yedekAlindi = false;
            foreach (var r in sonuc)
            {
                var en = r.Src.En;
                if (en == null || r.Missing.Count == 0) continue;
                var adaylar = dosyalar.Where(d => d.Ns.Equals(r.Src.Ns, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(d => d.JarSha1 == r.Src.Sha1 ? 0 : 1).ToList();
                if (adaylar.Count == 0) { rapor.Bulunmayan += r.Missing.Count; continue; }
                var haritalar = adaylar.Select(d => d.Girdiler.GroupBy(x => x.key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal)).ToList();
                var adayVeri = new LangData(en.Format);
                foreach (var k in r.Missing)
                {
                    var ev = en.Values[k]; var h = HashEn(ev); var pk = AnahtarBicimi(k, ev);
                    bool anahtarVar = false; string? bulunan = null;
                    foreach (var hm in haritalar)
                    {
                        if (!hm.TryGetValue(pk, out var g)) continue;
                        anahtarVar = true;
                        if (g.h == h) { bulunan = g.t; break; }
                    }
                    if (bulunan == null) { if (anahtarVar) rapor.MetinDegismis++; else rapor.Bulunmayan++; continue; }
                    rapor.Eslesen++;
                    string? red = null;
                    if (string.IsNullOrWhiteSpace(bulunan) || bulunan.Contains('\uFFFD')) red = "empty/garbled";
                    else if (LangData.Tokens(ev, r.Src.Ext) != LangData.Tokens(bulunan, r.Src.Ext)) red = "placeholder mismatch";
                    else
                    {
                        var low = Tr(bulunan);
                        foreach (var (rx, stem) in gl) if (rx.IsMatch(ev) && !low.Contains(stem)) { red = "glossary"; break; }
                    }
                    if (red != null) { rapor.Reddedilen++; if (rapor.Satirlar.Count < 200) rapor.Satirlar.Add($"REJECTED ({red}) [{r.Src.Ns}] {k}"); continue; }
                    adayVeri.Set(k, bulunan);
                }
                if (adayVeri.Count == 0) continue;
                if (deneme) { rapor.Eklenen += adayVeri.Count; continue; }
                if (!yedekAlindi) { KatalogYonetim.AutoBackup(cat); yedekAlindi = true; }
                var (acc, rej, notes) = cat.Import(r, adayVeri, mc);
                rapor.Eklenen += acc; rapor.Reddedilen += rej;
                foreach (var n in notes.Take(Math.Max(0, 200 - rapor.Satirlar.Count))) rapor.Satirlar.Add(n.Split('\n')[0]);
            }
            return rapor;
        }
        finally { if (gecici != null) try { File.Delete(gecici); } catch { } }
    }

    // ---------------------------------------------------------------- lisans bilgisini meta.json'a yazma (eski girdiler için)

    /// <summary>mods klasöründeki jar'lardan lisansı okuyup katalogdaki meta.json dosyalarına <c>lisans</c> alanı ekler (jar sha1 ya da modid eşleşmesiyle).</summary>
    public static (int guncellenen, int jar, int eslesmeyen) LisansGuncelle(string modsDir, Catalog cat, Action<string>? log = null)
    {
        var bySha = new Dictionary<string, (string id, string lisans)>(StringComparer.OrdinalIgnoreCase);
        var byId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int jars = 0;
        foreach (var jar in Directory.GetFiles(modsDir, "*.jar"))
        {
            try
            {
                using var z = ZipFile.OpenRead(jar);
                var (id, _) = JarScanner.ReadMeta(z);
                var lic = JarLisans.Oku(z);
                bySha[ShaCache.Get(jar)] = (id, lic); jars++;
                if (id.Length > 0 && (!byId.TryGetValue(id, out var old) || old == JarLisans.Bilinmiyor)) byId[id] = lic;
            }
            catch (Exception ex) { log?.Invoke($"Okunamadı: {Path.GetFileName(jar)} ({ex.Message})"); }
        }
        ShaCache.Save();
        int up = 0, none = 0;
        foreach (var e in KatalogYonetim.Entries(cat))
        {
            var mp = Path.Combine(e.Dir, "meta.json");
            if (!File.Exists(mp)) continue;
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(mp, Encoding.UTF8)) as JsonObject;
                if (node == null) continue;
                var mevcut = node["lisans"]?.GetValue<string>() ?? "";
                if (mevcut.Length > 0 && mevcut != JarLisans.Bilinmiyor) continue;
                string? lic = null;
                if (bySha.TryGetValue(e.Sha1, out var b)) lic = b.lisans;
                else
                {
                    var id = e.ModId.Length > 0 ? e.ModId : e.Ns;
                    if (byId.TryGetValue(id, out var l2)) lic = l2;
                }
                if (lic == null) { none++; continue; }
                if (lic == mevcut) continue;
                node["lisans"] = lic;
                File.WriteAllText(mp, node.ToJsonString(Girintili), new UTF8Encoding(false));
                up++;
            }
            catch (Exception ex) { log?.Invoke($"meta.json: {e.Ns}/{e.Sha1[..Math.Min(8, e.Sha1.Length)]} ({ex.Message})"); }
        }
        return (up, jars, none);
    }
}
