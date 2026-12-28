# Flight HUD

The left column stays in the same position when you change cameras, leave the ship or board again. Point to an icon to read its name. Click it to open the corresponding panel or list. Click the icon again or click outside the list to close it. The closing click only closes the list.

On the keyboard, use **Tab** or **Shift+Tab** to move between icons. Use **↑ / ↓** to move within a group and **Enter** to select an item. **Esc** returns focus to the icon. Press **Esc** again to return to flight. **→** opens a group and **←** collapses a list. A new **Tab** or **Shift+Tab** closes the list and moves to the next or previous icon.

Hovering only highlights the icon. With keyboard focus or an open list, the [session input handler](../src/Prlx.Game/SessionInput.cs) suspends all manual axes. Active assistance or guidance continues while the clock runs. **Space**, **F1** and **F10** remain available. Release and press a flight key again to use it after a panel, pause or window focus change.

| Icon | What you can do |
| --- | --- |
| Mission | Expand the current task. The flag is white when there is no task. |
| Navigation | Open the flight planner with **F4**. A change of destination leaves the current berth on the display. |
| Operations | Check the available commands. At the 20 m hold, open this list to see the lateral offset, drift, axis error and roll. |
| Information | Open **I** for reports, the telescope and the observation log. |
| Cameras | Select a view with **1–5**, request an Atlas image with **Alt+3**, cycle hull cameras with **Alt+4** or check the destination with **Alt+5**. |
| Time | Pause or resume with **Space** and change the flight speed with **Z / X**. Read the elapsed time, system and ship model here. |
| Menu | Open **F1** for help or **F10** for the game menu. If you open the menu during a pause, the flight stays paused when you close it. |

## What changes during flight

The upper right shows the story date and time and the elapsed simulation time. Both advance together. The second row counts hours across days, for example `125h20'10"`. The stopwatch and [time multiplier](../README.md#time-acceleration) appear only above ×1. They turn amber during a pause. The save slot shows real time spent playing.

**Space** pauses or resumes the clock. The pause label appears at the center of the view. At a station, the lower left shows the occupied berth. Open **Operations** or press **G** to start a spacewalk.

The top row identifies the image source and the subject. **Destination** appears during an active route or a scheduled departure. After orbit insertion or touchdown, read the current body at the lower left. To check the mouse controls for a hull camera, open **Cameras** while that camera is active.

In free flight the bottom row shows the control mode and **Reference frame**. The [manual controller](02-flight-model.md#manual-flight-assistance) uses the nearest station within 20 km for stabilization and motion readings. Outside this range it uses free fall with fixed ecliptic axes. Select a destination with **F4** independently of this reference.

Read the signed forward speed, total drift and angular speed in this frame. A negative forward speed means the ship moves aft. **V** adds a separate measurement relative to the selected port. During a manual approach the mode, reference and forward speed move to the right of the docking readings. An amber prompt shows the active key and direction during the two-second stop at zero speed.

Follow the [Atlas to Zenith procedure](../README.md#fly-between-earth-stations). Select **H** before departure. At the [20 m hold](m17-zenith.png), check the gap and closing speed at the lower left. **Enter** continues docking at an open port. During final approach the extra alignment readings appear automatically. An unsafe approach shows the cause and the applicable limit. During [capture and release](m17-latches.png) the HUD shows the connected port, latch travel, gap in millimetres and hatch opening. After docking, cameras **1** and **2** show the latch position beside the occupied berth. In the cockpit (**1**), the reticle disappears at capture and returns after the six-second release. The docking camera (**2**) keeps its alignment reticle while the clock runs.

During a [manual descent](../README.md#follow-a-landing-on-the-moon-or-mars) read the clearance below the first gear foot that can touch the ground. The two drift values are positive for motion toward the nose and to starboard. Use **S** to brake forward drift and **A** to brake drift to starboard. The motion readings turn red below 25 m if a contact limit is exceeded. The destination stays visible. The countdown returns when guidance has a new arrival time.

On a [Mars surface walk](../README.md#plan-a-flight-to-mars), follow the distance to the sample. In a spacewalk, follow the distance to the nozzle. **G** appears when the simulation accepts an interaction. After collection or inspection, the objective changes to a return to the ship. Boarding clears the task. Loading a save restores the current task from the same flight state.

| Camera selection | Task details on Mars |
| --- | --- |
| [![Station camera selected in the list](hud-cameras.png)](hud-cameras.png) | [![Surface task, next step and distance to the sample](hud-mission.png)](hud-mission.png) |

## Before and after

Both historical captures use a pre-M17 game at Atlas A / D01, tick 0, camera **3**, paused at 1920 × 1080. Select either image for the full view.

| Before (`2fb7728`) | HUD before M17 |
| --- | --- |
| [![Previous station view with the header, port labels and command bar](hud-before.png)](hud-before.png) | [![Same station view with the seven icons, berth and pause commands](hud-atlas.png)](hud-atlas.png) |

The two initial checkpoint files were byte identical. For a second pair of captures, the test hid the HUD canvas layer and saved the viewport again. The two world images were byte identical. Both PNG files had SHA-256 `7a4f2dc0ddfcdfc487870d18e8499ded5a5ea802314f59e701549570a7d4272c`. This check covers the frame above on the same renderer. See [test coverage and limits](../STATUS.md#2026-12-26--flight-hud).

## Client files

- [HudMenu.cs](../src/Prlx.Game/HudMenu.cs) draws the icons, lists and task text. It handles pointer and keyboard focus.
- [HudActions.cs](../src/Prlx.Game/HudActions.cs) selects commands for the current state. [SessionInput.cs](../src/Prlx.Game/SessionInput.cs) routes the same commands from the keyboard and HUD.
- [SessionHud.cs](../src/Prlx.Game/SessionHud.cs) draws the target marker, readings, warnings and shortcuts. [SessionPanel.cs](../src/Prlx.Game/SessionPanel.cs) separates HUD input from the other panels.
- [Prlx.Game.csproj](../src/Prlx.Game/Prlx.Game.csproj) embeds the [seven SVG files](../assets/hud/). [en.po](../src/Prlx.Game/en.po) and [pl.po](../src/Prlx.Game/pl.po) supply the labels.
