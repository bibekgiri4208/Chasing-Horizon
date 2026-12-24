param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/touge-downhill-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe',
    [switch]$CompareMeadows
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/PrepareValidation.ps1" -Destination $Destination
Copy-Item "$PSScriptRoot/TougePlayerBenchmark.cs" "$Destination/Assets/" -Force
$arguments = @('-batchmode', '-noaudio', '-nographics', '-quit', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'TougePlayerBenchmark.Build', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '-PlayerBuild.log"'))
$build = Start-Process $Unity -ArgumentList $arguments -Wait -PassThru
if ($build.ExitCode -ne 0) { throw "Build failed; see $Destination-PlayerBuild.log" }
$player = "$Destination/TougePlayer"
Remove-Item "$player/TougeBenchmark.txt" -ErrorAction SilentlyContinue
$playerArgs = @(
    '-noaudio','-force-d3d11','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080',
    '-logFile','Benchmark.log','--touge-benchmark')
if ($CompareMeadows) { $playerArgs += '--compare-meadows' }
$process = Start-Process "$player/Touge.exe" -WorkingDirectory $player -ArgumentList $playerArgs -PassThru
if (-not $process.WaitForExit(180000)) { $process.Kill(); throw "Timeout; see $player/Benchmark.log" }
if ($process.ExitCode -ne 0) { throw "Benchmark failed; see $player/Benchmark.log" }
Get-Content "$player/TougeBenchmark.txt"
