# Shutdown Timer

A small Windows and Linux app that shuts your PC down after a set time, for people who fall asleep with it running.

<img src="screenshot.png" width="324" alt="Timer with a red dial showing 5:00 until shutdown, with buttons to extend by 15 minutes, 30 minutes or 1 hour, or to cancel">

## Download

### Windows

**[Download ShutdownTimer.exe](https://github.com/jesper-chr/shutdown-timer/releases/latest/download/ShutdownTimer.exe)**, then double-click it. There is nothing to install. It is made for Windows 10 and 11.

The app is not code-signed, so Windows may say "Windows protected your PC" the first time. Choose **More info**, then **Run anyway**.

### Linux

**Ubuntu, Debian, Mint:** [download shutdown-timer.deb](https://github.com/jesper-chr/shutdown-timer/releases/latest/download/shutdown-timer.deb), then install it. Shutdown Timer then appears in your app menu.

```
sudo apt install ./shutdown-timer.deb
```

**Other distributions:** [download shutdown_timer.py](https://github.com/jesper-chr/shutdown-timer/releases/latest/download/shutdown_timer.py) and run `python3 shutdown_timer.py`. It needs systemd, GTK 3, and PyGObject with cairo support.

If the system refuses to shut down, for example during an update, the app tries again every minute.

## Use

1. Set the minutes and press **Start timer**.
2. With 5 minutes left, the dial turns red and the window appears on top of your other windows, without a sound.
3. Extend by 15 minutes, 30 minutes or 1 hour, or cancel. Do nothing and the PC shuts down.

Closing the window during a countdown only minimizes it. Only **Cancel shutdown** stops the timer.

> **Save your work first.** The shutdown closes every program without asking, so unsaved work is lost.

### Wait for Claude (Windows only)

If you use [Claude Code](https://code.claude.com), tick **Also wait for Claude** to keep the PC on until all your sessions and their subagents are done. The timer still runs its full time. If Claude is working when 5 minutes are left, the timer holds there, without a popup, and continues once Claude is done.

- It finds sessions in Windows and in running WSL distributions, including the Code tab of the Claude desktop app. It cannot see Chat, Cowork or cloud sessions.
- The box only appears if the `claude` command is installed in Windows or in a running WSL distribution.
- A session that waits for your answer or permission counts as done.
- If Claude is done but a command it started is still running, such as a dev server, the timer waits for at most 30 minutes after Claude finished.
- If Claude cannot be checked for 10 minutes in a row, the timer continues.

## Build

### Windows

`./build.sh` builds the app from WSL with the C# compiler that comes with Windows. To run the tests, which never shut the PC down:

```
powershell.exe -NoProfile -ExecutionPolicy Bypass -File test.ps1
```

### Linux

`linux/build.sh 1.1.0` builds `shutdown-timer.deb` with that version number. `python3 linux/test.py` runs the tests, which never shut the PC down.
