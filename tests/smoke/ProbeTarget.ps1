<#
  Helper for HotZoneProbe.ps1: a window that counts the mouse input it receives, in its own process so that the
  modal loop Windows starts when a title bar is clicked cannot block the probe script.
  Mode 'borderless' = full-screen window without a title bar, 'maximized' = maximized window with a title bar.
#>
param([Parameter(Mandatory)][string]$Mode, [Parameter(Mandatory)][string]$StateFile)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System; using System.IO; using System.Windows.Forms; using System.Runtime.InteropServices;
public class TargetForm : Form {
    public long Moves, Downs; public string StateFile;
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    protected override void WndProc(ref Message m) {
        // client and non-client (title bar) input both count
        if (m.Msg == 0x0200 || m.Msg == 0x00A0) Moves++;
        else if (m.Msg == 0x0201 || m.Msg == 0x00A1) Downs++;
        base.WndProc(ref m);
    }
    public void Save() { try { File.WriteAllText(StateFile, "ready " + Moves + " " + Downs); } catch { } }
}
'@
[void][TargetForm]::SetProcessDPIAware()
$form = [TargetForm]::new()
$form.StateFile = $StateFile
$form.BackColor = [System.Drawing.Color]::DimGray
if ($Mode -eq 'maximized') { $form.WindowState = 'Maximized'; $form.Text = 'Probe target (maximized window with title bar)' }
else { $form.FormBorderStyle = 'None'; $form.StartPosition = 'Manual'; $form.Bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds }
$timer = [System.Windows.Forms.Timer]::new(); $timer.Interval = 50
$timer.add_Tick({ $form.Save() })
$timer.Start()
[System.Windows.Forms.Application]::Run($form)
