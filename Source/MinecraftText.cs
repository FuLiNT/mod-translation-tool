using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>
/// Minecraft varsayılan yazı tipinin yaklaşık piksel genişliği (GUI ölçeği 1). Gerçek yerleşimi bilmez;
/// yalnızca çevirinin İngilizcesine göre belirgin biçimde uzayıp uzamadığını tahmin etmek için kullanılır.
/// </summary>
public static class MinecraftText
{
    // İlerleme genişliği (1 piksel boşluk dahil). Listede olmayan karakterler 6.
    const string W2 = "!,.:;i|";
    const string W3 = "'l`";
    const string W4 = " I[]t*";
    const string W5 = "\"(){}<>fk";
    const string W7 = "@~";

    // Görünmeyen biçim kodları genişlik katmaz; yer tutucular çalışma anında metinle dolacağı için yaklaşık 1 karakter sayılır.
    static readonly Regex Hidden = new(@"§.|&[0-9a-fk-orA-FK-OR]|\$\([^)]*\)", RegexOptions.Compiled);
    static readonly Regex Placeholder = new(@"%%|(?<!\d)%(\d+\$)?[-#+ 0,(]*\d*(\.\d+)?[a-zA-Z]", RegexOptions.Compiled);

    static int Glyph(char c) =>
        W2.IndexOf(c) >= 0 ? 2 : W3.IndexOf(c) >= 0 ? 3 : W4.IndexOf(c) >= 0 ? 4 : W5.IndexOf(c) >= 0 ? 5 : W7.IndexOf(c) >= 0 ? 7 : 6;

    /// <summary>En geniş satırın tahmini genişliği (px). Renk kodları ve yer tutucular sayılmaz (yer tutucu 6 px sayılır).</summary>
    public static int Width(string text, bool ext = false)
    {
        int best = 0;
        foreach (var raw in text.Replace("\\n", "\n").Split('\n'))
        {
            var line = Placeholder.Replace(Hidden.Replace(raw, ""), "x");
            int w = 0;
            foreach (var c in line) w += Glyph(c);
            best = Math.Max(best, w);
        }
        return best;
    }

    /// <summary>Latin harfli olmayan hedef dillerde ölçüm anlamsızdır.</summary>
    public static bool Supported(string langCode) =>
        Diller.Bul(langCode) is not { } d || (d.LatinYazi && !d.Cjk && !d.Rtl);

    static readonly string[] UiHints = { "gui", "button", "config", "tab", "title", "label", "menu", "option" };

    /// <summary>Çeviri İngilizcesine göre belirgin uzunsa açıklama döndürür (taşma olasılığı); değilse null.</summary>
    public static string? Overflow(string key, string en, string tr)
    {
        int we = Width(en), wt = Width(tr);
        if (we == 0 || wt <= we) return null;
        var k = key.ToLowerInvariant();
        bool ui = UiHints.Any(k.Contains);
        double ratio = ui ? 1.15 : 1.3;
        int delta = ui ? 8 : 14;
        if (we > 220) return null;                 // uzun metinler genellikle satır kaydırılır
        if (wt > we * ratio && wt - we >= delta) return $"{we} px → {wt} px (+%{(wt - we) * 100 / we})";
        return null;
    }
}
