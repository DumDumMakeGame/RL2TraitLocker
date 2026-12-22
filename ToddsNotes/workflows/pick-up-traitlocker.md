# Pick up TraitLocker (cold start)

Read this first when you start or resume work on this Project. It tells you what the project is, which files win, what to read and in what order, and which live docs are stale.

## What the project is

- **TraitLocker** is a Rogue Legacy 2 BepInEx plugin. It adds two custom Soul Shop upgrades (shop type ids **10000** and **10001**) that open a trait picker on its own independent Canvas. The traits picked there become heir trait locks at Character Select.
- **IconViewer** is a separate mod with its own versioning. Its docs live in `docs/iconviewer/` and do not follow TraitLocker's ship workflow.
- Versions have at most four parts (`1.0.174`, `1.0.131.1`). A new purpose bumps the third part. A hotfix for a compile failure bumps the fourth.

## Roles

- **Project owner:** runs the game, compiles locally, playtests, reports logs, and is the only one who says **Ready**. Owner approval is required to change project structure.
- **Coordinator:** talks to the owner, writes build-queue entries itself, keeps builds serialized on one build worker, sends questions to separate workers in parallel, and reports which model did each piece of work.
- **Worker:** does one assigned task. Build workers change code and ship zips only after Ready. Question and analysis workers read and report. A worker does not message other agents unless asked, and does not edit coordinator-owned files.

Coordinator-only rules in `preferences.md`: queue writes, the code-query worker routing, serialized builds, and when to message running agents. The rest applies to everyone.

## Precedence

When two docs disagree, trust them in this order:

1. [`preferences.md`](../preferences.md)
2. [`workflows/traitlocker-ship-and-structure.md`](traitlocker-ship-and-structure.md)
3. [`docs/v100-traitlocker/INDEX.md`](../docs/v100-traitlocker/INDEX.md) and [`build-queue.md`](../docs/v100-traitlocker/build-queue.md)
4. Live source in `docs/v100-traitlocker/TraitLocker/`, for what the code actually does
5. Maps, `MANIFEST.md`, and leftover plans at the docs root: historical, may be stale

If live source disagrees with a doc about behavior, the source is right. Treat the doc as stale.

## Read order

1. This file.
2. [`preferences.md`](../preferences.md): standing rules for process, replies, playtests, and product locks.
3. [`workflows/traitlocker-ship-and-structure.md`](traitlocker-ship-and-structure.md): build gating, zip rules, docs layout, naming, and the ship checklist. Required before any build, doc change, zip, or file move.
4. [`workflows/interact-with-the-user.md`](interact-with-the-user.md): how to talk to the owner, and playtests.
5. [`docs/v100-traitlocker/INDEX.md`](../docs/v100-traitlocker/INDEX.md): which source file owns which behavior.
6. [`docs/v100-traitlocker/build-queue.md`](../docs/v100-traitlocker/build-queue.md): the latest ship and the next build. The current `APPLY.md`, playtest expect, and SHIP note are linked from there.

Read the maps, `change-log.md`, `MANIFEST.md`, and the archive only when a task needs them.

## Where things live

All paths are relative to the Project store root.

| Path | Contents |
|---|---|
| `preferences.md` | Standing rules (dated) |
| `workflows/` | Cold-start guides (this file, ship workflow, interaction) |
| `scripts/grepArchiveZip.bat` | The only post-ship zip check. Do not edit it. |
| `docs/v100-traitlocker/` | Live TraitLocker root: INDEX, APPLY, build-queue, change-log, MANIFEST, fallbacks-inventory, future-improvements, picker-timing-held, current and previous playtest expects, SHIP notes |
| `docs/v100-traitlocker/TraitLocker/` | Live source (the explicit csproj Compile list is the file set) |
| `docs/v100-traitlocker/maps/` | Hot-path reference maps |
| `docs/v100-traitlocker/archive/zips/` | Every shipped zip. Shipped zips are immutable. |
| `docs/v100-traitlocker/archive/` | Older playtests, probes, logs, builds, `obsolete-items.md`, `retired-probes.md` |
| `docs/v100-traitlocker/third-party/Assembly-CSharp.dll` | Game assembly for IL and source questions |
| `internal/` | Agent-only notes, such as ship briefs `ship-NNNN-*.md`. Not owner deliverables. |

Live tasks are tracked as **TL-###** ids in the Project task list, not in `notes.md` or `notes.migrated.md`. Quote TL ids exactly. They are the owner's vocabulary.

## Current owner setup

Owner-specific facts. If the owner changes, update this block only.

- Owner: DumDum.
- Local project: `C:\repos\RL2_TraitLocker`. A durable `cursor_notes.txt` lives there. It is not in any store, so the owner holds it.
- Primary log: `C:\Program Files (x86)\Steam\steamapps\common\Rogue Legacy 2\BepInEx\LogOutput.log`.
- Load only one BepInEx plugin DLL when testing TraitLocker (`1 plugin to load`).
- A source-code query worker may be named in `preferences.md`. That worker id belongs to this Project instance. If it doesn't exist after a restore, ask the coordinator or owner where code questions go.

## Snapshot (goes stale)

As of 2026-12-24: live source and latest ship are **1.0.174**, and no next build is queued. `build-queue.md` always wins over this line.

## Stale docs and known contradictions

Treat each of these as stale. Don't "fix" them by changing code or config. Raise a doc fix with the coordinator instead; doc structure changes need owner approval.

- **Hold-repeat toggle.** `preferences.md` (Picker product) still says the hold-repeat config toggle defaults to true. Live `PickerInputNav.cs` says hold-repeat is always on and `EnableRewiredHoldRepeat` was removed. Follow the source: there is no toggle.
- **`maps/picker-live-layout-knobs.md`.** It still describes live `[TraitPickerShell]` knobs and cfg reload. The keys were removed in 1.0.153, and 1.0.166 stopped creating the empty section. Preferences say the config file will be removed and that config reload is not a lasting fix. Do not tune through config.
- **`MANIFEST.md` header.** It still opens as "Field Probe 0.5.1". The file is still the per-ship history the ship checklist updates. Use `change-log.md` for recent ships.
- **`fallbacks-inventory.md` header.** It still describes an older live source version. Later rows are current. Keep maintaining it whenever a fallback changes.
- **`future-improvements.md`.** Its text references older source versions. Its items are unqueued and unapproved. They are not next-build work.
- **`INDEX.md`.** Its first line points to `structure-efficiency.md` as the structure plan. That file is a 2026-11-22 snapshot, not current structure law; the workflow is. The INDEX row for `playtest-1124c-log-review.md` points to a file that is no longer at the live root.
- **`maps/pick-text-color-sites.md`.** Its line numbers are old. Method names still help.
- **Leftover root plans** (`hold-repeat-feel-methods.md`, `native-soulshop-scroll-easing.md`, `picker-input-soulshop-lock.md`, `picker-nav-overhaul-plan.md`, `plan-1116-fixes.md`, `project-review-1143.md`, `review-tl515-overlay-session-1144.md`, `soulshop-open-probe-retire-candidates.md`, `tl472-slim-128.1.md`, `build-1121.2-warnings.md`, `APPLY-BASELINE.md`, `structure-efficiency.md`). They are shipped, superseded, or one-off reviews. They are history, not instructions.
- **`notes.migrated.md` and `docs/rules-review.md`.** They are frozen. Some lines in them are stale. Do not treat them as a TODO list or as current rules.
- **Absolute links.** `build-queue.md`, `change-log.md`, and a few older root docs link with absolute `/cursor/stores/<store-id>/…` paths. If this Project is restored into a different store, those links break. Resolve them relative to the store root.

Do not restore retired probes, removed config keys, F-key toggles, or obsolete items from archive docs unless the owner asks.
