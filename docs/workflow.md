# Workflow

Which model does which work, and when the advisor is called. The advisor does not replace the owner: a call listed under "What reaches the owner" in `AGENTS.md` still goes to the owner.

## Roles

Models are picked from tiers (D46). Each role has a default model, so costs stay predictable and rounds stay comparable. When a default cannot run, its stand-in takes the role and the round's notes say so. A head-to-head round keeps the models the owner named, with no stand-ins (D19).

Within a tier, models are listed strongest first by the Intelligence Index, with the score in brackets.

| Tier | Models |
|---|---|
| S | Fable 5.2 high (62) · Gemini 4 Neon xhigh (61) |
| 1 | Gemini 4 Neon high (60) · Opus 5.5 xhigh (57) · Fable 5.2 medium (56) |
| 2 | Gemini 4 Neon medium (55) · Opus 5.5 high (52) · Gemini 4 Hydrogen high (51) |
| 3 | Opus 5.5 medium (48) · Sonnet 5.5 high (42) · Gemini 4 Hydrogen medium (41) · Haiku 5.5 xhigh (35) |

Not used: Fable 5.2 xhigh, which scores as high does at about 1.7 times the cost, and Gemini 4 Hydrogen xhigh, which costs about what Neon high does for less. The Gemini models take their roles once they are set up here.

| Role | Default | Stand-in | Work |
|---|---|---|---|
| Orchestrator | Opus 5.5 high | none | Runs the session, makes the routine calls, does the short jobs itself, writes the packets, runs the gates |
| Builder | Opus 5.5 medium; Opus 5.5 high for open look work and work that failed once at medium (D35, D73) | none | The main build work from a packet. Building from locked mockups, grey blockouts, audio wiring, sim and tools stay at medium |
| Reviewer | Fable 5.2 medium | Opus 5.5 high for stage judges, Sonnet 5.5 high for re-checks and the stage 6 fidelity check (D34, D73); Gemini 4 Neon high once it runs here, so another company checks Claude's builds | Failure cases on a build or a design, at every review tier (D25) |
| Advisor | Fable 5.2 high | Opus 5.5 xhigh (D34); Gemini 4 Neon xhigh once it runs here | Writes the spec for each critical shape (D27), and takes any point where the orchestrator or the builder is unsure between structures or cannot find a solution (D25) |
| Scorers | Opus 5.5 medium, Sonnet 5.5 high, Haiku 5.5 xhigh | any tier 3 model | Grade look and HUD frames against the rubrics (D31, D32). They find faults well and pick poorly, so they steer and the owner picks |

The roles are the owner's (D24, D46): the defaults do the work, and tier S unlocks bottlenecks, so it is called where the work is blocked or a decision is hard to undo, never as routine. The orchestrator calls the builder, the reviewer, the advisor and the scorers as subagents with the model and effort set. A subagent starts with no context, so what the orchestrator sends is all it has.

Cost per Intelligence Index task (Artificial Analysis, index v5.0.1, read on 2026-11-23; listed only for each model's top setting, so the others are scaled by the tokens they use and run about 30% low): Fable high about $8, Gemini 4 Neon xhigh $6.44, Opus xhigh about $5, Fable medium about $4, Opus high about $2.60, Opus medium about $2, Sonnet high about $1.60, Haiku xhigh about $0.20. Fable high costs about 3 times Opus high, so the advisor is called only when the work is stuck. The index measures coding, agent work and knowledge, not visual taste: for looks the owner's eye and this project's own rounds outrank it.

What this project has seen of the models, kept here in place of outside reviews:

- Opus medium lost both look rounds it entered (D19, D23), so open look work runs at Opus high (D35); work with a locked answer runs at medium (D73).
- A stage judge at Opus xhigh used 157k tokens against its builder's 176k at Opus high (UI stage 5), which is why judges dropped to Opus high (D73).
- In round 3, Fable high's design stayed closer to the owner's brief; Opus xhigh's was smaller and more cautious.
- Model judges matched the owner on 0 to 2 of 7 look questions in round 2, whatever the model (D31).
- Fable high's long runs hit the 5-hour usage limit three times in round 3.
- Scoring, Haiku xhigh writes about 7 times the tokens Opus does, at about a sixth of the cost.

## When a review is called

The reviewer returns failure cases when any one of these holds:

1. The change needs a decision record under the zone table in `AGENTS.md`: a command, state, save or invariant change, or a new dependency.
2. A scene misses the frame budget and the fix is to cut content, restructure the scene or accept a slower baseline.
3. The change sets a structure in `game/` that other scenes will build on, such as the planet approach or how ships and stations are lit.
4. The orchestrator expects the decision to take several sessions or days to undo.

The advisor is called when the orchestrator or the builder is unsure between two structures or cannot find a solution: a budget that cannot be met without cutting a system, a fix that needed a fix, a design the screen cannot settle.


## Review tiers

**Critical.** The decision sets a shape that more than one feature will build on. Expected at 1 to 2% of the work. The advisor writes the spec from the orchestrator's packet (D27), the builder builds from it, and the reviewer returns failure cases on the result (D21, D25).

**Look.** The question is how something looks. The models the owner names each build only the view in question, with what that view needs and nothing below it, and the owner picks blind (D19).

**Hard.** The decision meets a trigger but stays inside one feature. The builder builds and the reviewer returns failure cases.

Everything else is built with no review: by the builder when it is a real piece of work, by the orchestrator when it is short.

When a decision could sit in either of two tiers, it takes the lower one (owner).

## What picks a design

Model judges do not pick architecture. A score on a design document rewards the more persuasive write-up, and the strongest judges would also be the authors. The tokens go into the prototypes, and the existing pipeline picks.

- **`sim/` and the bridge.** The screen and the depth comparison from the `architect` skill, on its two shapes. Then `dotnet test` and the determinism check on the build, and the other model's failure cases.
- **Rendering structure.** The build's shots through `shots.sh` and `budget.sh`: frames at both sizes, motion on a frame sequence, milliseconds against the budget.
- **Look** (terrain, planets, the galaxy, stations). The owner's eye, blind, on equal-cost frames: the orchestrator lowers each candidate's render scale until its shots measure the High budget, and shows those. That is the only tuning. A candidate that cannot reach the budget this way is shown as built, with its milliseconds. Both candidates use the same seed, the same camera and both sizes, and no frame with an engine error is shown. The labels A and B are assigned at random, and the key stays in `out/` until the owner has picked.

When a look or UI question has two or more distinct directions, the builder makes each on a few key frames and the owner picks on a local page before the rest of the round is built (D36).

Before frames go to the scorers or the owner, the orchestrator looks at them itself and fixes what it can name.

A prototype answers one question. For `sim/` and the bridge it is the `architect` sketch: call sites, types and signatures with empty bodies, and the save or table diff. For rendering it is one shot with its budget entry. A prototype that needs more goes to the owner before more time goes in.

## The decision packet

The builder, the reviewer and the advisor each get a packet, not the session. In the cost source the workflow used on 2026-11-11, about 56% of Fable high's cost was context carried in, not thinking. The packet holds:

- the question, in one or two sentences
- the constraints: the invariants in play, the one writer of each value touched, the callers that must keep working
- the call sites
- the two shapes from the `architect` sketch, when the builder is not the one to draw them
- the paths of the files to read, and no others
- on trial (D33), under Done means for a builder, the size paragraph from `docs/specs/simplicity.md`; for a reviewer, its cuts paragraph

Keep it under 500 words plus the sketches. The orchestrator runs `game/tools/size.sh <base>` with the gates on every build and records the line. It is the output of steps 1 to 3 of `architect`, so it costs no extra work.

### Contest packets

When more than one model works from the same packet (a look question, or round 3's two sides), the packet is a problem, not a plan (owner). It holds the question, the hard constraints (the invariants and the owner's requirements), the shared inputs, and how the work is screened, reviewed and picked. The orchestrator's own sketch, preferred techniques, counts and hinting examples stay out. It does not say that another model has the same problem: contest framing invites a sales pitch and a weak rejected shape. Each packet is kept word for word in `docs/rounds/`.

- **Fixed for both sides:** the measuring tools and their rules, the showcase (the seed and camera path the owner judges on) and the frame sizes. The orchestrator also runs both on one seed neither saw. A side that thinks one of these blocks a better answer asks the owner through the orchestrator.
- **Free:** everything else (owner). The approach, any tool on the laptop or written new in `game/tools/`, the other shared inputs such as the light and the grid, and the budget it builds to. A changed input stays on that side. Installing software asks the owner first.
- **Reported:** each changed input with its reason, the numbers as measured, and ideas past the question as proposals, not built. The orchestrator lists the proposals in the round's result, and the owner sorts them at the next stage gate.
- **Tuning:** a prototype is judged on its structure. Once it works end to end at its look bar it measures, takes at most two tuning passes (one change, one re-run of the gates each) and stops. The winner is tuned after the pick and meets invariant 8 before it merges.
- **Blind:** neither side sees the other's work. Until both are done, main and memory record only that a side is done.
- **Stalled:** when one side has not been able to run for two days, work continues on the finished side, and the other model returns failure cases on it when it can run.

## What comes back

The reviewer returns failure cases: no score and no approval. A failure case names a concrete input or state and the wrong result it gives. "This may not scale" is not one. The reviewer may add one alternative shape when a failure case cannot be fixed inside the current one.

The orchestrator does not act on the reviewer's or the advisor's word. It checks each failure case against the code or with a test. A case that proves real is fixed, and becomes a test where the logic is plain C#. A case that does not is dropped with one line on why.

One exchange is normal: the packet goes out, failure cases come back, the orchestrator revises. A second exchange is allowed when the revision changed the shape. After that the decision goes to the owner.

## Delegating to the builder

The builder does the main build work. The orchestrator does a short job itself, because a subagent starts cold and the handover costs more than the job. The builder's packet says what is wrong now, what done means in gate terms, what is fixed and what is free, and when to stop and report instead of pushing on: a point where it is unsure or stuck goes to the advisor, not into a workaround. The orchestrator runs the gates again on what comes back. The builder's report is not evidence.

