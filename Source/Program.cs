using System.Runtime.InteropServices;
using System.Text;

namespace ModTranslationTool;

static class Program
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length >= 2 && (args[0] == "--ekran-goruntusu" || args[0] == "--screenshots"))
        {
            ApplicationConfiguration.Initialize();
            return EkranGoruntusu.Calistir(args[1]);
        }
        if (args.Length >= 2 && args[0] == "--simge-uret")
        {
            File.WriteAllBytes(args[1], Simge.IcoBaytlari());
            return 0;
        }
        if (args.Length > 0 && (args[0] is "--help" or "-h" or "-?" or "help" or "--version" or "version"))
        {
            AttachConsole(-1);
            Console.OutputEncoding = new UTF8Encoding(false);
            var ver = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            if (args[0].Contains("version")) { Console.WriteLine("Mod Translation Tool " + ver); return 0; }
            Yerel.Kod = Yerel.Baslangic(Ayar.Yukle().ArayuzDili);
            Console.WriteLine(Yerel.T("cli.help", ver));
            return 0;
        }
        if (args.Length > 0 && Cli.Verbs.Contains(args[0]))
        {
            AttachConsole(-1);
            Console.OutputEncoding = new UTF8Encoding(false);
            return Cli.Run(args);
        }
        ApplicationConfiguration.Initialize();
        Tema.OlcekAyarla(Ayar.Yukle().YaziYuzde);   // ölçek, formlar kurulmadan önce uygulanır
        Application.Run(new MainForm());
        return 0;
    }
}

/// <summary>Test/otomasyon için komut satırı: tara | paketle | eksik | ice</summary>
static class Cli
{
    public static readonly HashSet<string> Verbs = new(CliAlias.Verbs) { "languages",  "tara", "paketle", "eksik", "ice", "ornekler", "optest", "denetle", "kat-liste", "kat-yedek", "kat-geri", "gorev", "parca", "yanit", "duzenle", "kaldir", "rapor", "oneri", "tutarsiz", "kur", "cift", "duzenle-toplu", "ceviri-sil", "otomatik", "diller", "paylasim-disa-aktar", "paylasim-ice-aktar", "lisans-guncelle" };

    static string ParcaImza(List<EksikSatir> ch) =>
        Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(
            string.Join("\n", ch.Select(e => e.R.Src.Ns + "|" + e.R.Src.Sha1 + "|" + e.Key + "|" + e.En))))).ToLowerInvariant();

    /// <summary>parca/yanit için kapsam: eksiği en fazla <paramref name="maxNs"/> olan ve/veya adı verilen ad alanları.</summary>
    static List<MatchResult> Filtre(List<MatchResult> res, int maxNs, string[]? only) =>
        res.Where(r => r.Missing.Count <= maxNs && (only == null || only.Contains(r.Src.Ns, StringComparer.OrdinalIgnoreCase))).ToList();

    public static int Run(string[] args)
    {
        var a = CliAlias.Normalize(args);   // İngilizce komut/bayrak adları → dahili (Türkçe) adlar
        string mc = "1.20.1";
        int maxNs = int.MaxValue; string[]? onlyNs = null;
        var pos = new List<string>();
        string? dilArg = null, arayuzArg = null;
        string oMotor = "ollama", oModel = "", oUrl = "", oAnahtar = ""; int oParti = 40; int? oMax = null, oDeneme = null;
        string pLisans = "izinli", pMods = "", pMotor = ""; bool pKuru = false, pMakine = true;
        bool paylasim = a[0].StartsWith("paylasim-");
        foreach (var x in a.Skip(1))
            if (paylasim && x.StartsWith("--lisans=")) pLisans = x[9..].ToLowerInvariant();
            else if (paylasim && x.StartsWith("--mods=")) pMods = x[7..];
            else if (paylasim && x.StartsWith("--motor=")) pMotor = x[8..];
            else if (paylasim && x.StartsWith("--makine=")) pMakine = !x[9..].Equals("hayir", StringComparison.OrdinalIgnoreCase) && !x[9..].Equals("no", StringComparison.OrdinalIgnoreCase);
            else if (paylasim && x == "--deneme") pKuru = true;
            else if (x.StartsWith("--mc=")) mc = x[5..];
            else if (x.StartsWith("--dil=")) dilArg = x[6..];
            else if (x.StartsWith("--arayuz=")) arayuzArg = x[9..];
            else if (x == "--kalite-etiketi") Dil.KaliteEtiketi = true;
            else if (x.StartsWith("--max-ns=") && int.TryParse(x[9..], out var mx)) maxNs = mx;      // yalnızca eksiği ≤ N olan ad alanları
            else if (x.StartsWith("--ns=")) onlyNs = x[5..].Split(',', StringSplitOptions.RemoveEmptyEntries);   // yalnızca bu ad alanları
            else if (a[0] == "otomatik" && x.StartsWith("--motor=")) oMotor = x[8..];
            else if (a[0] == "otomatik" && x.StartsWith("--model=")) oModel = x[8..];
            else if (a[0] == "otomatik" && x.StartsWith("--url=")) oUrl = x[6..];
            else if (a[0] == "otomatik" && x.StartsWith("--anahtar=")) oAnahtar = x[10..];
            else if (a[0] == "otomatik" && x.StartsWith("--parti=") && int.TryParse(x[8..], out var op)) oParti = op;
            else if (a[0] == "otomatik" && x.StartsWith("--max=") && int.TryParse(x[6..], out var om)) oMax = om;
            else if (a[0] == "otomatik" && x.StartsWith("--deneme=") && int.TryParse(x[9..], out var od)) oDeneme = od;
            else pos.Add(x);
        // CLI ileti dili: --ui= (--arayuz=) > kayıtlı ayar > İngilizce; hedef dil: --dil= (doğrulanır)
        Yerel.Kod = arayuzArg != null && Yerel.Var(arayuzArg.ToLowerInvariant()) ? arayuzArg.ToLowerInvariant() : Yerel.Baslangic(Ayar.Yukle().ArayuzDili);
        if (dilArg != null)
        {
            var dg = Diller.Dogrula(dilArg);
            if (!dg.Gecerli) { Console.WriteLine(dg.Hata); return 1; }
            if (dg.Uyari != null) Console.WriteLine(dg.Uyari);
            Dil.Code = dg.Kod;
        }
        if (a[0] == "diller" || a[0] == "languages")   // desteklenen hedef diller: kod, kalite katmanı, depo klasörü, sözlük dosyası
        {
            foreach (var d in Diller.Tum)
                Console.WriteLine($"{d.Kod,-7} {Diller.KatmanAdi(d.Katman),-12} {d.EkranAdi,-44} {d.DepoKlasoru,-12} {d.SozlukDosyasi}{(d.Rtl ? "  RTL" : "")}{(d.Cjk ? "  CJK" : "")}");
            Console.WriteLine(Yerel.T("cli.langcount", Diller.Tum.Count));
            return 0;
        }
        if (a[0].StartsWith("kat-") && pos.Count >= 1)
        {
            var kc = new Catalog(pos[0]);
            switch (a[0])
            {
                case "kat-liste":
                    var es = KatalogYonetim.Entries(kc);
                    foreach (var e in es) Console.WriteLine($"{e.Ns,-24} {e.Sha1[..8]} {e.Mc,-8} {e.Translated}/{e.Keys}  {e.Jar}");
                    Console.WriteLine(KatalogYonetim.Ozet(es));
                    if (pos.Count >= 2) { KatalogYonetim.Csv(es, pos[1]); Console.WriteLine($"CSV: {pos[1]}"); }
                    return 0;
                case "kat-yedek" when pos.Count >= 2:
                    Console.WriteLine(Yerel.T("cli.backedup", KatalogYonetim.Backup(kc, pos[1]))); return 0;
                case "kat-geri" when pos.Count >= 2:
                    var (ad, sk) = KatalogYonetim.Restore(kc, pos[1], a.Contains("--uzerine-yaz"));
                    Console.WriteLine(Yerel.T("cli.restored", ad, sk)); return 0;
            }
            Console.WriteLine(Yerel.T("cli.missingarg")); return 1;
        }
        if (a[0] == "paylasim-disa-aktar")   // paylasim-disa-aktar <katalog> <çıkış.zip> [--dil= --lisans=izinli|hepsi --ns=a,b --motor=AD --makine=evet|hayir]
        {
            if (pos.Count < 2) { Console.WriteLine(Yerel.T("pay.usage.export")); return 1; }
            if (pLisans != "izinli" && pLisans != "hepsi") { Console.WriteLine(Yerel.T("pay.badlicense")); return 1; }
            var dr = PaylasimKatalogu.DisaAktar(pos[0], pos[1], pLisans == "hepsi", onlyNs, pMotor, pMakine);
            foreach (var u in dr.Uyarilar) Console.WriteLine(u);
            Console.WriteLine(Yerel.T("pay.export.done", dr.AdAlani, dr.Satir, dr.AtlananAdAlani, dr.AynıMetin, dr.HataliSatir, (dr.ZipBoyut / 1024.0 / 1024.0).ToString("F2")));
            foreach (var g in dr.Atlananlar.GroupBy(x => (x.mod, x.lisans)).OrderBy(g => g.Key.mod, StringComparer.OrdinalIgnoreCase))
                Console.WriteLine(Yerel.T("pay.export.skipped", g.Key.mod, g.Key.lisans));
            return 0;
        }
        if (a[0] == "paylasim-ice-aktar")   // paylasim-ice-aktar <katalog> <girdi.zip|https://URL> --mods=<mods> [--dil= --deneme --mc=]
        {
            if (pos.Count < 2 || pMods.Length == 0) { Console.WriteLine(Yerel.T("pay.usage.import")); return 1; }
            try
            {
                var ir = PaylasimKatalogu.IceAktar(pos[0], pos[1], pMods, pKuru, dilArg == null, mc, Console.WriteLine);
                Console.WriteLine(Yerel.T(ir.Deneme ? "pay.import.dry" : "pay.import.done", ir.PaketSatir, ir.Eslesen, ir.Eklenen, ir.Reddedilen, ir.MetinDegismis, ir.Bulunmayan));
                foreach (var l in ir.Satirlar.Take(20)) Console.WriteLine("  " + l);
                return 0;
            }
            catch (PaylasimHata ex) { Console.WriteLine(Yerel.T("pay.import.fail", ex.Message)); return 2; }
        }
        if (a[0] == "lisans-guncelle")   // lisans-guncelle <mods> <katalog>: jar lisanslarını meta.json'a yazar
        {
            if (pos.Count < 2) { Console.WriteLine(Yerel.T("pay.usage.license")); return 1; }
            var lc = new Catalog(pos[1]);
            KatalogYonetim.AutoBackup(lc);
            var (lg, lj, ln) = PaylasimKatalogu.LisansGuncelle(pos[0], lc, Console.WriteLine);
            Console.WriteLine(Yerel.T("pay.license.done", lg, lj, ln));
            return 0;
        }
        if (a[0] == "kur" && pos.Count >= 2)  // kur <katalog> <örnek adı>: GUI'deki "Örneğe kur" ile aynı
        {
            var kinst = Prism.Instances().FirstOrDefault(i => i.Name.Equals(pos[1], StringComparison.OrdinalIgnoreCase));
            if (kinst == null) { Console.WriteLine(Yerel.T("cli.noinstance", pos[1])); return 1; }
            if (Prism.IsRunning(kinst.GameDir)) { Console.WriteLine(Yerel.T("cli.running")); return 1; }
            var kmc = kinst.Mc.Length > 0 ? kinst.Mc : mc;
            var kres = Islem.Tara(kinst.ModsDir, new Catalog(pos[0]), null);
            var kname = $"{Prism.PackPrefix}-{DateTime.Now:yyyyMMdd-HHmm}.zip";
            var krp = Path.Combine(kinst.GameDir, "resourcepacks"); Directory.CreateDirectory(krp);
            Prism.RemovePacks(kinst.GameDir, false);
            var kn = Islem.Paketle(kres, Path.Combine(krp, kname), kmc);
            Console.WriteLine(Yerel.T("cli.installed", Path.Combine(krp, kname), kn, Prism.EnableTurkish(kinst.GameDir, kname, true, PackFormats.LegacyPackNames(kmc))));
            return 0;
        }
        if (a[0] == "otomatik")   // otomatik <mods> <katalog> --motor=ollama|openai --model=ADI [--url= --anahtar= --parti=40 --max=N --deneme=N]
        {
            if (pos.Count < 2 || oModel.Length == 0) { Console.WriteLine(Yerel.T("cli.usage.auto")); return 1; }
            CeviriMotoru motor;
            try { motor = Otomatik.MotorOlustur(oMotor, oModel, oUrl, oAnahtar.Length > 0 ? oAnahtar : Environment.GetEnvironmentVariable("CEVIRI_ANAHTAR")); }
            catch (ArgumentException ex) { Console.WriteLine(ex.Message); return 1; }
            using var cts = new CancellationTokenSource();
            ConsoleCancelEventHandler h = (_, e) => { e.Cancel = true; cts.Cancel(); Console.WriteLine(Yerel.T("cli.ctrlc")); };
            Console.CancelKeyPress += h;
            try
            {
                var rap = Otomatik.CalistirAsync(new OtomatikSecenek { ModsDir = pos[0], KatalogKok = pos[1], Mc = mc, Parti = oParti, Max = oMax, Deneme = oDeneme, OnlyNs = onlyNs },
                    motor, Console.WriteLine, null, cts.Token).GetAwaiter().GetResult();
                Console.WriteLine(Yerel.T("cli.autodone", rap.Kabul, rap.Toplam, rap.Atlanan.Count) + (rap.Oneri > 0 ? Yerel.T("cli.autodone.common", rap.Oneri) : ""));
                return rap.ExitKodu;
            }
            finally { Console.CancelKeyPress -= h; }
        }
        if (a[0] == "kaldir" && pos.Count >= 1) { Console.WriteLine(Yerel.T("cli.removed", Prism.RemovePacks(pos[0], true), Prism.IsRunning(pos[0]))); return 0; }
        if (a[0] == "rapor" && pos.Count >= 2)   // rapor <katalog> <örnek adı>... (yalnızca adı verilen örnekler taranır)
        {
            var rc = new Catalog(pos[0]);
            var all = Prism.Instances();
            var rows = new List<HazirlikSatir>();
            foreach (var nm in pos.Skip(1))
            {
                var inst = all.FirstOrDefault(i => i.Name.Equals(nm, StringComparison.OrdinalIgnoreCase));
                if (inst == null) { Console.WriteLine(Yerel.T("cli.noinstance", nm)); continue; }
                var h = Hazirlik.Hesapla(inst, rc); rows.Add(h);
                Console.WriteLine(Yerel.T("cli.report.line", h.Ornek, h.Mc, h.Yukleyici, h.AdAlani, h.Hazir, h.Kismi, h.Yeni, h.EksikSatir, h.Yuzde));
            }
            return 0;
        }
        if (a[0] == "ornekler") { foreach (var i in Prism.Instances()) Console.WriteLine($"{i} | {i.GameDir}"); return 0; }
        if (a[0] == "optest" && pos.Count >= 1) { Console.WriteLine(Prism.EnableTurkish(pos[0], "Mod-Translation-tr_tr.zip", true)); return 0; }
        // tara <mods> <katalog> | paketle <mods> <katalog> <çıkış> | eksik <mods> <katalog> <dizin> | ice <mods> <katalog> <dizin>
        if (pos.Count < 2) { Console.WriteLine(Yerel.T("cli.usage.generic")); return 1; }
        var cat = new Catalog(pos[1]);
        var res = Islem.Tara(pos[0], cat, Console.WriteLine);
        switch (a[0])
        {
            case "tara":
                foreach (var r in res.OrderBy(x => x.Status).ThenBy(x => x.Src.Ns))
                    Console.WriteLine($"{Yerel.Durum(r.Status),-14} {r.Src.Ns,-28} missing={r.Missing.Count,-5} ready={r.Tr.Count,-5} total={r.Total}  +{r.Added} ~{r.Changed} -{r.Removed}  [{r.Src.JarName}]");
                Console.WriteLine(Islem.Ozet(res));
                break;
            case "denetle":
                var fnd = Audit.Run(res, Dil.GlossaryPath(pos[1]));
                Console.WriteLine(Audit.Ozet(fnd));
                foreach (var x in fnd.Take(15)) Console.WriteLine($"[{Yerel.Tur(x.Kind)}] {x.Ns}:{x.Key}\n   EN: {x.En}\n   {Dil.Code.ToUpperInvariant()}: {x.Tr}");
                if (pos.Count >= 3) { Audit.CsvYaz(fnd, pos[2]); Console.WriteLine($"CSV: {pos[2]}"); }
                break;
            case "duzenle" when pos.Count >= 5:   // duzenle <mods> <katalog> <adalani> <anahtar> <değer>
                var tgt = res.First(x => x.Src.Ns == pos[2]);
                var (ea, er, en2) = cat.Update(tgt, new Dictionary<string, string> { [pos[3]] = pos[4] }, mc);
                Console.WriteLine(Yerel.T("cli.edit", ea, er)); foreach (var line in en2) Console.WriteLine(line);
                break;
            case "oneri":
                var onr = Islem.OrtakOneriler(res, cat);
                Console.WriteLine(Yerel.T("cli.suggestions", onr.Count));
                foreach (var o in onr.Take(8)) Console.WriteLine($"  [{o.r.Src.Ns}] {o.en}  ->  {o.tr}");
                if (a.Contains("--uygula"))
                {
                    int ua = 0;
                    foreach (var g in onr.GroupBy(x => x.r))
                    {
                        var dd = new LangData(g.Key.Src.En!.Format); foreach (var x in g) dd.Set(x.key, x.tr);
                        ua += cat.Import(g.Key, dd, mc).accepted;
                    }
                    Console.WriteLine(Yerel.T("cli.applied", ua));
                }
                break;
            case "tutarsiz":
                var tl = Tutarsizlik.Bul(cat);
                Console.WriteLine(Yerel.T("cli.inconsistent", tl.Count));
                foreach (var x in tl.Take(8)) Console.WriteLine($"  {x.En}: " + string.Join(" | ", x.Ceviriler.Select(c => $"{c.tr} ({c.count})")));
                if (pos.Count >= 3) Console.WriteLine(Yerel.T("cli.glossarysuggest", Tutarsizlik.SozlukOnerisiYaz(cat, pos[2], 1), pos[2]));
                break;
            case "gorev" when pos.Count >= 3:
                var (gf, gs) = Islem.GorevCiktisi(res, pos[2]);
                Console.WriteLine(Yerel.T("cli.quests", gf, gs, pos[2]));
                break;
            case "parca" when pos.Count >= 4:
                var ch = Islem.EksikListe(Filtre(res, maxNs, onlyNs)).Take(int.Parse(pos[2])).ToList();
                File.WriteAllText(pos[3], CeviriParca.Prompt(ch, Dil.GlossaryPath(pos[1]), Dil.StyleNote(pos[1])), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(pos[1], ".son-parca"), ParcaImza(ch), new UTF8Encoding(false));   // yanit bu imzayı doğrular
                Console.WriteLine(Yerel.T("cli.chunk", ch.Count, pos[3]));
                break;
            case "yanit" when pos.Count >= 4:
                var ch2 = Islem.EksikListe(Filtre(res, maxNs, onlyNs)).Take(int.Parse(pos[2])).ToList();
                // Kayma koruması: cevap, en son yazılan parçanın satırlarına karşılık gelmeli; her parça yalnızca bir kez kullanılabilir.
                var sig = Path.Combine(pos[1], ".son-parca");
                var beklenen = File.Exists(sig) ? File.ReadAllText(sig, Encoding.UTF8) : "";
                if (beklenen != ParcaImza(ch2))
                {
                    Console.WriteLine(Yerel.T(beklenen.StartsWith("KULLANILDI") ? "cli.reply.used" : "cli.reply.mismatch"));
                    return 2;
                }
                // Eski cevap koruması: cevap dosyası son `parca`'dan SONRA yazılmış olmalı (yeni parçaya eski cevabı uygulamak çevirileri yanlış satırlara yazar).
                if (File.GetLastWriteTimeUtc(pos[3]) < File.GetLastWriteTimeUtc(sig))
                {
                    Console.WriteLine(Yerel.T("cli.reply.stale"));
                    return 2;
                }
                var (map, parsed, unk) = CeviriParca.ParseReply(File.ReadAllText(pos[3], Encoding.UTF8), ch2);
                int ac = 0, rj = 0;
                foreach (var (r, tr) in map) { var (a1, r1, _) = cat.Import(r, tr, mc); ac += a1; rj += r1; }
                File.WriteAllText(sig, "KULLANILDI " + beklenen, new UTF8Encoding(false));
                Console.WriteLine(Yerel.T("cli.reply.done", parsed, ac, rj, unk));
                break;
            case "cift" when pos.Count >= 4:   // cift <mods> <katalog> <adalani> <çıktı.tsv>: ad alanının çevrilmiş satırlarını anahtar<TAB>İngilizce<TAB>Türkçe olarak yazar (inceleme için)
                var cw = new StringBuilder();
                foreach (var cr in res.Where(x => x.Src.Ns.Equals(pos[2], StringComparison.OrdinalIgnoreCase)))
                    foreach (var key in cr.Src.En!.Keys.Where(k2 => cr.Tr.ContainsKey(k2)))
                        cw.Append(key).Append('\t').Append(cr.Src.En.Values[key].Replace("\n", "\\n")).Append('\t').Append(cr.Tr[key].Replace("\n", "\\n")).Append('\n');
                File.WriteAllText(pos[3], cw.ToString(), new UTF8Encoding(false));
                Console.WriteLine(Yerel.T("cli.rows", cw.ToString().Count(c => c == '\n'), pos[3]));
                break;
            case "ceviri-sil" when pos.Count >= 3:   // ceviri-sil <mods> <katalog> <girdi.tsv>: satır başına  adalani<TAB>anahtar ; çeviriyi katalogdan siler (satır tekrar "eksik" olur)
                KatalogYonetim.AutoBackup(cat);
                int silinen = 0;
                foreach (var grp in File.ReadAllLines(pos[2], Encoding.UTF8).Select(l => l.Split('\t')).Where(p => p.Length >= 2).GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase))
                {
                    var items = new List<(string key, string en)>();
                    foreach (var src in res.Where(x => x.Src.Ns.Equals(grp.Key, StringComparison.OrdinalIgnoreCase)))
                        foreach (var p in grp.Where(p => src.Src.En!.Values.ContainsKey(p[1])))
                            items.Add((p[1], src.Src.En!.Values[p[1]]));
                    silinen += cat.RemoveKeys(grp.Key, items.Distinct());
                }
                Console.WriteLine(Yerel.T("cli.deleted", silinen));
                break;
            case "duzenle-toplu" when pos.Count >= 3:   // duzenle-toplu <mods> <katalog> <girdi.tsv>: satır başına  adalani<TAB>anahtar<TAB>yeni çeviri
                KatalogYonetim.AutoBackup(cat);
                int ta = 0, tr2 = 0;
                foreach (var grp in File.ReadAllLines(pos[2], Encoding.UTF8).Select(l => l.Split('\t')).Where(p => p.Length >= 3).GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase))
                    foreach (var src in res.Where(x => x.Src.Ns.Equals(grp.Key, StringComparison.OrdinalIgnoreCase)))
                    {
                        var edits = grp.Where(p => src.Src.En!.Values.ContainsKey(p[1])).GroupBy(p => p[1]).ToDictionary(g => g.Key, g => g.Last()[2].Replace("\\n", src.Src.En!.Values[g.Key].Contains('\n') ? "\n" : "\\n"));
                        if (edits.Count == 0) continue;
                        var (ea2, er2, _) = cat.Update(src, edits, mc); ta += ea2; tr2 += er2;
                    }
                Console.WriteLine(Yerel.T("cli.bulkedit", ta, tr2));
                break;
            case "paketle" when pos.Count >= 3:
                Console.WriteLine(Yerel.T("cli.packed", Islem.Paketle(res, pos[2], mc), PackFormats.For(mc)));
                break;
            case "eksik" when pos.Count >= 3:
                var (n, k) = Islem.EksikleriDisaAktar(res, pos[2]);
                Console.WriteLine(Yerel.T("cli.exported", n, k));
                break;
            case "ice" when pos.Count >= 3:
                var rep = Islem.IceAktar(res, cat, pos[2], mc);
                Console.WriteLine(Yerel.T("cli.import", rep.Namespaces, rep.Accepted, rep.Rejected));
                if (rep.Lines.Count > 0)
                {
                    var f = Path.Combine(pos[1], "import-rapor.txt");
                    File.WriteAllLines(f, rep.Lines, new UTF8Encoding(false));
                    Console.WriteLine(Yerel.T("cli.rejectdetails", f));
                }
                break;
            default: Console.WriteLine(Yerel.T("cli.missingarg")); return 1;
        }
        return 0;
    }
}

/// <summary>
/// CLI takma adları: İngilizce komut ve bayrak adları BİRİNCİLDİR; eski Türkçe adlar takma ad olarak çalışmaya devam eder.
/// Normalize, İngilizce adları dahili (Türkçe) adlara çevirir; böylece tek bir uygulama koluna iner.
/// </summary>
public static class CliAlias
{
    /// <summary>İngilizce komut → dahili ad.</summary>
    public static readonly IReadOnlyDictionary<string, string> VerbMap = new Dictionary<string, string>
    {
        ["scan"] = "tara", ["chunk"] = "parca", ["reply"] = "yanit", ["pairs"] = "cift", ["edit"] = "duzenle",
        ["edit-bulk"] = "duzenle-toplu", ["delete-translations"] = "ceviri-sil", ["audit"] = "denetle", ["pack"] = "paketle",
        ["suggest"] = "oneri", ["inconsistent"] = "tutarsiz", ["report"] = "rapor", ["install"] = "kur", ["uninstall"] = "kaldir",
        ["quests"] = "gorev", ["samples"] = "ornekler", ["missing"] = "eksik", ["import"] = "ice", ["auto"] = "otomatik",
        ["cat-list"] = "kat-liste", ["cat-backup"] = "kat-yedek", ["cat-restore"] = "kat-geri",
        ["share-export"] = "paylasim-disa-aktar", ["share-import"] = "paylasim-ice-aktar", ["license-update"] = "lisans-guncelle",
        ["languages"] = "diller"
    };

    /// <summary>Bayrak (değer öncesi, = hariç) İngilizce → dahili.</summary>
    public static readonly IReadOnlyDictionary<string, string> FlagMap = new Dictionary<string, string>
    {
        ["--lang"] = "--dil", ["--ui"] = "--arayuz", ["--ui-lang"] = "--arayuz", ["--dry-run"] = "--deneme", ["--batch"] = "--parti",
        ["--engine"] = "--motor", ["--api-key"] = "--anahtar", ["--apply"] = "--uygula", ["--license"] = "--lisans",
        ["--machine"] = "--makine", ["--overwrite"] = "--uzerine-yaz", ["--quality-label"] = "--kalite-etiketi"
    };

    /// <summary>Tüm komut adları (İngilizce + eski Türkçe).</summary>
    public static IEnumerable<string> Verbs => VerbMap.Keys.Concat(VerbMap.Values).Distinct();

    public static string[] Normalize(string[] a)
    {
        var r = new string[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            var x = a[i];
            if (i == 0) { r[i] = VerbMap.TryGetValue(x, out var v) ? v : x; continue; }
            if (x.StartsWith("--", StringComparison.Ordinal))
            {
                int eq = x.IndexOf('=');
                var name = eq < 0 ? x : x[..eq];
                var val = eq < 0 ? "" : x[eq..];
                if (FlagMap.TryGetValue(name, out var f))
                {
                    // değer eşleştirmeleri: --license=allowed|all ; --machine=yes|no
                    if (f == "--lisans") val = val.ToLowerInvariant() switch { "=allowed" => "=izinli", "=all" => "=hepsi", _ => val };
                    if (f == "--makine") val = val.ToLowerInvariant() switch { "=yes" => "=evet", "=no" => "=hayir", _ => val };
                    x = f + val;
                }
            }
            r[i] = x;
        }
        return r;
    }
}