using System.Text;

namespace ModTranslationTool;

public sealed record SnbtUnit(string Id, string Text, int Start, int Length, char Quote);

/// <summary>
/// FTB Quests SNBT dosyalarından çevrilecek metinleri çıkarır ve çevirileri yerinde (yapıyı bozmadan) geri yazar.
/// Satır içi biçim (1.20): title / subtitle / description alanları. Dil dosyası biçimi (lang/en_us.snbt): tüm üst düzey metinler.
/// </summary>
public static class Snbt
{
    static readonly HashSet<string> InlineKeys = new(StringComparer.Ordinal) { "title", "subtitle", "description" };

    public static List<SnbtUnit> Extract(string text, bool langFile, string prefix = "")
    {
        var p = new Parser(text, langFile, prefix);
        p.ParseRoot();
        return p.Out.OrderBy(u => u.Start).ToList();
    }

    public static string Apply(string text, IEnumerable<SnbtUnit> units, IReadOnlyDictionary<string, string> tr)
    {
        var sb = new StringBuilder(text.Length + 256);
        int last = 0;
        foreach (var u in units.OrderBy(u => u.Start))
        {
            if (!tr.TryGetValue(u.Id, out var v)) continue;
            sb.Append(text, last, u.Start - last);
            sb.Append(u.Quote).Append(Escape(v, u.Quote)).Append(u.Quote);
            last = u.Start + u.Length;
        }
        sb.Append(text, last, text.Length - last);
        return sb.ToString();
    }

    static string Escape(string s, char q)
    {
        var sb = new StringBuilder(s.Length + 8);
        foreach (var c in s)
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c == q) sb.Append('\\').Append(c); else sb.Append(c);
                    break;
            }
        return sb.ToString();
    }

    sealed class Frame
    {
        public string? IdVal;
        public bool LangRoot;
        public List<(string key, int idx, string text, int start, int len, char q)> Pending = new();
    }

    sealed class Parser
    {
        readonly string s; int p; readonly bool lang; readonly string prefix;
        public List<SnbtUnit> Out = new();
        readonly Dictionary<string, int> seen = new();
        int anon, depth;

        public Parser(string s, bool lang, string prefix) { this.s = s; this.lang = lang; this.prefix = prefix; }

        void Ws()
        {
            while (p < s.Length)
            {
                char c = s[p];
                if (char.IsWhiteSpace(c) || c == ',') p++;
                else if (c == '/' && p + 1 < s.Length && s[p + 1] == '/') { while (p < s.Length && s[p] != '\n') p++; }
                else if (c == '#') { while (p < s.Length && s[p] != '\n') p++; }
                else break;
            }
        }

        public void ParseRoot() { Ws(); ParseValue(null, null, -1); }

        bool Wanted(Frame f, string key) => f.LangRoot || (!lang && InlineKeys.Contains(key));

        void ParseValue(Frame? parent, string? key, int idx)
        {
            Ws();
            if (p >= s.Length) return;
            char c = s[p];
            if (c == '{') ParseCompound();
            else if (c == '[') ParseList(parent, key);
            else if (c == '"' || c == '\'')
            {
                var (start, len, text, q) = ReadString();
                if (parent != null && key != null)
                {
                    if (key == "id" && !parent.LangRoot) parent.IdVal ??= text;
                    else if (Wanted(parent, key) && text.Length > 0) parent.Pending.Add((key, idx, text, start, len, q));
                }
            }
            else while (p < s.Length && ",}]\r\n\t ".IndexOf(s[p]) < 0) p++;   // sayı, true/false, 1b gibi
        }

        void ParseList(Frame? parent, string? key)
        {
            p++; // [
            Ws();
            // Tipli diziler: [I; 1,2,3] [B; ...] [L; ...]
            if (p + 1 < s.Length && "BIL".IndexOf(s[p]) >= 0 && s[p + 1] == ';')
            { while (p < s.Length && s[p] != ']') p++; if (p < s.Length) p++; return; }
            int idx = 0;
            while (true)
            {
                Ws();
                if (p >= s.Length) return;
                if (s[p] == ']') { p++; return; }
                int before = p;
                ParseValue(parent, key, idx++);
                if (p == before) p++;   // sonsuz döngü koruması
            }
        }

        void ParseCompound()
        {
            p++; // {
            var f = new Frame { LangRoot = lang && depth == 0 };
            depth++;
            while (true)
            {
                Ws();
                if (p >= s.Length) break;
                if (s[p] == '}') { p++; break; }
                string k;
                if (s[p] == '"' || s[p] == '\'') k = ReadString().text;
                else
                {
                    int st = p;
                    while (p < s.Length && s[p] != ':' && s[p] != '}' && !char.IsWhiteSpace(s[p])) p++;
                    k = s[st..p];
                }
                Ws();
                if (p < s.Length && s[p] == ':') p++; else { if (p < s.Length && s[p] != '}') p++; continue; }
                ParseValue(f, k, -1);
            }
            depth--;
            string local = f.IdVal ?? ("n" + (anon++));
            foreach (var (key, idx, text, start, len, q) in f.Pending)
            {
                string id = f.LangRoot ? key : $"{local}.{key}";
                if (idx >= 0) id += f.LangRoot ? $"[{idx}]" : $".{idx}";
                id = prefix + id;
                if (seen.TryGetValue(id, out var n)) { seen[id] = n + 1; id += "#" + n; } else seen[id] = 1;
                Out.Add(new SnbtUnit(id, text, start, len, q));
            }
        }

        (int start, int len, string text, char q) ReadString()
        {
            char q = s[p]; int start = p; p++;
            var sb = new StringBuilder();
            while (p < s.Length && s[p] != q)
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
                    default: sb.Append(e); break;   // \\ \" \' \/
                }
            }
            if (p < s.Length) p++; // kapanış tırnağı
            return (start, p - start, sb.ToString(), q);
        }
    }
}
