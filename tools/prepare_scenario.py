#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Embed only the initial conditions and limits in the Godot assembly."""
import json
import sys
from pathlib import Path

fixture = Path(__file__).resolve().parents[1] / "reference" / "m1.json"
scenario = json.loads(fixture.read_text(encoding="utf-8"))
del scenario["replays"], scenario["replay_horizon_ticks"]
target = Path(sys.argv[1])
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(json.dumps(scenario, allow_nan=False), encoding="utf-8")
