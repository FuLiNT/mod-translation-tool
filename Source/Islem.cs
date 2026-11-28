using System.IO.Compression;
using System.Text;

namespace ModTranslationTool;

public sealed record EksikSatir(MatchResult R, string Key, string En);

public static class PackFormats
{
    public static readonly string[] Versions =
    {
        "1.12.2", "1.16.5", "1.18.2", "1.19.2", "1.19.4", "1.20.1", "1.20.4", "1.20.6",
        "1.21.1", "1.21.3", "1.21.4", "1.21.5", "1.21.6", "1.21.8",
        "26.1", "26.2", "26.3"
    };

    /// <summary>Yıl tabanlı yeni sürüm şeması (26.1, 26.3, …): ilk bileşen ≥ 26.</summary>
    public static bool Yeni(string v) => int.TryParse(v.Split('.')[0], out var major) && major >= 26;

    /// <summary>1.12.x ve öncesinde options.txt paket adlarında "file/" ön eki yoktur.</summary>
    public static bool LegacyPackNames(string v)
    {
        if (Yeni(v)) return false;
        var p = v.Split('.');
        return p.Length > 1 && int.TryParse(p[1], out var minor) && minor <= 12;
    }

    /// <summary>26.x kaynak paketi biçimi (client jar version.json: resource_major). Yeni sürümler için elle kontrol edin.</summary>
    public const int Format26 = 97;

    /// <summary>Minecraft sürümüne göre pack_format (26.3'e kadar; 1.21.8'den sonrası 1.21.9+ değerlerini vermez). Daha yenisi için elle kontrol edin.</summary>
    public static int For(string v)
    {
        if (Yeni(v)) return Format26;
        var p = v.Split('.');
        int minor = p.Length > 1 && int.TryParse(p[1], out var a) ? a : 20;
        int patch = p.Length > 2 && int.TryParse(p[2], out var b) ? b : 0;
        return minor switch
        {
            <= 12 => 3,
            13 or 14 => 4,
            15 => 5,
            16 => patch >= 2 ? 6 : 5,
            17 => 7,
            18 => 8,
            19 => patch >= 4 ? 13 : patch == 3 ? 12 : 9,
            20 => patch switch { <= 1 => 15, 2 => 18, 3 or 4 => 22, _ => 32 },
            _ => patch switch { 0 or 1 => 34, 2 or 3 => 42, 4 => 46, 5 => 55, 6 => 63, _ => 64 }
        };
    }
}

public static class Islem
{
    /// <param name="loose">true: oyun klasöründeki jar dışı dil dosyalarını da tara (görev kitabı vb.)</param>
    public static List<MatchResult> Tara(string modsDir, Catalog cat, Action<string>? log = null, bool loose = true)
    {
        var sources = JarScanner.Scan(modsDir, log);
        if (loose)
        {
            var game = Directory.GetParent(modsDir.TrimEnd('\\', '/'))?.FullName;
            if (game != null)
            {
                var extra = JarScanner.ScanLoose(game, log);
                if (extra.Count > 0) log?.Invoke(Yerel.T("scan.loose", extra.Count, string.Join(", ", extra.Select(e => e.JarName).Take(5)) + (extra.Count > 5 ? ", …" : "")));
                sources.AddRange(extra);
                var ftb = JarScanner.ScanFtbQuests(game, log);
                if (ftb.Count > 0) log?.Invoke(Yerel.T("scan.ftb", ftb.Count, string.Join(", ", ftb.Select(e => e.JarName))));
                sources.AddRange(ftb);
                var pat = JarScanner.ScanPatchouliLoose(game, log); sources.AddRange(pat);
                var scr = JarScanner.ScanScripts(game, log); sources.AddRange(scr);
                if (pat.Count + scr.Count > 0) log?.Invoke(Yerel.T("scan.extra", pat.Count, scr.Count));
            }
        }
        var res = sources.Select(cat.Match).ToList();
        return res;
    }

    public static string Ozet(List<MatchResult> r)
    {
        int Count(string s) => r.Count(x => x.Status == s);
        int miss = r.Sum(x => x.Missing.Count), have = r.Sum(x => x.Tr.Count);
        return Yerel.T("summary.scan", r.Count, Count("Hazır"), Count("Kısmi"), Count("Yeni"), Count("Jar'da var"), Count("Gerekmiyor"), have, miss);
    }

    public static int Paketle(List<MatchResult> results, string outPath, string mc, string? aciklama = null)
    {
        aciklama ??= Dil.PaketAciklamasi;
        int fmt = PackFormats.For(mc);
        var merged = new Dictionary<string, LangData>(StringComparer.Ordinal);
        foreach (var r in results)
        {
            if (r.Tr.Count == 0 || r.Src.Kind != SourceKind.Lang) continue;   // SNBT görevler kaynak paketine girmez (GorevCiktisi)
            if (!merged.TryGetValue(r.Src.Ns, out var d)) merged[r.Src.Ns] = d = new LangData(r.Src.Format);
            foreach (var k in r.Src.En!.Keys)
                if (r.Tr.TryGetValue(k, out var v) && !d.Values.ContainsKey(k)) d.Set(k, v);
        }
        // 26.x: pack_format yanında min_format/max_format da yazılır (sürüm aralığı; paketler sonraki küçük sürümlerde de çalışsın)
        var aralik = PackFormats.Yeni(mc) ? $",\n    \"min_format\": {fmt},\n    \"max_format\": {fmt + 23}" : "";
        var meta = "{\n  \"pack\": {\n    \"pack_format\": " + fmt + aralik + ",\n    \"description\": " +
                   System.Text.Json.JsonSerializer.Serialize(aciklama, new System.Text.Json.JsonSerializerOptions
                   { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n  }\n}\n";
        var utf8 = new UTF8Encoding(false);

        if (outPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(outPath)) File.Delete(outPath);
            using var z = ZipFile.Open(outPath, ZipArchiveMode.Create);
            void Add(string name, string text)
            {
                var e = z.CreateEntry(name, CompressionLevel.Optimal);
                using var w = new StreamWriter(e.Open(), utf8);
                w.Write(text);
            }
            Add("pack.mcmeta", meta);
            foreach (var (path, text) in PackExtras(results)) Add(path, text);
            foreach (var (ns, d) in merged) Add($"assets/{ns}/lang/{Dil.Code}.{LangData.Ext(d.Format)}", d.Serialize());
        }
        else
        {
            Directory.CreateDirectory(outPath);
            File.WriteAllText(Path.Combine(outPath, "pack.mcmeta"), meta, utf8);
            foreach (var (path, text) in PackExtras(results))
            {
                var fp = Path.Combine(outPath, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(fp)!);
                File.WriteAllText(fp, text, utf8);
            }
            foreach (var (ns, d) in merged)
            {
                var dir = Path.Combine(outPath, "assets", ns, "lang");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, $"{Dil.Code}.{LangData.Ext(d.Format)}"), d.Serialize(), utf8);
            }
        }
        return merged.Count;
    }

    /// <summary>
    /// SNBT görev kaynaklarını (FTB Quests) çevirilerle yeniden yazar. Özgün dosyalara dokunmaz: yalnızca değişen
    /// görev dosyaları <paramref name="outDir"/> altına aynı göreli yolla, dil dosyası ise lang/tr_tr.snbt olarak yazılır.
    /// </summary>
    public static (int files, int strings) GorevCiktisi(List<MatchResult> results, string outDir)
    {
        var utf8 = new UTF8Encoding(false);
        int files = 0, strings = 0;
        foreach (var r in results.Where(x => x.Src.Kind != SourceKind.Lang && !(x.Src.Kind == SourceKind.PatchouliJson && x.Src.ToPack)
                                            && x.Tr.Count > 0 && x.Src.Files != null))
            foreach (var (path, text, hit) in RewrittenFiles(r))
            {
                var outPath = Path.Combine(outDir, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                File.WriteAllText(outPath, text, utf8);
                files++; strings += hit;
            }
        return (files, strings);
    }

    static List<SnbtUnit> UnitsFor(LangSource s, string rel, string text) => s.Kind switch
    {
        SourceKind.SnbtLang => Snbt.Extract(text, true, s.OutPrefix.Length > 0 ? rel + "::" : ""),
        SourceKind.SnbtInline => Snbt.Extract(text, false, rel + "::"),
        SourceKind.PatchouliJson => PatchouliJson.Extract(text, rel + "::"),
        SourceKind.ScriptText => ScriptText.Extract(text, rel + "::"),
        _ => new List<SnbtUnit>()
    };

    /// <summary>Kaynağın dosyalarını çevirilerle yeniden yazar: (çıktı yolu, metin, değişen metin sayısı).</summary>
    static IEnumerable<(string path, string text, int hits)> RewrittenFiles(MatchResult r)
    {
        foreach (var (rel, text) in r.Src.Files!)
        {
            var units = UnitsFor(r.Src, rel, text);
            var hit = units.Count(u => r.Tr.ContainsKey(u.Id));
            if (hit == 0) continue;
            var path = r.Src.Kind switch
            {
                SourceKind.SnbtLang => r.Src.OutPrefix.Length > 0 ? r.Src.OutPrefix + rel : $"lang/{Dil.Code}.snbt",
                SourceKind.PatchouliJson => r.Src.OutPrefix + rel,
                _ => rel
            };
            yield return (path, Snbt.Apply(text, units, r.Tr), hit);
        }
    }

    /// <summary>Kaynak paketine girecek Patchouli dosyaları (jar içi kitaplar).</summary>
    static List<(string path, string text)> PackExtras(List<MatchResult> results) =>
        results.Where(x => x.Src.Kind == SourceKind.PatchouliJson && x.Src.ToPack && x.Tr.Count > 0 && x.Src.Files != null)
               .SelectMany(RewrittenFiles).Select(f => (f.path, f.text)).ToList();

    /// <summary>Oyuncunun sık gördüğü kısa metinler önce çevrilsin: 0 eşya/blok adı, 1 arayüz/ipucu, 2 kısa, 3 uzun metin.</summary>
    public static int Priority(string key, string en)
    {
        // Uzun metin, anahtarı ne olursa olsun en sona: "guide" gibi anahtarlar "gui" içerdiği için eskiden uzun rehber
        // paragrafları kısa eşya adlarından önce geliyor ve bir oturumun bütçesini birkaç yüz satıra indiriyordu.
        if (en.Length > 150) return 3;
        var k = key.ToLowerInvariant();
        if (k.EndsWith(".name") || k.StartsWith("item.") || k.StartsWith("tile.") || k.StartsWith("block.") ||
            k.StartsWith("entity.") || k.StartsWith("itemgroup.")) return 0;
        if (k.Contains("tooltip") || k.Contains("gui") || k.Contains("config") || k.Contains("button") || k.Contains("tab"))
            return en.Length > 80 ? 2 : 1;
        return 2;
    }

    /// <summary>
    /// Eksik satırlar için ortak metin önerileri: katalogda başka bir ad alanında aynı İngilizce metin çevrilmişse.
    /// Otomatik uygulanmaz; kullanıcı onayıyla Import edilir (yer tutucu doğrulaması orada yapılır).
    /// </summary>
    public static List<(MatchResult r, string key, string en, string tr)> OrtakOneriler(List<MatchResult> results, Catalog cat)
    {
        var mem = cat.TextMemory();
        var list = new List<(MatchResult, string, string, string)>();
        foreach (var r in results)
            foreach (var k in r.Missing)
            {
                var en = r.Src.En!.Values[k];
                if (mem.TryGetValue(en, out var tr)) list.Add((r, k, en, tr));
            }
        return list;
    }

    /// <summary>Tüm eksik satırlar, önceliğe göre sıralı.</summary>
    public static List<EksikSatir> EksikListe(List<MatchResult> results) =>
        results.SelectMany(r => r.Missing.Select(k => new EksikSatir(r, k, r.Src.En!.Values[k])))
               .OrderBy(x => Priority(x.Key, x.En)).ThenBy(x => x.En.Length > 80 ? 1 : 0).ThenBy(x => x.R.Src.Ns, StringComparer.Ordinal).ToList();

    /// <summary>Eksik satırları ad alanı başına dosyaya yazar (çeviri için).</summary>
    public static (int ns, int keys) EksikleriDisaAktar(List<MatchResult> results, string outDir)
    {
        var utf8 = new UTF8Encoding(false);
        int ns = 0, keys = 0;
        Directory.CreateDirectory(outDir);
        foreach (var r in results.Where(x => x.Missing.Count > 0))
        {
            var d = new LangData(r.Src.Format);
            foreach (var k in r.Missing.OrderBy(k => Priority(k, r.Src.En!.Values[k]))) d.Set(k, r.Src.En!.Values[k]);
            var dir = Path.Combine(outDir, r.Src.Ns);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"eksik.{LangData.Ext(d.Format)}"), d.Serialize(), utf8);
            ns++; keys += d.Count;
        }
        File.WriteAllText(Path.Combine(outDir, "TALIMAT.txt"),
            Yerel.T("export.instructions", Dil.Name, Dil.Code, Dil.GlossaryFile).Replace("\n", "\r\n") + "\r\n", utf8);
        return (ns, keys);
    }

    /// <summary>inDir/&lt;ad alanı&gt;/tr_tr.{lang|json} dosyalarını doğrulayıp kataloğa ekler.</summary>
    public static ImportReport IceAktar(List<MatchResult> results, Catalog cat, string inDir, string mc)
    {
        var rep = new ImportReport();
        KatalogYonetim.AutoBackup(cat);
        foreach (var r in results)
        {
            var dir = Path.Combine(inDir, r.Src.Ns);
            LangData? tr = null;
            foreach (var f in new[] { LangFormat.Lang, LangFormat.Json })
            {
                var p = Path.Combine(dir, $"{Dil.Code}.{LangData.Ext(f)}");
                if (File.Exists(p)) { tr = LangData.Parse(File.ReadAllText(p, Encoding.UTF8), f); break; }
            }
            if (tr == null || r.Src.En == null) continue;
            var (a, rej, notes) = cat.Import(r, tr, mc);
            if (a > 0) rep.Namespaces++;
            rep.Accepted += a; rep.Rejected += rej; rep.Lines.AddRange(notes);
        }
        return rep;
    }
}
