# FIX-026 · Hull flicker

On build `f3c2cd7`, bright spots appear and disappear across the hull when the simulation runs. The largest measured effect comes from the **depth prepass with normal-mapped materials** in the OpenGL Compatibility renderer. Disabling the prepass in an isolated copy preserved the paint, normal maps, lights, shadows and animation. The game configuration in the repository still uses the engine default.

## Three consecutive frames

The columns show frames 5, 6 and 7 after resuming in camera 4 at Atlas D01. The top row uses the current settings. The bottom row uses the same scene with the prepass disabled. Each image shows a 128 × 80 pixel area of Manta at (535, 348), enlarged four times with nearest-neighbor sampling.

![Three consecutive frames of the Manta hull. White speckles on the blue and gray panels disappear in the middle frame. The lower row stays stable.](manta-flicker.png)

At pixel (638, 392) the RGB values changed from (233, 233, 233) to (0, 18, 64) and back to (233, 233, 233). All three samples in the lower row were (0, 18, 64).

## Measurements

Godot 4.8 .NET, OpenGL Compatibility, Intel Iris Xe, Mesa 26.3.2, 1280 × 720, 2× MSAA. The session used a fixed simulation increment of 1/60 s per rendered frame. The pilot remained docked with camera 4 fixed relative to the ship. Each test captured six paused frames and 60 running frames. The camera-relative position of Kepler varied by at most 0.024 mm at a distance of 67.12 m.

The [probe](../tools/measure_hull.gd) reads the framebuffer. After capture, it draws the ship in a solid identification color and excludes three pixels along the silhouette. For each adjacent frame pair, it counts interior pixels with an absolute difference of at least 20 on any 8-bit RGB channel. Each mean covers [59 consecutive frame pairs](hull-flicker.csv). The CSV columns use `on` and `off` for the prepass setting. All five paused pairs gave zero for each ship in both configurations.

| Ship | Interior pixels | Default mean | Prepass off mean | Reduction | Peak count, default / off |
| --- | ---: | ---: | ---: | ---: | ---: |
| Kepler | 36,197 | 117.02 | 3.66 | 96.9% | 269 / 10 |
| Polaris | 56,124 | 91.54 | 0.68 | 99.3% | 288 / 4 |
| Manta | 35,958 | 298.39 | 0.66 | 99.8% | 671 / 3 |
| Gemini | 63,436 | 325.25 | 2.32 | 99.3% | 1,035 / 7 |

These counts measure visible changes. They include small changes on interior edges and lights. At a stricter threshold of 80, only one pixel location each on Kepler and Gemini still crossed the threshold with the prepass off. Polaris and Manta had none.

A second run used Mesa llvmpipe software rendering on the same host. Manta gave 17.95 changes per pair with either setting. All 59 pair counts were identical across the two software runs. The large prepass effect therefore depends on the rendering path. A second hardware GPU remains untested.

### Other views

- **Departure.** A Kepler save at 45 s, about 266 m from the origin port, gave 146.85 changed pixels per pair with the prepass and 6.71 without it.
- **Hangar.** Two synchronized 600-frame runs covered a full ten-second mechanism cycle on Kepler. Of 598 interior frames, 314 contained at least one isolated white flash unique to the default run.
- **Atlas.** The same check on 90 frames of the station in camera 3 found flashes in all 88 interior frames in the station region. The reverse comparison found none in either moving view.

For the moving views, a flash had all three channels above 220 for one frame and below 160 in both adjacent frames. The matching pixel in the other run had all channels below 160 and changed by less than 10 from its neighbors. This comparison excludes most motion of the hangar model, station wheel and lights. The recorded camera and ship transforms matched between the two runs.

### Isolation tests

The depth prepass writes depth before the material pass writes color. The result is consistent with small differences in depth between those passes on the affected material path. The captures isolate the setting. They do not identify a specific shader instruction or driver defect.

| Kepler test at Atlas D01 | Changed pixels per pair |
| --- | ---: |
| Current configuration | 117.02 |
| Sun shadows disabled | 117.54 |
| Local lights excluded | 116.61 |
| Anisotropic texture filtering | 117.19 |
| Flat replacement normal map | 117.02 |
| Normal strength set to zero | 117.02 |
| Normal mapping disabled on the hull material | 3.66 |
| Depth prepass disabled, original materials | 3.66 |

Changing the camera near plane from 0.06 m to 8 m increased the mean to 2,162.53. With the prepass disabled the same 8 m test gave 1.97. The near plane affects the result. Moving it out also risks clipping nearby docking equipment. Keep the existing camera geometry for the first correction.

## Reproduce the comparison

Build and import the game with `tools/play.sh` first. Exit the game. Run this from the repository root in a graphical session. The script needs a fresh data directory for each run. The temporary copy isolates the override from saved games and project settings.

```bash
(
    set -eu
    engine="${GODOT:-$PWD/local-data/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64}"
    work="$(mktemp -d)"
    cp -a src/Prlx.Game "$work/game"
    printf '[rendering]\ndriver/depth_prepass/enable=false\n' > "$work/game/override.cfg"
    for project in src/Prlx.Game "$work/game"; do
        for ship in kepler polaris manta gemini; do
            export XDG_DATA_HOME="$(mktemp -d "$work/profile-XXXXXX")"
            export PRLX_BENCH_DATA="$XDG_DATA_HOME"
            "$engine" --path "$project" --audio-driver Dummy --fixed-fps 60 \
                --resolution 1280x720 --script "$PWD/tools/measure_hull.gd" -- "$ship"
        done
    done
    printf 'Temporary data in %s\n' "$work"
)
```

Check the reported renderer, prepass state, silhouette size and pair counts. Readback affects frame time. Use the separate [flight benchmark](../tasks/M17.md#flight-benchmark) for performance. On Intel Iris Xe at 1280 × 800, the original run completed Atlas D01 to Zenith D01 with a minimum of 56 frames in one second. The isolated run with the prepass disabled completed the flight with a minimum of 58. Both runs passed the 30 FPS target. A single pair of runs cannot establish a speed gain.

## Proposed correction

Test `rendering/driver/depth_prepass/enable=false` for the desktop Compatibility renderer. Check close docking, station occlusion, the hangar, the telescope and the standalone engineering scenes before making the change permanent. Retain the normal maps. Check residual edge changes separately and repeat on a second hardware GPU.
