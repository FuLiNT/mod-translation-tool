namespace ModTranslationTool;

/// <summary>Katalogdan gelen çevirileri İngilizcesiyle yan yana gösterir; Türkçe sütunu düzenlenip kataloğa kaydedilir.</summary>
sealed class OnizlemeForm : TemaForm
{
    readonly List<MatchResult> results;
    readonly Catalog cat;
    readonly string mc;
    readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false
    };
    readonly TextBox txtFilter = new() { Width = 260 };
    readonly Label lbl = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    // (ad alanı|sha1, anahtar) -> yeni değer, henüz kaydedilmemiş düzenlemeler
    readonly Dictionary<(MatchResult r, string key), string> pending = new();
    public bool Changed { get; private set; }
    const int Limit = 3000;

    public OnizlemeForm(List<MatchResult> res, Catalog catalog, string mcVersion)
    {
        results = res; cat = catalog; mc = mcVersion;
        Text = Yerel.T("o.title"); Width = 1100; Height = 640; StartPosition = FormStartPosition.CenterParent;

        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ns", HeaderText = Yerel.T("col.ns"), ReadOnly = true, FillWeight = 14 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "key", HeaderText = Yerel.T("col.key"), ReadOnly = true, FillWeight = 22 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "en", HeaderText = Yerel.T("col.english"), ReadOnly = true, FillWeight = 32 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "tr", HeaderText = Yerel.T("o.col.target", Dil.Info?.YerelAd ?? Dil.Code), FillWeight = 32 });

        var bSave = new ModernButton { Text = Yerel.T("o.btn.save"), Stil = ButonStil.Birincil };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        top.Controls.AddRange(new Control[] { new Label { Text = Yerel.T("o.lbl.filter"), AutoSize = true, Anchor = AnchorStyles.Left }, txtFilter, bSave, lbl });
        Controls.Add(grid); Controls.Add(top);

        txtFilter.TextChanged += (_, _) => Fill();
        bSave.Click += (_, _) => Kaydet();
        grid.CellEndEdit += (_, e) =>
        {
            if (e.RowIndex < 0 || grid.Rows[e.RowIndex].Tag is not (MatchResult r, string key)) return;
            var v = (string?)grid.Rows[e.RowIndex].Cells["tr"].Value ?? "";
            if (v != r.Tr[key]) pending[(r, key)] = v; else pending.Remove((r, key));
            lbl.Text = Yerel.T("o.pending", pending.Count);
        };
        Fill();
    }

    void Fill()
    {
        var q = txtFilter.Text.Trim();
        grid.Rows.Clear();
        int shown = 0, total = 0;
        foreach (var r in results.Where(x => x.Tr.Count > 0).OrderBy(x => x.Src.Ns, StringComparer.Ordinal))
            foreach (var (k, tr) in r.Tr)
            {
                var en = r.Src.En!.Values[k];
                var cur = pending.TryGetValue((r, k), out var p) ? p : tr;
                if (q.Length > 0 && !(r.Src.Ns.Contains(q, StringComparison.OrdinalIgnoreCase) || k.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                      en.Contains(q, StringComparison.OrdinalIgnoreCase) || cur.Contains(q, StringComparison.OrdinalIgnoreCase))) continue;
                total++;
                if (shown >= Limit) continue;
                int i = grid.Rows.Add(r.Src.Ns, k, en.Replace("\n", "\\n"), cur);
                grid.Rows[i].Tag = (r, k);
                shown++;
            }
        lbl.Text = Yerel.T("o.showing", shown) + (total > Limit ? Yerel.T("o.toomany", total) : "") +
                   (pending.Count > 0 ? " | " + Yerel.T("o.pending", pending.Count).Trim() : "");
    }

    void Kaydet()
    {
        if (pending.Count == 0) { MessageBox.Show(Yerel.T("o.msg.nothing")); return; }
        int acc = 0, rej = 0; var notes = new List<string>();
        KatalogYonetim.AutoBackup(cat);
        foreach (var g in pending.GroupBy(x => x.Key.r))
        {
            var (a, rj, n) = cat.Update(g.Key, g.ToDictionary(x => x.Key.key, x => x.Value), mc);
            acc += a; rej += rj; notes.AddRange(n);
        }
        if (acc > 0) Changed = true;
        pending.Clear();
        MessageBox.Show(Yerel.T("o.msg.saved", acc, rej) +
                        (notes.Count > 0 ? "\n\n" + string.Join("\n", notes.Take(8)) : ""));
        Fill();
    }
}
