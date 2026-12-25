#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Independent numeric oracle for M1, Python >= 3.10, no third-party packages.

A circular reference orbit and RK4 in a translating, nonrotating frame.
The three replays are torque-free with aligned ports. This is not a game loop.
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCENE = ROOT / "reference" / "m1.json"
GOLDEN = ROOT / "reference" / "expected.json"
LIMITS = {"time_s": 0.025, "lateral_m": 0.003, "closing_m_s": 0.0003,
          "lateral_speed_m_s": 0.0003, "position_m": 0.02, "velocity_m_s": 0.0001}
ZERO = (0., 0., 0.)


def plus(a, b, scale=1.):
    return tuple(x + scale * y for x, y in zip(a, b, strict=True))


def orbit(c, t):
    r = c["station"]["position_m"][0]
    v = math.sqrt(c["earth"]["mu_m3_s2"] / r)
    angle = t * v / r
    ca, sa = math.cos(angle), math.sin(angle)
    return (r*ca, r*sa, 0.), (-v*sa, v*ca, 0.)


def approach(c, name):
    ship, station, limits = c["ship"], c["station"], c["capture"]
    rate, mu = c["ticks_per_second"], c["earth"]["mu_m3_s2"]
    h = 1. / rate
    state = (plus(ship["position_m"], station["position_m"], -1.)
             + plus(ship["velocity_m_s"], station["velocity_m_s"], -1.))
    contact_z = station["port_local_m"][2] - ship["port_local_m"][2]

    def deriv(t, s, force):
        base, _ = orbit(c, t)
        craft = plus(base, s[:3])
        km, ks = -mu / math.hypot(*craft)**3, -mu / math.hypot(*base)**3
        return s[3:] + tuple(km*a - ks*b + f / ship["mass_kg"]
                             for a, b, f in zip(craft, base, force, strict=True))

    for tick in range(c["replay_horizon_ticks"]):
        f = next((p["force_body_n"] for p in c["replays"][name]
                  if p["from_tick"] <= tick < p["until_tick"]), ZERO)
        t = tick * h
        k1 = deriv(t, state, f)
        k2 = deriv(t+h/2, plus(state,k1,h/2), f)
        k3 = deriv(t+h/2, plus(state,k2,h/2), f)
        k4 = deriv(t+h, plus(state,k3,h), f)
        after = tuple(a + h * (b + 2*d + 2*e + g)/6
                      for a,b,d,e,g in zip(state,k1,k2,k3,k4,strict=True))
        if state[2] > contact_z >= after[2]:
            u = (state[2]-contact_z)/(state[2]-after[2])
            x,y,_,vx,vy,vz = plus(state, plus(after,state,-1), u)
            lateral, tangential = math.hypot(x,y), math.hypot(vx,vy)
            if lateral > limits["max_lateral_m"]:
                result = "Offset"
            elif not limits["min_closing_m_s"] < -vz <= limits["max_closing_m_s"]:
                result = "TooFast" if -vz > 0 else "NotClosing"
            elif tangential > limits["max_lateral_m_s"]:
                result = "LateralSpeed"
            else:
                result = "Captured"
            return {"result": result, "time_s": (tick+u)*h, "lateral_m": lateral,
                    "closing_m_s": -vz, "lateral_speed_m_s": tangential}
        state = after
    raise ValueError(f"{name} did not cross the plane within the test window")


def generate(c):
    p,v = orbit(c,0)
    if math.dist(p,c["station"]["position_m"]) > 1e-8 or math.dist(v,c["station"]["velocity_m_s"]) > 1e-9:
        raise ValueError("Inconsistent initial conditions for the circular orbit")
    if abs(p[0]-c["earth"]["radius_m"]-c["station"]["altitude_m"]) > 1e-6:
        raise ValueError("Inconsistent initial radius")
    for body in ("ship", "station"):
        if c[body]["orientation_xyzw"] != [0,0,0,1] or any(c[body]["body_omega_rad_s"]):
            raise ValueError("Oracle requires aligned, non-rotating bodies")
    pos, vel = orbit(c,3600.)
    out = {"scenario":c["id"], "version":c["version"],
           "orbit_3600s":{"position_m":list(pos),"velocity_m_s":list(vel)},
           "replays": {name:approach(c, name) for name in c["replays"]}}
    wanted = {"align":"Captured", "drift":"Offset", "too_fast":"TooFast"}
    if {k:r["result"] for k,r in out["replays"].items()} != wanted:
        raise ValueError("The reference scenario no longer exercises three distinct outcomes")
    return out


def compare(want, got, path="", key="", strict=False):
    if isinstance(want,dict):
        if not isinstance(got,dict):
            raise ValueError(f"{path} expected object")
        for k,v in want.items():
            if k not in got:
                raise ValueError(f"{path}/{k} missing")
            compare(v,got[k],path+"/"+k,k,strict)
    elif isinstance(want,list):
        if not isinstance(got,list) or len(want)!=len(got):
            raise ValueError(f"{path} invalid array length or type")
        for i,v in enumerate(want):
            compare(v,got[i],f"{path}/{i}",key,strict)
    elif isinstance(want,(float,int)):
        eps = 1e-7 if strict and key in LIMITS else LIMITS.get(key,0.)
        if type(got) not in (int,float) or not math.isfinite(got) or abs(want-got)>eps:
            raise ValueError(f"{path} expected {want} +/- {eps}, got {got!r}")
    elif got!=want:
        raise ValueError(f"{path} expected {want!r}, got {got!r}")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument("--trace",type=Path,help="Compare an independent simulator result to the fixture")
    mode.add_argument("--print-reference",action="store_true",help="Print computed values without changing files")
    args=parser.parse_args()
    calc=generate(json.loads(SCENE.read_text(encoding="utf-8")))
    if args.print_reference:
        print(json.dumps(calc,indent=2,allow_nan=False))
        return
    golden=json.loads(GOLDEN.read_text(encoding="utf-8"))
    compare(calc,golden,strict=True)
    for k,item in calc["replays"].items():
        print(f'{k:10} {item["result"]:10} t={item["time_s"]:.4f} s  offset={item["lateral_m"]:.6f} m  closing={item["closing_m_s"]:.5f} m/s')
    if args.trace:
        if args.trace.resolve()==GOLDEN.resolve():
            raise ValueError("Use a trace exported by the simulation")
        compare(golden,json.loads(args.trace.read_text(encoding="utf-8-sig")))
        print("PASS: submitted trace within M1 limits.")
    else:
        print("PASS: reference data only. No game code was tested.")


if __name__=="__main__":
    try:
        main()
    except (ValueError,TypeError,KeyError,OSError,ArithmeticError) as err:
        print(f"FAIL: {err}",file=sys.stderr)
        sys.exit(1)
