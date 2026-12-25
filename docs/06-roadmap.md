# Roadmap

[M10](../tasks/M10.md) is in progress. The [first playable route](../README.md#fly-between-earth-stations) connects two moving Earth stations. The game supports repeat flights, port selection, a route preview, an optional hold, automatic docking and saved flights. The next steps in [continuous flight](07-continuous-flight.md) cover port clearance, maneuver editing and changes during flight.

## Player requests

All items below belong to the same game. The stage in each row identifies the first playable check. Later stages extend the flight already in progress.

| First check | Requested behavior |
| --- | --- |
| M10 | Start or continue one game. Use the same ship, clock, saves and [Navigation](07-continuous-flight.md#one-navigation-panel) everywhere. Keys open instruments and views. Select destinations on the map. |
| M10 | Choose Polish or English in [Settings before starting a game](07-continuous-flight.md#menus-and-settings). In flight, press **F10** to save, load or adjust language, volume and display settings. Leave **F2**, **F5** and **F9** unassigned. |
| M10 | Start at a [large Earth station with twelve docking ports D01–D12](07-continuous-flight.md#earth-station-a). Read the numbers on the structure and in Navigation. Choose a free port, change berths, dock at another station and return to a different berth. |
| M10 | [Plan the route and ship movements](07-continuous-flight.md#route-and-maneuver-timeline) before departure. Approve automatic flight once. Take control or change the remaining route at a review point. |
| M10 | See the Moon, stars, the Milky Way and visible planets from ordinary flight cameras. Use the telescope from the same ship. Identify what blocks a target and when it will reappear. |
| M10 onward | Find all [major Solar System bodies](#solar-system-catalog) in Navigation and the encyclopedia. Browse a planet and its moons, locate a minor planet and check when it can be observed or visited. |
| M10 | Hear [fans, life support and distinct engine sounds](08-cockpit-audio.md) in flight. Hear advance notices for route events and warnings for unsafe docking. Read the same information with sound off. |
| M10 | Browse the [onboard encyclopedia and astronomy bulletins](09-onboard-information.md). Follow a new planet from candidate to confirmation. Open the object in Navigation without changing the route. |
| M11 | Enter lunar orbit, review the result, change orbit and dock. Depart again without restarting. |
| M12 | Point the telescope from a bulletin, record an observation and add it to the log. Hear the suit jets and lander engine from their own listening positions. |
| M13 | [Arrive at Mars](07-continuous-flight.md#orbits-and-correction-points), check the first orbit, transfer to a second orbit and choose station docking or landing. |
| Before M14 | Receive a [report about an unidentified object](09-onboard-information.md#the-kuiper-belt-report) on a provisional orbit around the Sun in the Kuiper belt. Follow later reports, narrow the search and investigate. Keep its identity open. |
| M14 | Take very large objects through the [Solar System gate](04-sky-and-gates.md#solar-system-gate-geometry). The gate has a 2 km outer diameter, a square 100 × 100 m rim section and a 1.8 km clear opening. Use a diameter of 1.6 km for a medium-sized example. Check clearance along the full length of each object. |

## Solar System catalog

Use one dated, offline catalog for the map, sky, telescope, route planner and encyclopedia. Include every known body in the groups below for that release. The examples identify objects to check during development.

| Group | Planned coverage |
| --- | --- |
| Sun and planets | The Sun, Mercury, Venus, Earth, Mars, Jupiter, Saturn, Uranus and Neptune |
| Dwarf planets | Ceres, Pluto, Haumea, Makemake and Eris. Keep candidates distinct from [recognized dwarf planets](https://science.nasa.gov/solar-system/planets/). |
| Natural satellites | All confirmed moons of planets, dwarf planets and included small bodies, regardless of size. Include moons with provisional designations. Check the Moon, Phobos, Deimos, Europa, Titan, Miranda, Triton and Charon. |
| Asteroids and other minor planets | Large bodies across the main belt, Trojan populations, Centaurs and the region beyond Neptune. Check Vesta, Pallas, Hygiea, Quaoar, Orcus and Sedna. |
| Comets | Large known comet nuclei, including those on long-period orbits |

For the first catalog check, use **100 km in diameter** as a proposed threshold for asteroids, other minor planets and comet nuclei. Retain possible large bodies with uncertain sizes for review. The [catalog checks](04-sky-and-gates.md#solar-system-catalog-checks) cover missing diameters, duplicate names and updates.

Start with the planet list and the Earth–Moon system in M10. Extend the same catalog through the Mars flights and complete the coverage check before M14. Show the data available for each object. Enable a route when the planner can verify the trajectory for the whole trip.

## Integration plan

| Planned stage | Player check |
| --- | --- |
| [M10 • Earth stations](../tasks/M10.md) | Select another station, inspect or edit the maneuver timeline, authorize automatic flight, dock, save, depart and return. |
| M11 • Earth and Moon | Capture into lunar orbit, review the result, change orbit and dock. Plan the return from the current state. |
| M12 • Operations at the current location | Use the telescope, suit and lander during the active flight. Return to the moving station. |
| M13 • Mars and Phobos | Plan [Mars capture and orbit changes](07-continuous-flight.md#orbits-and-correction-points). Choose a station approach or a validated descent. Continue the Phobos survey on the same clock. |
| Before M14 • Outer Solar System | Follow the Kuiper belt story from the first report to an observation. Verify the orbit and data coverage before planning a survey. |
| M14 • Connected systems | Discover a passage, cross, dock at a remote station and return with the log and earlier bulletins. Test a [large object in transit](04-sky-and-gates.md#large-object-transit), including a stop and reversal. |

Keep the [existing exercises](#existing-exercises-and-reference-cases) as development and regression fixtures. In the game, provide optional training instructions for the current flight.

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

Write a task card for each integration stage as it approaches. Hand off a new session through [STATUS.md](../STATUS.md).
