using System.Text;

namespace ModTranslationTool;

/// <summary>Denetim sonuçlarını gösterir; CSV'ye aktarır veya seçilenleri kataloğdan çıkarıp yeniden çeviriye alır.</summary>
sealed class DenetimForm : TemaForm
{
    readonly List<Finding> all;
    readonly Catalog cat;
    readonly TemaListView lv = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true };
    readonly TemaComboBox cmbTur = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    readonly Label lbl = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    public bool Changed { get; private set; }

    public DenetimForm(List<Finding> findings, Catalog catalog)
    {
        all = findings; cat = catalog;
        Text = Yerel.T("d.title"); Width = 1100; Height = 600; StartPosition = FormStartPosition.CenterParent;

        lv.Columns.Add(Yerel.T("d.col.kind"), 170); lv.Columns.Add(Yerel.T("col.ns"), 110); lv.Columns.Add(Yerel.T("col.key"), 180);
        lv.Columns.Add(Yerel.T("col.english"), 230); lv.Columns.Add(Dil.Info?.YerelAd ?? Dil.Code, 230); lv.Columns.Add(Yerel.T("d.col.detail"), 160);

        cmbTur.Items.Add(Yerel.T("d.all"));
        foreach (var k in all.Select(x => x.Kind).Distinct()) cmbTur.Items.Add(Yerel.Tur(k));
        cmbTur.SelectedIndex = 0;
        cmbTur.SelectedIndexChanged += (_, _) => Fill();

        var bCsv = new ModernButton { Text = Yerel.T("btn.csv"), AutoSize = true };
        var bRe = new ModernButton { Text = Yerel.T("d.btn.redo"), Stil = ButonStil.Birincil };
        bCsv.Click += (_, _) => Csv();
        bRe.Click += (_, _) => Yeniden();

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        top.Controls.AddRange(new Control[] { new Label { Text = Yerel.T("d.lbl.kind"), AutoSize = true, Anchor = AnchorStyles.Left }, cmbTur, bCsv, bRe, lbl });
        Controls.Add(lv); Controls.Add(top);
        Fill();
    }

    IEnumerable<Finding> Gorunen() =>
        cmbTur.SelectedIndex <= 0 ? all : all.Where(x => Yerel.Tur(x.Kind) == (string)cmbTur.SelectedItem!);

    void Fill()
    {
        lv.BeginUpdate(); lv.Items.Clear();
        foreach (var f in Gorunen().Take(5000))
        {
            var it = new ListViewItem(new[] { Yerel.Tur(f.Kind), f.Ns, f.Key, Short(f.En), Short(f.Tr), f.Detail }) { Tag = f };
            lv.Items.Add(it);
        }
        lv.EndUpdate();
        lbl.Text = Yerel.T("d.rows", Gorunen().Count()) + (Gorunen().Count() > 5000 ? Yerel.T("d.first5000") : "") + $"  |  {Audit.Ozet(all)}";
    }

    static string Short(string s) { s = s.Replace("\n", "\\n"); return s.Length > 120 ? s[..120] + "…" : s; }

    void Csv()
    {
        using var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "audit-report.csv" };
        if (d.ShowDialog() != DialogResult.OK) return;
        Audit.CsvYaz(all, d.FileName);
        MessageBox.Show(Yerel.T("d.msg.csv", all.Count, d.FileName));
    }

    void Yeniden()
    {
        var sel = lv.SelectedItems.Cast<ListViewItem>().Select(i => (Finding)i.Tag!).ToList();
        if (sel.Count == 0) { MessageBox.Show(Yerel.T("d.msg.select")); return; }
        if (MessageBox.Show(Yerel.T("d.msg.redoask", sel.Count),
                Yerel.T("d.btn.redo"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        int n = 0;
        KatalogYonetim.AutoBackup(cat);
        foreach (var g in sel.GroupBy(x => x.Ns))
            n += cat.RemoveKeys(g.Key, g.Select(x => (x.Key, x.En)).Distinct());
        Changed = true;
        MessageBox.Show(Yerel.T("d.msg.redone", n));
        Close();
    }
}
