# Interact with the project owner

How to talk to the project owner and run playtests on this Project. This is a guide, not a second rulebook. The rules themselves live in [`preferences.md`](../preferences.md). Each section names the preferences section and rule to read. If this file and `preferences.md` disagree, `preferences.md` wins.

For roles and read order, see [`pick-up-traitlocker.md`](pick-up-traitlocker.md).

## Replies

Rule: `preferences.md` → Process → "Reply structure (Dec 7)".

- Lead with **Yes.**, **No.**, or **Partial.**, then one to three short sentences.
- Quote TL-### ids exactly.
- When you delegate, send a one-line progress note with the worker link.
- End a question with a single queue-or-ship ask.

Example answer:

> **Partial.** TL-AAA fixes the scroll snap, but the hover highlight still lags one frame. Queue a follow-up for the highlight?

Example ship reply:

> **1.0.175 ready** — [RL2_TraitLocker_v1.0.175.zip](…)
> - TL-AAA scroll snap on open
> - TL-BBB hover highlight same frame
>
> Expect: [playtest-1175-expect.md](…) — markers `TraitLocker 1.0.175` / `picker1175=1`

Dim animation is approved. Never say it is paused (`preferences.md` → Process → "Dim paused").

## Approval and Ready

Rules: `preferences.md` → Process, the build-gating lines, plus [`traitlocker-ship-and-structure.md`](traitlocker-ship-and-structure.md) → "When to build".

- "Do that", "go ahead with the plan", or any request to change the mod means **queue only**: a HELD entry in `build-queue.md`. Code and zips come only after the owner's explicit **Ready**. Never infer Ready from approval of a plan.
- The only exception is a failed local build (the owner pastes `build.log`). That gets an immediate same-purpose hotfix.
- Before shipping a product fix, describe it in enough implementation detail for the owner to evaluate it ("Before shipping a product fix").
- Playtest feedback alone never starts a build.
- Diagnostic builds are info and grep only. Product builds go through approval and then the final checklist ("Diag builds").

## Things not to say or do

Rules: `preferences.md` → Process.

- Don't say a zip is unverified or that this machine has no compiler. The owner checks the build.
- Don't put build-warning cleanup in review. Don't make project tasks for compile errors.
- Don't change project structure, folders, file types, or naming without owner approval (the "COLD START" rule).
- Don't use a wiki for trait data. Use in-game logs and code (`preferences.md` → Soul Shop / traits data).
- Don't propose F-key toggles or bind anything to F12 (`preferences.md` → Probes / logs / hotkeys).

## Models and workers

Rule: `preferences.md` → Process → "Workers: Auto only", "Future TraitLocker build work sent to Claude", "Questions/analysis go to their own fresh worker", "Source-code behavior questions".

- Use Auto (inherit) unless the owner names a model in that request. If the named model is unavailable, ask first. Don't substitute another model.
- Report which model handled the work in every completion summary.
- A Claude build worker stops after the code changes. It runs no substitute compile checks and does not create the zip. A separate worker creates the zip.
- Questions and analysis go to their own worker in parallel. Builds stay serialized on one worker.
- Don't message a running agent unless the current request asks for it.

## Task list conventions

Rules: `preferences.md` → Process → "TODO list item titles" and "For logging items".

- TODO titles carry their 1-based position, for example `4 - Title`. Renumber when the order changes. Remove the prefix when an item leaves the TODO list.
- Logging items move from review to done once LogOutput confirms the change. They need no separate owner approval.

## Playtests

Rules: `preferences.md` → Process → "Playtests" and "Playtest expects", plus the workflow's naming rules.

- **The owner runs the whole session** and then reports details and the log. Don't direct live play-by-play or send step-by-step instructions during the session.
- **Ask for `LogOutput.log` before any game relaunch.** A relaunch clears the log. The path is in [`pick-up-traitlocker.md`](pick-up-traitlocker.md) → "Current owner setup".
- **Expect files list open checks only.** Remove approved and obsolete items. Say "dim animation", not just "dim". Never list F12 as a player check. Don't list a local-build-succeeds check, because the owner reports failed builds without prompting.
- **Markers:** `TraitLocker 1.0.NNN` / `pickerNNNN=1`. Builds with a fourth version part use an underscore in the marker, for example `picker1131_1=1`, and a dot in file names, for example `playtest-1131.1-expect.md`.
- If a LogOutput runs past about 2,500 lines, propose deleting high-traffic messages that are no longer needed. Retire logs and probes by deleting them from source, not with flags (`preferences.md` → Probes / logs / hotkeys).
- After a playtest, report findings and queue proposals. Wait for Ready before building.
