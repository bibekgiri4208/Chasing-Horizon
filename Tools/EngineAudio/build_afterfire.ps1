# Original exhaust transients. No source samples or external tools required.
param([string]$Output = "$PSScriptRoot/../../Assets/Audio")
$ErrorActionPreference = 'Stop'
$rate = 48000
function Write-Burst($name, $seed, $duration, $pitch, $pulses) {
    $random = [Random]::new($seed)
    $n = [int]($duration * $rate)
    $wave = [double[]]::new($n)
    foreach ($pulse in $pulses) {
        $start = [int]($pulse[0] * $rate)
        $power = $pulse[1]
        $hz = $pitch * (.92 + $random.NextDouble() * .16)
        $low = $mid = $upper = 0.0
        for ($i = $start; $i -lt $n; $i++) {
            $t = ($i - $start) / $rate
            $noise = 2 * $random.NextDouble() - 1
            $upper += .59 * ($noise - $upper)
            $mid += .18 * ($upper - $mid)
            $low += .042 * ($mid - $low)
            # Steep pressure front, rarefaction, then a rough, rapidly
            # falling pipe resonance as the hot gas expands at the outlet.
            $front = (1 - 3400 * $t) * [Math]::Exp(-1730 * $t)
            $phase = 2 * [Math]::PI * ($hz * $t + .46 * (1 - [Math]::Exp(-200 * $t)))
            $body = (.65 * [Math]::Sin($phase) + .29 * [Math]::Sin(2.41 * $phase)) * [Math]::Exp(-64 * $t)
            $crack = 1.2 * ($upper - $mid) * [Math]::Exp(-255 * $t)
            $gas = (1.7 * $mid + 2.9 * $low) * [Math]::Exp(-43 * $t)
            $wave[$i] += $power * (1 - [Math]::Exp(-15000 * $t)) * (1.6 * $front + $body + $crack + $gas)
        }
    }
    # Reflections in the pipe and off the road, with high-frequency losses.
    $dc = $echo = $peak = $energy = 0.0
    for ($i = 0; $i -lt $n; $i++) {
        $x = $wave[$i]
        if ($i -gt 972) {
            $echo += .21 * (.30 * $wave[$i-972] - .22 * $wave[$i-411] - $echo)
            $x += $echo
        }
        $x = [Math]::Tanh(1.8 * $x)
        $dc += .005 * ($x - $dc)
        $wave[$i] = ($x - $dc) * [Math]::Min(1.0, ($n-1-$i) / 1100.0)
        $peak = [Math]::Max($peak, [Math]::Abs($wave[$i]))
        $energy += $wave[$i] * $wave[$i]
    }
    $path = [IO.Path]::GetFullPath("$Output/$name.wav")
    $w = [IO.BinaryWriter]::new([IO.File]::Create($path))
    try {
        $w.Write([Text.Encoding]::ASCII.GetBytes('RIFF'))
        $w.Write([int](36 + $n * 2))
        $w.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
        $w.Write([int]16)
        $w.Write([int16]1)
        $w.Write([int16]1)
        $w.Write([int]$rate)
        $w.Write([int]($rate * 2))
        $w.Write([int16]2)
        $w.Write([int16]16)
        $w.Write([Text.Encoding]::ASCII.GetBytes('data'))
        $w.Write([int]($n * 2))
        foreach ($x in $wave) { $w.Write([int16][Math]::Round(32767 * .89 * $x / $peak)) }
    } finally { $w.Dispose() }
    '{0}: {1} samples, RMS {2:F3}' -f $name,$n,([Math]::Sqrt($energy/$n)*.89/$peak)
}

Write-Burst 'Afterfire Shift' 3759 .185 124 @(@(0, 1), @(.0068, .48), @(.0173, .23))
Write-Burst 'Afterfire Lift' 7812 .275 96 @(@(0, .83), @(.013, .32), @(.066, .46), @(.091, .16))
