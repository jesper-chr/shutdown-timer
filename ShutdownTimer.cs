using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

public class ShutdownTimer
{
    const int WarnSeconds = 5 * 60;
    const int MaxMinutes = 1440;

    // /f: an app with unsaved work would otherwise block the shutdown all night.
    public Action ShutDown = () => Process.Start("shutdown.exe", "/s /f /t 0");
    public int SecondsLeft; // 0 = not running
    public readonly Window Window;

    readonly TextBox minutes;
    readonly TextBlock status;
    readonly Ellipse ring, track;
    readonly Button start, extend;
    readonly UIElement setup, running, actions;
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    int totalSeconds; // what a full ring stands for

    public ShutdownTimer()
    {
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
            Window = (Window)XamlReader.Load(xaml);
        minutes = Find<TextBox>("Minutes");
        status = Find<TextBlock>("Status");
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
        timer.IsEnabled = seconds > 0;
        Window.Topmost = false;
        Render();
    }

    // Counts ticks instead of comparing clock times: a PC woken from sleep past
    // the deadline must resume the countdown, not shut down instantly.
    public void Tick()
    {
        SecondsLeft--;
        Render();
        if (SecondsLeft == WarnSeconds)
        {
            Window.WindowState = WindowState.Normal;
            Window.Topmost = true;
            Window.Activate();
            extend.Focus(); // a stray space/enter should extend, never cancel
        }
        if (SecondsLeft == 0)
        {
            timer.Stop();
            ShutDown();
        }
    }

    void Render()
    {
        bool on = SecondsLeft > 0;
        TimeSpan left = TimeSpan.FromSeconds(SecondsLeft);
        status.Text = SecondsLeft < 3600 ? left.ToString(@"m\:ss") : (int)left.TotalHours + left.ToString(@"\:mm\:ss");
        Window.Title = on ? status.Text + " until shutdown" : "Shutdown timer";
        setup.Visibility = start.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        running.Visibility = actions.Visibility = on ? Visibility.Visible : Visibility.Collapsed;

        string warning = on && SecondsLeft <= WarnSeconds ? "Warning" : "";
        ring.Stroke = (Brush)Window.FindResource("Ring" + warning);
        track.Stroke = (Brush)Window.FindResource("Track" + warning);

        // Dash lengths are measured in stroke widths; the second dash is a gap longer than the circle.
        double circle = Math.PI * (232 - ring.StrokeThickness) / ring.StrokeThickness;
        ring.Visibility = running.Visibility;
        if (on) ring.StrokeDashArray = new DoubleCollection { circle * SecondsLeft / totalSeconds, circle * 2 };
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
        new Application().Run(new ShutdownTimer().Window);
    }
}
