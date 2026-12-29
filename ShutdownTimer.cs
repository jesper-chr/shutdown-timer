using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

public class ShutdownTimer
{
    const int WarnSeconds = 5 * 60;
    const int MaxMinutes = 1440;
    const int CheckSeconds = 30;
    const int LastCheckSeconds = 10; // before the shutdown; a check normally takes about 1 second
    // 10 minutes of failed checks: after that a broken check must not keep the PC on all night.
    const int MaxFailures = 10 * 60 / CheckSeconds;

    // /f: an app with unsaved work would otherwise block the shutdown all night.
    public Action ShutDown = () => Process.Start("shutdown.exe", "/s /f /t 0");
    public Action CheckClaude = () => { }; // does nothing until WatchClaude, so tests never look for a real Claude
    public int SecondsLeft; // 0 = not running
    public readonly Window Window;

    readonly TextBox minutes;
    readonly TextBlock status, caption, working;
    readonly CheckBox wait;
    readonly Ellipse ring, track;
    readonly Button start, extend;
    readonly UIElement setup, running, actions, claudePanel;
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    int totalSeconds; // what a full ring stands for
    bool held; // the countdown stands still because Claude is working
    ClaudeStatus claude = new ClaudeStatus();
    int failures; // checks in a row without an answer

    public ShutdownTimer()
    {
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
            Window = (Window)XamlReader.Load(xaml);
        minutes = Find<TextBox>("Minutes");
        status = Find<TextBlock>("Status");
        caption = Find<TextBlock>("Caption");
        working = Find<TextBlock>("Working");
        wait = Find<CheckBox>("Wait");
        claudePanel = Find<UIElement>("ClaudePanel");
        ring = Find<Ellipse>("Ring");
        track = Find<Ellipse>("Track");
        start = Find<Button>("Start");
        extend = Find<Button>("Extend30");
        setup = Find<UIElement>("Setup");
        running = Find<UIElement>("Running");
        actions = Find<UIElement>("Actions");

        minutes.TextChanged += (s, e) => start.IsEnabled = ReadMinutes() > 0;
        Find<Button>("Less").Click += (s, e) => StepMinutes(-5);
        Find<Button>("More").Click += (s, e) => StepMinutes(5);
        start.Click += (s, e) => { SetTime(ReadMinutes() * 60); extend.Focus(); };
        foreach (Button choice in Find<Panel>("ExtendChoices").Children)
        {
            int seconds = int.Parse((string)choice.Tag) * 60;
            choice.Click += (s, e) => SetTime(SecondsLeft + seconds);
        }
        Find<Button>("Cancel").Click += (s, e) => { SetTime(0); start.Focus(); };
        wait.Click += (s, e) => { Render(); CheckClaude(); };
        timer.Tick += (s, e) => Tick();
        Window.SourceInitialized += (s, e) => DarkTitleBar();
        // Closing the window mid-countdown would silently leave the PC on, so minimize instead.
        Window.Closing += (s, e) =>
        {
            if (SecondsLeft == 0) return;
            e.Cancel = true;
            Window.WindowState = WindowState.Minimized;
        };
        SetTime(0);
    }

    T Find<T>(string name) { return (T)Window.FindName(name); }

    // Returns 0 when the text is not a whole number from 1 to MaxMinutes.
    int ReadMinutes()
    {
        int value;
        return int.TryParse(minutes.Text, out value) && value > 0 && value <= MaxMinutes ? value : 0;
    }

    void StepMinutes(int step)
    {
        minutes.Text = Math.Max(1, Math.Min(MaxMinutes, ReadMinutes() + step)).ToString();
    }

    public void SetTime(int seconds)
    {
        SecondsLeft = totalSeconds = seconds;
        held = false;
        timer.IsEnabled = seconds > 0;
        Window.Topmost = false;
        Render();
    }

    bool Waits { get { return wait.IsChecked == true; } }

    // A failed check counts as working until MaxFailures.
    bool ClaudeWorking
    {
        get { return Waits && (claude.Working.Count > 0 || (failures > 0 && failures < MaxFailures)); }
    }

    // Looks for Claude at the start, every CheckSeconds, and when CheckClaude is called.
    void WatchClaude()
    {
        bool looking = false; // a look can outlast CheckSeconds when WSL hangs
        CheckClaude = async () =>
        {
            if (looking || (SecondsLeft > 0 && !Waits)) return;
            looking = true;
            SetClaude(await Task.Run(() => Claude.Look()));
            looking = false;
        };
        var checks = new DispatcherTimer { Interval = TimeSpan.FromSeconds(CheckSeconds) };
        checks.Tick += (s, e) => CheckClaude();
        Window.Loaded += (s, e) => { CheckClaude(); checks.Start(); };
    }

    public void SetClaude(ClaudeStatus found)
    {
        claude = found;
        failures = found.Failed && found.Working.Count == 0 ? failures + 1 : 0;
        // Never hidden again: a stopped WSL would otherwise take a ticked box away.
        if (found.Installed) claudePanel.Visibility = Visibility.Visible;
        Render();
    }

    // Counts ticks instead of comparing clock times: a PC woken from sleep past
    // the deadline must resume the countdown, not shut down instantly.
    public void Tick()
    {
        if (ClaudeWorking && SecondsLeft <= WarnSeconds + 1)
        {
            Hold();
            return;
        }
        if (held) held = false; // show the full 5:00 with the warning before counting on
        else SecondsLeft--;
        Render();
        if (SecondsLeft == WarnSeconds)
        {
            Window.WindowState = WindowState.Normal;
            Window.Topmost = true;
            Window.Activate();
            extend.Focus(); // a stray space/enter should extend, never cancel
        }
        if (SecondsLeft == LastCheckSeconds) CheckClaude();
        if (SecondsLeft == 0)
        {
            timer.Stop();
            ShutDown();
        }
    }

    // Goes back to 5:00 if needed, so the warning gets its full time once Claude is done.
    void Hold()
    {
        if (Window.Topmost) // Claude started again during the warning: stop covering the movie
        {
            Window.Topmost = false;
            Window.WindowState = WindowState.Minimized;
        }
        held = true;
        SecondsLeft = WarnSeconds;
        totalSeconds = Math.Max(totalSeconds, WarnSeconds);
        Render();
    }

    void Render()
    {
        bool on = SecondsLeft > 0;
        TimeSpan left = TimeSpan.FromSeconds(SecondsLeft);
        status.Text = SecondsLeft < 3600 ? left.ToString(@"m\:ss") : (int)left.TotalHours + left.ToString(@"\:mm\:ss");
        caption.Text = held ? "waiting for Claude" : "until shutdown";
        Window.Title = on ? status.Text + " " + caption.Text : "Shutdown timer";
        working.Visibility = Waits ? Visibility.Visible : Visibility.Collapsed;
        working.Text = WorkingText();
        setup.Visibility = start.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        running.Visibility = actions.Visibility = on ? Visibility.Visible : Visibility.Collapsed;

        string warning = on && !held && SecondsLeft <= WarnSeconds ? "Warning" : "";
        ring.Stroke = (Brush)Window.FindResource("Ring" + warning);
        track.Stroke = (Brush)Window.FindResource("Track" + warning);

        // Dash lengths are measured in stroke widths; the second dash is a gap longer than the circle.
        double circle = Math.PI * (232 - ring.StrokeThickness) / ring.StrokeThickness;
        ring.Visibility = running.Visibility;
        if (on) ring.StrokeDashArray = new DoubleCollection { circle * SecondsLeft / totalSeconds, circle * 2 };
    }

    string WorkingText()
    {
        const int max = 3; // names; more would push the buttons off a small screen
        var names = claude.Working;
        if (names.Count == 0) return failures > 0 ? "Can't check Claude right now" : "No session is working right now";
        string text = "Working now:\n" + string.Join("\n", names.Take(max));
        return names.Count > max ? text + "\nand " + (names.Count - max) + " more" : text;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    void DarkTitleBar()
    {
        int on = 1; // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE; older Windows ignores it
        DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle, 20, ref on, sizeof(int));
    }

    [STAThread]
    static void Main()
    {
        var application = new Application();
        var shutdownTimer = new ShutdownTimer();
        shutdownTimer.WatchClaude();
        application.Run(shutdownTimer.Window);
    }
}

// What one look found, in Windows and WSL together.
public class ClaudeStatus
{
    public bool Installed;
    public bool Failed; // at least one Claude gave no usable answer
    public readonly List<string> Working = new List<string>(); // names of the sessions to wait for
}

// Finds the Claude Code sessions in Windows and in every running WSL distribution.
public static class Claude
{
    // A command Claude left running can be a build, but also a dev server that never ends.
    const int CommandMinutes = 30;
    const int TimeoutMs = 20000;
    const int NotInstalled = 127; // same as sh uses for an unknown command
    const string Separator = "\n---\n";

    const string WindowsCommand = "/c \"where /q claude || exit 127 & claude agents --json\"";

    // Prints the sessions, the separator, and the session files that Add needs.
    // WSL also finds Windows programs, under /mnt; those sessions are already counted.
    // Double quotes would end the argument, so the dots in the grep pattern stand for them.
    const string WslScript =
        "PATH=$HOME/.local/bin:$PATH; case $(command -v claude) in ''|/mnt/*) exit 127;; esac; " +
        "claude agents --json || exit 1; echo; echo ---; grep -hs status.:.shell ~/.claude/sessions/*.json; exit 0";

    public static ClaudeStatus Look()
    {
        var found = new ClaudeStatus();
        Try(found, () =>
        {
            string output;
            if (!Ask(found, "cmd.exe", WindowsCommand, out output)) return;
            string folder = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\.claude\sessions");
            Add(found, output, Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json").Select(ReadFile) : new string[0]);
        });
        Try(found, () =>
        {
            // wsl.exe takes quotes around the name as part of it; names cannot contain spaces.
            foreach (string name in RunningDistributions())
                Try(found, () =>
                {
                    string output;
                    if (!Ask(found, "wsl.exe", "-d " + name + " -e sh -lc \"" + WslScript + "\"", out output)) return;
                    int end = output.IndexOf(Separator);
                    Add(found, output.Substring(0, end), output.Substring(end + Separator.Length).Split('\n'));
                });
        });
        return found;
    }

    // One broken place must not hide the sessions in the others.
    static void Try(ClaudeStatus found, Action look)
    {
        try { look(); }
        catch (Exception) { found.Failed = true; }
    }

    // Returns false when there is no Claude in this place.
    static bool Ask(ClaudeStatus found, string program, string arguments, out string output)
    {
        int exitCode = Run(program, arguments, out output);
        if (exitCode == NotInstalled) return false;
        found.Installed = true;
        if (exitCode != 0) throw new InvalidOperationException("claude agents failed: " + exitCode);
        return true;
    }

    // sessions: what "claude agents --json" printed. It also says "busy" when Claude is done and
    // only a command is still running. Just the session files tell those apart, with "shell".
    // Their format is internal to Claude Code, so an unreadable one leaves the session as busy.
    public static void Add(ClaudeStatus found, string sessions, IEnumerable<string> sessionFiles)
    {
        var json = new JavaScriptSerializer();
        var commandSince = new Dictionary<string, double>(); // Unix time in milliseconds
        foreach (string file in sessionFiles)
        {
            try
            {
                var session = (Dictionary<string, object>)json.DeserializeObject(file);
                if (Text(session, "status") == "shell") commandSince[Key(session)] = Convert.ToDouble(session["statusUpdatedAt"]);
            }
            catch (Exception) { }
        }

        double now = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
        foreach (Dictionary<string, object> session in (object[])json.DeserializeObject(sessions))
        {
            // Background sessions have a state, and get a status only once their process runs.
            string status = Text(session, "status");
            if (status != "busy" && !(status == "" && Text(session, "state") == "working")) continue;

            string name = Text(session, "name");
            if (name == "") name = Text(session, "cwd").Split('/', '\\').Last();
            double since;
            if (commandSince.TryGetValue(Key(session), out since))
            {
                if (now - since > CommandMinutes * 60000) continue;
                name += " (background command)";
            }
            found.Working.Add(name);
        }
    }

    // Both are needed: files of closed sessions stay behind, and process and session IDs get reused.
    static string Key(Dictionary<string, object> session)
    {
        return Text(session, "pid") + " " + Text(session, "sessionId");
    }

    // Returns "" when the key is missing.
    static string Text(Dictionary<string, object> session, string key)
    {
        object value;
        return session.TryGetValue(key, out value) ? Convert.ToString(value) : "";
    }

    // Returns "" when Claude removes or rewrites the file at this moment.
    static string ReadFile(string path)
    {
        try { return File.ReadAllText(path); }
        catch (IOException) { return ""; }
    }

    // Only running ones: asking a stopped distribution would start it, and it has no sessions.
    static IEnumerable<string> RunningDistributions()
    {
        var installed = new List<string>();
        using (var all = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss"))
        {
            if (all == null) return installed;
            foreach (string id in all.GetSubKeyNames())
                using (var distribution = all.OpenSubKey(id))
                    installed.Add(distribution.GetValue("DistributionName") as string);
        }
        if (installed.Count == 0) return installed;
        string output;
        Run("wsl.exe", "-l --running -q", out output);
        // wsl.exe writes UTF-16, hence the zeros. With nothing running it prints a sentence instead of names.
        var running = output.Replace("\0", "").Split('\r', '\n');
        return installed.Where(name => running.Contains(name)).ToList();
    }

    // Returns the exit code.
    static int Run(string program, string arguments, out string output)
    {
        var info = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            // cmd runs programs from the current folder first, and that can be Downloads.
            WorkingDirectory = Environment.SystemDirectory
        };
        using (var process = Process.Start(info))
        {
            var reading = process.StandardOutput.ReadToEndAsync();
            if (!reading.Wait(TimeoutMs) || !process.WaitForExit(TimeoutMs))
            {
                process.Kill();
                throw new TimeoutException();
            }
            output = reading.Result;
            return process.ExitCode;
        }
    }
}
