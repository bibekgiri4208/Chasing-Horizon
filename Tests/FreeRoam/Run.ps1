param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/HorizonRoamQA",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe',
    [switch]$Development,
    [switch]$Garage,
    [switch]$Audio,
    [switch]$Lap,
    [switch]$Water,
    [switch]$Lighting,
    [switch]$PlayMode,
    [switch]$Markings,
    [switch]$Architecture,
    [switch]$Captures
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$Destination=[IO.Path]::GetFullPath($Destination).TrimEnd('\')
if ($Destination -eq $root -or $Destination.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use an isolated validation project outside the source tree.'
}
if (Test-Path "$Destination/Temp/UnityLockfile") { throw 'Validation project already open.' }
if ((Test-Path "$Destination/Assets") -and !(Test-Path "$Destination/Assets/IslandDrive.cs")) {
    throw 'Choose an empty directory or an existing IslandDrive validation project.'
}
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
foreach ($dir in 'Assets','Packages','ProjectSettings') {
    robocopy "$root/$dir" "$Destination/$dir" /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Failed to copy $dir" }
}
Copy-Item "$PSScriptRoot/IslandDrive.cs" "$Destination/Assets/" -Force
if ($PlayMode) {
    # The interactive editor draws a real Game view. Batch mode and a
    # standalone player have different rendering and frame pacing costs.
    if (Test-Path "$Destination/Results.txt") { Remove-Item "$Destination/Results.txt" }
    $argsList="-projectPath `"$Destination`" -executeMethod IslandDrive.EditorDrive -logFile `"$Destination/editor-drive.log`" --editor-drive"
    if ($Markings) { $argsList+=' --markings' }
    $editor=Start-Process $Unity -ArgumentList $argsList -PassThru
    if (!$editor.WaitForExit(240000)) { $editor.Kill(); throw "Editor timed out: $Destination/editor-drive.log" }
    if (Test-Path "$Destination/Results.txt") { Get-Content "$Destination/Results.txt" }
    if ($editor.ExitCode -or !(Test-Path "$Destination/Results.txt") -or
        !(Select-String -Quiet -Path "$Destination/Results.txt" -Pattern '^PASS High-speed wheel support') -or
        (Select-String -Quiet -Path "$Destination/editor-drive.log" -Pattern 'Exception:|Shader error|error CS\d+|incomplete wheel contact')) {
        throw "Play Mode failed: $Destination/editor-drive.log"
    }
    return
}
$argsList="-batchmode -noaudio -nographics -quit -projectPath `"$Destination`" -executeMethod IslandDrive.Build -job-worker-count 4 -logFile `"$Destination/build.log`""
if ($Development) { $argsList+=' --development' }
$build=Start-Process $Unity -ArgumentList $argsList -Wait -PassThru
if ($build.ExitCode) { Get-Content "$Destination/build.log" -Tail 50; throw 'Build failed.' }
if (Select-String -Quiet -Path "$Destination/build.log" -Pattern "Shader error in '(Hidden/)?Chasing Horizon/(Harbour Joinery|Island road|Alpine Atmosphere)'") {
    throw "Harbour, road or camera shader failed to compile: $Destination/build.log"
}
$player="$Destination/IslandPlayer"
$options='-force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile Drive.log --drive'
if ($Audio) { $options+=' --audio' } else { $options+=' -noaudio' }
if ($Garage) { $options+=' --garage' }
if ($Lap) { $options+=' --lap' }
if ($Water) { $options+=' --water' }
if ($Lighting) { $options+=' --lighting' }
if ($Architecture) { $options+=' --architecture' }
if ($Markings) { $options+=' --markings' }
if ($Captures) { $options+=' --captures' }
$process=Start-Process "$player/Island.exe" -WorkingDirectory $player -PassThru -ArgumentList $options
# Allow for ten scene reloads, full stops and the optional audio/capture work.
$timeoutSeconds = if ($Garage) { 630 } else { 510 }
if ($Lap -and $Garage) { $timeoutSeconds += 170 }
if (!$process.WaitForExit($timeoutSeconds * 1000)) { $process.Kill(); throw "Player timed out: $player/Drive.log" }
Get-Content "$player/Results.txt"
if ($process.ExitCode) { throw "Driving validation failed: $player/Drive.log" }
if (Select-String -Quiet -Path "$player/Drive.log" -Pattern 'Exception:|Shader error|Error loading|The referenced script .*missing|incomplete wheel contact') {
    throw "Player log contains errors: $player/Drive.log"
}
