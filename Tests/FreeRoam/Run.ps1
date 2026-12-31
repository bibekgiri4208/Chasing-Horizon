param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/HorizonRoamQA",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe',
    [switch]$Development,
    [switch]$Garage,
    [switch]$Audio,
    [switch]$Lap,
    [switch]$Water,
    [switch]$Lighting,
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
$argsList="-batchmode -noaudio -nographics -quit -projectPath `"$Destination`" -executeMethod IslandDrive.Build -job-worker-count 4 -logFile `"$Destination/build.log`""
if ($Development) { $argsList+=' --development' }
$build=Start-Process $Unity -ArgumentList $argsList -Wait -PassThru
if ($build.ExitCode) { Get-Content "$Destination/build.log" -Tail 50; throw 'Build failed.' }
if (Select-String -Quiet -Path "$Destination/build.log" -Pattern "Shader error in 'Chasing Horizon/Harbour Joinery'") {
    throw "Harbour material failed to compile: $Destination/build.log"
}
$player="$Destination/IslandPlayer"
$options='-force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile Drive.log --drive'
if ($Audio) { $options+=' --audio' } else { $options+=' -noaudio' }
if ($Garage) { $options+=' --garage' }
if ($Lap) { $options+=' --lap' }
if ($Water) { $options+=' --water' }
if ($Lighting) { $options+=' --lighting' }
if ($Architecture) { $options+=' --architecture' }
if ($Captures) { $options+=' --captures' }
$process=Start-Process "$player/Island.exe" -WorkingDirectory $player -PassThru -ArgumentList $options
# The full coastal lap adds about 170 seconds to the ten-car run.
$timeoutSeconds = if ($Lap -and $Garage) { 720 } else { 510 }
if (!$process.WaitForExit($timeoutSeconds * 1000)) { $process.Kill(); throw "Player timed out: $player/Drive.log" }
Get-Content "$player/Results.txt"
if ($process.ExitCode) { throw "Driving validation failed: $player/Drive.log" }
if (Select-String -Quiet -Path "$player/Drive.log" -Pattern 'Exception:|Shader error|Error loading|The referenced script .*missing|incomplete wheel contact') {
    throw "Player log contains errors: $player/Drive.log"
}
