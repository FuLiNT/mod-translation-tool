using System.Windows.Forms.Automation;
namespace ModTranslationTool;

/// <summary>Erişilebilirlik yardımcıları: ad/açıklama atama, otomatik tamamlama, ekran okuyucuya duyuru.</summary>
public static class Erisim
{
    /// <summary>Denetime erişilebilir ad, açıklama ve (isteğe bağlı) rol atar; boş değerler dokunulmaz.</summary>
    public static void Ata(Control c, string? ad, string? aciklama = null, AccessibleRole? rol = null)
    {
        if (!string.IsNullOrWhiteSpace(ad)) c.AccessibleName = Temiz(ad);
        if (aciklama != null) c.AccessibleDescription = aciklama;
        if (rol != null) c.AccessibleRole = rol.Value;
    }

    /// <summary>Menü işaretini (&amp;), oklarını ve baştaki adım numarasını ayıklar: "1   &amp;Tara  ▾" → "Tara".</summary>
    public static string Temiz(string s)
    {
        var t = s.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&").Replace("▾", "").Replace("…", "").Trim();
        int i = 0; while (i < t.Length && char.IsDigit(t[i])) i++;
        if (i > 0 && i < t.Length && char.IsWhiteSpace(t[i])) t = t[i..].Trim();
        return t;
    }

    /// <summary>Ekran okuyucuya canlı duyuru: etiketin adını günceller ve UIA bildirimi yollar.</summary>
    public static void Duyur(Control c, string metin)
    {
        if (c.IsDisposed) return;
        c.AccessibleName = metin;
        try
        {
            if (c.IsHandleCreated)
                c.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, metin);
        }
        catch { }
    }

    static bool Etkilesimli(Control c) =>
        c is ButtonBase or TextBox or ComboBox or NumericUpDown or ListView or DataGridView or CheckedListBox or ListBox or TrackBar or TabControl or RichTextBox;

    /// <summary>
    /// Adı boş kalan etkileşimli denetimlere metinden ya da yanındaki etiketten ad verir; hiçbiri yoksa denetim adından türetir.
    /// Böylece açık diyaloglar da ekran okuyucuda "adsız düğme" olmaz.
    /// </summary>
    public static void Otomatik(Control kok)
    {
        foreach (Control c in kok.Controls)
        {
            if (Etkilesimli(c) && string.IsNullOrWhiteSpace(c.AccessibleName)) c.AccessibleName = AdBul(c);
            if (c is ProgressBar && string.IsNullOrWhiteSpace(c.AccessibleName)) c.AccessibleName = Yerel.T("a.progress");
            if (c is SplitContainer sc) { Otomatik(sc.Panel1); Otomatik(sc.Panel2); }
            Otomatik(c);
        }
    }

    static string AdBul(Control c)
    {
        if (c is ButtonBase && !string.IsNullOrWhiteSpace(c.Text)) { var t = Temiz(c.Text); if (t.Length > 0) return t; }
        var p = c.Parent;
        if (p != null)
        {
            if (p is TableLayoutPanel tl)
            {
                var pos = tl.GetPositionFromControl(c);
                Label? en = null;
                foreach (Control s in tl.Controls)
                    if (s is Label l && !string.IsNullOrWhiteSpace(l.Text))
                    {
                        var sp = tl.GetPositionFromControl(l);
                        if (sp.Row == pos.Row && sp.Column < pos.Column) { if (en == null || sp.Column > tl.GetPositionFromControl(en).Column) en = l; }
                    }
                if (en != null) return Temiz(en.Text.TrimEnd(':'));
            }
            Label? onceki = null;
            foreach (Control s in p.Controls)
            {
                if (s == c) break;
                if (s is Label l && !string.IsNullOrWhiteSpace(l.Text)) onceki = l;
            }
            if (onceki != null) return Temiz(onceki.Text.TrimEnd(':'));
        }
        if (!string.IsNullOrWhiteSpace(c.Name)) return c.Name;
        if (!string.IsNullOrWhiteSpace(c.Text)) return Temiz(c.Text.Length > 40 ? c.Text[..40] : c.Text);
        return c.GetType().Name;
    }

    /// <summary>Bir denetim ağacındaki tüm erişim tuşlarını (&amp;x) yoğun biçimde toplar (çakışma testi için).</summary>
    public static IEnumerable<char> ErisimTuslari(Control kok)
    {
        foreach (Control c in Tum(kok))
        {
            if (c is ButtonBase or Label && ((c as ButtonBase)?.UseMnemonic ?? (c as Label)?.UseMnemonic ?? false)) { var k = Tus(c.Text); if (k != null) yield return k.Value; }
        }
    }

    public static char? Tus(string? metin)
    {
        if (string.IsNullOrEmpty(metin)) return null;
        for (int i = 0; i < metin.Length - 1; i++)
        {
            if (metin[i] != '&') continue;
            if (metin[i + 1] == '&') { i++; continue; }
            return char.ToUpperInvariant(metin[i + 1]);
        }
        return null;
    }

    public static IEnumerable<Control> Tum(Control kok)
    {
        yield return kok;
        foreach (Control c in kok.Controls) foreach (var x in Tum(c)) yield return x;
    }
}
