using System.Text;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>Seçili hedef dil (statik). Dil tablosu <see cref="Diller"/>'dedir; varsayılan tr_tr.</summary>
public static class Dil
{
    public static string Code { get; set; } = "tr_tr";

    /// <summary>true: tr_tr paketi de İngilizce kalite etiketini taşır (varsayılan: eski "Türkçe çeviri").</summary>
    public static bool KaliteEtiketi { get; set; }

    public static DilBilgi? Info => Diller.Bul(Code);
    public static bool IsTr => Code == "tr_tr";
    public static bool Rtl => Info?.Rtl ?? false;

    /// <summary>İstemlerde kullanılan İngilizce dil adı.</summary>
    public static string Name => Info?.Istemde ?? Code;

    public static string PackPrefix => "Mod-Translation-" + Code;

    /// <summary>Önceki sürümlerin paket önekleri; kaldırma işlemi bunları da tanır.</summary>
    public static string LegacyPackPrefix => IsTr ? "Turkce-Ceviri" : "Ceviri-" + Code;
    public static string StoreFolder => Info?.DepoKlasoru ?? (IsTr ? "store" : "store-" + Code);

    /// <summary>Hedef dile özgü terim sözlüğü: tr_tr için sozluk.md, diğerleri için sozluk.&lt;kod&gt;.md</summary>
    public static string GlossaryFile => Info?.SozlukDosyasi ?? (IsTr ? "sozluk.md" : $"sozluk.{Code}.md");

    public static string StyleFile => $"uslup.{Code}.txt";

    /// <summary>Kaynak paketi açıklaması (pack.mcmeta).</summary>
    public static string PaketAciklamasi =>
        IsTr && !KaliteEtiketi ? "Türkçe çeviri" : $"Machine translation ({Info?.IngilizceAd ?? Code}) – not reviewed by humans";

    /// <summary>
    /// Katalog kökündeki sözlük yolu. tr_tr dışındaki dillerde dosya yoksa ilk kullanımda otomatik oluşturulur
    /// (başlık + kurallar + sozluk.md'deki "çevrilmez" satırlarından türetilen korunacak adlar).
    /// </summary>
    public static string GlossaryPath(string katalogKok)
    {
        var yol = Path.Combine(katalogKok, GlossaryFile);
        if (!IsTr) Sozluk.OlusturSoz(katalogKok);
        return yol;
    }

    /// <summary>İsteğe bağlı uslup.&lt;kod&gt;.txt içeriği; dosya yoksa boş.</summary>
    public static string StyleNote(string katalogKok)
    {
        try
        {
            var p = Path.Combine(katalogKok, StyleFile);
            return File.Exists(p) ? string.Join(" ", File.ReadAllLines(p, Encoding.UTF8).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))) : "";
        }
        catch { return ""; }
    }
}

/// <summary>Dil başına sözlük dosyası üretimi.</summary>
public static class Sozluk
{
    static readonly string[] Temel = { "Wither", "Creeper", "Enderman", "Blaze", "Ghast", "Piglin" };

    /// <summary>sozluk.md'deki "çevrilmez" içeren tablo satırlarından korunacak İngilizce adlar (+ sabit çekirdek liste).</summary>
    public static List<string> KorunanAdlar(string? trSozlukYolu)
    {
        var adlar = new List<string>(Temel);
        if (trSozlukYolu != null && File.Exists(trSozlukYolu))
            foreach (var satir in File.ReadAllLines(trSozlukYolu, Encoding.UTF8))
            {
                if (!satir.StartsWith('|') || satir.StartsWith("|---") || !satir.Contains("çevrilmez", StringComparison.OrdinalIgnoreCase)) continue;
                var hucre = satir.Trim().Trim('|').Split('|');
                if (hucre.Length < 2) continue;
                var ilk = Regex.Replace(hucre[0], @"\([^)]*\)", "");
                foreach (var ad in ilk.Split('/', ',').Select(s => s.Trim()))
                    if (ad.Length >= 3 && !adlar.Contains(ad, StringComparer.OrdinalIgnoreCase)) adlar.Add(ad);
            }
        return adlar;
    }

    /// <summary>Sözlük dosyası içeriği (İngilizce başlık/kurallar; korunan adlar "İngilizce | aynı İngilizce").</summary>
    public static string Icerik(DilBilgi dil, IEnumerable<string> korunan)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Glossary – {dil.IngilizceAd} ({dil.Kod})");
        sb.AppendLine();
        sb.AppendLine("Created automatically on first use. Add one row per term: `| English | " + dil.IngilizceAd + " |`.");
        sb.AppendLine("The file is shown to the translation model and used to check results.");
        sb.AppendLine();
        sb.AppendLine("## Rules");
        sb.AppendLine("- Placeholders (`%s`, `%d`, `%1$s`, `%.1f`, `%%`), colour codes (`§a`, `&a`) and `\\n` are kept exactly.");
        sb.AppendLine("- Proper names (mod names, bosses, places) are not translated.");
        sb.AppendLine("- Rows whose translation equals the English name are protected names: they stay in English.");
        sb.AppendLine("- Keep UI text short; do not make it much longer than the English original.");
        sb.AppendLine();
        sb.AppendLine("## Terms");
        sb.AppendLine($"| English | {dil.IngilizceAd} |");
        sb.AppendLine("|---|---|");
        foreach (var ad in korunan) sb.AppendLine($"| {ad} | {ad} |");
        return sb.ToString();
    }

    /// <summary>Verilen katalog kökünde, seçili dilin sözlüğü yoksa oluşturur. tr_tr için hiçbir şey yapmaz. Oluşturulduysa true.</summary>
    public static bool OlusturSoz(string katalogKok)
    {
        var dil = Dil.Info ?? new DilBilgi(Dil.Code, Dil.Code, Dil.Code, Katman.Dusuk);
        if (Dil.IsTr) return false;
        try
        {
            var yol = Path.Combine(katalogKok, Dil.GlossaryFile);
            if (File.Exists(yol) || !Directory.Exists(katalogKok)) return false;
            var icerik = Icerik(dil, KorunanAdlar(Path.Combine(katalogKok, "sozluk.md")));
            File.WriteAllText(yol, icerik, new UTF8Encoding(false));
            return true;
        }
        catch { return false; }
    }
}
