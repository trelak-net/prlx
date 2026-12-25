# Expeditions

Start `tools/play.sh res://Expedition.tscn`, or press **F7** on the Ready screen. Use the number row to select a flight. Press **F1** for controls, **F2** for language and **Space** to pause. **Esc** closes help or goes back to the list. **F7** returns to docking.

## Save a flight

**F5** writes the active slot. **F9** loads the slot and pauses. Use **Backspace** to start a new exercise. The next save in that exercise replaces its previous file. Godot stores the files under `user://`. The usual Linux directory is `~/.local/share/godot/app_userdata/prlx/`.

| Key | Slot | Data |
| --- | --- | --- |
| 1 | `m4.json`, `m4.png` | Telescope observation and screen image |
| 2 | `m5.json` | Both bodies, controls, inspection and contact count |
| 3 | `m6.json` | Descent, contact, surface walk or ascent |
| 4 | `m7.json` | The entire Phobos flight and its investigation |

The fourth flight also saves after measurements, connection changes, probe arrival and the end of a crossing. To continue after a restart, select **4** and press **F9** before starting another survey. Save with **F5** if you want to stop at a specific instant. The load operation checks the file before it replaces the active flight.

## 1 • Observatory

Select **1** for Orion, **2** for Cassiopeia, **3** for Sirius and **4** for sunset behind Earth. Each preset pauses the clock. Use the arrows to aim, **W / S** to zoom, **Q / E** to adjust exposure and **L** to toggle labels. Use **Z / X** for ×1, ×10 or ×100.

1. Select **4**. At 30 s, part of the solar disc is still visible.
2. Press **C**. The instrument saves 1,201 samples at 120 Hz, from five seconds before the center tick to five seconds after it. The white mark shows the center tick.
3. Press **Space** and watch Earth cover the Sun. Select another field. Press **F9** and compare the time, view, exposure and light curve.

The orbit is a 400 km circular exercise. The instrument uses the Sun vector from DE440s, first-order aberration and the overlap of two apparent discs. The sky uses 5,080 catalog sources through magnitude 6. The diffuse band is generated in Galactic coordinates. In another system, stars with a known distance change direction and brightness. Entries without a distance keep their catalog direction. The star field includes the Sun and excludes the local primary.

## 2 • Spacewalk

Press **U** to release from the rotating hatch. The suit inherits the velocity of that point, including the contribution from rotation. The ship continues in free flight. Press **P** to guide the suit around the hull. Press **Enter** at the nozzle, **P** to return and **U** at the airlock. Both operations require a distance below 0.42 m and relative speed below 0.18 m/s. Press **H** for an early return.

Use **W S**, **A D** and **R F** for translation, the arrows and **Q E** for rotation and **Shift** for fine control. A manual command releases guidance. **1–3** change the camera. The hull uses a padded collision box for the suit center.

![The suit holds position next to nozzle 04 with no hull contacts](spacewalk.png)

## 3 • Lunar landing

Press **Enter** to leave the 100 km circular orbit. The 300 s descent runs at up to ×20. Press **Z** for ×1 or **X** for ×20. At 30 m the clock pauses and the final approach starts at ×1.

- Press **P** to land automatically. For a manual landing press **Space**, then use **F** to accelerate down and **R** to brake. Neutral input compensates for lunar gravity. **A / D** control lateral acceleration. A manual command releases guidance.
- Keep the descent speed at or below 1.50 m/s and the absolute lateral speed at or below 0.65 m/s. Touch down less than 21 m from the center along the flight path. A hard landing ends the exercise.
- Press **U** to go outside. Move with **W A S D**. Walk to the right with **D**. Press **E** within 1.7 m of the marker. Return within 1.3 m of the ladder and press **U**.
- Press **Enter** to return to orbit. Use **1–3** to change the view.

![The lander holds 30 m of gear clearance at the start of final approach](landing.png)

The training site covers 768 m × 768 m. The mesh, feet and boots use the same triangles on a 3 m grid. The site rotates with the Moon. The [Atlas trial](atlas.md) uses separate elevation measurements.

## 4 • Phobos survey

You start in Mars space. Press **Enter** to fly to A. Guidance uses up to 60 kN on a 10,000 kg vehicle. Press **Z / X** to set the maximum rate. The flight slows to ×10 within 1,200 m and ×1 within 50 m. The clock stops at the observation point. Press **C** to record. Repeat at B. Each scan requires a distance below 0.25 m and relative speed below 0.08 m/s.

Use **1** to track the target, **2** to look ahead and **3** to see the Mars station. Press **P** to switch between manual control and guidance. The station follows a circular orbit. Phobos uses 240 s geometric MAR099 samples relative to Mars, interpolated with their velocities. The solar tide uses 3,600 s DE440s samples relative to the Mars barycenter. The clock covers 48 hours starting at 2027-01-01 00:00 TDB.

Open **L** to compare the angular sweeps, then press **L** to close the log. Each profile is a synthetic cut through the occulting geometry with 161 samples spaced by 10 µrad. The log shows elapsed time and observer position in the radial, transverse and orbit-normal axes of Phobos. The two sight lines must intersect in front of both observers.

<details>
<summary>Continue the investigation • spoilers</summary>

### First connection

1. After both measurements, press **Enter**. The ship stops 32 m from the ring. Press **C** to inspect the rim and contact the controller.
2. Read the exit height. It is the height above the destination planet after a nominal center crossing at 2 m/s and 60 s of two-body coast. Press **O** to connect. Press **O** again to cancel before departure.
3. Select **2** for the nose camera or **3** for the stern camera. Press **V** to send a probe. Watch the origin of the signal change. The probe follows a ballistic path. Telemetry lasts for the active connection.
4. Press **Enter** to cross. The controller limits the axial approach to about 2 m/s. Use **Space** to pause near the center. Check both cameras. Press **R** to reverse. The ship brakes before it moves back.
5. The controller holds the connection during the probe passage and the whole guided transit. It releases both ends at the next holding point. Use **C** to inspect again.

![The nose camera sees another planet and its sky through the aperture](passage.png)

The ship has one physical state. The [passage transform](04-sky-and-gates.md#transform) changes its frame when the center crosses the plane. The camera changes frame when the eye crosses. A second viewport renders the other sky and clips the hull at the plane. Both views use the same tick. The two ring ends have one construction specification. The model uses the gravity of the current system and neglects hull stress and ring gravity.

### Network

After the first arrival press **C**. Use **← / →** to select a destination while the link is closed. Select **Sol** to return. Press **O** to open and **Enter** to cross. The next crossing can be stern first. Camera **1** follows the direction of the passage.

Press **L**, then **↑ / ↓**. Compare the selected inspection with the first one. Each profile contains 48 depth samples in µm. The horizontal line marks 40 µm. Compare the positions of deep grooves and the shallower wear between them. The log keeps the measurements and recent route visible together.

![Two ring measurements and the original Phobos scans in the investigation log](journal.png)

| System | Planet data | Ring orbit |
| --- | --- | --- |
| Sol | Mars and Phobos, JPL | Fixed offset in the rotating Phobos frame |
| Rigil Kentaurus | Generated training planet | Fixed circular orbit |
| Copernicus | 55 Cnc e, [NASA Exoplanet Archive](../THIRD_PARTY.md#exoplanet-solution) | Generated circular orbit |
| Vega, Procyon | Generated planets | Generated circular orbits |

Save version 3 preserves the epoch, clock, ship, current frame, connection, probe, surveys, arrival history and inspection records. It stores the catalog revision, generator version, seed and resolved site parameters. Generator 1 uses separate keys for the system, body, layer and sample. The default seed is 2741. The loader also accepts the earlier local survey and two-system files.

</details>

## Repeat the checks

Run these commands from the repository root.

```bash
dotnet test Prlx.slnx --filter 'FullyQualifiedName~ObservatoryTests|FullyQualifiedName~SpacewalkTests|FullyQualifiedName~LandingTests|FullyQualifiedName~MarsTests|FullyQualifiedName~PassageTests|FullyQualifiedName~NetworkTests'
tools/check.sh --game
```

The first command exercises the simulation without Godot. The second runs the full suite, builds the client and starts the scenes headless. Use the steps above to check the cameras and controls in a window.

The game reads the embedded [data extracts](../THIRD_PARTY.md) offline. To rebuild them, prepare the [M3 Python environment and kernels](transfer.md) first. The following commands fetch missing source files into `local-data/expedition`. Review the changes to the extracts and the withheld comparison vectors together.

```bash
python3 tools/prepare_stars.py
local-data/m3-tools/bin/python tools/prepare_phobos.py
python3 tools/prepare_planet.py
git diff --stat
```
