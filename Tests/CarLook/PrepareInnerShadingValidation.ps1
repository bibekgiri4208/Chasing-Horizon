param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/car-inner-shading",
    [switch]$IncludeFenderFinish
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
if ([IO.Path]::GetFullPath($Destination).TrimEnd('\','/') -eq $root) { throw 'Use an isolated destination.' }
New-Item -ItemType Directory -Path "$Destination/Assets/Editor", "$Destination/Packages", "$Destination/ProjectSettings" -Force | Out-Null
Copy-Item "$root/Packages/*" "$Destination/Packages/" -Force
Copy-Item "$root/ProjectSettings/*" "$Destination/ProjectSettings/" -Force
# Disable the audio engine in the validation copy before Unity starts.
$audioPath = (Resolve-Path "$Destination/ProjectSettings/AudioManager.asset").Path
$audio = [IO.File]::ReadAllText($audioPath) -replace '(?m)^  m_DisableAudio: [^\r\n]+', '  m_DisableAudio: 1' -replace '(?m)^  m_Volume: [^\r\n]+', '  m_Volume: 0'
if ($audio -notmatch '(?m)^  m_DisableAudio: 1\r?$' -or $audio -notmatch '(?m)^  m_Volume: 0\r?$') { throw 'Could not disable validation audio.' }
[IO.File]::WriteAllText($audioPath, $audio)
Copy-Item "$root/Assets/Scripts" "$Destination/Assets/" -Recurse -Force
Copy-Item "$root/Assets/TextMesh Pro" "$Destination/Assets/" -Recurse -Force
Copy-Item "$root/Assets/Editor/CarPanelInkBuilder.cs*" "$Destination/Assets/Editor/" -Force
Copy-Item "$PSScriptRoot/CarInnerShadingValidation.cs" "$Destination/Assets/Editor/" -Force
Copy-Item "$PSScriptRoot/CarBodyFormsValidation.cs" "$Destination/Assets/Editor/" -Force
if ($IncludeFenderFinish) {
    Copy-Item "$root/Assets/Editor/FenderFinishAuthoring.cs*" "$Destination/Assets/Editor/" -Force
    Copy-Item "$PSScriptRoot/FenderFinishValidation.cs" "$Destination/Assets/Editor/" -Force
}

$index = @{}
foreach ($meta in Get-ChildItem "$root/Assets" -Filter *.meta -Recurse) {
    $text = [IO.File]::ReadAllText($meta.FullName)
    if ($text -match '(?m)^guid: ([0-9a-f]{32})') {
        $index[$Matches[1]] = $meta.FullName.Substring(0, $meta.FullName.Length - 5)
    }
}
$queue = [Collections.Generic.Queue[string]]::new()
foreach ($folder in @('Assets/Prefab/Cars', 'Assets/Shaders', 'Assets/Settings', 'Assets/Resources/Garage')) {
    foreach ($file in Get-ChildItem "$root/$folder" -File -Recurse | Where-Object { $_.Extension -ne '.meta' }) {
        $queue.Enqueue($file.FullName)
    }
}
foreach ($file in Get-ChildItem "$root/Assets/3D Models/Cars" -Filter '* - Inspection.prefab' -Recurse) {
    $queue.Enqueue($file.FullName)
}
$seen = [Collections.Generic.HashSet[string]]::new()
while ($queue.Count -gt 0) {
    $file = $queue.Dequeue()
    if (-not $seen.Add($file) -or -not (Test-Path $file -PathType Leaf)) { continue }
    $target = Join-Path $Destination $file.Substring($root.Length + 1)
    New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
    Copy-Item $file $target -Force
    if (Test-Path "$file.meta") { Copy-Item "$file.meta" "$target.meta" -Force }
    $text = ''
    if ([IO.Path]::GetExtension($file) -in @('.prefab', '.mat', '.asset', '.shader', '.cs')) {
        $text = [IO.File]::ReadAllText($file)
    }
    if (Test-Path "$file.meta") { $text += [IO.File]::ReadAllText("$file.meta") }
    foreach ($match in [regex]::Matches($text, 'guid: ([0-9a-f]{32})')) {
        if ($index.ContainsKey($match.Groups[1].Value)) { $queue.Enqueue($index[$match.Groups[1].Value]) }
    }
}
Write-Output "Prepared inner-shading validation: $Destination ($($seen.Count) dependency assets)."
