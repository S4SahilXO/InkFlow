# Render the project's vector logo into a multi-resolution Windows icon using installed drawing APIs.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$resourceRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\InkFlow\Resources'
$sizes = @(16,24,32,48,64,128,256)
$payloads = @()
foreach ($size in $sizes) {
    $bitmap = New-Object System.Drawing.Bitmap $size,$size
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.ScaleTransform([single]($size / 64.0), [single]($size / 64.0))
    $background = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(21,24,35))
    $accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(167,139,250))
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $nib = New-Object System.Drawing.Drawing2D.GraphicsPath
    $slit = New-Object System.Drawing.Pen $background,3.5
    $flow = New-Object System.Drawing.Pen $accent,3.5
    $png = New-Object System.IO.MemoryStream
    try {
        $tile.AddArc(2,2,36,36,180,90); $tile.AddArc(26,2,36,36,270,90)
        $tile.AddArc(26,26,36,36,0,90); $tile.AddArc(2,26,36,36,90,90); $tile.CloseFigure()
        $graphics.FillPath($background,$tile)
        $nib.AddLine(18,44,24,23); $nib.AddBezier(24,23,25,20,29,18,33,17)
        $nib.AddLine(33,17,47,14); $nib.AddLine(47,14,44,28)
        $nib.AddBezier(44,28,43,32,41,35,38,37); $nib.CloseFigure()
        $graphics.FillPath($accent,$nib); $graphics.FillEllipse($background,[single]30.6,[single]23.6,[single]6.8,[single]6.8)
        foreach ($pen in @($slit,$flow)) { $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round; $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round }
        $graphics.DrawLine($slit,18,44,32,30); $graphics.DrawBezier($flow,18,48,23,53,30,52,36,46)
        $bitmap.Save($png,[System.Drawing.Imaging.ImageFormat]::Png)
        $payloads += ,$png.ToArray()
        if ($size -eq 256) { $bitmap.Save((Join-Path $resourceRoot 'InkFlow-preview.png'),[System.Drawing.Imaging.ImageFormat]::Png) }
    } finally { $png.Dispose(); $flow.Dispose(); $slit.Dispose(); $nib.Dispose(); $tile.Dispose(); $accent.Dispose(); $background.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
}
$writer = New-Object System.IO.BinaryWriter ([System.IO.File]::Create((Join-Path $resourceRoot 'InkFlow.ico')))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$payloads[$i].Length); $writer.Write([uint32]$offset)
        $offset += $payloads[$i].Length
    }
    foreach ($payload in $payloads) { $writer.Write([byte[]]$payload) }
} finally { $writer.Dispose() }
Write-Output "Created seven icon sizes and PNG preview in $resourceRoot"
