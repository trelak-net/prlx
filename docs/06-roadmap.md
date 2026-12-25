# Roadmap

The next priority is [one continuous flight](07-continuous-flight.md). Start with [M10](../tasks/M10.md), a repeatable trip between two moving Earth stations. Each later route uses the same navigation panel, clock, ship and save.

## Integration plan

| Planned stage | Player check |
| --- | --- |
| [M10 • Earth stations](../tasks/M10.md) | Select another station, inspect or edit the maneuver timeline, authorize automatic flight, dock, save, depart and return. |
| M11 • Earth and Moon | Capture into lunar orbit, review the result, change orbit and dock. Plan the return from the current state. |
| M12 • Operations at the current location | Use the telescope, suit and lander during the active flight. Return to the moving station. |
| M13 • Mars and Phobos | Plan [Mars capture and orbit changes](07-continuous-flight.md#orbits-and-correction-points). Choose a station approach or a validated descent. Continue the Phobos survey on the same clock. |
| M14 • Connected systems | Discover a passage, cross, dock at a remote station and return with the log. |

The [cockpit audio plan](08-cockpit-audio.md) covers life support, the three ship thruster groups and route and approach alerts in M10. M12 adds the suit and lander sounds.

## Existing exercises and reference cases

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

Keep the training scenarios as regression cases. Write a task card for each integration stage as it approaches. Hand off a new session through [STATUS.md](../STATUS.md).
