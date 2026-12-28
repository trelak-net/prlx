#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
set -euo pipefail

root=$(realpath "$(dirname "$0")/..")
game=$root/src/Prlx.Game
local_editor=$root/local-data/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64
if [[ -z ${GODOT:-} && -x "$local_editor" ]]; then
    GODOT=$local_editor
fi
editor=$(command -v "${GODOT:-godot}") || {
    echo "Set GODOT to the Godot 4.8 .NET executable." >&2
    exit 1
}
# Keep the 120 Hz contact solver fast enough for accelerated free flight.
dotnet build "$game/Prlx.Game.csproj" -p:Optimize=true
# Refresh existing checkouts when a flight asset has not been imported yet.
if [[ ! -e "$game/.godot/uid_cache.bin" ]] ||
    ! compgen -G "$game/.godot/imported/kepler.glb-*.scn" >/dev/null ||
    ! compgen -G "$game/.godot/imported/Hestia.glb-*.scn" >/dev/null ||
    ! compgen -G "$game/.godot/imported/service.png-*.ctex" >/dev/null ||
    ! compgen -G "$game/.godot/imported/panels_normal.png-*.ctex" >/dev/null; then
    "$editor" --headless --path "$game" --import
fi
# Keep the original desktop renderer for the standalone engineering scenes.
if [[ " $* " == *" res://"* && " $* " != *" res://Session.tscn "* && " $* " != *" --rendering-method "* ]]; then
    set -- --rendering-method forward_plus "$@"
fi
# XWayland accepts explicit positions. Only opt in for graphical test runs.
if [[ -n ${PRLX_CHECK_DATA:-} && -n ${DISPLAY:-} && " $* " != *" --headless "* &&
      " $* " != *" --screen "* && " $* " != *" --position "* && " $* " != *" --display-driver "* ]]; then
    resolution=1280x720
    if [[ " $* " =~ [[:space:]]--resolution[[:space:]]([0-9]+x[0-9]+)[[:space:]] ]]; then
        resolution=${BASH_REMATCH[1]}
    fi
    position=$(python3 "$root/tools/test_window.py" "$resolution" || true)
    if [[ -n $position ]]; then
        set -- --display-driver x11 --position "$position" "$@"
    fi
fi
exec "$editor" --path "$game" "$@"
