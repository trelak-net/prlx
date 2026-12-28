# FIX-064 and FIX-058 • Planetary surfaces and landing contact

## Player intent and review scope

The pilot should recognize the same world in F4, from ship and station cameras, through the onboard telescope and during an uninterrupted descent. At touchdown the mesh and the physical ground must agree even away from the nominal pad. Visual acceptance requires no shimmer, texture jumps or camera cuts and at least 30 frames in each measured second. Preserve save compatibility, the current flight path and the keyboard layout.

## Global relief

Run `python3 tools/prepare_surfaces.py` and then `python3 tools/prepare_relief.py` from the repository root. Each 720 × 360 grid covers all longitudes from 180° W eastward, north first. Samples are signed little-endian metres. The [source list](../assets/planets/CREDITS.md) identifies the measured products. The converter averages 8 × 8 native samples per half-degree cell.

[PlanetRelief](../src/Prlx.Simulation/PlanetRelief.cs) takes centered height differences in the east and south directions. Longitude wraps. Latitude stops at the outer row. Eastward cell spacing has a lower bound of 4% of equatorial spacing. F4 uses the gradients for portrait lighting. The sky renderer uses filtered gradients for the Moon and Mars. Ground contact still uses the local triangles.

## What changes

* F4 → Destinations uses a north-up, fixed-light comparison portrait. The common map cache also feeds both resolved discs in SessionView, including the station, telescope and received Atlas image paths. Exposure time sets the rotation of a received image. Thumbnail orientation and shading intentionally stay fixed for legibility.
* Eight planet composites, LROC lunar imagery, Cassini/Voyager Mimas and partial Dawn Vesta coverage ship offline. The other catalog objects use stable ID seeds and category-dependent noise and palettes. The generated cache holds twelve entries. See [credits](../assets/planets/CREDITS.md) and [input hashes](../assets/planets/sources.tsv). Rebuild with `python3 tools/prepare_surfaces.py`. Full source DEMs remain under ignored local-data.
* The sky shader uses body-to-Sun vectors, the current atmospheric rim effect and an explicit mip footprint based on pixel angle and apparent disc size. Longitude wraps. Latitude clamps at the poles. The simulation pole, reference meridian and rates are approximations, especially for unmapped bodies. These are visualization coordinates. No new ephemeris or calibrated photometry is claimed.
* The local material uses the same rotating albedo projection as the sky, with a second UV set for generated grain. A fixed grid expands from 3 m cells at the pad to 64 km on each axis. The mesh remains in the rotating frame. Fading occurs near the limb and over the outer 25 km of radial distance.

## Surface contact

Use `LandingSite.Height(bodyId, x, z)` in Prlx.Simulation. Pass `World.Moon` (luna) or `World.Mars`. Transform a foot with `local = flight.SurfaceFrame.Inverse.Apply(footWorld - flight.SurfaceOrigin)`. Signed clearance is `local.Y - LandingSite.Height(bodyId, local.X, local.Z)` in metres. Do not subtract radius, datum elevation or curvature a second time.

* Both axes are inclusive from −64,000 to +64,000 m (`LandingSite.Range`). Invalid coordinates or body IDs throw ArgumentOutOfRangeException. Test bounds before querying. The mesh fades to zero opacity at radial distance 64 km. The square corners still have mathematical heights. The legacy two-argument overload remains for the old exercise.
* The public query interpolates the actual diagonal on both triangles of each expanding cell. Vertex positions and elevations are shared with Godot before float conversion. The walking pilot and rocks use this query. The flat 27 m pad is generated. Each of the four supports uses the interpolated height. A saved landing records the regional terrain flag. If the flag is absent, the loader checks the old mesh and adjusts the local height of the resting ship and the walking pilot.
* T1 informed longitude wrapping, bilinear sampling, source quantization and separation of measured and generated detail. Elevation accepts east longitude in degrees and latitude within ±3°. The embedded 16 samples/degree strips cover the equator. LOLA spacing is about 1.9 km and MOLA about 3.7 km. Local detail between samples is synthetic.
* The body-only interface uses fixed relief templates at 0°N, 0°E on the Moon and 0°N, 70°W on Mars. Heights are relative to the center of each patch. The dynamic flight site sets the albedo meridian. A freely selected geographic site needs a site-specific sampler shared across renderer, physics and save state. The template does not guarantee geographic registration of a distant crater with the terrain on every trajectory.

## Acceptance and integration

1. Build with `dotnet build src/Prlx.Game -m:1`. Run `dotnet test Prlx.slnx -m:1`. RegionalTerrainTests checks source pixels, seam wrapping, bounds and triangle heights in all rings. ControlsCheck verifies dimensions and mipmaps, flight and descent paths.
2. In a new game select Kepler. Compare Earth, Moon, Mars, Mimas and Vesta in F4 destinations and F3 telescope. Check continents, maria, craters, polar regions and seams while changing zoom. Use the same time and direction when comparing camera views. Compare an unmapped minor body before and after reload.
3. At a station switch between the ship, station and received camera. Check the lit limb against the Sun and watch the terminator at accelerated time. Check both foreground and background discs when aligned.
4. Fly to each landing review, press L, select camera 4 and compare normal and accelerated descent across 500 m, 400 m, contact and ascent. Inspect surface blending, the horizon, star occlusion, the first visible frame and the region beyond the pad. Repeat at a saved checkpoint. Verify individual feet when the agent 3 changes are integrated.
5. Run both [M15 graphical benchmarks](M15.md#ground-rendering) with a fresh profile and shader cache. Record GPU, driver, resolution, worst one-second FPS and largest frame interval. Reject a run below 30 FPS. A headless run cannot satisfy this check.

Keep the map credits in exported distributions. The standalone exercises keep their own render paths.
