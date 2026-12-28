#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Average the pinned LOLA and MOLA grids into 0.5 degree cells in metres."""
import hashlib
from pathlib import Path
import struct

root = Path(__file__).resolve().parents[1]
planets = root / "assets/planets"
for line in (planets / "sources.tsv").read_text().splitlines():
    name, expected, url = line.split("\t")
    if not name.endswith(".dem"):
        continue
    moon = name == "luna.dem"
    source = root / "local-data/planets" / url.rsplit("/", 1)[1]
    if moon and not source.exists():
        source = root / "local-data/atlas/globe.tif"
    data = source.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError(source)
    row = struct.Struct("<5760H" if moon else ">5760h")
    with (planets / ("global-" + name)).open("wb") as target:
        for i in range(0, 2880, 8):
            group = [row.unpack_from(data, (8 if moon else 0) + j * row.size) for j in range(i, i + 8)]
            means = [sum(sum(values[x:x + 8]) for values in group) / 64 for x in range(0, 5760, 8)]
            metres = [round(v / 2 - 10000) for v in means] if moon else [round(v) for v in means]
            # West edge at 180 W on both bodies.
            if not moon:
                metres = metres[360:] + metres[:360]
            target.write(struct.pack("<720h", *metres))
