param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/chasing-horizon-alpine-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path "$Destination/Assets/Editor/AlpineBatchValidation.cs")) {
    & "$PSScriptRoot/PrepareValidation.ps1" -Destination $Destination
}
$arguments = @(
    '-batchmode', '-noaudio', '-nographics', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'AlpineBatchValidation.Begin', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '.log"')
)
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru -Wait
if (Test-Path "$Destination/ValidationResult.txt") { Get-Content "$Destination/ValidationResult.txt" }
if ($process.ExitCode -ne 0) { throw "Isolated Unity validation exited with $($process.ExitCode). See $Destination.log" }
