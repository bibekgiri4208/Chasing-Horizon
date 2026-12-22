param([string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/underglow-validation")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
New-Item -ItemType Directory -Path "$Destination/Assets/Editor","$Destination/ProjectSettings","$Destination/Packages" -Force | Out-Null
Copy-Item "$root/Packages/*" "$Destination/Packages/" -Force
Copy-Item "$root/ProjectSettings/*" "$Destination/ProjectSettings/" -Force
$audioPath = "$Destination/ProjectSettings/AudioManager.asset"
$audio = [IO.File]::ReadAllText($audioPath).Replace('m_DisableAudio: 0', 'm_DisableAudio: 1').Replace('m_Volume: 1', 'm_Volume: 0')
[IO.File]::WriteAllText($audioPath, $audio)
Copy-Item "$root/Assets/Scripts" "$Destination/Assets/" -Recurse -Force
Copy-Item "$root/Assets/Editor" "$Destination/Assets/" -Recurse -Force
foreach ($script in @('UnityUnderglowValidation.cs', 'UnityUnderglowShadowValidation.cs')) {
    Copy-Item "$PSScriptRoot/$script" "$Destination/Assets/Editor/" -Force
}
$index = @{}
foreach ($meta in Get-ChildItem "$root/Assets" -Filter *.meta -Recurse) {
    $text = [IO.File]::ReadAllText($meta.FullName)
    if ($text -match '(?m)^guid: ([0-9a-f]{32})') { $index[$Matches[1]] = $meta.FullName.Substring(0, $meta.FullName.Length - 5) }
}
$queue = [Collections.Generic.Queue[string]]::new()
foreach ($file in Get-ChildItem "$root/Assets/Scenes" -Filter *.unity) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets/Prefab/Cars" -Filter *.prefab) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets/Settings" -File | Where-Object { $_.Extension -ne '.meta' }) { $queue.Enqueue($file.FullName) }
foreach ($file in Get-ChildItem "$root/Assets" -Recurse -File | Where-Object {
    ($_.FullName -match '\\Resources\\' -and $_.Extension -ne '.meta') -or $_.Extension -in @('.shader','.cginc','.hlsl','.compute')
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
Write-Output "Prepared silent disposable underglow validation project ($($seen.Count) dependency assets)."
