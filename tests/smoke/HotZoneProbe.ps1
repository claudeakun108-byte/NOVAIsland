<#
.SYNOPSIS
  Stage 2B experiment: can a low-level mouse hook detect hover over the hot zone strip while every click and move
  still reaches the application behind? It measures and prints facts; it decides nothing. Do not touch the mouse.
  Phases: C = control without NOVA, H = hook running with the island window hidden, V = island window visible, no hook.
#>
param([Parameter(Mandatory)][string]$Exe, [string]$Out = 'probe-output')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Nova -Name Probe -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
[DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr process, uint flags);
public delegate bool EnumProc(IntPtr hwnd, IntPtr l);
[DllImport("user32.dll")] public static extern bool EnumThreadWindows(uint thread, EnumProc cb, IntPtr l);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
public static int PostClose(System.Diagnostics.Process p) {
    int n = 0;
    foreach (System.Diagnostics.ProcessThread t in p.Threads) EnumThreadWindows((uint)t.Id, (h, l) => { if (PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero)) n++; return true; }, IntPtr.Zero);
    return n;
}
'@
[void][Nova.Probe]::SetProcessDPIAware()
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$report = Join-Path $Out 'hotzone-probe.txt'
Remove-Item $report -ErrorAction SilentlyContinue
function Say([string]$text) { Write-Host $text; Add-Content -Path $report -Value $text }

$data = Join-Path $env:LOCALAPPDATA 'NovaIsland'
$logFile = Join-Path $data 'logs\nova.log'
function Reset-State { Remove-Item (Join-Path $data 'settings.json') -ErrorAction SilentlyContinue; Remove-Item $logFile -ErrorAction SilentlyContinue }
function Read-Log {
    if (-not (Test-Path $logFile)) { return '' }
    try {
        $fs = [System.IO.File]::Open($logFile, 'Open', 'Read', 'ReadWrite,Delete')
        try { $sr = [System.IO.StreamReader]::new($fs); return $sr.ReadToEnd() } finally { $fs.Dispose() }
    } catch { return '' }
}
function Hook-Count([string]$kind) { ([regex]::Matches((Read-Log), "HOTZONE $kind #(\d+)") | Measure-Object).Count }

$script:started = [DateTime]::UtcNow
function Pump([int]$ms) {
    $end = [DateTime]::UtcNow.AddMilliseconds($ms)
    while ([DateTime]::UtcNow -lt $end) {
        if (([DateTime]::UtcNow - $script:started).TotalSeconds -gt 200) { Say 'WATCHDOG: probe took too long, stopping with partial results'; Get-Process NovaIsland -ErrorAction SilentlyContinue | Stop-Process -Force; exit 0 }
        [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15
    }
}
function Step([string]$text) { Say ('  [t+{0:N0}s] {1}' -f ([DateTime]::UtcNow - $script:started).TotalSeconds, $text) }

$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
function Move-Cursor([int]$x, [int]$y) {
    $ax = [int][Math]::Round($x * 65535.0 / ($screen.Width - 1)); $ay = [int][Math]::Round($y * 65535.0 / ($screen.Height - 1))
    [Nova.Probe]::mouse_event(0x8001, $ax, $ay, 0, [IntPtr]::Zero); Pump 100
}
function Click-At([int]$x, [int]$y) {
    Move-Cursor $x $y
    [Nova.Probe]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Pump 60
    [Nova.Probe]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Pump 250
}
$script:targetProc = $null
$script:stateFile = Join-Path $Out 'target-state.txt'
function Read-Target {
    for ($i = 0; $i -lt 5; $i++) {
        try { $t = (Get-Content $script:stateFile -Raw -ErrorAction Stop).Trim().Split(' '); if ($t.Count -eq 3) { return @{ Moves = [long]$t[1]; Downs = [long]$t[2] } } } catch { }
        Start-Sleep -Milliseconds 20
    }
    return @{ Moves = -1; Downs = -1 }
}
function Start-Target([string]$mode) {
    Remove-Item $script:stateFile -ErrorAction SilentlyContinue
    $errFile = Join-Path $Out 'target-error.txt'
    Remove-Item $errFile -ErrorAction SilentlyContinue
    # Windows PowerShell 5.1: it ships with WinForms and compiles the helper type without extra assembly paths.
    $script:targetProc = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'ProbeTarget.ps1'), $mode, $script:stateFile) -PassThru -RedirectStandardError $errFile
    for ($i = 0; $i -lt 60 -and -not (Test-Path $script:stateFile); $i++) { Pump 250 }
    Pump 800
    $ready = Test-Path $script:stateFile
    Step "target window '$mode' ready: $ready"
    if (-not $ready) {
        Say ("  target exited=$($script:targetProc.HasExited); stderr: " + ((Get-Content $errFile -Raw -ErrorAction SilentlyContinue) -replace '\s+', ' '))
    }
}
function Stop-Target { if ($script:targetProc) { Stop-Process -Id $script:targetProc.Id -Force -ErrorAction SilentlyContinue; $script:targetProc = $null }; Pump 300 }
function Close-App($app) {
    $posted = [Nova.Probe]::PostClose($app)
    $exited = $app.WaitForExit(8000)
    Pump 300
    Say ("  WM_CLOSE posted to $posted window(s); process exited=$exited")
    if (-not $exited) { Stop-Process $app -Force -ErrorAction SilentlyContinue }
    return $exited
}

# Fixed test points for a zone centred at the top of the screen (the zone is 160x3 at 96 dpi).
function Zone-Points($x, $y, $w, $h) {
    $cx = $x + [int]($w / 2); $cy = $y + [int]($h / 2)
    return @(
        @('zone centre', $cx, $cy), @('zone left edge', $x, $cy), @('zone right edge', ($x + $w - 1), $cy), @('top row', $cx, $y),
        @('left of zone', ($x - 20), $cy), @('right of zone', ($x + $w + 20), $cy), @('just below zone', $cx, ($y + $h + 3)),
        @('pill area', $cx, ($y + 20)), @('panel area', $cx, ($y + 200)), @('far away', 50, 500))
}
function Click-Report([string]$label, $points) {
    $ok = 0; $failed = @()
    foreach ($p in $points) {
        $before = (Read-Target).Downs; Click-At $p[1] $p[2]; Pump 150
        if ((Read-Target).Downs -gt $before) { $ok++ } else { $failed += "$($p[0]) ($($p[1]),$($p[2]))" }
    }
    Say ("  $label clicks forwarded to the app behind: $ok/$($points.Count)" + $(if ($failed.Count) { '; NOT forwarded: ' + ($failed -join ', ') } else { '' }))
}

# ---------------- C. control: no NOVA at all ----------------
$x = [int](($screen.Width - 160) / 2); $y = 0; $w = 160; $h = 3
Say '=== C. control: no NOVA running (proves the harness itself forwards clicks) ==='
Start-Target 'borderless'
Click-Report 'C (borderless target)' (Zone-Points $x $y $w $h)
Stop-Target
Start-Target 'maximized'
Click-Report 'C (maximized target, title bar)' (Zone-Points $x $y $w $h)
Stop-Target

# ---------------- H. hook running, island window hidden ----------------
Say '=== H. low-level hook running, island window hidden (isolates the hook) ==='
Reset-State
$env:NOVA_HOTZONE_PROBE = '1'; $env:NOVA_DISABLE_HOVER = '1'; $env:NOVA_HOTZONE_PROBE_HIDE = '1'
Start-Target 'borderless'
$app = Start-Process -FilePath $Exe -PassThru
$rect = $null
for ($i = 0; $i -lt 60 -and -not $rect; $i++) {
    Pump 500
    $m = [regex]::Match((Read-Log), 'HOTZONE probe rect x=(\d+) y=(\d+) w=(\d+) h=(\d+) dpi=(\d+)')
    if ($m.Success) { $rect = $m }
}
if (-not $rect) { Say 'RESULT: probe rect never logged; the app did not start the probe'; Stop-Process $app -Force; exit 0 }
Pump 2000
$x = [int]$rect.Groups[1].Value; $y = [int]$rect.Groups[2].Value; $w = [int]$rect.Groups[3].Value; $h = [int]$rect.Groups[4].Value
$cx = $x + [int]($w / 2); $cy = $y + [int]($h / 2)
Say ("zone: x=$x y=$y w=$w h=$h dpi=$($rect.Groups[5].Value); screen=$($screen.Width)x$($screen.Height); monitors=" + [System.Windows.Forms.Screen]::AllScreens.Count)
Say ("hook installed: " + ((Read-Log) -match 'HOTZONE hook installed=True'))
Say ("selfcheck: " + [regex]::Match((Read-Log), 'HOTZONE selfcheck[^\r\n]*').Value)

function Run-Round([string]$label) {
    Say "--- $label ---"
    Move-Cursor 50 500
    $enters = Hook-Count 'ENTER'; $moves0 = (Read-Target).Moves
    Move-Cursor $cx $cy; Move-Cursor ($cx + 3) $cy; Pump 200
    $pos = [System.Windows.Forms.Cursor]::Position
    $entered = (Hook-Count 'ENTER') - $enters
    Say ("1 hover: cursor at $($pos.X),$($pos.Y); hook ENTER events +$entered -> " + $(if ($entered -ge 1) { 'DETECTED' } else { 'NOT DETECTED' }))
    Say ("  app behind also received $((Read-Target).Moves - $moves0) mouse move(s) (client or title bar) -> " + $(if ((Read-Target).Moves -gt $moves0) { 'hover reaches the app behind' } else { 'NO HOVER at the app behind' }))
    Say '2 clicks (same coordinates as the hover):'
    Click-Report 'H' (Zone-Points $x $y $w $h)
    Move-Cursor 50 500
    $enters = Hook-Count 'ENTER'
    foreach ($row in @(0, ($y + $h + 2), ($y + $h + 40))) {
        for ($px = 5; $px -lt $screen.Width; $px += 40) {
            if ($px -ge ($x - 6) -and $px -le ($x + $w + 6)) { continue }
            Move-Cursor $px $row
        }
    }
    Move-Cursor $cx ($y + $h + 4); Move-Cursor $cx ($y + $h + 30)
    $spurious = (Hook-Count 'ENTER') - $enters
    Say ("3 false triggers moving outside the zone (3 rows, just below the zone included): $spurious ENTER event(s) -> " + $(if ($spurious -eq 0) { 'NONE' } else { 'UNEXPECTED' }))
}
function Sweep-Cpu($proc, [string]$label) {
    $user0 = [Nova.Probe]::GetGuiResources($proc.Handle, 1); $h0 = $proc.HandleCount
    $idle0 = $proc.TotalProcessorTime; Pump 5000; $proc.Refresh()
    $idleCpu = ($proc.TotalProcessorTime - $idle0).TotalMilliseconds / 5000 * 100 / [Environment]::ProcessorCount
    $cpu0 = $proc.TotalProcessorTime; $t0 = [DateTime]::UtcNow; $n = 0
    while (([DateTime]::UtcNow - $t0).TotalSeconds -lt 8) {
        for ($px = 10; $px -lt ($screen.Width - 10); $px += 6) { [Nova.Probe]::mouse_event(0x8001, [int]($px * 65535.0 / ($screen.Width - 1)), [int]((($n % 3) * 3) * 65535.0 / ($screen.Height - 1)), 0, [IntPtr]::Zero); $n++ }
        [System.Windows.Forms.Application]::DoEvents()
    }
    $proc.Refresh()
    $wall = ([DateTime]::UtcNow - $t0).TotalMilliseconds
    $moveCpu = ($proc.TotalProcessorTime - $cpu0).TotalMilliseconds / $wall * 100 / [Environment]::ProcessorCount
    Say ('5 {0}: idle CPU {1:N2}% of the machine; during {2} injected moves in 8 s ({3:N0}/s, far above a real mouse): {4:N2}%' -f $label, $idleCpu, $n, ($n / 8), $moveCpu)
    Say ("  USER objects $user0 -> $([Nova.Probe]::GetGuiResources($proc.Handle, 1)); handles $h0 -> $($proc.HandleCount); alive: $(-not $proc.HasExited)")
}

Run-Round 'H-A. full-screen app behind (borderless)'
Stop-Target; Start-Target 'maximized'
Run-Round 'H-B. maximized window with title bar behind'
Sweep-Cpu (Get-Process -Id $app.Id) 'H (hook, window hidden)'
Move-Cursor 300 300
$pos = [System.Windows.Forms.Cursor]::Position
Say ("7 cursor placed at 300,300 reads back as $($pos.X),$($pos.Y) (other input unaffected)")
Stop-Target
Step 'closing the app (H)'
$exited = Close-App $app
$text = Read-Log
Say ("6 hook released on close: " + ($text -match 'HOTZONE hook released=True') + "; " + [regex]::Match($text, 'HOTZONE hook summary[^\r\n]*').Value)

# ---------------- V. island window visible, no hook ----------------
Say '=== V. island window visible, NO hook (what the existing host window does to clicks) ==='
Reset-State
Remove-Item Env:NOVA_HOTZONE_PROBE, Env:NOVA_HOTZONE_PROBE_HIDE -ErrorAction SilentlyContinue
Start-Target 'borderless'
$app = Start-Process -FilePath $Exe -PassThru
$placed = $false
for ($i = 0; $i -lt 60 -and -not $placed; $i++) { Pump 500; $placed = (Read-Log) -match 'Placed ' }
Pump 2000
Say ("island placed: $placed; " + [regex]::Match((Read-Log), 'Placed [^\r\n]*').Value)
Click-Report 'V' (Zone-Points $x $y $w $h)
Sweep-Cpu (Get-Process -Id $app.Id) 'V (no hook, window visible)'
Stop-Target
[void](Close-App $app)
Say 'Probe finished (experiment: always exits 0).'
exit 0
