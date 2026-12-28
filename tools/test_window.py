#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Find the center of the smallest connected monitor in X11 coordinates."""
import os
import sys


def position(width, height):
    os.environ["GDK_BACKEND"] = "x11"
    import gi

    gi.require_version("Gtk", "4.0")
    gi.require_version("Gdk", "4.0")
    from gi.repository import Gdk, Gtk

    Gtk.init()
    display = Gdk.Display.get_default()
    if display is None:
        return None
    screens = []
    monitors = display.get_monitors()
    if monitors.get_n_items() < 2:
        return None
    for monitor in monitors:
        area = monitor.get_geometry()
        scale = monitor.get_scale_factor()
        w, h = area.width * scale, area.height * scale
        if w < width or h < height:
            continue
        physical = monitor.get_width_mm() * monitor.get_height_mm()
        x = area.x * scale + (w - width) // 2
        y = area.y * scale + (h - height) // 2
        screens.append((physical or float("inf"), w * h, x, y))
    if screens:
        _, _, x, y = min(screens)
        return f"{x},{y}"
    return None


if __name__ == "__main__":
    try:
        selected = position(*map(int, sys.argv[1].split("x")))
    except (ImportError, ValueError, TypeError, AttributeError):
        selected = None
    if selected:
        print(selected)
