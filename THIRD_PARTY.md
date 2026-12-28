# Third-party notices and data sources

The repository includes original code, test fixtures and the assets and data subsets listed below. The editor, SDK, original kernels and terrain archives are separate downloads.

The practice scenario uses Earth GM from [JPL Astrodynamic Parameters](https://ssd.jpl.nasa.gov/astro_par.html) and equatorial radius from [JPL Planetary Physical Parameters](https://ssd.jpl.nasa.gov/planets/phys_par.html). The orbit, spacecraft and thresholds are synthetic.

For future builds include the project [MIT notice](LICENSE), the [Godot license](https://godotengine.org/license/) and the applicable third-party notices for the exact engine build. Follow [Godot's distribution guidance](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html). Check the runtime, dependencies and asset terms for the actual distribution.

Source links in [the astronomy plan](docs/04-sky-and-gates.md) and [terrain trial](tasks/T1.md) are candidates for later imports. Record each source, author, version, original URL, license or usage terms, attribution, modifications and whether redistribution is permitted before including it. External works retain their own terms.

## Flight models

The project owner supplied `PRLX-M17-Orbital-Codex.zip`, revision 2.1. The game uses its ship and station models, animation data, operator profiles, markings, textures and adapted presentation scripts. The original `prlx-m17-fleet.zip` and `PRLX-Stations.zip` supply the earlier review scenes. The build includes the MIT notices of the 2026 prlx contributors for the [ships](src/Prlx.Game/ships/LICENSE) and [stations](src/Prlx.Game/stations/LICENSE).

The lettering on the hulls uses Space Grotesk Bold. The build includes the [SIL Open Font License](src/Prlx.Game/ships/OFL.txt). The package identifies the neutral panel, rack and service images as partly generated artwork. EU, USA and Polish flags are examples. Helix, Vector, Asterion, Tethys and PRLX are fictional identities.

The game stores duplicate ship textures from the GLBs as shared PNG files. The image data, geometry and animation tracks retain the supplied values. Godot generates mipmaps at import. The client sets the paint, signals and distance limits for each instance.

## Interface fonts

The client embeds six unmodified static TrueType files. Each family retains its own SIL Open Font License 1.1. The build and publish directories include both notices under `licenses/`.

| Source | Files and license | Copyright |
| --- | --- | --- |
| [Oxanium 2.000, revision a8f39e0](https://github.com/sevmeyer/oxanium/tree/a8f39e0c71186190027a093e9001459410192d1e) | [Regular, Medium, SemiBold, Bold](assets/fonts/Oxanium) and [OFL](assets/fonts/Oxanium/OFL.txt) | 2019 The Oxanium Project Authors |
| [JetBrains Mono 2.304](https://github.com/JetBrains/JetBrainsMono/releases/tag/v2.304) | [Regular and Medium](assets/fonts/JetBrainsMono) and [OFL](assets/fonts/JetBrainsMono/OFL.txt) | 2020 The JetBrains Mono Project Authors |

## Test dependencies

The test project restores the following packages from NuGet. They run only in the test environment.

| Dependency | Publisher | License |
| --- | --- | --- |
| [Microsoft.NET.Test.Sdk 18.0.1](https://github.com/microsoft/vstest) | Microsoft | MIT |
| [xunit 2.9.3](https://github.com/xunit/xunit) | xUnit.net contributors | Apache-2.0 |
| [xunit.runner.visualstudio 3.1.5](https://github.com/xunit/visualstudio.xunit) | xUnit.net contributors | Apache-2.0 |

## Desktop development

The game uses [Godot 4.8 .NET](https://github.com/godotengine/godot-builds/releases/tag/4.8-stable)
and Godot.NET.Sdk 4.8.0 (Godot contributors, MIT). The editor and the
[.NET 10 SDK](https://github.com/dotnet/sdk) (Microsoft and contributors, MIT)
are external tools. The cockpit uses the engine's fallback font.
The station, vehicle, solar cells and Earth backdrop use original procedural geometry and shaders.

## Optional lunar data

The [Atlas importer](tools/prepare_atlas.py) downloads the following files for local use. The original data and derived tiles stay outside Git and the MIT license. Review the [NASA media guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) and the terms of each provider before distributing any data. This project makes no grant of redistribution rights for these external files.

- [NAC_DTM_ATLAS v1.9](https://data.lroc.im-ldi.com/lroc/view_rdr_product/NAC_DTM_ATLAS), NASA/GSFC/Arizona State University, LROC team, PDS LRO-L-LROC-5-RDR-V1.0. Extracted and tiled a section of the elevation model.
- [SLDEM2015 V2.0](https://pgda.gsfc.nasa.gov/products/54), NASA GSFC LOLA and JAXA SELENE Terrain Camera teams. Extracted a regional crop and converted kilometres to metres. See [Barker et al., Icarus 273 (2016), 346–355](https://doi.org/10.1016/j.icarus.2015.07.039).
- [CGI Moon Kit, SVS 4720](https://svs.gsfc.nasa.gov/4720/), Ernie Wright, NASA Scientific Visualization Studio, LRO LOLA and LROC teams. Extracted the global elevation raster and retained the original low-resolution color JPEG.

## M3 ephemerides

The [small flight table](src/Prlx.Simulation/m3-sky.json) and test vectors contain numerical results derived from NASA/JPL-Caltech NAIF SPICE data. Credit to the JPL Solar System Dynamics team and NAIF. See [SPICE usage rules](https://naif.jpl.nasa.gov/naif/rules.html) and [acknowledgment guidance](https://naif.jpl.nasa.gov/naif/credit.html). The MIT license covers the original code. The repository and NuGet package include derived numbers only. The kernels, toolkit and Horizons responses stay in the local cache.

[prepare_m3.py](tools/prepare_m3.py) records the SHA-256 digests of the following files from the [NAIF generic kernel archive](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/).

- [DE440s](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/spk/planets/de440s.bsp) supplies geometric Moon and Sun states relative to Earth. The importer converts km and km/s to SI units.
- [gm_de440.tpc](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/pck/gm_de440.tpc) supplies GM. [pck00011.tpc](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/pck/pck00011.tpc) supplies radii and the IAU rotations. [naif0012.tls](https://naif.jpl.nasa.gov/pub/naif/generic_kernels/lsk/naif0012.tls) supplies time conversion data.
- The [JPL Horizons API](https://ssd-api.jpl.nasa.gov/doc/horizons.html) provides a separate geometric vector comparison. The importer samples 2027-01-01 00:00 through 2027-01-05 00:00 TDB at 30-minute intervals in J2000 axes.

## Stellar catalog

The [star importer](tools/prepare_stars.py) extracts 5,080 sources through visual magnitude 6 from [Geir Isene's starmap data](https://github.com/isene/starmap/blob/master/data/README.md). The source describes the Yale Bright Star Catalogue, fifth edition (Hoffleit and Warren, 1991), as public domain. Positions are J2000 degrees. We retained V magnitude, B−V color, HD number, the available Hipparcos distances in parsecs (ESA 1997, SP-1200) and IAU proper names. Empty fields stay unknown. The repository includes this numerical subset under the [source distribution's public domain dedication](https://github.com/isene/starmap). Exclude the upstream constellation and artwork files. The line segments and Milky Way shader in prlx are original. The Galactic pole follows the [Gaia coordinate conventions](https://gea.esac.esa.int/archive/documentation/GDR4/Data_processing/chap_cu3ast/sec_cu3ast_intro/ssec_cu3ast_intro_tansforms.html).

## Phobos survey

The [survey importer](tools/prepare_phobos.py) uses [NASA/JPL Horizons](https://ssd-api.jpl.nasa.gov/doc/horizons.html) MAR099 vectors for Phobos relative to Mars and DE440s for the Sun relative to the Mars barycenter. Times run from 2027-01-01 to 2027-01-03 TDB. The embedded table and separate midpoint checks use geometric ICRF vectors in m and m/s. See JPL's [satellite parameters](https://ssd.jpl.nasa.gov/sats/phys_par/sep.html) for the gravity constants and mean Phobos radius and [planet parameters](https://ssd.jpl.nasa.gov/planets/phys_par.html) for the mean Mars radius. The station, surface colors and survey signals are generated.

## Exoplanet solution

This work uses data from the NASA Exoplanet Archive, operated by the California Institute of Technology under contract with NASA as part of the Exoplanet Exploration Program. The [importer](tools/prepare_planet.py) selects the default [55 Cnc e solution](https://exoplanetarchive.ipac.caltech.edu/overview/55%20cancri%20e) from the [Planetary Systems table](https://exoplanetarchive.ipac.caltech.edu/docs/TAP/usingTAP.html), [Bourrier et al. 2018](https://ui.adsabs.harvard.edu/abs/2018A%26A...619A...1B/abstract), row revision 2021-02-05. Each triple in the [offline extract](src/Prlx.Simulation/55-cnc-e.json) gives the central value and signed upper and lower errors. The flight model scales the M3 Earth GM and equatorial radius by the central values for mass and radius. This is a scale convention for the local orbit. The surface appearance, star lighting and orbit of the ring are fictional.

## Continuous flight sky

`src/Prlx.Simulation/world.bin` contains 730 days of geometric DE440s states in J2000 axes from 2027-01-01 00:00 TDB. The [M3 kernel preparation](tools/prepare_m3.py) identifies the NASA/JPL kernels and their checksums. Run `python3 tools/prepare_world.py` with the same Python environment and cached kernels. The file stores positions in metres and velocities in metres per second. The Sun and Moon use Earth as origin. The other systems use the Sun as origin. Planetary system barycenters approximate planet centers. The additional radii and GM values in `World.cs` use the cached PCK and GM kernels. The terminal orbits, extrapolated circular Phobos orbit, survey and remote system are generated game data.

## Cockpit sound

The ten stereo Ogg Vorbis files in `src/Audio` use the project's six original Sound effects recorded for the cockpit listening test. The mix separates the fan, main drive, braking jets, maneuvering jets, suit and lander loops. Four edited signals indicate a maneuver, a review, a caution and an impact. The game sets their timing from the flight state.

## Solar System directory

The [directory importer](tools/prepare_catalog.py) uses these NASA/JPL Solar System Dynamics data sources. The snapshot date is 2026-12-25. The data in `src/Prlx.Simulation/catalog.tsv.gz` contain designations and numerical results. The source responses stay in `local-data/expedition`. The MIT license applies to the importer and flight code.

- The [planetary satellite discovery table](https://ssd.jpl.nasa.gov/sats/discovery.html) supplies names, provisional designations and discovery years for 460 satellites of Mars through Pluto. The [mean elements](https://ssd.jpl.nasa.gov/sats/elem/) supply semimajor axes in km and periods in days when the names match. The Moon has a separate DE440s entry. The 2026-12-26 update includes mean angles, reference planes and epochs from the element table and available GM and radius values from the [JPL satellite physical parameters](https://ssd.jpl.nasa.gov/sats/phys_par/). The importer stores GM in km³/s² and radius in km. The flight model converts both to SI. The source snapshots remain in the local cache.
- The [small-body satellite table](https://ssd.jpl.nasa.gov/sb/sats.html) supplies 499 confirmed entries. Its periods use hours. Labels with a number sign identify unnamed companions within this snapshot.
- The [Small-Body Database query](https://ssd-api.jpl.nasa.gov/doc/sbdb_query.html) supplies 9,301 minor planet records and 4,099 comet records. The first query selects diameters of at least 100 km or candidates from absolute magnitude. The second includes comets regardless of diameter. Missing diameter and uncertainty fields stay empty. Magnitude alone cannot establish the diameter.
- [NASA Science, Planet Sizes and Locations](https://science.nasa.gov/solar-system/planets/planet-sizes-and-locations-in-our-solar-system/) supplies approximate equatorial diameters for Eris (2,326 km), Haumea (1,740 km) and Makemake (1,434 km). The flight model uses half the diameter as the spherical radius and keeps the original SBDB fields empty. The CSOC estimate for mass uses this radius.
- The simulation converts elliptic SBDB elements from the J2000 ecliptic to approximate equatorial states. The four additional stations use the SBDB diameters and DE440 GM values of Ceres, Pallas, Vesta and Hygiea. The orbital elements describe a two-body approximation. The station orbits are generated.

Run `python3 tools/prepare_catalog.py --offline` with the cached inputs to reproduce the index. Omit `--offline` to fetch missing inputs. The importer prints each input digest and checks the table lengths and identifiers. The directory tests check counts for this release. Review changes in the source tables before updating these counts.

## Planetary surfaces

See the [map credits and redistribution terms](assets/planets/CREDITS.md) and [upstream SHA-256 manifest](assets/planets/sources.tsv). The game build copies the credits to licenses/planets.md. The [surface task](tasks/planetary-surfaces.md) distinguishes source imagery, measured relief and generated detail.
