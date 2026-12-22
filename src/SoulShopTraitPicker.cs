using System;
using System.Reflection;
using HarmonyLib;
using RL_Windows;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.126.1: TL-457 reopen during close anim finishes the old close synchronously.
    /// 1.0.121.1: TL-409/410 dim + fade/drop on TweenManager (keep TL-398…406/390…).
    /// No BaseOmniUI lifecycle. No force-select.
    /// </summary>
    internal static class SoulShopTraitPicker
    {
        public const string LogTag = "[TRAITPICKER]";
        public const string HostRootName = "TL_TraitPickerHost";
        public const string PickerCanvasName = "TL_PickerCanvas";
        public const string NestedListName = "TL_NestedTraitList";
        /// <summary>Plain RectTransform under the root canvas; open/close drop moves this.</summary>
        public const string DropWrapName = "TL_PickerDrop";
        // TL-410: TweenManager ids for picker fade (CanvasGroup.alpha) + drop (RT pos).
        private const string PickerFadeTweenId = "TL_PickerFade";
        private const string PickerDropTweenId = "TL_PickerDrop";

        // TL-189: Town preload / frame-spread / keep-host (TL-212 restored).
        private const bool PreloadEnabled = true;

        private enum PreloadPhase
        {
            Idle = 0,
            WaitSources = 1,
            BuildHost = 2,
            RebuildRows = 3,
            Finalize = 4,
            Ready = 5,
            ReadyLayout = 6,
            TweenResolve = 7,
        }

        private enum OpenCloseAnimKind
        {
            None = 0,
            Open = 1,
            Close = 2,
        }

        private static GameObject _host;
        private static GameObject _cachedHost;
        private static TraitSlot _activeSlot = TraitSlot.None;
        private static int _escSwallowFrames;

        private static PreloadPhase _phase = PreloadPhase.Idle;
        private static bool _cacheReady;
        private static bool _rush;
        private static TraitSlot _pendingShowSlot = TraitSlot.None;
        private static string _preloadTownHint = "";

        // TL-402/410: fade α0→1 + drop from config offset via TweenManager; sync dim duration.
        private static OpenCloseAnimKind _animKind = OpenCloseAnimKind.None;
        private static float _animStart;
        private static float _animDur;
        private static Vector2 _animRestPos;
        private static Vector2 _animFromPos;
        private static Vector2 _animToPos;
        private static float _animToAlpha;
        private static string _pendingCloseReason;
        private static bool _closeAnimRunning;
        private static CanvasGroup _hostCanvasGroup;
        private static RectTransform _dropWrap;
        private static readonly Vector2 HostRestPos = Vector2.zero;
        private static readonly Vector2 DropRestPos = Vector2.zero;
        private static bool _dummyPreloadPending;
        private static int _dummyPreloadFrame = -1;
        private static bool _scalerFromSoulShop;
        private static Type _wmType;
        private static Transform _wmTransform;
        private static SoulShopOmniUIEntry[] _shopEntryCache;
        /// <summary>1.0.150 C3: live shop row stashed on SELECT.</summary>
        private static SoulShopOmniUIEntry _selectShopEntry;
        /// <summary>Rush, sync, or shell Apply this open must remeasure even if the O2 key matches.</summary>
        public static bool OpenMustRemeasureBounds;

        private const int RowsPerTick = 1;
        private const int RushRowsPerTick = 20;

        /// <summary>Host alive+active (true during TL-402 close fade so Esc swallow still holds).</summary>
        public static bool IsActive =>
            _host != null && !_host.Equals(null) && _host.activeInHierarchy;

        /// <summary>TL-402: true while reverse fade/drop runs (host still alive).</summary>
        public static bool IsClosing => _closeAnimRunning;

        public static TraitSlot ActiveSlot => _activeSlot;

        /// <summary>TL-282: live picker host GO while open (null if closed / destroyed).</summary>
        public static GameObject TryGetActiveHost()
        {
            if (_host != null && !_host.Equals(null))
                return _host;
            return null;
        }

        public static bool IsCacheReady =>
            _cacheReady && _cachedHost != null && !_cachedHost.Equals(null);

        // TL-591: one cold-open lookup per idle frame after the shop opens.
        private static int _coldWarmStep;
        private static int _coldWarmShopFrame = -1;
        private static SoulShopOmniUIWindowController _coldWarmShop;
        private const int ColdWarmDone = 5;

        /// <summary>TL-591: arm idle warm-up. Do not run lookups on the shop-open frame.</summary>
        internal static void NoteShopOpenedForWarmup(SoulShopOmniUIWindowController shop)
        {
            _coldWarmShop = shop;
            _coldWarmStep = 0;
            try { _coldWarmShopFrame = Time.frameCount; }
            catch { _coldWarmShopFrame = -1; }
        }

        /// <summary>
        /// TL-591: one warm-up item per frame while the shop is open, the picker is idle,
        /// and no input arrived. Skips the shop-open frame and picker opening.
        /// </summary>
        private static void TickColdOpenWarmup()
        {
            if (_coldWarmStep >= ColdWarmDone)
                return;

            SoulShopOmniUIWindowController shop = SoulShopConfirmSteal.OpenShop;
            if (shop == null || shop.Equals(null) || shop.gameObject == null)
                return;
            try
            {
                if (!shop.gameObject.activeInHierarchy)
                    return;
            }
            catch
            {
                return;
            }

            if (_coldWarmShop != null && !ReferenceEquals(_coldWarmShop, shop))
                NoteShopOpenedForWarmup(shop);

            int frame = -1;
            try { frame = Time.frameCount; }
            catch { /* optional */ }
            if (frame >= 0 && frame == _coldWarmShopFrame)
                return;

            if (IsActive || IsClosing)
                return;
            if (SoulShopOverlaySession.Current == SoulShopOverlaySession.Phase.Opening)
                return;
            if (SoulShopOverlaySession.IsShopInert)
                return;

            try
            {
                if (PickerInputNav.InputArrivedThisFrame())
                    return;
            }
            catch
            {
                return;
            }

            int step = _coldWarmStep;
            _coldWarmStep++;
            try
            {
                if (step == 0)
                    SoulShopConfirmSteal.FindSoulShopWindowCanvas();
                else if (step == 1)
                    SoulShopBehindSolo.WarmColdOpenRefs();
                else if (step == 2)
                    PickerInputNav.WarmRewired();
                else if (step == 3)
                    SoulShopUiDim.WarmRendererList();
                else if (step == 4)
                    SoulShopConfirmSteal.WarmSelectedEntryIndex(shop.GetType());
            }
            catch
            {
                // leftover items still run on SELECT
            }
        }

        /// <summary>
        /// Harmony install for Soul Shop close swallow while picker is open.
        /// Patches SoulShopOmniUIWindowController only — never BaseOmniUI / Blacksmith.
        /// </summary>
        public static int Install(Harmony harmony)
        {
            if (harmony == null)
                return 0;
            int n = 0;
            try
            {
                Type win = typeof(SoulShopOmniUIWindowController);
                // Known product close hooks only — no AccessTools miss crawl on Close/Hide/etc.
                string[] closeNames = { "OnClose", "SetWindowIsOpen" };
                for (int i = 0; i < closeNames.Length; i++)
                {
                    MethodInfo m = QuietAccess.DeclaredMethod(win, closeNames[i])
                        ?? QuietAccess.Method(win, closeNames[i]);
                    if (m == null)
                        continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (closeNames[i] == "SetWindowIsOpen")
                    {
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(bool))
                        {
                            harmony.Patch(
                                m,
                                prefix: new HarmonyMethod(
                                    typeof(SoulShopTraitPicker),
                                    nameof(SoulShopCloseSetOpenPrefix)));
                            n++;
                        }
                        continue;
                    }

                    if (ps.Length == 0)
                    {
                        harmony.Patch(
                            m,
                            prefix: new HarmonyMethod(
                                typeof(SoulShopTraitPicker),
                                nameof(SoulShopClosePrefix)));
                        n++;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Install FAIL {ex.Message}");
            }

            // TL-628: leftover install count boot log removed. Harmony line keeps picker=.
            return n;
        }

        /// <summary>
        /// TL-379/500 swallow. TL-572 shop inert until the 0.4s restore.
        /// </summary>
        private static bool SoulShopClosePrefix()
        {
            // TL-379 while picker open; TL-500 post-Esc swallow; TL-572 restore pending.
            bool block = SoulShopOverlaySession.IsShopInert
                || SoulShopConfirmSteal.IsPostCloseEscSwallow;
            return !block;
        }

        private static bool SoulShopCloseSetOpenPrefix(bool __0)
        {
            if (!__0 && (SoulShopOverlaySession.IsShopInert
                || SoulShopConfirmSteal.IsPostCloseEscSwallow))
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// Scene hook — start preload on Town load. Abort/destroy when leaving Town.
        /// </summary>
        public static void OnSceneLoaded(string sceneName)
        {
            string n = sceneName ?? "";
            bool town = n.IndexOf("Town", StringComparison.OrdinalIgnoreCase) >= 0;
            try { SoulShopBehindSolo.ClearLiveOpenRefs(); }
            catch { /* ignore */ }

            if (town)
            {
                _preloadTownHint = n;
                if (PreloadEnabled)
                    StartPreload("town." + n);
            }
            else
            {
                // TL-517/F-3: leave Town while overlay active/closing/settling must ForceIdle.
                bool sessionBusy = SoulShopOverlaySession.Current != SoulShopOverlaySession.Phase.Idle
                    || SoulShopConfirmSteal.IsStealArmed
                    || _cachedHost != null
                    || _phase != PreloadPhase.Idle
                    || _closeAnimRunning;
                if (sessionBusy)
                {
                    _animKind = OpenCloseAnimKind.None;
                    _closeAnimRunning = false;
                    _pendingCloseReason = null;
                    try { SoulShopOverlaySession.ForceIdle("leaveScene." + n); }
                    catch { /* ignore */ }
                    AbortPreload("leaveScene." + n, destroyHost: true);
                    try { WindowManagerDummy.DestroyDummy(); }
                    catch { /* ignore */ }
                }
            }
        }

        public static void StartPreload(string reason)
        {
            if (IsCacheReady)
                return;
            if (_phase == PreloadPhase.RebuildRows
                || _phase == PreloadPhase.BuildHost || _phase == PreloadPhase.Finalize
                || _phase == PreloadPhase.ReadyLayout
                || _phase == PreloadPhase.WaitSources
                || _phase == PreloadPhase.TweenResolve)
            {
                return;
            }

            _rush = false;
            _pendingShowSlot = TraitSlot.None;
            // TL-594: Town's first preload frame is type resolve only.
            bool town = !string.IsNullOrEmpty(reason)
                && reason.StartsWith("town.", StringComparison.OrdinalIgnoreCase);
            _phase = town ? PreloadPhase.TweenResolve : PreloadPhase.WaitSources;
        }

        public static void AbortPreload(string reason, bool destroyHost)
        {
            try
            {
                Patches.UiModExperiments.AbortChunkedPickerRebuild(destroyTemplates: true);
            }
            catch { /* ignore */ }

            if (destroyHost)
                DestroyCachedHost();

            _phase = PreloadPhase.Idle;
            _cacheReady = false;
            _rush = false;
            _pendingShowSlot = TraitSlot.None;
            _dummyPreloadPending = false;
        }

        /// <summary>
        /// Town preload: build the WindowManager dummy on its own tick after Ready so the first
        /// SELECT of the visit hits ensure reuse=1. Rush/sync opens still build it on SELECT.
        /// </summary>
        private static void ArmDummyPreload()
        {
            if (_rush)
                return;
            _dummyPreloadPending = true;
            _dummyPreloadFrame = Time.frameCount;
        }

        private static void TickDummyPreload()
        {
            _dummyPreloadPending = false;
            if (IsActive || IsClosing || _phase != PreloadPhase.Ready || !IsCacheReady)
                return;
            try
            {
                bool ok = WindowManagerDummy.EnsureDummy(out string ensureDetail);
                if (!ok)
                    Plugin.Log?.LogWarning($"{LogTag} dummyPreload FAIL ensure={ensureDetail}");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} dummyPreload FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// SELECT — TL-189: cache if Ready, rush-join to Ready, else sync rebuild.
        /// Never shows a mid-spread host. Returns false so OmniUI confirm is consumed.
        /// </summary>
        public static bool BeginFromSelect(TraitSlot shopType)
        {
            if (shopType != TraitSlot.One && shopType != TraitSlot.Two)
            {
                return false;
            }

            if (!TraitShopCatalog.HasOwnedGate(shopType))
            {
                return false;
            }

            if (IsActive && !IsClosing && _activeSlot == shopType)
            {
                return false;
            }

            // TL-517/F-2: pending close/restore must immediate-restore before reopen.
            if (IsActive || IsClosing)
            {
                FinishCloseNow("reopen");
            }
            else if (SoulShopOverlaySession.IsRestorePending
                || SoulShopOverlaySession.Current != SoulShopOverlaySession.Phase.Idle
                || SoulShopConfirmSteal.IsStealArmed)
            {
                try
                {
                    SoulShopConfirmSteal.DisarmStealAndRestoreShop("picker.Reopen.settle");
                    WindowManagerDummy.ClearActiveWindowDefer();
                    WindowManagerDummy.OnPickerClose("reopen");
                    SoulShopOverlaySession.ForceIdle("reopen");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning(
                    $"{LogTag} BeginFromSelect reopenSettle FAIL " +
                        $"ex={ex.GetType().Name}:{ex.Message}");
                }
            }
            _pendingShowSlot = shopType;
            if (PreloadEnabled && IsCacheReady)
            {
                string detail;
                OpenMustRemeasureBounds = false;
                if (ShowCached(shopType, out detail))
                {
                    return false;
                }
            }

            if (PreloadEnabled)
            {
                if (_phase == PreloadPhase.Idle || _phase == PreloadPhase.Ready)
                    StartPreload("select." + (int)shopType);
                if (_phase == PreloadPhase.WaitSources
                    || _phase == PreloadPhase.BuildHost
                    || _phase == PreloadPhase.RebuildRows
                    || _phase == PreloadPhase.Finalize
                    || _phase == PreloadPhase.ReadyLayout
                    || _phase == PreloadPhase.TweenResolve)
                {
                    _rush = true;
                    int guard = 0;
                    while (!IsCacheReady && guard < 128
                        && (_phase == PreloadPhase.WaitSources
                            || _phase == PreloadPhase.BuildHost
                    || _phase == PreloadPhase.RebuildRows
                    || _phase == PreloadPhase.Finalize
                    || _phase == PreloadPhase.ReadyLayout
                    || _phase == PreloadPhase.TweenResolve))
                    {
                        PreloadPhase before = _phase;
                        AdvancePreload(budgetRows: RushRowsPerTick * 4);
                        guard++;
                        if (_phase == before && before == PreloadPhase.WaitSources)
                            break;
                    }
                    if (IsCacheReady)
                    {
                        string detail;
                        OpenMustRemeasureBounds = true;
                        if (ShowCached(shopType, out detail))
                        {
                            return false;
                        }
                    }
                }
            }

            // Sync fallback when cache is not Ready (never show mid-spread).
            string syncDetail;
            bool syncOk = TryOpenSync(shopType, out syncDetail);
            if (!syncOk)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} BeginFromSelect OPEN FAIL slot={(int)shopType} {syncDetail}");
                return false;
            }

            return false;
        }

        public static void Tick()
        {

            try
            {
                // TL-409/410: gate TweenManager dim + picker fade/drop (shared duration).
                SoulShopUiDim.Tick();
                TickOpenCloseAnim();

                // TL-324/338/344/351/406: up/down + game Confirm → PICK while steal armed.
                PickerInputNav.TickVerticalCycle();
                // TL-404: TweenManager gate (SmoothStep path retired).
                PickerInputNav.TickScrollEase();
                // TL-481 TickWheelScrollbarThumbSync deleted (1.0.131 / TL-491).

                // TL-339/350: pin shop ScrollRect + soft entryIdx freeze.
                SoulShopConfirmSteal.TickFreezeShopScroll();
                // TL-439: clear OnDeselect hold after post-close UpdateState settle frames.
                // TL-500: TickPostCloseEscSwallow runs inside TickHoldSettle.
                SoulShopConfirmSteal.TickHoldSettle();

            }
            catch
            {
                // Input optional
            }

            if (PreloadEnabled && _phase != PreloadPhase.Idle && _phase != PreloadPhase.Ready)
            {
                int budget = _rush ? RushRowsPerTick : RowsPerTick;
                AdvancePreload(budget);
            }

            if (_dummyPreloadPending && Time.frameCount > _dummyPreloadFrame)
                TickDummyPreload();

            try { TickColdOpenWarmup(); }
            catch { /* warm-up optional */ }

            if (!IsActive)
                return;

            // TL-402: during close fade, keep Esc swallow / steal armed; no new Esc/Close.
            if (IsClosing)
                return;

            if (_escSwallowFrames > 0)
            {
                _escSwallowFrames--;
                return;
            }

            try
            {
                // TL-509: keyboard Esc and/or Rewired Window_Cancel (gamepad B) → Close("esc").
                // Bypass-read sees Cancel; game still gets suppressed false.
                bool escKey = false;
                try { escKey = Input.GetKeyDown(KeyCode.Escape); }
                catch { /* optional */ }
                bool cancelDown = false;
                try { cancelDown = SoulShopConfirmSteal.TryReadWindowCancelDownBypass(); }
                catch { /* optional */ }
                if (escKey || cancelDown)
                    Close("esc");
            }
            catch
            {
                // Input optional
            }
        }

        private static void AdvancePreload(int budgetRows)
        {
            try
            {
                switch (_phase)
                {
                    case PreloadPhase.TweenResolve:
                        AdvanceTweenResolve();
                        break;
                    case PreloadPhase.WaitSources:
                        AdvanceWaitSources();
                        break;
                    case PreloadPhase.BuildHost:
                        AdvanceBuildHost();
                        break;
                    case PreloadPhase.RebuildRows:
                        AdvanceRebuildRows(budgetRows);
                        break;
                    case PreloadPhase.Finalize:
                        AdvanceFinalize();
                        break;
                    case PreloadPhase.ReadyLayout:
                        AdvanceReadyLayout();
                        break;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} AdvancePreload FAIL {_phase}: {ex.Message}");
                AbortPreload("advanceEx", destroyHost: true);
            }
        }

        /// <summary>
        /// TL-594: first Town preload frame resolves tween types only.
        /// Host build and the rest of preload start on a later frame. No tween is started.
        /// </summary>
        private static void AdvanceTweenResolve()
        {
            try { Rl2TweenUtil.ResolveTypesOnly(); }
            catch { /* SELECT still resolves on the first tween call */ }
            _phase = PreloadPhase.WaitSources;
        }

        private static void AdvanceWaitSources()
        {
            // 1.0.90 TL-202: only need PlayerCard list — no OmniUI shell clone.
            Transform list = FindPlayerCardListSource();
            if (list == null)
                return;

            _phase = PreloadPhase.BuildHost;
            AdvanceBuildHost();
        }

        private static void AdvanceBuildHost()
        {
            Transform listSrc = FindPlayerCardListSource();
            if (listSrc == null)
            {
                _phase = PreloadPhase.WaitSources;
                return;
            }

            DestroyCachedHost();

            string buildDetail;
            GameObject host = BuildIndependentCanvasHost(listSrc, out buildDetail);
            if (host == null)
            {
                AbortPreload("hostBuildFail " + buildDetail, destroyHost: false);
                return;
            }

            EnsurePickerVisible(host);
            host.SetActive(false); // stay inactive until SELECT / ready

            string beginDetail;
            if (!Patches.UiModExperiments.BeginChunkedPickerRebuild(
                    host.transform, TraitSlot.One, out beginDetail))
            {
                UnityEngine.Object.Destroy(host);
                AbortPreload("chunkBeginFail " + beginDetail, destroyHost: false);
                return;
            }

            _cachedHost = host;
            _cacheReady = false;
            _phase = PreloadPhase.RebuildRows;
        }

        private static void AdvanceRebuildRows(int budgetRows)
        {
            if (!Patches.UiModExperiments.IsChunkedPickerRebuildActive)
            {
                AbortPreload("chunkLost", destroyHost: true);
                return;
            }

            string tickDetail;
            bool more = Patches.UiModExperiments.TickChunkedPickerRebuild(
                budgetRows, out tickDetail);
            if (more)
                return;

            _phase = PreloadPhase.Finalize;
            AdvanceFinalize();
        }

        private static void AdvanceFinalize()
        {
            // 1.0.90 TL-188: 1 SplitRow layout per frame (rush burns more).
            string finDetail;
            bool more = Patches.UiModExperiments.TickChunkedPickerFinalize(
                _rush ? RushRowsPerTick : 1, out finDetail);
            if (more)
                return;

            if (string.IsNullOrEmpty(finDetail)
                || !finDetail.StartsWith("chunkFinish", StringComparison.Ordinal))
            {
                AbortPreload("chunkFinishFail " + finDetail, destroyHost: true);
                return;
            }

            if (_cachedHost != null && !_cachedHost.Equals(null))
            {
                // Wake once while hidden so later opens do not rebuild every row.
                _cachedHost.SetActive(true);
                EnsurePickerVisible(_cachedHost);
                Patches.UiModExperiments.EnsurePickerScrollChrome(
                    _cachedHost.transform, "preloadFinalize");
                PickerShellConfig.Apply(_cachedHost, "preloadFinalize");
                RestoreHostRest(_cachedHost);
                RestoreDropRest(_cachedHost);
                // O4: leave the canvas enabled at alpha 0 so the next tick can read layout.
                EnsurePickerHideGroup(_cachedHost);
                SetPickerDrawn(_cachedHost, true);
                SetPickerHideAlpha(_cachedHost);
                _phase = PreloadPhase.ReadyLayout;
                if (_rush)
                    AdvanceReadyLayout();
                return;
            }

            _cacheReady = true;
            _phase = PreloadPhase.Ready;
            ArmDummyPreload();
            _rush = false;
        }

        private static void AdvanceReadyLayout()
        {
            if (_cachedHost != null && !_cachedHost.Equals(null))
            {
                int budget = _rush ? 256 : 8;
                bool more = PickerInputNav.TickTownBoundsFill(_cachedHost, budget);
                if (more)
                    return;
            }

            if (_cachedHost != null && !_cachedHost.Equals(null))
                SetPickerDrawn(_cachedHost, false);

            _cacheReady = true;
            _phase = PreloadPhase.Ready;
            ArmDummyPreload();
            _rush = false;
        }

        private static bool ShowCached(TraitSlot shopType, out string detail)
        {
            detail = "";
            if (!IsCacheReady)
            {
                detail = "cacheNotReady";
                return false;
            }

            try
            {
                Patches.UiModExperiments.RebindPickerSlot(
                    _cachedHost.transform,
                    shopType);
                if (!_cachedHost.activeSelf)
                    _cachedHost.SetActive(true);
                RestoreHostRest(_cachedHost);
                RestoreDropRest(_cachedHost);
                SetPickerDrawn(_cachedHost, true);
                _cachedHost.transform.SetAsLastSibling();
                _host = _cachedHost;
                _activeSlot = shopType;
                _escSwallowFrames = 2;
                _pendingShowSlot = TraitSlot.None;
                detail = "host=" + BuildPath(_cachedHost.transform) + " wired=1";
                // TL-517/F-5: EnterOpening before mute (SetKeyboardEnabled false).
                try { SoulShopOverlaySession.EnterOpening("cacheOpen"); }
                catch { /* optional */ }
                // TL-390: stash Buy/SELECT BEFORE WMDUMMY + mute (ES still on shop Buy).
                SoulShopConfirmSteal.StashShopBuyBeforeMute("cacheOpen");
                // 1.0.89.7 / 1.0.90.1: exclusivity via stripped WC dummy ActiveWindow only.
                WindowManagerDummy.OnPickerOpen("cache");
                // TL-595: cached open does not rescan SoulShopOmniUIEntry.
                // TL-247: skip when preload already copied the Soul Shop scaler.
                if (!_scalerFromSoulShop)
                    ApplySoulShopCanvasScaler(_cachedHost, "cacheOpen");
                // TL-265/251: keep/re-fire OnOpen blur; sort under picker (TL-240).
                SoulShopBehindSolo.DriveLiveBehindSoloUnderPicker(_cachedHost, "cacheOpen");
                // TL-314: stronger shop mute (Selectable + OmniUI entry/button) — no global park.
                SoulShopMute.ApplyMute("cacheOpen");
                // TL-318/346: OmniUI confirm steal + window Behaviour.enabled mute — no global park.
                // (ArmSteal → TL-350 Harmony mute + TL-324/325/344/351 FixNavAndSelectCurrent.)
                SoulShopConfirmSteal.ArmSteal("cacheOpen");
                // TL-309: productize TL-303 tint dim under picker open (mul≈0.45).
                SoulShopUiDim.ApplyDim("cacheOpen");
                // TL-402: fade+drop open (synced to dim duration).
                BeginOpenAnim(_cachedHost, "cacheOpen");
                return true;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.Message;
                return false;
            }
        }

        /// <summary>Sync full open when preload unavailable (independent Canvas host).</summary>
        private static bool TryOpenSync(TraitSlot shopType, out string detail)
        {
            detail = "";
            try
            {
                Transform listSrc = FindPlayerCardListSource();
                if (listSrc == null)
                {
                    detail = "noPlayerCardListSource";
                    return false;
                }

                DestroyCachedHost();

                string buildDetail;
                GameObject host = BuildIndependentCanvasHost(listSrc, out buildDetail);
                if (host == null)
                {
                    detail = "hostBuildFail " + buildDetail;
                    return false;
                }

                Transform nested = FindNamedDescendant(host.transform, NestedListName);
                string visDetail = EnsurePickerVisible(host);
                host.SetActive(true);

                string rebuildDetail;
                bool rebuilt = Patches.UiModExperiments.TryRebuildPickerList(
                    host.transform, shopType, out rebuildDetail);
                if (!rebuilt)
                {
                    UnityEngine.Object.Destroy(host);
                    detail = "rebuildFail " + rebuildDetail;
                    return false;
                }

                EnsurePickerVisible(host);
                host.transform.SetAsLastSibling();

                _cachedHost = host;
                _cacheReady = true;
                _phase = PreloadPhase.Ready;
                _host = host;
                OpenMustRemeasureBounds = true;
                // TL-595: sync open may keep the scan; store scene-valid entries only.
                EnsureShopEntryCache();
                _activeSlot = shopType;
                _escSwallowFrames = 2;
                detail =
                    "host=" + BuildPath(host.transform) +
                    " nest=" + (nested != null ? BuildPath(nested) : "?") +
                    " build={" + buildDetail + "} vis={" + visDetail + "} " + rebuildDetail;
                // TL-517/F-5: EnterOpening before mute (SetKeyboardEnabled false).
                try { SoulShopOverlaySession.EnterOpening("syncOpen"); }
                catch { /* optional */ }
                // TL-390: stash Buy/SELECT BEFORE WMDUMMY + mute (ES still on shop Buy).
                SoulShopConfirmSteal.StashShopBuyBeforeMute("syncOpen");
                WindowManagerDummy.OnPickerOpen("sync");
                // TL-208: chrome first, then baseline + Apply (post-chrome).
                Patches.UiModExperiments.EnsurePickerScrollChrome(host.transform, "syncOpen");
                PickerShellConfig.ResetBaseline();
                PickerShellConfig.Apply(host, "syncOpen");
                SetPickerDrawn(host, true);
                // TL-247: Soul Shop CanvasScaler onto host (sync-on-open fallback).
                ApplySoulShopCanvasScaler(host, "syncOpen");
                // TL-265/251: keep/re-fire OnOpen blur; sort under picker (TL-240).
                SoulShopBehindSolo.DriveLiveBehindSoloUnderPicker(host, "syncOpen");
                // TL-314: stronger shop mute (Selectable + OmniUI entry/button) — no global park.
                SoulShopMute.ApplyMute("syncOpen");
                // TL-318/346: OmniUI confirm steal + window Behaviour.enabled mute — no global park.
                // (ArmSteal → TL-350 Harmony mute + TL-324/325/344/351 FixNavAndSelectCurrent.)
                SoulShopConfirmSteal.ArmSteal("syncOpen");
                // TL-309: productize TL-303 tint dim under picker open (mul≈0.45).
                SoulShopUiDim.ApplyDim("syncOpen");
                // TL-402: fade+drop open (synced to dim duration).
                BeginOpenAnim(host, "syncOpen");
                return true;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.Message;
                Plugin.Log?.LogWarning($"{LogTag} TryOpenSync FAIL {ex}");
                return false;
            }
        }

        /// <summary>
        /// 1.0.90 TL-202: own Canvas + GraphicRaycaster hosting a PlayerCard RightPage/ScrollRect
        /// clone. Never clones Soul Shop OmniUI shell — no duplicate shop chrome.
        /// </summary>
        private static GameObject BuildIndependentCanvasHost(Transform listSrc, out string detail)
        {
            detail = "";
            if (listSrc == null)
            {
                detail = "listSrc=null";
                return null;
            }

            try
            {
                Transform wmParent = FindWindowManagerTransform() ?? listSrc.root;
                GameObject host = new GameObject(HostRootName, typeof(RectTransform));
                if (wmParent != null)
                    host.transform.SetParent(wmParent, false);
                host.transform.SetAsLastSibling();

                // Canvas lives on a child, same hide role as the original shell WindowCanvas.
                // Host root stays the active switch so preload can keep the picker inactive.
                GameObject canvasGo = new GameObject(PickerCanvasName, typeof(RectTransform));
                canvasGo.transform.SetParent(host.transform, false);
                StretchFull(canvasGo.transform);

                Canvas srcCanvas = listSrc.GetComponentInParent<Canvas>();
                Canvas canvas = canvasGo.AddComponent<Canvas>();
                if (srcCanvas != null)
                {
                    canvas.renderMode = srcCanvas.renderMode;
                    canvas.worldCamera = srcCanvas.worldCamera;
                    canvas.planeDistance = srcCanvas.planeDistance;
                    canvas.sortingLayerID = srcCanvas.sortingLayerID;
                    canvas.additionalShaderChannels = srcCanvas.additionalShaderChannels;
                }
                else
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }

                canvas.overrideSorting = false;
                canvas.sortingOrder = 5000;

                if (canvasGo.GetComponent<GraphicRaycaster>() == null)
                    canvasGo.AddComponent<GraphicRaycaster>();

                // TL-247: prefer Soul Shop CanvasScaler; PlayerCard src as build-time fallback.
                string scalerDetail;
                if (!TryCopySoulShopCanvasScaler(host, out scalerDetail) && srcCanvas != null)
                {
                    var srcScaler = srcCanvas.GetComponent<CanvasScaler>();
                    if (srcScaler != null)
                    {
                        CopyCanvasScalerOnto(host, srcScaler);
                        scalerDetail = "fallback=playerCard";
                    }
                    else
                    {
                        scalerDetail = "fallback=none soulMiss=1 srcMiss=1";
                    }
                }

                var hostRt = host.GetComponent<RectTransform>();
                var srcRt = listSrc as RectTransform ?? listSrc.GetComponent<RectTransform>();
                float w = 780f;
                float h = 900f;
                if (srcRt != null)
                {
                    float sw = srcRt.rect.width;
                    float sh = srcRt.rect.height;
                    if (sw > 8f) w = sw;
                    if (sh > 8f) h = sh;
                }

                hostRt.anchorMin = new Vector2(0.5f, 0.5f);
                hostRt.anchorMax = new Vector2(0.5f, 0.5f);
                hostRt.pivot = new Vector2(0.5f, 0.5f);
                hostRt.sizeDelta = new Vector2(w, h);
                hostRt.anchoredPosition = Vector2.zero;
                hostRt.localScale = Vector3.one;
                hostRt.localRotation = Quaternion.identity;

                MarkPickerHost(host);
                StripForeignWindowControllers(host);

                GameObject dropGo = new GameObject(DropWrapName, typeof(RectTransform));
                dropGo.transform.SetParent(canvasGo.transform, false);
                StretchFull(dropGo.transform);
                var dropRt = dropGo.GetComponent<RectTransform>();
                dropRt.pivot = new Vector2(0.5f, 0.5f);
                dropRt.anchoredPosition = DropRestPos;
                dropRt.localScale = Vector3.one;

                GameObject nested = UnityEngine.Object.Instantiate(listSrc.gameObject, dropGo.transform, false);
                nested.name = NestedListName;
                nested.SetActive(true);
                StretchFull(nested.transform);
                StripForeignWindowControllers(nested);

                // TL-209: LeftPage deactivate safety net removed (do not delete — commented).
                // If whole PlayerCard was cloned, hide LeftPage noise.
                // Transform[] kids = nested.GetComponentsInChildren<Transform>(true);
                // for (int i = 0; i < kids.Length; i++)
                // {
                //     Transform t = kids[i];
                //     if (t == null || t.gameObject == null)
                //         continue;
                //     string n = t.name ?? "";
                //     if (n.IndexOf("LeftPage", StringComparison.OrdinalIgnoreCase) >= 0)
                //         t.gameObject.SetActive(false);
                // }

                detail =
                    $"canvasMode={canvas.renderMode} sort={canvas.sortingOrder} " +
                    $"size=({w:0.#}x{h:0.#}) list={BuildPath(listSrc)} " +
                    $"parent={(wmParent != null ? wmParent.name : "none")} " +
                    $"scaler={{{scalerDetail}}}";
                return host;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.GetType().Name + ":" + ex.Message;
                return null;
            }
        }

        public static void Close(string reason)
        {
            if (_closeAnimRunning)
                return;

            string r = reason ?? "close";
            // TL-500/504: Esc — arm Cancel swallow + defer ActiveWindow restore until Escape up.
            if (r.IndexOf("esc", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                SoulShopConfirmSteal.ArmPostCloseEscSwallow(r);
                WindowManagerDummy.DeferActiveWindowRestore(r);
            }

            // TL-402/515: reverse fade+drop, then FinishClose (keeps host alive for tween).
            try { SoulShopOverlaySession.EnterClosingTween(r); }
            catch { /* optional */ }
            if (_host != null && !_host.Equals(null) && BeginCloseAnim(r))
                return;

            FinishClose(r);
        }

        /// <summary>
        /// TL-457/517: skip/abort the reverse anim and close synchronously (reopen = immediate restore).
        /// </summary>
        private static void FinishCloseNow(string reason)
        {
            bool wasClosing = _closeAnimRunning;
            string r = wasClosing ? (_pendingCloseReason ?? reason) : reason;
            StopPickerTweens();
            _animKind = OpenCloseAnimKind.None;
            _closeAnimRunning = false;
            bool reopen = (reason ?? "").IndexOf("reopen", StringComparison.OrdinalIgnoreCase) >= 0
                || (r ?? "").IndexOf("reopen", StringComparison.OrdinalIgnoreCase) >= 0;
            FinishClose(r ?? "close", immediateRestore: reopen);
        }

        /// <summary>
        /// TL-402/373/309/265/515/517/189: hide keep-host cache when Ready; settle or immediate restore.
        /// StickyEsc / WindowBlur restore retired (TL-400).
        /// </summary>
        private static void FinishClose(string reason, bool immediateRestore = false)
        {
            TraitSlot slot = _activeSlot;
            _animKind = OpenCloseAnimKind.None;
            _closeAnimRunning = false;
            _pendingCloseReason = null;
            _hostCanvasGroup = null;

            try { Patches.UiModExperiments.RestorePickPaintOnClose(); }
            catch { /* optional */ }

            try
            {
                if (PreloadEnabled
                    && _cacheReady
                    && _cachedHost != null
                    && !_cachedHost.Equals(null))
                {
                    try
                    {
                        SetPickerDrawn(_cachedHost, false);
                        RestoreHostRest(_cachedHost);
                        RestoreDropRest(_cachedHost);
                    }
                    catch { /* ignore */ }
                    _host = null;
                    _phase = PreloadPhase.Ready;
                }
                else
                {
                    DestroyCachedHost();
                    _phase = PreloadPhase.Idle;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Close destroy FAIL {ex.Message}");
            }
            finally
            {
                _host = null;
                _activeSlot = TraitSlot.None;
                if (!PreloadEnabled || !IsCacheReady)
                    _cacheReady = false;
                try
                {
                    if (!PreloadEnabled || !IsCacheReady)
                        PickerShellConfig.ResetBaseline();
                }
                catch { /* ignore */ }
                try { PickerInputNav.ResetPickIndex(); }
                catch { /* ignore */ }
            }

            if (immediateRestore)
            {
                // TL-517/F-2: reopen restores immediately and cancels the 0.4s timer.
                string reopenR = "picker.Reopen." + (reason ?? "?");
                try
                {
                    SoulShopConfirmSteal.DisarmStealAndRestoreShop(reopenR);
                    WindowManagerDummy.ClearActiveWindowDefer();
                    WindowManagerDummy.OnPickerClose("reopen");
                    SoulShopOverlaySession.ForceIdle("reopen");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning(
                    $"{LogTag} Close REOPEN FAIL {ex.Message}");
                }
            }
            else
            {
                // TL-572/573: shop restore stays on the 0.4s timer armed at close start.
                // Visual hide does not restore again. F-1: MarkPostCloseEscDisarmed only after Disarm.
                if (SoulShopOverlaySession.IsRestorePending)
                {
                    // Visual hide does not restore again while the 0.4s timer is pending.
                }
                else if (!SoulShopOverlaySession.IsShopInert)
                {
                    // Restore already ran on the 0.4s timer. Do not run it twice.
                }
                else
                {
                    try
                    {
                        string closeR = "picker.Close." + (reason ?? "?");
                        SoulShopOverlaySession.CompleteRestore(closeR);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning(
                    $"{LogTag} Close SESSION FAIL {ex.Message} — fallback immediate restore");
                        try
                        {
                            SoulShopConfirmSteal.CompleteDeferredShopRestore(
                                "picker.Close." + (reason ?? "?"));
                            WindowManagerDummy.ClearActiveWindowDefer();
                            WindowManagerDummy.OnPickerClose("picker.Close." + (reason ?? "?"));
                            SoulShopOverlaySession.ForceIdle("sessionFail");
                        }
                        catch { /* optional */ }
                    }
                }
            }

            // TL-400: RestoreDim once here — not again in HideRestoreLiveBehindSolo.
            try
            {
                SoulShopUiDim.RestoreDim("picker.Close." + (reason ?? "?"));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Close UIDIM FAIL {ex.Message}");
            }

            try
            {
                RefreshSoulShopChrome(slot, reason);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Close refresh FAIL {ex.Message}");
            }

            try
            {
                SoulShopBehindSolo.HideRestoreLiveBehindSolo("picker.Close." + (reason ?? "?"));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Close stickyBlur FAIL {ex.GetType().Name}:{ex.Message}");
            }

        }

        /// <summary>
        /// TL-402/410: start open fade α0→1 on host CanvasGroup.alpha + drop on TL_PickerDrop
        /// anchoredPosition.x/y via TweenManager (Quad.EaseInOut; dur locked 0.5 TL-564).
        /// </summary>
        private static void BeginOpenAnim(GameObject host, string reason)
        {
            try
            {
                if (host == null || host.Equals(null))
                    return;
                RectTransform rt = FindDropWrap(host);
                if (rt == null)
                    LogDropTargetMiss("open", reason);
                CanvasGroup cg = host.GetComponent<CanvasGroup>();
                if (cg == null)
                    cg = host.AddComponent<CanvasGroup>();
                _hostCanvasGroup = cg;

                float ox = PickerShellConfig.DropOffsetX;
                float oy = PickerShellConfig.DropOffsetY;

                _animRestPos = DropRestPos;
                _animFromPos = DropRestPos + new Vector2(ox, oy);
                _animToPos = DropRestPos;
                _animToAlpha = 1f;
                _animDur = SoulShopUiDim.DefaultDimTweenDuration; // TL-564 sync dim
                _animStart = Time.unscaledTime;
                _animKind = OpenCloseAnimKind.Open;

                if (rt != null)
                    rt.anchoredPosition = _animFromPos;
                cg.alpha = 0f;
                cg.interactable = true;
                cg.blocksRaycasts = true;

                if (_animDur <= 0.0001f)
                {
                    ApplyOpenCloseInstant(rt, cg);
                    _animKind = OpenCloseAnimKind.None;
                    return;
                }

                if (!StartPickerTweenManager(cg, rt, _animToAlpha, _animToPos, reason, open: true))
                {
                    ApplyOpenCloseInstant(rt, cg);
                    _animKind = OpenCloseAnimKind.None;
                    return;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} openAnim FAIL ex={ex.GetType().Name}:{ex.Message}");
                _animKind = OpenCloseAnimKind.None;
            }
        }

        /// <summary>
        /// TL-402/410: reverse fade+drop via TweenManager; returns true if anim started
        /// (FinishClose deferred until Tick gate / complete).
        /// </summary>
        private static bool BeginCloseAnim(string reason)
        {
            try
            {
                if (_host == null || _host.Equals(null))
                    return false;
                RectTransform rt = FindDropWrap(_host);
                if (rt == null)
                    LogDropTargetMiss("close", reason);
                CanvasGroup cg = _hostCanvasGroup != null && !_hostCanvasGroup.Equals(null)
                    ? _hostCanvasGroup
                    : _host.GetComponent<CanvasGroup>();
                if (cg == null)
                    cg = _host.AddComponent<CanvasGroup>();
                _hostCanvasGroup = cg;

                float ox = PickerShellConfig.DropOffsetX;
                float oy = PickerShellConfig.DropOffsetY;

                _animRestPos = DropRestPos;
                _animFromPos = rt != null ? rt.anchoredPosition : DropRestPos;
                _animToPos = DropRestPos + new Vector2(ox, oy);
                _animToAlpha = 0f;
                _animDur = SoulShopUiDim.DefaultDimTweenDuration; // TL-564
                _animStart = Time.unscaledTime;
                _animKind = OpenCloseAnimKind.Close;
                _pendingCloseReason = reason;
                _closeAnimRunning = true;
                cg.interactable = false;
                cg.blocksRaycasts = false;

                // Kick dim restore in parallel (same duration). FinishClose RestoreDim no-ops if done.
                try { SoulShopUiDim.RestoreDim("picker.CloseAnim." + (reason ?? "?")); }
                catch { /* optional */ }

                if (_animDur <= 0.0001f)
                {
                    ApplyOpenCloseInstant(rt, cg);
                    _closeAnimRunning = false;
                    _animKind = OpenCloseAnimKind.None;
                    return false;
                }

                if (!StartPickerTweenManager(cg, rt, _animToAlpha, _animToPos, reason, open: false))
                {
                    ApplyOpenCloseInstant(rt, cg);
                    _closeAnimRunning = false;
                    _animKind = OpenCloseAnimKind.None;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} closeAnim FAIL ex={ex.GetType().Name}:{ex.Message}");
                _closeAnimRunning = false;
                _animKind = OpenCloseAnimKind.None;
                return false;
            }
        }

        /// <summary>
        /// TL-410: TweenManager on host CanvasGroup.alpha + TL_PickerDrop anchoredPosition.x/y.
        /// Missing wrapper skips the drop only. Instant fallback (FB-079) if TM/Quad miss.
        /// </summary>
        private static bool StartPickerTweenManager(
            CanvasGroup cg,
            RectTransform rt,
            float toAlpha,
            Vector2 toPos,
            string reason,
            bool open)
        {
            bool fadeOk = cg != null && !cg.Equals(null)
                && Rl2TweenUtil.TryTweenToUnscaled(
                    cg, _animDur, PickerFadeTweenId, "alpha", toAlpha);
            bool dropOk = rt == null || rt.Equals(null)
                || Rl2TweenUtil.TryTweenToUnscaled(
                    rt,
                    _animDur,
                    PickerDropTweenId,
                    "anchoredPosition.x", toPos.x,
                    "anchoredPosition.y", toPos.y);

            if (fadeOk && dropOk)
                return true;

            Rl2TweenUtil.TryStopContaining(PickerFadeTweenId, runEndHandlers: false);
            Rl2TweenUtil.TryStopContaining(PickerDropTweenId, runEndHandlers: false);
            return false;
        }

        private static void ApplyOpenCloseInstant(RectTransform rt, CanvasGroup cg)
        {
            if (rt != null && !rt.Equals(null))
                rt.anchoredPosition = _animToPos;
            if (cg != null && !cg.Equals(null))
                cg.alpha = _animToAlpha;
        }

        /// <summary>
        /// TL-410: gate only — TweenManager drives host alpha + TL_PickerDrop anchoredPosition.
        /// Tick lerp write path retired. Reverse close still FinishClose after complete.
        /// </summary>
        private static void TickOpenCloseAnim()
        {
            if (_animKind == OpenCloseAnimKind.None)
                return;
            try
            {
                if (_host == null || _host.Equals(null))
                {
                    if (_animKind == OpenCloseAnimKind.Close)
                    {
                        string r = _pendingCloseReason ?? "close";
                        StopPickerTweens();
                        _animKind = OpenCloseAnimKind.None;
                        _closeAnimRunning = false;
                        FinishClose(r);
                    }
                    else
                    {
                        StopPickerTweens();
                        _animKind = OpenCloseAnimKind.None;
                    }
                    return;
                }

                float dur = _animDur;
                float gate = dur + 0.05f;
                bool done = dur <= 0.0001f || Time.unscaledTime - _animStart >= gate;
                if (!done)
                    return;

                RectTransform rt = FindDropWrap(_host);
                CanvasGroup cg = _hostCanvasGroup != null && !_hostCanvasGroup.Equals(null)
                    ? _hostCanvasGroup
                    : _host.GetComponent<CanvasGroup>();
                ApplyOpenCloseInstant(rt, cg);
                StopPickerTweens();

                if (_animKind == OpenCloseAnimKind.Close)
                {
                    string r = _pendingCloseReason ?? "close";
                    _animKind = OpenCloseAnimKind.None;
                    _closeAnimRunning = false;
                    FinishClose(r);
                }
                else
                {
                    _animKind = OpenCloseAnimKind.None;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} openCloseAnim FAIL ex={ex.GetType().Name}:{ex.Message}");
                StopPickerTweens();
                if (_animKind == OpenCloseAnimKind.Close)
                {
                    string r = _pendingCloseReason ?? "close";
                    _animKind = OpenCloseAnimKind.None;
                    _closeAnimRunning = false;
                    FinishClose(r);
                }
                else
                    _animKind = OpenCloseAnimKind.None;
            }
        }

        private static void StopPickerTweens()
        {
            Rl2TweenUtil.TryStopContaining(PickerFadeTweenId, runEndHandlers: false);
            Rl2TweenUtil.TryStopContaining(PickerDropTweenId, runEndHandlers: false);
        }

        public static void ApplyPick(TraitPickerOption opt, string rowName)
        {
            if (!IsActive)
            {
                Plugin.Log?.LogWarning($"{LogTag} ApplyPick ignored — picker not active");
                return;
            }

            TraitSlot slot = _activeSlot;
            bool traitOne = slot == TraitSlot.One;
            TraitPickerOption current = traitOne
                ? TraitLockerSave.GetTraitOneOption()
                : TraitLockerSave.GetTraitTwoOption();
            // TL-606: PICK on the already selected trait closes like any other PICK
            // and does not write the locked trait again.
            if (!opt.Equals(current))
            {
                if (traitOne)
                    TraitLockerSave.SetTraitOneOption(opt);
                else
                    TraitLockerSave.SetTraitTwoOption(opt);

                if (TraitLockerSave.TraitOneKind == TraitPickerKind.Trait
                    && TraitLockerSave.TraitTwoKind == TraitPickerKind.Trait
                    && TraitCatalog.TraitsConflict(
                        TraitLockerSave.TraitOneChosen, TraitLockerSave.TraitTwoChosen))
                {
                    if (traitOne)
                    {
                        TraitType adjusted = TraitCatalog.EnsureValid(
                            TraitLockerSave.TraitTwoChosen, TraitLockerSave.TraitOneChosen);
                        TraitLockerSave.SetTraitTwo(adjusted);
                    }
                }
            }


            // TL-425: paint chosen name immediately on Confirm (before close / choose-focus churn).
            try
            {
                Patches.SoulShopEntryChromeUtil.PaintChosenNameImmediate(slot, "confirmName");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} confirmName FAIL ex={ex.GetType().Name}:{ex.Message}");
            }

            Close("pick");
        }

        public static TraitPickerOption GetCurrentOptionForActiveSlot()
        {
            if (_activeSlot == TraitSlot.One)
                return TraitLockerSave.GetTraitOneOption();
            if (_activeSlot == TraitSlot.Two)
                return TraitLockerSave.GetTraitTwoOption();
            return TraitPickerOption.ForNone();
        }

        public static bool IsPickerHost(Transform t)
        {
            if (t == null)
                return false;
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.gameObject != null
                    && string.Equals(p.gameObject.name, HostRootName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static void RememberPlayerCardSource(Transform anyUnderCard)
        {
            _ = anyUnderCard;
        }

        public static void TryCacheSource(string reason)
        {
            _ = reason;
        }

        private static void DestroyCachedHost()
        {
            try
            {
                if (_cachedHost != null && !_cachedHost.Equals(null))
                    UnityEngine.Object.Destroy(_cachedHost);
            }
            catch { /* ignore */ }
            _cachedHost = null;
            _host = null;
            _dropWrap = null;
            _cacheReady = false;
            _scalerFromSoulShop = false;
            _selectShopEntry = null;
            OpenMustRemeasureBounds = false;
            try { PickerInputNav.InvalidateAllRowBoundsCache(); }
            catch { /* ignore */ }
            try { PickerShellConfig.ResetBaseline(); }
            catch { /* ignore */ }
        }

        private static Transform FindPlayerCardListSource()
        {
            Transform win = FindLivePlayerCardWindow();
            if (win == null)
                return null;

            Transform right = FindChildByNameContains(win, "RightPage");
            if (right != null)
                return right;

            Transform scroll = FindChildByNameContains(win, "ScrollRect");
            if (scroll != null
                && (scroll.name.IndexOf("ScrollRectContainer", StringComparison.OrdinalIgnoreCase) < 0))
                return scroll;

            Transform entry = FindChildByNameContains(win, "Trait Entry");
            if (entry != null)
            {
                for (Transform p = entry; p != null && p != win; p = p.parent)
                {
                    string n = p.name ?? "";
                    if (n.IndexOf("ScrollRect", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("RightPage", StringComparison.OrdinalIgnoreCase) >= 0)
                        return p;
                }
            }

            // TL-215: never return a bare WC root without list structure (WmDummy path).
            return null;
        }

        /// <summary>
        /// TL-215: skip TL_WmDummy / picker host; never early-return first inactive WC;
        /// require name PlayerCardWindow or RightPage+Trait Entry under the window.
        /// Prefer activeInHierarchy; fall back to best inactive real card.
        /// </summary>
        private static Transform FindLivePlayerCardWindow()
        {
            try
            {
                Type winType = AccessTools.TypeByName("PlayerCardWindowController")
                    ?? AccessTools.TypeByName("PlayerCardWindow");
                if (winType != null)
                {
                    UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(winType);
                    Transform bestActive = null;
                    Transform bestInactive = null;
                    for (int i = 0; i < all.Length; i++)
                    {
                        var c = all[i] as Component;
                        if (c == null || c.gameObject == null)
                            continue;
                        if (!c.gameObject.scene.IsValid())
                            continue;
                        if (IsPickerHost(c.transform))
                            continue;
                        if (IsWmDummyOrStripped(c.transform))
                            continue;
                        if (!LooksLikeRealPlayerCardWindow(c.transform))
                            continue;

                        if (c.gameObject.activeInHierarchy)
                        {
                            if (bestActive == null)
                                bestActive = c.transform;
                        }
                        else if (bestInactive == null)
                        {
                            bestInactive = c.transform;
                        }
                    }
                    if (bestActive != null)
                        return bestActive;
                    if (bestInactive != null)
                        return bestInactive;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} FindLivePlayerCardWindow type FAIL {ex.Message}");
            }

            return FindNamedWindowChild("PlayerCardWindow");
        }

        private static bool IsWmDummyOrStripped(Transform t)
        {
            if (t == null)
                return false;
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.gameObject != null ? (p.gameObject.name ?? "") : "";
                if (string.Equals(n, WindowManagerDummy.DummyRootName, StringComparison.Ordinal)
                    || string.Equals(n, "TL_WmDummy", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Real PlayerCardWindow: GO name contains PlayerCardWindow, or has RightPage + Trait Entry.
        /// </summary>
        private static bool LooksLikeRealPlayerCardWindow(Transform win)
        {
            if (win == null || win.gameObject == null)
                return false;
            string n = win.gameObject.name ?? "";
            if (n.IndexOf("PlayerCardWindow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Still require at least one Trait Entry so stripped clones lose.
                return FindChildByNameContains(win, "Trait Entry") != null
                    || FindChildByNameContains(win, "RightPage") != null;
            }

            Transform right = FindChildByNameContains(win, "RightPage");
            Transform entry = FindChildByNameContains(win, "Trait Entry");
            return right != null && entry != null;
        }

        private static Transform FindNamedWindowChild(string namePart)
        {
            Transform wm = FindWindowManagerTransform();
            if (wm == null)
                return null;
            Transform bestActive = null;
            Transform bestInactive = null;
            for (int i = 0; i < wm.childCount; i++)
            {
                Transform child = wm.GetChild(i);
                if (child == null || child.gameObject == null)
                    continue;
                string n = child.gameObject.name ?? "";
                if (n.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (IsPickerHost(child))
                    continue;
                if (IsWmDummyOrStripped(child))
                    continue;
                if (!LooksLikeRealPlayerCardWindow(child))
                    continue;
                if (child.gameObject.activeInHierarchy)
                {
                    if (bestActive == null)
                        bestActive = child;
                }
                else if (bestInactive == null)
                {
                    bestInactive = child;
                }
            }
            return bestActive ?? bestInactive;
        }

        private static Transform FindWindowManagerTransform()
        {
            try
            {
                if (_wmTransform != null && !_wmTransform.Equals(null)
                    && _wmTransform.gameObject != null
                    && _wmTransform.gameObject.scene.IsValid())
                    return _wmTransform;

                if (_wmType == null)
                    _wmType = AccessTools.TypeByName("WindowManager");
                if (_wmType != null)
                {
                    UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(_wmType);
                    for (int i = 0; i < all.Length; i++)
                    {
                        var c = all[i] as Component;
                        if (c == null || c.gameObject == null || !c.gameObject.scene.IsValid())
                            continue;
                        if (c.gameObject.name != null
                            && c.gameObject.name.IndexOf("WindowManager", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _wmTransform = c.transform;
                            return _wmTransform;
                        }
                    }
                }
            }
            catch
            {
                // optional
            }
            return null;
        }

        private static void StretchFull(Transform t)
        {
            if (t == null)
                return;
            try
            {
                var rt = t as RectTransform ?? t.GetComponent<RectTransform>();
                if (rt == null)
                    return;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
            }
            catch
            {
                // optional
            }
        }

        /// <summary>
        /// TL-247: copy Soul Shop CanvasScaler onto TL_TraitPickerHost. Prefer WindowCanvas,
        /// then BehindSoloCanvas, then any scaler under Soul Shop. Logs outcome.
        /// </summary>
        private static void ApplySoulShopCanvasScaler(GameObject host, string reason)
        {
            string detail;
            bool ok = TryCopySoulShopCanvasScaler(host, out detail);
        }

        private static bool TryCopySoulShopCanvasScaler(GameObject host, out string detail)
        {
            detail = "soulMiss=1";
            if (host == null || host.Equals(null))
            {
                detail = "hostMiss=1";
                return false;
            }

            try
            {
                Transform soul = FindLiveSoulShopWindowForScaler();
                if (soul == null)
                {
                    detail = "soulMiss=1 pathTried=wm/SoulShop";
                    return false;
                }

                CanvasScaler src = null;
                string srcPath = "";
                Transform wc = FindChildByNameContains(soul, "WindowCanvas");
                if (wc != null)
                {
                    src = wc.GetComponent<CanvasScaler>();
                    if (src != null)
                        srcPath = BuildPath(wc);
                }

                if (src == null)
                {
                    Transform behind = FindChildByNameContains(soul, "BehindSoloCanvas");
                    if (behind != null)
                    {
                        src = behind.GetComponent<CanvasScaler>();
                        if (src != null)
                            srcPath = BuildPath(behind);
                    }
                }

                if (src == null)
                {
                    src = soul.GetComponentInChildren<CanvasScaler>(true);
                    if (src != null)
                        srcPath = BuildPath(src.transform);
                }

                if (src == null)
                {
                    detail = "scalerMiss=1 soul=" + BuildPath(soul);
                    return false;
                }

                CopyCanvasScalerOnto(host, src);
                _scalerFromSoulShop = true;
                var dst = FindPickerCanvasScaler(host);
                detail =
                    "soul=1 path=" + srcPath +
                    " mode=" + (dst != null ? dst.uiScaleMode.ToString() : "?") +
                    " ref=" + (dst != null
                        ? $"({dst.referenceResolution.x:0},{dst.referenceResolution.y:0})"
                        : "?") +
                    " match=" + (dst != null ? dst.matchWidthOrHeight.ToString("0.###") : "?");
                return true;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        private static CanvasScaler FindPickerCanvasScaler(GameObject host)
        {
            GameObject canvasGo = FindPickerCanvasObject(host);
            if (canvasGo == null)
                return null;
            return canvasGo.GetComponent<CanvasScaler>();
        }

        private static GameObject FindPickerCanvasObject(GameObject host)
        {
            if (host == null)
                return null;
            Transform child = host.transform.Find(PickerCanvasName);
            if (child != null)
                return child.gameObject;
            Canvas canvas = host.GetComponent<Canvas>() ?? host.GetComponentInChildren<Canvas>(true);
            return canvas != null ? canvas.gameObject : host;
        }

        private static Transform FindNamedDescendant(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
                return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].name, name, StringComparison.Ordinal))
                    return all[i];
            }
            return null;
        }

        private static void CopyCanvasScalerOnto(GameObject host, CanvasScaler src)
        {
            if (host == null || src == null)
                return;
            GameObject canvasGo = FindPickerCanvasObject(host);
            if (canvasGo == null)
                return;
            var dst = canvasGo.GetComponent<CanvasScaler>();
            if (dst == null)
                dst = canvasGo.AddComponent<CanvasScaler>();
            if (dst.uiScaleMode == src.uiScaleMode
                && dst.referenceResolution == src.referenceResolution
                && dst.screenMatchMode == src.screenMatchMode
                && Mathf.Abs(dst.matchWidthOrHeight - src.matchWidthOrHeight) < 0.0001f
                && Mathf.Abs(dst.referencePixelsPerUnit - src.referencePixelsPerUnit) < 0.0001f
                && Mathf.Abs(dst.scaleFactor - src.scaleFactor) < 0.0001f
                && Mathf.Abs(dst.dynamicPixelsPerUnit - src.dynamicPixelsPerUnit) < 0.0001f)
                return;
            dst.uiScaleMode = src.uiScaleMode;
            dst.referenceResolution = src.referenceResolution;
            dst.screenMatchMode = src.screenMatchMode;
            dst.matchWidthOrHeight = src.matchWidthOrHeight;
            dst.referencePixelsPerUnit = src.referencePixelsPerUnit;
            dst.scaleFactor = src.scaleFactor;
            dst.dynamicPixelsPerUnit = src.dynamicPixelsPerUnit;
        }

        private static void RestoreHostRest(GameObject host)
        {
            if (host == null || host.Equals(null))
                return;
            RectTransform rt = host.transform as RectTransform ?? host.GetComponent<RectTransform>();
            if (rt == null)
                return;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = HostRestPos;
            rt.localScale = Vector3.one;
        }

        private static RectTransform FindDropWrap(GameObject host)
        {
            if (host == null || host.Equals(null))
                return null;
            if (_dropWrap != null && !_dropWrap.Equals(null)
                && _dropWrap.parent != null
                && _dropWrap.parent.parent == host.transform)
                return _dropWrap;
            _dropWrap = null;
            Transform t = host.transform.Find(PickerCanvasName + "/" + DropWrapName);
            if (t != null)
                _dropWrap = t as RectTransform ?? t.GetComponent<RectTransform>();
            return _dropWrap;
        }

        private static void RestoreDropRest(GameObject host)
        {
            RectTransform rt = FindDropWrap(host);
            if (rt == null)
                return;
            rt.anchoredPosition = DropRestPos;
        }

        private static void LogDropTargetMiss(string phase, string reason)
        {
            Plugin.Log?.LogWarning(
                $"{LogTag} dropTarget=miss phase={phase} reason={reason ?? "?"} " +
                $"want={PickerCanvasName}/{DropWrapName} fadeOnly=1");
        }

        /// <summary>
        /// Draw/hide by the child canvas. Host stays active so rows are not rebuilt each open.
        /// </summary>
        public static float GetPickerCanvasScaleFactor(GameObject host)
        {
            try
            {
                GameObject canvasGo = FindPickerCanvasObject(host);
                if (canvasGo == null)
                    return 1f;
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                if (canvas != null)
                    return canvas.scaleFactor;
            }
            catch
            {
                // default
            }
            return 1f;
        }

        private static void EnsurePickerHideGroup(GameObject host)
        {
            if (host == null || host.Equals(null))
                return;
            CanvasGroup cg = host.GetComponent<CanvasGroup>();
            if (cg == null)
                cg = host.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        private static void SetPickerHideAlpha(GameObject host)
        {
            EnsurePickerHideGroup(host);
        }

        private static void SetPickerDrawn(GameObject host, bool drawn)
        {
            if (host == null || host.Equals(null))
                return;
            GameObject canvasGo = FindPickerCanvasObject(host);
            if (canvasGo != null)
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                if (canvas != null)
                    canvas.enabled = drawn;
                GraphicRaycaster raycaster = canvasGo.GetComponent<GraphicRaycaster>();
                if (raycaster != null)
                    raycaster.enabled = drawn;
            }

            CanvasGroup cg = host.GetComponent<CanvasGroup>();
            if (cg == null)
                cg = host.AddComponent<CanvasGroup>();
            if (!drawn)
            {
                cg.alpha = 0f;
                cg.interactable = false;
                cg.blocksRaycasts = false;
            }
        }

        private static Transform FindLiveSoulShopWindowForScaler()
        {
            Transform wm = FindWindowManagerTransform();
            if (wm == null)
                return null;

            Transform bestActive = null;
            Transform bestInactive = null;
            for (int i = 0; i < wm.childCount; i++)
            {
                Transform child = wm.GetChild(i);
                if (child == null || child.gameObject == null)
                    continue;
                string n = child.gameObject.name ?? "";
                if (n.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (IsPickerHost(child) || IsWmDummyOrStripped(child))
                    continue;
                if (child.gameObject.activeInHierarchy)
                {
                    if (bestActive == null)
                        bestActive = child;
                }
                else if (bestInactive == null)
                {
                    bestInactive = child;
                }
            }

            return bestActive ?? bestInactive;
        }

        /// <summary>
        /// 1.0.90: strip any window controllers from the independent Canvas host / nested list
        /// so WM does not treat the picker as a live shop or PlayerCard. Dummy ActiveWindow
        /// exclusivity lives in <see cref="WindowManagerDummy"/> — not on this host.
        /// </summary>
        private static void StripForeignWindowControllers(GameObject root)
        {
            if (root == null)
                return;
            try
            {
                int stripped = 0;
                Component[] comps = root.GetComponentsInChildren<Component>(true);
                for (int i = 0; i < comps.Length; i++)
                {
                    Component c = comps[i];
                    if (c == null || c.Equals(null))
                        continue;
                    string tn = c.GetType().Name ?? "";
                    if (tn.IndexOf("WindowController", StringComparison.Ordinal) < 0
                        && tn.IndexOf("OmniUIWindow", StringComparison.Ordinal) < 0)
                        continue;
                    UnityEngine.Object.Destroy(c);
                    stripped++;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} StripForeignWindowControllers {ex.Message}");
            }
        }

        private static void MarkPickerHost(GameObject clone)
        {
            if (clone == null)
                return;
            clone.name = HostRootName;
            if (clone.GetComponent<TraitPickerHostMarker>() == null)
                clone.AddComponent<TraitPickerHostMarker>();
        }

        private static string EnsurePickerVisible(GameObject clone)
        {
            if (clone == null)
                return "null";
            int cgFixed = 0;
            int canvasBoost = 0;
            int pagesOn = 0;
            try
            {
                // TL-202: baseline force-visible on own-canvas host; remaining layout applied by
                // PickerShellConfig after open.
                clone.transform.localScale = Vector3.one;
                Transform[] all = clone.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || t.gameObject == null)
                        continue;
                    string n = t.name ?? "";
                    // TL-209: LeftPage deactivate safety net removed (do not delete — commented).
                    // if (n.IndexOf("LeftPage", StringComparison.OrdinalIgnoreCase) >= 0)
                    // {
                    //     t.gameObject.SetActive(false);
                    //     continue;
                    // }
                    if (n.IndexOf("WindowCanvas", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("ScrollView", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("ScrollRect", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("RightPage", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("LeftPage", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf(NestedListName, StringComparison.Ordinal) >= 0
                        || n.IndexOf("Viewport", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Content", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!t.gameObject.activeSelf)
                        {
                            t.gameObject.SetActive(true);
                            pagesOn++;
                        }
                        if (t.localScale.sqrMagnitude < 0.0001f)
                            t.localScale = Vector3.one;
                    }
                }

                CanvasGroup[] groups = clone.GetComponentsInChildren<CanvasGroup>(true);
                for (int i = 0; i < groups.Length; i++)
                {
                    CanvasGroup cg = groups[i];
                    if (cg == null)
                        continue;
                    // Nested list / trait rows must stay interactive.
                    if (PickerShellIsListSide(cg.transform))
                    {
                        if (cg.alpha < 0.99f || !cg.interactable || !cg.blocksRaycasts)
                        {
                            cg.alpha = 1f;
                            cg.interactable = true;
                            cg.blocksRaycasts = true;
                            cgFixed++;
                        }
                    }
                }

                Canvas[] canvases = clone.GetComponentsInChildren<Canvas>(true);
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c == null)
                        continue;
                    if (!c.gameObject.activeSelf)
                        c.gameObject.SetActive(true);
                    if (c.overrideSorting)
                        c.overrideSorting = false;
                    c.sortingOrder = 5000;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} EnsurePickerVisible FAIL {ex.Message}");
                return "ex=" + ex.Message;
            }

            return $"cgFixed={cgFixed} canvasBoost={canvasBoost} pagesOn={pagesOn}";
        }

        private static bool PickerShellIsListSide(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name ?? "";
                if (n.IndexOf(NestedListName, StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static void RefreshSoulShopChrome(TraitSlot slot, string reason)
        {
            if (slot == TraitSlot.None)
                return;
            try
            {
                SoulShopOmniUIEntry stashed = TryGetLiveSelectShopEntry(slot);
                if (stashed != null)
                {
                    Patches.SoulShopEntryChromeUtil.ApplyChrome(stashed, "picker." + reason);
                    return;
                }

                // TL-595: FinishClose fallback stays on the tracked open shop.
                SoulShopOmniUIEntry[] entries = EntriesOnTrackedOpenShop();
                if (entries == null)
                    return;
                for (int i = 0; i < entries.Length; i++)
                {
                    SoulShopOmniUIEntry e = entries[i];
                    if (e == null || e.Equals(null) || e.gameObject == null
                        || !e.gameObject.scene.IsValid())
                        continue;
                    if (TraitShopCatalog.SlotOf(e) != slot)
                        continue;
                    if (!e.gameObject.activeInHierarchy)
                        continue;
                    Patches.SoulShopEntryChromeUtil.ApplyChrome(e, "picker." + reason);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} RefreshSoulShopChrome {ex.Message}");
            }
        }

        public static void NoteSelectShopEntry(SoulShopOmniUIEntry entry)
        {
            _selectShopEntry = entry;
        }

        internal static SoulShopOmniUIEntry TryGetLiveSelectShopEntry(TraitSlot slot)
        {
            SoulShopOmniUIEntry e = _selectShopEntry;
            if (e == null || e.Equals(null) || e.gameObject == null)
                return null;
            if (!e.gameObject.scene.IsValid())
                return null;
            if (TraitShopCatalog.SlotOf(e) != slot)
                return null;
            if (!e.gameObject.activeInHierarchy)
                return null;
            return e;
        }

        /// <summary>TL-595: entries on the tracked open shop only. No scene-wide scan.</summary>
        private static SoulShopOmniUIEntry[] EntriesOnTrackedOpenShop()
        {
            try
            {
                SoulShopOmniUIWindowController shop = SoulShopConfirmSteal.OpenShop;
                if (shop == null || shop.Equals(null) || shop.gameObject == null)
                    return null;
                if (!shop.gameObject.scene.IsValid())
                    return null;
                if (SoulShopTraitPicker.IsPickerHost(shop.transform))
                    return null;

                SoulShopOmniUIEntry[] entries = null;
                try { entries = shop.ActiveEntryArray; }
                catch { entries = null; }
                if (entries != null && entries.Length > 0)
                    return entries;
                return shop.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            }
            catch
            {
                return null;
            }
        }

        private static void EnsureShopEntryCache()
        {
            try
            {
                SoulShopOmniUIEntry[] entries = _shopEntryCache;
                bool stale = entries == null || entries.Length == 0;
                if (!stale)
                {
                    for (int s = 0; s < entries.Length; s++)
                    {
                        if (entries[s] == null || entries[s].Equals(null)
                            || entries[s].gameObject == null
                            || !entries[s].gameObject.scene.IsValid())
                        {
                            stale = true;
                            break;
                        }
                    }
                }
                if (stale)
                    _shopEntryCache = SceneValidShopEntries(
                        Resources.FindObjectsOfTypeAll<SoulShopOmniUIEntry>());
            }
            catch
            {
                // close path uses the tracked open shop
            }
        }

        /// <summary>TL-595: drop prefab entries whose scene is invalid.</summary>
        private static SoulShopOmniUIEntry[] SceneValidShopEntries(SoulShopOmniUIEntry[] found)
        {
            if (found == null || found.Length == 0)
                return found;
            int n = 0;
            for (int i = 0; i < found.Length; i++)
            {
                SoulShopOmniUIEntry e = found[i];
                if (e == null || e.Equals(null) || e.gameObject == null)
                    continue;
                if (!e.gameObject.scene.IsValid())
                    continue;
                n++;
            }
            if (n == found.Length)
                return found;
            var kept = new SoulShopOmniUIEntry[n];
            int w = 0;
            for (int i = 0; i < found.Length; i++)
            {
                SoulShopOmniUIEntry e = found[i];
                if (e == null || e.Equals(null) || e.gameObject == null)
                    continue;
                if (!e.gameObject.scene.IsValid())
                    continue;
                kept[w++] = e;
            }
            return kept;
        }

        private static Transform FindChildByNameContains(Transform root, string part)
        {
            if (root == null || string.IsNullOrEmpty(part))
                return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t.gameObject == null)
                    continue;
                string n = t.name ?? "";
                if (n.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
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

        internal sealed class TraitPickerHostMarker : MonoBehaviour
        {
        }
    }
}
