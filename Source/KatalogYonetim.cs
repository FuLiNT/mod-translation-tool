using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace ModTranslationTool;

public sealed record CatalogEntry(string Ns, string Sha1, string Jar, string ModId, string Version,
    string Mc, string Date, int Keys, int Translated, long Bytes, string Dir);

/// <summary>Katalog bakımı: liste, istatistik, silme, temizlik, yedek/geri yükleme, CSV.</summary>
public static class KatalogYonetim
{
    public static List<CatalogEntry> Entries(Catalog cat)
    {
        var list = new List<CatalogEntry>();
        if (!Directory.Exists(cat.StoreDir)) return list;
        foreach (var nsDir in Directory.GetDirectories(cat.StoreDir))
            foreach (var d in Directory.GetDirectories(nsDir))
            {
                string jar = "", id = "", ver = "", mc = "";
                string date = Directory.GetLastWriteTime(d).ToString("yyyy-MM-dd");
                int keys = 0, tr = 0;
                try
                {
                    var mp = Path.Combine(d, "meta.json");
                    if (File.Exists(mp))
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(mp, Encoding.UTF8));
                        var r = doc.RootElement;
                        string S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                        int I(string n) => r.TryGetProperty(n, out var v) && v.TryGetInt32(out var i) ? i : 0;
                        jar = S("jar"); id = S("modid"); ver = S("surum"); mc = S("mc");
                        if (S("tarih").Length > 0) date = S("tarih");
                        keys = I("anahtar"); tr = I("cevrilen");
                    }
                }
                catch { }
                long bytes = Directory.GetFiles(d).Sum(f => new FileInfo(f).Length);
                list.Add(new CatalogEntry(Path.GetFileName(nsDir), Path.GetFileName(d), jar, id, ver, mc, date, keys, tr, bytes, d));
            }
        return list.OrderBy(e => e.Ns, StringComparer.OrdinalIgnoreCase).ThenByDescending(e => e.Date).ToList();
    }

    public static string Ozet(List<CatalogEntry> e) =>
        Yerel.T("catalog.summary", e.Select(x => x.Ns).Distinct().Count(), e.Count, e.Sum(x => x.Translated), (e.Sum(x => x.Bytes) / 1024.0 / 1024.0).ToString("F2"));

    public static int Delete(Catalog cat, IEnumerable<CatalogEntry> items)
    {
        int n = 0;
        foreach (var e in items)
        {
            try
            {
                if (!Directory.Exists(e.Dir)) continue;
                Directory.Delete(e.Dir, true); n++;
                var parent = Path.GetDirectoryName(e.Dir)!;
                if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
            }
            catch { }
        }
        cat.ClearCache();
        return n;
    }

    /// <summary>Her ad alanında en yeni <paramref name="keep"/> kaydı tutar, gerisini siler.</summary>
    public static int Prune(Catalog cat, int keep)
    {
        var old = Entries(cat).GroupBy(e => e.Ns).SelectMany(g => g.OrderByDescending(e => e.Date).Skip(keep)).ToList();
        return Delete(cat, old);
    }

    public static int Backup(Catalog cat, string zipPath)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);
        var files = Directory.Exists(cat.StoreDir) ? Directory.GetFiles(cat.StoreDir, "*", SearchOption.AllDirectories) : Array.Empty<string>();
        using var z = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var f in files)
            z.CreateEntryFromFile(f, Path.GetRelativePath(cat.StoreDir, f).Replace('\\', '/'), CompressionLevel.Optimal);
        return files.Length;
    }

    public static string AutoBackupDir(Catalog cat) => Path.Combine(cat.Root, "yedekler");

    /// <summary>
    /// Kataloğu değiştiren işlemlerden önce otomatik yedek alır (en fazla 10 dakikada bir, son 5 yedek tutulur).
    /// Geri dönmek için "Geri yükle" ile yedekler klasöründeki zip seçilir.
    /// </summary>
    public static string? AutoBackup(Catalog cat)
    {
        try
        {
            if (!Directory.Exists(cat.StoreDir) || !Directory.EnumerateFiles(cat.StoreDir, "*", SearchOption.AllDirectories).Any()) return null;
            var dir = AutoBackupDir(cat);
            Directory.CreateDirectory(dir);
            var prefix = "otomatik-" + Dil.Code + "-";
            var old = Directory.GetFiles(dir, prefix + "*.zip").OrderByDescending(f => f).ToList();
            if (old.Count > 0 && DateTime.Now - File.GetLastWriteTime(old[0]) < TimeSpan.FromMinutes(10)) return null;
            var path = Path.Combine(dir, $"{prefix}{DateTime.Now:yyyyMMdd-HHmmss}.zip");
            Backup(cat, path);
            foreach (var f in old.Skip(4)) File.Delete(f);
            return path;
        }
        catch { return null; }
    }

    /// <returns>(eklenen dosya, atlanan dosya)</returns>
    public static (int added, int skipped) Restore(Catalog cat, string zipPath, bool overwrite)
    {
        int add = 0, skip = 0;
        var root = Path.GetFullPath(cat.StoreDir) + Path.DirectorySeparatorChar;
        using var z = ZipFile.OpenRead(zipPath);
        foreach (var e in z.Entries)
        {
            if (e.FullName.EndsWith('/') || e.Name.Length == 0) continue;
            var target = Path.GetFullPath(Path.Combine(cat.StoreDir, e.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { skip++; continue; }   // zip-slip koruması
            if (File.Exists(target) && !overwrite) { skip++; continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            e.ExtractToFile(target, true); add++;
        }
        cat.ClearCache();
        return (add, skip);
    }

    public static void Csv(List<CatalogEntry> e, string path)
    {
        string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var sb = new StringBuilder("ad_alani,mod_id,jar,surum,mc,sha1,anahtar,cevrilen,tarih\r\n");
        foreach (var x in e)
            sb.Append(string.Join(",", Q(x.Ns), Q(x.ModId), Q(x.Jar), Q(x.Version), Q(x.Mc), x.Sha1, x.Keys, x.Translated, x.Date)).Append("\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }
}
