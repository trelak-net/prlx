# Destinations in the flight session

**2026-12-27.** Open **F4** or the Navigation icon. Use **F3** to find any catalog object. **Insert** pins a result. **F4** uses it once. **Shift+F4** requests an orbit. Review the endpoint, press **B** for the timeline and press **Enter** on the ready plan to fly. See the [control map](keyboard-map.md#navigation).

## Flight examples

The captures show the game at 1280 × 720 with the English profile. Each flight starts in a separate data directory. The empty list uses a save at Deimos with the optional history and pin fields omitted.

| View | What to check |
| --- | --- |
| [Empty list](f4/empty.png) · [Local destinations](f4/near.png) | F3 remains available on an empty list. A new game starts at Atlas and offers Zenith. |
| [Mars](f4/mars.png) · [Landing preview](f4/surface-plan.png) | The endpoint is the site. The preview shows the orbit correction and descent. **O** adds a review before deorbit. |
| [Deimos](f4/orbit.png) | Orbit, altitude, period, speed and duration. The orbit request contains only the orbit and flight time. |
| [Manual port](f4/manual.png) · [Closed port](f4/denied.png) | The draft retains D02, a 20 m hold and 120% duration. Reopen D02 or change the selection to proceed. |
| [Preview](f4/preview.png) · [Departure](f4/flight.png) · [Active route](f4/active.png) | After approval Kepler leaves Atlas for Mars D02. The ship is still undocking when the pilot opens F4 again. |
| [Before F10](f4/before.png) · [After Resume](f4/resume.png) | The two images of the automatic D01 preview match byte for byte. |
| [Loaded flight](f4/loaded.png) | The restored Mars transfer shows the next orbit review. |

## Changes and save compatibility

- [TravelPlaces.cs](../src/Prlx.Simulation/TravelPlaces.cs) merges nearby places, pins and recent visits by ID. The Earth group uses existing local stations, Earth and the Moon. The list also follows the current terminal, orbital destination and discovery flags. This build has no tracked mission source.
- [SessionSave.cs](../src/Prlx.Simulation/SessionSave.cs) keeps save version 6. The optional `Pins` and `Recent` arrays default to empty. Older orbits default to zero extra height. A missing ID stays unavailable until removed. Discovery checks still apply. The session discards the draft, pending work and approval on load.
- [Stopover.cs](../src/Prlx.Simulation/Stopover.cs) records the station on docking. [PoweredRoute.cs](../src/Prlx.Simulation/PoweredRoute.cs) records the body on insertion or touchdown. A direct landing records one visit to the body.
- [TravelPlan.cs](../src/Prlx.Simulation/TravelPlan.cs) checks automatic candidates in station order. The first valid approach determines the offer. A manual request checks one station and port. [FlightSession.cs](../src/Prlx.Simulation/FlightSession.cs) and [OrbitFlight.cs](../src/Prlx.Simulation/OrbitFlight.cs) keep orbital previews free of port assignments.
- [CatalogOrbit.cs](../src/Prlx.Simulation/CatalogOrbit.cs) adds 0–20 height increments above the selected preset. Each step is 10% of the preset altitude, limited to 25 km. This keeps small corrections possible at Deimos. The existing station review range is 20–500 km.
- The [planner](../src/Prlx.Game/SessionPlanner.cs), [preview](../src/Prlx.Game/SessionPreview.cs) and [panel](../src/Prlx.Game/PlannerPanel.cs) share the session stack with the catalog, information and telescope. SessionScene, SessionInput, SessionPanel and SessionSources connect these views. The [input registry](../src/Prlx.Game/Controls/input.v1.json) has 98 commands and 469 default mappings. The English and Polish catalogs supply the interface and help labels.

## Acceptance checks

Run `tools/check.sh --atlas` from the repository root with the local terrain data installed. For a rendered check use the [isolated controls run](keyboard-map.md#menus-slots-and-profiles). Scope includes [TravelTests](../tests/Prlx.Simulation.Tests/TravelTests.cs), [WorldTests](../tests/Prlx.Simulation.Tests/WorldTests.cs), [ControlMapTests](../tests/Prlx.Simulation.Tests/ControlMapTests.cs) and [ControlsCheck](../src/Prlx.Game/ControlsCheck.cs).

| Case | Game result |
| --- | --- |
| A01 | Passed. F4 and the HUD icon open the same planner with the real ship, berth and nearby places. |
| A02 | Passed. Loaded the empty Deimos list and added Mars from F3. |
| A03 | Passed. A station in multiple sources kept one row. Unpinning kept nearby membership. Switched from English to Polish and restored the selection. |
| A04 | Passed. The simulation flew to Deimos, changed orbits and returned. The client exposes the supported orbit options. |
| A05 | FIX-054 checks the preview in the client and flies both surface routes in the simulation. The local **L** command remains available at the station and at orbit review. |
| A06 | Passed. A Mars D02 setting survived an orbit selection. Changing the Earth station cleared the old port. |
| A07 | Passed. Withdrew clearance after automatic and manual previews. Both offers expired. The automatic path proposed a new port on recalculation. The manual path retained the closed berth. |
| A08 | Partial. Checked the occupied departure berth, a closed berth, the active reservation, invalid and wrong-station IDs, and a valid X01 approach. The game has one ship. A competing reservation and an incompatible visiting ship could not be exercised. Mars has D01, D02, X01 and X02. The manual test uses D02. |
| A09 | Passed. Held Enter, repeated Enter and early confirmation left the ship attached until a fresh approval. |
| A10 | Passed. Canceled pending work, edited the draft and loaded a different save from F10 with a calculation pending. Stale results had no effect. |
| A11 | Passed. Nested source screens restored their selections. F4 updated one waiting draft. Shift+F4 selected the orbit branch. |
| A12 | Passed. Entered letters, a space and a Polish character. A separate Mars search survived F4 and Esc without a pin. |
| A13 | Passed. Resumed planner and preview with both player pause states. Checked held controls, selection and identical preview images. |
| A14 | Passed. Tested an Earth hold, scheduled return and diversion. Only the approved diversion canceled the original return. |
| A15 | Passed for existing phases. Tested direct and catalog entry during release and EVA. The simulation also rejects navigation during cargo handling. |
| A16 | Passed. Preview, release and diversion left history unchanged. Two Deimos arrivals produced a single entry at the front. |
| A17 | Passed. Loaded saves without the new fields, reloaded pins, switched sessions and removed an unresolved ID. |
| A18 | Passed for the tested layouts. Used keyboard and pointer input in Polish and English at 1280 × 720, 1920 × 1080 and 3840 × 2160. All six preview pairs matched after F10. A separate 1280 × 720 check scrolled to Peltier-Schwassmann-Wachmann and restored the same view after reopening F4. |

The supplied reference package ran separately. Its Godot scene passed 72 checks and its HTML preview check passed. The game runs the C# session and simulation. The reference checks do not count toward the game test totals in [STATUS](../STATUS.md).
