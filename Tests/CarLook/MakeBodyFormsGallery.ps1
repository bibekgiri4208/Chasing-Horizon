param(
    [Parameter(Mandatory = $true)][string]$InputDirectory,
    [Parameter(Mandatory = $true)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$views = @(
    @('BMW M3', 0, 0),
    @('Red Coupe', 0, 1),
    @('Lancer_Evo', 0, 0),
    @('Syclone', 1, 0)
)
$canvas = [Drawing.Bitmap]::new(1440, $views.Count * 504)
$graphics = [Drawing.Graphics]::FromImage($canvas)
$font = [Drawing.Font]::new('Segoe UI', 14)
try {
    $graphics.Clear([Drawing.Color]::FromArgb(32, 38, 44))
    $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    for ($row = 0; $row -lt $views.Count; $row++) {
        for ($column = 0; $column -lt 2; $column++) {
            $stage = @('Before', 'After')[$column]
            $view = $views[$row]
            $path = Join-Path $InputDirectory "$stage-$($view[0])-$($view[1])-$($view[2]).png"
            $image = [Drawing.Image]::FromFile($path)
            try {
                $graphics.DrawImage($image, [Drawing.Rectangle]::new($column * 720, $row * 504 + 24, 720, 480))
                $kit = if ($view[1] -eq 0) { 'Factory' } else { "Kit $($view[1])" }
                $graphics.DrawString("$stage - $($view[0]) - $kit", $font, [Drawing.Brushes]::White,
                    [single]($column * 720 + 8), [single]($row * 504))
            }
            finally { $image.Dispose() }
        }
    }
    $canvas.Save([IO.Path]::GetFullPath($OutputPath), [Drawing.Imaging.ImageFormat]::Png)
}
finally { $font.Dispose(); $graphics.Dispose(); $canvas.Dispose() }
