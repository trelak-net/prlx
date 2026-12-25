# Onboard encyclopedia and news

**In the main game.** Press **I** during flight or from [Navigation](07-continuous-flight.md#one-navigation-panel). Select an article with **↑ / ↓**. The S-17 reports appear at 35, 140 and 320 seconds. Use **← / →** to read the sequence. **Tab** opens the [offline catalog](../THIRD_PARTY.md#solar-system-directory). **Enter** opens the telescope and records a measurement. **PgUp / PgDn** scroll the observation log. The design below includes proposed filters and follow controls.

## From a bulletin to an observation

1. **News** shows dated reports with a source, headline, short summary and unread marker. Filter by topic, system or followed object. Group later reports with the original story. Let the pilot follow a story or save it for later.
2. **Encyclopedia** opens the current entry for the object in a report. Include a short description, host system, orbit, physical properties, discovery status, sources, recent changes and related objects. Link to reports and the pilot's observations. Search names, designations and aliases in either interface language.
3. **Locate** shows the object or its search area on the map. **Observe** points the telescope from the current vehicle and shows the visibility window. If only a direction is known, show that direction and its uncertainty. A sky observation can be useful years before a rendezvous is feasible.
4. **Plan visit** creates a draft when there is a trajectory solution, a reachable destination and sufficient data coverage. Show the missing condition otherwise. Only approval can replace the active route. **Back** restores the article, filter and scroll position.

Use one object ID across the entry, reports, star field, map and flight log. A discovery about a planet can update the entry for its host star. Keep the report as it appeared on its publication date. Show later corrections alongside it.

## Example news sequence

These are fictional reports for a test system. The first M10 trial can deliver all three during one local flight with a short test schedule.

| Bulletin | Example headline | Change in the encyclopedia |
| --- | --- | --- |
| 1 | **Repeated dips in the light of survey star S-17** | Open a candidate entry. Link the light curve and the host star. Mark the period as uncertain. |
| 2 | **A second observatory records a transit at S-17** | Add the new observation and a revised period of 18.4 days. Offer the next observing window. |
| 3 | **Survey team confirms planet S-17 b** | Update the same entry to confirmed. Retain the candidate designation as an alias and link both earlier reports. |

Include independent reports from other systems between updates. A later report can revise an orbit, rule out a candidate or announce a moon. An observation made aboard the ship belongs to the pilot's log. A report from an observatory has its own source and publication time.

For a real catalog entry, use the [55 Cnc e extract](../src/Prlx.Simulation/55-cnc-e.json) as a test. Keep its solution, revision and uncertainty. Apply the [data labels](04-sky-and-gates.md#data-provenance) to each value. Distinguish published results, calculated quantities and fictional game data. A catalog import date and a discovery date are separate fields.

## The Kuiper belt report

In the game, the first K-27 report appears at 600 s. Observe from two positions at least 100 km and 60 s apart. The solver transforms the measured directions into the frame of the provisional circular orbit. It checks parallax, positive ranges, the distance between the rays, the fitted radius and the distance from the orbital plane. A poor fit retains another observation for a later attempt. A valid fit adds the survey station to Navigation. Dock there and press **G** to inspect the site.

Introduce the mystery among routine discoveries after the flight has begun. Use a release event in the story data. Keep the timing, orbital elements and nature of the object configurable. The following text is an example of a fictional report.

> **Outer Solar System Survey • Unidentified object in the Kuiper belt**
>
> A survey team has matched a faint moving source in three sets of images. The preliminary orbit around the Sun has a semimajor axis of about 44 au and an inclination of 6° to the ecliptic. The object has no match in the survey catalog. The team has published a search area for the next observing window.

- **First report.** Create a provisional designation and a dated orbital fit with a reference frame and uncertainty. Show a band of possible paths and a patch of sky at the selected time. The two example numbers alone cannot fix a position. The actual fit needs an epoch, size, eccentricity, plane, orientation of perihelion and phase, or an equivalent state vector.
- **Follow-up.** A second bulletin adds an older image or a new sighting. Update the fit, retain the previous prediction and show how the search area changed. If the pilot already made a matching observation, link it to the report.
- **Investigation.** Offer a telescope observation from the current orbit. Save time, observer position, direction and measurement uncertainty. Compare independent observations taken from different positions. Show residuals and ask for another observation if the fit is ambiguous. Permit a survey route only after checking position uncertainty, transfer duration, braking and data coverage.
- **Identification.** Keep the public designation until the evidence supports an identification. Keep the object independent of the existing Phobos exercise. Its identity and connection to the story remain open.

Apply discovery permissions before indexing articles, aliases, related links, maps and notifications. A fresh game must keep the Solar System gate, its coordinates and any undiscovered connections out of all these views. Knowledge of a star or a planet alone grants no passage.

## Delivery and checks

Use a versioned offline catalog and an ordered feed in the session. Store stable IDs for the report, object, source and revision, plus observation, publication and onboard receipt times. Deliver eligible reports once when the live clock crosses their receipt tick. Include the event history, read state, followed stories and unlocked information in the game save. Opening a preview must leave the feed unchanged.

Show a quiet unread count. During fast flight, group arrivals into one summary. Defer banners during approach, landing, reviews or alarms. Keep [flight alerts](08-cockpit-audio.md) audible and the controls available. News leaves time scale and autopilot unchanged. Translate headlines, summaries, units and status labels in the client. A language change keeps the same article open.

| Stage | Acceptance check |
| --- | --- |
| M10 | Deliver the three reports at ×1 and ×100. Reload before and after the second report. Check order, read state, aliases and a single updated entry. Browse it in Polish and English during automatic flight. Retain the assigned berth and route. |
| M12 | Open a report, aim the telescope, save an observation and return to the same entry. Verify the observer, time and target against the flight log. |
| Before M14 | Search a fresh save for undisclosed objects. Check suggestions, news counts and map markers too. Release the Kuiper belt report and verify that the search area narrows with new evidence. Repeat after loading a save and after independent discovery by the pilot. |
| M14 | Visit another system. Keep earlier reports, observation dates and source records. Resolve the map and sky directions from the new observer. |
