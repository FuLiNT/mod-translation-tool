using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace ModTranslationTool;

/// <summary>
/// Uygulama simgesi koddan üretilir (ikili varlık yok): Minecraft bloğundan esinli izometrik küp (çimen üstü, mavi yüzler)
/// ve içinde "A" olan bir çeviri balonu. <c>--simge-uret &lt;yol.ico&gt;</c> bayrağı .ico dosyasını yazar.
/// </summary>
public static class Simge
{
    public static readonly int[] Boyutlar = { 16, 24, 32, 48, 64, 128, 256 };

    static PointF P(float s, float x, float y) => new(x * s, y * s);

    /// <summary>İstenen boyutta şeffaf arka planlı simge bitmap'i.</summary>
    public static Bitmap Ciz(int boyut)
    {
        // yüksek kaliteli çizim için 4x ölçekte çiz, sonra küçült
        int k = boyut >= 64 ? 1 : 4, s = boyut * k;
        using var buyuk = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(buyuk))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float S = s;
            var ust = new[] { P(S, .5f, .04f), P(S, .93f, .27f), P(S, .5f, .50f), P(S, .07f, .27f) };
            var sol = new[] { P(S, .07f, .27f), P(S, .5f, .50f), P(S, .5f, .96f), P(S, .07f, .73f) };
            var sag = new[] { P(S, .5f, .50f), P(S, .93f, .27f), P(S, .93f, .73f), P(S, .5f, .96f) };
            using (var b = new SolidBrush(Color.FromArgb(0x5F, 0xB4, 0x3C))) g.FillPolygon(b, ust);
            using (var b = new SolidBrush(Color.FromArgb(0x25, 0x63, 0xEB))) g.FillPolygon(b, sol);
            using (var b = new SolidBrush(Color.FromArgb(0x1E, 0x40, 0xAF))) g.FillPolygon(b, sag);
            // çimen kenarı: sol/sağ yüzlerin üstünde ince toprak şeridi hissi
            using (var pen = new Pen(Color.FromArgb(0x14, 0x2B, 0x6B), Math.Max(1f, S / 64f)) { LineJoin = LineJoin.Round })
            { g.DrawPolygon(pen, ust); g.DrawPolygon(pen, sol); g.DrawPolygon(pen, sag); }
            // çeviri balonu
            var balon = new RectangleF(S * .30f, S * .44f, S * .52f, S * .36f);
            using (var path = new GraphicsPath())
            {
                float r = S * .08f;
                path.AddArc(balon.X, balon.Y, r * 2, r * 2, 180, 90); path.AddArc(balon.Right - r * 2, balon.Y, r * 2, r * 2, 270, 90);
                path.AddArc(balon.Right - r * 2, balon.Bottom - r * 2, r * 2, r * 2, 0, 90);
                path.AddLine(balon.X + S * .22f, balon.Bottom, balon.X + S * .10f, balon.Bottom + S * .10f);
                path.AddLine(balon.X + S * .10f, balon.Bottom + S * .10f, balon.X + S * .10f, balon.Bottom);
                path.AddArc(balon.X, balon.Bottom - r * 2, r * 2, r * 2, 90, 90); path.CloseFigure();
                using var gb = new SolidBrush(Color.FromArgb(70, 0, 0, 0));
                using (var m = new Matrix()) { m.Translate(S * .015f, S * .02f); var gp = (GraphicsPath)path.Clone(); gp.Transform(m); g.FillPath(gb, gp); gp.Dispose(); }
                using var wb = new SolidBrush(Color.White); g.FillPath(wb, path);
            }
            if (boyut >= 24)
            {
                using var f = new Font("Segoe UI", S * .24f * 72f / g.DpiY, FontStyle.Bold, GraphicsUnit.Point);
                using var tb = new SolidBrush(Color.FromArgb(0x1E, 0x40, 0xAF));
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString("A", f, tb, new RectangleF(balon.X, balon.Y - S * .015f, balon.Width, balon.Height), sf);
            }
            else
            {   // 16 px: okunaklı kalması için iki yatay çizgi (metin satırları)
                using var pen = new Pen(Color.FromArgb(0x1E, 0x40, 0xAF), S * .05f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, balon.X + S * .1f, balon.Y + balon.Height * .38f, balon.Right - S * .1f, balon.Y + balon.Height * .38f);
                g.DrawLine(pen, balon.X + S * .1f, balon.Y + balon.Height * .68f, balon.Right - S * .22f, balon.Y + balon.Height * .68f);
            }
        }
        if (k == 1) return new Bitmap(buyuk);
        var kucuk = new Bitmap(boyut, boyut, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(kucuk))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(buyuk, new Rectangle(0, 0, boyut, boyut));
        }
        return kucuk;
    }

    /// <summary>Çok boyutlu .ico içeriği: küçük boyutlar BMP/DIB, 64+ PNG olarak gömülür.</summary>
    public static byte[] IcoBaytlari(int[]? boyutlar = null)
    {
        boyutlar ??= Boyutlar;
        var veriler = new List<byte[]>();
        foreach (var b in boyutlar)
        {
            using var bmp = Ciz(b);
            veriler.Add(b >= 64 ? Png(bmp) : Dib(bmp));
        }
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)boyutlar.Length);
        int ofs = 6 + 16 * boyutlar.Length;
        for (int i = 0; i < boyutlar.Length; i++)
        {
            int b = boyutlar[i];
            w.Write((byte)(b >= 256 ? 0 : b)); w.Write((byte)(b >= 256 ? 0 : b)); w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)1); w.Write((ushort)32); w.Write((uint)veriler[i].Length); w.Write((uint)ofs);
            ofs += veriler[i].Length;
        }
        foreach (var v in veriler) w.Write(v);
        return ms.ToArray();
    }

    static byte[] Png(Bitmap bmp) { using var ms = new MemoryStream(); bmp.Save(ms, ImageFormat.Png); return ms.ToArray(); }

    static byte[] Dib(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        using var ms = new MemoryStream(); using var bw = new BinaryWriter(ms);
        bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((ushort)1); bw.Write((ushort)32); bw.Write(0); bw.Write(w * h * 4 + ((w + 31) / 32 * 4) * h);
        bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
        for (int y = h - 1; y >= 0; y--) for (int x = 0; x < w; x++) bw.Write(bmp.GetPixel(x, y).ToArgb());
        bw.Write(new byte[((w + 31) / 32 * 4) * h]);   // AND maskesi (alfa kullanılır)
        return ms.ToArray();
    }

    static Icon? pencere;
    /// <summary>Pencere/görev çubuğu simgesi (koddan; dosya gerektirmez).</summary>
    public static Icon Pencere()
    {
        if (pencere != null) return pencere;
        try
        {
            using var bmp = Ciz(32);
            var h = bmp.GetHicon();
            pencere = (Icon)Icon.FromHandle(h).Clone();
        }
        catch { pencere = (Icon)SystemIcons.Application.Clone(); }
        return pencere;
    }

    /// <summary>Başlıktaki logo için bitmap (DPI'ya göre).</summary>
    public static Bitmap Logo(int px) => Ciz(Math.Max(16, px));
}
