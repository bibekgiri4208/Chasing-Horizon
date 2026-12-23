$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$culture = [Globalization.CultureInfo]::InvariantCulture
$fields = @('distance','height','lookHeight','lookAhead','motionStrength','baseFieldOfView','fastFieldOfView')
$alpine = [IO.File]::ReadAllText("$root/Assets/Scenes/Alpine Endless.unity")
$touge = [IO.File]::ReadAllText("$root/Assets/Scenes/Touge Downhill.unity")
$builder = [IO.File]::ReadAllText("$root/Assets/Editor/TougeDownhillBuilder.cs")
function CameraValue([string]$text, [string]$field) {
    $block = [regex]::Match($text, '(?ms)^  m_EditorClassIdentifier: Assembly-CSharp::RacingChaseCamera\r?\n(.*?)(?=^---)')
    if (-not $block.Success) { throw 'Missing chase camera.' }
    $value = [regex]::Match($block.Groups[1].Value, "(?m)^  ${field}: ([0-9.]+)\r?$")
    if (-not $value.Success) { throw "Missing camera field $field" }
    return [double]::Parse($value.Groups[1].Value, $culture)
}
foreach ($field in $fields) {
    $expected = switch ($field) {
        'distance' { 3.4 }
        'height' { 1.4 }
        default { CameraValue $alpine $field }
    }
    if ((CameraValue $touge $field) -ne $expected) { throw "Touge $field differs from the authored framing." }
    $pattern = 'FindProperty\("' + [regex]::Escape($field) + '"\)\.floatValue = ([0-9.]+)f?;'
    $authored = [regex]::Match($builder, $pattern)
    if (-not $authored.Success -or [double]::Parse($authored.Groups[1].Value, $culture) -ne $expected) {
        throw "Rebuild would overwrite close camera field $field."
    }
}
if ($touge -notmatch '(?m)^  field of view: 60\r?$') { throw 'Saved camera FOV differs from close framing.' }
Write-Output 'PASS: Touge scene and rebuild settings match the authored close framing across all seven camera fields; saved FOV is 60.'
