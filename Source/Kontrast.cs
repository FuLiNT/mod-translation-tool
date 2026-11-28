namespace ModTranslationTool;

/// <summary>WCAG 2.x kontrast oranı hesabı (göreli parlaklık).</summary>
public static class Kontrast
{
    /// <summary>WCAG AA: normal metin için en az oran.</summary>
    public const double AAMetin = 4.5;
    /// <summary>WCAG AA: büyük metin ve arayüz bileşenleri (kenarlık, simge) için en az oran.</summary>
    public const double AABilesen = 3.0;

    public static double Parlaklik(Color c)
    {
        static double F(double v) { v /= 255; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
        return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B);
    }

    public static double Oran(Color a, Color b)
    {
        double x = Parlaklik(a), y = Parlaklik(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    public static bool AAGecer(Color on, Color arka) => Oran(on, arka) >= AAMetin;

    /// <summary>Ön rengi, arka plana karşı hedef orana ulaşana dek açar/koyulaştırır (en yakın geçerli renk).</summary>
    public static Color Ayarla(Color on, Color arka, double hedef = AAMetin)
    {
        if (Oran(on, arka) >= hedef) return on;
        var hedefUc = Parlaklik(arka) > .5 ? Color.Black : Color.White;
        for (int i = 1; i <= 100; i++)
        {
            var c = Tema.Karistir(on, hedefUc, i / 100.0);
            if (Oran(c, arka) >= hedef) return c;
        }
        return hedefUc;
    }
}
