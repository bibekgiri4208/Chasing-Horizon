# Original, deterministic hollow-plastic clonk: no third-party recordings.
param([string]$Output = "$PSScriptRoot/../../Assets/Audio/Pole Impact.wav")
$ErrorActionPreference = 'Stop'
$rate = 44100
$count = [int]($rate * .32)
$samples = [double[]]::new($count)
$random = [Random]::new(61423)
$low = 0.0
$peak = 0.0
$mean = 0.0
for ($i = 0; $i -lt $count; $i++) {
    $t = $i / [double]$rate
    $noise = $random.NextDouble() * 2 - 1
    $low += .22 * ($noise - $low)
    $attack = 1 - [Math]::Exp(-$t * 7000)
    $thud = .55 * [Math]::Sin(2 * [Math]::PI * (180 * $t + 1.1 * (1 - [Math]::Exp(-16 * $t)))) * [Math]::Exp(-20 * $t)
    $shell = .20 * [Math]::Sin(2 * [Math]::PI * 480 * $t) * [Math]::Exp(-30 * $t) +
        .14 * [Math]::Sin(2 * [Math]::PI * 910 * $t) * [Math]::Exp(-42 * $t)
    $clack = .34 * ($noise - .6 * $low) * [Math]::Exp(-65 * $t)
    $rattle = 0.0
    foreach ($delay in @(.026, .058)) {
        if ($t -ge $delay) { $rattle += .10 * $noise * [Math]::Exp(-($t - $delay) / .009) }
    }
    $fade = [Math]::Min(1, ($count - 1 - $i) / ($rate * .04))
    $samples[$i] = [Math]::Tanh(($thud + $shell + $clack + $rattle) * 1.3) * $attack * $fade
    $mean += $samples[$i]
}
$mean /= $count
for ($i = 0; $i -lt $count; $i++) {
    $fade = [Math]::Min(1, $i / ($rate * .0005)) * [Math]::Min(1, ($count - 1 - $i) / ($rate * .012))
    $samples[$i] = ($samples[$i] - $mean) * $fade
    $peak = [Math]::Max($peak, [Math]::Abs($samples[$i]))
}
$path = [IO.Path]::GetFullPath($Output)
$writer = [IO.BinaryWriter]::new([IO.File]::Create($path))
try {
    $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF'))
    $writer.Write([int](36 + $count * 2))
    $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
    $writer.Write([int]16)
    $writer.Write([int16]1)
    $writer.Write([int16]1)
    $writer.Write([int]$rate)
    $writer.Write([int]($rate * 2))
    $writer.Write([int16]2)
    $writer.Write([int16]16)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('data'))
    $writer.Write([int]($count * 2))
    for ($i = 0; $i -lt $count; $i++) {
        $writer.Write([int16][Math]::Round($samples[$i] / $peak * .8 * 32767))
    }
} finally { $writer.Dispose() }
Write-Output "Wrote original 0.32 s / 44.1 kHz mono PCM impact: $path"
