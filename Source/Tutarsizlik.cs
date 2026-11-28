using System.Text;

namespace ModTranslationTool;

public sealed record TutarsizKayit(string En, List<(string tr, int count)> Ceviriler)
{
    public int Toplam => Ceviriler.Sum(c => c.count);
}

/// <summary>Katalogda aynı kısa İngilizce metnin farklı çevrildiği yerleri bulur ve sözlük önerisi üretir.</summary>
public static class Tutarsizlik
{
    static Dictionary<string, (string en, Dictionary<string, int> tr)> Topla(Catalog cat)
    {
        var d = new Dictionary<string, (string en, Dictionary<string, int> tr)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, _, en, tr) in cat.AllPairs())
        {
            var e = en.Trim();
            if (e.Length < 2 || e.Length > 40 || e.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 4) continue;
            if (!LangData.HasLetters(e, true)) continue;
            if (!d.TryGetValue(e, out var v)) d[e] = v = (e, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
            var t = tr.Trim();
            v.tr[t] = v.tr.GetValueOrDefault(t) + 1;
        }
        return d;
    }

    public static List<TutarsizKayit> Bul(Catalog cat) =>
        Topla(cat).Values.Where(v => v.tr.Count >= 2)
            .Select(v => new TutarsizKayit(v.en, v.tr.OrderByDescending(x => x.Value).Select(x => (x.Key, x.Value)).ToList()))
            .OrderByDescending(x => x.Toplam).ToList();

    /// <summary>Tutarlı ve en az <paramref name="min"/> kez geçen kısa terimleri sozluk önerisi olarak yazar. Mevcut sözlüğe dokunmaz.</summary>
    public static int SozlukOnerisiYaz(Catalog cat, string path, int min = 3)
    {
        var rows = Topla(cat).Values.Where(v => v.tr.Count == 1 && v.tr.Values.Sum() >= min && !string.Equals(v.en, v.tr.Keys.First(), StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(v => v.tr.Values.Sum()).Take(300).ToList();
        var sb = new StringBuilder();
        sb.AppendLine(Yerel.T("t.md.title"));
        sb.AppendLine();
        sb.AppendLine(Yerel.T("t.md.intro", min));
        sb.AppendLine();
        sb.AppendLine(Yerel.T("t.md.header"));
        sb.AppendLine("|---|---|---|");
        foreach (var v in rows) sb.AppendLine($"| {v.en} | {v.tr.Keys.First()} | {v.tr.Values.Sum()} |");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return rows.Count;
    }

    public static void Csv(List<TutarsizKayit> list, string path)
    {
        string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var sb = new StringBuilder("english,total,translations\r\n");
        foreach (var x in list)
            sb.Append(Q(x.En)).Append(',').Append(x.Toplam).Append(',').Append(Q(string.Join(" | ", x.Ceviriler.Select(c => $"{c.tr} ({c.count})")))).Append("\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }
}

sealed class TutarsizlikForm : TemaForm
{
    public TutarsizlikForm(Catalog cat, string sozlukOneriYolu)
    {
        Text = Yerel.T("t.title"); Width = 900; Height = 560; StartPosition = FormStartPosition.CenterParent;
        var list = Tutarsizlik.Bul(cat);
        var lv = new TemaListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        lv.Columns.Add(Yerel.T("col.english"), 220); lv.Columns.Add(Yerel.T("col.total"), 70); lv.Columns.Add(Yerel.T("t.col.translations"), 560);
        foreach (var x in list)
            lv.Items.Add(new ListViewItem(new[] { x.En, x.Toplam.ToString(), string.Join("  |  ", x.Ceviriler.Select(c => $"{c.tr} ({c.count})")) }));
        var bCsv = new ModernButton { Text = Yerel.T("btn.csv"), AutoSize = true };
        var bSoz = new ModernButton { Text = Yerel.T("t.btn.write"), AutoSize = true };
        var lbl = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = list.Count == 0 ? Yerel.T("t.none") : Yerel.T("t.count", list.Count) };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        top.Controls.AddRange(new Control[] { bCsv, bSoz, lbl });
        Controls.Add(lv); Controls.Add(top);
        bCsv.Click += (_, _) =>
        {
            using var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "inconsistencies.csv" };
            if (d.ShowDialog() == DialogResult.OK) { Tutarsizlik.Csv(list, d.FileName); MessageBox.Show(Yerel.T("msg.written", d.FileName)); }
        };
        bSoz.Click += (_, _) =>
        {
            int n = Tutarsizlik.SozlukOnerisiYaz(cat, sozlukOneriYolu);
            MessageBox.Show(Yerel.T("t.msg.written", n, sozlukOneriYolu));
        };
    }
}
