using System.Drawing;
using ModTranslationTool;
using Xunit;
using Xunit.Abstractions;

namespace ModTranslationTool.Tests;

public class ErisimKontrastTestleri(ITestOutputHelper cikti)
{
    [Fact]
    public void Oran_bilinen_degerleri_verir()
    {
        Assert.Equal(21.0, Kontrast.Oran(Color.Black, Color.White), 1);
        Assert.Equal(1.0, Kontrast.Oran(Color.Red, Color.Red), 3);
        Assert.Equal(Kontrast.Oran(Color.Black, Color.White), Kontrast.Oran(Color.White, Color.Black), 6);
        Assert.InRange(Kontrast.Oran(Color.FromArgb(0x76, 0x76, 0x76), Color.White), 4.5, 4.6);   // #767676 ≈ 4.54
    }

    [Fact]
    public void Ayarla_hedef_orana_ulastirir()
    {
        var c = Kontrast.Ayarla(Color.FromArgb(0xAA, 0xAA, 0xAA), Color.White);
        Assert.True(Kontrast.Oran(c, Color.White) >= 4.5);
        Assert.Equal(Color.Black.ToArgb(), Kontrast.Ayarla(Color.Black, Color.White).ToArgb());
    }

    public static IEnumerable<object[]> Paletler() => new[]
    {
        new object[] { "acik", Tema.AcikPalet }, new object[] { "koyu", Tema.KoyuPalet }, new object[] { "yuksek-sahte", Tema.YuksekKontrastSahte }
    };

    [Theory, MemberData(nameof(Paletler))]
    public void Jetonlar_WCAG_AA_metin_oranini_saglar(string ad, Palet p)
    {
        var sorunlar = new List<string>();
        void Dene(string ne, Color on, Color arka, double min = Kontrast.AAMetin)
        {
            var o = Kontrast.Oran(on, arka);
            cikti.WriteLine($"{ad}: {ne} = {o:0.00}");
            if (o < min) sorunlar.Add($"{ad}: {ne} = {o:0.00} < {min}");
        }
        foreach (var (adz, zemin) in new[] { ("arka", p.Arka), ("yüzey", p.Yuzey), ("yüzey2", p.Yuzey2), ("girdi", p.Girdi) })
        {
            Dene($"metin/{adz}", p.Metin, zemin);
            Dene($"soluk/{adz}", p.Soluk, zemin);
        }
        Dene("vurgumetin/vurgu", p.VurguMetin, p.Vurgu);
        Dene("vurgumetin/vurguhover", p.VurguMetin, p.VurguHover);
        foreach (var (adr, renk) in new[] { ("başarı", p.Basari), ("uyarı", p.Uyari), ("hata", p.Hata), ("bilgi", p.Bilgi), ("vurgu", p.Vurgu) })
        {
            Dene($"{adr}/seçili-rozet(ayarlı)", Tema.RozetMetni(renk, Tema.Karistir(Tema.SecimZemini(p), renk, p.Koyu ? .22 : .16)), Tema.Karistir(Tema.SecimZemini(p), renk, p.Koyu ? .22 : .16));
            if (adr == "vurgu") { Dene("vurgu/yüzey", renk, p.Yuzey); Dene("vurgu/arka", renk, p.Arka); continue; }
            Dene($"{adr}/yüzey", renk, p.Yuzey);
            Dene($"{adr}/arka", renk, p.Arka);
            // rozet zemini: yüzey ile rengin karışımı (TemaListView/RozetEtiket ile aynı oranlar)
            Dene($"{adr}/rozet", renk, Tema.Karistir(p.Yuzey, renk, p.Koyu ? .22 : .16));
            // satır zemini üzerindeki rozet
            Dene($"{adr}/satır-rozet", renk, Tema.Karistir(Tema.Karistir(p.Yuzey, renk, p.Koyu ? .10 : .08), renk, p.Koyu ? .22 : .16));
        }
        Dene("metin/seçili", p.Metin, Tema.SecimZemini(p)); Dene("metin/combo-seçili", p.Metin, Tema.Karistir(p.Yuzey, p.Vurgu, .35));
        Dene("kenarlık/yüzey (bileşen)", p.Kenarlik, p.Yuzey, 1.0);   // süs çizgisi; bilgi taşımaz
        Assert.True(sorunlar.Count == 0, string.Join("\n", sorunlar));
    }

    [Fact]
    public void Gercek_yuksek_kontrast_paleti_sistem_renklerinden_uretilir()
    {
        var p = Tema.YuksekKontrastPaleti();
        Assert.True(Kontrast.Oran(p.Metin, p.Arka) >= 4.5);
    }
}
