#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ ${1:-} == --atlas ]]; then
    python3 tools/prepare_atlas.py --offline
    export PRLX_ATLAS_DATA="$PWD/local-data/atlas"
fi

dotnet build Prlx.slnx
dotnet test Prlx.slnx --no-build
dotnet run --no-build --project examples/Coast
dotnet run --no-build --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json
python3 tools/verify.py --trace artifacts/m1.actual.json

if [[ ${1:-} == --game || ${1:-} == --atlas ]]; then
    # Godot can report script errors with exit status zero.
    launcher=$PWD/tools/play.sh
    (cd /tmp && "$launcher" --headless --quit-after 10) 2>&1 | tee artifacts/client-headless.log
    grep -Fq "Loaded M1-LEO-01 at 120 Hz." artifacts/client-headless.log
    if grep -Eq 'ERROR:|Unhandled exception' artifacts/client-headless.log; then
        exit 1
    fi
    if [[ $1 == --atlas ]]; then
        (cd /tmp && "$launcher" --headless --quit-after 10 res://Atlas.tscn) 2>&1 | tee artifacts/atlas-headless.log
        grep -Fq "Loaded T1 Atlas terrain." artifacts/atlas-headless.log
        if grep -Eq 'ERROR:|Unhandled exception' artifacts/atlas-headless.log; then
            exit 1
        fi
    fi
fi
