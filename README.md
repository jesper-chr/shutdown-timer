# Shutdown Timer

A small Windows app that shuts your PC down after a set time, for people who fall asleep with it running.

<img src="screenshot.png" width="324" alt="Timer showing 5:00 until shutdown, with buttons to extend by 15 minutes, 30 minutes or 1 hour, or to cancel">

## Download

**[Download ShutdownTimer.exe](https://github.com/jesper-chr/shutdown-timer/releases/latest/download/ShutdownTimer.exe)**, then double-click it. There is nothing to install. It is made for Windows 10 and 11.

The app is not code-signed, so Windows may say "Windows protected your PC" the first time. Choose **More info**, then **Run anyway**.

## Use

1. Set the minutes and press **Start timer**.
2. With 5 minutes left, the window appears on top of your other windows, without a sound.
3. Extend by 15 minutes, 30 minutes or 1 hour, or cancel. Do nothing and the PC shuts down.

Closing the window during a countdown only minimizes it. Only **Cancel shutdown** stops the timer.

> **Save your work first.** The shutdown closes every program without asking, so unsaved work is lost.

## Build

`./build.sh` builds the app from WSL with the C# compiler that comes with Windows. To run the tests, which never shut the PC down:

```
powershell.exe -NoProfile -ExecutionPolicy Bypass -File test.ps1
```
