# SPDX-License-Identifier: MIT
"""Design the three training maneuvers by matching forward and backward arcs."""

import json
import math

import numpy as np
from numpy.linalg import norm
from prepare_m3 import CORE, TIMES
from scipy.integrate import solve_ivp
from scipy.interpolate import CubicHermiteSpline
from scipy.optimize import brentq, root

sky = json.loads((CORE / "m3-sky.json").read_text())
nodes = np.array(sky["samples"])
luna = CubicHermiteSpline(TIMES, nodes[:, :3], nodes[:, 3:6])
solar = CubicHermiteSpline(TIMES, nodes[:, 6:9], nodes[:, 9:12])
earth, moon, sun = sky["gm_m3_s2"]
nominal = 3 * 86400
leo = sky["radius_m"][0] + 400000
lunar = sky["radius_m"][1] + 100000
rate = (earth / leo**3) ** 0.5
omega = (moon / lunar**3) ** 0.5


def unit(v):
    return v / norm(v)


radial = unit(luna(nominal))
pole = unit(np.cross(radial, luna(nominal, 1)))
tangent = np.cross(pole, radial)
distance = norm(luna(nominal))


def direction(angle):
    return math.cos(angle) * radial + math.sin(angle) * tangent


# Approximate the departure phase by a Kepler arc with perigee at burn midpoint.
def time_error(axis):
    eccentricity = 1 - leo / axis
    anomaly = math.acos((1 - distance / axis) / eccentricity)
    return (
        (anomaly - eccentricity * math.sin(anomaly)) * (axis**3 / earth) ** 0.5
        - nominal
        + 200
    )


axis = brentq(time_error, (distance + leo) / 2 + 1, 1e9)
p = leo * (2 - leo / axis)
ecc = 1 - leo / axis
anomaly = math.acos((p / distance - 1) / ecc)
speed = math.sqrt(earth * p) / leo
incoming = math.sqrt(earth / p) * (
    ecc * math.sin(anomaly) * radial + (1 + ecc * math.cos(anomaly)) * tangent
) - luna(nominal, 1)
turn = math.asin(1 / (1 + lunar * norm(incoming) ** 2 / moon))
theta = math.atan2(incoming @ tangent, incoming @ radial) + turn
phase = -anomaly - 200 * rate
outward = direction(-anomaly + math.pi / 2)
normal = -direction(theta)
initial = np.r_[
    leo * direction(phase) + outward * 12,
    leo * rate * direction(phase + math.pi / 2) + outward * 0.4,
]


def goal(t):
    angle = theta + omega * (t - nominal + 135)
    return np.r_[
        luna(t) + lunar * direction(angle - math.pi / 2) + normal * 27,
        luna(t, 1) + omega * lunar * direction(angle),
    ]


def gravity(position, gm):
    return position * (-gm / (position @ position) ** 1.5)


def arc(start, stop, state, thrust=0):
    def ode(t, y):
        pos, m, s = y[:3], luna(t), solar(t)
        acceleration = (
            gravity(pos, earth)
            + gravity(pos - m, moon)
            + gravity(m, moon)
            + gravity(pos - s, sun)
            + gravity(s, sun)
            + thrust
        )
        return np.concatenate([y[3:], acceleration])

    result = solve_ivp(
        ode, [start, stop], state, rtol=3e-12, atol=1e-8, method="DOP853"
    )
    if not result.success:
        raise ValueError(result.message)
    return result.y[:, -1]


def solve(arrival):
    start = arc(0, 120, initial)
    end = goal(arrival)
    # Reserve a small, deliberately nonzero 40 s correction at the midpoint.
    trim = direction(0.63) * 2.5

    def residual(dv):
        depart = arc(120, 280, start, dv[:3] / 160)
        left = arc(280, 129600, depart)
        brake = arc(arrival, arrival - 90, end)
        approach = arc(arrival - 90, arrival - 180, brake, dv[3:] / 90)
        right = arc(arrival - 180, 129640, approach)
        right = arc(129640, 129600, right, trim / 40)
        return (left - right) * np.array([0.00001] * 3 + [1.0] * 3)

    guess = np.r_[
        outward * (speed - leo * rate),
        normal * (math.sqrt(incoming @ incoming + 2 * moon / lunar) - omega * lunar),
    ]
    result = root(residual, guess, options={"xtol": 1e-11, "eps": 1e-14})
    if norm(result.fun) > 1e-7:
        raise ValueError(result.message)
    print(
        arrival, "s, delta-v (m/s)", norm(result.x[:3]), norm(trim), norm(result.x[3:])
    )
    return {
        "arrival_s": arrival,
        "departure": result.x[:3].tolist(),
        "correction": trim.tolist(),
        "braking": result.x[3:].tolist(),
    }


if __name__ == "__main__":
    period = round(2 * math.pi / omega)
    plans = {
        "pole": pole.tolist(),
        "earth_radial": direction(phase).tolist(),
        "earth_normal": outward.tolist(),
        "moon_radial_at_72h": direction(theta + 135 * omega - math.pi / 2).tolist(),
        "moon_normal": normal.tolist(),
        "windows": [solve(nominal + offset) for offset in (-period, 0, period)],
    }
    (CORE / "m3-burns.json").write_text(json.dumps(plans, indent=2) + "\n")
