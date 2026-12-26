# SPDX-License-Identifier: MIT
"""Extract a dated offline index from the JPL satellite tables and SBDB."""

import argparse
import gzip
import json
import re
from datetime import date
from hashlib import sha256
from html import unescape
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "local-data/expedition"
FIELDS = "spkid,pdes,name,class,diameter,diameter_sigma,epoch,a,e,i,om,w,ma,n"
API = "https://ssd-api.jpl.nasa.gov/"
TABLES = {
    "discovery.html": "https://ssd.jpl.nasa.gov/sats/discovery.html",
    "phys.html": "https://ssd.jpl.nasa.gov/sats/phys_par/",
    "elements.html": "https://ssd.jpl.nasa.gov/sats/elem/",
    "binary.json": API + "sb_sat.api?fullname=1&class=1&orb=1&confirmed=all",
    "expanded.json": API
    + "sbdb_query.api?"
    + urlencode(
        {
            "fields": FIELDS,
            "sb-cdata": '{"OR":["diameter|GE|100","H|LT|9.5","M1|LE|3"]}',
            "full-prec": "true",
        }
    ),
    "comets.json": API
    + "sbdb_query.api?"
    + urlencode({"fields": FIELDS, "sb-kind": "c", "full-prec": "true"}),
}


def rows(text):
    for row in re.findall(r"<tr\b[^>]*>(.*?)</tr>", text, re.DOTALL):
        yield [
            " ".join(unescape(re.sub(r"<[^>]*>", "", v)).split())
            for v in re.findall(r"<td\b[^>]*>(.*?)</td>", row, re.DOTALL)
        ]


def satellite_key(group, name):
    # JPL uses both "S2017_J_2" and "S/2017 J2". Match the two spelling
    # differences by IAU number XIX (519) and LVIII (558) in this release.
    aliases = {"Magaclite": "Megaclite", "Philophrosyn": "Philophrosyne"}
    return group, re.sub(r"[ /_]", "", aliases.get(name, name)).lower()


def collect(source):
    physical = {
        row[2]: (row[3].split()[0], row[4].split()[0])
        for row in rows(source["phys.html"])
        if len(row) == 6
    }
    elements = {}
    for row in rows(source["elements.html"]):
        if len(row) != 20:
            continue
        key = satellite_key(row[1], row[2])
        if key in elements:
            if row[3] != elements[key][3]:
                raise ValueError(f"Ambiguous moon {key}")
            if row[6] <= elements[key][6]:
                continue
        elements[key] = row
    group = None
    moons = 0
    for r in rows(source["discovery.html"]):
        if len(r) == 1 and r[0].startswith("Satellites of"):
            group = r[0].split(":")[0].split()[-1]
        if len(r) != 6 or not group:
            continue
        name = r[1] or r[2]
        elem = elements.get(satellite_key(group, name)) or elements.get(
            satellite_key(group, r[2])
        )
        extra = [None] * 11
        if elem:
            day, fraction = elem[6].split(".")
            epoch = (date.fromisoformat(day) - date(2027, 1, 1)).days + float(
                "0." + fraction
            )
            extra = [
                *physical.get(elem[3], (None, None)),
                elem[5],
                epoch,
                *elem[8:13],
                *elem[16:18],
            ]
        moons += 1
        yield [
            "sat",
            group.lower() + "-" + (r[0] or name),
            name,
            group,
            r[2],
            r[3],
            elem[7] if elem else None,
            elem[13] if elem else None,
            *extra,
        ]
    if moons != int(
        re.search(r"total of (\d+) planetary satellites", source["discovery.html"])[1]
    ):
        raise ValueError("Incomplete planetary satellite table")
    ordinal = {}
    for item in json.loads(source["binary.json"])["data"]:
        s = item["sat"]
        if s["confirmed"] != "Y":
            continue
        o = item.get("orbit", {})
        key = s["pdes"]
        ordinal[key] = ordinal.get(key, 0) + 1
        label = s["sat_fullname"] or f"{key} · #{ordinal[key]}"
        yield [
            "binary",
            label,
            s["iau_name"] or label,
            s["fullname"].strip(),
            s["sat_fullname"],
            s["prov_year"],
            o.get("a"),
            o.get("per"),
        ]
    for name, kind in [("expanded.json", "minor"), ("comets.json", "comet")]:
        result = json.loads(source[name])
        if result["fields"] != FIELDS.split(",") or len(result["data"]) != int(
            result["count"]
        ):
            raise ValueError("Incomplete SBDB query")
        for r in result["data"]:
            yield [kind, r[0], r[2] or r[1], r[3], r[1], *r[4:]]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--offline", action="store_true")
    args = parser.parse_args()
    CACHE.mkdir(parents=True, exist_ok=True)
    source = {}
    for name, url in TABLES.items():
        path = CACHE / name
        if not path.exists() and not args.offline:
            with urlopen(url, timeout=90) as response:
                path.write_bytes(response.read())
        source[name] = path.read_text()
        print(name, sha256(path.read_bytes()).hexdigest())
    records = []
    seen = set()
    for row in collect(source):
        key = tuple(row[:2])
        if key in seen:
            raise ValueError(key)
        seen.add(key)
        if any("\t" in str(v) or "\n" in str(v) for v in row):
            raise ValueError(key)
        records.append("\t".join("" if v is None else str(v) for v in row))
    (ROOT / "src/Prlx.Simulation/catalog.tsv.gz").write_bytes(
        gzip.compress(("\n".join(records) + "\n").encode(), mtime=0)
    )
    print(len(records), "records")


if __name__ == "__main__":
    main()
