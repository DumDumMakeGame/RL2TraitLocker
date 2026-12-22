# TraitLocker worker index (hot paths)

Read this first. Full structure plan: [structure-efficiency.md](structure-efficiency.md).

## Current ship state
| File | Role |
|---|---|
| [build-queue.md](build-queue.md) | **Latest + Next only** (prefs) |
| [archive/obsolete-items.md](archive/obsolete-items.md) | Items considered and dropped from the project |
| [fallbacks-inventory.md](fallbacks-inventory.md) | Living inventory of all mod fallbacks (update on change) |
| [APPLY.md](APPLY.md) | Install + expect for current zip |
| [change-log.md](change-log.md) | Prior shipped builds (newest first) |
| [TraitLocker/](TraitLocker/) | Live source (zip contents) |
| [future-improvements.md](future-improvements.md) | Potential future improvements, not queued |

## Small UI fix → open these
| Concern | File | Notes |
|---|---|---|
| PICK color / DisablePick / wire / TMP mat | `TraitLocker/Patches/UiModExperimentsPatches.cs` | [maps/pick-text-color-sites.md](maps/pick-text-color-sites.md); **TL-480** exit clears visual chrome only; **TL-461** PickText hard Soul Buy dark (RGBA cfg removed); **TL-291** faceColor=white; Wire; DisablePick (TL-279); TL-285; **1.0.164 TL-610** cache set plus other-slot duplicate; current trait stays on; **1.0.165 TL-610** close restores enabled look from the wired row map; **1.0.168 TL-631** picker gold text; **1.0.171** gold text moves to picker trait descriptions; **1.0.169** picker clones skip native UpdateCard; postfix returns early; paint turns inactive icon/title/desc on; **1.0.170** paint template turns on icon parent, title, and description once after creation; **1.0.171** picker gold text moves from trait names to descriptions; **1.0.172** picker description gold text uses the coin mark and percent format; **1.0.173** picker description gold text drops the color tags; **1.0.174** picker description gold text is bold |
| Confirm/selection steal + Harmony mute | `TraitLocker/SoulShopConfirmSteal.cs` + `SoulShopOverlaySession.cs` | **TL-588** open-shop handle; `FindLiveSoulShopController` no scan when closed; **TL-517** Esc/reopen/leaveScene; **TL-515** OverlaySession (folds TL-511); **TL-512** Cancel handler Prefix; **F-8** CANCELPROBE deleted; **TL-509** GetButton belt; **TL-506/507/504**; **TL-596** `shopInputProbe` deleted; never open-generic; IL map [maps/input-handling-il-map.md](maps/input-handling-il-map.md) |
| Soul Shop data / description swap | `TraitLocker/Patches/SoulShopCatalogPatches.cs` | **TL-580** indexes `ActiveEntryArray[SelectedEntryIndex]`; Description box writes body onto `m_titleText`; **TL-588** returns before Unity work unless gate 110/120 and shop open; no `FindObjectsOfTypeAll`; **TL-568** SELECT follows owned gate |
| Picker input nav | `TraitLocker/PickerInputNav.cs` | **1.0.163** TL-607 Confirm is Window_Confirm only; TL-598 empty Bind deleted; **1.0.151.1** ease locked 0.07 (knob removed), hold-repeat always on; **TL-501** (superseded); **TL-497** ScrollBarInput_RL off; **TL-498** SplitRow flush; **TL-493** noTallMid; **TL-491** equals-norm; **TL-484** band; **TL-479/480/472**…; [picker-nav-overhaul-plan](picker-nav-overhaul-plan.md); [fallbacks-inventory](fallbacks-inventory.md) |
| TweenManager util | `TraitLocker/Rl2TweenUtil.cs` | **TL-600** QuietAccess typed StopAllTweensContaining lookup; **TL-594** type resolve on first Town preload frame; **TL-465** cached reflection + `TryStopTweenHandle` + skipContainingStop; **TL-419** EaseDelegate; TL-409/410/404 |
| BehindSolo drive / PICK close | `TraitLocker/SoulShopBehindSolo.cs` | TL-265 keep/re-fire; **TL-355** keepWhileShopOpen; **TL-379** OnClose skip while picker; **TL-602** product file and `[BEHINDSOLO]` tag; **1.0.166** unused dump helpers deleted |
| WindowManager lookup | `TraitLocker/WindowManagerLookup.cs` | **TL-602** product file; **TL-590** compile-time type and cached instance |
| Playtest 1.0.174 expect | [playtest-1174-expect.md](playtest-1174-expect.md) | current |
| Playtest 1.0.173 expect | [playtest-1173-expect.md](playtest-1173-expect.md) | previous |
| Playtest 1.0.172 expect (archived) | [archive/playtests/playtest-1172-expect.md](archive/playtests/playtest-1172-expect.md) | |
| Playtest 1.0.171 expect (archived) | [archive/playtests/playtest-1171-expect.md](archive/playtests/playtest-1171-expect.md) | |
| Playtest 1.0.170 expect (archived) | [archive/playtests/playtest-1170-expect.md](archive/playtests/playtest-1170-expect.md) | |
| Playtest 1.0.169 expect (archived) | [archive/playtests/playtest-1169-expect.md](archive/playtests/playtest-1169-expect.md) | |
| Playtest 1.0.168 expect (archived) | [archive/playtests/playtest-1168-expect.md](archive/playtests/playtest-1168-expect.md) | |
| Playtest 1.0.167 expect (archived) | [archive/playtests/playtest-1167-expect.md](archive/playtests/playtest-1167-expect.md) | |
| Playtest 1.0.166 expect (archived) | [archive/playtests/playtest-1166-expect.md](archive/playtests/playtest-1166-expect.md) | |
| Playtest 1.0.165 expect (archived) | [archive/playtests/playtest-1165-expect.md](archive/playtests/playtest-1165-expect.md) | |
| Playtest 1.0.164.4 expect (archived) | [archive/playtests/playtest-1164.4-expect.md](archive/playtests/playtest-1164.4-expect.md) | |
| Playtest 1.0.164.3 expect (archived) | [archive/playtests/playtest-1164.3-expect.md](archive/playtests/playtest-1164.3-expect.md) | |
| Playtest 1.0.164.2 expect (archived) | [archive/playtests/playtest-1164.2-expect.md](archive/playtests/playtest-1164.2-expect.md) | |
| Playtest 1.0.164.1 expect (archived) | [archive/playtests/playtest-1164.1-expect.md](archive/playtests/playtest-1164.1-expect.md) | |
| Playtest 1.0.164 expect (archived) | [archive/playtests/playtest-1164-expect.md](archive/playtests/playtest-1164-expect.md) | |
| Playtest 1.0.163 expect (archived) | [archive/playtests/playtest-1163-expect.md](archive/playtests/playtest-1163-expect.md) | |
| Playtest 1.0.162.1 expect (archived) | [archive/playtests/playtest-1162.1-expect.md](archive/playtests/playtest-1162.1-expect.md) | |
| Playtest 1.0.162 expect (archived) | [archive/playtests/playtest-1162-expect.md](archive/playtests/playtest-1162-expect.md) | |
| Playtest 1.0.161 expect (archived) | [archive/playtests/playtest-1161-expect.md](archive/playtests/playtest-1161-expect.md) | |
| Playtest 1.0.160 expect (archived) | [archive/playtests/playtest-1160-expect.md](archive/playtests/playtest-1160-expect.md) | |
| Playtest 1.0.159.1 expect (archived) | [archive/playtests/playtest-1159.1-expect.md](archive/playtests/playtest-1159.1-expect.md) | |
| Playtest 1.0.159 expect (archived) | [archive/playtests/playtest-1159-expect.md](archive/playtests/playtest-1159-expect.md) | |
| Playtest 1.0.158 expect (archived) | [archive/playtests/playtest-1158-expect.md](archive/playtests/playtest-1158-expect.md) | |
| Playtest 1.0.157 expect (archived) | [archive/playtests/playtest-1157-expect.md](archive/playtests/playtest-1157-expect.md) | |
| Playtest 1.0.156 expect (archived) | [archive/playtests/playtest-1156-expect.md](archive/playtests/playtest-1156-expect.md) | |
| Playtest 1.0.155 expect (archived) | [archive/playtests/playtest-1155-expect.md](archive/playtests/playtest-1155-expect.md) | |
| Playtest 1.0.154.1 expect (archived) | [archive/playtests/playtest-1154.1-expect.md](archive/playtests/playtest-1154.1-expect.md) | |
| Playtest 1.0.154 expect (archived) | [archive/playtests/playtest-1154-expect.md](archive/playtests/playtest-1154-expect.md) | |
| Playtest 1.0.153 expect (archived) | [archive/playtests/playtest-1153-expect.md](archive/playtests/playtest-1153-expect.md) | |
| Playtest 1.0.152.1 expect (archived) | [archive/playtests/playtest-1152.1-expect.md](archive/playtests/playtest-1152.1-expect.md) | |
| Playtest 1.0.152 expect (archived) | [archive/playtests/playtest-1152-expect.md](archive/playtests/playtest-1152-expect.md) | |
| Playtest 1.0.151.1 expect (archived) | [archive/playtests/playtest-1151.1-expect.md](archive/playtests/playtest-1151.1-expect.md) | |
| Playtest 1.0.150 expect (archived) | [archive/playtests/playtest-1150-expect.md](archive/playtests/playtest-1150-expect.md) | |
| Playtest 1.0.151 expect (archived) | [archive/playtests/playtest-1151-expect.md](archive/playtests/playtest-1151-expect.md) | |
| Playtest 1.0.149 expect (archived) | [archive/playtests/playtest-1149-expect.md](archive/playtests/playtest-1149-expect.md) | |
| Playtest 1.0.148 expect (archived) | [archive/playtests/playtest-1148-expect.md](archive/playtests/playtest-1148-expect.md) | |
| Playtest 1.0.147 expect (archived) | [archive/playtests/playtest-1147-expect.md](archive/playtests/playtest-1147-expect.md) | |
| Playtest 1.0.146.2 expect (archived) | [archive/playtests/playtest-1146.2-expect.md](archive/playtests/playtest-1146.2-expect.md) | |
| Playtest 1.0.145.1 expect (archived) | [archive/playtests/playtest-1145.1-expect.md](archive/playtests/playtest-1145.1-expect.md) | |
| Playtest 1.0.146.1 expect (archived) | [archive/playtests/playtest-1146.1-expect.md](archive/playtests/playtest-1146.1-expect.md) | |
| Playtest 1.0.145 expect (archived) | [archive/playtests/playtest-1145-expect.md](archive/playtests/playtest-1145-expect.md) | |
| Playtest 1.0.144 expect (archived) | [archive/playtests/playtest-1144-expect.md](archive/playtests/playtest-1144-expect.md) | |
| Playtest 1.0.143 expect (archived) | [archive/playtests/playtest-1143-expect.md](archive/playtests/playtest-1143-expect.md) | |
| Playtest 1.0.142 expect (archived) | [archive/playtests/playtest-1142-expect.md](archive/playtests/playtest-1142-expect.md) | |
| Playtest 1.0.141 expect (archived) | [archive/playtests/playtest-1141-expect.md](archive/playtests/playtest-1141-expect.md) | |
| Playtest 1.0.140 expect (archived) | [archive/playtests/playtest-1140-expect.md](archive/playtests/playtest-1140-expect.md) | |
| Playtest 1.0.139 expect (archived) | [archive/playtests/playtest-1139-expect.md](archive/playtests/playtest-1139-expect.md) | |
| Playtest 1.0.138 expect (archived) | [archive/playtests/playtest-1138-expect.md](archive/playtests/playtest-1138-expect.md) | |
| Playtest 1.0.137 expect (archived) | [archive/playtests/playtest-1137-expect.md](archive/playtests/playtest-1137-expect.md) | |
| Playtest 1.0.136 expect (archived) | [archive/playtests/playtest-1136-expect.md](archive/playtests/playtest-1136-expect.md) | |
| Playtest 1.0.135 expect (archived) | [archive/playtests/playtest-1135-expect.md](archive/playtests/playtest-1135-expect.md) | |
| Playtest 1.0.134 expect (archived) | [archive/playtests/playtest-1134-expect.md](archive/playtests/playtest-1134-expect.md) | |
| Playtest 1.0.133 expect (archived) | [archive/playtests/playtest-1133-expect.md](archive/playtests/playtest-1133-expect.md) | |
| Playtest 1.0.132 expect (archived) | [archive/playtests/playtest-1132-expect.md](archive/playtests/playtest-1132-expect.md) | |
| Playtest 1.0.131.1 expect (archived) | [archive/playtests/playtest-1131.1-expect.md](archive/playtests/playtest-1131.1-expect.md) | |
| Playtest 1.0.131 expect (archived) | [archive/playtests/playtest-1131-expect.md](archive/playtests/playtest-1131-expect.md) | |
| Playtest 1.0.130 expect (archived) | [archive/playtests/playtest-1130-expect.md](archive/playtests/playtest-1130-expect.md) | previous |
| Playtest 1.0.129 expect (archived) | [archive/playtests/playtest-1129-expect.md](archive/playtests/playtest-1129-expect.md) | |
| Playtest 1.0.128.2 expect (archived) | [archive/playtests/playtest-1128.2-expect.md](archive/playtests/playtest-1128.2-expect.md) | |
| Playtest 1.0.128.1 expect (archived) | [archive/playtests/playtest-1128.1-expect.md](archive/playtests/playtest-1128.1-expect.md) | |
| Playtest 1.0.128 expect (archived) | [archive/playtests/playtest-1128-expect.md](archive/playtests/playtest-1128-expect.md) | |
| Playtest 1.0.127 expect (archived) | [archive/playtests/playtest-1127-expect.md](archive/playtests/playtest-1127-expect.md) | |
| Playtest 1.0.126 expect (archived) | [archive/playtests/playtest-1126-expect.md](archive/playtests/playtest-1126-expect.md) | |
| Nav overhaul plan | [picker-nav-overhaul-plan.md](picker-nav-overhaul-plan.md) | TL-450/451 |
| Playtest 1.0.125 expect (archived) | [archive/playtests/playtest-1125-expect.md](archive/playtests/playtest-1125-expect.md) | |
| Playtest 1.0.124 reviews | [playtest-1124c-log-review.md](playtest-1124c-log-review.md) | prior |
| Playtest 1.0.124 expect (archived) | [archive/playtests/playtest-1124-expect.md](archive/playtests/playtest-1124-expect.md) | |
| Playtest 1.0.123 expect (archived) | [archive/playtests/playtest-1123-expect.md](archive/playtests/playtest-1123-expect.md) | |
| Playtest 1.0.122 expect (archived) | [archive/playtests/playtest-1122-expect.md](archive/playtests/playtest-1122-expect.md) | |
| Playtest 1.0.121.2 (archived) | [archive/playtests/playtest-1121.2-expect.md](archive/playtests/playtest-1121.2-expect.md) | |
| Playtest 1.0.121.1 (archived) | [archive/playtests/playtest-1121.1-expect.md](archive/playtests/playtest-1121.1-expect.md) | |
| Playtest 1.0.121 (archived) | [archive/playtests/playtest-1121-expect.md](archive/playtests/playtest-1121-expect.md) | |
| Playtest 1.0.120 (archived) | [archive/playtests/playtest-1120-expect.md](archive/playtests/playtest-1120-expect.md) | |
| Playtest 1.0.119 (archived) | [archive/playtests/playtest-1119-expect.md](archive/playtests/playtest-1119-expect.md) | |
| Playtest 1.0.118 (archived) | [archive/playtests/playtest-1118-expect.md](archive/playtests/playtest-1118-expect.md) | |
| Playtest 1.0.117 (archived) | [archive/playtests/playtest-1117-expect.md](archive/playtests/playtest-1117-expect.md) | |
| Playtest 1.0.115 (archived) | [archive/playtests/playtest-1115-expect.md](archive/playtests/playtest-1115-expect.md) | |
| Playtest 1.0.114 (archived) | [archive/playtests/playtest-1114-expect.md](archive/playtests/playtest-1114-expect.md) | + findings |
| Playtest 1.0.113 (archived) | [archive/playtests/playtest-1113-expect.md](archive/playtests/playtest-1113-expect.md) | |
| Playtest 1.0.112 (archived) | [archive/playtests/playtest-1112-expect.md](archive/playtests/playtest-1112-expect.md) | |
| Playtest 1.0.111 (archived) | [archive/playtests/playtest-1111-expect.md](archive/playtests/playtest-1111-expect.md) | + findings; Log `archive/logs/LogOutput_1111.log` |
| Shop stronger mute (auto) | `TraitLocker/SoulShopMute.cs` | **TL-506** skip ForceEnable while steal armed; **TL-504** `ForceEnableShopInput` on RestoreMute; **TL-372** CG+raycaster |
| Soul Shop UI dim (auto) | `TraitLocker/SoulShopUiDim.cs` | TL-309 tint dim auto; **TL-564** duration locked 0.5 (`DimTweenDuration` knob removed); **1.0.167 TL-628** leftover Bind dimTweenDur boot log deleted; **TL-409** TweenManager `DimTweenDriver.Progress`; F6 A/B deleted TL-499 |
| Picker open/host/CanvasScaler | `TraitLocker/SoulShopTraitPicker.cs` | Own-canvas host; **1.0.152** sortingOrder 5000, overrideSorting false; drop on `TL_PickerDrop`; **TL-563** drop locked (0,50); Town dummy preload; **TL-410** fade/drop TweenManager; **TL-457** reopen during close anim → `FinishCloseNow`; **TL-597** F-key changes removed; **TL-587** `[OCPROBE]` deleted in **TL-596**; **TL-591** post-open dim renderer warm-up; **TL-594** preload-start tween resolve; **TL-595** cached open skips entry rescan; **1.0.164 TL-606** PICK on current trait closes; **TL-614** `_shellKind` deleted; **1.0.165** FinishClose restores PICK look before hide |
| Live layout knobs | `TraitLocker/PickerShellConfig.cs` + [maps/picker-live-layout-knobs.md](maps/picker-live-layout-knobs.md) | **1.0.153:** TraitPickerShell keys gone. **1.0.166 TL-601:** empty TraitPickerShell section is not created or saved. Drop locked (0,50) TL-563. DimTweenDuration locked 0.5 TL-564. ScrollRect graphic alpha hardcoded 1 (TL-562); no cfg reload. Map predates 1.0.151. |
| Save-slot load / catalog rebuild | `TraitLocker/SaveSlotIdentity.cs` + `TraitLocker/TraitCatalog.cs` + `TraitLocker/TraitLockerSave.cs` | **TL-584** trait load after `LoadCurrentProfileData`. **1.0.165** postfix then `TraitCatalog.ResetCache` and `EnsureBuilt`, then TraitTwo to Random only when both slots are locked to concrete incompatible traits. **1.0.167 TL-627** catalog dump deleted; incompatibility cache stays. **1.0.168 TL-630** after the trimmed catalog is built, a saved slot id that is not a catalog trait, None, or Random is written as -1. **1.0.171** picker descriptions append gold text and Coin_Icon when the rounded gold percent is not 0. **1.0.172** that gold text is three spaces, `(`, the gold mark, then ` +XX%)`. **1.0.173** drops the color tags from that gold text. **1.0.174** wraps `(`, the gold mark, then ` +XX%)` in bold tags. |
| Heir lock | `TraitLocker/Patches/LineageHeirTraitLockPatches.cs` | **TL-571** owned gates. **1.0.165** slot 1 Random keeps locked TraitTwo and rerolls a conflicting heir TraitOne. Both concrete locks keep the TraitTwo reroll. **1.0.166 TL-623** None forces that heir trait empty. **1.0.167 TL-622** after roll and locks, exactly one heir trait moves to TraitOne and TraitTwo blanks, including slot 1 locked to None. Config stays. |
| Version / Harmony install | `TraitLocker/Plugin.cs` + `TraitLocker.csproj` | **1.0.174** picker description gold text is bold. Explicit `<Compile>` list |

## Ship zip (copy-ready)
Include: `TraitLocker/**`, `APPLY.md`, current `playtest-NNNN-expect.md`, optionally `maps/picker-live-layout-knobs.md` + slim `build-queue.md`.  
Do **not** need in zip: full `MANIFEST.md` history, old zips, LogOutput, Baseline, `third-party/`.

## Live maps
| [maps/](maps/) | Hot-path reference maps (PICK colors, live layout knobs, Unity draw-order overrides, input/focus IL) |
| [maps/input-handling-il-map.md](maps/input-handling-il-map.md) | Offline `Assembly-CSharp.dll` IL: Rewired Omni delegates, `SetKeyboardEnabled`, `SetIsOpen`/`SetHasFocus`, `CloseWindow`, Esc keys-dead chain (WF-1) |

## Archives (not live)
| Shelf | Contents |
|---|---|
| [archive/zips/](archive/zips/) | All `RL2_TraitLocker_*.zip` (no zip at root) |
| [archive/logs/](archive/logs/) | `LogOutput*` / `build-*.log` / Player logs |
| [archive/playtests/](archive/playtests/) | Older playtests; root keeps current + previous only |
| [archive/probes/](archive/probes/) | hut*/field-probe*/APPLY-PROBE*/APPLY-ROWSTRUCT*/one-offs |
| [archive/retired-probes.md](archive/retired-probes.md) | Retired probe recreation notes. Future retired probes go here too. |
| [media/](media/) | Playtest PNGs |

## Do not dig first
- `archive/` shelves unless comparing a named prior build
- `MANIFEST.md` (legacy 0.5.1 header + full history) — prefer build-queue + change-log
- `TraitLocker.Baseline/` — side channel only
