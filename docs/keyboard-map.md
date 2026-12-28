# prlx keyboard and menu map

Desktop controls v1 apply to [Session.tscn](../src/Prlx.Game/Session.tscn). Run `tools/play.sh`. The table entries below are the defaults. **F1** and **Settings → Keyboard controls** show your current bindings. The standalone exercises and model viewers have their own controls.

## Screen map

```text
Main menu
  Continue → Resume at ×1
  New game → Hangar (ship + affiliation) → Enter, Start flight or double-click ship name → Cockpit at Atlas D01, running at ×1
  Load game → Checkpoint or manual slot → Resume at ×1
  Settings → Language, display, four audio levels, time, beacons, keyboard controls, back
  Quit prlx → Confirm → Desktop

Flight, including orbit, landing, EVA and transport
  Tab or Shift+Tab → HUD icon → Group → Action
  F4 → Destinations → Purpose → Flight parameters (optional) → Preview → Confirm → Flight
    Ctrl+L → Lagrange regions and probes → Preview → Flight
    M → Station itinerary → Maneuvers or stops → B → Enter
  Ctrl+D in free flight → Nearby ports → Request permission → Approach or Ctrl+R
    In flight → Current route → Select an alternative when diversion is available
    I → Information → Telescope
    F3 → Catalog → Telescope
  I → Information
    N → Bulletins → Filter, follow or bookmark
    R → Measurements → Plan, archive or comparison
    Enter → Telescope
    F3 → Catalog → Telescope
    F6 → Encyclopedia → Related entry or Catalog
  F3 → Catalog
    Enter → Telescope
    F6 → Encyclopedia → Related entry or Catalog
  G → Current interaction or a choice of available interactions
  F1 → Context help
  F10 → Flight menu
    Resume → Interrupted screen
    Save game → Manual slot → Overwrite if occupied → Flight menu
    Load game → Checkpoint or manual slot → Flight at ×1, paused
    Settings → Same options as the main menu
    End game → Confirm → Main menu
```

**Esc** goes back one level. **F10** opens the menu over the current flight, instrument, HUD or help screen. Inside the flight menu tree, **F10** goes back one level. It has no navigation function in the main menu tree. **F1** opens context help. **F1** and **Esc** close it.

From the main menu, a cabin flight opens in camera **1**. A saved walk opens in camera **4**. The ship stays in its parking orbit during a review. When you confirm, guidance plans the next maneuver from the current position and velocity. Instrument screens, help, menus and dialogs stop the clock. Closing the top screen restores the next screen with its own time lock. The player's pause setting survives these transitions and route approval. Starting a new game or loading a save clears the previous session's stack and draft.

## Flight and HUD

| Default | Operation |
| --- | --- |
| Space or Shift+Space | Pause or resume, also with HUD focus |
| Z / X | Decrease or increase time scale according to the [time mode](../README.md#time-acceleration) |
| 1 / 2 / 3 / 4 / 5 | Cockpit / docking / station or orbit / chase or capture / Moon |
| Alt+4 | Cycle port, starboard and stern cameras. Drag with the right mouse button to aim, scroll to zoom and middle-click to reset |
| Alt+5 | Point the telescope at the approved orbital target. For a station, confirm the host body with Enter |
| Alt+3 | Request an Earth image from Atlas A and monitor its delivery |
| W S / A D / R F | Forward and back / left and right / up and down |
| ↑ ↓ / ← → / Q E | Pitch / yaw / roll |
| Hold Shift | Apply 10% force and torque on the manual axes |
| P | Take control or resume guidance during transfer, orbital maneuvers, rendezvous, approach or descent. Toggle assistance during EVA or a walk |
| B | Stop drift and rotation once. A new manual input interrupts the stop |
| Shift+B | Toggle flight assist. The thrusters counter motion on each released axis |
| Enter at 20 m | Continue docking if the port is open |
| Enter at orbit review | Continue without correction, or apply the displayed change |
| PgUp / PgDn at review | Edit the offset in 25 km steps within 20–500 km. Esc discards the change |
| G | Leave the ship, inspect, collect or board. Select a row if two tasks are available |
| Ctrl+D in free flight | Request [docking clearance](../tasks/M26.md) within 2 km. Select a port and press Enter |
| Ctrl+R during approach | Withdraw the request |
| Ctrl+G outside | Return to the airlock with assistance |
| Ctrl+J / Ctrl+N outside | Select [equipment](../tasks/M20.md) / edit the name |
| Ctrl+K / Ctrl+U at the instrument | Service / recover |
| Ctrl+R at a surface camera | Open the ascent recording. Use ↑ / ↓ for frames and Esc to close |
| U | Undock manually from the cabin at any station |
| L | Begin descent at a lunar or Martian station or orbit review. Lift off after boarding on the surface |
| V / Y | Show relative speed at the port / cancel an active scheduled return |
| J / K | Start transport, stop or resume forward motion / reverse |

During a powered leg, press **P** before using the axes. At the review of a landing plan, **P** starts manual flight from orbit. The ship keeps its motion. Press **P** again to check a recovery trajectory. A failed recovery leaves the pilot in control. F4 retains the destination and omits times while the pilot flies manually. See [manual control](../README.md#take-control-during-a-flight).

The ship and powered suit use all six manual axes when available. A walk uses W S and A D. Shift alone preserves guidance. The simulation makes inspection, collection and boarding available below 0.42 m distance and 0.18 m/s speed at the task point. **G** uses the displayed task and checks the target again before execution.

**B** and **Shift+B** are also available under **Operations** in local flight and at the 20 m hold. Either command takes control from local guidance. The clock returns to ×1 unless you selected **Manual** time. **P** resumes a local approach. At the hold, use **Enter** when the port is open. In the planner, **B** still calculates a preview.

Hold **W** to brake when moving backward or **S** to brake when moving forward. At zero longitudinal speed, press the same key again or hold it for two more seconds to change direction. A new press from rest starts thrust immediately. The same rule applies to **Shift+W**, **Shift+S** and custom bindings.

The [HUD](flight-hud.md) has seven icons in order. **Tab** starts at Mission and **Shift+Tab** at Menu. Repeat either command to move and collapse any open list. **↑ / ↓** change the icon or row. **→** opens a group. **Enter** opens or activates the selection. **←** or **Esc** closes the list to its icon. **Esc** at the icon returns to flight.

| Icon | Contents |
| --- | --- |
| Mission | Current task and next step |
| Navigation | Planner when the ship state permits it |
| Operations | Available operations for this phase, including actions without a binding |
| Information | Articles, log, Catalog and Telescope |
| Cameras | Flight views, hull cameras, destination telescope and Atlas images |
| Time | Pause or resume, rate controls when available, elapsed time |
| Menu | Help and flight menu |

Moving the pointer highlights an icon. Clicking outside an open list closes the HUD and consumes that click. A full screen opened from an icon releases HUD focus. The direct help and menu shortcuts restore the interrupted HUD selection.

The HUD follows the player's pause setting. With HUD focus, **Space**, **F1** and **F10** remain available. All manual axes are neutral. Active assistance or guidance continues while the clock runs. Release and press a control again after focus returns, including after a pause or a window switch.

## Navigation

**F4** and the Navigation icon open **Destinations**. The header shows the ship and its current location. The list groups nearby places, pins and recent visits. One ID can belong to several groups. Its row appears in the first applicable group. A station and its host body have separate IDs.

| Field or command | Default |
| --- | --- |
| ↑ / ↓, wheel or row click | Select a place. A turquoise line marks the selection. An outline marks keyboard focus |
| F3 | Open the catalog, including when the list is empty |
| Insert | Pin or unpin the selected place. A place can stay in a different group or as a temporary selection |
| I | Inspect the selected object or station host |
| Tab / Shift+Tab | Next or previous visible field |
| Arrows / Enter on a field | Change the value / open a list, select an option or toggle a setting |
| Purpose of visit | Choose among the supported actions. A landing plan goes directly from orbit to the surface of Mars or the Moon. Use **O** for an optional review before descent |
| Flight parameters | Expand to select a station, port or orbit type and edit the applicable settings |
| Port | Automatic selection checks compatible berths in station order. A manual selection fixes both station and port |
| O | Toggle orbit review. A local Earth trip with review goes via orbit |
| T | Cycle the requested duration from 80 to 160% in 20 percentage point steps on eligible routes |
| PgUp / PgDn | For a station, change the orbit offset by 25 km within 20–500 km. For a catalog orbit, adjust the height above its preset |
| H | Dock automatically or hold 20 m from the port |
| Y | Request a return after ten minutes on a local Earth trip or cancel the scheduled return |
| C | Close or reopen the indicated port |
| B | Preview the draft from any field after closing its option list |
| Enter on a destination or the preview button | Calculate a route. Release the key and press it again on a ready preview to approve |
| Esc | Close one layer. Return from the preview, close a list, collapse parameters or restore the previous screen |
| F10 | Suspend the current view. Resume with its selection, draft, pause and time scale |

**F4** on the main planner returns to its source. Changing clearance or canceling a scheduled return has an immediate effect. **Esc** leaves that change in place. Other edits stay in the draft. The preview shows the destination, parameters, timeline, Δv and automatic release when applicable. Return with **Esc** to edit even during calculation. A late result cannot approve a different draft. The simulation checks the route again before departure.

With an active route, **F4** opens **Current route**. A powered flight shows remaining phases up to the next decision. A local approach shows the target, guidance and hold setting. Select a different place from the list or catalog. Press **B** to preview a change from the current ship state. **Enter** approves the replacement. **Esc** leaves one layer at a time and keeps the approved route.

On **Current route**, the first **Tab** selects **Cancel route** when available. Press **Enter** or click the button to resume free flight immediately. **Manual** time keeps the selected speed. The other modes return to ×1. This also releases the berth reservation and clears the scheduled return. Press **F4** again to open **Destinations**. Coupling, EVA and cargo handling lock the planner. Landing, ascent and passage keep the active route available for inspection.

## Information, Catalog and Telescope

| Screen | Default | Operation |
| --- | --- | --- |
| Information | I | Open from flight or Navigation. Press again to go back |
| Information | ↑ / ↓ | Select an article |
| Information | ← / → | Browse S-17 bulletins when available, otherwise change article |
| Information | PgUp / PgDn | Scroll the observation log by five entries |
| Information or Catalog | F6 | Open the matching article when available |
| Encyclopedia | ↑ / ↓ or wheel | Select an article or a focused link |
| Encyclopedia | Home / End or PgUp / PgDn | Select the first or last article or move by ten |
| Encyclopedia | Enter | Focus the links or open the selected link |
| Encyclopedia | Esc | Leave link focus or return to the original screen and selection |
| Catalog | F3 | Open from flight, Navigation or Information. Press again to go back |
| Catalog | Insert | Save the result for later and select it in the planner |
| Catalog | Type / Backspace | Filter by up to 50 Unicode characters / remove the last character |
| Catalog | ↑ / ↓ or PgUp / PgDn | Move by one or ten results |
| Catalog | Home / End | First or last visible result |
| Catalog | Ctrl+Home | Clear text and category and return to the first row |
| Catalog | Ctrl+PgUp / Ctrl+PgDn | Previous or next category |
| Catalog | Tab or Shift+Tab | Switch focus between category and results. Typing selects results |
| Catalog | ← / → | Change the focused category or collapse and expand the tree. With a filter, first reveal the selected result |
| Information or Catalog results | Enter | Aim the telescope at the selected object |
| Telescope | ↑ / ↓ | Select a pointable object from the source snapshot |
| Telescope | Mouse wheel | Scroll up to zoom in and down to zoom out. The [vertical field of view](../README.md#zoom-the-telescope) stays with the open telescope |
| Telescope | Enter | Record a visible observation, subject to the log and sampling limits |
| Telescope | W A S D / Home | Pan manually / center the selected object |
| Telescope | Q / E | Decrease or increase exposure |
| Telescope | Tab or click / T | Track another object in the image / toggle live tracking at ×1 |
| Information or Telescope | R | Open [Measurements](../tasks/M18.md) |
| Measurements | 1 / 2 / 3 or Tab | Schedule / archive / comparison, or next panel |
| Measurements | ↑ ↓ / ← → | Select a row or request / change its value or segment |
| Schedule | N / Enter | Find a later clear time / transmit the request |
| Archive | C / Space | Send cancellation / advance toward the next return |
| Archive | PgUp, PgDn / F / Enter | Jump ten frames / select alert / preserve and retrieve |
| Comparison | B / M or Enter | Blink A and B / select a candidate automatically |
| Archive or comparison | R | Prepare a repeat for approval |
| Telescope | Esc | Restore the source and its original selection |
| All three | F4 / Shift+F4 | Use the displayed object once / request orbit directly |

A destination selection returns to the waiting planner with compatible parameters. If there is no waiting planner, Navigation opens above the source. A blocked request keeps the source visible with the reason. A new search from that planner has its own filters and selection.

From a new flight press **F4 → F3**, type `Mars` and press **F4**. Press **Tab → Right** to select docking. Press **Tab → Enter → Tab** to focus the port. Press **Right** twice and **T**. Check for Mars D02 and 120%. Press **I**, **F3**, type `Deimos` and press **Enter**. Three presses of **Esc** return to Mars D02. Alternatively, press **F4** in the telescope to insert Deimos at 120%. The next **B** requests a fresh preview.

## Menus, slots and profiles

Use **↑ / ↓** to select an enabled option and **Enter** to activate it. In the hangar, **1–4**, the arrow keys or a click select Kepler, Polaris, Manta or Gemini. Use **Q / E** or the chevrons to change affiliation. Use **C** for paint, **M** for insignia and **O** for the operator at Atlas. The paint and markings change immediately. Switching ships keeps the affiliation. Click **Start flight**, press **Enter** or double-click the ship name to board. These controls work while the specifications appear. In manual flight, **Q / E** control roll.

**Save game** offers 30 manual slots. **Load game** also lists the checkpoint. Use **PgUp / PgDn** for ten rows and **Home / End** for the first or last row. A failed flight disables saving. Overwrite and exit dialogs default to the safe choice. Ending a game returns to the main menu. A window close request targets the desktop. With unsaved progress, select save, discard or cancel. Back out of overwrite to the slots and out of the slots to the exit question. A failed write keeps the session and the exit destination.

In the encyclopedia, **F1** opens help and **F10** opens the flight menu. Changing language keeps the current article and link.

Settings include language, window mode, master volume, ventilation, engines, alerts, time acceleration, beacons and keyboard controls. Select **Time** and use **← / →**, **Enter** or a click to choose a [time mode](../README.md#time-acceleration). Press **Enter** on **Beacons** to switch between **Pulsing** and **Steady**. Use **← / →** to adjust audio by ten percentage points. With the mouse, first select a settings row. Then click its value or a numeric chevron. In **Keyboard controls**, expand a context with Enter or a click, select the command and choose change, add, remove all or restore defaults. Press a key or chord to bind it. Release Shift to assign Shift alone. Esc cancels capture.

The [registry](../src/Prlx.Game/Controls/input.v1.json) defines 164 commands in 33 contexts. The per-device profile in `user://controls.json` stores only overrides by action ID. An absent entry inherits defaults. An empty array removes the keys. F2, F5 and F9 stay reserved. The adapter treats both Enter positions alike and tracks both Shift positions independently. The editor checks overlapping contexts, precision combinations, text input and reserved keys. A custom assignment takes precedence over a conflicting new default. The editor marks the affected command.

Run `dotnet test Prlx.slnx --filter FullyQualifiedName~ControlMapTests` for the registry and migration checks. Run `tools/check.sh --game` for the session checks with disposable data. To exercise rendered buttons and HUD rows, run the following in a graphical desktop session.

```sh
(
    export XDG_DATA_HOME="$(mktemp -d)"
    export PRLX_CHECK_DATA="$XDG_DATA_HOME"
    tools/play.sh --audio-driver Dummy --rendering-method gl_compatibility --resolution 1280x720 res://ControlsCheck.tscn
)
```

The check uses an isolated directory and exits through both confirmation dialogs. It deliberately blocks slot 30 to test write failure and recovery. The expected log contains `Verified session controls`.
