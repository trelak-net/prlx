# Build something with prlx

Reusing part of the simulator in another game, research prototype, teaching tool or personal project is a welcome outcome. A fork does not need our permission beyond the [MIT License](LICENSE). Keep its notice with the software. Sharing changes upstream is optional.

## First reusable example

M1 should include a small `examples/Coast` console project. It references only `Prlx.Simulation`. Supply a position, velocity, gravity parameter and step count through public types. Propagate a craft with zero thrust for 60 seconds. Print time, radius and speed with units and verify the radius against the circular solution. Keep the example self-contained, free of scene paths, engine assemblies, network calls and game-specific singletons.

A future consumer should be able to run `dotnet run --project examples/Coast` in a clean environment with only the matching SDK. Add this to the build checks once implemented.

## Changes

- Write documentation, public API comments, tests and developer diagnostics in English. Describe units and coordinate systems on public vector properties.
- Pair a physics change with a small repeatable case. Keep earlier scenarios useful. Record before and after measurements for graphics or performance work.
- Add a source and terms entry for new external dependencies or datasets. Preserve existing notices. Keep large files in local caches and provide a reproducible import recipe.
- Explain what changed, how to try it, the tests run and any outstanding limitations. Small focused contributions help reviewers reproduce the result.
