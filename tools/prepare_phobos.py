# SPDX-License-Identifier: MIT
"""Extract a two-day Mars survey ephemeris and independent midpoint checks."""

import json
from urllib.parse import urlencode
from urllib.request import urlopen

import numpy as np
import spiceypy as spice
from prepare_m3 import CORE, ROOT, load
from scipy.interpolate import CubicHermiteSpline

epoch = load(True)
source = ROOT / "local-data/expedition/phobos.txt"
source.parent.mkdir(parents=True, exist_ok=True)
params = {
    "COMMAND": "401",
    "CENTER": "500@499",
    "EPHEM_TYPE": "VECTORS",
    "REF_PLANE": "FRAME",
    "REF_SYSTEM": "ICRF",
    "TIME_TYPE": "TDB",
    "START_TIME": "2027-01-01",
    "STOP_TIME": "2027-01-03",
    "STEP_SIZE": "2m",
    "VEC_CORR": "NONE",
    "CSV_FORMAT": "YES",
    "VEC_TABLE": "2",
    "OUT_UNITS": "KM-S",
}
if not source.exists():
    query = urlencode({k: f"'{v}'" for k, v in params.items()})
    with urlopen(
        "https://ssd.jpl.nasa.gov/api/horizons.api?format=text&" + query, timeout=90
    ) as response:
        source.write_bytes(response.read())

data = source.read_text()
for expected in (
    "Mars (499)",
    "Phobos (401)",
    "mar099",
    "TDB",
    "ICRF",
    "GEOMETRIC",
    "KM-S",
):
    if expected not in data:
        raise ValueError(f"Unexpected Horizons response, missing {expected}")
rows = data.split("$$SOE")[1].split("$$EOE")[0].strip().splitlines()
times = np.arange(0, 172801, 120)
julian = np.array([float(row.split(",")[0]) for row in rows])
if max(abs((julian - 2461406.5) * 86400 - times)) > 0.0001:
    raise ValueError("Unexpected Horizons timestamps")
samples = np.array([[float(x) for x in line.split(",")[2:8]] for line in rows]) * 1000
nodes = samples[::2]
arc = CubicHermiteSpline(times[::2], nodes[:, :3], nodes[:, 3:])
for n in [0, 1]:
    err = arc(times[1::2], n) - samples[1::2, 3 * n : 3 * n + 3]
    print("Maximum midpoint difference", np.linalg.norm(err, axis=1).max())
sun = spice.spkezr("10", epoch + times[::30], "J2000", "NONE", "4")[0] * 1000
header = {
    "epoch": "2027-01-01 TDB",
    "phobos": "MAR099 / 499 / ICRF",
    "step_s": 240,
    "sun": "DE440s / 4 / J2000",
    "solar_step_s": 3600,
}
text = json.dumps(header, indent=2)[:-2]
for name, vectors in (("satellite", nodes), ("sunlight", sun)):
    values = ",\n    ".join(json.dumps(row) for row in vectors.tolist())
    text += f',\n  "{name}": [\n    ' + values + "\n  ]"
(CORE / "phobos.json").write_text(text + "\n}\n")
(ROOT / "reference/phobos-check.json").write_text(
    json.dumps(samples[1::144].tolist(), indent=2) + "\n"
)
