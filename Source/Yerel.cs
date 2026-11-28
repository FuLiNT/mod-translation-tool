using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ModTranslationTool;

/// <summary>
/// Arayüz dili sözlüğü. Yeni bir arayüz dili eklemek için bu arayüzü uygulayan tek bir sınıf yazmak yeterlidir
/// (bkz. YerelEn.cs / YerelTr.cs); sınıf çalışma anında otomatik bulunur. Eksik anahtarlar İngilizce'ye düşer.
/// </summary>
public interface IYerelSozluk
{
    /// <summary>Kısa kod (en, tr, de …).</summary>
    string Kod { get; }
    /// <summary>Seçim listesinde görünen ad (o dilin kendi adı).</summary>
    string Ad { get; }
    IReadOnlyDictionary<string, string> Metinler { get; }
}

/// <summary>Arayüz yerelleştirme (i18n): anahtar → metin. Varsayılan dil İngilizce.</summary>
public static class Yerel
{
    public const string Varsayilan = "en";

    static readonly Dictionary<string, IYerelSozluk> Kayit = Yukle();
    static string kod = Varsayilan;

    static Dictionary<string, IYerelSozluk> Yukle()
    {
        var d = new Dictionary<string, IYerelSozluk>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in Assembly.GetExecutingAssembly().GetTypes())
            if (!t.IsAbstract && !t.IsInterface && typeof(IYerelSozluk).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
            {
                var s = (IYerelSozluk)Activator.CreateInstance(t)!;
                d[s.Kod] = s;
            }
        return d;
    }

    /// <summary>Kayıtlı arayüz dilleri (İngilizce ilk, sonra kod sırasıyla).</summary>
    public static IReadOnlyList<(string kod, string ad)> Diller =>
        Kayit.Values.OrderBy(s => s.Kod == Varsayilan ? "" : s.Kod, StringComparer.Ordinal).Select(s => (s.Kod, s.Ad)).ToList();

    public static bool Var(string k) => Kayit.ContainsKey(k);

    /// <summary>Geçerli arayüz dili. Bilinmeyen kod İngilizce'ye düşer.</summary>
    public static string Kod { get => kod; set => kod = Kayit.ContainsKey(value ?? "") ? Kayit[value!].Kod : Varsayilan; }

    /// <summary>Belirli bir dilde ham metin; yoksa İngilizce, o da yoksa anahtarın kendisi.</summary>
    public static string Metin(string dil, string anahtar)
    {
        if (Kayit.TryGetValue(dil, out var s) && s.Metinler.TryGetValue(anahtar, out var m)) return m;
        if (Kayit.TryGetValue(Varsayilan, out var en) && en.Metinler.TryGetValue(anahtar, out var e)) return e;
        return anahtar;
    }

    public static IEnumerable<string> Anahtarlar(string dil) => Kayit.TryGetValue(dil, out var s) ? s.Metinler.Keys : Enumerable.Empty<string>();

    /// <summary>Geçerli dilde metin; <paramref name="args"/> verilirse string.Format ({0}, {1}…) uygulanır.</summary>
    public static string T(string anahtar, params object[] args)
    {
        var m = Metin(kod, anahtar);
        if (args.Length == 0) return m;
        try { return string.Format(CultureInfo.InvariantCulture, m, args); }
        catch (FormatException) { return m; }
    }

    // ---------- durum / denetim türü adları (dahili kimlikler Türkçe sabit kalır, görünen ad yerelleşir) ----------
    static readonly Dictionary<string, string> DurumAnahtari = new()
    {
        ["Hazır"] = "status.ready", ["Kısmi"] = "status.partial", ["Yeni"] = "status.new", ["Jar'da var"] = "status.injar",
        ["Gerekmiyor"] = "status.notneeded", ["Boş/okunamadı"] = "status.empty"
    };

    public static string Durum(string kimlik) => DurumAnahtari.TryGetValue(kimlik, out var k) ? T(k) : kimlik;

    /// <summary>Görünen durum metnini (herhangi bir arayüz dilinde) dahili kimliğe çevirir; tanınmazsa olduğu gibi döner.</summary>
    public static string DurumKimligi(string metin)
    {
        if (DurumAnahtari.ContainsKey(metin)) return metin;
        foreach (var (id, key) in DurumAnahtari)
            foreach (var s in Kayit.Values)
                if (s.Metinler.TryGetValue(key, out var m) && m == metin) return id;
        return metin;
    }

    static readonly Dictionary<string, string> TurAnahtari = new()
    {
        [Audit.Mojibake] = "audit.mojibake", [Audit.Token] = "audit.token", [Audit.Untranslated] = "audit.untranslated",
        [Audit.TooLong] = "audit.toolong", [Audit.Spacing] = "audit.spacing", [Audit.Glossary] = "audit.glossary", [Audit.Overflow] = "audit.overflow"
    };

    public static string Tur(string kimlik) => TurAnahtari.TryGetValue(kimlik, out var k) ? T(k) : kimlik;

    // ---------- ilk açılış dili ----------
    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

    /// <summary>Windows arayüz dilinin birincil kodu (Türkçe için "tr"); belirlenemezse "en". InvariantGlobalization altında CultureInfo kullanılamaz.</summary>
    public static string WindowsDili()
    {
        try
        {
            return (GetUserDefaultUILanguage() & 0x3FF) switch { 0x1F => "tr", 0x07 => "de", 0x0C => "fr", 0x0A => "es", _ => "en" };
        }
        catch { return "en"; }
    }

    /// <summary>Kayıtlı ayar boşsa her zaman İngilizce (Windows dili izlenmez).</summary>
    public static string Baslangic(string? kayitli, string? windows = null)
    {
        // Windows dili artık izlenmez: kullanıcı seçmediyse her zaman İngilizce (windows parametresi yalnızca geri uyum için).
        if (!string.IsNullOrWhiteSpace(kayitli) && Kayit.ContainsKey(kayitli)) return Kayit[kayitli].Kod;
        return Varsayilan;
    }
}
