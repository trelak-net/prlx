# prlx

**A spaceflight simulator about learning to fly, reading the sky, and finding something that should not be there.**

Approach a moving port at 20 centimetres per second while travelling around Earth at nearly 7.7 kilometres per second. Turn the ship around without changing its course. Learn the sky well enough to notice when a familiar star is in the wrong place.

**Project status** — design and implementation brief, with an executable numerical reference. The first playable build is the task in this repository. There is no compiled game or Godot scene yet.

## Start with Codex

Extract the archive directly into your existing `prlx` Git working tree. The archive has no enclosing folder or Git metadata. Open the directory containing `AGENTS.md`. On Linux, from the parent directory, run

```bash
cd prlx
python3 tools/verify.py
code .
```

The Python command checks the reference values using only Python 3.10+ and its standard library. In the Codex panel in VS Code, start a session in this folder and send the following request.

> Read AGENTS.md, STATUS.md and CODEX_START.md. Implement M1 end to end, run the tests and compare the actual simulation trace with the reference. Update STATUS.md and tell me how to fly the first approach.

The desktop target is **Godot 4 .NET and C#**. The proposed baseline is Godot 4.8 .NET and .NET SDK 10. Use the [Linux .NET editor build](https://godotengine.org/download/linux/) and a matching [SDK for Fedora](https://learn.microsoft.com/en-us/dotnet/core/install/linux-fedora). The standard Godot binary cannot build a C# game. The editor executable may have a versioned name. Check `dotnet --list-sdks` and the actual editor's `--version`. These tools are needed for implementation. The reference check runs without them.

## Choose a path through the project

| I want to… | Start here |
| --- | --- |
| Understand what the player will experience | [Design brief](docs/01-vision.md) |
| Write code now | [First Codex task](CODEX_START.md) · [M1 acceptance criteria](tasks/M1.md) |
| Check the flight model independently | [Reference cases](reference/README.md) · [Physics](docs/02-flight-model.md) |
| Reuse the core in a different simulator | [Architecture and reuse](docs/03-architecture.md) · [Contribution guide](CONTRIBUTING.md) |
| Assess landscape quality before committing to a whole planet | [Atlas crater trial](tasks/T1.md) |
| Plan the next flight | [Navigation](tasks/M2.md) · [Roadmap](docs/06-roadmap.md) |
| Work on sky data and the gates | [Astronomy and transit](docs/04-sky-and-gates.md) |
| Explore story possibilities, including spoilers | [Writer's notebook](docs/05-story.md) |
| Resume a session | [Status and decisions](STATUS.md) |

## Reuse and licensing

Build your own game, classroom demonstrator, flight computer or simulator with prlx. Reuse just the mathematics if that is all you need. We welcome forks, including commercial ones.

The original software, associated documentation and reference fixtures in this package are released under the [MIT License](LICENSE). Keep the copyright and permission notice with copies or substantial portions of the software. Contributions back are welcome and optional. External datasets, engine binaries and assets retain their own terms. See [Third-party notices](THIRD_PARTY.md).

All repository documentation, comments and developer instructions are written in English. The language of the player's interface is a separate choice.
