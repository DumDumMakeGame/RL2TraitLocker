# PICK button text-color sites (TraitLocker)

All PICK label color writes live in one file:

`docs/v100-traitlocker/TraitLocker/Patches/UiModExperimentsPatches.cs`

No other `.cs` file sets PICK `TMP.color` / `faceColor` / `UnselectedTextColor` / `SelectedTextColor`. (Shell/title TMP colors in `PickerShellConfig.cs` and trait-row TMP in extra-trait helpers are not PICK.)

**Shared fallback:** `SoulPickTextFallback = (0.2, 0.2, 0.2, 1)` — dark idle when Soul Buy/SELECT sample is missing or near-white.

**Shared writer:** `ApplyTmpTextColor(tmp, c)` → `tmp.color = c` and `tmp.faceColor = c`.

**Near-white reject:** `IsNearWhiteText` (r≥0.90, g≥0.88, b≥0.84, a≥0.90) → `NormalizeSoulPickIdleTextColor` prefers sel, else fallback.

---

## Sites that write PICK label color

### 1. `BuildPickButtonCell` — handmade fallback only

| | |
|---|---|
| **Lines** | ~4102 |
| **What** | `tmp.color = Color.white` on `TL_PickBtn_Fallback` Label TMP |
| **When** | **Create** — Soul Buy template not findable yet (`pickTplCache=null`) |
| **Notes** | Soul-clone path does **not** set white; it calls `FinalizeCachedPickClone` instead. Fallback has no `PlayerCardPickButtonHover` colors unless later refresh replaces it. |

### 2. `FinalizeCachedPickClone`

| | |
|---|---|
| **Lines** | ~4119–4143 |
| **What** | Sets `hover.UnselectedTextColor` / `SelectedTextColor` from cache (or fallback if uncached), then `EnsureChromeState()` → paints idle via `ApplyHovered` |
| **Colors** | Cached Soul unsel/sel (normalized); if `!_soulTextColorsCached` → both fallback `(0.2,0.2,0.2,1)` |
| **When** | **Create** — after Instantiate from prepared cache (`BuildPickButtonCell`); also when refresh replaces a fallback or finalizes a clone missing hover |

### 3. `DisablePickForCurrentSelection` (TL-279 other-slot)

| | |
|---|---|
| **Lines** | ~4476+ |
| **What** | Disable the **other** slot’s selected **Trait** (10000↔10001), not the open picker’s current. **None/Random never disabled**. Uniquify `fontMaterial` (keep TL-272); Soul dark TMP `(0.2,0.2,0.2,1)`; Unselected Image **a≈0.35** (Blacksmith chrome). No bright red. `DisablePaintLocked=true`, `btn.interactable=false`, `PickEnabled=false` on match; restore unsel a=1 on non-match |
| **When** | **Disable** — after picker rebuild wire (`TryRebuildPickerList`, chunk finish, `RebindPickerSlot`) |
| **Notes** | TL-252 skips unwired hovers (`RowName` empty). Log: `pickerDisableOther tl279=1 testRed=0 unselA=0.35 uniqueFont=… paintPath=…+unselA tl272keep=1`. Eager uniquify still in `FinalizeCachedPickClone`. |

### 3b. `RestorePickPaintOnClose` (1.0.165 TL-610)

| | |
|---|---|
| **What** | Restore default enabled PICK colors and look for both selected traits and each selected trait's cached incompatible set. Look rows up from `PickerPickByTrait` / None / Random. Do not walk the picker list. |
| **When** | **Close** — `SoulShopTraitPicker.FinishClose` before hide. Next open still runs DisablePick. |
| **Notes** | None and Random are restored only when one of them is a selected trait. |

### 4. `RefreshPlayerCardPickButtonsIfNeeded`

| | |
|---|---|
| **Lines** | ~5682–5769 |
| **What** | Re-probes Soul colors; pushes `UnselectedTextColor` / `SelectedTextColor` onto existing Soul clones; `EnsureChromeState()`; may Instantiate+`FinalizeCachedPickClone` when replacing fallback |
| **Colors** | Same normalize/fallback path as finalize |
| **When** | **Open / layout** — `ApplyPlayerCardLayout` (F10 / layout apply reason); **Soul Shop ready** — `OnSoulShopEntriesReady` → refresh picker-host list only |

### 5. `ApplySoulShopPickChrome`

| | |
|---|---|
| **Lines** | ~5840–6062 |
| **What** | For every TMP under the prepared clone: `ApplyTmpTextColor(tmp, unselectedTextColor)`; sets hover unsel/sel fields; `ApplyHovered(false)` for idle |
| **Colors** | Live/cached Soul Buy TMP (normalized); white rejected → fallback; if no Soul sample, may keep dark prefab TMP RGB at a=1 |
| **When** | **Create / warm** — once on the DDOL prepared template inside `EnsureCachedPickButtonTemplate` (not per-row after cache exists, unless `forceRefresh`) |

### 6. `PlayerCardPickButtonHover.ApplyHovered`

| | |
|---|---|
| **Lines** | ~13346–13380 |
| **What** | `textC = hovered ? SelectedTextColor : UnselectedTextColor`; idle near-white belt → use Selected; `ApplyTmpTextColor(LabelTmp, textC)` |
| **When** | **Hover** enter/exit; **OnEnable** / **OnDisable** (force unhovered); **EnsureChromeState** (called from finalize/refresh) |
| **Gate** | `OnPointerEnter` returns early if `!PickEnabled` (disabled current trait stays dimmed, no hover repaint) |

### 7. Field defaults on `PlayerCardPickButtonHover`

| | |
|---|---|
| **Lines** | ~13300–13301 |
| **What** | `UnselectedTextColor` / `SelectedTextColor` default `(0.2, 0.2, 0.2, 1)` |
| **When** | Component construction — used if `ApplyHovered` runs before chrome/finalize assigns cached Soul colors |

---

## Primitive writer

### `ApplyTmpTextColor`

| | |
|---|---|
| **Lines** | ~6422–6427 |
| **What** | `tmp.color = c`; `tmp.faceColor = c` |
| **Callers (PICK)** | `DisablePickForCurrentSelection`, `ApplySoulShopPickChrome`, `PlayerCardPickButtonHover.ApplyHovered` |

---

## Cache / sample sources (do not write PICK TMP directly)

These fill `_cachedSoulUnselTxt` / `_cachedSoulSelTxt` used by finalize / refresh / chrome:

| Function | Lines | Role | When |
|---|---|---|---|
| `ProbeAndCacheSoulBuySelectTextColors` | ~6093–6116 | Samples live Soul Buy; normalizes; sets `_soulTextColorsCached` | Soul CreateEntries; refresh; chrome if uncached |
| `TrySampleSoulBuySelectTextColorsLive` | ~6136–6391 | Reads Soul Buy `TMP.color` (may toggle OmniUI OnSelect/OnDeselect on **Soul Buy**, not PICK); reject-white / lum-swap | Called by probe / chrome opportunistic sample |
| `TryPreferFaceColorIfDarker` | ~6400–6414 | If vertex near-white but `faceColor` dark, prefer face RGB a=1 | Inside live sample |
| `NormalizeSoulPickIdleTextColor` / `IsNearWhiteText` | ~5800–5812 | Helper only | Used by sites above |
| `TrySampleLiveSelectedSoulBuyTextColor` | ~9633–9645 | Returns cached/live sel; **no PICK write callers** in tree | Dead for PICK paint |

---

## Related (no PICK text color write)

| Function | What it does | Not color |
|---|---|---|
| `WirePickerPickActions` | Sets `Option`, `PickEnabled=true`, `RowName` | Does not touch TMP / Unselected/SelectedTextColor |
| `EnsureCachedPickButtonTemplate` | Builds DDOL tpl; calls `ApplySoulShopPickChrome` once | Color via chrome only |
| `CopyTmpFontStyle` | Font/size/style/spacing only | Explicitly no color copy |
| `OnSoulShopEntriesReady` | Probe + force-refresh tpl + refresh host picks | Orchestration |

---

## Lifecycle map (when color can change)

1. **Warm / create tpl** — `EnsureCachedPickButtonTemplate` → `ApplySoulShopPickChrome` (idle unsel on prepared clone).
2. **Create row PICK** — `BuildPickButtonCell` → Soul: `FinalizeCachedPickClone`; else fallback **white**.
3. **Open / layout (F10)** — `ApplyPlayerCardLayout` → `RefreshPlayerCardPickButtonsIfNeeded` (push + EnsureChromeState).
4. **Soul Shop CreateEntries** — `OnSoulShopEntriesReady` → probe + force tpl rebuild + refresh picker host.
5. **Wire** — `WirePickerPickActions` (enables click; no color).
6. **Disable** — `DisablePickForCurrentSelection` → matched row **bright red** (TL-272 test); peers unchanged if isolation works.
7. **Hover** — `PlayerCardPickButtonHover` enter/exit → Selected vs Unselected text colors (disabled/`DisablePaintLocked` uses vertex color only).

---

## Observed product colors (logs)

Live Soul sample typically caches both idle and hover as dark `(0.2, 0.2, 0.2, 1)` (`pickFont` / `soulTextProbe` DIAG). Fallback handmade PICK is the only intentional white label path.
