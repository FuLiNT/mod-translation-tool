# Çevirilerden (<ns>\tr_tr.lang) kaynak paketi (resource pack) klasörü üretir.
# Kullanım: .\paketle.ps1 -Ceviri <kök> -Cikis <paket klasörü> [-PackFormat 3] [-Aciklama "..."]
# 1.12.2 -> 3, 1.16.5 -> 6, 1.20.1 -> 15
param([Parameter(Mandatory)][string]$Ceviri, [Parameter(Mandatory)][string]$Cikis, [int]$PackFormat = 3, [string]$Aciklama = 'Türkçe çeviri')
$utf8 = New-Object System.Text.UTF8Encoding($false)
New-Item -ItemType Directory -Force $Cikis | Out-Null
$meta = @{ pack = @{ pack_format = $PackFormat; description = $Aciklama } } | ConvertTo-Json -Depth 3
[System.IO.File]::WriteAllText((Join-Path $Cikis 'pack.mcmeta'), $meta, $utf8)
$n = 0
foreach ($d in Get-ChildItem $Ceviri -Directory) {
  $f = Join-Path $d.FullName 'tr_tr.lang'
  if (-not (Test-Path $f)) { continue }
  $hedef = Join-Path $Cikis "assets\$($d.Name)\lang"
  New-Item -ItemType Directory -Force $hedef | Out-Null
  Copy-Item $f (Join-Path $hedef 'tr_tr.lang') -Force
  $n++
}
"Pakete eklenen ad alanı: $n -> $Cikis"
