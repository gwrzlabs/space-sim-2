# Smaller code: the mechanism and its test

This spec sets the rule that pushes builders and reviewers toward the least code that meets the goal, and its test on two finished changes.

## The mechanism

It has three parts and no score.

1. **A size line.** `game/tools/size.sh <base>` prints a diff's size. The orchestrator runs it with the gates and records it.
2. **A builder paragraph** in every builder packet, under "Done means":

> **Size.** Build the least code that meets Done means. `game/tools/size.sh <base>` counts tokens of code, shaders, scenes and content tables together. Tests and checks never count against you. Once the gates are green, read your diff and delete what no line of Done means and no check needs: handling for a case no caller or file can produce, a helper or parameter with one use, a public member only you call, dead code. Packing lines, dropping a check, or moving logic into a table or shader does not lower the count and is a fault. Report the size line, and what you kept that looks spare, with its reason.

3. **Cuts from the reviewer,** only where a review is already called. The review packet gains:

> **Cuts.** After the failure cases, list cuts. A cut names a span (file and member), what replaces it if anything, and the check that shows nothing is lost. A cut never removes a check, a refusal or a guard that one of your failure cases needs, and never changes a shape the spec fixes. "Could be simpler" is not a cut.

The orchestrator checks a cut like a failure case: it applies the cut and reruns the gates. A cut that keeps them green merges, and the round's result records cuts raised, held and tokens saved.

## Why not the others

- **Scores of 1 to 10.** A subagent keeps no points, so a score reaches it only as packet words, which the paragraph says directly. A simplicity score is one judge's opinion, and in round 2 four model judges matched the owner on 0 to 2 of 7 questions. A cut is checked by applying it. Goals keep the gates and looks keep their scorers (D31, D32).
- **A size cap.** Nobody knows the right size before the build. A low cap buys packed lines and deleted guards, a high one nothing.
- **A subtracting pass or a comparison rewrite.** Each adds a cold start or a second build to every change, so the rewrite is used once, in the test.

The count is tokens, with tables, scenes and shaders included, so neither packed lines nor moved logic lowers it. No cut may change a shape from the spec or `architect`, and the reviewer judges each change against a named next feature.

## What simpler means

Shipped files are the tracked text files under `sim/` and `game/`, except `game/tools/` and the engine's `.uid` and `.import` files. A token is an identifier, a number, a string or one punctuation mark, with comments dropped. The line gives net shipped tokens, lines added and removed, tokens per added line (a jump means packed lines), files added, public types and members added, and branches added.

Checks are `sim.tests/` and `game/tools/`, listed apart with the number of tests and `Check(` calls.

A fresh agent adds the judgement: the spans it read twice, and what must change for a next feature the packet names.

## What may not be lost

1. The gates for the zones touched, at today's thresholds.
2. The original change's tests and checks, unedited, and every pinned hash.
3. The frames: outside a look change, `shots.sh` at both sizes shows no difference from the base's.
4. No proved failure case that the original or the control lacks.
5. The fresh agent, blind to which is which, does not prefer the larger version.

## The test

**Part 1, cuts on finished work.** A Fable 5.2 medium reviewer gets a review packet with the cuts paragraph for the game fixes (`958b88a..f63ba81`), and a second for the stage 1 sim (`8262453..4e1305a`, on `main`). The cuts work if, on either change, held cuts remove at least 10% of the shipped tokens it added and at least half the raised cuts hold.

**Part 2, the builder paragraph.** Six Opus 5.5 medium builds of the game fixes: three from `docs/rounds/stage1-game-fixes.md` as written (the control) and three with the size paragraph added. All six start from `958b88a` plus the original's `game/tools/Smoke.cs`, so both arms meet the same checks. Both packets name the seven members those checks call that the base lacks, such as `Helm.Press`. The merged original wrote its own checks, so it is a reference, not the control. No build sees it: each runs in a `git clone --single-branch` of the base.

A Fable 5.2 medium reviewer gets the six diffs under random labels and returns failure cases on each, the spans it read twice, what each needs to take a held fire key (stage 3 combat) and one more field in the side file, and a ranking.

**Noticeably smaller** means all three treatment builds have fewer net shipped tokens than all three controls, which chance alone gives 1 time in 20, and a treatment median at least 20% under the controls'.

**A loss** is any item under "What may not be lost" failing on a treatment build, an edited `Smoke.cs` or fixed file, or more proved failure cases at the median than the control.

**Cost at list rates.** Part 1 is two reviews, about $6. Part 2 is about $52: six builds at about $8 (round 2's larger Opus medium build cost $11.21) and a $4 review. It runs only if the owner agrees.

**Reading the result.** The builder paragraph is adopted if the builds are smaller with no loss, goes to the owner if smaller with a loss, and is dropped otherwise. Part 1 alone decides the cuts paragraph. What passes moves into `docs/workflow.md` with the owner's agreement and a decision record.

## Result of part 1 (2026-11-16)

| Change | Cuts raised | Held | Tokens saved | Share of the change |
|---|---|---|---|---|
| Game fixes, +1,031 tokens | 5 | 4 | 103 | 10.0% |
| Stage 1 sim, +9,251 tokens | 4 | 4 | 70 | 0.8% |

The orchestrator dropped the game fixes' third cut, which removed the cruise's refusal. The held cuts folded the cruise stop into `EndCruise`, gave refused saves a unique suffix, saved velocity and throttle as they are, routed jumps and ship purchases through `JumpTargets` and `Shipyard` so each rule lives in one place, and dropped a site dictionary and an unused member. All merged as `be1e1c7` with every gate green and no pinned hash moved. The game fixes meet the 10% bar exactly; the sim does not come near it, and its reviewer found nothing larger. Two Fable 5.2 medium reviews; the cuts were applied by the orchestrator.
