# Astronomy and transit

## Data provenance

Store the value, unit, epoch, frame, source, release and uncertainty where relevant. A catalog field can stay unknown while a separate gameplay field supplies a plausible value.

| Label | Meaning | Example |
| --- | --- | --- |
| `OBSERVED` | A published measurement or fitted catalog value. Retain the method and uncertainty. | Transit period. |
| `DERIVED` | Our calculation from stated inputs and assumptions. | Circular orbit radius from period and GM. |
| `GENERATED` | A fictional choice, fixed by an author or deterministic model. | Unknown inclination, surface relief or an additional moon. |

Do not silently treat minimum mass as true mass. Keep alternative parameter solutions separate. Key deterministic generation by stable system ID, body ID, layer, seed and generator version. Visit order, process hash randomization and threading must not change a world. Updating a catalog for a new game should never move an existing save's station.

## Astronomy pipeline

1. **M1** uses a controlled Earth and a synthetic epoch. Avoid a calendar date suggesting measured ephemerides.
2. **Earth and Moon.** Use local [NAIF SPICE](https://naif.jpl.nasa.gov/naif/spiceconcept.html) data for trajectories (SPK), orientation and body constants (PCK), frame definitions and time conversion (LSK). Record date coverage, versions and checksums. Use geometric states for dynamics. Apply light-time and aberration models in the observation path. See [SPICE time](https://naif.jpl.nasa.gov/pub/naif/toolkit_docs/C/req/time.html) and [observation corrections](https://naif.jpl.nasa.gov/pub/naif/toolkit_docs/C/req/abcorr.html).
3. **Cross-check.** Select five dates inside coverage. Compare vectors with [JPL Horizons](https://ssd.jpl.nasa.gov/horizons/manual.html) using the same target, center, frame, reference plane, epoch, ephemeris version where available, units and geometric correction setting. Report component errors, vector norms and interpolation error between sample times. Show gaps instead of silently extrapolating.
4. **Stars.** Consider [Hipparcos](https://hipparcos-tools.cosmos.esa.int/pstex/sect2_01.pdf) for bright stars and [Gaia](https://gea.esac.esa.int/archive/documentation/GDR4/index.html) for depth. Cross-match IDs, remove duplicates, propagate to a common epoch and reconcile photometric bands. For poor or negative parallaxes, prefer a sourced distance estimate or keep an uncertain direction-only entry.
5. **Exoplanets.** Obtain a coherent subset via [NASA Exoplanet Archive TAP](https://exoplanetarchive.ipac.caltech.edu/docs/TAP/usingTAP.html), such as the default solutions from `ps`. Keep a versioned offline extract and separate candidates from confirmed planets.

Prepare data ahead of flight. Record the applicable terms and attribution for each source. Keep bulk archives outside the repository. Flight should continue offline.

### Solar System catalog checks

The [2026-12-25 index](../THIRD_PARTY.md#solar-system-directory) contains 14,359 imported entries and 11 entries from the primary flight model. The importer checks duplicate keys and input counts. The following counts describe the cached release.

| Check | Result |
| --- | --- |
| Planetary satellites other than the Moon | 460 discovery records, 459 matched periods. The mean element table has two epochs for Puck. Use the later one. S/2009 S1 has no matching orbit in that table. |
| Small-body satellites | 499 confirmed companions of 481 primaries. 346 of these primaries fall outside the minor planet selection. Their names stay in the satellite entries. 415 companions have no period in the source response. |
| Minor planets | 240 supplied diameters of at least 100 km. For 24 entries the numeric uncertainty interval spans 100 km. 8,753 records have no supplied diameter. |
| Comets | 4,099 entries. The source supplies 105 diameters, all below 100 km. The remaining 3,994 sizes need separate review. |
| Telescope | 9,300 minor planets and 1,811 comets have the elliptic elements used by the pointing model. Period and semimajor axis alone permit a directory entry. Accurate pointing needs a complete state or a suitable set of elements. |

The game groups the two sets of identifiers for Pluto and its five moons. The catalog tree shows 14,364 selectable entries from 14,370 records. The Pluto system uses the planetary trajectories. Search accepts the designations from either table.

The [telescope](../README.md#fly-to-deimos) tests the line from the ship to the target center against the spheres of these 14,364 bodies. The first surface on this line determines the foreground body and the recording decision. Each observation tick uses one set of positions. The telescope can reuse them when the pilot selects another target at the same tick. This test includes estimated CSOC orbits and radii.

### Orbit estimates in the flight planner

The model uses approximate equatorial diameters from [NASA Science](../THIRD_PARTY.md#solar-system-directory) for Eris, Haumea and Makemake. The SBDB diameter fields remain empty. For example, the Eris entry shows NASA for the diameter and CSOC for the estimated mass.

The catalog and planner label generated values with **CSOC**, the in-game Copernicus Space Objects Catalogue. The simulation keeps those values separate from the JPL fields. A missing diameter remains missing in the source record. The CSOC model uses nominal radii of 0.3 km for small-body companions, 1.5 km for other satellites, 50 km for minor planets and 2 km for comets. Where GM is unavailable, the model uses a spherical body with a density of 550 kg/m³ for comets or 1,800 kg/m³ for other bodies.

The model uses circular motion for planetary satellites with a mean period and semimajor axis. It uses the available epoch, angles and Laplace pole. Equatorial elements use the J2000 equator as an approximation. Phobos retains the survey model. Incomplete and non-elliptic heliocentric records use a repeatable CSOC orbit for gameplay. Small-body companions use their parent when available, otherwise a shared CSOC trajectory for the parent designation. Telescope pointing requires a supported direction. The planner can use CSOC data even when pointing is unavailable.

The ship follows a circular orbit relative to its host after insertion. Inclination and sense of motion refer to the ecliptic. This approximation omits perturbations by nearby bodies. The planner samples each candidate trajectory for clearance and drive limits. The selected transfer duration can increase if the first candidate fails these checks.

For each [planned catalog release](06-roadmap.md#solar-system-catalog), record the source revisions and extraction date. Compare the imported bodies with the source lists by stable ID. Keep the report with the release.

- Use the [NASA planet list](https://science.nasa.gov/solar-system/planets/) for planets and dwarf planets. Include Earth's Moon explicitly. Combine the JPL lists of [planetary satellites and Pluto's moons](https://ssd.jpl.nasa.gov/sats/discovery.html) and [small-body satellites](https://ssd.jpl.nasa.gov/sb/sats.html). Preserve confirmation status and link each satellite to its parent.
- Query the [JPL Small-Body Database](https://ssd-api.jpl.nasa.gov/doc/sbdb_query.html) for designations, orbits, effective diameters and uncertainties. Convert km to m on import. Check estimates that overlap the size threshold. Keep missing diameters unknown and review other published size estimates for those bodies. Report unresolved cases separately.
- Merge aliases and duplicate records. For example, a search for Ceres by name or number must open the same entry in the asteroid belt and the dwarf planet list. Check the link from Pluto to Charon and back. Verify that changing the interface language preserves the selected body.
- Report missing entries, duplicates, unresolved parent IDs and limits on trajectory coverage. Keep the catalog revision with the save. Verify that a catalog update leaves existing flights and discoveries intact.

### Building a recognizable sky

For right ascension α, declination δ and distance D, the Sun-relative position is `D (cos δ cos α, cos δ sin α, sin δ)`. Convert angles to radians first. After epoch adjustment, subtract the observer position and then normalize. For constant intrinsic luminosity and negligible extinction change, `m₂ = m₁ + 5 log₁₀(D₂/D₁)`. Include the Sun when visiting other systems, and suppress duplicate rendering of local stars.

Within a system the naked-eye distant backdrop can be cached. Telescopes need more precise directions. Distinguish diffuse Milky Way light and dust from individual sources to avoid double counting. Earth-orbit checks should recover Cassiopeia, Orion's Belt and Sirius at a fixed camera orientation. Near Alpha Centauri A/B, the Sun appears by Cassiopeia and Sirius appears much closer to Betelgeuse. See the [qualitative comparison](https://www.constellation-guide.com/alpha-centauri/).

## Apparent directions and parallax

**Planned observation model for M18–M19.** Record three epochs. Light leaves the target at `tEmit`. The instrument receives it at `tObs`. The [data packet](02-flight-model.md#radio-propagation) reaches the scientist later. For a point sample solve for the earlier target state in a common inertial frame.

```text
norm(target(tEmit) − instrument(tObs)) = c (tObs − tEmit)
```

Normalize this displacement to get the light-time corrected direction. For a finite exposure, store the start, end and observer state. Propose the midpoint as the reference for a short exposure. Integrate over the interval when motion matters. Record whether the model includes stellar aberration and label any approximations. Retain geometric states for flight dynamics. See the [NAIF reception and transmission conventions](https://naif.jpl.nasa.gov/pub/naif/toolkit_docs/C/cspice/spkezr_c.html).

Simultaneous exposures can sample different moments of a moving target's history. To observe one emission event, predict the exposure time at each site from a candidate trajectory and its uncertainty. For an unknown source, test each hypothesis against the available evidence.

For observer separation `B` and unit sight line `u`, use `B⊥ = B − (B · u) u`. For a stationary distant source, the first-order angular displacement in radians is `norm(B⊥) / distance`. A long baseline parallel to the sight line gives little parallax. Model target motion between samples before fitting an orbit. Compare with the [New Horizons and Earth observations](https://www.nasa.gov/solar-system/nasas-new-horizons-conducts-the-first-interstellar-parallax-experiment/).

**Optional image check.** Use two registered synthetic fields 16 arcminutes wide with a transverse separation of 1,200,000 km. A catalog source shifts about 163 arcseconds. A second source shifts 42 arcseconds. The stationary small-angle estimate for the second source is about 39.4 au. A short arc can still admit multiple orbits. Keep this example independent of any story object.

### Evidence available to the pilot

Keep published measurements, derived results, [CSOC estimates](#orbit-estimates-in-the-flight-planner), other generated world parameters and the pilot's measurements distinct. Apply the [provenance fields](#data-provenance) and keep the method and version for each value. A parameter used to simulate motion may still be unknown to the observer. Use only accessible evidence in a fit, an explanation or a proposed rendezvous. Apply discovery permissions before populating search, filters, route errors, achievements, save labels, help and bulletins.

## Lagrange regions

**Planned for M21.** Identify a reference by primary, secondary and point. Use a frame centered at the pair's barycenter. Set +X from primary to secondary, +Z along their relative orbital angular momentum and +Y to complete the right-handed frame. Show L1–L5 in that rotating frame. Transform position and velocity to the flight frame at the arrival epoch.

For the first trial assess Sun–Earth and Earth–Moon. Then assess Sun–Mars, Mars–Phobos, Jupiter–Europa, Saturn–Titan and other suitable catalog pairs. Check masses, separation, orbital data, model validity, clearance and date coverage. Explain which condition prevents a visit. Keep the mathematical reference, a flight trajectory near it and a device's propagated state distinct in [Navigation](07-continuous-flight.md#science-destinations).

In the circular restricted three-body model L1, L2 and L3 are unstable. Evaluate halo or Lissajous trajectories near L1 and L2 with explicit correction maneuvers. Check the mass ratio for L4 and L5 and assess perturbations before assuming stability. Label idealized trajectories and show the corrections needed for maintained ones. See [NASA on Lagrange points](https://science.nasa.gov/resource/what-is-a-lagrange-point/) and [ESA on orbit families](https://www.esa.int/articles/about-us/directorates/space-transportation/types-of-orbits).

**Reference check.** Use a circular Sun–Earth separation of 1 au. L4 leads Earth by 60° and L5 trails by 60°. Both lie 1 au from Earth. Their separation is `√3 au`, about 259.1 million km. Compare equal-distance targets along and perpendicular to this baseline. Check the [projected separation](#apparent-directions-and-parallax) for both fields.

## Gate operation

One gate per connected system. Equal mass is a construction property. The relative velocity rule separately explains why the ship emerges near the destination orbit. Keep the mass configurable. The first demonstration can neglect the structure's own gravity.

**Proposed sequence.** Discover, contact, select a known destination, confirm outgoing clearance, open, occupy, release. Allow cancellation before entry. Reserve both ends of a crossing until the entire hull exits or backs out. Prevent a shutdown while occupied. Predict the post-transit trajectory before entry.

### Solar System gate geometry

The [M14 design](06-roadmap.md#player-requests) specifies a circular gate with a **2,000 m outer diameter**. A section through the rim in the radial and axial directions is a **100 m square**. The opening is **1,800 m in diameter**.

![Front view and axial section of the gate with a centered test cylinder at the same scale](gate-clearance.svg)

Use the gate center as the origin and local Z as the passage axis. The rim occupies radii from 900 to 1,000 m and extends from −50 to +50 m along Z. The transfer plane is at Z = 0. Use the same dimensions for the mesh, telescope, occultation profiles and collision checks. A face-on scan through the center of the closed ring should show two 100 m bands separated by 1,800 m of clear space.

Keep the gate hidden from the catalog and map until discovery. Its location and mass remain open. The [Kuiper belt report](09-onboard-information.md#the-kuiper-belt-report) leaves the identity of the reported object open.

### Large object transit

In the shared game, inspect the site before selecting a connected station. **B** previews the crossing and **Enter** starts the flight. Repeat at the other station to return. The log travels with the ship.

At either connected station press **J** to send a 1.6 km diameter, 3 km long test freighter. The camera shows the opening and the progress panel shows the fraction through the plane. Press **J** to brake, **J** again to continue or **K** to withdraw. The clearance check includes the end caps, axial offset, tilt and rim depth. The simulation blocks disconnection while the volume intersects the rim slab. The transit state is part of the manual save.

An object can be longer than the gate diameter. Before entry, predict the path of the entire hull, including protrusions, lateral drift and rotation relative to each moving gate. Check the sections that pass through the full depth of both rims. Show the minimum predicted clearance and flag any contact before authorizing transit. Keep both ends reserved until the last part clears the exit face or withdraws past the entrance face.

Use **1,600 m in diameter** as an example of a medium-sized object. The test cylinder in the drawing is **3,000 m long**. Its length is a test parameter. Repeat the checks with longer objects and wider hulls.

- Align the cylinder with the passage axis and center it. Verify 100 m radial clearance. Offset the axis by 100 m and verify contact. Repeat with a tilted object whose leading end fits but whose trailing end would strike the rim.
- At a constant relative speed of 2 m/s, the cylinder takes 1,500 s to cross the transfer plane and 1,550 s to clear the full 100 m depth. Check that the gate stays open for the entire transit.
- Stop halfway, save, reload and reverse. Keep one object identity across both views and prevent shutdown while any part occupies the passage. Repeat with a blocked exit.

### Transform

At one epoch use orthonormal right-handed passage bases A and B. Use local +Z along the direction of travel at both ends. If models both use outward normals, rotate the entrance basis by π around a transverse axis. Flipping only the normal would mirror the hull. The map `R = B Aᵀ` has determinant +1.

Let `a, b` be gate centers, `v_A, v_B` their linear velocities and `Ω_A, Ω_B` their angular velocities in the respective inertial frames. Use local differences. Never subtract two galaxy-scale floating-point positions for contact.

```text
d  = p − a
d' = R d
p' = b + d'
v' = v_B + Ω_B × d' + R (v − v_A − Ω_A × d)
Q' = R Q
ω'_world = Ω_B + R (ω_world − Ω_A)
```

Q here is a rotation matrix. Quaternion composition is equivalent. At the gate centers the velocity becomes `v_B + R (v − v_A)`. Enter at 2 m/s relative to the aperture and leave at 2 m/s relative to its counterpart. A small velocity difference can still create orbital drift over time.

### Later engineering checks

- A→B→A at a fixed instant restores pose, linear velocity and angular velocity even off center and with rotating gates. Verify handedness.
- Apply the same transform to the portal camera. Correctly aligned gates can show Sirius twice, once outside the aperture and once through it. Clip at the plane and limit recursion.
- A 100 m hull moving axially at a steady 2 m/s takes 50 seconds to clear the plane, while each section crosses instantly. The forward feed can see the destination while the rear camera still sees the departure system.
- For a first approximation switch the authoritative frame once as the center crosses. Show one physical identity in two clipped views. This omits stresses from simultaneous gravitational fields. Test stopping, reversing, crossing again and a blocked exit.
