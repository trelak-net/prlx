# Cockpit audio

**In the main game.** Ten recordings from the [cockpit sample](../THIRD_PARTY.md#cockpit-sound) supply six continuous sounds and four short signals. The mixer follows flight commands. It lowers engine noise during an approach warning. The pilot can adjust master, fans, engines and alerts separately in Settings. The following listening guide describes the 43 s sample and the design targets for [continuous flight](07-continuous-flight.md).

## What the pilot hears

| Sample time | Source | Sound and behavior |
| --- | --- | --- |
| 0 s | Life support | Quiet circulation fans, air in two ducts and a lower pump hum. Continue through docking, planning and coast. |
| 5 s | Upcoming route event | Two soft, spaced pulses. Show the next action, target and countdown. |
| 7 s | Main engines | Low sustained vibration from the stern. Increase the rumble with thrust and let it decay after cutoff. |
| 14 s | Pilot review | One longer tone when the ship reaches the requested review orbit. Show the measured result and the proposal. |
| 16 s | Forward braking jets | A valve opens, followed by a hollow rush through the forward structure. A short clunk ends the burn. |
| 20 s | Maneuvering jets | Short valve clicks and air pulses. Give the left and right banks slightly different positions in the stereo field. |
| 23 s | Unsafe approach | Three short pulses. Identify the failed check, measurement, limit and corrective action. |
| 26 s | Immediate danger | Rapid alternating pulses during braking. Reduce the engine and fan levels while the alarm sounds. |
| 31 s | Suit jets | Short light gas bursts close to the helmet. Replace the cabin fans with the suit circulator on exit. |
| 35 s | Lander engine | A rough, pulsing vibration under the floor. Follow throttle changes down to cutoff. |

Keep the listener with the pilot. The pilot hears vibration through the vehicle and its air. Selecting a station camera or telescope keeps the same sound. A distant ship in vacuum is silent. Boarding changes the listening position.

## Match the engines to the flight

Use the applied force and torque after the simulation limits them. Share the nozzle selection and levels between [the ship model](../src/Prlx.Game/Models.cs), [plumes](../src/Prlx.Game/Thrusters.cs) and sound. Calculate them even when the camera hides the ship. A braking maneuver after a turn can use the main engines. Play the sound of the hardware that fires. Use the same rule for manual flight, assist and autopilot.

Start a valve sound once per firing. Hold the sustained part while thrust continues. Keep short pulses between rendered frames audible and combine simultaneous nozzles by bank. Smooth small command changes. Coasting at high speed with zero thrust leaves only the onboard systems. Use the active vehicle to select the suit or lander sounds in M12.

## Route and approach alerts

- Announce the next approved burn, correction, orbit change, braking point, review or final approach. The clock follows the selected [time mode](../README.md#time-acceleration). Announce the event once when 10 seconds remain. For a shorter interval, announce as soon as the event becomes next. Group adjacent actions in one maneuver. Keep the flight running through routine milestones.
- Check every crossed event tick, including at high time acceleration. Track the leg, action, occurrence and cue in the save. Discard superseded events on approval of an edit. Preserve notices for unchanged events. A draft, a timeline preview and a reload must never replay past cues.
- During final closure, predict the port crossing with the active commands. Warn if the forecast shows a failed capture within 10 s. Warn immediately if the target port becomes unavailable. A sample message reads **Closing speed 0.34 m/s. Limit 0.25 m/s. Brake.** Keep all failed checks visible.
- Evaluate the same [limits](../reference/m1.json) as the [contact check](../src/Prlx.Simulation/Docking.cs). Closing speed must be positive and at most 0.25 m/s. The maxima are 0.25 m lateral offset, 0.05 m/s drift, 3° axis error, 5° roll error and 1°/s relative spin. The physical crossing determines capture. A 0.50 m offset at 20 m with time to align, a safe hold and an outward departure are quiet.
- Escalate immediately for a predicted hull impact or insufficient stopping clearance, including at an unselected station. Give danger priority over approach cautions, then reviews and routine notices. Keep the text of simultaneous events. Acknowledge silences the current reminder. A more severe hazard sounds immediately.
- Play a caution on entry. Repeat after 5 s of real time only while the risk persists and the pilot has yet to acknowledge it. Clear the repeat on recovery, retreat or contact. Re-arm after 1 s of safe flight or a new attempt. During pause, finish the current signal and suspend reminders. Resume with the current condition.

## Station traffic and field work

**Planned listening checks for M15, M18 and M24.** On the Moon and Mars, follow the drive through final descent. At shutdown the cabin becomes quiet enough to hear the fans, pumps and life support. Preserve the listening position across camera changes. Check the transition again on a surface camera recording without adding exterior engine sound through vacuum.

At Atlas, let one berth load cargo while a freighter departs another and a science vessel requests clearance. Generate short calls from the actual traffic and its callsigns. Deliver a matching localized caption when each message reaches the pilot. As inhabited sites grow farther apart, reduce traffic and routine chatter. Keep the onboard systems audible. Future discoveries or a new observatory may change where teams travel.

Announce a [remote result](09-onboard-information.md#remote-instrument-status) only on receipt. Group routine messages at high time acceleration and defer them during flight warnings. Repeat the flight muted. Verify that captions, the log, visible warnings and the next action convey the same information.

## Client and acceptance

Keep the event tick and measurements in the simulation. Mix audio in the client at normal playback speed at every time scale. Provide master mute and separate levels for life support, propulsion and alerts. Mirror each alert on the flight display and in the log in the selected language. Acknowledgment affects sound only.

In [M10](../tasks/M10.md), compare the same trip at ×1 and ×100, then muted. Check identical physics and event order. Change cameras during thrust, save and reload at a review, and replace a pending burn. Check the three M1 approaches for alignment, drift and excessive speed. Test recovery, a second attempt and an urgent alarm over engine noise. Check the mix in stereo and mono and listen through several fan loop boundaries. Test the suit transition and lander throttle separately in M12.
