<#
.SYNOPSIS
  Stage 2B experiment: can a low-level mouse hook detect hover over the hot zone strip while every click and move
  still reaches the application behind? It measures and prints facts; it decides nothing. Do not touch the mouse.
#>
param([Parameter(Mandatory)][string]$Exe, [string]$Out = 'probe-output')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Nova -Name Probe -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
[DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr process, uint flags);
'@
[void][Nova.Probe]::SetProcessDPIAware()
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$report = Join-Path $Out 'hotzone-probe.txt'
function Say([string]$text) { Write-Host $text; Add-Content -Path $report -Value $text }
Remove-Item $report -ErrorAction SilentlyContinue

$data = Join-Path $env:LOCALAPPDATA 'NovaIsland'
$logFile = Join-Path $data 'logs\nova.log'
Remove-Item (Join-Path $data 'settings.json') -ErrorAction SilentlyContinue
Remove-Item $logFile -ErrorAction SilentlyContinue

function Read-Log {
    if (-not (Test-Path $logFile)) { return '' }
    try {
        $fs = [System.IO.File]::Open($logFile, 'Open', 'Read', 'ReadWrite,Delete')
        try { $sr = [System.IO.StreamReader]::new($fs); return $sr.ReadToEnd() } finally { $fs.Dispose() }
    } catch { return '' }
}
function Hook-Count([string]$kind) { ([regex]::Matches((Read-Log), "HOTZONE $kind #(\d+)") | Measure-Object).Count }

$script:started = [DateTime]::UtcNow
$script:downs = [System.Collections.Generic.List[string]]::new()
$script:moves = 0
function Pump([int]$ms) {
    $end = [DateTime]::UtcNow.AddMilliseconds($ms)
    while ([DateTime]::UtcNow -lt $end) {
        if (([DateTime]::UtcNow - $script:started).TotalSeconds -gt 150) { Say 'WATCHDOG: probe took too long, stopping with partial results'; Get-Process NovaIsland -ErrorAction SilentlyContinue | Stop-Process -Force; exit 0 }
        [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15
    }
}
function Step([string]$text) { Say ('  [t+{0:N0}s] {1}' -f ([DateTime]::UtcNow - $script:started).TotalSeconds, $text) }

$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
# Absolute injected move: reaches low-level hooks like a real device. Verified against the real cursor position.
function Move-Cursor([int]$x, [int]$y) {
    $ax = [int][Math]::Round($x * 65535.0 / ($screen.Width - 1)); $ay = [int][Math]::Round($y * 65535.0 / ($screen.Height - 1))
    [Nova.Probe]::mouse_event(0x8001, $ax, $ay, 0, [IntPtr]::Zero); Pump 100
}
function Click-At([int]$x, [int]$y) {
    Move-Cursor $x $y
    [Nova.Probe]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Pump 60
    [Nova.Probe]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Pump 250
}
function New-Target([bool]$maximizedWindow) {
    $form = [System.Windows.Forms.Form]::new()
    $form.BackColor = [System.Drawing.Color]::DimGray
    if ($maximizedWindow) { $form.WindowState = 'Maximized'; $form.Text = 'Probe target (maximized window with title bar)' }
    else { $form.FormBorderStyle = 'None'; $form.StartPosition = 'Manual'; $form.Bounds = $screen }
    $form.add_MouseDown({ $script:downs.Add(('{0},{1}' -f [System.Windows.Forms.Cursor]::Position.X, [System.Windows.Forms.Cursor]::Position.Y)) })
    $form.add_MouseMove({ $script:moves++ })
    $form.Show()
    return $form
}

$env:NOVA_HOTZONE_PROBE = '1'
$env:NOVA_DISABLE_HOVER = '1'
Step 'starting target (borderless full screen)'
$target = New-Target $false
Pump 500
$app = Start-Process -FilePath $Exe -PassThru
$rect = $null
for ($i = 0; $i -lt 60 -and -not $rect; $i++) {
    Pump 500
    $m = [regex]::Match((Read-Log), 'HOTZONE probe rect x=(\d+) y=(\d+) w=(\d+) h=(\d+) dpi=(\d+)')
    if ($m.Success) { $rect = $m }
}
if (-not $rect) { Say 'RESULT: probe rect never logged; the app did not start the probe'; Stop-Process $app -Force; exit 0 }
Pump 1500
$x = [int]$rect.Groups[1].Value; $y = [int]$rect.Groups[2].Value; $w = [int]$rect.Groups[3].Value; $h = [int]$rect.Groups[4].Value
$cx = $x + [int]($w / 2); $cy = $y + [int]($h / 2)
Say ("zone: x=$x y=$y w=$w h=$h dpi=$($rect.Groups[5].Value); screen=$($screen.Width)x$($screen.Height); monitors=" + [System.Windows.Forms.Screen]::AllScreens.Count)
Say ("hook installed: " + ((Read-Log) -match 'HOTZONE hook installed=True'))
Say ("selfcheck: " + [regex]::Match((Read-Log), 'HOTZONE selfcheck[^\r\n]*').Value)

function Run-Round([string]$label) {
    Say "--- $label ---"
    # 1. hover over the zone is detected
    Move-Cursor 50 500
    $enters = Hook-Count 'ENTER'
    $script:moves = 0
    Move-Cursor $cx $cy
    Move-Cursor ($cx + 3) $cy
    $pos = [System.Windows.Forms.Cursor]::Position
    $entered = (Hook-Count 'ENTER') - $enters
    Say ("1 hover: cursor at $($pos.X),$($pos.Y); hook ENTER events +$entered -> " + $(if ($entered -ge 1) { 'DETECTED' } else { 'NOT DETECTED' }))
    Say ("  app behind also received $($script:moves) mouse move(s) -> " + $(if ($script:moves -gt 0) { 'hover reaches the app behind' } else { 'NO HOVER at the app behind' }))

    # 2. click at the same coordinates is forwarded
    $script:downs.Clear()
    Click-At $cx $cy
    Say ("2 click inside the zone ($cx,$cy): app behind got $($script:downs.Count) click(s) -> " + $(if ($script:downs.Count -gt 0) { 'FORWARDED' } else { 'NOT FORWARDED' }))
    $blocked = 0
    foreach ($p in @(@($x, $cy), @(($x + $w - 1), $cy), @($cx, $y), @(($x - 20), $cy), @(($x + $w + 20), $cy), @($cx, ($y + $h + 3)), @($cx, ($y + 20)), @($cx, ($y + 200)), @(50, 500))) {
        $script:downs.Clear(); Click-At $p[0] $p[1]
        if ($script:downs.Count -eq 0) { $blocked++; Say "  click at $($p[0]),$($p[1]) was NOT forwarded" }
    }
    Say "  9 more clicks (zone edges, around the zone, pill and panel area, far away): $blocked not forwarded"

    # 3. no false trigger when moving outside the zone
    Move-Cursor 50 500
    $enters = Hook-Count 'ENTER'
    foreach ($row in @(0, ($y + $h + 2), ($y + $h + 40))) {
        for ($px = 5; $px -lt $screen.Width; $px += 40) {
            if ($px -ge ($x - 6) -and $px -le ($x + $w + 6)) { continue }
            Move-Cursor $px $row
        }
    }
    Move-Cursor $cx ($y + $h + 4)
    Move-Cursor $cx ($y + $h + 30)
    $spurious = (Hook-Count 'ENTER') - $enters
    Say ("3 false triggers moving outside the zone (3 rows, just below the zone included): $spurious ENTER event(s) -> " + $(if ($spurious -eq 0) { 'NONE' } else { 'UNEXPECTED' }))
}

Run-Round 'A. full-screen app behind (borderless)'
$target.Close()
Step 'starting target (maximized window with title bar)'
$target = New-Target $true
Pump 1000
Run-Round 'B. maximized window with title bar behind'

# 5. CPU and objects under continuous movement
$proc = Get-Process -Id $app.Id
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
Say ('5 idle CPU of NovaIsland with hook: {0:N2}% of the machine; during {1} injected moves in 8 s: {2:N2}%' -f $idleCpu, $n, $moveCpu)
Say ("  USER objects $user0 -> $([Nova.Probe]::GetGuiResources($proc.Handle, 1)); handles $h0 -> $($proc.HandleCount); app alive: $(-not $proc.HasExited)")

# 7. other applications: moves, clicks and cursor position stay correct
Step 'interference check'
Move-Cursor 300 300
$pos = [System.Windows.Forms.Cursor]::Position
Say ("7 cursor placed at 300,300 reads back as $($pos.X),$($pos.Y)")
$target.Close()

# 6. graceful close releases the hook
Step 'closing the app'
$closed = $app.CloseMainWindow()
$exited = $app.WaitForExit(8000)
Pump 500
$text = Read-Log
$summary = [regex]::Match($text, 'HOTZONE hook summary[^\r\n]*').Value
Say ("6 CloseMainWindow sent=$closed; process exited=$exited; hook released: " + ($text -match 'HOTZONE hook released=True'))
Say "  $summary"
if (-not $exited) { Stop-Process $app -Force -ErrorAction SilentlyContinue }
Say 'Probe finished (experiment: always exits 0).'
exit 0
