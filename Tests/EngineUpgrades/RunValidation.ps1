param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/engine-upgrades-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../Underglow/PrepareValidation.ps1" -Destination $Destination
Copy-Item "$PSScriptRoot/UnityEngineUpgradeValidation.cs" "$Destination/Assets/Editor/" -Force
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') {
    throw 'Refusing to launch Unity without project-level audio disabled.'
}
$arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityEngineUpgradeValidation.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/EngineValidation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Validation failed; see $Destination/EngineValidation.log" }
Get-Content "$Destination/EngineUpgradeValidation.result"
Copy-Item "$Destination/EngineUpgradeValidation.result" "$PSScriptRoot/ValidationResult.txt" -Force
foreach ($image in @('Engine-Garage', 'Engine-Default', 'Engine-Turbo')) {
    Copy-Item "$Destination/$image.png" "$PSScriptRoot/$image.png" -Force
}
