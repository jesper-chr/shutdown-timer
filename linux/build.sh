#!/bin/sh
# Usage: linux/build.sh 1.1.0   -> shutdown-timer.deb in the project folder
set -e
version=${1:?usage: linux/build.sh VERSION}
cd "$(dirname "$0")"
root=$(mktemp -d)
trap 'rm -rf "$root"' EXIT
chmod 755 "$root" # mktemp makes it private, and the package would pass that on to /
install -Dm755 shutdown_timer.py "$root/usr/bin/shutdown-timer"
install -Dm644 icon.svg "$root/usr/share/icons/hicolor/scalable/apps/shutdown-timer.svg"
install -Dm644 /dev/stdin "$root/usr/share/applications/shutdown-timer.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Shutdown Timer
Comment=Shut the PC down after a set time
Exec=shutdown-timer
Icon=shutdown-timer
Categories=Utility;
EOF
install -Dm644 /dev/stdin "$root/DEBIAN/control" <<EOF
Package: shutdown-timer
Version: $version
Architecture: all
Maintainer: jesper-chr <38203589+jesper-chr@users.noreply.github.com>
Depends: python3, python3-gi, python3-gi-cairo, gir1.2-gtk-3.0
Section: utils
Priority: optional
Homepage: https://github.com/jesper-chr/shutdown-timer
Description: Shut the PC down after a set time
 Warns 5 minutes before, with choices to extend or cancel.
EOF
dpkg-deb --root-owner-group --build "$root" ../shutdown-timer.deb
