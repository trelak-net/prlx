# prlx keyboard and menu map

**Review baseline** — 27 December 2026, build `80ff09f`, desktop game started from `Session.tscn`. This is a source review of the integrated game. Standalone exercises and model viewers have separate controls.

**Review question** — Can a player predict the next action from the current screen, the way they entered it and the flight phase?

## 1. Screen map

Indented rows show where an action leads. Repeated names refer to the same screen. The two telescope paths have different controls.

```text
Main menu
  Continue                         → Flight, paused
  New game                         → Hangar → Board → Flight, paused
  Load game                        → Load slots → Flight, paused
  Settings                         → Back to Main menu
  Quit prlx                        → Confirm → Desktop

Flight (including pause, orbit review, suit and surface walk)
  F1                               → Help → F1 or Esc → Flight
  Tab                              → HUD icons → group or screen
  F4                               → Navigation
    Enter or B                     → Route preview → Enter → Flight
    I                              → Information → I or Esc → Flight
    Tab                            → Catalog → Tab or Esc → Navigation
  B                                → Navigation with preview when available
  I                                → Information
    Enter                          → Telescope → I or Esc → Information
    B                              → Navigation for the article
    Tab                            → Catalog → Tab or Esc → Information

Catalog (from Navigation or Information)
  Enter                            → Telescope → I or Esc → Catalog
  F4 or Shift+F4                   → Navigation for the selected object

F10 from Flight, Help, Navigation, Information, Catalog or Telescope
  Resume                           → Previous screen and pause state
  Save game                        → Save slots → Optional overwrite → Flight menu
  Load game                        → Load slots → Flight, paused
  Settings                         → Back to Flight menu
  End game                         → Confirm → Optional save → Main menu

Window close request               → Confirm → Optional save → Desktop
```

Only the Flight screen advances the simulation. The HUD is the icon strip on that screen. Opening a HUD list leaves the clock running unless the game is paused. Opening a separate screen stops the clock.

## 2. Menus and items without a dedicated shortcut

**Menu selection** means **↑ / ↓** to highlight an item, then **Enter** to activate it. A left click activates the item directly. The items below use menu selection unless a key is given. Commands use physical key positions. Keypad Enter also works as Enter. Catalog search reads typed characters.

| Screen | Items in display order | Other keys and conditions |
| --- | --- | --- |
| Main menu | Continue, New game, Load game, Settings, Quit prlx | Continue opens the newest valid save. Load requires a saved entry. Esc has no action here. |
| Hangar | 1 Kepler, 2 Polaris, 3 Manta, 4 Gemini | 1–4 or either arrow pair selects a ship. Enter boards. Clicking a ship name boards it immediately. Esc returns to Main menu. |
| Flight menu | Resume, Save game, Load game, Settings, End game | F10 opens the menu even during pause. Esc or F10 here resumes the previous screen. Save is unavailable after a failed flight. |
| Settings | Language, Display, Master volume, Life support, Engines, Alerts, Back | Enter switches language or display mode. On an audio row, ← / → changes the level by 10 percentage points with wraparound. Enter or a click increases it. Esc returns to the parent menu. In a session F10 returns directly to the screen below the flight menu. |
| Save / Load | Autosave (load only), manual slots 01–30 | ↑ / ↓ moves one row, PgUp / PgDn moves ten, Home / End selects first or last, Enter selects the slot. Esc or F10 returns to the parent menu or the pending exit confirmation. |
| Overwrite | Cancel, Overwrite save | Esc or F10 returns to slot selection. A failed write keeps the session open. |
| End game | Cancel, Return to main menu | With changes, the choices are Cancel, Save and return to menu, Return without saving. |
| Quit prlx / window close | Cancel, Quit prlx | With changes, the choices are Cancel, Save and quit, Quit without saving. |

Both exit dialogs default to Cancel. **Esc / F10** cancels. A save choice opens the slot list and retains the exit destination. Discard keeps the previous saves.

## 3. Flight and HUD

**Tab / Shift+Tab** moves forward or backward through the seven icons. **↑ / ↓** moves between icons or list rows. **→** opens a focused group. **Enter** opens a group or activates its selected row. **←** closes an open group. **Esc** closes the group, then a second **Esc** releases icon focus. With no HUD focus, **Esc** has no flight action. With the mouse, click the icon again or click outside the list to close it.

| HUD icon, in order | Direct access | Contents |
| --- | --- | --- |
| Mission | Menu selection only | Current task and next step outside the ship. The flag also indicates an empty task list. |
| Navigation | F4 | Opens the planner when available. |
| Operations | Menu selection only | Commands depend on the flight phase. See section 4. |
| Information | I | Articles, reports, observation log and access to the telescope. |
| Cameras | Menu selection only | 1 Cockpit, 2 Docking, 3 Station or orbital view, 4 Chase or coupling close-up, 5 Moon. |
| Time | Menu selection only | Space pauses or resumes. Z / X decreases or increases the requested time scale. Phase limits apply. |
| Menu | Menu selection only | F1 Help, F10 Game menu. |

The group and its commands are separate. For example, **4** selects a camera directly. It does not open the camera list. The quick actions at the bottom use the same commands as the HUD.

| Held keys | Manual control |
| --- | --- |
| W / S, A / D, R / F | Forward / back, left / right, up / down |
| ↑ / ↓, ← / →, Q / E | Pitch up / down, yaw left / right, roll left / right |
| Shift | Reduce force and torque to 10% while held |

Manual input takes over from local guidance and disables suit assistance. A powered transfer follows the approved route. A surface walk uses W / S and A / D. The HUD consumes arrows pressed for menu navigation until release. Other flight axes can still act while a HUD list is open.

## 4. Flight actions by phase

The rows below share the Flight screen. The Operations list changes with the state. Some keyboard actions have no visible row in that state.

| State | Key | Result |
| --- | --- | --- |
| Docked, direct Earth route | U | Undock manually if the target is open. An approved automatic route includes release. |
| Local flight or final approach | P | Take control or resume guidance. |
| Hold at 20 m | P | Continue docking if the port is open. |
| Powered leg | P | Pause or resume the flight. |
| Orbit review | PgUp / PgDn, Enter, P | Adjust the altitude offset by 25 km, fly the correction with Enter or continue the route with P. |
| Coupling cycle or established catalog orbit | P | No action. |
| Flight with a port reference | V | Show or hide relative speed. |
| Scheduled Earth return | Y | Cancel the return during flight or the stopover. |
| Moon or Mars station / orbit review | L | Start landing when available. On the surface L starts ascent. |
| Docked / landed | G | Leave in a suit / start a surface walk. At the unidentified relay, inspect it first when eligible. |
| Suit / walk | P, G | P toggles assistance. G inspects the nozzle or collects a sample, then boards at the hatch or ramp. Each interaction requires distance below 0.42 m and speed below 0.18 m/s. |
| Identified passage terminal | J | Start the transport operation. |
| Transport active | J / K | J stops or resumes forward motion. K commands reverse motion. |

## 5. Navigation

**F4** opens Navigation from the cabin. Coupling, transport, surface operations and time outside the ship block this path. **B** opens the same screen and requests a preview when planning is available. Plan a new trip while docked or in a catalog orbit. Some local Earth flights allow diversion to another port at Atlas or Zenith.

| Context | Keys | Action |
| --- | --- | --- |
| Station or diversion | ← / →, ↑ / ↓ | Cycle stations, then ports. A station change selects its first port. Names and port numbers are also clickable. |
| Station route | H | Switch between automatic docking and a 20 m hold. Refresh an existing or pending preview. |
| Active port target | C | Close or reopen that port when allowed. Closing it during approach triggers a hold. |
| Local Earth trip | Y | Select one way or a return after ten minutes. Cancel an existing return. |
| Station route | O | Toggle orbit review. On a local trip this enables the route via orbit. |
| Route with adjustable parameters | T, PgUp / PgDn | Cycle duration from 80% to 160% in 20-point steps. Raise or lower the orbit offset by 25 km within 20–500 km. The visible − / + buttons use PgDn / PgUp. |
| Orbit selected in Catalog | O, T, R | O cycles the available orbit types (low, high, polar, retrograde). T cycles duration. R switches to the object's station if present. ← / → can switch to another station. |
| Route draft | B / Enter | B requests a preview. Enter requests one if needed, then starts the displayed route when ready. |
| Ready preview | Esc | Remove the preview and stay in Navigation. |
| Navigation | F4, Esc | F4 closes the planner. Esc closes it when there is no ready preview. Both return to Flight. |
| Navigation | I / Tab | Open Information / Catalog. |

## 6. Information, telescope and catalog

| Screen | Keys | Action |
| --- | --- | --- |
| Information | ↑ / ↓, ← / → | Select an article. On S-17, step through available bulletins with ← / →. |
| Information | PgUp / PgDn | Page through the observation log, five records per page. |
| Information | Enter, B, Tab | Aim the telescope, plan a trip for the article if available, or open Catalog. |
| Information | I / Esc | Return to Flight even if Information opened from Navigation. |
| Telescope from Information | ↑ / ↓, B | Change the article target or plan a trip for it. These keys have no buttons in the telescope. |
| Telescope from either source | Enter, I / Esc | Enter attempts to record an observation. I or Esc returns to the source screen. The catalog path keeps the selected target fixed. |
| Catalog | Printable characters, Backspace | Type to search, up to 50 characters. Delete the last character with Backspace. |
| Catalog | F3 | Cycle All, Star, Planet, Dwarf planet, Moon, Minor planet, Small-body satellite, Comet. |
| Catalog | ↑ / ↓, PgUp / PgDn | Move one or ten rows. |
| Catalog | Home / End | Home clears the query and category and selects the first row. End selects the last visible row. |
| Catalog tree | → / ← | Expand or go to the first child. Collapse or go to the parent. The clickable + / − symbols use these actions. |
| Filtered results | → or ← | Both clear the filters and reveal the result in the tree, then apply the tree action above. For example, ← on a moon can move straight to its parent. The button uses →. |
| Catalog | Enter | Open Telescope if the selected object can be observed. |
| Catalog | F4 / Shift+F4 | F4 selects the station if present, otherwise an orbit. Shift+F4 selects an orbit even when a station exists. Both open Navigation when planning is available. |
| Catalog | Tab / Esc | Return to the screen that opened Catalog. |

## 7. Points to review before remapping

- **Mouse only.** The previous category button (‹) calls the reverse filter step. F3 and the next button (›) advance. Shift+F3 also advances. Repeated F3 eventually reaches the previous category.
- **No dedicated key.** Main menu commands, settings, slot choices, confirmations and several HUD groups use selection. In particular, Save, Load, Language and Display have no global shortcuts.
- **Previous design decision.** The author moved language selection to Settings and save/load to the F10 menu. F2, F5 and F9 are free by design. F6–F8, F11, F12 and Delete also have no assigned game command.
- **Input priority.** HUD focus takes arrows and Enter before Flight. At orbit review, Enter can activate a HUD row instead of starting a correction. In Catalog, printable characters go to search, including I, B and Space.
- **Different return paths.** Compare Navigation → I → Esc with Navigation → Tab → Esc. The first ends in Flight, the second in Navigation. Compare F10 in Settings, slot selection and confirmation as well.
- **Different entry paths.** In Flight, F4 opens the planner and B can request a preview. In Catalog, F4 chooses a destination. In Information, B selects a destination without requesting a preview. The telescope inherits B only from Information.
- **Same key, different action.** Check P across flight phases, G across tasks, B across screens, O across route types, R in the planner and flight, and 1–4 in the hangar and flight.

**Source references** — In `src/Prlx.Game/`, see `SessionScene.cs` for screen transitions and key priority, `SessionPanel.cs` for clickable controls, `HudMenu.cs` for focus, `HudActions.cs` and `SessionHud.cs` for available commands, and `Main.cs` for the held axes. The main scene calls `BindControls(pilotOnly: true)`. The other bindings in that method belong to standalone scenes.
