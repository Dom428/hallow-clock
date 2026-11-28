# Hallow Clock uninstaller (run from Windows Settings > Apps, or directly).
# Your timers, alarms, reminders and settings (%APPDATA%\HallowClock) are kept only if you say so.
# Files are removed by name - never a recursive delete.
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Hallow Clock'
Add-Type -AssemblyName System.Windows.Forms
$keep = [System.Windows.Forms.MessageBox]::Show("Uninstall Hallow Clock?`n`nKeep your alarms, timers, reminders and settings in case you reinstall?", 'Uninstall Hallow Clock', 'YesNoCancel', 'Question')
if ($keep -eq 'Cancel') { return }
$exe = Join-Path $dest 'HallowClock.exe'
# quitting saves everything and closes its cards / overlay cleanly
if ((Get-Process HallowClock -ErrorAction SilentlyContinue) -and (Test-Path $exe)) { & $exe --cmd quit | Out-Null; Start-Sleep -Seconds 2 }
Get-Process HallowClock -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600
foreach ($dir in [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop')) { Remove-Item (Join-Path $dir 'Hallow Clock.lnk') -ErrorAction SilentlyContinue }
# Hallow Setup's start-with-Windows entry, if it made one
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'HallowClock' -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\HallowClock' -Recurse -ErrorAction SilentlyContinue
if ($keep -eq 'No') {
    $d = Join-Path $env:APPDATA 'HallowClock'
    foreach ($n in 'settings.json', 'settings.json.tmp', 'clock.json', 'clock.json.tmp', 'status.json', 'status.json.tmp') { Remove-Item (Join-Path $d $n) -Force -ErrorAction SilentlyContinue }
    $c = Join-Path $d 'crashes'; if (Test-Path $c) { Get-ChildItem $c -Filter *.txt -File | Remove-Item -Force -ErrorAction SilentlyContinue; Remove-Item $c -ErrorAction SilentlyContinue }
    if ((Test-Path $d) -and -not (Get-ChildItem $d -Force)) { Remove-Item $d -Force -ErrorAction SilentlyContinue }
}
# the folder holds this script: its files by name, then the (empty) folder, a moment after we exit
$files = ('HallowClock.exe', 'README.txt', 'Uninstall.ps1', 'FontAwesome-LICENSE.txt' | ForEach-Object { "`"$(Join-Path $dest $_)`"" }) -join ' '
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 /nobreak >nul & del /q $files & rmdir `"$dest`"" -WindowStyle Hidden
[System.Windows.Forms.MessageBox]::Show('Hallow Clock is uninstalled.', 'Hallow Clock') | Out-Null
