using ModTranslationTool;
using Xunit;

namespace ModTranslationTool.Tests;

public class LangTestleri
{
    [Fact]
    public void Lang_YorumBosSatirVeBomYoksayilir_EsitIsaretiDegerdeKalir()
    {
        var d = LangData.Parse("﻿# yorum\n\na=1\nb=x=y\r\n", LangFormat.Lang)!;
        Assert.Equal(new[] { "a", "b" }, d.Keys);
        Assert.Equal("x=y", d.Values["b"]);
    }

    [Fact]
    public void Json_YalnizcaMetinleriOkur()
    {
        var d = LangData.Parse("{\"a\":\"x\",\"n\":1,\"c\":\"d\"}", LangFormat.Json)!;
        Assert.Equal(new[] { "a", "c" }, d.Keys);
    }

    [Fact]
    public void Json_BozukIcerikNullDoner()
    {
        Assert.Null(LangData.Parse("{ bozuk", LangFormat.Json));
    }

    [Fact]
    public void Json_Serilestirme_TurkceKarakterVeParagrafIsaretiniKorur()
    {
        var d = new LangData(LangFormat.Json);
        d.Set("k", "Çalışma § ü <b>");
        var s = d.Serialize();
        Assert.Contains("Çalışma § ü <b>", s);
        Assert.DoesNotContain("\\u", s);
        Assert.Equal("Çalışma § ü <b>", LangData.Parse(s, LangFormat.Json)!.Values["k"]);
    }

    [Theory]
    [InlineData("%s of %d", "%d %s için", false)]   // numarasız %s/%d sırası korunur: Java bunları sırayla doldurur (yer değişirse çöker)
    [InlineData("%s of %d", "%s için %d", true)]
    [InlineData("%1$s of %2$s", "%2$s için %1$s", true)]   // numaralı yer tutucular çeviride yer değiştirebilir
    [InlineData("%1$s of %2$s", "%1$s için %1$s", false)]  // çoklu küme: sayıları tutmalı
    [InlineData("§a%1$s §c%2$s", "§c%2$s §a%1$s", true)]
    [InlineData("Hello %s", "Merhaba", false)]
    [InlineData("§aHi %1$s", "§aMerhaba %1$s", true)]
    [InlineData("§aHi", "Merhaba", false)]
    [InlineData("100%% safe", "%%100 güvenli", true)]
    [InlineData("Line\\nTwo", "Satır\\nİki", true)]
    public void Tokens_YerTutucuUyumu(string en, string tr, bool esit)
    {
        Assert.Equal(esit, LangData.Tokens(en) == LangData.Tokens(tr));
    }

    [Fact]
    public void Tokens_GenisletilmisKurallar_AmpersandSuslu()
    {
        Assert.NotEqual(LangData.Tokens("&6Hi {@pagebreak}", true), LangData.Tokens("Hi", true));
        Assert.Equal(LangData.Tokens("&6Hi {@pagebreak}", true), LangData.Tokens("&6Merhaba {@pagebreak}", true));
        Assert.Equal(LangData.Tokens("Use $(item)iron$()", true), LangData.Tokens("$(item)Demiri$() kullan", true));
        // normal modda & kodu yer tutucu sayılmaz
        Assert.Equal(LangData.Tokens("R&D"), LangData.Tokens("Ar-Ge"));
    }

    [Theory]
    [InlineData("%s", false)]
    [InlineData("%d/%d", false)]
    [InlineData("§a", false)]
    [InlineData("{0}", false)]
    [InlineData("Hello", true)]
    [InlineData("%s items", true)]
    public void HasLetters(string s, bool beklenen) => Assert.Equal(beklenen, LangData.HasLetters(s));
}

public class SnbtTestleri
{
    const string Bolum = @"{
	id: ""1A2B3C4D5E6F7A8B""
	title: ""Getting Started""
	subtitle: [""Your first steps"", ""Be &6careful&r""]
	icon: ""minecraft:grass_block""
	quests: [
		{
			title: ""Gather &aWood&r""
			x: 0.0d
			description: [
				""Punch a tree.""
				""""
				""{@pagebreak}""
				""Then craft a \""Table\"" with %s planks.""
			]
			id: ""0000000000000001""
			tasks: [{ id: ""00000000000000AA"" type: ""item"" item: ""minecraft:log"" count: 5L }]
		}
		{ id: ""0000000000000002"" title: ""Make Tools"" dependencies: [""0000000000000001""] }
	]
}";

    [Fact]
    public void Satirici_BaslikAltBaslikVeAciklamayiBulur()
    {
        var u = Snbt.Extract(Bolum, false, "ch1.snbt::");
        var ids = u.Select(x => x.Id).ToList();
        Assert.Contains("ch1.snbt::1A2B3C4D5E6F7A8B.title", ids);
        Assert.Contains("ch1.snbt::1A2B3C4D5E6F7A8B.subtitle.1", ids);
        Assert.Contains("ch1.snbt::0000000000000001.title", ids);
        Assert.Contains("ch1.snbt::0000000000000001.description.3", ids);
        Assert.Contains("ch1.snbt::0000000000000002.title", ids);
        Assert.DoesNotContain(u, x => x.Text.StartsWith("minecraft:"));
    }

    [Fact]
    public void Satirici_IdBasliktanSonraGelseDeDogruKayda_Atanir()
    {
        var u = Snbt.Extract("{ title: \"A\" id: \"X1\" }", false);
        Assert.Equal("X1.title", Assert.Single(u).Id);
    }

    [Fact]
    public void Satirici_MetinOlmayanAlanlariAtlar_TipliDizilerdeCokmez()
    {
        Assert.Empty(Snbt.Extract("{ id: \"Q\" type: \"item\" item: \"minecraft:log\" }", false));
        var u = Snbt.Extract("{ title: \"T\" tags: [I; 1, 2, 3] // yorum\n flags: [B; 1b, 0b] }", false);
        Assert.Equal("T", Assert.Single(u).Text);
    }

    [Fact]
    public void Uygula_ceviriYoksaMetniDegistirmez_YapiyiKorur()
    {
        var u = Snbt.Extract(Bolum, false, "p::");
        Assert.Equal(Bolum, Snbt.Apply(Bolum, u, new Dictionary<string, string>()));
        var tr = u.ToDictionary(x => x.Id, x => "ÇEV " + x.Text.Replace("\n", " "));
        var sonuc = Snbt.Apply(Bolum, u, tr);
        Assert.Equal(Bolum.Split('\n').Length, sonuc.Split('\n').Length);
        Assert.Contains("id: \"0000000000000001\"", sonuc);
        Assert.Contains("count: 5L", sonuc);
        Assert.Contains("title: \"ÇEV Getting Started\"", sonuc);
    }

    [Fact]
    public void Uygula_TirnakVeSatirSonunuKacirir_GeriOkununcaAynidir()
    {
        var u = Snbt.Extract("{ title: \"A\" }", false);
        var metin = "Bir \"alıntı\"\nikinci \\ satır";
        var s = Snbt.Apply("{ title: \"A\" }", u, new Dictionary<string, string> { [u[0].Id] = metin });
        Assert.Contains("\\\"alıntı\\\"", s);
        Assert.Equal(metin, Snbt.Extract(s, false)[0].Text);
    }

    [Fact]
    public void DilDosyasi_AnahtarVeListeElemaniKimlikleri()
    {
        var u = Snbt.Extract("{ quest.1.title: \"T\" quest.1.desc: [\"a\", \"\", \"b\"] }", true);
        Assert.Equal(new[] { "quest.1.title", "quest.1.desc[0]", "quest.1.desc[2]" }, u.Select(x => x.Id).ToArray());
    }

    [Fact]
    public void TekTirnakliVeUnicodeKacisliMetin_Okunur()
    {
        var u = Snbt.Extract("{ title: 'It\\'s \\u00e7' }", false);
        Assert.Equal("It's ç", Assert.Single(u).Text);
    }
}

public class PatchouliVeBetikTestleri
{
    const string Giris = "{\"name\":\"Iron Basics\",\"category\":\"guide:basics\",\"pages\":[" +
        "{\"type\":\"patchouli:text\",\"text\":\"Smelt $(item)iron$() now.$(br)Use $(#ff0000)fire$().\"}," +
        "{\"type\":\"patchouli:text\",\"title\":\"tome.page.title\",\"text\":\"Second \\\"quoted\\\" page\"}]}";

    [Fact]
    public void Patchouli_DilAnahtarlariniAtlar_YolKimlikleriUretir()
    {
        var u = PatchouliJson.Extract(Giris, "e.json::");
        var ids = u.Select(x => x.Id).ToList();
        Assert.Contains("e.json::name", ids);
        Assert.Contains("e.json::pages/0/text", ids);
        Assert.Contains("e.json::pages/1/text", ids);
        Assert.DoesNotContain(u, x => x.Text == "tome.page.title");
        Assert.DoesNotContain(u, x => x.Text == "guide:basics");
    }

    [Fact]
    public void Patchouli_MakrolarKorunur_TirnakKacirilir()
    {
        var u = PatchouliJson.Extract(Giris, "");
        var tr = u.ToDictionary(x => x.Id, x => x.Text.Replace("iron", "demir").Replace("Second", "İkinci"));
        var s = Snbt.Apply(Giris, u, tr);
        Assert.Contains("$(item)demir$()", s);
        Assert.Contains("İkinci \\\"quoted\\\" page", s);
        Assert.NotNull(System.Text.Json.JsonDocument.Parse(s));   // geçerli JSON kalmalı
    }

    [Fact]
    public void Betik_DisplayNameVeTextAddBulunur_TooltipKaydiYoksayilir()
    {
        const string js = "ItemEvents.tooltip((item, advanced, text) => {\n  text.add('Right click to open')\n})\n" +
                          "event.create('stick').displayName('Magic Stick')\n";
        var u = ScriptText.Extract(js, "t.js::");
        Assert.Equal(2, u.Count);
        Assert.Contains(u, x => x.Text == "Right click to open");
        Assert.Contains(u, x => x.Text == "Magic Stick");
    }

    [Fact]
    public void Betik_TirnakStiliniKorur()
    {
        const string js = "event.create('x').displayName('Magic Stick')";
        var u = ScriptText.Extract(js, "");
        var s = Snbt.Apply(js, u, new Dictionary<string, string> { [u[0].Id] = "Sihirli Çubuk" });
        Assert.Equal("event.create('x').displayName('Sihirli Çubuk')", s);
    }
}
