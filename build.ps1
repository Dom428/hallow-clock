# Builds HallowClock.exe with the C# compiler that ships with Windows (.NET Framework 4.8) - nothing to install.
#   .\build.ps1          the app (also copied into package\)
#   .\build.ps1 -Tests   also tests\ClockTests.exe (timer maths incl. pause / resume / +1 min, alarm scheduling: weekdays, DST changes,
#                        time zones, sleep / wake catch-up, snooze, the reminder sentence parser, game-mode alert routing (other monitor /
#                        banner / sound), persistence round trip, pipe commands over a real pipe, status.json without labels, the
#                        overlay never over a screen's middle, the pages in dark and light). Tests use a FAKE clock and a recording
#                        notifier: no toasts, no sounds, no windows on screen, nothing outside their own temp folder.
#                        1.2: edit in place, duplicate / skip next / every N days, quick +5 / +10 / +15, gentle wake, the sound
#                        preview (a no-op in tests), status.json for Hallow Overlay, the editors drawn in dark and light.
#                        1.3: the pomodoro, the line to Hallow Remote (a recording stand-in), the hotkeys (a recording stand-in -
#                        never a real RegisterHotKey), the new cards drawn in dark and light.
#                        1.4 (tests\ClockTests14.cs): undo delete (a running timer still counting, nothing rings while deleted,
#                        the 8 s window, pipe undo, the bar drawn in dark and light) and the new reminder sentences.
#                        1.5 (tests\ClockTests15.cs): the Missed list (locked / asleep / not running / a game / away / no answer,
#                        said once when you're back, 24 h, never in status.json or the pipe; the page and its bar in dark and light)
#                        and "the day after tomorrow", "in 2 weeks", "friday next week" (a Friday today, month / year ends, DST).
#                        1.6 (tests\ClockTests16.cs): world clocks by city (the table, search, pins, the tooltip), the converter
#                        (DST gaps / repeats), focus sessions per day, the sleep timer (a recording stand-in only - never the real
#                        media key, screens, sleep or shut down), `alarm` with days, and the new pages in dark and light.
#                        1.7 (tests\ClockTests17.cs): countdowns (calendar days across DST and time zones, 29 Feb, the notice) and
#                        timer sequences (steps, rounds, waiting, sleep / restart, the game rules), and the tabs in a narrow window.
param([switch]$Tests)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'HallowClock.exe'
$refs = "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll", "$wpf\UIAutomationProvider.dll", "$wpf\UIAutomationTypes.dll", "$fw\System.Xaml.dll",
    "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll", "$fw\System.Runtime.Serialization.dll", "$fw\System.Core.dll",
    "$fw\System.IO.Compression.dll", "$fw\System.IO.Compression.FileSystem.dll", "$fw\System.Web.Extensions.dll", "$fw\System.Xml.dll",
    # Windows toast notifications (Windows.UI.Notifications, like Hallow Gear / Net) - Windows' own metadata and the .NET WinRT bridge
    "$fw\System.Runtime.dll", "$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
    "$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd", "$env:WINDIR\System32\WinMetadata\Windows.UI.winmd", "$env:WINDIR\System32\WinMetadata\Windows.Data.winmd",
    # 1.6: Windows' media sessions (Windows.Media.Control, like Hallow Remote) - the sleep timer pauses only what is playing
    "$env:WINDIR\System32\WinMetadata\Windows.Media.winmd"
# app.manifest: per-monitor DPI aware v2 (embedded), runs as the user
$common = @('/nologo', '/optimize+', '/platform:anycpu', "/win32icon:$src\hallow.ico", "/win32manifest:$src\app.manifest", "/resource:$src\Theme.xaml,HallowClock.Theme.xaml", "/resource:$src\hallow.ico,HallowClock.hallow.ico") + ($refs | ForEach-Object { "/reference:$_" })
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName
& "$fw\csc.exe" @($common + @('/target:winexe', "/out:$out", '/main:HallowClock.Program') + $files)
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
$pkg = Join-Path $PSScriptRoot 'package'
if (Test-Path $pkg) { Copy-Item $out $pkg -Force }
"Built $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
if ($Tests) {
    $t = Join-Path $PSScriptRoot 'tests\ClockTests.exe'
    & "$fw\csc.exe" @($common + @('/target:exe', "/out:$t", '/main:HallowClock.Tests.Run') + $files + (Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter *.cs | ForEach-Object FullName))
    if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
    "Built $t"
}
