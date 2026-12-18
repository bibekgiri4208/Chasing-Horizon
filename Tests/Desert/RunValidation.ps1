param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/desert-dune-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/PrepareValidation.ps1" -Destination $Destination
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') {
    throw 'Refusing to launch Unity: test audio is not disabled.'
}
foreach ($test in @('BuildAndValidate', 'Runtime')) {
    $arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
        '-executeMethod', "DesertDuneValidation.$test", '-job-worker-count', '2',
        '-logFile', ('"' + $Destination + '-' + $test + '.log"'))
    if ($test -eq 'Runtime') { $arguments += '-nographics' }
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$test failed; see $Destination-$test.log" }
}
Get-Content "$Destination/AuthoringResult.txt","$Destination/RuntimeResult.txt"
New-Item -ItemType Directory -Path "$PSScriptRoot/Captures" -Force | Out-Null
Copy-Item "$Destination/Captures/*" "$PSScriptRoot/Captures/" -Force
foreach ($result in @('AuthoringResult.txt','LayoutResult.txt','RuntimeResult.txt')) {
    Copy-Item "$Destination/$result" "$PSScriptRoot/$result" -Force
}
