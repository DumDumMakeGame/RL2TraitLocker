using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.118 TL-372 (+ TL-314 CG/raycaster keep): Shop mouse mute while picker open via
    /// WindowCanvas CanvasGroup + GraphicRaycaster only. Do NOT mute Selectables / OmniUI
    /// entry behaviours / EventSystem clear — those wipe Selected BG highlight. Key mute =
    /// Harmony Prefix (SHOPSTEAL). Never SetInputIsEnabled(false). Auto on open / close
    /// restore. Tag [SHOPMUTE].
    /// </summary>
    internal static class SoulShopMute
    {
        public const string LogTag = "[SHOPMUTE]";

        private static bool _muted;
        private static CanvasGroup _cg;
        private static bool _hadCg;
        private static bool _stashInteractable = true;
        private static bool _stashBlocks = true;
        private static bool _addedCg;
        private static GraphicRaycaster _raycaster;
        private static bool _stashRaycasterEnabled = true;
        private static bool _stashedRaycaster;

        public static bool IsMuted => _muted;

        /// <summary>
        /// TL-504/506: idempotent force-enable of Soul Shop WindowCanvas input (ignore latch).
        /// Always sets CG interactable/blocksRaycasts + GraphicRaycaster on — except while
        /// steal is still armed (do not clear mute latch early; 1.0.138 Esc order bug).
        /// </summary>
        public static int ForceEnableShopInput(string reason)
        {
            int ok = 0;
            try
            {
                if (SoulShopConfirmSteal.IsStealArmed)
                {
                    return 0;
                }

                CanvasGroup cg = null;
                GraphicRaycaster gr = null;
                if (_cg != null && !_cg.Equals(null)
                    && _cg.gameObject != null
                    && _cg.gameObject.scene.IsValid())
                {
                    cg = _cg;
                    if (_raycaster != null && !_raycaster.Equals(null))
                        gr = _raycaster;
                }

                if (cg == null)
                {
                    Transform wc = FindSoulShopWindowCanvas();
                    if (wc == null)
                    {
                        Plugin.Log?.LogWarning($"{LogTag} restoreForce FAIL miss=wc reason={reason ?? "?"}");
                        return 0;
                    }

                    cg = wc.GetComponent<CanvasGroup>();
                    if (cg == null)
                        cg = wc.gameObject.AddComponent<CanvasGroup>();
                    gr = wc.GetComponent<GraphicRaycaster>();
                    if (gr == null)
                        gr = wc.GetComponentInChildren<GraphicRaycaster>(true);
                }

                cg.interactable = true;
                cg.blocksRaycasts = true;
                if (gr != null && !gr.Equals(null))
                    gr.enabled = true;

                _muted = false;
                _cg = null;
                _raycaster = null;
                _addedCg = false;
                _hadCg = false;
                _stashedRaycaster = false;
                ok = 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} restoreForce FAIL reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return ok;
        }

        public static void ApplyMute(string reason)
        {
            try
            {
                // Explicit: never touch WindowManager.SetInputIsEnabled.
                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null)
                {
                    return;
                }

                CanvasGroup cg = wc.GetComponent<CanvasGroup>();
                bool added = false;
                if (cg == null)
                {
                    cg = wc.gameObject.AddComponent<CanvasGroup>();
                    added = true;
                }

                if (!_muted)
                {
                    _cg = cg;
                    _hadCg = !added;
                    _addedCg = added;
                    _stashInteractable = cg.interactable;
                    _stashBlocks = cg.blocksRaycasts;

                    GraphicRaycaster gr = wc.GetComponent<GraphicRaycaster>();
                    if (gr == null)
                        gr = wc.GetComponentInChildren<GraphicRaycaster>(true);
                    _raycaster = gr;
                    _stashedRaycaster = gr != null;
                    _stashRaycasterEnabled = gr != null && gr.enabled;

                }
                else
                {
                    _cg = cg;
                }

                cg.interactable = false;
                cg.blocksRaycasts = false;
                if (_raycaster != null && !_raycaster.Equals(null))
                    _raycaster.enabled = false;

                _muted = true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} apply FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        public static void RestoreMute(string reason)
        {
            try
            {
                // TL-504: always force-enable live shop input (no latch early-out).
                ForceEnableShopInput(reason ?? "RestoreMute");

                if (_cg != null && !_cg.Equals(null))
                {
                    if (_addedCg && !_hadCg)
                    {
                        try { UnityEngine.Object.Destroy(_cg); }
                        catch { /* optional */ }
                    }
                }

                _muted = false;
                _cg = null;
                _raycaster = null;
                _addedCg = false;
                _hadCg = false;
                _stashedRaycaster = false;
            }
            catch (Exception ex)
            {
                _muted = false;
                _cg = null;
                _raycaster = null;
                Plugin.Log?.LogWarning(
                    $"{LogTag} restore FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        private static Transform FindSoulShopWindowCanvas()
        {
            try
            {
                Transform tracked = SoulShopConfirmSteal.FindSoulShopWindowCanvas();
                if (tracked != null && !tracked.Equals(null))
                    return tracked;

                Transform cached = SoulShopConfirmSteal.TryGetCachedWindowCanvas();
                if (cached != null)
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
                    Transform wc = FindNamed(c.transform, "WindowCanvas");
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

    }
}
