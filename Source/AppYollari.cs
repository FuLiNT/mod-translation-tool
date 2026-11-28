namespace ModTranslationTool;

/// <summary>Ayar dosyalarının yeri (%APPDATA%\ModTranslationTool) ve eski klasörden (TurkceCeviriAraci) tek seferlik kopyalama.</summary>
public static class AppYollari
{
    public const string KlasorAdi = "ModTranslationTool";
    public const string EskiKlasorAdi = "TurkceCeviriAraci";

    public static string AyarKlasoru(string? appData = null) =>
        Path.Combine(appData ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), KlasorAdi);

    /// <summary>Yeni dosya yoksa ve eski klasörde varsa kopyalar (eski klasör silinmez). Yolu döndürür.</summary>
    public static string Dosya(string ad, string? appData = null)
    {
        appData ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var yeni = Path.Combine(AyarKlasoru(appData), ad);
        try
        {
            var eski = Path.Combine(appData, EskiKlasorAdi, ad);
            if (!File.Exists(yeni) && File.Exists(eski))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(yeni)!);
                File.Copy(eski, yeni, false);
            }
        }
        catch { }
        return yeni;
    }
}