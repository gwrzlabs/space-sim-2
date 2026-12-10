# Space Sim 2

A single-player space game in Godot 4 and C#. Navigate through the starfield, fight for the resources, mine asteroids, and trade between systems. Explore the dangerous and desolate areas of the galaxy, meet new enemies or friends.

![The Tarrow asteroid field](docs/media/hero-field.jpg)

**Built:** flight, docking, jumps, mining, trading. **In progress:** new asteroid types, the hangar. **Planned:** combat and pirates.

This repo is a slice of the project: the rules the agents work by, how the work is split between models, ten real decisions and some of the code. The game itself is private. More screens and clips are on the [project page](https://gwrzlabs.vercel.app/space-sim/).

<p align="center"><img src="docs/media/flight.gif" width="520" alt="The drifter cruising past Old Gant, then the Tern at the edge of the dust lane"></p>

## How it's built

A team of AI agents speeds up the development ~100x times. To prevent the slop, design and direction stays with a person. AI is a tool, that builds the code, conducts automatic review and scores the result under strict agentic rules.

- **223 tests, about 2 s.** Game rules run in a C# library with no engine. The same seed and command log give the same state hash on any machine.
- **93 recorded decisions.** Each with its reason. Every brief sent to an agent is archived word for word.
- **2 of 7 model judges agreed** on visual questions, so a person picks the direction from side-by-side variants.
- **Every scene timed frame by frame.** A change that makes one 5% slower fails the build.
- **Lean structure.** A feature gets its own folder in the rules and in the game, created only when the feature is built. A rule broken twice becomes a test or a hook, not more text.

## Why the rules run apart from the engine

Mining yield, prices, cargo, ship stats and jumps live in [`sim/`](sim/), a plain C# library with no Godot inside. The game reports what happened through [one bridge](game/bridge/SimBridge.cs), so the rules run without the game, the GPU or real time.

| Checking a balance patch | In the game | Headless |
|---|---|---|
| One play, first ship to the second | 5 min | 1.3 ms |
| A playtest day | 4 h | 0.06 s |
| 1,000 hours across seeds and strategies | 1,000 h | 16 s |

Bots play with the same commands a player sends. The first row is measured; the others scale it.

## What's here

**How agents work**

| File | What it is |
|---|---|
| [`AGENTS.md`](AGENTS.md) | The contract every agent reads first. Four risk zones, 15 hard rules, and the calls that come back to the owner |
| [`docs/workflow.md`](docs/workflow.md) | Which model builds, reviews, advises and scores, and what each one cost and got right here |
| [`docs/decisions-sample.md`](docs/decisions-sample.md) | 10 of the 93 decisions, from the engine pick to a bug hunt |
| [`skills/invoked/architect/`](skills/invoked/architect/SKILL.md) | What an agent does before it touches the data: call sites first, two designs, then code |
| [`skills/invoked/git/`](skills/invoked/git/SKILL.md) | The commit format, with a risk zone and a confidence level on every commit |
| [`.githooks/`](.githooks/) | Blocks a commit that claims a lower risk zone than the files it changes, or a third fix on the same lines |

**How design works**

| File | What it is |
|---|---|
| [`docs/specs/design-pipeline.md`](docs/specs/design-pipeline.md) | Screens and scenes go through the stages a pro designer uses: brief, references, foundations, wireframes, directions, hi-fi, build |
| [`design/rubrics/stage-judge.md`](design/rubrics/stage-judge.md) | A fresh model judges each stage as a senior art director. It returns problems and a verdict, never a score |
| [`design/rubrics/hud.md`](design/rubrics/hud.md) | What the HUD is checked on: glanceability, legibility, layout, feedback, task flow, restraint, accessibility |
| [`design/rubrics/system.md`](design/rubrics/system.md) | What a star system's look is checked on: sky, planets, sun, asteroids, ships, finish |

Every screen is checked in four views before anyone looks at the full frame: as is, in grey, squinted, and on the grid.

![A docked screen in four views: full, grey, squint and grid](docs/media/ui-views.jpg)

Each visual round is reviewed from one labeled collage, like this one for the new asteroid types.

![Asteroid review collage](docs/media/rock-collage.jpg)

**The code**

| File | What it is |
|---|---|
| [`sim/Simulation.cs`](sim/Simulation.cs) | The core of the game rules. Every change comes in as a logged command, so any session can be replayed |
| [`sim/Saves.cs`](sim/Saves.cs) | Versioned saves that hold only what the player changed |
| [`game/bridge/SimBridge.cs`](game/bridge/SimBridge.cs) | The game's only door to the rules. The engine says what happened, the rules decide what it means |
| [`game/tools/Harness.cs`](game/tools/Harness.cs) | The frame timing check. Renders test shots off screen, times them, and fails a run that got slower |
| [`game/tools/quiet.m`](game/tools/quiet.m) | Keeps the test runs from opening a window or stealing focus from other work |
| [`game/look/nebula.gdshader`](game/look/nebula.gdshader) | The nebula skies, all in code |
| [`sim.tests/DeterminismTests.cs`](sim.tests/DeterminismTests.cs) | A full play from the first ship to the second, then its save, replay and hash checked |
| [`sim.tests/BoundaryTests.cs`](sim.tests/BoundaryTests.cs) | Fails the build on an engine reference, a float, or outside code writing to the game state |

These files point to others that aren't in this repo, so it doesn't build. It's here to be read.

## Screens

<p>
<img src="docs/media/vigil.jpg" width="49%" alt="Vigil">
<img src="docs/media/cinder.jpg" width="49%" alt="Cinder">
<img src="docs/media/port.jpg" width="49%" alt="Traffic around Tarrow Wharf">
<img src="docs/media/arrival.jpg" width="49%" alt="Arriving at Tarrow">
<img src="docs/media/rock-crystal.jpg" width="49%" alt="Mining a crystal rock, in progress">
<img src="docs/media/rock-ice.jpg" width="49%" alt="Mining an ice rock, in progress">
</p>

<p align="center"><img src="docs/media/jump.gif" width="520" alt="Charge, the jump, and the arrival at Sellen"></p>

The interface went through these steps before it was locked: a brief and principles, foundations and wireframes, three competing directions, then one token-based system.

| Before | After |
|---|---|
| ![Docked market, before](docs/media/ui-docked-before.jpg) | ![Docked market, after](docs/media/ui-docked-after.jpg) |
| ![Star map, before](docs/media/ui-map-before.jpg) | ![Star map, after](docs/media/ui-map-after.jpg) |

## License

All rights reserved. See [LICENSE](LICENSE).
