using System.Text;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

public sealed record Finding(string Kind, string Ns, string Key, string En, string Tr, string Detail = "");

/// <summary>Katalogdan gelen çevirilerde şüpheli satırları bulur.</summary>
public static class Audit
{
    public const string Mojibake = "Bozuk karakter";
    public const string Token = "Yer tutucu/renk kodu";
    public const string Untranslated = "İngilizce kalmış";
    public const string TooLong = "Çok uzun";
    public const string Spacing = "Baştaki/sondaki boşluk";
    public const string Glossary = "Sözlüğe aykırı";
    public const string Overflow = "Yazı taşması (tahmini)";

    static readonly Regex MojiRx = new(@"Ã.|Ä[\u0080-¿]|Å[\u0080-¿]|�", RegexOptions.Compiled);
    static readonly HashSet<string> Stop = new() { "the", "and", "of", "to", "is", "with", "for", "your", "you", "will", "can", "this", "that", "from", "are" };
    static readonly Regex WordRx = new(@"[A-Za-z']+", RegexOptions.Compiled);

    static readonly char[] DirMarks = { '‎', '‏', '؜', '‪', '‫', '‬', '‭', '‮', '⁦', '⁧', '⁨', '⁩' };

    static string TrLower(string s) => s.Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant();

    /// <summary>sozluk.md içindeki "| İngilizce | Türkçe |" satırlarını okur.</summary>
    public static List<(string en, string trStem)> LoadGlossary(string? path)
    {
        var list = new List<(string, string)>();
        if (path == null || !File.Exists(path)) return list;
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (!line.StartsWith('|')) continue;
            var c = line.Trim('|').Split('|').Select(x => x.Trim()).ToArray();
            if (c.Length < 2 || c[0].StartsWith("---") || c[0].StartsWith("İngilizce") || c[0].StartsWith("English") || c[0].Contains('/') || c[1].Contains('/')) continue;
            var tr = TrLower(c[1].Split('(')[0].Trim());
            if (tr.Length < 3 || string.Equals(c[0], c[1], StringComparison.OrdinalIgnoreCase)) continue;
            var stem = !Dil.IsTr ? tr : tr.Length > 5 ? tr[..^2] : tr.Length > 3 ? tr[..^1] : tr;   // Türkçe ekler için kök
            list.Add((c[0], stem));
        }
        return list;
    }

    public static List<Finding> Run(List<MatchResult> results, string? glossaryPath)
    {
        var gl = LoadGlossary(glossaryPath)
            .Select(g => (rx: new Regex($@"\b{Regex.Escape(g.en)}s?\b", RegexOptions.IgnoreCase), g.trStem)).ToList();
        var f = new List<Finding>();
        foreach (var r in results)
        {
            var en = r.Src.En; if (en == null) continue;
            foreach (var (k, tr) in r.Tr)
            {
                var e = en.Values[k];
                void Add(string kind, string detail = "") => f.Add(new Finding(kind, r.Src.Ns, k, e, tr, detail));

                if (MojiRx.IsMatch(tr)) Add(Mojibake);
                if (LangData.Tokens(e, r.Src.Ext) != LangData.Tokens(tr, r.Src.Ext)) Add(Token);

                if (tr == e && (e.Length >= 12 || e.Contains(' '))) Add(Untranslated, Yerel.T("audit.d.same"));
                else if (Dil.IsTr && tr.Length >= 25 && !tr.Any(ch => "çğıöşüÇĞİÖŞÜ".Contains(ch)) &&
                         WordRx.Matches(tr).Count(m => Stop.Contains(m.Value.ToLowerInvariant())) >= 2)
                    Add(Untranslated, Yerel.T("audit.d.noturkish"));

                if (tr.Length > 30 && tr.Length > e.Length * 1.6) Add(TooLong, Yerel.T("audit.d.long", e.Length, tr.Length));
                else if (r.Src.Kind == SourceKind.Lang && MinecraftText.Supported(Dil.Code) && MinecraftText.Overflow(k, e, tr) is { } ov)
                    Add(Audit.Overflow, ov);
                // RTL dillerde baş/sondaki yön işaretleri (RLM/LRM/ALM) boşluk sayılmaz ve karşılaştırmayı bozmaz.
                var trk = tr.Trim(DirMarks);
                if (e.Length > 0 && (char.IsWhiteSpace(e[0]) != (trk.Length > 0 && char.IsWhiteSpace(trk[0])) ||
                                     char.IsWhiteSpace(e[^1]) != (trk.Length > 0 && char.IsWhiteSpace(trk[^1]))))
                    Add(Spacing);

                var low = TrLower(tr);
                foreach (var (rx, stem) in gl)
                    if (rx.IsMatch(e) && !low.Contains(stem)) { Add(Glossary, Yerel.T("audit.d.glossary", rx, stem)); break; }
            }
        }
        var order = new[] { Mojibake, Token, Untranslated, TooLong, Audit.Overflow, Spacing, Glossary };
        return f.OrderBy(x => Array.IndexOf(order, x.Kind)).ThenBy(x => x.Ns).ThenBy(x => x.Key).ToList();
    }

    public static string Ozet(List<Finding> f) =>
        f.Count == 0 ? Yerel.T("audit.none")
        : string.Join(" | ", f.GroupBy(x => x.Kind).Select(g => $"{Yerel.Tur(g.Key)}: {g.Count()}"));

    public static void CsvYaz(List<Finding> f, string path)
    {
        string Q(string s) => "\"" + s.Replace("\"", "\"\"").Replace("\r", "").Replace("\n", "\\n") + "\"";
        var sb = new StringBuilder("type,namespace,key,english,translation,detail\r\n");
        foreach (var x in f) sb.Append(string.Join(",", Q(Yerel.Tur(x.Kind)), Q(x.Ns), Q(x.Key), Q(x.En), Q(x.Tr), Q(x.Detail))).Append("\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));   // BOM: Excel Türkçe karakterleri doğru açsın
    }
}
