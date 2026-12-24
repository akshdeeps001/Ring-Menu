# Draws app.ico: an eight-slice ring with one slice lit. Only needed if you want to change the icon.
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($n in 16,20,24,32,48,64,256) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $w = $n * 0.27; $m = $w / 2 + $n * 0.03
    $count = if ($n -lt 32) { 6 } else { 8 }; $step = 360 / $count; $gap = if ($n -lt 32) { 16 } else { 11 }
    for ($i = 0; $i -lt $count; $i++) {
        $c = if ($i -eq 1) { [Drawing.Color]::FromArgb(255, 255, 176, 32) } else { [Drawing.Color]::FromArgb(255, 120, 132, 150) }
        $p = New-Object Drawing.Pen $c, $w
        $g.DrawArc($p, [single]$m, [single]$m, [single]($n - 2*$m), [single]($n - 2*$m), [single](-90 - $step/2 + $i*$step + $gap/2), [single]($step - $gap))
    }
    $s = New-Object IO.MemoryStream; $b.Save($s, [Drawing.Imaging.ImageFormat]::Png); ,@($n, $s.ToArray())
}
$o = New-Object IO.MemoryStream; $x = New-Object IO.BinaryWriter $o
$x.Write([uint16]0); $x.Write([uint16]1); $x.Write([uint16]$pngs.Count); $at = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $d = [byte]($p[0] % 256); $x.Write($d); $x.Write($d); $x.Write([uint16]0); $x.Write([uint16]1); $x.Write([uint16]32)
    $x.Write([uint32]$p[1].Length); $x.Write([uint32]$at); $at += $p[1].Length
}
foreach ($p in $pngs) { $x.Write([byte[]]$p[1]) }
[IO.File]::WriteAllBytes("$PSScriptRoot\app.ico", $o.ToArray())
