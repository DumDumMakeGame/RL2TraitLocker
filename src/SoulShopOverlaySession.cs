using System;
using System.Reflection;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// TL-515/517/572/573: single phase owner for picker overlay vs Soul Shop inert/restore.
    /// Shop restore is a 0.4s timer from close start, plus Esc key-release. No settle frames.
    /// Never open-generic Harmony. Tag [SHOPSESSION].
    /// </summary>
    internal static class SoulShopOverlaySession
    {
        public const string LogTag = "[SHOPSESSION]";

        /// <summary>TL-572: shop input returns this many seconds after close start.</summary>
        public const float ShopRestoreDelaySeconds = 0.4f;

        public enum Phase
        {
            Idle = 0,
            Opening = 1,
            Active = 2,
            ClosingTween = 3,
        }

        private static Phase _phase = Phase.Idle;
        private static string _pendingCloseReason = "close";
        private static bool _escClose;
        private static bool _restorePending;
        private static bool _restoreCompleted;
        private static float _closeStartedAt;
        private static MethodInfo _setKeyboardEnabled;
        private static bool _setKeyboardResolved;

        public static Phase Current => _phase;

        /// <summary>Shop input/selection must stay inert until the TL-572 restore.</summary>
        public static bool IsShopInert =>
            _phase == Phase.Opening
            || _phase == Phase.Active
            || _restorePending;

        public static bool IsRestorePending => _restorePending;

        public static void EnterOpening(string reason)
        {
            _phase = Phase.Opening;
            _restorePending = false;
            _restoreCompleted = false;
            SoulShopConfirmSteal.ClearHoldSettle();
            TrySetShopKeyboardEnabled(false, reason ?? "opening");
        }

        public static void EnterActive(string reason)
        {
            _phase = Phase.Active;
            _restorePending = false;
            _restoreCompleted = false;
            SoulShopConfirmSteal.ClearHoldSettle();
        }

        public static void EnterClosingTween(string reason)
        {
            _phase = Phase.ClosingTween;
            _pendingCloseReason = reason ?? "close";
            _escClose = _pendingCloseReason.IndexOf("esc", StringComparison.OrdinalIgnoreCase) >= 0;
            _restorePending = true;
            _restoreCompleted = false;
            try { _closeStartedAt = Time.unscaledTime; }
            catch { _closeStartedAt = 0f; }
            // Keep OnDeselect hold until the 0.4s restore.
            SoulShopConfirmSteal.MarkHoldThroughSettle();
        }

        /// <summary>
        /// Tick from picker Update. Completes one-shot restore at 0.4s from close start
        /// (Esc: also wait Cancel/Esc up).
        /// </summary>
        public static void Tick()
        {
            if (!_restorePending)
            {
                SoulShopConfirmSteal.TickPostCloseEscSwallow();
                return;
            }

            float now = 0f;
            try { now = Time.unscaledTime; }
            catch { /* optional */ }
            if (now - _closeStartedAt < ShopRestoreDelaySeconds)
            {
                SoulShopConfirmSteal.TickPostCloseEscSwallow();
                return;
            }

            // Esc: stay inert while key/Cancel still held (same-press).
            if (_escClose)
            {
                bool escKey = false;
                bool cancelBypass = false;
                try { escKey = Input.GetKey(KeyCode.Escape); }
                catch { /* optional */ }
                try { cancelBypass = SoulShopConfirmSteal.IsWindowCancelHeldBypass(); }
                catch { /* optional */ }
                bool escHeld = escKey || cancelBypass;
                SoulShopConfirmSteal.TickPostCloseEscSwallow();
                if (escHeld)
                    return;
            }
            else
            {
                SoulShopConfirmSteal.TickPostCloseEscSwallow();
            }

            CompleteRestore(_pendingCloseReason);
        }

        /// <summary>One-shot unmute/disarm/PreferBuy/AW. Safe to call twice; second call is a no-op.</summary>
        public static void CompleteRestore(string reason)
        {
            if (_restoreCompleted && !_restorePending)
                return;

            string r = reason ?? _pendingCloseReason ?? "close";
            bool esc = r.IndexOf("esc", StringComparison.OrdinalIgnoreCase) >= 0;


            // TL-517/F-4: clear Esc AW defer so ForceRestore can set ActiveWindow in one shot.
            try
            {
                WindowManagerDummy.ClearActiveWindowDefer();
            }
            catch { /* optional */ }

            try
            {
                SoulShopConfirmSteal.CompleteDeferredShopRestore(r);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} CompleteRestore steal FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }

            try
            {
                TrySetShopKeyboardEnabled(true, r);
            }
            catch { /* optional */ }

            // TL-517/F-4: one-shot AW restore for both PICK and Esc/B (no late TickDeferred duplicate).
            try
            {
                WindowManagerDummy.OnPickerClose(r);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} CompleteRestore AW FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }

            if (esc)
            {
                try
                {
                    WindowManagerDummy.ForceActiveWindowToSoulShop(r);
                }
                catch { /* optional */ }
            }


            _restorePending = false;
            _restoreCompleted = true;
            if (_phase == Phase.ClosingTween)
                _phase = Phase.Idle;
        }

        /// <summary>
        /// TL-517/F-3: force idle on scene unload / reopen abort — fully disarm + unmute.
        /// </summary>
        public static void ForceIdle(string reason)
        {
            try { SoulShopConfirmSteal.AbortOverlaySession(reason ?? "forceIdle"); }
            catch { /* optional */ }
            try { WindowManagerDummy.ClearActiveWindowDefer(); }
            catch { /* optional */ }
            try { TrySetShopKeyboardEnabled(true, reason ?? "forceIdle"); }
            catch { /* optional */ }
            _phase = Phase.Idle;
            _restorePending = false;
            _restoreCompleted = true;
            _pendingCloseReason = "close";
            _escClose = false;
        }

        private static void TrySetShopKeyboardEnabled(bool enabled, string reason)
        {
            try
            {
                if (!_setKeyboardResolved)
                {
                    _setKeyboardResolved = true;
                    // TL-518/F-5: QuietAccess — SetKeyboardEnabled is on BaseOmniUI, not Declared.
                    _setKeyboardEnabled = QuietAccess.Method(
                        typeof(SoulShopOmniUIWindowController), "SetKeyboardEnabled");
                }
                if (_setKeyboardEnabled == null)
                    return;

                SoulShopOmniUIWindowController ctrl = null;
                try
                {
                    ctrl = SoulShopConfirmSteal.TryGetCachedLiveController(requireEnabled: true);

                    SoulShopOmniUIWindowController[] all = ctrl != null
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
                        // TL-518/F-5: active+enabled only — no inactive fallback.
                        if (c.gameObject.activeInHierarchy && c.enabled)
                        {
                            ctrl = c;
                            break;
                        }
                    }
                }
                catch { /* optional */ }

                if (ctrl == null)
                    return;
                _setKeyboardEnabled.Invoke(ctrl, new object[] { enabled });
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} setKeyboardEnabled FAIL reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }
    }
}
