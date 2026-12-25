# Third-party notices and data sources

This handoff includes original project documents, a standard-library Python checker and numerical training fixtures. It does not redistribute Godot, .NET, images, fonts, star catalogs, ephemeris kernels or terrain archives.

The practice scenario uses Earth GM from [JPL Astrodynamic Parameters](https://ssd.jpl.nasa.gov/astro_par.html) and equatorial radius from [JPL Planetary Physical Parameters](https://ssd.jpl.nasa.gov/planets/phys_par.html). The orbit, spacecraft and thresholds are synthetic.

For future builds include the project [MIT notice](LICENSE), the [Godot license](https://godotengine.org/license/) and the applicable third-party notices for the exact engine build. Follow [Godot's distribution guidance](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html). Check the runtime, dependencies and asset terms for the actual distribution.

Source links in [the astronomy plan](docs/04-sky-and-gates.md) and [terrain trial](tasks/T1.md) are candidates for later imports. Record each source, author, version, original URL, license or usage terms, attribution, modifications and whether redistribution is permitted before including it. External works retain their own terms.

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
