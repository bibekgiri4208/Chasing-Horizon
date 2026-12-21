param(
    [Parameter(Mandatory = $true)][string]$InputDirectory,
    [Parameter(Mandatory = $true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$views = @('BMW M3-1-Front-Close', 'Red Coupe-1-Front-Close', 'Tofu86-1-Front-Close', 'Wrangler-1-Front-Close')
$canvas = [Drawing.Bitmap]::new(1440, 4 * 516)
$graphics = [Drawing.Graphics]::FromImage($canvas)
$font = [Drawing.Font]::new('Segoe UI', 14)
try {
    $graphics.Clear([Drawing.Color]::FromArgb(32, 38, 44))
    $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    for ($row = 0; $row -lt $views.Count; $row++) {
        for ($column = 0; $column -lt 2; $column++) {
            $stage = @('Before', 'After')[$column]
            $image = [Drawing.Image]::FromFile((Join-Path $InputDirectory "$stage-$($views[$row]).png"))
            try {
                $graphics.DrawImage($image, [Drawing.Rectangle]::new($column * 720, $row * 516 + 26, 720, 489))
                $label = $views[$row] -replace '-1-Front-Close', ''
                $graphics.DrawString("$stage - $label", $font, [Drawing.Brushes]::White,
                    [single]($column * 720 + 8), [single]($row * 516))
            }
            finally { $image.Dispose() }
        }
    }
    $canvas.Save([IO.Path]::GetFullPath($OutputPath), [Drawing.Imaging.ImageFormat]::Png)
}
finally { $font.Dispose(); $graphics.Dispose(); $canvas.Dispose() }
