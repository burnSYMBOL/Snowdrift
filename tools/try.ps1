# Runs Snowdrift beside a window: a picture, the log, and how much processor it uses.
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Shot($name) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  [System.Drawing.Graphics]::FromImage($i).CopyFromScreen(0, 0, 0, 0, $i.Size); $i.Save("$pwd/test/$name.png")
}
Start-Process notepad; Start-Sleep 3
$p = Start-Process ./out/Snowdrift.exe --tray -PassThru; $null = $p.Handle
Start-Sleep 12; $p.Refresh()
if ($p.HasExited) { "It stopped: $($p.ExitCode)"; Get-Content "$env:APPDATA/Snowdrift/log.txt"; exit 1 }
$a = $p.TotalProcessorTime; Start-Sleep 10; $p.Refresh()
"Processor: {0:0.0}% of one core, {1:0.0}% of this computer. Memory: {2:0} MB" -f (($p.TotalProcessorTime - $a).TotalSeconds * 10), (($p.TotalProcessorTime - $a).TotalSeconds * 10 / $env:NUMBER_OF_PROCESSORS), ($p.WorkingSet64 / 1MB) | Tee-Object test/cpu.txt
Shot screen
Start-Process ./out/Snowdrift.exe; Start-Sleep 6; Shot settings
Stop-Process $p
Copy-Item "$env:APPDATA/Snowdrift/log.txt" test/log.txt; Get-Content test/log.txt
if (Select-String -Path test/log.txt -Pattern "Snow stopped|Can't start|No graphics") { exit 1 }
