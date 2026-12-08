# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
#
# F7.7/F7.7B: physical test kit for modest hardware (ROG Ally X). Runs t4native.exe on fixed routes and keeps only timings,
# counters and machine telemetry (no picture, no sound, no game data) in results\<label>\, zipped as results_<label>.zip.
#   medir.cmd -Iso "D:\Tekken 4.iso" -Label turbo                (once per power profile)
#   medir.cmd -Iso "D:\Tekken 4.iso" -Label turbo -Rondas 3      (three alternating rounds, for A/B comparisons)
#   medir.cmd -Iso "D:\Tekken 4.iso" -Label turbo -Ventana       (in a window instead of full screen)
# F7.9: with t4native_base.exe in the kit (make_ally_kit.py --base), 480p_max and 480p_ritmo also run on that reference build,
# alternating in the same session (480p_max_base, 480p_ritmo_base), then pal50_ritmo; 480p_libre and 480p_hilo are left out.
# The game's executable is read from the user's own disc image (mounted read-only, then unmounted) and checked by hash.
# The label is what the user typed: it is kept apart from what the machine reports (system.json "medido", telemetry.csv).
param(
    [Parameter(Mandatory = $true)][string]$Iso,
    [Parameter(Mandatory = $true)][string]$Label,
    [int]$Frames = 2400,
    [int]$Rondas = 1,
    [switch]$Ventana,
    [switch]$Pulso,
    [switch]$Tridente,
    [switch]$Compas,
    [switch]$Nucleo,
    [switch]$Panoramico
)
# F9.1 (-Pulso): diagnosis of the frame drops on the device. Every run is the release candidate's engine on the 480p route
# at 60 Hz as played, except 480p_max (no window, no pacer: the capacity) and one thing switched per run: juego (audio,
# DRC, mailbox: as shipped), mudo (no audio), sindrc (fixed audio rate), vsync (fifo); the order rotates every round.
# Then 480p_perfil: as played, with the emulation and GS thread samplers (sampler.cpp) from guest frame 1900 (the fight).
# F9.2 (-Tridente): the experimental engine of "Tridente de Acero" compares its two architectures in the same session:
# 480p_juego (as played, VU1 on the emulation thread, like the RC2) against 480p_juego_vu (T4_VU_THREAD=1: VU1 on its own
# thread), then 480p_max against 480p_max_vu (no window, no pacer: the capacity, diagnostic). The order of each pair flips
# every round so that a battery draining or warming up does not favour either.
# F9.3 (-Compas): the experimental engine of "Compás de Acero", as played (480p, 60 Hz, audio), three ways in the same
# session, the order rotating every round: 480p_juego (sequential, like the RC2), 480p_juego_vu (Tridente: VU1 on its own
# thread) and 480p_juego_compas (Tridente + the GS thread woken at once on frame events, one high-resolution pacer sleep,
# the input read right before each frame and the VU thread notified on every post). No capacity runs: the 60 Hz limit is what is measured.
# F10 (-Nucleo): the experimental engine of "Núcleo de Acero", as played (480p, 60 Hz, audio): 480p_juego_compas (the final
# Compás) against 480p_juego_nucleo (Compás + IronGS's exact palette memos: COREGS_CLUT_DECODE_MEMO=1, COREGS_CORE2_PALETTE_KEY_MEMO=1), alternated:
# the order of the pair flips every round so that a battery draining or warming up does not favour either.
# F11 (-Panoramico): the four video modes of "Acero Panorámico 50", as played (Compás engine settings, audio, paced), the
# order rotating every round: 60_43 (480p, the original progressive mode: reference), 60_169 (480p, 16:9 Hor+), 50_43 (the
# game's PAL 50 Hz mode shown progressive, IN-548) and 50_169 (50p, 16:9). Each run also keeps the display mode Windows
# reports (resolution and refresh) when it starts: 50 Hz content on a 60/120 Hz panel is a pacing fact, not a failure.
if (@($Pulso, $Tridente, $Compas, $Nucleo, $Panoramico | Where-Object { $_ }).Count -gt 1) { throw "-Pulso, -Tridente, -Compas, -Nucleo, -Panoramico: only one" }
$ErrorActionPreference = 'Stop'
$kit = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $kit 't4native.exe'
$elf = Join-Path $kit 'cache\SCES_508.78'
$elfSha = '30CAF994EE029144A95C7DFA96FD5527B2D7A447F7951E054F4EAAE79158E5F4'
if ($Label -notmatch '^[A-Za-z0-9_.-]+$') { throw "Label: only letters, digits, _ . -" }
if ($Rondas -lt 1 -or $Rondas -gt 5) { throw "Rondas: 1 to 5" }
if (-not (Test-Path -LiteralPath $exe)) { throw "missing $exe" }
if (-not (Test-Path -LiteralPath $Iso)) { throw "missing disc image $Iso" }
$Iso = (Resolve-Path -LiteralPath $Iso).Path

# 1. The boot executable from the disc image (once)
if (-not (Test-Path -LiteralPath $elf)) {
    New-Item -ItemType Directory -Force (Split-Path $elf) | Out-Null
    $img = Get-DiskImage -ImagePath $Iso
    $mounted = $img.Attached
    if (-not $mounted) { $img = Mount-DiskImage -ImagePath $Iso -PassThru -Access ReadOnly }
    try {
        $letter = ($img | Get-Volume).DriveLetter
        Copy-Item -LiteralPath "$($letter):\SCES_508.78" $elf
    } finally {
        if (-not $mounted) { Dismount-DiskImage -ImagePath $Iso | Out-Null }
    }
}
if ((Get-FileHash -LiteralPath $elf -Algorithm SHA256).Hash -ne $elfSha) {
    Remove-Item -LiteralPath $elf
    throw 'the disc image is not the expected Tekken 4 (SCES-50878): executable hash differs'
}

# 2. Telemetry: Windows performance counters by their English names (any Windows language), about one sample a second.
# Power and temperature only where the machine exposes them; nothing is estimated.
Add-Type -Path (Join-Path $kit 'telemetria.cs')
$counters = @(
    '\Processor Information(_Total)\% Processor Performance', '\Processor Information(_Total)\Processor Frequency',
    '\Processor Information(_Total)\% Processor Utility', '\Processor Information(*)\% Processor Performance',
    '\Process(*)\% Processor Time|t4native', '\GPU Engine(*)\Utilization Percentage|PID',
    '\GPU Adapter Memory(*)\Dedicated Usage', '\GPU Adapter Memory(*)\Shared Usage',
    '\Thermal Zone Information(*)\High Precision Temperature', '\Power Meter(*)\Power', '\Energy Meter(*)\Power')
function Get-Battery {
    try {
        $b = Get-CimInstance -Namespace root/wmi -ClassName BatteryStatus -ErrorAction Stop | Select-Object -First 1
        if ($b) { return @{ online = [bool]$b.PowerOnline; discharging = [bool]$b.Discharging; discharge_mw = $b.DischargeRate; charge_mw = $b.ChargeRate; mv = $b.Voltage } }
    } catch {}
    return $null
}

# 3. The machine
$out = Join-Path $kit "results\$Label"
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$sys = [ordered]@{
    label = $Label
    label_nota = 'typed by the user: not a measurement (it does not prove the effective power limit)'
    date = (Get-Date).ToString('s')
    kit = (Get-Content -LiteralPath (Join-Path $kit 'kit.txt') -ErrorAction SilentlyContinue) -join ' '
    rondas = $Rondas
    pantalla = $(if ($Ventana) { 'window' } else { 'fullscreen' })
    medido = [ordered]@{
        cpu = "$($cpu.Name.Trim()), $($cpu.NumberOfCores)C/$($cpu.NumberOfLogicalProcessors)T, max $($cpu.MaxClockSpeed) MHz"
        cpu_max_mhz = $cpu.MaxClockSpeed
        gpu = @(Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.Name) (driver $($_.DriverVersion))" })
        ram_gb = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)
        os = (Get-CimInstance Win32_OperatingSystem | ForEach-Object { "$($_.Caption) $($_.Version)" })
        power_scheme = (((powercfg /getactivescheme) -join ' ') -replace '^[^:]*:\s*', '')  # GUID (name), without the localised label
        on_battery = [bool](Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Where-Object { $_.BatteryStatus -eq 1 })
        battery_pct = (Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1).EstimatedChargeRemaining
        battery = Get-Battery
        displays = @(Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution) @ $($_.CurrentRefreshRate) Hz" })
    }
}
$sys | ConvertTo-Json -Depth 4 | Set-Content -Encoding UTF8 (Join-Path $out 'system.json')

# 4. The runs: (name, input script, display, paced, audio, presentation thread)
#    480p_max: no window and no presentation (the most the machine does, without the display's limits)
#    480p_libre: shown, without the pacer; 480p_ritmo and pal50_ritmo: shown at the guest's rate with audio, as played
#    480p_hilo: 480p_ritmo with IronGS's presentation thread (COREGS_HW_PRESENT_THREAD=1, A/B of F7.7B: off by default)
$screen = $(if ($Ventana) { 'window' } else { 'fullscreen' })
$base = Join-Path $kit 't4native_base.exe'
$hasBase = Test-Path -LiteralPath $base
function Get-Runs([int]$round) {
    if ($Panoramico) {
        $compas = @{ T4_VU_THREAD = '1'; T4_GS_WAKE = '2'; T4_PACER = 'hr'; T4_POLL_LATE = '1'; T4_VU_WAKE = '1' }
        $w60 = $compas.Clone(); $w60['T4_ASPECT'] = '16:9'
        $p50 = $compas.Clone(); $p50['COREGS_CORE2_PROGRESSIVE_CAPTURE'] = '1'
        $w50 = $p50.Clone(); $w50['T4_ASPECT'] = '16:9'
        $list = @(
            @('60_43', 'mode_480p.txt', $screen, '1', '1', '0', $exe, $compas),
            @('50_43', 'arcade_kazuya_stage1.txt', $screen, '1', '1', '0', $exe, $p50),
            @('60_169', 'mode_480p.txt', $screen, '1', '1', '0', $exe, $w60),
            @('50_169', 'arcade_kazuya_stage1.txt', $screen, '1', '1', '0', $exe, $w50))
        $rot = @()
        for ($i = 0; $i -lt $list.Count; ++$i) { $rot += , $list[($i + $round - 1) % $list.Count] }
        return $rot
    }
    if ($Nucleo) {
        $compas = @{ T4_VU_THREAD = '1'; T4_GS_WAKE = '2'; T4_PACER = 'hr'; T4_POLL_LATE = '1'; T4_VU_WAKE = '1' }
        $nucleo = $compas.Clone(); $nucleo['COREGS_CLUT_DECODE_MEMO'] = '1'; $nucleo['COREGS_CORE2_PALETTE_KEY_MEMO'] = '1'
        $pair = @(@('480p_juego_compas', 'mode_480p.txt', $screen, '1', '1', '0', $exe, $compas),
                  @('480p_juego_nucleo', 'mode_480p.txt', $screen, '1', '1', '0', $exe, $nucleo))
        if ($round % 2 -eq 1) { return @(, $pair[0]) + @(, $pair[1]) } else { return @(, $pair[1]) + @(, $pair[0]) }
    }
    if ($Compas) {
        $list = @(
            @('480p_juego', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VU_THREAD = '0' }),
            @('480p_juego_vu', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VU_THREAD = '1' }),
            @('480p_juego_compas', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VU_THREAD = '1'; T4_GS_WAKE = '2'; T4_PACER = 'hr'; T4_POLL_LATE = '1'; T4_VU_WAKE = '1' }))
        $rot = @()
        for ($i = 0; $i -lt $list.Count; ++$i) { $rot += , $list[($i + $round - 1) % $list.Count] }
        return $rot
    }
    if ($Tridente) {
        $pairs = @(
            @(@('480p_juego', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VU_THREAD = '0' }),
              @('480p_juego_vu', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VU_THREAD = '1' })),
            @(@('480p_max', 'mode_480p.txt', 'none', '0', '0', '0', $exe, @{ T4_VU_THREAD = '0' }),
              @('480p_max_vu', 'mode_480p.txt', 'none', '0', '0', '0', $exe, @{ T4_VU_THREAD = '1' })))
        $list = @()
        foreach ($p in $pairs) { if ($round % 2 -eq 1) { $list += , $p[0]; $list += , $p[1] } else { $list += , $p[1]; $list += , $p[0] } }
        return $list
    }
    if ($Pulso) {
        $list = @(
            @('480p_juego', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{}),
            @('480p_mudo', 'mode_480p.txt', $screen, '1', '0', '0', $exe, @{}),
            @('480p_sindrc', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_AUDIO_DRC = '0' }),
            @('480p_vsync', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_VSYNC = '1' }),
            @('480p_max', 'mode_480p.txt', 'none', '0', '0', '0', $exe, @{}))
        $rot = @()
        for ($i = 0; $i -lt $list.Count; ++$i) { $rot += , $list[($i + $round - 1) % $list.Count] }
        $list = $rot
        if ($round -eq $Rondas) { $list += , @('480p_perfil', 'mode_480p.txt', $screen, '1', '1', '0', $exe, @{ T4_SAMPLE = 'samples.txt'; T4_SAMPLE_GS = 'samples_gs.txt'; T4_SAMPLE_FROM = '1900' }) }
        return $list
    }
    if (-not $hasBase) {
        return @(
            @('480p_max', 'mode_480p.txt', 'none', '0', '0', '0', $exe),
            @('480p_libre', 'mode_480p.txt', $screen, '0', '0', '0', $exe),
            @('480p_ritmo', 'mode_480p.txt', $screen, '1', '1', '0', $exe),
            @('480p_hilo', 'mode_480p.txt', $screen, '1', '1', '1', $exe),
            @('pal50_ritmo', 'arcade_kazuya_stage1.txt', $screen, '1', '1', '0', $exe))
    }
    # F7.9: the reference build (t4native_base.exe) alternates with the new one in the same session; the order of each
    # pair flips every round so that a battery draining or warming up does not favour either build
    $pairs = @(
        @(@('480p_max', 'mode_480p.txt', 'none', '0', '0', '0', $exe), @('480p_max_base', 'mode_480p.txt', 'none', '0', '0', '0', $base)),
        @(@('480p_ritmo', 'mode_480p.txt', $screen, '1', '1', '0', $exe), @('480p_ritmo_base', 'mode_480p.txt', $screen, '1', '1', '0', $base)))
    $list = @()
    foreach ($p in $pairs) { if ($round % 2 -eq 1) { $list += , $p[0]; $list += , $p[1] } else { $list += , $p[1]; $list += , $p[0] } }
    $list += , @('pal50_ritmo', 'arcade_kazuya_stage1.txt', $screen, '1', '1', '0', $exe)
    return $list
}
for ($round = 1; $round -le $Rondas; ++$round) {
    foreach ($r in (Get-Runs $round)) {
        $name, $script, $display, $pace, $audio, $presentThread, $runExe, $extra = $r
        $dirName = $(if ($Rondas -gt 1) { "$name`_r$round" } else { $name })
        $dir = Join-Path $out $dirName
        New-Item -ItemType Directory -Force $dir | Out-Null
        $argv = @("`"$elf`"", '--disc', "`"$Iso`"", '--frames', "$Frames", '--memcard', "`"$(Join-Path $dir 'card.ps2')`"", '--window')
        if ($display -eq 'fullscreen') { $argv += '--fullscreen' }
        foreach ($line in Get-Content -LiteralPath (Join-Path $kit "inputs\$script")) {
            $w = ($line -split '#', 2)[0].Trim() -split '\s+'
            if ($w.Count -eq 2 -and ($w[0] -eq '--press' -or $w[0] -eq '--axis')) { $argv += $w[0], $w[1] }
        }
        $env:T4_GS = 'irongs'; $env:T4_CONFIG = 'none'; $env:T4_VIDEO_MODE = 'selector'
        $env:T4_HEADLESS = $(if ($display -eq 'none') { '1' } else { '0' })
        $env:T4_PACE = $pace; $env:T4_AUDIO = $audio
        $env:T4_INPUT = '0'  # F7.7B: only the script drives the game (a connected controller made the runs diverge)
        if ($presentThread -eq '1') { $env:COREGS_HW_PRESENT_THREAD = '1' } else { Remove-Item Env:COREGS_HW_PRESENT_THREAD -ErrorAction SilentlyContinue }
        $env:T4_STATS = Join-Path $dir 'native_stats.json'; $env:T4_FRAMETIMES = Join-Path $dir 'frametimes.csv'
        foreach ($v in 'T4_AUDIO_DRC', 'T4_VSYNC', 'T4_SAMPLE', 'T4_SAMPLE_GS', 'T4_SAMPLE_FROM', 'T4_VU_THREAD', 'T4_GS_WAKE', 'T4_PACER', 'T4_POLL_LATE', 'T4_VU_WAKE', 'COREGS_CLUT_DECODE_MEMO', 'COREGS_CORE2_PALETTE_KEY_MEMO', 'T4_ASPECT', 'T4_REFRESH', 'COREGS_CORE2_PROGRESSIVE_CAPTURE') { Remove-Item "Env:$v" -ErrorAction SilentlyContinue }
        if ($extra) {
            foreach ($kv in $extra.GetEnumerator()) {
                $val = $(if ($kv.Key -like 'T4_SAMPLE*' -and $kv.Key -ne 'T4_SAMPLE_FROM') { Join-Path $dir $kv.Value } else { $kv.Value })
                Set-Item "Env:$($kv.Key)" $val
            }
        }
        @(Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution) @ $($_.CurrentRefreshRate) Hz" }) |
            Set-Content (Join-Path $dir 'display.txt')  # F11: the panel's mode as Windows reports it at the start of the run
        Write-Host "[$Label] $dirName ..."
        $t0 = Get-Date
        $p = Start-Process -FilePath $runExe -ArgumentList $argv -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $dir 'stdout.log') -RedirectStandardError (Join-Path $dir 'stderr.log')
        $null = $p.Handle  # keeps the exit code readable after the process ends
        $tel = New-Object T4Telemetry((Join-Path $dir 'telemetry.csv'), [string[]]($counters -replace '\|PID$', "|pid_$($p.Id)_"))
        $battery = New-Object System.Collections.Generic.List[object]
        $tick = 0
        while (-not $p.WaitForExit(1000)) {
            $tel.Sample()
            if ((++$tick % 5) -eq 0) { $b = Get-Battery; if ($b) { $b.t_s = [math]::Round(((Get-Date) - $t0).TotalSeconds, 1); $battery.Add($b) } }
        }
        $tel.Dispose()
        [ordered]@{ counters_available = $tel.Available; counters_missing = $tel.Missing; battery = $battery } |
            ConvertTo-Json -Depth 4 | Set-Content -Encoding UTF8 (Join-Path $dir 'telemetry.json')
        "exit $($p.ExitCode), wall $([math]::Round(((Get-Date) - $t0).TotalSeconds, 1)) s" | Set-Content (Join-Path $dir 'exit.txt')
        Remove-Item -Force -ErrorAction SilentlyContinue -LiteralPath (Join-Path $dir 'card.ps2')  # a save of the game: not a result
        Write-Host "[$Label] $dirName exit $($p.ExitCode)"
    }
}

# 5. One zip to bring back
$zip = Join-Path $kit "results_$Label.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
Compress-Archive -LiteralPath $out -DestinationPath $zip
Write-Host "done: $zip"
