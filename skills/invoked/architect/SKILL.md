---
name: architect
description: Design the data shape and module boundaries before writing code, weigh two structurally different shapes, and redesign from first principles when a new requirement or a failed frame budget shows the shape is wrong. Use for a Zone 3-4 change that adds or changes something another module calls (a command, a state field, a content table, the save format, the bridge between the sim and the game), a feature spec turning into code, or when a budget or a repeated fix sends a problem back to design.
---

# Architect

Shape first, code second. Agents copy the nearest pattern and take the shortest path that compiles, so the shape has to be right before the first caller copies it.

## 1. Ground

- Read every file the change touches, end to end. Naming a file is not grounding.
- List the constraints the design must honour: the invariants in play (AGENTS.md), the one writer of each durable value it touches, existing callers that must keep working, the zone of each file.
- For a feature with a spec in `docs/specs/`, the spec's rules are constraints, not suggestions.

## 2. Usage first

Write the caller's view before any type: two or three real call sites as they would read in the code that calls this (the game's bridge, a bot, a test, the headless runner). What they pass and what comes back. The types are derived from this, and when the two disagree the types change.

## 3. Two shapes

Sketch at least two structurally different shapes, not two flavours of one. Each is types and signatures with `throw new NotImplementedException()` bodies, plus the save or table diff if one changes. Typical splits: a new command vs a field on an existing one; state the sim stores vs a value it generates from the seed; a state machine vs flags; logic in the bridge vs a pure function in the sim that the bridge calls.

Build each shape from these:
- **Model the domain.** A state machine, a typed record or a lookup table over scattered conditionals. Make illegal states unrepresentable.
- **Boundaries.** The engine decides what happened and the sim decides what it means. Parse outside input (a save, a table, an engine report) once at the edge, then trust the types. Sim logic a test cannot reach without the engine is in the wrong place.
- **One writer.** No shape may add a second writer of a durable value.
- **Generated or saved.** A value the seed can give again is generated and never stored. A save holds only what the player changed.
- **Migrate, then delete.** When a new shape replaces an old one, move every caller and delete the old one in the same change. No compatibility layer, except a save version step.

## 4. Screen

Reject or revise a shape that shows any of these:
- **Shallow module.** A large interface over little logic, where callers coordinate several calls to finish one operation.
- **Leaked decision.** The same number, rule or format appears in more than one place, so changing it means coordinated edits.
- **Pass-through.** A function that forwards its arguments and adds nothing.
- **Project flags.** A state change that skips the command log (invariant 2). A float, a clock or a free random call in the sim (invariant 3). Game code that decides a yield, a price or damage (invariant 4). A generated value written to the save (invariant 5). A balance number in code (invariant 6).

Compare the survivors on depth: prefer the one that hides more behind a smaller public surface.

## 5. Record

Name the pick and the rejected shape with one line on why it lost. A Zone 4 change, a save format change or an invariant change records it in `docs/decisions.md` (what, why, what was rejected, 2 to 6 sentences). Anything else records it in the commit message. A call that is the owner's (AGENTS.md, What reaches the owner) goes to them with both shapes before code.

## 6. Build against the sketch

Fill in the bodies. The sketch is the contract. A parameter or branch the sketch did not anticipate is a signal: decide whether the sketch was wrong, a requirement was missed, or the code is overreaching, and say which in the commit.

## 7. Redesign from first principles

Use this when a new requirement lands on an existing design, a frame budget cannot be met after two kinds of fix, or the build keeps fighting the sketch. The tells are a pattern, not one instance: the same workaround in unrelated places, special cases piling up, casts or optional fields to make types compile, callers that need to know a module's internals.

1. Re-ground on what exists now (step 1).
2. Ask what you would build if the new requirement had been there from the first day. Design that, not a patch on the current shape.
3. Subtract first: the new sketch drops dead paths, stale fields and redundant checks before it adds anything.
4. Carry the change through every reference: types, tables, saves, docs, specs.
5. Return to step 3. Deliver the redesign in small steps that each pass the gate.

Say in the decision record why the old shape could not take the requirement.
