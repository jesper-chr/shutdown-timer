# Draws icon.ico: a crescent moon that doubles as a power symbol. Only needed again if the drawing changes.
Add-Type -AssemblyName PresentationCore, WindowsBase
$g = [Windows.Media.Geometry]
$tile = New-Object Windows.Media.RectangleGeometry (New-Object Windows.Rect 8, 8, 240, 240), 60, 60
$moon = New-Object Windows.Media.CombinedGeometry 'Exclude', `
    (New-Object Windows.Media.EllipseGeometry (New-Object Windows.Point 128, 138), 78, 78), `
    (New-Object Windows.Media.EllipseGeometry (New-Object Windows.Point 128, 108), 62, 62)
$bar = New-Object Windows.Media.RectangleGeometry (New-Object Windows.Rect 117, 48, 22, 80), 11, 11
$amber = [Windows.Media.BrushConverter]::new().ConvertFrom('#F2C078')
$night = New-Object Windows.Media.LinearGradientBrush ([Windows.Media.ColorConverter]::ConvertFromString('#34405A')), ([Windows.Media.ColorConverter]::ConvertFromString('#1B2230')), 90

$sizes = 16, 20, 24, 32, 48, 64, 256
$pngs = foreach ($s in $sizes) {
    $v = New-Object Windows.Media.DrawingVisual
    $dc = $v.RenderOpen()
    $dc.PushTransform((New-Object Windows.Media.ScaleTransform ($s / 256), ($s / 256)))
    $dc.DrawGeometry($night, $null, $tile)
    $dc.DrawGeometry($amber, $null, $moon)
    $dc.DrawGeometry($amber, $null, $bar)
    $dc.Close()
    $r = New-Object Windows.Media.Imaging.RenderTargetBitmap $s, $s, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $r.Render($v)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r))
    $ms = New-Object IO.MemoryStream
    $enc.Save($ms)
    , $ms.ToArray()
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\icon.ico"))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = [byte]($sizes[$i] % 256) # the ico format stores 256 as 0
    $w.Write($dim); $w.Write($dim); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
$pngs | ForEach-Object { $w.Write([byte[]]$_) }
$w.Close()
