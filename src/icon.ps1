Add-Type -AssemblyName System.Drawing
$dest=[IO.File]::Create((Join-Path $PSScriptRoot 'Parallel.ico'))
$writer=[IO.BinaryWriter]::new($dest)
$sizes=@(16,24,32,48,64,128,256)
$bins=@()
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$sizes.Length)
$offset=6+16*$sizes.Length
foreach($s in $sizes) {
 $im=[Drawing.Bitmap]::new($s,$s)
 $g=[Drawing.Graphics]::FromImage($im)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform($s/100,$s/100)
 $rect=[Drawing.Rectangle]::new(0,0,100,100)
 $bg=[Drawing.Drawing2D.LinearGradientBrush]::new($rect,[Drawing.Color]::FromArgb(101,137,255),[Drawing.Color]::FromArgb(53,77,235),[single]65)
 $path=[Drawing.Drawing2D.GraphicsPath]::new()
 $path.AddArc(1,1,44,44,180,90)
 $path.AddArc(55,1,44,44,270,90)
 $path.AddArc(55,55,44,44,0,90)
 $path.AddArc(1,55,44,44,90,90)
 $path.CloseFigure()
 $g.FillPath($bg,$path)
 $pts=@("15,76","35,24","52,24","32,76")|ForEach-Object{$x,$y=$_.Split(',');[Drawing.PointF]::new([single]$x,[single]$y)}
 $g.FillPolygon([Drawing.Brushes]::White,[Drawing.PointF[]]$pts)
 $g.TranslateTransform(30,0);$g.FillPolygon([Drawing.Brushes]::White,[Drawing.PointF[]]$pts);$ms=[IO.MemoryStream]::new()
 $im.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $bins+=,$ms.ToArray()
 $writer.Write([byte]($s%256));$writer.Write([byte]($s%256));$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32)
 $writer.Write([int]$ms.Length);$writer.Write([int]$offset);$offset+=$ms.Length
 $ms.Dispose();$g.Dispose();$im.Dispose();$bg.Dispose();$path.Dispose()
}
foreach($bin in $bins){$writer.Write([byte[]]$bin)}
$writer.Dispose()


