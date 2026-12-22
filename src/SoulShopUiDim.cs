using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.152 TL-557: Dim Soul Shop UI by multiplying each CanvasRenderer color under
    /// WindowCanvas (mul≈0.45). Leaves Graphic.color and TMP_Text.color unchanged.
    /// NOT an overlay Image. Auto on picker open with duration
    /// <see cref="DefaultDimTweenDuration"/> (TL-564 locked 0.5) via RL2
    /// <c>TweenManager.TweenTo_UnscaledTime</c>
    /// on <see cref="DimTweenDriver.Progress"/> (Quad.EaseInOut). Tick is gate-only —
    /// Color.Lerp Tick write path retired. Instant if dur≤0 or TM miss (FB-078).
    /// ColorTint overwrite while picker open falls back to Graphic/TMP color for that
    /// button only (FB-089). Tag [UIDIM].
    /// </summary>
    internal static class SoulShopUiDim
    {
        public const string LogTag = "[UIDIM]";
        /// <summary>Multiply RGB (keep alpha). ~0.45 reads clearly darker without killing UI.</summary>
        public const float DimMul = 0.45f;
        /// <summary>TL-564: dim/fade/drop tween seconds locked at 0.5. No cfg.</summary>
        public const float DefaultDimTweenDuration = 0.5f;
        public const string DimTweenId = "TL_DimTween";

        private enum TweenKind
        {
            None = 0,
            ToDim = 1,
            ToRestore = 2,
        }

        /// <summary>
        /// TL-409: TweenManager float target. Setter applies Color.Lerp to stashed renderer colors.
        /// </summary>
        internal sealed class DimTweenDriver
        {
            private float _progress;

            public float Progress
            {
                get => _progress;
                set
                {
                    _progress = Mathf.Clamp01(value);
                    ApplyLerp(_progress);
                }
            }
        }

        private static bool _dimApplied;
        private static Transform _cachedWindowCanvas;
        private static readonly List<CanvasRenderer> _renderers = new List<CanvasRenderer>(256);
        private static readonly List<Color> _stashRendererColors = new List<Color>(256);
        private static readonly List<bool> _rendererFallback = new List<bool>(256);
        private static readonly List<Graphic> _stashGraphics = new List<Graphic>(256);
        private static readonly List<Color> _stashGraphicColors = new List<Color>(256);
        private static readonly List<TMP_Text> _stashTmps = new List<TMP_Text>(256);
        private static readonly List<Color> _stashTmpColors = new List<Color>(256);
        private static readonly List<Selectable> _colorTintSelectables = new List<Selectable>(64);

        private static TweenKind _tweenKind = TweenKind.None;
        private static float _tweenStart;
        private static float _tweenDur;
        private static string _tweenReason = "";
        private static readonly DimTweenDriver _driver = new DimTweenDriver();
        private static bool _usingTweenManager;
        private static int _colorTintFallbackN;

        public static bool IsDimApplied => _dimApplied;

        public static void Bind(ConfigFile config)
        {
            if (config == null)
                return;
            // TL-564: DimTweenDuration knob removed — duration locked at 0.5.
            // TL-628: leftover Bind duration boot log removed.
        }

        public static void ApplyDim(string reason)
        {
            try
            {
                if (_dimApplied && _tweenKind == TweenKind.None)
                {
                    return;
                }

                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null)
                {
                    return;
                }

                EnsureRendererCache(wc);
                if (_renderers.Count == 0)
                {
                    return;
                }

                // Fresh stash of ORIGINAL renderer colors (only when not already holding a stash).
                if (_stashRendererColors.Count == 0)
                {
                    StashRendererColors();
                }

                float dur = DefaultDimTweenDuration; // TL-564: locked 0.5
                _tweenDur = dur;
                _tweenReason = reason ?? "?";
                _tweenStart = Time.unscaledTime;
                _tweenKind = TweenKind.ToDim;
                _dimApplied = true;
                _usingTweenManager = false;
                _colorTintFallbackN = 0;

                // Snap to undimmed start so TM InitializeTween samples Progress=0.
                _driver.Progress = 0f;
                MaybeActivateColorTintFallback();

                if (dur <= 0.0001f)
                {
                    InstantToDim(reason);
                    return;
                }

                bool started = Rl2TweenUtil.TryTweenToUnscaled(
                    _driver, dur, DimTweenId, "Progress", 1f);
                if (!started)
                {
                    InstantToDim(reason);
                    return;
                }

                _usingTweenManager = true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} dimApply FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        public static void RestoreDim(string reason)
        {
            try
            {
                if (!_dimApplied && _stashRendererColors.Count == 0
                    && _stashGraphics.Count == 0 && _stashTmps.Count == 0
                    && _tweenKind == TweenKind.None)
                {
                    return;
                }

                float dur = DefaultDimTweenDuration; // TL-564: locked 0.5
                _tweenDur = dur;
                _tweenReason = reason ?? "?";
                _tweenStart = Time.unscaledTime;
                _tweenKind = TweenKind.ToRestore;
                _usingTweenManager = false;

                if (dur <= 0.0001f)
                {
                    InstantToRestore(reason);
                    return;
                }

                float from = Mathf.Clamp01(_driver.Progress);
                if (from <= 0.0001f && _dimApplied)
                    from = 1f;
                _driver.Progress = from;

                bool started = Rl2TweenUtil.TryTweenToUnscaled(
                    _driver, dur, DimTweenId, "Progress", 0f);
                if (!started)
                {
                    InstantToRestore(reason);
                    return;
                }

                _usingTweenManager = true;
            }
            catch (Exception ex)
            {
                InstantToRestore(reason);
                Plugin.Log?.LogWarning(
                    $"{LogTag} dimRestore FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// TL-409: gate only — TweenManager drives DimTweenDriver.Progress.
        /// Color.Lerp Tick write path retired. Call from picker Tick.
        /// </summary>
        public static void Tick()
        {
            if (_dimApplied)
            {
                try { MaybeActivateColorTintFallback(); }
                catch { /* keep dim path */ }
            }

            if (_tweenKind == TweenKind.None)
                return;
            try
            {
                float dur = _tweenDur;
                float gate = dur + 0.05f; // small tail so last TM write lands
                if (dur <= 0.0001f || Time.unscaledTime - _tweenStart >= gate)
                {
                    if (_tweenKind == TweenKind.ToRestore)
                    {
                        // C4: FinishRestore is the single color write.
                        FinishRestore(_tweenReason);
                    }
                    else
                    {
                        if (_usingTweenManager)
                            _driver.Progress = 1f;
                        MaybeActivateColorTintFallback();
                        _tweenKind = TweenKind.None;
                        _usingTweenManager = false;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} dimTween FAIL ex={ex.GetType().Name}:{ex.Message}");
                _tweenKind = TweenKind.None;
                _usingTweenManager = false;
            }
        }

        private static void InstantToDim(string reason)
        {
            _driver.Progress = 1f;
            MaybeActivateColorTintFallback();
            _tweenKind = TweenKind.None;
            _usingTweenManager = false;
        }

        private static void InstantToRestore(string reason)
        {
            _driver.Progress = 0f;
            FinishRestore(reason);
        }

        /// <summary>t=0 original, t=1 fully dimmed. Invoked from DimTweenDriver.Progress.</summary>
        private static void ApplyLerp(float t)
        {
            float tt = Mathf.Clamp01(t);
            int n = _renderers.Count;
            if (_stashRendererColors.Count < n)
                n = _stashRendererColors.Count;
            for (int i = 0; i < n; i++)
            {
                if (i < _rendererFallback.Count && _rendererFallback[i])
                    continue;
                CanvasRenderer cr = _renderers[i];
                if (cr == null || cr.Equals(null))
                    continue;
                Color orig = _stashRendererColors[i];
                Color dimmed = new Color(
                    orig.r * DimMul, orig.g * DimMul, orig.b * DimMul, orig.a);
                cr.SetColor(Color.Lerp(orig, dimmed, tt));
            }

            for (int i = 0; i < _stashGraphics.Count; i++)
            {
                Graphic g = _stashGraphics[i];
                if (g == null || g.Equals(null))
                    continue;
                Color orig = _stashGraphicColors[i];
                Color dimmed = new Color(
                    orig.r * DimMul, orig.g * DimMul, orig.b * DimMul, orig.a);
                g.color = Color.Lerp(orig, dimmed, tt);
            }
            for (int i = 0; i < _stashTmps.Count; i++)
            {
                TMP_Text tmp = _stashTmps[i];
                if (tmp == null || tmp.Equals(null))
                    continue;
                Color orig = _stashTmpColors[i];
                Color dimmed = new Color(
                    orig.r * DimMul, orig.g * DimMul, orig.b * DimMul, orig.a);
                tmp.color = Color.Lerp(orig, dimmed, tt);
            }
        }

        private static void FinishRestore(string reason)
        {
            Rl2TweenUtil.TryStopContaining(DimTweenId, runEndHandlers: false);

            int n = _renderers.Count;
            if (_stashRendererColors.Count < n)
                n = _stashRendererColors.Count;
            for (int i = 0; i < n; i++)
            {
                CanvasRenderer cr = _renderers[i];
                if (cr == null || cr.Equals(null))
                    continue;
                cr.SetColor(_stashRendererColors[i]);
            }

            for (int i = 0; i < _stashGraphics.Count; i++)
            {
                Graphic g = _stashGraphics[i];
                if (g == null || g.Equals(null))
                    continue;
                g.color = _stashGraphicColors[i];
            }
            for (int i = 0; i < _stashTmps.Count; i++)
            {
                TMP_Text tmp = _stashTmps[i];
                if (tmp == null || tmp.Equals(null))
                    continue;
                tmp.color = _stashTmpColors[i];
            }

            _stashRendererColors.Clear();
            _stashGraphics.Clear();
            _stashGraphicColors.Clear();
            _stashTmps.Clear();
            _stashTmpColors.Clear();
            for (int i = 0; i < _rendererFallback.Count; i++)
                _rendererFallback[i] = false;
            _dimApplied = false;
            _tweenKind = TweenKind.None;
            _usingTweenManager = false;
            _driver.Progress = 0f;
            _colorTintFallbackN = 0;
        }

        /// <summary>
        /// TL-591: build the renderer list only. Does not stash colors or start the dim.
        /// </summary>
        internal static void WarmRendererList()
        {
            try
            {
                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null || wc.Equals(null))
                    return;
                EnsureRendererCache(wc);
            }
            catch
            {
                // warm-up only
            }
        }

        private static bool EnsureRendererCache(Transform wc)
        {
            bool canvasChanged = _cachedWindowCanvas == null
                || _cachedWindowCanvas.Equals(null)
                || !ReferenceEquals(_cachedWindowCanvas, wc);
            bool dead = false;
            if (!canvasChanged)
            {
                if (_renderers.Count == 0)
                    dead = true;
                for (int i = 0; i < _renderers.Count; i++)
                {
                    CanvasRenderer cr = _renderers[i];
                    if (cr == null || cr.Equals(null))
                    {
                        dead = true;
                        break;
                    }
                }
            }

            if (!canvasChanged && !dead)
                return false;

            _cachedWindowCanvas = wc;
            _renderers.Clear();
            _rendererFallback.Clear();
            _stashRendererColors.Clear();
            _colorTintSelectables.Clear();
            CollectRenderers(wc);
            CollectColorTintSelectables(wc);
            return true;
        }

        private static void CollectRenderers(Transform wc)
        {
            if (wc == null)
                return;
            CanvasRenderer[] all = wc.GetComponentsInChildren<CanvasRenderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                CanvasRenderer cr = all[i];
                if (cr == null || cr.Equals(null))
                    continue;
                _renderers.Add(cr);
                _rendererFallback.Add(false);
            }
        }

        private static void CollectColorTintSelectables(Transform wc)
        {
            if (wc == null)
                return;
            Selectable[] all = wc.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Selectable s = all[i];
                if (s == null || s.Equals(null))
                    continue;
                if (s.transition != Selectable.Transition.ColorTint)
                    continue;
                _colorTintSelectables.Add(s);
            }
        }

        private static void StashRendererColors()
        {
            _stashRendererColors.Clear();
            for (int i = 0; i < _renderers.Count; i++)
            {
                CanvasRenderer cr = _renderers[i];
                Color c = Color.white;
                if (cr != null && !cr.Equals(null))
                    c = cr.GetColor();
                _stashRendererColors.Add(c);
            }
        }

        private static void MaybeActivateColorTintFallback()
        {
            if (!_dimApplied || _colorTintSelectables.Count == 0)
                return;
            float tt = Mathf.Clamp01(_driver.Progress);
            bool activated = false;
            for (int s = 0; s < _colorTintSelectables.Count; s++)
            {
                Selectable sel = _colorTintSelectables[s];
                if (sel == null || sel.Equals(null))
                    continue;
                if (sel.transition != Selectable.Transition.ColorTint)
                    continue;
                Graphic tg = sel.targetGraphic;
                if (tg == null || tg.Equals(null))
                    continue;
                CanvasRenderer cr = tg.canvasRenderer;
                if (cr == null || cr.Equals(null))
                    continue;
                int idx = IndexOfRenderer(cr);
                if (idx < 0)
                    continue;
                if (idx < _rendererFallback.Count && _rendererFallback[idx])
                    continue;
                if (idx >= _stashRendererColors.Count)
                    continue;
                Color orig = _stashRendererColors[idx];
                Color dimmed = new Color(
                    orig.r * DimMul, orig.g * DimMul, orig.b * DimMul, orig.a);
                Color expected = Color.Lerp(orig, dimmed, tt);
                Color live = cr.GetColor();
                if (ColorsClose(live, expected))
                    continue;
                ActivateColorTintFallback(sel, tt);
                activated = true;
            }
            if (activated)
                ApplyLerp(tt);
        }

        private static void ActivateColorTintFallback(Selectable sel, float tt)
        {
            if (sel == null)
                return;
            Graphic tg = sel.targetGraphic;
            if (tg != null && !tg.Equals(null))
                AddGraphicFallback(tg);
            Graphic[] graphics = sel.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null || g.Equals(null))
                    continue;
                if (g is TMP_Text)
                    AddTmpFallback((TMP_Text)g);
                else
                    AddGraphicFallback(g);
            }
            TMP_Text[] tmps = sel.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
                AddTmpFallback(tmps[i]);
            _colorTintFallbackN++;
            _ = tt;
        }

        private static void AddGraphicFallback(Graphic g)
        {
            if (g == null || g.Equals(null) || g is TMP_Text)
                return;
            for (int i = 0; i < _stashGraphics.Count; i++)
            {
                if (ReferenceEquals(_stashGraphics[i], g))
                    return;
            }
            MarkRendererFallback(g.canvasRenderer);
            _stashGraphics.Add(g);
            _stashGraphicColors.Add(g.color);
        }

        private static void AddTmpFallback(TMP_Text tmp)
        {
            if (tmp == null || tmp.Equals(null))
                return;
            for (int i = 0; i < _stashTmps.Count; i++)
            {
                if (ReferenceEquals(_stashTmps[i], tmp))
                    return;
            }
            MarkRendererFallback(tmp.canvasRenderer);
            CanvasRenderer[] kids = tmp.GetComponentsInChildren<CanvasRenderer>(true);
            for (int i = 0; i < kids.Length; i++)
                MarkRendererFallback(kids[i]);
            _stashTmps.Add(tmp);
            _stashTmpColors.Add(tmp.color);
        }

        private static void MarkRendererFallback(CanvasRenderer cr)
        {
            int idx = IndexOfRenderer(cr);
            if (idx < 0 || idx >= _rendererFallback.Count)
                return;
            _rendererFallback[idx] = true;
            if (idx < _stashRendererColors.Count && cr != null && !cr.Equals(null))
                cr.SetColor(_stashRendererColors[idx]);
        }

        private static int IndexOfRenderer(CanvasRenderer cr)
        {
            if (cr == null)
                return -1;
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (ReferenceEquals(_renderers[i], cr))
                    return i;
            }
            return -1;
        }

        private static bool ColorsClose(Color a, Color b)
        {
            const float eps = 0.02f;
            return Mathf.Abs(a.r - b.r) <= eps
                && Mathf.Abs(a.g - b.g) <= eps
                && Mathf.Abs(a.b - b.b) <= eps
                && Mathf.Abs(a.a - b.a) <= eps;
        }

        private static Transform FindSoulShopWindowCanvas()
        {
            try
            {
                Transform tracked = SoulShopConfirmSteal.FindSoulShopWindowCanvas();
                if (tracked != null && !tracked.Equals(null))
                    return tracked;

                Transform cached = SoulShopConfirmSteal.TryGetCachedWindowCanvas();
                if (cached != null && !cached.Equals(null))
                    return cached;

                SoulShopOmniUIWindowController[] all =
                    Resources.FindObjectsOfTypeAll<SoulShopOmniUIWindowController>();
                Transform bestInactive = null;
                for (int i = 0; i < all.Length; i++)
                {
                    SoulShopOmniUIWindowController c = all[i];
                    if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(c.transform))
                        continue;
                    Transform wc = FindChildByName(c.transform, "WindowCanvas");
                    if (wc == null)
                        continue;
                    if (c.gameObject.activeInHierarchy)
                        return wc;
                    if (bestInactive == null)
                        bestInactive = wc;
                }
                return bestInactive;
            }
            catch
            {
                return null;
            }
        }

        private static Transform FindChildByName(Transform root, string name)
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

        private static string BuildPath(Transform t)
        {
            if (t == null)
                return "(null)";
            var sb = new StringBuilder();
            for (Transform p = t; p != null; p = p.parent)
            {
                if (sb.Length > 0)
                    sb.Insert(0, '/');
                sb.Insert(0, p.name ?? "?");
            }
            return sb.ToString();
        }
    }
}
