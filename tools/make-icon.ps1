# Draws the VELA-Media app mark (a sharp play blade on a velvet-violet tile)
# and writes a multi-size .ico for ApplicationIcon.
param(
    [string]$Out = "$PSScriptRoot/../src/VelaMedia.App/Assets/VelaMedia.ico"
)

Add-Type -AssemblyName System.Drawing

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-Triangle([float]$x1, [float]$y1, [float]$x2, [float]$y2, [float]$x3, [float]$y3) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddPolygon(@(
        (New-Object System.Drawing.PointF $x1, $y1),
        (New-Object System.Drawing.PointF $x2, $y2),
        (New-Object System.Drawing.PointF $x3, $y3)
    ))
    return $path
}

$s = 1024
$bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)

# Tile: near-black velvet with a violet falloff.
$tile = New-RoundedRect 34 34 956 956 212
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $s, $s),
    [System.Drawing.Color]::FromArgb(255, 22, 8, 32),
    [System.Drawing.Color]::FromArgb(255, 5, 2, 10))
$g.FillPath($bg, $tile)

$glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$glowPath.AddEllipse(300, 120, 760, 760)
$glow = New-Object System.Drawing.Drawing2D.PathGradientBrush $glowPath
$glow.CenterColor = [System.Drawing.Color]::FromArgb(70, 122, 44, 255)
$glow.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 122, 44, 255))
$g.FillPath($glow, $tile)

# Rim: violet to crimson.
$rim = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF 34, 34), (New-Object System.Drawing.PointF 990, 990),
    [System.Drawing.Color]::FromArgb(230, 168, 92, 255),
    [System.Drawing.Color]::FromArgb(220, 255, 45, 85))
$rimPen = New-Object System.Drawing.Pen $rim, 16
$g.DrawPath($rimPen, $tile)

# Play blade, left edge bitten into a V, tip stretched sharp to the right.
$bladePath = New-Object System.Drawing.Drawing2D.GraphicsPath
$bladePath.AddPolygon(@(
    (New-Object System.Drawing.PointF 352, 196),
    (New-Object System.Drawing.PointF 352, 430),
    (New-Object System.Drawing.PointF 500, 512),
    (New-Object System.Drawing.PointF 352, 594),
    (New-Object System.Drawing.PointF 352, 828),
    (New-Object System.Drawing.PointF 878, 512)
))

$shadowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$shadowPath.AddPolygon(@(
    (New-Object System.Drawing.PointF 372, 216),
    (New-Object System.Drawing.PointF 372, 450),
    (New-Object System.Drawing.PointF 520, 532),
    (New-Object System.Drawing.PointF 372, 614),
    (New-Object System.Drawing.PointF 372, 848),
    (New-Object System.Drawing.PointF 898, 532)
))
$shadow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(110, 0, 0, 0))
$g.FillPath($shadow, $shadowPath)

$blade = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.PointF 352, 196), (New-Object System.Drawing.PointF 878, 828),
    [System.Drawing.Color]::FromArgb(255, 255, 51, 90),
    [System.Drawing.Color]::FromArgb(255, 138, 62, 255))
$g.FillPath($blade, $bladePath)

# Ember edge along the bite and the long blade edges.
$edgePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(120, 255, 120, 140)), 7
$edgePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Miter
$g.DrawPath($edgePen, $bladePath)

# Cold glint on the upper facet.
$glintPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(90, 255, 220, 235)), 7
$g.DrawLine($glintPen, 392, 246, 780, 456)

$g.Dispose()

$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = @()
foreach ($size in $sizes) {
    $small = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $sg = [System.Drawing.Graphics]::FromImage($small)
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $sg.Clear([System.Drawing.Color]::Transparent)
    $sg.DrawImage($bmp, 0, 0, $size, $size)
    $sg.Dispose()

    # Classic DIB frame: BITMAPINFOHEADER, bottom-up BGRA, then the 1bpp AND mask.
    $rect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
    $bits = $small.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $bits.Stride
    $pixels = New-Object byte[] ($stride * $size)
    [System.Runtime.InteropServices.Marshal]::Copy($bits.Scan0, $pixels, 0, $pixels.Length)
    $small.UnlockBits($bits)
    $small.Dispose()

    $maskStride = [int]([math]::Ceiling($size / 32.0) * 4)
    $xorSize = $stride * $size
    $maskSize = $maskStride * $size
    $frame = New-Object System.IO.MemoryStream
    $fw = New-Object System.IO.BinaryWriter $frame
    $fw.Write([uint32]40)             # biSize
    $fw.Write([int32]$size)           # biWidth
    $fw.Write([int32]($size * 2))     # biHeight (XOR + AND)
    $fw.Write([uint16]1)              # biPlanes
    $fw.Write([uint16]32)             # biBitCount
    $fw.Write([uint32]0)              # biCompression
    $fw.Write([uint32]($xorSize + $maskSize))
    $fw.Write([int32]0); $fw.Write([int32]0)
    $fw.Write([uint32]0); $fw.Write([uint32]0)
    for ($row = $size - 1; $row -ge 0; $row--) {
        $fw.Write($pixels, $row * $stride, $stride)
    }
    $fw.Write((New-Object byte[] $maskSize))
    $fw.Flush()
    $frames += , @($size, $frame.ToArray())
    $fw.Dispose()
}
$bmp.Dispose()

$folder = [System.IO.Path]::GetDirectoryName([System.IO.Path]::GetFullPath($Out))
[System.IO.Directory]::CreateDirectory($folder) | Out-Null

$stream = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $stream
$bw.Write([uint16]0)              # reserved
$bw.Write([uint16]1)              # icon type
$bw.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($entry in $frames) {
    $size = $entry[0]
    $data = $entry[1]
    $bw.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $bw.Write([byte]0)            # palette colors
    $bw.Write([byte]0)            # reserved
    $bw.Write([uint16]1)          # planes
    $bw.Write([uint16]32)         # bits per pixel
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($entry in $frames) { $bw.Write($entry[1]) }
$bw.Flush()
[System.IO.File]::WriteAllBytes([System.IO.Path]::GetFullPath($Out), $stream.ToArray())
$bw.Dispose()

# A PNG preview next to the icon for docs and the About dialog.
$bmp = New-Object System.Drawing.Bitmap 512, 512, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$pg = [System.Drawing.Graphics]::FromImage($bmp)
$pg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$ico = New-Object System.Drawing.Icon ([System.IO.Path]::GetFullPath($Out)), 256, 256
$pg.DrawImage($ico.ToBitmap(), 0, 0, 512, 512)
$pg.Dispose()
$preview = [System.IO.Path]::ChangeExtension([System.IO.Path]::GetFullPath($Out), ".png")
$bmp.Save($preview, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

"wrote $Out ($($frames.Count) sizes) and $preview"
