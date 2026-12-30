param(
    [Parameter(Mandatory)][string]$Reference,
    [string]$Drive = "$env:LOCALAPPDATA/Temp/opencode/HorizonRoamQA/IslandPlayer",
    [string]$Output = "$Drive/Overlay.png"
)
# Draw the actual simulated centrelines over the user's 1653 x 952 plan.
# Sample the four saturated inks before compositing. The neutral village,
# bridge and dashed links are inspected visually on the exported overlay.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$image=[Drawing.Bitmap]::new((Resolve-Path $Reference).Path)
if ($image.Width -ne 1653 -or $image.Height -ne 952) { throw 'Expected the original 1653 x 952 map' }
$overlay=$image.Clone()
$g=[Drawing.Graphics]::FromImage($overlay)
$g.SmoothingMode='AntiAlias'
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(245,25,16,54),1.35)
$lines=[Collections.Generic.List[Drawing.PointF]]::new()
$total=0
$matched=0
foreach ($row in Get-Content "$Drive/Roads.csv") {
    if (!$row) {
        if ($lines.Count -gt 1) { $g.DrawLines($pen,$lines.ToArray()) }
        if ($total) { "$kind : $matched / $total samples on the coloured stroke" }
        $lines.Clear()
        $total=$matched=0
        continue
    }
    $kind,$x,$y,$height=$row.Split(',')
    $lines.Add([Drawing.PointF]::new([float]$x,[float]$y))
    if ($kind -notin 'Highway','Mountain','Hill','Lake') { continue }
    $p=$image.GetPixel([int][Math]::Floor([double]$x),[int][Math]::Floor([double]$y))
    $hit=switch($kind) {
        Highway { $p.R -gt 185 -and $p.G -gt 164 -and $p.B -lt 110 }
        Mountain { $p.R -gt 188 -and $p.G -lt 116 -and $p.B -lt 132 }
        Hill { $p.R -gt 185 -and $p.G -gt 95 -and $p.G -lt 201 -and $p.B -lt 99 }
        Lake { $p.R -lt 145 -and $p.G -gt 180 -and $p.B -gt 184 }
    }
    $total++
    if ($hit) { $matched++ }
    elseif ($total%3 -eq 0) { Write-Verbose "$kind miss: $x, $y" }
}
$pen.Dispose()
$g.Dispose()
$overlay.Save($Output,[Drawing.Imaging.ImageFormat]::Png)
$overlay.Dispose()
$image.Dispose()
