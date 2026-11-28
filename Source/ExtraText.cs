using System.Text;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>Patchouli rehber kitabı JSON'larından çevrilecek metinleri çıkarır (yapıyı bozmadan yerinde yazılır: Snbt.Apply).</summary>
public static class PatchouliJson
{
    static readonly HashSet<string> Keys = new(StringComparer.Ordinal) { "name", "description", "title", "text", "link_text" };
    // "tome.entry.name" gibi küçük harfli noktalı kimlikler dil anahtarıdır; metin değildir
    static readonly Regex KeyLike = new(@"^[a-z0-9_\-]+(\.[a-z0-9_\-]+)+$", RegexOptions.Compiled);

    public static List<SnbtUnit> Extract(string s, string prefix)
    {
        var res = new List<SnbtUnit>();
        int p = 0;
        var path = new List<string>();
        Value(s, ref p, path, null, prefix, res);
        return res;
    }

    static void Ws(string s, ref int p) { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }

    static void Value(string s, ref int p, List<string> path, string? key, string prefix, List<SnbtUnit> res)
    {
        Ws(s, ref p);
        if (p >= s.Length) return;
        char c = s[p];
        if (c == '{')
        {
            p++;
            while (true)
            {
                Ws(s, ref p);
                if (p >= s.Length) return;
                if (s[p] == '}') { p++; return; }
                if (s[p] == ',') { p++; continue; }
                if (s[p] != '"') { p++; continue; }
                var (_, _, k) = Str(s, ref p);
                Ws(s, ref p);
                if (p < s.Length && s[p] == ':') p++;
                path.Add(k);
                Value(s, ref p, path, k, prefix, res);
                path.RemoveAt(path.Count - 1);
            }
        }
        else if (c == '[')
        {
            p++; int i = 0;
            while (true)
            {
                Ws(s, ref p);
                if (p >= s.Length) return;
                if (s[p] == ']') { p++; return; }
                if (s[p] == ',') { p++; continue; }
                path.Add(i.ToString());
                int before = p;
                Value(s, ref p, path, key, prefix, res);
                path.RemoveAt(path.Count - 1);
                i++;
                if (p == before) p++;
            }
        }
        else if (c == '"')
        {
            var (start, len, text) = Str(s, ref p);
            if (key != null && Keys.Contains(key) && text.Trim().Length > 0 && !KeyLike.IsMatch(text))
                res.Add(new SnbtUnit(prefix + string.Join("/", path), text, start, len, '"'));
        }
        else while (p < s.Length && ",}]\r\n\t ".IndexOf(s[p]) < 0) p++;
    }

    static (int start, int len, string text) Str(string s, ref int p)
    {
        int start = p; p++;
        var sb = new StringBuilder();
        while (p < s.Length && s[p] != '"')
        {
            char c = s[p++];
            if (c != '\\' || p >= s.Length) { sb.Append(c); continue; }
            char e = s[p++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u' when p + 4 <= s.Length && int.TryParse(s.AsSpan(p, 4), System.Globalization.NumberStyles.HexNumber, null, out var cp):
                    sb.Append((char)cp); p += 4; break;
                default: sb.Append(e); break;
            }
        }
        if (p < s.Length) p++;
        return (start, p - start, sb.ToString());
    }
}

/// <summary>KubeJS (.js) ve CraftTweaker (.zs) betiklerindeki oyuncuya gösterilen metinler. DENEYSEL: kalıp tabanlı.</summary>
public static class ScriptText
{
    // displayName / tooltip çağrıları ve text.add / tooltip.add / lines.add; ilk argüman kısa bir ifade olabilir
    static readonly Regex Rx = new(
        @"(?<call>\bdisplayName|\bsetDisplayName|\baddTooltip|\btooltip|\bText\.of|\btext\.add|\btooltip\.add|\blines\.add)\s*(?:\(|=)\s*(?:[^,()""'`]{0,80},\s*)?(?<q>[""'])(?<s>(?:\\.|(?!\k<q>)[^\r\n])+)\k<q>",
        RegexOptions.Compiled);

    public static List<SnbtUnit> Extract(string text, string prefix)
    {
        var res = new List<SnbtUnit>();
        var seen = new Dictionary<string, int>();
        foreach (Match m in Rx.Matches(text))
        {
            var raw = m.Groups["s"].Value;
            var t = Unescape(raw);
            if (!LangData.HasLetters(t, true)) continue;
            int line = text.AsSpan(0, m.Index).Count('\n') + 1;
            var id = $"{prefix}L{line}.{m.Groups["call"].Value.Trim()}";
            if (seen.TryGetValue(id, out var n)) { seen[id] = n + 1; id += "#" + n; } else seen[id] = 1;
            var q = m.Groups["q"];
            res.Add(new SnbtUnit(id, t, q.Index, raw.Length + 2, q.Value[0]));
        }
        return res;
    }

    static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
            char e = s[++i];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 'r': sb.Append('\r'); break;
                case 'u' when i + 4 < s.Length && int.TryParse(s.AsSpan(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out var cp):
                    sb.Append((char)cp); i += 4; break;
                default: sb.Append(e); break;
            }
        }
        return sb.ToString();
    }
}
