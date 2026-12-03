param([string]$Output = (Join-Path $PSScriptRoot 'PluginInstaller.ico'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$images = @()
foreach ($size in @(16,24,32,48,64,128,256)) {
  $bmp = New-Object System.Drawing.Bitmap($size,$size)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $g.ScaleTransform($size/64.0,$size/64.0)
  $blue = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(0,103,184))
  $light = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(225,241,255))
  $white = New-Object Drawing.SolidBrush([Drawing.Color]::White)
  $shape = New-Object Drawing.Drawing2D.GraphicsPath
  $shape.AddArc(2,2,20,20,180,90); $shape.AddArc(42,2,20,20,270,90)
  $shape.AddArc(42,42,20,20,0,90); $shape.AddArc(2,42,20,20,90,90); $shape.CloseFigure()
  $g.FillPath($blue,$shape)
  $g.FillRectangle($light,13,34,38,17)
  $g.FillRectangle($white,28,12,8,25)
  $points = [Drawing.Point[]]@((New-Object Drawing.Point(19,28)),(New-Object Drawing.Point(45,28)),(New-Object Drawing.Point(32,42)))
  $g.FillPolygon($white,$points)
  $g.FillRectangle($white,13,47,38,4)
  $stream = New-Object IO.MemoryStream
  $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
  $images += ,@{Size=$size;Bytes=$stream.ToArray()}
  $stream.Dispose();$shape.Dispose();$white.Dispose();$light.Dispose();$blue.Dispose();$g.Dispose();$bmp.Dispose()
}
$file = [IO.File]::Create($Output)
$writer = New-Object IO.BinaryWriter($file)
try {
  $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$images.Count)
  $offset=6+16*$images.Count
  foreach($image in $images){
    $n=$image.Size % 256
    $writer.Write([byte]$n);$writer.Write([byte]$n);$writer.Write([byte]0);$writer.Write([byte]0)
    $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$image.Bytes.Length);$writer.Write([uint32]$offset)
    $offset += $image.Bytes.Length
  }
  foreach($image in $images){$writer.Write([byte[]]$image.Bytes)}
}finally{$writer.Dispose();$file.Dispose()}
