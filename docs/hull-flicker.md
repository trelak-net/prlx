# FIX-026 · Hull flicker

The [game](../src/Prlx.Game/project.godot) sets `rendering/driver/depth_prepass/enable=false` for the whole project. This removes the separate depth pass that caused white flashes on normal-mapped exteriors in OpenGL Compatibility on Intel Iris Xe. Depth testing remains active. The paint, normal maps, lights, shadows, camera geometry, 2× MSAA and animations stay the same.

## Three consecutive frames

The columns show frames 5, 6 and 7 after resuming in camera 4 at Atlas D01. The top row shows build `f3c2cd7` with the prepass enabled. The bottom row shows the same scene with the prepass disabled, as in the corrected game. Each image shows a 128 × 80 pixel area of Manta at (535, 348), enlarged four times with nearest-neighbor sampling.

![Three consecutive frames of the Manta hull. White speckles on the blue and gray panels disappear in the middle frame. The lower row stays stable.](manta-flicker.png)

At pixel (638, 392) the RGB values changed from (233, 233, 233) to (0, 18, 64) and back to (233, 233, 233). All three samples in the lower row were (0, 18, 64).

## Measurements

Godot 4.8 .NET, OpenGL Compatibility, Intel Iris Xe, Mesa 26.3.2, 1280 × 720, 2× MSAA. The session used a fixed simulation increment of 1/60 s per rendered frame. The pilot remained docked with camera 4 fixed relative to the ship. Each test captured six paused frames and 60 running frames. The camera-relative position of Kepler varied by at most 0.024 mm at a distance of 67.12 m.

The [probe](../tools/measure_hull.gd) reads the framebuffer. After capture, it draws the ship in a solid identification color and excludes three pixels along the silhouette. For each adjacent frame pair, it counts interior pixels with an absolute difference of at least 20 on any 8-bit RGB channel. Each mean covers [59 consecutive frame pairs](hull-flicker.csv). The CSV columns use `on` and `off` for the prepass setting. All five paused pairs gave zero for each ship in both configurations.

| Ship | Interior pixels | Prepass on mean | Prepass off mean | Reduction | Peak count, on / off |
| --- | ---: | ---: | ---: | ---: | ---: |
| Kepler | 36,197 | 117.02 | 3.66 | 96.9% | 269 / 10 |
| Polaris | 56,124 | 91.54 | 0.68 | 99.3% | 288 / 4 |
| Manta | 35,958 | 298.39 | 0.66 | 99.8% | 671 / 3 |
| Gemini | 63,436 | 325.25 | 2.32 | 99.3% | 1,035 / 7 |

After the change, all 236 running pair counts in the game matched the `off` columns exactly. These counts measure visible changes. They include small changes on interior edges and lights. At a stricter threshold of 80, two pixel locations still changed during the docked runs. One was at the edge of a red light on Kepler (695, 413). The other was on a bright edge on Gemini (691, 357). Polaris and Manta had none.

### Other renderers

The same probe ran on a GeForce RTX 4060 Laptop GPU with driver 620.85.02 and OpenGL Compatibility. The prepass settings gave identical **counts of changed pixels** for each of the 236 running pairs. The counts measure color changes between frames. They give no information about render time or whether the same pixels changed. All paused pairs gave zero.

| Ship | Mean with either setting | Peak with either setting |
| --- | ---: | ---: |
| Kepler | 45.39 | 81 |
| Polaris | 5.34 | 12 |
| Manta | 11.47 | 20 |
| Gemini | 6.08 | 14 |

With Mesa llvmpipe software rendering, Manta gave 17.95 changes per pair with either setting. All 59 pair counts matched. The large prepass effect occurred on the Intel rendering path.

### Other views

- **Departure.** A Kepler save at 45 s, about 266 m from the origin port, gave 146.85 changed pixels per pair with the prepass and 6.71 without it.
- **Hangar.** Two synchronized 600-frame runs covered a full ten-second mechanism cycle on Kepler. With the prepass enabled, 314 of 598 interior frames contained isolated white flashes (2,062 pixel events). With it disabled, the reverse check found zero.
- **Atlas.** The same check on 90 frames in camera 3 found flashes on the station in all 88 interior frames with the prepass enabled (5,953 pixel events). The reverse check found zero.

For the moving views, a flash had all three channels above 220 for one frame and below 160 in both adjacent frames. The matching pixel in the other run had all channels below 160 and changed by less than 10 from its neighbors. This comparison excludes most motion of the hangar model, station wheel and lights. The recorded camera and ship transforms matched between the two runs.

### Isolation tests

The depth prepass writes depth before the material pass writes color. The result is consistent with small differences in depth between those passes on the affected material path. The captures isolate the setting. They do not identify a specific shader instruction or driver defect.

| Kepler test at Atlas D01 | Changed pixels per pair |
| --- | ---: |
| Original configuration with the prepass enabled | 117.02 |
| Sun shadows disabled | 117.54 |
| Local lights excluded | 116.61 |
| Anisotropic texture filtering | 117.19 |
| Flat replacement normal map | 117.02 |
| Normal strength set to zero | 117.02 |
| Normal mapping disabled on the hull material | 3.66 |
| Depth prepass disabled, original materials | 3.66 |

Changing the camera near plane from 0.06 m to 8 m increased the mean to 2,162.53. With the prepass disabled the same 8 m test gave 1.97. The near plane affects the result. Moving it out also risks clipping nearby docking equipment. The game keeps the near plane at 0.06 m in this view.

## Reproduce the comparison

Build and import the game with `tools/play.sh` first. Exit the game. Run this from the repository root in a graphical session. The script needs a fresh data directory for each run. The first four runs use the game settings. The temporary copy restores the original prepass for the last four runs.

```bash
(
    set -eu
    engine="${GODOT:-$PWD/local-data/Godot_v4.8-stable_mono_linux_x86_64/Godot_v4.8-stable_mono_linux.x86_64}"
    work="$(mktemp -d)"
    cp -a src/Prlx.Game "$work/game"
    printf '[rendering]\ndriver/depth_prepass/enable=true\n' > "$work/game/override.cfg"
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

Check the reported GPU, prepass state, silhouette size and pair counts. The CSV records the Intel run. To use the discrete GPU on the test laptop, start the engine command above with `switcherooctl launch "$engine"` and keep its arguments. The [exterior check](../tools/check_exteriors.gd) in `tools/check.sh --game` reports a failure if the project enables the prepass. Use the probe above to measure the rendered frames.

## Flight verification

Readback affects frame time. The separate [flight benchmark](../tasks/M17.md#flight-benchmark) completed the flight from Atlas D01 to Zenith D01 on Intel Iris Xe at 1280 × 800. The minimum over one-second windows was 57 frames in the corrected game. The target is 30. The original build reached 56 and the test copy reached 58. These results show that all three runs met the target.

In a new game, select Kepler, close the help screen and press **Space** to resume. Use **1–5** to check the cockpit, docking port, station, chase camera and Moon view. Use **F3** to select Mars and **Enter** to inspect it in the telescope. Return with **Esc** twice. Press **4** for the coupling view. Use **F4** to select Zenith D01 and **H** to set the 20 m hold. Press **Enter** for the preview and **Enter** again when ready. Check the latches during release, the 20 m hold in camera **2** and the final approach after **Enter**. After capture, use **3** to inspect Zenith.

The rendered checks covered all four hangar models, the five flight views, Mars and Jupiter in the telescope, both berths and the coupling sequence. Earth obscured the Moon at the start of the flight. The separate Forward+ checks covered the opening views of Main, Navigation, Transfer, Expedition and Atlas.
