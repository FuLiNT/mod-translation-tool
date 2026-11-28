using System.Text;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>Eksik satırları sohbette çevirmek için parça (prompt) üretir ve yapıştırılan cevabı kataloğa işler.</summary>
public static class CeviriParca
{
    static readonly Regex ReplyRx = new(@"^\s*(\d+)\s*\|(.*)$", RegexOptions.Compiled);
    // Eski (⟦KORU: …⟧) ve yeni (⟦KEEP: …⟧) uyarı işaretleri cevaptan temizlenir.
    internal static readonly Regex KoruRx = new(@"\s*⟦(?:KORU|KEEP):[^⟧]*⟧\s*$", RegexOptions.Compiled);

    /// <summary>Sözlük dosyasının tablo satırları (başlık/ayraç hariç).</summary>
    public static List<string> Sozluk(string? glossaryPath) =>
        glossaryPath != null && File.Exists(glossaryPath)
            ? File.ReadAllLines(glossaryPath, Encoding.UTF8).Where(l => l.StartsWith('|') && !l.StartsWith("|---") && !l.Contains("İngilizce") && !l.StartsWith("| English")).ToList()
            : new List<string>();

    public static string Prompt(List<EksikSatir> chunk, string? glossaryPath, string? uslupNotu = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Translate the following Minecraft mod strings from English to {Dil.Name}.");
        sb.AppendLine("Rules:");
        sb.AppendLine("- Each line has the form `NUMBER|text`. Reply in the SAME form: `NUMBER|translation`, one per line, with no other commentary.");
        sb.AppendLine("- Keep placeholders and formatting codes exactly: %s, %d, %1$s, §a, &a, \\n, {0}, {@pagebreak}, <tag>. A trailing ⟦KEEP: …⟧ section is only a reminder; do not write it in the reply.");
        sb.AppendLine("- Do not translate proper names (mods, bosses, places) or names that the glossary keeps unchanged. Keep UI text short.");
        foreach (var k in Istem.DilKurallari(uslupNotu)) sb.AppendLine(k);
        sb.AppendLine("- Follow the glossary below.");
        var soz = Sozluk(glossaryPath);
        if (soz.Count > 0) sb.AppendLine();
        foreach (var l in soz) sb.AppendLine(l);
        sb.AppendLine();
        sb.AppendLine("--- STRINGS ---");
        for (int i = 0; i < chunk.Count; i++)
        {
            var e = chunk[i];
            var text = e.En.Replace("\r", "").Replace("\n", "\\n");
            var tok = LangData.Tokens(e.En, e.R.Src.Ext);
            sb.Append(i + 1).Append('|').Append(text);
            if (tok.Length > 0) sb.Append("  ⟦KEEP: ").Append(tok.Replace("|", ", ")).Append('⟧');
            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>Yapıştırılan cevabı ad alanı başına çevrilmiş LangData'ya dönüştürür.</summary>
    public static (Dictionary<MatchResult, LangData> perSource, int parsed, int unknown) ParseReply(string reply, List<EksikSatir> chunk)
    {
        var map = new Dictionary<MatchResult, LangData>();
        int parsed = 0, unknown = 0;
        foreach (var raw in reply.Split('\n'))
        {
            var m = ReplyRx.Match(raw.TrimEnd('\r'));
            if (!m.Success) continue;
            int n = int.Parse(m.Groups[1].Value);
            if (n < 1 || n > chunk.Count) { unknown++; continue; }
            var item = chunk[n - 1];
            var text = KoruRx.Replace(m.Groups[2].Value.Trim(), "");
            if (item.En.Contains('\n')) text = text.Replace("\\n", "\n");   // özgün metinde gerçek satır sonu varsa geri çevir
            if (!map.TryGetValue(item.R, out var d)) map[item.R] = d = new LangData(item.R.Src.En!.Format);
            d.Set(item.Key, text);
            parsed++;
        }
        return (map, parsed, unknown);
    }
}
