using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

sealed class SahteHandler : HttpMessageHandler
{
    public List<HttpRequestMessage> Istekler = new();
    public List<string> Govdeler = new();
    readonly Func<int, string, HttpResponseMessage> yanit;
    public SahteHandler(Func<int, string, HttpResponseMessage> yanit) { this.yanit = yanit; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        var b = await r.Content!.ReadAsStringAsync(ct);
        Istekler.Add(r); Govdeler.Add(b);
        return yanit(Istekler.Count, b);
    }
}

public class SozlukKuraliTestleri
{
    static List<(System.Text.RegularExpressions.Regex en, string tr)> Kurallar()
    {
        var yol = Path.Combine(Path.GetTempPath(), "sozluk-" + Guid.NewGuid().ToString("N") + ".md");
        File.WriteAllText(yol, "| İngilizce | Türkçe |\n|---|---|\n| Wither | Wither (çevrilmez) |\n| Urn (Graveyard) | Vazo |\n| Energy / RF / FE | Enerji / RF / FE |\n| Ore | Cevher |\n");
        try { return Otomatik.KurallariCikar(yol); } finally { File.Delete(yol); }
    }

    [Fact]
    public void KurallariCikar_BelirsizSatirlariAtlar() => Assert.Equal(3, Kurallar().Count);   // Wither, Urn, Ore ('/' içeren satır yok sayılır)

    [Theory]
    [InlineData("Wither Skeleton Bones", "Yılan İskelet Kemikleri", false)]
    [InlineData("Wither Skeleton Bones", "Wither İskelet Kemikleri", true)]
    [InlineData("Black Urn", "Siyah Çömlek", false)]
    [InlineData("Black Urns", "Siyah Vazolar", true)]
    [InlineData("Iron Ore", "Demir Cevheri", true)]     // ünlü düşmesi: "Cevher" → "Cevheri" kabul edilir
    [InlineData("Stone", "Taş", true)]
    public void SozlukUyar_ZorunluTerimiKontrolEder(string en, string tr, bool beklenen) => Assert.Equal(beklenen, Otomatik.SozlukUyar(en, tr, Kurallar()));
}

public class OtomatikTestleri
{
    static readonly Dictionary<string, string> Sozluk = new() { ["Hello %s"] = "Merhaba %s", ["Sword"] = "Kılıç", ["Shield"] = "Kalkan" };

    /// <summary>İstekteki JSON dizisini okur: (id, en).</summary>
    static List<(int id, string en)> Girdi(string body)
    {
        var icerik = JsonNode.Parse(body)!["messages"]![1]!["content"]!.GetValue<string>();
        var dizi = JsonNode.Parse(icerik[(icerik.IndexOf("--- STRINGS ---") + 15)..].Trim())!.AsArray();
        return dizi.Select(n => (n!["id"]!.GetValue<int>(), n["en"]!.GetValue<string>())).ToList();
    }

    static string OllamaYanit(string icerik) =>
        new JsonObject { ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = icerik } }.ToJsonString();

    static string Cevaplar(IEnumerable<(int id, string tr)> l) =>
        new JsonObject { ["cevaplar"] = new JsonArray(l.Select(x => (JsonNode)new JsonObject { ["id"] = x.id, ["tr"] = x.tr }).ToArray()) }.ToJsonString();

    static HttpResponseMessage Ok(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    static (OtomatikSecenek o, Catalog cat, List<MatchResult> res, Gecici g) Kur(Gecici g)
    {
        var cat = new Catalog(g.Yol);
        var res = new List<MatchResult> { new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n")) };
        return (new OtomatikSecenek { ModsDir = g.Yol, KatalogKok = g.Yol, BeklemeMs = 0 }, cat, res, g);
    }

    static CeviriMotoru Ollama(SahteHandler h) => new OllamaMotoru(new HttpClient(h), "m");

    [Fact]
    public async Task Ollama_basarili_yanit_kataloga_yazilir_ve_istek_dogru()
    {
        using var g = new Gecici(); var (o, cat, res, _) = Kur(g);
        var h = new SahteHandler((_, b) => Ok(OllamaYanit(Cevaplar(Girdi(b).Select(x => (x.id, Sozluk[x.en]))))));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        Assert.Equal(3, r.Kabul); Assert.Empty(r.Atlanan); Assert.Equal(0, r.ExitKodu);
        Assert.Equal("http://localhost:11434/api/chat", h.Istekler[0].RequestUri!.ToString());
        var istek = JsonNode.Parse(h.Govdeler[0])!;
        Assert.False(istek["stream"]!.GetValue<bool>());
        Assert.NotNull(istek["format"]!["properties"]!["translations"]);
        Assert.True(istek["options"]!["temperature"]!.GetValue<double>() <= 0.2);
        var yeni = new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n"));
        Assert.Empty(yeni.Missing); Assert.Equal("Merhaba %s", yeni.Tr["a"]);
    }

    [Fact]
    public async Task OpenAi_motoru_url_baslik_ve_json_modu()
    {
        using var g = new Gecici(); var (o, _, res, _) = Kur(g);
        var h = new SahteHandler((_, b) =>
        {
            var c = Cevaplar(Girdi(b).Select(x => (x.id, Sozluk[x.en])));
            return Ok(new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = c } }) }.ToJsonString());
        });
        var m = new OpenAiMotoru(new HttpClient(h), "https://api.example.test/v1/", "mdl", "gizli");
        var r = await Otomatik.CalistirAsync(o, m, _ => { }, null, default, res);
        Assert.Equal(3, r.Kabul);
        Assert.Equal("https://api.example.test/v1/chat/completions", h.Istekler[0].RequestUri!.ToString());
        Assert.Equal("Bearer", h.Istekler[0].Headers.Authorization!.Scheme);
        Assert.Equal("gizli", h.Istekler[0].Headers.Authorization!.Parameter);
        Assert.Equal("json_object", JsonNode.Parse(h.Govdeler[0])!["response_format"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task Bozuk_json_siki_promptla_yeniden_denenir()
    {
        using var g = new Gecici(); var (o, _, res, _) = Kur(g);
        var h = new SahteHandler((n, b) => Ok(OllamaYanit(n == 1 ? "{bozuk json" : Cevaplar(Girdi(b).Select(x => (x.id, Sozluk[x.en]))))));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        Assert.Equal(2, h.Istekler.Count); Assert.Equal(3, r.Kabul); Assert.Empty(r.Atlanan);
        Assert.Contains("WARNING", JsonNode.Parse(h.Govdeler[1])!["messages"]![1]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Reddedilen_satir_bir_kez_yeniden_denenir()
    {
        using var g = new Gecici(); var (o, cat, res, _) = Kur(g);
        var h = new SahteHandler((n, b) => Ok(OllamaYanit(Cevaplar(Girdi(b).Select(x => (x.id, n == 1 && x.en == "Hello %s" ? "Merhaba" : Sozluk[x.en]))))));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        Assert.Equal(2, h.Istekler.Count);
        Assert.Single(Girdi(h.Govdeler[1]));   // yalnızca reddedilen satır tekrar gönderildi
        Assert.Equal(3, r.Kabul); Assert.Empty(r.Atlanan);
        Assert.Equal("Merhaba %s", new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n")).Tr["a"]);
    }

    [Fact]
    public async Task Surekli_reddedilen_satir_atlanir_ve_listelenir()
    {
        using var g = new Gecici(); var (o, cat, res, _) = Kur(g);
        var h = new SahteHandler((_, b) => Ok(OllamaYanit(Cevaplar(Girdi(b).Select(x => (x.id, x.en == "Hello %s" ? "Merhaba" : Sozluk[x.en]))))));
        var log = new List<string>();
        var r = await Otomatik.CalistirAsync(o, Ollama(h), log.Add, null, default, res);
        Assert.Equal(2, r.Kabul); Assert.Single(r.Atlanan); Assert.Contains("Hello %s", r.Atlanan[0]);
        Assert.Contains(log, l => l.Contains("Atlanan satırlar"));
        Assert.Contains("a", new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n")).Missing);
    }

    [Fact]
    public async Task Kimlik_eslesmesi_sira_ve_kimlik_turunden_bagimsiz()
    {
        using var g = new Gecici(); var (o, cat, res, _) = Kur(g);
        // ters sıra + kimlikler dize olarak
        var h = new SahteHandler((_, b) =>
        {
            var l = Girdi(b).Select(x => (x.id, Sozluk[x.en])).Reverse().ToList();
            var j = "{\"cevaplar\":[" + string.Join(",", l.Select(x => $"{{\"id\":\"{x.id}\",\"tr\":{JsonSerializer.Serialize(x.Item2)}}}")) + "]}";
            return Ok(OllamaYanit("```json\n" + j + "\n```"));
        });
        await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        var tr = new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n")).Tr;
        Assert.Equal("Kılıç", tr["b"]); Assert.Equal("Kalkan", tr["c"]); Assert.Equal("Merhaba %s", tr["a"]);
    }

    [Fact]
    public async Task Deneme_modu_katalogu_degistirmez_ve_tsv_yazar()
    {
        using var g = new Gecici(); var (o, cat, res, _) = Kur(g);
        o.Deneme = 100;
        var h = new SahteHandler((_, b) => Ok(OllamaYanit(Cevaplar(Girdi(b).Select(x => (x.id, Sozluk[x.en]))))));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        Assert.Equal(3, r.Kabul);
        Assert.False(Directory.Exists(cat.StoreDir));   // katalog hiç yazılmadı
        Assert.Equal(3, new Catalog(g.Yol).Match(Kaynak.Lang("modx", "sha1", "a=Hello %s\nb=Sword\nc=Shield\n")).Missing.Count);
        var satirlar = File.ReadAllLines(Path.Combine(g.Yol, "ceviri-deneme.tsv"));
        Assert.Equal(3, satirlar.Length);
        Assert.Contains("modx:a\tHello %s\tMerhaba %s", satirlar);
    }

    [Fact]
    public async Task Baglanti_hatasinda_kisa_yeniden_deneme_sonra_duzgun_cikis()
    {
        using var g = new Gecici(); var (o, _, res, _) = Kur(g);
        var h = new SahteHandler((_, _) => throw new HttpRequestException("reddedildi"));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, default, res);
        Assert.Equal(o.DenemeSayisi, h.Istekler.Count);
        Assert.NotNull(r.Hata); Assert.Equal(3, r.ExitKodu);
    }

    [Fact]
    public async Task Iptal_temiz_cikar()
    {
        using var g = new Gecici(); var (o, _, res, _) = Kur(g);
        using var cts = new CancellationTokenSource(); cts.Cancel();
        var h = new SahteHandler((_, _) => Ok(OllamaYanit("{}")));
        var r = await Otomatik.CalistirAsync(o, Ollama(h), _ => { }, null, cts.Token, res);
        Assert.True(r.Iptal); Assert.Equal(130, r.ExitKodu); Assert.Empty(h.Istekler);
    }

    [Fact]
    public void YanitAyristir_bozuk_ve_diziyi_tolere_eder()
    {
        Assert.Empty(Otomatik.YanitAyristir("yok"));
        Assert.Empty(Otomatik.YanitAyristir("{\"cevaplar\": 5}"));
        var d = Otomatik.YanitAyristir("[{\"id\":2,\"tr\":\"x\"},{\"id\":null,\"tr\":\"y\"}]");
        Assert.Single(d); Assert.Equal("x", d[2]);
    }

    [Fact]
    public void Anahtar_kasasi_gidis_donus()
    {
        var s = AnahtarKasasi.Sifrele("sk-gizli-123");
        Assert.DoesNotContain("gizli", s);
        Assert.Equal("sk-gizli-123", AnahtarKasasi.Coz(s));
        Assert.Equal("", AnahtarKasasi.Coz("bozuk!!"));
    }
}
