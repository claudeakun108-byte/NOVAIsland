<#
.SYNOPSIS
  Launches NOVA Island on a Windows desktop session and drives it with real mouse clicks.
  It moves the mouse, so do not touch it while the script runs. Exit code 1 means a check failed.
#>
param([Parameter(Mandatory)][string]$Exe)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Nova -Name Win32 -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
[DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
[DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
'@
[void][Nova.Win32]::SetProcessDPIAware()

$out = New-Item -ItemType Directory -Force -Path smoke-output
$log = Join-Path $env:LOCALAPPDATA 'NovaIsland\logs\nova.log'
Remove-Item $log -ErrorAction SilentlyContinue
$script:failed = 0

function Check([string]$name, [bool]$ok) {
    if ($ok) { Write-Host "PASS  $name" } else { Write-Host "FAIL  $name"; $script:failed++ }
}
function Count-Log([string]$text) {
    if (-not (Test-Path $log)) { return 0 }
    @(Select-String -Path $log -SimpleMatch $text).Count
}
function Click([int]$x, [int]$y) {
    [void][Nova.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 300
    [Nova.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 80
    [Nova.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 1200
}
function Shot([string]$name) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $out "$name.png")); $g.Dispose(); $bmp.Dispose()
}

$app = Start-Process $Exe -PassThru
try {
    Start-Sleep -Seconds 6
    Check 'process stays running' (-not $app.HasExited)
    $h = [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')
    Check 'window exists' ($h -ne [IntPtr]::Zero)

    $r = New-Object Nova.Win32+RECT
    [void][Nova.Win32]::GetWindowRect($h, [ref]$r)
    $scale = [Nova.Win32]::GetDpiForWindow($h) / 96.0
    $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $cx = [int](($r.Left + $r.Right) / 2)
    Write-Host "window $($r.Left),$($r.Top) $($r.Right - $r.Left)x$($r.Bottom - $r.Top), scale $scale, work area $($work.Width)x$($work.Height)"
    Check 'centred horizontally' ([Math]::Abs($cx - ($work.Left + $work.Width / 2)) -le 2)
    Check 'at the top of the work area' ($r.Top -eq $work.Top)

    $ex = [Nova.Win32]::GetWindowLongPtrW($h, -20).ToInt64()
    Check 'always on top' (($ex -band 0x8) -ne 0)
    Check 'hidden from Alt+Tab' (($ex -band 0x80) -ne 0)
    Check 'does not activate' (($ex -band 0x08000000) -ne 0)

    function At([double]$dx, [double]$dy) { Click ($cx + [int]($dx * $scale)) ($r.Top + [int]($dy * $scale)) }

    Shot '1-compact'
    At 0 26
    Check 'click expands' ((Count-Log 'Island expanded') -eq 1)
    Shot '2-expanded'
    At 0 100
    Check 'click inside keeps it open' ((Count-Log 'Island collapsed') -eq 0)

    Click ($work.Left + 40) ($work.Bottom - 120)
    Check 'outside click collapses' ((Count-Log 'Island collapsed') -eq 1)
    Shot '3-collapsed'

    At 0 26
    At 128 36
    Check 'Tutup button collapses' ((Count-Log 'Island collapsed') -eq 2)

    $second = Start-Process $Exe -PassThru
    Check 'second instance exits' ($second.WaitForExit(10000))
    Start-Sleep -Seconds 1
    Check 'second launch expands the first' ((Count-Log 'Island expanded') -eq 3)

    Click ($work.Left + 40) ($work.Bottom - 120)
    [void][Nova.Win32]::SetCursorPos($work.Left + 40, $work.Bottom - 120)
    Start-Sleep -Seconds 3
    $app.Refresh(); $before = $app.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds 20
    $app.Refresh(); $used = $app.TotalProcessorTime.TotalMilliseconds - $before
    Write-Host ("idle CPU: {0:N0} ms over 20 s; working set {1:N0} MB" -f $used, ($app.WorkingSet64 / 1MB))
    Check 'idle CPU below 1% of one core' ($used -lt 200)

    At 0 26
    At 128 214
    Check 'Keluar closes the app' ($app.WaitForExit(10000))
    Check 'clean exit is logged' ((Count-Log 'Exited') -eq 1)
    Check 'no errors in the log' ((Count-Log '[ERROR]') -eq 0)
}
finally {
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force }
    if (Test-Path $log) { Copy-Item $log $out; Write-Host '--- nova.log ---'; Get-Content $log }
}
if ($script:failed -gt 0) { Write-Host "$($script:failed) check(s) failed"; exit 1 }
Write-Host 'All smoke checks passed'
