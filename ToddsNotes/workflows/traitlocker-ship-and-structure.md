# TraitLocker ship workflow and docs structure (cold-start guide)

Read `workflows/pick-up-traitlocker.md` first. Then read this before any TraitLocker build, doc, zip, or file move. Also read `INDEX.md` in `docs/v100-traitlocker/`. Interaction rules are in `workflows/interact-with-the-user.md`. Do not create new folders, file types, or naming schemes. If something does not fit, ask the project owner first.

## When to build
- Only a **compile failure** (DumDum pastes a failed `build.log`) gets an immediate hotfix: same-purpose 4th-term bump (1.0.131 -> 1.0.131.1). Max 4 version parts.
- Everything else (bug fix, probe fix, feature, rework) is only **queued** in `build-queue.md` "Next build" until DumDum says **Ready**. Playtest feedback alone never starts a build.
- Before shipping a fix, describe the planned fix (enough detail to evaluate) and wait for Ready. A pre-staged build stays HELD and unreleased until Ready.
- New purpose = bump the 3rd term (1.0.131 -> 1.0.132). Never five parts.
- Workers: Auto only (omit `model`). Other models only if DumDum names one.
- When the build worker is Claude, that worker stops after the code changes. It does not run substitute checks in place of a compile, and it does not create the zip. A separate worker creates the zip after the code changes. Auto workers are unchanged by this rule. (2026-12-20)

## Zips (never revise an archived zip)
- All zips live in `docs/v100-traitlocker/archive/zips/RL2_TraitLocker_vX.Y.Z[.N].zip`. Flat root: `TraitLocker/`, `APPLY.md`, `build-queue.md`, `playtest-NNNN-expect.md`, `SHIP-NNNN-NOTE.txt`. No zip at the docs root.
- A shipped zip is immutable. Any fix = a new version and new zip. (1.0.131 was rezipped in place by mistake on 2026-12-12; do not repeat.)
- Never delete a shipped zip. An unreleased HELD zip may be deleted/renamed only if DumDum approves.

## Docs layout, `docs/v100-traitlocker/` (live root only)
- Keep at root: `INDEX.md`, `APPLY.md`, `build-queue.md` (Latest + Next ONLY), `change-log.md` (older shipped builds, newest first), `MANIFEST.md` (history, add one top bullet per ship), `fallbacks-inventory.md`, `TraitLocker/` (live source), `maps/`, `media/`, current + previous `playtest-NNNN-expect.md`, and `SHIP-NNNN-NOTE.txt`.
- Naming: 4th-term builds use a dot: `playtest-1131.1-expect.md`, `SHIP-1131.1-NOTE.txt`, markers `picker1131_1=1`. New-purpose builds: `playtest-1132-expect.md`, `picker1132=1`.
- Playtests: root keeps **current + previous only**; older expects move (never delete) to `archive/playtests/`, with an INDEX.md row marked "(archived)".
- Logs and build logs go to `archive/logs/` (and `archive/builds/`); older probes to `archive/probes/`; images to `media/`.
- Items considered and dropped from the project go in `archive/obsolete-items.md`.
- Retired probes are documented in `archive/retired-probes.md`. Future retired probes go in that same file.
- Agent-only notes go in top-level store `internal/`: ship briefs as `internal/ship-NNNN-brief.md` and `internal/ship-NNNN-tl###-###.md`. A held/next build's notes (and any staged changed file) use the same flat `ship-NNNN-*` names. **No staging/scratch folders.**
- Playtest expects: only open checks; remove approved items; "dim animation" wording; never list F12 as a player check; do not list a local-build-succeeds check.

## Ship checklist (every released build)
1. Bump `TraitLocker.csproj` `<Version>`, `Plugin.cs` `PluginVersion`, boot marker line (`pickerNNNN=1 tl###=1 ...`) and summary string.
2. Write `playtest-NNNN-expect.md`, `SHIP-NNNN-NOTE.txt`, update `APPLY.md`, `build-queue.md` (Latest + Next), `change-log.md`, `MANIFEST.md`, `INDEX.md`; archive the older playtest expect.
3. Zip flat into `archive/zips/`. Never touch older zips. Then run `scripts/grepArchiveZip.bat` with the whole version number. If that new zip has not synced to the local archive, copy it there. Do not edit the bat.
4. Reply to DumDum in the Dec 7 structure (see `preferences.md` reply-structure rule): bold version ready + zip link, 2-3 bullets of TL items, Expect link + markers. Dim animation is approved.

## Misc
- Tracker/notes: TL-### ids are the user's vocabulary; quote them in replies to DumDum.
- Hotkeys: remove every F-key change from source. Never bind probes to F12. Dim animation is approved.
- Redraw/perf: see preferences redraw policy (minimize redraws per locked feature; preload/frame-spread/keep-host only after DumDum locks that feature).
- Probes default ON unless extremely noisy (then OFF). Retire logs/probes by deleting from source — no flag gates.
- Do not tell DumDum that a zip is unverified or that this VM has no compiler. DumDum checks the build.
