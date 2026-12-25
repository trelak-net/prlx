# SPDX-License-Identifier: MIT
"""Extract a four-day SPICE table and compare geometric vectors with Horizons."""

import argparse
import hashlib
import json
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import urlopen

import numpy as np
import spiceypy as spice
from scipy.interpolate import CubicHermiteSpline

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "local-data/m3"
CORE = ROOT / "src/Prlx.Simulation"
KERNELS = {
    "spk/planets/de440s.bsp": "c1c7feeab882263fc493a9d5a5b2ddd71b54826cdf65d8d17a76126b260a49f2",
    "pck/gm_de440.tpc": "924ddf4fb9ead9fe8a1aa55780bcabde40b09d00065d58226e24b68d8092f140",
    "pck/pck00011.tpc": "3dff7b1dbeceaa01f25467767d3fa25816051c85d162d1edf04acb310ee28bb1",
    "lsk/naif0012.tls": "678e32bdb5a744117a467cd9601cd6b373f0e9bc9bbde1371d5eee39600a039b",
}
EPOCH = "2027 JAN 01 00:00:00 TDB"
STEP = 1800
TIMES = np.arange(0, 4 * 86400 + 1, STEP)


def cached(name, url, offline, digest=None):
    path = CACHE / name
    if not path.exists():
        if offline:
            raise FileNotFoundError(path)
        with urlopen(url, timeout=90) as response:
            data = response.read()
        if digest and hashlib.sha256(data).hexdigest() != digest:
            raise ValueError(f"Bad download for {name}")
        path.write_bytes(data)
    if digest and hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f"Checksum mismatch for {name}")
    return path


def load(offline):
    CACHE.mkdir(parents=True, exist_ok=True)
    for kernel, digest in KERNELS.items():
        url = "https://naif.jpl.nasa.gov/pub/naif/generic_kernels/" + kernel
        spice.furnsh(str(cached(Path(kernel).name, url, offline, digest)))
    return spice.str2et(EPOCH)


def horizons(target, offline):
    params = {
        "COMMAND": target,
        "CENTER": "500@399",
        "MAKE_EPHEM": "YES",
        "EPHEM_TYPE": "VECTORS",
        "REF_PLANE": "FRAME",
        "REF_SYSTEM": "ICRF",
        "VEC_CORR": "NONE",
        "VEC_TABLE": "2",
        "TIME_TYPE": "TDB",
        "OUT_UNITS": "KM-S",
        "CSV_FORMAT": "YES",
        "START_TIME": "2027-01-01",
        "STOP_TIME": "2027-01-05",
        "STEP_SIZE": "1d",
    }
    url = "https://ssd.jpl.nasa.gov/api/horizons.api?format=text&" + urlencode(
        {key: f"'{val}'" for key, val in params.items()}
    )
    text = cached(f"horizons-{target}.txt", url, offline).read_text()
    for field in ("ICRF", "GEOMETRIC", "KM-S", "TDB", f"({target})", "Earth (399)"):
        if field not in text:
            raise ValueError(f"Unexpected Horizons response, missing {field}")
    print(
        next(line for line in text.splitlines() if line.startswith("Target body name"))
    )
    rows = text.split("$$SOE")[1].split("$$EOE")[0].strip().splitlines()
    values = np.array([[float(x) for x in line.split(",")[2:8]] for line in rows])
    if [float(row.split(",")[0]) for row in rows] != [2461406.5 + i for i in range(5)]:
        raise ValueError("Unexpected Horizons epochs")
    return values * 1000


def state(target, times):
    return spice.spkezr(str(target), times, "J2000", "NONE", "399")[0] * 1000


def report(label, diff):
    for quantity, group in (("m", diff[:, :3]), ("m/s", diff[:, 3:])):
        print(
            label,
            quantity,
            "max abs XYZ",
            np.max(np.abs(group), axis=0),
            "max norm",
            np.max(np.linalg.norm(group, axis=1)),
        )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    epoch = load(args.offline)
    print(spice.tkvrsn("TOOLKIT"), spice.et2utc(epoch, "ISOC", 6))
    arrays = []
    check = {}
    for target in ("301", "10"):
        nodes = state(target, epoch + TIMES)
        arrays.append(nodes)
        report("Horizons", nodes[::48] - horizons(target, args.offline))
        poly = CubicHermiteSpline(TIMES, nodes[:, :3], nodes[:, 3:])
        interior = np.arange(450, TIMES[-1], 450)
        actual = state(target, epoch + interior)
        report("Interpolation", np.hstack([poly(interior), poly(interior, 1)]) - actual)
        check[target] = state(target, epoch + np.arange(5) * 81000 + 450).tolist()
    # Scalar last in prlx. These rotations map inertial directions to body axes.
    for frame in ("IAU_EARTH", "IAU_MOON"):
        arrays.append(
            np.array(
                [
                    np.roll(spice.m2q(spice.pxform("J2000", frame, t)), -1)
                    for t in epoch + TIMES
                ]
            )
        )
    gm = [
        float(spice.bodvrd(body, "GM", 1)[1][0] * 1e9) for body in ("399", "301", "10")
    ]
    radius = [
        float(spice.bodvrd(body, "RADII", 3)[1][0] * 1000) for body in ("399", "301")
    ]
    header = {
        "source": "NASA/JPL NAIF DE440s",
        "epoch": EPOCH,
        "et_s": epoch,
        "frame": "J2000",
        "center": 399,
        "step_s": STEP,
        "gm_m3_s2": gm,
        "radius_m": radius,
    }
    rows = ",\n".join("    " + json.dumps(row) for row in np.hstack(arrays).tolist())
    output = (
        json.dumps(header, indent=2)[:-2] + ',\n  "samples": [\n' + rows + "\n  ]\n}\n"
    )
    (CORE / "m3-sky.json").write_text(output)
    (ROOT / "reference/m3-sky-check.json").write_text(
        json.dumps(check, indent=2) + "\n"
    )


if __name__ == "__main__":
    main()
