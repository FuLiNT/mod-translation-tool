using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModTranslationTool;

/// <summary>Bağlantı/zaman aşımı/HTTP hatası: kısa yeniden denemeye değer.</summary>
public sealed class MotorHata : Exception
{
    public MotorHata(string mesaj, Exception? ic = null) : base(mesaj, ic) { }
}

/// <summary>Bir sohbet modeline (sistem + kullanıcı mesajı) soru sorar, modelin ham metin cevabını döndürür.</summary>
public interface CeviriMotoru
{
    string Ad { get; }
    Task<string> SorAsync(string sistem, string kullanici, CancellationToken ct);
}

public abstract class HttpMotor : CeviriMotoru
{
    protected readonly HttpClient Http;
    protected readonly string Url, Model;
    protected HttpMotor(HttpClient http, string url, string model)
    {
        Http = http; Url = url.TrimEnd('/'); Model = model;
    }
    public abstract string Ad { get; }
    protected abstract HttpRequestMessage Istek(string sistem, string kullanici);
    protected abstract string Cevap(JsonNode kok);

    public async Task<string> SorAsync(string sistem, string kullanici, CancellationToken ct)
    {
        try
        {
            using var istek = Istek(sistem, kullanici);
            using var yanit = await Http.SendAsync(istek, ct).ConfigureAwait(false);
            var govde = await yanit.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!yanit.IsSuccessStatusCode)
                throw new MotorHata($"{Ad}: HTTP {(int)yanit.StatusCode} {govde[..Math.Min(200, govde.Length)]}");
            try { return Cevap(JsonNode.Parse(govde)!); }
            catch (Exception e) when (e is JsonException or NullReferenceException or InvalidOperationException)
            { return ""; }   // beklenmeyen gövde: boş cevap sayılır, çağıran yeniden dener
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new MotorHata(Yerel.T("engine.timeout", Ad));
        }
        catch (HttpRequestException e) { throw new MotorHata(Yerel.T("engine.connection", Ad, e.Message), e); }
        catch (IOException e) { throw new MotorHata(Yerel.T("engine.connection", Ad, e.Message), e); }
    }

    protected static HttpRequestMessage Post(string url, JsonObject govde) =>
        new(HttpMethod.Post, url) { Content = new StringContent(govde.ToJsonString(), Encoding.UTF8, "application/json") };

    protected JsonArray Mesajlar(string sistem, string kullanici) => new()
    {
        new JsonObject { ["role"] = "system", ["content"] = sistem },
        new JsonObject { ["role"] = "user", ["content"] = kullanici }
    };
}

public sealed class OllamaMotoru : HttpMotor
{
    public OllamaMotoru(HttpClient http, string model, string? url = null) : base(http, string.IsNullOrWhiteSpace(url) ? "http://localhost:11434" : url, model) { }
    public override string Ad => "Ollama";

    public static JsonObject Sema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["translations"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject { ["id"] = new JsonObject { ["type"] = "integer" }, ["translation"] = new JsonObject { ["type"] = "string" } },
                    ["required"] = new JsonArray("id", "translation")
                }
            }
        },
        ["required"] = new JsonArray("translations")
    };

    protected override HttpRequestMessage Istek(string sistem, string kullanici) => Post(Url + "/api/chat", new JsonObject
    {
        ["model"] = Model,
        ["messages"] = Mesajlar(sistem, kullanici),
        ["stream"] = false,
        ["format"] = Sema(),
        // num_ctx: Ollama varsayılanı 4096 token; sözlük + örneklerle prompt buna sığmıyor, cevaba yer kalmayıp istek asılıyor.
        ["options"] = new JsonObject { ["temperature"] = 0.1, ["num_ctx"] = 16384, ["num_predict"] = 4096 }
    });

    protected override string Cevap(JsonNode kok) => kok["message"]!["content"]!.GetValue<string>();
}

public sealed class OpenAiMotoru : HttpMotor
{
    readonly string? anahtar;
    public OpenAiMotoru(HttpClient http, string url, string model, string? anahtar) : base(http, url, model) { this.anahtar = anahtar; }
    public override string Ad => "OpenAI uyumlu";

    protected override HttpRequestMessage Istek(string sistem, string kullanici)
    {
        var r = Post(Url + "/chat/completions", new JsonObject
        {
            ["model"] = Model,
            ["messages"] = Mesajlar(sistem, kullanici),
            ["temperature"] = 0.1,
            ["response_format"] = new JsonObject { ["type"] = "json_object" }
        });
        if (!string.IsNullOrEmpty(anahtar)) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", anahtar);
        return r;
    }

    protected override string Cevap(JsonNode kok) => kok["choices"]![0]!["message"]!["content"]!.GetValue<string>();
}
