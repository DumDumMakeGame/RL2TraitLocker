# TraitLocker build queue

Older builds: [change-log.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/change-log.md)

## Latest — 1.0.174

- Zip: `archive/zips/RL2_TraitLocker_v1.0.174.zip` (flat).
- Expect: [playtest-1174-expect.md](/cursor/stores/bc-9627ec77-6ebf-4a7a-a8b4-487ece023bad/docs/v100-traitlocker/playtest-1174-expect.md)
- Make the picker description gold text bold. Keep the three leading spaces outside the bold tags. Wrap `(`, the gold mark, then ` +XX%)` in `<b>` and `</b>`. No color tags. The gold mark stays the Coin_Icon glyph when it can be retrieved, and the word Gold when it cannot.
- Dim animation approved.

## Standing rule — picker redraw (DumDum)

- **While look and feel is in development:** full redraw on each picker open.
- **Once a feature's look and feel is locked in:** minimize redraws for it (build once, reuse).
- **TL-189** is on: Town preload / frame-spread / keep-host.
- Cached open keeps the Town preload rows, heights, and selection chrome. Dropped open-path ideas are in `archive/obsolete-items.md`.

## Next build — none queued
