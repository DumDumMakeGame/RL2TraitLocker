using System;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// Keep/re-fire Soul Shop OnOpen blur for picker lifetime (TL-265/251/…).
    /// Auto DriveLiveBehindSoloUnderPicker / HideRestore on picker open/close.
    /// No camera/planeDistance/cullMask rehashes.
    /// Tag [BEHINDSOLO]. Never BaseOmniUI/Blacksmith lifecycle Harmony.
    /// </summary>
    internal static class SoulShopBehindSolo
    {
        public const string LogTag = "[BEHINDSOLO]";
        private static bool _installed;

        // TL-240: saved BehindSolo Canvas sort while picker is open.
        private static bool _behindSortSaved;
        private static int _behindSortOrigOrder;
        private static bool _behindSortOrigOverride;

        // TL-251/265: live BehindSolo (+ Background + Solo_Camera) driven while picker open.
        private static bool _liveBehindDriven;
        private static bool _liveBehindOrigActive;
        private static bool _liveBgOrigActive;
        private static bool _liveBgImgOrigEnabled;
        private static bool _liveBgImgHadComponent;
        private static bool _liveSoloCamSaved;
        private static bool _liveSoloCamOrigActive;
        private static bool _liveSoloCamOrigEnabled;

        // 1.0.150 C1: live refs stored on open.
        private static Transform _cachedSoulWindow;
        private static SoulShopOmniUIWindowController _cachedSoulCtrl;
        private static Transform _cachedBehindSolo;
        private static Transform _cachedSoloCam;

        public static int Install(Harmony harmony)
        {
            if (harmony == null || _installed)
                return _installed ? 1 : 0;
            int n = 0;
            try
            {
                Type win = typeof(SoulShopOmniUIWindowController);
                // TL-513: OnOpen dump prefixes retired — picker drives BehindSolo via DriveLiveBehindSoloUnderPicker.

                // TL-225: after real shop close, restore BehindSolo sort when picker inactive.
                MethodInfo onClose = AccessTools.DeclaredMethod(win, "OnClose")
                    ?? AccessTools.Method(win, "OnClose");
                if (onClose != null && onClose.GetParameters().Length == 0)
                {
                    Type declaring = onClose.DeclaringType;
                    string dn = declaring != null ? declaring.Name : "";
                    if (dn.IndexOf("Blacksmith", StringComparison.OrdinalIgnoreCase) < 0
                        && dn.IndexOf("BaseOmniUI", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        harmony.Patch(
                            onClose,
                            postfix: new HarmonyMethod(
                                typeof(SoulShopBehindSolo),
                                nameof(SoulShopOnClosePostfix)));
                        n++;
                    }
                }
                else
                {
                    Plugin.Log?.LogWarning($"{LogTag} Install OnClose=missing");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install FAIL miss=1 ex={ex.GetType().Name}:{ex.Message}");
            }

            _installed = n > 0;
            return n;
        }

        public static void ClearLiveOpenRefs()
        {
            _cachedSoulWindow = null;
            _cachedSoulCtrl = null;
            _cachedBehindSolo = null;
            _cachedSoloCam = null;
        }

        /// <summary>TL-591: idle warm-up fills BehindSolo and Solo_Camera refs.</summary>
        internal static void WarmColdOpenRefs()
        {
            FindBehindSoloTransform();
            FindSoloCameraTransform();
        }

        private static bool LiveRefOk(Transform t)
        {
            if (t == null || t.Equals(null) || t.gameObject == null)
                return false;
            if (!t.gameObject.scene.IsValid())
                return false;
            if (SoulShopTraitPicker.IsPickerHost(t))
                return false;
            return true;
        }

        private static Transform FindBehindSoloTransform()
        {
            if (LiveRefOk(_cachedBehindSolo))
                return _cachedBehindSolo;

            Transform soul = FindLiveSoulShopWindow();
            Transform wm = FindWindowManagerTransform();
            Transform behind = null;
            if (soul != null)
                behind = FindChildByName(soul, "BehindSoloCanvas");
            if (behind == null && wm != null)
                behind = FindChildByName(wm, "BehindSoloCanvas");
            if (behind != null)
                _cachedBehindSolo = behind;
            return behind;
        }

        private static void SoulShopOnClosePostfix(SoulShopOmniUIWindowController __instance)
        {
            try
            {
                // TL-379: never run OnClose stickyEsc / sort restore while picker owns Esc.
                // Harmony Prefix swallow should skip this; guard anyway if postfix still fires.
                if (SoulShopTraitPicker.IsActive)
                {
                    return;
                }

                // TL-251/265: live BehindSolo hide/restore is picker-close only — do not drive here.
                // TL-240 restore still safe (no-op if picker already restored).
                RestoreBehindSoloSort("SoulShop.OnClose");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} OnClose sticky FAIL miss=1 ex={ex.GetType().Name}:{ex.Message}");
            }

            _ = __instance;
        }

        /// <summary>
        /// TL-265 (+ TL-251): keep/re-fire Soul Shop OnOpen blur while picker is open —
        /// BehindSoloCanvas + Background + Solo_Camera active; sort under picker (TL-240).
        /// Clear/restore only on picker close. Same live objects; no clone.
        /// </summary>
        public static void DriveLiveBehindSoloUnderPicker(GameObject pickerHost, string reason)
        {
            try
            {
                Transform behind = FindBehindSoloTransform();

                if (behind == null || behind.gameObject == null)
                {
                    // Still attempt sort raise (will also miss) for consistent markers.
                    RaiseBehindSoloUnderPicker(pickerHost, reason);
                    EnsureSoloCameraOnForPicker(reason);
                    return;
                }

                Transform bg = FindDirectOrNestedNamed(behind, "Background");
                Image bgImg = bg != null ? bg.GetComponent<Image>() : null;

                if (!_liveBehindDriven)
                {
                    _liveBehindOrigActive = behind.gameObject.activeSelf;
                    _liveBgOrigActive = bg != null && bg.gameObject != null && bg.gameObject.activeSelf;
                    _liveBgImgHadComponent = bgImg != null;
                    _liveBgImgOrigEnabled = bgImg != null && bgImg.enabled;
                    _liveBehindDriven = true;
                }

                // Re-fire OnOpen blur plate: force BehindSolo + Background on.
                if (!behind.gameObject.activeSelf)
                    behind.gameObject.SetActive(true);
                if (bg != null && bg.gameObject != null && !bg.gameObject.activeSelf)
                    bg.gameObject.SetActive(true);
                if (bgImg != null && !bgImg.enabled)
                    bgImg.enabled = true;

                int soloOn = EnsureSoloCameraOnForPicker(reason);

                RaiseBehindSoloUnderPicker(pickerHost, reason);

                _ = behind.GetComponent<Canvas>();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} liveBehind drive FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// TL-265: ensure Solo_Camera matches OnOpen companion (active+enabled) for picker life.
        /// Saves original once for restore on picker close.
        /// </summary>
        private static int EnsureSoloCameraOnForPicker(string reason)
        {
            try
            {
                Transform soloCam = FindSoloCameraTransform();
                if (soloCam == null || soloCam.gameObject == null)
                {
                    return 0;
                }

                var cam = soloCam.GetComponent<Camera>();
                if (!_liveSoloCamSaved)
                {
                    _liveSoloCamOrigActive = soloCam.gameObject.activeSelf;
                    _liveSoloCamOrigEnabled = cam != null && cam.enabled;
                    _liveSoloCamSaved = true;
                }

                if (!soloCam.gameObject.activeSelf)
                    soloCam.gameObject.SetActive(true);
                if (cam != null && !cam.enabled)
                    cam.enabled = true;

                return soloCam.gameObject.activeInHierarchy && cam != null && cam.enabled ? 1 : 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} soloCam ensure FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-265/251/355: on picker close — restore BehindSolo sort (TL-240). TL-355: if Soul
        /// Shop still open, keep BehindSolo/Background/Solo_Camera ON (do not restore to
        /// origActive=0 from a broken pre-picker drive). Full active restore only when shop
        /// already closed. No clone.
        /// </summary>
        public static void HideRestoreLiveBehindSolo(string reason)
        {
            try
            {
                // TL-400: WindowBlur Restore + TL-302 candidate restore + second RestoreDim DROP.
                // RestoreDim runs once in SoulShopTraitPicker.FinishClose only.
                // TL-307 mute is restored earlier in SoulShopTraitPicker.Close (before WMDUMMY).

                RestoreBehindSoloSort(reason);

                bool shopStillOpen = IsLiveSoulShopWindowOpen();

                // TL-355: while shop open, leave Solo_Camera / BehindSolo active (shop OnOpen blur).
                int soloRestored = 0;
                if (!shopStillOpen)
                    soloRestored = RestoreSoloCameraFromPicker(reason);
                else
                {
                    // Drop Solo_Camera stash without flipping it off.
                    _liveSoloCamSaved = false;
                    soloRestored = 0;
                }

                if (!_liveBehindDriven)
                {
                    return;
                }

                Transform behind = FindBehindSoloTransform();

                int behindMiss = behind == null || behind.gameObject == null ? 1 : 0;
                if (behindMiss == 0)
                {
                    bool before = behind.gameObject.activeSelf;

                    if (shopStillOpen)
                    {
                        // TL-355: revert bad hide — keep blur plate on while Soul Shop open.
                        if (!behind.gameObject.activeSelf)
                            behind.gameObject.SetActive(true);
                        Transform bgKeep = FindDirectOrNestedNamed(behind, "Background");
                        if (bgKeep != null && bgKeep.gameObject != null
                            && !bgKeep.gameObject.activeSelf)
                            bgKeep.gameObject.SetActive(true);
                        Image bgImgKeep = bgKeep != null ? bgKeep.GetComponent<Image>() : null;
                        if (bgImgKeep != null && !bgImgKeep.enabled)
                            bgImgKeep.enabled = true;

                    }
                    else
                    {
                        if (behind.gameObject.activeSelf != _liveBehindOrigActive)
                            behind.gameObject.SetActive(_liveBehindOrigActive);

                        Transform bg = FindDirectOrNestedNamed(behind, "Background");
                        if (bg != null && bg.gameObject != null)
                        {
                            if (bg.gameObject.activeSelf != _liveBgOrigActive)
                                bg.gameObject.SetActive(_liveBgOrigActive);
                            Image bgImg = bg.GetComponent<Image>();
                            if (_liveBgImgHadComponent && bgImg != null
                                && bgImg.enabled != _liveBgImgOrigEnabled)
                            {
                                bgImg.enabled = _liveBgImgOrigEnabled;
                            }
                        }

                    }
                }
                _liveBehindDriven = false;
                _liveBehindOrigActive = false;
                _liveBgOrigActive = false;
                _liveBgImgOrigEnabled = false;
                _liveBgImgHadComponent = false;
            }
            catch (Exception ex)
            {
                _liveBehindDriven = false;
                _liveSoloCamSaved = false;
                Plugin.Log?.LogWarning(
                    $"{LogTag} liveBehind hideRestore FAIL miss=1 " +
                    $"reason={reason ?? "?"} ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>TL-355: true when a live (non-picker) Soul Shop window is activeInHierarchy.</summary>
        private static bool IsLiveSoulShopWindowOpen()
        {
            try
            {
                SoulShopOmniUIWindowController cached = _cachedSoulCtrl;
                if (cached != null && !cached.Equals(null) && cached.gameObject != null
                    && cached.gameObject.scene.IsValid()
                    && !SoulShopTraitPicker.IsPickerHost(cached.transform))
                {
                    // Cache the controller, never the open bool (TL-355).
                    return cached.gameObject.activeInHierarchy;
                }

                SoulShopOmniUIWindowController[] all =
                    Resources.FindObjectsOfTypeAll<SoulShopOmniUIWindowController>();
                for (int i = 0; i < all.Length; i++)
                {
                    SoulShopOmniUIWindowController c = all[i];
                    if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(c.transform))
                        continue;
                    if (c.gameObject.activeInHierarchy)
                    {
                        _cachedSoulCtrl = c;
                        _cachedSoulWindow = c.transform;
                        return true;
                    }
                }
            }
            catch
            {
                // optional
            }
            return false;
        }

        private static int RestoreSoloCameraFromPicker(string reason)
        {
            if (!_liveSoloCamSaved)
                return 0;
            try
            {
                Transform soloCam = FindSoloCameraTransform();
                int restored = 0;
                if (soloCam != null && soloCam.gameObject != null)
                {
                    if (soloCam.gameObject.activeSelf != _liveSoloCamOrigActive)
                        soloCam.gameObject.SetActive(_liveSoloCamOrigActive);
                    var cam = soloCam.GetComponent<Camera>();
                    if (cam != null && cam.enabled != _liveSoloCamOrigEnabled)
                        cam.enabled = _liveSoloCamOrigEnabled;
                    restored = 1;
                }
                _liveSoloCamSaved = false;
                _liveSoloCamOrigActive = false;
                _liveSoloCamOrigEnabled = false;
                return restored;
            }
            catch
            {
                _liveSoloCamSaved = false;
                return 0;
            }
        }

        /// <summary>
        /// TL-240: while picker open, set BehindSoloCanvas sortingOrder above Soul Shop
        /// WindowCanvas but under the picker host canvas. Saves original sort once; restore
        /// on close. Prefer this over force-off for keeping blur under the picker.
        /// </summary>
        public static void RaiseBehindSoloUnderPicker(GameObject pickerHost, string reason)
        {
            try
            {
                Transform soul = FindLiveSoulShopWindow();
                Transform wm = FindWindowManagerTransform();
                Transform behind = null;
                if (soul != null)
                    behind = FindChildByName(soul, "BehindSoloCanvas");
                if (behind == null && wm != null)
                    behind = FindChildByName(wm, "BehindSoloCanvas");

                if (behind == null || behind.gameObject == null)
                {
                    return;
                }

                Canvas behindCanvas = behind.GetComponent<Canvas>();
                if (behindCanvas == null)
                {
                    return;
                }

                int shopSort = 0;
                if (soul != null)
                {
                    Transform wc = FindChildByName(soul, "WindowCanvas");
                    Canvas shopCanvas = null;
                    if (wc != null)
                        shopCanvas = wc.GetComponent<Canvas>();
                    if (shopCanvas == null)
                        shopCanvas = soul.GetComponentInParent<Canvas>();
                    if (shopCanvas != null)
                    {
                        shopSort = shopCanvas.sortingOrder;
                    }
                }

                int pickerSort = 5000;
                if (pickerHost != null && !pickerHost.Equals(null))
                {
                    Canvas pickerCanvas = pickerHost.GetComponent<Canvas>();
                    if (pickerCanvas == null)
                        pickerCanvas = pickerHost.GetComponentInChildren<Canvas>(true);
                    if (pickerCanvas != null)
                    {
                        pickerSort = pickerCanvas.sortingOrder;
                    }
                }

                if (!_behindSortSaved)
                {
                    _behindSortOrigOrder = behindCanvas.sortingOrder;
                    _behindSortOrigOverride = behindCanvas.overrideSorting;
                    _behindSortSaved = true;
                }

                // Sandwich: shopSort < behind < pickerSort.
                int want = pickerSort - 1;
                if (want <= shopSort)
                    want = shopSort + 1;
                if (want >= pickerSort && pickerSort > shopSort + 1)
                    want = pickerSort - 1;
                if (want == pickerSort)
                    want = pickerSort - 1;

                behindCanvas.overrideSorting = true;
                behindCanvas.sortingOrder = want;

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} behindSoloSort raise FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// TL-240: restore BehindSoloCanvas sortingOrder / overrideSorting saved on raise.
        /// Safe to call when nothing was saved.
        /// </summary>
        public static void RestoreBehindSoloSort(string reason)
        {
            if (!_behindSortSaved)
            {
                return;
            }

            try
            {
                Transform soul = FindLiveSoulShopWindow();
                Transform wm = FindWindowManagerTransform();
                Transform behind = null;
                if (soul != null)
                    behind = FindChildByName(soul, "BehindSoloCanvas");
                if (behind == null && wm != null)
                    behind = FindChildByName(wm, "BehindSoloCanvas");

                if (behind == null || behind.gameObject == null)
                {
                    _behindSortSaved = false;
                    return;
                }

                Canvas behindCanvas = behind.GetComponent<Canvas>();
                if (behindCanvas == null)
                {
                    _behindSortSaved = false;
                    return;
                }

                int before = behindCanvas.sortingOrder;
                bool beforeOv = behindCanvas.overrideSorting;
                behindCanvas.sortingOrder = _behindSortOrigOrder;
                behindCanvas.overrideSorting = _behindSortOrigOverride;
                _behindSortSaved = false;
            }
            catch (Exception ex)
            {
                _behindSortSaved = false;
                Plugin.Log?.LogWarning(
                    $"{LogTag} behindSoloSort restore FAIL miss=1 reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        private static Transform FindSoloCameraTransform()
        {
            if (LiveRefOk(_cachedSoloCam))
                return _cachedSoloCam;

            try
            {
                Camera[] cams = Resources.FindObjectsOfTypeAll<Camera>();
                for (int i = 0; i < cams.Length; i++)
                {
                    Camera cam = cams[i];
                    if (cam == null || cam.gameObject == null || !cam.gameObject.scene.IsValid())
                        continue;
                    string n = cam.gameObject.name ?? "";
                    if (string.Equals(n, "Solo_Camera", StringComparison.Ordinal)
                        || n.IndexOf("Solo_Camera", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _cachedSoloCam = cam.transform;
                        return _cachedSoloCam;
                    }
                }
            }
            catch
            {
                // fall through
            }

            try
            {
                var go = GameObject.Find("Solo_Camera");
                if (go != null)
                {
                    _cachedSoloCam = go.transform;
                    return _cachedSoloCam;
                }
            }
            catch
            {
                // optional
            }

            return null;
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

        private static Transform FindDirectOrNestedNamed(Transform parent, string name)
        {
            if (parent == null)
                return null;
            Transform direct = parent.Find(name);
            if (direct != null)
                return direct;
            return FindChildByName(parent, name);
        }

        private static Transform FindWindowManagerTransform()
        {
            try
            {
                Component wm = WindowManagerLookup.FindWmInstance();
                if (wm != null)
                    return wm.transform;
            }
            catch
            {
                // optional
            }

            try
            {
                Type wmType = WindowManagerLookup.ResolveWmType();
                if (wmType == null)
                    return null;
                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(wmType);
                for (int i = 0; i < all.Length; i++)
                {
                    var c = all[i] as Component;
                    if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                        continue;
                    return c.transform;
                }
            }
            catch
            {
                // optional
            }

            return null;
        }

        private static Transform FindLiveSoulShopWindow()
        {
            try
            {
                if (LiveRefOk(_cachedSoulWindow)
                    && _cachedSoulWindow.gameObject.activeInHierarchy)
                    return _cachedSoulWindow;

                SoulShopOmniUIWindowController open = SoulShopConfirmSteal.OpenShop;
                if (open != null && !open.Equals(null) && open.gameObject != null
                    && open.gameObject.scene.IsValid()
                    && !SoulShopTraitPicker.IsPickerHost(open.transform)
                    && open.gameObject.activeInHierarchy)
                {
                    _cachedSoulCtrl = open;
                    _cachedSoulWindow = open.transform;
                    return open.transform;
                }

                SoulShopOmniUIWindowController[] all =
                    Resources.FindObjectsOfTypeAll<SoulShopOmniUIWindowController>();
                Transform bestInactive = null;
                SoulShopOmniUIWindowController bestInactiveCtrl = null;
                for (int i = 0; i < all.Length; i++)
                {
                    SoulShopOmniUIWindowController c = all[i];
                    if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(c.transform))
                        continue;
                    if (c.gameObject.activeInHierarchy)
                    {
                        _cachedSoulCtrl = c;
                        _cachedSoulWindow = c.transform;
                        return c.transform;
                    }
                    if (bestInactive == null)
                    {
                        bestInactive = c.transform;
                        bestInactiveCtrl = c;
                    }
                }
                if (bestInactive != null)
                {
                    _cachedSoulCtrl = bestInactiveCtrl;
                    _cachedSoulWindow = bestInactive;
                }
                return bestInactive;
            }
            catch
            {
                return null;
            }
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
