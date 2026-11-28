using System.Text.RegularExpressions;

namespace ModTranslationTool;

/// <summary>Çeviri kalite katmanı: modelin o dildeki beklenen kalitesi (yalnızca bilgi; hiçbir dil engellenmez).</summary>
public enum Katman { Yuksek, Orta, Dusuk }

/// <summary>Hedef dil kaydı. <see cref="Kod"/> Minecraft dil kodudur (küçük harf, örn. de_de).</summary>
public sealed record DilBilgi(string Kod, string YerelAd, string IngilizceAd, Katman Katman, bool Rtl = false, bool Cjk = false,
    bool LatinYazi = true, string? PromptAdi = null)
{
    /// <summary>Çeviri kodu (Minecraft dil kodu); dosya adlarında {kod}.lang/json olarak kullanılır.</summary>
    public string CeviriKodu => Kod;

    /// <summary>İstemde kullanılan İngilizce dil adı.</summary>
    public string Istemde => PromptAdi ?? IngilizceAd;

    /// <summary>Listede gösterilen ad: yerel ad + İngilizce ad.</summary>
    public string EkranAdi => string.Equals(YerelAd, IngilizceAd, StringComparison.OrdinalIgnoreCase) ? YerelAd : $"{YerelAd} — {IngilizceAd}";

    /// <summary>tr_tr geri uyumlu: "store"; diğerleri "store-&lt;kod&gt;".</summary>
    public string DepoKlasoru => Kod == "tr_tr" ? "store" : "store-" + Kod;

    /// <summary>tr_tr geri uyumlu: "sozluk.md"; diğerleri "sozluk.&lt;kod&gt;.md".</summary>
    public string SozlukDosyasi => Kod == "tr_tr" ? "sozluk.md" : $"sozluk.{Kod}.md";

    /// <summary>İsteğe bağlı üslup notu dosyası (katalog kökünde).</summary>
    public string UslupDosyasi => $"uslup.{Kod}.txt";
}

public sealed record DilDogrulama(bool Gecerli, string? Uyari, string? Hata, DilBilgi? Bilgi, string Kod);

/// <summary>Desteklenen hedef diller (Minecraft'ın dil kodları). Kaynak dil her zaman İngilizcedir (en_us).</summary>
public static class Diller
{
    static DilBilgi D(string kod, string yerel, string en, Katman k, bool rtl = false, bool cjk = false, bool latin = true, string? istem = null) =>
        new(kod, yerel, en, k, rtl, cjk, latin, istem);

    const Katman Y = Katman.Yuksek, O = Katman.Orta, L = Katman.Dusuk;

    public static readonly IReadOnlyList<DilBilgi> Tum = new List<DilBilgi>
    {
        // ---- Yüksek ----
        D("tr_tr", "Türkçe", "Turkish", Y),
        D("de_de", "Deutsch", "German", Y),
        D("fr_fr", "Français", "French", Y, istem: "French (France)"),
        D("es_es", "Español (España)", "Spanish (Spain)", Y),
        D("es_mx", "Español (México)", "Spanish (Mexico)", Y),
        D("it_it", "Italiano", "Italian", Y),
        D("pt_br", "Português (Brasil)", "Portuguese (Brazil)", Y),
        D("pt_pt", "Português (Portugal)", "Portuguese (Portugal)", Y),
        D("ru_ru", "Русский", "Russian", Y, latin: false),
        D("pl_pl", "Polski", "Polish", Y),
        D("nl_nl", "Nederlands", "Dutch", Y),
        D("ja_jp", "日本語", "Japanese", Y, cjk: true, latin: false),
        D("ko_kr", "한국어", "Korean", Y, cjk: true, latin: false),
        D("zh_cn", "简体中文", "Chinese (Simplified)", Y, cjk: true, latin: false, istem: "Simplified Chinese (Mainland China)"),
        D("zh_tw", "繁體中文（台灣）", "Chinese (Traditional, Taiwan)", Y, cjk: true, latin: false, istem: "Traditional Chinese (Taiwan)"),
        D("uk_ua", "Українська", "Ukrainian", Y, latin: false),
        // ---- Orta ----
        D("sv_se", "Svenska", "Swedish", O),
        D("cs_cz", "Čeština", "Czech", O),
        D("hu_hu", "Magyar", "Hungarian", O),
        D("ro_ro", "Română", "Romanian", O),
        D("fi_fi", "Suomi", "Finnish", O),
        D("da_dk", "Dansk", "Danish", O),
        D("nb_no", "Norsk bokmål", "Norwegian (Bokmål)", O),
        D("el_gr", "Ελληνικά", "Greek", O, latin: false),
        D("bg_bg", "Български", "Bulgarian", O, latin: false),
        D("id_id", "Bahasa Indonesia", "Indonesian", O),
        D("th_th", "ไทย", "Thai", O, latin: false),
        D("vi_vn", "Tiếng Việt", "Vietnamese", O),
        D("ar_sa", "العربية", "Arabic", O, rtl: true, latin: false),
        D("he_il", "עברית", "Hebrew", O, rtl: true, latin: false),
        D("hi_in", "हिन्दी", "Hindi", O, latin: false),
        // ---- Düşük / Deneysel ----
        D("af_za", "Afrikaans", "Afrikaans", L),
        D("ast_es", "Asturianu", "Asturian", L),
        D("az_az", "Azərbaycanca", "Azerbaijani", L),
        D("ba_ru", "Башҡортса", "Bashkir", L, latin: false),
        D("be_by", "Беларуская", "Belarusian", L, latin: false),
        D("br_fr", "Brezhoneg", "Breton", L),
        D("ca_es", "Català", "Catalan", L),
        D("cy_gb", "Cymraeg", "Welsh", L),
        D("de_at", "Österreichisches Deutsch", "German (Austria)", L),
        D("de_ch", "Schweizerdeutsch", "German (Switzerland)", L),
        D("eo_uy", "Esperanto", "Esperanto", L),
        D("es_ar", "Español (Argentina)", "Spanish (Argentina)", L),
        D("es_cl", "Español (Chile)", "Spanish (Chile)", L),
        D("es_ec", "Español (Ecuador)", "Spanish (Ecuador)", L),
        D("es_uy", "Español (Uruguay)", "Spanish (Uruguay)", L),
        D("es_ve", "Español (Venezuela)", "Spanish (Venezuela)", L),
        D("et_ee", "Eesti", "Estonian", L),
        D("eu_es", "Euskara", "Basque", L),
        D("fa_ir", "فارسی", "Persian", L, rtl: true, latin: false),
        D("fil_ph", "Filipino", "Filipino", L),
        D("fo_fo", "Føroyskt", "Faroese", L),
        D("fr_ca", "Français (Canada)", "French (Canada)", L),
        D("fy_nl", "Frysk", "Frisian", L),
        D("ga_ie", "Gaeilge", "Irish", L),
        D("gd_gb", "Gàidhlig", "Scottish Gaelic", L),
        D("gl_es", "Galego", "Galician", L),
        D("hr_hr", "Hrvatski", "Croatian", L),
        D("hy_am", "Հայերեն", "Armenian", L, latin: false),
        D("is_is", "Íslenska", "Icelandic", L),
        D("ka_ge", "ქართული", "Georgian", L, latin: false),
        D("kk_kz", "Қазақша", "Kazakh", L, latin: false),
        D("kn_in", "ಕನ್ನಡ", "Kannada", L, latin: false),
        D("lb_lu", "Lëtzebuergesch", "Luxembourgish", L),
        D("lt_lt", "Lietuvių", "Lithuanian", L),
        D("lv_lv", "Latviešu", "Latvian", L),
        D("mk_mk", "Македонски", "Macedonian", L, latin: false),
        D("mn_mn", "Монгол", "Mongolian", L, latin: false),
        D("ms_my", "Bahasa Melayu", "Malay", L),
        D("mt_mt", "Malti", "Maltese", L),
        D("nl_be", "Vlaams", "Dutch (Belgium)", L),
        D("nn_no", "Norsk nynorsk", "Norwegian (Nynorsk)", L),
        D("oc_fr", "Occitan", "Occitan", L),
        D("sk_sk", "Slovenčina", "Slovak", L),
        D("sl_si", "Slovenščina", "Slovenian", L),
        D("sq_al", "Shqip", "Albanian", L),
        D("sr_sp", "Српски", "Serbian", L, latin: false),
        D("sw_ke", "Kiswahili", "Swahili", L),
        D("ta_in", "தமிழ்", "Tamil", L, latin: false),
        D("tl_ph", "Tagalog", "Tagalog", L),
        D("uz_uz", "Oʻzbekcha", "Uzbek", L),
        D("zh_hk", "繁體中文（香港）", "Chinese (Traditional, Hong Kong)", L, cjk: true, latin: false, istem: "Traditional Chinese (Hong Kong)"),
    };

    static readonly Dictionary<string, DilBilgi> Harita = Tum.ToDictionary(d => d.Kod, StringComparer.Ordinal);
    static readonly Regex KodRx = new(@"^[a-z]{2,3}_[a-z]{2,4}$", RegexOptions.Compiled);

    public static DilBilgi? Bul(string? kod) => kod != null && Harita.TryGetValue(kod.Trim().ToLowerInvariant(), out var d) ? d : null;

    /// <summary>
    /// Dil kodunu doğrular. Biçim geçersizse Hata (klasör/dosya adına girdiği için reddedilir); biçim geçerli ama Minecraft'ın
    /// bilinen listesinde yoksa kabul edilir ve Uyari verilir (oyun o dili tanımayabilir).
    /// </summary>
    public static DilDogrulama Dogrula(string? kod)
    {
        var k = (kod ?? "").Trim().ToLowerInvariant();
        if (!KodRx.IsMatch(k))
            return new DilDogrulama(false, null, Yerel.T("lang.err.format", kod ?? ""), null, k);
        var b = Bul(k);
        return b != null ? new DilDogrulama(true, null, null, b, k) : new DilDogrulama(true, Yerel.T("lang.warn.unknown", k), null, null, k);
    }

    public static string KatmanAdi(Katman k) => Yerel.T(k switch { Katman.Yuksek => "tier.high", Katman.Orta => "tier.medium", _ => "tier.low" });
}
