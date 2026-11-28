using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModTranslationTool;

public sealed class OtomatikSecenek
{
    public string ModsDir = "", KatalogKok = "", Mc = "1.20.1";
    public int Parti = 40;
    public int? Max;                 // en çok bu kadar eksik satır
    public int? Deneme;              // N: ilk N satırı çevir, kataloğa YAZMA; ceviri-deneme.tsv'ye yaz
    public int BeklemeMs = 2000;     // bağlantı hatası yeniden deneme aralığı (testlerde 0)
    public int DenemeSayisi = 3;
    public string[]? OnlyNs;
}

public sealed record Ilerleme(int Biten, int Toplam, double SatirDk, double KalanDk);

public sealed class OtomatikRapor
{
    public int Toplam, Kabul, Oneri;
    public bool Iptal;
    public string? Hata;
    public string? DenemeDosyasi;
    public List<string> Atlanan = new();
    public int ExitKodu => Hata != null ? 3 : Iptal ? 130 : 0;
}

public static class Otomatik
{
    public static string Sistem() =>
        $"You are a professional Minecraft mod translator. You translate strings from English to {Dil.Name}. " +
        "Return only valid JSON in exactly this form: {\"translations\":[{\"id\":1,\"translation\":\"...\"}]}. Write nothing else.";

    public static string Prompt(List<EksikSatir> chunk, string? glossaryPath, List<(string en, string tr)> ornekler, bool siki, string? uslupNotu = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Translate Minecraft mod strings from English to {Dil.Name}; keep placeholders, formatting codes and \\n; do not translate proper names in the glossary; output only the id/translation JSON.");
        sb.AppendLine("Rules:");
        sb.AppendLine("- The input is a JSON array: {\"id\":N,\"en\":\"text\",\"keep\":\"codes\"}. For every id return {\"id\":N,\"translation\":\"...\"}; do not change ids and do not skip any.");
        sb.AppendLine("- Keep placeholders and codes exactly: %s, %d, %1$s, §a, &a, \\n, {0}, {@pagebreak}, <tag>. Every item of `keep` must appear unchanged in the translation, the same number of times (numbered placeholders such as %1$s may change position; unnumbered %s/%d keep their order).");
        sb.AppendLine("- Do not translate proper names (mods, bosses, places) or names that the glossary keeps unchanged. Keep UI text short.");
        foreach (var k in Istem.DilKurallari(uslupNotu)) sb.AppendLine(k);
        sb.AppendLine("- Follow the glossary below.");
        if (siki)
        {
            sb.AppendLine("- WARNING: in the previous attempt these strings had placeholder/code errors or were missing from the reply. Copy every `keep` item into the translation character by character; do not add, remove or translate any code.");
            sb.AppendLine("- If there is no meaningful text to translate, copy the `en` text unchanged.");
        }
        var soz = CeviriParca.Sozluk(glossaryPath);
        if (soz.Count > 0) { sb.AppendLine(); foreach (var l in soz) sb.AppendLine(l); }
        if (ornekler.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Example translations (match their style):");
            foreach (var (en, tr) in ornekler) sb.AppendLine($"- {en.Replace("\n", "\\n")} => {tr.Replace("\n", "\\n")}");
        }
        sb.AppendLine();
        sb.AppendLine("--- STRINGS ---");
        var arr = new JsonArray();
        for (int i = 0; i < chunk.Count; i++)
        {
            var e = chunk[i];
            var o = new JsonObject { ["id"] = i + 1, ["en"] = e.En.Replace("\r", "") };
            var tok = LangData.Tokens(e.En, e.R.Src.Ext);
            if (tok.Length > 0) o["keep"] = tok.Replace("|", ", ");
            arr.Add(o);
        }
        sb.Append(arr.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return sb.ToString();
    }

    /// <summary>Modelin JSON cevabını id → çeviri sözlüğüne çevirir. Bozuksa boş sözlük döner.</summary>
    public static Dictionary<int, string> YanitAyristir(string ham)
    {
        var d = new Dictionary<int, string>();
        if (string.IsNullOrWhiteSpace(ham)) return d;
        int a = ham.IndexOfAny(new[] { '{', '[' });
        int z = ham.LastIndexOfAny(new[] { '}', ']' });
        if (a < 0 || z <= a) return d;
        try
        {
            var kok = JsonNode.Parse(ham[a..(z + 1)]);
            // Yeni biçim {"translations":[{"id","translation"}]}; eski biçim {"cevaplar":[{"id","tr"}]} de kabul edilir.
            var ko = kok as JsonObject;
            var dizi = kok as JsonArray ?? ko?["translations"] as JsonArray ?? ko?["cevaplar"] as JsonArray ?? ko?["results"] as JsonArray;
            if (dizi == null) return d;
            foreach (var n in dizi)
            {
                if (n is not JsonObject o) continue;
                var idn = o["id"]; var trn = o["translation"] ?? o["tr"];
                if (idn == null || trn == null) continue;
                int id;
                if (idn.GetValueKind() == JsonValueKind.Number) id = idn.GetValue<int>();
                else if (!int.TryParse(idn.ToString(), out id)) continue;
                if (trn.GetValueKind() != JsonValueKind.String) continue;
                d[id] = trn.GetValue<string>();
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { d.Clear(); }
        return d;
    }

    static async Task<string> SorYeniden(CeviriMotoru m, string sis, string kul, OtomatikSecenek o, Action<string> log, CancellationToken ct)
    {
        for (int t = 1; ; t++)
        {
            try { return await m.SorAsync(sis, kul, ct).ConfigureAwait(false); }
            catch (MotorHata e) when (t < o.DenemeSayisi)
            {
                log("  " + Yerel.T("auto.retry", e.Message, t, o.DenemeSayisi - 1));
                await Task.Delay(o.BeklemeMs * t, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Bir grup satırı çevirtir; id eşleşmesiyle (satır, çeviri) döndürür. Cevaplanmayanlar sonuçta yoktur.</summary>
    static async Task<List<(EksikSatir e, string tr)>> Cevirt(CeviriMotoru m, List<EksikSatir> grup, OtomatikSecenek o, string? soz,
        List<(string en, string tr)> ornek, bool siki, Action<string> log, CancellationToken ct)
    {
        var ham = await SorYeniden(m, Sistem(), Prompt(grup, soz, ornek, siki, uslupNotu), o, log, ct).ConfigureAwait(false);
        var map = YanitAyristir(ham);
        var sonuc = new List<(EksikSatir, string)>();
        foreach (var (id, tr0) in map)
        {
            if (id < 1 || id > grup.Count) continue;
            var e = grup[id - 1];
            var tr = CeviriParca.KoruRx.Replace(tr0.Trim(), "");
            tr = e.En.Contains('\n') ? tr.Replace("\\n", "\n") : tr.Replace("\r", "").Replace("\n", "\\n");
            sonuc.Add((e, tr));
        }
        return sonuc;
    }

    static bool Gecerli(EksikSatir e, string tr) =>
        !string.IsNullOrWhiteSpace(tr) && LangData.Tokens(e.En, e.R.Src.Ext) == LangData.Tokens(tr, e.R.Src.Ext) && SozlukUyar(e.En, tr, sozlukKurallari);

    /// <summary>sozluk.md'den çıkarılan zorunlu terim kuralları: kaynak metinde İngilizce terim varsa çıktıda Türkçe karşılığı bulunmalı.</summary>
    static List<(System.Text.RegularExpressions.Regex en, string tr)> sozlukKurallari = new();
    static string uslupNotu = "";

    public static List<(System.Text.RegularExpressions.Regex en, string tr)> KurallariCikar(string? glossaryPath)
    {
        var kural = new List<(System.Text.RegularExpressions.Regex, string)>();
        foreach (var satir in CeviriParca.Sozluk(glossaryPath))
        {
            var hucre = satir.Trim().Trim('|').Split('|');
            if (hucre.Length < 2) continue;
            string Temiz(string s) { int p = s.IndexOf('('); return (p >= 0 ? s[..p] : s).Trim(); }
            var en = Temiz(hucre[0]); var tr = Temiz(hucre[1]);
            if (en.Length < 3 || tr.Length < 2 || en.Contains('/') || tr.Contains('/')) continue;   // belirsiz/çok-terimli satırlar zorlanmaz
            kural.Add((new System.Text.RegularExpressions.Regex($@"\b{System.Text.RegularExpressions.Regex.Escape(en)}(s|es)?\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant), tr));
        }
        return kural;
    }

    public static bool SozlukUyar(string en, string tr, List<(System.Text.RegularExpressions.Regex en, string tr)> kurallar)
    {
        // Uygulama globalization-invariant modunda çalışır (tr-TR kültürü yok): İ/I/ı harflerini elle katla.
        static string Katla(string s) => s.Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i').ToLowerInvariant();
        var trk = Katla(tr);
        foreach (var (rx, karsilik) in kurallar)
        {
            if (!rx.IsMatch(en)) continue;
            // Ek/ünlü düşmesi ("Cevher" → "Cevheri") için son iki harfi esnet; kısa terimlerde tam eşleşme aranır.
            var kok = Katla(karsilik.Length >= 5 ? karsilik[..^2] : karsilik);
            if (!trk.Contains(kok, StringComparison.Ordinal)) return false;
        }
        return true;
    }

    /// <summary>Katalogdan üslup örnekleri: önce aynı ad alanından, yoksa kısa ve temiz çiftlerden.</summary>
    static List<(string en, string tr)> OrnekSec(List<(string ns, string en, string tr)> havuz, List<EksikSatir> grup, int n = 5)
    {
        if (havuz.Count == 0) return new();
        var nss = grup.Select(g => g.R.Src.Ns).Distinct().Take(3).ToHashSet(StringComparer.Ordinal);
        var secim = havuz.Where(p => nss.Contains(p.ns)).Take(n).ToList();
        if (secim.Count < n)
        {
            int adim = Math.Max(1, havuz.Count / (n * 4)), baslangic = grup.Count % adim;
            for (int i = baslangic; i < havuz.Count && secim.Count < n; i += adim) secim.Add(havuz[i]);
        }
        return secim.Select(p => (p.en, p.tr)).ToList();
    }

    public static async Task<OtomatikRapor> CalistirAsync(OtomatikSecenek o, CeviriMotoru motor, Action<string> log,
        Action<Ilerleme>? ilerleme, CancellationToken ct, List<MatchResult>? taranmis = null)
    {
        var rapor = new OtomatikRapor();
        var cat = new Catalog(o.KatalogKok);
        bool deneme = o.Deneme.HasValue;
        try
        {
            log(Yerel.T("scan.running"));
            var res = taranmis ?? Islem.Tara(o.ModsDir, cat, log);
            if (!deneme)
            {
                var onr = Islem.OrtakOneriler(res, cat);
                foreach (var g in onr.GroupBy(x => x.r))
                {
                    var dd = new LangData(g.Key.Src.En!.Format); foreach (var x in g) dd.Set(x.key, x.tr);
                    rapor.Oneri += cat.Import(g.Key, dd, o.Mc).accepted;
                }
                if (rapor.Oneri > 0) log(Yerel.T("auto.common", rapor.Oneri));
            }
            var liste = Islem.EksikListe(Filtre(res, o.OnlyNs));
            int sinir = deneme ? o.Deneme!.Value : o.Max ?? int.MaxValue;
            liste = liste.Take(sinir).ToList();
            rapor.Toplam = liste.Count;
            log(Yerel.T("auto.todo", liste.Count, motor.Ad, o.Parti, Dil.Name));
            if (liste.Count == 0) return rapor;

            var soz = Dil.GlossaryPath(o.KatalogKok);   // tr_tr dışında yoksa ilk kullanımda oluşturulur
            sozlukKurallari = KurallariCikar(soz);
            uslupNotu = Dil.StyleNote(o.KatalogKok);
            if (sozlukKurallari.Count > 0) log(Yerel.T("auto.rules", sozlukKurallari.Count));
            var havuz = cat.AllPairs().Where(p => p.en.Length is >= 4 and <= 80 && LangData.HasLetters(p.en, true) && p.tr.Length <= 120
                                                    && LangData.Tokens(p.en, true) == LangData.Tokens(p.tr, true)).Select(p => (p.ns, p.en, p.tr)).ToList();
            if (havuz.Count > 20000) { int k = havuz.Count / 20000 + 1; havuz = havuz.Where((_, i) => i % k == 0).ToList(); }

            var tsv = new StringBuilder();
            var sw = Stopwatch.StartNew();
            int biten = 0, parti = Math.Max(1, o.Parti);
            for (int bas = 0; bas < liste.Count; bas += parti)
            {
                ct.ThrowIfCancellationRequested();
                var grup = liste.Skip(bas).Take(parti).ToList();
                var ornek = OrnekSec(havuz, grup);
                var kabulEdilen = new HashSet<EksikSatir>();
                var bekleyen = grup;
                for (int tur = 0; tur < 2 && bekleyen.Count > 0; tur++)
                {
                    var cevap = await Cevirt(motor, bekleyen, o, soz, ornek, tur == 1, log, ct).ConfigureAwait(false);
                    var iyi = new List<(EksikSatir e, string tr)>();
                    foreach (var (e, tr) in cevap) if (Gecerli(e, tr) && !kabulEdilen.Contains(e)) iyi.Add((e, tr));
                    if (deneme)
                    {
                        foreach (var (e, tr) in iyi)
                            tsv.Append(e.R.Src.Ns).Append(':').Append(e.Key).Append('\t').Append(e.En.Replace("\r", "").Replace("\n", "\\n")).Append('\t').Append(tr.Replace("\n", "\\n")).Append('\n');
                        foreach (var (e, _) in iyi) kabulEdilen.Add(e);
                    }
                    else
                    {
                        foreach (var g in iyi.GroupBy(x => x.e.R))
                        {
                            var d = new LangData(g.Key.Src.En!.Format);
                            foreach (var (e, tr) in g) d.Set(e.Key, tr);
                            cat.Import(g.Key, d, o.Mc);
                        }
                        foreach (var (e, _) in iyi) if (e.R.Tr.ContainsKey(e.Key)) kabulEdilen.Add(e);   // Import gerçekten yazdı mı
                    }
                    bekleyen = grup.Where(e => !kabulEdilen.Contains(e)).ToList();
                    if (bekleyen.Count > 0 && tur == 0) log("  " + Yerel.T("auto.strict", bekleyen.Count));
                }
                rapor.Kabul += kabulEdilen.Count;
                foreach (var e in bekleyen) rapor.Atlanan.Add($"[{e.R.Src.Ns}] {e.Key}: {e.En.Replace("\n", "\\n")}");
                biten += grup.Count;
                double dk = Math.Max(sw.Elapsed.TotalMinutes, 1e-6), hiz = biten / dk;
                var ilr = new Ilerleme(biten, liste.Count, hiz, (liste.Count - biten) / Math.Max(hiz, 1e-6));
                log(Yerel.T("auto.progress", biten, liste.Count, rapor.Kabul, rapor.Atlanan.Count, ilr.SatirDk.ToString("F0"), ilr.KalanDk.ToString("F1")));
                ilerleme?.Invoke(ilr);
            }
            if (deneme)
            {
                rapor.DenemeDosyasi = Path.Combine(o.KatalogKok, "ceviri-deneme.tsv");
                File.WriteAllText(rapor.DenemeDosyasi, tsv.ToString(), new UTF8Encoding(false));
                log(Yerel.T("auto.trialwritten", rapor.DenemeDosyasi));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { rapor.Iptal = true; log(Yerel.T("auto.cancelled")); }
        catch (MotorHata e) { rapor.Hata = e.Message; log(Yerel.T("auto.error", e.Message)); }
        if (rapor.Atlanan.Count > 0)
        {
            log(Yerel.T("auto.skipped", rapor.Atlanan.Count));
            foreach (var s in rapor.Atlanan.Take(50)) log("  " + s);
            if (rapor.Atlanan.Count > 50) log($"  … +{rapor.Atlanan.Count - 50}");
        }
        return rapor;
    }

    static List<MatchResult> Filtre(List<MatchResult> res, string[]? only) =>
        only == null ? res : res.Where(r => only.Contains(r.Src.Ns, StringComparer.OrdinalIgnoreCase)).ToList();

    public static CeviriMotoru MotorOlustur(string motor, string model, string? url, string? anahtar, HttpClient? http = null)
    {
        http ??= new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        return motor.ToLowerInvariant() switch
        {
            "ollama" => new OllamaMotoru(http, model, url),
            "openai" => string.IsNullOrWhiteSpace(url) ? throw new ArgumentException(Yerel.T("auto.urlneeded")) : new OpenAiMotoru(http, url, model, anahtar),
            _ => throw new ArgumentException(Yerel.T("auto.engineneeded"))
        };
    }
}
