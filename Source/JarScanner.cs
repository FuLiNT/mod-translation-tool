using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

public enum SourceKind { Lang, SnbtInline, SnbtLang, PatchouliJson, ScriptText }

public sealed class LangSource
{
    public SourceKind Kind = SourceKind.Lang;
    /// <summary>Patchouli: çıktı klasörü (göreli) ve kaynak paketine mi yoksa ek içerik klasörüne mi yazılacağı.</summary>
    public string OutPrefix = "";
    public bool ToPack;
    /// <summary>SNBT kaynaklarında: görev dosyaları (göreli yol, metin). Çıktı üretirken yeniden yazılır.</summary>
    public List<(string rel, string text)>? Files;
    public bool Ext => Kind != SourceKind.Lang;   // genişletilmiş yer tutucu kuralları
    public string Ns = "";
    public string JarName = "";
    public string Sha1 = "";
    public string ModId = "";
    public string Version = "";
    /// <summary>Jar'dan okunan lisans metni/SPDX (yoksa boş; "bilinmiyor" da olabilir).</summary>
    public string Lisans = "";
    public LangFormat Format;
    public string EnText = "";
    public LangData? JarTr;       // jarın kendi tr_tr dosyası (varsa)

    LangData? en;
    public LangData? En => en ??= LangData.Parse(EnText, Format);
}

public static class JarScanner
{
    static readonly Regex PatRx = new(@"^assets/([^/]+)/patchouli_books/([^/]+)/en_us/(.+\.json)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Patchouli JSON dosya kümesinden bir kaynak üretir (çevrilecek metin yoksa null).</summary>
    static LangSource? MakeJson(SourceKind kind, string ns, string jarName, string modId, string sha1,
        List<(string rel, string text)> files, string outPrefix, bool toPack)
    {
        var d = new LangData(LangFormat.Json);
        var kept = new List<(string rel, string text)>();
        foreach (var (rel, text) in files.OrderBy(f => f.rel, StringComparer.Ordinal))
        {
            var units = PatchouliJson.Extract(text, rel + "::");
            if (units.Count == 0) continue;
            foreach (var u in units) d.Set(u.Id, u.Text);
            kept.Add((rel, text));
        }
        if (d.Count == 0) return null;
        return new LangSource
        {
            Kind = kind, Ns = ns, Format = LangFormat.Json, JarName = jarName, ModId = modId, Version = "",
            Sha1 = sha1, EnText = d.Serialize(), Files = kept, OutPrefix = outPrefix, ToPack = toPack
        };
    }

    /// <summary>Oyun klasöründeki dış Patchouli kitapları: patchouli_books/&lt;kitap&gt;/en_us/**.json</summary>
    public static List<LangSource> ScanPatchouliLoose(string gameRoot, Action<string>? log = null)
    {
        var list = new List<LangSource>();
        var root = Path.Combine(gameRoot, "patchouli_books");
        if (!Directory.Exists(root)) return list;
        var utf8 = new UTF8Encoding(false);
        foreach (var book in Directory.GetDirectories(root))
        {
            var en = Path.Combine(book, "en_us");
            if (!Directory.Exists(en)) continue;
            try
            {
                var files = Directory.GetFiles(en, "*.json", SearchOption.AllDirectories)
                    .Select(f => (rel: Path.GetRelativePath(en, f).Replace('\\', '/'), text: File.ReadAllText(f, utf8).TrimStart('﻿'))).ToList();
                var name = Path.GetFileName(book);
                var sha = Convert.ToHexString(SHA1.HashData(utf8.GetBytes(string.Join("\n", files.OrderBy(f => f.rel, StringComparer.Ordinal).Select(f => f.rel + "\n" + f.text))))).ToLowerInvariant();
                var s = MakeJson(SourceKind.PatchouliJson, $"patchouli-{name}", $"patchouli_books/{name}", name, sha, files,
                    $"patchouli_books/{name}/{Dil.Code}/", false);
                if (s != null) { s.Version = "dosya"; list.Add(s); }
            }
            catch (Exception ex) { log?.Invoke($"Patchouli okunamadı: {book} ({ex.Message})"); }
        }
        return list;
    }

    /// <summary>KubeJS (.js) ve CraftTweaker (.zs) betiklerindeki metinler. DENEYSEL.</summary>
    public static List<LangSource> ScanScripts(string gameRoot, Action<string>? log = null)
    {
        var list = new List<LangSource>();
        var utf8 = new UTF8Encoding(false);
        var skip = new[] { "assets", "data", "config", "exported", "node_modules" };
        var files = new List<string>();
        void Collect(string dir, string pattern, int depth)
        {
            if (!Directory.Exists(dir) || depth > 5) return;
            files.AddRange(Directory.GetFiles(dir, pattern));
            foreach (var d in Directory.GetDirectories(dir))
                if (!skip.Contains(Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)) Collect(d, pattern, depth + 1);
        }
        Collect(Path.Combine(gameRoot, "kubejs"), "*.js", 0);
        Collect(Path.Combine(gameRoot, "scripts"), "*.zs", 0);
        var dd = new LangData(LangFormat.Json); var kept = new List<(string rel, string text)>(); var hash = new StringBuilder();
        foreach (var f in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var rel = Path.GetRelativePath(gameRoot, f).Replace('\\', '/');
                var t = File.ReadAllText(f, utf8).TrimStart('﻿');
                var units = ScriptText.Extract(t, rel + "::");
                if (units.Count == 0) continue;
                foreach (var u in units) dd.Set(u.Id, u.Text);
                kept.Add((rel, t)); hash.Append(rel).Append('\n').Append(t).Append('\n');
            }
            catch (Exception ex) { log?.Invoke($"Betik okunamadı: {f} ({ex.Message})"); }
        }
        if (dd.Count > 0)
            list.Add(new LangSource
            {
                Kind = SourceKind.ScriptText, Ns = "betikler", Format = LangFormat.Json, JarName = "kubejs/scripts (betikler, deneysel)",
                ModId = "betikler", Version = "dosya", Files = kept, EnText = dd.Serialize(),
                Sha1 = Convert.ToHexString(SHA1.HashData(utf8.GetBytes(hash.ToString()))).ToLowerInvariant()
            });
        return list;
    }

    static Regex LangRx => new(@"^assets/([^/]+)/lang/(en_us|" + Dil.Code + @")\.(lang|json)$", RegexOptions.IgnoreCase);

    static string ReadText(ZipArchiveEntry e)
    {
        using var s = e.Open();
        using var r = new StreamReader(s, new UTF8Encoding(false), true);
        return r.ReadToEnd().TrimStart('\uFEFF');
    }

    public static List<LangSource> Scan(string modsDir, Action<string>? log = null)
    {
        var list = new List<LangSource>();
        var langRx = LangRx;
        foreach (var jar in Directory.GetFiles(modsDir, "*.jar").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var sha1 = ShaCache.Get(jar);

                using var z = ZipFile.OpenRead(jar);
                var ens = new Dictionary<string, (LangFormat f, string t)>();
                var trs = new Dictionary<string, (LangFormat f, string t)>();
                var books = new Dictionary<(string mod, string book), List<(string rel, string text)>>();
                foreach (var e in z.Entries)
                {
                    var pm = PatRx.Match(e.FullName);
                    if (pm.Success)
                    {
                        var bk = (pm.Groups[1].Value, pm.Groups[2].Value);
                        if (!books.TryGetValue(bk, out var bl)) books[bk] = bl = new();
                        bl.Add((pm.Groups[3].Value, ReadText(e)));
                        continue;
                    }
                    var m = langRx.Match(e.FullName);
                    if (!m.Success) continue;
                    var ns = m.Groups[1].Value;
                    var f = m.Groups[3].Value.Equals("lang", StringComparison.OrdinalIgnoreCase) ? LangFormat.Lang : LangFormat.Json;
                    var dict = m.Groups[2].Value.Equals("en_us", StringComparison.OrdinalIgnoreCase) ? ens : trs;
                    dict[ns] = (f, ReadText(e));
                }
                var (id, ver) = ReadMeta(z);
                var lisans = (ens.Count > 0 || books.Count > 0) ? JarLisans.Oku(z) : "";
                foreach (var ((bmod, bname), files) in books)
                {
                    var ps = MakeJson(SourceKind.PatchouliJson, $"patchouli-{bmod}-{bname}", Path.GetFileName(jar), bmod, sha1, files,
                        $"assets/{bmod}/patchouli_books/{bname}/{Dil.Code}/", true);
                    if (ps != null) { ps.Version = ver; ps.Lisans = lisans; list.Add(ps); }
                }
                if (ens.Count == 0) continue;
                foreach (var (ns, (f, text)) in ens)
                {
                    var s = new LangSource
                    {
                        Ns = ns, JarName = Path.GetFileName(jar), Sha1 = sha1,
                        ModId = id, Version = ver, Format = f, EnText = text, Lisans = lisans
                    };
                    if (trs.TryGetValue(ns, out var tr)) s.JarTr = LangData.Parse(tr.t, tr.f);
                    list.Add(s);
                }
            }
            catch (Exception ex) { log?.Invoke($"Okunamadı: {Path.GetFileName(jar)} ({ex.Message})"); }
        }
        ShaCache.Save();
        return list;
    }

    static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "mods", "saves", "logs", "crash-reports", "screenshots", "shaderpacks", "resourcepacks",
        "texturepacks", "server-resource-packs", "versions", "libraries", ".mixin.out", "backups",
        "bakup", "xaero", "journeymap", "schematics", "cache", ".git"
    };

    /// <summary>
    /// Oyun klasöründeki jar dışı dil dosyaları (görev kitapları, kubejs, openloader vb.):
    /// .../&lt;ad alanı&gt;/lang/en_us.(lang|json). Örn. resources/betterquesting/lang/en_us.lang
    /// </summary>
    public static List<LangSource> ScanLoose(string gameRoot, Action<string>? log = null)
    {
        var list = new List<LangSource>();
        void Walk(string dir, int depth)
        {
            if (depth > 8) return;
            IEnumerable<string> subs;
            try { subs = Directory.GetDirectories(dir); } catch { return; }
            foreach (var s in subs)
            {
                var name = Path.GetFileName(s);
                if (SkipDirs.Contains(name) || name.StartsWith("XaeroWaypoints", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals("lang", StringComparison.OrdinalIgnoreCase))
                {
                    var nsDir = Path.GetDirectoryName(s)!;
                    var ns = Path.GetFileName(nsDir);
                    foreach (var f in Directory.GetFiles(s))
                    {
                        var fn = Path.GetFileName(f);
                        var m = Regex.Match(fn, @"^en_us\.(lang|json)$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;
                        try
                        {
                            var fmt = m.Groups[1].Value.Equals("lang", StringComparison.OrdinalIgnoreCase) ? LangFormat.Lang : LangFormat.Json;
                            var bytes = File.ReadAllBytes(f);
                            var text = new UTF8Encoding(false).GetString(bytes).TrimStart('﻿');
                            var src = new LangSource
                            {
                                Ns = ns, JarName = Path.GetRelativePath(gameRoot, f).Replace('\\', '/'),
                                Sha1 = Convert.ToHexString(SHA1.HashData(bytes)).ToLowerInvariant(),
                                ModId = ns, Version = "dosya", Format = fmt, EnText = text
                            };
                            foreach (var trf in Directory.GetFiles(s, Dil.Code + ".*"))
                            {
                                var tf = trf.EndsWith(".lang", StringComparison.OrdinalIgnoreCase) ? LangFormat.Lang : LangFormat.Json;
                                src.JarTr = LangData.Parse(File.ReadAllText(trf, Encoding.UTF8), tf);
                                break;
                            }
                            list.Add(src);
                        }
                        catch (Exception ex) { log?.Invoke($"Okunamadı: {f} ({ex.Message})"); }
                    }
                }
                else Walk(s, depth + 1);
            }
        }
        Walk(gameRoot, 0);
        return list;
    }

    /// <summary>
    /// FTB Quests görev klasörleri (config/ftbquests/quests, defaultconfigs/ftbquests/quests):
    /// lang/en_us.snbt varsa dil dosyası olarak, chapters/*.snbt içindeki title/subtitle/description satır içi metin olarak.
    /// </summary>
    public static List<LangSource> ScanFtbQuests(string gameRoot, Action<string>? log = null)
    {
        var list = new List<LangSource>();
        var utf8 = new UTF8Encoding(false);
        foreach (var rel in new[] { "config/ftbquests/quests", "config/ftbquests/normal", "defaultconfigs/ftbquests/quests" })
        {
            var root = Path.Combine(gameRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(root)) continue;
            try
            {
                var files = Directory.GetFiles(root, "*.snbt", SearchOption.AllDirectories)
                    .Select(f => (rel: Path.GetRelativePath(root, f).Replace('\\', '/'), f))
                    .OrderBy(x => x.rel, StringComparer.Ordinal).ToList();

                // 1) Dil dosyası (1.21 tarzı)
                var langFile = files.FirstOrDefault(x => x.rel.Equals("lang/en_us.snbt", StringComparison.OrdinalIgnoreCase));
                if (langFile.f != null)
                {
                    var text = File.ReadAllText(langFile.f, utf8).TrimStart('﻿');
                    var d = new LangData(LangFormat.Json);
                    foreach (var u in Snbt.Extract(text, true)) d.Set(u.Id, u.Text);
                    if (d.Count > 0)
                        list.Add(new LangSource
                        {
                            Kind = SourceKind.SnbtLang, Ns = "ftbquests-lang", Format = LangFormat.Json,
                            JarName = $"{rel}/lang/en_us.snbt", ModId = "ftbquests", Version = "dosya",
                            Sha1 = Convert.ToHexString(SHA1.HashData(utf8.GetBytes(text))).ToLowerInvariant(),
                            EnText = d.Serialize(), Files = new() { ("lang/en_us.snbt", text) }
                        });
                }

                // 1b) Bölünmüş dil klasörü (FTB Quests Lang Splitter): lang/en_us/**.snbt, varsa lang/<hedef>/ aynı yollarla
                var splitDir = Path.Combine(root, "lang", "en_us");
                if (langFile.f == null && Directory.Exists(splitDir))
                {
                    var ds = new LangData(LangFormat.Json); var kept = new List<(string rel, string text)>(); var h = new StringBuilder();
                    var existing = new LangData(LangFormat.Json);
                    var trDir = Path.Combine(root, "lang", Dil.Code);
                    foreach (var f in Directory.GetFiles(splitDir, "*.snbt", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                    {
                        var srel = Path.GetRelativePath(splitDir, f).Replace('\\', '/');
                        var t = File.ReadAllText(f, utf8).TrimStart('﻿');
                        var units = Snbt.Extract(t, true, srel + "::");
                        if (units.Count == 0) continue;
                        foreach (var u in units) ds.Set(u.Id, u.Text);
                        kept.Add((srel, t)); h.Append(srel).Append('\n').Append(t).Append('\n');
                        var trf = Path.Combine(trDir, srel.Replace('/', Path.DirectorySeparatorChar));
                        if (File.Exists(trf))
                            foreach (var u in Snbt.Extract(File.ReadAllText(trf, utf8).TrimStart('﻿'), true, srel + "::")) existing.Set(u.Id, u.Text);
                    }
                    if (ds.Count > 0)
                        list.Add(new LangSource
                        {
                            Kind = SourceKind.SnbtLang, Ns = "ftbquests-lang", Format = LangFormat.Json,
                            JarName = $"{rel}/lang/en_us/ (bölünmüş dil klasörü)", ModId = "ftbquests", Version = "dosya",
                            Sha1 = Convert.ToHexString(SHA1.HashData(utf8.GetBytes(h.ToString()))).ToLowerInvariant(),
                            EnText = ds.Serialize(), Files = kept, OutPrefix = $"lang/{Dil.Code}/",
                            JarTr = existing.Count > 0 ? existing : null
                        });
                }

                // 2) Satır içi metinler (1.20 tarzı)
                var inline = files.Where(x => !x.rel.StartsWith("lang/", StringComparison.OrdinalIgnoreCase)).ToList();
                var di = new LangData(LangFormat.Json);
                var texts = new List<(string rel, string text)>();
                var hash = new StringBuilder();
                foreach (var (r, f) in inline)
                {
                    var t = File.ReadAllText(f, utf8).TrimStart('﻿');
                    var units = Snbt.Extract(t, false, r + "::");
                    if (units.Count == 0) continue;
                    foreach (var u in units) di.Set(u.Id, u.Text);
                    texts.Add((r, t)); hash.Append(r).Append('\n').Append(t).Append('\n');
                }
                if (di.Count > 0)
                    list.Add(new LangSource
                    {
                        Kind = SourceKind.SnbtInline, Ns = "ftbquests", Format = LangFormat.Json,
                        JarName = $"{rel} (görevler)", ModId = "ftbquests", Version = "dosya",
                        Sha1 = Convert.ToHexString(SHA1.HashData(utf8.GetBytes(hash.ToString()))).ToLowerInvariant(),
                        EnText = di.Serialize(), Files = texts
                    });
            }
            catch (Exception ex) { log?.Invoke($"FTB Quests okunamadı: {rel} ({ex.Message})"); }
        }
        return list;
    }

    // En iyi çaba: mcmod.info (≤1.12), fabric.mod.json, mods.toml / neoforge.mods.toml
    internal static (string id, string ver) ReadMeta(ZipArchive z)
    {
        try
        {
            var e = z.GetEntry("mcmod.info");
            if (e != null)
            {
                var t = ReadText(e);
                var id = Regex.Match(t, "\"modid\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
                var ver = Regex.Match(t, "\"version\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
                return (id, ver);
            }
            e = z.GetEntry("fabric.mod.json");
            if (e != null)
            {
                using var doc = JsonDocument.Parse(ReadText(e));
                var r = doc.RootElement;
                return (r.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "",
                        r.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "");
            }
            e = z.GetEntry("META-INF/mods.toml") ?? z.GetEntry("META-INF/neoforge.mods.toml");
            if (e != null)
            {
                var t = ReadText(e);
                return (Regex.Match(t, "modId\\s*=\\s*\"([^\"]+)\"").Groups[1].Value,
                        Regex.Match(t, "(?m)^\\s*version\\s*=\\s*\"([^\"]+)\"").Groups[1].Value);
            }
        }
        catch { }
        return ("", "");
    }
}
