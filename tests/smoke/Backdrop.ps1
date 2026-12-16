# A colourful full-screen window so the translucent island is visible in CI screenshots.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$form = [System.Windows.Forms.Form]::new()
$form.Text = 'NovaSmokeBackdrop'
$form.FormBorderStyle = 'None'
$form.WindowState = 'Maximized'
$form.Add_Paint({
    param($sender, $e)
    $area = $sender.ClientRectangle
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($area,
        [System.Drawing.Color]::FromArgb(143, 180, 244), [System.Drawing.Color]::FromArgb(20, 27, 85), 35.0)
    $e.Graphics.FillRectangle($brush, $area)
    $light = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(110, 227, 236, 255))
    $e.Graphics.FillEllipse($light, 560, -180, 620, 460)
    $deep = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(150, 79, 123, 255))
    $e.Graphics.FillEllipse($deep, -200, 140, 800, 520)
    $brush.Dispose(); $light.Dispose(); $deep.Dispose()
})
[System.Windows.Forms.Application]::Run($form)
