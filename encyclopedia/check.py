# SPDX-License-Identifier: MIT
"""Check localized article keys, layout and outbound references."""

import json
import re
from pathlib import Path

root = Path(__file__).resolve().parent
entries = set()
edges = []
for path in sorted(root.glob("*/*/*.md")):
    text = path.read_text(encoding="utf-8")
    match = re.fullmatch(
        r"<!-- entry -->\n### ([^\n]+)\n\n```json\n(.*?)\n```\n\n"
        r"([^\n]+)\n\n(.+?)\n<!-- /entry -->\n",
        text,
        re.DOTALL,
    )
    if not match:
        raise ValueError(f"{path}: invalid article layout")
    data = json.loads(match[2])
    key = data["lang"], data["id"]
    if key in entries or path.relative_to(root).parts != (
        key[0],
        data["kind"],
        key[1].removeprefix("prlx.") + ".md",
    ):
        raise ValueError(f"{path}: duplicate or misplaced article")
    entries.add(key)
    for relation, targets in data["links"].items():
        for target in targets:
            edges.append((key, relation, (key[0], target)))

if not entries or len(edges) != len(set(edges)):
    raise ValueError("Empty catalog or duplicate link")
for source, relation, target in edges:
    if target not in entries:
        raise ValueError(f"{source} {relation} {target}: missing target")
print(f"{len(entries)} entries, {len(edges)} links")

english = {}
for line in (root / "en.tsv").read_text(encoding="utf-8").splitlines():
    slug, title, body = line.split("\t")
    if slug in english or not title.strip() or not body.strip():
        raise ValueError(f"Invalid English entry {slug}")
    english[slug] = title
if set(english) != {key.removeprefix("prlx.") for lang, key in entries if lang == "pl"}:
    raise ValueError("English and Polish entry keys differ")
print(f"{len(english)} English entries sharing the Polish link graph")
