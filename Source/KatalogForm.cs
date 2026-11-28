namespace ModTranslationTool;

/// <summary>Katalogdaki kayıtları listeler; yedekleme, geri yükleme, temizlik ve CSV işlemleri sunar.</summary>
sealed class KatalogForm : TemaForm
{
    readonly Catalog cat;
    readonly HashSet<string> used;
    List<CatalogEntry> entries = new();
    readonly List<CatalogEntry>? demo;
    readonly TemaListView lv = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true };
    readonly Label lbl = new() { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft };
    public bool Changed { get; private set; }

    /// <param name="usedKeys">Geçerli taramada kullanılan "ad alanı|sha1" değerleri (yoksa boş)</param>
    public KatalogForm(Catalog catalog, HashSet<string> usedKeys, List<CatalogEntry>? demo = null)
    {
        cat = catalog; used = usedKeys; this.demo = demo;
        Text = Yerel.T("k.title"); Width = 1100; Height = 600; StartPosition = FormStartPosition.CenterParent;

        foreach (var (h, w) in new[] { (Yerel.T("col.ns"), 130), (Yerel.T("k.col.mod"), 260), (Yerel.T("k.col.version"), 90), ("MC", 70), ("Sha1", 80), (Yerel.T("col.key"), 85), (Yerel.T("k.col.translated"), 90), (Yerel.T("k.col.date"), 110) })
            lv.Columns.Add(h, w);

        var buttons = new (string, Action)[]
        {
            (Yerel.T("k.btn.backup"), Yedekle), (Yerel.T("k.btn.restore"), GeriYukle), (Yerel.T("k.btn.csv"), Csv),
            (Yerel.T("k.btn.inconsistent"), () => { using var f = new TutarsizlikForm(cat, Path.Combine(cat.Root, "sozluk-onerileri.md")); f.ShowDialog(this); }),
            (Yerel.T("k.btn.selunused"), KullanilmayanlariSec), (Yerel.T("k.btn.delete"), Sil), (Yerel.T("k.btn.prune"), Temizle)
        };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        foreach (var (t, act) in buttons)
        {
            var b = new ModernButton { Text = t, AutoSize = true };
            b.Click += (_, _) => act();
            top.Controls.Add(b);
        }
        Controls.Add(lv); Controls.Add(lbl); Controls.Add(top);
        Yukle();
    }

    void Yukle()
    {
        entries = demo ?? KatalogYonetim.Entries(cat);
        lv.BeginUpdate(); lv.Items.Clear();
        foreach (var e in entries)
            lv.Items.Add(new ListViewItem(new[]
            {
                e.Ns, e.Jar.Length > 0 ? e.Jar : e.ModId, e.Version, e.Mc, e.Sha1[..Math.Min(8, e.Sha1.Length)],
                e.Keys.ToString(), e.Translated.ToString(), e.Date
            }) { Tag = e });
        lv.EndUpdate();
        lbl.Text = "  " + (entries.Count == 0 ? Yerel.T("k.empty") : KatalogYonetim.Ozet(entries));
    }

    List<CatalogEntry> Secili() => lv.SelectedItems.Cast<ListViewItem>().Select(i => (CatalogEntry)i.Tag!).ToList();

    void Yedekle()
    {
        using var d = new SaveFileDialog { Filter = "Zip (*.zip)|*.zip", FileName = $"catalog-backup-{DateTime.Now:yyyyMMdd}.zip" };
        if (d.ShowDialog() != DialogResult.OK) return;
        int n = KatalogYonetim.Backup(cat, d.FileName);
        MessageBox.Show(Yerel.T("k.msg.backedup", n, d.FileName));
    }

    void GeriYukle()
    {
        var autoDir = KatalogYonetim.AutoBackupDir(cat);
        using var d = new OpenFileDialog { Filter = "Zip (*.zip)|*.zip", InitialDirectory = Directory.Exists(autoDir) ? autoDir : "" };
        if (d.ShowDialog() != DialogResult.OK) return;
        KatalogYonetim.AutoBackup(cat);
        var r = MessageBox.Show(Yerel.T("k.msg.restoreask"),
            Yerel.T("k.btn.restore"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return;
        try
        {
            var (a, s) = KatalogYonetim.Restore(cat, d.FileName, r == DialogResult.Yes);
            Changed = true; Yukle();
            MessageBox.Show(Yerel.T("k.msg.restored", a, s));
        }
        catch (Exception ex) { MessageBox.Show(Yerel.T("m.msg.error", ex.Message)); }
    }

    void Csv()
    {
        using var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "catalog-list.csv" };
        if (d.ShowDialog() != DialogResult.OK) return;
        KatalogYonetim.Csv(entries, d.FileName);
        MessageBox.Show(Yerel.T("k.msg.csv", entries.Count, d.FileName));
    }

    void KullanilmayanlariSec()
    {
        if (used.Count == 0) { MessageBox.Show(Yerel.T("k.msg.scanfirst")); return; }
        int n = 0;
        foreach (ListViewItem it in lv.Items)
        {
            var e = (CatalogEntry)it.Tag!;
            it.Selected = !used.Contains(e.Ns + "|" + e.Sha1);
            if (it.Selected) n++;
        }
        lv.Focus();
        lbl.Text = Yerel.T("k.msg.unused", n);
    }

    void Sil()
    {
        var sel = Secili();
        if (sel.Count == 0) { MessageBox.Show(Yerel.T("k.msg.selectfirst")); return; }
        if (MessageBox.Show(Yerel.T("k.msg.deleteask", sel.Count),
                Yerel.T("k.btn.delete"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        KatalogYonetim.AutoBackup(cat);
        int n = KatalogYonetim.Delete(cat, sel);
        Changed = true; Yukle();
        MessageBox.Show(Yerel.T("k.msg.deleted", n));
    }

    void Temizle()
    {
        var fazla = entries.GroupBy(e => e.Ns).Sum(g => Math.Max(0, g.Count() - 1));
        if (fazla == 0) { MessageBox.Show(Yerel.T("k.msg.nothingprune")); return; }
        if (MessageBox.Show(Yerel.T("k.msg.pruneask", fazla),
                Yerel.T("k.btn.prune"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        KatalogYonetim.AutoBackup(cat);
        int n = KatalogYonetim.Prune(cat, 1);
        Changed = true; Yukle();
        MessageBox.Show(Yerel.T("k.msg.deleted", n));
    }
}
