# TraitLocker future improvements

This file holds potential future improvements that are not queued and not approved for a build.

## Catalog rebuild

DumDum’s idea: building that catalog may only need to happen once during the lifecycle of the game, not on each load.

Current rebuild points in live 1.0.162 source:

- Town `sceneLoaded` (`LoadPerf.OnSceneLoaded`) warms the PICK template and may start Town picker preload. It does not reset or rebuild the trait catalog by itself.
- `Plugin.Awake` calls `TraitPickerCatalog.EnsureReady("Awake")`. Because the phase contains `Awake`, that call does not `ResetCache`. It still builds if the catalog is empty.
- `TraitPickerCatalog.EnsureReady` also runs once on the first `UiMod.chunk` or `UiMod.warm`. Those phases do not contain `Awake`, so that first call resets `TraitCatalog`, then rebuilds.
- Soul Shop `CreateEntries` (`SoulShopCreateEntriesInjectPatch`) calls `TraitCatalog.ResetCache`, then later `TraitPickerCatalog.EnsureReady("SoulShop.CreateEntries")`. That second call resets again and rebuilds. `CreateEntries` can complete during `WindowManager.LoadSceneWindows` or when the Soul Shop opens. If it runs on a Town visit, the catalog is rebuilt for that visit.
- `TraitCatalog.ResetCache` clears the cached selectable list (and the picker options cache). `TraitCatalog.EnsureBuilt` runs on the next `GetSelectableTraits` after `ResetCache`.

Product fallback (**FB-060**): if library assets are not ready at boot, `TraitCatalog.EnsureBuilt` keeps a temporary enum list. `ResetCache` currently causes that list to be re-filtered on the next build, once library data is available. A once-per-game catalog build still has to cover late library readiness so the picker is not left on that boot enum list. **FB-061** is the related guard that picker options should not stay stuck on the empty-library enum from boot.

This item is recorded here only. It is not queued and not approved for a build.

## Heir trait collision

Live 1.0.162.1 heir lock is `LineageHeirTraitLock.ForceTraits` in `TraitLocker/Patches/LineageHeirTraitLockPatches.cs`. Preferential Treatment (110) must be owned for a slot 1 lock. Existential Appeasement (120) must be owned for a slot 2 lock. Random and None store `TraitType.None` and do not force a concrete trait.

Current behavior:

- A concrete slot 1 lock blanks TraitTwo when the rolled TraitTwo matches it, unless slot 2 is owned and concrete. After writing TraitOne, `ForceTraits` sets `character.TraitTwo = TraitType.None` when TraitTwo equals that locked TraitOne. The slot 2 restore block runs only when `desiredTwo` is a concrete trait. An unowned, Random, or None slot 2 leaves that blank in place. An owned concrete slot 2 writes TraitTwo again after the blank.
- A concrete slot 2 lock that matches or is incompatible with TraitOne is replaced by `EnsureValid`. `ForceTraits` calls `TraitCatalog.AreCompatible(character.TraitOne, two)`. On failure it sets `two = TraitCatalog.EnsureValid(two, character.TraitOne)` and writes that result to TraitTwo. Matching traits count as incompatible. `EnsureValid` keeps the locked trait only when it is compatible; otherwise it returns the first selectable trait compatible with the current TraitOne. If the written TraitTwo still equals TraitOne, `ForceTraits` sets TraitTwo to `TraitType.None`.

Dropped todo: when the two slots match, leave slot 2 empty instead of calling `EnsureValid`. DumDum dropped this because a safer replacement is hairier: the game rerolls only TraitTwo inside `GetRandomTraits`, and there is no separate TraitTwo reroll.

This item is recorded here only. It is not queued and not approved for a build.
