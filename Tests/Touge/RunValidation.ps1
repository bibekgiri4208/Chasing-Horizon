param(
    [string]$Destination = "$env:LOCALAPPDATA/Temp/opencode/touge-downhill-validation",
    [string]$Unity = 'D:\Unity Editor\6000.7.0f1\Editor\Unity.exe',
    [switch]$ArtOnly,
    [switch]$LayoutOnly
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/PrepareValidation.ps1" -Destination $Destination
$tests = if ($LayoutOnly) { @('LayoutOnly') } elseif ($ArtOnly) { @('BuildAndValidate') } else { @('BuildAndValidate','Runtime') }
foreach ($test in $tests) {
    $arguments = @('-batchmode', '-noaudio', '-projectPath', ('"' + $Destination + '"'),
        '-executeMethod', "TougeDownhillValidation.$test", '-job-worker-count', '2',
        '-logFile', ('"' + $Destination + '-' + $test + '.log"'))
    if ($test -eq 'Runtime' -or $LayoutOnly) { $arguments += '-nographics' }
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$test failed; see $Destination-$test.log" }
}
New-Item -ItemType Directory -Path "$PSScriptRoot/Captures" -Force | Out-Null
Copy-Item "$Destination/Captures/*" "$PSScriptRoot/Captures/" -Force
$reports = @('TougeLayoutResult.txt')
if (-not $LayoutOnly) { $reports += 'TougeAuthoringResult.txt','TougeForestOptimization.txt','TougeVergeVegetation.txt','TougeFinishPaddock.txt' }
if (-not $ArtOnly -and -not $LayoutOnly) { $reports += 'TougeRuntimeResult.txt' }
foreach ($report in $reports) {
    Copy-Item "$Destination/$report" "$PSScriptRoot/" -Force
    Get-Content "$Destination/$report"
}
