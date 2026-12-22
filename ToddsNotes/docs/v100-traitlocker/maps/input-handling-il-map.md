# Input handling + window focus IL map (Assembly-CSharp)

Read-only offline parse of `docs/v100-traitlocker/third-party/Assembly-CSharp.dll` (Mono /.NET PE; dnfile + dncil). Scoped to Esc/B closing the Trait Picker and leaving Soul Shop keys dead (WF-1 / playtests 1.0.137–1.0.143).

**Harmony ban reminder:** never Harmony-patch open-generic `BaseOmniUIWindowController`2` (esp. `SetSelectedEntryIndex`). Prefer closed types (`SoulShopOmniUIWindowController`, `RL_Windows.WindowController`, `RL_Windows.WindowManager`) or instance field calls without patching the open generic.

Related: [project-review-1143.md](../project-review-1143.md) WF-1; store `internal/esc-keys-dead-1140.md`, `internal/esc-vs-pick-1140.md`, `internal/omni-en-while-picker-open.md`.

---

## Esc keys-dead chain (proven from IL)

```text
Rewired push: Player.AddInputEventDelegate(..., "Window_Cancel")
  → BaseOmniUIWindowController`2.OnCancelInputHandler   (+000 gate m_keyboardEnabled)
  → OnCancelButtonJustPressed
      if CanExit / not in categories path:
        WindowManager.SetWindowIsOpen(get_ID(), false)   // 2-arg overload
  → WindowManager.CloseWindow(windowID)                  // RVA 0x11bd40
      +051 SetIsOpen(false)   → Behaviour.enabled = false; OnClose()
      +058 SetHasFocus(false) → OnLostFocus()
  → BaseOmni…OnLostFocus (+000) → RemoveInputListeners()
      → Player.RemoveInputEventDelegate for Window_Confirm/Cancel/Horizontal/Vertical/LB/RB/Y/X
```

PICK close never runs this native Cancel→CloseWindow path while the shop stays “open,” so listeners stay attached (`omniDis=0`). Esc hits Soul Shop Close (even if TraitLocker swallows some prefixes), so `SetIsOpen(false)` disables the WC Behaviour **and** `RemoveInputListeners` detaches Rewired delegates. Flipping `enabled=true` alone does **not** call `SetHasFocus(true)` / `AddInputListeners`.

`SetInputIsEnabled` is **not** on OmniUI — it is `WindowManager.SetInputIsEnabled(bool)` → `RewiredMapController.SetCurrentMapEnabled`.

---

## Quick lookup

| Name | Declaring type | Closed? | RVA | Role for Esc bug |
|---|---|---|---|---|
| `m_keyboardEnabled` | `BaseOmniUIWindowController`2` | open-generic | field | Gates **all** Omni input handlers (+001) |
| `SetKeyboardEnabled(bool)` | `BaseOmniUIWindowController`2` | open-generic | `0x0c2487` | `stfld m_keyboardEnabled` only (8 bytes) — safe **instance invoke**, avoid Harmony on open generic |
| `SetEntryNavigationEnabled(bool)` | same | open-generic | `0x0c2434` | Sets entry `Interactable` + scroll — heavier than keyboard gate |
| `AddInputListeners` / `RemoveInputListeners` | same | open-generic | `0x0c3b1c` / `0x0c3c1c` | Rewired **event delegates** (not `GetButton` poll) |
| `OnCancelInputHandler` | same | open-generic, **virtual** | `0x0c3e5b` | Cancel push → `OnCancelButtonJustPressed` |
| `OnCancelButtonJustPressed` | same | open-generic, virtual | `0x0c37b0` | Calls `WindowManager.SetWindowIsOpen(id,false)` |
| `OnFocus` / `OnLostFocus` | same | open-generic | `0x0c3747` / `0x0c374f` | Add / Remove listeners |
| `SetIsOpen(bool)` | `RL_Windows.WindowController` | **closed** | `0x11b8c8` | **Only** scanned site that `Behaviour.set_enabled` |
| `SetHasFocus(bool)` | `WindowController` | **closed** | `0x11b941` | → `OnFocus` / `OnLostFocus` |
| `CloseWindow` | `RL_Windows.WindowManager` | **closed** | `0x11bd40` | `SetIsOpen(0)` + `SetHasFocus(0)`; may re-focus previous |
| `SetWindowIsOpen(id,bool)` | `WindowManager` | **closed** | `0x11c53d` | Open↔Close dispatcher (Cancel uses this) |
| `SetWindowIsOpen(id,bool,transition)` | `WindowManager` | **closed** | `0x11c6f7` | Transition coroutine path |
| `SetInputIsEnabled(bool)` | `WindowManager` | **closed** | `0x11c74d` | Map enable via RewiredMapController |
| `get_ActiveWindow` | `WindowManager` | **closed** | `0x11ba45` | `OpenWindows.Last` or null — **no setter** |
| Soul Shop WC | `SoulShopOmniUIWindowController` | **closed** | — | Overrides `OnOpen`/`OnClose`/`Create*` only — **no** Cancel/Focus/Listener overrides |
| WM Cancel methods | — | — | — | **Do not exist**; only `OnSelectButtonDown` / `OnStartButtonDown` |

---

## Type inventory

### `BaseOmniUIWindowController`2` (open generic)

- Extends `RL_Windows.WindowController`. Implements Omni input + focus listener attach.
- Key fields: `m_keyboardEnabled`, `m_entryNavigationEnabled`, `m_onConfirmInputHandler`, `m_onCancelInputHandler`, `m_onHorizontalInputHandler`, `m_onVerticalInputHandler`, `m_onLBInputHandler`, `m_onRBInputHandler`, `m_onYButtonResetHandler`, `m_onXButtonInputHandler`.
- **Patching:** Harmony on this TypeDef is banned (open generic). Invoking instance methods/fields on a live `SoulShopOmniUIWindowController` reference is OK.

### `SoulShopOmniUIWindowController` (closed)

- Extends `TypeSpec#106` (= closed `BaseOmniUIWindowController<…>`).
- Methods only: `get_SelectedSoulShopType`, `get_ID` → **36**, `CreateCategoryEntries` (ret), `CreateEntries`, `OnOpen`, `OnClose`, `.ctor`.
- `OnOpen` (+066) calls base `OnOpen` (sets `m_keyboardEnabled=1` at base `+178`). `OnClose` calls base then saves profile.
- **No** overrides of Cancel / Focus / Add/RemoveInputListeners — Soul Shop uses base implementations.

### Other omni windows (reusable pattern)

| Type | Closed | Notable overrides |
|---|---|---|
| `BlacksmithOmniUIWindowController` | yes | `OnCancelButtonJustPressed` (calls base then category text), `OnConfirm*`, `OnX/Y*`, `OnOpen`/`OnClose` |
| `EnchantressOmniUIWindowController` | yes | `OnOpen`/`OnClose`, `OnX/Y*`; **no** Cancel override |
| Challenge / Geneticist / Journal / Jukebox / NewGamePlus `*OmniUIWindowController` | yes | Same pattern: closed TypeSpec of BaseOmni; shop-specific Open/Close/buttons |

All share base Rewired listener attach + `m_keyboardEnabled` gates.

### `RL_Windows.WindowController` (closed)

- MonoBehaviour. Abstract: `OnOpen`, `OnClose`, `OnFocus`, `OnLostFocus`, `get_ID`.
- Concrete: `SetIsOpen`, `SetHasFocus`, `Initialize`, `get_RewiredPlayer` → `Rewired_RL.get_Player`.
- **No** `AddInputListeners` here — those live on BaseOmni.

### `RL_Windows.WindowManager` (closed)

- Static window stack: `m_openWindows`, `m_loadedWindows`. `ActiveWindow` = last open window.
- Input-related instance methods: **only** `OnSelectButtonDown`, `OnStartButtonDown` (pause/start — not Esc/Cancel).
- `SetInputIsEnabled(bool)` exists here (not on Omni).

### `IOmniUIWindowController`

- Interface declares `SetKeyboardEnabled`, `SetEntryNavigationEnabled`, selection APIs — no bodies.

### Rewired surface

- Omni uses **push** `Rewired.Player.AddInputEventDelegate` / `RemoveInputEventDelegate` with action **strings**:
  - `Window_Confirm`, `Window_Cancel`, `Window_Horizontal` (×2 event kinds), `Window_Vertical` (×2), `Window_LB`, `Window_RB`, `Window_Y`, `Window_X`.
- Event-type immediates in IL: `ldc.i4.3` on buttons; Vertical also `16` and `32`; Horizontal also `19` (Rewired `InputActionEventType` values).
- `Rewired_RL.get_Player` feeds `WindowController.get_RewiredPlayer`.
- Polling `Player.GetButton("Window_Cancel")` is **not** what Omni Cancel uses — explains TL-509 `suppress=0`.

Handler delegates are built in `BaseOmni…Awake`: `ldftn` for most handlers; **`ldvirtftn` for Cancel** (virtual `OnCancelInputHandler`).

---

## Method detail (IL summaries)

Offsets are code-relative (`+xxx`) from method start. `TypeSpec#694` / `#106` = closed BaseOmni instantiation in metadata.

### `SetKeyboardEnabled(bool enable)` — RVA `0x0c2487`

```text
+000 ldarg.0
+001 ldarg.1
+002 stfld m_keyboardEnabled
+007 ret
```

Does **not** touch `Interactable`, scroll, or Selected BG. Preferred mute while picker open (call on live Soul Shop instance).

### `SetEntryNavigationEnabled(bool enable)` — RVA `0x0c2434`

Loops `ActiveEntryArray` → `BaseOmniUIEntry.set_Interactable`; `stfld m_entryNavigationEnabled`; `ScrollRect.vertical`; `ScrollBar.interactable`. Heavier side effects than keyboard gate.

### `AddInputListeners()` — RVA `0x0c3b1c`

For each action: `get_RewiredPlayer` → `AddInputEventDelegate(handler, updateLoop=0, eventType, actionName)`. Actions listed in lookup. Symmetric `RemoveInputListeners` (`0x0c3c1c`) uses `RemoveInputEventDelegate` with the same pairs.

### Input handlers (all gate `m_keyboardEnabled` first unless noted)

| Method | RVA | After keyboard gate |
|---|---|---|
| `OnCancelInputHandler` | `0x0c3e5b` | `callvirt OnCancelButtonJustPressed` (+00a) |
| `OnConfirmInputHandler` | `0x0c3e31` | Mouse-source + warning checks; then `OnConfirmButtonJustPressed` (+023). Keyboard check at **+01a** (after mouse/warning) |
| `OnVerticalInputHandler` | `0x0c3d84` | Also requires `!warning`, and (`m_entryNavigationEnabled` \|\| categories); axis → `OnUp`/`OnDownButtonJustPressed` |
| `OnHorizontalInputHandler` | `0x0c3de4` | Axis → `OnRight`/`OnLeftButtonJustPressed` |
| `OnLBInputHandler` | `0x0c3d1c` | `OnLBButtonJustPressed` |
| `OnRBInputHandler` | `0x0c3d36` | `OnRBButtonJustPressed` |
| `OnYButtonResetHandler` | `0x0c3d50` | `OnYButtonJustPressed` |
| `OnXButtonInputHandler` | `0x0c3d6a` | `OnXButtonJustPressed` |

There are **no** methods named `On*ButtonDownHandler` — real names are `On*InputHandler` / `On*ButtonJustPressed`.

### `OnCancelButtonJustPressed()` — RVA `0x0c37b0`

- If in categories + `CanExit`: `SetWindowIsOpen(get_ID(), false)` at **+017** (2-arg).
- Else warning-message branch, or leave category / deselect buttons.
- Non-category + `CanExit`: again `SetWindowIsOpen(get_ID(), false)` at **+077**.

Blacksmith override calls base then may rewrite category hint text — still goes through same close path when base exits.

### `OnFocus` / `OnLostFocus` — RVA `0x0c3747` / `0x0c374f`

```text
OnFocus:     AddInputListeners; ret
OnLostFocus: RemoveInputListeners; ret
```

### `OnOpen` (base) — RVA `0x0c33c0`

Large. At **+178** `stfld m_keyboardEnabled = 1`. Blur/NPC/entries setup. Soul Shop `OnOpen` ends with `call TypeSpec#106::OnOpen`.

### `OnClose` (base) — RVA `0x0c36d4`

Unpause SFX, hide background CG, remove listeners for refresh/update events, start fade-blur + exit anim. **Does not** call `RemoveInputListeners` itself — focus loss does.

### `WindowController.SetIsOpen(bool)` — RVA `0x11b8c8`

| Branch | IL | Effect |
|---|---|---|
| `isOpen==true` | +018 `Behaviour.set_enabled(1)`; +046 `OnOpen` | Enables Behaviour |
| `isOpen==false` | +061 `Behaviour.set_enabled(0)`; +067 `OnClose` | **Disables Behaviour** (Esc `omniDis`) |

**Only** `set_enabled` call sites under Window/Omni types scanned.

### `WindowController.SetHasFocus(bool)` — RVA `0x11b941`

```text
+000 brfalse → OnLostFocus
+003 OnFocus
```

### `WindowManager.CloseWindow(WindowID)` — RVA `0x11bd40`

1. Find WC in `OpenWindows`.
2. Possibly remaps Rewired (`SetMap` / `SetCurrentMapEnabled`).
3. **+051** `SetIsOpen(false)`; **+058** `SetHasFocus(false)`.
4. Remove from `OpenWindows`; sort order.
5. If other windows remain: **+0bd** `Last.SetHasFocus(true)` (re-attach that window’s listeners).
6. HUD / pause / `WindowStateChangeEvent`.

### `WindowManager.OpenWindow` — RVA `0x11c3fc`

Defocus previous ActiveWindow (`SetHasFocus(false)`), add to stack, pause/map/HUD, then `SetIsOpen(true)` + `SetHasFocus(true)`.

### `WindowManager.SetWindowIsOpen(id, bool)` — RVA `0x11c53d`

Ensure loaded → `OpenWindow` or `CloseWindow`. This is what Cancel calls.

### `WindowManager.SetWindowIsOpen(id, bool, transitionID)` — RVA `0x11c6f7`

Starts `LoadWindowWithTransitionCoroutine` if no load coroutine running.

### `WindowManager.SetInputIsEnabled(bool)` — RVA `0x11c74d`

```text
if Rewired ready && PlayerManager instantiated:
  RewiredMapController.SetCurrentMapEnabled(isEnabled)
```

### `WindowManager.get_ActiveWindow` — RVA `0x11ba45`

`OpenWindows.Last` or null. **No `set_ActiveWindow`** — TraitLocker “dummy ActiveWindow” must mutate `OpenWindows` / use open APIs, not a setter.

### `WindowManager` Select/Start

- `OnSelectButtonDown` / `OnStartButtonDown`: open pause window (`SetWindowIsOpen` with pause IDs). Not Esc.

---

## Callers (logical)

Metadata `call` tokens to open-generic MethodDefs often go through `MethodSpec`/`MemberRef`, so raw MethodDef caller scans under-count BaseOmni. Logical callers from IL:

| Callee | Callers |
|---|---|
| `OnCancelButtonJustPressed` | `OnCancelInputHandler`; Blacksmith override → base |
| `SetWindowIsOpen(id,false)` | `OnCancelButtonJustPressed` (+017, +077) |
| `CloseWindow` | 2-arg `SetWindowIsOpen`; `UnloadWindow` |
| `SetIsOpen` | `CloseWindow`, `OpenWindow` |
| `SetHasFocus` | `CloseWindow`, `OpenWindow` |
| `OnLostFocus` / `OnFocus` | `SetHasFocus` |
| `RemoveInputListeners` / `AddInputListeners` | `OnLostFocus` / `OnFocus` |
| `OnOpen` / `OnClose` (WC abstract) | `SetIsOpen`; SoulShop overrides call base |

---

## Event delegates vs polled input

| Path | Mechanism |
|---|---|
| Omni shop nav / Confirm / Cancel | Rewired **delegates** registered in `AddInputListeners` |
| TraitLocker hold-repeat (product) | Often polls `Window_Vertical` JustPressed — separate from Omni Cancel |
| TL-509 `GetButton("Window_Cancel")` suppress | Misses Omni Cancel (delegate path) |

---

## Safe vs unsafe patch targets

| Approach | Safe? | Notes |
|---|---|---|
| Call `SetKeyboardEnabled(false/true)` on live Soul Shop instance | **Yes** | No Harmony on open generic; restores with `true` after picker |
| Harmony Prefix on `SoulShopOmniUIWindowController` methods that exist | **Yes** (closed) | Only 7 methods; Cancel not among them |
| Harmony on `WindowController.SetIsOpen` / `SetHasFocus` | **Closed type** | High blast radius (all windows); use carefully |
| Harmony on `WindowManager.CloseWindow` / 2-arg `SetWindowIsOpen` | **Closed** | Can block Esc close of shop while picker armed |
| Harmony on `BaseOmniUIWindowController`2::*` | **No** | Open-generic ban; Mono shared generic body |
| Guessed WM `OnCancel*` / `OnEscape` | **Dead** | Methods do not exist |
| `Behaviour.enabled = true` heal without `SetHasFocus(true)` | **Insufficient** | Listeners stay removed |
| Patch `Player.GetButton*("Window_Cancel")` | **Wrong layer** | Omni does not poll |

---

## Open questions

1. Exact Rewired `InputActionEventType` enum names for immediates `3`, `16`, `19`, `32` (need Rewired.dll enum — not required for mute strategy).
2. Whether TraitLocker’s Esc swallow still lets a **queued** `SetWindowIsOpen`/`CloseWindow` run on the same frame (log shows `closeSwallow` then `omniDis=1`).
3. After Esc, does `OpenWindows` still contain Soul Shop when heal runs? If CloseWindow already removed it, `SetHasFocus(true)` on a non-active WC may not match vanilla stack rules.
4. `WindowManager.SetInputIsEnabled` vs Omni `m_keyboardEnabled` — which (if either) TraitLocker currently drives on picker open; product mute should prefer Omni keyboard gate + CG/ray, not map-disable, unless intentional.
5. TypeSpec blob decode for Soul Shop’s exact `TCat`/`TEntry` args (not needed for instance invokes).
6. Confirm whether any non-Window code path also `set_enabled` on the Soul Shop WC GO (scan was Window/Omni owners only).

---

## Tooling note

Parsed with Python `dnfile` + `dncil`. `pefile.get_data` takes **RVA**, not file offset — file-offset readers mis-parse bodies. Re-dump key methods before coding Harmony hooks (WF-1).
