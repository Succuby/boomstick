# Renders art/icon.svg with Edge and packs app.ico (16 to 256 px).
$root = Split-Path $PSScriptRoot; $tmp = Join-Path $env:TEMP "boomstick-icon"; New-Item -ItemType Directory -Force $tmp | Out-Null
$svg = Get-Content "$root\art\icon.svg" -Raw
[IO.File]::WriteAllText("$tmp\i.html", "<body style='margin:0;overflow:hidden'><div style='width:1024px;height:1024px'>$svg</div>")
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
Start-Process $edge -Wait -ArgumentList "--headless=new","--disable-gpu","--user-data-dir=$tmp\p","--default-background-color=00000000","--hide-scrollbars","--window-size=1024,1300","--screenshot=$tmp\i.png","file:///$($tmp -replace '\\','/')/i.html"
Add-Type -AssemblyName System.Drawing
$shot = [Drawing.Bitmap]::FromFile("$tmp\i.png"); $big = $shot.Clone((New-Object Drawing.Rectangle 0,0,1024,1024), $shot.PixelFormat); $shot.Dispose(); $sizes = 16,20,24,32,40,48,64,128,256; $pngs = @()
foreach ($s in $sizes) {
  $cur = New-Object Drawing.Bitmap $big; $w = 512
  while ($true) {
    if ($w -lt $s * 2) { $w = $s }
    $n = New-Object Drawing.Bitmap $w, $w; $g = [Drawing.Graphics]::FromImage($n); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($cur, 0, 0, $w, $w); $g.Dispose(); $cur.Dispose(); $cur = $n
    if ($w -eq $s) { break }; $w = [int]($w / 2)
  }
  $m = New-Object IO.MemoryStream; $cur.Save($m, [Drawing.Imaging.ImageFormat]::Png); $pngs += ,$m.ToArray(); $cur.Dispose()
}
$big.Dispose()
$o = New-Object IO.MemoryStream; $b = New-Object IO.BinaryWriter $o
$b.Write([uint16]0); $b.Write([uint16]1); $b.Write([uint16]$sizes.Count); $off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $d = [byte]($sizes[$i] % 256); $b.Write($d); $b.Write($d); $b.Write([uint16]0); $b.Write([uint16]1); $b.Write([uint16]32); $b.Write([uint32]$pngs[$i].Length); $b.Write([uint32]$off); $off += $pngs[$i].Length }
foreach ($p in $pngs) { $b.Write([byte[]]$p) }
[IO.File]::WriteAllBytes("$root\app.ico", $o.ToArray())
