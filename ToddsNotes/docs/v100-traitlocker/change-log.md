# TraitLocker change log

Older shipped builds (newest first). Current + next live in [build-queue.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/build-queue.md). Fuller history also in MANIFEST.md.

## 1.0.174 (bold picker gold text)

- Make the picker description gold text bold.
- Keep the three leading spaces outside the bold tags. Wrap `(`, the gold mark, then ` +XX%)` in `<b>` and `</b>`. No color tags.
- The gold mark stays the Coin_Icon glyph when it can be retrieved, and the word Gold when it cannot.
- Bare trait names stay. Zero gold, None, and Random stay unchanged.
- Live source for this ship was 1.0.173.
- Markers: `TraitLocker 1.0.174` / `picker1174=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.174.zip`. Expect: playtest-1174-expect.md.

## 1.0.173 (drop picker gold color tags)

- Drop the `<color=#EFE321>` and `</color>` tags from the picker description gold text.
- Keep the rest of the 1.0.172 format: three spaces, `(`, the gold mark, then ` +XX%)`.
- The gold mark stays the Coin_Icon glyph when it can be retrieved, and the word Gold when it cannot.
- Bare trait names stay. Zero gold, None, and Random stay unchanged.
- Live source for this ship was 1.0.172.
- Markers: `TraitLocker 1.0.173` / `picker1173=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.173.zip`. Expect: playtest-1173-expect.md.

## 1.0.172 (picker description gold text format)

- Picker description gold text is three spaces, `(`, the gold mark, then ` +XX%)` in #EFE321.
- The gold mark is the Coin_Icon glyph when `TextGlyphLibrary.GetTextGlyphRichTextString("Coin_Icon")` returns a tag. If the icon cannot be retrieved, the mark is the text Gold.
- Bare trait names and description gold placement from 1.0.171 stay. Zero gold, None, and Random stay unchanged.
- Live source for this ship was 1.0.171.
- Markers: `TraitLocker 1.0.172` / `picker1172=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.172.zip`. Expect: playtest-1172-expect.md.

## 1.0.171 (picker gold text on descriptions)

- Picker trait names return to the bare trait name.
- When the rounded gold percent is not 0, picker trait descriptions end with `  (+XX%)` in #EFE321 and the Coin_Icon glyph from `TextGlyphLibrary.GetTextGlyphRichTextString("Coin_Icon")`.
- A zero gold amount does not append gold text. None and Random descriptions stay unchanged. An empty trait description still gets the gold text.
- Missing-cache reapply fallbacks keep the bare name and put gold text on the description.
- 1.0.169 UpdateCard skip and 1.0.170 template icon-parent activation stay.
- Live source for this ship was 1.0.170.
- Markers: `TraitLocker 1.0.171` / `picker1171=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.171.zip`. Expect: playtest-1171-expect.md.

## 1.0.170 (paint-template activation)

- Once after the existing paint template is created (`TL_TraitTpl` and `TL_TraitTpl_Chunk`), turn on the icon parent, title, and description if they are inactive.
- Every picker row still instantiates from that template. Per-row paint still writes title, description, gold text, icon, and PICK.
- 1.0.169 clone UpdateCard skip, postfix early return, and per-row activation stay.
- Live source for this ship was 1.0.169.
- Markers: `TraitLocker 1.0.170` / `picker1170=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.170.zip`. Expect: playtest-1170-expect.md.

## 1.0.169 (clone UpdateCard skip)

- Picker clones skip native `PlayerCardRightPageEntry.UpdateCard`. A Harmony prefix is keyed by clone instance ids.
- The UpdateCard postfix returns early for those clones so it does not repaint.
- The reflective UpdateCard invoke in `PaintTraitEntryRow` is deleted. If the icon, title, or description object is inactive, paint turns it on.
- Stock player-card UpdateCard stays. Gold title text and off-catalog id repair from 1.0.168 stay.
- Live source for this ship was 1.0.168.
- Markers: `TraitLocker 1.0.169` / `picker1169=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.169.zip`. Expect: playtest-1169-expect.md.

## 1.0.168 (TL-630, TL-631)

- **TL-630:** after the trimmed catalog is built, a saved slot id that is not a catalog trait, None, or Random is written as -1 (Random).
- **TL-631:** picker trait names with a nonzero rounded gold percent append `  (+XX% gold)` in #EFE321. If the name already has formatting tags, the gold text is inserted inside those tags. A zero gold amount leaves the name unchanged.
- Live source for this ship was 1.0.167.
- Markers: `TraitLocker 1.0.168` / `picker1168=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.168.zip`. Expect: playtest-1168-expect.md.

## 1.0.167 (TL-622, TL-627, TL-628)

- **TL-622:** after the natural roll and locks, a heir with exactly one trait keeps that trait on TraitOne and TraitTwo blank. This runs regardless of the lock values, including when slot 1 is locked to None. Config stays.
- **TL-627:** the `[TRAITINCOMPAT]` catalog dump is gone. The incompatibility cache stays.
- **TL-628:** leftover boot logs are gone. The version line, cfg path, runner line, `SafePatchAll failed=`, Harmony marker, and trait save load line stay.
- Live source for this ship was 1.0.166.
- Markers: `TraitLocker 1.0.167` / `picker1167=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.167.zip`. Expect: playtest-1167-expect.md.

## 1.0.166 (TL-623, TL-601, TL-602, TL-599)

- **TL-623:** a heir slot locked to None forces that heir trait empty. Random still leaves the rolled trait. Slot 1 locked to None stays empty and does not take TraitTwo.
- **TL-601:** boot no longer creates or saves the empty TraitPickerShell config section.
- **TL-602:** deleted unused BehindSolo dump helpers TickRewriteDetect, ForceOffStickyLeftovers, DumpStickyEsc, and DumpDualBlurState. Live BehindSolo drive stays.
- **TL-599:** Harmony-patched log and TraitLocker.csproj comments are the current version and a one-line purpose.
- Live source for this ship was 1.0.165.
- Markers: `TraitLocker 1.0.166` / `picker1166=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.166.zip`. Expect: playtest-1166-expect.md.

## 1.0.165 (TL-610 close paint, catalog rebuild, Random repair, heir TraitOne reroll)

- **TL-610:** on picker close, restore default enabled PICK colors and look for both selected traits and each selected trait's cached incompatible set. Rows are looked up from the wired row map. The picker list is not walked. None and Random are restored only when selected. Next open still runs DisablePick.
- After save load, `TraitCatalog.ResetCache` and `TraitCatalog.EnsureBuilt` rebuild the trimmed catalog and incompatibility cache.
- After that rebuild, and when the Soul Shop opens, both concrete incompatible locks set TraitTwo to Random. TraitOne stays. None or Random is skipped.
- Slot 1 Random or None and slot 2 concrete lock: keep TraitTwo and reroll a conflicting heir TraitOne. Both concrete locks keep the 1.0.164 TraitTwo EnsureValid behavior.
- After the natural roll and locks, a blank heir TraitOne takes TraitTwo. Config stays.
- Temporary 1.0.164.1 reroll override and confirm logs are not carried. TL-599, TL-601, and TL-602 were not included.
- Live source for this ship was restored from 1.0.164.
- Markers: `TraitLocker 1.0.165` / `picker1165=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.165.zip`. Expect: playtest-1165-expect.md.

## 1.0.164.4 (config repair and heir TraitOne reroll)

- After the save-load catalog rebuild, and again when the Soul Shop opens, repair the config only when both slots are locked to concrete incompatible traits. Replace TraitTwo with `EnsureValid` and `SetTraitTwo`. Leave TraitOne unchanged. Do not repair when either slot is None or Random. Run the repair only when the trimmed catalog and incompatibility cache are present.
- When slot 1 is Random or None and slot 2 is a concrete lock, keep the locked TraitTwo. If the rolled TraitOne conflicts with it, reroll TraitOne on the heir only to a catalog trait not equal to TraitTwo and not in TraitTwo's cached incompatible set. Do not reroll TraitTwo. Do not write the heir reroll back to the config.
- When both slots are concrete locks, the existing TraitTwo reroll stays.
- Temporary heir reroll limit 10000 and temporary confirm logs stay. New temporary log: heir TraitOne reroll with rejected TraitOne, kept TraitTwo, and replacement TraitOne.
- Catalog rebuild after save load stays. The 1.0.165 close paint was not shipped.
- Live source for this ship was 1.0.164.3.
- Markers: `TraitLocker 1.0.164.4` / `picker1164_4=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.164.4.zip`. Expect: playtest-1164.4-expect.md.

## 1.0.164.3 (compile hotfix of 1.0.164.2)

- Same-purpose 4th-term bump. Plugin.cs boot summary now concatenates the two adjacent 1.0.164.1 string literals, so the 1.0.164.2 CS1003 missing `+` no longer fails compile.
- Catalog rebuild after save load stays. Temporary heir reroll limit 10000 and temporary confirm logs from 1.0.164.1 stay.
- TL-610, TL-611, and TL-606 behavior is unchanged. The 1.0.165 close paint was not shipped.
- Live source for this ship was 1.0.164.2.
- Markers: `TraitLocker 1.0.164.3` / `picker1164_3=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.164.3.zip`. Expect: playtest-1164.3-expect.md.

## 1.0.164.2 (catalog rebuild after save load)

- After `SaveManager.LoadCurrentProfileData`, the existing postfix still loads chosen traits, then `TraitCatalog.ResetCache` and `TraitCatalog.EnsureBuilt` rebuild the trimmed rarity 1/2/3 catalog and the both-directions incompatibility cache before lineage or Town. No new Harmony patch. Heir lock behavior is unchanged.
- Temporary heir reroll limit 10000 and temporary confirm logs from 1.0.164.1 stay.
- TL-610, TL-611, and TL-606 behavior is unchanged. The 1.0.165 close paint was not shipped.
- Live source for this ship was 1.0.164.1.
- Markers: `TraitLocker 1.0.164.2` / `picker1164_2=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.164.2.zip`. Expect: playtest-1164.2-expect.md.

## 1.0.164.1 (temporary reroll limit and 1.0.164 confirm logs)

- Temporary heir reroll limit 10000. After `LineageWindowController.OnOpen`, remaining `m_numRerolls` is set to 10000 and the reroll button stays shown while that count is above 0. Native press still refuses only when remaining is 0. Heir count is unchanged.
- Temporary confirm logs: picker open after DisablePick; EnsureValid replacement; PICK on the already selected trait; lineage open remaining rerolls. Delete later with the revert. No flag gates.
- TL-610, TL-611, and TL-606 behavior is unchanged. TL-614 has no log.
- Live source for this ship was 1.0.164.
- Markers: `TraitLocker 1.0.164.1` / `picker1164_1=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.164.1.zip`. Expect: playtest-1164.1-expect.md.

## 1.0.164 (TL-614, TL-610, TL-611, TL-606)

- **TL-614:** deleted unused locals `pickInset`, `scrollbarWidth`, `centerIcon`, and `centerTitleDesc` in `ApplyPlayerCardLayout`, plus unused `textRightMargin` and `textLeftInset`. Deleted unused `SoulShopTraitPicker._shellKind` and its assignments. Locked PlayerCard values stay in `PlayerCardUiConfig`.
- **TL-610:** library-ready catalog build fills `Dictionary<TraitType, HashSet<TraitType>>` from `IncompatibleTraits` in both directions. Catalog reset clears the cache. DisablePick uses one pass for the other slot's same trait or cached set. None and Random stay selectable. The open picker's current trait stays selectable. No `AreCompatible` per row on open.
- **TL-611:** incompatible TraitTwo rerolls as a random catalog trait that is not TraitOne and is not in TraitOne's cached incompatible set. The game reroll is not called.
- **TL-606:** PICK on the already selected trait closes the picker without writing the locked trait again.
- Live source for this ship was 1.0.163.
- Markers: `TraitLocker 1.0.164`. Zip: `archive/zips/RL2_TraitLocker_v1.0.164.zip`. Expect: playtest-1164-expect.md.

## 1.0.163 (TL-609, TL-607, TL-598, TL-600)

- **TL-609:** after the catalog has library data, one `[TRAITINCOMPAT]` Info line per catalog trait lists that trait's `IncompatibleTraits` names. Picker and heir behavior are unchanged.
- **TL-607:** `PickerInputNav.RewiredConfirmNames` is `Window_Confirm` only. Unity Submit fallback stays. Keyboard and controller Confirm stay on `Window_Confirm`.
- **TL-598:** deleted the empty `PickerInputNav.Bind` method and its `Plugin.BindConfig` call.
- **TL-600:** `StopAllTweensContaining` is resolved with QuietAccess typed lookup. Town preload no longer emits the HarmonyX `(string)` miss. Dim animation path stays.
- Live source for this ship was 1.0.162.1.
- Markers: `TraitLocker 1.0.163`. Zip: `archive/zips/RL2_TraitLocker_v1.0.163.zip`. Expect: playtest-1163-expect.md.

## 1.0.162.1 (TL-603)

- **TL-603:** stopped the Info log `TraitCatalog built` on Town CreateEntries and picker preload. Catalog rebuild behavior is unchanged.
- **TL-603:** stopped the Info log `attached PlayerCardLifecycleRunner` on each Town load. The runner still attaches. `EnsureLifecycleRunner FAIL` warning stays.
- **TL-603:** deleted `_loggedBind` and the unused `_stopLeaveLogBudget` and `_barRedirectBudget` counters. Failure warnings stay unbudgeted. No new once-flags, budgets, or cooldowns.
- Live source for this ship was 1.0.162. Catalog rebuild skip-if-cached was not built.
- Markers: `TraitLocker 1.0.162.1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.162.1.zip`. Expect: playtest-1162.1-expect.md.

## 1.0.162 (TL-597 through TL-602)

- **TL-597:** removed every F-key change from source: F2 soul stones, F3 gold, F9 Soul Shop open, leftover F-key comments, and F-key log markers. No F-key binds.
- **TL-598:** logging stays high level. Removed Info logs that fire on every Town load, Soul Shop open, or picker open/close. Failure warnings stay.
- **TL-599:** removed feature-flag markers from code and logs, including `pickerNNNN=1`, `tl###=1`, and similar success tokens. Boot marker is `TraitLocker 1.0.162`.
- **TL-600:** deleted unused Shift+F5 dump `TryDumpSoulShopButtonTextColors` and its comment.
- **TL-601:** deleted unused Hut leftovers `HideMiddleEquipCluster` and unused alias `ApplyPreBuyTwoSectionChrome`.
- **TL-602:** renamed `SoulShopBlurProbe.cs` to `SoulShopBehindSolo.cs` and `WindowManagerProbe.cs` to `WindowManagerLookup.cs`. Historical `[BLURPROBE]` is now `[BEHINDSOLO]`. Live BehindSolo drive and WindowManager lookup stay.
- Live source for this ship was 1.0.161. Later todo items were not built: empty `PickerInputNav.Bind`, Harmony changelog shorten, TweenManager quiet miss, TraitPickerShell section, unused BehindSolo dump helpers.
- Markers: `TraitLocker 1.0.162`. Zip: `archive/zips/RL2_TraitLocker_v1.0.162.zip`. Expect: playtest-1162-expect.md.

## 1.0.161 (TL-596)

- **TL-596:** remaining probes deleted from source. Removed `[OCPROBE]` (`OcProbe.cs` and its hooks), `[SLOTPROBE]` logs, `[SHOPSTEAL] shopInputProbe` lines, `[PICKINPUT]` info dumps, `[TraitLocker][LOAD]` timings, `tl580 calls/swaps` counter, `[COST]`, `[PLAYERCARD]` timing/P1/H1/D1/split-ok lines, and the once-per-session `[TRAITLIST]` dump. Also deleted dead probe leftovers that no longer emit: unused PlayerCard dump methods, `LogInputState`, unused `navDump`, and unused `[WMPROBE]` constant.
- Product logs and failure warnings stay: `[TRAITPICKER]`, `[SHOPMUTE]`, `[UIDIM]`, `[SELECT]`, `[CHROME]`, `[WMDUMMY]`, `[PLAYERCARD]` product lines, `[DESC]` warnings, and `[SHOPSTEAL]` product lines. Save-slot section reads stay. Scene hooks still warm the PICK template, start Town preload, and clear the tracked open shop on unload.
- Recreation notes: `archive/retired-probes.md`. Live source for this ship was 1.0.160.
- Markers: `picker1161=1 tl596=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.161.zip`. Expect: playtest-1161-expect.md.

## 1.0.160 (TL-594, TL-595)

- **TL-594:** on Town sceneLoaded, the first preload frame resolves TweenManager, Tween, Ease, and the tween stop methods. That frame does no other preload work. Host build, row rebuild, and the rest of preload start on a later frame. No tween is started. The StopAllTweensContaining(string) miss may move to that preload frame. First picker SELECT reuses the cached resolve.
- **TL-595:** ShowCached no longer calls EnsureShopEntryCache. A normal cached open does not call FindObjectsOfTypeAll<SoulShopOmniUIEntry>. FinishClose RefreshSoulShopChrome fallback stays on the tracked open shop. TryOpenSync may still scan and stores scene-valid entries only. Confirm-name fallback is unchanged.
- Live source for this ship was 1.0.159. Picker timing items 3, 5, and 8 were not built. Gray-area held items were not built.
- Markers: `picker1160=1 tl594=1 tl595=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.160.zip`. Expect: playtest-1160-expect.md.

## 1.0.159.1 (TL-592)

- **TL-592:** after Town preload is Ready, idle frames warm Rewired, SelectedEntryIndex, Solo_Camera, BehindSolo, and WindowCanvas, one item per frame. BehindSolo and WindowCanvas cache from the Town-loaded shop clone, including while inactive. Scene-invalid prefab is not cached. WindowCanvas warm lookup accepts the loaded inactive clone. These five skip the shop-open frame. Dim renderer list stays on the post-open warm-up. If a cache is empty at SELECT, the open path does that lookup itself. Dim animation stays paused.
- Picker timing items 3, 5, 6, and 8 were not built. Gray-area held items were not built.
- Markers: `picker1159_1=1 tl592=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.159.1.zip`. Expect: playtest-1159.1-expect.md.

## 1.0.159 (TL-580, TL-591)

- **TL-580:** Description-box `PaintBox` writes `TraitShopCatalog.GetDescriptionBody(slot)` onto `m_titleText` and does not write the trait title there. Title box, Stats box, icon paint, `GetSoulShopData` swap, and vanilla 110 and 120 stay unchanged. Description-box `m_text1` and `m_text2` stay as vanilla wrote them.
- **TL-591:** cold-open warm-up runs one lookup per idle frame after the shop opens: WindowCanvas, BehindSolo plus Solo_Camera, Rewired, dim renderer list without stashing colors, and SelectedEntryIndex. Mute, dim, and live shop window use the tracked shop before `FindObjectsOfTypeAll`. `TryResolveRewired` uses `Type.GetType("Rewired.ReInput, Rewired_Core")`, with `AccessTools.TypeByName` only as the fallback. Warm-up skips the shop-open frame and picker opening. If SELECT happens first, the open does leftover items itself. Dim animation stays paused.
- Picker timing items 3, 5, 6, and 8 were not built. Gray-area held items were not built.
- Markers: `picker1159=1 tl580=1 tl591=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.159.zip`. Expect: playtest-1159-expect.md.

## 1.0.158 (TL-590, TL-580)

- **TL-590 item 1:** `WindowManagerProbe.ResolveWmType` returns `typeof(RL_Windows.WindowManager)`. The WindowManager instance and the private `Instance` property are cached. `FindObjectsOfTypeAll` runs only when the cached instance is missing or destroyed.
- **TL-590 item 2:** ActiveWindow reads use public static `WindowManager.ActiveWindow`. Writes poke public static `WindowManager.OpenWindows`. Detail strings stay the same. Missing `activeWindow` fields and `SetActiveWindow` are not looked up.
- **TL-590 item 4:** `DisarmSteal` drops the unused `ProbeGetInputIsEnabled` call.
- **TL-580:** `FindSelectedModSlot` and `FindSelectedCustomEntry` index `ActiveEntryArray[SelectedEntryIndex]`. TL-588 type and open-shop guards stay. No scene scan and no `GetComponentsInChildren` fallback. Vanilla 110 and 120 stay unchanged.
- Picker timing items 3, 5, 6, 7, and 8 were not built. Gray-area held items were not built.
- Markers: `picker1158=1 tl590=1 tl580=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.158.zip`. Expect: playtest-1158-expect.md.

## 1.0.157 (TL-588)

- **TL-588:** TL-580 no longer scans the scene on `GetSoulShopData`. Soul Shop `OnOpen` tracks the open shop and fills the live controller cache. `OnClose` and scene unload clear that handle. The postfix returns before any Unity call unless the type is gate 110 or 120 and the shop is open, then reads the selected entry from the tracked shop. `FindObjectsOfTypeAll` and `GetComponentsInChildren` fallbacks in `FindSelectedModSlot` are deleted. `SelectedEntryIndex` is resolved once. `FindLiveSoulShopController` uses the tracked shop and returns null without scanning when the shop is closed. Counter log `tl580 calls=N swaps=M scans=0` once per second only while counts change.
- Mod-row description swaps stay. Vanilla rows stay unchanged.
- Gray-area held items were not built.
- Markers: `picker1157=1 tl588=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.157.zip`. Expect: playtest-1157-expect.md.

## 1.0.156 (TL-581, TL-582, TL-572, TL-587, TL-583, TL-580, TL-584, TL-585, TL-576, TL-579)

- **TL-581:** picker Up/Down wraps on the enabled PICK list.
- **TL-582:** spacer-drag raycast logs removed. Raycast behavior stays.
- **TL-572 / TL-587:** info-only `[OCPROBE]` close and open timings. 0.4s timer unchanged. Dim timed only.
- **TL-583:** info-only `[SLOTPROBE]` identity lines. No native save writes.
- **TL-580:** selected mod row swaps description title, body, and stats title. Vanilla `SoulShopData` is not written.
- **TL-584:** chosen traits load after the selected save slot finishes loading.
- **TL-585:** trait keys live under `[StoreName-UserID-SaveSlot]`. Fallbacks `NoStore` and `NoID`.
- **TL-576 / TL-579:** F2 and F3 keep their amounts and now refresh the soul and gold HUD.
- Gray-area held items were not built.
- Markers: `picker1156=1 tl581=1 tl582=1 tl572=1 tl587=1 tl583=1 tl580=1 tl584=1 tl585=1 tl576=1 tl579=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.156.zip`. Expect: playtest-1156-expect.md.

## 1.0.155 (TL-572 through TL-579)

- **TL-572 / TL-573:** Soul Shop input returns 0.4s after picker close start, plus Esc/Cancel release. Close tween stays visual. PostCloseSettle frames removed. Restore runs once.
- **TL-575:** `PaintEntryIcon` writes only `m_icon`.
- **TL-576:** F2 adds 1000 soul stones. **TL-579:** F3 adds 100000 gold.
- **TL-577:** config file `RL2TraitLocker.cfg`. Old cfg left in place.
- **TL-578:** `SoulShopTraitOne` / `SoulShopTraitTwo`. -1 Random, 0 None, else trait id. No migration.
- Markers: `picker1155=1 tl572=1 tl573=1 tl575=1 tl576=1 tl577=1 tl578=1 tl579=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.155.zip`. Expect: playtest-1155-expect.md.

## 1.0.154.1 (compile hotfix of 1.0.154)

- Same-purpose 4th-term bump. Missing `using UnityEngine` so `Sprite` resolves in `SoulShopCatalogPatches`. Unreachable `StartPreload` `if (!PreloadEnabled) return` dropped. Unused `paintPath` dropped.
- 1.0.154 product items TL-566 through TL-571 stay. Held TL-572 and TL-573 were not built.
- Markers: `picker1154_1=1 picker1154=1 tl566=1 tl567=1 tl568=1 tl569=1 tl570=1 tl571=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.154.1.zip`. Expect: playtest-1154.1-expect.md.

## 1.0.154 (TL-566 through TL-571 trait rows follow owned 110/120)

- **TL-566:** Deleted Emblematic Affinity (10002) and its UI. `SoulShopIconSourceChosen` unbound. Existing 10002 save keys not stripped.
- **TL-567:** Fresh trait Kind defaults Random. Payload stays 0. Existing cfg values stay.
- **TL-568:** No TraitLocker buy. SELECT follows owned Preferential Treatment (110) and Existential Appeasement (120).
- **TL-569:** TraitLocker writes only BepInEx config.
- **TL-570:** Custom save ids 10000/10001 removed. Shop rows and SELECT stay, identified by row name.
- **TL-571:** Heir lock follows owned 110/120. Random or None does not force a concrete heir trait.
- Save-load and uninstall stay with DumDum. Gray-area held items were not built.
- Markers: `picker1154=1 tl566=1 tl567=1 tl568=1 tl569=1 tl570=1 tl571=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.154.zip`. Expect: playtest-1154-expect.md.

## 1.0.153 (TL-563 drop offset locked, TL-564 DimTweenDuration locked)

- **TL-563:** Picker drop offset hardcoded X=0 Y=50. `DropOffsetX` and `DropOffsetY` knobs and readers removed. Open still starts `TL_PickerDrop` at rest+(0,50) and tweens to rest. Close still reverses that offset. Fade stays on the host CanvasGroup. Bind, open, and close logs print `drop=(0,50)`.
- **TL-564:** `DimTweenDuration` hardcoded at 0.5. Knob and readers removed. Host CanvasGroup fade, `TL_PickerDrop` tween, and shop CanvasRenderer dim/undim tween stay and use 0.5. `[Chosen]` save keys unchanged. Remaining TraitPickerShell keys: none.
- Gray-area held items were not built.
- Markers: `picker1153=1 tl563=1 tl564=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.153.zip`. Expect: playtest-1153-expect.md.

## 1.0.152.1 (TL-562 ScrollRect graphic alpha 1)

- Same-purpose hotfix of 1.0.152. Picker ScrollRect root Graphic alpha hardcoded from 0 to 1 so trait entries stay visible.
- Graphic stays enabled. Viewport RectMask2D stays forced on. `ScrollRectGraphicAlpha` knob stays removed. Bind and Apply logs print `srGfxA=1`. ScrollRect size/pos writes stay off.
- Gray-area held items were not built.
- Markers: `picker1152_1=1 tl562=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.152.1.zip`. Expect: playtest-1152.1-expect.md.

## 1.0.152 (TL-557 CanvasRenderer dim, TL-558 picker sort, TL-559 trusted Town bounds)

- **TL-557:** Soul Shop dim multiplies CanvasRenderer colors by 0.45. Graphic/TMP colors stay unchanged. Renderer list reused across opens. ColorTint overwrite falls back to Graphic/TMP for that button.
- **TL-558:** Picker `sortingOrder` 5000, `overrideSorting` false, so the list draws above BehindSolo.
- **TL-559:** Cached reopen trusts Town preload row bounds; no cached-open layout rebuild or live remeasure.
- Markers: `picker1152=1 tl557=1 tl558=1 tl559=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.152.zip`. Expect: playtest-1152-expect.md.

## 1.0.151.1 (perf locked, knobs pruned, drop fix, Town dummy preload)

- Rebuild of the held 1.0.150 Next-build queue. 1.0.150 perf flags locked on; OFF paths and binds deleted.
- Removed Debug (8), `[Probes]` (5), HideChrome, ShellAlpha, DisableMasks, ForceWorldVisible, ListExpandScale, CanvasOverrideSorting (false kept), CanvasSortOrder (no picker sortingOrder writes), NestedSizeDeltaW/H, PollSeconds + live cfg reload. Locked: NestedPos (500,-25), ScrollRect graphic alpha 0, scroll ease 0.07, Rewired hold-repeat on.
- Drop moves `TL_PickerDrop` (fade unchanged). Town preload builds the WM dummy on its own tick after Ready.
- Gray-area item left held: questions only, no ruling.
- Markers: `picker1151_1=1 perfLocked=1 knobsPruned=1 dropWrap=1 dummyPreload=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.151.1.zip`. Expect: playtest-1151.1-expect.md.

## 1.0.151 (perf locked, knobs pruned, drop fix, Town dummy preload)

- 1.0.150 perf flags locked on; OFF paths and binds deleted.
- Removed Debug (8), `[Probes]` (5), HideChrome, ShellAlpha, DisableMasks, ForceWorldVisible, ListExpandScale, CanvasOverrideSorting (false kept), CanvasSortOrder (no picker sortingOrder writes), NestedSizeDeltaW/H, PollSeconds + live cfg reload. Locked: NestedPos (500,-25), ScrollRect graphic alpha 0, scroll ease 0.07, Rewired hold-repeat on.
- Drop moves new `TL_PickerDrop` wrapper (fade unchanged). Town preload builds the WM dummy on its own tick after Ready.
- Markers: `picker1151=1 perfLocked=1 knobsPruned=1 dropWrap=1 dummyPreload=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.151.zip`. Expect: playtest-1151-expect.md.

## 1.0.150 (picker open/close perf flags)

- Open: scoped layout rebuild, bounds cache across close, skip duplicate chrome paint, Town bounds fill after Ready wake.
- Close: reuse BehindSolo open refs, skip vanilla UpdateState, stash shop entry from SELECT, one dim restore write, reuse settle scan caches.
- Each change is a TraitPickerShell bool, default true. False restores the full 1.0.149 path for that change.
- Markers: `picker1150=1 openClosePerf=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.150.zip`. Expect: playtest-1150-expect.md.

## 1.0.149 (picker rest, cheaper reopen, canvas hide)

- Fixed rest `(0,0)` for open/close. Nested baseline kept until host destroy.
- Cached open skips forced reload and full Apply. Close hides the child canvas and leaves the host awake.
- Markers: `picker1149=1 hostRest=1 canvasHide=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.149.zip`. Expect: playtest-1149-expect.md.

## 1.0.148 (child canvas, preload stays hidden)

- Picker Canvas / GraphicRaycaster / CanvasScaler moved to child `TL_PickerCanvas`. Host root stays inactive through Town preload Ready.
- Markers: `picker1148=1 childCanvas=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.148.zip`. Expect: playtest-1148-expect.md.

## 1.0.147 (TL-519 SELECT, F-8 log trim, TL-189 preload)

- **TL-519:** owned custom Buy `UpdateState` prefix keeps SELECT active after purchase.
- **F-8:** delete `[CANCELPROBE]`; trim `[SHOPSESSION]` intermediate `LogInfo`.
- **TL-189:** Town preload, frame-spread, keep-host; rush-join or sync fallback.
- Markers: `picker1147=1 tl519=1 f8=1 tl189=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.147.zip`. Expect: playtest-1147-expect.md.

## 1.0.146.2 (close beat, no EventSystem write)

- Close restore drops both EventSystem writes. `RestoreShopEventSystemSelection` clears the stash only. `ForcePreferBuySelectLive` deleted.
- Winner of the 1.0.146 split. Live `TraitLocker/` replaced from `split-146-2` (2026-12-19). DumDum: fix good; Esc/B approved.
- Markers: `picker1146_2=1 closeNoEsWrite=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.146.2.zip`. Expect: playtest-1146.2-expect.md.

## 1.0.145.1 (FindTraitsRegion compile hotfix)

- Restore `FindTraitsRegion` / `IsTraitsNamedTransform` (CS0103). Same purpose as 1.0.145.
- Markers: `picker1145_1=1 findTraitsRegion=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.145.1.zip`. Expect: playtest-1145.1-expect.md (previous after 1.0.146.2).

## 1.0.145 (OverlaySession edge fixes)

- **TL-516** F-0 compile; **TL-517** F-1–F-3; **TL-518** F-4–F-7.
- Local build.log after ship: CS0103 `FindTraitsRegion` (fixed in 1.0.145.1).
- Markers: `picker1145=1 tl516=1 tl517=1 tl518=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.145.zip`. Expect: playtest-1145-expect.md (previous after 1.0.145.1).

## 1.0.144 (OverlaySession + prune)

- **TL-515:** `SoulShopOverlaySession` (folds TL-511 dual-highlight).
- **TL-514:** unused-probe delete (CANCELPROBE kept); **TL-513** dead-code prune.
- Post-ship Carbon review → 1.0.145 fixes F-0–F-7.
- Markers: `picker1144=1 tl515=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.144.zip`. Expect: playtest-1144-expect.md (previous after 1.0.145).

## 1.0.143 (Cancel event-handler Prefix)

- **TL-512:** Prefix-block closed `OnCancelInputHandler` / `OnCancelButtonJustPressed`; `[CANCELPROBE]` default ON; keep TL-509 GetButton belt.
- Markers: `picker1143=1 tl512=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.143.zip`. Expect: playtest-1143-expect.md (previous after 1.0.144).

## 1.0.142 (Window_Cancel GetButton suppress — Esc still broke shop)

- **TL-509:** Rewired `GetButton*` Prefix for `Window_Cancel` — **installed** (`patched=3`) but **0 suppress hits**; Cancel still reached OnClose via event handlers (Log16).
- Markers: `picker1142=1 tl509=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.142.zip`. Expect: playtest-1142-expect.md (previous at root after 1.0.143).

## 1.0.141 (DIAG Esc receiver + canvas probe)

- **TL-510:** `[ESCRECV]` Esc-window dumps — proved Esc = Rewired `Window_Cancel` → Omni Cancel → WC disable before OnClose.
- Markers: `picker1141=1 tl510=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.141.zip`. Expect archived after 1.0.142.

## 1.0.140 (SoulShop Cancel block — Esc keys still at risk)

- **TL-508:** Prefix-block Cancel/Esc on concrete `SoulShopOmniUIWindowController` — **install n=0** (guessed names miss); Esc still `omniDis=1` → heal WindowController; PICK healthy.
- Markers: `picker1140=1 tl508=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.140.zip`. Expect: playtest-1140-expect.md (previous at root after 1.0.141).

## 1.0.139 (Esc AW after Disarm + shopInput probes)

- **TL-506:** Esc AW defer only after Disarm (order fixed).
- **TL-507:** shopInputProbe extras; GetInputIsEnabled still -1 (method missing on WM).
- Playtest: Esc still dead — OmniUI Cancel not patched (`omniDis=1` / `heal=1`); see TL-508.
- Markers: `picker1139=1 tl506=1 tl507=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.139.zip`. Expect: playtest-1139-expect.md (previous at root after 1.0.140).

## 1.0.138 (force shop restore + warn-clean)

- **TL-504:** unconditional shop restore every close; Esc AW defer until Escape up — **playtest FAIL:** defer ran mid closeAnim while `armed=1` (see TL-506).
- **TL-505:** delete dead code for CS0219/CS0168 warnings (no pragmas).
- Markers: `picker1138=1 tl504=1 tl505=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.138.zip`. Expect: playtest-1138-expect.md (previous at root after 1.0.139).

## 1.0.137 (Esc swallow + ease knob + log cleanup)

- **TL-500:** Esc Cancel swallow through close/disarm +1 frame (WM methods) — playtest: Esc still left shop keys dead; superseded by TL-504.
- **TL-501:** `ScrollEaseDuration` default 0.15 clamp 0.05–0.5.
- **TL-502:** log cleanup (delete from source).
- **TL-503:** delete `[PICKNUDGE]` / `PickerNudgeProbe`.
- Markers: `picker1137=1 tl500=1 tl501=1 tl502=1 tl503=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.137.zip`. Expect: playtest-1137-expect.md (previous at root after 1.0.138).

## 1.0.136 (pick-nudge fix + SplitRow + F9-only)

- **TL-497:** disable `ScrollBarInput_RL` on picker host open / restore close.
- **TL-498:** `ResolveEntryRowRect` → `TL_SplitRow_N`.
- **TL-499:** F9 only; delete other F-keys + hotkey-only probe classes; keep `[PICKNUDGE]` (deleted in 1.0.137).
- Markers: `picker1136=1 tl497=1 tl498=1 tl499=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.136.zip`. Expect: playtest-1136-expect.md (previous at root after 1.0.137).

## 1.0.135 (pick-nudge probe)

- **TL-493:** remove tall-entry `hiNorm < loNorm` midpoint + redundant Clamp01 on next.
- **TL-494/495:** `[PICKNUDGE]` ~30-frame dump + writer probes + open component dump.
- **TL-496:** A/B hotkeys (retired in 1.0.136 after culprit confirmed).
- Markers: `picker1135=1 tl493=1 tl494=1 tl495=1 tl496=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.135.zip`. Expect: playtest-1135-expect.md (previous at root after 1.0.136).

## 1.0.134 (padless edge-flush pick scroll)

- Pick-index scroll has no padding: down = entry bottom on viewport bottom, up = entry top on viewport top, fully in view = no scroll. Band comparison fixed (tall midpoint no longer fires for normal entries). `HardcodedHalfNeighborPad` removed.
- Markers: `picker1134=1 padNone=1 edgeFlushScroll=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.134.zip`. Expect: archive/playtests/playtest-1134-expect.md (archived)

## 1.0.133 (TL-492 F7 stock ScrollRect + red line)

- F7 uses the stock PlayerCard ScrollRect (100 rows as direct `ScrollRectContainer` children, guides on the real viewport) plus a live red line at `verticalNormalizedPosition` of the viewport height. Confirmed: normalized position lines up viewport with content.
- Markers: `picker1133=1 pcStockScrollRect=1 pcRedLine=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.133.zip`. Expect: archive/playtests/playtest-1133-expect.md (archived)

## 1.0.132 (TL-492 overlay host fix)

- F7 panel was blank except red text: overlay was parented under collapsed `ScrollRectContainer`. Now parented to `RightPage` (ignoreLayout, last sibling), label inside overlay; arm log adds `hostRect/containerRect/overlayRect`.
- Markers: `picker1132=1 pcOverlayHostRightPage=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.132.zip`. Expect: archive/playtests/playtest-1132-expect.md

## 1.0.131.1 (compile fix)

- CS1003 in `PlayerCardScrollPosProbe.cs` (missing quote in arm log `reason={reason ?? "?"}`). No behavior change.
- Markers: add `picker1131_1=1`. Zip: `archive/zips/RL2_TraitLocker_v1.0.131.1.zip`. Expect: playtest-1131.1-expect.md

## 1.0.131 (TL-491/492 equals-norm allow + PlayerCard scroll test)

- **TL-491:** `Prefix_BlockPickerScrollbarValue` equals-norm allow (`|value−SR.norm|≤0.0005` via bar→SR map); delete TL-481 TickWheelScrollbarThumbSync.
- **TL-492:** F7 PlayerCard scroll-position test (100 entries 1–100; green guides at 0/0.5/1; live red norm). Stock card until toggled; F11 restores.
- Keep TL-486 probes + TL-484 band + TL-479/480 + TL-472 slim + TL-471 + TL-477/469 + TL-463…. Dim animation **PAUSED**. Never F12.
- Markers: `picker1131=1 tl491=1 tl492=1 …` (`tl481retired=1`)
- Zip: `archive/zips/RL2_TraitLocker_v1.0.131.zip` (flat; superseded by 1.0.131.1)
- Expect: [playtest-1131.1-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1131.1-expect.md)
- Note: [internal/ship-1131-tl491-492.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/ship-1131-tl491-492.md)

## 1.0.130 (TL-484/486 min/max band + wheel probes)

- **TL-484:** `ScrollOnPickIndexChange` per-entry `[minNorm, maxNorm]` band; both half-neighbor pads; tall → midpoint; removes zero-pad early-out.
- **TL-486:** Opus wheel/thumb probes (open once + OnScroll×4 + LogSrNormBlock value/norm/frame via bar→SR map + wheel budget). No equals-norm allow.
- Keep TL-481 Tick sync + TL-479/480 + TL-472 slim + TL-471 + TL-477/469 + TL-463…. Dim animation **PAUSED**. Never F12.
- Markers: `picker1130=1 tl484=1 tl486=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.130.zip` (flat)
- Expect: [archive/playtests/playtest-1130-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1130-expect.md)
- Note: [internal/ship-1130-tl484-486.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/ship-1130-tl484-486.md)

## 1.0.129 (TL-479/480/481 direction pad + exit chrome + wheel thumb)

- **TL-479:** absFlush half-neighbor pad only toward scroll direction (down → padBelow; up → padAbove).
- **TL-480:** Clear PICK visual chrome on mouse exit while picker active (no pickIndex/ES/Confirm change).
- **TL-481:** Sync scrollbar thumb after wheel (`bar.value = verticalNormalizedPosition` under allow; BEGIN/END revert).
- Keep TL-472 slim + TL-471 pad amount + TL-477/469 + TL-463…. Dim animation **PAUSED**. Never F12.
- Markers: `picker1129=1 tl479=1 tl480=1 tl481=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.129.zip` (flat)
- Expect: [archive/playtests/playtest-1129-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1129-expect.md)
- Note: [internal/ship-1129-tl479-480-481.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/ship-1129-tl479-480-481.md)

## 1.0.128.2 (TL-477 CS error/warn clean)

- **TL-477:** Fix `PickerInputNav` open-bounds `h` clash (hover vs height → `hover`/`entryH`); remove unused `UiModExperiments` fields (`_barThumbDiagDone`, `_barThumbCmpLogsLeft`, `_overlayTeardownLogsLeft`, `_animSampleLogsLeft`). No `#pragma`.
- Keep TL-472 slim + TL-471 + TL-469 + TL-463…. Dim **PAUSED**. Never F12.
- Markers: `picker1128_2=1 tl477=1 csWarnClean128_2=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.128.2.zip` (flat)
- Expect: [archive/playtests/playtest-1128.2-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1128.2-expect.md)
- Fail log: [internal/build-128.2.log](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/build-128.2.log)

## 1.0.128.1 (TL-472 slim mouse Submit ≠ Confirm)

- **TL-472 slim:** Mouse-driven Submit does not count as Confirm; only kbd/controller Confirm → `TryActivateFocusedPick`; mouse via OnPointerClick. Drop post-Confirm mouse skip + mouseConfirmSkip helper/budget.
- Keep TL-471 half-neighbor pad + TL-469 warn clean + TL-463…. Dim **PAUSED**. Never F12.
- Markers: `picker1128_1=1 tl472=1 tl471=1 tl469=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.128.1.zip` (flat)
- Expect: [archive/playtests/playtest-1128.1-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1128.1-expect.md)
- Note: [tl472-slim-128.1.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/tl472-slim-128.1.md)

## 1.0.128 (TL-472/471/469 click confirm + half-next flush + CS warn clean)

- **TL-472:** Mouse click after PICK select must not confirm via Submit/Confirm; only deliberate PICK OnPointerClick; off-button no-op.
- **TL-471:** Just-in-view pad = 0.5 × neighbor height (full selected + half next); open-cached heights/prefix tops.
- **TL-469:** Clean all CS warnings from 1.0.127 build.log in sources; no `#pragma`.
- Keep TL-463/465/466/464/461 + TL-457…. Dim **PAUSED**. Never F12.
- Markers: `picker1128=1 tl472=1 tl471=1 tl469=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.128.zip` (flat)
- Expect: [archive/playtests/playtest-1128-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1128-expect.md)

## 1.0.127 (TL-463/465/466/464/459/461 hold-hitch + hardcodes)

- **TL-463:** ForceUpdateCanvases open-only + open bounds cache; removed from pick-index steps.
- **TL-465:** Cache tween reflection + Tween handle Stop; skip double Stop; Stop leaves bar.
- **TL-466:** Paint prev+next; ClearPickSelectedBg open-only; drop per-step GIC.
- **TL-464:** Delete unused logging (scrollOnPick per-step + pickTextLive success).
- **TL-459/461:** JustInViewPadKnob 0.8 + PickText Soul Buy dark hardcoded.
- Keep TL-457/447/448/449 + TL-450/451 + TL-442…. Dim **PAUSED**. Never F12.
- Markers: `picker1127=1 tl463=1 tl465=1 tl466=1 tl464=1 tl459=1 tl461=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.127.zip` (flat)
- Expect: [archive/playtests/playtest-1127-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1127-expect.md)

## 1.0.126.1 (TL-457 review fixes + Rewired hold-repeat + PICK cache)

- **TL-447/448:** Rewired `Window_Vertical` hold-repeat (cfg `EnableRewiredHoldRepeat` default true).
- **TL-449:** Enabled PICK list cached per open.
- **TL-457:** open-frame Confirm skip; `Window_Confirm` + cached Rewired; selectCurrent fallback; bar redirect → pickIndex; no-op cancel; arrive-gated Tick; tween ID `TL_PickerScroll`; reopen during close; staleHoldRelease; controller cache.
- Keep TL-450/451 + TL-442…. Dim **PAUSED**. Never F12.
- Markers: `picker1126_1=1 tl457=1 tl447=1 tl448=1 tl449=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.126.1.zip` (flat)
- Expect: [playtest-1126.1-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1126.1-expect.md)

## 1.0.126 (TL-450/451 nav rewrite + product Probe renames)

- **TL-450:** Two scroll methods only — `ScrollOnOpen` (open-center) + `ScrollOnPickIndexChange` (absFlush; Stop leave-live → live→to). Tick clears flags only — **never Stop-on-complete**.
- **TL-451:** Rename product Probe → `PickerInputNav`, `SoulShopConfirmSteal`, `SoulShopUiDim`, `SoulShopMute`. True probes keep Probe.
- Retired logs **deleted** (not gated): Trait display-name, SHOPFRAME dumps, PLAYERCARD DIAG, `Plugin.Update.early`, duplicate nameOnly success; QuietAccess Choose L/R + close-name crawl.
- Keep TL-442/439/444…433/434…. Dim visual **PAUSED**. Never F12. No open-generic. TL-447/448/449 still queued.
- Markers: `picker1126=1 tl450=1 tl451=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.126.zip` (flat)
- Expect: [playtest-1126-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1126-expect.md)
- Plan: [picker-nav-overhaul-plan.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/picker-nav-overhaul-plan.md)

## 1.0.125 (TL-442/439/444 stopLeaveLive + holdSettle + SHOPSCROLL)

- **TL-442:** Stop leaves live bar (no absFlush write); new tween live→absFlush. Native AutoScroll stop-write = probe contrast only.
- **TL-439:** Hold OnDeselect through post-close Choose/Entry UpdateState settle; then clear + PreferBuy.
- **TL-444:** `[SHOPSCROLL]` concrete AutoScroll create/stop probe cfg ON + budget 40; `retarget=0`.
- Keep TL-433/434…423…409/410. Dim visual **PAUSED**. Never F12. No open-generic.
- Markers: `picker1125=1 tl442=1 tl439=1 tl444=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.125.zip` (flat)
- Expect: [archive/playtests/playtest-1125-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1125-expect.md)
- Dig: [internal/soulshop-scroll-tween-dig.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/soulshop-scroll-tween-dig.md)

## 1.0.124 (TL-433/434 absolute flush + retarget probe)

- **TL-433:** Absolute just-in-view flush `to` by pickIndex (content layout + confirmed pad); not mid-tween wasNorm+relative offset. Product apply = cancel-restart.
- **TL-434:** `EnableScrollRetargetProbe` default OFF; when ON logs `retargetProbe=1 mode=retarget|stopNew`.
- Keep TL-423…426 / TL-417/419…. Dim visual **PAUSED**. Hold not product. No QuietAccess/log-trim pack.
- Markers: `picker1124=1 tl433=1 tl434=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.124.zip` (flat)
- Expect: [playtest-1124-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1124-expect.md)
- Dig: [playtest-1123b-log-review.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1123b-log-review.md)

## 1.0.123 (TL-423/424/425/426 scroll owner + hold-rep + chrome name-only + QuietAccess)

- **TL-423:** `ScrollOwnerByPickIndex(pickIndex)` single calc+tween owner; open-center excluded; hover ease OK.
- **TL-424:** `EnableHoldRepeatProbe` default OFF; `[HOLDREP]` Window_Vertical ButtonRepeating Δt/entryIdx + Input Behavior dump (dig).
- **TL-425:** choose-focus → name-only; immediate Confirm name; full ApplyChrome purchase/open (+ nav-watch).
- **TL-426:** `QuietAccess` + SelectedEntryIndex/title-field caches — silence HarmonyX AccessTools miss spam.
- Keep TL-417/419/418/416/415/409/410…. Dim visual **PAUSED**.
- Markers: `picker1123=1 tl423=1 tl424=1 tl425=1 tl426=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.123.zip` (flat)
- Expect: [archive/playtests/playtest-1123-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/archive/playtests/playtest-1123-expect.md)
- Dig: `/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/internal/soulshop-held-arrow-key-repeat.md`

## 1.0.122 (TL-417/419/418/416/415 PreferBuy + EaseDelegate + scroll dur + bottom spacer)

- **TL-417:** PreferBuy typed `SoulShopOmniUIBuyButton` + SELECT `ForceStashEventSystemSelection` — ES restore Buy (keys after close).
- **TL-419:** Bind real `EaseDelegate` (not Func) in `Rl2TweenUtil` + scroll path; miss=`EaseDelegate` when that fails.
- **TL-418:** Live `ScrollEaseDuration` default 0.1.
- **TL-416:** Bottom CategoryClean spacer h=20 (`TL_Gap_Bottom_Cat20`).
- **TL-415:** Remove SoulShopBlurProbe CS0649/CS0414 dead fields.
- Keep TL-409/410…. Dim visual **PAUSED**.
- Markers: `picker1122=1 tl417=1 tl419=1 tl418=1 tl416=1 tl415=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.122.zip` (flat)
- Expect: [playtest-1122-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1122-expect.md)
- Inventory: [fallbacks-inventory.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/fallbacks-inventory.md)

## 1.0.121.2 (CS0039 OmniUIButton GetComponent compile hotfix)

- **Fix:** `Prefix_StashSelectOnPointerDown` — `Selectable` cannot cast `as OmniUIButton` (CS0039; OmniUIButton : MonoBehaviour). Use `GetComponent<OmniUIButton>()`.
- Keep TL-409/410 TweenManager dim + fade/drop; keep TL-398…406 / 390…. Dim visual **PAUSED**.
- Markers: `picker1121_2=1 tl409=1 tl410=1` (+ prior 121/121.1 markers)
- Zip: `archive/zips/RL2_TraitLocker_v1.0.121.2.zip` (flat)
- Expect: [playtest-1121.2-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1121.2-expect.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.121.1 (TL-409/410 dim + picker fade/drop on TweenManager)

- **TL-409:** Soul Shop tint-dim via `TweenManager.TweenTo_UnscaledTime` on `DimTweenDriver.Progress` (Quad.EaseInOut); live `DimTweenDuration`; Tick Color.Lerp write retired (gate-only). Instant if dur≤0 or TM miss (**FB-078**).
- **TL-410:** Picker open/close fade+drop via TweenManager on `CanvasGroup.alpha` + `RectTransform.anchoredPosition.x/y`; sync dim dur; reverse close still FinishClose after complete; Tick lerp write retired. Instant if dur≤0 or TM miss (**FB-079**).
- Keep TL-398…406 / TL-404 scroll / TL-390…. Dim visual retest **PAUSED**.
- Markers: `picker1121_1=1 tl409=1 tl410=1` (+ prior 121 markers)
- Zip: `archive/zips/RL2_TraitLocker_v1.0.121.1.zip` (flat)
- Expect: [playtest-1121.1-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1121.1-expect.md)
- Inventory: [fallbacks-inventory.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/fallbacks-inventory.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.121 (TL-398/400/401/402/404/405/406 pad + retire + center + fade + TweenManager + Confirm)

- **TL-398:** padNorm = knob × (entryH/contentH); live `JustInViewPadKnob` default 0.05.
- **TL-400:** Retire ranked open/close probes (stickyEsc, rewrite detect, OmniInput install-when-off, F5/F7/F8 Tick, LogInputState, WindowBlur+double RestoreDim). Keep ArmSteal/mute/WMDUMMY/BehindSolo/dim/picker nav/Esc swallow.
- **TL-401:** Open centers selected entry (bar equation; after layout).
- **TL-402:** Picker fade α0→1 + drop offset; reverse close; dur = DimTweenDuration 0.5.
- **TL-404:** TweenManager Quad.EaseInOut ~0.1s on bar.value; SmoothStep TickScrollEase retired (FB-076 instant fallback if TM miss).
- **TL-405:** Mouse SELECT stash before click deselect.
- **TL-406:** Game Confirm → focused PICK (Rewired/Submit; not hardcoded keys).
- Markers: `picker1121=1 tl398=1 tl400=1 tl401=1 tl402=1 tl404=1 tl405=1 tl406=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.121.zip` (flat)
- Expect: [playtest-1121-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1121-expect.md)
- Inventory: [fallbacks-inventory.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/fallbacks-inventory.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.120 (TL-390/391/392/393/395 Buy ES + no flash + bar-only)

- **TL-390:** Stash Buy/SELECT before mute/WMDUMMY; restore Buy on Disarm (fixes Entry-only stash → keys dead).
- **TL-391:** Keep Selected via OnDeselect hold; **visualPin retired** (FB-013) — no SELECT flash.
- **TL-392:** just-in-view pad = 5% of (content−viewport); keep scrollEase.
- **TL-393/395:** Bar-only (`verticalScrollbar.value`); retire FB-001…005; open sync via bar.
- Markers: `picker1120=1 tl390=1 tl391=1 tl392=1 tl393=1 tl395=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.120.zip` (flat)
- Expect: [playtest-1120-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1120-expect.md)
- Inventory: [fallbacks-inventory.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/fallbacks-inventory.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.119 (TL-385/384/386/382 ES restore + ease + Selected BG retired)

- **TL-385/384:** ES stash+restore + visual pin — keys restore targeted Entry (→ **TL-390**); flash (→ **TL-391**).
- **TL-386:** eased full-entry-row — ease PASS; pad FAIL (→ **TL-392**); open thumb desync (→ **TL-393**).
- **TL-382:** picker Selected BG retired PASS.
- Markers: `picker1119=1 tl385=1 tl384=1 tl386=1 tl382=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.119.zip` (flat)
- Review: [playtest-1119-log-review.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1119-log-review.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.118 (TL-379/373/372/377/376 Esc swallow + Prefix mute + bar-first + Selected BG)

- **TL-379:** Esc OnClose swallow PASS; stickyEsc before Disarm fixed.
- **TL-373/372:** Disarm+mute restore PASS (log); shop **highlight still dropped** + **Esc keys dead** — ES stolen to picker, never restored → **TL-385/384**.
- **TL-377:** bar-first thumb PASS; scroll still instant + PICK-only → **TL-386**.
- **TL-376:** picker Selected BG shipped then **rejected** → **TL-382**.
- Markers: `picker1118=1 tl379=1 tl373=1 tl372=1 tl377=1 tl376=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.118.zip` (flat)
- Review: [playtest-1118-log-review.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1118-log-review.md)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.117 (TL-373/372/371/370 restore + sel visual + SR key + hlDump)

- **TL-373:** Shared `DisarmStealAndRestoreShop` Esc+PICK — mute restore ran; Esc still leaked OnClose/stickyEsc → **TL-379**.
- **TL-372:** Soft-park keep idx PASS; Selected BG still dropped (windowBeh + Selectable/Omni mute) → harden Prefix-only in **TL-372** (118).
- **TL-371:** SR/bar key block; just-in-view via SR norm only — thumb stale → **TL-377**.
- **TL-370:** hlDump requireActiveSelf PASS (Existential Appeasement) → product **TL-376**.
- Markers: `picker1117=1 tl373=1 tl372=1 tl371=1 tl370=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.117.zip` (flat)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.116 (TL-364/362/363/367 mute harden + ApplyPickSelection + hlDump)

- **TL-364:** Closed-instance SoulShop vert/SelectedEntryIndex mute (never open-generic).
- **TL-362/363:** ApplyPickSelection (keys+hover→index; just-in-view scroll).
- **TL-367:** hlDump prefer Selected BG (`pickedVia=`) — playtest FAIL false positive MinimumResolveBlock → **TL-370**.
- **Playtest:** mute PASS; just-in-view OK but SR/bar still key-scrolls → **TL-371**; keep sel visual → **TL-372**; Esc keys dead vs PICK OK → **TL-373**.
- Markers: `picker1116=1 tl364=1 tl362=1 tl363=1 tl367=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.116.zip` (wrapped layout; 117 reverts to flat)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.115 (TL-357/359/354/355 unbreak keys + co-scroll + BehindSolo)

- **TL-357:** Remove open-generic `SetSelectedEntryIndex` Harmony — restores shop keys always.
- **TL-359:** Concrete SoulShop/WM mute only (no BaseOmniUI generics in omniVert).
- **TL-354:** selVerify + srNormPin (keep OnMove + mouse).
- **TL-355:** PICK close keep BehindSolo while shop open + entry restore.
- **Playtest:** BehindSolo PASS; 1-step nav PASS; mute FAIL (`omniVert patched=0`); scroll overshoot FAIL; dual highlight FAIL → **TL-364/362/363/367**.
- Markers: `picker1115=1 tl357=1 tl359=1 tl354=1 tl355=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.115.zip`
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.114 (TL-350/351/349 Harmony mute + bar OnMove + highlight probe)

- **TL-350 PRIMARY:** Harmony-prefix WM vertical + Esc/Cancel + OmniUI vertical nav while steal armed (methods never run). window.enabled → backup. Hard entryIdx park/freeze.
- **TL-351:** Picker Scrollbar OnMove block key/controller keep mouse; one-time harden.
- **TL-349:** Selected-entry highlight probe cfg OFF (Shift+F4).
- **Playtest FAIL:** open-generic `SetSelectedEntryIndex` Harmony killed shop keys always → **TL-357**; bar OnMove never fired / co-scroll → **TL-354**; PICK close BehindSolo off → **TL-355**.
- Markers: `picker1114=1 tl350=1 tl351=1 tl349=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.114.zip`
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.113 (TL-346/344/345 window mute + entries-only keys + quiet)

- **TL-346 PRIMARY:** SoulShopOmniUI_Window OmniUI Behaviour(s) `enabled=false` while picker open (not SetActive); restore on close; close-swallow; soft entryIdx park.
- **TL-344:** Picker keys entries-only — Scrollbar/ScrollRect nav+input co-receive killed.
- **TL-345:** Probe defaults OFF + `ProbesQuiet113Applied` + no auto open/F9 navDump.
- **Keep:** TL-338 Tick-only; TL-339/340/291/331–335/328/330/324/325/318/314/309; F12 retired; no Soul Shop force-select. Dim visual **PAUSED**.
- Markers: `picker1113=1 tl346=1 tl344=1 tl345=1 tl338=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.113.zip`
- Playtest: window.enabled mute no noticed change → **TL-350**; picker scrollbar still moves on keys → **TL-351**; probe selected-row highlight → **TL-349**
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.112 (TL-338/339/340/291 Tick-only nav + shop scroll lock + quiet + PICK face)

- **TL-338:** Tick-only picker nav — PICK `nav=None`; kill Explicit+Tick dual path (arrow double-skip).
- **TL-339:** Harden shop scroll under steal — block WM up/down/vertical; freeze `SelectedEntryIndex`; lock shop ScrollRect (axes + pin pos).
- **TL-340:** Probe defaults **OFF** + live-log hard cap; one-shot quiet for stale 111 cfg; retest TL-332 dim visual.
- **TL-291:** Non-disabled PICK — `tmp.color=dark`, `faceColor=white`.
- **Keep:** TL-331–335/328/330/324/325/318/314/309; F9/F10; F12 retired; no Soul Shop force-select
- Markers: `picker1112=1 tl338=1 tl339=1 tl340=1 tl291=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.112.zip`
- Playtest: shop mute still looked like post-hoc entryIdx reset; arrows hit entries AND scrollbar → TL-346/344; probes still heavy → TL-345; dim visual PAUSED
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.111 (TL-331–335 blur F-keys retired + dim tween + input probes)

- **TL-331:** Retire blur investigation F1/F2/F4/F7. Product look = tint dim only. Keep BehindSolo drive + steal/mute/dim.
- **TL-332:** Soul Shop tint dim **0.5s tween**. Config `DimTweenDuration` (read every apply/restore).
- **TL-328:** Steal/open → shop Scrollbar `nav=None` (+ int=0); restore on close.
- **TL-330:** Ensure Unity Button on each PICK (fix 1.0.110 `btns=0` / `pickChain n=0`).
- **TL-324/325 follow-through:** Explicit chain + selectCurrent; Tick up/down cycles PICK.
- **TL-333/334/335:** OmniUI input probes — cfg default **true** (1111 playtest: flooded log → TL-340).
- **Keep:** TL-318 steal (F3); TL-314 mute auto; TL-309 dim (F6); TL-323 Shift+F3; TL-285/286/287; TL-265/274/275/272/279/251/247/244/252/254/240; own-canvas; F9/F10; F12 retired; `tl310product=0`
- Markers: `picker1111=1 tl331=1 tl332=1 tl328=1 tl330=1 tl333=1 tl334=1 tl335=1 tl324=1 tl325=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.111.zip`
- Playtest: arrow skip (Explicit+Tick) → TL-338; shop still scrolls → TL-339; probe spam → TL-340; dim visual unverified
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281 / TL-291

## 1.0.110 (TL-322–325 mat dump + picker input)

- **TL-322:** Dump RealTimeBlur mat uniforms source vs clone after F2 (`[SHOPBLUR] matUniforms`). Prefs: F2 vanishes shop contents.
- **TL-323:** Probe shop vs picker Selectable/EventSystem/nav (`[PICKINPUT] navDump`). Auto F9 + open; **Shift+F3**.
- **TL-324:** Picker Scrollbar `nav=None` + Explicit PICK chain + ISelectHandler.
- **TL-325:** On open, select entry for currently selected trait.
- **Keep:** TL-318 steal (F3); TL-319 F2 apply; TL-314 mute auto; TL-309 dim (F6); TL-302 F1/F4; TL-285/286/287; TL-265/274/275/272/279/251/247/244/252/254/240; own-canvas; F7/F9/F10; F12 retired; `tl310product=0`
- Markers: `picker1110=1 tl322=1 tl323=1 tl324=1 tl325=1 tl318=1 tl319=1 tl314=1 tl309=1 …`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.110.zip`
- Playtest: shop bar still navigable → TL-328; `pickChain n=0` / `btns=0` / selectCurrent miss → TL-330; blur abandon → TL-331
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.109 (TL-318 confirm steal + TL-319 WC Graphics RealTimeBlur)

- **TL-318:** OmniUI confirm/selection steal while picker open — Harmony prefix Soul Shop `OnSelect` / `OnConfirmButtonPressed` + WM `OnSelectButtonDown` → no-op; park `SelectedEntryIndex`; never global `SetInputIsEnabled(false)`. Auto on open; **F3** A/B. Keep TL-314 mute auto + Esc + WMDUMMY (`inputPark=0`). Markers `tl318=1` `[SHOPSTEAL]`.
- **TL-319:** Apply `SkillTreePopUp_Blur` / `RL2/RealTimeBlur` onto Soul Shop **WindowCanvas Graphics** (stash/restore mats) — not BehindSolo-only / not TL-310 plate. **F2** A/B. Markers `tl319=1` `[SHOPBLUR] wcGfxBlurApply`.
- **Keep TL-309** product dim (mul≈0.45); **F6** A/B. Markers `tl309=1`.
- Markers: `picker1109=1 tl318=1 tl319=1 tl314=1 tl309=1 tl310=1 tl307=1 tl303=1 tl302=1 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.109.zip`
- Playtest: F2 vanishes shop contents (frame only) → TL-322 uniforms; picker keys hit scrollbar / need select-current → TL-323/324/325
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.108 (TL-314 stronger mute + TL-309 product dim)

- **TL-314:** Stronger shop mute while picker open — CanvasGroup + GraphicRaycaster + `Selectable.interactable=false` on WC entries/buttons + OmniUI entry/button Behaviour disable + EventSystem clear. Log `clear muted=1`. **No** global `SetInputIsEnabled(false)`. Keep Esc + WMDUMMY AW steal (`inputPark=0`). Auto on open; **F3** A/B. Markers `tl314=1` `[SHOPMUTE]`.
- **TL-309:** Productize TL-303 tint dim — auto Graphic/TMP RGB×0.45 on picker open; restore on close. **Keep F6** A/B. Markers `tl309=1` `[UIDIM] product=1`.
- **Hold TL-310** RealTimeBlur shop plate (abandon for shop look). F2 probe kept; `tl310product=0`.
- Markers: `picker1108=1 tl314=1 tl309=1 tl310=1 tl307=1 tl303=1 tl302=1 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.108.zip`
- Playtest: TL-314 log PASS / visual FAIL (shop still clickable) → TL-318 confirm steal; TL-309 log PASS; next = OmniUI OnSelect/OnConfirm prefix + WC Graphics RealTimeBlur mats
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.107 (TL-310 RealTimeBlur + TL-307 CanvasGroup mute)

- **TL-310:** Clone `SkillTreePopUp_Blur_Material` / `RL2/RealTimeBlur` onto Soul Shop **WindowCanvas** (BehindSolo sibling). Full-bleed `TL_ShopPanelBlur` Image. **F2** A/B; dump mat/shader. Markers `tl310=1`.
- **TL-307:** Mute WindowCanvas via CanvasGroup `interactable`/`blocksRaycasts` while picker open. **No** global `SetInputIsEnabled(false)`. Auto on open; **F3** A/B. Markers `tl307=1`.
- **Keep TL-303 F6 dim** (approved hold).
- **Keep:** TL-302 F1 dump + F4 Volumes; TL-285/286/287; TL-265/274/275/272/279/251/247/244/252/254/240; own-canvas; F7/F9/F10
- Markers: `picker1107=1 tl310=1 tl307=1 tl303=1 tl302=1 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.107.zip`
- Playtest: TL-310 log PASS / visual FAIL (portraits not shop) → abandon for shop look; TL-307 FAIL (shop still clickable) → TL-314; next = TL-309 product dim + stronger mute
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281 / TL-309

## 1.0.106 (TL-302 blur ID + TL-303 UI dim)

- **TL-302:** Identify live Soul Shop blur effect — **F1** dump materials/PP/RT/BehindSolo stack; **F2** Background Image.enabled A/B; **F3** BehindSoloCanvas.activeSelf A/B; **F4** Volume/PP A/B; **F11** restore. No camera/planeDistance/cullMask rehashes. Markers `tl302=1`.
- **TL-303:** Dim Soul Shop UI by multiplying Graphic+TMP colors under WindowCanvas (mul≈0.45). **Not** overlay Image. **F6** A/B; F11/picker-close restore. Markers `tl303=1`.
- **Retire** dead blur-budget hotkey clutter (depthForce / worldSibling / planeDistance log-only).
- **Keep:** TL-285 TMP alpha; TL-286 pickRGBA; TL-287 Shift+F5; TL-265 OnOpen blur; TL-274 F5; TL-275 retire; TL-279 other-slot; TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Hold product **TL-280** (out of budget after 105b).
- Markers: `picker1106=1 tl302=1 tl303=1 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.106.zip`
- Playtest: F1 dump PASS — sole blur mat `SkillTreePopUp_Blur_Material` / `RL2/RealTimeBlur` on BehindSolo Background; F2 Image.off no visual; F6 dim approved hold; next = apply RealTimeBlur to WindowCanvas (TL-310) + CanvasGroup mute (TL-307)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.105 (TL-296 blur budget 3/3 FINAL)

- **TL-296:** Force shop into blur composite / before blur feature — **depth/blit order**. **F6** lower `UICamera.depth` under Solo (`depthForce`); **F2** WorldSpace-reparent WindowCanvas under BehindSolo + `BehindSolo.worldCam=Solo` (`worldSibling`); **F1** Solo vs UICamera `depthCompare` + URP feature timing; **F11** restore. Retire Solo+cullMask5 + shop planeDistance as blur levers. F12 unbound. Markers `tl296=1 blurBudget=3/3`. Diagnose — not productize.
- **Keep:** TL-285 TMP alpha; TL-286 pickRGBA; TL-287 Shift+F5; TL-265 OnOpen blur; TL-274 F5; TL-275 retire; TL-279 other-slot; TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Hold product **TL-280** until build 3 visual; then harden — **or** declare out-of-budget if still sharp.
- Markers: `picker1105=1 tl296=1 blurBudget=3/3 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.105.zip`
- Playtest (1105b true build): F6 no visual; F2 button-style side effect only; shop panel sharp → **OUT OF BUDGET** / needs new ticket (TL-302/303)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.104 (TL-293 blur budget 2/3)

- **TL-293:** Force shop WindowCanvas under Solo_Camera WITH cullMask align. **F6** stash cam+Solo mask → `worldCamera=Solo_Camera` + `cullingMask|=1<<5` (shop layer stays 5); log `align=cullMask5 afterCam shopLayer soloMask visible`. **F11** restore. **F2/F3/F4** shop `planeDistance` near/restore/far (under Solo). **F1** dump. **F12 never bound**. Retire BehindSolo planeDistance + bare cam-swap. Markers `tl293=1 blurBudget=2/3`. Diagnose — not productize.
- **Keep:** TL-285 TMP alpha; TL-286 pickRGBA; TL-287 Shift+F5; TL-265 OnOpen blur; TL-274 F5; TL-275 retire; TL-279 other-slot; TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker1104=1 tl293=1 blurBudget=2/3 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.104.zip`
- Playtest: F6 Solo+cullMask5 → visible+sharp (FAIL as blur); F2 planeDistance clips Solo portraits only (FAIL as blur); shop panel still GAP → build 3 = depth/blit
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.103 (TL-288/285/286/287)

- **TL-288 blur budget 1/3:** F1 camera dump; F2/F3/F4 BehindSolo `planeDistance` near/restore/far; F6 WindowCanvas→BehindSolo/Solo worldCamera (bare); F11 restore; F7 dual blur; F12 re-fire OnOpen blur; auto `tl288rewrite` frames 0/1/5. Markers `tl288=1 blurBudget=1/3`. Diagnose only.
- **TL-285:** Other-slot DisablePick only; TMP/face alpha match Unselected plate a≈0.35.
- **TL-286:** Live `PickTextColorR/G/B/A` (default Soul Buy dark); hot-reload.
- **TL-287:** Shift+F5 Soul Shop button text dump; F5 stays Blacksmith.
- Hold **TL-281** retire F2–F4 (keys repurposed to planeDistance).
- Hold product **TL-280** until a strategy wins.
- Keep: TL-265 OnOpen blur; TL-274 F5; TL-275 retire; TL-279 other-slot; TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker1103=1 tl288=1 blurBudget=1/3 tl287=1 tl286=1 tl285=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.103.zip`
- Playtest: planeDistance DEAD (BehindSolo WorldSpace); bare F6 hide not blur (cullMask miss layer5); F12 DEAD + ban; shop panel still GAP → build 2 = Solo+cullMask align
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.102 (TL-282/279)

- **TL-282:** Dump `sortingLayerName` (+ renderMode/order) for BehindSolo, Soul Shop Omni (`WindowCanvas`), and Picker host. Stash BehindSolo layer name. Keep F2/F3/F4 sort; each press also applies stashed BehindSolo `sortingLayerName` to **Picker UI** Canvas (log before/after). Hold TL-281 retire.
- **TL-279:** Productize DisablePick — drop bright-red; Blacksmith chrome (dark TMP + Unselected a≈0.35). Disable the **other** slot’s selected trait (10000↔10001), not the open picker’s current. **None** and **Random** stay enabled on both. Keep unique mats from TL-272.
- **TL-280:** Held — no clear shop-panel blur path this build (leave queued)
- Keep: TL-265 OnOpen blur; TL-274 F5; TL-275 retire; TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker1102=1 tl282=1 tl279=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.102.zip`
- Playtest: TL-279 other-slot PASS; TMP vs plate alpha BUG; TL-282 layer Default→Default / not blur lever
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258 / TL-280 / TL-281

## 1.0.101 (TL-275/274/272/265)

- **TL-275:** Retire F6 BehindSolo force-off, F11 SoloCam-only, TL-264 pickTmpMatProbe, TL-245 dimmer-clone path. Leave F8 preload stub.
- **TL-274:** F5 Blacksmith disabled/selected button chrome + click/confirm SFX + anim dump (`[BSMITHPROBE]`)
- **TL-272:** Uniquify current PICK fontMaterial (eager stash); **test paint = bright RED**; tmp.color/CanvasGroup fallback; log `uniqueFont` / `fontUniqueStuck`
- **TL-265:** Keep/re-fire shop OnOpen blur for picker lifetime; clear/restore on picker close. **F2** sort very low; **F3** restore; **F4** sort very high. Log before/after.
- Keep: TL-251→265; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort sandwich; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker1101=1 tl275=1 tl274=1 tl272=1 tl265=1`
- Zip: `archive/zips/RL2_TraitLocker_v1.0.101.zip`
- Playtest: TL-272 red isolation PASS; TL-265 world blur PASS / shop-panel GAP; F2/F3/F4 sort not shop-blur lever; TL-274/275 PASS
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258

## 1.0.100 (TL-268/266)

- **TL-268:** Re-enable DisablePick; before a=0.45 dim, `fontMaterial = Instantiate(shared)` on **current-trait PICK TMP only** (`tl268=1 disablePick=1 fontUnique=1`)
- **TL-266:** Causality probe — blur-ON shops closed: **F6** force-disable BehindSolo (+ Background); log blur clear + Solo_Camera state; **F11** Solo_Camera-only control (`tl266=1`)
- Keep: TL-264 mat probe; TL-251 live BehindSolo; TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur; TL-240 sort; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker1100=1 tl268=1 tl266=1`
- Zip: `RL2_TraitLocker_v1.0.100.zip`
- Playtest: TL-266 PASS (F6); TL-268 FAIL isolation (`uniqueFont` stayed 1)
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258

## 1.0.99 (TL-262/251/264)

- **TL-262:** No-op `DisablePickForCurrentSelection` (`tl262=1 disablePick=0`) — no a=0.45 dim, no current-trait disable paint
- **TL-251:** Drive live `BehindSoloCanvas` (+ `Background`) while picker open — sort under picker (TL-240); hide/restore on picker close only; same leftover object; **no** BehindSolo clone; TL-245 clone path inert
- **TL-264:** Probe-only — log PICK TMP `fontMaterial` / `materialForRendering` unique vs shared instance IDs (`paintUntouched=1`); do **not** Instantiate/assign materials
- Keep: TL-247 CanvasScaler; TL-244 forceOff=0; TL-252 wire; TL-254 dual blur probes; TL-240 sort raise/restore; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- Markers: `picker199=1 tl262=1 tl251=1 tl264=1`
- Zip: `RL2_TraitLocker_v1.0.99.zip`
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-258

## 1.0.98 (TL-254/252)

- **TL-254:** Dual-state blur ON/OFF probes (shop UIs closed): stickyEsc + F7 phase tags `blurOn`/`blurOff`; dump BehindSoloCanvas, Background Image (en/color/alpha/size), Solo_Camera (active/enabled), Volume(s), Soft Mask / Blackness, sort orders — easy to diff
- **TL-252:** Wire `WirePickerPickActions` into `TL_TraitChrome_*` (`wired=N`); `DisablePick` only real current trait (skip unwired)
- Keep: TL-247 CanvasScaler; TL-244 forceOff=0; TL-240 sort raise/restore; TL-245 dimmer clone path; TL-239 Viewport untouched; TL-233 Graphic+RectMask+alpha; TL-236 `srSizePos=0`; Nested/Content/host/stickyEsc; TL-222 noLiveSave; TL-215 reopen; TL-212 preload off; own-canvas; WMDUMMY no global input park; F7/F9/F10
- **Held — TL-251:** product fullscreen dimmer swap (confirm via TL-254 first); leave TL-245 clone as-is
- Markers: `picker198=1 tl254=1 tl252=1`
- Zip: `RL2_TraitLocker_v1.0.98.zip`
- Not TL-189 / TL-220 / TL-183 / TL-246 / TL-251

## 1.0.97 (TL-244/245/247)

- **TL-244:** Remove BehindSolo/Solo_Camera force-off (`forceOff=0`); keep TL-240 sort raise/restore
- **TL-245:** Clone BehindSolo dimmer under picker (`TL_BehindSoloDimmer`, between shop and list); hide on close (do not destroy)
- **TL-247:** Copy Soul Shop CanvasScaler onto `TL_TraitPickerHost` (sync-on-open fallback)
- Markers: `picker197=1 tl244=1 tl245=1 tl247=1`
- Zip: `RL2_TraitLocker_v1.0.97.zip`

## 1.0.96

- **TL-239:** Leave Viewport completely untouched — drop Viewport pos/size knobs and all apply/deStretch (`vpUntouched=1`)
- **TL-240:** While picker open, sort BehindSolo above Soul Shop / under picker canvas; restore original sort on close (product blur path; keep TL-235 force-off as safety)
- Markers: `picker196=1 tl239=1 tl240=1`
- Zip: `RL2_TraitLocker_v1.0.96.zip`

## 1.0.95

- **TL-233:** ScrollRect Graphic always on + RectMask2D always on; keep `ScrollRectGraphicAlpha` (default 0); drop GraphicEnabled/RectMask knobs
- **TL-235:** On picker/SoulShop close force-off BehindSoloCanvas (+ WindowCanvas/Background) and Solo_Camera; stickyEsc logs `leftoversCleared`
- **TL-236:** End srUntouched; restore Graphic/alpha/mask apply; never set ScrollRect size/pos/stretch-fill/SizeKnobs (`srSizePos=0`; keep 94.1 native layout). Viewport TL-229 + Content TL-230 still apply
- Markers: `picker195=1 tl233=1 tl235=1 tl236=1 srSizePos=0`
- Zip: `RL2_TraitLocker_v1.0.95.zip`
