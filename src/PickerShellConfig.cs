using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.96 (TL-239 on 1.0.95): BepInEx knobs for the independent-Canvas picker host.
    /// Apply once at preload finalize / sync open; no live cfg reload (1.0.151).
    /// ScrollRect: NEVER set size/pos/stretch-fill/SizeKnobs (srSizePos=0). Graphic always-on
    /// + RectMask2D always-on + Graphic alpha locked 1 (TL-562). TL-239: Viewport
    /// completely untouched (no pos/size knobs, no apply/deStretch). TL-230 Content stretch-fill;
    /// nested list pos locked (500,-25), scale 1; TL-224 host knobs off; TL-222 noLiveSave.
    /// Picker canvases overrideSorting false; sortingOrder hardcoded 5000 (TL-558).
    /// Tag [PICKERSHELL].
    /// </summary>
    internal static class PickerShellConfig
    {
        public const string LogTag = "[PICKERSHELL]";

        // TL-461: PickTextColorR/G/B/A cfg removed — hardcoded Soul Buy dark.

        // TL-563: picker drop offset locked. Open starts TL_PickerDrop at rest+(0,50).
        public const float DropOffsetX = 0f;
        public const float DropOffsetY = 50f;

        /// <summary>TL-461: Soul Buy dark (approved). No live RGBA cfg.</summary>
        public static readonly Color HardcodedPickTextColor = new Color(0.2f, 0.2f, 0.2f, 1f);

        private const float NestedOffsetX = 500f;
        private const float NestedOffsetY = -25f;
        private const float ScrollRectGfxAlpha = 1f;

        private static int _generation = 1;

        private static GameObject _baselineHost;
        private static Vector2 _baselineAnchoredPos;
        private static Vector2 _baselineSizeDelta;
        private static bool _haveBaseline;

        private static readonly Dictionary<int, Vector2> _nodeBaselinePos =
            new Dictionary<int, Vector2>();

        public static int Generation => _generation;

        /// <summary>TL-461: hardcoded Soul Buy dark PICK text (0.2/0.2/0.2/1). No cfg.</summary>
        public static Color GetPickTextColor()
        {
            return HardcodedPickTextColor;
        }

        public static void ResetBaseline()
        {
            _baselineHost = null;
            _haveBaseline = false;
            _nodeBaselinePos.Clear();
        }

        public static void Apply(GameObject host, string reason)
        {
            if (host == null || host.Equals(null))
                return;

            try
            {
                EnsureBaseline(host);
                int expandN = 0;
                int canvasN = 0;
                int hierN = 0;

                // TL-224: no ApplyHostRect (HostPos/Size removed).
                hierN = ApplyHierarchyRects(host);

                // TL-233/236/562: Graphic always-on + RectMask2D always-on + alpha 1. Never size/pos ScrollRect.
                Transform scrollAfter = FindScrollRectNode(host.transform);
                if (scrollAfter != null)
                    hierN += ApplyScrollRectGraphicKnobs(scrollAfter);

                expandN = ExpandListRects(host);

                canvasN = ApplyCanvasSort(host);

                // TL-461: PickTextColor locked — no live RGBA re-push on cfg gen.
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Apply FAIL {ex.GetType().Name}:{ex.Message}");
            }
        }

        private static void EnsureBaseline(GameObject host)
        {
            if (_haveBaseline && _baselineHost == host)
                return;
            var rt = host.GetComponent<RectTransform>();
            if (rt == null)
                rt = host.transform as RectTransform;
            if (rt == null)
            {
                _haveBaseline = false;
                _baselineHost = host;
                return;
            }

            _baselineHost = host;
            _baselineAnchoredPos = rt.anchoredPosition;
            _baselineSizeDelta = rt.sizeDelta;
            _haveBaseline = true;
            _nodeBaselinePos.Clear();
        }

        private static int ApplyHierarchyRects(GameObject host)
        {
            int n = 0;
            Transform nested = FindNamed(host.transform, SoulShopTraitPicker.NestedListName);
            if (nested != null)
                n += ApplyNodeOffset(nested);

            // TL-236: find ScrollRect only as Content anchor — never size/pos it.
            // TL-239: Viewport completely untouched (no pos/size/deStretch).
            Transform scroll = FindScrollRectNode(host.transform);

            Transform content = FindContentNode(host.transform, scroll);
            if (content != null)
            {
                // TL-230: Pos 0,0 stretch-fill parent; no Content pos/size knobs.
                n += ApplyStretchFillZero(content, "Content");
            }

            return n;
        }

        /// <summary>
        /// TL-233/236/562: Graphic always enabled + alpha 1 + RectMask2D always on under
        /// ScrollRect/Viewport. Does NOT set ScrollRect size/pos/stretch-fill.
        /// </summary>
        private static int ApplyScrollRectGraphicKnobs(Transform scroll)
        {
            if (scroll == null)
                return 0;
            int changed = 0;

            Graphic g = scroll.GetComponent<Graphic>();
            if (g != null)
            {
                // TL-233/562: Graphic always on (raycast/input); alpha locked at 1.
                if (!g.enabled)
                {
                    g.enabled = true;
                    changed++;
                }

                float wantA = ScrollRectGfxAlpha;
                Color c = g.color;
                if (Mathf.Abs(c.a - wantA) > 0.001f)
                {
                    c.a = wantA;
                    g.color = c;
                    changed++;
                }
            }

            // Prefer Viewport RectMask2D; also force-on any under ScrollRect.
            Transform viewport = null;
            var sr = scroll.GetComponent<ScrollRect>();
            if (sr != null && sr.viewport != null)
                viewport = sr.viewport;
            if (viewport == null)
                viewport = scroll.Find("Viewport");

            RectMask2D[] masks;
            if (viewport != null)
                masks = viewport.GetComponentsInChildren<RectMask2D>(true);
            else
                masks = scroll.GetComponentsInChildren<RectMask2D>(true);

            if (masks != null)
            {
                for (int i = 0; i < masks.Length; i++)
                {
                    RectMask2D rm = masks[i];
                    if (rm == null)
                        continue;
                    if (!rm.enabled)
                    {
                        rm.enabled = true;
                        changed++;
                    }
                }
            }

            // TL-233: RectMask2D always on — add on Viewport if missing.
            if (viewport != null)
            {
                var existing = viewport.GetComponent<RectMask2D>();
                if (existing == null)
                {
                    existing = viewport.gameObject.AddComponent<RectMask2D>();
                    existing.enabled = true;
                    changed++;
                }
                else if (!existing.enabled)
                {
                    existing.enabled = true;
                    changed++;
                }
            }

            return changed;
        }

        // TL-239: ApplyViewportForced removed — Viewport left completely untouched.

        /// <summary>
        /// Stretch-fill parent with Pos (0,0) and sizeDelta (0,0) / offsets 0.
        /// </summary>
        private static int ApplyStretchFillZero(Transform node, string label)
        {
            if (node == null)
                return 0;
            var rt = node as RectTransform ?? node.GetComponent<RectTransform>();
            if (rt == null)
                return 0;

            bool need =
                rt.anchorMin != Vector2.zero
                || rt.anchorMax != Vector2.one
                || rt.anchoredPosition.sqrMagnitude > 0.01f
                || rt.sizeDelta.sqrMagnitude > 0.01f
                || rt.offsetMin.sqrMagnitude > 0.01f
                || rt.offsetMax.sqrMagnitude > 0.01f;

            if (!need)
                return 0;

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return 1;
        }

        /// <summary>
        /// TL-208: stretch-anchored nodes are de-stretched once (preserve visual rect) so
        /// anchoredPosition moves Nested (Viewport untouched TL-239). Offset locked (500,-25).
        /// </summary>
        private static int ApplyNodeOffset(Transform node)
        {
            if (node == null)
                return 0;
            var rt = node as RectTransform ?? node.GetComponent<RectTransform>();
            if (rt == null)
                return 0;

            int id = rt.GetInstanceID();
            Vector2 basePos;
            if (!_nodeBaselinePos.TryGetValue(id, out basePos))
            {
                if (IsStretchAnchored(rt))
                {
                    DeStretchPreserveVisual(rt);
                }

                basePos = rt.anchoredPosition;
                _nodeBaselinePos[id] = basePos;
            }
            else if (IsStretchAnchored(rt))
            {
                // Re-deStretch if layout put us back on stretch anchors.
                DeStretchPreserveVisual(rt);
                basePos = rt.anchoredPosition;
                _nodeBaselinePos[id] = basePos;
            }

            Vector2 wantPos = new Vector2(basePos.x + NestedOffsetX, basePos.y + NestedOffsetY);
            int changed = 0;
            if ((rt.anchoredPosition - wantPos).sqrMagnitude > 0.01f)
            {
                rt.anchoredPosition = wantPos;
                changed++;
            }

            return changed;
        }

        private static bool IsStretchAnchored(RectTransform rt)
        {
            if (rt == null)
                return false;
            Vector2 d = rt.anchorMax - rt.anchorMin;
            return d.sqrMagnitude > 0.0001f;
        }

        /// <summary>
        /// Convert stretch anchors to center point-anchors while keeping the on-screen rect.
        /// </summary>
        private static void DeStretchPreserveVisual(RectTransform rt)
        {
            if (rt == null)
                return;
            float width = rt.rect.width;
            float height = rt.rect.height;
            if (width < 1f)
                width = 1f;
            if (height < 1f)
                height = 1f;

            Vector3 worldCenter = rt.TransformPoint(rt.rect.center);
            var parent = rt.parent as RectTransform;

            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);

            if (parent != null)
            {
                // Center anchors: anchoredPosition = offset of pivot from parent pivot.
                Vector3 localPivot = parent.InverseTransformPoint(worldCenter);
                Vector2 parentPivotLocal = new Vector2(
                    parent.rect.xMin + parent.pivot.x * parent.rect.width,
                    parent.rect.yMin + parent.pivot.y * parent.rect.height);
                rt.anchoredPosition = new Vector2(
                    localPivot.x - parentPivotLocal.x,
                    localPivot.y - parentPivotLocal.y);
            }
            else
            {
                rt.anchoredPosition = Vector2.zero;
            }
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
                return null;
            if (string.Equals(root.name, name, StringComparison.Ordinal))
                return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].name, name, StringComparison.Ordinal))
                    return all[i];
            }
            return null;
        }

        private static Transform FindScrollRectNode(Transform root)
        {
            if (root == null)
                return null;
            ScrollRect[] srs = root.GetComponentsInChildren<ScrollRect>(true);
            if (srs != null)
            {
                for (int i = 0; i < srs.Length; i++)
                {
                    if (srs[i] != null)
                        return srs[i].transform;
                }
            }

            return FindNamed(root, "ScrollRect");
        }

        private static Transform FindViewportNode(Transform root, Transform scroll)
        {
            if (scroll != null)
            {
                var sr = scroll.GetComponent<ScrollRect>();
                if (sr != null && sr.viewport != null)
                    return sr.viewport;
                Transform child = scroll.Find("Viewport");
                if (child != null)
                    return child;
            }

            return FindNamed(root, "Viewport");
        }

        private static Transform FindContentNode(Transform root, Transform scroll)
        {
            if (scroll != null)
            {
                var sr = scroll.GetComponent<ScrollRect>();
                if (sr != null && sr.content != null)
                    return sr.content;
                Transform cont = FindNamed(scroll, "ScrollRectContainer");
                if (cont != null)
                    return cont;
                Transform content = scroll.Find("Content");
                if (content != null)
                    return content;
            }

            Transform named = FindNamed(root, "ScrollRectContainer");
            if (named != null)
                return named;
            return FindNamed(root, "Content");
        }

        /// <summary>
        /// TL-219: L/R/T/B offsetMin/Max expand removed. Nested list scale locked at 1.
        /// </summary>
        private static int ExpandListRects(GameObject host)
        {
            const float scale = 1f;

            int n = 0;
            Transform nested = FindNamed(host.transform, SoulShopTraitPicker.NestedListName);
            if (nested == null)
                return 0;

            Vector3 ls = nested.localScale;
            if (Mathf.Abs(ls.x - scale) > 0.001f || Mathf.Abs(ls.y - scale) > 0.001f)
            {
                nested.localScale = new Vector3(scale, scale, ls.z);
                n++;
            }

            return n;
        }

        private static int ApplyCanvasSort(GameObject host)
        {
            int n = 0;
            Canvas[] canvases = host.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c == null)
                    continue;
                if (!c.gameObject.activeSelf)
                    c.gameObject.SetActive(true);
                bool changed = false;
                if (c.overrideSorting)
                {
                    c.overrideSorting = false;
                    changed = true;
                }
                if (c.sortingOrder != 5000)
                {
                    c.sortingOrder = 5000;
                    changed = true;
                }
                if (changed)
                    n++;
            }

            return n;
        }
    }
}
