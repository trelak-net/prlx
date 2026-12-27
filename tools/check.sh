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
    check_scene() {
        local name=$1 expected=$2
        shift 2
        local log=artifacts/$name-headless.log
        (cd /tmp && "$launcher" --headless --quit-after 10 "$@") 2>&1 | tee "$log"
        grep -Fq "$expected" "$log"
        if grep -Eq 'ERROR:|Unhandled exception' "$log"; then
            exit 1
        fi
    }
    check_scene client "Loaded Earth flight menu."
    (
        export XDG_DATA_HOME
        XDG_DATA_HOME=$(mktemp -d "$PWD/artifacts/controls-check.XXXXXXXX")
        export PRLX_CHECK_DATA="$XDG_DATA_HOME"
        log=artifacts/controls-headless.log
        timeout 100 "$launcher" --headless res://ControlsCheck.tscn > "$log" 2>&1 || { cat "$log"; exit 1; }
        grep -F "Verified session controls." "$log"
        if grep -Eq 'ERROR:|Unhandled exception' "$log"; then cat "$log"; exit 1; fi
    )
    check_scene exteriors "Verified fleet finishes, lights and berth signals." --script "$PWD/tools/check_exteriors.gd"
    check_scene typography "Verified interface fonts and telemetry." res://TypographyCheck.tscn
    check_scene approach "Loaded M1-LEO-01 at 120 Hz." res://Main.tscn
    check_scene navigation "Loaded M2-LEO-01 at 120 Hz." res://Navigation.tscn
    check_scene transfer "Loaded M3-LUNA-01 at 120 Hz." res://Transfer.tscn
    check_scene expedition "Loaded expeditions." res://Expedition.tscn
    if [[ $1 == --atlas ]]; then
        check_scene atlas "Loaded T1 Atlas terrain." res://Atlas.tscn
    fi
fi
