# Space sim 2: agent contract

A PvE space game on Godot 4: fly, mine, trade, fight pirates and upgrade ships, in a small hand-made galaxy. The owner's brief and steering notes live in `input/`, the later file winning over older ones. "Space sim 2" is a working name.

## Session startup

1. `docs/handoff.md`: state, verified gates, next step. Overwrite it at session end, never append, and keep it under 1,500 words.
2. `docs/plan.md`: stages, gates, and which pipeline parts are live at each stage.
3. The skill for the task. The global unslop skill applies to every response; `skills/invoked/*` when the task matches.
4. `docs/workflow.md`: which model does which work, and when the advisor is called.

Precedence on conflict: owner decisions (push back when you see a problem), this file, `docs/plan.md`. The owner's later picks are recorded in `docs/decisions.md` and the plan; where the brief's Scope section differs, those win.

## Layout

```
sim/         C# library with no Godot reference. Content tables in sim/content/
sim.tests/   its tests
game/        the Godot project, in C#. Tools in game/tools/. Talks to the sim only through game/bridge/
design/      kept frames and round pages (design/README.md)
docs/        handoff, plan, decisions, playtest, workflow, rounds/ (each contest packet, word for word), specs/
skills/      global/ and invoked/
input/       the owner's own files (brief, steering notes). Agents read it and never edit it
out/         working output of the tools, gitignored, safe to delete
```

A feature gets its own folder on each side (`sim/mining/`, `game/mining/`), created when the feature is built, never before.

Deferred work lives outside the repo and under `archive/` git tags (D40), so no agent search reaches it. Do not read it or build from it until the owner brings a feature back. A brief line about a deferred feature is not a task.

## Zones

Name the zone before writing code. The longest path that matches a file decides its zone.

| Zone | Paths | Checks | Decision record |
|---|---|---|---|
| **1 Look** | `game/*.gdshader` · `game/look/` · `game/placeholder/` · `design/` | None. Frames at both sizes and the frame budget | No |
| **2 Feel** | `game/` | Smoke bot (from stage 1). No edge-case suites for UI that is still moving | Only when the control scheme or screen flow changes |
| **3 Glue** | `game/bridge/` · `game/tools/` · `.githooks/` | The scene gate. Tests where the logic is plain C# | For a new dependency |
| **4 Core** | `sim/` | Tests that can fail for a real reason, the determinism check, `architect` before a new shape | For any command, state, save or invariant change |

## Hard invariants

1. **The sim is a plain C# library.** `sim/` has no Godot reference; the compiler and a test hold this.
2. **Commands are the only way in.** Every change to sim state is a `Command` applied through `Simulation.Apply` and logged with its tick. The player, bots, replays and later co-op guests use the same commands.
3. **Same seed and command log, same state hash, on every machine.** Sim state is integers. No floats, no clock, no `System.Random`: draws are `Draw.Hash` of the seed and fixed ids (`sim/BannedSymbols.txt` fails the build on a clock or a free random call, and a test fails on a float anywhere in `sim/`). The game may read the clock; the sim never does. Offline progress is deferred (D40); when it comes back, time away enters as one command carrying ticks (D12).
4. **The engine decides what happened; the sim decides what it means.** Flight, collisions and combat run on engine physics and are not replayed. The game reports outcomes (beam time on a rock, a hit taken) as commands, and the sim bounds them and applies yield, damage and loot from the tables.
5. **A save is the seed plus what the player changed.** Anything the seed can give again is generated, never stored.
6. **Balance numbers live in `sim/content/`.** None in sim code or game scripts.
7. **One writer.** Every durable value has one obvious writer. A second writer is an architecture change.
8. **30 fps on this laptop in the High preset at 100% detail and the full-screen pixel count, 2940 by 1846, held at each stage gate (D29).** The look comes first: the frame time goes into atmosphere and detail, not into a higher frame rate. Between stage gates a shot over budget is reported, not failed; a run fails on a shot over `blockMs` (50 ms), which means the structure is wrong rather than the knobs, or on a shot slower than its baseline. Max is measured and reported only on this laptop. High is the default. The budget is met only by turning knobs down in High (render scale, detail distances, shadow and atmosphere quality, surface density), never by removing or simplifying a system, so Max always holds the full structure for stronger machines, and a faster preset can be made from knobs alone if flight feels heavy. The budget and its shots are in `game/tools/budget.json`. An unchanged shot slower than its baseline by more than the margin fails, even inside the budget. The margin is `slowerPercent` and `slowerMs` in `budget.json`, 5% and 0.6 ms (D8) until `budget.sh` sets it from the spread of repeated runs (D13). A baseline comparison refuses a run taken while macOS reports a thermal state above nominal; the stage gate's warm run is held to the budget alone and reports its thermal state. New content gets its own shot. Accepting a slower baseline or widening the margin needs a line in `docs/decisions.md`, and `budget.sh --save` asks for its number.
9. **The detail slider runs from 20 to 100%** and scales the 3D picture only; the HUD stays sharp. A costly effect also has an off switch in the presets.
10. **Visual claims are checked on rendered frames** at 1440 by 900 and 1280 by 720, and motion on a frame sequence, never from reading a shader.
11. **Clamp before `pow`, `sqrt` and `log` in shaders.**
12. **Every number on screen goes through one units module** (from stage 1). Players see years, light-years and credits, never ticks.
13. **Planets are far scenery, built by hand (D48, D52).** Each planet's look is authored for that planet and for the size it shows from where the player flies: its palette, terrain and every large feature are placed on purpose, not generated, and nothing in the game reads the sim's planet generator. When planets come back as places, each hand-made map becomes content the sim reads, and a base reads its bonuses from its cell (D9).
14. **The game is C#, like the sim.** No GDScript. Shaders are Godot's shading language.
15. **Saves are versioned** (from stage 1). Saves and replays carry `schemaVersion`, `generatorVersion` and `contentVersion`. A save stores ids and counts, never a number the sim can derive. Content ids are never reused. A player change names the generated thing it touches by a stable id. A generator change keeps those ids and the fields a player change rests on (a base's cell keeps its biome, height band and feature), or its migration moves or refunds the change. From the first build that anyone but the owner plays, a `schemaVersion` bump, and a generator or content bump that retires or remaps an id, ships a migration: a pure function with a golden-save test. A content bump that only retunes numbers or words needs none. A replay runs only on the three versions it was recorded with.

## Content

- **Content count is not progress.** A system, station, planet class, faction or special ship ships only with a distinct role, a distinct look, and something the player can do there that they cannot do elsewhere. Neighbours in one faction or alliance may share a broad theme; distant places and different species differ far more. Few deep places beat many shallow ones. The rule applies to each table entry and to each generator class or archetype, so generated systems are judged by their archetypes. Each carries a `draw`: one line, in words, on why a player would go there. From stage 2 the goal audit at each stage gate judges the draws; no lint decides what counts as distinct.
- **AI-generated images and audio are fillers.** They live only in `game/placeholder/`, each listed in its `README.md` with what will replace it. Whether any of them ships in a release build or on a store page is decided before release (D40). Code-generated content (shaders, procedural meshes and textures, synthesized sound) is not a filler.

## Commands

- `dotnet test` runs the sim tests (about 2 seconds).
- `game/tools/godot.sh` runs the pinned Godot with whatever arguments follow.
- `game/tools/shots.sh` shoots `game/tools/shots.json` at both sizes into `out/shots/`. The tools draw off screen and must never show a window or take focus from the owner's work (`game/tools/quiet.m`, decision D10).
- `game/tools/build.sh` builds the game with warnings as errors.
- `game/tools/budget.sh` draws each frame off screen, waits for the GPU to finish it, and compares the milliseconds per shot with the budget and its baseline: over the budget is reported, over `blockMs` or slower than the baseline fails, and `--strict` holds every shot to the budget. `--save` records a run that is no slower; `--save --accept D12` records a slower one under that decision. `--warm 120` heats the fanless laptop first and holds the run to the budget, for a stage gate.
- `game/tools/sequence.sh` flies a scene's scripted path at 60 steps a second, times every frame at the budget size (fails on a 99th percentile over `blockMs`, over the budget with `--strict`, or any frame over `hitchMs`), and with `--frames` renders `out/sequence/flight.mp4`. The scene is the space scene unless `--scene` names another.
- The tools fail when the engine prints an error or a warning.

## Gates

| Gate | When | What |
|---|---|---|
| Fast | every change under `sim/` | `dotnet test` |
| Scene | every change under `game/` that touches rendering, flight or the bridge | `shots.sh` and `budget.sh`, which build first; look at the frames. For flight or a camera path: `sequence.sh --frames` too, and watch the video |
| Stage | the end of a stage in `docs/plan.md` | both gates with `budget.sh --warm 120` and `sequence.sh --strict` held to the budget, the stage's own gate line in the plan, the goal audit (from stage 1), the owner's playtest from `docs/playtest.md` |

Commit at every green gate with the `git` skill.

## What reaches the owner

Must reach the owner: game direction, scope and stage order, anything that costs money, a change to this contract, and (from stage 2) UI and control calls as two or more labelled variants with a recommended pick. The agent resolves bug fixes, Zone 4 changes that keep behaviour and small UI details, and lists them in the session's reply.

Progress is problems solved, not code added. Before building, ask whether the thing should exist now in this shape. A task that grows past its worth (a fix that needs a fix, a side task that keeps growing) goes to the owner before more time goes in.

Pitch against our own limits. When a limit of ours (an invariant, the budget, a tool, a past decision, a workflow rule) stands between the work and a best-in-class result, argue against it to the owner on purpose: the limit, what it costs the player, the change that would lift it, and that change's cost. Never work around it quietly or settle under it.

## Code policy

- **Comments say only what the code cannot:** a guard's reason, an order that matters, a workaround. No history, dates, stage names or plans.
- **Mechanical enforcement.** A rule broken twice, or a mistake that comes back, becomes a compiler ban or a test, not reworded prose.
- **Data shape first** for Zone 3-4 (`architect` skill): call sites, two shapes, the pick recorded.
- **Bug method.** Reproduce it on the surface where it was seen. For a render bug, turn layers off one at a time to find the source, then fix the cause.
- **Portable where it is free.** A Windows build comes before release. When a portable way in `game/` costs about the same as a macOS-only one, take the portable way. `game/tools/` may stay macOS only.

## Writing

Plain, direct prose (the global unslop skill). Say what a thing does, with the number where there is one. No em dashes. Sentence-case headings. UI copy is plain sentence case.

## Game UI and controls

Structure comes from the best-known space games: what lives where, how few steps a task takes, simple flight. Take the structure and flow, never another game's art, names or branding.

**Names players already know.** A thing gets the plain word a space-game player would use for it: ship, cargo, asteroid, asteroid field, galaxy, station, credits. Code, tables, docs and the screen use that same word, so there is one vocabulary. Invented words are for proper names (systems, stations, ship models, factions), for things no common word covers, such as alien tech, and for this galaxy's minerals: it is not ours, so its ores have local names, and minerals known from home (iron, gold, platinum) are kept for rare finds later. Each new invented term goes to the owner with the plain word it replaces. A word that fits the code's view (hull for a fitted ship, role for a biome) is not a reason to use it.
