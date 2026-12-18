param(
    [string]$Unity = "D:\Unity Editor\6000.7.0f1\Editor\Unity.exe",
    [string]$Destination = ""
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if (-not $Destination) {
    $Destination = Join-Path $env:LOCALAPPDATA ("Temp\opencode\engine-audio-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
}
if (Test-Path $Destination) { throw "Use a fresh destination; existing files will not be overwritten." }
New-Item -ItemType Directory -Path "$Destination\Assets\Scripts", "$Destination\Assets\Editor", "$Destination\ProjectSettings", "$Destination\Packages" | Out-Null
foreach ($name in @("CarEngineAudio", "EngineAudioProfile", "ArcadeCarController", "ArcadePowertrain", "RacingChaseCamera", "TireSkidMarks")) {
    Copy-Item "$root\Assets\Scripts\$name.cs*" "$Destination\Assets\Scripts"
}
Copy-Item "$root\Assets\Scripts\Alpine\AlpineRoadsidePost.cs*" "$Destination\Assets\Scripts"
Copy-Item "$root\Assets\Audio" "$Destination\Assets" -Recurse
Copy-Item "$root\Tests\EngineAudio\UnityEngineAudioChecks.cs" "$Destination\Assets\Editor"
Copy-Item "$root\Assets\Editor\EngineAudioAuthoring.cs*" "$Destination\Assets\Editor"
Copy-Item "$root\ProjectSettings\ProjectVersion.txt" "$Destination\ProjectSettings"
Copy-Item "$root\Packages\*.json" "$Destination\Packages"
$log = Join-Path $Destination "validation.log"
$process = Start-Process -FilePath $Unity -ArgumentList @("-batchmode", "-nographics", "-projectPath", "`"$Destination`"", "-executeMethod", "UnityEngineAudioChecks.Run", "-logFile", "`"$log`"") -Wait -PassThru
Write-Output "Unity exit: $($process.ExitCode); project: $Destination"
$result = Join-Path $Destination "EngineAudioResult.txt"
if (Test-Path $result) { Get-Content $result | Select-Object -Last 28 }
if ($process.ExitCode -ne 0) { Get-Content $log -Tail 70; exit $process.ExitCode }
