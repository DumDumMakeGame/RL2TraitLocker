# Retired TraitLocker probes — 1.0.161 TL-596

These probes were deleted from live source in 1.0.161. Recreation does not need to be one-to-one. Each section is enough to rebuild a similar troubleshooting probe later. Do not restore these from this doc into product code unless DumDum asks.

Live source when documented: TraitLocker 1.0.160 under `docs/v100-traitlocker/TraitLocker/`.

## 1. `[OCPROBE]` open and close timings

**What it logged.** Tag `[OCPROBE]`. Info-only. Every line carried `id=open#N` or `id=close#N` (counters reset on each Town visit), `f=` `Time.frameCount`, `ut=` `Time.unscaledTime`, and `rt=` `Time.realtimeSinceStartup`. Elapsed milliseconds always came from `Stopwatch`, never from `unscaledTime`.

Open events:
- `select` — SELECT frame, previous frame delta `dtPrev`, and mouse `pointerDownToSelectMs` when PointerDown was stashed.
- `open` — `branch=cache|rush|sync`, `reopenSettleMs`, `rushMs`, `syncMs`, `openIdx`, `cacheReady`, `dummyReuse`, `showCached`, `total`, and a `steps=` list.
- `openFrames` — frame deltas `d1 d2 d3` for the three frames after SELECT. Those next-frame deltas include engine work after our methods return.
- `openAnim` — `startLagMs`, `maxDtMs`, `frames`, `framesOver33`, `framesOver50`, `realDurMs`.

Cached-open step keys: `rebind`, `setActive(wasInactive=)`, `hostRest`, `drawn`, `enterOpening`, `stashBuy`, `wmOpen(miss=)`, `scaler`, `behindSolo`, `mute`, `armSteal`, `dim(rewalk=)`, `openAnim`.
ArmSteal step keys: `park`, `stashEs`, `preferBuy`, `muteBar`, `lockSr`, `fixNav`, `probe`, `enterActive`. Nested fixNav keys: `ensureBtn`, `fixBars`, `muteSrKeys`, `wireNav`, `selectCur`, `barInputRlOff`, plus `scrollOnOpen=cache|remeasure`.

Close events:
- `closeStart` with `reason=esc|pick`
- `restoreDue` when the 0.4s timer first came due: `sinceCloseMs`, `escKey`, `cancelBypass`
- `restoreReleased` after Esc hold cleared: `heldMs`, `heldFrames`, `which=key|bypass`, `escUpFrame`
- `restore` with `src=close|reopen`, `sinceCloseMs`, `total`, `sameFrameAsFinishClose`, restore step keys, and frame deltas `dPrev d0 d1 d2`
- `finishClose` with `total`, `dimTickMs`, finish step keys, and `d1 d2`
- `firstShopInput` with `sinceRestoreMs`, `sinceCloseMs`, `kind=confirm|cancel|vert`

Restore step keys: `clearAwDefer`, `disarm`, `restoreMute`, `restoreEs`, `forceCg`, `heal`, `bar`, `ctrlInput`, `aw(miss=)`, `probeBegin`, `probeRestoreForce`, `probeEnd`, `keyboard`, `wmClose(miss=)`, `forceAwEsc(miss=)`.
FinishClose step keys: `hideDrawn`, `hostRest`, `resetIdx`, `restoreBranch=reopen|pending|done|run`, `restoreDim`, `refreshChrome`, `behindSolo`.

**Where it hooked.** File `OcProbe.cs`. Hooks:
- `SoulShopEntryChromePatches` SELECT prefix called `NoteSelect`. PointerDown stash called `NotePointerDownSelect`.
- `SoulShopTraitPicker.BeginFromSelect` timed reopen settle and called `BeginOpen` / `EndOpen` for cache, rush, and sync.
- `ShowCached` wrapped each open step with `TimeOpen` / `OpenStep`.
- `PickerInputNav.FixNavAndSelectCurrent` wrapped fixNav steps.
- `SoulShopConfirmSteal.ArmSteal` wrapped arm steps. `ForceRestoreShopInput` and `CompleteDeferredShopRestore` wrapped restore steps.
- `SoulShopOverlaySession.EnterClosingTween` called `NoteCloseStart`. `Tick` called `NoteRestoreWait`. `CompleteRestore` wrapped restore steps.
- `FinishClose` wrapped hide/restore/chrome/blur steps.
- `BeginOpenAnim` / open-anim done called `NoteOpenAnimStart` / `NoteOpenAnimDone`.
- `SoulShopTraitPicker.Tick` called `OcProbe.Tick` and timed `SoulShopUiDim.Tick` as `dimTickMs`.
- Confirm / cancel / vertical prefixes called `NoteShopInputAllowed` on the first unblocked shop input after restore.
- Town `sceneLoaded` called `ResetTownVisit`.

**Question it answered.** Where picker open and close hitch: SELECT-to-visible, which C# step is slow, engine cost on the following frames, whether close restore waited on Esc, and when shop input actually returned.

**How to recreate.** Add a static helper that records Stopwatch steps into one string and logs once per event. Stamp frame, unscaledTime, and realtime. Tick a frame-delta accumulator from the picker Update. Wrap the same product methods; do not change the 0.4s restore timer, Esc hold, or dim behavior. Put elapsed ms on Stopwatch. Log `d1` after the event frame because end-of-frame canvas rebuild belongs to the next delta. Never bind this to F12.

## 2. `[SLOTPROBE]` save-slot identity

**What it logged.** Tag `[SLOTPROBE]`. Info-only. Never wrote native save data.

```
[SLOTPROBE] tl583=1 where=Awake|MainMenu|Town|beforeTraitRead IsInitialized=0|1 CurrentProfile=N path=... store=... user=...
```

Failure: `[SLOTPROBE] tl583=1 where=... FAIL ...` or `LoadCurrentProfileData postfix FAIL`.

`path` came from `SaveManager.GetFullFilePath(CurrentProfile, SaveDataType.GameMode, false)`. `store` came from `StoreAPIManager` `StoreType` or `GetPlatformDirectoryName`. `user` came from `StoreAPIManager.GetUserIDString` only when `m_storeInstance` existed. Missing store logged `store=missing user=skipped`.

**Where it hooked.** `SaveSlotIdentity.LogProbe`. Called from `Plugin.Awake`, MainMenu and Town `sceneLoaded` via `SaveSlotIdentity.OnSceneLoaded`, and the `SaveManager.LoadCurrentProfileData` postfix immediately before `TraitLockerSave.LoadAfterSaveSlot`.

**Question it answered.** Which save slot, store, user id, and save path were live when chosen traits loaded, and whether Awake ran before the selected slot finished loading.

**How to recreate.** Keep the product section reader `BuildSectionName` (`StoreName-UserID-SaveSlot`, fallbacks `NoStore` and `NoID`). Add a one-line identity dump at Awake, MainMenu, Town, and just before the trait-key read. Read `SaveManager.IsInitialized` and `CurrentProfile`. Do not write the native save. Do not call `GetUserIDString` unless the store instance exists.

**Product kept in 1.0.161.** `BuildSectionName` and the `LoadCurrentProfileData` postfix that loads chosen traits. Probe logs and the path/store dump went away.

## 3. `[SHOPSTEAL] shopInputProbe`

**What it logged.** Tag `[SHOPSTEAL]`. Line started `shopInputProbe=1 tl504=1 tl507=1 phase=... reason=...` and included `armed`, `muted`, `closing`, `wmdummyHeld`, `awDefer`, `esStash`, `postCloseEsc`, live CanvasGroup `cgLive` / `blocks`, raycaster `ray`, force-restore results `forceCg heal es aw`, EventSystem selection name, `GetInputIsEnabled` (always `-1` on this RL2 build because `WindowManager` has no such method), scrollbar `barNav` / `barInteractable` / `barNavStash`, ScrollRect `srVert` / `srLockStash`, `entryIdx`, OmniUI enabled/disabled behaviour counts, `prefixHits`, and a Rewired brief `rw=1 mapsEn=N`.

Phases: `reopen.arm`, `disarm.begin`, `restoreForce`, `restoreForce.skipArmed`, `disarm.end.esc`, `disarm.end.pick`.

**Where it hooked.** `SoulShopConfirmSteal.LogShopInputProbe`. Called from `ArmSteal` after fixNav, from `CompleteDeferredShopRestore` at begin and end, and from `ForceRestoreShopInput` after the restore writes. Helpers `ProbeGetInputIsEnabled` and `ProbeRewiredBrief` lived in the same file. A duplicate unused `SoulShopMute.ProbeGetInputIsEnabled` also existed.

**Question it answered.** After picker open or close, whether shop mute, ActiveWindow dummy, EventSystem selection, scrollbar lock, and OmniUI prefixes actually released, and whether shop input was live.

**How to recreate.** After arm and after restore, snapshot the tracked Soul Shop WindowCanvas: CanvasGroup interactable/blocksRaycasts, GraphicRaycaster enabled, first Scrollbar navigation and interactable, first shop ScrollRect vertical, selected entry index from the live shop controller, EventSystem current selection, and steal/mute/dummy flags. Prefer QuietAccess over AccessTools. `GetInputIsEnabled` is missing on this build; logging `-1` is expected. Do not call `SetInputIsEnabled(false)`.

**Product kept.** `[SHOPSTEAL]` product logs such as abort, hold-settle, and Esc block lines. Only the `shopInputProbe` snapshot went away.

## 4. `[PICKINPUT]` info dumps

**What it logged.** Tag `[PICKINPUT]`. Info dumps, not the failure warnings:
- `scrollBarInputRlOff=1` with disabled/found counts
- `scrollBarInputRlRestore=1`
- `Bind` with scroll ease and TL-497 flags
- `fixNav=1` with `ensureBtn`, `selectCurrent`, `pickIdx`
- `scrollTween` start, instant fallback, and instant-zero lines

Budget fields `_applyLogBudget`, `_confirmLogBudget`, `_vstepLogBudget`, `_selVerifyBudget`, and `_confirmSkipLogBudget` were incremented/decremented around nav ticks. `LogSelectedOnKey` built an EventSystem snapshot and never wrote it.

**Where it hooked.** `PickerInputNav.cs` LogInfo sites in `DisablePickerScrollBarInputRl`, restore, `Bind`, `FixNavAndSelectCurrent`, and `StartTweenManagerScroll`.

**Question it answered.** Whether picker nav hardened on open (PICK buttons ensured, current row selected, ScrollBarInput_RL disabled) and whether scroll used TweenManager or the instant fallback.

**How to recreate.** On picker open, log ensure-button count, selected index, and ScrollBarInput_RL disable count. On scroll start, log from/to bar values, duration, and whether TweenManager returned a handle. Keep FAIL warnings. Cap or drop per-step hold logs so Up/Down does not flood LogOutput.

**Product kept.** `[PICKINPUT]` FAIL warnings. Install still returns a patch count to Plugin.

## 5. `[TraitLocker][LOAD]` timings

**What it logged.** Tag `[TraitLocker][LOAD]`. `stage=... ms=...` plus optional detail. Stages included Plugin.Awake begin/end/DDOL/config/catalog/Harmony installs, SceneHookInstalled, SceneLoaded, SceneUnloaded, ActiveSceneChanged, Harmony.TypeArray / GetSoulShopData hot notes, Harmony.HotSummary, Lineage.CreateRandomCharacters begin/end, Lineage.ForceTraits, TraitPickerCatalog.EnsureReady, TraitShopCatalog.EnsureLibrary, TraitCatalog.EnsureBuilt, IconCatalog.TryRegisterIcons, SoulShop.CreateEntries.Postfix, and PlayerCardUiConfig DDOL runner.

Boot markers rode on the Awake begin line: `picker1160=1 tl594=1 tl595=1 ...`.

**Where it hooked.** `LoadPerf.cs`. `LoadPerf.Log` and `LoadPerf.Timed` wrapped Plugin.Awake and several catalog/inject/lineage methods. Scene callbacks also ran product work: PICK template warm, picker Town preload, and TL-588 open-shop clear on unload.

**Question it answered.** How long Awake, catalog build, Harmony install, scene changes, and shop inject took, and whether TypeArray / GetSoulShopData were hot.

**How to recreate.** Wrap the same methods with Stopwatch and log `stage` plus milliseconds. Keep a sceneLoaded hook if you still need Town/preload callbacks. Put boot markers on the first boot line. Do not add OmniUI or Blacksmith lifecycle Harmony.

**Product kept in 1.0.161.** SceneLoaded still warms the PICK template and starts picker Town preload. SceneUnloaded still clears the open-shop handle. Boot markers stay, logged from Plugin without the LOAD tag.

## 6. `tl580 calls/swaps` counter

**What it logged.** Once per second, only while counts changed:

```
tl580 calls=N swaps=M scans=0
```

`_calls` incremented on every `GetSoulShopData` postfix, including vanilla rows. `_swaps` incremented only when a mod row actually replaced the result. `scans=0` was literal text.

**Where it hooked.** `TraitShopSoulShopDataPatch` in `SoulShopCatalogPatches.cs`. `Plugin.Update` called `TickCounter`.

**Question it answered.** Whether the description swap ran at all, and whether swaps stayed zero while a mod row was focused. On 1.0.157, `swaps=0` showed the selected index was being read from `EntryArray` instead of `ActiveEntryArray`.

**How to recreate.** Count postfix entries and successful swaps. Log only when either count changes, at most once per second. Keep the `[DESC]` failure warning. Do not scan the scene from this counter.

**Product kept.** TL-580 swap and `[DESC] tl580=1 GetSoulShopData swap failed`.

## 7. `[COST]`

**What it logged.** Once per shell name:

```
[COST] name=... Title=... BaseCost=... ScalingCost=... MaxLevel=... (intended free=0; library field only)
```

**Where it hooked.** `CostProbe.LogOnce` at the end of `TraitShopCatalog.ApplyTextAndStats`.

**Question it answered.** Whether the in-memory Soul Shop shells were created with the intended free BaseCost and titles.

**How to recreate.** After filling a `SoulShopData` shell, log name, Title, BaseCost, ScalingCost, and MaxLevel once per shell. Do not write SoulShopLibrary or SoulShopTable.

## 8. `[PLAYERCARD][TIMING]`

**What it logged.**
- Rebuild: `reason=PlayerCard.rebuild n=... stripMs cloneMs paintMs iconMs pickMs gapMs layoutMs wrapFixMs tmpRowHMs vCenterMs probeMs totalMs`
- Layout skip: `reason=Layout.skipped ...`
- Layout apply: `reason=Layout.{reason} n=... layoutMs totalMs`

Paint and icon milliseconds accumulated only while `_rebuildTimingActive` was true.

**Where it hooked.** `UiModExperiments.RebuildTraitEntriesOnly` and `ApplyPlayerCardLayout`.

**Question it answered.** Which rebuild or layout stage cost time on picker list build.

**How to recreate.** Time strip, clone, paint, icon, pick split, gaps, wrapFix, TMP row height, vCenter, and total with Stopwatch. Log one line per rebuild and one per layout apply. Keep product `[PLAYERCARD]` rebuild-ok and FAIL lines.

## 9. `[PLAYERCARD][P1]`

**What it logged.** Dock geometry, text wrap widths, wrapFix widths, pickGeo, and pick/icon world corners. Examples:
- `dockRight #N wrapW= leftW= pickW= pickX= rightInset=`
- `textW #N max= titleW= descW=`
- `wrapFix2 #N wrap.w=` plus `WRAP_ASSERT_FAIL` / `STILL_NARROW_AFTER_REAPPLY`
- One-shot `RunPickProbesP1P2`: first two split rows, pick on the right half, pick not overlapping the icon

**Where it hooked.** `EnforcePickCellOnRight`, `ConstrainSplitRowTextToPick`, `FixSplitRowWidths`, and unused `RunPickProbesP1P2`.

**Question it answered.** Whether PICK sat on the right of each split row, wrap width matched content, and title/desc wrap stayed inside the left slot.

**How to recreate.** After layout, log wrap/left/pick widths and pick anchored X for a few rows. Assert wrap width is not far below content width and pick X is on the right half. Compare pick world xmin with icon world xmax. Keep the product dock, wrap, and clamp writes.

## 10. `[PLAYERCARD][H1]`

**What it logged.**
- Live: `spacerClamp n= removedZero= skippedLines= pre= post= nativeLineH= top=`
- Unused one-shot `RunGapHeightProbeH1`: gap rect sums between rows 0-1 and 1-2

**Where it hooked.** `ClampInterEntrySpacerHeights` logged every apply. `RunGapHeightProbeH1` / `DumpGapHeightsH1` were leftover methods and were not on the 1.0.83 product rebuild path.

**Question it answered.** Whether Empty5 pads and top/bottom CategoryClean spacers had the locked heights, and whether zero-pad spacers were removed.

**How to recreate.** After clamping spacer heights, log how many spacers were set, how many zero-height spacers were destroyed, pre/post pad values, and top gap height. Optionally sum rect heights of the first two inter-row gaps.

**Product kept.** The spacer clamp itself.

## 11. `[PLAYERCARD][D1]`

**What it logged.** Native Division Line template dump before strip: path, component list, Image sprite/color, RectTransform, LayoutElement, child Images. Also `cacheNativeLine sprite= color=` when the template color was cached. `nativeDiv SKIP divisionSrc=null` if no Division Line was found.

**Where it hooked.** `DumpNativeDivisionTemplateD1` ran only when `_quietProductRebuild` was false. Product picker rebuild is quiet, so the dump was already skipped on the live path. `CacheNativeLineTemplate` still logged D1 on first cache.

**Question it answered.** What the vanilla Division Line looked like before cloning: sprite, color, height, and whether the template was missing.

**How to recreate.** Before stripping the picker container, find the child named like `Division Line` and log Image, RectTransform, and LayoutElement. Cache sprite and color for later Native53Exact clones. Keep the product clone and color cache.

## 12. PlayerCard split-ok lines

**What it logged.**
- Per row: `[PLAYERCARD] split #N ok wrap= leftSlot= entry= pick= pickSrc= wrapW= ...`
- Rebuild summary included `pickSplitOk=` and `pickSplitFail=`
- Unused `LogPickAllDiagSummary` counted split rows and pick cells and logged nothing

**Where it hooked.** `TryApplyHorizontalPickSplit` success LogInfo. Rebuild loop counted split successes. FAIL warnings stayed on the product path.

**Question it answered.** Whether each trait row became a `TL_SplitRow_*` with a right-hand PICK cell, and which PICK source was used (`soulShopClone` or fallback).

**How to recreate.** After wrapping a row, log wrap name, pick cell name, pick source, wrap width, and sibling order. Count split successes and failures in the rebuild summary. Keep the FAIL warning when the pick cell is missing.

**Product kept.** Split layout, FAIL warnings, and the rest of the `[PLAYERCARD]` rebuild-ok summary without the split-ok counters.

## 13. `[TRAITLIST]` once-per-session dump

**What it logged.** Once per session after the catalog had traits:

```
[TRAITLIST] phase=... count=N traits=M +None +Random order=None,Random,traits sample=[None, Random, ...]
```

Awake with zero traits waited. Failure: `[TRAITLIST] EnsureReady(...) failed`.

**Where it hooked.** `TraitPickerCatalog.TryLogOnce` from `EnsureReady`.

**Question it answered.** Whether the picker list was None, Random, then selectable traits, and how many traits loaded.

**How to recreate.** After `GetPickerOptions` builds, log count, trait count, and the first few names once. Wait until TraitLibrary is populated if Awake is too early. Keep `EnsureReady` / `EnsureBuilt`.

## 14. Unused PlayerCard dump methods

These no longer emitted on the 1.0.160 product path, or emitted only as leftover probe logs:

- `DumpPlayerCardEntryFieldsOnce` — one-shot dump of `PlayerCardRightPageEntry` fields, properties, and Update/Trait/Loc methods. Never called.
- `RunRowHeightDiagProbes` / `DumpOneRowHeightDiag` — DIAG rowH body already stubbed in TL-469. Never called from rebuild.
- `RunDivPostLayoutProbe` / `LogDivPost` / `LogDivGap` — Native53Exact line visibility dumps. Rebuild call removed in 1.0.83.
- `LogDividerColorDiagSample` — empty stub.
- `DumpSelectableTraitsOnce` — `[TRAITDUMP]` stub.
- `LogPickAllDiagSummary` — empty body.

**How to recreate.** If a clone paints blank, dump the live `PlayerCardRightPageEntry` fields (`m_icon`, `m_titleText`, `m_descriptionText`) and confirm UpdateCard ran. If a divider is invisible, log the cloned line Image enabled, sprite, color alpha, and rect height after layout. If a row clips, log title/desc preferred height versus wrap height for a short row, a long row, and Eidetic Memory.

## 15. `LogInputState`

**What it logged.** `[PICKINPUT] reason= phase= es= esEn= selected= raycasters= GetInputIsEnabled= inputPark=0`. Counted every `GraphicRaycaster` with `FindObjectsOfType`.

**Where it hooked.** `WindowManagerDummy.LogInputState`. Call sites were already retired in TL-400 because the raycaster crawl ran on every picker open. The method body remained.

**Question it answered.** After ActiveWindow dummy steal, whether EventSystem, raycasters, and WindowManager input were still in the expected state.

**How to recreate.** After dummy open, log EventSystem enabled, current selection name, and a small raycaster count. Do not scan every raycaster on the product open path. Do not park global `SetInputIsEnabled`.

## 16. Unused `navDump`

**What it logged.** Intended `[PICKINPUT] navDump=1 tl323=1` dump of EventSystem selection, shop and picker Selectable trees, and scrollbars. The 1.0.160 `Dump` method built a StringBuilder and never wrote it, except on FAIL.

**Where it hooked.** `PickerInputNav.Dump` plus `DumpSelectableTree`, `DumpScrollbars`, and `AppendSelectableBrief`. Nothing called `Dump`. Shift+F3 was already gone with the other deleted F-keys.

**Question it answered.** Whether EventSystem selection and Selectable navigation were on the picker or leaked to the Soul Shop.

**How to recreate.** On demand, log current EventSystem selection, whether it is under the picker host, and a short list of picker PICK buttons and scrollbars with navigation mode. Do not bind this to F12. No F-key binds.

## 17. Unused `[WMPROBE]` constant

**What it logged.** Nothing on 1.0.160. `WindowManagerProbe.LogTag = "[WMPROBE]"` was unused. Dump helpers were retired in 1.0.145.

**Where it hooked.** Constant only, in `WindowManagerProbe.cs`. The type and instance helpers `ResolveWmType` and `FindWmInstance` are product code used by the dummy and steal paths.

**Question it answered.** Historically, WindowManager type and instance dumps.

**How to recreate.** If ActiveWindow restore fails, log whether `typeof(RL_Windows.WindowManager)` resolved, whether the cached instance is live, and the ActiveWindow name. Keep the product resolve/cache helpers. Do not restore dump crawls unless troubleshooting.

## 18. BehindSolo dump helpers (1.0.166 TL-602)

**What it logged.** Nothing on 1.0.165. `TickRewriteDetect`, `ForceOffStickyLeftovers`, `DumpStickyEsc`, and `DumpDualBlurState` were no-ops left after earlier probe retirement.

**Where it hooked.** Definitions only in `SoulShopBehindSolo.cs`. Live source had no callers. Product BehindSolo drive, sort, and restore stay.

**Question it answered.** Historically, rewrite detect, sticky leftover force-off, sticky Esc dump, and dual-blur dump.

**How to recreate.** If BehindSolo restore fails, log the live BehindSoloCanvas, Background, and Solo_Camera active/enabled state on picker open and close. Do not restore the no-op dump helpers unless troubleshooting. No F-key binds.

## 19. Catalog `[TRAITINCOMPAT]` dump (1.0.167 TL-627)

**What it logged.** After the catalog had library data, one Info line per catalog trait: `[TRAITINCOMPAT] <display name>: <incompatible names or (none)>`. Fired once per process via `_loggedIncompatLists`.

**Where it hooked.** `TraitCatalog.EnsureBuilt` called `TryLogIncompatibilityLists`, which used `ReadIncompatibleNames` against `TraitLibrary.GetTrait`. Both helpers and the dump flag are deleted in 1.0.167. `BuildIncompatibilityCache` stays.

**Question it answered.** Whether the trimmed catalog could read each trait's `IncompatibleTraits` names.

**How to recreate.** After `EnsureBuilt` with library data, log each catalog trait's display name and `IncompatibleTraits` display names. Do not restore this dump unless troubleshooting. Product picker DisablePick and TraitTwo reroll use the cache, not this log.

## 20. Leftover boot Info lines (1.0.167 TL-628)

**What it logged.** One-time install/config chatter: `[UIDIM] Bind dimTweenDur=0.5`; `[PLAYERCARD][CFG] hardcoded …`; two `[SHOPSTEAL] method=… decl=…` dumps; `[TRAITPICKER] Install patched=1`; `[SHOPSTEAL] patched=3 action=Window_Cancel`; `[SHOPSTEAL] shopCancelHandlerPatch n=… skippedOpen=…`; `[SHOPSTEAL] Install patched=31`; `[UIMOD] patched Postfix PlayerCardRightPageEntry.UpdateCard`; `[UIMOD] Install complete patched=1 …`.

**Where it hooked.** `SoulShopUiDim.Bind`; `PlayerCardUiConfig.Init`; `SoulShopConfirmSteal.PatchSoulShopCancelHandlers` and `PatchRewiredWindowCancelSuppress` and `Install`; `SoulShopTraitPicker.Install`; `UiModExperiments.Install` and `PatchPostfix`. Harmony `pickerNNNN=1` counts stay. Miss/skip/FAIL warnings stay. The DDOL runner line stays.

**Question it answered.** Whether Bind, PlayerCard constants, cancel patches, and Install counts succeeded at boot. Harmony `productTypes` / `uiMod` / `picker` / `steal` already report those counts.

**How to recreate.** If a boot install fails, read the existing skip/FAIL/MISSING warnings and the Harmony patched line. Keep the version line, cfg path, runner line, `SafePatchAll failed=`, Harmony marker, and trait save load line. Do not restore these leftover boot Info lines unless troubleshooting.

## Kept logs (not retired)

Product logs and failure warnings that stay: `[TRAITPICKER]`, `[SHOPMUTE]`, `[UIDIM]`, `[SELECT]`, `[CHROME]`, `[WMDUMMY]`, `[PLAYERCARD]` product lines, `[DESC]` warnings. `[SHOPSTEAL]` product lines stay. Save-slot section reads stay. No F-key binds. Never F12.
