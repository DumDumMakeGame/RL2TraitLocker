# Project preferences

Standing rules only (dated). Ship history → `docs/v100-traitlocker/change-log.md`. Cold-start pickup → `workflows/pick-up-traitlocker.md`. Ship and layout → `workflows/traitlocker-ship-and-structure.md`.

## Process

- COLD START: before any TraitLocker build, doc, zip, or file move, read `workflows/pick-up-traitlocker.md`, then `workflows/traitlocker-ship-and-structure.md` (build gating, zip immutability, docs layout/naming, no new folders). Interaction rules are in `workflows/interact-with-the-user.md`. Do not change project structure without DumDum's approval. (2026-12-12 / 2026-12-24)
- Only build failures (compile errors from a failed local `build.log`) get immediate hotfix builds (same-purpose 4th-term bump). Every other build waits on DumDum's **Ready** and is queued in `build-queue`; a held pre-staged zip is not released. New-purpose builds bump the 3rd term. Max **4** version parts. (2026-12-12)
- "Do that" / "go ahead with the plan" / any request to change the mod = **queue the change only** (build-queue entry, HELD). Writing code and building a zip happen **only** after DumDum's explicit **Ready**; never infer Ready from approval of a plan. (2026-12-14)
- Queue writes: the coordinator writes build-queue entries itself. Do not start a worker just to queue an item. (2026-12-20)
- Never revise previously archived zips; any fix ships as a new version zip. (2026-12-12)
- After a new zip ships, the only zip check is to run `scripts/grepArchiveZip.bat` with the whole version number, such as `1.0.156`. Do not edit the bat. Use its result to see whether that build has synced to the local environment. If that new build has not synced, copy that zip into the local archive the bat checks. Do not search the machine for the archive. Never sync older zips locally. (2026-12-21 / 2026-12-23)
- Reply structure (Dec 7): lead with Yes./No./Partial. in 1–3 short sentences; quote TL-### ids; ship = bold **version** ready + zip link, 2–3 TL bullets, `Expect:` link + markers; dim animation is approved and is no longer a paused line; one-line progress + worker link when delegated; end questions with a single queue/ship ask. (2026-12-12)
- TODO list item titles are prefixed with their 1-based position and ` - `, for example `4 - My super awesome TODO item`. When the list order changes, renumber the remaining titles. When an item moves off the TODO list, remove the order prefix from its title. (2026-12-22)
- For logging items, move them from review to done once the change is confirmed in LogOutput. No separate DumDum approval is needed for those log-only checks. (2026-12-22)
- Do not put build warning cleanup in review, now or in the future. DumDum's local build is the check. (2026-12-23)
- Do not make project tasks for compile errors. A failed local build still gets an immediate hotfix. (2026-12-23)
- Questions/analysis go to their own fresh worker in parallel; don't queue them behind the build worker. Builds stay serialized on one worker. (2026-12-14)
- Source-code behavior questions go to the dedicated code-query worker (Source code queries, bc-a7a0fe3c-be9f-592f-aa24-0d8e2f1949ce). That worker may also inspect Assembly-CSharp.dll. Do not start a fresh worker for those questions. (2026-12-19)
- Workers: Auto only (omit `model` / inherit) unless DumDum names a model in that request. Do not send work to non-Auto agents without DumDum's direction. Do not message a running agent unless the current request asks for it. Report which model handled the work in completion summaries. If DumDum names a model that is unavailable, do not substitute another or start the work; ask first. (2026-12-06 / 2026-12-07 / 2026-12-14 / 2026-12-18)
- Playtests: DumDum runs the full session and reports details/log; agent does **not** direct live play-by-play. Ask for LogOutput **before** any game relaunch (relaunch clears log). (2026-11-23)
- Playtest expects: keep only open checks; remove approved/obsolete items. Prefer “dim animation” wording. Never list F12 as a player check. Do not list a local-build-succeeds check; DumDum reports a failed local build without prompting. (2026-12-06 / 2026-12-22)
- “Dim paused” = **dim animation** work paused (not the static dimmed look). Dim animation approved on current performance. Do not say dim animation is still paused. (2026-12-22)
- Before shipping a product fix, describe it with enough implementation detail for DumDum to evaluate/approve. (2026-11-28)
- Diag builds = info/grep only (no approve / no final-test checklist). Product builds: approve → final checklist. (2026-11-07)
- The TraitPickerShell config file will eventually be removed. All reads and re-reads of it go away with it. Do not treat config reload work as a lasting fix. (2026-12-19)
- When eliminating config knobs one at a time, name the next knob as soon as removal of the previous one is queued on a worker. Do not wait for that queue write to finish. (2026-12-19)
- Future TraitLocker build work sent to Claude stops after the code changes. Claude does not run substitute checks for a compile, and does not create the zip. A separate worker creates the zip after those code changes. Auto workers are unchanged by this rule. (2026-12-20)
- Do not tell DumDum that a zip is unverified or that this VM has no compiler. DumDum always checks the build. (2026-12-21)
- Picker timing leftovers live in `docs/v100-traitlocker/picker-timing-held.md`. When a future build includes one of those items, remove it from that doc. (2026-12-22)
- Items that were under consideration and will not be included go in `docs/v100-traitlocker/archive/obsolete-items.md`. That is the removal path. Do not leave them on the held queue. (2026-12-22)
- Retired probes are documented in `docs/v100-traitlocker/archive/retired-probes.md`, one section per probe, outside source. Future retired probes go in that same file. No probe code stays in source. (2026-12-22)
- 1.0.165 is based on 1.0.164, not 1.0.164.1, so the temporary 1.0.164.1 reroll override and confirm logs are not carried forward. (2026-12-23)
- Invalid trait locks have three categories: an id that maps to no trait, a trait the game has removed such as Mesomorph, and a real trait TraitLocker excludes such as Antique. A lock repair test covers all three. (2026-12-23)

## Redraw / perf

- Redraw policy: while look and feel is in development, do full redraws on picker open; once a feature's look and feel is locked in, minimize redraws for it as much as possible (reuse/cache). This is a **minimize-on-locked-features** rule, **not** a hard ban on partial redraws. Perf features (preload, frame-spread, keep-host) re-enable **per locked feature** only after DumDum declares that feature locked. (2026-12-14)

## Probes / logs / hotkeys

- Probes: default **ON** unless likely extremely noisy (then OFF). When retiring logs or probes, **delete from source** — do not gate with flags/budgets. If a LogOutput exceeds ~2500 lines, propose high-traffic messages that are no longer needed for deletion. Prefer removing dead reflection crawls that only cause Harmony warnings. (2026-12-05 / 2026-12-04)
- Never bind probes to **F12** (OS/game screenshot). No new F-key A/B toggles. (2026-12-14 / 2026-11-22)
- Remove every F-key change from TraitLocker code, including F2, F3, and F9. (2026-12-22)

## Picker product

- 1.0.136 approved: scroll position good (`ScrollBarInput_RL` disabled on picker host fixes pick nudge; entry-row edge flush via `TL_SplitRow_N`). (2026-12-14)
- Just-in-view: selected entry fully in view plus half of the next entry toward scroll direction only (down: half below; up: half above) — not both pads at once. (2026-12-06)
- Locked-in config: hardcode the approved constant and remove the config key/reader. **JustInViewPadKnob** locked at **0.8**. Queue the same for any earlier locked-in knobs still exposed as config. Temporary tuning knobs (e.g. ease duration) OK until DumDum locks them. (2026-12-06)
- ForceUpdateCanvases open-only (`ScrollOnOpen`); not on pick-index steps; no extra path guards. (2026-12-06)
- Scroll Stop must not write bar; leave wherever it was; new tween from live scroll to absFlush target (even if native AutoScroll Stop may write bar). (2026-12-05)
- Picker scroll: linked `verticalScrollbar.value` only — no `verticalNormalizedPosition` fallback / bare `norm=1f` without bar. (2026-11-30)
- Picker hold-repeat: Rewired `Window_Vertical` JustPressed; config toggle default **true**. Hold-key scrolling feel approved (1.0.127). (2026-12-05 / 2026-12-06)
- Enabled PICK set is stable while the current picker is open (only the other shop upgrade’s selection can change it). (2026-12-05)
- Picker nav: two methods only (open + pickIndex change); Stop then new tween from live; product `*Probe` files renamed off probe naming where productized. (2026-12-05)
- Picker keys/hover: only mutate internal PICK index; one `ApplyPickSelection(i)` does EventSystem + exclusive highlight + scroll-to-selected. (2026-11-28)
- Trait picker hosts on its **own independent Canvas** (not Hut/OmniUI/Soul Shop shell). Park Soul Shop input via `SetInputIsEnabled` / dummy ActiveWindow while open. Stock Player Info Card stays vanilla. Never BaseOmniUI/Blacksmith lifecycle Harmony; never Harmony-patch open-generic `BaseOmniUIWindowController` (esp. `SetSelectedEntryIndex`). (2026-11-16 / 2026-11-28)
- DisablePick: **only** the other custom Soul Shop slot’s selected trait (10000↔10001). Never disable the open picker’s current trait. None and Random stay selectable on both. (2026-11-22)
- Prefer Blacksmith disabled-button UX as reference for disabled PICK. (2026-11-22)
- Trait picker CanvasScaler copy from Soul Shop (TL-247) approved. (2026-11-22)
- ScrollRect product lock: Graphic always on + RectMask2D always on; live `ScrollRectGraphicAlpha` (default ≈0) for debug. (2026-11-21)
- Product shop look while picker open: **tint dim** (not RealTimeBlur). Keep/re-fire Soul Shop OnOpen blur path (`BehindSolo`) for picker-open lifetime; restore/OnClose-equivalent only on picker close. (2026-11-23 / 2026-11-22)
- Chosen trait text updates immediately on PICK confirm (approved). (2026-12-05)
- SELECT open: keep shop Selected without visualPin safety-net repaint; no clear-then-pin. (2026-11-30)
- Prefer native game behavior over custom reimplementations; probe first when unsure. (2026-10-07)

## PlayerCard locks (hardcode; remove live keys)

- `pickRightInset` **28**; `centerTitleDesc` mid-on; `centerIcon` true; `textLeftInset` **10**; `textRightMargin` **150**; `preLinePad` **10** / `postLinePad` **5**; scrollbar width **23**; top CategoryClean h20; divider color RGB 0.57/0.48/0.37 A 0.85; Empty5 gaps; PICK Soul Buy/SELECT chrome approved. All PlayerCard live knobs temporary until locked then hardcoded; remove `TraitLocker.playercard.json` / poller when settled. (2026-11-09 / 2026-11-07 / 2026-11-03)

## Soul Shop / traits data

- Custom upgrades: populate library `Title` / `Description` / `StatsTitle` only; on entry UI override **selection and toggle only**. Purchase state by shop type IDs (10000/10001). Heir locks: 10000→TraitOne; 10001 alone→locks TraitOne / TraitTwo random; both→10000 TraitOne + 10001 TraitTwo. (2026-10-05)
- None then Random first in catalog. None desc: "Elevator music is a bit too exciting for you.\nTrait is empty during Character Select." Random desc: "You thrive in the chaos of the world!\nTrait is random during Character Select." Icons: None=`Skilltree_Locked_Icon`; Random=`Icon_Skilltree_RandomizeChildren`. Antique unsupported — exclude. (2026-11-14 / 2026-11-15)
- Trait reference data: in-game / TraitLocker logs and code only — no wiki as source of truth. (2026-11-03)
- Keep Soul Shop unlocks in vanilla `SoulShopTable` / EnsureSave — do not migrate to TraitLockerSave unless asked. (2026-11-03)
- Maintain `docs/v100-traitlocker/fallbacks-inventory.md` when any fallback is added/removed/status-changed. (2026-11-30)

## Docs / deliverables / machine paths

- Live maps: `docs/v100-traitlocker/maps/`. Playtests at root: current + previous only; older → `archive/playtests/`. All zips under `docs/v100-traitlocker/archive/zips/` (none at docs root). `build-queue.md` = Latest + Next only; prior ships → `change-log.md`. (2026-11-22)
- New Context files: place for findability (INDEX / archive / maps / live root) — do not dump ambiguous files at root. (2026-11-22)
- Deliver updates as copy-ready zips under `docs/v100-traitlocker/` (APPLY.md). Local project: `C:\repos\RL2_TraitLocker`; keep durable `cursor_notes.txt` there. Primary log: `C:\Program Files (x86)\Steam\steamapps\common\Rogue Legacy 2\BepInEx\LogOutput.log`. (2026-11-16 / 2026-10-01)
- IconViewer is a separate mod/pack with its own ≤4-part versioning. (2026-11-08)
- Only one BepInEx plugin DLL when testing TraitLocker vs SoulShopAndHeirsInvestigation (`1 plugin to load`). (2026-10-04)
