#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Reproduce the offline maps and the equatorial DEM strips. Only the strips ship."""

import hashlib
from pathlib import Path
from urllib.request import urlopen

root = Path(__file__).resolve().parents[1]
maps = root / "assets/planets"
cache = root / "local-data/planets"
cache.mkdir(parents=True, exist_ok=True)
for line in (maps / "sources.tsv").read_text().splitlines():
    name, expected, url = line.split("\t")
    target = maps / name
    raw = cache / url.rsplit("/", 1)[1]
    if not raw.exists():
        with urlopen(url, timeout=120) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != expected:
            raise ValueError(url)
        raw.write_bytes(data)
    data = raw.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError(raw)
    if name.endswith(".dem"):
        # T1's pinned TIFF has contiguous little-endian strips starting at byte 8.
        # MOLA is headerless big-endian. Keep native units and longitude origins.
        offset = 8 if name == "luna.dem" else 0
        row = 5760 * 2
        data = data[offset + 1392 * row : offset + 1488 * row]
    target.write_bytes(data)
    print(name, len(data))
