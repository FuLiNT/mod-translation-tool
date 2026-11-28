namespace ModTranslationTool;

/// <summary>Eksik satırları parça parça panoya kopyalar (sohbette çevirmek için), cevabı yapıştırınca kataloğa işler.</summary>
sealed class CeviriForm : TemaForm
{
    readonly List<MatchResult> results;
    readonly Catalog cat;
    readonly string mc, glossary, uslup;
    List<EksikSatir> remaining = new();
    List<EksikSatir> current = new();
    readonly NumericUpDown numSize = new() { Minimum = 10, Maximum = 400, Value = 60, Width = 70 };
    readonly Label lblInfo = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    readonly TextBox txtReply = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false };
    readonly TextBox txtLog = new() { Dock = DockStyle.Bottom, Height = 90, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    public bool Changed { get; private set; }

    public CeviriForm(List<MatchResult> res, Catalog catalog, string mcVersion, string glossaryPath, string? uslupNotu = null)
    {
        results = res; cat = catalog; mc = mcVersion; glossary = glossaryPath; uslup = uslupNotu ?? "";
        Text = Yerel.T("c.title"); Width = 900; Height = 640; StartPosition = FormStartPosition.CenterParent;

        var bCopy = new ModernButton { Text = Yerel.T("c.btn.copy"), Stil = ButonStil.Birincil };
        var bImp = new ModernButton { Text = Yerel.T("c.btn.import"), Stil = ButonStil.Birincil };
        var bSug = new ModernButton { Text = Yerel.T("c.btn.common"), AutoSize = true };
        bSug.Click += (_, _) => Oneriler();
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        top.Controls.AddRange(new Control[] { new Label { Text = Yerel.T("c.lbl.size"), AutoSize = true, Anchor = AnchorStyles.Left }, numSize, bCopy, bImp, bSug, lblInfo });
        var hint = new Label
        {
            Dock = DockStyle.Top, Height = 38, Padding = new Padding(8, 4, 8, 0),
            Text = Yerel.T("c.hint")
        };
        Controls.Add(txtReply); Controls.Add(txtLog); Controls.Add(hint); Controls.Add(top);
        bCopy.Click += (_, _) => Kopyala();
        bImp.Click += (_, _) => IceAktar();
        Yenile();
    }

    void Yenile()
    {
        remaining = Islem.EksikListe(results);
        lblInfo.Text = Yerel.T("c.remaining", remaining.Count);
    }

    void Log(string s) => txtLog.AppendText(s + Environment.NewLine);

    void Oneriler()
    {
        var list = Islem.OrtakOneriler(results, cat);
        if (list.Count == 0) { MessageBox.Show(Yerel.T("c.msg.nocommon")); return; }
        var ornek = string.Join("\n", list.Take(5).Select(x => $"  {x.en}  →  {x.tr}"));
        if (MessageBox.Show(Yerel.T("c.msg.commonask", list.Count, ornek),
                Yerel.T("c.title.common"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        KatalogYonetim.AutoBackup(cat);
        int acc = 0, rej = 0;
        foreach (var g in list.GroupBy(x => x.r))
        {
            var d = new LangData(g.Key.Src.En!.Format);
            foreach (var x in g) d.Set(x.key, x.tr);
            var (a, rj, _) = cat.Import(g.Key, d, mc);
            acc += a; rej += rj;
        }
        Changed = Changed || acc > 0;
        Log(Yerel.T("c.log.common", acc, rej));
        Yenile();
    }

    void Kopyala()
    {
        if (remaining.Count == 0) { MessageBox.Show(Yerel.T("c.msg.nomissing")); return; }
        current = remaining.Take((int)numSize.Value).ToList();
        Clipboard.SetText(CeviriParca.Prompt(current, glossary, uslup));
        Log(Yerel.T("c.log.copied", current.Count, remaining.Count - current.Count));
    }

    void IceAktar()
    {
        if (current.Count == 0) { MessageBox.Show(Yerel.T("c.msg.copyfirst")); return; }
        var (map, parsed, unknown) = CeviriParca.ParseReply(txtReply.Text, current);
        if (parsed == 0) { MessageBox.Show(Yerel.T("c.msg.noparse")); return; }
        int acc = 0, rej = 0; var notes = new List<string>();
        KatalogYonetim.AutoBackup(cat);
        foreach (var (r, tr) in map)
        {
            var (a, rj, n) = cat.Import(r, tr, mc);
            acc += a; rej += rj; notes.AddRange(n);
        }
        Changed = Changed || acc > 0;
        Log(Yerel.T("c.log.read", parsed, acc, rej) + (unknown > 0 ? Yerel.T("c.log.unknown", unknown) : ""));
        foreach (var n in notes.Take(10)) Log(n);
        if (rej > 0) Log(Yerel.T("c.log.rejnote"));
        txtReply.Clear(); current = new();
        Yenile();
    }
}
