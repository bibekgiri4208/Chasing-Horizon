param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/underglow-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/PrepareValidation.ps1" -Destination $Destination
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') {
    throw 'Refusing to launch Unity without project-level audio disabled.'
}
$arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityUnderglowValidation.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/Validation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Validation failed; see $Destination/Validation.log" }
Get-Content "$Destination/UnderglowValidation.result"
Copy-Item "$Destination/UnderglowValidation.result" "$PSScriptRoot/ValidationResult.txt" -Force
foreach ($color in @('Off', 'White', 'Cyan', 'Pink', 'Gold', 'Green')) {
    Copy-Item "$Destination/Underglow-$color.png" "$PSScriptRoot/Underglow-$color.png" -Force
}
$arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityUnderglowShadowValidation.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/ShadowValidation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Shadow validation failed; see $Destination/ShadowValidation.log" }
Get-Content "$Destination/UnderglowShadows.result"
Copy-Item "$Destination/UnderglowShadows.result" "$PSScriptRoot/ShadowValidationResult.txt" -Force
