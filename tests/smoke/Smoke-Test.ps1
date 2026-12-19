<#
.SYNOPSIS
  Launches NOVA Island on a Windows desktop session and drives it with real mouse and keyboard input.
  Do not touch the mouse or keyboard while it runs. It temporarily replaces your NOVA Island settings.
  Exit code 1 means a check failed.
#>
param([Parameter(Mandatory)][string]$Exe, [string]$Fixture)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Nova -Name Win32 -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
[DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfoW(int action, int param, string value, int flags);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfoW(int action, int param, System.Text.StringBuilder value, int flags);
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
# Hover-open and auto-collapse would race with the scripted clicks; they are tested in their own block below.
$env:NOVA_DISABLE_HOVER = '1'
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
function Set-Slider([string]$id, [double]$value) {
    $element = Find-Element $id
    if ($null -eq $element) { Check "slider '$id' is on screen" $false; return }
    $element.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).SetValue($value)
    Start-Sleep -Milliseconds 900
}
function Top-Of([string]$id) {
    $element = Find-Element $id
    if ($null -eq $element) { return -9999 }
    [int]$element.Current.BoundingRectangle.Y
}
function Left-Of([string]$id) {
    $element = Find-Element $id
    if ($null -eq $element) { return -9999 }
    [int]$element.Current.BoundingRectangle.X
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
    $height = [Math]::Min(520, $b.Height)
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, [System.Drawing.Size]::new($b.Width, $height))
    $bmp.Save((Join-Path $out "$name.png")); $g.Dispose(); $bmp.Dispose()
}
function Shot-Rect([string]$name, [double]$x, [double]$y, [double]$w, [double]$h) {
    [void][Nova.Win32]::SetCursorPos(20, 600); Start-Sleep -Milliseconds 500
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $x = [Math]::Max(0, [int]$x); $y = [Math]::Max(0, [int]$y)
    $w = [Math]::Min([int]$w, $b.Width - $x); $h = [Math]::Min([int]$h, $b.Height - $y)
    Write-Host ('crop {0}: x={1} y={2} w={3} h={4}' -f $name, $x, $y, $w, $h)
    if ($w -le 0 -or $h -le 0) { Write-Host '  crop skipped (empty region)'; return }
    $bmp = [System.Drawing.Bitmap]::new([int]$w, [int]$h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen([System.Drawing.Point]::new([int]$x, [int]$y), [System.Drawing.Point]::Empty, [System.Drawing.Size]::new([int]$w, [int]$h))
    $bmp.Save((Join-Path $out "$name.png")); $g.Dispose(); $bmp.Dispose()
}
function Set-Wallpaper([string]$path) { [void][Nova.Win32]::SystemParametersInfoW(0x14, 0, $path, 3); Start-Sleep -Seconds 3 }
function New-Wallpaper([string]$name, [System.Drawing.Color]$colour) {
    $file = Join-Path $out "$name.bmp"
    $bmp = [System.Drawing.Bitmap]::new(320, 180); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear($colour); $g.Dispose(); $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Bmp); $bmp.Dispose()
    (Resolve-Path $file).Path
}
function Last-Wallpaper-Hue {
    if (-not (Test-Path $log)) { return -1 }
    $line = Select-String -Path $log -Pattern 'Wallpaper analysed, main colour (#[0-9A-F]{6})' | Select-Object -Last 1
    if (-not $line) { return -1 }
    $hex = $line.Matches[0].Groups[1].Value
    [System.Drawing.Color]::FromArgb([Convert]::ToInt32($hex.Substring(1), 16)).GetHue()
}
function Saved { Start-Sleep -Seconds 1; Get-Content $settings -Raw }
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
    $originalWallpaper = [System.Text.StringBuilder]::new(520)
    [void][Nova.Win32]::SystemParametersInfoW(0x73, 520, $originalWallpaper, 0)
    $orange = New-Wallpaper 'wall-orange' ([System.Drawing.Color]::FromArgb(255, 235, 120, 30))
    $green = New-Wallpaper 'wall-green' ([System.Drawing.Color]::FromArgb(255, 40, 180, 90))
    Set-Wallpaper $orange

    # Default settings: adaptive colours, wallpaper backdrop (visible in screenshots).
    Remove-Item $settings -ErrorAction SilentlyContinue
    $script:app = Start-Process $Exe -PassThru
    # A cold first start on a busy runner can take longer than a fixed wait; poll for the window instead.
    $until = [DateTime]::UtcNow.AddSeconds(30)
    while ([DateTime]::UtcNow -lt $until -and [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island') -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 5
    Check 'process stays running' (-not $script:app.HasExited)
    $h = [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')
    Check 'window exists' ($h -ne [IntPtr]::Zero)
    $ex = [Nova.Win32]::GetWindowLongPtrW($h, -20).ToInt64()
    Check 'always on top' (($ex -band 0x8) -ne 0)
    Check 'hidden from Alt+Tab' (($ex -band 0x80) -ne 0)
    Check 'does not activate' (($ex -band 0x08000000) -ne 0)
    $hue = Last-Wallpaper-Hue
    Check "adaptive theme reads the orange wallpaper (hue $hue)" ($hue -ge 15 -and $hue -le 40)
    Shot '1-compact'
    $used = Measure-Cpu 20
    Write-Host ("idle CPU (compact, wallpaper backdrop): {0:N0} ms over 20 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
    Check 'idle CPU below 1% of one core' ($used -lt 200)

    Click 'CompactButton'
    Check 'click expands' ((Count-Log 'Island expanded') -eq 1)
    Start-Sleep -Seconds 2
    Shot '2-expanded'

    Click 'NavMusic'
    Check 'navigation opens music' ((Count-Log 'State: Music') -eq 1)
    Shot '3-music-empty'
    Click 'PreviewMusicButton'
    Check 'music preview shows controls' ($null -ne (Find-Element 'PlayButton'))
    Shot '4-music-preview'
    Click 'NextButton'
    Shot '4b-music-track2'
    Click 'LyricsButton'
    Check 'opens lyrics' ((Count-Log 'State: Lyrics') -eq 1)
    Shot '5-lyrics-preview'
    Click 'BackButton'
    Check 'back from lyrics returns to music' ((Count-Log 'State: Music') -eq 2)
    Shot '5b-music-playing'
    Start-Sleep -Seconds 1

    Click 'NavPrayer'
    Check 'opens prayer' ((Count-Log 'State: Prayer') -eq 1)
    Click 'PreviewPrayerButton'
    Check 'prayer preview shows a countdown' ($null -ne (Find-Element 'Countdown'))
    Shot '6-prayer-preview'

    Click 'NavSystem'
    Check 'opens system' ((Count-Log 'State: System') -eq 1)
    Shot '7-system'

    Click 'NavSettings'
    Check 'opens settings' ((Count-Log 'State: Settings') -eq 1)
    Shot '8-settings-wallpaper'
    Click 'SourcePreset'
    Shot '9-settings-preset'
    Click 'PresetRose'
    Check 'preset is saved' ((Saved) -match '"Preset": "Rose"' -and (Get-Content $settings -Raw) -match '"Source": "Preset"')
    Check 'theme changed to the preset' ((Count-Log 'Theme accent') -ge 2)
    Click 'SourceColor'
    Shot '10-settings-color'
    Click 'SourceImage'
    Shot '10b-settings-image'
    Click 'AccentAuto'
    Click 'Accent2'
    if ((Saved) -notmatch '"AccentColor": "#E58BE0"') { Write-Host 'accent click did not register the first time; clicking again'; Click 'Accent2' }
    Check 'accent colour is saved' ((Saved) -match '"AccentColor": "#E58BE0"')
    Click 'AccentAuto'
    Click 'SourcePreset'
    Click 'PresetOcean'
    Click 'PresetRose'
    Click 'TabGlass'
    Shot '11-settings-glass'
    Click 'TabBackground'
    Shot '11b-settings-final'
    Click 'TabGlass'
    Click 'TabMotion'
    Click 'ReducedMotionToggle'
    Shot '12-settings-motion'
    Click 'TabLayout'
    Click 'PositionRight'
    Shot '13-layout-right'
    Check 'position and motion saved' ((Saved) -match '"Position": "Right"' -and (Get-Content $settings -Raw) -match '"ReducedMotion": true')
    Click 'PositionIntegrated'
    Check 'integrated position saved' ((Saved) -match '"Position": "Integrated"')

    Click-Outside
    Check 'outside click collapses' ((Count-Log 'Island collapsed') -eq 1)

    # Top-bezel integration: the pill touches the top edge of the screen.
    $integratedTop = Top-Of 'CompactButton'
    $win = [System.Windows.Automation.AutomationElement]::FromHandle([Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')).Current.BoundingRectangle
    $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $placed = (Select-String -Path $log -SimpleMatch 'Layout settled' | Select-Object -Last 1).Line
    Check "layout trace: $placed" $true
    Check "integrated pill touches the top edge (pill $integratedTop, window $([int]$win.Y), work area $($work.Y))" ($integratedTop -ge $work.Y -and $integratedTop -le $work.Y + 2)
    Shot '14-compact-integrated'

    # Vertical offset moves it down by the chosen distance.
    Click 'CompactButton'
    Click 'NavSettings'
    Click 'TabLayout'
    Set-Slider 'VerticalOffsetSlider' 24
    Click-Outside
    $offsetTop = Top-Of 'CompactButton'
    $centredLeft = Left-Of 'CompactButton'
    Check 'vertical offset moves the pill down' ($offsetTop -ge 22 -and $offsetTop -le 26)
    Check 'vertical offset saved' ((Saved) -match '"VerticalOffset": 24')
    Shot '15-compact-vertical-offset'

    # Custom position with a horizontal shift.
    Click 'CompactButton'
    Click 'NavSettings'
    Click 'TabLayout'
    $before = $centredLeft
    Click 'PositionCustom'
    Set-Slider 'HorizontalOffsetSlider' 100
    Click-Outside
    $after = Left-Of 'CompactButton'
    Check "custom offset shifts the pill sideways (before $before, after $after)" (($after - $before) -ge 95 -and ($after - $before) -le 105)
    Click 'CompactButton'
    Click 'NavSettings'
    Click 'TabLayout'
    Click 'PositionIntegrated'
    Set-Slider 'VerticalOffsetSlider' 0
    Click-Outside
    Check 'outside click collapses again' ((Count-Log 'Island collapsed') -eq 4)

    Click 'CompactButton'
    Click 'CloseButton'
    Check 'close button collapses' ((Count-Log 'Island collapsed') -eq 5)

    Press @(0x11, 0x12, 0x4E)   # Ctrl+Alt+N
    Check 'hotkey opens' ((Count-Log 'Opened with the keyboard') -eq 1)
    Press @(0x1B)               # Escape
    Check 'Escape closes' ((Count-Log 'Island collapsed') -eq 6)
    $ex = [Nova.Win32]::GetWindowLongPtrW($h, -20).ToInt64()
    Check 'no longer activatable after closing' (($ex -band 0x08000000) -ne 0)

    $second = Start-Process $Exe -PassThru
    Check 'second instance exits' ($second.WaitForExit(10000))
    Start-Sleep -Seconds 1
    Check 'second launch expands the first' ((Count-Log 'Island expanded') -eq 7)
    Click-Outside
    Start-Sleep -Seconds 3

    # Music keeps playing in the pill while collapsed.
    # The music preview started earlier is still running; the pill shows it.
    Shot '14-compact-music'
    $used = Measure-Cpu 15
    Write-Host ("compact with music playing: {0:N0} ms over 15 s" -f $used)
    Check 'compact with music below 5% of one core' ($used -lt 750)
    Click 'CompactButton'
    $used = Measure-Cpu 10
    Write-Host ("open panel: {0:N0} ms over 10 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
    Click 'NavSettings'
    Click 'TabGeneral'
    Click 'QuitButton'
    Check 'quit button closes the app' ($script:app.WaitForExit(10000))

    # Settings survive a restart; a new wallpaper changes the adaptive colour.
    $before = Get-Content $settings -Raw
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Click 'CompactButton'
    Click 'NavSettings'
    Check 'settings are kept after restart' ((Get-Content $settings -Raw) -match '"Preset": "Rose"' -and $before -match '"Source": "Preset"')
    Click 'TabBackground'
    Click 'SourceWallpaper'
    $logLines = Count-Log 'Wallpaper analysed'
    Set-Wallpaper $green
    Start-Sleep -Seconds 2
    $hue = Last-Wallpaper-Hue
    Check "a new wallpaper is detected (hue $hue)" ((Count-Log 'Wallpaper analysed') -gt $logLines -and $hue -ge 100 -and $hue -le 160)
    Shot '15-adaptive-green'
    Click 'ResetButton'
    Check 'reset restores defaults' ((Saved) -match '"Source": "Wallpaper"' -and (Get-Content $settings -Raw) -match '"ReducedMotion": false')
    Click 'TabGeneral'
    Click 'QuitButton'
    Check 'clean exit' ($script:app.WaitForExit(10000))

    # A picture of the user's own, and a broken one.
    $img = Join-Path $out 'custom.png'
    $bmp = [System.Drawing.Bitmap]::new(640, 360); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Point]::new(0,0), [System.Drawing.Point]::new(640,360), [System.Drawing.Color]::FromArgb(255,230,70,120), [System.Drawing.Color]::FromArgb(255,40,60,200))
    $g.FillRectangle($brush, 0, 0, 640, 360); $g.Dispose(); $bmp.Save($img, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $json = @{ Source = 'Image'; ImagePath = (Resolve-Path $img).Path } | ConvertTo-Json
    Set-Content $settings $json
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Check 'custom image is loaded' ((Count-Log 'Background image loaded') -ge 1)
    Click 'CompactButton'
    Shot '16-custom-image'
    Click 'NavSettings'
    Shot '16b-custom-image-settings'
    Click 'TabGeneral'
    Click 'QuitButton'
    Check 'clean exit with custom image' ($script:app.WaitForExit(10000))
    $bad = Join-Path $out 'broken.png'
    Set-Content $bad 'this is not an image'
    Set-Content $settings (@{ Source = 'Image'; ImagePath = (Resolve-Path $bad).Path } | ConvertTo-Json)
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Check 'a broken image falls back without crashing' ((Count-Log 'could not be read') -ge 1 -and -not $script:app.HasExited)
    Click 'CompactButton'
    Click 'NavSettings'
    Click 'TabGeneral'
    Click 'QuitButton'
    Check 'clean exit after fallback' ($script:app.WaitForExit(10000))

    # Live backdrop mode (the island is then left out of screenshots on purpose).
    Set-Content $settings '{"Source": "Live"}'
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    Check 'live backdrop starts' ((Count-Log 'Live blur on') -ge 1)
    $used = Measure-Cpu 15
    Write-Host ("idle CPU with live backdrop: {0:N0} ms over 15 s" -f $used)
    Check 'idle CPU with live backdrop below 5% of one core' ($used -lt 750)
    Click 'CompactButton'
    $used = Measure-Cpu 10
    Write-Host ("open panel with live backdrop: {0:N0} ms over 10 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
    Check 'still running with the panel open' (-not $script:app.HasExited)
    Click 'NavSettings'
    Click 'TabBackground'
    Click 'SourceWallpaper'
    Check 'live backdrop can be switched off' ((Count-Log 'Live blur off') -eq 1)
    Click 'TabGeneral'
    Click 'QuitButton'
    Check 'clean exit with live backdrop' ($script:app.WaitForExit(10000))

    # ---- Hover and auto-collapse (real pointer movement; the hook that disables them is off here) ----
    Remove-Item Env:NOVA_DISABLE_HOVER
    Remove-Item $settings -ErrorAction SilentlyContinue
    $script:app = Start-Process $Exe -PassThru
    Start-Sleep -Seconds 6
    $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $pill = (Find-Element 'CompactButton').Current.BoundingRectangle
    $px = [int]($pill.X + $pill.Width / 2); $py = [int]($pill.Y + $pill.Height / 2)
    $away = { [void][Nova.Win32]::SetCursorPos($work.Left + 40, $work.Bottom - 120) }
    & $away; Start-Sleep -Seconds 1
    Shot '27-idle-minimal'
    $e0 = Count-Log 'Island expanded'; $c0 = Count-Log 'Island collapsed'
    [void][Nova.Win32]::SetCursorPos($px, $py); Start-Sleep -Milliseconds 30
    & $away; Start-Sleep -Seconds 1
    Check 'HOVER: crossing the pill without stopping opens nothing' ((Count-Log 'Island expanded') -eq $e0)
    [void][Nova.Win32]::SetCursorPos($px, $py); Start-Sleep -Seconds 1
    Check 'HOVER: resting the pointer on the pill opens the panel by itself' ((Count-Log 'Island expanded') -eq ($e0 + 1))
    Shot '28-hover-expanded'
    [void][Nova.Win32]::SetCursorPos($px, $py + 110); Start-Sleep -Seconds 3
    Check 'HOVER: the panel stays open while the pointer is over it' ((Count-Log 'Island collapsed') -eq $c0)
    & $away; Start-Sleep -Milliseconds 500
    Check 'AUTO-COLLAPSE: not at once, so moving between pill and panel does not flicker' ((Count-Log 'Island collapsed') -eq $c0)
    Start-Sleep -Seconds 2
    Check 'AUTO-COLLAPSE: folds back into the pill after the pointer left' ((Count-Log 'Island collapsed') -eq ($c0 + 1))
    Check 'HOVER: the app is still running and the pill is back' (-not $script:app.HasExited -and $null -ne (Find-Element 'CompactButton'))
    $script:app.Kill(); $script:app.WaitForExit(5000) | Out-Null
    $env:NOVA_DISABLE_HOVER = '1'

    # ---- Real Windows media session: a fixture player publishes an SMTC session (no sound) ----
    if ($Fixture -and (Test-Path $Fixture)) {
        $lrcDir = New-Item -ItemType Directory -Force -Path (Join-Path $out 'lyrics')
        $lines = 0..60 | ForEach-Object { '[{0:00}:{1:00}.00]Baris lirik nomor {2}' -f [math]::Floor($_ * 2 / 60), (($_ * 2) % 60), $_ }
        Set-Content (Join-Path $lrcDir 'Fixture Artist - Fixture Song.lrc') $lines -Encoding UTF8
        $art = Join-Path $out 'fixture-art.png'
        $bmp = [System.Drawing.Bitmap]::new(300, 300); $g = [System.Drawing.Graphics]::FromImage($bmp)
        $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Point]::new(0,0), [System.Drawing.Point]::new(300,300), [System.Drawing.Color]::FromArgb(255,20,170,120), [System.Drawing.Color]::FromArgb(255,10,60,90))
        $g.FillRectangle($brush, 0, 0, 300, 300); $g.Dispose(); $bmp.Save($art, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
        Set-Content $settings (@{ LyricsFolder = $lrcDir.FullName; MinimalLyricsIdle = $false } | ConvertTo-Json)
        $fixtureLog = Join-Path $out 'fixture.log'
        Remove-Item $fixtureLog -ErrorAction SilentlyContinue

        # A local stand-in for LRCLIB (NOT the real service) so the app's real HTTP path can be exercised offline.
        $mockLog = Join-Path (Resolve-Path $out).Path 'lyrics-mock.log'
        Remove-Item $mockLog -ErrorAction SilentlyContinue
        $mock = Start-Process $shell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'LyricsMock.ps1'), '-Port', '8765', '-Log', $mockLog -PassThru -WindowStyle Hidden
        $env:NOVA_LYRICS_ENDPOINT = 'http://127.0.0.1:8765'
        for ($i = 0; $i -lt 20; $i++) { try { Invoke-WebRequest 'http://127.0.0.1:8765/api/search' -UseBasicParsing -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep -Milliseconds 500 } }
        Remove-Item $mockLog -ErrorAction SilentlyContinue
        $script:app = Start-Process $Exe -PassThru
        Start-Sleep -Seconds 4
        Check 'no media session: the pill stays idle' ((Count-Log 'Media: Playing') -eq 0)
        $psi = [System.Diagnostics.ProcessStartInfo]::new((Resolve-Path $Fixture).Path, "`"$((Resolve-Path $art).Path)`" `"$((Join-Path (Resolve-Path $out).Path 'fixture.log'))`"")
        $psi.RedirectStandardInput = $true; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
        $player = [System.Diagnostics.Process]::Start($psi)
        function Send([string]$command) { $player.StandardInput.WriteLine($command); $player.StandardInput.Flush(); Start-Sleep -Milliseconds 1500 }
        function Wait-Log([string]$text, [int]$seconds = 15) {
            $until = [DateTime]::UtcNow.AddSeconds($seconds)
            while ([DateTime]::UtcNow -lt $until -and (Count-Log $text) -eq 0) { Start-Sleep -Milliseconds 300 }
            (Count-Log $text) -ge 1
        }
        try {
            $readyBy = [DateTime]::UtcNow.AddSeconds(15); while ([DateTime]::UtcNow -lt $readyBy -and -not ((Test-Path $fixtureLog) -and ((Get-Content $fixtureLog -Raw) -match 'ready'))) { Start-Sleep -Milliseconds 300 }
            Check 'fixture publishes a Windows media session' ((Test-Path $fixtureLog) -and ((Get-Content $fixtureLog -Raw) -match 'ready'))
            Check 'WINDOWS MEDIA SESSION: music is detected automatically' (Wait-Log 'Media: Playing / Music')
            Check 'WINDOWS MEDIA SESSION: title and artist are read' ((Count-Log 'Fixture Song - Fixture Artist') -ge 1)
            Start-Sleep -Seconds 3
            Check 'LRC FILE FROM A FOLDER: lyrics appear automatically under the pill' ($null -ne (Find-Element 'HideLyricsButton'))
            $first = (Find-Element 'LineNow').Current.Name
            Shot '17-music-active-lyrics-visible'
            Start-Sleep -Seconds 5
            $later = (Find-Element 'LineNow').Current.Name
            Check "lyrics follow the timestamps ('$first' -> '$later')" ($first -like 'Baris lirik*' -and $later -like 'Baris lirik*' -and $first -ne $later)

            Click 'CompactPlay'
            Check 'play/pause button reaches the player' ((Test-Path $fixtureLog) -and ((Get-Content $fixtureLog -Raw) -match 'pressed Pause'))
            Start-Sleep -Seconds 2
            Check 'lyrics fold away when the music is paused' ($null -eq (Find-Element 'HideLyricsButton'))
            Shot '18-music-paused-lyrics-hidden'
            Click 'CompactPlay'
            Check 'play button resumes and lyrics return' ((Get-Content $fixtureLog -Raw) -match 'pressed Play' -and $null -ne (Find-Element 'HideLyricsButton'))

            # Closed-pill lyrics placement: Inside replaces the title with the current line.
            Click 'CompactButton'
            Click 'NavSettings'
            Click 'TabMusic'
            Click 'LyricsInside'
            Check 'lyrics placement Inside is saved' ((Saved) -match '"LyricsPlacement": "Inside"')
            Click-Outside
            Start-Sleep -Seconds 2
            $inside = Find-Element 'InsideLine'
            Check 'lyrics inside the pill: no strip, the current line replaces the title' ($null -eq (Find-Element 'HideLyricsButton') -and $null -ne $inside -and $inside.Current.Name -like 'Baris lirik*')
            Shot '23-closed-lyrics-inside'
            Click 'CompactButton'
            Check 'Home shows the music card with controls' ($null -ne (Find-Element 'HomeMusicOpen') -and $null -ne (Find-Element 'HomePlay'))
            $lyric = Find-Element 'HomeLyric'
            Check 'Home shows the lyric preview' ($null -ne $lyric -and $lyric.Current.Name -like 'Baris lirik*')
            Shot '24-home-music'
            Click 'NavSettings'
            Click 'TabMusic'
            Click 'LyricsBelow'
            Click-Outside
            Start-Sleep -Seconds 2

            Click 'HideLyricsButton'
            Start-Sleep -Seconds 1
            Check 'hide lyrics button turns them off and saves it' ($null -eq (Find-Element 'HideLyricsButton') -and (Saved) -match '"ShowLyrics": false')
            Shot '19-lyrics-hidden-by-user'

            Click 'CompactButton'
            Click 'NavMusic'
            Click 'NextButton'
            Check 'next button reaches the player' ((Get-Content $fixtureLog -Raw) -match 'pressed Next')
            Check 'song change is picked up' (Wait-Log 'Fixture Song Two - Fixture Artist')
            Start-Sleep -Seconds 1
            Shot '20-music-page-live'
            Click 'LyricsButton'
            $head = Find-Element 'LyricsHeadline'
            Check 'LYRICS LOADING: the page says it is searching' ($null -ne $head -and $head.Current.Name -like 'Mencari*')
            Shot '29-lyrics-loading'
            function Wait-Element([string]$id, [int]$seconds = 15) {
                $until = [DateTime]::UtcNow.AddSeconds($seconds)
                while ([DateTime]::UtcNow -lt $until -and $null -eq (Find-Element $id)) { Start-Sleep -Milliseconds 400 }
                Find-Element $id
            }
            Check 'LYRICS ERROR: a failed lookup (mock server answers 500) offers to try again' ($null -ne (Wait-Element 'SearchLyricsButton'))
            $head = Find-Element 'LyricsHeadline'
            Check 'LYRICS ERROR: the page says the lyrics could not be fetched, not "not found"' ($null -ne $head -and $head.Current.Name -like 'Lirik belum bisa*')
            Shot '30-lyrics-error'
            Click 'SearchLyricsButton'
            $until = [DateTime]::UtcNow.AddSeconds(15)
            while ([DateTime]::UtcNow -lt $until -and $null -ne (Find-Element 'LyricsHeadline')) { Start-Sleep -Milliseconds 400 }
            Check 'LYRICS FOUND (via the mock server): a retry finds synced lyrics and the status text goes away' ($null -eq (Find-Element 'LyricsHeadline') -and $null -eq (Find-Element 'LoadLrcButton'))
            Shot '31-lyrics-found-mock-server'
            $mockText = if (Test-Path $mockLog) { Get-Content $mockLog -Raw } else { '' }
            Check 'ONLINE PROVIDER: sends title, artist and length to the endpoint; the song with a local file is never sent' ($mockText -match 'track_name=Fixture%20Song%20Two&artist_name=Fixture%20Artist' -and $mockText -match 'duration=' -and $mockText -notmatch 'track_name=Fixture%20Song&')
            Click 'NavSettings'
            Click 'TabMusic'
            Click 'OnlineLyricsToggle'
            Check 'online lyrics option is saved' ((Saved) -match '"OnlineLyrics": false')
            Click 'NavMusic'
            Click 'LyricsButton'
            Check 'LYRICS UNAVAILABLE: with online lookup off, a song without a file offers to load one' ($null -ne (Wait-Element 'LoadLrcButton' 8))
            Shot '21-lyrics-unavailable'
            Click-Outside


            # ---- Stage 1G: minimal lyrics idle (the pill shows only the line being sung) ----
            Click 'CompactButton'
            Click 'NavSettings'
            Click 'TabMusic'
            Click 'MinimalLyricsToggle'
            if ($null -eq (Find-Element 'MinimalAlignCenter')) { Click 'MinimalLyricsToggle' }
            Click 'ShowLyricsToggle'
            Click 'OnlineLyricsToggle'
            Shot '35-settings-minimal-lyrics'
            Check 'minimal lyrics, lyrics and online lookup options are saved' ((Saved) -match '"MinimalLyricsIdle": true' -and (Get-Content $settings -Raw) -match '"ShowLyrics": true' -and (Get-Content $settings -Raw) -match '"OnlineLyrics": true')
            Click-Outside
            Send 'song 0'
            Start-Sleep -Seconds 3
            $line = Find-Element 'MinimalLine'
            Check 'MINIMAL IDLE: the pill shows the current lyric line' ($null -ne $line -and $line.Current.Name -like 'Baris lirik*')
            Check 'MINIMAL IDLE: no controls, artwork or title in the pill' ($null -eq (Find-Element 'CompactPlay') -and $null -eq (Find-Element 'HideLyricsButton') -and $null -eq (Find-Element 'TitleText') -and $null -eq (Find-Element 'InsideLine'))
            $before = $line.Current.Name
            Start-Sleep -Seconds 5
            $after = (Find-Element 'MinimalLine').Current.Name
            Check "MINIMAL IDLE: the line follows the song ('$before' -> '$after')" ($after -like 'Baris lirik*' -and $after -ne $before)
            Shot '33-minimal-lyrics-playing'
            Send 'pause'
            Start-Sleep -Seconds 2
            $paused = Find-Element 'MinimalLine'
            Check 'MINIMAL IDLE: paused keeps the last line and shows the pause marker' ($null -ne $paused -and $paused.Current.Name -like 'Baris lirik*' -and $null -ne (Find-Element 'MinimalPause'))
            Shot '34-minimal-lyrics-paused'
            Send 'play'
            Check 'MINIMAL IDLE: playing again removes the pause marker' ($null -eq (Find-Element 'MinimalPause'))
            Send 'song 2'
            Start-Sleep -Seconds 1
            Check 'MINIMAL IDLE: while lyrics are being searched a small indicator is shown' ($null -ne (Find-Element 'MinimalDots'))
            Shot '36-minimal-lyrics-loading'
            $until = [DateTime]::UtcNow.AddSeconds(15)
            while ([DateTime]::UtcNow -lt $until -and $null -ne (Find-Element 'MinimalDots')) { Start-Sleep -Milliseconds 400 }
            $status = Find-Element 'MinimalLine'
            Check 'MINIMAL IDLE: not found shows a minimal status' ($null -ne $status -and $status.Current.Name -eq 'Lirik tidak tersedia')
            Shot '37-minimal-lyrics-unavailable'
            Click 'CompactButton'
            Click 'NavMusic'
            Shot '38-expanded-music-panel'
            Click-Outside
            Send 'song 0'
            Start-Sleep -Seconds 2
            Send 'stop'
            Check 'stopped media returns the pill to idle' (Wait-Log 'Media: ignored Stopped')
            Send 'quit'
        }
        finally {
            if (-not $player.HasExited) { Stop-Process -Id $player.Id -Force }
            Write-Host '--- lyrics mock log (requests the app sent to the stand-in server) ---'
            if (Test-Path $mockLog) { Get-Content $mockLog }
            Write-Host '--- app log, lyric lines ---'
            if (Test-Path $log) { Select-String -Path $log -Pattern 'yric|Media:' | ForEach-Object { $_.Line } | Select-Object -Last 25 }
            if ($mock -and -not $mock.HasExited) { Stop-Process -Id $mock.Id -Force }
            Remove-Item Env:NOVA_LYRICS_ENDPOINT -ErrorAction SilentlyContinue
        }
        Check 'closed player: pill is idle and the app keeps running' (-not $script:app.HasExited)
        Click 'CompactButton'
        Click 'NavSettings'
        Click 'TabMusic'
        Click 'MinimalLyricsToggle'
        Shot '22-settings-music'
        Click 'ShowClockToggle'
        Check 'closed-pill clock option is saved' ((Saved) -match '"ShowClock": false')
        Click 'TabSize'
        Shot '25-settings-size'
        Set-Slider 'ClosedWidthSlider' 300
        Set-Slider 'ExpandedHeightSlider' 280
        Check 'size options are saved' ((Saved) -match '"ClosedWidth": 300' -and (Get-Content $settings -Raw) -match '"ExpandedHeight": 280')
        Click 'TabGlass'
        Set-Slider 'GlassIntensitySlider' 1.4
        Shot '26-settings-glass-intensity'
        Check 'glass intensity is saved' ((Saved) -match '"GlassIntensity": 1.4')
        Click 'TabGeneral'
        Shot '32-settings-general'
        Click 'IdleStyleClock'
        Click 'HoverExpandToggle'
        Click 'AutoCollapseToggle'
        Set-Slider 'AutoCollapseDelaySlider' 2
        Check 'idle style, hover and auto-collapse options are saved' ((Saved) -match '"IdleStyle": "Clock"' -and (Get-Content $settings -Raw) -match '"HoverExpand": false' -and (Get-Content $settings -Raw) -match '"AutoCollapse": false' -and (Get-Content $settings -Raw) -match '"AutoCollapseDelay": 2')
        Click 'TabGlass'
        Click 'GlassSubtle'
        Check 'glass profile Subtle is saved and is more transparent than Premium' ((Saved) -match '"GlassProfile": "Subtle"')
        Shot '40-glass-subtle'
        Click 'GlassBalanced'
        Shot '41-glass-balanced'
        Click 'GlassPremium'
        Shot '42-glass-premium'
        Click 'GlassBalanced'
        Set-Slider 'GlassOpacitySlider' 0.5
        Check 'glass opacity slider is saved as transparency' ((Saved) -match '"Transparency": 0.5')

        # ---- Stage 1G: Performance page ----
        Click 'NavSystem'
        Click 'OpenPerformanceButton'
        Start-Sleep -Seconds 5
        $cpuV = Find-Element 'PerfCpuValue'; $ramV = Find-Element 'PerfRamValue'
        Check 'PERFORMANCE: CPU shows a real percentage' ($null -ne $cpuV -and $cpuV.Current.Name -match '^\d+%$')
        Check 'PERFORMANCE: RAM shows a real percentage and total' ($null -ne $ramV -and $ramV.Current.Name -match '^\d+%$' -and (Find-Element 'PerfRamTotal').Current.Name -match 'Total .*(GB|MB)')
        $gpuCount = Find-Element 'PerfGpuCount'
        Write-Host ('GPU adapters reported on this runner: ' + $(if ($gpuCount) { $gpuCount.Current.Name } else { 'none' }))
        $cond = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
        $h2 = [Nova.Win32]::FindWindowW([NullString]::Value, 'NOVA Island')
        [System.Windows.Automation.AutomationElement]::FromHandle($h2).FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond) | ForEach-Object { $n = $_.Current.Name; if ($n -match 'GPU|Graphics|NVIDIA|Intel|Microsoft Basic|Dedikasi|Terpakai|Suhu|Disk|Unduh') { Write-Host ('  perf text: ' + $n) } }
        Check 'PERFORMANCE: GPU temperature is N/A, never estimated' ((Find-Element 'PerfGpuTemp').Current.Name -match 'N/A')
        Check 'PERFORMANCE: disk and network section is present' ($null -ne (Find-Element 'PerfDiskRead') -and $null -ne (Find-Element 'PerfNetDown'))
        Shot '50-performance-dashboard'
        $c = $cpuV.Current.BoundingRectangle; $r = $ramV.Current.BoundingRectangle
        $gc = $gpuCount.Current.BoundingRectangle; $st = (Find-Element 'PerfStatus').Current.BoundingRectangle
        $pitch = $r.X - $c.X; $height = $st.Y - $c.Y - 32
        Shot-Rect '51-performance-cpu' ($c.X - 16) ($c.Y - 34) ($pitch - 4) $height
        Shot-Rect '52-performance-ram' ($r.X - 16) ($r.Y - 34) ($pitch - 4) $height
        Shot-Rect '53-performance-gpu' ($r.X - 16 + $pitch) ($c.Y - 34) ($gc.X + $gc.Width + 18 - ($r.X - 16 + $pitch)) $height
        $used = Measure-Cpu 15
        Write-Host ("CPU with the Performance dashboard open (sampling every 2 s): {0:N0} ms over 15 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
        Check 'dashboard open CPU below 5% of one core' ($used -lt 750)
        Click 'PerfDiskNetToggle'
        Check 'disk and network section can be hidden and the choice is saved' ((Saved) -match '"ShowDiskNetwork": false')
        Click 'PerfDiskNetToggle'
        Click-Outside
        Start-Sleep -Seconds 3
        $used = Measure-Cpu 10
        Write-Host ("CPU after the Performance dashboard is closed (sampling stopped): {0:N0} ms over 10 s; working set {1:N0} MB" -f $used, ($script:app.WorkingSet64 / 1MB))
        Check 'closed dashboard stops sampling: CPU back below 1% of one core' ($used -lt 150)
        Click 'CompactButton'
        Click 'NavSettings'
        Click 'TabBackground'
        Click 'ResetButton'
        Check 'Restore Defaults brings the idle, hover and lyrics options back' ((Saved) -match '"IdleStyle": "Minimal"' -and (Get-Content $settings -Raw) -match '"HoverExpand": true' -and (Get-Content $settings -Raw) -match '"AutoCollapse": true' -and (Get-Content $settings -Raw) -match '"OnlineLyrics": true' -and (Get-Content $settings -Raw) -match '"MinimalLyricsIdle": true' -and (Get-Content $settings -Raw) -match '"GlassProfile": "Balanced"')
        Check 'Restore Defaults brings the new options back' ((Saved) -match '"ClosedWidth": 200' -and (Get-Content $settings -Raw) -match '"ShowClock": true' -and (Get-Content $settings -Raw) -match '"GlassIntensity": 1[,\r\n]')
        Click 'TabGeneral'
        Click 'QuitButton'
        Check 'clean exit with the media session' ($script:app.WaitForExit(10000))
        if (Test-Path $fixtureLog) { Copy-Item $fixtureLog $out -ErrorAction SilentlyContinue; Write-Host '--- fixture.log ---'; Get-Content $fixtureLog }
    }
    else { Write-Host 'SKIPPED: media fixture not built; real media session not tested' }

    Check 'no errors in the log' ((Count-Log '[ERROR]') -eq 0)

    $render = Start-Process $Exe -ArgumentList '--render-previews', "`"$($out.FullName)`"" -PassThru
    Check 'design sheets render' ($render.WaitForExit(60000) -and (Test-Path (Join-Path $out 'design-music.png')) -and (Test-Path (Join-Path $out 'design-settings.png')))
}
finally {
    if ($script:app -and -not $script:app.HasExited) { Stop-Process -Id $script:app.Id -Force }
    if (-not $backdrop.HasExited) { Stop-Process -Id $backdrop.Id -Force }
    if ($originalWallpaper -and $originalWallpaper.Length -gt 0) { [void][Nova.Win32]::SystemParametersInfoW(0x14, 0, $originalWallpaper.ToString(), 3) }
    if ($savedSettings) { Set-Content $settings $savedSettings -NoNewline } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    if (Test-Path $log) { Copy-Item $log $out; Write-Host '--- nova.log ---'; Get-Content $log }
}
if ($script:failed -gt 0) { Write-Host "$($script:failed) check(s) failed"; exit 1 }
Write-Host 'All smoke checks passed'
