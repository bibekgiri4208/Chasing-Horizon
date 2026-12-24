param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/chasing-horizon-alpine-validation",
    [switch]$IncludeMainMenu,
    [switch]$IncludeTrackScene,
    [switch]$IncludeAlpineScene
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
if (Test-Path "$Destination/Assets/Scenes/Alpine Endless.unity") {
    throw 'Use a fresh validation destination; generated scenes are not overwritten.'
}
New-Item -ItemType Directory -Path "$Destination/Assets/Editor" -Force | Out-Null
New-Item -ItemType Directory -Path "$Destination/ProjectSettings" -Force | Out-Null
New-Item -ItemType Directory -Path "$Destination/Packages" -Force | Out-Null
Copy-Item "$root/Packages/manifest.json" "$Destination/Packages/"
Copy-Item "$root/Packages/packages-lock.json" "$Destination/Packages/"
Copy-Item "$root/ProjectSettings/*" "$Destination/ProjectSettings/"
# Original scenes are excluded unless explicitly requested for regression checks.
Copy-Item "$root/Assets/Scripts" "$Destination/Assets/" -Recurse -Force
Copy-Item "$root/Assets/Scripts.meta" "$Destination/Assets/" -ErrorAction SilentlyContinue
Copy-Item "$root/Assets/Editor/AlpineEndlessBuilder.cs*" "$Destination/Assets/Editor/"
Copy-Item "$root/Assets/Editor/CarPanelInkBuilder.cs*" "$Destination/Assets/Editor/"
Copy-Item "$root/Assets/Editor/AlpineGroundTextureBaker.cs*" "$Destination/Assets/Editor/"
Copy-Item "$root/Assets/Editor/AlpinePineImpostorBaker.cs*" "$Destination/Assets/Editor/"
Copy-Item "$root/Assets/Editor/AlpineRoadCollisionValidation.cs*" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineBatchValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineStreamingPerformance.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineStartupValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineRoadsidePropsValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpinePostCameraValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpinePoleAudioValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineBridgeRiverValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineForestValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineForestCoverageValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineForestMotionValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineTemporalStabilityValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineWaterFoamValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineForestPlayerBuild.cs" "$Destination/Assets/Editor/"
New-Item -ItemType Directory -Path "$Destination/Assets/AlpineValidation" -Force | Out-Null
Copy-Item "$PSScriptRoot/AlpineForestPlayerBenchmark.cs" "$Destination/Assets/AlpineValidation/"
Copy-Item "$PSScriptRoot/AlpineAtmosphereValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineVisualValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/MenuPetalContactValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineTerrainValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineLandscapeValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineTougeValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineRoofReproduction.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineMissingGroundReproduction.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/OriginalRoadXZReference.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineOriginalCurveValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineRenderedSurfaceValidation.cs" "$Destination/Assets/Editor/"
Copy-Item "$PSScriptRoot/AlpineTerrainSeamValidation.cs" "$Destination/Assets/Editor/"

$index = @{}
foreach ($meta in Get-ChildItem "$root/Assets" -Filter *.meta -Recurse) {
    $text = [IO.File]::ReadAllText($meta.FullName)
    if ($text -match '(?m)^guid: ([0-9a-f]{32})') { $index[$Matches[1]] = $meta.FullName.Substring(0, $meta.FullName.Length - 5) }
}
$queue = [Collections.Generic.Queue[string]]::new()
$queue.Enqueue((Join-Path $root 'Assets/Audio/Pole Impact.wav'))
if ($IncludeMainMenu) { $queue.Enqueue((Join-Path $root 'Assets/Scenes/Main menu.unity')) }
if ($IncludeTrackScene) { $queue.Enqueue((Join-Path $root 'Assets/Scenes/Track.unity')) }
if ($IncludeAlpineScene) { $queue.Enqueue((Join-Path $root 'Assets/Scenes/Alpine Endless.unity')) }
foreach ($file in Get-ChildItem "$root/Assets/Prefab/Cars" -Filter *.prefab) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets/Shaders" -File | Where-Object { $_.Extension -in @('.shader','.hlsl') }) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets/Settings" -File | Where-Object { $_.Extension -ne '.meta' }) { $queue.Enqueue($file.FullName) }
$seen = [Collections.Generic.HashSet[string]]::new()
while ($queue.Count -gt 0) {
    $file = $queue.Dequeue()
    if (-not $seen.Add($file) -or -not (Test-Path $file -PathType Leaf)) { continue }
    $relative = $file.Substring($root.Length + 1)
    $target = Join-Path $Destination $relative
    New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
    Copy-Item $file $target -Force
    if (Test-Path "$file.meta") { Copy-Item "$file.meta" "$target.meta" -Force }
    $text = ''
    if ([IO.Path]::GetExtension($file) -in @('.prefab','.mat','.asset','.shader','.cs','.unity')) {
        $text = [IO.File]::ReadAllText($file)
    }
    if (Test-Path "$file.meta") { $text += [IO.File]::ReadAllText("$file.meta") }
    foreach ($match in [regex]::Matches($text, 'guid: ([0-9a-f]{32})')) {
        $guid = $match.Groups[1].Value
        if ($index.ContainsKey($guid)) { $queue.Enqueue($index[$guid]) }
    }
}
Write-Output "Prepared isolated Unity project: $Destination ($($seen.Count) dependency assets)."
