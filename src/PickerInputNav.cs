using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.151: scroll ease locked 0.07s (ScrollEaseDuration knob removed); Rewired hold-repeat
    /// always on (EnableRewiredHoldRepeat removed); TL-434 retarget probe deleted.
    /// 1.0.137: TL-501 ScrollEaseDuration default 0.15 clamp; TL-503 [PICKNUDGE] deleted.
    /// Keep TL-497 ScrollBarInput_RL off; TL-498 SplitRow flush;
    /// TL-493 noTallMid + 1.0.134 padless.
    /// 1.0.136: TL-497/498/499.
    /// 1.0.131: TL-491 equals-norm Scrollbar.value allow (|value−SR.norm|≤0.0005 via
    /// bar→SR map); delete TL-481 TickWheelScrollbarThumbSync. Keep TL-486 probes
    /// (BEGIN/END) + TL-484 band + TL-479/480/472/471/469/463…. Tag [PICKINPUT].
    /// 1.0.130: TL-484 per-entry [minNorm,maxNorm] bar band; TL-486 Opus wheel/thumb
    /// diagnostic probes (default ON, BEGIN/END). Keep TL-481 Tick sync (probes only — no
    /// equals-norm allow fix). Keep TL-479/480/472/471/469/463….
    /// 1.0.129: TL-479 direction-only half-neighbor pad; TL-481 wheel→scrollbar thumb sync;
    /// keep TL-472 slim + TL-471 pad amount + TL-469 + TL-463….
    /// 1.0.128.1: TL-472 slim — mouse Submit is not Confirm (kbd/controller only →
    /// TryActivateFocusedPick; mouse via OnPointerClick). Drop post-Confirm mouse skip +
    /// mouseConfirmSkip helper/budget. Keep TL-471 half-neighbor pad + TL-469 warn clean.
    /// 1.0.127 hold-hitch cuts on 1.0.126.1: TL-463 ForceUpdateCanvases open-only + open
    /// bounds cache; TL-465 tween reflection/handle cache + skip double Stop; TL-466 drop
    /// per-step GIC/ApplyHovered-all/ClearPickSelectedBg (paint prev+next; Select/Deselect);
    /// TL-464 delete unused step logs; TL-459/461 hardcodes. Keep TL-450 two scroll methods
    /// (Stop leaves bar; cancel-restart).
    /// </summary>
    internal static class PickerInputNav
    {
        public const string LogTag = "[PICKINPUT]";

        // TL-497: product disable ScrollBarInput_RL on picker host while open (nudge culprit).
        private static readonly List<Behaviour> _stashedScrollBarInputRl = new List<Behaviour>(4);
        private static readonly List<bool> _stashedScrollBarInputRlEnabled = new List<bool>(4);
        private static bool _scrollBarInputRlDisabled;

        // TL-344/351/371: picker ScrollRect/Scrollbar key mute armed for open lifetime.
        private static bool _pickerScrollKeyMuted;
        private static bool _barMovePatchInstalled;
        // --- TL-486: wheel-adjacent SR norm block budget (open probe fields deleted TL-518/F-7) ---
        /// <summary>Dedicated budget for blockSrNorm near OnScroll so open path can't silence wheel.</summary>
        /// <summary>TL-486/491: bar instance id → linked ScrollRect (open harden).</summary>
        private static readonly Dictionary<int, ScrollRect> _barToSrMap = new Dictionary<int, ScrollRect>(4);
        /// <summary>TL-371/395: allow just-in-view / open-sync / TweenManager bar writes.</summary>
        private static bool _allowPickerSrNorm;
        /// <summary>TL-362: internal PICK index (keys + hover). -1 = unset.</summary>
        private static int _pickIndex = -1;

        // TL-404/418/501: TweenManager on bar.value, Quad.EaseInOut; ease locked by DumDum.
        public const float ScrollEaseSeconds = 0.07f;
        // Must not contain "ScrollTween": StopAllTweensContaining would also kill native OmniUI AutoScroll.
        private const string ScrollTweenId = "TL_PickerScroll";
        private const float ScrollEaseArriveEps = 0.0005f;
        private const float ScrollEaseMaxTail = 0.5f;
        private static ScrollRect _easeSr;
        private static Scrollbar _easeBar;
        /// <summary>TL-465: returned Tween handle (native m_scrollTween style).</summary>
        private static object _easeTween;
        private static float _easeStart;
        private static float _easeTo;
        private static bool _easeActive;
        /// <summary>True while picker scroll TweenManager ease is in flight.</summary>
        public static bool IsScrollEaseActive => _easeActive;

        // TL-463/471: open-layout bounds + prefix tops for absFlush (ForceUpdate open-only).
        private struct OpenRowBounds
        {
            public float EntryTopDist;
            public float EntryBotDist;
            public float EntryH;
            /// <summary>TL-471: prefix sum of heights to this row's top (same as EntryTopDist).</summary>
            public float PrefixTop;
        }
        private static GameObject _openBoundsHost;
        private static float _openContentH;
        private static float _openViewH;
        private static float _openOverflow;
        private static OpenRowBounds[] _openRowBounds;

        // 1.0.150 O2: all-row bounds kept across close.
        private struct StoredRowBounds
        {
            public int RowId;
            public OpenRowBounds Bounds;
        }
        private static GameObject _allRowHost;
        private static StoredRowBounds[] _allRowBounds;
        private static float _allContentH;
        private static float _allViewH;
        private static int _allListGen;
        private static int _allShellGen;
        private static int _allScreenW;
        private static int _allScreenH;
        private static float _allScale;

        // 1.0.150 O4: Town fill cursor.
        private static int _townFillIndex;
        private static Button[] _townFillButtons;
        private static StoredRowBounds[] _townFillRows;
        private static ScrollRect _townFillSr;
        private static RectTransform _townFillView;
        private static GameObject _townFillHost;

        // TL-465: cache IsPickerHost for Harmony bar/SR prefixes (instance id → under picker).
        private static int _pickerHostBarId;
        private static bool _pickerHostBarOk;
        private static int _pickerHostSrId;
        private static bool _pickerHostSrOk;

        private const string RewiredVerticalAction = "Window_Vertical";
        private static readonly object[] RewiredVerticalArgs = { RewiredVerticalAction };
        // TL-607: keyboard and controller Confirm stay on Window_Confirm. Unity Submit fallback stays.
        private static readonly string[] RewiredConfirmNames =
        {
            "Window_Confirm",
        };
        private static object[][] _rewiredConfirmArgs;
        private static bool _rwResolveTried;
        private static object _rwPlayer;
        private static MethodInfo _rwGetButtonDown;
        private static MethodInfo _rwGetButtonRepeating;
        private static MethodInfo _rwGetNegButtonRepeating;
        private static bool _rwVerticalOk;

        /// <summary>TL-449: enabled PICK list is fixed for the picker's open lifetime.</summary>
        private static List<Button> _enabledPickCache;
        private static GameObject _enabledPickCacheHost;
        /// <summary>TL-466: hover comps parallel to <see cref="_enabledPickCache"/> (no per-step GIC).</summary>
        private static List<Patches.UiModExperiments.PlayerCardPickButtonHover> _enabledHoverCache;

        /// <summary>TL-457: the SELECT press that opened the picker must not confirm a PICK.</summary>
        private static int _openFrame = -1000;

        /// <summary>TL-362: clear internal index on picker close.</summary>
        public static void ResetPickIndex()
        {
            _pickIndex = -1;
            InvalidateEnabledPickCache();
            // O2: drop the enabled-index map for this open; keep the all-row store.
            InvalidateOpenBoundsCache();
            InvalidatePickerHostCache();
            // Close: Stop leave-live (ok — picker going away); not a Tick disarm.
            CancelScrollEase();
            RestorePickerScrollBarInputRl("close");
        }

        /// <summary>
        /// TL-497: disable only <c>ScrollBarInput_RL</c> on the picker host (confirmed nudge
        /// writer). Do not touch ScrollRectAutoScroller or other helpers. Restore on close.
        /// </summary>
        private static void DisablePickerScrollBarInputRl(string reason)
        {
            RestorePickerScrollBarInputRl("pre");
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return;
                Behaviour[] all = host.GetComponentsInChildren<Behaviour>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Behaviour b = all[i];
                    if (b == null)
                        continue;
                    string tn = b.GetType().Name ?? "";
                    if (tn.IndexOf("ScrollBarInput_RL", StringComparison.Ordinal) < 0)
                        continue;
                    _stashedScrollBarInputRl.Add(b);
                    _stashedScrollBarInputRlEnabled.Add(b.enabled);
                    if (b.enabled)
                        b.enabled = false;
                }
                _scrollBarInputRlDisabled = true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} scrollBarInputRlOff FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        private static void RestorePickerScrollBarInputRl(string reason)
        {
            if (!_scrollBarInputRlDisabled && _stashedScrollBarInputRl.Count == 0)
                return;
            try
            {
                for (int i = 0; i < _stashedScrollBarInputRl.Count; i++)
                {
                    Behaviour b = _stashedScrollBarInputRl[i];
                    if (b == null || b.Equals(null))
                        continue;
                    b.enabled = _stashedScrollBarInputRlEnabled[i];
                }
            }
            catch { /* optional */ }
            _stashedScrollBarInputRl.Clear();
            _stashedScrollBarInputRlEnabled.Clear();
            _scrollBarInputRlDisabled = false;
        }

        /// <summary>
        /// TL-351/371: Harmony-prefix Scrollbar.OnMove + ScrollRect/Scrollbar value setters under
        /// picker — block key/controller scroll; mouse drag/wheel kept. One-time install.
        /// </summary>
        public static int Install(Harmony harmony)
        {
            if (harmony == null || _barMovePatchInstalled)
                return _barMovePatchInstalled ? 1 : 0;
            int n = 0;
            try
            {
                MethodInfo onMove = AccessTools.DeclaredMethod(
                        typeof(Scrollbar), "OnMove", new[] { typeof(AxisEventData) })
                    ?? AccessTools.Method(
                        typeof(Scrollbar), "OnMove", new[] { typeof(AxisEventData) })
                    ?? AccessTools.Method(typeof(Scrollbar), "OnMove");
                if (onMove != null)
                {
                    harmony.Patch(
                        onMove,
                        prefix: new HarmonyMethod(
                            typeof(PickerInputNav),
                            nameof(Prefix_BlockPickerScrollbarOnMove)));
                    n++;
                }
                // Also Selectable.OnMove if Scrollbar inherits without override — instance filter.
                MethodInfo selMove = AccessTools.DeclaredMethod(
                        typeof(Selectable), "OnMove", new[] { typeof(AxisEventData) })
                    ?? AccessTools.Method(
                        typeof(Selectable), "OnMove", new[] { typeof(AxisEventData) });
                if (selMove != null && !ReferenceEquals(selMove, onMove))
                {
                    harmony.Patch(
                        selMove,
                        prefix: new HarmonyMethod(
                            typeof(PickerInputNav),
                            nameof(Prefix_BlockPickerSelectableOnMove)));
                    n++;
                }

                // TL-371: block ScrollRect.verticalNormalizedPosition setter from key paths.
                PropertyInfo srNorm = AccessTools.Property(
                    typeof(ScrollRect), "verticalNormalizedPosition");
                MethodInfo srNormSet = srNorm != null && srNorm.CanWrite ? srNorm.GetSetMethod() : null;
                if (srNormSet != null)
                {
                    harmony.Patch(
                        srNormSet,
                        prefix: new HarmonyMethod(
                            typeof(PickerInputNav),
                            nameof(Prefix_BlockPickerScrollRectNorm)));
                    n++;
                }
                // TL-371: block Scrollbar.value setter from key paths (OnMove → value).
                PropertyInfo barVal = AccessTools.Property(typeof(Scrollbar), "value");
                MethodInfo barValSet = barVal != null && barVal.CanWrite ? barVal.GetSetMethod() : null;
                if (barValSet != null)
                {
                    harmony.Patch(
                        barValSet,
                        prefix: new HarmonyMethod(
                            typeof(PickerInputNav),
                            nameof(Prefix_BlockPickerScrollbarValue)));
                    n++;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} Install FAIL ex={ex.GetType().Name}:{ex.Message}");
            }

            _barMovePatchInstalled = n > 0;
            // --- TL-486 BEGIN: Install marker bits (revert: drop tl486 from this log) ---
            // --- TL-486 END ---
            return n;
        }

        /// <summary>
        /// TL-395: write linked verticalScrollbar.value = 1 (top). Skip if no bar.
        /// Used by PlayerCard open/finalize / inject paths (FB-003…005 retired).
        /// </summary>
        public static int WriteScrollTopBarOnly(ScrollRect sr, string reason)
        {
            try
            {
                if (sr == null || sr.Equals(null))
                    return 0;
                Scrollbar bar = sr.verticalScrollbar;
                if (bar == null || bar.Equals(null))
                {
                    return 0;
                }
                bool prev = _allowPickerSrNorm;
                _allowPickerSrNorm = true;
                try { bar.value = 1f; }
                finally { _allowPickerSrNorm = prev; }
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} scrollTop FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-324 + TL-325 + TL-330 + TL-338 + TL-344 + TL-351 + TL-362: ensure Buttons, one-time
        /// scrollbar/ScrollRect key harden (nav=None), PICK nav=None (Tick-only), select current
        /// via ApplyPickSelection (no pin/restore).
        /// </summary>
        public static int FixNavAndSelectCurrent(string reason)
        {
            InvalidateEnabledPickCache();
            GameObject openHost = SoulShopTraitPicker.TryGetActiveHost();
            if (!AllRowBoundsKeyMatches(openHost))
            {
                InvalidateOpenBoundsCache();
                InvalidateAllRowBoundsCache();
            }
            else
            {
                // Keep all-row store; enabled map is rebuilt on ScrollOnOpen.
                InvalidateOpenBoundsCache();
            }
            InvalidatePickerHostCache();
            _openFrame = Time.frameCount;
            if (_rwPlayer == null)
                _rwResolveTried = false;
            int selected = 0;
            EnsurePickerPickButtons(reason);
            FixPickerScrollbarNavigation(reason);
            MutePickerScrollRectKeyInput(reason);
            WirePickerPickNavigation(reason);
            selected = SelectCurrentTraitEntry(reason); 
            // TL-497: disable ScrollBarInput_RL on host (nudge writer); restore on close.
            DisablePickerScrollBarInputRl(reason);
            return selected;
        }

        /// <summary>
        /// TL-324/338/344/351/362/406: while picker+steal armed, Up/Down/W/S bump internal PICK
        /// index then ApplyPickSelection; game Confirm activates focused PICK. No pin/restore.
        /// Mouse drag/wheel free.
        /// </summary>
        public static void TickVerticalCycle()
        {
            try
            {
                if (!SoulShopTraitPicker.IsActive || SoulShopTraitPicker.IsClosing)
                    return;
                if (!SoulShopConfirmSteal.IsStealArmed)
                    return;

                // Light backup only — do not reassert bar nav every key (TL-351).
                EnsureSelectionNotOnPickerScrollbar("tick");

                // TL-406: kbd/controller Confirm → ApplyPick on focused PICK — not KeyCode.
                // TL-472 slim: mouse Submit is filtered in TryReadGameConfirmJustPressed;
                // deliberate mouse activate is OnPointerClick only.
                if (TryReadGameConfirmJustPressed())
                {
                    int sinceOpen = Time.frameCount - _openFrame;
                    if (sinceOpen <= 1)
                    {
                        return;
                    }
                    TryActivateFocusedPick("gameConfirm");
                    return;
                }

                string stepSrc;
                int delta = ReadVerticalStepDelta(out stepSrc);
                if (delta == 0)
                    return;
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                    return;

                int from = ResolvePickIndex(enabled);
                int count = enabled.Count;
                int next = ((from + delta) % count + count) % count;

                ApplyPickSelection(next, "tick");
                EnsureSelectionNotOnPickerScrollbar("tickAfter");
            }
            catch
            {
                // Input optional
            }
        }

        /// <summary>
        /// TL-406: activate focused/internal PICK via ApplyPick (parity with mouse click).
        /// </summary>
        public static int TryActivateFocusedPick(string reason)
        {
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return 0;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                    return 0;
                int idx = ResolvePickIndex(enabled);
                if (idx < 0 || idx >= enabled.Count)
                    return 0;
                Button pick = enabled[idx];
                if (pick == null)
                    return 0;
                var hover = pick.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>();
                if (hover == null || !hover.PickEnabled)
                    return 0;
                SoulShopTraitPicker.ApplyPick(hover.Option, hover.RowName);
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} confirmPick FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-406: kbd/controller Confirm just-pressed via Rewired / Input Submit — never
        /// hardcoded KeyCode.Return/Space. TL-472 slim: mouse-driven Submit must not count
        /// as Confirm (Unity/Rewired often map left-click → Submit); mouse activates only
        /// via OnPointerClick.
        /// </summary>
        private static bool TryReadGameConfirmJustPressed()
        {
            // TL-472: mouse button down this frame → not Confirm (Submit is mouse-driven).
            try
            {
                if (Input.GetMouseButtonDown(0)
                    || Input.GetMouseButtonDown(1)
                    || Input.GetMouseButtonDown(2))
                    return false;
            }
            catch { /* optional */ }
            try
            {
                if (TryReadRewiredConfirmDown())
                    return true;
            }
            catch { /* optional */ }
            try
            {
                // Unity Input Manager "Submit" (game binding) — not a raw KeyCode.
                if (Input.GetButtonDown("Submit"))
                    return true;
            }
            catch { /* optional */ }
            return false;
        }

        private static bool TryReadRewiredConfirmDown()
        {
            if (!TryResolveRewired() || _rwGetButtonDown == null)
                return false;
            if (_rewiredConfirmArgs == null)
            {
                _rewiredConfirmArgs = new object[RewiredConfirmNames.Length][];
                for (int i = 0; i < RewiredConfirmNames.Length; i++)
                    _rewiredConfirmArgs[i] = new object[] { RewiredConfirmNames[i] };
            }
            for (int i = 0; i < _rewiredConfirmArgs.Length; i++)
            {
                if (InvokeRewiredBool(_rwGetButtonDown, _rewiredConfirmArgs[i]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// TL-447/448: one PICK step per Rewired Window_Vertical repeat (press frame + hold
        /// repeat, same as the shop list). Positive axis = Up (BaseOmniUIWindowController
        /// OnVerticalInputHandler). When Rewired is used, KeyDown is not also read — the two
        /// can land on different frames and double-step a tap.
        /// </summary>
        private static int ReadVerticalStepDelta(out string source)
        {
            if (TryResolveRewired() && _rwVerticalOk)
            {
                source = "rewired";
                if (InvokeRewiredBool(_rwGetButtonRepeating, RewiredVerticalArgs))
                    return -1;
                if (InvokeRewiredBool(_rwGetNegButtonRepeating, RewiredVerticalArgs))
                    return 1;
                return 0;
            }
            source = "keyDown";
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
                return -1;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                return 1;
            return 0;
        }

        private static bool InvokeRewiredBool(MethodInfo method, object[] args)
        {
            if (method == null || _rwPlayer == null)
                return false;
            try
            {
                object r = method.Invoke(_rwPlayer, args);
                return r is bool b && b;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>TL-591: idle warm-up resolves Rewired before the picker opens.</summary>
        internal static void WarmRewired()
        {
            TryResolveRewired();
        }

        /// <summary>
        /// TL-591: shop input this frame. Does not resolve Rewired; warm-up skips those frames.
        /// </summary>
        internal static bool InputArrivedThisFrame()
        {
            try
            {
                if (Input.anyKeyDown)
                    return true;
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)
                    || Input.GetMouseButtonDown(2))
                    return true;
                Vector2 scroll = Input.mouseScrollDelta;
                if (scroll.sqrMagnitude > 0.0001f)
                    return true;
            }
            catch
            {
                // optional
            }

            try
            {
                if (Input.GetButtonDown("Submit"))
                    return true;
            }
            catch
            {
                // optional
            }

            if (_rwPlayer == null)
                return false;
            try
            {
                if (_rwGetButtonDown != null)
                {
                    for (int i = 0; i < RewiredConfirmNames.Length; i++)
                    {
                        if (InvokeRewiredBool(_rwGetButtonDown, new object[] { RewiredConfirmNames[i] }))
                            return true;
                    }
                }
                if (_rwVerticalOk)
                {
                    if (InvokeRewiredBool(_rwGetButtonRepeating, RewiredVerticalArgs)
                        || InvokeRewiredBool(_rwGetNegButtonRepeating, RewiredVerticalArgs))
                        return true;
                }
            }
            catch
            {
                // optional
            }
            return false;
        }

        /// <summary>
        /// Cached Rewired player 0 + methods. One attempt per picker open while unresolved
        /// (FixNavAndSelectCurrent re-arms); never per frame.
        /// </summary>
        private static bool TryResolveRewired()
        {
            if (_rwPlayer != null)
                return true;
            if (_rwResolveTried)
                return false;
            _rwResolveTried = true;
            string miss = "";
            try
            {
                Type reInput = Type.GetType("Rewired.ReInput, Rewired_Core")
                    ?? AccessTools.TypeByName("Rewired.ReInput");
                if (reInput == null)
                    miss = "ReInput";
                else
                {
                    PropertyInfo readyProp = AccessTools.Property(reInput, "isReady");
                    if (readyProp != null && readyProp.GetValue(null, null) is bool ready && !ready)
                        miss = "notReady";
                    object players = null;
                    if (miss.Length == 0)
                    {
                        PropertyInfo playersProp = AccessTools.Property(reInput, "players");
                        players = playersProp != null ? playersProp.GetValue(null, null) : null;
                        if (players == null)
                            miss = "players";
                    }
                    object player = null;
                    if (miss.Length == 0)
                    {
                        MethodInfo getPlayer = AccessTools.Method(
                            players.GetType(), "GetPlayer", new[] { typeof(int) });
                        player = getPlayer != null ? getPlayer.Invoke(players, new object[] { 0 }) : null;
                        if (player == null)
                            miss = "player";
                    }
                    if (miss.Length == 0)
                    {
                        Type pt = player.GetType();
                        _rwGetButtonDown = AccessTools.Method(pt, "GetButtonDown", new[] { typeof(string) });
                        _rwGetButtonRepeating = AccessTools.Method(
                            pt, "GetButtonRepeating", new[] { typeof(string) });
                        _rwGetNegButtonRepeating = AccessTools.Method(
                            pt, "GetNegativeButtonRepeating", new[] { typeof(string) });
                        _rwVerticalOk = _rwGetButtonRepeating != null
                            && _rwGetNegButtonRepeating != null
                            && RewiredActionExists(reInput, RewiredVerticalAction);
                        _rwPlayer = player;
                    }
                }
            }
            catch (Exception ex)
            {
                miss = "ex:" + ex.GetType().Name;
                _rwPlayer = null;
            }
            return _rwPlayer != null;
        }

        private static bool RewiredActionExists(Type reInput, string actionName)
        {
            try
            {
                PropertyInfo mappingProp = AccessTools.Property(reInput, "mapping");
                object mapping = mappingProp != null ? mappingProp.GetValue(null, null) : null;
                if (mapping == null)
                    return false;
                MethodInfo getAction = AccessTools.Method(
                    mapping.GetType(), "GetAction", new[] { typeof(string) });
                return getAction != null && getAction.Invoke(mapping, new object[] { actionName }) != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// TL-363: hover enter on a PICK → set internal index → ApplyPickSelection.
        /// Exit does not clear (native: hover moves selection; leaving does not deselect).
        /// </summary>
        public static void NotifyHoverPick(Patches.UiModExperiments.PlayerCardPickButtonHover hover)
        {
            try
            {
                if (hover == null || !hover.PickEnabled)
                    return;
                if (!SoulShopTraitPicker.IsActive)
                    return;
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                    return;
                int idx = -1;
                for (int i = 0; i < enabled.Count; i++)
                {
                    Button b = enabled[i];
                    if (b == null)
                        continue;
                    var h = b.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>();
                    if (ReferenceEquals(h, hover) || (h != null && h.gameObject == hover.gameObject))
                    {
                        idx = i;
                        break;
                    }
                }
                if (idx < 0)
                    return;
                ApplyPickSelection(idx, "hover");
            }
            catch
            {
                // optional
            }
        }

        /// <summary>
        /// TL-362/363/450/466: select PICK[i]; open = exclusive paint + ClearPickSelectedBg;
        /// move = Select/Deselect + paint prev+next only (no GIC / ApplyHovered-all).
        /// Scroll via <see cref="ScrollOnOpen"/> or <see cref="ScrollOnPickIndexChange"/> only.
        /// </summary>
        public static int ApplyPickSelection(int index, string reason)
        {
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return 0;
                EventSystem es = EventSystem.current;
                if (es == null)
                    return 0;

                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                {
                    return 0;
                }

                int prev = _pickIndex;
                int count = enabled.Count;
                int i = ((index % count) + count) % count;
                _pickIndex = i;

                Button dest = enabled[i];
                if (dest == null)
                    return 0;

                Patches.UiModExperiments.PlayerCardPickButtonHover hover =
                    ResolveCachedHover(i, dest);

                bool open = IsOpenScrollReason(reason);

                // EventSystem Select/Deselect drives OnSelect/OnDeselect → ApplyHovered.
                es.SetSelectedGameObject(dest.gameObject);

                int bgCleared = 0;
                if (open)
                {
                    // Open: exclusive paint from cached PICKs (no tree GIC) + clear Selected BG once.
                    PaintExclusiveFromCache(hover);
                    bgCleared = ClearPickSelectedBg(host, reason);
                }
                else
                {
                    // TL-466: paint prev+next only (Select/Deselect already ran for moves).
                    PaintPrevNextFromCache(prev, i, hover);
                }

                int scrolled = open
                    ? ScrollOnOpen(dest, hover, reason)
                    : ScrollOnPickIndexChange(i, reason);

                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} applyPick FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static Patches.UiModExperiments.PlayerCardPickButtonHover ResolveCachedHover(
            int index, Button dest)
        {
            if (_enabledHoverCache != null
                && index >= 0
                && index < _enabledHoverCache.Count
                && _enabledHoverCache[index] != null)
                return _enabledHoverCache[index];
            return dest != null
                ? dest.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>()
                : null;
        }

        private static void PaintExclusiveFromCache(
            Patches.UiModExperiments.PlayerCardPickButtonHover selected)
        {
            if (_enabledHoverCache == null)
                return;
            for (int h = 0; h < _enabledHoverCache.Count; h++)
            {
                var hover = _enabledHoverCache[h];
                if (hover == null)
                    continue;
                try { hover.ApplyHovered(ReferenceEquals(hover, selected)); }
                catch { /* optional */ }
            }
        }

        private static void PaintPrevNextFromCache(
            int prevIndex,
            int nextIndex,
            Patches.UiModExperiments.PlayerCardPickButtonHover nextHover)
        {
            if (_enabledHoverCache == null)
                return;
            if (prevIndex >= 0
                && prevIndex < _enabledHoverCache.Count
                && prevIndex != nextIndex)
            {
                var prevHover = _enabledHoverCache[prevIndex];
                if (prevHover != null)
                {
                    try { prevHover.ApplyHovered(false); }
                    catch { /* optional */ }
                }
            }
            if (nextHover != null)
            {
                try { nextHover.ApplyHovered(true); }
                catch { /* optional */ }
            }
        }

        /// <summary>
        /// TL-450/423/433/463/484: on pickIndex change — per-entry [minNorm,maxNorm] band
        /// from open-cached geometry + TweenManager live → band edge (no ForceUpdateCanvases).
        /// If tween active: Stop leaves bar, then new from live.
        /// Open-center excluded (use <see cref="ScrollOnOpen"/>). Caller = pick change only.
        /// </summary>
        public static int ScrollOnPickIndexChange(int pickIndex, string reason)
        {
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return 0;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                    return 0;
                int i = pickIndex;
                if (i < 0)
                    i = 0;
                if (i >= enabled.Count)
                    i = enabled.Count - 1;
                Button pick = enabled[i];
                if (pick == null)
                    return 0;
                var hover = ResolveCachedHover(i, pick);

                ScrollRect sr = pick.GetComponentInParent<ScrollRect>();
                if (sr == null || sr.content == null)
                    return 0;
                Scrollbar bar = sr.verticalScrollbar;
                if (bar == null || bar.Equals(null))
                {
                    CancelScrollEase();
                    return 0;
                }

                float contentH;
                float viewH;
                float overflow;
                float entryTopDist;
                float entryBotDist;
                float entryH;
                if (!TryGetAbsFlushGeometry(
                        host, sr, pick, hover, i,
                        out contentH, out viewH, out overflow,
                        out entryTopDist, out entryBotDist, out entryH))
                {
                    CancelScrollEase();
                    return 0;
                }
                if (overflow < 1f)
                {
                    CancelScrollEase();
                    return 0;
                }

                // Per-entry norm band from open-cached geometry (TL-484 band, padless in 1.0.134).
                // 1.0.134: no pads. Scroll down → entry bottom flush with viewport bottom;
                // scroll up → entry top flush with viewport top.
                // TL-493: no tall-entry midpoint (UI scales — entries never taller than viewport).
                // Offset clamps kept only as overflow safety; hi/lo already in [0,1].
                float minOffset = Mathf.Clamp(entryBotDist - viewH, 0f, overflow);
                float maxOffset = Mathf.Clamp(entryTopDist, 0f, overflow);
                // Norm 1 = top. Larger offset = lower norm, so the bottom-flush target is the
                // HIGHER norm (hiNorm) and the top-flush target is the LOWER norm (loNorm).
                float hiNorm = 1f - minOffset / overflow;
                float loNorm = 1f - maxOffset / overflow;

                float wasNorm = bar.value;
                float next;
                if (wasNorm > hiNorm + 0.0005f)
                    next = hiNorm;
                else if (wasNorm < loNorm - 0.0005f)
                    next = loNorm;
                else
                {
                    CancelScrollEase();
                    return 0;
                }
                if (Mathf.Abs(next - wasNorm) < 0.0005f)
                {
                    CancelScrollEase();
                    return 0;
                }

                // TL-442/450: Stop leaves live; tween live → absFlush.
                // TL-464: deleted per-step scrollOnPick LogInfo (was unbudgeted hold flood).
                int started = StartTweenManagerScroll(sr, bar, next, reason, quiet: true);
                return started > 0 ? 1 : 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} scrollOnPick FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-463: prefer open-cached row bounds; else live CalculateRelative (no ForceUpdate).
        /// </summary>
        private static bool TryGetAbsFlushGeometry(
            GameObject host,
            ScrollRect sr,
            Button pick,
            Patches.UiModExperiments.PlayerCardPickButtonHover hover,
            int pickIndex,
            out float contentH,
            out float viewH,
            out float overflow,
            out float entryTopDist,
            out float entryBotDist,
            out float entryH)
        {
            contentH = 0f;
            viewH = 0f;
            overflow = 0f;
            entryTopDist = 0f;
            entryBotDist = 0f;
            entryH = 1f;

            if (OpenBoundsCacheValid(host, pickIndex))
            {
                contentH = _openContentH;
                viewH = _openViewH;
                overflow = _openOverflow;
                OpenRowBounds row = _openRowBounds[pickIndex];
                entryTopDist = row.EntryTopDist;
                entryBotDist = row.EntryBotDist;
                entryH = row.EntryH;
                return true;
            }

            RectTransform item = ResolveEntryRowRect(pick, hover);
            if (item == null || sr.content == null)
                return false;
            RectTransform view = sr.viewport != null
                ? sr.viewport
                : (sr.transform as RectTransform);
            if (view == null)
                return false;

            contentH = sr.content.rect.height;
            viewH = view.rect.height;
            overflow = contentH - viewH;
            Bounds inContent =
                RectTransformUtility.CalculateRelativeRectTransformBounds(sr.content, item);
            float contentTop = sr.content.rect.yMax;
            entryTopDist = contentTop - inContent.max.y;
            entryBotDist = contentTop - inContent.min.y;
            entryH = Mathf.Max(1f, inContent.size.y);
            return true;
        }

        private static bool OpenBoundsCacheValid(GameObject host, int pickIndex)
        {
            return host != null
                && ReferenceEquals(_openBoundsHost, host)
                && _openRowBounds != null
                && pickIndex >= 0
                && pickIndex < _openRowBounds.Length
                && _openOverflow >= 0f;
        }

        private static void CacheOpenBounds(
            GameObject host,
            ScrollRect sr,
            RectTransform view,
            List<Button> enabled)
        {
            InvalidateOpenBoundsCache();
            if (host == null || sr == null || sr.content == null || view == null || enabled == null)
                return;
            try
            {
                float contentH = sr.content.rect.height;
                float viewH = view.rect.height;
                float overflow = contentH - viewH;
                float contentTop = sr.content.rect.yMax;
                var rows = new OpenRowBounds[enabled.Count];
                for (int i = 0; i < enabled.Count; i++)
                {
                    Button b = enabled[i];
                    var hover = ResolveCachedHover(i, b);
                    RectTransform item = ResolveEntryRowRect(b, hover);
                    if (item == null)
                    {
                        rows[i] = new OpenRowBounds { EntryH = 1f };
                        continue;
                    }
                    Bounds inContent =
                        RectTransformUtility.CalculateRelativeRectTransformBounds(sr.content, item);
                    float topDist = contentTop - inContent.max.y;
                    float botDist = contentTop - inContent.min.y;
                    float entryH = Mathf.Max(1f, inContent.size.y);
                    rows[i] = new OpenRowBounds
                    {
                        EntryTopDist = topDist,
                        EntryBotDist = botDist,
                        EntryH = entryH,
                        // TL-471: prefix sum of heights to this row top (= content-space top).
                        PrefixTop = topDist,
                    };
                }
                _openBoundsHost = host;
                _openContentH = contentH;
                _openViewH = viewH;
                _openOverflow = overflow;
                _openRowBounds = rows;
            }
            catch
            {
                InvalidateOpenBoundsCache();
            }
        }

        private static void InvalidateOpenBoundsCache()
        {
            _openBoundsHost = null;
            _openContentH = 0f;
            _openViewH = 0f;
            _openOverflow = 0f;
            _openRowBounds = null;
        }

        /// <summary>Drop the O2 all-row store. Safe to call when the flag is off.</summary>
        public static void InvalidateAllRowBoundsCache()
        {
            _allRowHost = null;
            _allRowBounds = null;
            _allContentH = 0f;
            _allViewH = 0f;
            _allListGen = 0;
            _allShellGen = 0;
            _allScreenW = 0;
            _allScreenH = 0;
            _allScale = 0f;
            ResetTownBoundsFill();
        }

        private static void ResetTownBoundsFill()
        {
            _townFillIndex = 0;
            _townFillButtons = null;
            _townFillRows = null;
            _townFillSr = null;
            _townFillView = null;
            _townFillHost = null;
        }

        private static void RebuildPickerLayoutForOpen(ScrollRect sr, RectTransform view, GameObject host)
        {
            try
            {
                if (sr != null && sr.content != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                if (view != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view);
                if (host == null)
                    return;
                Transform nested = host.transform.Find(SoulShopTraitPicker.NestedListName);
                if (nested == null)
                {
                    Transform[] all = host.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null
                            && string.Equals(all[i].name, SoulShopTraitPicker.NestedListName, StringComparison.Ordinal))
                        {
                            nested = all[i];
                            break;
                        }
                    }
                }
                if (nested == null)
                    return;
                if (nested.GetComponent<LayoutGroup>() == null
                    && nested.GetComponent<ContentSizeFitter>() == null)
                    return;
                RectTransform nestedRt = nested as RectTransform ?? nested.GetComponent<RectTransform>();
                if (nestedRt != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(nestedRt);
            }
            catch
            {
                // measure still runs on whatever rects are current
            }
        }

        private static bool AllRowBoundsKeyMatches(GameObject host)
        {
            if (host == null || _allRowBounds == null || _allRowBounds.Length == 0)
                return false;
            if (!ReferenceEquals(_allRowHost, host))
                return false;
            if (_allListGen != Patches.UiModExperiments.ListBuildGeneration)
                return false;
            if (_allShellGen != PickerShellConfig.Generation)
                return false;
            if (_allScreenW != Screen.width || _allScreenH != Screen.height)
                return false;
            float scale = SoulShopTraitPicker.GetPickerCanvasScaleFactor(host);
            if (Mathf.Abs(_allScale - scale) > 0.0001f)
                return false;
            return true;
        }

        private static bool TryRemapEnabledBoundsFromAllRows(GameObject host, List<Button> enabled)
        {
            if (host == null || enabled == null || _allRowBounds == null)
                return false;
            try
            {
                var rows = new OpenRowBounds[enabled.Count];
                for (int i = 0; i < enabled.Count; i++)
                {
                    Button b = enabled[i];
                    var hover = ResolveCachedHover(i, b);
                    RectTransform item = ResolveEntryRowRect(b, hover);
                    if (item == null)
                        return false;
                    int rowId = item.GetInstanceID();
                    bool found = false;
                    for (int r = 0; r < _allRowBounds.Length; r++)
                    {
                        if (_allRowBounds[r].RowId != rowId)
                            continue;
                        rows[i] = _allRowBounds[r].Bounds;
                        found = true;
                        break;
                    }
                    if (!found)
                        return false;
                }
                _openBoundsHost = host;
                _openContentH = _allContentH;
                _openViewH = _allViewH;
                _openOverflow = _allContentH - _allViewH;
                _openRowBounds = rows;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void StoreAllRowBounds(GameObject host, ScrollRect sr, RectTransform view)
        {
            InvalidateAllRowBoundsCache();
            if (host == null || sr == null || sr.content == null || view == null)
                return;
            try
            {
                Button[] buttons = CollectAllPickButtons(host.transform);
                if (buttons == null || buttons.Length == 0)
                    return;
                float contentH = sr.content.rect.height;
                float viewH = view.rect.height;
                float contentTop = sr.content.rect.yMax;
                var rows = new StoredRowBounds[buttons.Length];
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button b = buttons[i];
                    var hover = b != null
                        ? b.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>()
                        : null;
                    RectTransform item = ResolveEntryRowRect(b, hover);
                    if (item == null)
                    {
                        rows[i] = new StoredRowBounds
                        {
                            RowId = 0,
                            Bounds = new OpenRowBounds { EntryH = 1f },
                        };
                        continue;
                    }
                    Bounds inContent =
                        RectTransformUtility.CalculateRelativeRectTransformBounds(sr.content, item);
                    float topDist = contentTop - inContent.max.y;
                    float botDist = contentTop - inContent.min.y;
                    float entryH = Mathf.Max(1f, inContent.size.y);
                    rows[i] = new StoredRowBounds
                    {
                        RowId = item.GetInstanceID(),
                        Bounds = new OpenRowBounds
                        {
                            EntryTopDist = topDist,
                            EntryBotDist = botDist,
                            EntryH = entryH,
                            PrefixTop = topDist,
                        },
                    };
                }
                _allRowHost = host;
                _allRowBounds = rows;
                _allContentH = contentH;
                _allViewH = viewH;
                _allListGen = Patches.UiModExperiments.ListBuildGeneration;
                _allShellGen = PickerShellConfig.Generation;
                _allScreenW = Screen.width;
                _allScreenH = Screen.height;
                _allScale = SoulShopTraitPicker.GetPickerCanvasScaleFactor(host);
            }
            catch
            {
                InvalidateAllRowBoundsCache();
            }
        }

        private static Button[] CollectAllPickButtons(Transform host)
        {
            if (host == null)
                return new Button[0];
            Patches.UiModExperiments.PlayerCardPickButtonHover[] hovers =
                host.GetComponentsInChildren<Patches.UiModExperiments.PlayerCardPickButtonHover>(true);
            var list = new List<Button>(hovers.Length);
            for (int i = 0; i < hovers.Length; i++)
            {
                var h = hovers[i];
                if (h == null || string.IsNullOrEmpty(h.RowName))
                    continue;
                bool created;
                Button b = EnsureUnityButton(h.gameObject, out created);
                if (b == null || !b.isActiveAndEnabled)
                    continue;
                list.Add(b);
            }
            return list.ToArray();
        }

        /// <summary>
        /// O4: measure all-row bounds after the Town canvas pass. Returns true while more rows remain.
        /// </summary>
        public static bool TickTownBoundsFill(GameObject host, int rowsPerTick)
        {
            if (host == null || host.Equals(null))
            {
                ResetTownBoundsFill();
                return false;
            }
            try
            {
                if (_townFillHost != host || _townFillButtons == null)
                {
                    ScrollRect sr = host.GetComponentInChildren<ScrollRect>(true);
                    if (sr == null || sr.content == null)
                    {
                        ResetTownBoundsFill();
                        return false;
                    }
                    RectTransform view = sr.viewport != null
                        ? sr.viewport
                        : (sr.transform as RectTransform);
                    if (view == null)
                    {
                        ResetTownBoundsFill();
                        return false;
                    }
                    _townFillHost = host;
                    _townFillSr = sr;
                    _townFillView = view;
                    _townFillButtons = CollectAllPickButtons(host.transform);
                    _townFillRows = new StoredRowBounds[_townFillButtons.Length];
                    _townFillIndex = 0;
                }

                int budget = rowsPerTick < 1 ? 1 : rowsPerTick;
                float contentTop = _townFillSr.content.rect.yMax;
                int end = _townFillIndex + budget;
                if (end > _townFillButtons.Length)
                    end = _townFillButtons.Length;
                for (int i = _townFillIndex; i < end; i++)
                {
                    Button b = _townFillButtons[i];
                    var hover = b != null
                        ? b.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>()
                        : null;
                    RectTransform item = ResolveEntryRowRect(b, hover);
                    if (item == null)
                    {
                        _townFillRows[i] = new StoredRowBounds
                        {
                            RowId = 0,
                            Bounds = new OpenRowBounds { EntryH = 1f },
                        };
                        continue;
                    }
                    Bounds inContent = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        _townFillSr.content, item);
                    float topDist = contentTop - inContent.max.y;
                    float botDist = contentTop - inContent.min.y;
                    float entryH = Mathf.Max(1f, inContent.size.y);
                    _townFillRows[i] = new StoredRowBounds
                    {
                        RowId = item.GetInstanceID(),
                        Bounds = new OpenRowBounds
                        {
                            EntryTopDist = topDist,
                            EntryBotDist = botDist,
                            EntryH = entryH,
                            PrefixTop = topDist,
                        },
                    };
                }
                _townFillIndex = end;
                if (_townFillIndex < _townFillButtons.Length)
                    return true;

                _allRowHost = host;
                _allRowBounds = _townFillRows;
                _allContentH = _townFillSr.content.rect.height;
                _allViewH = _townFillView.rect.height;
                _allListGen = Patches.UiModExperiments.ListBuildGeneration;
                _allShellGen = PickerShellConfig.Generation;
                _allScreenW = Screen.width;
                _allScreenH = Screen.height;
                _allScale = SoulShopTraitPicker.GetPickerCanvasScaleFactor(host);
                ResetTownBoundsFill();
                return false;
            }
            catch
            {
                InvalidateAllRowBoundsCache();
                return false;
            }
        }

        /// <summary>
        /// TL-450 alias — prior name <c>ScrollOwnerByPickIndex</c>.
        /// </summary>
        public static int ScrollOwnerByPickIndex(int pickIndex, string reason)
        {
            return ScrollOnPickIndexChange(pickIndex, reason);
        }

        /// <summary>
        /// TL-382: deactivate any leftover picker Trait Entry "Selected BG" (tl376 retired).
        /// Does not create new plates. PICK chrome remains the only selection highlight.
        /// </summary>
        private static int ClearPickSelectedBg(GameObject host, string reason)
        {
            try
            {
                if (host == null)
                    return 0;
                Transform[] all = host.GetComponentsInChildren<Transform>(true);
                int cleared = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || t.gameObject == null)
                        continue;
                    if (!string.Equals(t.name, "Selected BG", StringComparison.Ordinal))
                        continue;
                    // Only under Trait clones (picker product plate), not shop.
                    Transform p = t.parent;
                    string pn = p != null ? (p.name ?? "") : "";
                    if (!pn.StartsWith(Patches.UiModExperiments.TraitClonePrefix, StringComparison.Ordinal))
                        continue;
                    if (t.gameObject.activeSelf)
                    {
                        t.gameObject.SetActive(false);
                        cleared++;
                    }
                }
                return cleared;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} selectedBgClear FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        private static bool IsOpenScrollReason(string reason)
        {
            if (string.IsNullOrEmpty(reason))
                return false;
            return reason.IndexOf("syncOpen", StringComparison.OrdinalIgnoreCase) >= 0
                || reason.IndexOf("cacheOpen", StringComparison.OrdinalIgnoreCase) >= 0
                || reason.IndexOf("selectCurrent", StringComparison.OrdinalIgnoreCase) >= 0
                || reason.IndexOf("steal", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// TL-450/401/463: on open — ForceUpdateCanvases once, cache absFlush row bounds,
        /// center selected entry (instant bar write). Caller = us only (open / steal sync).
        /// bar.value = 1 − (entryCenterY − viewH/2)/(contentH − viewH), clamp.
        /// </summary>
        public static int ScrollOnOpen(
            Button pick,
            Patches.UiModExperiments.PlayerCardPickButtonHover hover,
            string reason)
        {
            try
            {
                if (pick == null)
                    return 0;
                // Open replaces any in-flight pick tween.
                CancelScrollEase();

                ScrollRect sr = pick.GetComponentInParent<ScrollRect>();
                if (sr == null || sr.content == null)
                    return 0;
                Scrollbar bar = sr.verticalScrollbar;
                if (bar == null || bar.Equals(null))
                {
                    return 0;
                }
                RectTransform item = ResolveEntryRowRect(pick, hover);
                if (item == null)
                    return 0;
                RectTransform view = sr.viewport != null
                    ? sr.viewport
                    : (sr.transform as RectTransform);
                if (view == null)
                    return 0;

                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                List<Button> enabled = host != null
                    ? CollectEnabledPickButtons(host.transform)
                    : null;
                bool usedCache = false;
                if (host != null
                    && enabled != null
                    && !SoulShopTraitPicker.OpenMustRemeasureBounds
                    && AllRowBoundsKeyMatches(host)
                    && TryRemapEnabledBoundsFromAllRows(host, enabled))
                {
                    usedCache = true;
                }

                float contentH;
                float viewH;
                float overflow;
                float entryCenterY;
                if (usedCache)
                {
                    contentH = _openContentH;
                    viewH = _openViewH;
                    overflow = _openOverflow;
                    if (overflow < 1f || !OpenBoundsCacheValid(host, _pickIndex))
                        return 0;
                    OpenRowBounds row = _openRowBounds[_pickIndex];
                    entryCenterY = (row.EntryTopDist + row.EntryBotDist) * 0.5f;
                }
                else if (!SoulShopTraitPicker.OpenMustRemeasureBounds)
                {
                    // TL-559: cached reopen trusts Town preload bounds. No layout rebuild
                    // and no live CacheOpenBounds / StoreAllRowBounds on this path.
                    return 0;
                }
                else
                {
                    // Rush/sync: layout rebuild, then collect, cache, live center.
                    RebuildPickerLayoutForOpen(sr, view, SoulShopTraitPicker.TryGetActiveHost());
                    host = SoulShopTraitPicker.TryGetActiveHost();
                    enabled = host != null
                        ? CollectEnabledPickButtons(host.transform)
                        : null;
                    if (host != null && enabled != null)
                        CacheOpenBounds(host, sr, view, enabled);
                    if (host != null)
                        StoreAllRowBounds(host, sr, view);

                    contentH = sr.content.rect.height;
                    viewH = view.rect.height;
                    overflow = contentH - viewH;
                    float wasBar = bar.value;
                    if (overflow < 1f)
                    {
                        return 0;
                    }

                    Bounds inContent =
                        RectTransformUtility.CalculateRelativeRectTransformBounds(sr.content, item);
                    entryCenterY = sr.content.rect.yMax - inContent.center.y;
                    _ = wasBar;
                }

                float value = 1f - (entryCenterY - viewH * 0.5f) / overflow;
                value = Mathf.Clamp01(value);

                bool prev = _allowPickerSrNorm;
                _allowPickerSrNorm = true;
                try { bar.value = value; }
                finally { _allowPickerSrNorm = prev; }

                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} scrollOnOpen FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// TL-404/418/419/423/434/465: TweenManager on bar.value via <see cref="Rl2TweenUtil"/>.
        /// Product = cancel-restart.
        /// TL-465: Stop via cached Tween handle; create with skipContainingStop after Cancel.
        /// When <paramref name="quiet"/>, skip per-tween log.
        /// </summary>
        private static int StartTweenManagerScroll(
            ScrollRect sr, Scrollbar bar, float toValue, string reason, bool quiet = false)
        {
            if (bar == null || bar.Equals(null))
                return 0;
            try
            {
                float dur = ScrollEaseSeconds;
                if (dur <= 0.0001f)
                {
                    CancelScrollEase();
                    WriteBarInstant(bar, toValue);
                    return 1;
                }

                // TL-442/465: Stop leaves live bar (handle Stop, no absFlush write).
                // skipContainingStop on create — CancelScrollEase already stopped.
                CancelScrollEase();
                float fromLive = bar.value;

                _easeSr = sr;
                _easeBar = bar;
                _easeTo = toValue;
                _easeStart = Time.unscaledTime;
                _easeActive = true; // Prefix allows bar.value while active (TL-404)

                object tweenHandle;
                if (!Rl2TweenUtil.TryTweenToUnscaled(
                        bar, dur, ScrollTweenId, out tweenHandle,
                        skipContainingStop: true, "value", toValue))
                {
                    _easeTween = null;
                    WriteBarInstant(bar, toValue);
                    return 1;
                }

                _easeTween = tweenHandle;
                return 1;
            }
            catch (Exception ex)
            {
                WriteBarInstant(bar, toValue);
                Plugin.Log?.LogWarning(
                    $"{LogTag} scrollTween FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 1;
            }
        }

        private static void WriteBarInstant(Scrollbar bar, float value)
        {
            if (bar == null || bar.Equals(null))
                return;
            bool prev = _allowPickerSrNorm;
            _allowPickerSrNorm = true;
            try { bar.value = Mathf.Clamp01(value); }
            finally { _allowPickerSrNorm = prev; }
            _easeActive = false;
            _easeSr = null;
            _easeBar = null;
            _easeTween = null;
        }

        /// <summary>
        /// TL-386/497: full entry-row RectTransform for EntryTopDist/EntryBotDist.
        /// Prefer <c>TL_SplitRow_N</c> wrap (chrome + PICK). RowName is the entry under
        /// sibling <c>TL_TraitChrome_*</c>, so ancestor name-match fails and used to fall
        /// back to the PICK button rect — flush then tracked the button, not the row.
        /// </summary>
        private static RectTransform ResolveEntryRowRect(
            Button pick,
            Patches.UiModExperiments.PlayerCardPickButtonHover hover)
        {
            if (pick == null)
                return null;
            try
            {
                for (Transform t = pick.transform; t != null; t = t.parent)
                {
                    string n = t.name ?? "";
                    if (n.StartsWith(Patches.UiModExperiments.SplitRowPrefix, StringComparison.Ordinal))
                        return t as RectTransform ?? t.GetComponent<RectTransform>();
                    if (n.StartsWith(Patches.UiModExperiments.TraitClonePrefix, StringComparison.Ordinal))
                        return t as RectTransform ?? t.GetComponent<RectTransform>();
                    if (n.IndexOf("Trait Entry", StringComparison.OrdinalIgnoreCase) >= 0
                        || (n.EndsWith(" Entry", StringComparison.Ordinal)
                            && n.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) < 0))
                        return t as RectTransform ?? t.GetComponent<RectTransform>();
                }
            }
            catch
            {
                // fall through
            }
            RectTransform pickRt = pick.transform as RectTransform;
            return pickRt != null ? pickRt : pick.GetComponent<RectTransform>();
        }

        /// <summary>
        /// TL-404/450: gate only — TweenManager drives bar.value. Call from picker Tick.
        /// After dur+tail: clear our flags only — never Stop (Stop-on-complete rewound
        /// unfinished eases with no keypress). Let TweenManager finish naturally.
        /// TL-457: keep the bar write gate open until the bar reaches the target (or a
        /// hard tail) — a long frame could otherwise clear flags before TweenManager's
        /// final write and the prefix would block it (bar stops short). Never writes bar.
        /// </summary>
        public static void TickScrollEase()
        {
            if (!_easeActive)
                return;
            try
            {
                float elapsed = Time.unscaledTime - _easeStart;
                float dur = ScrollEaseSeconds + 0.05f;
                if (elapsed < dur)
                    return;
                Scrollbar bar = _easeBar;
                bool arrived = bar == null || bar.Equals(null)
                    || Mathf.Abs(bar.value - _easeTo) <= ScrollEaseArriveEps;
                if (arrived || elapsed >= dur + ScrollEaseMaxTail)
                    ClearScrollEaseFlagsOnly();
            }
            catch
            {
                ClearScrollEaseFlagsOnly();
            }
        }

        // TL-481 TickWheelScrollbarThumbSync deleted (1.0.131 / TL-491 equals-norm allow).

        /// <summary>
        /// TL-450: drop tracking without Stop/runEnd — used by Tick after natural complete.
        /// </summary>
        private static void ClearScrollEaseFlagsOnly()
        {
            _easeActive = false;
            _easeSr = null;
            _easeBar = null;
            _easeTween = null;
            _easeTo = 0f;
            // deliberately no TryStopContaining / no bar write
        }

        /// <summary>
        /// TL-442/450/465: Stop must not write absFlush / openCenter. Prefer stopping the
        /// cached Tween handle (native m_scrollTween style); fall back to containing-id stop.
        /// Capture live bar before Stop; if Stop reverts, restore live. Never write absFlush.
        /// Used only on pickIndex cancel-restart / open / close — never from Tick disarm.
        /// </summary>
        private static void CancelScrollEase()
        {
            Scrollbar bar = _easeBar;
            object tween = _easeTween;
            float live = 0f;
            bool hadBar = bar != null && !bar.Equals(null);
            if (hadBar)
            {
                try { live = bar.value; }
                catch { hadBar = false; }
            }

            _easeActive = false;
            _easeSr = null;
            _easeBar = null;
            _easeTween = null;
            _easeTo = 0f;

            // TL-465: stop handle first; skip pool scan when handle Stop succeeded.
            bool stopped = false;
            if (tween != null)
                stopped = Rl2TweenUtil.TryStopTweenHandle(
                    tween, bar, ScrollTweenId, runEndHandlers: false);
            if (!stopped)
                Rl2TweenUtil.TryStopContaining(ScrollTweenId, runEndHandlers: false);

            // Leave bar where it was — restore live only if Stop snapped elsewhere.
            if (!hadBar || bar == null || bar.Equals(null))
                return;
            try
            {
                float after = bar.value;
                if (Mathf.Abs(after - live) <= 0.0005f)
                    return;
                bool prev = _allowPickerSrNorm;
                _allowPickerSrNorm = true;
                try { bar.value = Mathf.Clamp01(live); }
                finally { _allowPickerSrNorm = prev; }
            }
            catch
            {
                // optional restore
            }
        }

        /// <summary>
        /// TL-449/466: enabled PICKs (+ hover comps) cached per host for the open lifetime.
        /// Rebuilt when the host changes, a cached Button is destroyed, or the cache was empty.
        /// </summary>
        private static List<Button> CollectEnabledPickButtons(Transform host)
        {
            GameObject hostGo = host != null ? host.gameObject : null;
            if (hostGo != null && _enabledPickCache != null && _enabledPickCache.Count > 0
                && ReferenceEquals(_enabledPickCacheHost, hostGo) && EnabledPickCacheAlive())
                return _enabledPickCache;

            List<Button> picks = CollectPickerPickButtons(host);
            var enabled = new List<Button>(picks.Count);
            var hovers = new List<Patches.UiModExperiments.PlayerCardPickButtonHover>(picks.Count);
            for (int i = 0; i < picks.Count; i++)
            {
                Button b = picks[i];
                if (b == null || !b.isActiveAndEnabled || !b.interactable)
                    continue;
                enabled.Add(b);
                hovers.Add(b.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>());
            }
            _enabledPickCache = enabled;
            _enabledHoverCache = hovers;
            _enabledPickCacheHost = hostGo;
            return enabled;
        }

        private static bool EnabledPickCacheAlive()
        {
            for (int i = 0; i < _enabledPickCache.Count; i++)
            {
                if (_enabledPickCache[i] == null)
                    return false;
            }
            return true;
        }

        private static void InvalidateEnabledPickCache()
        {
            _enabledPickCache = null;
            _enabledHoverCache = null;
            _enabledPickCacheHost = null;
        }

        private static void InvalidatePickerHostCache()
        {
            _pickerHostBarId = 0;
            _pickerHostBarOk = false;
            _pickerHostSrId = 0;
            _pickerHostSrOk = false;
            _barToSrMap.Clear();
        }

        private static int ResolvePickIndex(List<Button> enabled)
        {
            if (enabled == null || enabled.Count == 0)
                return 0;
            if (_pickIndex >= 0 && _pickIndex < enabled.Count)
                return _pickIndex;
            try
            {
                EventSystem es = EventSystem.current;
                GameObject cur = es != null ? es.currentSelectedGameObject : null;
                if (cur != null)
                {
                    for (int i = 0; i < enabled.Count; i++)
                    {
                        if (enabled[i] == null)
                            continue;
                        if (enabled[i].gameObject == cur
                            || (cur.transform != null
                                && cur.transform.IsChildOf(enabled[i].transform)))
                            return i;
                    }
                }
            }
            catch { /* optional */ }
            return 0;
        }

        /// <summary>
        /// TL-351: block Scrollbar.OnMove under picker (key/controller). Mouse drag kept.
        /// </summary>
        public static bool Prefix_BlockPickerScrollbarOnMove(Scrollbar __instance)
        {
            if (!ShouldBlockPickerBarMove(__instance))
                return true;
            return false;
        }

        /// <summary>
        /// TL-351: block Selectable.OnMove when instance is a picker Scrollbar.
        /// </summary>
        public static bool Prefix_BlockPickerSelectableOnMove(Selectable __instance)
        {
            var bar = __instance as Scrollbar;
            if (bar == null)
                return true;
            if (!ShouldBlockPickerBarMove(bar))
                return true;
            return false;
        }

        /// <summary>
        /// TL-371: block ScrollRect.verticalNormalizedPosition under picker unless just-in-view
        /// allow flag or mouse button held (drag/wheel keep).
        /// </summary>
        public static bool Prefix_BlockPickerScrollRectNorm(ScrollRect __instance, float value)
        {
            if (!ShouldBlockPickerScrollRect(__instance))
                return true;
            if (_allowPickerSrNorm)
                return true;
            if (IsMouseScrollInput())
                return true;
            return false;
        }

        /// <summary>
        /// TL-371: block Scrollbar.value under picker unless just-in-view allow or mouse held.
        /// TL-491: allow when |value − linkedSR.verticalNormalizedPosition| ≤ 0.0005
        /// (native UpdateScrollbars thumb sync / wheel content→bar copy).
        /// </summary>
        public static bool Prefix_BlockPickerScrollbarValue(Scrollbar __instance, float value)
        {
            if (!ShouldBlockPickerBarMove(__instance))
                return true;
            if (_allowPickerSrNorm)
                return true;
            // TL-404: TweenManager writes bar.value while scroll tween armed.
            if (_easeActive && _easeBar != null && ReferenceEquals(__instance, _easeBar))
                return true;
            if (IsMouseScrollInput())
                return true;
            // TL-491: equals-norm allow — content→thumb copy when value matches live SR norm.
            ScrollRect linked = ResolveSrForBar(__instance);
            if (linked != null && !linked.Equals(null))
            {
                try
                {
                    float norm = linked.verticalNormalizedPosition;
                    if (Mathf.Abs(value - norm) <= ScrollEaseArriveEps)
                        return true;
                }
                catch
                {
                    // fall through to block + log
                }
            }
            return false;
        }

        private static bool ShouldBlockPickerBarMove(Scrollbar bar)
        {
            if (bar == null || bar.Equals(null))
                return false;
            if (!SoulShopTraitPicker.IsActive)
                return false;
            // TL-465: cache IsPickerHost per bar instance (Harmony fires every tween write).
            int id = bar.GetInstanceID();
            if (id == _pickerHostBarId)
                return _pickerHostBarOk;
            bool ok = SoulShopTraitPicker.IsPickerHost(bar.transform);
            _pickerHostBarId = id;
            _pickerHostBarOk = ok;
            return ok;
        }

        private static bool ShouldBlockPickerScrollRect(ScrollRect sr)
        {
            if (sr == null || sr.Equals(null))
                return false;
            if (!SoulShopTraitPicker.IsActive)
                return false;
            int id = sr.GetInstanceID();
            if (id == _pickerHostSrId)
                return _pickerHostSrOk;
            bool ok = SoulShopTraitPicker.IsPickerHost(sr.transform);
            _pickerHostSrId = id;
            _pickerHostSrOk = ok;
            return ok;
        }

        /// <summary>Mouse drag (button held) or scroll-wheel axis — keep for TL-371.</summary>
        private static bool IsMouseScrollInput()
        {
            try
            {
                if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2))
                    return true;
                float wheel = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(wheel) > 0.0001f)
                    return true;
            }
            catch { /* optional */ }
            return false;
        }

        private static void CacheBarToSr(Scrollbar bar, ScrollRect sr)
        {
            if (bar == null || bar.Equals(null) || sr == null || sr.Equals(null))
                return;
            try { _barToSrMap[bar.GetInstanceID()] = sr; }
            catch { /* optional */ }
        }

        /// <summary>
        /// TL-486/491: bar→SR map only — never GetComponentInParent (bar is not SR child).
        /// </summary>
        private static ScrollRect ResolveSrForBar(Scrollbar bar)
        {
            if (bar == null || bar.Equals(null))
                return null;
            try
            {
                int id = bar.GetInstanceID();
                ScrollRect sr;
                if (_barToSrMap.TryGetValue(id, out sr) && sr != null && !sr.Equals(null))
                    return sr;
            }
            catch { /* optional */ }
            return null;
        }

        /// <summary>
        /// TL-330: Soul Buy clones are OmniUIButton-only — add UnityEngine.UI.Button so
        /// EventSystem + Explicit nav + selectCurrent work. Returns count ensured/created.
        /// </summary>
        public static int EnsurePickerPickButtons(string reason)
        {
            int n = 0;
            int created = 0;
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                {
                    return 0;
                }

                Patches.UiModExperiments.PlayerCardPickButtonHover[] hovers =
                    host.GetComponentsInChildren<Patches.UiModExperiments.PlayerCardPickButtonHover>(true);
                for (int i = 0; i < hovers.Length; i++)
                {
                    var h = hovers[i];
                    if (h == null || string.IsNullOrEmpty(h.RowName))
                        continue;
                    bool wasNew;
                    Button b = EnsureUnityButton(h.gameObject, out wasNew);
                    if (b == null)
                        continue;
                    // Disabled (other-slot) stay non-interactable so Explicit chain skips them.
                    b.interactable = h.PickEnabled;
                    n++;
                    if (wasNew)
                        created++;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} ensureBtn FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// TL-324/344/351: Scrollbar.navigation = None (one-time on open). Mouse drag/wheel OK
        /// (interactable left alone; ScrollRect stays enabled). No per-key reassert.
        /// </summary>
        public static int FixPickerScrollbarNavigation(string reason)
        {
            int n = 0;
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                {
                    return 0;
                }

                Scrollbar[] bars = host.GetComponentsInChildren<Scrollbar>(true);
                for (int i = 0; i < bars.Length; i++)
                {
                    Scrollbar bar = bars[i];
                    if (bar == null)
                        continue;
                    Navigation nav = bar.navigation;
                    nav.mode = Navigation.Mode.None;
                    nav.selectOnUp = null;
                    nav.selectOnDown = null;
                    nav.selectOnLeft = null;
                    nav.selectOnRight = null;
                    bar.navigation = nav;
                    n++;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} barNav FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>
        /// TL-344/351: one-time on open — bar nav=None + non-PICK Selectable nav=None under
        /// ScrollRect. Keep scrollSensitivity for mouse wheel/drag. Keys blocked via nav +
        /// Scrollbar.OnMove Harmony (TL-351).
        /// </summary>
        public static int MutePickerScrollRectKeyInput(string reason)
        {
            int n = 0;
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                {
                    return 0;
                }

                // TL-486/491: rebuild bar→SR map on open harden (equals-norm allow + probes).
                _barToSrMap.Clear();
                ScrollRect[] srs = host.GetComponentsInChildren<ScrollRect>(true);
                for (int i = 0; i < srs.Length; i++)
                {
                    ScrollRect sr = srs[i];
                    if (sr == null)
                        continue;

                    // Kill Automatic/Vertical nav on the Scrollbar linked to this SR.
                    if (sr.verticalScrollbar != null)
                    {
                        CacheBarToSr(sr.verticalScrollbar, sr);
                        Navigation barNav = sr.verticalScrollbar.navigation;
                        barNav.mode = Navigation.Mode.None;
                        barNav.selectOnUp = null;
                        barNav.selectOnDown = null;
                        barNav.selectOnLeft = null;
                        barNav.selectOnRight = null;
                        sr.verticalScrollbar.navigation = barNav;
                    }
                    if (sr.horizontalScrollbar != null)
                    {
                        CacheBarToSr(sr.horizontalScrollbar, sr);
                        Navigation barNav = sr.horizontalScrollbar.navigation;
                        barNav.mode = Navigation.Mode.None;
                        sr.horizontalScrollbar.navigation = barNav;
                    }

                    // Non-PICK Selectables under this ScrollRect: nav=None (entries-only keys).
                    Selectable[] sels = sr.GetComponentsInChildren<Selectable>(true);
                    for (int s = 0; s < sels.Length; s++)
                    {
                        Selectable sel = sels[s];
                        if (sel == null)
                            continue;
                        if (sel.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>() != null)
                            continue; // PICK — Tick owns these (already nav=None)
                        if (sel is Button)
                        {
                            string bn = sel.gameObject.name ?? "";
                            if (bn.IndexOf("PICK", StringComparison.OrdinalIgnoreCase) >= 0
                                || bn.IndexOf("TL_Pick", StringComparison.OrdinalIgnoreCase) >= 0)
                                continue;
                        }
                        Navigation nav = sel.navigation;
                        if (nav.mode == Navigation.Mode.None)
                            continue;
                            nav.mode = Navigation.Mode.None;
                        nav.selectOnUp = null;
                        nav.selectOnDown = null;
                        nav.selectOnLeft = null;
                        nav.selectOnRight = null;
                        sel.navigation = nav;
                    }

                    // Keep scrollSensitivity for wheel/drag; keys blocked via OnMove + nav.
                    // TL-362: ApplyPickSelection scrolls just-in-view (no pin/restore).
                    n++;
                }

                _pickerScrollKeyMuted = n > 0;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} srKeyMute FAIL " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
            }
            return n;
        }

        /// <summary>TL-344: if EventSystem selected a picker Scrollbar, reselect current PICK.</summary>
        private static void EnsureSelectionNotOnPickerScrollbar(string reason)
        {
            try
            {
                EventSystem es = EventSystem.current;
                if (es == null)
                    return;
                GameObject cur = es.currentSelectedGameObject;
                if (cur == null)
                    return;
                if (!SoulShopTraitPicker.IsPickerHost(cur.transform))
                    return;

                Scrollbar bar = cur.GetComponent<Scrollbar>()
                    ?? cur.GetComponentInParent<Scrollbar>();
                if (bar == null)
                    return;
                // Selected object is (under) a picker Scrollbar — yank to a PICK entry.
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                    return;
                int idx = ResolvePickIndex(enabled);
                Button dest = idx >= 0 && idx < enabled.Count ? enabled[idx] : null;
                if (dest == null)
                    return;
                es.SetSelectedGameObject(dest.gameObject);
            }
            catch
            {
                // optional
            }
        }

        /// <summary>
        /// TL-338 (was TL-324 Explicit): set each PICK Button.navigation = None.
        /// TickVerticalCycle alone moves selection — Explicit+Tick dual path double-skipped.
        /// Keeps Buttons for selectCurrent / EventSystem.
        /// </summary>
        public static int WirePickerPickNavigation(string reason)
        {
            int chained = 0;
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                    return 0;

                List<Button> picks = CollectPickerPickButtons(host.transform);
                for (int i = 0; i < picks.Count; i++)
                {
                    Button b = picks[i];
                    if (b == null)
                        continue;
                    Navigation nav = b.navigation;
                    nav.mode = Navigation.Mode.None;
                    nav.selectOnUp = null;
                    nav.selectOnDown = null;
                    nav.selectOnLeft = null;
                    nav.selectOnRight = null;
                    b.navigation = nav;
                    chained++;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} pickChain FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
            return chained;
        }

        /// <summary>
        /// TL-325/362: resolve current Soul Shop slot option → ApplyPickSelection(i).
        /// </summary>
        public static int SelectCurrentTraitEntry(string reason)
        {
            try
            {
                if (!SoulShopTraitPicker.IsActive)
                {
                    return 0;
                }

                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null)
                {
                    return 0;
                }

                TraitPickerOption want = SoulShopTraitPicker.GetCurrentOptionForActiveSlot();
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                {
                    return 0;
                }

                int matchIdx = -1;
                int fallbackIdx = -1;
                for (int i = 0; i < enabled.Count; i++)
                {
                    Button b = enabled[i];
                    if (b == null)
                        continue;
                    var h = b.GetComponent<Patches.UiModExperiments.PlayerCardPickButtonHover>();
                    if (h == null)
                        continue;
                    if (fallbackIdx < 0)
                        fallbackIdx = i;
                    if (h.Option.Equals(want))
                    {
                        matchIdx = i;
                        break;
                    }
                }

                int idx = matchIdx >= 0 ? matchIdx : Math.Max(fallbackIdx, 0);
                int applied = ApplyPickSelection(idx, reason ?? "selectCurrent");
                return applied;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} selectCurrent FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>TL-362: bump internal index by delta → ApplyPickSelection.</summary>
        public static int MovePickSelection(int delta, string reason)
        {
            try
            {
                GameObject host = SoulShopTraitPicker.TryGetActiveHost();
                if (host == null || delta == 0)
                    return 0;
                List<Button> enabled = CollectEnabledPickButtons(host.transform);
                if (enabled.Count == 0)
                {
                    return 0;
                }

                int from = ResolvePickIndex(enabled);
                int count = enabled.Count;
                int next = ((from + delta) % count + count) % count;

                int applied = ApplyPickSelection(next, reason ?? "movePick");
                return applied;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} movePick FAIL ex={ex.GetType().Name}:{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Ensure a UnityEngine.UI.Button exists on the PICK GO (required for EventSystem).
        /// </summary>
        public static Button EnsureUnityButton(GameObject go, out bool created)
        {
            created = false;
            if (go == null)
                return null;
            Button b = go.GetComponent<Button>();
            if (b != null)
                return b;

            // Prefer existing Selectable that is already a Button subclass; else add Button.
            b = go.AddComponent<Button>();
            created = true;
            b.transition = Selectable.Transition.None;
            Image img = go.GetComponent<Image>();
            if (img == null)
                img = go.GetComponentInChildren<Image>(true);
            if (img != null)
                b.targetGraphic = img;
            return b;
        }

        private static List<Button> CollectPickerPickButtons(Transform host)
        {
            var list = new List<Button>(64);
            if (host == null)
                return list;
            Patches.UiModExperiments.PlayerCardPickButtonHover[] hovers =
                host.GetComponentsInChildren<Patches.UiModExperiments.PlayerCardPickButtonHover>(true);
            for (int i = 0; i < hovers.Length; i++)
            {
                var h = hovers[i];
                if (h == null || string.IsNullOrEmpty(h.RowName))
                    continue;
                bool _;
                Button b = EnsureUnityButton(h.gameObject, out _);
                if (b == null || !b.isActiveAndEnabled)
                    continue;
                b.interactable = h.PickEnabled;
                list.Add(b);
            }
            if (list.Count > 0)
                return list;

            // Fallback: name-heuristic Buttons under host.
            Button[] buttons = host.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b == null || !b.isActiveAndEnabled)
                    continue;
                string n = b.gameObject.name ?? "";
                if (n.IndexOf("PICK", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("TL_Pick", StringComparison.OrdinalIgnoreCase) >= 0)
                    list.Add(b);
            }
            return list;
        }

    }
}
