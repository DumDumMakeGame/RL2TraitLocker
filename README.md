# TraitLocker

TraitLocker is a BepInEx plugin for Rogue Legacy 2. It adds two Soul Shop upgrades and a trait picker so you can lock heir traits at Character Select.

This README sits in the same folder as `TraitLocker/` and `build.bat`. Paths below are relative to that folder.

Current source version in `TraitLocker/TraitLocker.csproj` and `TraitLocker/Plugin.cs`.

Plugin identity:

- GUID: `com.traitlocker.rl2`
- Name: `TraitLocker`
- Target framework: `.NET Framework 4.7.2` (`net472`)

## What it does

In the Soul Shop, TraitLocker adds:

- **Sovereign Selection** (shop type id `10000`) — lock trait 1
- **Predestined Predilection** (shop type id `10001`) — lock trait 2

Each row opens a trait picker on its own Canvas. These allow you to select a specific trait that the rightmost heir will always have. The picker lists **None**, **Random**, then selectable traits. **Antique** is excluded.

Sovereign Selection is unlocked by purchasing Preferential Treatment. Predestined Predilection is unlocked by purchasing Existential Appeasement.

Choices are stored in `BepInEx/config/RL2TraitLocker.cfg`, one section per store, user, and save slot. Fresh values are Random (`-1`). At Character Select, a locked trait is applied to the heir. **None** leaves the trait empty. **Random** leaves the trait random.

TraitLocker writes BepInEx config only. It does not change the vanilla save files.

## Build

Run `build.bat` from the dproject root. Build output goes to `build.log`.


### What the project file expects

These paths come from `TraitLocker/TraitLocker.csproj`. `build.bat` does not set them.

| Reference | Default location |
|---|---|
| `BepInEx.dll`, `0Harmony.dll` | `BepInEx_core\` in root folder |
| `Assembly-CSharp.dll` | `Assembly-CSharp.dll` in this folder if that file exists; otherwise the game `Managed` folder |
| Unity and TextMesh Pro assemblies | `Rogue Legacy 2_Data\Managed` under the game install |

Default game folder in the project file:

`C:\Program Files (x86)\Steam\steamapps\common\Rogue Legacy 2`

If that game path is wrong on your machine, the project file allows `RL2Dir` and `BepInExCore` overrides.
