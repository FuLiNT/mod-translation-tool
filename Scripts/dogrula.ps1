# en_us.lang ile tr_tr.lang'ı karşılaştırır: eksik/fazla anahtar, yer tutucu ve renk kodu uyumu.
# Kullanım: .\dogrula.ps1 -Kaynak <en_us.lang içeren kök> -Ceviri <tr_tr.lang içeren kök>
# İki kökte de <ns>\en_us.lang / <ns>\tr_tr.lang yapısı beklenir.
param([Parameter(Mandatory)][string]$Kaynak, [Parameter(Mandatory)][string]$Ceviri)
$Kaynak=(Resolve-Path $Kaynak).Path; $Ceviri=(Resolve-Path $Ceviri).Path
function Parse($path) {
  $h = [ordered]@{}
  foreach ($l in [System.IO.File]::ReadAllLines($path, [System.Text.Encoding]::UTF8)) {
    if ($l -match '^\s*#' -or $l.Trim() -eq '' ) { continue }
    $i = $l.IndexOf('='); if ($i -lt 1) { continue }
    $h[$l.Substring(0,$i)] = $l.Substring($i+1)
  }
  $h
}
function Tokens($s) { ([regex]::Matches($s, '%%|(?<!\d)%(\d+\$)?[-#+ 0,(]*\d*(\.\d+)?[a-zA-Z%]|§.|\\n|\{\d+\}|<[^>\s]+>') | ForEach-Object { $_.Value } | Sort-Object) -join '|' }
$hata = 0; $eksik = 0; $toplam = 0
foreach ($d in Get-ChildItem $Ceviri -Directory) {
  $tr = Join-Path $d.FullName 'tr_tr.lang'; $en = Join-Path $Kaynak "$($d.Name)\en_us.lang"
  if (-not (Test-Path $tr) -or -not (Test-Path $en)) { continue }
  $a = Parse $en; $b = Parse $tr
  foreach ($k in $a.Keys) {
    $toplam++
    if (-not $b.Contains($k)) { $eksik++; "EKSİK  [$($d.Name)] $k"; continue }
    if ((Tokens $a[$k]) -ne (Tokens $b[$k])) { $hata++; "TOKEN  [$($d.Name)] $k`n   EN: $($a[$k])`n   TR: $($b[$k])" }
  }
  foreach ($k in $b.Keys) { if (-not $a.Contains($k)) { "FAZLA  [$($d.Name)] $k" } }
}
"--- Toplam anahtar: $toplam | Eksik: $eksik | Yer tutucu/renk uyumsuzluğu: $hata"
