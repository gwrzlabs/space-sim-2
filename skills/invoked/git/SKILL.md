---
name: git
description: Commit work in the house format (type(scope) header, zone and confidence trailers), with the right split between commits. Use whenever committing or writing a commit message.
---

# Git

A tracked `commit-msg` hook in `.githooks/` rejects a message that breaks the format. A fresh clone switches it on with `git config core.hooksPath .githooks`.

## When to commit

- Commit at every green gate (AGENTS.md, Gates). Version 1 never committed and lost its history; do not repeat that.
- One concern per commit. Docs, code and content tables go in separate commits, so each header's type is true for the whole diff.
- Stage paths by name. Never `git add -A` across the repo.
- Work on `main` until a remote exists. Pushes, force-pushes and history rewrites wait for the owner's explicit ask.

## Message format

```text
type(scope): imperative summary, lowercase, no trailing period

- what changed
- what changed
- how it was verified (commands run, what was checked)

Zone: <1-4>
Confidence: <0-100>% (conservative estimate)
```

- **Type.** `feat` new or changed behaviour · `fix` a bug · `refactor` same behaviour, new structure · `perf` speed, with before and after milliseconds in the body · `test` tests only · `docs` docs, skills, AGENTS.md · `chore` tooling, config, dependencies · `content` the tables under `sim/content/`.
- **Scope.** The folder or feature the diff lives in: `sim`, `game`, `bridge`, `tools`, `design`, `docs`, `skills`, `hooks`, and feature names as they appear (`mining`, `flight`, `station`). One scope; a diff that needs two is two commits.
- **Summary.** 72 characters or fewer. Say what the change does, not how.
- **Zone.** The highest zone the diff touches (AGENTS.md, Zones). The hook rejects a `Zone:` below the zone the table gives the commit's paths (`.githooks/zone_of.py`).
- **Chain.** The hook stops a `fix` commit that mostly rewrites lines another fix wrote in the last 30 days until its body has a `Chain:` line naming what that fix assumed wrong. It refuses a third such fix in a row on the same lines until the piece is redesigned (`architect` skill) and the body has a `Redesign:` line.
