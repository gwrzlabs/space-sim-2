# Space Sim 2

A single-player space game in Godot 4 and C#. Navigate through the starfield, fight for the resources, mine asteroids, and trade between systems.

> [!NOTE]
> This repo is a slice of a private project: the agent workflow, the design process and a few source files. It's here to be read and doesn't build. Screens and clips are on the [project page](https://gwrzlabs.vercel.app/space-sim/).

<p align="center"><img src="docs/media/flight.gif" width="640" alt="The drifter cruising past Old Gant, then the Tern at the edge of the dust lane"></p>

| | |
|---|---|
| Engine | Godot 4.7 with .NET, C# |
| Status | Built: flight, docking, jumps, mining, trading. In progress: new asteroid types, the hangar. Planned: combat and pirates |
| Performance | Every scene is timed frame by frame. A change that makes one 5% slower fails the build |

## Why the rules run apart from the engine

The game rules (mining yield, prices, cargo, ship stats, jumps) live in [`sim/`](sim/), a plain C# library with no Godot inside. Godot handles flight, physics and the look, and reports what happened to the rules through [one bridge](game/bridge/SimBridge.cs). So the rules run without the game, the GPU or real time.

| Checking a balance patch | In the game | Headless |
|---|---|---|
| One play, first ship to the second | 5 min | 1.3 ms |
| A playtest day | 4 h | 0.06 s |
| 1,000 hours across seeds and strategies | 1,000 h | 16 s |

Bots play with the same commands a player sends. The first row is measured; the others scale it.

- **Tests.** 223 tests run in about 2 s on every change, with no engine started.
- **Balance.** A change to a price or a yield can be checked across thousands of plays before anyone flies a ship.
- **Bugs.** The same seed and command log give the same result on any machine, so a bug report is a log that replays the exact moment.

## How agents work

A team of AI agents speeds up the development ~100x times. To prevent the slop, design and direction stays with a person. AI is a tool, that builds the code, conducts automatic review and scores the result under strict agentic rules.

- **Roles.** An orchestrator hands work to builder, reviewer, advisor and scorer agents, each on a model picked from head-to-head rounds. [`docs/workflow.md`](docs/workflow.md)
- **Contract.** Four risk zones with their own checks, 15 hard rules, and the calls that come back to the owner. [`AGENTS.md`](AGENTS.md)
- **Decisions.** Every call is written down with its reason and what was rejected. [`docs/decisions-sample.md`](docs/decisions-sample.md)
- **Rules held by tools.** A rule broken twice becomes a test, a compiler ban or a commit hook. [`.githooks/`](.githooks/)
- **Shape before code.** Before an agent changes the data, it writes the call sites and two different designs. [`skills/invoked/architect/`](skills/invoked/architect/SKILL.md)
- **Least code.** Builders are told to write the least code that passes, and reviewers return cuts that are tested before they merge. [`docs/specs/simplicity.md`](docs/specs/simplicity.md)

## How design works

Screens and scenes go through the stages a pro designer uses: brief, references, foundations, wireframes, two or three directions, hi-fi, build. A fresh model judges each stage as a senior art director and returns problems, never a score. Model judges agreed with the owner on only 2 of 7 visual questions, so a person picks the direction. [`docs/specs/design-pipeline.md`](docs/specs/design-pipeline.md), [`design/rubrics/`](design/rubrics/)

Every screen is checked in four views before the full frame: as is, in grey, squinted, and on the grid.

![A docked screen in four views: full, grey, squint and grid](docs/media/ui-views.jpg)

## Repository layout

```
AGENTS.md                     the contract every agent reads first
docs/
  workflow.md                 model roles, review tiers, decision packets
  decisions-sample.md         10 of the 93 decisions
  specs/design-pipeline.md    the staged design process
  specs/simplicity.md         the least-code rule and the test that measured it
design/rubrics/               the stage judge, HUD and star system rubrics
skills/invoked/               architect (data shape first), git (commit format)
.githooks/                    commit format, risk zone and fix-on-fix checks
sim/
  Simulation.cs               the rules core: commands in, a log that replays
  Saves.cs                    versioned saves
  Commands.cs                 every command the game can send
  Draw.cs                     random values as a hash of the seed and fixed ids
  mining/Mining.cs            the mining rules as pure integer functions
sim.tests/                    the determinism and boundary tests
game/
  bridge/SimBridge.cs         the engine's only door to the rules
  tools/Harness.cs            the off-screen frame budget check
  tools/quiet.m               keeps test runs from opening a window or taking focus
  look/                       the nebula and asteroid shaders
```

## Screenshots

<details>
<summary>Systems, stations and the interface</summary>

<p>
<img src="docs/media/hero-field.jpg" width="49%" alt="The Tarrow asteroid field">
<img src="docs/media/vigil.jpg" width="49%" alt="Vigil">
<img src="docs/media/cinder.jpg" width="49%" alt="Cinder">
<img src="docs/media/port.jpg" width="49%" alt="Traffic around Tarrow Wharf">
<img src="docs/media/rock-crystal.jpg" width="49%" alt="Mining a crystal rock, in progress">
<img src="docs/media/rock-ice.jpg" width="49%" alt="Mining an ice rock, in progress">
</p>

<p align="center"><img src="docs/media/jump.gif" width="520" alt="Charge, the jump, and the arrival at Sellen"></p>

| Before | After |
|---|---|
| ![Docked market, before](docs/media/ui-docked-before.jpg) | ![Docked market, after](docs/media/ui-docked-after.jpg) |
| ![Star map, before](docs/media/ui-map-before.jpg) | ![Star map, after](docs/media/ui-map-after.jpg) |

![Asteroid review collage](docs/media/rock-collage.jpg)

</details>

## License

All rights reserved. See [LICENSE](LICENSE).
