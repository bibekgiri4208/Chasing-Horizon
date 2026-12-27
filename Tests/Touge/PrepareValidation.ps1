param([string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/touge-downhill-validation")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
New-Item -ItemType Directory -Path "$Destination/Assets/Editor","$Destination/ProjectSettings","$Destination/Packages" -Force | Out-Null
if (Test-Path "$root/Assets/Scenes/Touge Downhill.unity") {
    [IO.File]::WriteAllText("$Destination/TougeSourceScene.sha256",
        (Get-FileHash "$root/Assets/Scenes/Touge Downhill.unity" -Algorithm SHA256).Hash)
}
Copy-Item "$root/Packages/*" "$Destination/Packages/" -Force
Copy-Item "$root/ProjectSettings/*" "$Destination/ProjectSettings/" -Force
$audioPath = "$Destination/ProjectSettings/AudioManager.asset"
$audio = [IO.File]::ReadAllText($audioPath).Replace('m_DisableAudio: 0', 'm_DisableAudio: 1')
$audio = [regex]::Replace($audio, '(?m)^  m_Volume: .*$', '  m_Volume: 0')
[IO.File]::WriteAllText($audioPath, $audio)
Copy-Item "$root/Assets/Scripts" "$Destination/Assets/" -Recurse -Force
Copy-Item "$root/Assets/Scripts.meta" "$Destination/Assets/" -Force
Copy-Item "$root/Assets/Editor/TougeDownhillBuilder.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/TrackBake*.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Tests/Alpine/TrackLoadingValidation.cs" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/AlpinePineImpostorBaker.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/AlpineEndlessBuilder.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/AlpineGroundTextureBaker.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/TougeMapleBaker.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/MenuTypographyAuthoring.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$root/Assets/Editor/TougeFinishPaddockAuthoring.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$PSScriptRoot/TougeDownhillValidation.cs" "$Destination/Assets/Editor/" -Force
Copy-Item "$PSScriptRoot/TougeWeatherValidation.cs" "$Destination/Assets/Editor/" -Force
$index = @{}
foreach ($meta in Get-ChildItem "$root/Assets" -Filter *.meta -Recurse) {
    $text = [IO.File]::ReadAllText($meta.FullName)
    if ($text -match '(?m)^guid: ([0-9a-f]{32})') { $index[$Matches[1]] = $meta.FullName.Substring(0, $meta.FullName.Length - 5) }
}
$queue = [Collections.Generic.Queue[string]]::new()
foreach ($scene in @('Main menu', 'Touge Downhill', 'Alpine Endless', 'Track')) {
    $queue.Enqueue((Join-Path $root "Assets/Scenes/$scene.unity"))
}
foreach ($file in Get-ChildItem "$root/Assets/Shaders" -Recurse -File | Where-Object { $_.Extension -ne '.meta' }) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets" -Recurse -File | Where-Object { $_.Extension -in @('.cginc','.hlsl','.compute') }) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets/Settings" -File | Where-Object { $_.Extension -ne '.meta' }) { $queue.Enqueue($file.FullName) }
# The local bake is disposable; BakeAndRun regenerates it in the isolated project.
foreach ($file in Get-ChildItem "$root/Assets" -Recurse -File | Where-Object {
    $_.FullName -match '\\Resources\\' -and $_.FullName -notmatch '\\GeneratedTracks\\' -and $_.Extension -ne '.meta'
}) { $queue.Enqueue($file.FullName) }
$seen = [Collections.Generic.HashSet[string]]::new()
while ($queue.Count -gt 0) {
    $file = $queue.Dequeue()
    if (-not $seen.Add($file) -or -not (Test-Path $file -PathType Leaf)) { continue }
    $target = Join-Path $Destination $file.Substring($root.Length + 1)
    New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
    Copy-Item $file $target -Force
    if (Test-Path "$file.meta") { Copy-Item "$file.meta" "$target.meta" -Force }
    $text = ''
    if ([IO.Path]::GetExtension($file) -in @('.prefab','.mat','.asset','.shader','.cs','.unity')) { $text = [IO.File]::ReadAllText($file) }
    if (Test-Path "$file.meta") { $text += [IO.File]::ReadAllText("$file.meta") }
    foreach ($match in [regex]::Matches($text, 'guid: ([0-9a-f]{32})')) {
        if ($index.ContainsKey($match.Groups[1].Value)) { $queue.Enqueue($index[$match.Groups[1].Value]) }
    }
}
Write-Output "Prepared isolated muted Touge project ($($seen.Count) assets)."
