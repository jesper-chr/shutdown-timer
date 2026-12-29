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

# Claude: made-up results, so the outcome does not depend on what runs on this PC.
function Found([string[]]$working, [switch]$failed) {
    $c = New-Object ClaudeStatus
    $c.Installed = $true; $c.Failed = $failed
    foreach ($name in $working) { $c.Working.Add($name) }
    $t.SetClaude($c)
}
function Ticks($count) { for ($i = 0; $i -lt $count; $i++) { $t.Tick() } }
function Holding { $t.SecondsLeft -eq 300 -and $w.FindName('Caption').Text -eq 'waiting for Claude' -and -not (Red) }
$script:fired = 0
$script:checks = 0
$t.CheckClaude = [Action]{ $script:checks++ }
$wait = $w.FindName('Wait'); $list = $w.FindName('Working')
$t.SetTime(0)
$w.WindowState = 'Normal'
Check (-not $wait.IsVisible) 'no Claude box without Claude'
Found 'Fix login'
Check ($wait.IsVisible -and -not $wait.IsChecked -and -not $list.IsVisible) 'Claude box appears, not ticked'
$t.SetTime(301); $t.Tick()
Check (Red) 'an unticked box does not wait'
$t.SetTime(0); $wait.IsChecked = $true
Found 'Fix login', 'Dev server (background command)', 'A session with a name that is far too long to fit on one line', 'Four', 'Five'
Check ($list.Text -eq "Working now:`nFix login`nDev server (background command)`nA session with a name that is far too long to fit on one line`nand 2 more") 'lists 3 names and counts the rest'
Shot 'claude-idle'
Found @()
Check ($list.Text -eq 'No session is working right now') 'says when nothing is working'
$t.SetTime(2400); Ticks 2099
Check ($t.SecondsLeft -eq 301) 'the timer runs on when Claude is done early'
$t.Tick(); Check (Red) 'and warns at the normal time'
$t.SetTime(2400); Found 'Fix login'; $w.WindowState = 'Minimized'; Ticks 5000
Check ((Holding) -and $w.WindowState -eq 'Minimized' -and -not $w.Topmost) 'holds at 5:00 without a popup while Claude works'
$w.WindowState = 'Normal'; Shot 'claude-holding'; $w.WindowState = 'Minimized'
Found @(); $t.Tick()
Check ($t.SecondsLeft -eq 300 -and (Red) -and $w.Topmost -and $w.WindowState -eq 'Normal') 'full 5-minute warning once Claude is done'
Ticks 200; Found 'Fix login'; $t.Tick()
Check ((Holding) -and -not $w.Topmost -and $w.WindowState -eq 'Minimized') 'holds again when Claude starts during the warning'
Click 'Extend15'; Check ($t.SecondsLeft -eq 1200 -and $w.FindName('Caption').Text -eq 'until shutdown') 'extend works while holding'
$t.SetTime(60); $t.Tick(); Check (Holding) 'a timer under 5 minutes also waits'
Click 'Cancel'; Check ($t.SecondsLeft -eq 0 -and $w.Title -eq 'Shutdown timer') 'cancel works while holding'
$t.SetTime(301); 1..19 | ForEach-Object { Found @() -failed }; $t.Tick()
Check ((Holding) -and $list.Text -eq "Can't check Claude right now") 'waits through 19 failed checks'
Found @() -failed; $t.Tick()
Check (Red) 'gives up on the 20th failed check'
Found @(); $script:checks = 0; Ticks 289
Check ($script:checks -eq 0) 'no extra check during the warning'
$t.Tick(); Check ($t.SecondsLeft -eq 10 -and $script:checks -eq 1) 'last check 10 seconds before shutdown'
Check ($script:fired -eq 0) 'nothing so far shut down'
Ticks 10; Check ($script:fired -eq 1) 'shuts down after the warning'
$t.SetTime(0)

# Reading what Claude Code prints
$now = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
function Working($sessions, [string[]]$files = @()) {
    $c = New-Object ClaudeStatus
    [Claude]::Add($c, $sessions, $files)
    $c.Working -join ', '
}
function File($minutes, $processId = 1) { "{`"pid`":$processId,`"sessionId`":`"a`",`"status`":`"shell`",`"statusUpdatedAt`":$($now - $minutes * 60000)}" }
Check ((Working '[]') -eq '') 'no sessions'
Check ((Working '[{"name":"A","status":"busy"},{"name":"B","status":"idle"},{"name":"C","status":"waiting"}]') -eq 'A') 'only busy counts as working'
Check ((Working '[{"name":"A","state":"working"},{"name":"B","state":"blocked"},{"name":"C","state":"working","status":"idle"}]') -eq 'A') 'state counts only without a status'
Check ((Working '[{"cwd":"/home/me/app","status":"busy"},{"cwd":"C:\\me\\web","status":"busy"}]') -eq 'app, web') 'a session without a name gets its folder name'
$one = '[{"pid":1,"sessionId":"a","name":"A","status":"busy"}]'
Check ((Working $one (File 29)) -eq 'A (background command)') 'waits for a command up to 30 minutes'
Check ((Working $one (File 31)) -eq '') 'ignores a command after 30 minutes'
Check ((Working $one (File 31 2)) -eq 'A') 'ignores the file of another process'
Check ((Working $one 'not json', '', '{"pid":1,"sessionId":"a","status":"shell"}') -eq 'A') 'an unreadable file leaves the session as working'
$w.Close()
Check (-not $w.IsVisible) 'closes when idle'
