$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$size = 64
$bitmap = New-Object System.Drawing.Bitmap($size, $size)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::Transparent)

$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(47, 93, 70))
$graphics.FillEllipse($brush, 2, 2, 60, 60)
$brush.Dispose()

$screenPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 250, 243), 3.3)
$screenPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$screenPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$graphics.DrawRectangle($screenPen, 17, 20, 30, 20)
$graphics.DrawLine($screenPen, 26, 48, 38, 48)
$graphics.DrawLine($screenPen, 32, 40, 32, 48)
$screenPen.Dispose()

$leaf = New-Object System.Drawing.Drawing2D.GraphicsPath
$leaf.AddBezier(32, 34, 36, 26, 44, 26, 46, 27)
$leaf.AddBezier(46, 27, 45, 35, 38, 38, 32, 34)
$leaf.CloseFigure()
$leafBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(174, 216, 158))
$graphics.FillPath($leafBrush, $leaf)
$leafBrush.Dispose()
$leaf.Dispose()
$graphics.Dispose()

$iconHandle = $bitmap.GetHicon()
try {
    $icon = [System.Drawing.Icon]::FromHandle($iconHandle)
    $outputPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\app.ico'
    $stream = [System.IO.File]::Open($outputPath, [System.IO.FileMode]::Create)
    try {
        $icon.Save($stream)
    }
    finally {
        $stream.Dispose()
        $icon.Dispose()
    }
}
finally {
    Add-Type -Namespace NativeIcon -Name Methods -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool DestroyIcon(System.IntPtr handle);
'@
    [NativeIcon.Methods]::DestroyIcon($iconHandle) | Out-Null
    $bitmap.Dispose()
}
