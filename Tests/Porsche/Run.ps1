param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/porsche-gt-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe',
    [ValidateSet('Build','Repair','Hood','Runtime')][string]$Phase = 'Runtime'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
if (-not (Test-Path "$Destination/Assets")) { throw 'Run Prepare.ps1 first.' }
if (-not (Test-Path "$Destination/Assets/TextMesh Pro/Resources/TMP Settings.asset")) { throw 'Missing TMP essential resources; rerun Prepare.ps1.' }
$audio = [IO.File]::ReadAllText("$Destination/ProjectSettings/AudioManager.asset")
if ($audio -notmatch 'm_DisableAudio: 1' -or $audio -notmatch 'm_Volume: 0') { throw 'Audio must be disabled.' }
Copy-Item "$root/Assets/Scripts/PorscheBodyKit*" "$Destination/Assets/Scripts/" -Force
Copy-Item "$root/Assets/Scripts/UI/GarageBodyKit.cs" "$Destination/Assets/Scripts/UI/" -Force
Copy-Item "$root/Assets/Editor/Porsche*" "$Destination/Assets/Editor/" -Force
$method = switch ($Phase) {
    'Build' { 'PorscheWidebodyAuthoring.Build' }
    'Repair' { 'PorscheWidebodyAuthoring.RepairBumperGlassAndExhaust' }
    'Hood' { 'PorscheWidebodyAuthoring.RepairHoodVents' }
    'Runtime' { 'PorscheBodyKitValidation.Run' }
}
$log = "$Destination-$Phase.log"
$arguments = @('-batchmode','-noaudio','-projectPath',('"' + $Destination + '"'),
    '-executeMethod',$method,'-job-worker-count','2','-logFile',('"' + $log + '"'))
if ($Phase -ne 'Runtime') { $arguments += '-quit' }
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "$Phase failed with $($process.ExitCode); see $log" }
if ($Phase -eq 'Repair' -or $Phase -eq 'Hood') {
    $captureArguments = @('-batchmode','-noaudio','-projectPath',('"' + $Destination + '"'),
        '-executeMethod','PorscheWidebodyAuthoring.CaptureRepairedViews','-quit','-job-worker-count','2',
        '-logFile',('"' + $Destination + '-RepairViews.log"'))
    $capture = Start-Process -FilePath $Unity -ArgumentList $captureArguments -Wait -PassThru
    if ($capture.ExitCode -ne 0) { throw 'Repaired inspection captures failed.' }
}
$result = switch ($Phase) {
    'Build' { 'PorscheArt.result' }
    'Repair' { 'PorscheRepair.result' }
    'Hood' { 'PorscheHoodVents.result' }
    'Runtime' { 'PorscheRuntime.result' }
}
if (-not (Test-Path "$Destination/Library/$result")) { throw "Missing $result; see $log" }
if ([IO.File]::ReadAllText("$Destination/Library/$result") -notmatch '^PASS:') { throw "$result did not report PASS; see $log" }
Get-Content "$Destination/Library/$result"
