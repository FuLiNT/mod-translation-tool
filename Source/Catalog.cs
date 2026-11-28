using System.Text;
using System.Text.Json;

namespace ModTranslationTool;

public sealed class MatchResult
{
    public LangSource Src = null!;
    public Dictionary<string, string> Tr = new(StringComparer.Ordinal); // katalogdan gelen çeviriler
    public List<string> Missing = new();
    public int Neutral;   // çevrilecek metni olmayanlar (sayı, %s vb.)
    public int FromJar;   // jarın kendi Türkçesi olanlar
    public int Added;     // eksik ve kataloğun hiç görmediği anahtarlar (yeni)
    public int Changed;   // eksik ve katalogda farklı İngilizce metinle bulunan anahtarlar (değişmiş)
    public int Removed;   // katalogdaki önceki sürümde olup şimdi olmayan anahtarlar
    public int Total => Src.En?.Count ?? 0;

    public string Status =>
        Total == 0 ? "Boş/okunamadı" :
        Missing.Count > 0 ? (Tr.Count > 0 ? "Kısmi" : "Yeni") :
        Tr.Count > 0 ? "Hazır" :
        FromJar > 0 ? "Jar'da var" : "Gerekmiyor";
}

public sealed class ImportReport
{
    public int Namespaces, Accepted, Rejected;
    public List<string> Lines = new();
}

/// <summary>Katalog: store/&lt;ad alanı&gt;/&lt;sha1&gt;/{en_us,tr_tr}.{lang|json} + meta.json</summary>
public sealed class Catalog
{
    readonly string store;
    readonly Dictionary<string, List<(LangData en, LangData tr)>> cache = new();

    public Catalog(string root) { Root = root; store = Path.Combine(root, Dil.StoreFolder); }
    public string Root { get; }
    public string StoreDir => store;
    public void ClearCache() => cache.Clear();

    internal static LangData? LoadAny(string dir, string name)
    {
        foreach (var f in new[] { LangFormat.Lang, LangFormat.Json })
        {
            var p = Path.Combine(dir, $"{name}.{LangData.Ext(f)}");
            if (File.Exists(p)) return LangData.Parse(File.ReadAllText(p, Encoding.UTF8), f);
        }
        return null;
    }

    // Aynı ad alanının tüm kayıtları; tam sha1 eşleşmesi öne alınır.
    List<(LangData en, LangData tr)> Memory(string ns, string sha1)
    {
        var key = ns + "|" + sha1;
        if (cache.TryGetValue(key, out var hit)) return hit;
        var res = new List<(LangData, LangData)>();
        var nsDir = Path.Combine(store, ns);
        if (Directory.Exists(nsDir))
        {
            foreach (var d in Directory.GetDirectories(nsDir)
                         .OrderBy(x => Path.GetFileName(x) == sha1 ? 0 : 1)
                         .ThenByDescending(x => Directory.GetLastWriteTimeUtc(x)))
            {
                var en = LoadAny(d, "en_us"); var tr = LoadAny(d, Dil.Code);
                if (en != null && tr != null) res.Add((en, tr));
            }
        }
        cache[key] = res;
        return res;
    }

    public MatchResult Match(LangSource s)
    {
        var r = new MatchResult { Src = s };
        var en = s.En;
        if (en == null) return r;
        var mem = Memory(s.Ns, s.Sha1);
        bool ext = s.Ext;
        foreach (var k in en.Keys)
        {
            var v = en.Values[k];
            if (s.JarTr != null && s.JarTr.Values.ContainsKey(k)) { r.FromJar++; continue; }
            if (!LangData.HasLetters(v, ext)) { r.Neutral++; continue; }
            string? found = null;
            foreach (var (me, mt) in mem)
                if (me.Values.TryGetValue(k, out var ev) && ev == v &&
                    mt.Values.TryGetValue(k, out var tv) && !string.IsNullOrWhiteSpace(tv)) { found = tv; break; }
            if (found != null) { r.Tr[k] = found; continue; }
            r.Missing.Add(k);
            if (mem.Any(m => m.en.Values.ContainsKey(k))) r.Changed++; else r.Added++;
        }
        if (mem.Count > 0) r.Removed = mem[0].en.Keys.Count(k => !en.Values.ContainsKey(k));
        return r;
    }

    /// <summary>Tüm katalogdaki (ad alanı fark etmeksizin) çevrilmiş satırlar: (İngilizce, Türkçe) çiftleri.</summary>
    public IEnumerable<(string ns, string key, string en, string tr)> AllPairs()
    {
        if (!Directory.Exists(store)) yield break;
        foreach (var nsDir in Directory.GetDirectories(store))
            foreach (var d in Directory.GetDirectories(nsDir))
            {
                var en = LoadAny(d, "en_us"); var tr = LoadAny(d, Dil.Code);
                if (en == null || tr == null) continue;
                foreach (var k in tr.Keys)
                    if (en.Values.TryGetValue(k, out var e) && !string.IsNullOrWhiteSpace(tr.Values[k]))
                        yield return (Path.GetFileName(nsDir), k, e, tr.Values[k]);
            }
    }

    /// <summary>İngilizce metin → en sık kullanılan çeviri (ad alanları arası ortak metin belleği).</summary>
    public Dictionary<string, string> TextMemory()
    {
        var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        foreach (var (_, _, en, tr) in AllPairs())
        {
            if (en.Length < 3 || !LangData.HasLetters(en, true)) continue;
            if (!counts.TryGetValue(en, out var c)) counts[en] = c = new(StringComparer.Ordinal);
            c[tr] = c.GetValueOrDefault(tr) + 1;
        }
        return counts.ToDictionary(x => x.Key, x => x.Value.OrderByDescending(y => y.Value).First().Key, StringComparer.Ordinal);
    }

    /// <summary>Verilen anahtarların çevirisini katalogdan siler (yeniden çevrilmek üzere "eksik" olur).</summary>
    public int RemoveKeys(string ns, IEnumerable<(string key, string en)> items)
    {
        int removed = 0;
        var nsDir = Path.Combine(store, ns);
        if (!Directory.Exists(nsDir)) return 0;
        var list = items.ToList();
        foreach (var d in Directory.GetDirectories(nsDir))
        {
            var en = LoadAny(d, "en_us"); var tr = LoadAny(d, Dil.Code);
            if (en == null || tr == null) continue;
            bool changed = false;
            foreach (var (key, enText) in list)
                if (en.Values.TryGetValue(key, out var ev) && ev == enText && tr.Values.Remove(key))
                { tr.Keys.Remove(key); changed = true; removed++; }
            if (changed)
                File.WriteAllText(Path.Combine(d, $"{Dil.Code}.{LangData.Ext(tr.Format)}"), tr.Serialize(), new UTF8Encoding(false));
        }
        cache.Clear();
        return removed;
    }

    void Save(MatchResult cur, LangData merged, string mc)
    {
        var s = cur.Src; var en = s.En!;
        var dir = Path.Combine(store, s.Ns, s.Sha1);
        Directory.CreateDirectory(dir);
        var utf8 = new UTF8Encoding(false);
        var ext = LangData.Ext(en.Format);
        File.WriteAllText(Path.Combine(dir, $"en_us.{ext}"), s.EnText, utf8);
        File.WriteAllText(Path.Combine(dir, $"{Dil.Code}.{ext}"), merged.Serialize(), utf8);
        // Lisans (jar'dan okunmuşsa) meta.json'a yazılır; bu kaynakta yoksa önceki kayıttaki bilinen lisans korunur.
        var metaYol = Path.Combine(dir, "meta.json");
        var lisans = s.Lisans;
        if (lisans.Length == 0 || lisans == JarLisans.Bilinmiyor)
            try
            {
                if (File.Exists(metaYol))
                {
                    using var eski = JsonDocument.Parse(File.ReadAllText(metaYol, utf8));
                    if (eski.RootElement.TryGetProperty("lisans", out var lv) && lv.ValueKind == JsonValueKind.String && (lv.GetString() ?? "").Length > 0)
                        lisans = lv.GetString()!;
                }
            }
            catch { }
        var meta = new Dictionary<string, object>
        {
            ["jar"] = s.JarName, ["modid"] = s.ModId, ["surum"] = s.Version, ["mc"] = mc,
            ["tarih"] = DateTime.Now.ToString("yyyy-MM-dd"), ["anahtar"] = en.Count, ["cevrilen"] = merged.Count
        };
        if (lisans.Length > 0) meta["lisans"] = lisans;
        File.WriteAllText(metaYol, JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), utf8);
        cache.Clear();
    }

    /// <summary>
    /// Çevrilmiş satırlardan yer tutucuları uyumlu olanları kataloğa işler ve <paramref name="cur"/> nesnesini günceller
    /// (kabul edilenler Tr'ye girer, Missing'den çıkar).
    /// </summary>
    public (int accepted, int rejected, List<string> notes) Import(MatchResult cur, LangData tr, string mc)
    {
        var s = cur.Src; var en = s.En!; bool ext = s.Ext;
        var merged = new LangData(en.Format);
        var notes = new List<string>();
        var newOnes = new Dictionary<string, string>();
        int rej = 0;
        foreach (var k in en.Keys)
        {
            if (cur.Tr.TryGetValue(k, out var old)) { merged.Set(k, old); continue; }
            if (!tr.Values.TryGetValue(k, out var tv)) continue;
            if (s.JarTr != null && s.JarTr.Values.ContainsKey(k)) continue;
            if (!LangData.HasLetters(en.Values[k], ext)) continue;
            if (string.IsNullOrWhiteSpace(tv) || LangData.Tokens(en.Values[k], ext) != LangData.Tokens(tv, ext))
            { rej++; notes.Add($"RED [{s.Ns}] {k}\n   EN: {en.Values[k]}\n   TR: {tv}"); continue; }
            merged.Set(k, tv); newOnes[k] = tv;
        }
        if (newOnes.Count == 0) return (0, rej, notes);
        Save(cur, merged, mc);
        foreach (var (k, v) in newOnes) { cur.Tr[k] = v; cur.Missing.Remove(k); }
        return (newOnes.Count, rej, notes);
    }

    /// <summary>Var olan çevirileri düzenler (yer tutucu uyumu zorunlu). Eksik anahtarlar da eklenebilir.</summary>
    public (int accepted, int rejected, List<string> notes) Update(MatchResult cur, Dictionary<string, string> edits, string mc)
    {
        var s = cur.Src; var en = s.En!; bool ext = s.Ext;
        var notes = new List<string>(); int acc = 0, rej = 0;
        var tr = new Dictionary<string, string>(cur.Tr, StringComparer.Ordinal);
        foreach (var (k, v) in edits)
        {
            if (!en.Values.TryGetValue(k, out var e)) continue;
            if (string.IsNullOrWhiteSpace(v) || LangData.Tokens(e, ext) != LangData.Tokens(v, ext))
            { rej++; notes.Add(Yerel.T("catalog.reject", s.Ns, k)); continue; }
            tr[k] = v; acc++;
        }
        if (acc == 0) return (0, rej, notes);
        var merged = new LangData(en.Format);
        foreach (var k in en.Keys) if (tr.TryGetValue(k, out var v)) merged.Set(k, v);
        Save(cur, merged, mc);
        foreach (var (k, v) in tr) { cur.Tr[k] = v; cur.Missing.Remove(k); }
        return (acc, rej, notes);
    }
}
