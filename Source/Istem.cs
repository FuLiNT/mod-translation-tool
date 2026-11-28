namespace ModTranslationTool;

/// <summary>İstemlerin (prompt) ortak, dil parametreli parçaları. Genel kurallar İngilizce; dile özgü üslup yalnızca ilgili dil için eklenir.</summary>
public static class Istem
{
    /// <summary>Hedef dile özgü kural satırları ("- ..." biçiminde). <paramref name="uslupNotu"/>: uslup.&lt;kod&gt;.txt içeriği (yoksa boş).</summary>
    public static List<string> DilKurallari(string? uslupNotu = null)
    {
        var l = new List<string>();
        // Türkçe'ye özgü üslup kuralları yalnızca tr_tr için.
        if (Dil.IsTr)
            l.Add("- Turkish style: use the neutral/imperative mood for UI text (\"Tıkla\", \"Yerleştir\"); never address the player with informal \"sen\".");
        if (Dil.Info is { Rtl: true })
            l.Add($"- {Dil.Name} is written right to left: keep placeholders and codes exactly as in the source and do not add directional marks yourself.");
        if (Dil.Info is { Cjk: true })
            l.Add("- Do not add spaces around placeholders or between characters unless the language requires it; keep UI text compact.");
        if (!string.IsNullOrWhiteSpace(uslupNotu))
            l.Add("- Style note for " + Dil.Name + ": " + uslupNotu.Trim());
        return l;
    }
}
