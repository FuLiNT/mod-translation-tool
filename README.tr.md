# Mod Translation Tool

*English: [README.md](README.md)*

Minecraft mod paketlerinin (Prism Launcher örnekleri) dil dosyalarını **İngilizce**'den **82 hedef dilden** birine yapay zekâ yardımıyla çeviren, her çeviriyi yeniden kullanılabilir bir **katalogda** biriktiren ve sonucu kaynak paketi olarak kuran bir Windows aracıdır. Arayüz varsayılan olarak İngilizcedir (Türkçe seçilebilir; Windows dili izlenmez, seçiminiz hatırlanır). Sürüm 1.0.0.

> **Makine çevirisi uyarısı.** Araç yalnızca insan gözünden geçmemiş makine çevirisi üretir. Kalite modele ve dile bağlıdır (aşağıdaki katmanlara bakın). Hata beklenmeli, sonuç gözden geçirilmeli (**Denetle** adımı yardımcı olur) ve insan çevirisi gibi sunulmamalıdır.

## Ne yapar

1. **Tara ve eşleştir** – mods klasörünü (jar, jar dışı dil dosyaları, FTB Quests, Patchouli, KubeJS betikleri) okuyup katalogla karşılaştırır: *Hazır / Kısmi / Yeni / Jar'da var*.
2. **Otomatik çevir** – eksik satırları Ollama'ya (yerel) veya OpenAI uyumlu bir uç noktaya çevirtir; yer tutucuları ve sözlüğü doğrular, kabul edilenleri kataloğa yazar. Kaldığı yerden devam eder.
3. **Denetle** – şüpheli satırları bulur (bozuk yer tutucu, çevrilmemiş metin, sözlüğe aykırılık, taşma tahmini).
4. **Örneğe kur** – kaynak paketini üretir, örneğe kopyalar ve `options.txt`'te `lang:` değerini ayarlar (yedek: `options.txt.bak`).

Diğer işlemler: kaynak paketi dışa aktarma, eksikleri dışa aktarma / çeviri içe aktarma (sohbetle çeviri için), önizleme/düzenleme, katalog yönetimi, hazırlık raporu, ek içerik dosyaları (FTB Quests, Patchouli, KubeJS).

## Kurulum

Kurulum yok. Kendi içinde .NET barındıran `ModTranslationTool.exe` dosyasını (Windows 10/11 x64) herhangi bir klasöre kopyalayıp çalıştırın; varsayılan olarak o klasör aynı zamanda **katalog klasörü** olur. Ayarlar `%APPDATA%\ModTranslationTool\ayar.json` dosyasındadır (eski `%APPDATA%\TurkceCeviriAraci` klasöründeki ayarlar ilk açılışta bir kez kopyalanır; eski klasöre dokunulmaz). `Light\` klasöründeki 0,6 MB'lık hafif sürüm .NET 8 Windows Desktop Runtime ister (bkz. `Light\README-LIGHT.txt`).

## Hızlı başlangıç

1. **Prism örneğini** (veya mods klasörünü elle) ve **katalog klasörünü** seçin.
2. **Minecraft sürümünü** ve **Hedef dili** seçin. Sağ üstteki *Arayüz dili* kutusu arayüzü English ↔ Türkçe arasında değiştirir.
3. **1 Tara ve eşleştir**, sonra **2 Otomatik çevir…** (aşağıda Ollama), sonra **3 Denetle**, sonra **4 Örneğe kur**.
4. Oyunu açın; paket etkinleşir ve oyun dili otomatik değişir (dile dokunulmasın isterseniz seçeneğin işaretini kaldırın).

## Ollama (yerel, ücretsiz, önerilen)

1. https://ollama.com adresinden Ollama'yı kurun.
2. Model indirin (RTX 5070 12 GB örneği): `ollama pull gemma3:12b` (alternatif: `ollama pull qwen2.5:14b`). Ollama `http://localhost:11434` adresinde çalışır. **Öneri: önce `gemma3:12b`**, kalite testinde beğenmezseniz `qwen2.5:14b`.
3. Önce **kalite testi**: ilk 100 eksik satırı çevirir ama kataloğa **yazmaz**; `ceviri-deneme.tsv` dosyasına `ad_alanı:anahtar<TAB>İngilizce<TAB>çeviri` yazar:

```powershell
.\ModTranslationTool.exe auto "C:\yol\instances\ORNEK\minecraft\mods" "C:\yol\katalog" --engine=ollama --model=gemma3:12b --lang=tr_tr --dry-run=100
```

4. Beğendiyseniz `--dry-run` olmadan çalıştırın:

```powershell
.\ModTranslationTool.exe auto "C:\yol\mods" "C:\yol\katalog" --engine=ollama --model=gemma3:12b --lang=tr_tr --batch=40 --mc=1.20.1
```

Seçenekler: `--batch=N` (varsayılan 40; model karıştırırsa 20), `--max=N`, `--ns=a,b` (yalnızca bu ad alanları), `--url=...`, `--api-key=...` (veya `CEVIRI_ANAHTAR` ortam değişkeni), `--mc=...`. Akış: tara → ortak metin önerilerini uygula → eksikleri öncelik sırasıyla partilere böl → çevir → doğrula → kataloğa yaz. Reddedilen satırlar bir kez daha sıkı istemle denenir; olmazsa atlanıp sonda listelenir. Çıkış kodları: `0` tamam, `3` motor/bağlantı hatası (aynı komutu tekrar çalıştırın), `130` iptal.

**OpenAI uyumlu bulut uç noktaları** (ikincil; mod metinleri o sağlayıcıya gönderilir, kota ve koşulları sağlayıcının sitesinden kontrol edin): `--engine=openai --url=<taban URL> --model=<model> --api-key=<anahtar>`.

| Sağlayıcı | `--url` | Model örneği |
|---|---|---|
| Google Gemini | `https://generativelanguage.googleapis.com/v1beta/openai` | `gemini-2.0-flash` |
| Groq | `https://api.groq.com/openai/v1` | `llama-3.3-70b-versatile` |
| OpenRouter | `https://openrouter.ai/api/v1` | `:free` ekli bir model |

Arayüzde aynı iş **Otomatik çevir…** düğmesidir; API anahtarı Windows DPAPI ile yalnızca bu kullanıcıya özel şifreli saklanır.

## Desteklenen diller ve kalite katmanları

`ModTranslationTool.exe languages` tam listeyi yazar. Katman, o dilde makine çevirisinin genelde ne kadar iyi olduğunu anlatır; hiçbir dili engellemez.

| Katman | Diller |
|---|---|
| **Yüksek** (16) | de_de, fr_fr, es_es, es_mx, it_it, pt_br, pt_pt, ru_ru, pl_pl, nl_nl, ja_jp, ko_kr, zh_cn, zh_tw, tr_tr, uk_ua |
| **Orta** (15) | sv_se, cs_cz, hu_hu, ro_ro, fi_fi, da_dk, nb_no, el_gr, bg_bg, id_id, th_th, vi_vn, ar_sa, he_il, hi_in |
| **Düşük / deneysel** (51) | Minecraft'ın desteklediği diğer diller (af_za, ca_es, hr_hr, sk_sk, … fa_ir, …). Çok hata beklenmeli; dikkatle gözden geçirin. |

Sağdan sola yazılan (ar_sa, he_il, fa_ir) ve CJK dilleri için istemlere ek notlar girer; doğrulayıcı yön işaretlerini (U+200E/U+200F) yok sayar. Minecraft'ın tanımadığı ama `xx_yy` biçiminde bir kod uyarıyla kabul edilir.

## Hedef dil seçimi

* Arayüz: **Hedef dil** listesi (ayarlarda saklanır).
* Komut satırı: `--lang=<kod>`, örn. `--lang=ja_jp`. Varsayılan `tr_tr`.
* Her dilin verisi ayrıdır, diller birbirine karışmaz:

| | `tr_tr` (geri uyumlu) | diğer kodlar, örn. `de_de` |
|---|---|---|
| Katalog klasörü | `store\` | `store-de_de\` |
| Sözlük | `sozluk.md` | `sozluk.de_de.md` (ilk kullanımda otomatik oluşur) |
| İsteğe bağlı üslup notu | `uslup.tr_tr.txt` | `uslup.de_de.txt` |
| Kaynak paketi adı | `Mod-Translation-tr_tr-*.zip` | `Mod-Translation-de_de-*.zip` |
| Paket açıklaması | `Türkçe çeviri` | `Machine translation (German) – not reviewed by humans` |

* **Sözlük**: Türkçe dışındaki diller için dosya ilk gerektiğinde oluşturulur: başlık, kurallar ve *korunacak adlar* (Wither, Creeper, Enderman, Blaze, Ghast, Piglin ve `sozluk.md`'deki tüm "çevrilmez" satırları) `İngilizce | aynı İngilizce` satırları olarak. Kendi `| İngilizce | Karşılık |` satırlarınızı ekleyin; araç bunları otomatik çeviride ve denetimde zorlar.
* **Üslup notu** (isteğe bağlı): `uslup.<kod>.txt` dosyasına bir-iki cümle yazın (örn. *gayriresmî "du" kullan, kısa nötr hitap*). İstemlere eklenir. Türkçe için yerleşik kural vardır (nötr/emir kipi, "sen" yok).
* `--kalite-etiketi`: `tr_tr` paketleri de İngilizce kalite etiketini taşır.

## Komut satırı

```powershell
.\ModTranslationTool.exe scan      <mods> <katalog>                       # tarama ve durum tablosu   (--lang= --mc=)
.\ModTranslationTool.exe pack   <mods> <katalog> cikti.zip --lang=fr_fr --mc=1.21.1
.\ModTranslationTool.exe audit   <mods> <katalog> rapor.csv --lang=fr_fr
.\ModTranslationTool.exe install       <katalog> "Örnek adı" --lang=fr_fr
.\ModTranslationTool.exe chunk     <mods> <katalog> 60 parca.txt --lang=es_es    # sohbetle çeviri için parça
.\ModTranslationTool.exe reply     <mods> <katalog> 60 cevap.txt --lang=es_es    # cevabı içe aktar
.\ModTranslationTool.exe missing     <mods> <katalog> cikti_klasoru   # eksikleri dışa aktar  (ice = çevrilmiş klasörü içe aktar)
.\ModTranslationTool.exe languages                                     # dilleri ve katmanları listele
```

İletilerin dilini `--ui=en|tr` ile seçebilirsiniz. Tüm komutlar için `ModTranslationTool.exe --help`. İngilizce adlar birincildir; eski Türkçe adlar takma ad olarak çalışır:

| İngilizce | Türkçe takma ad | İngilizce | Türkçe takma ad |
|---|---|---|---|
| `scan` | `tara` | `uninstall` | `kaldir` |
| `chunk` | `parca` | `quests` | `gorev` |
| `reply` | `yanit` | `samples` | `ornekler` |
| `pairs` | `cift` | `missing` | `eksik` |
| `edit` | `duzenle` | `import` | `ice` |
| `edit-bulk` | `duzenle-toplu` | `auto` | `otomatik` |
| `delete-translations` | `ceviri-sil` | `cat-list` | `kat-liste` |
| `audit` | `denetle` | `cat-backup` | `kat-yedek` |
| `pack` | `paketle` | `cat-restore` | `kat-geri` |
| `suggest` | `oneri` | `share-export` | `paylasim-disa-aktar` |
| `inconsistent` | `tutarsiz` | `share-import` | `paylasim-ice-aktar` |
| `report` | `rapor` | `license-update` | `lisans-guncelle` |
| `install` | `kur` | `languages` | `diller` |

Bayrak takma adları: `--lang`=`--dil`, `--ui`=`--arayuz`, `--dry-run`=`--deneme`, `--batch`=`--parti`, `--engine`=`--motor`, `--api-key`=`--anahtar`, `--apply`=`--uygula`, `--license`=`--lisans`, `--machine`=`--makine`, `--overwrite`=`--uzerine-yaz`.

Arayüz dilleri: English ve Türkçe. Yeni bir arayüz dili eklemek, `IYerelSozluk` uygulayan tek bir sınıf eklemektir (`YerelEn.cs` kopyalanır); eksik anahtarlar İngilizce'ye düşer.

## Paylaşım kataloğu (yalnızca hash)

Araç, **İngilizce metin içermeyen** (yalnızca hash + çeviri) bir katalog dışa aktarabilir ve kendi mod jar'larınızla eşleştirerek
içe aktarabilir (`share-export`, `share-import`, `license-update`; arayüz: Diğer işlemler → Paylaşım kataloğu…).
Varsayılan olarak yalnızca izinli mod lisansları dışa aktarılır. Ayrıntı: [Docs/CATALOG.tr.md](Docs/CATALOG.tr.md) (hukuki tavsiye değildir; mod lisanslarını kendiniz kontrol edin).

## Diğer belgeler

* [Docs/AUTO-TRANSLATE.md](Docs/AUTO-TRANSLATE.md) – otomatik çeviri ayrıntıları
* [Docs/SIZE-REPORT.md](Docs/SIZE-REPORT.md) – boyut notları

## Kaynaktan derleme

`dotnet build Source\ModTranslationTool.csproj -c Release`, `dotnet test Tests\ModTranslationTool.Tests.csproj` (.NET 8 SDK veya üstü, Windows).

## Lisans

MIT Lisansı ile yayınlanmıştır ([LICENSE.txt](LICENSE.txt)). Çeviri kataloğu verisi ayrı bir konudur ve bu lisansın kapsamında değildir. Üçüncü taraf lisanslar (bağımsız sürümde gömülü Microsoft .NET çalışma zamanı): [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Sınırlamalar

* İnsan gözünden geçmemiş makine çevirisidir; düşük katmandaki diller deneyseldir.
* Kaynak dil her zaman İngilizcedir (`en_us`). Yalnızca lang/json/SNBT/Patchouli/betik metinleri işlenir; görseller, dokular ve koda gömülü metinler işlenmez.
* Yerleşim: çeviri İngilizceden uzun olabilir (denetim bunu yalnızca Latin yazılı diller için tahmin eder).
* Model mod metinlerini görür; bulut motorlar metni makinenizin dışına gönderir.
* `pack_format` değerleri Minecraft 26.3'e kadar bilinir; daha yeni sürümler için elle kontrol gerekir.
* Yalnızca Windows. Örneğe kurmadan önce oyunu kapatın.
