# Roadmap

Every milestone ends in something someone can do. The sequence is a recommendation. The first implementation session is confined to M1. T1 is an early independent graphics experiment.

| Stage | Player experience | Evidence of completion |
| --- | --- | --- |
| [M1 • First approach](../tasks/M1.md) | Fly, switch between four cameras, dock with a moving station and depart. | One hour of numerical orbital flight and three approach cases agree with the independent reference. |
| [M1.1 • Interface language](../tasks/M1.1.md) | Switch between Polish and English during flight. | The controls, readings and help change together. The game restores the selected language on restart. |
| [T1 • Terrain](../tasks/T1.md) | Inspect a part of Atlas crater from orbit down to a low pass. | Repeatable terrain, verified source elevations and real GPU measurements. |
| [M2 • Navigation](../tasks/M2.md) | Predict motion, change reference frames, plan a burn and accelerate time. | Predictions match flight. Scrubbing future time leaves live state untouched. |
| [M3 • Earth to Moon](../tasks/M3.md) | Leave the Earth station and dock in lunar orbit. | Ephemeris-backed bodies, two orbiting stations, finite burns, time controls and a repeatable save before a correction. |
| [M4 • Observatory](../tasks/M4.md) | Find recognizable stars, see the Milky Way and record an eclipse. | Compare directions and brightness of reference stars and recreate an observation from a saved pose and exposure. |
| [M5 • Suit](../tasks/M5.md) | Leave the ship, inspect a nozzle and return through the airlock. | Inherit the hatch point velocity including rotation. The unattended ship keeps flying. |
| [M6 • Surface](../tasks/M6.md) | Land on the Moon, walk outside and return to orbit. | Gear contact agrees with the rendered surface. Atmospheric flight and drag need a separate trial on a suitable world. |
| [M7 • Solar System](../tasks/M7.md) | Visit a moon of another planet and compare records from different viewpoints. | Continuous approaches, consistent ephemerides, orbiting traffic and a hidden but discoverable local gate. |
| [M8 • First connection](../tasks/M8.md) | Find and investigate the ring, observe the far side, send a probe and cross. | Two moving gates in separate systems, velocity mapping, simultaneous views and a safe mid-transit reversal. |
| [M9 • Network](../tasks/M9.md) | Visit further systems and investigate clues about the builders. | Consistent generated worlds, versioned data, persistent discoveries and a resumable investigation. |

**First complete voyage.** At M3 demonstrate undocking, choosing a transfer time, inspecting closest approach, executing a maneuver, turning to watch Earth recede, braking at the Moon and docking by hand.

After M1 either T1 or M2 can come first. Use actual measurements to refine later stages. Write one task card for each later milestone as it approaches. Keep the earlier training scenario available as a regression test. Hand off a new session through [STATUS.md](../STATUS.md).
