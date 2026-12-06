# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
#
# F7.7: physical test kit for modest hardware (ROG Ally X). Runs t4native.exe on three fixed routes and keeps only
# timings and counters (no picture, no sound, no game data) in results\<label>\, zipped as results_<label>.zip.
#   medir.cmd -Iso "D:\Tekken 4.iso" -Label 25W         (run it once per power profile: 13W, 17W, 25W, 30W Turbo...)
# The game's executable is read from the user's own disc image (mounted read-only, then unmounted) and checked by hash.
param(
    [Parameter(Mandatory = $true)][string]$Iso,
    [Parameter(Mandatory = $true)][string]$Label,
    [int]$Frames = 2400
)
$ErrorActionPreference = 'Stop'
$kit = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $kit 't4native.exe'
$elf = Join-Path $kit 'cache\SCES_508.78'
$elfSha = '30CAF994EE029144A95C7DFA96FD5527B2D7A447F7951E054F4EAAE79158E5F4'
if ($Label -notmatch '^[A-Za-z0-9_.-]+$') { throw "Label: only letters, digits, _ . -" }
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
        Copy-Item "$($letter):\SCES_508.78" $elf
    } finally {
        if (-not $mounted) { Dismount-DiskImage -ImagePath $Iso | Out-Null }
    }
}
if ((Get-FileHash -LiteralPath $elf -Algorithm SHA256).Hash -ne $elfSha) {
    Remove-Item -LiteralPath $elf
    throw 'the disc image is not the expected Tekken 4 (SCES-50878): executable hash differs'
}

# 2. The machine
$out = Join-Path $kit "results\$Label"
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
$sys = [ordered]@{
    label = $Label
    date = (Get-Date).ToString('s')
    cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1 | ForEach-Object { "$($_.Name.Trim()), $($_.NumberOfCores)C/$($_.NumberOfLogicalProcessors)T, max $($_.MaxClockSpeed) MHz" })
    gpu = @(Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.Name) (driver $($_.DriverVersion))" })
    ram_gb = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)
    os = (Get-CimInstance Win32_OperatingSystem | ForEach-Object { "$($_.Caption) $($_.Version)" })
    power_scheme = (((powercfg /getactivescheme) -join ' ') -replace '^[^:]*:\s*', '')  # GUID (name), without the localised label
    on_battery = [bool](Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Where-Object { $_.BatteryStatus -eq 1 })
    battery_pct = (Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1).EstimatedChargeRemaining
    displays = @(Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution) @ $($_.CurrentRefreshRate) Hz" })
}
$sys | ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $out 'system.json')

# 3. The runs: (name, input script, paced, audio)
$runs = @(
    @('480p_libre', 'mode_480p.txt', '0', '0'),
    @('480p_ritmo', 'mode_480p.txt', '1', '1'),
    @('pal50_ritmo', 'arcade_kazuya_stage1.txt', '1', '1')
)
foreach ($r in $runs) {
    $name, $script, $pace, $audio = $r
    $dir = Join-Path $out $name
    New-Item -ItemType Directory -Force $dir | Out-Null
    $argv = @("`"$elf`"", '--disc', "`"$Iso`"", '--frames', "$Frames", '--memcard', "`"$(Join-Path $dir 'card.ps2')`"", '--window')
    foreach ($line in Get-Content -LiteralPath (Join-Path $kit "inputs\$script")) {
        $w = ($line -split '#', 2)[0].Trim() -split '\s+'
        if ($w.Count -eq 2 -and ($w[0] -eq '--press' -or $w[0] -eq '--axis')) { $argv += $w[0], $w[1] }
    }
    $env:T4_GS = 'irongs'; $env:T4_CONFIG = 'none'; $env:T4_VIDEO_MODE = 'selector'; $env:T4_HEADLESS = '0'
    $env:T4_PACE = $pace; $env:T4_AUDIO = $audio
    $env:T4_STATS = Join-Path $dir 'native_stats.json'; $env:T4_FRAMETIMES = Join-Path $dir 'frametimes.csv'
    Write-Host "[$Label] $name ..."
    $t0 = Get-Date
    $p = Start-Process -FilePath $exe -ArgumentList $argv -NoNewWindow -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $dir 'stdout.log') -RedirectStandardError (Join-Path $dir 'stderr.log')
    "exit $($p.ExitCode), wall $([math]::Round(((Get-Date) - $t0).TotalSeconds, 1)) s" | Set-Content (Join-Path $dir 'exit.txt')
    Remove-Item -Force -ErrorAction SilentlyContinue -LiteralPath (Join-Path $dir 'card.ps2')  # a save of the game: not a result
    Write-Host "[$Label] $name exit $($p.ExitCode)"
}

# 4. One zip to bring back
$zip = Join-Path $kit "results_$Label.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
Compress-Archive -LiteralPath $out -DestinationPath $zip
Write-Host "done: $zip"
