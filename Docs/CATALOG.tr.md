# Paylaşım kataloğu (yalnızca hash)

> **Bu bir hukuki tavsiye değildir. Bir şeyi yayınlamadan veya yeniden dağıtmadan önce modların lisanslarını kontrol edin.**
> Araç hiçbir şeyi yüklemez veya yayınlamaz; dışa aktarma yalnızca yerel bir `.zip` dosyası yazar.

## Neden yalnızca hash?

Yerel katalog (`store\<ad alanı>\<jar sha1>\`) eşleştirme yapabilmek için her çevirinin yanında İngilizce kaynak metni de tutar.
İngilizce metin mod yazarlarına aittir ve birçok mod lisansı bunun yeniden dağıtılmasına izin vermez.
Bu yüzden **paylaşım kataloğunda hiç İngilizce metin yoktur**: her satır için İngilizce metnin kısa bir özeti (hash) ve çeviri saklanır.
İçe aktaran kişinin modun kendisine ihtiyacı vardır: araç, kullanıcının kendi jar'larındaki İngilizce metnin hash'ini hesaplar ve
yalnızca hash eşleşirse çeviriyi uygular. İngilizce metni değişmiş satırlar atlanır.

## Dosya biçimi

Paylaşım kataloğu tek bir `.zip` dosyasıdır:

```
manifest.json
<ad alanı>/<jar sha1>.json      (her ad alanı ve jar sürümü için bir dosya)
```

`manifest.json`:

| alan | anlamı |
|---|---|
| `bicimSurumu` | biçim sürümü (şimdilik `1`) |
| `dil` | hedef dil kodu, örn. `tr_tr` |
| `olusturma` | oluşturma zamanı (UTC, ISO 8601) |
| `aracSurumu` | araç sürümü |
| `motor` | çeviri motoru/model açıklaması, örn. `gemma3:12b` ya da `claude` (`--engine=`) |
| `makineCevirisi` | makine çevirisiyse `true` (`--machine=yes\|no`, varsayılan `evet`) |
| `toplamAdAlani`, `toplamSatir` | ad alanı dosyası ve satır sayısı |
| `dosyalar` | her ad alanı dosyası için `yol -> SHA-256 (hex)` |

Ad alanı dosyası:

```json
{
  "modid": "ornekmod",
  "jarSha1": "40 hex karakter",
  "mc": "1.20.1",
  "lisans": "MIT",
  "girdiler": {
    "item.ornekmod.sword": { "h": "<32 hex>", "t": "çevrilmiş metin" }
  }
}
```

* `h` = `SHA-256(İngilizce metin, UTF-8, boşluklar olduğu gibi)` değerinin ilk 16 baytı (32 hex karakter).
* Bazı modlar dil anahtarı olarak İngilizce cümle kullanır. Böyle anahtarlar (boşluk içeren ya da İngilizce metne eşit olanlar)
  metni sızdırmasın diye `~<hash>` olarak saklanır.
* `t` = çeviri. **İngilizce metin asla yazılmaz.** Çeviri elbette İngilizce bırakılmış özel adlar (mob, mod adı vb.) içerebilir.
* Çevirisi İngilizce metinle aynı olan satırlar dışa aktarılmaz (İngilizce metni ele verirler ve çeviri bilgisi taşımazlar).
  Yer tutucuları (`%s`, `§a`, `{0}` …) İngilizceyle uyuşmayan satırlar da dışa aktarılmaz.

## Lisans politikası

Araç bir jar'ı okurken lisansı katalog girdisinin `meta.json` dosyasına (`lisans`) kaydeder: `META-INF/mods.toml` / `neoforge.mods.toml`,
`fabric.mod.json`, `quilt.mod.json` içindeki `license` ya da `mcmod.info`; bulunamazsa `bilinmiyor`.
Bu özellikten önce oluşturulmuş girdiler için bir kez `lisans-guncelle <mods> <katalogKökü>` çalıştırın: mods klasörünü tarar ve
eşleşen girdilere lisansı ekler (jar sha1 ile, aynı modun eski sürümleri için mod kimliğiyle).

**Varsayılan (`--lisans=izinli`)**: yalnızca bilinen izinli lisanslar dışa aktarılır: MIT, Apache-2.0, BSD, GPL / LGPL / AGPL varyantları,
MPL, CC0, CC-BY (-NC / -ND varyantları hariç), Unlicense, ISC. `All Rights Reserved`, `bilinmiyor` ve diğerleri
**atlanır ve raporda listelenir** (mod adı ve lisans).

`--lisans=hepsi` her şeyi dışa aktarır. Uyarı yazılır; lisanslardan siz sorumlusunuz.

## Komutlar

```powershell
# bu özellikten önceki girdiler için lisans bilgisini yaz (mods klasörlerini yalnızca okur)
ModTranslationTool.exe license-update "<mods klasörü>" "<katalog kökü>"

# dışa aktar (varsayılan: yalnızca izinli lisanslar)
ModTranslationTool.exe share-export "<katalog kökü>" paylasim-tr_tr.zip [--lang=tr_tr] [--license=allowed|all] [--ns=a,b] [--engine=gemma3:12b] [--machine=yes|no]

# içe aktar: önce deneme, sonra gerçek (dosya ya da https:// adresi)
ModTranslationTool.exe share-import "<katalog kökü>" paylasim-tr_tr.zip --mods="<mods klasörü>" --dry-run
ModTranslationTool.exe share-import "<katalog kökü>" paylasim-tr_tr.zip --mods="<mods klasörü>"
```

Aynı işlevler arayüzde de var: **Diğer işlemler → Paylaşım kataloğu…** (Dışa aktar / İçe aktar sekmeleri, lisans seçeneği, deneme kutusu, rapor).

Dışa aktarma raporu: kaç ad alanı ve satır aktarıldı, kaç ad alanı atlandı (ve neden), çeviri İngilizceyle aynı ya da yer tutucusu
bozuk olduğu için kaç satır dışarıda kaldı, zip boyutu.

İçe aktarma raporu: dosyadaki satır, hash eşleşmesi, eklenen, reddedilen, İngilizce metin değiştiği için atlanan, dosyada olmayan.
`--dil` verilmezse manifestteki dil kullanılır. Bir şey yazılmadan önce otomatik katalog yedeği alınır
(`yedekler\otomatik-<dil>-*.zip`).

## Güvenlik sınırları

İçe aktarma, paylaşım kataloğunu güvenilmeyen girdi sayar:

* önce manifest ve her dosyanın SHA-256 özeti doğrulanır; bozuk ya da değiştirilmiş dosya bütünüyle reddedilir;
* yalnızca `manifest.json` ve `<ad alanı>/<40 hex>.json` kabul edilir; `..`, `\`, `:` içeren ya da mutlak yollar reddedilir;
* sınırlar: 20 000 dosya, dosya başına 64 MB açılmış boyut, toplam 768 MB açılmış, 400 MB zip/indirme, açılma oranı
  sınırı (zip bombası), metin başına 20 000 karakter, 3 000 000 satır;
* her çeviri normal doğrulayıcıdan geçer: yer tutucu/token uyuşmazlığı, boş ya da bozuk metin ve (sözlük dosyası varsa) sözlüğe
  aykırılık reddedilir; kataloğa yalnızca doğrulanmış çeviri yazılır;
* URL yalnızca `https://` olabilir; siz 'URL'den içe aktar' demedikçe araç hiçbir yere bağlanmaz; indirilen dosya yerel dosya gibi doğrulanır;
* `--dry-run` hiçbir şey yazmaz, yedek bile almaz.

## Önerilen topluluk akışı (yalnızca öneri; araç hiçbir şey yayınlamaz)

1. Paketinizi çevirin, `lisans-guncelle` çalıştırın, sonra varsayılan izinli filtreyle dışa aktarın.
2. Raporu ve atlananlar listesini inceleyin; zip'i açıp İngilizce metin olmadığını doğrulayın.
3. Dahil edilen modların lisanslarını kendiniz de kontrol edin; emin olmadığınız ad alanlarını çıkarın (`--ns=`).
4. `.zip` dosyasını istediğiniz yerde (örneğin kendi yönettiğiniz bir depoda) manifest bilgisiyle (dil, motor, makine çevirisi bayrağı)
   ve çevirilerin gözden geçirilmemiş makine çıktısı olduğu notuyla paylaşın.
5. Başkaları önce `--dry-run` ile, sonra gerçek olarak içe aktarır ve hatalı satırları size bildirir.
