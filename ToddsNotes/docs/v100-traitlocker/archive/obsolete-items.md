# Obsolete TraitLocker items

Items that were under consideration and will not be included in the project. Removed 2026-12-22 after 1.0.160 performance was approved.

## Picker timing items

### 3. Shop input probe

`LogShopInputProbe` calls `ProbeGetInputIsEnabled`, which always returns -1 because `WindowManager` has no `GetInputIsEnabled`. The held idea was to return -1 without the lookup and cache the Rewired reflection in that probe. This covered armSteal and the restore probes `probeBegin`, `probeRestoreForce`, and `probeEnd`.

### 5. BehindSolo refs

Reuse cached BehindSolo refs. Look up the WindowManager only when needed. Cache `Solo_Camera` and the WindowCanvas walk result. Do not switch that walk to `transform.Find`, because BehindSoloCanvas has a second WindowCanvas.

### 8. armSteal sub-step log

`ArmSteal` already times `park`, `stashEs`, `preferBuy`, `muteBar`, `lockSr`, `fixNav`, and the other arm steps, then discards the result. The held idea was to log those sub-steps so the remaining armSteal time is visible.

## Gray-area open-path layout and chrome

Cached open keeps the Town preload list. These ideas will not be added:

- `ExpandSplitRow` / TMP height re-measure on each open.
- Strip and reclone rows when the catalog is unchanged.
- Other open-path layout or chrome paints beyond the state sync that already runs.

Cached-open Town bounds trust already shipped as TL-559.

## Stale 1.0.89.2 open issues

These TODOs last lived in `open-issues.md` (updated 2026-11-15 for 1.0.89.2) and are not live work. Moved here 2026-12-22.

- Blank trait rows after heir selection (TL-158).
- Picker window margins (TL-70).
- Controller / arrow probe (TL-113).
- Open animation held until save-load / open perf (TL-87).
- Bad icons / junk TRAITDUMP rows (TL-45).
- Parked wheel / highlight / focus (TL-6 / TL-81).
- Cheapen layout (`tmpPropH`, skip unchanged rebuild) (TL-127).
- Save-load / open perf after 1.0.82–1.0.83.
- Skipping missing-icon rows.
