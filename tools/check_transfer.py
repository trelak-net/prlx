# SPDX-License-Identifier: MIT
"""Integrate the supplied M3 burn commands directly against SPICE for regression tests."""

import json

import numpy as np
import spiceypy as spice
from numpy.linalg import norm
from prepare_m3 import CORE, ROOT, load, state
from scipy.integrate import solve_ivp

epoch = load(True)
plans = json.loads((CORE / "m3-burns.json").read_text())
mu = {k: spice.bodvrd(k, "GM", 1)[1][0] * 1e9 for k in ("399", "301", "10")}
radius = spice.bodvrd("399", "RADII", 3)[1][0] * 1000 + 400000
axis = np.array(plans["earth_radial"])
port = np.array(plans["earth_normal"])
initial = np.r_[
    radius * axis + 12 * port,
    np.cross(plans["pole"], axis) * np.sqrt(mu["399"] / radius) + 0.4 * port,
]


def integrate(t, end, ship, thrust):
    def derivative(seconds, vector):
        pos = vector[:3]
        acc = thrust - mu["399"] * pos / norm(pos) ** 3
        for key in ("301", "10"):
            body = state(key, epoch + seconds)[:3]
            d = body - pos
            acc += mu[key] * (d / norm(d) ** 3 - body / norm(body) ** 3)
        return np.r_[vector[3:], acc]

    result = solve_ivp(
        derivative, (t, end), ship, method="DOP853", rtol=8e-14, atol=1e-9
    )
    if not result.success:
        raise ValueError(result.message)
    return result.y[:, -1]


def samples(window):
    t, y = 0, initial
    stop = window["arrival_s"]
    for end, command in (
        (120, None),
        (280, "departure"),
        (129600, None),
        (129640, "correction"),
        (stop - 180, None),
        (stop - 90, "braking"),
        (stop, None),
    ):
        thrust = np.array(window[command]) / (end - t) if command else 0
        y = integrate(t, end, y, thrust)
        yield [end, *y.tolist()]
        t = end


if __name__ == "__main__":
    rows = [list(samples(window)) for window in plans["windows"]]
    (ROOT / "reference/m3-flight-check.json").write_text(
        json.dumps(rows, indent=2) + "\n"
    )
