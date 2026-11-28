using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

public sealed class PrismInstance
{
    public string Name = "", Dir = "", GameDir = "", Mc = "", Loader = "";
    public string ModsDir => Path.Combine(GameDir, "mods");
    public override string ToString() => $"{Name}  [{Mc}{(Loader.Length > 0 ? " " + Loader : "")}]";
}

public static class Prism
{
    static string DataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrismLauncher");

    public static List<PrismInstance> Instances()
    {
        var list = new List<PrismInstance>();
        try
        {
            var root = Path.Combine(DataDir, "instances");
            var cfg = Path.Combine(DataDir, "prismlauncher.cfg");
            if (File.Exists(cfg))
            {
                var m = Regex.Match(File.ReadAllText(cfg), @"(?m)^InstanceDir=(.+)$");
                if (m.Success && Directory.Exists(m.Groups[1].Value.Trim())) root = m.Groups[1].Value.Trim();
            }
            if (!Directory.Exists(root)) return list;
            foreach (var d in Directory.GetDirectories(root))
            {
                var pack = Path.Combine(d, "mmc-pack.json");
                if (!File.Exists(pack)) continue;
                var inst = new PrismInstance { Dir = d, Name = Path.GetFileName(d) };
                var icfg = Path.Combine(d, "instance.cfg");
                if (File.Exists(icfg))
                {
                    var m = Regex.Match(File.ReadAllText(icfg), @"(?m)^name=(.+)$");
                    if (m.Success) inst.Name = m.Groups[1].Value.Trim();
                }
                inst.GameDir = Directory.Exists(Path.Combine(d, "minecraft")) ? Path.Combine(d, "minecraft") : Path.Combine(d, ".minecraft");
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(pack));
                    foreach (var c in doc.RootElement.GetProperty("components").EnumerateArray())
                    {
                        var uid = c.GetProperty("uid").GetString() ?? "";
                        var ver = c.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
                        switch (uid)
                        {
                            case "net.minecraft": inst.Mc = ver; break;
                            case "net.minecraftforge": inst.Loader = "Forge"; break;
                            case "net.neoforged": inst.Loader = "NeoForge"; break;
                            case "net.fabricmc.fabric-loader": inst.Loader = "Fabric"; break;
                            case "org.quiltmc.quilt-loader": inst.Loader = "Quilt"; break;
                        }
                    }
                }
                catch { }
                list.Add(inst);
            }
        }
        catch { }
        return list.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string PackPrefix => Dil.PackPrefix;

    /// <summary>Oyun açıkken logs/latest.log başka süreç tarafından kilitlidir; bu yüzden açılamıyorsa oyun çalışıyor kabul edilir.</summary>
    public static bool IsRunning(string gameDir)
    {
        var log = Path.Combine(gameDir, "logs", "latest.log");
        if (!File.Exists(log)) return false;
        try { using var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.None); return false; }
        catch (IOException) { return true; }
        catch { return false; }
    }

    /// <summary>
    /// resourcepacks klasöründeki "Mod-Translation-*.zip" (ve eski "Turkce-Ceviri*.zip") paketlerini siler ve options.txt'ten çıkarır.
    /// <paramref name="resetLang"/> true ise dili lang:en_us yapar.
    /// </summary>
    static string[] Prefixes() => new[] { Dil.PackPrefix, Dil.LegacyPackPrefix };

    public static int RemovePacks(string gameDir, bool resetLang)
    {
        int n = 0;
        var rp = Path.Combine(gameDir, "resourcepacks");
        if (Directory.Exists(rp))
            foreach (var pre in Prefixes())
                foreach (var f in Directory.GetFiles(rp, pre + "*.zip")) { File.Delete(f); n++; }

        var path = Path.Combine(gameDir, "options.txt");
        if (!File.Exists(path)) return n;
        File.Copy(path, path + ".bak", true);
        var lines = File.ReadAllLines(path, Encoding.UTF8).ToList();
        int ri = lines.FindIndex(l => l.StartsWith("resourcePacks:"));
        if (ri >= 0)
        {
            try
            {
                var packs = JsonSerializer.Deserialize<List<string>>(lines[ri]["resourcePacks:".Length..]) ?? new();
                packs.RemoveAll(x => Prefixes().Any(pre => x.StartsWith("file/" + pre, StringComparison.OrdinalIgnoreCase) ||
                                                    x.StartsWith(pre, StringComparison.OrdinalIgnoreCase)));
                lines[ri] = "resourcePacks:" + JsonSerializer.Serialize(packs);
            }
            catch { }
        }
        if (resetLang)
        {
            int li = lines.FindIndex(l => l.StartsWith("lang:"));
            if (li >= 0) lines[li] = "lang:en_us";
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        return n;
    }

    /// <summary>options.txt'e paketi ve lang:tr_tr satırını ekler. Önce .bak yedeği alır.</summary>
    /// <param name="legacyNames">true: Minecraft 1.12 ve öncesi; options.txt'te paket adı "file/" ön eki olmadan yazılır.</param>
    public static string EnableTurkish(string gameDir, string packFileName, bool setLang, bool legacyNames = false)
    {
        var path = Path.Combine(gameDir, "options.txt");
        var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
        if (File.Exists(path)) File.Copy(path, path + ".bak", true);

        var entry = legacyNames ? packFileName : "file/" + packFileName;
        int ri = lines.FindIndex(l => l.StartsWith("resourcePacks:"));
        var packs = new List<string>();
        if (ri >= 0)
        {
            try { packs = JsonSerializer.Deserialize<List<string>>(lines[ri]["resourcePacks:".Length..]) ?? new(); }
            catch { packs = new(); }
        }
        if (!packs.Contains(entry)) packs.Add(entry);
        var rp = "resourcePacks:" + JsonSerializer.Serialize(packs);
        if (ri >= 0) lines[ri] = rp; else lines.Add(rp);

        if (setLang)
        {
            int li = lines.FindIndex(l => l.StartsWith("lang:"));
            if (li >= 0) lines[li] = "lang:" + Dil.Code; else lines.Add("lang:" + Dil.Code);
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        return path;
    }
}
