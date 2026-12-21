#!/usr/bin/python3
import math
import os
import subprocess

# Native Wayland gives apps no way to raise a window, and the 5-minute warning needs that.
os.environ.setdefault("GDK_BACKEND", "x11,*")

import gi

gi.require_version("Gdk", "3.0")
gi.require_version("Gtk", "3.0")  # GTK 4 dropped set_keep_above
from gi.repository import Gdk, GLib, Gtk

WARN_SECONDS = 5 * 60
MAX_MINUTES = 1440
RETRY_SECONDS = 60

CSS = b"""
window { background: #1B2230; color: #EEF1F6; font-size: 15px; }
.muted { color: #A3ADC0; }
.time, entry { font-size: 40px; font-weight: 300; }
entry { background: none; border: none; box-shadow: none; color: #EEF1F6; caret-color: #F2C078; padding: 0; min-height: 0; }
button { background: #2C364A; color: #EEF1F6; border: none; border-radius: 14px; box-shadow: none; text-shadow: none;
         font-weight: 600; min-height: 48px; padding: 0 12px; outline: 2px solid currentColor; outline-offset: -5px;
         -gtk-outline-radius: 10px; transition: 120ms; }
button:hover { background: #3E485B; }
button:active { background: #525B6C; }
button.primary { background: #F2C078; color: #2B2010; }
button.primary:hover { background: #F5CE95; }
button.primary:active { background: #F7DBB3; }
button:disabled { opacity: 0.4; }
button.quiet:not(:hover):not(:active) { background: none; }
button.step { min-height: 40px; min-width: 40px; padding: 0; font-size: 20px; font-weight: 400; }
"""


def power_off():
    """Returns whether the system accepted the shutdown."""
    return subprocess.run(["systemctl", "poweroff"]).returncode == 0


def button(text, on_click, *classes, name=None):
    b = Gtk.Button(label=text, use_underline=True)
    b.connect("clicked", lambda _: on_click())
    for c in classes:
        b.get_style_context().add_class(c)
    if name:
        b.get_accessible().set_name(name)
    return b


def label(text, css_class):
    widget = Gtk.Label(label=text)
    widget.get_style_context().add_class(css_class)
    return widget


def column(*children, spacing=0):
    box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=spacing, valign=Gtk.Align.CENTER)
    for child in children:
        box.add(child)
    return box


class ShutdownTimer(Gtk.Window):
    def __init__(self, shut_down=power_off):
        super().__init__(title="Shutdown timer", resizable=False, window_position=Gtk.WindowPosition.CENTER)
        self.shut_down = shut_down
        self.seconds_left = 0  # 0 = not running
        self.total_seconds = 0  # what a full ring stands for
        self.ticker = None

        self.minutes = Gtk.Entry(text="60", max_length=4, width_chars=4, xalign=0.5, has_frame=False, activates_default=True)
        self.minutes.get_accessible().set_name("Minutes until shutdown")
        self.less = button("\u2212", lambda: self.step_minutes(-5), "step", name="5 minutes less")
        self.more = button("+", lambda: self.step_minutes(5), "step", name="5 minutes more")
        for b in self.less, self.more:
            b.set_valign(Gtk.Align.CENTER)
        picker = Gtk.Box(halign=Gtk.Align.CENTER)
        for w in self.less, self.minutes, self.more:
            picker.add(w)
        self.status = label("", "time")
        self.caption = label("", "muted")
        self.middle = Gtk.Stack(halign=Gtk.Align.CENTER, valign=Gtk.Align.CENTER)
        self.middle.add_named(column(picker, label("minutes", "muted")), "idle")
        self.middle.add_named(column(self.status, self.caption), "running")

        self.dial = Gtk.DrawingArea(width_request=232, height_request=232)
        self.dial.connect("draw", self.draw_dial)
        face = Gtk.Overlay(halign=Gtk.Align.CENTER)
        face.add(self.dial)
        face.add_overlay(self.middle)

        self.start = button("_Start timer", self.on_start, "primary")
        self.start.set_can_default(True)
        self.extend = {
            15: button("_15 min", lambda: self.add_minutes(15), name="Extend by 15 minutes"),
            30: button("_30 min", lambda: self.add_minutes(30), "primary", name="Extend by 30 minutes"),
            60: button("1 _hour", lambda: self.add_minutes(60), name="Extend by 1 hour"),
        }
        choices = Gtk.Box(spacing=10, homogeneous=True)
        for b in self.extend.values():
            choices.pack_start(b, True, True, 0)
        self.cancel = button("_Cancel shutdown", self.on_cancel, "quiet")
        self.actions = Gtk.Stack(vhomogeneous=False)
        self.actions.add_named(self.start, "idle")
        self.actions.add_named(column(label("Extend by", "muted"), choices, self.cancel, spacing=10), "running")

        page = column(face, self.actions, spacing=28)
        page.set_size_request(284, -1)
        page.set_property("margin", 28)
        self.add(page)

        self.minutes.connect("changed", lambda _: self.start.set_sensitive(self.read_minutes() > 0))
        self.connect("delete-event", self.on_close)
        self.connect("destroy", Gtk.main_quit)
        page.show_all()
        self.set_default(self.start)
        self.start.grab_focus()
        self.set_time(0)

    def read_minutes(self):
        """Returns 0 when the text is not a whole number from 1 to MAX_MINUTES."""
        text = self.minutes.get_text()
        value = int(text) if text.isdecimal() else 0
        return value if value <= MAX_MINUTES else 0

    def step_minutes(self, step):
        self.minutes.set_text(str(max(1, min(MAX_MINUTES, self.read_minutes() + step))))

    def on_start(self):
        self.set_time(self.read_minutes() * 60)
        self.extend[30].grab_focus()

    def on_cancel(self):
        self.set_time(0)
        self.start.grab_focus()

    def add_minutes(self, minutes):
        self.set_time(self.seconds_left + minutes * 60)

    def on_close(self, *_):
        # Closing the window mid-countdown would silently leave the PC on, so minimize instead.
        if self.seconds_left:
            self.iconify()
        return self.seconds_left > 0

    def set_time(self, seconds, caption="until shutdown"):
        self.seconds_left = self.total_seconds = seconds
        self.caption.set_text(caption)
        if self.ticker:
            GLib.source_remove(self.ticker)
        self.ticker = GLib.timeout_add_seconds(1, self.tick) if seconds else None
        self.set_keep_above(False)
        self.render()

    def tick(self):
        """Counts ticks instead of comparing clock times: a PC woken from sleep past
        the deadline must resume the countdown, not shut down instantly."""
        self.seconds_left -= 1
        self.render()
        if self.seconds_left == WARN_SECONDS:
            self.deiconify()
            self.set_keep_above(True)
            self.present()
            self.extend[30].grab_focus()  # a stray space/enter should extend, never cancel
        if self.seconds_left == 0:
            # Linux refuses while something holds a shutdown lock, such as a system update.
            if self.shut_down():
                GLib.source_remove(self.ticker)
                self.ticker = None
            else:
                self.set_time(RETRY_SECONDS, "blocked, trying again")
        return GLib.SOURCE_CONTINUE

    def render(self):
        hours, rest = divmod(self.seconds_left, 3600)
        minutes, seconds = divmod(rest, 60)
        text = f"{hours}:{minutes:02}:{seconds:02}" if hours else f"{minutes}:{seconds:02}"
        self.status.set_text(text)
        self.set_title(f"{text} until shutdown" if self.seconds_left else "Shutdown timer")
        for stack in self.middle, self.actions:
            stack.set_visible_child_name("running" if self.seconds_left else "idle")
        self.dial.queue_draw()

    def draw_dial(self, _, cr):
        def color(hex_code):
            rgba = Gdk.RGBA()
            rgba.parse(hex_code)
            Gdk.cairo_set_source_rgba(cr, rgba)

        color("#232C3D")
        cr.arc(116, 116, 112, 0, 2 * math.pi)
        cr.fill_preserve()
        warning = 0 < self.seconds_left <= WARN_SECONDS
        color("#57303B" if warning else "#2C364A")
        cr.set_line_width(8)
        cr.stroke()
        if self.seconds_left:
            color("#F26D6D" if warning else "#F2C078")
            cr.set_line_cap(1)  # cairo.LINE_CAP_ROUND
            top = -math.pi / 2
            cr.arc(116, 116, 112, top, top + 2 * math.pi * self.seconds_left / self.total_seconds)
            cr.stroke()


def load_style():
    GLib.set_prgname("shutdown-timer")  # matches the .desktop file, so the dock shows the right icon
    Gtk.Window.set_default_icon_name("shutdown-timer")
    Gtk.Settings.get_default().set_property("gtk-application-prefer-dark-theme", True)
    css = Gtk.CssProvider()
    css.load_from_data(CSS)
    Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)


if __name__ == "__main__":
    load_style()
    ShutdownTimer().show()
    Gtk.main()
