# Draws src\hallow.ico (the app / tray icon): a mint clock face with its hands and a small bell dot on the Hallow dark tile.
# Run once; the .ico is committed.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$pngs = foreach ($s in $sizes) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
    $r = [single]($s * 0.22); $p = New-Object Drawing.Drawing2D.GraphicsPath
    $w = [single]($s - 1)
    $p.AddArc(0, 0, 2 * $r, 2 * $r, 180, 90); $p.AddArc($w - 2 * $r, 0, 2 * $r, 2 * $r, 270, 90); $p.AddArc($w - 2 * $r, $w - 2 * $r, 2 * $r, 2 * $r, 0, 90); $p.AddArc(0, $w - 2 * $r, 2 * $r, 2 * $r, 90, 90); $p.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x21, 0x1B, 0x2A))), $p)
    $mint = [Drawing.Color]::FromArgb(0x4F, 0xD8, 0xC4)
    $dim = [Drawing.Color]::FromArgb(0x55, 0x4F, 0xD8, 0xC4)
    $cx = [single]($s * 0.5); $cy = [single]($s * 0.53); $rad = [single]($s * 0.33)
    $g.FillEllipse((New-Object Drawing.SolidBrush $dim), $cx - $rad, $cy - $rad, 2 * $rad, 2 * $rad)
    $rw = [single][Math]::Max(1.3, $s * 0.075)
    $ring = New-Object Drawing.Pen $mint, $rw
    $g.DrawEllipse($ring, $cx - $rad, $cy - $rad, 2 * $rad, 2 * $rad)
    $hw = [single][Math]::Max(1.3, $s * 0.08)
    $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(0xEC, 0xE8, 0xF4)), $hw; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawLine($pen, $cx, $cy, $cx, [single]($cy - $rad * 0.62))                       # minute hand (12)
    $g.DrawLine($pen, $cx, $cy, [single]($cx + $rad * 0.48), [single]($cy + $rad * 0.12))   # hour hand (~3)
    if ($s -ge 24) {
        # two little bell legs on top (an alarm clock)
        $leg = New-Object Drawing.Pen $mint, $rw; $leg.StartCap = 'Round'; $leg.EndCap = 'Round'
        $g.DrawLine($leg, [single]($s * 0.2), [single]($s * 0.2), [single]($s * 0.3), [single]($s * 0.12))
        $g.DrawLine($leg, [single]($s * 0.8), [single]($s * 0.2), [single]($s * 0.7), [single]($s * 0.12))
    }
    $g.Dispose(); $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
}
$out = New-Object IO.MemoryStream; $bw2 = New-Object IO.BinaryWriter $out
$bw2.Write([uint16]0); $bw2.Write([uint16]1); $bw2.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $bw2.Write([byte]($s % 256)); $bw2.Write([byte]($s % 256)); $bw2.Write([byte]0); $bw2.Write([byte]0)
    $bw2.Write([uint16]1); $bw2.Write([uint16]32); $bw2.Write([uint32]$pngs[$i].Length); $bw2.Write([uint32]$off); $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw2.Write($p) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\hallow.ico'), $out.ToArray())
"Wrote src\hallow.ico"
