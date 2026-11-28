using System.Text;

namespace ModTranslationTool;

public sealed record HazirlikSatir(string Ornek, string Mc, string Yukleyici, int AdAlani, int Hazir, int Kismi, int Yeni, int EksikSatir, int CevrilmisSatir)
{
    public int ToplamSatir => CevrilmisSatir + EksikSatir;
    public string Yuzde => ToplamSatir == 0 ? "-" : $"%{CevrilmisSatir * 100 / ToplamSatir}";
}

public static class Hazirlik
{
    public static HazirlikSatir Hesapla(PrismInstance inst, Catalog cat, Action<string>? log = null)
    {
        var res = Directory.Exists(inst.ModsDir) ? Islem.Tara(inst.ModsDir, cat, log) : new List<MatchResult>();
        int C(string s) => res.Count(x => x.Status == s);
        return new HazirlikSatir(inst.Name, inst.Mc, inst.Loader, res.Count, C("Hazır"), C("Kısmi"), C("Yeni"),
            res.Sum(x => x.Missing.Count), res.Sum(x => x.Tr.Count));
    }

    public static void Csv(List<HazirlikSatir> rows, string path)
    {
        var sb = new StringBuilder("instance,mc,loader,namespaces,ready,partial,new,missing_lines,translated_lines,ratio\r\n");
        foreach (var r in rows)
            sb.Append($"\"{r.Ornek.Replace("\"", "\"\"")}\",{r.Mc},{r.Yukleyici},{r.AdAlani},{r.Hazir},{r.Kismi},{r.Yeni},{r.EksikSatir},{r.CevrilmisSatir},{r.Yuzde}\r\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }
}

/// <summary>Seçilen Prism örneklerini katalogla karşılaştırıp hazırlık durumunu tek tabloda gösterir. Varsayılan: hiçbiri seçili değil.</summary>
sealed class HazirlikForm : TemaForm
{
    readonly Catalog cat;
    readonly List<PrismInstance> instances;
    readonly CheckedListBox chk = new() { Dock = DockStyle.Fill, CheckOnClick = true };
    readonly TemaListView lv = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
    readonly ModernButton bRun = new() { Stil = ButonStil.Birincil, Text = Yerel.T("h.btn.run"), AutoSize = true };
    readonly ModernButton bCsv = new() { Text = Yerel.T("btn.csv"), AutoSize = true, Enabled = false };
    readonly Label lbl = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    readonly List<HazirlikSatir> rows = new();

    public HazirlikForm(Catalog catalog, List<PrismInstance> inst)
    {
        cat = catalog; instances = inst;
        Text = Yerel.T("h.title"); Width = 1120; Height = 520; StartPosition = FormStartPosition.CenterParent;

        foreach (var i in instances) chk.Items.Add(i.ToString(), false);
        foreach (var (h, w) in new[] { (Yerel.T("h.col.instance"), 170), ("MC", 70), (Yerel.T("h.col.loader"), 80), (Yerel.T("col.ns"), 80), (Yerel.Durum("Hazır"), 70), (Yerel.Durum("Kısmi"), 70), (Yerel.Durum("Yeni"), 60), (Yerel.T("m.card.missing"), 110), (Yerel.T("k.col.translated"), 100), (Yerel.T("h.col.ratio"), 70) })
            lv.Columns.Add(h, w);

        var left = new Panel { Dock = DockStyle.Left, Width = 260 };
        left.Controls.Add(chk);
        left.Controls.Add(new Label { Text = Yerel.T("h.lbl.pick"), Dock = DockStyle.Top, Height = 22, Padding = new Padding(4) });
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        top.Controls.AddRange(new Control[] { bRun, bCsv, lbl });
        Controls.Add(lv); Controls.Add(left); Controls.Add(top);

        bRun.Click += async (_, _) => await Calistir();
        bCsv.Click += (_, _) =>
        {
            using var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "readiness-report.csv" };
            if (d.ShowDialog() == DialogResult.OK) { Hazirlik.Csv(rows, d.FileName); MessageBox.Show(Yerel.T("msg.written", d.FileName)); }
        };
    }

    internal void DemoSatirlar(List<HazirlikSatir> demo)
    {
        rows.Clear(); lv.Items.Clear();
        foreach (var r in demo)
        {
            rows.Add(r);
            lv.Items.Add(new ListViewItem(new[] { r.Ornek, r.Mc, r.Yukleyici, r.AdAlani.ToString(), r.Hazir.ToString(), r.Kismi.ToString(), r.Yeni.ToString(), r.EksikSatir.ToString(), r.CevrilmisSatir.ToString(), r.Yuzde }));
        }
        lbl.Text = Yerel.T("h.scanned", rows.Count); bCsv.Enabled = true;
        if (chk.Items.Count > 0) chk.SetItemChecked(0, true);
    }

    async Task Calistir()
    {
        var sel = chk.CheckedIndices.Cast<int>().Select(i => instances[i]).ToList();
        if (sel.Count == 0) { MessageBox.Show(Yerel.T("h.msg.pickone")); return; }
        bRun.Enabled = false; rows.Clear(); lv.Items.Clear();
        foreach (var inst in sel)
        {
            lbl.Text = Yerel.T("h.scanning", inst.Name);
            var r = await Task.Run(() => Hazirlik.Hesapla(inst, cat));
            rows.Add(r);
            lv.Items.Add(new ListViewItem(new[] { r.Ornek, r.Mc, r.Yukleyici, r.AdAlani.ToString(), r.Hazir.ToString(), r.Kismi.ToString(),
                r.Yeni.ToString(), r.EksikSatir.ToString(), r.CevrilmisSatir.ToString(), r.Yuzde }));
        }
        lbl.Text = Yerel.T("h.scanned", rows.Count); bRun.Enabled = true; bCsv.Enabled = true;
    }
}
