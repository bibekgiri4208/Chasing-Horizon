param(
    [string]$OutputDirectory = "$PSScriptRoot/../../Temp/AlpineCompile",
    [switch]$IncludeValidation
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $output -Force | Out-Null
$compiler = 'D:\Unity Editor\6000.7.0f1\Editor\Data\DotNetSdk\sdk\10.0.303\Roslyn\bincore\csc.dll'
$dotnet = 'D:\Unity Editor\6000.7.0f1\Editor\Data\DotNetSdk\dotnet.exe'
foreach ($assembly in @('Assembly-CSharp', 'Assembly-CSharp-Editor')) {
    [xml]$project = Get-Content "$root/$assembly.csproj" -Raw
    $arguments = [Collections.Generic.List[string]]::new()
    $arguments.Add('/nologo')
    $arguments.Add('/target:library')
    $arguments.Add('/langversion:9')
    $arguments.Add('/nostdlib+')
    $arguments.Add('/unsafe+')
    $arguments.Add("/out:`"$output/$assembly.dll`"")
    $constants = @($project.Project.PropertyGroup.DefineConstants | Where-Object { $_ })[0]
    $arguments.Add("/define:$constants")
    foreach ($reference in $project.SelectNodes('//Reference/HintPath')) {
        $path = $reference.InnerText
        if (-not [IO.Path]::IsPathRooted($path)) { $path = Join-Path $root $path }
        if ($path.EndsWith('Assembly-CSharp.dll')) { $path = "$output/Assembly-CSharp.dll" }
        if (Test-Path $path) { $arguments.Add("/reference:`"$path`"") }
    }
    if ($assembly -eq 'Assembly-CSharp') {
        $sources = Get-ChildItem "$root/Assets/Scripts" -Recurse -Filter *.cs
        $sources += Get-Item "$root/Assets/TutorialInfo/Scripts/Readme.cs"
    } else {
        $arguments.Add("/reference:`"$output/Assembly-CSharp.dll`"")
        $sources = Get-ChildItem "$root/Assets/Editor" -Filter *.cs
        $sources += Get-Item "$root/Assets/TutorialInfo/Scripts/Editor/ReadmeEditor.cs"
        if ($IncludeValidation) { $sources += Get-ChildItem $PSScriptRoot -Filter *.cs }
    }
    foreach ($file in $sources) { $arguments.Add("`"$($file.FullName)`"") }
    $response = "$output/$assembly.rsp"
    [IO.File]::WriteAllLines($response, $arguments)
    & $dotnet $compiler "@$response"
    if ($LASTEXITCODE -ne 0) { throw "$assembly compilation failed." }
}
Write-Output 'Runtime and editor C# compilation passed.'
