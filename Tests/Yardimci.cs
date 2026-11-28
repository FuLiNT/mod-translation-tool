using System.Runtime.CompilerServices;
using ModTranslationTool;

// Dil.Code statik olduğu için testler sırayla çalışır.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace ModTranslationTool.Tests;

/// <summary>Her test için geçici klasör açar; bitince siler ve hedef dili tr_tr'ye döndürür.</summary>
public sealed class Gecici : IDisposable
{
    public string Yol { get; } = Path.Combine(Path.GetTempPath(), "tca-test-" + Guid.NewGuid().ToString("N")[..8]);

    public Gecici() { Directory.CreateDirectory(Yol); Dil.Code = "tr_tr"; Dil.KaliteEtiketi = false; Yerel.Kod = "tr"; }   // mevcut testler Türkçe iletileri doğrular

    public string Dosya(string goreli, string icerik)
    {
        var p = Path.Combine(Yol, goreli.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, icerik, new System.Text.UTF8Encoding(false));
        return p;
    }

    public void Dispose()
    {
        Dil.Code = "tr_tr"; Dil.KaliteEtiketi = false; Yerel.Kod = "tr";
        try { Directory.Delete(Yol, true); } catch { }
    }
}

static class Kaynak
{
    public static LangSource Lang(string ns, string sha, string enText, LangFormat f = LangFormat.Lang) =>
        new() { Ns = ns, Sha1 = sha, Format = f, EnText = enText, JarName = ns + ".jar" };
}
