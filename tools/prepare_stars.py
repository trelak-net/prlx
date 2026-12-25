# SPDX-License-Identifier: MIT
"""Extract the visual subset of the Yale catalog. Keep the upstream file in local-data."""

import csv
import hashlib
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
source = ROOT / "local-data/expedition/stars.csv"
source.parent.mkdir(parents=True, exist_ok=True)
if not source.exists():
    with urlopen(
        "https://raw.githubusercontent.com/isene/starmap/master/data/stars.csv",
        timeout=60,
    ) as response:
        source.write_bytes(response.read())
if (
    hashlib.sha256(source.read_bytes()).hexdigest()
    != "8b36f9e06f7ab275506213cb6ed61ea75570dbfb19725c31ca189fee9196133b"
):
    raise ValueError("Check the catalog revision before regenerating.")
rows = list(csv.reader(source.read_text().splitlines()))[1:]
with (ROOT / "src/Prlx.Simulation/bright-stars.csv").open("w") as out:
    out.write("ra_deg,dec_deg,v,b_v,hd,pc,name\n")
    for ra, dec, mag, color, _, hd, _, pc, name in rows:
        if float(mag) <= 6:
            out.write(f"{ra},{dec},{mag},{color},{hd},{pc},{name}\n")
