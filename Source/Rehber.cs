using System.Text.Json;

namespace ModTranslationTool;

/// <summary>Rehber adımının ilgili olduğu ön koşul denetimi.</summary>
public enum RehberKosul { Yok, ModsKlasoru, KatalogYazilabilir, Ollama }

/// <summary>Rehberde tek adım. Metinler Yerel sözlüğünden "g.&lt;Anahtar&gt;.t" (başlık) ve "g.&lt;Anahtar&gt;.b" (metin) anahtarlarıyla gelir.</summary>
public sealed record RehberAdim(string Anahtar, string? Hedef, RehberKosul Kosul = RehberKosul.Yok)
{
    public string BaslikAnahtari => $"g.{Anahtar}.t";
    public string MetinAnahtari => $"g.{Anahtar}.b";
}

public enum RozetDurum { Bekliyor, Tamam, Uyari, Hata }

/// <summary>Ön koşul rozeti: durum açık yazılır; eksikse çözüm yönergesi ve (varsa) kopyalanabilir komut taşır.</summary>
public sealed record RehberRozet(RozetDurum Durum, string Metin, string? Cozum = null, string? Komut = null);

public sealed record OllamaDurum(bool Kurulu, bool Calisiyor, bool ModelVar, string Model);

public enum RehberSecim { Baslat, SimdiDegil, BirDahaGosterme }

public static class Rehber
{
    /// <summary>Adımların sırası (hedef adları ana pencerenin hedef çözümleyicisiyle eşleşir).</summary>
    public static readonly IReadOnlyList<RehberAdim> Adimlar = new[]
    {
        new RehberAdim("welcome", null),
        new RehberAdim("mods", "mods", RehberKosul.ModsKlasoru),
        new RehberAdim("catalog", "catalog", RehberKosul.KatalogYazilabilir),
        new RehberAdim("lang", "lang"),
        new RehberAdim("scan", "scan"),
        new RehberAdim("list", "list"),
        new RehberAdim("auto", "auto", RehberKosul.Ollama),
        new RehberAdim("audit", "audit"),
        new RehberAdim("install", "install"),
        new RehberAdim("more", "more"),
        new RehberAdim("done", null),
    };

    /// <summary>Balonu hedefin yanına yerleştirir: önce altına, sonra üstüne, sağına, soluna; sığmazsa sınır içine sıkıştırır. Hedef yoksa sınırın ortası.</summary>
    public static Point BalonKonumu(Rectangle? hedef, Size balon, Rectangle sinir, int bosluk)
    {
        Point Sik(Point p) => new(
            Math.Max(sinir.Left, Math.Min(p.X, sinir.Right - balon.Width)),
            Math.Max(sinir.Top, Math.Min(p.Y, sinir.Bottom - balon.Height)));
        if (hedef is not { } h) return Sik(new Point(sinir.Left + (sinir.Width - balon.Width) / 2, sinir.Top + (sinir.Height - balon.Height) / 2));
        int xOrta = h.Left + (h.Width - balon.Width) / 2;
        var adaylar = new[]
        {
            new Point(Math.Max(sinir.Left, Math.Min(xOrta, sinir.Right - balon.Width)), h.Bottom + bosluk),
            new Point(Math.Max(sinir.Left, Math.Min(xOrta, sinir.Right - balon.Width)), h.Top - bosluk - balon.Height),
            new Point(h.Right + bosluk, Math.Max(sinir.Top, Math.Min(h.Top, sinir.Bottom - balon.Height))),
            new Point(h.Left - bosluk - balon.Width, Math.Max(sinir.Top, Math.Min(h.Top, sinir.Bottom - balon.Height))),
        };
        foreach (var p in adaylar)
        {
            var r = new Rectangle(p, balon);
            if (sinir.Contains(r) && !r.IntersectsWith(h)) return p;
        }
        return Sik(adaylar[0]);
    }

    /// <summary>"Bir daha gösterme" ve sayaç kuralı: rehber yalnızca gizlenmemişse ve en çok 3 kez önerilmişse önerilir.</summary>
    public const int EnCokTeklif = 3;
}

/// <summary>Ön koşul denetimleri. Ağ erişimi yalnızca localhost:11434'e kısa zaman aşımlı GET'tir; arayüz iş parçacığında çalıştırılmaz.</summary>
public static class RehberDenetim
{
    public const string VarsayilanModel = "gemma3:12b";
    public const string OllamaAdres = "http://localhost:11434/api/tags";

    public static string OllamaExeYolu => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama.exe");

    public static async Task<OllamaDurum> OllamaDenetleAsync(string model = VarsayilanModel, HttpMessageHandler? handler = null,
        string? exeYolu = null, int zamanAsimiMs = 1500)
    {
        bool exe = false;
        try { exe = File.Exists(exeYolu ?? OllamaExeYolu); } catch { }
        try
        {
            using var http = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            http.Timeout = TimeSpan.FromMilliseconds(zamanAsimiMs);
            using var yanit = await http.GetAsync(OllamaAdres).ConfigureAwait(false);
            if (!yanit.IsSuccessStatusCode) return new OllamaDurum(exe, false, false, model);
            var json = await yanit.Content.ReadAsStringAsync().ConfigureAwait(false);
            return new OllamaDurum(true, true, ModelVarMi(json, model), model);
        }
        catch
        {
            return new OllamaDurum(exe, false, false, model);
        }
    }

    /// <summary>/api/tags yanıtında model var mı ("gemma3" etiketsiz ise ":latest" de kabul edilir).</summary>
    public static bool ModelVarMi(string json, string model)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            if (!d.RootElement.TryGetProperty("models", out var liste) || liste.ValueKind != JsonValueKind.Array) return false;
            foreach (var m in liste.EnumerateArray())
                foreach (var alan in new[] { "name", "model" })
                    if (m.TryGetProperty(alan, out var v) && v.ValueKind == JsonValueKind.String)
                    {
                        var ad = v.GetString() ?? "";
                        if (string.Equals(ad, model, StringComparison.OrdinalIgnoreCase)) return true;
                        if (!model.Contains(':') && string.Equals(ad, model + ":latest", StringComparison.OrdinalIgnoreCase)) return true;
                    }
        }
        catch { }
        return false;
    }

    public static bool ModsGecerli(string? yol)
    {
        try { return !string.IsNullOrWhiteSpace(yol) && Directory.Exists(yol); } catch { return false; }
    }

    /// <summary>Klasör var mı ve içine yazılabiliyor mu (geçici dosya oluşturup siler).</summary>
    public static bool KatalogYazilabilir(string? yol)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(yol) || !Directory.Exists(yol)) return false;
            var f = Path.Combine(yol, ".rehber-yazma-" + Guid.NewGuid().ToString("N")[..8] + ".tmp");
            File.WriteAllText(f, "x");
            File.Delete(f);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Bir adımın rozetlerini üretir. <paramref name="ollama"/> null ise denetim sürüyor demektir.</summary>
    public static List<RehberRozet> Rozetler(RehberKosul kosul, string? modsDir, string? katalogDir, OllamaDurum? ollama, string model = VarsayilanModel)
    {
        var l = new List<RehberRozet>();
        switch (kosul)
        {
            case RehberKosul.ModsKlasoru:
                l.Add(ModsGecerli(modsDir)
                    ? new RehberRozet(RozetDurum.Tamam, Yerel.T("g.b.mods.ok"))
                    : new RehberRozet(RozetDurum.Hata, Yerel.T("g.b.mods.bad"), Yerel.T("g.f.mods")));
                break;
            case RehberKosul.KatalogYazilabilir:
                l.Add(KatalogYazilabilir(katalogDir)
                    ? new RehberRozet(RozetDurum.Tamam, Yerel.T("g.b.cat.ok"))
                    : new RehberRozet(RozetDurum.Hata, Yerel.T("g.b.cat.bad"), Yerel.T("g.f.cat")));
                break;
            case RehberKosul.Ollama:
                l.AddRange(OllamaRozetleri(ollama, model));
                l.Add(new RehberRozet(RozetDurum.Uyari, Yerel.T("g.b.gpu")));
                break;
        }
        return l;
    }

    public static List<RehberRozet> OllamaRozetleri(OllamaDurum? o, string model = VarsayilanModel)
    {
        var l = new List<RehberRozet>();
        if (o == null) { l.Add(new RehberRozet(RozetDurum.Bekliyor, Yerel.T("g.b.ollama.checking"))); return l; }
        if (o.Calisiyor)
        {
            l.Add(new RehberRozet(RozetDurum.Tamam, Yerel.T("g.b.ollama.ok")));
            l.Add(o.ModelVar
                ? new RehberRozet(RozetDurum.Tamam, Yerel.T("g.b.model.ok", model))
                : new RehberRozet(RozetDurum.Hata, Yerel.T("g.b.model.missing", model), Yerel.T("g.f.model.pull"), "ollama pull " + model));
        }
        else if (o.Kurulu)
        {
            l.Add(new RehberRozet(RozetDurum.Uyari, Yerel.T("g.b.ollama.stopped"), Yerel.T("g.f.ollama.start")));
            l.Add(new RehberRozet(RozetDurum.Uyari, Yerel.T("g.b.model.unknown", model), null, "ollama pull " + model));
        }
        else
        {
            l.Add(new RehberRozet(RozetDurum.Hata, Yerel.T("g.b.ollama.missing"), Yerel.T("g.f.ollama.install")));
            l.Add(new RehberRozet(RozetDurum.Uyari, Yerel.T("g.b.model.unknown", model), null, "ollama pull " + model));
        }
        return l;
    }
}
