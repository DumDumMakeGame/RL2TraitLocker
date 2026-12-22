using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RL_Windows;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.90.1 TL-203: stripped window-controller dummy for ActiveWindow exclusivity while
    /// the independent-Canvas picker is open. Prefer PlayerCardWindowController clone stripped
    /// of UI; else SoulShop WC stripped. On picker open: SetActiveWindow(dummy) only —
    /// do NOT call SetInputIsEnabled(false) (that parks all WM UI and kills picker mouse/keys;
    /// ESC still works via direct Input poll). On close restore prior ActiveWindow.
    /// Tag [WMDUMMY]. No BaseOmniUI / Blacksmith lifecycle Harmony.
    /// </summary>
    internal static class WindowManagerDummy
    {
        public const string LogTag = "[WMDUMMY]";
        public const string DummyRootName = "TL_WmDummy";

        private static GameObject _dummyGo;
        private static Component _dummyCtrl;
        private static object _priorActive;
        private static bool _held;
        private static string _sourceKind = "";
        private static bool _inputParked;
        private static bool _priorInputEnabled = true;

        // TL-504: Esc close defers ActiveWindow restore until Escape released.
        private static bool _awDeferPending;
        private static string _awDeferReason = "";
        private static int _awDeferUntilFrame = -1;

        public static bool IsHeld => _held;
        public static bool IsActiveWindowDeferPending => _awDeferPending;
        /// <summary>
        /// Ensure dummy exists, capture prior ActiveWindow, try SetActiveWindow / assign.
        /// 1.0.90.1: leaves SetInputIsEnabled alone (inputPark=0) so picker EventSystem works.
        /// </summary>
        public static void OnPickerOpen(string reason)
        {
            try
            {
                if (!EnsureDummy(out string ensureDetail))
                {
                    Plugin.Log?.LogWarning(
                        $"{LogTag} open FAIL reason={reason} ensure={ensureDetail}");
                    return;
                }

                Type wmType = WindowManagerLookup.ResolveWmType();
                Component wm = WindowManagerLookup.FindWmInstance(wmType);
                if (wm == null || wmType == null)
                {
                    Plugin.Log?.LogWarning(
                        $"{LogTag} open FAIL reason={reason} wm=null ensure={ensureDetail}");
                    return;
                }

                // TL-517/F-2: do not overwrite _priorActive with dummy when already held.
                object cur = ReadActiveWindow(wm, wmType);
                if (!(_held && _dummyCtrl != null && ReferenceEquals(cur, _dummyCtrl)))
                    _priorActive = cur;
                string setDetail;
                bool ok = TrySetActiveWindow(wm, wmType, _dummyCtrl, out setDetail);
                _held = ok;

                // 1.0.90.1 TL-203: do NOT park global SetInputIsEnabled — AW exclusivity only.
                _inputParked = false;
                CaptureInputEnabled(wm, wmType);

                if (!ok)
                    Plugin.Log?.LogWarning($"{LogTag} open FAIL reason={reason} set={setDetail}");

            }
            catch (Exception ex)
            {
                Exception root = ex.GetBaseException() ?? ex;
                Plugin.Log?.LogWarning(
                    $"{LogTag} open EX reason={reason} {root.GetType().Name}:{root.Message}");
            }
        }

        /// <summary>
        /// TL-504: Esc-only — keep dummy ActiveWindow until Escape is released (+1 frame).
        /// </summary>
        public static void DeferActiveWindowRestore(string reason)
        {
            _awDeferPending = true;
            _awDeferReason = reason ?? "esc";
            _awDeferUntilFrame = -1;
        }

        /// <summary>TL-517: drop Esc AW defer (one-shot CompleteRestore / ForceIdle / reopen).</summary>
        public static void ClearActiveWindowDefer()
        {
            _awDeferPending = false;
            _awDeferUntilFrame = -1;
            _awDeferReason = "";
        }

        /// <summary>
        /// TL-504/506: while defer pending, wait for Escape/B up + Disarm (!armed) + not mid
        /// closeAnim, then +1 frame, then force AW to Soul Shop. Keep dummy AW through Disarm
        /// even if Escape already up (1.0.138 bug: awRestoreLate mid-anim while armed=1).
        /// Returns true when a deferred restore completed this tick.
        /// </summary>
        public static bool TickDeferredActiveWindowRestore()
        {
            if (!_awDeferPending)
                return false;
            try
            {
                bool escHeld = false;
                try
                {
                    // TL-518/F-4: also wait on gamepad B (Window_Cancel), not Escape alone.
                    escHeld = UnityEngine.Input.GetKey(KeyCode.Escape)
                        || SoulShopConfirmSteal.IsWindowCancelHeldBypass();
                }
                catch { /* optional */ }

                // TL-506/572: never restore AW while steal still armed or shop restore still pending.
                // Visual close may still be running after the 0.4s shop restore.
                bool armed = SoulShopConfirmSteal.IsStealArmed;
                if (escHeld || armed || SoulShopOverlaySession.IsShopInert)
                {
                    _awDeferUntilFrame = -1;
                    return false;
                }

                if (_awDeferUntilFrame < 0)
                {
                    _awDeferUntilFrame = Time.frameCount + 1;
                    return false;
                }

                if (Time.frameCount <= _awDeferUntilFrame)
                    return false;

                string r = _awDeferReason;
                _awDeferPending = false;
                _awDeferUntilFrame = -1;
                CompleteActiveWindowRestore(r + ".awRestoreLate");
                ForceActiveWindowToSoulShop(r + ".awRestoreLate");
                return true;
            }
            catch (Exception ex)
            {
                _awDeferPending = false;
                _awDeferUntilFrame = -1;
                Plugin.Log?.LogWarning(
                    $"{LogTag} awDefer FAIL ex={ex.GetType().Name}:{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// TL-504: set WM ActiveWindow to the live Soul Shop controller (idempotent).
        /// </summary>
        public static int ForceActiveWindowToSoulShop(string reason)
        {
            try
            {
                Type wmType = WindowManagerLookup.ResolveWmType();
                Component wm = WindowManagerLookup.FindWmInstance(wmType);
                if (wm == null || wmType == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} restoreForce FAIL miss=wm reason={reason ?? "?"}");
                    return 0;
                }

                SoulShopOmniUIWindowController shop = null;
                try
                {
                    shop = SoulShopConfirmSteal.TryGetCachedLiveController(requireEnabled: false);

                    SoulShopOmniUIWindowController[] all = shop != null
                        ? null
                        : Resources.FindObjectsOfTypeAll<SoulShopOmniUIWindowController>();
                    if (all == null)
                        all = new SoulShopOmniUIWindowController[0];
                    for (int i = 0; i < all.Length; i++)
                    {
                        SoulShopOmniUIWindowController c = all[i];
                        if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                            continue;
                        if (SoulShopTraitPicker.IsPickerHost(c.transform))
                            continue;
                        if (c.gameObject.activeInHierarchy)
                        {
                            shop = c;
                            break;
                        }
                        if (shop == null)
                            shop = c;
                    }
                }
                catch { /* optional */ }

                if (shop == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} restoreForce FAIL miss=shop reason={reason ?? "?"}");
                    return 0;
                }

                string setDetail;
                bool ok = TrySetActiveWindow(wm, wmType, shop, out setDetail);
                if (!ok)
                    Plugin.Log?.LogWarning($"{LogTag} restoreForce FAIL reason={reason ?? "?"} set={setDetail}");
                return ok ? 1 : 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} restoreForce AW FAIL reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>Restore prior ActiveWindow; keep dummy GO for reuse. No input restore (never parked).</summary>
        public static void OnPickerClose(string reason)
        {
            CompleteActiveWindowRestore(reason ?? "close");
        }

        private static void CompleteActiveWindowRestore(string reason)
        {
            try
            {
                Type wmType = WindowManagerLookup.ResolveWmType();
                Component wm = WindowManagerLookup.FindWmInstance(wmType);
                if (wm == null || wmType == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} close FAIL reason={reason} wm=null");
                    _held = false;
                    _priorActive = null;
                    _inputParked = false;
                    return;
                }

                string setDetail = "skipped";
                bool ok = true;
                // Prefer live Soul Shop over stashed prior (may be stale after Esc).
                if (_held || _priorActive != null)
                    ok = TrySetActiveWindow(wm, wmType, _priorActive as Component, out setDetail);

                string inputDetail = "skipped=noPark";
                if (_inputParked)
                    TrySetInputIsEnabled(wm, wmType, _priorInputEnabled, out inputDetail);

                if (!ok)
                    Plugin.Log?.LogWarning($"{LogTag} close FAIL reason={reason} set={setDetail}");
            }
            catch (Exception ex)
            {
                Exception root = ex.GetBaseException() ?? ex;
                Plugin.Log?.LogWarning(
                    $"{LogTag} close EX reason={reason} {root.GetType().Name}:{root.Message}");
            }
            finally
            {
                _held = false;
                _priorActive = null;
                _inputParked = false;
                _priorInputEnabled = true;
            }
        }

        public static void DestroyDummy()
        {
            try
            {
                if (_dummyGo != null && !_dummyGo.Equals(null))
                    UnityEngine.Object.Destroy(_dummyGo);
            }
            catch
            {
                // ignore
            }
            _dummyGo = null;
            _dummyCtrl = null;
            _priorActive = null;
            _held = false;
            _sourceKind = "";
            _inputParked = false;
            _priorInputEnabled = true;
            ClearActiveWindowDefer();
        }

        private static void CaptureInputEnabled(Component wm, Type wmType)
        {
            try
            {
                MethodInfo get = QuietAccess.DeclaredMethod(wmType, "GetInputIsEnabled")
                    ?? QuietAccess.Method(wmType, "GetInputIsEnabled");
                if (get != null && get.GetParameters().Length == 0)
                {
                    object v = get.Invoke(wm, null);
                    if (v is bool b)
                        _priorInputEnabled = b;
                }
            }
            catch
            {
                // keep default prior
            }
        }

        /// <summary>
        /// Best-guess SetInputIsEnabled(bool). Captures prior via GetInputIsEnabled when present.
        /// Kept for close restore of any legacy park; 1.0.90.1 open path does not call this.
        /// </summary>
        private static bool TrySetInputIsEnabled(
            Component wm, Type wmType, bool enabled, out string detail)
        {
            detail = "";
            if (wm == null || wmType == null)
            {
                detail = "wm=null";
                return false;
            }

            CaptureInputEnabled(wm, wmType);

            MethodInfo set = AccessTools.DeclaredMethod(wmType, "SetInputIsEnabled")
                ?? AccessTools.Method(wmType, "SetInputIsEnabled");
            if (set == null)
            {
                detail = "SetInputIsEnabled=missing";
                return false;
            }

            ParameterInfo[] ps = set.GetParameters();
            if (ps.Length != 1 || ps[0].ParameterType != typeof(bool))
            {
                detail = "SetInputIsEnabled arity/type mismatch";
                return false;
            }

            try
            {
                set.Invoke(wm, new object[] { enabled });
                detail = "SetInputIsEnabled=" + (enabled ? "1" : "0")
                    + " prior=" + (_priorInputEnabled ? "1" : "0");
                return true;
            }
            catch (Exception ex)
            {
                Exception root = ex.GetBaseException() ?? ex;
                detail = "err:" + root.GetType().Name + ":" + root.Message;
                return false;
            }
        }

        public static bool EnsureDummy(out string detail)
        {
            detail = "";
            if (_dummyGo != null && !_dummyGo.Equals(null)
                && _dummyCtrl != null && !_dummyCtrl.Equals(null))
            {
                detail = "reuse=1 src=" + _sourceKind;
                return true;
            }

            DestroyDummy();

            // Prefer PlayerCardWindowController clone stripped of UI.
            if (TryCloneStripped("PlayerCardWindowController", "PlayerCard", out detail))
            {
                _sourceKind = "PlayerCardWC";
                return true;
            }

            string pcFail = detail;
            if (TryCloneStripped("SoulShopOmniUIWindowController", "SoulShop", out detail))
            {
                _sourceKind = "SoulShopWC";
                detail = "fallbackSoul afterPc={" + pcFail + "} " + detail;
                return true;
            }

            detail = "noSource pc={" + pcFail + "} soul={" + detail + "}";
            return false;
        }

        private static bool TryCloneStripped(string typeName, string nameHint, out string detail)
        {
            detail = "";
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                if (t == null)
                {
                    detail = "typeMissing=" + typeName;
                    return false;
                }

                Component src = FindSourceController(t, nameHint);
                if (src == null)
                {
                    detail = "srcMissing=" + typeName;
                    return false;
                }

                Transform wmParent = null;
                Component wm = WindowManagerLookup.FindWmInstance();
                if (wm != null)
                    wmParent = wm.transform;

                GameObject clone = UnityEngine.Object.Instantiate(src.gameObject);
                clone.name = DummyRootName;
                if (wmParent != null)
                    clone.transform.SetParent(wmParent, false);
                else if (src.transform.parent != null)
                    clone.transform.SetParent(src.transform.parent, false);

                // Strip UI / visuals — keep only the window-controller (+ Transform).
                StripUiKeepController(clone, t, out int stripped, out int kept);

                Component ctrl = clone.GetComponent(t);
                if (ctrl == null)
                    ctrl = clone.GetComponentInChildren(t, true);
                if (ctrl == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    detail = "ctrlLostAfterStrip type=" + typeName;
                    return false;
                }

                // Keep inactive — dummy is for WM ActiveWindow identity, not a visible window.
                clone.SetActive(false);

                _dummyGo = clone;
                _dummyCtrl = ctrl;
                detail =
                    $"cloned={typeName} from={src.gameObject.name} stripped={stripped} kept={kept} " +
                    $"parent={(wmParent != null ? wmParent.name : "none")}";
                return true;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        private static Component FindSourceController(Type t, string nameHint)
        {
            try
            {
                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(t);
                Component bestInactive = null;
                Component bestActive = null;
                for (int i = 0; i < all.Length; i++)
                {
                    var c = all[i] as Component;
                    if (c == null || c.Equals(null) || c.gameObject == null)
                        continue;
                    if (!c.gameObject.scene.IsValid())
                        continue;
                    string n = c.gameObject.name ?? "";
                    if (string.Equals(n, DummyRootName, StringComparison.Ordinal))
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(c.transform))
                        continue;
                    if (!c.gameObject.activeInHierarchy)
                    {
                        if (bestInactive == null
                            || (!string.IsNullOrEmpty(nameHint)
                                && n.IndexOf(nameHint, StringComparison.OrdinalIgnoreCase) >= 0))
                            bestInactive = c;
                    }
                    else if (bestActive == null)
                    {
                        bestActive = c;
                    }
                }
                // Prefer inactive template so we do not clone a live open shop/card mid-use.
                return bestInactive ?? bestActive;
            }
            catch
            {
                return null;
            }
        }

        private static void StripUiKeepController(
            GameObject root, Type keepType, out int stripped, out int kept)
        {
            stripped = 0;
            kept = 0;
            if (root == null)
                return;

            // Destroy child GameObjects (UI tree) first.
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child == null)
                    continue;
                UnityEngine.Object.Destroy(child.gameObject);
                stripped++;
            }

            // Strip non-essential components on the root; keep Transform + keepType (+ behaviours
            // required by Unity). Destroy Canvas/Graphic/CanvasGroup/etc.
            Component[] comps = root.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null || c.Equals(null))
                    continue;
                Type ct = c.GetType();
                if (ct == typeof(Transform) || ct == typeof(RectTransform))
                {
                    kept++;
                    continue;
                }
                if (keepType.IsAssignableFrom(ct))
                {
                    kept++;
                    continue;
                }
                // Drop UI / canvas / graphic / audio / animator noise.
                string tn = ct.Name ?? "";
                if (tn.IndexOf("Canvas", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Graphic", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Image", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Text", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Button", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Scroll", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Layout", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Animator", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Audio", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("OmniUI", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("Event", StringComparison.Ordinal) >= 0)
                {
                    UnityEngine.Object.Destroy(c);
                    stripped++;
                    continue;
                }
                // Leave other unknown components (safer than stripping WindowController base state).
                kept++;
            }
        }

        private static object ReadActiveWindow(Component wm, Type wmType)
        {
            try
            {
                return WindowManager.ActiveWindow;
            }
            catch
            {
                // ignore
            }
            return null;
        }

        /// <summary>
        /// TL-590: ActiveWindow is read-only and returns the last OpenWindows entry.
        /// Poke that public list. Keep the prior missing-member detail strings.
        /// Never calls BaseOmniUI/Blacksmith lifecycle.
        /// </summary>
        private static bool TrySetActiveWindow(
            Component wm, Type wmType, Component ctrl, out string detail)
        {
            detail = "";
            var attempts = new System.Text.StringBuilder();
            attempts.Append("SetActiveWindow=missing;");
            attempts.Append("set_ActiveWindow=missing;");
            attempts.Append("field=missing;");

            try
            {
                List<WindowController> list = WindowManager.OpenWindows;
                if (list == null)
                {
                    attempts.Append("m_openWindows=missing;");
                    detail = attempts.ToString();
                    return false;
                }

                // Always drop our dummy from the stack first (open + restore).
                if (_dummyCtrl != null && !_dummyCtrl.Equals(null))
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        if (ReferenceEquals(list[i], _dummyCtrl))
                            list.RemoveAt(i);
                    }
                }

                if (ctrl != null && !ctrl.Equals(null))
                {
                    WindowController wc = ctrl as WindowController;
                    if (wc == null)
                    {
                        attempts.Append("m_openWindows=notWindowController;");
                        detail = attempts.ToString();
                        return false;
                    }
                    bool present = false;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (ReferenceEquals(list[i], wc))
                        {
                            present = true;
                            break;
                        }
                    }
                    if (!present)
                        list.Add(wc);
                    // Move to end for "top of stack" guess.
                    if (list.Count > 0 && !ReferenceEquals(list[list.Count - 1], wc))
                    {
                        list.Remove(wc);
                        list.Add(wc);
                    }
                    attempts.Append("m_openWindows.append=ok count=")
                        .Append(list.Count).Append(';');
                }
                else
                {
                    attempts.Append("m_openWindows.removeDummy=ok count=")
                        .Append(list.Count).Append(';');
                }
                detail = attempts.ToString();
                return true;
            }
            catch (Exception ex)
            {
                Exception root = ex.GetBaseException() ?? ex;
                attempts.Append("m_openWindows=err:").Append(root.GetType().Name).Append(';');
                detail = attempts.ToString();
                return false;
            }
        }

        private static string FormatCtrl(object v)
        {
            if (v == null)
                return "null";
            if (v is UnityEngine.Object uo)
            {
                if (uo.Equals(null))
                    return "null";
                return uo.GetType().Name + ":" + (uo.name ?? "?");
            }
            return v.GetType().Name;
        }
    }
}
