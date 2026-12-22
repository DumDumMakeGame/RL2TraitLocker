# Unity draw-order / “sort” levers that can ignore our Canvas A/B

Context: we changed BehindSolo `sortingOrder` + `overrideSorting`, then `sortingLayerName` (all Default). Shop WindowCanvas = ScreenSpaceCamera order 10; BehindSolo separate Canvas; Picker = Overlay order 5000. F2–F4 did not blur shop UI.

## A. Canvas / uGUI (what we already poked)

1. **renderMode mismatch** — Overlay vs Camera vs World are different emit paths. Docs: Camera/World sort largely by **camera distance / planeDistance**, not Overlay’s `sortingOrder` ladder. Our shop is Camera; picker Overlay → BehindSolo order cannot “slide under” Overlay picker or compose like Overlay-vs-Overlay.
2. **sortingLayerName / sortingLayerID** — only ranks within same layer; we proved all three Default.
3. **sortingOrder** — within layer; Camera mode still secondary to camera distance (Unity `Canvas.renderOrder` note).
4. **overrideSorting** — nested Canvas only; we set it on BehindSolo root Canvas.
5. **rootCanvas / nested parent Canvas** — child without override inherits parent order.
6. **Sibling index under one Canvas** — Graphic depth / draw order among siblings of same root Canvas only; not cross-Canvas.
7. **Graphic.depth** — absolute depth vs root Canvas (hierarchy rebuild); sibling-driven.
8. **targetDisplay** — Overlay multi-monitor; wrong display = invisible, not reorder.
9. **Canvas.enabled / GameObject.active** — off = gone (F6-style), not reorder.
10. **CanvasGroup.alpha** — visibility/fade, not sort.

## B. Camera / world (likely overrides for BehindSolo blur)

11. **worldCamera** on ScreenSpaceCamera Canvas — which camera draws the UI.
12. **Camera.depth** / URP **camera stack** order (Base → Overlay) — later cameras composite on top regardless of Canvas sortingOrder across stacks.
13. **Culling Mask / Layer** — object not on camera’s mask = never drawn by that camera.
14. **planeDistance** (ScreenSpaceCamera) — distance from camera; docs say Camera/World emit sorted by distance.
15. **Transform Z / world position** for WorldSpace or camera-facing canvases.
16. **Solo_Camera / portrait camera** — separate camera (we know F11 drops portraits); can own blur halo independent of BehindSolo Canvas order.
17. **Clear flags / clear depth** on overlay cameras — can wipe or keep prior blur.

## C. Pipeline / post / materials (blur ≠ plate order)

18. **URP Renderer Feature / blit blur** inject timing (BeforeOpaques, AfterTransparents, etc.) — blurs whatever was drawn *before* the feature; UI drawn after stays sharp.
19. **Volume / post-process** (DOF, blur) on a camera — not Canvas sorting.
20. **CommandBuffer / OnRenderImage** custom passes.
21. **Shader queue / RenderQueue** (Transparent 3000, Overlay, etc.) on materials.
22. **Material renderQueue override**, stencil, ZTest/ZWrite — can punch through or ignore order.
23. **SortingGroup** (2D) on renderers — not uGUI Canvas, but world sprites.
24. **SpriteRenderer / MeshRenderer sortingLayer + sortingOrder** for world plates.
25. **ParticleSystemRenderer** sort modes.

## D. Soft Mask / UI FX packages (RL2 had SoftMask probes)

26. **SoftMask / soft-mask depth** — masking can clip or composite independently of Canvas order.
27. **UI blur / GrabPass-style** assets needing separate Camera+Canvas pairs — order is “which camera’s RT is sampled,” not sortingOrder.

## E. Game / RL2-specific (behavioral overrides)

28. **OnOpen / OnClose** re-enable or re-sort BehindSolo after our write (frame later).
29. **Reparent** of BehindSolo under another Canvas mid-open.
30. **Multiple BehindSolo / Background** instances — we edited one path; another still composites.
31. **Blur is camera effect tied to Solo/BehindSolo enable**, not the black Background Image being “in front of” WindowCanvas — matches: sort didn’t blur shop panel; F6 disable cleared world blur.

## Ranking for TL-280 (shop panel blur)

| Likelihood | Lever |
|---|---|
| High | Camera stack / Solo_Camera / URP feature timing — shop WindowCanvas drawn after blur pass |
| High | renderMode split (Camera shop vs Overlay picker) — sortingOrder A/B never unified them |
| Med | planeDistance / worldCamera on BehindSolo vs WindowCanvas |
| Med | OnOpen reassert after our sort |
| Low | sibling index, sortingLayer (disproven Default) |
| Low | SoftMask (probes empty in sticky dumps) |

## Shipped in 1.0.103 (TL-288 budget 1/3) — findings

- F1 dump BehindSolo + WindowCanvas + Picker + Solo_Camera.
- F2/F3/F4 BehindSolo `planeDistance` — **DEAD** (BehindSolo WorldSpace + worldCam=null).
- F6 bare WindowCanvas→Solo — **hide only** (Solo cullMask 1<<28; shop layer 5).
- F12 OnOpen refire — **DEAD** + **ban F12** (OS screenshot).
- Shop panel blur still GAP → build 2 = cam + cull/layer align.

## Shipped in 1.0.104 (TL-293 budget 2/3)

- F6: WindowCanvas `worldCamera=Solo_Camera` + primary `Solo.cullingMask |= 1<<5` (shop layer stays 5); log `align=cullMask5 shopLayer soloMask visible`.
- F11: restore worldCamera + Solo cullMask.
- F2/F3/F4: **shop** WindowCanvas `planeDistance` near/restore/far (under Solo).
- F1 dump kept. F12 unbound. BehindSolo planeDistance + bare cam-swap retired.
- Playtest: F6 visible+sharp (cull/layer miss was hide-only); F2 clips Solo portraits, no blur → Solo draw ≠ blur path.

## Shipped in 1.0.105 (TL-296 budget 3/3 FINAL)

- F6 primary: lower `UICamera.depth` under Solo (`depthForce` / `uiUnderSolo`).
- F2 secondary: WorldSpace-reparent WindowCanvas under BehindSolo + `BehindSolo.worldCam=Solo` (`worldSibling`).
- F1: Solo vs UICamera `depthCompare` + URP feature timing (`urpFeat`).
- F11: restore depths + parent/mode/cams. F3/F4 planeDistance retired (log-only). F12 unbound.
- Retire Solo+cullMask5 + shop planeDistance as blur product levers.
- Budget exhausted after this build — if still sharp → out of budget / new ticket.

## Playtest 1105b + shipped in 1.0.106 (TL-302 / TL-303)

- 1105b: F6 no visual; F2 button-style only; shop sharp → **OUT OF BUDGET**. Next = identify effect stack + dim-by-tint.
- **TL-302:** F1 mats/PP/RT/BehindSolo dump; F2 Bg Image.enabled; F3 BehindSolo GO; F4 Volumes. No cam/plane/cull rehash.
- **TL-303:** F6 multiply Graphic/TMP colors under WindowCanvas (no overlay Image); F11 restore.
