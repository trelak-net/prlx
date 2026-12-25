#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build Prlx.slnx
dotnet test Prlx.slnx --no-build
dotnet run --no-build --project examples/Coast
dotnet run --no-build --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json
python3 tools/verify.py --trace artifacts/m1.actual.json

if [[ ${1:-} == --game ]]; then
    editor=$(command -v "${GODOT:-godot}") || {
        echo "Set GODOT to the Godot 4.8 .NET executable." >&2
        exit 1
    }
    editor=$(realpath "$editor")
    game=$PWD/src/Prlx.Game
    dotnet build "$game/Prlx.Game.csproj"
    "$editor" --headless --path "$game" --import
    # Godot can report script errors with exit status zero.
    (cd /tmp && "$editor" --headless --path "$game" --quit-after 10) 2>&1 | tee artifacts/client-headless.log
    grep -Fq "Loaded M1-LEO-01 at 120 Hz." artifacts/client-headless.log
    if grep -Eq 'ERROR:|Unhandled exception' artifacts/client-headless.log; then
        exit 1
    fi
fi
