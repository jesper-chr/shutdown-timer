# Run: powershell.exe -NoProfile -ExecutionPolicy Bypass -File test.ps1 [folder for screenshots]
# Never shuts the PC down: ShutDown is replaced.
param($Shots)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
[void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PSScriptRoot\ShutdownTimer.exe"))
function Check($ok, $what) { if (-not $ok) { throw "FAIL: $what" }; "ok: $what" }
function Click($name) { $w.FindName($name).RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
function Red { "$($w.FindName('Ring').Stroke) $($w.FindName('Track').Stroke)" -eq '#FFF26D6D #FF57303B' }
function Shot($name) {
    if (-not $Shots) { return }
    $w.Dispatcher.Invoke([Action]{}, 'ApplicationIdle')
    $r = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$w.ActualWidth * 2), ([int]$w.ActualHeight * 2), 192, 192, ([Windows.Media.PixelFormats]::Pbgra32)
    $r.Render($w)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r))
    $file = [IO.File]::Create("$Shots\$name.png"); $enc.Save($file); $file.Close()
}

$script:fired = 0
$t = New-Object ShutdownTimer
$w = $t.Window
$t.ShutDown = [Action]{ $script:fired++ }
$w.Show()
Shot 'idle'
$box = $w.FindName('Minutes')
foreach ($bad in '', '0', '-5', 'abc', '1441') { $box.Text = $bad; Check (-not $w.FindName('Start').IsEnabled) "start is off for '$bad'" }
Shot 'invalid'
Click 'More'; Check ($box.Text -eq '5') 'plus recovers from bad input'
Click 'Less'; Check ($box.Text -eq '1') 'minus stops at 1'
$box.Text = '1440'; Shot 'max'; Click 'Start'; Check ($w.FindName('Status').Text -eq '24:00:00') 'a full day fits'; Shot 'day'; Click 'Cancel'
$box.Text = '60'
Click 'Start'
Check ($t.SecondsLeft -eq 3600) 'start uses the minutes in the box'
$w.Close()
Check ($w.IsVisible -and $w.WindowState -eq 'Minimized') 'closing while running minimizes'
while ($t.SecondsLeft -gt 2300) { $t.Tick() }
$w.WindowState = 'Normal'; Shot 'running'; $w.WindowState = 'Minimized'
while ($t.SecondsLeft -gt 301) { $t.Tick() }
Check (-not $w.Topmost -and -not (Red)) 'no warning before 5 minutes'
$t.Tick()
Check ($w.Topmost -and $w.WindowState -eq 'Normal') 'window pops up on top at 5 minutes'
Check (Red) 'dial turns red at 5 minutes'
Shot 'warning'
Check $w.FindName('Extend30').IsFocused '30 minutes is preselected'
foreach ($m in 15, 30, 60) {
    $before = $t.SecondsLeft
    Click "Extend$m"
    Check ($t.SecondsLeft -eq $before + $m * 60 -and -not $w.Topmost -and -not (Red)) "extend adds $m minutes"
    while ($t.SecondsLeft -gt 300) { $t.Tick() }
    Check $w.Topmost "warns again after adding $m minutes"
}
Click 'Cancel'
Check ($t.SecondsLeft -eq 0 -and $script:fired -eq 0 -and -not (Red)) 'cancel stops without shutdown'
$t.SetTime(2); $t.Tick(); $t.Tick()
Check ($script:fired -eq 1) 'shuts down once at zero'
$w.Close()
Check (-not $w.IsVisible) 'closes when idle'
