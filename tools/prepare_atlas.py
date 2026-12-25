#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Build the T1 data pack from fixed, verified slices of the lunar products."""

import argparse
import hashlib
import json
import math
import shutil
import struct
import sys
import urllib.request
from array import array
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "local-data" / "atlas"
NAC = (
    "https://pds.mcp.nasa.gov/data/store/img/lunar_reconnaissance_orbiter/pds4/"
    "lroc/lro-l-lroc-5-rdr/LROLRC_2001/DATA/SDP/NAC_DTM/ATLAS/NAC_DTM_ATLAS"
)
SLDEM = "https://imbrium.mit.edu/DATA/SLDEM2015/TILES/FLOAT_IMG/SLDEM2015_256_0N_60N_000_120_FLOAT"
SVS = "https://assets.science.nasa.gov/content/dam/science/cds/svs/a000000/a004700/a004720/"
# Each entry identifies the URL, SHA-256, first byte and byte count of the input.
INPUTS = {
    "atlas.lbl": (
        NAC + ".LBL",
        "7198ed6ae702e840860829b44f75a8c19cc4c9562b1e6b812420dde4fd8422ac",
        0,
        3540,
    ),
    "header.tif": (
        NAC + ".TIF",
        "e742e15e1c7e15a45a658226b80de302162135c55b73b46c572f73b3181dda02",
        0,
        236079,
    ),
    "nac.rows": (
        NAC + ".TIF",
        "9c6846a669508708dc604d30a8865484a4516249d46d07c22d497c98748dea85",
        236079 + 19456 * 42428,
        2049 * 42428,
    ),
    "region.lbl": (
        SLDEM + ".LBL",
        "84596a815c97bd59a4f0e44482d856b1088205fbaa551d4c17900e41944806f0",
        0,
        0,
    ),
    "region.rows": (
        SLDEM + ".IMG",
        "23ac4a68c769dfd177676b6af73274b76b389ac6c4769e4f196e30f2664e6151",
        2708 * 122880,
        1537 * 122880,
    ),
    "globe.tif": (
        SVS + "ldem_16_uint.tif",
        "45a2b32d56e81ed30db07fead8abc842b249b6511219d9ca2c53f81bc2dc5d62",
        0,
        0,
    ),
    "moon.jpg": (
        SVS + "lroc_color_poles_1k.jpg",
        "b246064f217f8d479df78c49c7c8595a8f5fbda008a72fd539978d2e121e0109",
        0,
        0,
    ),
}


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    return checksum.hexdigest()


def acquire(name, offline):
    url, expected, start, count = INPUTS[name]
    path = ROOT / name
    if path.exists() and digest(path) == expected:
        return
    if offline:
        raise ValueError(f"Missing or invalid cached input: {path}")
    request = urllib.request.Request(url)
    segment = name.endswith((".rows", ".tif")) and count > 0
    if segment:
        request.add_header("Range", f"bytes={start}-{start + count - 1}")
    print(f"Downloading {name}", flush=True)
    part = path.with_suffix(path.suffix + ".part")
    with urllib.request.urlopen(request, timeout=90) as response:
        if segment and (response.status != 206 or int(response.headers["Content-Length"]) != count):
            raise ValueError(f"Invalid byte range for {name}")
        with part.open("wb") as target:
            shutil.copyfileobj(response, target, 1024 * 1024)
    if digest(part) != expected:
        raise ValueError(f"Unexpected data for {name}. Check the product version.")
    part.replace(path)


def crop(name, stride, column, rows, scale):
    # The source hashes pin the strip layout, byte order, projection and units.
    pixels = array("f")
    with (ROOT / name).open("rb") as stream:
        for y in range(rows):
            stream.seek(4 * (y * stride + column))
            line = array("f")
            line.fromfile(stream, 2049)
            if not all(-12000 < v * scale < 12000 for v in line):
                raise ValueError(f"NoData or invalid elevation in {name}, crop row {y}")
            pixels.extend(line if scale == 1 else (v * scale for v in line))
    return pixels


def build(offline):
    if sys.byteorder != "little":
        raise ValueError("The T1 importer requires a little-endian host")
    ROOT.mkdir(parents=True, exist_ok=True)
    for name in INPUTS:
        acquire(name, offline)

    # NAC v1.9 has one uncompressed float32 strip per row. The tie point is
    # the northwest pixel corner. The first sample center is one metre in.
    header = (ROOT / "header.tif").read_bytes()
    sx, sy, _, _, _, _, west, north, _ = struct.unpack_from("<9d", header, 235652)
    center_x = west + (2496 + 0.5) * sx
    center_y = north - (20480 + 0.5) * sy
    radius = 1737400
    lat = math.degrees(center_y / radius)
    lon = 180 + math.degrees(center_x / (radius * math.cos(math.radians(47))))
    local = crop("nac.rows", 10607, 1472, 2049, 1)
    region = crop("region.rows", 30720, 10328, 1537, 1000)
    # Store overlapping 257 x 257 tiles in row-major order. Each tile owns
    # its east and south border as well as its north and west border.
    with (ROOT / "local.f32").open("wb") as target:
        for ty in range(8):
            for tx in range(8):
                for row in range(257):
                    begin = (ty * 256 + row) * 2049 + tx * 256
                    local[begin : begin + 257].tofile(target)
    with (ROOT / "region.f32").open("wb") as target:
        region.tofile(target)
    # The pinned 16 ppd TIFF stores contiguous little-endian strips at byte 8.
    with (ROOT / "globe.tif").open("rb") as source:
        source.seek(8)
        (ROOT / "globe.u16").write_bytes(source.read(5760 * 2880 * 2))

    checks = []
    with (ROOT / "nac.rows").open("rb") as source, (ROOT / "local.f32").open("rb") as tiles:
        for x, y in [(0, 0), (103, 784), (1024, 1024), (1580, 1832), (2048, 2048)]:
            source.seek(4 * (10607 * y + x + 1472))
            raw = struct.unpack("<f", source.read(4))[0]
            tx, ty = min(x // 256, 7), min(y // 256, 7)
            tiles.seek(4 * ((ty * 8 + tx) * 257**2 + (y - ty * 256) * 257 + x - tx * 256))
            actual = struct.unpack("<f", tiles.read(4))[0]
            if raw != actual:
                raise ValueError(f"Elevation changed at {x}, {y}")
            checks.append({"column": x + 1472, "row": y + 19456, "height_m": raw, "error_m": actual - raw})
    manifest = {
        "version": 1,
        "radius_m": radius,
        "latitude_deg": lat,
        "longitude_deg": lon,
        "local": {
            "source": "NAC_DTM_ATLAS v1.9",
            "step_m": sx,
            "standard_parallel_deg": 47,
            "tiles": 8,
            "tile_samples": 257,
            "min_m": min(local),
            "max_m": max(local),
        },
        "region": {"source": "SLDEM2015 V2.0", "ppd": 256, "col": 10328, "row": 2708, "size": [2049, 1537]},
        "globe": {"source": "SVS 4720", "ppd": 16, "scale_m": 0.5, "offset_m": -10000},
        "inputs": INPUTS,
        "source_checks": checks,
        "files": {
            name: digest(ROOT / name) for name in ("local.f32", "region.f32", "globe.u16", "moon.jpg")
        },
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"Atlas at {lat:.8f} N, {lon:.8f} E. {min(local):.3f} to {max(local):.3f} m.")
    print(f"{len(checks)} source samples match exactly. Wrote {ROOT / 'manifest.json'}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--offline", action="store_true", help="use only previously downloaded inputs")
    try:
        build(parser.parse_args().offline)
    except (OSError, ValueError) as error:
        sys.exit(f"Atlas import failed: {error}")
