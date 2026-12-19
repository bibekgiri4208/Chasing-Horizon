param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/tunes-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../Underglow/PrepareValidation.ps1" -Destination $Destination
Copy-Item "$PSScriptRoot/UnityTunesValidation.cs" "$Destination/Assets/Editor/" -Force
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') {
    throw 'Refusing to launch Unity without project-level audio disabled.'
}
$arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityTunesValidation.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/TunesValidation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Validation failed; see $Destination/TunesValidation.log" }
Get-Content "$Destination/TunesValidation.result"
Copy-Item "$Destination/TunesValidation.result" "$PSScriptRoot/ValidationResult.txt" -Force
foreach ($tune in @('Default', 'Drift')) {
    Copy-Item "$Destination/Tunes-$tune.png" "$PSScriptRoot/Tunes-$tune.png" -Force
}
