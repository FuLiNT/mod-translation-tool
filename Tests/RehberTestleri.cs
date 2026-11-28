using System.Net;
using System.Text;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class RehberTestleri
{
    sealed class SahteHandler : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, HttpResponseMessage> yanit;
        public List<Uri> Istekler { get; } = new();
        public SahteHandler(Func<HttpRequestMessage, HttpResponseMessage> yanit) { this.yanit = yanit; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Istekler.Add(request.RequestUri!);
            return Task.FromResult(yanit(request));
        }
    }

    static HttpResponseMessage Json(string s) => new(HttpStatusCode.OK) { Content = new StringContent(s, Encoding.UTF8, "application/json") };
    const string YokExe = @"Z:\yok\ollama.exe";

    [Fact]
    public void AdimListesi_SiraBenzersizAnahtarVeBalonKonumu()
    {
        var a = Rehber.Adimlar;
        Assert.Equal(new[] { "welcome", "mods", "catalog", "lang", "scan", "list", "auto", "audit", "install", "more", "done" }, a.Select(x => x.Anahtar).ToArray());
        Assert.Equal(a.Count, a.Select(x => x.Anahtar).Distinct().Count());
        Assert.Null(a[0].Hedef); Assert.Null(a[^1].Hedef);
        Assert.Equal(RehberKosul.Ollama, a.Single(x => x.Anahtar == "auto").Kosul);
        Assert.Equal(RehberKosul.ModsKlasoru, a.Single(x => x.Anahtar == "mods").Kosul);
        Assert.Equal(RehberKosul.KatalogYazilabilir, a.Single(x => x.Anahtar == "catalog").Kosul);
    }

    [Fact]
    public void HerAdimMetniEnVeTrSozluklerindeVar_VeBosDegil()
    {
        var yerler = new[] { "g.btn.back", "g.btn.next", "g.btn.skip", "g.btn.close", "g.btn.finish", "g.counter", "g.copy", "g.help", "g.help.start", "g.help.steps",
            "g.help.ollama", "g.offer.start", "g.offer.later", "g.offer.never", "g.b.gpu", "g.f.model.pull" };
        foreach (var dil in new[] { "en", "tr" })
        {
            var anahtarlar = Yerel.Anahtarlar(dil).ToHashSet();
            foreach (var adim in Rehber.Adimlar)
                foreach (var k in new[] { adim.BaslikAnahtari, adim.MetinAnahtari })
                {
                    Assert.True(anahtarlar.Contains(k), $"{dil}: {k} eksik");
                    Assert.False(string.IsNullOrWhiteSpace(Yerel.Metin(dil, k)));
                }
            foreach (var k in yerler) Assert.True(anahtarlar.Contains(k), $"{dil}: {k} eksik");
        }
        // Türkçe ve İngilizce metinler gerçekten farklı (çeviri unutulmamış)
        foreach (var adim in Rehber.Adimlar) Assert.NotEqual(Yerel.Metin("en", adim.MetinAnahtari), Yerel.Metin("tr", adim.MetinAnahtari));
    }

    [Fact]
    public void BalonKonumu_AltaSigarAltta_SigmazsaUsteHedefYoksaOrtaya()
    {
        var sinir = new Rectangle(0, 0, 1000, 800);
        var balon = new Size(300, 200);
        var hedef = new Rectangle(100, 100, 120, 40);
        var p = Rehber.BalonKonumu(hedef, balon, sinir, 10);
        Assert.Equal(hedef.Bottom + 10, p.Y);
        Assert.True(sinir.Contains(new Rectangle(p, balon)));

        var altta = new Rectangle(100, 700, 120, 40);
        var p2 = Rehber.BalonKonumu(altta, balon, sinir, 10);
        Assert.Equal(altta.Top - 10 - balon.Height, p2.Y);

        var kenar = new Rectangle(950, 100, 40, 30);   // sağ kenar: balon sınır dışına taşmamalı
        var p3 = Rehber.BalonKonumu(kenar, balon, sinir, 10);
        Assert.True(sinir.Contains(new Rectangle(p3, balon)));

        var ortada = Rehber.BalonKonumu(null, balon, sinir, 10);
        Assert.Equal(new Point(350, 300), ortada);
    }

    [Fact]
    public async Task Ollama_Calisiyor_ModelVar()
    {
        var h = new SahteHandler(_ => Json("{\"models\":[{\"name\":\"gemma3:12b\",\"model\":\"gemma3:12b\"},{\"name\":\"qwen2.5:14b\"}]}"));
        var d = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", h, YokExe);
        Assert.True(d.Kurulu); Assert.True(d.Calisiyor); Assert.True(d.ModelVar);
        Assert.Equal("localhost", h.Istekler.Single().Host);    // yalnızca localhost'a gider
        Assert.Equal(11434, h.Istekler.Single().Port);
        Assert.Equal("/api/tags", h.Istekler.Single().AbsolutePath);
    }

    [Fact]
    public async Task Ollama_Calisiyor_ModelYok()
    {
        var h = new SahteHandler(_ => Json("{\"models\":[{\"name\":\"llama3:8b\"}]}"));
        var d = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", h, YokExe);
        Assert.True(d.Calisiyor); Assert.False(d.ModelVar);
        var d2 = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", new SahteHandler(_ => Json("{\"models\":[]}")), YokExe);
        Assert.True(d2.Calisiyor); Assert.False(d2.ModelVar);
        var d3 = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", new SahteHandler(_ => Json("bozuk json")), YokExe);
        Assert.False(d3.ModelVar);
    }

    [Fact]
    public async Task Ollama_Calismiyor_BaglantiHatasiVeKurulumDenetimi()
    {
        var h = new SahteHandler(_ => throw new HttpRequestException("reddedildi"));
        var d = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", h, YokExe);
        Assert.False(d.Calisiyor); Assert.False(d.Kurulu); Assert.False(d.ModelVar);

        using var g = new Gecici();
        var exe = g.Dosya("ollama.exe", "x");   // exe var ama servis kapalı: kurulu, çalışmıyor
        var d2 = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", h, exe);
        Assert.True(d2.Kurulu); Assert.False(d2.Calisiyor);

        var d3 = await RehberDenetim.OllamaDenetleAsync("gemma3:12b", new SahteHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)), YokExe);
        Assert.False(d3.Calisiyor);
    }

    [Fact]
    public void ModelEslesmesi_LatestEtiketiVeBuyukKucukHarf()
    {
        Assert.True(RehberDenetim.ModelVarMi("{\"models\":[{\"name\":\"gemma3:latest\"}]}", "gemma3"));
        Assert.False(RehberDenetim.ModelVarMi("{\"models\":[{\"name\":\"gemma3:4b\"}]}", "gemma3:12b"));
        Assert.True(RehberDenetim.ModelVarMi("{\"models\":[{\"name\":\"Gemma3:12B\"}]}", "gemma3:12b"));
    }

    [Fact]
    public void Rozetler_OllamaDurumlariIcinDurumVeCozum()
    {
        using var g = new Gecici();
        var bekle = RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", null);
        Assert.Equal(RozetDurum.Bekliyor, bekle[0].Durum);

        var yok = RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", new OllamaDurum(false, false, false, "gemma3:12b"));
        Assert.Equal(RozetDurum.Hata, yok[0].Durum);
        Assert.Contains("ollama.com", yok[0].Cozum);

        var kapali = RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", new OllamaDurum(true, false, false, "gemma3:12b"));
        Assert.Equal(RozetDurum.Uyari, kapali[0].Durum);

        var modelYok = RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", new OllamaDurum(true, true, false, "gemma3:12b"));
        Assert.Equal(RozetDurum.Tamam, modelYok[0].Durum);
        Assert.Equal(RozetDurum.Hata, modelYok[1].Durum);
        Assert.Equal("ollama pull gemma3:12b", modelYok[1].Komut);

        var tamam = RehberDenetim.Rozetler(RehberKosul.Ollama, "", "", new OllamaDurum(true, true, true, "gemma3:12b"));
        Assert.Equal(RozetDurum.Tamam, tamam[1].Durum);
        Assert.Null(tamam[1].Komut);
        Assert.Contains(tamam, r => r.Durum == RozetDurum.Uyari);   // GPU uyarısı (yalnızca metin)
    }

    [Fact]
    public void Rozetler_ModsVeKatalogKlasoru()
    {
        using var g = new Gecici();
        Assert.Equal(RozetDurum.Tamam, RehberDenetim.Rozetler(RehberKosul.ModsKlasoru, g.Yol, "", null).Single().Durum);
        var bad = RehberDenetim.Rozetler(RehberKosul.ModsKlasoru, Path.Combine(g.Yol, "yok"), "", null).Single();
        Assert.Equal(RozetDurum.Hata, bad.Durum); Assert.NotNull(bad.Cozum);
        Assert.False(RehberDenetim.ModsGecerli(""));

        Assert.Equal(RozetDurum.Tamam, RehberDenetim.Rozetler(RehberKosul.KatalogYazilabilir, "", g.Yol, null).Single().Durum);
        Assert.Equal(RozetDurum.Hata, RehberDenetim.Rozetler(RehberKosul.KatalogYazilabilir, "", Path.Combine(g.Yol, "yok"), null).Single().Durum);
        Assert.Empty(Directory.GetFiles(g.Yol));   // yazma denetimi geçici dosyayı temizler
        Assert.Empty(RehberDenetim.Rozetler(RehberKosul.Yok, "", "", null));
    }

    [Fact]
    public void BirDahaGosterme_AyarKaydedilirVeOkunur()
    {
        using var g = new Gecici();
        var yol = Path.Combine(g.Yol, "ayar.json");
        var a = new Ayar();
        Assert.True(a.RehberOnerilmeli);

        a.RehberSecimi(RehberSecim.SimdiDegil);      // şimdi değil: tekrar önerilir, ama sayaç artar
        Assert.True(a.RehberOnerilmeli); Assert.Equal(1, a.RehberTeklifSayisi);
        a.RehberSecimi(RehberSecim.SimdiDegil); a.RehberSecimi(RehberSecim.SimdiDegil);
        Assert.False(a.RehberOnerilmeli);            // en çok 3 öneri

        var b = new Ayar();
        b.RehberSecimi(RehberSecim.BirDahaGosterme);
        Assert.False(b.RehberOnerilmeli);
        b.Kaydet(yol);
        var okunan = Ayar.Yukle(yol);
        Assert.True(okunan.RehberGizle); Assert.False(okunan.RehberOnerilmeli);

        var c = new Ayar(); c.RehberSecimi(RehberSecim.Baslat);
        Assert.False(c.RehberOnerilmeli);
        Assert.True(Ayar.Yukle(Path.Combine(g.Yol, "yok.json")).RehberOnerilmeli);   // dosya yoksa varsayılan: önerilir
    }
}
