using System.Drawing;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class TemaTestleri
{
    static Func<string, string, object?> Kayit(object? deger) => (_, ad) => ad == "AppsUseLightTheme" ? deger : null;

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void WindowsTemasi_kayit_degerinden_okunur(int deger, bool acikBeklenen) =>
        Assert.Equal(acikBeklenen, Tema.WindowsAcikMi(Kayit(deger)));

    [Fact]
    public void WindowsTemasi_deger_yoksa_veya_bozuksa_acik_varsayilir()
    {
        Assert.True(Tema.WindowsAcikMi(Kayit(null)));
        Assert.True(Tema.WindowsAcikMi(Kayit("abc")));
        Assert.True(Tema.WindowsAcikMi((_, _) => throw new InvalidOperationException()));
    }

    [Theory]
    [InlineData("sistem", true, false)]
    [InlineData("sistem", false, true)]
    [InlineData("acik", false, false)]
    [InlineData("koyu", true, true)]
    [InlineData("KOYU", true, true)]
    [InlineData("bilinmeyen", false, true)]   // bilinmeyen → sistem
    [InlineData(null, true, false)]
    public void Jeton_cozumleme_mod_ve_sisteme_gore_palet_secer(string? mod, bool sistemAcik, bool koyuBeklenen)
    {
        var p = Tema.PaletSec(mod!, sistemAcik);
        Assert.Equal(koyuBeklenen, p.Koyu);
        Assert.Same(koyuBeklenen ? Tema.KoyuPalet : Tema.AcikPalet, p);
    }

    [Fact]
    public void Mod_dongusu_sistem_acik_koyu_sistem()
    {
        Assert.Equal(Tema.Acik, Tema.Sonraki(Tema.Sistem));
        Assert.Equal(Tema.Koyu, Tema.Sonraki(Tema.Acik));
        Assert.Equal(Tema.Sistem, Tema.Sonraki(Tema.Koyu));
    }

    [Fact]
    public void Ayarla_paleti_ve_modu_gunceller_ve_olay_yayar()
    {
        int n = 0; void Say() => n++;
        Tema.Degisti += Say;
        try
        {
            Tema.Ayarla("koyu", Kayit(1));
            Assert.Equal(Tema.Koyu, Tema.Mod); Assert.True(Tema.Palet.Koyu);
            Tema.Ayarla("sistem", Kayit(0));
            Assert.Equal(Tema.Sistem, Tema.Mod); Assert.True(Tema.Palet.Koyu);   // sistem koyu
            Tema.Ayarla("sistem", Kayit(1));
            Assert.False(Tema.Palet.Koyu);
            Assert.Equal(3, n);
        }
        finally { Tema.Degisti -= Say; Tema.Ayarla("sistem", Kayit(1)); }
    }

    [Theory]
    [InlineData("Hazır")]
    [InlineData("Kısmi")]
    [InlineData("Yeni")]
    [InlineData("Jar'da var")]
    [InlineData("Gerekmiyor")]
    public void Durum_renkleri_her_iki_temada_ayirt_edilebilir(string durum)
    {
        foreach (var p in new[] { Tema.AcikPalet, Tema.KoyuPalet })
        {
            var c = Tema.DurumRengi(durum, p);
            Assert.NotEqual(p.Yuzey, c);
        }
    }

    [Fact]
    public void Durum_renkleri_beklenen_jetonlara_baglidir()
    {
        var p = Tema.KoyuPalet;
        Assert.Equal(p.Basari, Tema.DurumRengi("Hazır", p));
        Assert.Equal(p.Uyari, Tema.DurumRengi("Kısmi", p));
        Assert.Equal(p.Hata, Tema.DurumRengi("Yeni", p));
        Assert.Equal(p.Soluk, Tema.DurumRengi("Boş/okunamadı", p));
    }

    [Fact]
    public void Karistir_uc_noktalari_ve_ortayi_dogru_hesaplar()
    {
        var a = Color.FromArgb(0, 0, 0); var b = Color.FromArgb(200, 100, 50);
        Assert.Equal(a.ToArgb(), Tema.Karistir(a, b, 0).ToArgb());
        Assert.Equal(b.ToArgb(), Tema.Karistir(a, b, 1).ToArgb());
        Assert.Equal(Color.FromArgb(100, 50, 25).ToArgb(), Tema.Karistir(a, b, .5).ToArgb());
    }

    [Fact]
    public void Paletlerde_metin_ile_arka_plan_yeterince_kontrastli()
    {
        static double Lum(Color c)
        {
            double F(double v) { v /= 255; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
            return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B);
        }
        static double Oran(Color a, Color b) { var x = Lum(a); var y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
        foreach (var p in new[] { Tema.AcikPalet, Tema.KoyuPalet })
        {
            Assert.True(Oran(p.Metin, p.Arka) >= 7, "metin/arka");
            Assert.True(Oran(p.Metin, p.Yuzey) >= 7, "metin/yüzey");
            Assert.True(Oran(p.Soluk, p.Yuzey) >= 4.0, "soluk/yüzey");
            Assert.True(Oran(p.VurguMetin, p.Vurgu) >= 3.5, "vurgu metni");
        }
    }
}
