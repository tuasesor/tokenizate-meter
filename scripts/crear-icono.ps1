# Genera src/Tokenizate.Avalonia/Assets/tokenizate.ico (medidor de tres colores). Uso: powershell -File scripts/crear-icono.ps1
param([string]$Preview)
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\src\Tokenizate.Avalonia\Assets\tokenizate.ico'
function New-Frame([int]$n) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($n / 64, $n / 64)
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $r = 26
    $p.AddArc(1, 1, $r, $r, 180, 90); $p.AddArc(63 - $r, 1, $r, $r, 270, 90)
    $p.AddArc(63 - $r, 63 - $r, $r, $r, 0, 90); $p.AddArc(1, 63 - $r, $r, $r, 90, 90); $p.CloseFigure()
    $bg = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Point 0, 0), (New-Object Drawing.Point 0, 64), ([Drawing.Color]::FromArgb(38, 52, 80)), ([Drawing.Color]::FromArgb(12, 18, 28))
    $g.FillPath($bg, $p)
    $w = if ($n -le 24) { 10 } else { 8 }
    $i = 0
    foreach ($c in '#35D07F', '#F59632', '#F05046') {
        $pen = New-Object Drawing.Pen ([Drawing.ColorTranslator]::FromHtml($c)), $w
        $g.DrawArc($pen, 12, 14, 40, 40, 160 + 75 * $i, 70); $i++
    }
    $needle = New-Object Drawing.Pen ([Drawing.Color]::White), $(if ($n -le 24) { 6 } else { 4.5 })
    $needle.StartCap = 'Round'; $needle.EndCap = 'Round'
    $g.DrawLine($needle, 32, 38, 42, 25)
    $g.FillEllipse([Drawing.Brushes]::White, 27, 33, 10, 10)
    $g.Dispose(); $b
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$png = foreach ($n in $sizes) { $m = New-Object IO.MemoryStream; $f = New-Frame $n; $f.Save($m, [Drawing.Imaging.ImageFormat]::Png); , $m.ToArray() }
$s = New-Object IO.MemoryStream; $o = New-Object IO.BinaryWriter $s
$o.Write([uint16]0); $o.Write([uint16]1); $o.Write([uint16]$sizes.Count)
$at = 6 + 16 * $sizes.Count
for ($k = 0; $k -lt $sizes.Count; $k++) {
    $d = [byte]($sizes[$k] % 256)
    $o.Write($d); $o.Write($d); $o.Write([uint16]0); $o.Write([uint16]1); $o.Write([uint16]32)
    $o.Write([uint32]$png[$k].Length); $o.Write([uint32]$at); $at += $png[$k].Length
}
foreach ($x in $png) { $o.Write([byte[]]$x) }
[IO.File]::WriteAllBytes($out, $s.ToArray())
if ($Preview) {
    $t = New-Object Drawing.Bitmap 420, 270; $g = [Drawing.Graphics]::FromImage($t); $g.Clear([Drawing.Color]::Gray); $x = 262; $y = 4
    $g.DrawImage((New-Frame 256), 2, 6)
    foreach ($n in 128, 48, 32, 24, 16) { $g.DrawImage((New-Frame $n), $x, $y); $y += $n + 4 }
    $t.Save($Preview)
}
