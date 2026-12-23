param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/drift-wheel-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../Underglow/PrepareValidation.ps1" -Destination $Destination
Copy-Item "$PSScriptRoot/Unity*Validation.cs", "$PSScriptRoot/UnityFactoryWheelInspection.cs" "$Destination/Assets/Editor/" -Force
$arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
    '-executeMethod', 'UnityDriftWheelValidation.Run', '-job-worker-count', '2',
    '-logFile', ('"' + $Destination + '/AdditionalWheelValidation.log"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Validation failed; see $Destination/AdditionalWheelValidation.log" }
Get-Content "$Destination/DriftWheelFitment.result"
Get-Content "$Destination/DriftWheelValidation.result"
