<#
.SYNOPSIS
  Stage 2B experiment: can a window region on the layered WPF window receive hover over the hot zone strip
  while everything else keeps clicking through to the application behind it?
  It does not decide anything; it measures and prints the facts. Do not touch the mouse while it runs.
#>
param([Parameter(Mandatory)][string]$Exe, [string]$Out = 'probe-output')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Nova -Name Probe -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
'@
[void][Nova.Probe]::SetProcessDPIAware()
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$lines = [System.Collections.Generic.List[string]]::new()
function Say([string]$text) { Write-Host $text; $lines.Add($text) }

$data = Join-Path $env:LOCALAPPDATA 'NovaIsland'
$logFile = Join-Path $data 'logs\nova.log'
Remove-Item (Join-Path $data 'settings.json') -ErrorAction SilentlyContinue
Remove-Item $logFile -ErrorAction SilentlyContinue

$script:downs = [System.Collections.Generic.List[string]]::new()
function New-Target([bool]$maximizedWindow) {
    $form = [System.Windows.Forms.Form]::new()
    $form.BackColor = [System.Drawing.Color]::DimGray
    if ($maximizedWindow) { $form.WindowState = 'Maximized'; $form.Text = 'Probe target (maximized window with title bar)' }
    else { $form.FormBorderStyle = 'None'; $form.StartPosition = 'Manual'; $form.Bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds }
    $form.add_MouseDown({ $script:downs.Add(('{0},{1}' -f [System.Windows.Forms.Cursor]::Position.X, [System.Windows.Forms.Cursor]::Position.Y)) })
    $form.Show(); $form.Activate()
    return $form
}
$script:started = [DateTime]::UtcNow
function Pump([int]$ms) {
    if (([DateTime]::UtcNow - $script:started).TotalSeconds -gt 110) { Say 'WATCHDOG: probe took too long, stopping with partial results'; $lines | Set-Content (Join-Path $Out 'hotzone-probe.txt'); Get-Process NovaIsland -ErrorAction SilentlyContinue | Stop-Process -Force; exit 0 }
    $end = [DateTime]::UtcNow.AddMilliseconds($ms); while ([DateTime]::UtcNow -lt $end) { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15 } }
function Move-Cursor([int]$x, [int]$y) { [void][Nova.Probe]::SetCursorPos($x, $y); Pump 120 }
function Click-At([int]$x, [int]$y) {
    Move-Cursor $x $y
    [Nova.Probe]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Pump 60
    [Nova.Probe]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Pump 250
}
function Count([string]$name) {
    if (-not (Test-Path $logFile)) { return 0 }
    $text = Get-Content $logFile -Raw -ErrorAction SilentlyContinue
    if (-not $text) { return 0 }
    $max = ([regex]::Matches($text, "HOTZONE msg $name #(\d+)") | ForEach-Object { [int]$_.Groups[1].Value } | Measure-Object -Maximum).Maximum
    if ($null -eq $max) { 0 } else { [int]$max }
}

$env:NOVA_HOTZONE_PROBE = '1'
$env:NOVA_DISABLE_HOVER = '1'
$target = New-Target $false
$app = Start-Process -FilePath $Exe -PassThru
$rect = $null
for ($i = 0; $i -lt 60 -and -not $rect; $i++) {
    Pump 500
    if (Test-Path $logFile) {
        $m = [regex]::Match((Get-Content $logFile -Raw -ErrorAction SilentlyContinue), 'HOTZONE probe rect x=(\d+) y=(\d+) w=(\d+) h=(\d+) dpi=(\d+) region=(\w+)')
        if ($m.Success) { $rect = $m }
    }
}
if (-not $rect) { Say 'RESULT: probe rect never logged; app did not start the probe'; $lines | Set-Content (Join-Path $Out 'hotzone-probe.txt'); Stop-Process $app -Force; exit 0 }
$x = [int]$rect.Groups[1].Value; $y = [int]$rect.Groups[2].Value; $w = [int]$rect.Groups[3].Value; $h = [int]$rect.Groups[4].Value
Say ("strip: x=$x y=$y w=$w h=$h dpi=$($rect.Groups[5].Value) SetWindowRgn=$($rect.Groups[6].Value); screen=" + [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Size)
$cx = $x + [int]($w / 2); $cy = $y + [int]($h / 2)
Pump 1500

function Run-Round([string]$label) {
    Say "--- $label ---"
    Say ('  [t+{0:N0}s]' -f ([DateTime]::UtcNow - $script:started).TotalSeconds)
    # 1. hover over the strip
    Move-Cursor 50 500
    $before = Count 'WM_MOUSEMOVE'
    Move-Cursor $cx $cy
    Move-Cursor ($cx + 3) $cy
    $after = Count 'WM_MOUSEMOVE'
    Say ("hover: strip received WM_MOUSEMOVE {0} -> {1} ({2})" -f $before, $after, $(if ($after -gt $before) { 'RECEIVES HOVER' } else { 'NO HOVER' }))

    # 2. click inside the strip
    $script:downs.Clear()
    Click-At $cx $cy
    Say ("click inside strip ($cx,$cy): app behind got $($script:downs.Count) click(s) -> " + $(if ($script:downs.Count -gt 0) { 'PASSED THROUGH' } else { 'CAPTURED BY NOVA (not forwarded)' }))

    # 3. clicks that must pass through
    $cases = @(
        @{ Name = 'just below the strip'; X = $cx; Y = $y + $h + 3 },
        @{ Name = 'where the island pill would be'; X = $cx; Y = $y + 20 },
        @{ Name = 'in the old panel area'; X = $cx; Y = $y + 200 },
        @{ Name = 'left of the strip, top row'; X = $x - 20; Y = $cy },
        @{ Name = 'right of the strip, top row'; X = $x + $w + 20; Y = $cy },
        @{ Name = 'far corner of the host window'; X = $x - 300; Y = $y + 400 }
    )
    foreach ($c in $cases) {
        $script:downs.Clear()
        Click-At $c.X $c.Y
        Say ("click {0} ({1},{2}): {3}" -f $c.Name, $c.X, $c.Y, $(if ($script:downs.Count -gt 0) { 'passes through' } else { 'BLOCKED' }))
    }

    # 4. false triggers: sweeping the top edge and the row below the strip, outside the strip
    $before = Count 'WM_MOUSEMOVE'
    foreach ($row in @(0, ($y + $h + 2))) {
        for ($px = 5; $px -lt [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width; $px += 40) {
            if ($px -ge ($x - 10) -and $px -le ($x + $w + 10)) { continue }
            [void][Nova.Probe]::SetCursorPos($px, $row)
        }
        Pump 150
    }
    $swept = (Count 'WM_MOUSEMOVE') - $before
    Say ("false trigger sweep outside the strip: $swept WM_MOUSEMOVE reached NOVA (" + $(if ($swept -le 0) { 'none' } else { 'UNEXPECTED' }) + ')')

    # 5. quick pass through the strip
    $before = Count 'WM_MOUSEMOVE'
    Move-Cursor ($x - 60) 0
    [void][Nova.Probe]::SetCursorPos($x + $w + 60, 0); Pump 120
    $fast = (Count 'WM_MOUSEMOVE') - $before
    Say ("quick jump across the top edge past the strip: $fast WM_MOUSEMOVE (the app must filter by dwell time)")
}

Run-Round 'full-screen app behind (borderless)'
$target.Close()
$target = New-Target $true
Pump 1500
Run-Round 'maximized window with title bar behind'
$target.Close()

Say 'NOVA message counts (highest numbered log entry; the log keeps the first 3 and every 50th):'
Say ("  NCHITTEST max=" + (Count 'WM_NCHITTEST') + " MOUSEMOVE max=" + (Count 'WM_MOUSEMOVE') + " LBUTTONDOWN max=" + (Count 'WM_LBUTTONDOWN'))
$lines | Set-Content (Join-Path $Out 'hotzone-probe.txt')
Stop-Process $app -Force -ErrorAction SilentlyContinue
Say 'Probe finished (experiment: always exits 0).'
exit 0
