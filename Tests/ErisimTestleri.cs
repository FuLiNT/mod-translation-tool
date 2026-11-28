using System.Drawing;
using System.Windows.Forms;
using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

/// <summary>Erişilebilirlik: ad/açıklama, kısayol/erişim tuşu çakışması, ölçek ayarı, i18n tutarlılığı, simge üretimi.</summary>
public class ErisimTestleri
{
    static void Sta(Action a)
    {
        Exception? hata = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { hata = e; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        if (hata != null) throw new Xunit.Sdk.XunitException(hata.ToString());
    }

    static bool Etkilesimli(Control c) =>
        c is ButtonBase or TextBox or ComboBox or ListView or CheckBox;

    [Theory]
    [InlineData("en")]
    [InlineData("tr")]
    public void Ana_pencerede_tum_etkilesimli_denetimlerin_erisilebilir_adi_dolu(string dil) => Sta(() =>
    {
        Yerel.Kod = dil;
        try
        {
            using var f = new MainForm(true);
            var bos = Erisim.Tum(f).Where(c => Etkilesimli(c) && string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.GetType().Name + ":" + c.Name + ":" + c.Text).ToList();
            Assert.True(bos.Count == 0, "Adsız denetimler: " + string.Join(", ", bos));
            // düğmelerde açıklama (ipucu metni) de dolu
            var duz = Erisim.Tum(f).OfType<ModernButton>().Where(b => string.IsNullOrWhiteSpace(b.AccessibleDescription)).Select(b => b.Text).ToList();
            Assert.True(duz.Count == 0, "Açıklamasız düğmeler: " + string.Join(", ", duz));
            Assert.All(Erisim.Tum(f).OfType<ModernButton>(), b => Assert.Equal(AccessibleRole.PushButton, b.AccessibleRole));
        }
        finally { Yerel.Kod = Yerel.Varsayilan; }
    });

    [Fact]
    public void Diyaloglarda_Otomatik_adsiz_denetim_birakmaz() => Sta(() =>
    {
        using var f = new OtomatikForm(new Ayar { OtoModel = "qwen2.5:14b" }, "", "", "1.21.1");
        Erisim.Otomatik(f);
        var bos = Erisim.Tum(f).Where(c => Etkilesimli(c) && string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.GetType().Name + ":" + c.Name).ToList();
        Assert.True(bos.Count == 0, string.Join(", ", bos));
    });

    [Fact]
    public void Temiz_menu_isaretini_ok_ve_numarayi_ayiklar()
    {
        Assert.Equal("Scan & match", Erisim.Temiz("1   &Scan && match"));
        Assert.Equal("Other actions", Erisim.Temiz("&Other actions  ▾"));
        Assert.Equal("Tara ve eşleştir", Erisim.Temiz("1   &Tara ve eşleştir"));
    }

    [Fact]
    public void Kisayollar_cakismaz_ve_her_kimligin_metni_iki_dilde_var()
    {
        Assert.Empty(Kisayollar.Cakisanlar());
        foreach (var (_, kimlik, _) in Kisayollar.Liste)
            foreach (var dil in new[] { "en", "tr" })
                Assert.True(Yerel.Anahtarlar(dil).Contains("k." + kimlik), $"k.{kimlik} yok ({dil})");
        Assert.Contains(Kisayollar.Liste, k => k.Tus == Keys.F1);
        Assert.Equal(4, Kisayollar.Liste.Count(k => k.Tus is >= (Keys.Control | Keys.D1) and <= (Keys.Control | Keys.D4)));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("tr")]
    public void Ana_pencerede_erisim_tuslari_cakismaz(string dil) => Sta(() =>
    {
        Yerel.Kod = dil;
        try
        {
            using var f = new MainForm(true);
            var tuslar = Erisim.ErisimTuslari(f).ToList();
            Assert.True(tuslar.Count >= 5, "Birincil düğmelerde erişim tuşu olmalı");
            var tekrar = tuslar.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(tekrar.Count == 0, "Çakışan erişim tuşları: " + string.Join(",", tekrar));
            // yardım menüsü + diğer menü de kendi içinde çakışmaz (menü öğeleri ayrı bağlam)
        }
        finally { Yerel.Kod = Yerel.Varsayilan; }
    });

    [Fact]
    public void Olcek_normallesir_ve_donguyle_ilerler()
    {
        Assert.Equal(100, Tema.OlcekNormalles(90)); Assert.Equal(125, Tema.OlcekNormalles(120)); Assert.Equal(150, Tema.OlcekNormalles(400));
        Assert.Equal(125, Tema.SonrakiOlcek(100)); Assert.Equal(150, Tema.SonrakiOlcek(125)); Assert.Equal(100, Tema.SonrakiOlcek(150));
    }

    [Fact]
    public void Olcek_ayari_kaydedilir_ve_yuklenir_bozuk_deger_duzeltilir()
    {
        var yol = Path.Combine(Path.GetTempPath(), "tca-ayar-" + Guid.NewGuid().ToString("N")[..8] + ".json");
        try
        {
            new Ayar { YaziYuzde = 150 }.Kaydet(yol);
            Assert.Equal(150, Ayar.Yukle(yol).YaziYuzde);
            File.WriteAllText(yol, "{\"YaziYuzde\": 173}");
            Assert.Equal(150, Ayar.Yukle(yol).YaziYuzde);   // en yakın desteklenen değer
            File.WriteAllText(yol, "{}");
            Assert.Equal(100, Ayar.Yukle(yol).YaziYuzde);   // varsayılan
        }
        finally { try { File.Delete(yol); } catch { } }
    }

    [Fact]
    public void Olcek_yazi_tipini_buyutur() => Sta(() =>
    {
        try
        {
            Tema.OlcekAyarla(100);
            var f100 = Tema.Yazi(10f).SizeInPoints;
            Tema.OlcekAyarla(150);
            Assert.Equal(f100 * 1.5f, Tema.Yazi(10f).SizeInPoints, 2);
        }
        finally { Tema.OlcekAyarla(100); }
    });

    [Fact]
    public void Yerel_en_ve_tr_ayni_anahtar_kumesine_sahip()
    {
        var en = Yerel.Anahtarlar("en").ToHashSet(); var tr = Yerel.Anahtarlar("tr").ToHashSet();
        Assert.True(en.Except(tr).Count() == 0, "TR'de eksik: " + string.Join(", ", en.Except(tr).Take(10)));
        Assert.True(tr.Except(en).Count() == 0, "EN'de eksik: " + string.Join(", ", tr.Except(en).Take(10)));
    }

    [Fact]
    public void Yerel_yeni_a_t_m_k_metinleri_bos_degil()
    {
        foreach (var dil in new[] { "en", "tr" })
            foreach (var k in Yerel.Anahtarlar(dil).Where(k => k.StartsWith("a.") || k.StartsWith("t.") || k.StartsWith("k.") || k.StartsWith("m.toast.") || k.StartsWith("m.empty.")))
                Assert.False(string.IsNullOrWhiteSpace(Yerel.Metin(dil, k)), $"{dil}:{k}");
    }

    [Fact]
    public void Durum_sekilleri_renge_bagimli_degil_her_durumun_farkli_sekli_var()
    {
        var ids = new[] { "Hazır", "Kısmi", "Yeni", "Jar'da var", "Gerekmiyor" };
        var sekiller = ids.Select(DurumSimgesi.Sekil).ToList();
        Assert.Equal(sekiller.Count, sekiller.Distinct().Count());
    }

    [Fact]
    public void Simge_ico_gecerli_cok_boyutlu_ve_pencere_simgesi_uretilir() => Sta(() =>
    {
        var b = Simge.IcoBaytlari();
        Assert.Equal(0, BitConverter.ToUInt16(b, 0)); Assert.Equal(1, BitConverter.ToUInt16(b, 2));
        int n = BitConverter.ToUInt16(b, 4);
        Assert.Equal(Simge.Boyutlar.Length, n);
        for (int i = 0; i < n; i++)
        {
            int ofs = 6 + 16 * i; uint len = BitConverter.ToUInt32(b, ofs + 8), pos = BitConverter.ToUInt32(b, ofs + 12);
            Assert.True(pos + len <= b.Length);
        }
        using var ms = new MemoryStream(b);
        using var ic = new Icon(ms, 32, 32);
        Assert.Equal(32, ic.Width);
        using var bmp = Simge.Ciz(48);
        Assert.Equal(48, bmp.Width);
        Assert.True(bmp.GetPixel(24, 8).A > 0, "küp görünmeli"); Assert.Equal(0, bmp.GetPixel(0, 0).A);
        using var p = Simge.Pencere(); Assert.NotNull(p);
    });
}
