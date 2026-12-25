# SPDX-License-Identifier: MIT
"""Sample DE440s for the flight map. Run prepare_m3.py first to cache the kernels."""
import struct

import spiceypy as spice

from prepare_m3 import CORE, load

DAYS = 730
# SPK target, center, sample interval in hours. All times are TDB.
TABLES = [(10, 399, 12), (301, 399, 6), (4, 10, 24), (1, 10, 12),
          (2, 10, 24), (5, 10, 48), (6, 10, 48), (7, 10, 48),
          (8, 10, 48), (9, 10, 48)]


def main():
    epoch = load(True)
    with (CORE / "world.bin").open("wb") as stream:
        stream.write(struct.pack("<idi", len(TABLES), epoch, DAYS))
        for target, center, hours in TABLES:
            stream.write(struct.pack("<iii", target, center, hours))
            for hour in range(0, DAYS * 24 + 1, hours):
                state, _ = spice.spkez(target, epoch + 3600 * hour, "J2000", "NONE", center)
                stream.write(struct.pack("<6d", *(state * 1000)))


if __name__ == "__main__":
    main()
