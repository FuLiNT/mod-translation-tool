using System.Security.Cryptography;
using System.Text.Json;

namespace ModTranslationTool;

/// <summary>Jar SHA-1 değerlerini (yol + boyut + değişiklik tarihi anahtarıyla) saklar; büyük paketlerde taramayı hızlandırır.</summary>
public static class ShaCache
{
    static Dictionary<string, string>? map;
    static bool dirty;
    public static int Hits, Misses;

    static string FilePath => AppYollari.Dosya("sha1cache.json");

    static Dictionary<string, string> Map()
    {
        if (map != null) return map;
        try { map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) ?? new(); }
        catch { map = new(); }
        return map;
    }

    public static string Get(string path)
    {
        var fi = new FileInfo(path);
        var sig = $"{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
        var m = Map();
        if (m.TryGetValue(path, out var v) && v.StartsWith(sig + "|", StringComparison.Ordinal)) { Hits++; return v[(sig.Length + 1)..]; }
        string sha;
        using (var fs = File.OpenRead(path)) sha = Convert.ToHexString(SHA1.HashData(fs)).ToLowerInvariant();
        m[path] = sig + "|" + sha; dirty = true; Misses++;
        return sha;
    }

    public static void Save()
    {
        if (!dirty || map == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(map));
            dirty = false;
        }
        catch { }
    }
}
