# Field science and exploration

**Design proposal · 26 December 2026.** The main game already has a [ship telescope, observation log and survey route](09-onboard-information.md). The [M18–M25 roadmap](06-roadmap.md#field-science-and-exploration) extends that flight. All examples and checks below describe future work.

**Author direction.** Fly as a scientist. Choose an affiliation or work independently among other researchers. Carry compact instruments to observing sites, including Lagrange regions. Give probes at most small maneuvering thrusters. Account for travel time in both directions on an ideal spherical radio link. Use parallax to investigate a source. Support public research and private prospecting. Keep [free exploration](01-vision.md#the-pilot-as-a-scientist) available in the same save.

**Setting.** The [story begins in 2070](01-vision.md#the-pilot-as-a-scientist). In a typical survey, instruments repeat exposures, compare them with earlier observations and flag changes. The scientist decides which changes deserve a closer look and what evidence would settle the question. Keep the story year separate from the [ephemeris window](03-architecture.md#science-events-and-saves).

**Proposed starting point.** Use a telescope on Atlas and the ship's own optics. A useful test ends with the player explaining which observation they want next and why. The equipment designs, organizations, policies, example missions and delivery order are proposals.

## One flight to Mars

1. At Atlas A / D01, inspect the station telescope. Approve an ordinary Mars transfer. Offer an optional joint observation during the coast. Show both observing positions, the field and the last time to send the request.
2. Send the [M18 request](../tasks/M18.md). Keep flying. With M19, take a local exposure at the agreed time. Inspect it while the Atlas image travels back. The pilot can also use the ship telescope or advance to a selected event.
3. [Align and compare](09-onboard-information.md#compare-two-observations) both fields. One point matches a catalog prediction. A second point has several possible explanations. Ask the pilot which one the next exposure could rule out.
4. Compare a quick repeat, a later view with a larger projected baseline and a time when Earth hides the field from Atlas. Compute visibility and angles from the trajectories. A test scenario can suggest times to inspect.
5. Offer to repeat the measurement or add a [flight review](07-continuous-flight.md#observations-on-the-route). Later, allow a request to another team. Keep flying to Mars unless the pilot approves an edit at a supported review. Test both choices.
6. A later exposure may confirm a prediction or rule it out. Keep the evidence either way. When reports are available, credit the actual observers and devices.

## Request a measurement

Start with **execute on receipt** and **execute at a specified time**. Use simulation time throughout. Show the planned send time, estimated receipt, setup, exposure interval, processing, expected data return and the last safe send time. For a group, show each device and the latest expected return. Check access, calibration, pointing limits, slew time, bookings and optical visibility at the site.

Compute the send deadline from the [moving receiver](02-flight-model.md#radio-propagation) and the setup time required before acquisition. Check again at the device. If a command misses the window, return the reason and offer a retry. Require approval for another time. Send the full result only after acquisition and processing. Receipt of a command and successful acquisition are separate events.

A cancellation travels as a new packet. A future exposure may already be too close to cancel. Preserve completed observations and return the actual outcome. Show only [what has reached the pilot](09-onboard-information.md#remote-instrument-status). Save and replay the [event sequence](03-architecture.md#science-events-and-saves) including packets still in flight.

## Light-time checks

These are independent numerical cases for future tests. Use the [JPL constants](https://ssd.jpl.nasa.gov/astro_par.html) of `149,597,870,700 m` per au and `299,792,458 m/s` for light in vacuum. One au takes about `499.004783836 s`. Compute from the constants and round only the displayed elapsed time to the nearest second.

### Fixed endpoints

Assume an immediate reply and zero processing time. Hours can exceed 23.

| Range | One way | Round trip |
| --- | --- | --- |
| 1 au | 00:08:19 | 00:16:38 |
| 5 au | 00:41:35 | 01:23:10 |
| 10 au | 01:23:10 | 02:46:20 |
| 30 au | 04:09:30 | 08:19:00 |
| 40 au | 05:32:40 | 11:05:20 |
| 100 au | 13:51:40 | 27:43:21 |

### Coordinated exposures

Send all three requests at 12:00:00 for an instantaneous exposure at 18:00:00 on the same simulation day. These fixed ranges are synthetic. They are independent of the Lagrange experiment.

| Device | Range | Command received | Exposure | Data on ship |
| --- | --- | --- | --- | --- |
| VEGA | 1 au | 12:08:19 | 18:00:00 | 18:08:19 |
| DENEB | 10 au | 13:23:10 | 18:00:00 | 19:23:10 |
| POLLUX | 30 au | 16:09:30 | 18:00:00 | 22:09:30 |

At 20:00 the pilot can inspect two images. The POLLUX image is still in transit. A cancellation sent at 14:00 reaches POLLUX at about 18:09:30. Keep its 18:00 exposure.

### Receding ship

A stationary probe starts 60 light-seconds away. At `t = 0` the ship transmits and recedes at `0.01 c`. The probe receives at 60 s and replies immediately. In light-seconds, the reply travels `t − 60` to meet the ship at a range of `60 + 0.01 t` from the probe. Expect reception at `120 / 0.99 ≈ 121.212121 s` after the original request. A delivery at 120 s would be early.

## Equipment in the field

Start with an optical telescope for angular motion and an autonomous camera for changes at a site. Test a toolbox-sized carrier with a folding aperture, shield or support. Check both stowed and deployed dimensions against M17. Specify field of view, angular resolution, sensitivity, spectral band, pointing accuracy, exposure and cadence for each device. Use [Webb's folding hardware](https://science.nasa.gov/mission/webb/fact-sheet/) as a mechanical reference only.

1. Choose a device, name it and select a site. Preview access, transport, clearance and the required release or attachment state.
2. Fly there. Match the [deployment state](02-flight-model.md#instrument-deployment), release or mount the device, commission it and verify a first reading. Add installation during EVA when M16 supports it.
3. Schedule work and depart. Use the ship telescope to provide a missing viewpoint. Leave a camera on the surface to record the ship's ascent.
4. Return after a long flight. Approach the [actual instrument](07-continuous-flight.md#science-destinations), service it, recover it or deploy it again. Renaming and transport preserve its ID, calibration history and links to earlier observations.

| Later instrument | Question for the pilot |
| --- | --- |
| Infrared telescope | Does the visible source have a faint or cold counterpart? |
| Radio telescope | Does a second receiver detect the signal at the predicted time? |
| Spectrometer | Which materials fit the spectrum? |
| Magnetometer | Does the field change on successive passes? |
| Gravimeter or trajectory experiment | Does the measured acceleration support the mass estimate? |
| Radiation detector | How does exposure vary around the orbit? |
| Seismic station | Did two sites record the same disturbance? |
| Geological probe | Does a sample support the orbital survey? |

## Campaigns and archives

Propose editable templates for repeated observations and local triggers. Use [stored spacecraft commands](https://science.nasa.gov/learn/basics-of-space-flight/chapter11-1/) as a reference. A later option is a bounded deterministic rule language with the same actions. A pilot can complete a survey using templates alone.

**Neptune example.** Run for 180 simulation days within the available data window. Observe a field every 15 minutes. Retain the metadata and a rolling buffer of raw frames. On a moving source without a match, preserve adjacent frames, increase cadence within device limits and send an alert with measurements. Track until canceled, lost or the program ends. Record gaps and the reason for stopping. Preview task priority, conflicting exposures, slew time, retention and expiry. Run the program while the pilot flies elsewhere.

**A 200 ms flash.** A request sent after seeing the flash cannot overtake the same light front. Estimate its arrival interval at each receiver. Search existing recordings for the field, sensor band, integration time and cadence. An image every 15 minutes cannot reliably resolve this light curve. A high-rate recorder may have captured it. A preservation request must arrive before overwrite. Test one saved segment and one expired segment. Distinguish an overwritten record from an observation with no detection.

## Affiliation and other researchers

In **New game**, choose ESA, NASA, POLSA, Asterion, Tethys or Independent in the [hangar](../tasks/M17.md#finishes-and-lights). The ship shows the selected paint and markings. Each save records the choice.

For M23, let players compare policies, available instruments and starting resources before choosing. Keep the same flight controls, navigation, basic research tools and optional investigation for everyone.

These are examples of fictional future programs. The roster and specialties are open.

| Choice | Opportunity | Constraint |
| --- | --- | --- |
| NASA | Planetary expeditions and astrophysics | Several teams share distant instruments |
| ESA | Astrometry from coordinated observatories | Reserve observing time |
| POLSA · Polish Space Agency | Compact autonomous instruments | Calibrate experimental hardware |
| JAXA | Comets, asteroids and sample return | Bring samples back for laboratory comparison |
| SpaceX or a fictional infrastructure operator | Survey settlement sites | Assess terrain, communications and access |
| Private prospecting company | Characterize metal-rich asteroids | Consider competing claims and publication embargoes |
| Independent scientist | Choose projects and partners freely | Arrange access to external devices and archives |

Start with a few scheduled teams. Give each researcher a persistent identity, affiliation, location, instruments, timetable, investigations and publication history. Recognize a ship by its callsign at a station and its team in a later report. Apply the same geometry, signal delays, access rules and evidence requirements to all participants. Research quality and useful contributions earn recognition.

A team may ask to use the player's telescope, offer a complementary observation, discover a source first, repeat a test or dispute a fit. Either side may request an archive segment, ask about its purpose, propose joint credit, exchange data for a survey or decline. Leave other ways to obtain evidence. Use the [report history](09-onboard-information.md#reports-and-credit) to explain conflicting claims.

### Private prospecting

Test a possible gold or platinum deposit. Use spectra to select a candidate, survey it at close range and collect a sample or run a local assay. Revise the claim. Show composition, estimated abundance, uncertainty and economic value separately. Test one false lead and one site worth another visit. The first experiment ends with a scientific assessment. Extraction and markets stay outside this scope.

## Decisions for review

- Which organizations should appear first? Which access and publication policies distinguish them?
- Which [body pairs and trajectory families](04-sky-and-gates.md#lagrange-regions) have sufficient coverage? How much station keeping should the pilot manage?
- Should bodies block radio transmissions? Which recordings survive automatically, for how long and who can request them?
- How should detection, confirmation, submission and publication divide credit? Can a player keep a discovery private? What changes after disclosure?
- Can light, radio or telemetry cross an active connection? Which geometry would permit it? What happens to packets in flight when a ship crosses? Keep this separate from ordinary radio propagation.
