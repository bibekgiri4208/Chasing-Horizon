param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/body-momentum-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../Underglow/PrepareValidation.ps1" -Destination $Destination
Copy-Item "$PSScriptRoot/UnityBodyMomentumChecks.cs" "$Destination/Assets/Editor/" -Force
Copy-Item "$PSScriptRoot/../Suspension/UnitySuspensionChecks.cs" "$Destination/Assets/Editor/" -Force
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') {
    throw 'Refusing to launch Unity without project-level audio disabled.'
}
$arguments = @('-batchmode', '-nographics', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityBodyMomentumChecks.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/BodyMomentumValidation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Validation failed; see $Destination/BodyMomentumValidation.log and result files." }
Get-Content "$Destination/BodyMomentumResult.txt"
Copy-Item "$Destination/BodyMomentumResult.txt" "$PSScriptRoot/ValidationResult.txt" -Force
Copy-Item "$Destination/SuspensionResult.txt" "$PSScriptRoot/SuspensionRegression.txt" -Force
