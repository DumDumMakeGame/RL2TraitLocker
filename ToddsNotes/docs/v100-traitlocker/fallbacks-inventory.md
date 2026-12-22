# TraitLocker fallbacks inventory

Living document of **all** behavioral fallbacks in TraitLocker mod code (`docs/v100-traitlocker/TraitLocker/**/*.cs`). Update this file whenever a fallback is **added**, **removed**, or **status-changed**. Prefer IDs below; append new rows with the next free `FB-###`.

**Maintain:** every new fallback → add a row here; every retirement → set status + note version/ticket. Preferences also require this.

**1.0.151.1:** same fallback changes as the held 1.0.150 queue rebuild. FB-080 retired; FB-081 toggle-off path deleted; FB-033/086/087 flags removed; FB-088 added. Live source is 1.0.151.1, so FB-089/FB-090 and the 1.0.152 FB-086 no-measure path are not in this tree (they remain in the archived 1.0.152 zip).

**1.0.152:** **FB-089** (ColorTint renderer overwrite → Graphic/TMP dim for that button); **FB-090** (dim WindowCanvas cache miss → FindObjectsOfTypeAll scan). FB-086 cached-open miss no longer live-measures. Those 1.0.152 changes are not in the live 1.0.151.1 source.

**1.0.162:** **TL-602** renamed `SoulShopBlurProbe.cs` to `SoulShopBehindSolo.cs`. **FB-072** blur SharedGO dump fallback is retired with that probe dump. FB-087 close/settle ref cache miss still scans on a miss; the BehindSolo file name is `SoulShopBehindSolo.cs`.

**1.0.160:** **TL-595** cached open no longer calls `EnsureShopEntryCache`. FinishClose `RefreshSoulShopChrome` fallback uses the tracked open shop. `TryOpenSync` may still scan and stores scene-valid entries only. Confirm-name `FindObjectsOfTypeAll<SoulShopOmniUIEntry>` fallback stays.

**1.0.159.1:** **TL-592** preload-tail WindowCanvas warm-up scans `FindObjectsOfTypeAll` once and accepts the Town-loaded inactive shop clone. Scene-invalid prefab is skipped. Mute/dim WindowCanvas scans stay active on a miss.

**1.0.159:** **TL-591** WindowCanvas mute/dim and live shop window lookups use the tracked open shop before `FindObjectsOfTypeAll`. `TryResolveRewired` uses `Type.GetType("Rewired.ReInput, Rewired_Core")` first; `AccessTools.TypeByName` stays the fallback. Scan fallbacks stay active.

**1.0.158:** **TL-580** `FindSelectedCustomEntry` no longer falls back to `GetComponentsInChildren`. Selected-row lookup uses `ActiveEntryArray` and returns null on a miss. TL-580 swap miss still leaves the vanilla `GetSoulShopData` result. **TL-590** keeps the WindowManager `FindObjectsOfTypeAll` fallback only when the cached instance is missing or destroyed.

**1.0.157:** **TL-588** removed the TL-580 `FindObjectsOfTypeAll` and `GetComponentsInChildren` fallbacks in `FindSelectedModSlot`, and the `FindLiveSoulShopController` scene scan. A closed shop returns null. TL-580 swap miss still leaves the vanilla `GetSoulShopData` result.

**1.0.156:** **FB-091** store lookup miss → `NoStore`. **FB-092** user-id lookup miss or empty → `NoID`. TL-580 swap miss leaves the vanilla `GetSoulShopData` result.

**1.0.155:** TL-572/573 shop restore no longer uses PostCloseSettle. FB-084 trigger is now a missing 0.4s restore arm. FB-085 catch path stays.

**1.0.154:** TL-566 removed the 10002 icon-source list. **FB-062** stays **active**: FreeRelic miss now copies the vanilla gate icon (110/120) onto the trait row Image.

**1.0.153:** TL-563/564 removed the unnumbered cfg readers: drop 0/24 fallbacks and `ReadDimTweenDuration` cfg fallback. FB-078/079 TweenManager-miss instant paths stay **active**. Duration is now constant 0.5, so the `dur≤0` instant branch is unused unless that constant changes.

**1.0.151:** FB-080 **retired** (retarget probe deleted); FB-081 toggle-off path deleted (Rewired-miss KeyDown kept); FB-033/086/087 flags removed (1.0.150 ON paths permanent); **FB-088** (missing `TL_PickerDrop` → fade only, no drop).

**1.0.145:** **FB-084** (FinishClose OverlaySession fail → immediate CompleteDeferredShopRestore + ForceIdle); **FB-085** (TickHoldSettle OverlaySession.Tick catch → TickPostCloseEscSwallow only).

**1.0.127:** FB-033 note (open bounds cache primary; live CalculateRelative without ForceUpdate); **FB-083** (tween handle Stop → containing-id Stop); pad/PickText hardcodes (no cfg fallback).

**1.0.126.1:** FB-017/030/077/080 updated; **FB-081** (Rewired hold-repeat → KeyDown) and **FB-082** (stale pre-open hold release) added.

**Counts (1.0.122 tree):** **52** fallbacks inventoried (product + probe/debug). Of those: **6 retired in 1.0.120** (FB-001…005 + FB-013), **4 previously retired**, **2 added in 1.0.121** (FB-076/077), **2 added in 1.0.121.1** (FB-078/079; TL-419 now tags miss=`EaseDelegate` when that is the failure), rest **active**.

---

## Status legend

| Status | Meaning |
|---|---|
| active | Live in 1.0.122 source |
| retiring | Scheduled removal/change (see notes; usually next build) |
| retired | Code commented, skipped, or superseded; keep row for history |

---

## Scroll (picker just-in-view / open reset)

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| **FB-001** | Picker scroll ease | `PickerInputNav.cs` (`TickScrollEase`) | Ease tick while `_easeActive` | TweenManager bar.value (TL-404) | ~~norm write when no bar~~; ~~SmoothStep Tick write~~ | **retired** | **1.0.120 / TL-395** bar-only; **1.0.121 / TL-404** SmoothStep path retired — Tick is gate-only. |
| **FB-076** | TweenManager miss | `PickerInputNav.cs` (`StartTweenManagerScroll`) | just-in-view ease start | `Rl2TweenUtil` + real EaseDelegate (TL-419) | Instant `bar.value` write | **active** | **1.0.121 / TL-404**; **1.0.122 / TL-419** miss tag via `LastMissReason` (`EaseDelegate` vs `TweenManager\|Quad`). |
| **FB-080** | Scroll retarget miss (probe) | ~~`Rl2TweenUtil.TryRetargetContaining`~~ / `StartTweenManagerScroll` | ~~TL-434 cfg ON + ease active~~ | ~~Update `m_tweenTo` + times on live picker scroll tween~~ | Stop+new (`mode=stopNew`) | **retired** | **1.0.151:** probe knob, branch, and `TryRetargetContaining` deleted; cancel-restart only. **1.0.124 / TL-434**: was cfg-OFF probe. **1.0.126.1 / TL-457:** picker tween ID `ScrollTween` → `TL_PickerScroll` (Stop no longer matches native OmniUI AutoScroll). |
| **FB-077** | Game Confirm detect | `PickerInputNav.cs` (`TryReadGameConfirmJustPressed`) | Confirm while picker open | Rewired `GetButtonDown` **Window_Confirm** (cached player 0) | Unity `Input.GetButtonDown("Submit")` | **active** | **1.0.121 / TL-406**: never hardcoded KeyCode.Return/Space. **1.0.126.1 / TL-457:** adds the real action `Window_Confirm`; reflection cached (was per frame); Confirm ignored on open frame (+1) (`confirmSkip=1`). **1.0.128.1 / TL-472 slim:** mouse button down → Confirm false (mouse Submit ≠ Confirm; mouse via OnPointerClick). **1.0.163 / TL-607:** extra Rewired Confirm names `UISubmit`/`Confirm`/`UIConfirm`/`Submit`/`MenuConfirm`/`UIConfirmButton` removed. Unity Submit fallback stays. |
| **FB-081** | Picker Up/Down source | `PickerInputNav.cs` (`ReadVerticalStepDelta`) | Up/Down while picker open | Rewired `GetButtonRepeating` / `GetNegativeButtonRepeating("Window_Vertical")` (press + hold repeat) | Unity `GetKeyDown` arrows/W/S when Rewired unresolved or methods/action missing (1.0.151: `EnableRewiredHoldRepeat` toggle and its off path removed) | **active** | **1.0.126.1 / TL-447/448**. Never both sources in one build path (no double-step). Log `rewired resolve=…`, `vstep=1 src=rewired|keyDown`. |
| **FB-078** | Dim TweenManager miss | `SoulShopUiDim.cs` (`ApplyDim` / `RestoreDim`) | dim open/close tween start | `TweenManager` on `DimTweenDriver.Progress` (Quad.EaseInOut + EaseDelegate) | Instant Progress 0/1 + FinishRestore | **active** | **1.0.121.1 / TL-409**; **1.0.122 / TL-419** logs `miss=EaseDelegate` when delegate bind fails. |
| **FB-079** | Picker fade TweenManager miss | `SoulShopTraitPicker.cs` (`StartPickerTweenManager`) | open/close fade+drop start | TM on `CanvasGroup.alpha` + `anchoredPosition.x/y` | Instant alpha/pos snap | **active** | **1.0.121.1 / TL-410**; **1.0.122 / TL-419** miss tag via `LastMissReason`. |
| **FB-002** | Picker just-in-view setup | `PickerInputNav.cs` (`ScrollOnPickIndexChange` / `ScrollOnOpen`) | Selection moves; entry not fully in view | `bar.value` source; arm ease only with bar | ~~no-bar → norm path~~ | **retired** | **1.0.126 / TL-450**: two methods only. **1.0.120 / TL-395**: skip if no bar. Pad via **TL-398** padNorm. |
| **FB-003** | PlayerCard rebuild scroll top | `Patches/UiModExperimentsPatches.cs` | After trait-list layout rebuild | `WriteScrollTopBarOnly` → `bar.value=1` | ~~`norm=1f` no bar~~ | **retired** | **1.0.120 / TL-395**. |
| **FB-004** | PlayerCard chunk finalize scroll top | `Patches/UiModExperimentsPatches.cs` | Chunked finalize begin | `WriteScrollTopBarOnly` | ~~`norm=1f`~~ | **retired** | **1.0.120 / TL-395**. |
| **FB-005** | Lineage/extra inject scroll top | `Patches/UiModExperimentsPatches.cs` | Post inject of extra trait rows | `WriteScrollTopBarOnly` (×2) | ~~`norm=1f`~~ | **retired** | **1.0.120 / TL-395**. |

Shop mute still pins **shop** ScrollRect via `verticalNormalizedPosition` (FB-020) — that is steal backup on the **Soul Shop** SR, not picker just-in-view. Leave unless a later ticket retargets it.

---

## Mute / steal / EventSystem / selection visual

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-010 | Soft park entryIdx | `SoulShopConfirmSteal.cs` | `ArmSteal` / Tick freeze | Prefix mute blocks movers; freeze to **stashed** idx | Soft-park monitor-only after quiet frames (`freezeSoftPark`) | active | `softPark=1`; keepSelVisual. |
| FB-011 | Hard park entryIdx (−1) | `SoulShopConfirmSteal.cs` (`ParkSelectedEntryIndex`) | Legacy ArmSteal hard path | Soft park / Prefix mute | Write SelectedEntryIndex = −1 | **retired** | `hardPark=0` / `hardParkSkip` in 1.0.117+; code path retained but not used by ArmSteal. |
| FB-012 | windowBehMute backup | `SoulShopConfirmSteal.cs` | ArmSteal mute | Prefix mute only (WM/OmniUI vert+Esc + closed index) | OmniUI `Behaviour.enabled=false` on WC | **retired** | `windowBehMuteBackup=0`; ArmSteal logs skip; MuteSoulShopWindowBehaviours unused on open. |
| FB-013 | visualPin after ES steal | `SoulShopConfirmSteal.cs` | After ES stash + after FixNav | Keep Selected via **OnDeselect hold** (TL-391) | ~~force-active Selected / Selected BG pin~~ | **retired** | **1.0.120 / TL-391**: `visualPinRetired=1`; holdOnDeselect; no clear-then-pin. |
| FB-014 | ES stash when ES null | `SoulShopConfirmSteal.cs` (`StashShopEventSystemSelection`) | Before mute/WMDUMMY (TL-390) + ArmSteal | Stash Buy/SELECT under shop | Resolve Buy from **parked entryIdx** without interactable gate | active | **TL-390**: stash before mute; never bare Entry when Buy child exists. |
| FB-015 | FixNav fail → first PICK | `SoulShopConfirmSteal.cs` / `PickerInputNav` | FixNavAndSelectCurrent throws | ApplyPickSelection / FixNav | `StealSelectionOntoPicker` → first PICK (`fallbackFirst=1`) | active | Catch recovery changes selection behavior. |
| FB-016 | Shop ScrollRect lock backup | `SoulShopConfirmSteal.cs` (`LockShopScrollRects` / Tick) | Steal armed | Prefix mute | Disable shop SR axes + pin norm pos each Tick | active | `selectableScrollBackup` / `tickFreezeBackup`; shop SR, not picker. |
| FB-017 | Tick: selection off picker bar | `PickerInputNav.cs` (`TickVerticalCycle`) | Each key tick under steal | One-time bar nav harden on open | Light `EnsureSelectionNotOnPickerScrollbar` backup | active | Comment: “Light backup only — do not reassert bar nav every key (TL-351)”. **1.0.126.1 / TL-457:** redirect goes to current `pickIndex` PICK (was first interactable). |
| FB-018 | Disarm windowBeh heal | `SoulShopConfirmSteal.cs` (`ForceHealSoulShopWindowBehaviours`) | Esc/PICK DisarmStealAndRestoreShop | Normal restore stash | Force-enable leftover muted OmniUI behaviours | active | Recovery if mute left WC disabled. |
| FB-019 | MuteProbe CG path | `SoulShopMute.cs` | Picker open | CanvasGroup + raycaster mute | (legacy Selectable/Omni clear retired by TL-372) | active | Product mute; not a dual path anymore. |
| FB-020 | Shop SR norm pin | `SoulShopConfirmSteal.cs` (`TickFreezeShopScroll`) | Steal + stashed shop SR | Axes off | Re-write `verticalNormalizedPosition` if drifted | active | Shop backup (see scroll note above). |
| **FB-082** | Stale pre-open hold | `SoulShopConfirmSteal.cs` (`TickReleaseStaleHold`) | ES/idx stash or OnDeselect hold set, but no picker, not armed, no settle, mouse up ≥10 frames | Picker open → close → TL-439 settle clears | Drop hold + ES stash + idx stash (no ES write, no force-select) | **active** | **1.0.126.1 / TL-457**: PointerDown on SELECT then drag-off / right-click, or open FAIL, left OnDeselect blocked + stale idx. Log `staleHoldRelease=1`. |

---

## Picker nav / open selection

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-030 | selectCurrent trait match | `PickerInputNav.cs` | Open / FixNav select current | Match PICK to slot’s selected trait | `fallbackIdx` first enabled PICK | active | Logs `fallback=0/1`. **1.0.126.1 / TL-457:** sentinel fixed — was landing on index 1 instead of first. |
| FB-031 | Collect PICK buttons | `PickerInputNav.cs` | Nav / ApplyPickSelection | `PlayerCardPickButtonHover` markers | Name-heuristic Buttons (PICK/Buy/SELECT/Entry) | active | Comment: “Fallback: name-heuristic Buttons under host”. |
| FB-032 | Entry row rect for scroll | `PickerInputNav.cs` (`ResolveEntryRowRect`) | just-in-view | Row by hover.RowName / TraitClone / “Trait Entry” | PICK’s own RectTransform | active | Changes scroll target if hierarchy miss. |
| FB-033 | Viewport / row bounds | `PickerInputNav.cs` (`ScrollOnPickIndexChange` / `ScrollOnOpen`) | just-in-view absFlush | Open-cached row bounds after open layout (TL-463). **1.0.151:** LayoutRebuilder on open (ForceUpdateCanvases path deleted); all-row cache may skip remeasure on key hit. | Live `CalculateRelativeRectTransformBounds` (no ForceUpdate on steps); viewport → `sr.transform as RectTransform` | active | **1.0.127 / TL-463**: ForceUpdate open-only. **1.0.151:** 1.0.150 flags locked on and removed. |
| **FB-086** | O2 bounds cache miss | `PickerInputNav.cs` (`ScrollOnOpen`) | Rush or sync open (`OpenMustRemeasureBounds`) | Remap all-row cache and center from cache | Live layout rebuild + measure | **active** | **1.0.150**. **1.0.151.1:** flag removed (always on); cached open no longer forces remeasure via shell Apply (no cfg reload). Cache miss still live-measures. |
| **FB-087** | Close/settle ref cache miss | `SoulShopBehindSolo.cs` / picker chrome / Mute / Dummy / OverlaySession | C1/C3/C5 true and cached ref invalid | Reuse live refs stored on open/SELECT | `FindObjectsOfTypeAll` scan | **active** | **1.0.150**. **1.0.151:** flags removed (always on); scan only on cache miss. **1.0.162 / TL-602:** product file `SoulShopBehindSolo.cs`. |
| **FB-088** | Picker drop target miss | `SoulShopTraitPicker.cs` (`BeginOpenAnim` / `BeginCloseAnim` / `StartPickerTweenManager`) | `TL_PickerCanvas/TL_PickerDrop` not found | Drop tween on `TL_PickerDrop.anchoredPosition` | Skip drop only; host fade still runs (no host fallback). Log `dropTarget=miss` | **active** | **1.0.151**. |
| **FB-089** | ColorTint overwrites dim | `SoulShopUiDim.cs` (`MaybeActivateColorTintFallback`) | Shop Selectable ColorTint writes renderer color while picker open | CanvasRenderer RGB × 0.45 | Graphic/TMP color path for that button only | **not in live 1.0.151.1** | **1.0.152 / TL-557**. Absent from live source after the 1.0.150 restore and 1.0.151.1 rebuild. Still in archived `RL2_TraitLocker_v1.0.152.zip`. |
| **FB-090** | Dim WindowCanvas cache miss | `SoulShopUiDim.cs` (`FindSoulShopWindowCanvas`) | tracked shop and `TryGetCachedWindowCanvas` return null | Tracked open shop WindowCanvas (**1.0.159 / TL-591**) | `FindObjectsOfTypeAll` scan | **active** | **1.0.152 / TL-557**. **1.0.159:** tracked shop first. Scan remains on a miss. |
| **FB-083** | Picker scroll Stop | `PickerInputNav.CancelScrollEase` / `Rl2TweenUtil` | cancel-restart / open / close | `TryStopTweenHandle` on cached Tween (`StopTweenWithConditionChecks`) | `TryStopContaining(TL_PickerScroll)` pool scan | **active** | **1.0.127 / TL-465**. Stop leaves bar either path (restore live if snapped). Create uses `skipContainingStop` after Cancel. |
| **FB-084** | FinishClose session fail | `SoulShopTraitPicker.FinishClose` | restore neither pending nor already done | 0.4s timer → one-shot restore | Immediate `CompleteRestore` / `CompleteDeferredShopRestore` + `ClearActiveWindowDefer` + `OnPickerClose` + `ForceIdle` | **active** | **1.0.145 / TL-515/517**. **1.0.155 / TL-572**. Logs `Close SESSION FAIL … fallback immediate restore`. |
| **FB-085** | TickHoldSettle session fail | `SoulShopConfirmSteal.TickHoldSettle` | `SoulShopOverlaySession.Tick` throws | OverlaySession Tick (0.4s restore + Esc swallow) | `TickPostCloseEscSwallow` only | **active** | **1.0.145 / TL-515**. **1.0.155 / TL-572**. Catch path — shop may stay inert until next open/ForceIdle. |
| **FB-091** | Store name miss | `SaveSlotIdentity.cs` | Store instance missing, `StoreType` None, or name lookup fails | Live store name | `NoStore` | **active** | **1.0.156 / TL-585**. |
| **FB-092** | User id miss | `SaveSlotIdentity.cs` | Store instance missing, `GetUserIDString` empty, or lookup throws | `StoreAPIManager.GetUserIDString` | `NoID` | **active** | **1.0.156 / TL-585**. `GetUserIDString` is not called when the store instance is missing. |
| **FB-093** | Rewired type resolve | `PickerInputNav.cs` (`TryResolveRewired`) | `Type.GetType("Rewired.ReInput, Rewired_Core")` returns null | Named Rewired assembly type | `AccessTools.TypeByName("Rewired.ReInput")` | **active** | **1.0.159 / TL-591**. |

---

## Host / Canvas / WindowManager

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-040 | CanvasScaler on host | `SoulShopTraitPicker.cs` | Host build / sync-on-open | Copy Soul Shop CanvasScaler | PlayerCard src scaler (`fallback=playerCard`) | active | TL-247 product. |
| FB-041 | LeftPage deactivate safety net | `SoulShopTraitPicker.cs` / `PickerShellConfig.cs` | Host clone polish | (none) | Force-off LeftPage | **retired** | TL-209 commented; do not re-enable without ticket. |
| FB-042 | WMDUMMY controller source | `WindowManagerDummy.cs` | Dummy ActiveWindow | Prefer PlayerCard WC | Soul Shop WC (`fallbackSoul`) | active | Probe/product park path. |
| FB-043 | Live window find | `SoulShopTraitPicker.cs` (several) | Resolve PlayerCard/Soul windows | Prefer active instance | `bestActive ?? bestInactive` | active | Alternate path when shop/card inactive. |
| FB-044 | Global InputIsEnabled park | `WindowManagerDummy.cs` | Picker open | AW exclusivity only | `SetInputIsEnabled(false)` | **retired** | TL-203 `inputPark=0`; legacy restore only if somehow parked. |

---

## PlayerCard / PICK chrome / layout

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-050 | PICK text color | `Patches/UiModExperimentsPatches.cs` | Soul color sample miss | Sampled Soul Buy desel/sel | `SoulPickTextFallback` dark (0.2³) | active | Was false cream “light unsel”; now dark fallback. |
| FB-051 | PICK button source | `Patches/UiModExperimentsPatches.cs` | Build PICK per row | Clone Soul Buy/SELECT tpl | Handmade `TL_PickBtn_Fallback` Button+TMP | active | Product; logs `fallback:Button+TMP`. Pref still prefers Soul tpl. |
| FB-052 | PICK tpl warm retry | `LoadPerf.cs` / `PlayerCardUiConfig.cs` / UiMod | Boot / SceneLoaded miss | Early warm when WM+Buy ready | Retry / rebuild-time warm | active | Timing fallback, not visual substitute. |
| FB-053 | Top spacer | `Patches/UiModExperimentsPatches.cs` | Rebuild list top gap | CategoryClean scrubbed spacer | EmptyLE h=`TopCategoryGapHeight` | active | Logs `topSpacer fallback EmptyLE`. |
| FB-054 | contentW unknown | `Patches/UiModExperimentsPatches.cs` | Split/wrap measure | Live parent content width | Hardcode `788f` (1.0.56 dump) | active | Layout geometry fallback. |
| FB-055 | wrapW collapse | `Patches/UiModExperimentsPatches.cs` | FixSplitRowWidths | Measured wrap width | Container width fallback | active | |
| FB-056 | TextWidth ≤ 0 | `Patches/UiModExperimentsPatches.cs` / `PlayerCardUiConfig` | Text wrap | Live `textWidth` | `leftW − TextRightMargin` | active | Pref-locked margin 150. |
| FB-057 | Division line width | `Patches/UiModExperimentsPatches.cs` | Native53Exact geometry | Parent width | D1 `sizeDelta.x` fallback | active | |
| FB-058 | Trait/entry template find | `Patches/UiModExperimentsPatches.cs` | Clone source | Typed/named match | `cloneFallback` first candidate | active | |
| FB-059 | DDOL lifecycle runner | `PlayerCardUiConfig.cs` | Live config / warm | Attach on ScrollRectContainer | DDOL runner backup | active | |

---

## Catalog / icons / shop chrome

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-060 | Trait list boot | `TraitCatalog.cs` | Library assets not ready | TraitLibrary selectable set | Temporary **enum** list; re-filter on ResetCache | active | Product timing fallback. **1.0.165:** save-load postfix resets and rebuilds after the slot loads. |
| FB-094 | Incompat cache miss | `TraitCatalog.cs` (`TraitsConflict` / `EnsureValid` / `RerollCompatibleWith`) | Library-ready cache not built yet | Cached both-directions set | `AreCompatible` pair test and candidate filter | **active** | **1.0.164 / TL-610 / TL-611.** Picker DisablePick does not use this fallback; it only reads the cache. **1.0.165:** save-load rebuild fills the cache before lineage or Town when the library is ready. Config repair skips when the trimmed catalog or cache is missing. Heir TraitOne reroll uses the same candidate filter as TraitTwo. Close restore reads the cached set only. **1.0.168 / TL-630:** off-catalog slot rewrite uses the same trimmed-catalog-and-cache gate and skips until that gate is ready. |
| FB-095 | Picker gold glyph miss | `TraitCatalog.cs` (`FormatPickerDescription`) | `GetTextGlyphRichTextString("Coin_Icon")` returns empty, a non-tag, or throws | Use the Coin_Icon tag as the gold mark inside `   (` … ` +XX%)` | Use the text `Gold` as the gold mark. Do not paste `[Coin_Icon]`. | **active** | **1.0.171.** **1.0.172:** missing icon uses the text `Gold`. Gold percent lookup failure leaves the description unchanged. |
| FB-061 | Picker options empty lib | `TraitPickerCatalog.cs` | Rebuild options | Concrete spawnable list | Avoid stuck empty-library enum from boot | active | Guards FB-060 stickiness. |
| FB-062 | Trait icon blank | `IconCatalog.cs` | Resolve FreeRelic / trait sprite | Named FreeRelic icon | Copy vanilla gate icon 110/120 onto the trait row Image | active | **1.0.154:** no longer writes custom icon-library keys. |
| FB-063 | Soul Shop Equip cluster | `Patches/SoulShopEntryChromePatches.cs` | Hide middle / chrome | Typed Equip button cluster | Name-heuristic “Equip Button” children | active | |
| FB-064 | Choose arrows re-enable | `Patches/SoulShopEntryChromePatches.cs` | Vanilla re-enables arrows | One-shot hide | Per-frame safety net re-hide | active | Product; vanilla fights chrome. |
| FB-065 | Title/desc localization | `TraitCatalog.cs` / `IconCatalog.cs` | Localized string | Loc key → localized | Raw key / Title field | active | Mild text fallback. |
| FB-066 | Library Instance null | `TraitShopCatalog.cs` | Ensure catalog | SoulShopLibrary.Instance | Log + retry | active | |

---

## Probe / debug / Harmony

| ID | Area | File | Trigger | Primary path | Fallback path | Status | Notes |
|---|---|---|---|---|---|---|---|
| FB-070 | hlDump selected entry | `SoulShopSelectedHighlightProbe.cs` | Shift+F4 / dump | Selected BG active → ES → entryIdx | `firstActive` / `firstLive` entry | active | Probe-only; cfg often OFF. |
| FB-071 | hlDump title text | `SoulShopSelectedHighlightProbe.cs` | Same | Declared title fields | TMP name contains “Title”, then first non-empty TMP | active | Probe. |
| FB-072 | Blur SharedGO find | ~~`SoulShopBlurProbe.cs`~~ | ~~Blur object dump~~ | ~~Scene roots SharedGO~~ | ~~DDOL / `FindObjectsOfTypeAll` (`rootFallback`)~~ | **retired** | **1.0.162 / TL-602:** dump path gone with the probe file. Live BehindSolo drive is `SoulShopBehindSolo.cs`. |
| FB-073 | SafePatchAll | `Plugin.cs` | Harmony install fail | Selective SafePatch | Full `PatchAll` fallback | active | Boot recovery; can change which patches load. |
| FB-074 | AccessTools method names | Many (`?? AccessTools.Method(...)`) | Resolve game API | Preferred method/property name | Alternate names / DeclaredMethod | active | Reflection alternate paths; inventory as class of fallbacks (not every call site). |
| FB-075 | Font template log label | `Patches/UiModExperimentsPatches.cs` | Lineage inject log | Real font TMP | Log string `"fallback"` when null | active | Logging only. |

---

## Pref note

Keep this inventory updated on **every** new, removed, or status-changed fallback. FB-001…005 + FB-013 retired in **1.0.120**. FB-076/077 added in **1.0.121**. FB-078/079 added in **1.0.121.1**. FB-081/082 added in **1.0.126.1**. FB-083 added in **1.0.127**. FB-084/085 added in **1.0.145**.

---

## Changelog

| Date (America/New_York) | Change |
|---|---|
| 2026-12-24 | **1.0.172:** FB-095 missing Coin_Icon uses the text `Gold` inside the description gold format. Do not paste `[Coin_Icon]`. |
| 2026-12-24 | **1.0.171:** FB-095 added. Picker gold text uses `Coin_Icon` from `TextGlyphLibrary`. A missing glyph leaves the colored percent and does not paste `[Coin_Icon]`. |
| 2026-12-23 | **1.0.168 / TL-630:** off-catalog saved slot rewrite uses the same trimmed-catalog-and-cache gate as config repair. Until that gate is ready, the saved id stays. |
| 2026-12-23 | **1.0.165:** save-load rebuild fills the cache before lineage or Town. Config repair skips when the trimmed catalog or cache is missing. Heir TraitOne reroll uses `RerollCompatibleWith`. Close restore reads the cached incompatible set only. |
| 2026-12-23 | **1.0.164.4:** config repair runs only when the trimmed catalog and cache are present. Heir TraitOne reroll uses `RerollCompatibleWith`, which keeps the FB-094 candidate filter. |
| 2026-12-22 | **1.0.164 / TL-610 / TL-611:** FB-094 cache-miss pair test falls back to `AreCompatible`. DisablePick reads the cache only. |
| 2026-12-22 | **1.0.163 / TL-607:** FB-077 extra Rewired Confirm names removed. Primary is Window_Confirm only. Unity Submit fallback stays. |
| 2026-12-22 | **1.0.162 / TL-602:** FB-072 blur SharedGO dump fallback retired. BehindSolo product file is `SoulShopBehindSolo.cs`. FB-087 scan fallback stays on a cache miss. |
| 2026-12-22 | **1.0.160 / TL-595:** cached open drops the shop-entry rescan. FinishClose chrome fallback stays on the tracked open shop. Sync-open scan stores scene-valid entries only. Confirm-name scan stays. |
| 2026-12-22 | **1.0.159.1 / TL-592:** preload-tail WindowCanvas warm-up scans `FindObjectsOfTypeAll` and accepts the Town-loaded inactive shop clone. Scene-invalid prefab is skipped. FB-090 scan remains active. |
| 2026-12-22 | **1.0.159 / TL-591:** WindowCanvas and live shop window use the tracked shop before `FindObjectsOfTypeAll`. Rewired resolve uses `Type.GetType` first; `TypeByName` stays the fallback. FB-090 scan remains active. |
| 2026-12-21 | **1.0.156:** FB-091 `NoStore` and FB-092 `NoID` added for per-slot trait sections. |
| 2026-12-20 | **1.0.151.1:** live tree rebuilt from 1.0.150 plus the held queue. FB-080 retired; FB-081 off-path removed; FB-088 added. FB-089/FB-090 and the 1.0.152 FB-086 no-measure path are not in this live source. |
| 2026-12-20 | **1.0.153:** drop 0/24 cfg fallbacks and DimTweenDuration cfg fallback removed (TL-563/564). FB-078/079 remain active. |
| 2026-12-20 | **1.0.152:** FB-089 ColorTint dim fallback; FB-090 dim WindowCanvas scan miss; FB-086 cached-open miss no longer live-measures. |
| 2026-12-20 | **1.0.151:** FB-080 retired; FB-081 off-path removed; FB-033/086/087 flags removed; FB-088 added (drop wrapper miss → fade only). |
| 2026-12-14 | **1.0.145:** FB-084 (FinishClose session-fail immediate restore); FB-085 (TickHoldSettle OverlaySession catch → Esc swallow only). |
| 2026-12-07 | **1.0.129:** TL-479 dir-only half pad; TL-480 exit chrome clear (no FB); TL-481 wheel→bar.value sync under allow (no new FB). |
| 2026-12-06 | **1.0.128.1:** FB-077 mouse Submit ≠ Confirm at read (TL-472 slim; drop mouseConfirmSkip helper). |
| 2026-12-06 | **1.0.128:** pad = 0.5×neighbor (TL-471; replaces 0.8 self); mouse Confirm skip (TL-472); CS warn clean (TL-469). |
| 2026-12-06 | **1.0.127:** FB-083 (tween handle Stop → containing Stop) **active**; FB-033 open-bounds cache primary; pad 0.8 + PickText hard (cfg removed). |
| 2026-12-05 | **1.0.126.1:** FB-081 (Rewired hold-repeat → KeyDown) + FB-082 (stale pre-open hold release) **active**; FB-017 redirect → pickIndex; FB-030 sentinel fix; FB-077 Window_Confirm + cached + open-frame skip; FB-080 tween ID `TL_PickerScroll`. |
| 2026-11-30 | **1.0.122:** TL-419 EaseDelegate bind; FB-076/078/079 miss reason refined (`EaseDelegate` vs `TweenManager\|Quad`). |
| 2026-11-30 | **1.0.121.1:** FB-078 (dim TM→instant), FB-079 (picker fade TM→instant) **active**; Tick lerp write paths retired for dim + picker open/close. |
| 2026-11-30 | **1.0.121:** FB-076 (TweenManager→instant), FB-077 (Confirm Rewired→Submit) **active**; FB-001 notes TL-404 SmoothStep retired. |
| 2026-11-30 | **1.0.120:** FB-001…005 + FB-013 → **retired** (bar-only + OnDeselect hold). |
| 2026-11-30 | Initial inventory from 1.0.119 tree; FB-001…005 + FB-013 marked retiring for 1.0.120. |
