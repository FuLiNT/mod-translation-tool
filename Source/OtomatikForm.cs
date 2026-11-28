using System.Security.Cryptography;
using System.Text;

namespace ModTranslationTool;

/// <summary>API anahtarını Windows DPAPI ile kullanıcıya özel şifreler (düz metin diske yazılmaz).</summary>
public static class AnahtarKasasi
{
    static readonly byte[] Tuz = Encoding.UTF8.GetBytes("TurkceCeviriAraci.otomatik");

    public static string Sifrele(string duz) =>
        duz.Length == 0 ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(duz), Tuz, DataProtectionScope.CurrentUser));

    public static string Coz(string sifreli)
    {
        if (sifreli.Length == 0) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(sifreli), Tuz, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return ""; }
    }
}

sealed class OtomatikForm : TemaForm
{
    readonly TemaComboBox cmbMotor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    readonly TextBox txtUrl = new() { Width = 300 }, txtModel = new() { Width = 300 }, txtAnahtar = new() { Width = 300, UseSystemPasswordChar = true };
    readonly NumericUpDown numParti = new() { Minimum = 1, Maximum = 500, Value = 40, Width = 80 };
    readonly TemaProgressBar bar = new() { Width = 420, Height = 20 };
    readonly Label lbl = new() { AutoSize = true, MaximumSize = new Size(440, 0), Text = "" };
    readonly ModernButton btnBasla = new() { Text = Yerel.T("a.btn.start"), Stil = ButonStil.Birincil }, btnIptal = new() { Text = Yerel.T("a.btn.cancel") };
    readonly Ayar ayar; readonly string mods, kat, mc;
    CancellationTokenSource? cts;

    public OtomatikForm(Ayar ayar, string mods, string kat, string mc)
    {
        this.ayar = ayar; this.mods = mods; this.kat = kat; this.mc = mc;
        Text = Yerel.T("a.title"); lbl.Text = Yerel.T("a.ready"); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        cmbMotor.Items.AddRange(new object[] { Yerel.T("a.engine.ollama"), Yerel.T("a.engine.openai") });
        cmbMotor.SelectedIndex = ayar.OtoMotor == "openai" ? 1 : 0;
        txtUrl.Text = ayar.OtoUrl; txtModel.Text = ayar.OtoModel; numParti.Value = Math.Clamp(ayar.OtoParti, 1, 500);
        txtAnahtar.Text = AnahtarKasasi.Coz(ayar.OtoAnahtarSifreli);

        var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(10) };
        void Satir(string ad, Control c) { t.Controls.Add(new Label { Text = ad, AutoSize = true, Anchor = AnchorStyles.Left }); t.Controls.Add(c); }
        Satir(Yerel.T("a.lbl.engine"), cmbMotor); Satir(Yerel.T("a.lbl.url"), txtUrl); Satir(Yerel.T("a.lbl.model"), txtModel);
        Satir(Yerel.T("a.lbl.key"), txtAnahtar); Satir(Yerel.T("a.lbl.batch"), numParti);
        Satir(Yerel.T("a.lbl.target"), new Label { Text = Dil.Info?.EkranAdi ?? Dil.Code, AutoSize = true, Anchor = AnchorStyles.Left });
        t.Controls.Add(bar); t.SetColumnSpan(bar, 2);
        t.Controls.Add(lbl); t.SetColumnSpan(lbl, 2);
        var fl = new FlowLayoutPanel { AutoSize = true }; fl.Controls.AddRange(new Control[] { btnBasla, btnIptal });
        t.Controls.Add(fl); t.SetColumnSpan(fl, 2);
        Controls.Add(t);

        cmbMotor.SelectedIndexChanged += (_, _) => txtAnahtar.Enabled = cmbMotor.SelectedIndex == 1;
        txtAnahtar.Enabled = cmbMotor.SelectedIndex == 1;
        btnIptal.Click += (_, _) => { if (cts != null) { cts.Cancel(); lbl.Text = Yerel.T("a.cancelling"); } else Close(); };
        btnBasla.Click += async (_, _) => await BaslaAsync();
        FormClosing += (s, e) => { if (cts != null) { e.Cancel = true; cts.Cancel(); lbl.Text = Yerel.T("a.cancelling"); } else Kaydet(); };
    }

    internal void Demo() { bar.Maximum = 100; bar.Value = 42; lbl.Text = Yerel.T("a.demo"); txtModel.Text = "qwen2.5:14b"; }

    void Kaydet()
    {
        ayar.OtoMotor = cmbMotor.SelectedIndex == 1 ? "openai" : "ollama";
        ayar.OtoUrl = txtUrl.Text.Trim(); ayar.OtoModel = txtModel.Text.Trim(); ayar.OtoParti = (int)numParti.Value;
        ayar.OtoAnahtarSifreli = cmbMotor.SelectedIndex == 1 ? AnahtarKasasi.Sifrele(txtAnahtar.Text) : ayar.OtoAnahtarSifreli;
    }

    async Task BaslaAsync()
    {
        if (txtModel.Text.Trim().Length == 0) { lbl.Text = Yerel.T("a.msg.modelneeded"); return; }
        Kaydet();
        CeviriMotoru motor;
        try { motor = Otomatik.MotorOlustur(ayar.OtoMotor, ayar.OtoModel, ayar.OtoUrl, txtAnahtar.Text); }
        catch (ArgumentException ex) { lbl.Text = ex.Message; return; }
        cts = new CancellationTokenSource();
        btnBasla.Enabled = false; bar.Value = 0;
        IProgress<Ilerleme> ilr = new Progress<Ilerleme>(p => { bar.Maximum = Math.Max(1, p.Toplam); bar.Value = Math.Min(p.Biten, bar.Maximum); });
        string son = "";
        void Log(string s) { son = s; BeginInvoke(() => lbl.Text = s); }
        var o = new OtomatikSecenek { ModsDir = mods, KatalogKok = kat, Mc = mc, Parti = ayar.OtoParti };
        OtomatikRapor r;
        try { r = await Task.Run(() => Otomatik.CalistirAsync(o, motor, Log, ilr.Report, cts.Token)); }
        catch (Exception ex) { r = new OtomatikRapor { Hata = ex.Message }; }
        cts = null; btnBasla.Enabled = true;
        lbl.Text = r.Hata != null ? Yerel.T("m.msg.error", r.Hata) : r.Iptal ? Yerel.T("a.msg.cancelled", r.Kabul, r.Toplam) : Yerel.T("a.msg.done", r.Kabul, r.Toplam, r.Atlanan.Count);
    }
}
