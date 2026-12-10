# Design pipeline

How a screen, a scene or a look is designed: in the order a professional designer works, structure before decoration, with a judge at each stage who asks whether a seasoned designer would accept the stage and whether the next step is the natural one. It replaces one-shot rounds where a builder makes finished frames and scorers grade them, which turned every fix into a local addition (a bracket here, a bollard there) on a frame whose structure was never settled.

## Why stages

A senior designer settles questions in a fixed order because each one changes the answers below it: what the player is doing decides what the screen holds; what it holds decides the layout; the layout decides where type, colour and framing go; only then does decoration have a place to sit. Decoration added before the layout works hides the fault instead of fixing it. Each stage below answers one question, and its output is cheap to change, so taste decisions happen while they cost minutes, not days.

## Two tracks

**Screens** (menus, map, HUD): the UI track. Built as HTML mockups over real game frames at 1440 by 900 and 1280 by 720, so layout, type and spacing iterate in minutes, then implemented in Godot to match the mockup.

**Scenes** (a hangar, a station, the map's 3D stage, a system's set piece): the scene track, the order environment artists use.

| # | UI track | Scene track | The stage's question |
|---|---|---|---|
| 0 | Brief | Brief | What is the player doing here, how often, and what must this make easy? What is the place's story? |
| 1 | Pillars and references | Pillars and references | Three words that rule out options, and what in this world's story they come from. Structure from shipped games and other fields, never their art |
| 2 | Foundations: grid, spacing scale, type roles, colour roles, the layers, motion rules | Camera and composition: where the player looks from, the focal point, the frame's big shapes, as a greyscale blockout | Does a system exist before any screen or object is drawn? |
| 3 | Wireframes in greyscale on the grid | Light: key, fill, rim and the shadow masses, still in grey materials | Does the hierarchy read with no colour and no detail? |
| 4 | Directions: two or three distinct styles on the same wireframes, as style tiles and two hero screens | Directions: two or three moods on the same lit blockout | The owner picks (D36) |
| 5 | Hi-fi mockups of every state, in the picked direction | Materials (contrast of rough and smooth, paint and bare metal) and dressing at human scale | Does every screen or prop follow the system? |
| 6 | Implement in Godot; a fidelity check against the mockup | Atmosphere, motion, light that lives | Does the build match the design? |
| 7 | Motion and sound, then play | Budget and play | Does it feel right in use? |

**When the full run happens (D71).** Once per system: the UI system is set this way once, and a scene kind (hangars, set pieces) once. After that a new screen or scene starts at stage 5 from the locked system and goes to build, with the judge at stage 5 and the fidelity check at stage 6. The full run, with directions, comes back only when the owner asks for another pass. A need the system cannot express changes the system at stage 2 for every screen, never a one-off.

## The judge at each stage

A fresh model judge, at each stage gate, before the next stage starts. It returns failure cases and a verdict (accept, revise, or back to an earlier stage), never a score: scores from model judges matched the owner on 0 to 2 of 7 questions (D31), while their fault-finding was useful.

The judge gets the brief, the pillars, the stage's question and the views below, and answers:

1. **The stage's job.** Is this stage's question answered, and only this one? Colour in a stage 3 wireframe or brackets on an unsettled layout fail this.
2. **A seasoned designer's sign-off.** Would a senior game UI designer or art director accept this stage's output from a colleague? If not, the concrete reason, naming the element.
3. **Coherence.** Every element follows the system: list each one that does not (a size off the type scale, a gap off the spacing scale, a second corner style).
4. **Composition.** Focal point, reading order, balance, negative space, grouping: judged on the views, not the full frame.
5. **Precedent.** Which shipped product's pipeline made work like this, and what it did at this stage. Facts not checked are marked "memory".
6. **The next step.** Is the step planned next the natural one, or misplaced (decoration before hierarchy, props before light)?
7. **New moves.** A choice that breaks convention but is fundamentally right is named as such and kept, not marked down. A new style comes from right moves nobody made before.

**Views.** `game/tools/views.sh` makes, from each frame: greyscale (value structure), squint (a blur that leaves only masses), a thumbnail 240 wide (does it read small), and a grid overlay (8 px baseline and the 12 columns). Judges look at these before the full frame, as art directors squint and flip to grey.

## What the owner sees

- Stage 1: the pillars, one page, a pick or a change.
- Stage 4: the directions, on the round page with picks and comments.
- Stage 6: the built screen beside its mockup.
- Any stage the judge sends back twice goes to the owner with both attempts.
- Every look round's report opens with a one-shot collage, the first thing on the round page under its heading: one labelled PNG of the round's main shots (each kind or variant at its main distances, from several sides, across several instances, in grey, and with crops of full-size frames for surface detail). When a round has several kinds or variants, a strip puts them side by side under one neutral light, so they are compared by form and surface rather than by their scene's light, and the views from several sides use that neutral light too, so no side is black. It is built by `game/tools/collage.py` from a `collage.json` beside the round page. It must give a fair read of the round's state at a vision model's input size, so the tool also writes the collage at 1568 px wide, and the builder looks at that copy before handing the collage on. The owner passes it to outside reviewers and compares rounds by it.

## What can derail it

- **Skipping stages under time pressure.** A builder jumps to finished frames. The judge's first question catches it; the packet says which stage is being worked.
- **Judges grading their own side.** Judges are fresh agents that did not build the work.
- **Mockup drift.** HTML draws type and blur differently from Godot. The fidelity check at stage 6 compares the two frames side by side and in the grid overlay.
- **Taste still lives with the owner.** The pipeline moves taste decisions to the cheap stages; it does not make a model's eye better. The owner's picks at stages 1 and 4 steer everything after.
- **Copying.** References give structure; another game's art, names or branding never enter.
- **A rigid system.** A system that cannot say what a screen needs is changed at stage 2 for every screen, not bent once.
- **Cost of effects.** A mockup's blur or glow is free in a browser and not in the engine; stage 6 measures it against the budget.
- **Over-process.** The full run is for a new system or the owner's ask; everything else starts at stage 5.
