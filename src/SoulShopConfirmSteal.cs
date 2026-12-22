using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.120 (+ TL-318/328/339/350/357/359/364/372/373/379/385/390/391): Harmony-prefix Soul
    /// Shop OmniUI OnSelect / OnConfirm / OnDeselect + WM + concrete/closed-instance SoulShop
    /// vertical + SelectedEntryIndex mover + Esc → no-op while steal armed. TL-390: stash Buy/
    /// SELECT (not Entry) before mute/WMDUMMY; restore on Disarm. TL-391: keep Selected via
    /// OnDeselect hold — visualPin (TL-384/FB-013) retired. TL-385 keepers. TL-372 Prefix mute
    /// only. TL-373 shared DisarmStealAndRestoreShop. TL-379 OnClose swallow.
    /// TL-500: post-Esc-close Cancel swallow through Disarm + one frame (same-press Esc).
    /// TL-509: Rewired Window_Cancel suppress while armed/active/postCloseEsc (TL-508 retired).
    /// TL-512: Prefix-block closed OnCancelInputHandler / OnCancelButtonJustPressed (event path).
    /// Never SetInputIsEnabled(false). Never BaseOmniUI lifecycle Harmony. Tag [SHOPSTEAL].
    /// </summary>
    internal static class SoulShopConfirmSteal
    {
        public const string LogTag = "[SHOPSTEAL]";
        private static bool _installed;
        private static bool _stealArmed;
        private static int _stashSelectedEntryIndex = -1;
        private static bool _stashedSelectedEntryIndex;
        private static int _quietFreezeFrames;
        private const int QuietFreezeSoftParkFrames = 30;
        /// <summary>TL-364: allow our park/freeze reflection writes through steal-gated setter prefix.</summary>
        private static bool _allowSelectedEntryWrite;

        // TL-385/390: stash shop EventSystem Buy/SELECT GO while steal armed.
        private static GameObject _stashShopEsSelected;
        private static bool _stashedShopEsSelected;
        /// <summary>TL-391: hold shop Selected by blocking OnDeselect (no visualPin).</summary>
        private static bool _holdShopSelectedVisual;
        /// <summary>TL-439: keep hold through post-close Choose/Entry UpdateState settle.</summary>
        private static bool _holdSettlePending;
        /// <summary>
        /// TL-457: pre-open stash/hold (PointerDown on SELECT, open FAIL) with no picker.
        /// Released after this many idle frames so shop OnDeselect is not blocked forever.
        /// </summary>
        private const int StaleHoldFrames = 10;
        private static int _staleHoldFrames;

        // TL-500: Esc that closed the picker must not reach Soul Shop / WM after Disarm.
        private static bool _postCloseEscSwallow;
        private static int _postCloseEscUntilFrame = -1;
        // TL-509: Rewired Window_Cancel suppress (input-level; no map toggles).
        public const string WindowCancelAction = "Window_Cancel";
        private static bool _cancelSuppressBypass;
        private static MethodInfo _rwGetButton;
        private static MethodInfo _rwGetButtonDown;
        private static object _rwPlayer0;
        private static SoulShopOmniUIWindowController _liveCtrlCache;
        /// <summary>TL-588: open Soul Shop set by OnOpen. Null when the shop is closed.</summary>
        internal static SoulShopOmniUIWindowController OpenShop;
        private static SoulShopOmniUIWindowController _windowCanvasCtrl;
        private static Transform _windowCanvasCache;

        // TL-328: stash/restore Soul Shop Scrollbar navigation modes.
        private static readonly List<Scrollbar> _stashShopBars = new List<Scrollbar>(4);
        private static readonly List<Navigation.Mode> _stashShopBarNavModes =
            new List<Navigation.Mode>(4);
        private static bool _stashedShopBarNav;

        // TL-339: stash/restore Soul Shop ScrollRect scrollability + locked position.
        private static readonly List<ScrollRect> _stashShopScrollRects = new List<ScrollRect>(4);
        private static readonly List<bool> _stashShopSrVertical = new List<bool>(4);
        private static readonly List<bool> _stashShopSrHorizontal = new List<bool>(4);
        private static readonly List<bool> _stashShopSrEnabled = new List<bool>(4);
        private static readonly List<float> _stashShopSrNormPos = new List<float>(4);
        private static bool _stashedShopScrollRect;

        // TL-346: SoulShopOmniUI_Window OmniUI Behaviour.enabled mute (not SetActive).
        private static readonly List<Behaviour> _stashWindowBehaviours = new List<Behaviour>(8);
        private static readonly List<bool> _stashWindowBehaviourEnabled = new List<bool>(8);
        private static bool _windowBehaviourMuted;

        public static bool IsStealArmed => _stealArmed;

        /// <summary>
        /// TL-500: true while the Esc/Cancel that closed the picker is still swallowed
        /// (close/disarm window + one frame after Disarm, and while Escape stays held).
        /// </summary>
        public static bool IsPostCloseEscSwallow => _postCloseEscSwallow;

        /// <summary>
        /// TL-509: true while Rewired Window_Cancel should return false to the game
        /// (steal armed / picker active / postCloseEsc), except TraitLocker bypass reads.
        /// </summary>
        public static bool IsWindowCancelSuppressed =>
            (_stealArmed || SoulShopTraitPicker.IsActive || _postCloseEscSwallow)
            && !_cancelSuppressBypass;

        /// <summary>
        /// TL-346: true while SoulShop window OmniUI Behaviour(s) are enabled=false.
        /// Close-swallow uses this to ignore OnDisable→Close without closing the picker.
        /// </summary>
        public static bool IsWindowBehaviourMuted => _windowBehaviourMuted;

        /// <summary>
        /// TL-500: arm when picker Close reason is Esc (not PICK/Enter). Steal Prefix still
        /// covers the armed window; this extends swallow past Disarm.
        /// </summary>
        public static void ArmPostCloseEscSwallow(string reason)
        {
            _postCloseEscSwallow = true;
            _postCloseEscUntilFrame = -1;
            _ = reason;
        }

        /// <summary>
        /// TL-500: call after Disarm on Esc close — keep swallow through this frame + next.
        /// </summary>
        public static void MarkPostCloseEscDisarmed()
        {
            if (!_postCloseEscSwallow)
                return;
            try
            {
                _postCloseEscUntilFrame = Time.frameCount + 1;
            }
            catch
            {
                _postCloseEscUntilFrame = 0;
            }
        }

        /// <summary>
        /// TL-500/504: clear swallow after Escape release; complete deferred AW + force-restore.
        /// Call from picker Tick (runs even when host destroyed).
        /// </summary>
        public static void TickPostCloseEscSwallow()
        {
            // TL-504: deferred ActiveWindow restore (Esc path) — may complete without swallow.
            bool awDone = false;
            try
            {
                awDone = WindowManagerDummy.TickDeferredActiveWindowRestore();
            }
            catch { /* optional */ }

            // TL-506: awDone only after Disarm; ForceRestore safe (armed=0).
            if (awDone)
            {
                ForceRestoreShopInput("esc.awRestoreLate");
            }

            if (!_postCloseEscSwallow)
                return;
            try
            {
                bool escHeld = false;
                try
                {
                    escHeld = Input.GetKey(KeyCode.Escape)
                        || IsWindowCancelHeldBypass();
                }
                catch
                {
                    /* optional */
                }

                // Still in close anim / pre-Disarm — keep swallowing.
                if (_postCloseEscUntilFrame < 0)
                    return;

                int frame = Time.frameCount;
                if (frame <= _postCloseEscUntilFrame || escHeld)
                    return;

                _postCloseEscSwallow = false;
                _postCloseEscUntilFrame = -1;
            }
            catch
            {
                _postCloseEscSwallow = false;
                _postCloseEscUntilFrame = -1;
            }
        }

        /// <summary>
        /// TL-504/506: unconditional idempotent shop input restore (every close). Ignores latches.
        /// Forces CG/raycaster, heals window Behaviours, AW→SoulShop. No EventSystem write.
        /// Skips ForceEnable / heal / AW while steal still armed (keep dummy mute intact).
        /// </summary>
        public static void ForceRestoreShopInput(string reason)
        {
            string r = reason ?? "?";
            if (_stealArmed)
            {
                return;
            }

            try
            {
                SoulShopMute.ForceEnableShopInput(r); 
            }
            catch { /* optional */ }
            try
            {
                ForceHealSoulShopWindowBehaviours(r); 
            }
            catch { /* optional */ }
            try
            {
                // TL-508: mute left scrollbar.interactable=false; force true after heal.
                ForceShopScrollbarInteractable(r);
            }
            catch { /* optional */ }
            try
            {
                TryForceShopControllerInputEnabled(r);
            }
            catch { /* optional */ }
            try
            {
                // Skip AW force while Esc defer still holding dummy (AW restored on defer clear).
                if (!WindowManagerDummy.IsActiveWindowDeferPending)
                {
                    WindowManagerDummy.ForceActiveWindowToSoulShop(r); 
                }
            }
            catch { /* optional */ }

        }

        public static int Install(Harmony harmony)
        {
            if (harmony == null || _installed)
                return _installed ? 1 : 0;

            int n = 0;
            try
            {
                n += PatchMethodNames(
                    harmony,
                    typeof(SoulShopOmniUIEntry),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnConfirm", "OnDeselect" });
                n += PatchMethodNames(
                    harmony,
                    typeof(SoulShopOmniUIBuyButton),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });
                n += PatchMethodNames(
                    harmony,
                    typeof(SoulShopOmniUIToggleButton),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });
                n += PatchMethodNames(
                    harmony,
                    typeof(SoulShopOmniUIChooseClassButton),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });
                n += PatchMethodNames(
                    harmony,
                    typeof(SoulShopOmniUIChooseSpellButton),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });
                n += PatchMethodNames(
                    harmony,
                    typeof(OmniUIButton),
                    new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });

                // BaseOmniUIEntry OnSelect/OnDeselect if SoulShop entry inherits through it —
                // declaring type is not Blacksmith/BaseOmniUI lifecycle (method itself OK).
                Type baseEntry = AccessTools.TypeByName("BaseOmniUIEntry");
                if (baseEntry != null)
                    n += PatchMethodNames(
                        harmony, baseEntry, new[] { "OnSelect", "OnConfirmButtonPressed", "OnDeselect" });

                // TL-391: also hold Unity Selectable.OnDeselect for shop Buy under hold flag.
                n += PatchSelectableOnDeselect(harmony);
                // TL-405: PointerDown on SELECT stashes+holds before click deselect.
                n += PatchSelectableOnPointerDown(harmony);

                n += PatchWindowManagerSelectButtonDown(harmony);
                // TL-339/350/359: block WM vertical + Esc/Cancel while steal (methods never run).
                n += PatchWindowManagerVerticalAndEsc(harmony);
                // TL-509: Rewired Window_Cancel input suppress (replaces TL-508 wrong-name patch).
                n += PatchRewiredWindowCancelSuppress(harmony);
                // TL-512: closed Cancel event handlers (bypassed GetButton suppress — Log16).
                n += PatchSoulShopCancelHandlers(harmony);
                // TL-350/357/359/364: concrete + closed-instance SoulShop vertical / index mover.
                n += PatchOmniUiVerticalNav(harmony);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install FAIL miss=1 " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }

            _installed = n > 0;
            // TL-628: leftover install count boot log removed. Harmony line keeps steal=.
            return n;
        }

        /// <summary>
        /// TL-390: stash Buy/SELECT + soft-park idx BEFORE WMDUMMY / SHOPMUTE so ES is still
        /// live and Buy is still interactable. Call from picker open before mute.
        /// </summary>
        public static int StashShopBuyBeforeMute(string reason)
        {
            try
            {
                ParkSelectedEntryIndex(reason ?? "preMute", softOnly: true);
                int esStash = StashShopEventSystemSelection(reason ?? "preMute");
                PreferBuySelectableInStash(reason ?? "preMute");
                if (_stashedShopEsSelected
                    && _stashShopEsSelected != null
                    && !_stashShopEsSelected.Equals(null))
                {
                    _holdShopSelectedVisual = true;
                }
                return esStash;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} stashBuyBeforeMute FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-417: force ES stash to a known Buy/SELECT GO (e.g. mouse SELECT ctrl).
        /// PreferBuy alone cannot see OmniUIBuyButton via Selectable walk.
        /// </summary>
        public static void ForceStashEventSystemSelection(GameObject buyOrSelect, string reason)
        {
            try
            {
                if (buyOrSelect == null || buyOrSelect.Equals(null))
                    return;
                GameObject prefer = PreferBuyUnder(buyOrSelect) ?? buyOrSelect;
                // If PreferBuy still missed, keep the caller GO when it is typed Buy/SELECT.
                if (prefer == null || prefer.Equals(null))
                    prefer = buyOrSelect;
                if (prefer.GetComponent<SoulShopOmniUIBuyButton>() == null
                    && !IsBuyOrSelectControl(prefer))
                {
                    // Still force the known ctrl — SELECT path passes OmniUIBuyButton GO.
                    prefer = buyOrSelect;
                }

                _stashShopEsSelected = prefer;
                _stashedShopEsSelected = true;
                _holdShopSelectedVisual = true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} forceEsStash FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        public static void ArmSteal(string reason)
        {
            try
            {
                _stealArmed = true;
                _quietFreezeFrames = 0;

                // TL-372/379: NO windowBehMute — disabling WC behaviours drops Selected BG and
                // leaks OnClose/stickyEsc. Prefix mute (WM/OmniUI vert+Esc + closed index) only.

                // TL-372: stash SelectedEntryIndex only — do NOT write −1 (keeps selected-button visual).
                // Prefix mute still blocks movers; Tick freezes to stashed idx. Never clearSel.
                // TL-390: prefer early StashShopBuyBeforeMute; keep/upgrade stash here if missing.
                ParkSelectedEntryIndex(reason, softOnly: true);

                // TL-385/390: keep pre-mute Buy stash; else stash now (Buy, not Entry).
                StashShopEventSystemSelection(reason);
                PreferBuySelectableInStash(reason);
                if (_stashedShopEsSelected)
                    _holdShopSelectedVisual = true;

                // TL-328: Soul Shop Scrollbar navigation=None so keys cannot hit shop bar.
                MuteShopScrollbarNavigation(reason);
                // TL-339/350 backup: lock shop ScrollRect (axes + pin). No Selectable clear.
                LockShopScrollRects(reason);
                // TL-324/325/330/338/344/351/362: one-time picker bar harden + ApplyPickSelection.
                try
                {
                    PickerInputNav.FixNavAndSelectCurrent(reason ?? "steal");
                }
                catch (Exception exNav)
                {
                    Plugin.Log?.LogWarning(
                    $"{LogTag} fixNav FAIL " +
                    $"ex={exNav.GetType().Name}:{exNav.Message}");
                    StealSelectionOntoPicker(reason);
                }

                // TL-391: no visualPin after FixNav — OnDeselect hold keeps Selected.

                try
                {
                    SoulShopOverlaySession.EnterActive(reason ?? "steal");
                }
                catch { /* optional */ }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} apply FAIL miss=1 " +
                    $" reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// TL-515/572: keep OnDeselect hold until the 0.4s shop restore (shop still inert).
        /// </summary>
        public static void MarkHoldThroughSettle()
        {
            _holdShopSelectedVisual = true;
            _holdSettlePending = true;
        }

        /// <summary>TL-517/518: clear settle latch (reopen EnterActive / ForceIdle).</summary>
        public static void ClearHoldSettle()
        {
            _holdSettlePending = false;
            // Keep _holdShopSelectedVisual if steal still armed (ArmSteal path); clear when idle.
            if (!_stealArmed)
                _holdShopSelectedVisual = false;
        }

        /// <summary>
        /// TL-517/F-3: scene unload / reopen abort — disarm, unmute, clear Esc swallow + hold.
        /// </summary>
        public static void AbortOverlaySession(string reason)
        {
            string r = reason ?? "abort";
            try { DisarmSteal(r); }
            catch { /* optional */ }
            try { SoulShopMute.RestoreMute(r); }
            catch { /* optional */ }
            _holdShopSelectedVisual = false;
            _holdSettlePending = false;
            _postCloseEscSwallow = false;
            _postCloseEscUntilFrame = -1;
            _stashedShopEsSelected = false;
            _stashShopEsSelected = null;
            _stashedSelectedEntryIndex = false;
        }

        /// <summary>
        /// TL-373/515/572: one-shot Disarm + RestoreMute + stash clear + ForceRestore at the 0.4s timer.
        /// Do not call at FinishClose — visual hide is separate from shop restore.
        /// </summary>
        public static void CompleteDeferredShopRestore(string reason)
        {
            string r = reason ?? "?";
            bool escClose = r.IndexOf("esc", StringComparison.OrdinalIgnoreCase) >= 0;
            try
            {
                DisarmSteal(r);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} CompleteDeferredShopRestore disarm FAIL " +
                    $"reason={r} ex={ex.GetType().Name}:{ex.Message}");
            }

            // TL-517/F-1: sole MarkPostCloseEscDisarmed site (right after Disarm).
            if (escClose)
                MarkPostCloseEscDisarmed();

            try
            {
                SoulShopMute.RestoreMute(r);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} CompleteDeferredShopRestore mute FAIL " +
                    $"reason={r} ex={ex.GetType().Name}:{ex.Message}");
            }

            RestoreShopEventSystemSelection(r);
            _holdShopSelectedVisual = false;
            _holdSettlePending = false;

            ForceRestoreShopInput(r);
        }

        /// <summary>
        /// Immediate restore for abort/reopen (TL-517/F-2). Normal close uses OverlaySession.CompleteRestore.
        /// </summary>
        public static void DisarmStealAndRestoreShop(string reason)
        {
            CompleteDeferredShopRestore(reason);
        }

        /// <summary>
        /// TL-439/515: true while post-close hold covers Choose/Entry UpdateState / settle.
        /// </summary>
        public static bool IsHoldSettlePending =>
            SoulShopOverlaySession.IsRestorePending
            || (_holdSettlePending && _holdShopSelectedVisual);

        /// <summary>
        /// TL-515: OverlaySession owns settle timing; keep Esc swallow tick + stale-hold release.
        /// </summary>
        public static void TickHoldSettle()
        {
            try { SoulShopOverlaySession.Tick(); }
            catch
            {
                TickPostCloseEscSwallow();
            }
            if (!SoulShopOverlaySession.IsRestorePending && !_holdSettlePending)
                TickReleaseStaleHold();
        }

        /// <summary>
        /// TL-457: drop a stash/hold left by a SELECT press that never opened the picker
        /// (PointerDown then drag-off / non-left button, open FAIL). Mouse held = still a
        /// click in progress. No ES write, no force-select.
        /// </summary>
        private static void TickReleaseStaleHold()
        {
            bool stale = !_stealArmed && !SoulShopTraitPicker.IsActive && !SoulShopTraitPicker.IsClosing
                && (_holdShopSelectedVisual || _stashedShopEsSelected || _stashedSelectedEntryIndex);
            if (!stale)
            {
                _staleHoldFrames = 0;
                return;
            }
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))
            {
                _staleHoldFrames = 0;
                return;
            }
            if (++_staleHoldFrames < StaleHoldFrames)
                return;

            _staleHoldFrames = 0;
            bool hadHold = _holdShopSelectedVisual;
            bool hadEs = _stashedShopEsSelected;
            bool hadIdx = _stashedSelectedEntryIndex;
            _holdShopSelectedVisual = false;
            _stashedShopEsSelected = false;
            _stashShopEsSelected = null;
            _stashedSelectedEntryIndex = false;
            _stashSelectedEntryIndex = -1;
        }

        public static void DisarmSteal(string reason)
        {
            try
            {
                if (!_stealArmed && !_stashedSelectedEntryIndex && !_windowBehaviourMuted
                    && !_stashedShopBarNav && !_stashedShopScrollRect && !_stashedShopEsSelected)
                {
                    return;
                }

                // TL-346: restore window Behaviour.enabled before entryIdx / scroll restore.
                int restoredWin = RestoreSoulShopWindowBehaviours(reason);
                int restoredIdx = RestoreSelectedEntryIndex(reason);
                int restoredBars = RestoreShopScrollbarNavigation(reason);
                int restoredSr = RestoreShopScrollRects(reason);
                _stealArmed = false;
                // TL-391: hold OnDeselect until esRestore in DisarmStealAndRestoreShop.
            }
            catch (Exception ex)
            {
                _stealArmed = false;
                _stashedSelectedEntryIndex = false;
                _stashedShopBarNav = false;
                _stashedShopScrollRect = false;
                _windowBehaviourMuted = false;
                _stashShopBars.Clear();
                _stashShopBarNavModes.Clear();
                _stashWindowBehaviours.Clear();
                _stashWindowBehaviourEnabled.Clear();
                ClearShopScrollRectStash();
                // Keep ES stash + hold for DisarmStealAndRestoreShop restore attempt.
                Plugin.Log?.LogWarning(
                    $"{LogTag} restore FAIL miss=1 " +
                    $" reason={reason ?? "?"} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// TL-339/350/364/372: while steal armed, pin shop ScrollRect + freeze entryIdx to
        /// stashed value (NOT −1) until quiet. Then soft-park (monitor only) while clean.
        /// Call from picker Tick. Never global InputIsEnabled.
        /// </summary>
        public static void TickFreezeShopScroll()
        {
            if (!_stealArmed)
                return;
            try
            {
                // TL-372: freeze to stashed idx (keep selected visual); Prefix still blocks movers.
                if (_stashedSelectedEntryIndex)
                {
                    SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                    MemberInfo member = ctrl != null
                        ? FindSelectedEntryIndexMember(ctrl.GetType())
                        : null;
                    if (ctrl != null && member != null)
                    {
                        object cur = ReadMember(member, ctrl);
                        int curInt = -999;
                        if (cur is int i)
                            curInt = i;
                        else if (cur != null)
                            int.TryParse(cur.ToString(), out curInt);
                        int want = _stashSelectedEntryIndex;
                        if (curInt == want)
                        {
                            if (_quietFreezeFrames < QuietFreezeSoftParkFrames + 2)
                                _quietFreezeFrames++;
                        }
                        else
                        {
                            _quietFreezeFrames = 0;
                            WriteMember(member, ctrl, want);
                        }
                    }
                }

                // Pin ScrollRect position + keep vertical/horizontal off (backup under steal).
                if (_stashedShopScrollRect)
                {
                    for (int i = 0; i < _stashShopScrollRects.Count; i++)
                    {
                        ScrollRect sr = _stashShopScrollRects[i];
                        if (sr == null || sr.Equals(null))
                            continue;
                        sr.vertical = false;
                        sr.horizontal = false;
                        float want = _stashShopSrNormPos[i];
                        if (Mathf.Abs(sr.verticalNormalizedPosition - want) > 0.001f)
                        {
                            sr.verticalNormalizedPosition = want;
                        }
                    }
                }

                // TL-391: visualPin tick retired — OnDeselect hold keeps Selected.
            }
            catch
            {
                // never throw from Tick
            }
        }

        /// <summary>
        /// TL-346: set OmniUI Behaviour(s) on live SoulShopOmniUI_Window to enabled=false.
        /// NOT GameObject.SetActive — shop stays visually visible (dim still applies).
        /// Logs type name, before/after enabled, path. Never Harmony BaseOmniUI Open/OnOpen/Close.
        /// </summary>
        private static int MuteSoulShopWindowBehaviours(string reason)
        {
            int n = 0;
            try
            {
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null || ctrl.gameObject == null)
                {
                    return 0;
                }

                GameObject winGo = ctrl.gameObject;
                string path = BuildPath(winGo.transform);
                if (!_windowBehaviourMuted)
                {
                    _stashWindowBehaviours.Clear();
                    _stashWindowBehaviourEnabled.Clear();
                }

                // All OmniUI-ish Behaviours on the window GO (incl. WindowController).
                MonoBehaviour[] mbs = winGo.GetComponents<MonoBehaviour>();
                for (int i = 0; i < mbs.Length; i++)
                {
                    MonoBehaviour mb = mbs[i];
                    if (mb == null || mb.Equals(null))
                        continue;
                    Behaviour b = mb as Behaviour;
                    if (b == null)
                        continue;
                    string tn = b.GetType().Name ?? "";
                    bool isOmniWindow =
                        tn.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0
                        || ReferenceEquals(b, ctrl);
                    if (!isOmniWindow)
                        continue;

                    bool before = b.enabled;
                    if (!_windowBehaviourMuted)
                    {
                        _stashWindowBehaviours.Add(b);
                        _stashWindowBehaviourEnabled.Add(before);
                    }
                    // Behaviour.enabled only — never SetActive.
                    b.enabled = false;
                    n++;
                }

                _windowBehaviourMuted = _stashWindowBehaviours.Count > 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} windowBehMute FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        private static int RestoreSoulShopWindowBehaviours(string reason)
        {
            if (!_windowBehaviourMuted && _stashWindowBehaviours.Count == 0)
                return 0;
            int n = 0;
            try
            {
                for (int i = 0; i < _stashWindowBehaviours.Count; i++)
                {
                    Behaviour b = _stashWindowBehaviours[i];
                    if (b == null || b.Equals(null))
                        continue;
                    bool want = _stashWindowBehaviourEnabled[i];
                    bool before = b.enabled;
                    b.enabled = want;
                    n++;
                    string tn = b.GetType().Name ?? "?";
                    string path = b.transform != null ? BuildPath(b.transform) : "?";
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} windowBehRestore FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            finally
            {
                _stashWindowBehaviours.Clear();
                _stashWindowBehaviourEnabled.Clear();
                _windowBehaviourMuted = false;
            }
            return n;
        }

        /// <summary>TL-328: set live Soul Shop Scrollbar.navigation = None (stash prior).</summary>
        private static int MuteShopScrollbarNavigation(string reason)
        {
            int n = 0;
            try
            {
                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null)
                {
                    return 0;
                }

                if (!_stashedShopBarNav)
                {
                    _stashShopBars.Clear();
                    _stashShopBarNavModes.Clear();
                }

                Scrollbar[] bars = wc.GetComponentsInChildren<Scrollbar>(true);
                for (int i = 0; i < bars.Length; i++)
                {
                    Scrollbar bar = bars[i];
                    if (bar == null)
                        continue;
                    Navigation nav = bar.navigation;
                    string was = nav.mode.ToString();
                    if (!_stashedShopBarNav)
                    {
                        _stashShopBars.Add(bar);
                        _stashShopBarNavModes.Add(nav.mode);
                    }
                    nav.mode = Navigation.Mode.None;
                    bar.navigation = nav;
                    // Keep muted under steal: also force interactable false (mute may already).
                    bar.interactable = false;
                    n++;
                }

                _stashedShopBarNav = _stashShopBars.Count > 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopBarNav FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        private static int RestoreShopScrollbarNavigation(string reason)
        {
            if (!_stashedShopBarNav)
                return 0;
            int n = 0;
            try
            {
                for (int i = 0; i < _stashShopBars.Count; i++)
                {
                    Scrollbar bar = _stashShopBars[i];
                    if (bar == null || bar.Equals(null))
                        continue;
                    Navigation nav = bar.navigation;
                    nav.mode = _stashShopBarNavModes[i];
                    bar.navigation = nav;
                    // TL-508: mute set interactable=false; always restore true on disarm.
                    bar.interactable = true;
                    n++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopBarNavRestore FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            finally
            {
                _stashShopBars.Clear();
                _stashShopBarNavModes.Clear();
                _stashedShopBarNav = false;
            }
            return n;
        }

        /// <summary>
        /// TL-339: disable shop ScrollRect vertical/horizontal + stash norm pos (lock under steal).
        /// Picker ScrollRect untouched. Restore on disarm.
        /// </summary>
        private static int LockShopScrollRects(string reason)
        {
            int n = 0;
            try
            {
                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null)
                {
                    return 0;
                }

                if (!_stashedShopScrollRect)
                    ClearShopScrollRectStash();

                ScrollRect[] srs = wc.GetComponentsInChildren<ScrollRect>(true);
                for (int i = 0; i < srs.Length; i++)
                {
                    ScrollRect sr = srs[i];
                    if (sr == null)
                        continue;
                    // Never lock picker host.
                    if (SoulShopTraitPicker.IsPickerHost(sr.transform))
                        continue;
                    if (!_stashedShopScrollRect)
                    {
                        _stashShopScrollRects.Add(sr);
                        _stashShopSrVertical.Add(sr.vertical);
                        _stashShopSrHorizontal.Add(sr.horizontal);
                        _stashShopSrEnabled.Add(sr.enabled);
                        _stashShopSrNormPos.Add(sr.verticalNormalizedPosition);
                    }
                    float wasPos = sr.verticalNormalizedPosition;
                    sr.vertical = false;
                    sr.horizontal = false;
                    // Keep component enabled so layout stays; axes off = no scroll.
                    n++;
                }

                _stashedShopScrollRect = _stashShopScrollRects.Count > 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopSrLock FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        private static int RestoreShopScrollRects(string reason)
        {
            if (!_stashedShopScrollRect)
                return 0;
            int n = 0;
            try
            {
                float wasV = -1f;
                float nowV = -1f;
                for (int i = 0; i < _stashShopScrollRects.Count; i++)
                {
                    ScrollRect sr = _stashShopScrollRects[i];
                    if (sr == null || sr.Equals(null))
                        continue;
                    if (i == 0)
                        wasV = sr.verticalNormalizedPosition;
                    sr.vertical = _stashShopSrVertical[i];
                    sr.horizontal = _stashShopSrHorizontal[i];
                    sr.enabled = _stashShopSrEnabled[i];
                    sr.verticalNormalizedPosition = _stashShopSrNormPos[i];
                    if (i == 0)
                        nowV = sr.verticalNormalizedPosition;
                    n++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopSrRestore FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            finally
            {
                ClearShopScrollRectStash();
            }
            return n;
        }

        private static void ClearShopScrollRectStash()
        {
            _stashShopScrollRects.Clear();
            _stashShopSrVertical.Clear();
            _stashShopSrHorizontal.Clear();
            _stashShopSrEnabled.Clear();
            _stashShopSrNormPos.Clear();
            _stashedShopScrollRect = false;
        }

        /// <summary>
        /// Harmony prefix gate. Return false = skip original (shop confirm/select dead).
        /// Never touches SetInputIsEnabled.
        /// </summary>
        public static bool Prefix_BlockIfArmed(object __instance, MethodBase __originalMethod)
        {
            string mn = __originalMethod != null ? __originalMethod.Name : "?";
            bool isDeselect = string.Equals(mn, "OnDeselect", StringComparison.Ordinal);
            // TL-391: hold OnDeselect from early Buy stash through esRestore (may precede ArmSteal).
            if (isDeselect)
            {
                if (!_holdShopSelectedVisual && !_stealArmed)
                    return true;
            }
            else if (!_stealArmed)
            {
                return true;
            }

            if (!ShouldBlockInstance(__instance))
                return true;

            return false;
        }

        /// <summary>
        /// TL-391: Selectable.OnDeselect hold for shop Buy/SELECT while stash held.
        /// </summary>
        public static bool Prefix_HoldShopSelectableOnDeselect(Selectable __instance)
        {
            if (!_holdShopSelectedVisual && !_stealArmed)
                return true;
            if (__instance == null || __instance.Equals(null))
                return true;
            if (!ShouldBlockInstance(__instance))
                return true;
            return false;
        }

        private static int PatchSelectableOnDeselect(Harmony harmony)
        {
            try
            {
                MethodInfo m = QuietAccess.DeclaredMethod(typeof(Selectable), "OnDeselect")
                    ?? QuietAccess.Method(typeof(Selectable), "OnDeselect");
                if (m == null)
                {
                    return 0;
                }
                harmony.Patch(
                    m,
                    prefix: new HarmonyMethod(
                        typeof(SoulShopConfirmSteal),
                        nameof(Prefix_HoldShopSelectableOnDeselect)));
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install Selectable.OnDeselect FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-405: on PointerDown of owned SELECT, stash+hold before click-driven OnDeselect.
        /// </summary>
        public static void Prefix_StashSelectOnPointerDown(
            Selectable __instance, PointerEventData eventData)
        {
            try
            {
                if (__instance == null || __instance.Equals(null))
                    return;
                if (SoulShopTraitPicker.IsActive || _stealArmed)
                    return;
                // OmniUIButton : MonoBehaviour (not Selectable) — never `as OmniUIButton` from Selectable (CS0039).
                var omni = __instance.GetComponent<OmniUIButton>();
                if (omni == null || omni.Equals(null))
                    return;
                if (!Patches.SoulShopEntryChromeUtil.IsSelectButton(omni))
                    return;
                StashShopBuyBeforeMute("pointerDownSelect");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} stashBeforeClick FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        private static int PatchSelectableOnPointerDown(Harmony harmony)
        {
            try
            {
                MethodInfo m = QuietAccess.DeclaredMethod(typeof(Selectable), "OnPointerDown")
                    ?? QuietAccess.Method(typeof(Selectable), "OnPointerDown");
                if (m == null)
                {
                    return 0;
                }
                harmony.Patch(
                    m,
                    prefix: new HarmonyMethod(
                        typeof(SoulShopConfirmSteal),
                        nameof(Prefix_StashSelectOnPointerDown)));
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install Selectable.OnPointerDown FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static bool ShouldBlockInstance(object instance)
        {
            if (instance == null)
                return true; // WM path — steal armed means block select-button-down

            try
            {
                var c = instance as Component;
                if (c == null || c.Equals(null))
                    return true;

                // Never block picker-host controls.
                if (SoulShopTraitPicker.IsPickerHost(c.transform))
                    return false;

                // OmniUIButton is shared across shops — only block Soul Shop tree.
                string tn = c.GetType().Name ?? "";
                bool soulNamed =
                    tn.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0;
                if (soulNamed)
                    return true;

                // OmniUIButton / BaseOmniUI*: require under live Soul Shop WindowCanvas.
                Transform wc = FindSoulShopWindowCanvas();
                if (wc != null && c.transform.IsChildOf(wc))
                    return true;

                // Foreign shop (Blacksmith/Hut) — leave alone.
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static int PatchMethodNames(Harmony harmony, Type type, string[] names)
        {
            if (type == null || names == null)
                return 0;
            int n = 0;
            var seen = new HashSet<MethodBase>();
            for (int i = 0; i < names.Length; i++)
            {
                // TL-426: QuietAccess — skip null without HarmonyX "Could not find method" spam.
                MethodInfo m = QuietAccess.DeclaredMethod(type, names[i])
                    ?? QuietAccess.Method(type, names[i]);
                if (m == null || !seen.Add(m))
                    continue;
                // Refuse Blacksmith / BaseOmniUI *window lifecycle* declaring types only —
                // entry/button OnSelect on BaseOmniUIEntry is OK (not Open/OnOpen/Close).
                Type declaring = m.DeclaringType;
                string dn = declaring != null ? declaring.Name : "";
                if (dn.IndexOf("Blacksmith", StringComparison.OrdinalIgnoreCase) >= 0
                    && dn.IndexOf("OmniUIWindow", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                try
                {
                    harmony.Patch(
                        m,
                        prefix: new HarmonyMethod(
                            typeof(SoulShopConfirmSteal),
                            nameof(Prefix_BlockIfArmed)));
                    n++;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning(
                        $"{LogTag} patch skip={type.Name}.{names[i]} " +
                        $"ex={ex.GetType().Name}:{ex.Message}");
                }
            }
            return n;
        }

        private static int PatchWindowManagerSelectButtonDown(Harmony harmony)
        {
            try
            {
                Type wmType = WindowManagerLookup.ResolveWmType();
                if (wmType == null)
                {
                    return 0;
                }
                MethodInfo m = QuietAccess.DeclaredMethod(wmType, "OnSelectButtonDown")
                    ?? QuietAccess.Method(wmType, "OnSelectButtonDown");
                if (m == null)
                {
                    return 0;
                }
                harmony.Patch(
                    m,
                    prefix: new HarmonyMethod(
                        typeof(SoulShopConfirmSteal),
                        nameof(Prefix_BlockIfArmed)));
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install WM patch FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-339/350: prefix-block WM vertical + Esc/Cancel while steal armed (methods never run).
        /// Picker Esc still closes via Tick Input.GetKeyDown(Escape) — not these WM methods.
        /// </summary>
        private static int PatchWindowManagerVerticalAndEsc(Harmony harmony)
        {
            try
            {
                Type wmType = WindowManagerLookup.ResolveWmType();
                if (wmType == null)
                {
                    return 0;
                }
                string[] vertNames =
                {
                    "OnUpButtonDown", "OnDownButtonDown", "OnVerticalInput",
                    "OnUpPressed", "OnDownPressed", "OnUp", "OnDown",
                    "HandleVerticalInput", "ProcessVerticalInput",
                };
                string[] escNames =
                {
                    "OnCancelButtonDown", "OnCancel", "OnEscape", "OnEscapeButtonDown",
                    "OnBackButtonDown", "OnBack", "OnExitButtonDown", "Cancel",
                };
                int n = 0;
                n += PatchWmMethodList(
                    harmony, wmType, vertNames, nameof(Prefix_BlockWmVerticalIfArmed));
                n += PatchWmMethodList(
                    harmony, wmType, escNames, nameof(Prefix_BlockWmEscIfArmed));
                return n;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install WM vertEsc FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static int PatchWmMethodList(
            Harmony harmony, Type wmType, string[] names, string prefixName)
        {
            if (wmType == null || names == null)
                return 0;
            int n = 0;
            var seen = new HashSet<MethodBase>();
            for (int i = 0; i < names.Length; i++)
            {
                // TL-426: QuietAccess — skip missing WM methods without HarmonyX spam.
                MethodInfo m = QuietAccess.DeclaredMethod(wmType, names[i])
                    ?? QuietAccess.Method(wmType, names[i]);
                if (m == null || !seen.Add(m))
                    continue;
                try
                {
                    harmony.Patch(
                        m,
                        prefix: new HarmonyMethod(typeof(SoulShopConfirmSteal), prefixName));
                    n++;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning(
                        $"{LogTag} WM patch skip={names[i]} " +
                        $"ex={ex.GetType().Name}:{ex.Message}");
                }
            }
            return n;
        }

        /// <summary>
        /// TL-509: Prefix Rewired.Player GetButton/Down/Up(string) for Window_Cancel while
        /// armed/active/postCloseEsc. Never OmniUI / never open-generic. No map toggles.
        /// </summary>
        private static int PatchRewiredWindowCancelSuppress(Harmony harmony)
        {
            int n = 0;
            try
            {
                Type playerType = ResolveRewiredPlayerType();
                if (playerType == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} miss=Rewired.Player");
                    return 0;
                }

                string[] names = { "GetButton", "GetButtonDown", "GetButtonUp" };
                for (int i = 0; i < names.Length; i++)
                {
                    MethodInfo m = QuietAccess.DeclaredMethod(playerType, names[i]);
                    if (m == null)
                    {
                        // Resolve string overload explicitly.
                        try
                        {
                            m = playerType.GetMethod(
                                names[i],
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                null,
                                new[] { typeof(string) },
                                null);
                        }
                        catch { m = null; }
                    }
                    else if (m.GetParameters().Length != 1
                        || m.GetParameters()[0].ParameterType != typeof(string))
                    {
                        try
                        {
                            m = playerType.GetMethod(
                                names[i],
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                                null,
                                new[] { typeof(string) },
                                null);
                        }
                        catch { m = null; }
                    }
                    if (m == null)
                        continue;
                    try
                    {
                        harmony.Patch(
                            m,
                            prefix: new HarmonyMethod(
                                typeof(SoulShopConfirmSteal),
                                nameof(Prefix_SuppressWindowCancelButton)));
                        n++;
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning(
                    $"{LogTag} windowCancelSuppress skip={names[i]} " +
                            $"ex={ex.GetType().Name}:{ex.Message}");
                    }
                }

                CacheRewiredPlayer0();
                // TL-628: leftover Window_Cancel patch count boot log removed.
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} windowCancelSuppress FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// TL-512: Prefix-block closed inherited Cancel event handlers on Soul Shop WC.
        /// Log16: GetButton suppress installed but OnClose still fired — event path.
        /// Never open-generic BaseOmniUIWindowController`2.
        /// </summary>
        private static int PatchSoulShopCancelHandlers(Harmony harmony)
        {
            int n = 0;
            try
            {
                Type concrete = typeof(SoulShopOmniUIWindowController);
                if (concrete == null || IsForbiddenOmniPatchType(concrete))
                {
                    Plugin.Log?.LogWarning($"{LogTag} miss=SoulShopOmniUIWindowController");
                    return 0;
                }

                string[] names =
                {
                    "OnCancelButtonJustPressed",
                    "OnCancelInputHandler",
                };
                var seen = new HashSet<MethodBase>();
                for (int i = 0; i < names.Length; i++)
                {
                    MethodInfo m = QuietAccess.DeclaredMethod(concrete, names[i]);
                    if (m == null)
                        m = ResolveClosedInheritedMethod(concrete, names[i]);
                    if (m == null && string.Equals(names[i], "OnCancelInputHandler", StringComparison.Ordinal))
                        m = ResolveCancelInputHandlerClosed(concrete);
                    if (m == null)
                    {
                        Plugin.Log?.LogWarning($"{LogTag} shopCancelHandlerPatch skip={names[i]} miss=1");
                        continue;
                    }
                    if (!seen.Add(m))
                        continue;
                    if (IsOpenGenericDeclaringType(m.DeclaringType) || IsForbiddenOmniPatchMethod(m))
                    {
                        Plugin.Log?.LogWarning(
                            $"{LogTag} shopCancelHandlerPatch skip={names[i]} openGeneric=1 " +
                            $"decl={m.DeclaringType?.Name ?? "?"}");
                        continue;
                    }
                    try
                    {
                        harmony.Patch(
                            m,
                            prefix: new HarmonyMethod(
                                typeof(SoulShopConfirmSteal),
                                nameof(Prefix_BlockSoulShopCancelHandler)));
                        n++;
                        // TL-628: leftover method dump boot log removed.
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning(
                    $"{LogTag} shopCancelHandlerPatch FAIL method={names[i]} " +
                            $"ex={ex.GetType().Name}:{ex.Message}");
                    }
                }

                // TL-628: leftover cancel-handler success boot log removed.
                // skip/FAIL warnings stay.
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopCancelHandlerPatch FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// Prefer closed OnCancelInputHandler(InputActionEventData) on constructed bases.
        /// </summary>
        private static MethodInfo ResolveCancelInputHandlerClosed(Type concrete)
        {
            if (concrete == null)
                return null;
            try
            {
                for (Type t = concrete; t != null && t != typeof(object); t = t.BaseType)
                {
                    if (IsOpenGenericDeclaringType(t))
                        continue;
                    MethodInfo[] methods = t.GetMethods(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m == null
                            || !string.Equals(m.Name, "OnCancelInputHandler", StringComparison.Ordinal))
                            continue;
                        if (IsOpenGenericDeclaringType(m.DeclaringType) || IsForbiddenOmniPatchMethod(m))
                            continue;
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 1)
                        {
                            string pn = ps[0].ParameterType != null ? ps[0].ParameterType.Name : "";
                            if (pn.IndexOf("InputActionEventData", StringComparison.OrdinalIgnoreCase) >= 0
                                || ps.Length == 1)
                                return m;
                        }
                        if (ps.Length == 0)
                            return m;
                    }
                }
            }
            catch { /* optional */ }
            return null;
        }

        /// <summary>
        /// TL-512: true while Cancel handlers should no-op (same window as Window_Cancel suppress).
        /// </summary>
        public static bool ShouldBlockCancelHandlers =>
            _stealArmed || SoulShopTraitPicker.IsActive || _postCloseEscSwallow;

        /// <summary>TL-512 Prefix: block Cancel handlers while picker owns Esc.</summary>
        public static bool Prefix_BlockSoulShopCancelHandler(object __instance)
        {
            bool block = ShouldBlockCancelHandlers && ShouldBlockInstance(__instance);
            if (block)
            {
                    return false;
            }
            return true;
        }

        private static Type ResolveRewiredPlayerType()
        {
            try
            {
                Type t = Type.GetType("Rewired.Player, Rewired_Core")
                    ?? Type.GetType("Rewired.Player");
                if (t != null)
                    return t;
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    try
                    {
                        t = asms[i].GetType("Rewired.Player");
                        if (t != null)
                            return t;
                    }
                    catch { /* optional */ }
                }
            }
            catch { /* optional */ }
            return null;
        }

        private static void CacheRewiredPlayer0()
        {
            try
            {
                Type reInput = Type.GetType("Rewired.ReInput, Rewired_Core")
                    ?? Type.GetType("Rewired.ReInput");
                if (reInput == null)
                {
                    Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < asms.Length && reInput == null; i++)
                    {
                        try { reInput = asms[i].GetType("Rewired.ReInput"); }
                        catch { /* optional */ }
                    }
                }
                if (reInput == null)
                    return;
                PropertyInfo playersProp = reInput.GetProperty(
                    "players", BindingFlags.Public | BindingFlags.Static);
                object players = playersProp != null ? playersProp.GetValue(null, null) : null;
                if (players == null)
                    return;
                MethodInfo getPlayer = players.GetType().GetMethod(
                    "GetPlayer", new[] { typeof(int) });
                object player = getPlayer != null
                    ? getPlayer.Invoke(players, new object[] { 0 })
                    : null;
                if (player == null)
                    return;
                _rwPlayer0 = player;
                Type pt = player.GetType();
                _rwGetButton = pt.GetMethod(
                    "GetButton",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(string) },
                    null);
                _rwGetButtonDown = pt.GetMethod(
                    "GetButtonDown",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(string) },
                    null);
            }
            catch
            {
                _rwPlayer0 = null;
            }
        }

        /// <summary>
        /// TL-509: picker Tick bypass — read Window_Cancel JustPressed without suppress.
        /// </summary>
        public static bool TryReadWindowCancelDownBypass()
        {
            try
            {
                if (_rwPlayer0 == null || _rwGetButtonDown == null)
                    CacheRewiredPlayer0();
                if (_rwPlayer0 == null || _rwGetButtonDown == null)
                    return false;
                _cancelSuppressBypass = true;
                object v = _rwGetButtonDown.Invoke(
                    _rwPlayer0, new object[] { WindowCancelAction });
                return v is bool b && b;
            }
            catch
            {
                return false;
            }
            finally
            {
                _cancelSuppressBypass = false;
            }
        }

        /// <summary>TL-509: postCloseEsc hold — Window_Cancel still held (bypass read).</summary>
        public static bool IsWindowCancelHeldBypass()
        {
            try
            {
                if (_rwPlayer0 == null || _rwGetButton == null)
                    CacheRewiredPlayer0();
                if (_rwPlayer0 == null || _rwGetButton == null)
                    return false;
                _cancelSuppressBypass = true;
                object v = _rwGetButton.Invoke(
                    _rwPlayer0, new object[] { WindowCancelAction });
                return v is bool b && b;
            }
            catch
            {
                return false;
            }
            finally
            {
                _cancelSuppressBypass = false;
            }
        }

        /// <summary>
        /// TL-509: Rewired.Player GetButton/Down/Up(string) — suppress Window_Cancel to game.
        /// </summary>
        public static bool Prefix_SuppressWindowCancelButton(string __0, ref bool __result)
        {
            if (__0 == null
                || !string.Equals(__0, WindowCancelAction, StringComparison.Ordinal))
                return true;
            if (!IsWindowCancelSuppressed)
                return true;
            __result = false;
            try
            {
            }
            catch { /* optional */ }
            return false;
        }

        /// <summary>
        /// TL-350/357/359/364: prefix-block vertical nav + closed SelectedEntryIndex mover on
        /// concrete SoulShopOmniUI* and inherited CLOSED-instance base methods.
        /// Never patch open-generic BaseOmniUIWindowController (1.0.114 ArgumentException).
        /// Never BaseOmniUI/Blacksmith lifecycle.
        /// </summary>
        private static int PatchOmniUiVerticalNav(Harmony harmony)
        {
            int n = 0;
            int skippedOpenGeneric = 0;
            int inheritedUsed = 0;
            int closedSetter = 0;
            try
            {
                string[] vertNames =
                {
                    "OnUp", "OnDown", "OnUpPressed", "OnDownPressed",
                    "OnUpButtonPressed", "OnDownButtonPressed",
                    "IncrementSelection", "DecrementSelection",
                    "IncrementSelectedEntry", "DecrementSelectedEntry",
                    "ChangeSelectedEntry", "SetSelectedEntry",
                    "SelectNextEntry", "SelectPreviousEntry",
                    "MoveSelection", "NavigateVertical",
                    "HandleVerticalInput", "OnVerticalInput",
                    "UpdateSelectedEntry", "SelectEntry",
                };

                // TL-359/364: start from concrete SoulShop types; walk inherited CLOSED methods.
                Type[] types =
                {
                    typeof(SoulShopOmniUIWindowController),
                    typeof(SoulShopOmniUIEntry),
                };

                var seen = new HashSet<MethodBase>();
                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null)
                        continue;
                    if (IsForbiddenOmniPatchType(type))
                    {
                        skippedOpenGeneric++;
                        continue;
                    }
                    string tn = type.Name ?? "";
                    if (tn.IndexOf("Blacksmith", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    for (int i = 0; i < vertNames.Length; i++)
                    {
                        // TL-426: QuietAccess DeclaredMethod — no HarmonyX miss spam.
                        MethodInfo declared = QuietAccess.DeclaredMethod(type, vertNames[i]);
                        MethodInfo m = declared;
                        bool fromInherited = false;
                        if (m == null)
                        {
                            // TL-364: resolve inherited method onto CLOSED constructed base.
                            m = ResolveClosedInheritedMethod(type, vertNames[i]);
                            if (m == null)
                            {
                                MethodInfo openMiss = QuietAccess.Method(type, vertNames[i]);
                                if (openMiss != null
                                    && IsOpenGenericDeclaringType(openMiss.DeclaringType))
                                    skippedOpenGeneric++;
                                continue;
                            }
                            fromInherited = true;
                        }
                        if (!seen.Add(m))
                            continue;
                        if (IsLifecycleMethodName(m.Name))
                            continue;
                        if (IsForbiddenOmniPatchMethod(m))
                        {
                            skippedOpenGeneric++;
                            continue;
                        }
                        try
                        {
                            harmony.Patch(
                                m,
                                prefix: new HarmonyMethod(
                                    typeof(SoulShopConfirmSteal),
                                    nameof(Prefix_BlockOmniVertIfArmed)));
                            n++;
                            if (fromInherited)
                                inheritedUsed++;
                        }
                        catch (Exception ex)
                        {
                            Plugin.Log?.LogWarning(
                                $"{LogTag} omniVert patch skip={tn}.{vertNames[i]} " +
                                $"ex={ex.GetType().Name}:{ex.Message}");
                        }
                    }
                }

                // TL-364: closed SelectedEntryIndex property setter on SoulShop controller.
                closedSetter = PatchClosedSelectedEntryIndexSetter(harmony, seen);
                n += closedSetter;

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install omniVert FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// TL-364: steal-gated Prefix on closed-constructed SelectedEntryIndex setter found via
        /// concrete SoulShopOmniUIWindowController base walk. Never open-generic. Optional probe.
        /// </summary>
        private static int PatchClosedSelectedEntryIndexSetter(Harmony harmony, HashSet<MethodBase> seen)
        {
            int n = 0;
            try
            {
                Type concrete = typeof(SoulShopOmniUIWindowController);
                string[] propNames =
                {
                    "SelectedEntryIndex", "selectedEntryIndex", "SelectedIndex", "selectedIndex",
                };

                for (Type t = concrete; t != null && t != typeof(object); t = t.BaseType)
                {
                    if (IsOpenGenericDeclaringType(t))
                    {
                        continue;
                    }

                    for (int i = 0; i < propNames.Length; i++)
                    {
                        // TL-426: QuietAccess DeclaredProperty — no HarmonyX miss spam.
                        PropertyInfo pi = QuietAccess.DeclaredProperty(t, propNames[i]);
                        if (pi == null || !pi.CanWrite)
                            continue;
                        MethodInfo setter = pi.GetSetMethod(true);
                        if (setter == null)
                            continue;
                        if (IsOpenGenericDeclaringType(setter.DeclaringType))
                        {
                            skippedOpenGenericLog(propNames[i], setter.DeclaringType);
                            continue;
                        }
                        if (seen != null && !seen.Add(setter))
                            continue;
                        if (TryPatchClosedSetter(harmony, setter, "prop=" + propNames[i]))
                            n++;
                    }

                    MethodInfo setMethod = QuietAccess.DeclaredMethod(t, "SetSelectedEntryIndex");
                    if (setMethod == null)
                        continue;
                    if (IsOpenGenericDeclaringType(setMethod.DeclaringType))
                    {
                        skippedOpenGenericLog("SetSelectedEntryIndex", setMethod.DeclaringType);
                        continue;
                    }
                    if (seen != null && !seen.Add(setMethod))
                        continue;
                    if (TryPatchClosedSetter(harmony, setMethod, "method=SetSelectedEntryIndex"))
                        n++;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} closedSetter FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;

            void skippedOpenGenericLog(string name, Type decl)
            {
            }
        }

        private static bool TryPatchClosedSetter(Harmony harmony, MethodInfo setter, string label)
        {
            try
            {
                harmony.Patch(
                    setter,
                    prefix: new HarmonyMethod(
                        typeof(SoulShopConfirmSteal),
                        nameof(Prefix_BlockOmniVertIfArmed)));
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} closedSetter FAIL {label} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// TL-364: map AccessTools.Method (often open-generic DeclaringType) onto DeclaredMethod
        /// of the matching CLOSED constructed base. Returns null if only open-generic exists.
        /// </summary>
        private static MethodInfo ResolveClosedInheritedMethod(Type concrete, string name)
        {
            if (concrete == null || string.IsNullOrEmpty(name))
                return null;
            // TL-426: QuietAccess — AccessTools.Method logs miss on every probe name.
            MethodInfo inherited = QuietAccess.Method(concrete, name);
            if (inherited == null)
                return null;

            // Already closed / non-generic — usable.
            if (!IsOpenGenericDeclaringType(inherited.DeclaringType)
                && !IsForbiddenOmniPatchMethod(inherited))
                return inherited;

            Type openDef = inherited.DeclaringType;
            if (openDef != null && openDef.IsGenericType && !openDef.IsGenericTypeDefinition)
                openDef = openDef.GetGenericTypeDefinition();

            for (Type t = concrete; t != null && t != typeof(object); t = t.BaseType)
            {
                if (IsOpenGenericDeclaringType(t))
                    continue;
                if (openDef != null && t.IsGenericType)
                {
                    Type def = t.GetGenericTypeDefinition();
                    if (def != openDef)
                    {
                        // Still try DeclaredMethod on this closed type by name.
                    }
                }
                MethodInfo closed = QuietAccess.DeclaredMethod(t, name);
                if (closed == null)
                    continue;
                if (IsOpenGenericDeclaringType(closed.DeclaringType))
                    continue;
                if (IsForbiddenOmniPatchMethod(closed))
                    continue;
                return closed;
            }
            return null;
        }

        private static bool IsClosedConstructedType(Type type)
        {
            if (type == null)
                return false;
            if (IsOpenGenericDeclaringType(type))
                return false;
            return type.IsGenericType && !type.ContainsGenericParameters;
        }

        /// <summary>
        /// TL-357/364: refuse open-generic type definitions / unbound generics only.
        /// Closed constructed BaseOmniUIWindowController`2[Concrete,…] is allowed for vert/setter.
        /// </summary>
        private static bool IsForbiddenOmniPatchType(Type type)
        {
            if (type == null)
                return true;
            if (type.IsGenericTypeDefinition)
                return true;
            if (type.IsGenericType && type.ContainsGenericParameters)
                return true;
            return false;
        }

        private static bool IsOpenGenericDeclaringType(Type declaring)
        {
            if (declaring == null)
                return false;
            if (declaring.IsGenericTypeDefinition)
                return true;
            if (declaring.IsGenericType && declaring.ContainsGenericParameters)
                return true;
            return false;
        }

        private static bool IsForbiddenOmniPatchMethod(MethodInfo m)
        {
            if (m == null)
                return true;
            Type declaring = m.DeclaringType;
            // TL-357/364: never touch SetSelectedEntryIndex on OPEN generics.
            if (string.Equals(m.Name, "SetSelectedEntryIndex", StringComparison.Ordinal)
                && IsOpenGenericDeclaringType(declaring))
                return true;
            if (IsForbiddenOmniPatchType(declaring) || IsOpenGenericDeclaringType(declaring))
                return true;
            // Never Blacksmith window lifecycle declaring types.
            string dn = declaring != null ? declaring.Name : "";
            if (dn.IndexOf("Blacksmith", StringComparison.OrdinalIgnoreCase) >= 0
                && dn.IndexOf("OmniUIWindow", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        private static bool IsLifecycleMethodName(string n)
        {
            if (string.IsNullOrEmpty(n))
                return true;
            return string.Equals(n, "Open", StringComparison.Ordinal)
                || string.Equals(n, "OnOpen", StringComparison.Ordinal)
                || string.Equals(n, "Close", StringComparison.Ordinal)
                || string.Equals(n, "OnClose", StringComparison.Ordinal)
                || string.Equals(n, "CreateEntries", StringComparison.Ordinal)
                || string.Equals(n, "Initialize", StringComparison.Ordinal)
                || string.Equals(n, "Awake", StringComparison.Ordinal)
                || string.Equals(n, "Start", StringComparison.Ordinal)
                || string.Equals(n, "OnDestroy", StringComparison.Ordinal)
                || string.Equals(n, "OnEnable", StringComparison.Ordinal)
                || string.Equals(n, "OnDisable", StringComparison.Ordinal)
                || string.Equals(n, "SetWindowIsOpen", StringComparison.Ordinal);
        }

        /// <summary>TL-339/350: block WM vertical while steal; never touches InputIsEnabled.</summary>
        public static bool Prefix_BlockWmVerticalIfArmed(MethodBase __originalMethod)
        {
            if (!_stealArmed)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// TL-350/500: block WM Esc/Cancel while steal armed OR post-Esc-close swallow so the
        /// same Cancel never reaches Soul Shop. Picker Tick still closes on Escape. Never
        /// InputIsEnabled park.
        /// </summary>
        public static bool Prefix_BlockWmEscIfArmed(MethodBase __originalMethod)
        {
            if (!_stealArmed && !_postCloseEscSwallow)
                return true;
            try
            {
            }
            catch { /* optional */ }
            return false;
        }

        /// <summary>
        /// TL-350/364: block OmniUI vertical / closed index mover while steal; Soul Shop only.
        /// Capped block logs. Never InputIsEnabled. Never lifecycle.
        /// </summary>
        public static bool Prefix_BlockOmniVertIfArmed(object __instance, MethodBase __originalMethod)
        {
            if (!_stealArmed)
            {
                return true;
            }
            // Our park/freeze WriteMember must reach the closed setter.
            if (_allowSelectedEntryWrite)
                return true;
            if (!ShouldBlockInstance(__instance))
                return true;
            return false;
        }

        /// <summary>
        /// TL-372: stash SelectedEntryIndex for restore. softOnly (product path) never writes
        /// −1 — keeps selected-button visual while Prefix mute blocks movers. Hard-park (−1)
        /// retained only for softOnly=false callers (none in 1.0.117 product path).
        /// </summary>
        private static int ParkSelectedEntryIndex(string reason, bool softOnly = false)
        {
            try
            {
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null)
                {
                    return 0;
                }

                MemberInfo member = FindSelectedEntryIndexMember(ctrl.GetType());
                if (member == null)
                {
                    return 0;
                }

                object cur = ReadMember(member, ctrl);
                int curInt = -1;
                if (cur is int i)
                    curInt = i;
                else if (cur != null)
                    int.TryParse(cur.ToString(), out curInt);

                if (!_stashedSelectedEntryIndex)
                {
                    _stashSelectedEntryIndex = curInt;
                    _stashedSelectedEntryIndex = true;
                }

                if (softOnly)
                {
                    return 1;
                }

                // Legacy hard-park path (not used by ArmSteal in 1.0.117).
                if (curInt < 0 && _stashSelectedEntryIndex < 0)
                {
                    return 1;
                }

                WriteMember(member, ctrl, -1);
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} parkIdx FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-373/508: if Esc/close left OmniUI Behaviours disabled on a persistent Soul Shop
        /// window, re-enable them and log type names healed.
        /// </summary>
        private static int ForceHealSoulShopWindowBehaviours(string reason)
        {
            int n = 0;
            try
            {
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null || ctrl.gameObject == null)
                    return 0;
                var healed = new StringBuilder();
                MonoBehaviour[] mbs = ctrl.gameObject.GetComponents<MonoBehaviour>();
                for (int i = 0; i < mbs.Length; i++)
                {
                    MonoBehaviour mb = mbs[i];
                    if (mb == null || mb.Equals(null))
                        continue;
                    Behaviour b = mb as Behaviour;
                    if (b == null || b.enabled)
                        continue;
                    string tn = b.GetType().Name ?? "";
                    bool isOmniWindow =
                        tn.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0
                        || ReferenceEquals(b, ctrl);
                    if (!isOmniWindow)
                        continue;
                    b.enabled = true;
                    if (n > 0)
                        healed.Append(',');
                    healed.Append(tn);
                    n++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} windowBehHeal FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>TL-508: force all live shop Scrollbars interactable=true.</summary>
        private static int ForceShopScrollbarInteractable(string reason)
        {
            int n = 0;
            try
            {
                Transform wc = FindSoulShopWindowCanvas();
                if (wc == null)
                    return 0;
                Scrollbar[] bars = wc.GetComponentsInChildren<Scrollbar>(true);
                for (int i = 0; i < bars.Length; i++)
                {
                    Scrollbar bar = bars[i];
                    if (bar == null || bar.Equals(null))
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(bar.transform))
                        continue;
                    bool was = bar.interactable;
                    bar.interactable = true;
                    n++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} barInteractableForce FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// TL-508: QuietAccess SetInputIsEnabled(true) / InputIsEnabled on Soul Shop controller
        /// if present (WM GetInputIsEnabled does not exist on this build).
        /// </summary>
        private static int TryForceShopControllerInputEnabled(string reason)
        {
            try
            {
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null)
                    return 0;
                Type t = ctrl.GetType();
                MethodInfo set = QuietAccess.Method(t, "SetInputIsEnabled")
                    ?? QuietAccess.DeclaredMethod(t, "SetInputIsEnabled");
                if (set != null && set.GetParameters().Length == 1
                    && set.GetParameters()[0].ParameterType == typeof(bool))
                {
                    set.Invoke(ctrl, new object[] { true });
                    return 1;
                }
                PropertyInfo pi = QuietAccess.Property(t, "InputIsEnabled")
                    ?? QuietAccess.DeclaredProperty(t, "InputIsEnabled");
                if (pi != null && pi.CanWrite && pi.PropertyType == typeof(bool))
                {
                    pi.SetValue(ctrl, true, null);
                    return 1;
                }
                return 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} shopInputEnable FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static int RestoreSelectedEntryIndex(string reason)
        {
            if (!_stashedSelectedEntryIndex)
                return 0;
            try
            {
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                MemberInfo member = ctrl != null
                    ? FindSelectedEntryIndexMember(ctrl.GetType())
                    : null;
                int restored = 0;
                int want = _stashSelectedEntryIndex;
                if (ctrl != null && member != null)
                {
                    // TL-355: only write back a real stashed index (>=0).
                    if (want >= 0)
                    {
                        WriteMember(member, ctrl, want);
                        restored = 1;
                    }
                }
                _stashedSelectedEntryIndex = false;
                return restored;
            }
            catch (Exception ex)
            {
                _stashedSelectedEntryIndex = false;
                Plugin.Log?.LogWarning(
                    $"{LogTag} unparkIdx FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static MemberInfo _cachedSelectedEntryIndexMember;
        private static Type _cachedSelectedEntryIndexType;
        private static bool _selectedEntryIndexResolved;

        /// <summary>TL-591: idle warm-up resolves SelectedEntryIndex once for the open shop.</summary>
        internal static void WarmSelectedEntryIndex(Type type)
        {
            FindSelectedEntryIndexMember(type);
        }

        private static MemberInfo FindSelectedEntryIndexMember(Type type)
        {
            if (type == null)
                return null;
            // TL-426: cache once — DeclaredProperty miss on SelectedEntryIndex was ~43k lines.
            if (_selectedEntryIndexResolved
                && ReferenceEquals(_cachedSelectedEntryIndexType, type))
                return _cachedSelectedEntryIndexMember;

            string[] names =
            {
                "SelectedEntryIndex", "m_selectedEntryIndex", "selectedEntryIndex",
                "SelectedIndex", "m_selectedIndex",
            };
            MemberInfo found = null;
            for (Type walk = type; walk != null && walk != typeof(object) && found == null;
                 walk = walk.BaseType)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    PropertyInfo pi = QuietAccess.DeclaredProperty(walk, names[i]);
                    if (pi != null && pi.CanWrite)
                    {
                        found = pi;
                        break;
                    }
                    FieldInfo fi = QuietAccess.DeclaredField(walk, names[i]);
                    if (fi != null)
                    {
                        found = fi;
                        break;
                    }
                }
            }

            _cachedSelectedEntryIndexType = type;
            _cachedSelectedEntryIndexMember = found;
            _selectedEntryIndexResolved = true;
            return found;
        }

        private static object ReadMember(MemberInfo member, object target)
        {
            if (member is PropertyInfo pi)
                return pi.GetValue(target, null);
            if (member is FieldInfo fi)
                return fi.GetValue(target);
            return null;
        }

        private static void WriteMember(MemberInfo member, object target, int value)
        {
            // TL-364: bypass steal-gated SelectedEntryIndex setter prefix for park/freeze.
            bool prev = _allowSelectedEntryWrite;
            _allowSelectedEntryWrite = true;
            try
            {
                if (member is PropertyInfo pi)
                {
                    if (pi.PropertyType == typeof(int))
                        pi.SetValue(target, value, null);
                    else
                        pi.SetValue(target, Convert.ChangeType(value, pi.PropertyType), null);
                    return;
                }
                if (member is FieldInfo fi)
                {
                    if (fi.FieldType == typeof(int))
                        fi.SetValue(target, value);
                    else
                        fi.SetValue(target, Convert.ChangeType(value, fi.FieldType));
                }
            }
            finally
            {
                _allowSelectedEntryWrite = prev;
            }
        }

        private static int ClearShopEventSelection(string reason)
        {
            try
            {
                EventSystem es = EventSystem.current;
                if (es == null)
                    return 0;
                GameObject sel = es.currentSelectedGameObject;
                if (sel == null)
                    return 0;
                Transform wc = FindSoulShopWindowCanvas();
                bool underShop = wc != null && sel.transform != null &&
                                 sel.transform.IsChildOf(wc);
                if (!underShop && !SoulShopTraitPicker.IsPickerHost(sel.transform))
                {
                    // Still clear — OmniUI may hold selection outside WC.
                }
                if (SoulShopTraitPicker.IsPickerHost(sel.transform))
                    return 0;
                es.SetSelectedGameObject(null);
                return 1;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Fallback only: first PICK Button under picker host.
        /// Prefer <see cref="PickerInputNav.FixNavAndSelectCurrent"/> (TL-324/325).
        /// </summary>
        private static int StealSelectionOntoPicker(string reason)
        {
            try
            {
                if (!SoulShopTraitPicker.IsActive)
                    return 0;
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return 0;
                EventSystem es = EventSystem.current;
                if (es == null)
                    return 0;

                Button[] buttons = host.GetComponentsInChildren<Button>(true);
                Button pick = null;
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button b = buttons[i];
                    if (b == null || !b.isActiveAndEnabled || !b.interactable)
                        continue;
                    string n = b.gameObject.name ?? "";
                    if (n.IndexOf("PICK", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        pick = b;
                        break;
                    }
                    if (pick == null)
                        pick = b;
                }
                if (pick == null)
                    return 0;
                es.SetSelectedGameObject(pick.gameObject);
                return 1;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// TL-385/390: stash EventSystem.currentSelectedGameObject when it lives under Soul Shop
        /// (Buy/SELECT preferred — never bare Entry when Buy child exists). Call before mute/
        /// WMDUMMY when possible; ArmSteal keeps/upgrades.
        /// </summary>
        private static int StashShopEventSystemSelection(string reason)
        {
            try
            {
                if (_stashedShopEsSelected
                    && _stashShopEsSelected != null
                    && !_stashShopEsSelected.Equals(null))
                {
                    PreferBuySelectableInStash(reason + ".keep");
                    return 1;
                }

                EventSystem es = EventSystem.current;
                GameObject cur = es != null ? es.currentSelectedGameObject : null;
                if (cur == null || cur.Equals(null))
                {
                    // Fallback: resolve Buy/SELECT from parked index (no interactable gate).
                    GameObject fallback = TryResolveShopSelectedControlFromIndex();
                    if (fallback == null)
                    {
                        return 0;
                    }
                    cur = fallback;
                }
                else if (!IsUnderLiveSoulShop(cur.transform))
                {
                    return 0;
                }

                cur = PreferBuyUnder(cur) ?? cur;
                _stashShopEsSelected = cur;
                _stashedShopEsSelected = true;
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} esStash FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Close beat: clear EventSystem stash only. No SetSelectedGameObject.
        /// </summary>
        private static int RestoreShopEventSystemSelection(string reason)
        {
            try
            {
                _stashedShopEsSelected = false;
                _stashShopEsSelected = null;
                return 0;
            }
            catch (Exception ex)
            {
                _stashedShopEsSelected = false;
                _stashShopEsSelected = null;
                Plugin.Log?.LogWarning(
                    $"{LogTag} esStashClear FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-390: if stashed GO is Entry (or non-Buy), upgrade stash to Buy/SELECT child.
        /// </summary>
        private static void PreferBuySelectableInStash(string reason)
        {
            try
            {
                if (!_stashedShopEsSelected
                    || _stashShopEsSelected == null
                    || _stashShopEsSelected.Equals(null))
                    return;
                GameObject buy = PreferBuyUnder(_stashShopEsSelected);
                if (buy == null || ReferenceEquals(buy, _stashShopEsSelected))
                    return;
                _stashShopEsSelected = buy;
            }
            catch
            {
                // optional
            }
        }

        /// <summary>
        /// TL-390/417: prefer Buy/SELECT under an Entry (or self if already).
        /// TL-417: typed <see cref="SoulShopOmniUIBuyButton"/> / <see cref="OmniUIButton"/> first —
        /// Buy is MonoBehaviour, NOT Selectable (Selectable walk never finds it).
        /// Does NOT require interactable (mute may have cleared it).
        /// </summary>
        private static GameObject PreferBuyUnder(GameObject go)
        {
            if (go == null || go.Equals(null))
                return null;
            try
            {
                if (IsBuyOrSelectControl(go))
                    return go;

                // Climb to entry then search children.
                Transform entry = go.transform;
                for (Transform t = go.transform; t != null; t = t.parent)
                {
                    string n = t.name ?? "";
                    if (n.IndexOf("Entry", StringComparison.OrdinalIgnoreCase) >= 0
                        || t.GetComponent<SoulShopOmniUIEntry>() != null)
                    {
                        entry = t;
                        break;
                    }
                }

                // TL-417: typed OmniUIBuyButton (product SELECT/BUY) — primary path.
                SoulShopOmniUIBuyButton[] buys =
                    entry.GetComponentsInChildren<SoulShopOmniUIBuyButton>(true);
                GameObject bestBuy = null;
                for (int i = 0; i < buys.Length; i++)
                {
                    SoulShopOmniUIBuyButton b = buys[i];
                    if (b == null || b.gameObject == null)
                        continue;
                    if (!b.gameObject.activeInHierarchy && !b.isActiveAndEnabled)
                        continue;
                    if (b.isActiveAndEnabled)
                        return b.gameObject;
                    if (bestBuy == null)
                        bestBuy = b.gameObject;
                }
                if (bestBuy != null)
                    return bestBuy;

                // Typed OmniUIButton fallback (name/Buy heuristics).
                OmniUIButton[] omnis = entry.GetComponentsInChildren<OmniUIButton>(true);
                GameObject bestOmni = null;
                for (int i = 0; i < omnis.Length; i++)
                {
                    OmniUIButton o = omnis[i];
                    if (o == null || o.gameObject == null)
                        continue;
                    if (!IsBuyOrSelectControl(o.gameObject))
                        continue;
                    if (!o.gameObject.activeInHierarchy && !o.isActiveAndEnabled)
                        continue;
                    if (o.isActiveAndEnabled)
                        return o.gameObject;
                    if (bestOmni == null)
                        bestOmni = o.gameObject;
                }
                if (bestOmni != null)
                    return bestOmni;

                // Legacy Selectable walk (Toggle/Choose may be Selectable-derived).
                Selectable[] sels = entry.GetComponentsInChildren<Selectable>(true);
                GameObject best = null;
                for (int i = 0; i < sels.Length; i++)
                {
                    Selectable s = sels[i];
                    if (s == null || s.gameObject == null)
                        continue;
                    if (!s.gameObject.activeInHierarchy && !s.isActiveAndEnabled)
                        continue;
                    if (!IsBuyOrSelectControl(s.gameObject))
                        continue;
                    if (s.isActiveAndEnabled)
                        return s.gameObject;
                    if (best == null)
                        best = s.gameObject;
                }
                return best;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsBuyOrSelectControl(GameObject go)
        {
            if (go == null)
                return false;
            // TL-417: typed Buy first (MonoBehaviour, not Selectable).
            if (go.GetComponent<SoulShopOmniUIBuyButton>() != null)
                return true;
            string n = go.name ?? "";
            OmniUIButton omni = go.GetComponent<OmniUIButton>();
            string tn = omni != null
                ? (omni.GetType().Name ?? "")
                : (go.GetComponent<Selectable>() != null
                    ? (go.GetComponent<Selectable>().GetType().Name ?? "")
                    : "");
            if (tn.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                || tn.IndexOf("Toggle", StringComparison.OrdinalIgnoreCase) >= 0
                || tn.IndexOf("Choose", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Select Button", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        // TL-391/FB-013: PinShopSelectedVisuals / visualPin tick RETIRED in 1.0.120.

        private static bool IsUnderLiveSoulShop(Transform t)
        {
            if (t == null)
                return false;
            try
            {
                if (SoulShopTraitPicker.IsPickerHost(t))
                    return false;
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null || ctrl.transform == null)
                    return false;
                return t == ctrl.transform || t.IsChildOf(ctrl.transform);
            }
            catch
            {
                return false;
            }
        }

        private static GameObject TryResolveShopSelectedControlFromIndex()
        {
            try
            {
                if (!_stashedSelectedEntryIndex || _stashSelectedEntryIndex < 0)
                    return null;
                SoulShopOmniUIWindowController ctrl = FindLiveSoulShopController();
                if (ctrl == null)
                    return null;
                SoulShopOmniUIEntry[] entries =
                    ctrl.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
                if (entries == null || entries.Length == 0)
                    return null;
                var live = new List<SoulShopOmniUIEntry>(entries.Length);
                for (int i = 0; i < entries.Length; i++)
                {
                    SoulShopOmniUIEntry e = entries[i];
                    if (e == null || e.gameObject == null || !e.gameObject.activeInHierarchy)
                        continue;
                    if (SoulShopTraitPicker.IsPickerHost(e.transform))
                        continue;
                    live.Add(e);
                }
                if (_stashSelectedEntryIndex >= live.Count)
                    return null;
                SoulShopOmniUIEntry entry = live[_stashSelectedEntryIndex];
                if (entry == null)
                    return null;
                // TL-390: prefer Buy/SELECT under entry — do NOT require interactable (mute may
                // have cleared it). Never return bare Entry when a Buy child exists.
                GameObject buy = PreferBuyUnder(entry.gameObject);
                if (buy != null)
                    return buy;
                Selectable[] sels = entry.GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < sels.Length; i++)
                {
                    Selectable s = sels[i];
                    if (s == null || s.gameObject == null)
                        continue;
                    if (!s.isActiveAndEnabled && !s.gameObject.activeInHierarchy)
                        continue;
                    string tn = s.GetType().Name ?? "";
                    string nn = s.gameObject.name ?? "";
                    if (tn.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Toggle", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Choose", StringComparison.OrdinalIgnoreCase) >= 0
                        || nn.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                        || nn.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0)
                        return s.gameObject;
                }
                for (int i = 0; i < sels.Length; i++)
                {
                    Selectable s = sels[i];
                    if (s != null && s.isActiveAndEnabled)
                        return s.gameObject;
                }
                // Last resort Entry — PreferBuyUnder already failed.
                return entry.gameObject;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Active live controller is cached (Tick + Harmony prefixes call this per frame);
        /// inactive results are not cached so a reopened shop is found again.
        /// </summary>
        /// <summary>C5: warm live controller only. Null means the caller must scan.</summary>
        internal static SoulShopOmniUIWindowController TryGetCachedLiveController(bool requireEnabled)
        {
            try
            {
                SoulShopOmniUIWindowController c = _liveCtrlCache;
                if (c == null || c.Equals(null) || c.gameObject == null)
                    return null;
                if (!c.gameObject.scene.IsValid())
                    return null;
                if (SoulShopTraitPicker.IsPickerHost(c.transform))
                    return null;
                if (!c.gameObject.activeInHierarchy)
                    return null;
                if (requireEnabled && !c.enabled)
                    return null;
                return c;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>C5: warm WindowCanvas for the cached live controller. Null means scan.</summary>
        internal static Transform TryGetCachedWindowCanvas()
        {
            try
            {
                SoulShopOmniUIWindowController c = TryGetCachedLiveController(requireEnabled: false);
                if (c == null)
                    return null;
                if (!ReferenceEquals(c, _windowCanvasCtrl) || _windowCanvasCache == null
                    || _windowCanvasCache.Equals(null))
                    return null;
                if (_windowCanvasCache.gameObject == null
                    || !_windowCanvasCache.gameObject.scene.IsValid())
                    return null;
                return _windowCanvasCache;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>TL-588: OnOpen stores the live shop and skips picker-host instances.</summary>
        internal static void NoteSoulShopOpened(SoulShopOmniUIWindowController shop)
        {
            try
            {
                if (shop == null || shop.Equals(null) || shop.transform == null)
                    return;
                if (SoulShopTraitPicker.IsPickerHost(shop.transform))
                    return;
                OpenShop = shop;
                _liveCtrlCache = shop;
                SoulShopTraitPicker.NoteShopOpenedForWarmup(shop);
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>
        /// TL-588: OnClose clears the handle only when that close actually ran.
        /// Picker-host closes and swallowed shop closes leave the open shop set.
        /// </summary>
        internal static void NoteSoulShopClosed(SoulShopOmniUIWindowController shop)
        {
            try
            {
                if (shop == null || shop.Equals(null))
                    return;
                if (shop.transform != null && SoulShopTraitPicker.IsPickerHost(shop.transform))
                    return;
                if (SoulShopOverlaySession.IsShopInert || IsPostCloseEscSwallow)
                    return;
                if (OpenShop != null && !ReferenceEquals(OpenShop, shop))
                    return;
                ClearOpenSoulShop();
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>TL-588: scene unload drops the open-shop handle and the live cache.</summary>
        internal static void ClearOpenSoulShop()
        {
            OpenShop = null;
            _liveCtrlCache = null;
        }

        private static SoulShopOmniUIWindowController FindLiveSoulShopController()
        {
            try
            {
                SoulShopOmniUIWindowController shop = OpenShop;
                if (shop == null || shop.Equals(null) || shop.gameObject == null)
                    return null;
                if (!shop.gameObject.scene.IsValid())
                    return null;
                if (SoulShopTraitPicker.IsPickerHost(shop.transform))
                    return null;
                if (!shop.gameObject.activeInHierarchy)
                    return null;
                _liveCtrlCache = shop;
                return shop;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>TL-591: tracked open shop WindowCanvas. Callers scan only on a miss.</summary>
        internal static Transform FindSoulShopWindowCanvas()
        {
            try
            {
                SoulShopOmniUIWindowController c = FindLiveSoulShopController();
                if (c == null)
                    return null;
                if (ReferenceEquals(c, _windowCanvasCtrl) && _windowCanvasCache != null)
                    return _windowCanvasCache;
                _windowCanvasCtrl = c;
                _windowCanvasCache = FindNamed(c.transform, "WindowCanvas");
                return _windowCanvasCache;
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

        private static string BuildPath(Transform t)
        {
            if (t == null)
                return "(null)";
            var sb = new System.Text.StringBuilder();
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
