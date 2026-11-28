using System.Text;

namespace ModTranslationTool;

/// <summary>Paylaşım kataloğu (yalnızca hash + çeviri): dışa aktar ve içe aktar sekmeleri.</summary>
sealed class PaylasimForm : TemaForm
{
    readonly string kat, mods, mc;
    readonly Panel pnlDisa = new() { Dock = DockStyle.Top, AutoSize = true }, pnlIce = new() { Dock = DockStyle.Top, AutoSize = true };
    readonly ModernButton tabDisa = new() { Text = Yerel.T("pay.tab.export"), AutoSize = true }, tabIce = new() { Text = Yerel.T("pay.tab.import"), AutoSize = true };
    readonly TextBox txtOut = new() { Width = 420 }, txtSrc = new() { Width = 420 };
    readonly TemaComboBox cmbLisans = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
    readonly TemaCheckBox chkDeneme = new() { Text = Yerel.T("pay.chk.dry"), AutoSize = true, Checked = true };
    readonly ModernButton btnDisa = new() { Text = Yerel.T("pay.btn.export"), Stil = ButonStil.Birincil, AutoSize = true };
    readonly ModernButton btnIce = new() { Text = Yerel.T("pay.btn.import"), Stil = ButonStil.Birincil, AutoSize = true };
    readonly TextBox rapor = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    public bool Changed { get; private set; }

    public PaylasimForm(string katalog, string modsKlasoru, string mc)
    {
        kat = katalog; mods = modsKlasoru; this.mc = mc;
        Text = Yerel.T("pay.title"); Width = 640; Height = 560; StartPosition = FormStartPosition.CenterParent;
        cmbLisans.Items.AddRange(new object[] { Yerel.T("pay.lic.allowed"), Yerel.T("pay.lic.all") }); cmbLisans.SelectedIndex = 0;
        txtOut.Text = Path.Combine(string.IsNullOrEmpty(kat) ? "" : kat, $"paylasim-{Dil.Code}.zip");

        var not = new Label { Text = Yerel.T("pay.note"), AutoSize = true, MaximumSize = new Size(590, 0), Padding = new Padding(12, 8, 12, 4), Dock = DockStyle.Top };
        var tabs = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 4, 12, 4) };
        tabs.Controls.AddRange(new Control[] { tabDisa, tabIce });

        var bOut = new ModernButton { Text = Yerel.T("pay.btn.browse"), AutoSize = true };
        var bSrc = new ModernButton { Text = Yerel.T("pay.btn.browse"), AutoSize = true };
        pnlDisa.Controls.Add(Duzen(new (string, Control[])[]
        {
            (Yerel.T("pay.lbl.out"), new Control[] { txtOut, bOut }), (Yerel.T("pay.lbl.license"), new Control[] { cmbLisans }), ("", new Control[] { btnDisa })
        }));
        pnlIce.Controls.Add(Duzen(new (string, Control[])[]
        {
            (Yerel.T("pay.lbl.src"), new Control[] { txtSrc, bSrc }), ("", new Control[] { chkDeneme }), ("", new Control[] { btnIce })
        }));

        Controls.Add(rapor); Controls.Add(pnlIce); Controls.Add(pnlDisa); Controls.Add(tabs); Controls.Add(not);
        Sekme(true);
        tabDisa.Click += (_, _) => Sekme(true); tabIce.Click += (_, _) => Sekme(false);
        bOut.Click += (_, _) =>
        {
            using var d = new SaveFileDialog { Filter = "Zip (*.zip)|*.zip", FileName = Path.GetFileName(txtOut.Text) };
            if (d.ShowDialog() == DialogResult.OK) txtOut.Text = d.FileName;
        };
        bSrc.Click += (_, _) =>
        {
            using var d = new OpenFileDialog { Filter = "Zip (*.zip)|*.zip" };
            if (d.ShowDialog() == DialogResult.OK) txtSrc.Text = d.FileName;
        };
        btnDisa.Click += async (_, _) => await DisaAsync();
        btnIce.Click += async (_, _) => await IceAsync();
    }

    static Control Duzen((string, Control[])[] satirlar)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(10) };
        foreach (var (ad, cs) in satirlar)
        {
            t.Controls.Add(new Label { Text = ad, AutoSize = true, Anchor = AnchorStyles.Left });
            var fl = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            fl.Controls.AddRange(cs); t.Controls.Add(fl);
        }
        return t;
    }

    void Sekme(bool disa)
    {
        pnlDisa.Visible = disa; pnlIce.Visible = !disa;
        tabDisa.Stil = disa ? ButonStil.Birincil : ButonStil.Ikincil; tabIce.Stil = disa ? ButonStil.Ikincil : ButonStil.Birincil;
        tabDisa.Invalidate(); tabIce.Invalidate();
    }

    void Calisiyor(bool b) { btnDisa.Enabled = btnIce.Enabled = !b; UseWaitCursor = b; }

    async Task DisaAsync()
    {
        var hedef = txtOut.Text.Trim();
        if (hedef.Length == 0) { MessageBox.Show(Yerel.T("pay.msg.chooseout")); return; }
        if (!Directory.Exists(kat)) { MessageBox.Show(Yerel.T("pay.msg.nofolders")); return; }
        bool hepsi = cmbLisans.SelectedIndex == 1;
        if (hepsi && MessageBox.Show(Yerel.T("pay.msg.confirmall"), Yerel.T("pay.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        rapor.Text = Yerel.T("pay.msg.working"); Calisiyor(true);
        try
        {
            var dr = await Task.Run(() => PaylasimKatalogu.DisaAktar(kat, hedef, hepsi));
            var sb = new StringBuilder();
            foreach (var u in dr.Uyarilar) sb.AppendLine(u);
            sb.AppendLine(Yerel.T("pay.export.done", dr.AdAlani, dr.Satir, dr.AtlananAdAlani, dr.AynıMetin, dr.HataliSatir, (dr.ZipBoyut / 1024.0 / 1024.0).ToString("F2")));
            foreach (var g in dr.Atlananlar.GroupBy(x => (x.mod, x.lisans)).OrderBy(g => g.Key.mod, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(Yerel.T("pay.export.skipped", g.Key.mod, g.Key.lisans));
            rapor.Text = sb.ToString();
        }
        catch (Exception ex) { rapor.Text = Yerel.T("m.msg.error", ex.Message); }
        finally { Calisiyor(false); }
    }

    async Task IceAsync()
    {
        var kaynak = txtSrc.Text.Trim();
        if (kaynak.Length == 0) { MessageBox.Show(Yerel.T("pay.msg.choosesrc")); return; }
        if (!Directory.Exists(kat) || !Directory.Exists(mods)) { MessageBox.Show(Yerel.T("pay.msg.nofolders")); return; }
        if (kaynak.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            MessageBox.Show(Yerel.T("pay.msg.confirmurl", kaynak), Yerel.T("pay.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        bool deneme = chkDeneme.Checked;
        rapor.Text = Yerel.T("pay.msg.working"); Calisiyor(true);
        try
        {
            var ir = await Task.Run(() => PaylasimKatalogu.IceAktar(kat, kaynak, mods, deneme, false, mc));
            var sb = new StringBuilder();
            sb.AppendLine(Yerel.T(ir.Deneme ? "pay.import.dry" : "pay.import.done", ir.PaketSatir, ir.Eslesen, ir.Eklenen, ir.Reddedilen, ir.MetinDegismis, ir.Bulunmayan));
            foreach (var l in ir.Satirlar.Take(100)) sb.AppendLine("  " + l);
            rapor.Text = sb.ToString();
            if (!ir.Deneme && ir.Eklenen > 0) Changed = true;
        }
        catch (PaylasimHata ex) { rapor.Text = Yerel.T("pay.import.fail", ex.Message); }
        catch (Exception ex) { rapor.Text = Yerel.T("m.msg.error", ex.Message); }
        finally { Calisiyor(false); }
    }
}
