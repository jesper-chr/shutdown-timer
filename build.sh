#!/bin/sh
# The compiler (C# 5) and WPF ship with Windows, so there is nothing to install.
cd "$(dirname "$0")" || exit 1
net=/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319
"$net/csc.exe" /nologo /target:winexe /win32icon:icon.ico /resource:Window.xaml \
  /lib:'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF' \
  /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll ShutdownTimer.cs
