# SPDX-License-Identifier: MIT
"""Freeze a single measured mass and radius solution from the NASA Exoplanet Archive."""

import json
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import urlopen

root = Path(__file__).resolve().parents[1]
source = root / "local-data/expedition/cnc.json"
source.parent.mkdir(parents=True, exist_ok=True)
query = (
    "select pl_name,pl_bmasse,pl_bmasseerr1,pl_bmasseerr2,pl_bmassprov,"
    "pl_rade,pl_radeerr1,pl_radeerr2,pl_orbper,pl_orbpererr1,pl_orbpererr2,"
    "pl_refname,rowupdate from ps where pl_name='55 Cnc e' and default_flag=1"
)
if not source.exists():
    url = "https://exoplanetarchive.ipac.caltech.edu/TAP/sync?"
    with urlopen(
        url + urlencode({"query": query, "format": "json"}), timeout=45
    ) as response:
        source.write_bytes(response.read())

(row,) = json.loads(source.read_text())
reference = "2018A&A...619A...1B"
if (
    row["pl_bmassprov"] != "Mass"
    or row["pl_name"] != "55 Cnc e"
    or reference not in row["pl_refname"]
    or row["rowupdate"] != "2021-02-05"
):
    raise ValueError("Check the archive release and solution before updating.")


def measurement(name):
    return [row[name + suffix] for suffix in ("", "err1", "err2")]


planet = {
    "source": "NASA Exoplanet Archive / ps",
    "solution": reference,
    "revision": row["rowupdate"],
    "name": row["pl_name"],
    "mass_type": row["pl_bmassprov"],
    "mass_earth": measurement("pl_bmasse"),
    "radius_earth": measurement("pl_rade"),
    "period_days": measurement("pl_orbper"),
}
(root / "src/Prlx.Simulation/55-cnc-e.json").write_text(
    json.dumps(planet, indent=2) + "\n"
)
