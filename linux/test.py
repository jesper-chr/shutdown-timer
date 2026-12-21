"""Run: python3 linux/test.py [folder for screenshots]
Never shuts the PC down: shut_down is replaced."""
import sys

from shutdown_timer import Gdk, Gtk, ShutdownTimer, load_style

fired = []
accept = True


def fake_shut_down():
    fired.append(1)
    return accept


class Window(ShutdownTimer):
    above = False

    def set_keep_above(self, on):
        self.above = on
        super().set_keep_above(on)


def check(ok, what):
    assert ok, what
    print("ok:", what)


def shot(name):
    if len(sys.argv) < 2:
        return
    import time
    end = time.time() + 0.6
    while time.time() < end:
        Gtk.main_iteration_do(False)
    g = w.get_window()
    Gdk.pixbuf_get_from_window(g, 0, 0, g.get_width(), g.get_height()).savev(f"{sys.argv[1]}/{name}.png", "png", [], [])


def tick_to(seconds):
    while w.seconds_left > seconds:
        w.tick()


load_style()
w = Window(fake_shut_down)
w.show()
shot("linux-idle")
for bad in "", "0", "-5", "abc", "1441":
    w.minutes.set_text(bad)
    check(not w.start.get_sensitive(), f"start is off for {bad!r}")
w.more.clicked()
check(w.minutes.get_text() == "5", "plus recovers from bad input")
w.less.clicked()
check(w.minutes.get_text() == "1", "minus stops at 1")
w.minutes.set_text("1440")
shot("linux-max")
w.start.clicked()
check(w.status.get_text() == "24:00:00", "a full day fits")
shot("linux-day")
w.cancel.clicked()
w.minutes.set_text("60")
w.start.clicked()
check(w.seconds_left == 3600, "start uses the minutes in the box")
check(w.on_close() is True, "closing while running is refused")
tick_to(301)
check(not w.above, "no warning before 5 minutes")
w.tick()
check(w.above, "window is raised at 5 minutes")
check(w.get_focus() is w.extend[30], "30 minutes is preselected")
shot("linux-warning")
for m, b in w.extend.items():
    before = w.seconds_left
    b.clicked()
    check(w.seconds_left == before + m * 60 and not w.above, f"extend adds {m} minutes")
    tick_to(300)
    check(w.above, f"warns again after adding {m} minutes")
w.cancel.clicked()
check(w.seconds_left == 0 and w.ticker is None and not fired, "cancel stops without shutdown")
accept = False
w.set_time(1)
w.tick()
check(len(fired) == 1 and w.seconds_left == 60 and w.ticker, "a refused shutdown is tried again in a minute")
accept = True
tick_to(0)
check(len(fired) == 2 and w.ticker is None, "shuts down once at zero")
check(w.on_close() is False, "closes when idle")
