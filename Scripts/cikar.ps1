# Jar'lardan İngilizce .lang dosyalarını çıkarır (jar'lara dokunmaz, yalnızca okur).
# Kullanım: .\cikar.ps1 -Mods <mods klasörü> -Out <kaynak klasörü>
# Çıktı: <Out>\<ns>\en_us.lang  ve  <Out>\index.csv (ns, jar, sha1, anahtar sayısı, jarda_tr)
param([Parameter(Mandatory)][string]$Mods, [Parameter(Mandatory)][string]$Out)
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Force $Out | Out-Null
$idx = New-Object System.Collections.ArrayList
$utf8 = New-Object System.Text.UTF8Encoding($false)
foreach ($jar in Get-ChildItem -LiteralPath $Mods -Filter *.jar | Sort-Object Name) {
  $sha1 = (Get-FileHash -LiteralPath $jar.FullName -Algorithm SHA1).Hash.ToLower()
  $z = [System.IO.Compression.ZipFile]::OpenRead($jar.FullName)
  try {
    $tr = @{}
    foreach ($e in $z.Entries) { if ($e.FullName -match '^assets/([^/]+)/lang/tr_(tr|TR)\.lang$') { $tr[$Matches[1]] = $true } }
    foreach ($e in $z.Entries) {
      if ($e.FullName -match '^assets/([^/]+)/lang/en_(us|US)\.lang$') {
        $ns = $Matches[1]
        $sr = New-Object System.IO.StreamReader($e.Open(), $utf8); $t = $sr.ReadToEnd(); $sr.Close()
        $dir = Join-Path $Out $ns; New-Item -ItemType Directory -Force $dir | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $dir 'en_us.lang'), $t, $utf8)
        $n = ([regex]::Matches($t,'(?m)^[^#\r\n][^=\r\n]*=')).Count
        [void]$idx.Add([pscustomobject]@{ ns=$ns; jar=$jar.Name; sha1=$sha1; anahtar=$n; jarda_tr=[bool]$tr[$ns] })
      }
    }
  } finally { $z.Dispose() }
}
$idx | Export-Csv (Join-Path $Out 'index.csv') -NoTypeInformation -Encoding utf8
"Çıkarılan ad alanı: $($idx.Count)"
