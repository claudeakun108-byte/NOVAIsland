<#
.SYNOPSIS
  Launches NOVA Island on a Windows desktop session and drives it with real mouse and keyboard input.
  Do not touch the mouse or keyboard while it runs. It temporarily replaces your NOVA Island settings.
  Exit code 1 means a check failed.
#>
param([Parameter(Mandatory)][string]$Exe)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Nova -Name Win32 -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
[DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, IntPtr e);
'@
[void][Nova.Win32]::SetProcessDPIAware()

$out = New-Item -ItemType Directory -Force -Path smoke-output
$data = Join-Path $env:LOCALAPPDATA 'NovaIsland'
$log = Join-Path $data 'logs\nova.log'
$settings = Join-Path $data 'settings.json'
New-Item -ItemType Directory -Force -Path $data | Out-Null
$savedSettings = if (Test-Path $settings) { Get-Content $settings -Raw }
Remove-Item $log -ErrorAction SilentlyContinue
$script:failed = 0
$script:app = $null

function Check([string]$name, [bool]$ok) {
    if ($ok) { Write-Host "PASS  $name" } else { Write-Host "FAIL  $name"; $script:failed++ }
}
function Count-Log([string]$text) {
    if (-not (Test-Path $log)) { return 0 }
    @(Select-String -Path $log -SimpleMatch $text).Count
}
function Click-At([int]$x, [int]$y) {
    [void][Nova.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 250
    [Nova.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 80
    [Nova.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 1100
}
function Find-Element([string]$id) {
    $h = [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')
    if ($h -eq [IntPtr]::Zero) { return $null }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))
}
function Click([string]$id) {
    $element = Find-Element $id
    if ($null -eq $element) { Check "control '$id' is on screen" $false; return }
    $r = $element.Current.BoundingRectangle
    Click-At ([int]($r.X + $r.Width / 2)) ([int]($r.Y + $r.Height / 2))
}
function Press([byte[]]$keys) {
    foreach ($k in $keys) { [Nova.Win32]::keybd_event($k, 0, 0, [IntPtr]::Zero) }
    Start-Sleep -Milliseconds 80
    foreach ($k in $keys) { [Nova.Win32]::keybd_event($k, 0, 2, [IntPtr]::Zero) }
    Start-Sleep -Milliseconds 1100
}
function Shot([string]$name) {
    [void][Nova.Win32]::SetCursorPos(20, 600); Start-Sleep -Milliseconds 500
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $height = [Math]::Min(340, $b.Height)
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, [System.Drawing.Size]::new($b.Width, $height))
    $bmp.Save((Join-Path $out "$name.png")); $g.Dispose(); $bmp.Dispose()
}
function Click-Outside {
    $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    Click-At ($work.Left + 40) ($work.Bottom - 120)
}
function Measure-Cpu([int]$seconds) {
    $script:app.Refresh(); $before = $script:app.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds $seconds
    $script:app.Refresh()
    $script:app.TotalProcessorTime.TotalMilliseconds - $before
}

$shell = (Get-Process -Id $PID).Path
$backdrop = Start-Process $shell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'Backdrop.ps1') -PassThru -WindowStyle Hidden
try {
    Start-Sleep -Seconds 5
    # First run without live blur: with it on, the island is deliberately absent from screenshots.
    Set-Content $settings '{"LiveBlur": false}'
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Check 'process stays running' (-not $script:app.HasExited)
    $h = [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')
    Check 'window exists' ($h -ne [IntPtr]::Zero)
    $ex = [Nova.Win32]::GetWindowLongPtrW($h, -20).ToInt64()
    Check 'always on top' (($ex -band 0x8) -ne 0)
    Check 'hidden from Alt+Tab' (($ex -band 0x80) -ne 0)
    Check 'does not activate' (($ex -band 0x08000000) -ne 0)
    Shot '1-compact'

    Click 'CompactButton'
    Check 'click expands' ((Count-Log 'Island expanded') -eq 1)
    Start-Sleep -Seconds 3
    Shot '2-expanded'

    Click 'MusicButton'
    Check 'opens music' ((Count-Log 'State: Music') -eq 1)
    Shot '3-music-empty'
    Click 'PreviewMusicButton'
    Check 'music preview shows controls' ($null -ne (Find-Element 'PlayButton'))
    Shot '4-music-preview'
    Click 'PlayButton'
    Click 'LyricsButton'
    Check 'opens lyrics' ((Count-Log 'State: Lyrics') -eq 1)
    Shot '5-lyrics-preview'
    Click 'BackButton'
    Check 'back from lyrics returns to music' ((Count-Log 'State: Music') -eq 2)
    Click 'BackButton'

    Click 'PrayerButton'
    Check 'opens prayer' ((Count-Log 'State: Prayer') -eq 1)
    Click 'PreviewPrayerButton'
    Check 'prayer preview shows a countdown' ($null -ne (Find-Element 'Countdown'))
    Shot '6-prayer-preview'
    Click 'BackButton'

    Click 'SettingsButton'
    Check 'opens settings' ((Count-Log 'State: Settings') -eq 1)
    Shot '7-settings'
    Click 'NoticeToggle'
    Check 'a setting is saved' ((Get-Content $settings -Raw) -match '"Notifications": false')
    Click 'BackButton'

    Click-Outside
    Check 'outside click collapses' ((Count-Log 'Island collapsed') -eq 1)

    Click 'CompactButton'
    Click 'CloseButton'
    Check 'close button collapses' ((Count-Log 'Island collapsed') -eq 2)

    Press @(0x11, 0x12, 0x4E)   # Ctrl+Alt+N
    Check 'hotkey opens' ((Count-Log 'Opened with the keyboard') -eq 1)
    Press @(0x1B)               # Escape
    Check 'Escape closes' ((Count-Log 'Island collapsed') -eq 3)
    $ex = [Nova.Win32]::GetWindowLongPtrW($h, -20).ToInt64()
    Check 'no longer activatable after closing' (($ex -band 0x08000000) -ne 0)

    $second = Start-Process $Exe -PassThru
    Check 'second instance exits' ($second.WaitForExit(10000))
    Start-Sleep -Seconds 1
    Check 'second launch expands the first' ((Count-Log 'Island expanded') -eq 4)
    Click-Outside
    Start-Sleep -Seconds 3

    $used = Measure-Cpu 20
    Write-Host ("idle CPU without live blur: {0:N0} ms over 20 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
    Check 'idle CPU below 1% of one core' ($used -lt 200)

    Click 'CompactButton'
    Click 'SettingsButton'
    Click 'QuitButton'
    Check 'quit button closes the app' ($script:app.WaitForExit(10000))

    # Second run with the default settings, so live blur is on.
    Remove-Item $settings
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Check 'starts with live blur' ((Count-Log 'Live blur on') -ge 1)
    $used = Measure-Cpu 20
    Write-Host ("idle CPU with live blur: {0:N0} ms over 20 s" -f $used)
    Check 'idle CPU with live blur below 5% of one core' ($used -lt 1000)
    Click 'CompactButton'
    $used = Measure-Cpu 10
    Write-Host ("open panel with live blur: {0:N0} ms over 10 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
    Check 'still running with the panel open' (-not $script:app.HasExited)
    Click 'SettingsButton'
    Click 'BlurToggle'
    Check 'live blur can be switched off' ((Count-Log 'Live blur off') -eq 1)
    Click 'QuitButton'
    Check 'clean exit' ($script:app.WaitForExit(10000))

    Check 'no errors in the log' ((Count-Log '[ERROR]') -eq 0)

    $render = Start-Process $Exe -ArgumentList '--render-previews', "`"$($out.FullName)`"" -PassThru
    Check 'design sheet renders' ($render.WaitForExit(30000) -and (Test-Path (Join-Path $out 'design-sheet.png')))
}
finally {
    if ($script:app -and -not $script:app.HasExited) { Stop-Process -Id $script:app.Id -Force }
    if (-not $backdrop.HasExited) { Stop-Process -Id $backdrop.Id -Force }
    if ($savedSettings) { Set-Content $settings $savedSettings -NoNewline } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    if (Test-Path $log) { Copy-Item $log $out; Write-Host '--- nova.log ---'; Get-Content $log }
}
if ($script:failed -gt 0) { Write-Host "$($script:failed) check(s) failed"; exit 1 }
Write-Host 'All smoke checks passed'
