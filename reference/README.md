# M1 numerical reference

The [scenario](m1.json) places a station in a 400 km circular orbit and a ship nearby. Absolute initial states are in SI units. Time starts at the beginning of the exercise.

The ship center is (0.50, 0, 32) m from the station center. The station port extends 8 m and the ship's forward port extends 4 m. The axial gap is **20 m** and the initial closing speed is 0.20 m/s.

Inputs are in body axes. The interval `[from_tick, until_tick)` includes its lower bound only. All unlisted forces and torques are zero. Reset to the same initial state for each run. Stop at the first port-plane crossing. A timeout is a failed case.

| Replay | Controls | Outcome | Contact | Lateral miss | Closing speed |
| --- | --- | --- | ---: | ---: | ---: |
| `align` | A for 1 s, D for 1 s, coast | `Captured` | 99.2015 s | 0.00013 m | 0.20280 m/s |
| `drift` | Coast without thrust | `Offset` | 99.2015 s | 0.50629 m | 0.20280 m/s |
| `too_fast` | Follow align, then W for 1 s | `TooFast` | 30.3352 s | 0.00004 m | 0.70088 m/s |

A force of 5000 N applied to 10 tonnes produces 0.5 m/s². Two opposite one-second pulses shift the ship by approximately 0.50 m and cancel the lateral motion. Differential gravity causes a small residual. The pilot has 25 cm of lateral tolerance, so millisecond timing is unnecessary.

## Check the data today

From the repository root run

```bash
python3 tools/verify.py
```

Requires Python 3.10+ and its standard library. The checker uses an analytic circular station and RK4 to propagate relative motion in a translating frame with nonrotating axes. These cases assume aligned ports with zero torques. This check covers the stored numbers. It cannot certify the game, arbitrary attitudes or visuals.

## Check a future implementation

M1 must provide the following interface, invoked from the repository root.

```bash
mkdir -p artifacts
dotnet run --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json
python3 tools/verify.py --trace artifacts/m1.actual.json
```

The first argument selects the input. The second is the output path. Use the same keys, types and units as [expected.json](expected.json). Calculate results in C# without loading the expected output. For `orbit_3600s` numerically propagate the freely moving station copy for one hour. For `replays` report port readings immediately **before** the contact response. Export full precision. Additional diagnostic fields are permitted.

The absolute tolerances are 0.025 s at crossing, 0.003 m lateral offset, 0.0003 m/s for port speeds, 0.02 m and 0.0001 m/s for each component of the one-hour orbital state. Scenario ID, version and outcome strings must match exactly. A missing field, wrong type, non-finite value or tolerance failure returns a nonzero exit code.

`python3 tools/verify.py --print-reference` prints a fresh numerical reference without editing any files. New initial conditions deserve a new scenario. Preserve existing expected values when diagnosing a regression.
