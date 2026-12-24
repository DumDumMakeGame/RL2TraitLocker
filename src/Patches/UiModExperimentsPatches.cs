using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraitLocker.Patches
{
    /// <summary>
    /// TraitLocker 1.0.90.1: PlayerCard-style list rebuild for independent-Canvas picker host
    /// (TL_TraitPickerHost / TL-202/203). Stock Player Info Card is hard-blocked. PICK applies
    /// Soul Shop slot selection. TL-188 Finalize layout 1 SplitRow/frame. ScrollRect lookup
    /// understands TL_NestedTraitList (renamed RightPage). Permanent + barFront on open/finish.
    /// No TextAnchor / BaseOmniUI / Blacksmith lifecycle Harmony.
    /// </summary>
    internal static class UiModExperiments
    {
        public const string LogTag = "[UIMOD]";
        public const string PlayerCardLogTag = "[PLAYERCARD]";
        public const string DupPrefix = "TL_Dup_";
        public const string TraitClonePrefix = "TL_TraitClone_";
        public const string TraitOnlyMarkerName = "TL_TraitOnlyRebuild";
        public const string DivisionLineSpacerName = "TL_DivisionLine_Top"; // legacy name
        public const string GapSpacerPrefix = "TL_Gap_";
        public const string TopSpacerName = "TL_Gap_Top_Cat20";
        /// <summary>TL-416: bottom-of-list CategoryClean h20 (match top).</summary>
        public const string BottomSpacerName = "TL_Gap_Bottom_Cat20";
        public const string SplitRowPrefix = "TL_SplitRow_";
        public const string PickCellName = "TL_PickCell";
        private const float TopCategoryGapHeight = 20f;
        private const float Native53LineHeight = 3f;
        private const float PickCellMinWidth = 72f;
        private const float PickCellPrefWidth = 96f;
        /// <summary>1.0.68 hardcoded Empty5 Division Line tint (parchment taupe).</summary>
        private static readonly Color ProductDividerColor = new Color(0.57f, 0.48f, 0.37f, 0.85f);
        private static bool _soulTextColorsCached;
        // 1.0.80: Soul Buy/SELECT keeps dark TMP on the tan OmniUI_BuyButton plate (sprite swap
        // only). Cream (0.96,0.94,0.90) was a false "light unsel" fallback that reads as white.
        private static readonly Color SoulPickTextFallback = PickerShellConfig.HardcodedPickTextColor;
        private static Color _cachedSoulUnselTxt = SoulPickTextFallback;
        private static Color _cachedSoulSelTxt = SoulPickTextFallback;
        private static Color _cachedSoulUnselImg = Color.white;
        private static string _cachedSoulTextMechanism = "fallback";
        /// <summary>PlayerCard container instance that already has a built trait list.</summary>
        private static int _listBuiltContainerId = -1;
        /// <summary>1.0.150 O2: bumps whenever the picker trait list is rebuilt.</summary>
        public static int ListBuildGeneration { get; private set; }
        private static bool _applyLiveDoneForBuiltList;
        /// <summary>1.0.82: one prepared Soul Buy/SELECT clone (DDOL, inactive) for Instantiate-per-row.</summary>
        private static GameObject _pickTplCacheRoot;
        private static GameObject _pickTplCacheBtn;
        private static float _pickTplCellW = PickCellPrefWidth;
        private static float _pickTplCellH = 59f;
        private static string _pickTplCachePath = "";
        private static bool _soulBarThumbCached;
        private static SoulBarThumbChrome _soulBarThumbChrome;

        private struct SoulBarThumbChrome
        {
            public bool Valid;
            public string SourcePath;
            public Sprite HandleSprite;
            public Image.Type HandleType;
            public Color HandleColor;
            public Material HandleMaterial;
            public bool FillCenter;
            public bool HasOutline;
            public Color OutlineEffectColor;
            public Vector2 OutlineEffectDistance;
            public bool OutlineUseGraphicAlpha;
            public bool HasShadow;
            public Color ShadowEffectColor;
            public Vector2 ShadowEffectDistance;
            public bool ShadowUseGraphicAlpha;
            public Sprite ChildOutlineSprite;
            public Color ChildOutlineColor;
            public string ChildOutlineName;
        }

        private struct OrigRtGeo
        {
            public bool Valid;
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 Pivot;
            public Vector2 AnchoredPos;
            public Vector2 SizeDelta;
            public Vector2 OffsetMin;
            public Vector2 OffsetMax;
        }

        private static readonly Dictionary<int, OrigRtGeo> OrigIconGeoById = new Dictionary<int, OrigRtGeo>();
        private static readonly Dictionary<int, OrigRtGeo> OrigTitleGeoById = new Dictionary<int, OrigRtGeo>();
        private static readonly Dictionary<int, OrigRtGeo> OrigDescGeoById = new Dictionary<int, OrigRtGeo>();

        private struct OrigTmpGeo
        {
            public float OrigLeftAnchoredX;
            public float OrigOffsetMinX;
            public float OrigSizeDeltaY;
            public float OrigAnchoredPosY;
            public bool HasOffsetMinX;
        }

        private struct OrigScrollbarGeo
        {
            public float OrigBarWidth;
            public float OrigBarAnchoredX;
            public float OrigHandleOffsetMinX;
            public float OrigHandleOffsetMaxX;
            public float OrigHandleSizeDeltaX;
            public float OrigSlidingOffsetMinX;
            public float OrigSlidingOffsetMaxX;
            public float OrigSlidingSizeDeltaX;
        }

        private static readonly Dictionary<int, OrigTmpGeo> OrigTmpGeoById = new Dictionary<int, OrigTmpGeo>();
        private static readonly Dictionary<int, OrigScrollbarGeo> OrigScrollbarGeoById = new Dictionary<int, OrigScrollbarGeo>();

        /// <summary>Last rebuilt PlayerCard ScrollRectContainer for live config apply.</summary>
        private static Transform _liveGapContainer;
        /// <summary>1.0.89: active Soul Shop slot while rebuilding/wiring the picker clone.</summary>
        private static TraitSlot _pickerRebuildSlot = TraitSlot.None;
        private static bool _pickerRebuildActive;
        /// <summary>1.0.89.4: skip heavy product-path probes during picker rebuild.</summary>
        private static bool _quietProductRebuild;

        // 1.0.89.4 chunked picker rebuild (Town preload).
        private static bool _chunkActive;
        private static Transform _chunkPickerRoot;
        private static Transform _chunkContainer;
        private static TraitSlot _chunkSlot = TraitSlot.None;
        private static GameObject _chunkPaintTpl;
        private static GameObject _chunkDivTpl;
        private static GameObject _chunkCatTpl;
        private static List<TraitPickerOption> _chunkPicks;
        private static int _chunkIndex;
        // 1.0.90 TL-188: Finalize layout spread across frames (1 SplitRow per tick default).
        private static bool _chunkFinalizeBegun;
        private static int _chunkFinalizeIndex;
        private static readonly List<Transform> _chunkFinalizeRows = new List<Transform>(128);
        /// <summary>Native Division Line template color cached once.</summary>
        private static bool _nativeLineColorCached;
        private static Color _nativeLineTemplateColor = Color.white;
        private static Sprite _nativeLineTemplateSprite;
        /// <summary>Native Division Line sizeDelta.x fallback when parent width unknown.</summary>
        private const float NativeDivisionLineWidth = 795f;

        private static bool _catalogWarmed;
        private static bool _suppressPlayerCardPostfix;
        // 1.0.89.9 TL-199: removed unused _lastPlayerCardDupContainerId / RootId /
        // InjectFrame / _playerCardInjectLogsLeft (CS0169/CS0414 from build_a721).
        /// <summary>InstanceID → novel TraitType for clones (UpdateCard re-apply).</summary>
        private static readonly Dictionary<int, TraitType> CloneTraitById = new Dictionary<int, TraitType>(16);
        /// <summary>InstanceID → picker Kind (None/Random/Trait) for sentinel rows.</summary>
        private static readonly Dictionary<int, TraitPickerKind> CloneKindById =
            new Dictionary<int, TraitPickerKind>(16);
        /// <summary>InstanceID → frozen title/desc for orig clones (UpdateCard wipe guard).</summary>
        private static readonly Dictionary<int, string> CloneTitleById = new Dictionary<int, string>(16);
        private static readonly Dictionary<int, string> CloneDescById = new Dictionary<int, string>(16);
        /// <summary>InstanceID → sentinel icon sprite name (None/Random).</summary>
        private static readonly Dictionary<int, string> CloneIconNameById =
            new Dictionary<int, string>(16);
        /// <summary>1.0.169: picker clone GameObject instance ids. UpdateCard prefix skips these.</summary>
        private static readonly HashSet<int> PickerCloneIds = new HashSet<int>();
        /// <summary>1.0.165 TL-610: concrete TraitType → wired PICK hover for close restore.</summary>
        private static readonly Dictionary<TraitType, PlayerCardPickButtonHover> PickerPickByTrait =
            new Dictionary<TraitType, PlayerCardPickButtonHover>(64);
        private static PlayerCardPickButtonHover _pickerPickNone;
        private static PlayerCardPickButtonHover _pickerPickRandom;

        public static int Install(Harmony harmony)
        {
            if (harmony == null)
                return 0;

            int n = 0;
            // 1.0.66: PlayerCard-only — do not install Hut or Lineage UiMod hooks.
            // 1.0.169: skip native UpdateCard on picker clones. Stock player-card UpdateCard stays.
            n += PatchPrefix(
                harmony,
                "PlayerCardRightPageEntry",
                "UpdateCard",
                nameof(PlayerCardUpdateCardPrefix));
            n += PatchPostfix(
                harmony,
                "PlayerCardRightPageEntry",
                "UpdateCard",
                nameof(PlayerCardUpdateCardPostfix));

            return n;
        }

        /// <summary>
        /// 1.0.89 / 1.0.89.3: Rebuild trait list into OmniUI-shell picker host.
        /// Does not touch the stock Player Info Card.
        /// 1.0.89.3: capture ScrollRectContainer before strip — post-strip Trait Entry is destroyed.
        /// </summary>
        public static bool TryRebuildPickerList(
            Transform pickerRoot,
            TraitSlot slot,
            out string detail)
        {
            detail = "";
            if (pickerRoot == null)
            {
                detail = "pickerRoot=null";
                return false;
            }

            try
            {
                EnsureCachedPickButtonTemplate("SoulShopTraitPicker.open", forceRefresh: false);
                Transform entry = FindFirstTraitEntryUnder(pickerRoot);
                if (entry == null)
                {
                    detail = "noTraitEntry under picker host";
                    return false;
                }

                // 1.0.89.3: resolve container BEFORE RebuildTraitEntriesOnly strips the entry.
                Transform container = FindScrollRectContainer(entry)
                    ?? FindScrollRectContainerUnder(pickerRoot);
                if (container == null)
                {
                    detail = "noScrollRectContainer before rebuild";
                    return false;
                }

                _pickerRebuildSlot = slot;
                _pickerRebuildActive = true;
                _quietProductRebuild = true;
                RebuildTraitEntriesOnly(entry);

                // Entry may be destroyed by strip — never walk from it after rebuild.
                if (container.Equals(null))
                    container = FindScrollRectContainerUnder(pickerRoot);
                if (container == null || container.Equals(null))
                {
                    detail = "noScrollRectContainer after rebuild";
                    _pickerRebuildActive = false;
                    _pickerRebuildSlot = TraitSlot.None;
                    return false;
                }

                ApplyPickerSlotFrames(container, slot);
                WirePickerPickActions(container, slot);
                _wiredContainerId = container.GetInstanceID();
                _lastFramedSlot = slot;
                int disabled = DisablePickForCurrentSelection(container, slot);

                detail =
                    $"slot={(int)slot} container={BuildPath(container)} " +
                    $"children={container.childCount} pickDisabled={disabled}";
                return true;
            }
            catch (Exception ex)
            {
                detail = "ex=" + ex.Message;
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} TryRebuildPickerList FAIL {ex.Message}");
                return false;
            }
            finally
            {
                _pickerRebuildActive = false;
                _quietProductRebuild = false;
                _pickerRebuildSlot = TraitSlot.None;
            }
        }

        /// <summary>
        /// 1.0.89.4: begin chunked picker rebuild (strip + templates + top spacer).
        /// Call <see cref="TickChunkedPickerRebuild"/> then <see cref="TickChunkedPickerFinalize"/>.
        /// </summary>
        public static bool BeginChunkedPickerRebuild(
            Transform pickerRoot,
            TraitSlot slot,
            out string detail)
        {
            detail = "";
            AbortChunkedPickerRebuild();
            if (pickerRoot == null)
            {
                detail = "pickerRoot=null";
                return false;
            }

            try
            {
                EnsureCachedPickButtonTemplate("SoulShopTraitPicker.chunk", forceRefresh: false);
                Transform entry = FindFirstTraitEntryUnder(pickerRoot);
                if (entry == null)
                {
                    detail = "noTraitEntry under picker host";
                    return false;
                }

                Transform container = FindScrollRectContainer(entry)
                    ?? FindScrollRectContainerUnder(pickerRoot);
                if (container == null)
                {
                    detail = "noScrollRectContainer before chunk";
                    return false;
                }

                if (!_catalogWarmed)
                {
                    TraitPickerCatalog.EnsureReady("UiMod.chunk");
                    _catalogWarmed = true;
                }

                var sources = new List<Transform>(8);
                Transform divisionSrc = null;
                Transform categorySrc = null;
                for (int i = 0; i < container.childCount; i++)
                {
                    Transform ch = container.GetChild(i);
                    if (ch == null || ch.gameObject == null)
                        continue;
                    string cn = ch.name ?? "";
                    if (divisionSrc == null
                        && cn.IndexOf("Division Line", StringComparison.OrdinalIgnoreCase) >= 0)
                        divisionSrc = ch;
                    if (categorySrc == null
                        && cn.IndexOf("Category", StringComparison.OrdinalIgnoreCase) >= 0
                        && cn.IndexOf("Trait", StringComparison.OrdinalIgnoreCase) >= 0)
                        categorySrc = ch;

                    Transform entrySrc = null;
                    if (IsTraitEntryGo(ch.gameObject)
                        || cn.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                        entrySrc = ch;
                    else if (cn.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                    {
                        for (int c = 0; c < ch.childCount; c++)
                        {
                            Transform kid = ch.GetChild(c);
                            if (kid == null) continue;
                            string kn = kid.name ?? "";
                            if (IsTraitEntryGo(kid.gameObject)
                                || kn.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                            {
                                entrySrc = kid;
                                break;
                            }
                        }
                    }
                    if (entrySrc == null)
                        continue;
                    sources.Add(entrySrc);
                }

                if (sources.Count == 0)
                {
                    detail = "noTraitEntry sources for chunk";
                    return false;
                }

                Transform templateSrc = sources[0];
                for (int i = 0; i < sources.Count; i++)
                {
                    if (!IsSpecialOrBlankTraitEntry(sources[i]))
                    {
                        templateSrc = sources[i];
                        break;
                    }
                }

                _suppressPlayerCardPostfix = true;
                GameObject paintTemplate;
                GameObject divisionTpl = null;
                GameObject categoryTpl = null;
                try
                {
                    paintTemplate = UnityEngine.Object.Instantiate(templateSrc.gameObject);
                    paintTemplate.name = "TL_TraitTpl_Chunk";
                    paintTemplate.SetActive(false);
                    if (paintTemplate.transform.parent != null)
                        paintTemplate.transform.SetParent(null, false);
                    ActivatePaintTemplateFields(paintTemplate);

                    if (divisionSrc != null)
                    {
                        divisionTpl = UnityEngine.Object.Instantiate(divisionSrc.gameObject);
                        divisionTpl.name = "TL_DivisionTpl_Chunk";
                        divisionTpl.SetActive(false);
                        if (divisionTpl.transform.parent != null)
                            divisionTpl.transform.SetParent(null, false);
                    }

                    if (categorySrc != null)
                    {
                        categoryTpl = UnityEngine.Object.Instantiate(categorySrc.gameObject);
                        categoryTpl.name = "TL_CategoryTpl_Chunk";
                        categoryTpl.SetActive(false);
                        if (categoryTpl.transform.parent != null)
                            categoryTpl.transform.SetParent(null, false);
                    }
                }
                finally
                {
                    _suppressPlayerCardPostfix = false;
                }

                for (int i = container.childCount - 1; i >= 0; i--)
                {
                    Transform ch = container.GetChild(i);
                    if (ch != null)
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }

                EnsureRightPageViewportClip(container);
                BuildCategoryCleanGap(container, TopSpacerName, categoryTpl, TopCategoryGapHeight);

                List<TraitPickerOption> picks = PickAllSelectableTraitsForRebuild();
                if (picks == null || picks.Count == 0)
                {
                    UnityEngine.Object.Destroy(paintTemplate);
                    if (divisionTpl != null) UnityEngine.Object.Destroy(divisionTpl);
                    if (categoryTpl != null) UnityEngine.Object.Destroy(categoryTpl);
                    detail = "noPicks";
                    return false;
                }

                CloneTraitById.Clear();
                CloneKindById.Clear();
                CloneIconNameById.Clear();
                CloneTitleById.Clear();
                CloneDescById.Clear();
                PickerCloneIds.Clear();
                ClearPickerPickRowMap();
                OrigTmpGeoById.Clear();

                _chunkActive = true;
                _chunkPickerRoot = pickerRoot;
                _chunkContainer = container;
                _chunkSlot = slot;
                _chunkPaintTpl = paintTemplate;
                _chunkDivTpl = divisionTpl;
                _chunkCatTpl = categoryTpl;
                _chunkPicks = picks;
                _chunkIndex = 0;
                _pickerRebuildSlot = slot;
                _pickerRebuildActive = true;
                _quietProductRebuild = true;
                _liveGapContainer = container;

                detail = $"chunkBegin picks={picks.Count} container={BuildPath(container)}";
                return true;
            }
            catch (Exception ex)
            {
                AbortChunkedPickerRebuild();
                detail = "ex=" + ex.Message;
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} BeginChunkedPickerRebuild FAIL {ex.Message}");
                return false;
            }
        }

        /// <summary>Clone and paint up to rowsThisFrame picker rows. Returns true while more remain.</summary>
        public static bool TickChunkedPickerRebuild(int rowsThisFrame)
        {
            if (!_chunkActive || _chunkContainer == null || _chunkContainer.Equals(null)
                || _chunkPaintTpl == null || _chunkPicks == null)
            {
                return false;
            }

            if (rowsThisFrame < 1)
                rowsThisFrame = 1;

            int made = 0;
            try
            {
                while (made < rowsThisFrame && _chunkIndex < _chunkPicks.Count)
                {
                    int i = _chunkIndex;
                    BuildPickerRow(
                        i, _chunkPicks[i], _chunkContainer, _chunkPaintTpl, _chunkDivTpl,
                        i < _chunkPicks.Count - 1);
                    _chunkIndex++;
                    made++;
                }

                return _chunkIndex < _chunkPicks.Count;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} TickChunkedPickerRebuild FAIL {ex.Message}");
                return false;
            }
        }

        private static void BuildPickerRow(
            int i,
            TraitPickerOption opt,
            Transform container,
            GameObject paintTemplate,
            GameObject divisionTpl,
            bool addGap)
        {
            TraitType trait = opt.Kind == TraitPickerKind.Trait ? opt.Trait : TraitType.None;
            GameObject clone = UnityEngine.Object.Instantiate(paintTemplate, container, false);
            string cloneSuffix = opt.Kind == TraitPickerKind.Trait
                ? ((int)trait).ToString()
                : opt.Kind.ToString();
            clone.name = TraitClonePrefix + i + "_" + cloneSuffix;
            PickerCloneIds.Add(clone.GetInstanceID());
            clone.SetActive(true);
            EnsureLayoutParticipates(clone);
            PaintTraitEntryRow(clone, opt);
            TryApplyHorizontalPickSplit(clone, container, i);
            if (addGap)
                TryCreateInterEntryGaps(i, container, divisionTpl);
        }


        /// <summary>
        /// Spread finalize layout across frames. Returns true while more layout rows remain.
        /// When false, <paramref name="finished"/> is true only after a successful finish.
        /// </summary>
        public static bool TickChunkedPickerFinalize(int rowsThisFrame, out bool finished)
        {
            finished = false;
            if (!_chunkActive || _chunkContainer == null || _chunkContainer.Equals(null))
            {
                AbortChunkedPickerRebuild();
                return false;
            }

            if (rowsThisFrame < 1)
                rowsThisFrame = 1;

            try
            {
                Transform container = _chunkContainer;

                if (!_chunkFinalizeBegun)
                {
                    var marker = new GameObject(
                        TraitOnlyMarkerName, typeof(RectTransform), typeof(LayoutElement));
                    marker.transform.SetParent(container, false);
                    marker.transform.SetAsLastSibling();
                    var markerLe = marker.GetComponent<LayoutElement>();
                    markerLe.ignoreLayout = true;
                    markerLe.minHeight = 0f;
                    markerLe.preferredHeight = 0f;

                    var containerRt = container as RectTransform ?? container.GetComponent<RectTransform>();
                    if (containerRt != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
                    ScrollRect sr = FindRightPageScrollRect(container);
                    if (sr != null)
                    {
                        if (sr.content != null)
                            LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                        sr.enabled = true;
                        sr.vertical = true;
                        // TL-395: bar-only top (FB-004); skip if no linked bar.
                        TraitLocker.PickerInputNav.WriteScrollTopBarOnly(sr, "chunkFinalize");
                    }

                    ClampInterEntrySpacerHeights(container);
                    Canvas.ForceUpdateCanvases();

                    _chunkFinalizeRows.Clear();
                    for (int i = 0; i < container.childCount; i++)
                    {
                        Transform ch = container.GetChild(i);
                        if (ch == null)
                            continue;
                        string n = ch.name ?? "";
                        if (n.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                            _chunkFinalizeRows.Add(ch);
                    }

                    _chunkFinalizeIndex = 0;
                    _chunkFinalizeBegun = true;
                }

                int made = 0;
                while (made < rowsThisFrame && _chunkFinalizeIndex < _chunkFinalizeRows.Count)
                {
                    Transform wrap = _chunkFinalizeRows[_chunkFinalizeIndex];
                    if (wrap != null && !wrap.Equals(null))
                        ApplyOneSplitRowFinalize(container, wrap, _chunkFinalizeIndex);
                    _chunkFinalizeIndex++;
                    made++;
                }

                if (_chunkFinalizeIndex < _chunkFinalizeRows.Count)
                    return true;

                // End pass — once after all rows laid out.
                ClampInterEntrySpacerHeights(container);
                // 1.0.90.1 TL-203: Permanent + barFront (also re-runs viewportClip).
                EnsureRightPageScrollPermanent(container);
                if (!_soulBarThumbCached)
                    CacheSoulScrollbarThumbChrome("PlayerCard.chunk");
                ScrollRect barSr = FindRightPageScrollRect(container);
                if (barSr != null)
                    ApplySoulScrollbarThumbOutline(barSr, "PlayerCard.chunk");

                try
                {
                    _listBuiltContainerId = container.GetInstanceID();
                    _applyLiveDoneForBuiltList = true;
                    ListBuildGeneration++;
                }
                catch { /* ignore */ }

                TraitSlot slot = _chunkSlot;
                ApplyPickerSlotFrames(container, slot);
                WirePickerPickActions(container, slot);
                _wiredContainerId = container.GetInstanceID();
                _lastFramedSlot = slot;
                DisablePickForCurrentSelection(container, slot);

                if (_chunkPaintTpl != null) UnityEngine.Object.Destroy(_chunkPaintTpl);
                if (_chunkDivTpl != null) UnityEngine.Object.Destroy(_chunkDivTpl);
                if (_chunkCatTpl != null) UnityEngine.Object.Destroy(_chunkCatTpl);
                ClearChunkStateKeepFlags();
                _pickerRebuildActive = false;
                _quietProductRebuild = false;
                _pickerRebuildSlot = TraitSlot.None;
                finished = true;
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{PlayerCardLogTag} TickChunkedPickerFinalize FAIL {ex.Message}");
                AbortChunkedPickerRebuild();
                return false;
            }
        }

        /// <summary>1.0.90: layout one SplitRow (wrapFix2 + dock + vCenter + reclamp).</summary>
        private static void ApplyOneSplitRowFinalize(Transform container, Transform wrap, int ord)
        {
            if (container == null || wrap == null)
                return;
            int row = ParseSplitRowIndex(wrap.name ?? "");
            FixSplitRowWidths(container, "wrapFix2", onlyRow: row >= 0 ? row : -1, onlyWrap: wrap);
            EnforcePickCellOnRight(container, onlyWrap: wrap);
            ApplyVerticalCenterConfig(container, "PlayerCard.chunk.row", onlyWrap: wrap);
            ReclampSplitRowTextWidths(container, "PlayerCard.chunk.row", onlyWrap: wrap);
        }

        public static void AbortChunkedPickerRebuild()
        {
            try
            {
                if (_chunkPaintTpl != null) UnityEngine.Object.Destroy(_chunkPaintTpl);
                if (_chunkDivTpl != null) UnityEngine.Object.Destroy(_chunkDivTpl);
                if (_chunkCatTpl != null) UnityEngine.Object.Destroy(_chunkCatTpl);
            }
            catch { /* ignore */ }
            ClearChunkStateKeepFlags();
            _pickerRebuildActive = false;
            _quietProductRebuild = false;
            _pickerRebuildSlot = TraitSlot.None;
        }

        public static bool IsChunkedPickerRebuildActive => _chunkActive;

        private static int _wiredContainerId;
        private static TraitSlot _lastFramedSlot = TraitSlot.None;

        public static void RebindPickerSlot(Transform pickerRoot, TraitSlot slot)
        {
            if (pickerRoot == null)
                return;
            Transform container = FindScrollRectContainerUnder(pickerRoot);
            if (container == null)
                return;
            int containerId = container.GetInstanceID();
            if (_lastFramedSlot != slot)
            {
                ApplyPickerSlotFrames(container, slot);
                _lastFramedSlot = slot;
            }
            if (_wiredContainerId != containerId)
            {
                WirePickerPickActions(container, slot);
                _wiredContainerId = containerId;
            }
            // O3: cached open skips the duplicate enabled-row chrome paint.
            DisablePickForCurrentSelection(container, slot, skipEnabledChromePaint: true);
        }

        private static void ClearChunkStateKeepFlags()
        {
            _chunkActive = false;
            _chunkPickerRoot = null;
            _chunkContainer = null;
            _chunkSlot = TraitSlot.None;
            _chunkPaintTpl = null;
            _chunkDivTpl = null;
            _chunkCatTpl = null;
            _chunkPicks = null;
            _chunkIndex = 0;
            _chunkFinalizeBegun = false;
            _chunkFinalizeIndex = 0;
            _chunkFinalizeRows.Clear();
        }

        /// <summary>
        /// Find ScrollRectContainer under a picker host (descendant search).
        /// Used when OmniUI shell has no PlayerCardWindow ancestor.
        /// </summary>
        private static Transform FindScrollRectContainerUnder(Transform root)
        {
            if (root == null)
                return null;
            if (root.name != null
                && root.name.IndexOf("ScrollRectContainer", StringComparison.OrdinalIgnoreCase) >= 0)
                return root;
            return FindChildByName(root, "ScrollRectContainer");
        }

        private static Transform FindFirstTraitEntryUnder(Transform root)
        {
            if (root == null)
                return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            Transform cloneFallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t.gameObject == null)
                    continue;
                if (IsTraitEntryGo(t.gameObject))
                    return t;
                if (cloneFallback == null
                    && t.name != null
                    && t.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                    cloneFallback = t;
            }
            return cloneFallback;
        }

        private static int PatchPostfix(
            Harmony harmony,
            string typeName,
            string methodName,
            string postfixName)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                if (t == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} type MISSING {typeName}");
                    return 0;
                }

                MethodInfo mi = AccessTools.Method(t, methodName);
                if (mi == null)
                {
                    // Declared-only fallback for inherited UpdateState etc.
                    try { mi = AccessTools.DeclaredMethod(t, methodName); }
                    catch { mi = null; }
                }

                if (mi == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} method MISSING {typeName}.{methodName}");
                    return 0;
                }

                MethodInfo postfix = AccessTools.Method(typeof(UiModExperiments), postfixName);
                harmony.Patch(mi, postfix: new HarmonyMethod(postfix));
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} patch failed {typeName}.{methodName}: {ex.Message}");
                return 0;
            }
        }

        private static int PatchPrefix(
            Harmony harmony,
            string typeName,
            string methodName,
            string prefixName)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                if (t == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} type MISSING {typeName}");
                    return 0;
                }

                MethodInfo mi = AccessTools.Method(t, methodName);
                if (mi == null)
                {
                    try { mi = AccessTools.DeclaredMethod(t, methodName); }
                    catch { mi = null; }
                }

                if (mi == null)
                {
                    Plugin.Log?.LogWarning($"{LogTag} method MISSING {typeName}.{methodName}");
                    return 0;
                }

                MethodInfo prefix = AccessTools.Method(typeof(UiModExperiments), prefixName);
                harmony.Patch(mi, prefix: new HarmonyMethod(prefix));
                return 1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{LogTag} patch failed {typeName}.{methodName}: {ex.Message}");
                return 0;
            }
        }



        /// <summary>
        /// 1.0.169: skip native UpdateCard on picker clones. Stock player-card UpdateCard stays.
        /// </summary>
        public static bool PlayerCardUpdateCardPrefix(object __instance)
        {
            var entry = __instance as Component;
            if (entry == null || entry.gameObject == null)
                return true;
            if (PickerCloneIds.Contains(entry.gameObject.GetInstanceID()))
                return false;
            return true;
        }

        public static void PlayerCardUpdateCardPostfix(object __instance)
        {
            if (_suppressPlayerCardPostfix)
                return;

            var entry = __instance as Component;
            if (entry == null || entry.gameObject == null)
                return;

            // Harmony still runs postfixes when the prefix skips the original.
            // Picker clones must not repaint from UpdateCard.
            if (PickerCloneIds.Contains(entry.gameObject.GetInstanceID()))
                return;

            // 1.0.89.1: stock Profile/PlayerCard is NEVER injected — hard block regardless of cfg.
            // Remember source for SELECT clone only. List rebuild runs solely on TL_TraitPickerHost.
            if (!SoulShopTraitPicker.IsPickerHost(entry.transform))
            {
                return;
            }

            string entryName = entry.gameObject.name ?? "";

            // 1.0.47: our clones — re-apply sidecart paint after native UpdateCard (which
            // otherwise wipes novels back to the template trait, e.g. Contrarian).
            if (entryName.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
            {
                ReapplyCloneVisualAfterUpdateCard(entry);
                Transform cloneContainer = FindScrollRectContainer(entry.transform);
                if (cloneContainer != null)
                {
                    _liveGapContainer = cloneContainer;
                    PlayerCardUiConfig.EnsureLifecycleRunner(cloneContainer);
                }
                return;
            }

            if (entryName.StartsWith(DupPrefix, StringComparison.Ordinal)
                || entryName == TraitOnlyMarkerName
                || entryName.StartsWith("TL_TraitTpl_", StringComparison.Ordinal))
                return;

            // Picker host native entries: open path owns rebuild — do not strip from UpdateCard.
            return;
        }


        /// <summary>
        /// 1.0.55: strip ALL ScrollRectContainer children, viewport raycast+clip, top CategoryClean h20,
        /// ALL selectable Trait Entry clones (1.0.88: None+Random then Rarity∈{1,2,3}, Antique out)
        /// with A′/D′ visible-line gaps; #0/#1 PICK right siblings.
        /// No TextAnchor.
        /// </summary>
        private static void RebuildTraitEntriesOnly(Transform from)
        {
            if (from == null)
                return;

            try
            {
                // New strip/rebuild — layout gate must not skip until this rebuild finishes.
                _applyLiveDoneForBuiltList = false;
                _listBuiltContainerId = -1;

                if (!_catalogWarmed)
                {
                    TraitPickerCatalog.EnsureReady("UiMod.warm");
                    _catalogWarmed = true;
                }

                // 1.0.82: fallback warm if LifecycleRunner/SceneLoaded never found Buy yet.
                EnsureCachedPickButtonTemplate("PlayerCard.rebuild", forceRefresh: false);

                Transform container = FindScrollRectContainer(from);
                if (container == null)
                {
                    return;
                }
                _liveGapContainer = container;
                PlayerCardUiConfig.EnsureLifecycleRunner(container);

                // Collect Trait Entry + Division Line + Category templates BEFORE strip.
                var sources = new List<Transform>(8);
                Transform divisionSrc = null;
                Transform categorySrc = null;
                for (int i = 0; i < container.childCount; i++)
                {
                    Transform ch = container.GetChild(i);
                    if (ch == null || ch.gameObject == null)
                        continue;
                    string cn = ch.name ?? "";
                    if (divisionSrc == null
                        && cn.IndexOf("Division Line", StringComparison.OrdinalIgnoreCase) >= 0)
                        divisionSrc = ch;
                    if (categorySrc == null
                        && cn.IndexOf("Category", StringComparison.OrdinalIgnoreCase) >= 0
                        && cn.IndexOf("Trait", StringComparison.OrdinalIgnoreCase) >= 0)
                        categorySrc = ch;

                    // Native Trait Entry, prior TL_TraitClone_*, or entry nested under TL_SplitRow_*.
                    Transform entrySrc = null;
                    if (IsTraitEntryGo(ch.gameObject)
                        || (_pickerRebuildActive
                            && cn.StartsWith(TraitClonePrefix, StringComparison.Ordinal)))
                    {
                        entrySrc = ch;
                    }
                    else if (cn.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                    {
                        for (int c = 0; c < ch.childCount; c++)
                        {
                            Transform kid = ch.GetChild(c);
                            if (kid == null || kid.gameObject == null)
                                continue;
                            string kn = kid.name ?? "";
                            if (IsTraitEntryGo(kid.gameObject)
                                || kn.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                            {
                                entrySrc = kid;
                                break;
                            }
                        }
                    }

                    if (entrySrc == null)
                        continue;
                    sources.Add(entrySrc);
                }

                if (sources.Count == 0)
                {
                    Plugin.Log?.LogWarning(
                        $"{PlayerCardLogTag} traitOnly FAIL no Trait Entry under " +
                        $"container={BuildPath(container)} children={container.childCount}");
                    return;
                }

                Transform templateSrc = null;
                for (int i = 0; i < sources.Count; i++)
                {
                    if (!IsSpecialOrBlankTraitEntry(sources[i]))
                    {
                        templateSrc = sources[i];
                        break;
                    }
                }
                if (templateSrc == null)
                    templateSrc = sources[0];

                _suppressPlayerCardPostfix = true;
                GameObject paintTemplate;
                GameObject divisionTpl = null;
                GameObject categoryTpl = null;
                try
                {
                    paintTemplate = UnityEngine.Object.Instantiate(templateSrc.gameObject);
                    paintTemplate.name = "TL_TraitTpl";
                    paintTemplate.SetActive(false);
                    if (paintTemplate.transform.parent != null)
                        paintTemplate.transform.SetParent(null, false);
                    ActivatePaintTemplateFields(paintTemplate);

                    if (divisionSrc != null)
                    {
                        divisionTpl = UnityEngine.Object.Instantiate(divisionSrc.gameObject);
                        divisionTpl.name = "TL_DivisionTpl";
                        divisionTpl.SetActive(false);
                        if (divisionTpl.transform.parent != null)
                            divisionTpl.transform.SetParent(null, false);
                    }
                    else
                    {
                        Plugin.Log?.LogWarning($"{PlayerCardLogTag} nativeDiv SKIP divisionSrc=null");
                    }

                    if (categorySrc != null)
                    {
                        categoryTpl = UnityEngine.Object.Instantiate(categorySrc.gameObject);
                        categoryTpl.name = "TL_CategoryTpl";
                        categoryTpl.SetActive(false);
                        if (categoryTpl.transform.parent != null)
                            categoryTpl.transform.SetParent(null, false);
                    }
                }
                finally
                {
                    _suppressPlayerCardPostfix = false;
                }

                CloneTraitById.Clear();
                CloneKindById.Clear();
                CloneIconNameById.Clear();
                CloneTitleById.Clear();
                CloneDescById.Clear();
                PickerCloneIds.Clear();
                ClearPickerPickRowMap();
                OrigTmpGeoById.Clear();

                // 1) Strip ALL children first.
                for (int i = container.childCount - 1; i >= 0; i--)
                {
                    Transform ch = container.GetChild(i);
                    if (ch == null)
                        continue;
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }


                if (container.childCount != 0)
                {
                    Plugin.Log?.LogWarning(
                        $"{PlayerCardLogTag} traitOnly strip NOT empty childrenNow={container.childCount}");
                }

                EnsureRightPageViewportClip(container);

                // 2) Top CategoryClean h20, then None+Random+selectable clones; #0 PICK right.
                List<TraitPickerOption> picks = PickAllSelectableTraitsForRebuild();
                // Top-of-list spacer (approved CategoryClean height 20) before first trait.
                {
                    GameObject topGap = BuildCategoryCleanGap(
                        container, TopSpacerName, categoryTpl, TopCategoryGapHeight);
                    if (topGap == null)
                    {
                        topGap = BuildEmptyLeSpacer(
                            container, TopSpacerName + "_fb", TopCategoryGapHeight);
                    }
                }

                for (int i = 0; i < picks.Count; i++)
                {
                    BuildPickerRow(
                        i, picks[i], container, paintTemplate, divisionTpl,
                        i < picks.Count - 1);
                }

                // TL-416: bottom CategoryClean spacer h=20 after last entry (match top).
                {
                    GameObject botGap = BuildCategoryCleanGap(
                        container, BottomSpacerName, categoryTpl, TopCategoryGapHeight);
                    if (botGap == null)
                    {
                        botGap = BuildEmptyLeSpacer(
                            container, BottomSpacerName + "_fb", TopCategoryGapHeight);
                    }
                }

                if (paintTemplate != null)
                    UnityEngine.Object.Destroy(paintTemplate);
                if (divisionTpl != null)
                    UnityEngine.Object.Destroy(divisionTpl);
                if (categoryTpl != null)
                    UnityEngine.Object.Destroy(categoryTpl);

                var marker = new GameObject(TraitOnlyMarkerName, typeof(RectTransform), typeof(LayoutElement));
                marker.transform.SetParent(container, false);
                marker.transform.SetAsLastSibling();
                var markerLe = marker.GetComponent<LayoutElement>();
                markerLe.ignoreLayout = true;
                markerLe.minHeight = 0f;
                markerLe.preferredHeight = 0f;

                try
                {
                    var containerRt = container as RectTransform ?? container.GetComponent<RectTransform>();
                    if (containerRt != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);

                    ScrollRect sr = FindRightPageScrollRect(container);
                    if (sr != null)
                    {
                        if (sr.content != null)
                            LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                        sr.enabled = true;
                        sr.vertical = true;
                        // TL-395: bar-only top (FB-003); skip if no linked bar.
                        TraitLocker.PickerInputNav.WriteScrollTopBarOnly(sr, "rebuildScrollTop");
                    }

                    // 1.0.60: wrapFix2 (sizes) → right-dock (positions).
                    // 1.0.64: clamp pads only — never rewrite Native53Exact line graphics.
                    ClampInterEntrySpacerHeights(container);
                    Canvas.ForceUpdateCanvases();
                    FixSplitRowWidths(container, "wrapFix");
                    Canvas.ForceUpdateCanvases();
                    FixSplitRowWidths(container, "wrapFix2");

                    EnforcePickCellOnRight(container); // also expands row heights from TMP span

                    ApplyVerticalCenterConfig(container, "PlayerCard.rebuild");
                    // 1.0.76: centerTitleDesc restore can wipe narrow wrap — re-clamp after.
                    ReclampSplitRowTextWidths(container, "PlayerCard.rebuild");

                    ClampInterEntrySpacerHeights(container); // pads only after wrap/dock

                    // rebuild already applied layout — OnEnable layout can skip.
                    try
                    {
                        _listBuiltContainerId = container.GetInstanceID();
                        _applyLiveDoneForBuiltList = true;
                        ListBuildGeneration++;
                    }
                    catch { /* ignore */ }
                    if (containerRt != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
                    if (sr != null && sr.content != null && sr.content != containerRt)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                    Canvas.ForceUpdateCanvases();
                }
                catch
                {
                    // layout optional
                }

                // 1.0.90.1 TL-203: Permanent + barFront (also re-runs viewportClip).
                EnsureRightPageScrollPermanent(container);
                // 1.0.89.4: avoid FindObjectsOfTypeAll thumb scan when already cached / quiet product.
                if (!_quietProductRebuild || !_soulBarThumbCached)
                    CacheSoulScrollbarThumbChrome("PlayerCard.rebuild");
                ScrollRect barSr = FindRightPageScrollRect(container);
                if (barSr != null)
                    ApplySoulScrollbarThumbOutline(barSr, "PlayerCard.rebuild");

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} traitOnly failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.65 product gap: Empty5 for every between — EmptyLE(pre) + Native53Exact + EmptyLE(post).
        /// Pads from <see cref="PlayerCardUiConfig"/> (hot-reloadable).
        /// </summary>
        private static int TryCreateInterEntryGaps(
            int afterCloneIndex,
            Transform container,
            GameObject divisionTpl)
        {
            if (container == null)
                return 0;

            float pre = PlayerCardUiConfig.PreLinePad;
            float post = PlayerCardUiConfig.PostLinePad;
            int added = 0;
            try
            {
                // When preLinePad or postLinePad is 0, omit that EmptyLE spacer so VLG
                // does not insert an extra child slot around a zero-height object.
                GameObject top = pre > 0f
                    ? BuildEmptyLeSpacer(container, GapSpacerPrefix + "E5top_" + afterCloneIndex, pre)
                    : null;
                GameObject line = BuildDivisionLineGapNative53Exact(
                    container,
                    GapSpacerPrefix + "E5line_" + afterCloneIndex,
                    divisionTpl,
                    Native53LineHeight);
                ApplyProductDividerColor(line);
                GameObject bot = post > 0f
                    ? BuildEmptyLeSpacer(container, GapSpacerPrefix + "E5bot_" + afterCloneIndex, post)
                    : null;
                if (top != null) added++;
                if (line != null) added++;
                if (bot != null) added++;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} gap FAIL {ex.Message}");
                return added;
            }

            return added;
        }

        /// <summary>
        /// 1.0.68: always tint Division Line Images to ProductDividerColor (hardcoded).
        /// No config color fields. Disables leftover _ruleImg from older builds.
        /// </summary>
        private static void ApplyProductDividerColor(GameObject line)
        {
            if (line == null)
                return;
            try
            {
                Color c = ProductDividerColor;
                Color firstApplied = c;
                Image[] all = line.GetComponentsInChildren<Image>(true);
                int n = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    Image img = all[i];
                    if (img == null)
                        continue;
                    string nm = img.gameObject.name ?? "";
                    if (nm.IndexOf("_ruleImg", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        img.enabled = false;
                        continue;
                    }
                    img.enabled = true;
                    if (img.sprite == null && _nativeLineTemplateSprite != null)
                        img.sprite = _nativeLineTemplateSprite;
                    img.color = c;
                    if (n == 0)
                        firstApplied = img.color;
                    n++;
                }

                if (n == 0)
                {
                    Transform existing = line.transform.Find(line.name + "_ruleImg");
                    GameObject ruleGo = existing != null
                        ? existing.gameObject
                        : new GameObject(line.name + "_ruleImg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    if (existing == null)
                        ruleGo.transform.SetParent(line.transform, false);
                    ruleGo.SetActive(true);
                    var rt = ruleGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(1f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(0f, Native53LineHeight);
                    var img = ruleGo.GetComponent<Image>();
                    img.sprite = null;
                    img.color = c;
                    img.enabled = true;
                    firstApplied = img.color;
                    var le = ruleGo.GetComponent<LayoutElement>();
                    le.ignoreLayout = true;
                    le.minHeight = Native53LineHeight;
                    le.preferredHeight = Native53LineHeight;
                    n = 1;
                }

                // 1.0.83: divColor DIAG spam removed (hardcode always applied).
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} ApplyProductDividerColor FAIL {ex.Message}");
            }
        }



        /// <summary>
        /// 1.0.78–1.0.82: re-apply hardcoded pad/layout (Empty5 spacers when pre/post == 0 vs &gt; 0) +
        /// pickRightInset 28 + textRightMargin/textLeftInset wrap + scrollbar width 23 +
        /// centerIcon/centerTitleDesc + re-clamp wrap after vCenter + Soul thumb outline +
        /// wrapped row heights + Soul Shop PICK chrome/font + hardcoded divider color
        /// on open / rebuild (no live JSON). 1.0.79+ pushes cached Soul TMP colors onto
        /// existing PICK hover; 1.0.80 rejects cream/white idle.
        /// 1.0.83: OnEnable/OnEnablePost skip when trait list already built.
        /// Called from rebuild only for full apply; reopen gates.
        /// </summary>
        public static void ApplyPlayerCardLayout(string reason)
        {
            Transform container = _liveGapContainer;
            if (container == null)
            {
                return;
            }
            try
            {
                if (container.Equals(null)) // Unity fake-null
                {
                    _liveGapContainer = null;
                    return;
                }
            }
            catch
            {
                _liveGapContainer = null;
                return;
            }

            // 1.0.89.1: never apply layout chrome to stock PlayerCard — picker host only.
            if (!SoulShopTraitPicker.IsPickerHost(container))
            {
                _liveGapContainer = null;
                return;
            }

            // 1.0.82: gate OnEnable / OnEnablePost when list already built for this instance.
            if (ShouldSkipLayoutForEnable(container, reason, out string skipDetail, out int skipN))
            {
                return;
            }

            float pre = PlayerCardUiConfig.PreLinePad;
            float post = PlayerCardUiConfig.PostLinePad;
            int tops = 0, bots = 0, lines = 0, splitRows = 0;
            int topsRemoved = 0, botsRemoved = 0, topsCreated = 0, botsCreated = 0;
            try
            {
                SyncInterEntryGapSpacers(
                    container,
                    pre,
                    post,
                    out tops,
                    out bots,
                    out lines,
                    out splitRows,
                    out topsRemoved,
                    out botsRemoved,
                    out topsCreated,
                    out botsCreated);

                RefreshPlayerCardPickButtonsIfNeeded(container, reason);
                FixSplitRowWidths(container, "wrapFix2");
                EnforcePickCellOnRight(container);
                ApplyVerticalCenterConfig(container, reason);
                // 1.0.76: centerTitleDesc restore can wipe narrow wrap — re-clamp after.
                ReclampSplitRowTextWidths(container, reason);
                ClampInterEntrySpacerHeights(container);

                var containerRt = container as RectTransform ?? container.GetComponent<RectTransform>();
                if (containerRt != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
                ScrollRect sr = FindRightPageScrollRect(container);
                if (sr != null)
                {
                    if (sr.content != null && sr.content != containerRt)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                    RaiseScrollbarInFront(sr);
                    ApplyScrollbarWidth(sr, reason);
                    ApplySoulScrollbarThumbOutline(sr, reason);
                }
                Canvas.ForceUpdateCanvases();

                // 1.0.82: mark this container's built list as layout-complete (OnEnable can skip).
                try
                {
                    _listBuiltContainerId = container.GetInstanceID();
                    _applyLiveDoneForBuiltList = true;
                    ListBuildGeneration++;
                }
                catch { /* ignore */ }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardUiConfig.LogTag} layout FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.82: OnEnable/OnEnablePost should not re-run full live layout when the trait list
        /// is already built for this PlayerCard ScrollRectContainer instance.
        /// </summary>
        private static bool ShouldSkipLayoutForEnable(
            Transform container,
            string reason,
            out string detail,
            out int splitN)
        {
            detail = "";
            splitN = 0;
            if (container == null || string.IsNullOrEmpty(reason))
                return false;
            // Only gate lifecycle OnEnable paths — keep full layout for rebuild/genSync/Soul refresh.
            if (reason.IndexOf("OnEnable", StringComparison.Ordinal) < 0)
                return false;

            try
            {
                int id = container.GetInstanceID();
                bool hasMarker = FindChildByName(container, TraitOnlyMarkerName) != null;
                bool clonesOnly = hasMarker && ContainerIsTraitClonesOnly(container);
                bool sameInstance = id == _listBuiltContainerId && _listBuiltContainerId != -1;
                bool done = _applyLiveDoneForBuiltList;

                for (int ci = 0; ci < container.childCount; ci++)
                {
                    Transform ch = container.GetChild(ci);
                    if (ch != null && (ch.name ?? "").StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        splitN++;
                }

                if (clonesOnly && sameInstance && done && splitN > 0)
                {
                    detail = $"listAlreadyBuilt containerId={id} splitRows={splitN}";
                    return true;
                }

                detail =
                    $"needFull clonesOnly={(clonesOnly ? 1 : 0)} sameInst={(sameInstance ? 1 : 0)} " +
                    $"done={(done ? 1 : 0)} splitRows={splitN}";
            }
            catch (Exception ex)
            {
                detail = "gateFail:" + ex.Message;
            }
            return false;
        }

        /// <summary>
        /// 1.0.72: Synchronizes Empty5 pre/post spacer GameObjects under <paramref name="container"/>.
        /// When <paramref name="pre"/> or <paramref name="post"/> is &lt;= 0, removes the corresponding
        /// <c>TL_Gap_E5top_*</c> or <c>TL_Gap_E5bot_*</c> spacer element so padding is truly zero
        /// (no extra VLG child slot). When changed back to &gt; 0, recreates missing spacers in-place
        /// immediately above/below each <c>TL_Gap_E5line_*</c>.
        /// </summary>
        private static void SyncInterEntryGapSpacers(
            Transform container,
            float pre,
            float post,
            out int topsPresent,
            out int botsPresent,
            out int linesPresent,
            out int splitRows,
            out int topsRemoved,
            out int botsRemoved,
            out int topsCreated,
            out int botsCreated)
        {
            topsPresent = 0;
            botsPresent = 0;
            linesPresent = 0;
            splitRows = 0;
            topsRemoved = 0;
            botsRemoved = 0;
            topsCreated = 0;
            botsCreated = 0;
            if (container == null)
                return;

            string topPrefix = GapSpacerPrefix + "E5top_";
            string botPrefix = GapSpacerPrefix + "E5bot_";
            string linePrefix = GapSpacerPrefix + "E5line_";

            // 1) Remove top/bot spacers immediately when pre/post is 0.
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Transform ch = container.GetChild(i);
                if (ch == null || ch.gameObject == null)
                    continue;
                string name = ch.name ?? "";
                if (pre <= 0f && name.StartsWith(topPrefix, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    topsRemoved++;
                }
                else if (post <= 0f && name.StartsWith(botPrefix, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    botsRemoved++;
                }
            }

            // 2) Snapshot all division line transforms in order.
            var lineList = new List<Transform>(96);
            for (int i = 0; i < container.childCount; i++)
            {
                Transform ch = container.GetChild(i);
                if (ch == null)
                    continue;
                string name = ch.name ?? "";
                if (name.StartsWith(linePrefix, StringComparison.Ordinal))
                    lineList.Add(ch);
                else if (name.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                    splitRows++;
            }

            // 3) Ensure each line has its color applied and its top/bot spacers present & sized when > 0.
            for (int k = 0; k < lineList.Count; k++)
            {
                Transform lineTf = lineList[k];
                if (lineTf == null || lineTf.gameObject == null)
                    continue;
                ApplyProductDividerColor(lineTf.gameObject);
                linesPresent++;

                string lineName = lineTf.name ?? "";
                string suffix = lineName.Length > linePrefix.Length
                    ? lineName.Substring(linePrefix.Length)
                    : k.ToString();

                if (pre > 0f)
                {
                    string topName = topPrefix + suffix;
                    Transform topTf = FindChildNamed(container, topName);
                    if (topTf == null)
                    {
                        GameObject topGo = BuildEmptyLeSpacer(container, topName, pre);
                        if (topGo != null)
                        {
                            topGo.transform.SetSiblingIndex(lineTf.GetSiblingIndex());
                            topsCreated++;
                            topsPresent++;
                        }
                    }
                    else
                    {
                        ForceFixedSpacerRectHeight(topTf.gameObject, pre);
                        topsPresent++;
                    }
                }

                if (post > 0f)
                {
                    string botName = botPrefix + suffix;
                    Transform botTf = FindChildNamed(container, botName);
                    if (botTf == null)
                    {
                        GameObject botGo = BuildEmptyLeSpacer(container, botName, post);
                        if (botGo != null)
                        {
                            botGo.transform.SetSiblingIndex(lineTf.GetSiblingIndex() + 1);
                            botsCreated++;
                            botsPresent++;
                        }
                    }
                    else
                    {
                        ForceFixedSpacerRectHeight(botTf.gameObject, post);
                        botsPresent++;
                    }
                }
            }
        }



        private static GameObject BuildEmptyLeSpacer(Transform parent, string name, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.ignoreLayout = false;
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            le.flexibleWidth = 1f;
            // 1.0.56: VLG childCtrlH=false ignored LE → rectH=100. Force RT height now + clamp after layout.
            ForceFixedSpacerRectHeight(go, height);
            go.SetActive(true);
            EnsureLayoutParticipates(go);
            EnsureSpacerScrollRaycast(go, "EmptyLE");
            return go;
        }


        /// <summary>
        /// 1.0.64 Native53Exact — 1.0.53 Division Line clone without ForceVisible:
        /// instantiate → ClearGapTmpOnly → LE preferredHeight → EnsureLayoutParticipates.
        /// No recolor, no darkening, no _ruleImg, no ForceDivisionLineGeometry.
        /// </summary>
        private static GameObject BuildDivisionLineGapNative53Exact(
            Transform parent,
            string name,
            GameObject divisionTpl,
            float lineHeight)
        {
            if (parent == null || divisionTpl == null)
                return null;
            CacheNativeLineTemplate(divisionTpl);

            GameObject line = UnityEngine.Object.Instantiate(divisionTpl, parent, false);
            line.name = name;
            line.SetActive(true);
            ClearGapTmpOnly(line);
            // Intentionally NO ForceVisibleLineImages / _ruleImg / color mutation.
            var le = line.GetComponent<LayoutElement>() ?? line.AddComponent<LayoutElement>();
            le.ignoreLayout = false;
            float h = lineHeight > 0f ? lineHeight : Native53LineHeight;
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleHeight = 0f;
            le.flexibleWidth = 1f;
            EnsureLayoutParticipates(line);
            // Raycast only — preserveSprite path must not zero parchment alpha.
            EnsureSpacerScrollRaycast(line, "DivisionLine");
            return line;
        }




        /// <summary>Scrubbed Category header stub (top uses h20; A′ uses h5).</summary>
        private static GameObject BuildCategoryCleanGap(
            Transform parent,
            string name,
            GameObject categoryTpl,
            float height)
        {
            if (parent == null || categoryTpl == null)
                return null;
            GameObject gap = UnityEngine.Object.Instantiate(categoryTpl, parent, false);
            gap.name = name;
            gap.SetActive(true);
            StripGapChrome(gap);
            var le = gap.GetComponent<LayoutElement>() ?? gap.AddComponent<LayoutElement>();
            le.ignoreLayout = false;
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            // Same inflate class as EmptyLE (Apcat was rectH=30 with lePref=5) — clamp RT.
            ForceFixedSpacerRectHeight(gap, height);
            EnsureLayoutParticipates(gap);
            EnsureSpacerScrollRaycast(gap, "CategoryClean");
            return gap;
        }

        /// <summary>
        /// Parent VLG often has childControlHeight=false, so LE preferredHeight is ignored and
        /// spacers inflate (~100). Pin RectTransform height explicitly.
        /// </summary>
        private static void ForceFixedSpacerRectHeight(GameObject go, float height)
        {
            if (go == null || height <= 0f)
                return;
            var rt = go.transform as RectTransform ?? go.GetComponent<RectTransform>();
            if (rt == null)
                return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, rt.offsetMin.y);
            rt.offsetMax = new Vector2(0f, rt.offsetMax.y);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            Vector2 sd = rt.sizeDelta;
            sd.y = height;
            rt.sizeDelta = sd;

            var le = go.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.minHeight = height;
                le.preferredHeight = height;
                le.flexibleHeight = 0f;
            }
        }

        /// <summary>
        /// Spacers must participate in native ScrollRect drag (raycastTarget=true).
        /// 1.0.61: do <b>not</b> zero alpha on Images that already have a sprite (Division Line
        /// parchment). Only newly-added hitters are transparent.
        /// 1.0.63: defensive — CategoryClean scrubbed clones NREd here in 1.0.62.
        /// </summary>
        private static void EnsureSpacerScrollRaycast(GameObject root, string kind)
        {
            if (root == null)
                return;

            try
            {
                Image rootImg = null;
                try { rootImg = root.GetComponent<Image>(); }
                catch { rootImg = null; }

                bool preserveSprite = false;
                try
                {
                    preserveSprite = rootImg != null && rootImg.sprite != null;
                }
                catch
                {
                    preserveSprite = false;
                    rootImg = null;
                }

                if (rootImg == null)
                {
                    try
                    {
                        rootImg = root.AddComponent<Image>();
                        rootImg.color = new Color(1f, 1f, 1f, 0f);
                    }
                    catch (Exception)
                    {
                        return;
                    }
                }
                else if (!preserveSprite
                    && (kind == null
                        || kind.IndexOf("Division", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    try
                    {
                        Color c = rootImg.color;
                        c.a = 0f;
                        rootImg.color = c;
                    }
                    catch
                    {
                        // destroyed / missing graphic — continue to children
                    }
                }
                // else: Division Line (or any sprited Image) — leave color/alpha alone.

                try
                {
                    if (rootImg != null)
                    {
                        rootImg.raycastTarget = true;
                        rootImg.enabled = true;
                    }
                }
                catch
                {
                    // ignore
                }

                Graphic[] graphics = null;
                try { graphics = root.GetComponentsInChildren<Graphic>(true); }
                catch { graphics = null; }
                if (graphics != null)
                {
                    for (int i = 0; i < graphics.Length; i++)
                    {
                        try
                        {
                            Graphic g = graphics[i];
                            if (g == null)
                                continue;
                            g.raycastTarget = true;
                        }
                        catch
                        {
                            // skip dead TMP/Image on scrubbed Category clones
                        }
                    }
                }

            }
            catch (Exception)
            {
                // TL-582: spacer raycast behavior stays; raycast logs removed.
            }
        }



        /// <summary>Clear TMP only — leave Images alone (use ForceVisibleLineImages for lines).</summary>
        private static void ClearGapTmpOnly(GameObject root)
        {
            if (root == null)
                return;
            TMP_Text[] tmps = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] == null)
                    continue;
                tmps[i].text = string.Empty;
                tmps[i].enabled = false;
            }
        }

        private static void CacheNativeLineTemplate(GameObject divisionTpl)
        {
            if (_nativeLineColorCached || divisionTpl == null)
                return;
            try
            {
                Image img = divisionTpl.GetComponent<Image>()
                    ?? divisionTpl.GetComponentInChildren<Image>(true);
                if (img != null)
                {
                    _nativeLineTemplateColor = img.color;
                    _nativeLineTemplateSprite = img.sprite;
                    // Native template color was (1,1,1,1); if somehow zeroed on tpl, fall back to opaque white.
                    if (_nativeLineTemplateColor.a < 0.05f)
                        _nativeLineTemplateColor = new Color(1f, 1f, 1f, 1f);
                }
                _nativeLineColorCached = true;
            }
            catch
            {
                _nativeLineColorCached = true;
            }
        }



        /// <summary>Clear TMP / disable decorative Images on Category gap clones (keep layout).</summary>
        private static void StripGapChrome(GameObject root)
        {
            if (root == null)
                return;
            ClearGapTmpOnly(root);

            Image[] imgs = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
            {
                Image img = imgs[i];
                if (img == null)
                    continue;
                string n = img.gameObject.name ?? "";
                bool keepLine = n.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Rule", StringComparison.OrdinalIgnoreCase) >= 0;
                if (keepLine)
                    continue;
                Color c = img.color;
                c.a = 0f;
                img.color = c;
                // Keep raycastable so CategoryClean spacers still feed ScrollRect drag.
                img.raycastTarget = true;
            }
        }

        /// <summary>
        /// 1.0.55: wrap trait entry in HorizontalLayoutGroup with two true siblings —
        /// left chrome slot (flexibleWidth=1) holding the entry, right PICK cell (min+pref width, flex=0).
        /// HLG owns widths (no side-pinned anchors that caused 1.0.54 left overlap). No TextAnchor.
        /// 1.0.69: returns ok/FAIL + out pick source for DIAG.
        /// </summary>
        private static bool TryApplyHorizontalPickSplit(
            GameObject entry,
            Transform container,
            int rowIndex)
        {
            string pickSrc = "none";
            string tag = "split #" + rowIndex;
            if (entry == null || container == null)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} {tag} FAIL entry/container null");
                return false;
            }

            try
            {
                int idx = entry.transform.GetSiblingIndex();
                var wrap = new GameObject(
                    SplitRowPrefix + rowIndex,
                    typeof(RectTransform),
                    typeof(HorizontalLayoutGroup),
                    typeof(LayoutElement));
                wrap.transform.SetParent(container, false);
                wrap.transform.SetSiblingIndex(idx);

                var wrapLe = wrap.GetComponent<LayoutElement>();
                wrapLe.ignoreLayout = false;
                wrapLe.flexibleHeight = 0f;
                // 1.0.56: wrap.w=0 with point anchors. Take full content width (set again in FixSplitRowWidths).
                float contentW = 0f;
                var containerRt = container as RectTransform ?? container.GetComponent<RectTransform>();
                if (containerRt != null)
                    contentW = containerRt.rect.width;
                if (contentW < 1f)
                    contentW = 788f; // fallback from 1.0.56 parentContentW dump
                wrapLe.minWidth = contentW;
                wrapLe.preferredWidth = contentW;
                wrapLe.flexibleWidth = 0f;

                var wrapRt0 = wrap.GetComponent<RectTransform>();
                wrapRt0.anchorMin = new Vector2(0f, 1f);
                wrapRt0.anchorMax = new Vector2(1f, 1f);
                wrapRt0.pivot = new Vector2(0.5f, 1f);
                wrapRt0.offsetMin = new Vector2(0f, wrapRt0.offsetMin.y);
                wrapRt0.offsetMax = new Vector2(0f, wrapRt0.offsetMax.y);
                wrapRt0.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, contentW);

                var entryLeExisting = entry.GetComponent<LayoutElement>();
                if (entryLeExisting != null)
                {
                    wrapLe.minHeight = Mathf.Max(entryLeExisting.minHeight, 36f);
                    wrapLe.preferredHeight = entryLeExisting.preferredHeight > 0f
                        ? entryLeExisting.preferredHeight
                        : Mathf.Max(entryLeExisting.minHeight, 36f);
                }
                else
                {
                    wrapLe.minHeight = 36f;
                    wrapLe.preferredHeight = 48f;
                }

                var hlg = wrap.GetComponent<HorizontalLayoutGroup>();
                // No childAlignment / TextAnchor. Sibling order + LE widths place PICK on the right.
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = true;
                hlg.spacing = 8f;
                hlg.padding = new RectOffset(0, 0, 0, 0);

                // Left slot: leftover width; entry fills slot only (not full wrap).
                var leftSlot = new GameObject(
                    "TL_TraitChrome_" + rowIndex,
                    typeof(RectTransform),
                    typeof(LayoutElement));
                leftSlot.transform.SetParent(wrap.transform, false);
                leftSlot.transform.SetSiblingIndex(0);
                var leftLe = leftSlot.GetComponent<LayoutElement>();
                leftLe.ignoreLayout = false;
                leftLe.flexibleWidth = 1f;
                leftLe.minWidth = 40f;
                leftLe.preferredWidth = 0f;
                leftLe.flexibleHeight = 1f;
                leftLe.layoutPriority = 0;
                // 1.0.70: do NOT enable a fixed-100 RectMask2D on leftSlot — textW already
                // clamps horizontally before PICK, and the 100px vertical clip cut line 3 on
                // wrapped rows (Eidetic Memory). If an old RectMask2D exists, disable it.
                var staleMask = leftSlot.GetComponent<RectMask2D>();
                if (staleMask != null)
                    staleMask.enabled = false;

                entry.transform.SetParent(leftSlot.transform, false);
                ConstrainEntryToLeftSlot(entry);

                GameObject pickCell = BuildPickButtonCell(
                    wrap.transform, entry, out pickSrc);
                if (pickCell == null)
                {
                    if (string.IsNullOrEmpty(pickSrc) || pickSrc == "none")
                        pickSrc = "FAIL:noPickCell";
                    Plugin.Log?.LogWarning(
                        $"{PlayerCardLogTag} {tag} FAIL pickCell=null " +
                        $"pickSrc={pickSrc} (left chrome kept under wrap)");
                    EnsureLayoutParticipates(wrap);
                    return false;
                }

                pickCell.transform.SetAsLastSibling();

                EnsureLayoutParticipates(wrap);
                EnsureLayoutParticipates(leftSlot);
                EnsureLayoutParticipates(pickCell);
                // Do NOT EnsureLayoutParticipates(entry) — that cleared ignoreLayout and let
                // the entry fight the left slot (1.0.59 visual: PICK over icons).
                ConstrainEntryToLeftSlot(entry);

                return true;
            }
            catch (Exception ex)
            {
                pickSrc = "FAIL:ex";
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} {tag} FAIL {ex.Message}");
                return false;
            }
        }



        /// <summary>
        /// Right-hand PICK cell. Instantiate from one cached prepared Soul clone.
        /// </summary>
        private static GameObject BuildPickButtonCell(
            Transform parent,
            GameObject fontDonor,
            out string source)
        {
            source = "none";
            GameObject cachedBtn = EnsureCachedPickButtonTemplate("BuildPickButtonCell", forceRefresh: false);
            bool haveSoul = cachedBtn != null;

            float cellW = haveSoul ? _pickTplCellW : PickCellPrefWidth;
            float cellH = haveSoul ? _pickTplCellH : 36f;
            cellW = Mathf.Clamp(cellW, PickCellMinWidth, 160f);
            cellH = Mathf.Clamp(cellH, 28f, 68f);

            var cell = new GameObject(PickCellName, typeof(RectTransform), typeof(LayoutElement));
            cell.transform.SetParent(parent, false);
            var cellLe = cell.GetComponent<LayoutElement>();
            cellLe.ignoreLayout = false;
            cellLe.minWidth = Mathf.Min(PickCellMinWidth, cellW);
            cellLe.preferredWidth = cellW;
            cellLe.flexibleWidth = 0f;
            cellLe.minHeight = Mathf.Min(28f, cellH);
            cellLe.preferredHeight = cellH;
            cellLe.flexibleHeight = 0f;
            cellLe.layoutPriority = 2;

            if (haveSoul)
            {
                source = "soulShopCache:" + (_pickTplCachePath ?? "cached");
                GameObject btn = UnityEngine.Object.Instantiate(cachedBtn, cell.transform, false);
                btn.name = "TL_PickBtn_SoulClone";
                btn.SetActive(true);
                // Chrome already applied on the cache — only ensure label/hover idle state.
                FinalizeCachedPickClone(btn);
                var btnRt = btn.transform as RectTransform ?? btn.GetComponent<RectTransform>();
                StretchToFill(btnRt);
                var btnLe = btn.GetComponent<LayoutElement>() ?? btn.AddComponent<LayoutElement>();
                btnLe.ignoreLayout = true;
                return cell;
            }

            // Handmade fallback when Soul Buy template still not findable.
            source = "fallback:Button+TMP";
            var imgGo = new GameObject(
                "TL_PickBtn_Fallback",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            imgGo.transform.SetParent(cell.transform, false);
            StretchToFill(imgGo.transform as RectTransform);
            var img = imgGo.GetComponent<Image>();
            img.color = new Color(0.22f, 0.22f, 0.28f, 0.92f);
            img.raycastTarget = true;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(imgGo.transform, false);
            StretchToFill(labelGo.transform as RectTransform);
            var tmp = labelGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "PICK";
            tmp.fontSize = 16f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            TryCopyTmpFont(fontDonor, tmp);
            return cell;
        }

        /// <summary>
        /// After Instantiate from prepared cache: keep PICK label + hover colors (no full restyle).
        /// TL-272: eager uniquify fontMaterial per PICK clone so DisablePick red paint cannot
        /// bleed through a shared TMP material.
        /// </summary>
        private static void FinalizeCachedPickClone(GameObject btn)
        {
            if (btn == null)
                return;
            try
            {
                TMP_Text tmp = btn.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null)
                    tmp.text = "PICK";
                var hover = btn.GetComponent<PlayerCardPickButtonHover>()
                    ?? btn.AddComponent<PlayerCardPickButtonHover>();
                if (hover != null)
                {
                    // TL-461: hardcoded Soul Buy dark.
                    Color livePick = PickerShellConfig.HardcodedPickTextColor;
                    Color pushUnsel = livePick;
                    Color pushSel = livePick;
                    hover.UnselectedTextColor = pushUnsel;
                    hover.SelectedTextColor = pushSel;
                    if (hover.LabelTmp == null)
                        hover.LabelTmp = tmp;
                    if (tmp != null)
                    {
                        int before, after;
                        TryUniquifyPickFontMaterial(tmp, hover, out before, out after);
                    }
                    hover.EnsureChromeState();
                }
            }
            catch
            {
                // ignore per-clone finalize
            }
        }

        /// <summary>
        /// 1.0.89: silver (slot 10000) / gold (slot 10001) frames on every picker Trait Entry Icon/Frame.
        /// </summary>
        private static void ApplyPickerSlotFrames(Transform container, TraitSlot slot)
        {
            if (container == null)
                return;
            Sprite frame = TryGetPickerFrameSprite(slot);
            if (frame == null)
            {
                Plugin.Log?.LogWarning(
                    $"{PlayerCardLogTag} pickerFrame FAIL slot={(int)slot} (GetMiscIcon unresolved)");
                return;
            }

            int painted = 0;
            for (int i = 0; i < container.childCount; i++)
            {
                Transform ch = container.GetChild(i);
                if (ch == null)
                    continue;
                bool isSplit = ch.name != null
                    && ch.name.StartsWith(SplitRowPrefix, StringComparison.Ordinal);
                bool isClone = ch.name != null
                    && ch.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal);
                bool isEntry = IsTraitEntryGo(ch.gameObject);
                if (!isSplit && !isClone && !isEntry)
                    continue;

                Transform entry = ch;
                if (isSplit)
                {
                    // Split row wraps the Trait Entry clone as left child.
                    for (int c = 0; c < ch.childCount; c++)
                    {
                        Transform kid = ch.GetChild(c);
                        if (kid != null && (IsTraitEntryGo(kid.gameObject)
                            || (kid.name != null
                                && kid.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))))
                        {
                            entry = kid;
                            break;
                        }
                    }
                }

                if (TryAssignFrameSprite(entry, frame))
                    painted++;
            }

        }

        private static Sprite TryGetPickerFrameSprite(TraitSlot slot)
        {
            // Slot 1 (10000) = silver; slot 2 (10001) = gold.
            string miscName = slot == TraitSlot.Two
                ? "OmniUIEntry_Frame_Gold"
                : "OmniUIEntry_Frame_Silver";
            string spriteName = slot == TraitSlot.Two
                ? "Icon_Frame_Gold_Texture"
                : "Icon_Frame_Silver_Texture";

            try
            {
                Type miscEnum = AccessTools.TypeByName("MiscIconType");
                if (miscEnum != null && miscEnum.IsEnum)
                {
                    object enumVal = Enum.Parse(miscEnum, miscName, ignoreCase: false);
                    MethodInfo mi = AccessTools.Method(
                        typeof(IconLibrary), "GetMiscIcon", new[] { miscEnum })
                        ?? AccessTools.Method(typeof(IconLibrary), "GetMiscIcon");
                    if (mi != null)
                    {
                        object target = null;
                        if (!mi.IsStatic)
                        {
                            target = AccessTools.PropertyGetter(typeof(IconLibrary), "Instance")
                                ?.Invoke(null, null);
                        }
                        if (mi.IsStatic || target != null)
                        {
                            object[] args = mi.GetParameters().Length == 1
                                ? new[] { enumVal }
                                : null;
                            object r = args != null ? mi.Invoke(target, args) : null;
                            if (r is Sprite spr && spr != null)
                                return spr;
                        }
                    }
                }
            }
            catch
            {
                // fall through to name lookup
            }

            return TryGetSpriteByName(spriteName);
        }

        private static bool TryAssignFrameSprite(Transform entry, Sprite frame)
        {
            if (entry == null || frame == null)
                return false;
            try
            {
                Transform iconRoot = FindTraitIconRootTransform(entry);
                if (iconRoot == null)
                    return false;
                Transform frameT = null;
                for (int i = 0; i < iconRoot.childCount; i++)
                {
                    Transform c = iconRoot.GetChild(i);
                    if (c != null && string.Equals(c.name, "Frame", StringComparison.OrdinalIgnoreCase))
                    {
                        frameT = c;
                        break;
                    }
                }
                if (frameT == null)
                {
                    Image[] imgs = entry.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        Image im = imgs[i];
                        if (im == null)
                            continue;
                        string n = im.gameObject.name ?? "";
                        if (n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            im.sprite = frame;
                            im.enabled = true;
                            return true;
                        }
                    }
                    return false;
                }

                var img = frameT.GetComponent<Image>();
                if (img == null)
                    return false;
                img.sprite = frame;
                img.enabled = true;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 1.0.89 / TL-252 (1.0.98): wire PICK click → SoulShopTraitPicker.ApplyPick for each row.
        /// Entry lives under <c>TL_TraitChrome_*</c> (not a direct SplitRow child) — find it there
        /// so wired&gt;0 and DisablePick only dims the real current trait.
        /// </summary>
        private static int WirePickerPickActions(Transform container, TraitSlot slot)
        {
            if (container == null)
                return 0;
            ClearPickerPickRowMap();
            int wired = 0;
            for (int i = 0; i < container.childCount; i++)
            {
                Transform ch = container.GetChild(i);
                if (ch == null)
                    continue;
                Transform pickCell = null;
                Transform entry = null;
                if (ch.name != null && ch.name.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                {
                    pickCell = ch.Find(PickCellName) ?? FindChildNamed(ch, PickCellName);
                    for (int c = 0; c < ch.childCount; c++)
                    {
                        Transform kid = ch.GetChild(c);
                        if (kid != null && kid.name != null
                            && kid.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                        {
                            entry = kid;
                            break;
                        }
                    }
                    // TL-252: TL_SplitRow → TL_TraitChrome_* → TL_TraitClone_*
                    if (entry == null)
                        entry = FindTraitCloneUnderChrome(ch);
                }
                else if (ch.name != null && ch.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                {
                    entry = ch;
                    // pick may be sibling wrap — skip
                }

                if (entry == null)
                    continue;

                TraitPickerOption opt;
                if (!TryGetOptionForClone(entry.gameObject, out opt))
                    continue;

                Transform btnT = null;
                if (pickCell != null)
                {
                    btnT = pickCell.Find("TL_PickBtn_SoulClone")
                        ?? pickCell.Find("TL_PickBtn_Fallback");
                    if (btnT == null && pickCell.childCount > 0)
                        btnT = pickCell.GetChild(0);
                }

                if (btnT == null)
                    continue;

                var hover = btnT.GetComponent<PlayerCardPickButtonHover>()
                    ?? btnT.gameObject.AddComponent<PlayerCardPickButtonHover>();
                hover.Option = opt;
                hover.PickEnabled = true;
                hover.RowName = entry.name;
                RememberPickerPickRow(opt, hover);
                // TL-330: Soul Buy clones are OmniUIButton-only — ensure Unity Button for
                // EventSystem / Explicit nav / selectCurrent (1.0.110 btns=0 / pickChain n=0).
                try
                {
                    bool created;
                    Button ensured = PickerInputNav.EnsureUnityButton(btnT.gameObject, out created);
                    if (ensured != null)
                        ensured.interactable = hover.PickEnabled;
                }
                catch
                {
                    // optional — FixNavAndSelectCurrent will retry
                }
                wired++;
            }

            if (wired == 0)
            {
                Plugin.Log?.LogWarning(
                    $"{PlayerCardLogTag} pickerWire WARN wired=0 slot={(int)slot} " +
                    "chromeLookup=1 — DisablePick will skip mass-dim");
            }
            return wired;
        }

        /// <summary>TL-252: resolve <c>TL_TraitClone_*</c> under <c>TL_TraitChrome_*</c> on a SplitRow.</summary>
        private static Transform FindTraitCloneUnderChrome(Transform splitRow)
        {
            if (splitRow == null)
                return null;
            for (int c = 0; c < splitRow.childCount; c++)
            {
                Transform kid = splitRow.GetChild(c);
                if (kid == null || kid.name == null)
                    continue;
                if (!kid.name.StartsWith("TL_TraitChrome_", StringComparison.Ordinal))
                    continue;
                for (int g = 0; g < kid.childCount; g++)
                {
                    Transform grand = kid.GetChild(g);
                    if (grand != null && grand.name != null
                        && grand.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                        return grand;
                }
                Transform[] all = kid.GetComponentsInChildren<Transform>(true);
                for (int d = 0; d < all.Length; d++)
                {
                    Transform t = all[d];
                    if (t != null && t.name != null
                        && t.name.StartsWith(TraitClonePrefix, StringComparison.Ordinal))
                        return t;
                }
            }
            return null;
        }

        private static bool TryGetOptionForClone(GameObject clone, out TraitPickerOption opt)
        {
            opt = TraitPickerOption.ForNone();
            if (clone == null)
                return false;
            int id = clone.GetInstanceID();
            TraitPickerKind kind;
            if (!CloneKindById.TryGetValue(id, out kind))
            {
                // Parse suffix from TL_TraitClone_i_KindOrId
                string n = clone.name ?? "";
                int us = n.LastIndexOf('_');
                if (us > 0 && us < n.Length - 1)
                {
                    string suf = n.Substring(us + 1);
                    if (string.Equals(suf, "None", StringComparison.OrdinalIgnoreCase))
                    {
                        opt = TraitPickerOption.ForNone();
                        return true;
                    }
                    if (string.Equals(suf, "Random", StringComparison.OrdinalIgnoreCase))
                    {
                        opt = TraitPickerOption.ForRandom();
                        return true;
                    }
                    int tid;
                    if (int.TryParse(suf, out tid) && Enum.IsDefined(typeof(TraitType), tid))
                    {
                        opt = TraitPickerOption.ForTrait((TraitType)tid);
                        return true;
                    }
                }
                return false;
            }

            if (kind == TraitPickerKind.None)
            {
                opt = TraitPickerOption.ForNone();
                return true;
            }
            if (kind == TraitPickerKind.Random)
            {
                opt = TraitPickerOption.ForRandom();
                return true;
            }

            TraitType trait;
            if (CloneTraitById.TryGetValue(id, out trait) && trait != TraitType.None)
            {
                opt = TraitPickerOption.ForTrait(trait);
                return true;
            }
            return false;
        }

        /// <summary>
        /// TL-285 (+ TL-279 / TL-610): DisablePick for the <b>other</b> custom Soul Shop slot’s
        /// selected trait (10000↔10001) and that trait's cached incompatible catalog traits.
        /// Never disable the open picker’s current trait. None/Random stay on.
        /// One walk; no AreCompatible per row. Blacksmith chrome: Soul dark TMP with alpha
        /// matching Unselected plate a≈0.35. Keep unique mats from TL-272. TL-252: skip unwired RowName.
        /// </summary>
        private static readonly Color DisablePickSoulDark = new Color(0.2f, 0.2f, 0.2f, 1f);
        private const float DisablePickUnselectedAlpha = 0.35f;

        private static Color DisablePickDimTextColor()
        {
            Color c = DisablePickSoulDark;
            c.a = DisablePickUnselectedAlpha;
            return c;
        }

        private static int DisablePickForCurrentSelection(Transform container, TraitSlot slot)
        {
            return DisablePickForCurrentSelection(container, slot, skipEnabledChromePaint: false);
        }

        private static int DisablePickForCurrentSelection(
            Transform container, TraitSlot slot, bool skipEnabledChromePaint)
        {
            if (container == null)
                return 0;

            // Other slot’s selection (10000↔10001) — never the open picker’s current trait.
            bool pickingTraitOne = slot == TraitSlot.One;
            TraitPickerOption other = pickingTraitOne
                ? TraitLockerSave.GetTraitTwoOption()
                : TraitLockerSave.GetTraitOneOption();
            TraitPickerOption current = pickingTraitOne
                ? TraitLockerSave.GetTraitOneOption()
                : TraitLockerSave.GetTraitTwoOption();

            // Only disable a concrete Trait on the other slot. None/Random never disable a row.
            bool shouldDisableOther = other.Kind == TraitPickerKind.Trait;

            int disabled = 0;
            int skippedUnwired = 0;
            int skippedSentinel = 0;
            int fontUniqueStuck = 0;
            int fontIdBefore = 0;
            int fontIdAfter = 0;
            PlayerCardPickButtonHover[] hovers =
                container.GetComponentsInChildren<PlayerCardPickButtonHover>(true);
            for (int i = 0; i < hovers.Length; i++)
            {
                PlayerCardPickButtonHover h = hovers[i];
                if (h == null)
                    continue;
                // TL-252: unwired default Option is Kind=None — matching would mass-dim.
                if (string.IsNullOrEmpty(h.RowName))
                {
                    skippedUnwired++;
                    continue;
                }

                // Prefs: None and Random stay enabled on both slots.
                bool isSentinel = h.Option.Kind == TraitPickerKind.None
                    || h.Option.Kind == TraitPickerKind.Random;
                bool duplicate = shouldDisableOther && !isSentinel && h.Option.Equals(other);
                bool incompat = shouldDisableOther && !isSentinel
                    && h.Option.Kind == TraitPickerKind.Trait
                    && TraitCatalog.CachedSetContains(other.Trait, h.Option.Trait);
                bool isCurrent = h.Option.Equals(current);
                bool match = (duplicate || incompat) && !isCurrent;
                if (isSentinel)
                    skippedSentinel++;

                h.PickEnabled = !match;
                h.DisablePaintLocked = match;

                try
                {
                    var btn = h.GetComponent<Button>();
                    if (btn != null)
                        btn.interactable = !match;

                    if (match)
                    {
                        disabled++;
                        if (h.LabelTmp != null)
                        {
                            bool uniqued = TryUniquifyPickFontMaterial(
                                h.LabelTmp, h, out fontIdBefore, out fontIdAfter);

                            int peerSame = 0;
                            for (int j = 0; j < hovers.Length; j++)
                            {
                                if (j == i || hovers[j] == null || hovers[j].LabelTmp == null)
                                    continue;
                                try
                                {
                                    Material pm = hovers[j].LabelTmp.fontSharedMaterial;
                                    if (pm != null && pm.GetInstanceID() == fontIdAfter)
                                        peerSame++;
                                }
                                catch
                                {
                                    // optional
                                }
                            }
                            if (!uniqued || peerSame > 0 || fontIdAfter == 0
                                || (fontIdBefore != 0 && fontIdAfter == fontIdBefore && peerSame > 0))
                                fontUniqueStuck = 1;

                            // TL-285: Soul dark RGB + alpha match plate (~0.35).
                            Color dimTxt = DisablePickDimTextColor();
                            h.UnselectedTextColor = dimTxt;
                            h.SelectedTextColor = dimTxt;
                            if (fontUniqueStuck == 0)
                            {
                                ApplyTmpTextColor(h.LabelTmp, dimTxt);
                            }
                            else
                            {
                                h.LabelTmp.color = dimTxt;
                                CanvasGroup cg = h.GetComponent<CanvasGroup>();
                                if (cg == null)
                                    cg = h.gameObject.AddComponent<CanvasGroup>();
                                cg.alpha = 1f;
                                cg.interactable = false;
                                cg.blocksRaycasts = true;
                            }
                        }

                        // Blacksmith cue: Unselected plate a≈0.35.
                        if (h.UnselectedImg != null)
                        {
                            Color uc = h.UnselectedImg.color;
                            uc.a = DisablePickUnselectedAlpha;
                            h.UnselectedImg.color = uc;
                            h.UnselectedImg.enabled = true;
                            if (h.UnselectedGo != null && !h.UnselectedGo.activeSelf)
                                h.UnselectedGo.SetActive(true);
                        }
                        if (h.SelectedGo != null && h.SelectedGo.activeSelf)
                            h.SelectedGo.SetActive(false);
                        if (h.SelectedImg != null)
                            h.SelectedImg.enabled = false;
                    }
                    else
                    {
                        // Restore Unselected alpha for re-enabled rows (prior DisablePick pass).
                        if (h.UnselectedImg != null)
                        {
                            Color uc = h.UnselectedImg.color;
                            if (uc.a < 0.99f)
                            {
                                uc.a = 1f;
                                h.UnselectedImg.color = uc;
                            }
                        }
                        CanvasGroup cg = h.GetComponent<CanvasGroup>();
                        if (cg != null)
                        {
                            cg.interactable = true;
                            cg.blocksRaycasts = true;
                        }
                        // O3 cached open: enabled-row color pass waits for exclusive paint.
                        if (!skipEnabledChromePaint)
                            h.EnsureChromeState();
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return disabled;
        }

        /// <summary>
        /// 1.0.165 TL-610: on picker close, restore default enabled PICK look for both
        /// selected traits and each selected trait's cached incompatible set. Look rows
        /// up from the wired row map. Do not walk the picker list. None and Random are
        /// restored only when one of them is a selected trait. Next open still DisablePicks.
        /// </summary>
        public static void RestorePickPaintOnClose()
        {
            try
            {
                RestoreSelectedPickAndIncompat(TraitLockerSave.GetTraitOneOption());
                RestoreSelectedPickAndIncompat(TraitLockerSave.GetTraitTwoOption());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{PlayerCardLogTag} close PICK restore FAIL {ex.GetType().Name}:{ex.Message}");
            }
        }

        private static void ClearPickerPickRowMap()
        {
            PickerPickByTrait.Clear();
            _pickerPickNone = null;
            _pickerPickRandom = null;
        }

        private static void RememberPickerPickRow(TraitPickerOption opt, PlayerCardPickButtonHover hover)
        {
            if (hover == null)
                return;
            if (opt.Kind == TraitPickerKind.None)
            {
                _pickerPickNone = hover;
                return;
            }
            if (opt.Kind == TraitPickerKind.Random)
            {
                _pickerPickRandom = hover;
                return;
            }
            if (opt.Kind == TraitPickerKind.Trait && opt.Trait != TraitType.None)
                PickerPickByTrait[opt.Trait] = hover;
        }

        private static void RestoreSelectedPickAndIncompat(TraitPickerOption selected)
        {
            RestoreMappedPick(selected);
            if (selected.Kind != TraitPickerKind.Trait || selected.Trait == TraitType.None)
                return;

            HashSet<TraitType> blocked;
            if (!TraitCatalog.TryGetCachedIncompatibleSet(selected.Trait, out blocked) || blocked == null)
                return;
            foreach (TraitType other in blocked)
            {
                PlayerCardPickButtonHover hover;
                if (PickerPickByTrait.TryGetValue(other, out hover))
                    RestoreEnabledPickLook(hover);
            }
        }

        private static void RestoreMappedPick(TraitPickerOption opt)
        {
            PlayerCardPickButtonHover hover = null;
            if (opt.Kind == TraitPickerKind.None)
                hover = _pickerPickNone;
            else if (opt.Kind == TraitPickerKind.Random)
                hover = _pickerPickRandom;
            else if (opt.Kind == TraitPickerKind.Trait && opt.Trait != TraitType.None)
                PickerPickByTrait.TryGetValue(opt.Trait, out hover);
            RestoreEnabledPickLook(hover);
        }

        private static void RestoreEnabledPickLook(PlayerCardPickButtonHover h)
        {
            if (h == null)
                return;
            try
            {
                if (h.Equals(null))
                    return;
            }
            catch
            {
                return;
            }

            h.PickEnabled = true;
            h.DisablePaintLocked = false;
            Color livePick = PickerShellConfig.HardcodedPickTextColor;
            h.UnselectedTextColor = livePick;
            h.SelectedTextColor = livePick;
            try
            {
                var btn = h.GetComponent<Button>();
                if (btn != null)
                    btn.interactable = true;
                if (h.UnselectedImg != null)
                {
                    Color uc = h.UnselectedImg.color;
                    if (uc.a < 0.99f)
                    {
                        uc.a = 1f;
                        h.UnselectedImg.color = uc;
                    }
                }
                CanvasGroup cg = h.GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                    cg.alpha = 1f;
                }
                h.ApplyHovered(false);
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>
        /// TL-272: Instantiate unique fontMaterial from fontSharedMaterial (preferred) and stash
        /// on hover so refresh cannot re-share. Returns true when a distinct instance is assigned.
        /// </summary>
        private static bool TryUniquifyPickFontMaterial(
            TMP_Text tmp, PlayerCardPickButtonHover hover, out int fontIdBefore, out int fontIdAfter)
        {
            fontIdBefore = 0;
            fontIdAfter = 0;
            if (tmp == null)
                return false;

            try
            {
                Material shared = null;
                try { shared = tmp.fontSharedMaterial; }
                catch { /* optional */ }
                if (shared == null)
                {
                    try { shared = tmp.fontMaterial; }
                    catch { /* optional */ }
                }
                if (shared != null)
                    fontIdBefore = shared.GetInstanceID();

                if (hover != null
                    && hover.OwnedFontMaterial != null
                    && !hover.OwnedFontMaterial.Equals(null))
                {
                    tmp.fontMaterial = hover.OwnedFontMaterial;
                    fontIdAfter = hover.OwnedFontMaterial.GetInstanceID();
                    return fontIdAfter != 0;
                }

                if (shared == null)
                    return false;

                Material unique = UnityEngine.Object.Instantiate(shared);
                if (hover != null)
                    hover.OwnedFontMaterial = unique;
                tmp.fontMaterial = unique;
                fontIdAfter = unique.GetInstanceID();
                return fontIdAfter != 0 && fontIdAfter != fontIdBefore;
            }
            catch
            {
                return false;
            }
        }


        private static void StretchToFill(RectTransform rt)
        {
            if (rt == null)
                return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        /// <summary>
        /// Entry must only fill the left chrome slot — stretch + ignoreLayout + no horiz CSF.
        /// </summary>
        private static void ConstrainEntryToLeftSlot(GameObject entry)
        {
            if (entry == null)
                return;
            var entryRt = entry.transform as RectTransform ?? entry.GetComponent<RectTransform>();
            StretchToFill(entryRt);
            var entryLe = entry.GetComponent<LayoutElement>() ?? entry.AddComponent<LayoutElement>();
            entryLe.ignoreLayout = true;
            entryLe.flexibleWidth = 0f;
            entryLe.minWidth = -1f;
            entryLe.preferredWidth = -1f;
            var entryCsf = entry.GetComponent<ContentSizeFitter>();
            if (entryCsf != null)
                entryCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        }

        /// <summary>
        /// 1.0.68: absolute-dock PICK on the right of every TL_SplitRow_* (all traits).
        /// Inset + textW wrap from 66/67.
        /// </summary>
        private static void EnforcePickCellOnRight(Transform container, Transform onlyWrap = null)
        {
            if (container == null)
                return;
            try
            {
                for (int ci = 0; ci < container.childCount; ci++)
                {
                    Transform wrap = container.GetChild(ci);
                    if (wrap == null)
                        continue;
                    if (onlyWrap != null && !ReferenceEquals(wrap, onlyWrap))
                        continue;
                    string wrapName = wrap.name ?? "";
                    if (!wrapName.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        continue;
                    int row = ParseSplitRowIndex(wrapName);
                    var wrapRt = wrap as RectTransform ?? wrap.GetComponent<RectTransform>();
                    if (wrapRt == null)
                        continue;

                    Transform left = FindChildNamed(wrap, "TL_TraitChrome_" + row);
                    if (left == null)
                    {
                        // Fallback: any TL_TraitChrome_* under wrap.
                        for (int k = 0; k < wrap.childCount; k++)
                        {
                            Transform ch = wrap.GetChild(k);
                            if (ch != null && (ch.name ?? "").StartsWith("TL_TraitChrome_", StringComparison.Ordinal))
                            {
                                left = ch;
                                break;
                            }
                        }
                    }
                    Transform pick = FindChildNamed(wrap, PickCellName);
                    if (left == null || pick == null)
                    {
                        Plugin.Log?.LogWarning(
                            $"{PlayerCardLogTag} dockRight #{row} FAIL left={(left != null)} pick={(pick != null)}");
                        continue;
                    }

                    pick.SetAsLastSibling();
                    left.SetSiblingIndex(0);

                    var hlg = wrap.GetComponent<HorizontalLayoutGroup>();
                    float spacing = hlg != null ? hlg.spacing : 8f;
                    var leftRt = left as RectTransform ?? left.GetComponent<RectTransform>();
                    var pickRt = pick as RectTransform ?? pick.GetComponent<RectTransform>();
                    var containerRtForW = container as RectTransform ?? container.GetComponent<RectTransform>();
                    float fallbackW = containerRtForW != null && containerRtForW.rect.width > 8f
                        ? containerRtForW.rect.width
                        : 788.7f;
                    float wrapW = wrapRt.rect.width;
                    if (wrapW < 8f)
                        wrapW = fallbackW;
                    float pickW = pickRt != null && pickRt.rect.width > 8f
                        ? pickRt.rect.width
                        : PickCellPrefWidth;
                    float pickH = 59f;
                    var pickLe = pick.GetComponent<LayoutElement>();
                    if (pickLe != null)
                    {
                        if (pickLe.preferredWidth > 0f)
                            pickW = Mathf.Max(pickW, pickLe.preferredWidth);
                        if (pickLe.preferredHeight > 8f)
                            pickH = pickLe.preferredHeight;
                    }
                    pickW = Mathf.Clamp(pickW, PickCellMinWidth, wrapW * 0.5f);
                    pickH = Mathf.Clamp(pickH, 28f, 68f);
                    // 1.0.76: pickRightInset hardcoded 28 (live key removed).
                    float rightInset = PlayerCardUiConfig.HardcodedPickRightInset;
                    float pickX = Mathf.Max(spacing, wrapW - pickW - rightInset);
                    float leftW = Mathf.Max(40f, pickX - spacing);

                    if (hlg != null)
                        hlg.enabled = false;

                    leftRt.anchorMin = new Vector2(0f, 0f);
                    leftRt.anchorMax = new Vector2(0f, 1f);
                    leftRt.pivot = new Vector2(0f, 0.5f);
                    leftRt.sizeDelta = new Vector2(leftW, 0f);
                    leftRt.anchoredPosition = new Vector2(0f, 0f);

                    // 1.0.76: always mid-pin PICK at Soul Shop button height (~59px).
                    // Live centerPick removed; stretch-full-row path dropped.
                    pickRt.anchorMin = new Vector2(0f, 0.5f);
                    pickRt.anchorMax = new Vector2(0f, 0.5f);
                    pickRt.pivot = new Vector2(0f, 0.5f);
                    pickRt.sizeDelta = new Vector2(pickW, pickH);
                    pickRt.anchoredPosition = new Vector2(pickX, 0f);

                    if (left.childCount > 0)
                    {
                        GameObject entryGo = left.GetChild(0).gameObject;
                        ConstrainEntryToLeftSlot(entryGo);
                        float maxTextW = PlayerCardUiConfig.ResolveMaxTextWidth(leftW);
                        ConstrainSplitRowTextToPick(entryGo, maxTextW, pickX, row);
                        // 1.0.70/71: grow wrap / leftSlot / entry height from wrapped TMP span
                        // so 3+ line descriptions (Eidetic Memory) don't clip at fixed 100.
                        ExpandSplitRowVerticalHeightFromTmp(wrap, left, entryGo.transform, row);
                    }
                    if (pick.childCount > 0)
                    {
                        var btnRt = pick.GetChild(0) as RectTransform
                            ?? pick.GetChild(0).GetComponent<RectTransform>();
                        StretchToFill(btnRt);
                    }

                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} dockRight FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.76: re-apply title/desc wrap clamp after <see cref="ApplyVerticalCenterConfig"/>.
        /// <c>centerTitleDesc=false</c> restore was wiping narrow wrap (and leftward-drifting
        /// on repeated <c>textRightMargin</c> updates). Horizontal clamp only.
        /// </summary>
        private static void ReclampSplitRowTextWidths(
            Transform container, string reason, Transform onlyWrap = null)
        {
            if (container == null)
                return;
            try
            {
                int n = 0;
                float rightInset = PlayerCardUiConfig.HardcodedPickRightInset;
                for (int ci = 0; ci < container.childCount; ci++)
                {
                    Transform wrap = container.GetChild(ci);
                    if (wrap == null)
                        continue;
                    if (onlyWrap != null && !ReferenceEquals(wrap, onlyWrap))
                        continue;
                    string wrapName = wrap.name ?? "";
                    if (!wrapName.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        continue;
                    int row = ParseSplitRowIndex(wrapName);
                    var wrapRt = wrap as RectTransform ?? wrap.GetComponent<RectTransform>();
                    if (wrapRt == null)
                        continue;

                    Transform left = FindChildNamed(wrap, "TL_TraitChrome_" + row);
                    if (left == null)
                    {
                        for (int k = 0; k < wrap.childCount; k++)
                        {
                            Transform ch = wrap.GetChild(k);
                            if (ch != null && (ch.name ?? "").StartsWith("TL_TraitChrome_", StringComparison.Ordinal))
                            {
                                left = ch;
                                break;
                            }
                        }
                    }
                    Transform pick = FindChildNamed(wrap, PickCellName);
                    if (left == null || pick == null || left.childCount == 0)
                        continue;

                    var leftRt = left as RectTransform ?? left.GetComponent<RectTransform>();
                    var pickRt = pick as RectTransform ?? pick.GetComponent<RectTransform>();
                    var hlg = wrap.GetComponent<HorizontalLayoutGroup>();
                    float spacing = hlg != null ? hlg.spacing : 8f;
                    float wrapW = wrapRt.rect.width;
                    if (wrapW < 8f)
                    {
                        var containerRtForW = container as RectTransform ?? container.GetComponent<RectTransform>();
                        wrapW = containerRtForW != null && containerRtForW.rect.width > 8f
                            ? containerRtForW.rect.width
                            : 788.7f;
                    }
                    float pickW = pickRt != null && pickRt.rect.width > 8f
                        ? pickRt.rect.width
                        : PickCellPrefWidth;
                    var pickLe = pick.GetComponent<LayoutElement>();
                    if (pickLe != null && pickLe.preferredWidth > 0f)
                        pickW = Mathf.Max(pickW, pickLe.preferredWidth);
                    pickW = Mathf.Clamp(pickW, PickCellMinWidth, wrapW * 0.5f);
                    float pickX = pickRt != null && pickRt.anchoredPosition.x > 1f
                        ? pickRt.anchoredPosition.x
                        : Mathf.Max(spacing, wrapW - pickW - rightInset);
                    float leftW = leftRt != null && leftRt.rect.width > 8f
                        ? leftRt.rect.width
                        : Mathf.Max(40f, pickX - spacing);

                    GameObject entryGo = left.GetChild(0).gameObject;
                    float maxTextW = PlayerCardUiConfig.ResolveMaxTextWidth(leftW);
                    ConstrainSplitRowTextToPick(entryGo, maxTextW, pickX, row);
                    n++;
                }

            }
            catch
            {
            }
        }

        private static int ParseSplitRowIndex(string wrapName)
        {
            if (string.IsNullOrEmpty(wrapName) || !wrapName.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                return -1;
            string suffix = wrapName.Substring(SplitRowPrefix.Length);
            int row;
            return int.TryParse(suffix, out row) ? row : -1;
        }

        /// <summary>
        /// 1.0.67: clamp title/description TMP to left chrome width so text wraps before PICK.
        /// Uses m_titleText / m_descriptionText when present, plus Title/Desc-named TMPs.
        /// </summary>
        private static void ConstrainSplitRowTextToPick(
            GameObject entry,
            float maxTextW,
            float pickX,
            int row)
        {
            if (entry == null || maxTextW < 8f)
                return;
            try
            {
                var seen = new HashSet<int>();

                Component entryComp = entry.GetComponent("PlayerCardRightPageEntry");
                if (entryComp == null)
                {
                    Component[] comps = entry.GetComponents<Component>();
                    for (int i = 0; i < comps.Length; i++)
                    {
                        if (comps[i] == null)
                            continue;
                        string tn = comps[i].GetType().Name ?? "";
                        if (tn.IndexOf("PlayerCardRightPageEntry", StringComparison.Ordinal) >= 0)
                        {
                            entryComp = comps[i];
                            break;
                        }
                    }
                }

                if (entryComp != null)
                {
                    Type t = entryComp.GetType();
                    ClampTmpField(entryComp, AccessTools.Field(t, "m_titleText"), maxTextW, seen);
                    ClampTmpField(entryComp, AccessTools.Field(t, "m_descriptionText"), maxTextW, seen);
                }

                TMP_Text[] tmps = entry.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text tmp = tmps[i];
                    if (tmp == null)
                        continue;
                    int id = tmp.GetInstanceID();
                    if (seen.Contains(id))
                        continue;
                    string tn = tmp.gameObject.name ?? "";
                    bool isTitle = tn.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isDesc = tn.IndexOf("Desc", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Flavor", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isTitle && !isDesc)
                        continue;
                    ClampTmpWidth(tmp, maxTextW);
                    seen.Add(id);
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} textW #{row} FAIL {ex.Message}");
            }
        }


        // 1.0.75: floor was 100 (overshot short rows); pad (+14/+7) removed — size from TMP span.
        private const float DefaultSplitRowHeight = 20f;
        private const float DescRectPad = 4f;

        /// <summary>
        /// 1.0.70 PRODUCT / 1.0.75 tighten: grow/shrink <c>TL_SplitRow_*</c>, chrome, entry,
        /// and desc TMP rect from measured TMP span (no +14/+7 pad overshoot). Floor 20.
        /// Desc rect uses <c>descPrefH+4</c> (may shrink below prefab ~88.1). Relaxes left RectMask2D.
        /// </summary>
        private static void ExpandSplitRowVerticalHeightFromTmp(
            Transform wrap,
            Transform left,
            Transform entry,
            int row)
        {
            if (wrap == null)
                return;
            try
            {
                // Relax left RectMask2D so vertical expansion/shrink is never hard-clipped.
                if (left != null)
                {
                    var rm = left.GetComponent<RectMask2D>();
                    if (rm != null && rm.enabled)
                        rm.enabled = false;
                }

                GameObject entryGo = entry != null ? entry.gameObject : null;
                TMP_Text titleTmp;
                TMP_Text descTmp;
                ResolveTitleAndDescTmpForDiag(entryGo, out titleTmp, out descTmp);

                if (titleTmp != null)
                    try { titleTmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                if (descTmp != null && descTmp != titleTmp)
                    try { descTmp.ForceMeshUpdate(true); } catch { /* ignore */ }

                float titlePrefH = titleTmp != null ? Mathf.Max(titleTmp.preferredHeight, titleTmp.renderedHeight) : 0f;
                float descPrefH = descTmp != null ? Mathf.Max(descTmp.preferredHeight, descTmp.renderedHeight) : 0f;

                // 1.0.75: size desc rect from live preferred height (+small pad), not Max(88.1, …),
                // so short descriptions can shrink the blank band under glyphs.
                if (descTmp != null && descTmp.rectTransform != null && descPrefH > 8f)
                {
                    RectTransform dRt = descTmp.rectTransform;
                    OrigTmpGeo origDesc = GetOrCacheOrigTmpGeo(descTmp, dRt);
                    float baseDescH = origDesc.OrigSizeDeltaY > 8f ? origDesc.OrigSizeDeltaY : 88.1f;
                    float wantDescH = descPrefH + DescRectPad;
                    if (dRt.anchorMin.y == dRt.anchorMax.y)
                    {
                        float delta = wantDescH - baseDescH;
                        Vector2 sd = dRt.sizeDelta;
                        sd.y = wantDescH;
                        dRt.sizeDelta = sd;
                        if (Mathf.Abs(dRt.pivot.y - 0.5f) < 0.1f)
                        {
                            Vector2 pos = dRt.anchoredPosition;
                            pos.y = origDesc.OrigAnchoredPosY - delta * 0.5f;
                            dRt.anchoredPosition = pos;
                        }
                    }
                    try { descTmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                }

                float spanH;
                float lowestY;
                float slotBottomY;
                ComputeTmpVerticalOverflow(left ?? wrap, titleTmp, descTmp, out spanH, out lowestY, out slotBottomY);

                var wrapRt = wrap as RectTransform ?? wrap.GetComponent<RectTransform>();
                float oldWrapH = wrapRt != null && wrapRt.rect.height > 1f
                    ? wrapRt.rect.height
                    : DefaultSplitRowHeight;

                // 1.0.75: prefer measured TMP span; fallback title+desc; no SplitRowVerticalPad (+14/+7).
                float sumNeed = titlePrefH + descPrefH;
                float spanNeed = spanH > 1f ? spanH : 0f;
                float targetH = spanNeed > 1f ? spanNeed : sumNeed;
                targetH = Mathf.Clamp(targetH, DefaultSplitRowHeight, 260f);

                var wrapLe = wrap.GetComponent<LayoutElement>() ?? wrap.gameObject.AddComponent<LayoutElement>();
                wrapLe.ignoreLayout = false;
                wrapLe.minHeight = targetH;
                wrapLe.preferredHeight = targetH;
                wrapLe.flexibleHeight = 0f;
                if (wrapRt != null)
                {
                    Vector2 wsd = wrapRt.sizeDelta;
                    wsd.y = targetH;
                    wrapRt.sizeDelta = wsd;
                    wrapRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetH);
                }

                if (left != null)
                {
                    var leftLe = left.GetComponent<LayoutElement>();
                    if (leftLe != null)
                    {
                        leftLe.minHeight = targetH;
                        leftLe.preferredHeight = targetH;
                    }
                    var leftRt = left as RectTransform ?? left.GetComponent<RectTransform>();
                    if (leftRt != null)
                    {
                        // Stretch vertically (0..1) inside wrap; zero vertical sizeDelta.
                        leftRt.anchorMin = new Vector2(0f, 0f);
                        leftRt.anchorMax = new Vector2(0f, 1f);
                        leftRt.sizeDelta = new Vector2(leftRt.sizeDelta.x, 0f);
                    }
                }

                if (entry != null)
                {
                    var entryRt = entry as RectTransform ?? entry.GetComponent<RectTransform>();
                    if (entryRt != null)
                    {
                        entryRt.anchorMin = Vector2.zero;
                        entryRt.anchorMax = Vector2.one;
                        entryRt.offsetMin = Vector2.zero;
                        entryRt.offsetMax = Vector2.zero;
                    }
                }

                // 1.0.74: reapply centerIcon after row expand so icon mid tracks full left chrome/row height.
                ApplyCenterIconOnEntry(entry, left, wrap);

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} rowExpand row={row} FAIL {ex.Message}");
            }
        }







        private static void ResolveTitleAndDescTmpForDiag(
            GameObject entry,
            out TMP_Text titleTmp,
            out TMP_Text descTmp)
        {
            titleTmp = null;
            descTmp = null;
            if (entry == null)
                return;
            try
            {
                Component entryComp = entry.GetComponent("PlayerCardRightPageEntry");
                if (entryComp != null)
                {
                    Type t = entryComp.GetType();
                    FieldInfo tf = AccessTools.Field(t, "m_titleText");
                    FieldInfo df = AccessTools.Field(t, "m_descriptionText");
                    if (tf != null) titleTmp = tf.GetValue(entryComp) as TMP_Text;
                    if (df != null) descTmp = df.GetValue(entryComp) as TMP_Text;
                }

                if (titleTmp != null && descTmp != null)
                    return;

                TMP_Text[] tmps = entry.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text tmp = tmps[i];
                    if (tmp == null) continue;
                    string tn = tmp.gameObject.name ?? "";
                    if (titleTmp == null
                        && (tn.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0
                            || tn.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0
                            || tn.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0))
                        titleTmp = tmp;
                    else if (descTmp == null
                        && (tn.IndexOf("Desc", StringComparison.OrdinalIgnoreCase) >= 0
                            || tn.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0
                            || tn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0
                            || tn.IndexOf("Flavor", StringComparison.OrdinalIgnoreCase) >= 0))
                        descTmp = tmp;
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void ComputeTmpVerticalOverflow(
            Transform slotT,
            TMP_Text titleTmp,
            TMP_Text descTmp,
            out float spanH,
            out float lowestY,
            out float slotBottomY)
        {
            spanH = 0f;
            lowestY = 0f;
            slotBottomY = 0f;
            try
            {
                var slotRt = slotT as RectTransform ?? (slotT != null ? slotT.GetComponent<RectTransform>() : null);
                if (slotRt != null)
                    slotBottomY = slotRt.rect.yMin;

                float top = float.NegativeInfinity;
                float bot = float.PositiveInfinity;
                AccumTmpVerticalInSlot(slotRt, titleTmp, ref top, ref bot);
                AccumTmpVerticalInSlot(slotRt, descTmp, ref top, ref bot);
                if (top > bot)
                {
                    spanH = top - bot;
                    lowestY = bot;
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void AccumTmpVerticalInSlot(
            RectTransform slotRt,
            TMP_Text tmp,
            ref float top,
            ref float bot)
        {
            if (slotRt == null || tmp == null || tmp.rectTransform == null)
                return;
            RectTransform rt = tmp.rectTransform;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            // Also account for preferredHeight when rect height didn't grow with wrap.
            float h = Mathf.Max(rt.rect.height, tmp.preferredHeight);
            Vector3 topWorld = corners[1];
            Vector3 topLocal = slotRt.InverseTransformPoint(topWorld);
            float botLocalY = topLocal.y - h;
            if (topLocal.y > top) top = topLocal.y;
            if (botLocalY < bot) bot = botLocalY;
        }


        private static void ClampTmpField(
            object entry,
            FieldInfo field,
            float maxTextW,
            HashSet<int> seen)
        {
            if (entry == null || field == null)
                return;
            try
            {
                var tmp = field.GetValue(entry) as TMP_Text;
                if (tmp == null)
                    return;
                ClampTmpWidth(tmp, maxTextW);
                seen.Add(tmp.GetInstanceID());
            }
            catch
            {
                // field type mismatch
            }
        }

        private static OrigTmpGeo GetOrCacheOrigTmpGeo(TMP_Text tmp, RectTransform rt)
        {
            if (tmp == null || rt == null)
                return default(OrigTmpGeo);
            int id = tmp.GetInstanceID();
            OrigTmpGeo geo;
            if (OrigTmpGeoById.TryGetValue(id, out geo))
                return geo;
            float w = rt.rect.width > 1f ? rt.rect.width : rt.sizeDelta.x;
            geo = new OrigTmpGeo
            {
                OrigLeftAnchoredX = rt.anchoredPosition.x - w * rt.pivot.x,
                OrigOffsetMinX = rt.offsetMin.x,
                HasOffsetMinX = true,
                OrigSizeDeltaY = rt.sizeDelta.y > 1f ? rt.sizeDelta.y : rt.rect.height,
                OrigAnchoredPosY = rt.anchoredPosition.y
            };
            OrigTmpGeoById[id] = geo;
            return geo;
        }

        private static float ClampTmpWidth(TMP_Text tmp, float maxTextW)
        {
            if (tmp == null || maxTextW < 8f)
                return -1f;
            tmp.enableWordWrapping = true;
            try
            {
                // Overflow lets wrapped lines show; Truncate would hide.
                tmp.overflowMode = TextOverflowModes.Overflow;
            }
            catch
            {
                // older TMP enum variance
            }

            RectTransform rt = tmp.rectTransform;
            float leftInset = PlayerCardUiConfig.TextLeftInset;
            if (rt != null)
            {
                OrigTmpGeo orig = GetOrCacheOrigTmpGeo(tmp, rt);
                // Keep vertical anchors; clamp horizontal extent + apply hardcoded textLeftInset.
                Vector2 sd = rt.sizeDelta;
                if (rt.anchorMin.x != rt.anchorMax.x)
                {
                    // Stretched: nudge left (offsetMin.x) then shrink right so usable width ≈ maxTextW.
                    float parentW = 0f;
                    var parentRt = rt.parent as RectTransform;
                    if (parentRt != null)
                        parentW = parentRt.rect.width;
                    float baseLeft = orig.HasOffsetMinX ? orig.OrigOffsetMinX : rt.offsetMin.x;
                    float leftPad = Mathf.Max(0f, baseLeft + leftInset);
                    rt.offsetMin = new Vector2(leftPad, rt.offsetMin.y);
                    if (parentW > 8f)
                    {
                        float rightPad = Mathf.Max(0f, parentW - maxTextW - leftPad);
                        rt.offsetMax = new Vector2(-rightPad, rt.offsetMax.y);
                    }
                    else
                    {
                        sd.x = maxTextW;
                        rt.sizeDelta = sd;
                    }
                }
                else
                {
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, maxTextW);
                    Vector2 pos = rt.anchoredPosition;
                    pos.x = orig.OrigLeftAnchoredX + leftInset + maxTextW * rt.pivot.x;
                    rt.anchoredPosition = pos;
                }
            }

            var le = tmp.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.preferredWidth = maxTextW;
                if (le.minWidth > maxTextW)
                    le.minWidth = maxTextW;
                le.flexibleWidth = 0f;
            }

            try { tmp.ForceMeshUpdate(true); } catch { /* TMP API */ }
            return rt != null ? rt.rect.width : maxTextW;
        }

        private static void TryCopyTmpFont(GameObject donor, TMP_Text dst)
        {
            if (donor == null || dst == null)
                return;
            try
            {
                TMP_Text src = donor.GetComponentInChildren<TMP_Text>(true);
                if (src != null && src.font != null)
                    dst.font = src.font;
            }
            catch
            {
                // font optional
            }
        }


        /// <summary>
        /// 1.0.72: Called when SoulShopOmniUIWindowController.CreateEntries completes (either during
        /// WindowManager.LoadSceneWindows after PlayerCardWindow or when Soul Shop opens) so any
        /// PlayerCard PICK buttons built earlier are refreshed from the live initialized Soul Shop template.
        /// </summary>
        public static void OnSoulShopEntriesReady(string reason)
        {
            try
            {
                // 1.0.89.2: no early PlayerCard/OmniUI Instantiation here — host deferred to SELECT.

                // 1.0.74: shop is fully open / CreateEntries done — probe live Buy/SELECT text colors.
                ProbeAndCacheSoulBuySelectTextColors(reason ?? "SoulShop.CreateEntries");
                CacheSoulScrollbarThumbChrome(reason ?? "SoulShop.CreateEntries");
                // 1.0.82: refresh prepared PICK tpl from live initialized Buy (CreateEntries path).
                EnsureCachedPickButtonTemplate(reason ?? "SoulShop.CreateEntries", forceRefresh: true);

                // PICK chrome refresh only for picker host lists — never stock PlayerCard.
                if (_liveGapContainer == null || _liveGapContainer.Equals(null))
                    return;
                if (!SoulShopTraitPicker.IsPickerHost(_liveGapContainer))
                    return;
                RefreshPlayerCardPickButtonsIfNeeded(_liveGapContainer, reason);
                ScrollRect sr = FindRightPageScrollRect(_liveGapContainer);
                if (sr != null)
                    ApplySoulScrollbarThumbOutline(sr, reason ?? "SoulShop.CreateEntries");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} OnSoulShopEntriesReady FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.72: Ensures all <c>TL_PickCell</c> buttons under <paramref name="container"/> use the
        /// Soul Shop Buy/SELECT clone and have unselected Soul Shop chrome applied (not the white
        /// <c>Button Selected</c> overlay or handmade fallback).
        /// </summary>
        private static void RefreshPlayerCardPickButtonsIfNeeded(Transform container, string reason)
        {
            if (container == null)
                return;
            try
            {
                // 1.0.80: re-probe before push so a later open Soul Shop can warm cache;
                // also normalize cream/white idle onto Soul dark text.
                ProbeAndCacheSoulBuySelectTextColors(reason ?? "pickChrome.refresh");

                // 1.0.82: use prepared PICK tpl cache (one Find + chrome); not per-refresh FindAll.
                GameObject tpl = EnsureCachedPickButtonTemplate(reason ?? "pickChrome.refresh", forceRefresh: false);
                if (tpl == null)
                    return;

                float cellW = Mathf.Clamp(_pickTplCellW, PickCellMinWidth, 160f);
                float cellH = Mathf.Clamp(_pickTplCellH, 28f, 68f);

                // TL-461: hardcoded Soul Buy dark (no live PickTextColor* cfg).
                Color livePick = PickerShellConfig.HardcodedPickTextColor;
                Color pushUnsel = livePick;
                Color pushSel = livePick;

                int replacedFallbacks = 0;
                int refreshedClones = 0;
                int cachePushed = 0;
                int idleNormalized = 0;
                for (int ci = 0; ci < container.childCount; ci++)
                {
                    Transform wrap = container.GetChild(ci);
                    if (wrap == null)
                        continue;
                    string wrapName = wrap.name ?? "";
                    if (!wrapName.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        continue;
                    Transform pick = FindChildNamed(wrap, PickCellName);
                    if (pick == null)
                        continue;

                    var pickLe = pick.GetComponent<LayoutElement>();
                    if (pickLe != null)
                    {
                        pickLe.minWidth = Mathf.Min(PickCellMinWidth, cellW);
                        pickLe.preferredWidth = cellW;
                        pickLe.minHeight = Mathf.Min(28f, cellH);
                        pickLe.preferredHeight = cellH;
                    }

                    Transform soulClone = pick.Find("TL_PickBtn_SoulClone");
                    Transform fbChild = pick.Find("TL_PickBtn_Fallback");
                    if (soulClone == null && fbChild != null)
                    {
                        UnityEngine.Object.DestroyImmediate(fbChild.gameObject);
                        GameObject btn = UnityEngine.Object.Instantiate(tpl, pick, false);
                        btn.name = "TL_PickBtn_SoulClone";
                        btn.SetActive(true);
                        FinalizeCachedPickClone(btn);
                        var btnRt = btn.transform as RectTransform ?? btn.GetComponent<RectTransform>();
                        StretchToFill(btnRt);
                        var btnLe = btn.GetComponent<LayoutElement>() ?? btn.AddComponent<LayoutElement>();
                        btnLe.ignoreLayout = true;
                        replacedFallbacks++;
                    }
                    else if (soulClone != null)
                    {
                        var hover = soulClone.GetComponent<PlayerCardPickButtonHover>();
                        if (hover == null)
                        {
                            // Rare: clone without hover — cheap finalize from cache colors, not full Find+restyle.
                            FinalizeCachedPickClone(soulClone.gameObject);
                            refreshedClones++;
                        }
                        else
                        {
                            // 1.0.79/1.0.80: push Soul TMP colors onto existing hover. Idle must not
                            // stay cream/white — normalize to Soul dark (same as Selected/hover).
                            if (IsNearWhiteText(hover.UnselectedTextColor)
                                || IsNearWhiteText(_cachedSoulUnselTxt)
                                || !ColorsApproximatelyEqual(hover.UnselectedTextColor, pushUnsel))
                                idleNormalized++;
                            hover.UnselectedTextColor = pushUnsel;
                            hover.SelectedTextColor = pushSel;
                            if (hover.LabelTmp == null)
                                hover.LabelTmp = soulClone.GetComponentInChildren<TMP_Text>(true);
                            hover.EnsureChromeState();
                            cachePushed++;
                            refreshedClones++;
                        }
                    }
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} RefreshPlayerCardPickButtons FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.80: cream/near-white idle TMP on the tan OmniUI_BuyButton plate is wrong — Soul
        /// Buy/SELECT keeps dark text across plate swaps. Prefer <paramref name="sel"/> (or dark
        /// fallback) when <paramref name="unsel"/> reads as white/cream.
        /// </summary>
        private static Color NormalizeSoulPickIdleTextColor(Color unsel, Color sel)
        {
            if (!IsNearWhiteText(unsel))
                return unsel;
            if (!IsNearWhiteText(sel))
                return sel;
            return SoulPickTextFallback;
        }

        private static bool IsNearWhiteText(Color c)
        {
            // Catches Color.white and the old cream fallback (0.96, 0.94, 0.90).
            return c.r >= 0.90f && c.g >= 0.88f && c.b >= 0.84f && c.a >= 0.90f;
        }

        private static bool ColorsApproximatelyEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f
                && Mathf.Abs(a.g - b.g) < 0.02f
                && Mathf.Abs(a.b - b.b) < 0.02f
                && Mathf.Abs(a.a - b.a) < 0.02f;
        }

        /// <summary>
        /// 1.0.72: Probes why prior Soul Shop Buy Button clones rendered white and applies the
        /// product unselected Soul Shop Buy/SELECT chrome:
        /// - Root cause of 1.0.55–1.0.71 white buttons: <c>SoulShopOmniUIBuyButton</c> has two child
        ///   Images: Sibling 0 <c>Button Unselected</c> (<c>OmniUI_BuyButton</c>, dark Soul Shop button)
        ///   and Sibling 1 <c>Button Selected</c> (<c>OmniUI_BuyButtonSelected</c>, solid white highlight
        ///   box with dark text). In the uninitialized prefab (<c>SoulShopOmniUI_Window</c> before
        ///   <c>BaseOmniUIEntry.Initialize</c> calls <c>OmniUIButton.OnDeselect</c>), BOTH children are
        ///   <c>activeSelf=true</c> and <c>Image.enabled=true</c>, so Sibling 1 (<c>Button Selected</c>)
        ///   draws on top of Sibling 0 (<c>Button Unselected</c>), and <c>NeutralizeClonedShopButton</c>
        ///   disabled <c>OmniUIButton</c> before <c>OnDeselect</c> could hide <c>Button Selected</c>.
        /// - Fix: invoke <c>OmniUIButton.OnDeselect(null)</c> before neutralizing scripts, explicitly
        ///   enable <c>Button Unselected</c> (<c>OmniUI_BuyButton</c>) and disable <c>Button Selected</c>
        ///   (<c>OmniUI_BuyButtonSelected</c>) in the default state, set <c>CanvasGroup.alpha = 1</c>,
        ///   disable localization on <c>Text (TMP)</c>, set light unselected text color on the dark
        ///   button background, and wire <see cref="PlayerCardPickButtonHover"/> for hover highlight.
        /// </summary>
        private static void ApplySoulShopPickChrome(GameObject btn, GameObject tpl)
        {
            if (btn == null)
                return;
            try
            {
                // 1) Try native OmniUIButton.OnDeselect(null) before disabling shop scripts.
                try
                {
                    Type omniType = AccessTools.TypeByName("OmniUIButton");
                    Component omniComp = omniType != null ? btn.GetComponent(omniType) : null;
                    if (omniComp != null)
                    {
                        MethodInfo onDesel = AccessTools.Method(omniType, "OnDeselect", new[] { typeof(BaseEventData) })
                            ?? AccessTools.Method(omniType, "OnDeselect");
                        if (onDesel != null)
                        {
                            ParameterInfo[] ps = onDesel.GetParameters();
                            onDesel.Invoke(omniComp, ps.Length == 1 ? new object[] { null } : new object[0]);
                        }
                    }
                }
                catch
                {
                    // ignore if detached OmniUIButton OnDeselect touches null entry/window
                }

                // 2) Neutralize shop MonoBehaviours + localization translators so UpdateState/loc cannot hide or overwrite.
                NeutralizeClonedShopButton(btn);

                // 3) Force CanvasGroups fully opaque & raycastable (SoulShopOmniUIBuyButton.UpdateState dims to 0.25 when unaffordable).
                CanvasGroup[] cgs = btn.GetComponentsInChildren<CanvasGroup>(true);
                for (int i = 0; i < cgs.Length; i++)
                {
                    if (cgs[i] == null)
                        continue;
                    cgs[i].alpha = 1f;
                    cgs[i].interactable = true;
                    cgs[i].blocksRaycasts = true;
                }

                // 4) Locate Button Unselected and Button Selected child GameObjects/Images.
                GameObject unselGo = null;
                Image unselImg = null;
                GameObject selGo = null;
                Image selImg = null;

                Transform[] allT = btn.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allT.Length; i++)
                {
                    Transform t = allT[i];
                    if (t == null || t == btn.transform || t.gameObject == null)
                        continue;
                    string n = t.name ?? "";
                    Image im = t.GetComponent<Image>();
                    string sp = im != null && im.sprite != null ? (im.sprite.name ?? "") : "";

                    if (unselGo == null
                        && (n.IndexOf("Unselected", StringComparison.OrdinalIgnoreCase) >= 0
                            || n.IndexOf("Deselected", StringComparison.OrdinalIgnoreCase) >= 0
                            || string.Equals(sp, "OmniUI_BuyButton", StringComparison.OrdinalIgnoreCase)))
                    {
                        unselGo = t.gameObject;
                        unselImg = im;
                    }
                    else if (selGo == null
                        && (n.IndexOf("Selected", StringComparison.OrdinalIgnoreCase) >= 0
                            && n.IndexOf("Unselected", StringComparison.OrdinalIgnoreCase) < 0
                            && n.IndexOf("Deselected", StringComparison.OrdinalIgnoreCase) < 0
                            || string.Equals(sp, "OmniUI_BuyButtonSelected", StringComparison.OrdinalIgnoreCase)))
                    {
                        selGo = t.gameObject;
                        selImg = im;
                    }
                }

                // 1.0.74: prefer colors cached while Soul Shop was fully open; refresh sample opportunistically.
                if (!_soulTextColorsCached)
                    ProbeAndCacheSoulBuySelectTextColors("ApplySoulShopPickChrome");

                Color liveUnselImgColor = _cachedSoulUnselImg;
                Color liveDeselTmpColor = _cachedSoulUnselTxt;
                bool haveLiveDeselTmpColor = _soulTextColorsCached;
                Color liveSelTmpColor = _cachedSoulSelTxt;
                bool haveSoulSelTxt = _soulTextColorsCached;

                // Opportunistic live re-sample when shop is open (does not clobber cache on failure).
                Color sampleUnselImg, sampleUnselTxt, sampleSelTxt;
                string sampleMech;
                if (TrySampleSoulBuySelectTextColorsLive(out sampleUnselImg, out sampleUnselTxt, out sampleSelTxt, out sampleMech))
                {
                    liveUnselImgColor = sampleUnselImg;
                    liveSelTmpColor = IsNearWhiteText(sampleSelTxt) ? SoulPickTextFallback : sampleSelTxt;
                    liveDeselTmpColor = NormalizeSoulPickIdleTextColor(sampleUnselTxt, liveSelTmpColor);
                    haveLiveDeselTmpColor = true;
                    haveSoulSelTxt = true;
                    _cachedSoulUnselImg = sampleUnselImg;
                    _cachedSoulSelTxt = liveSelTmpColor;
                    _cachedSoulUnselTxt = liveDeselTmpColor;
                    _cachedSoulTextMechanism = sampleMech;
                    _soulTextColorsCached = true;
                }

                if (unselGo != null)
                {
                    unselGo.SetActive(true);
                    if (unselImg != null)
                    {
                        unselImg.enabled = true;
                        unselImg.raycastTarget = true;
                        Color c = haveLiveDeselTmpColor ? liveUnselImgColor : unselImg.color;
                        if (c.a < 0.05f) c.a = 1f;
                        unselImg.color = c;
                    }
                }

                if (selGo != null)
                {
                    // Hide the white Button Selected plate in default (unhovered) state!
                    selGo.SetActive(false);
                    if (selImg != null)
                    {
                        selImg.enabled = false;
                        selImg.raycastTarget = false;
                        Color sc = selImg.color;
                        if (sc.a < 0.05f) sc.a = 1f;
                        selImg.color = sc;
                    }
                }

                // 5) Configure PICK label TMP: match Soul Shop Buy/SELECT font + text colors.
                // Mechanism: OmniUIButton has no text-color fields — only m_selectedSprite /
                // m_deselectedSprite plates. Live Soul Buy/SELECT keeps dark TMP on the tan
                // OmniUI_BuyButton plate; OnSelect/OnDeselect mainly swap plates. 1.0.73–1.0.79
                // cream (0.96,0.94,0.90) idle fallback read as white on that plate — rejected in 1.0.80.
                TMP_Text primaryTmp = null;
                Color selectedTextColor = haveSoulSelTxt
                    ? liveSelTmpColor
                    : SoulPickTextFallback;
                if (IsNearWhiteText(selectedTextColor))
                    selectedTextColor = SoulPickTextFallback;
                Color unselectedTextColor = haveLiveDeselTmpColor
                    ? NormalizeSoulPickIdleTextColor(liveDeselTmpColor, selectedTextColor)
                    : selectedTextColor;

                TMP_Text soulFontDonor = null;
                TryFindSoulBuyTmpFontDonor(out soulFontDonor);

                // Prefer template TMP as font donor when live Soul is unavailable.
                if (soulFontDonor == null && tpl != null)
                    soulFontDonor = tpl.GetComponentInChildren<TMP_Text>(true);

                // Prefab TMP is saved dark — that IS the correct idle color on the tan plate.
                TMP_Text[] tmps = btn.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text tmp = tmps[i];
                    if (tmp == null)
                        continue;
                    if (primaryTmp == null)
                        primaryTmp = tmp;

                    if (!haveSoulSelTxt)
                    {
                        Color origC = tmp.color;
                        float lum = 0.299f * origC.r + 0.587f * origC.g + 0.114f * origC.b;
                        if (lum < 0.52f)
                        {
                            selectedTextColor = new Color(origC.r, origC.g, origC.b, 1f);
                            unselectedTextColor = selectedTextColor;
                        }
                    }

                    // 1.0.73/74: clone Soul Shop Buy/SELECT TMP font / material / size / style.
                    if (soulFontDonor != null)
                        CopyTmpFontStyle(soulFontDonor, tmp);

                    tmp.gameObject.SetActive(true);
                    tmp.enabled = true;
                    tmp.text = "PICK";
                    ApplyTmpTextColor(tmp, unselectedTextColor);
                    tmp.raycastTarget = false;
                    try { tmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                }

                // Ensure any UnityEngine.UI.Button does not tint/swap sprites on its own.
                Button[] uiBtns = btn.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < uiBtns.Length; i++)
                {
                    if (uiBtns[i] == null)
                        continue;
                    uiBtns[i].transition = Selectable.Transition.None;
                }

                // 6) Attach hover handler so pointer enter/exit toggles Soul Shop Selected/Unselected chrome cleanly.
                var hover = btn.GetComponent<PlayerCardPickButtonHover>()
                    ?? btn.AddComponent<PlayerCardPickButtonHover>();
                hover.UnselectedGo = unselGo;
                hover.UnselectedImg = unselImg;
                hover.SelectedGo = selGo;
                hover.SelectedImg = selImg;
                hover.LabelTmp = primaryTmp;
                hover.UnselectedTextColor = unselectedTextColor;
                hover.SelectedTextColor = selectedTextColor;
                hover.ApplyHovered(false);

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} ApplySoulShopPickChrome FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.74: Probe Soul Shop Buy/SELECT text colors after shop is fully open.
        /// Mechanism: OmniUIButton exposes only m_selectedSprite / m_deselectedSprite (no text color fields).
        /// TMP.color is driven by OnSelect/OnDeselect plate swaps; we sample live TMP.color in each state
        /// (and briefly toggle Selected plate when only one state is visible). Cache for PlayerCard PICK.
        /// </summary>
        private static void ProbeAndCacheSoulBuySelectTextColors(string reason)
        {
            try
            {
                Color unselImg, unselTxt, selTxt;
                string mech;
                if (!TrySampleSoulBuySelectTextColorsLive(out unselImg, out unselTxt, out selTxt, out mech))
                    return;

                _cachedSoulUnselImg = unselImg;
                // 1.0.80: never cache cream/white as idle — Soul idle matches dark hover text.
                _cachedSoulSelTxt = IsNearWhiteText(selTxt) ? SoulPickTextFallback : selTxt;
                _cachedSoulUnselTxt = NormalizeSoulPickIdleTextColor(unselTxt, _cachedSoulSelTxt);
                _cachedSoulTextMechanism = mech;
                _soulTextColorsCached = true;
            }
            catch
            {
            }
        }

        private static bool TrySampleSoulBuySelectTextColorsLive(
            out Color unselImgColor,
            out Color unselTmpColor,
            out Color selTmpColor,
            out string mechanism)
        {
            unselImgColor = Color.white;
            unselTmpColor = SoulPickTextFallback;
            selTmpColor = SoulPickTextFallback;
            mechanism = "none";
            try
            {
                Type buyType = AccessTools.TypeByName("SoulShopOmniUIBuyButton");
                if (buyType == null)
                {
                    mechanism = "noBuyType";
                    return false;
                }

                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(buyType);
                Component best = null;
                int bestScore = -1;
                for (int i = 0; i < all.Length; i++)
                {
                    var mb = all[i] as Component;
                    if (mb == null || mb.gameObject == null || !mb.gameObject.scene.IsValid())
                        continue;
                    if (!mb.gameObject.activeInHierarchy)
                        continue;
                    string p = BuildPath(mb.transform);
                    if (p.IndexOf("TL_", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    if (p.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    int score = 10;
                    TMP_Text label = mb.GetComponentInChildren<TMP_Text>(true);
                    string labelTxt = label != null ? (label.text ?? "") : "";
                    if (labelTxt.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0
                        || labelTxt.IndexOf("BUY", StringComparison.OrdinalIgnoreCase) >= 0
                        || labelTxt.IndexOf("Upgrade", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 40;
                    if (mb.gameObject.activeInHierarchy)
                        score += 20;
                    if (p.IndexOf("ChooseYourClass", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 10;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = mb;
                    }
                }

                if (best == null)
                {
                    mechanism = "noLiveBuy";
                    return false;
                }

                Transform sel = best.transform.Find("Button Selected");
                Transform unsel = best.transform.Find("Button Unselected");
                TMP_Text tmp = best.GetComponentInChildren<TMP_Text>(true);
                if (tmp == null)
                {
                    mechanism = "noTmp";
                    return false;
                }

                bool haveUnsel = false;
                bool haveSel = false;

                // Sample currently-visible state first.
                bool selActive = sel != null && sel.gameObject.activeSelf;
                bool unselActive = unsel != null && unsel.gameObject.activeSelf;
                if (selActive && !unselActive)
                {
                    selTmpColor = new Color(tmp.color.r, tmp.color.g, tmp.color.b, 1f);
                    haveSel = true;
                }
                else if (unselActive && !selActive)
                {
                    unselTmpColor = new Color(tmp.color.r, tmp.color.g, tmp.color.b, 1f);
                    haveUnsel = true;
                    if (unsel != null)
                    {
                        Image uImg = unsel.GetComponent<Image>();
                        if (uImg != null && uImg.color.a > 0.1f)
                            unselImgColor = new Color(uImg.color.r, uImg.color.g, uImg.color.b, 1f);
                    }
                }

                // Toggle plates to capture the missing state (restore afterwards). Prefer OnSelect/OnDeselect.
                bool toggled = false;
                bool restoredSel = selActive;
                bool restoredUnsel = unselActive;
                try
                {
                    Type omniType = AccessTools.TypeByName("OmniUIButton");
                    Component omniComp = omniType != null ? best.GetComponent(omniType) : best;
                    if (!haveUnsel)
                    {
                        MethodInfo onDesel = omniType != null
                            ? (AccessTools.Method(omniType, "OnDeselect", new[] { typeof(BaseEventData) })
                               ?? AccessTools.Method(omniType, "OnDeselect"))
                            : null;
                        if (onDesel != null && omniComp != null)
                        {
                            ParameterInfo[] ps = onDesel.GetParameters();
                            onDesel.Invoke(omniComp, ps.Length == 1 ? new object[] { null } : new object[0]);
                            toggled = true;
                        }
                        else if (sel != null && unsel != null)
                        {
                            sel.gameObject.SetActive(false);
                            unsel.gameObject.SetActive(true);
                            toggled = true;
                        }
                        try { tmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                        unselTmpColor = new Color(tmp.color.r, tmp.color.g, tmp.color.b, 1f);
                        haveUnsel = true;
                        if (unsel != null)
                        {
                            Image uImg = unsel.GetComponent<Image>();
                            if (uImg != null && uImg.color.a > 0.1f)
                                unselImgColor = new Color(uImg.color.r, uImg.color.g, uImg.color.b, 1f);
                        }
                    }

                    if (!haveSel)
                    {
                        MethodInfo onSel = omniType != null
                            ? (AccessTools.Method(omniType, "OnSelect", new[] { typeof(BaseEventData) })
                               ?? AccessTools.Method(omniType, "OnSelect"))
                            : null;
                        if (onSel != null && omniComp != null)
                        {
                            ParameterInfo[] ps = onSel.GetParameters();
                            onSel.Invoke(omniComp, ps.Length == 1 ? new object[] { null } : new object[0]);
                            toggled = true;
                        }
                        else if (sel != null && unsel != null)
                        {
                            unsel.gameObject.SetActive(false);
                            sel.gameObject.SetActive(true);
                            toggled = true;
                        }
                        try { tmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                        selTmpColor = new Color(tmp.color.r, tmp.color.g, tmp.color.b, 1f);
                        haveSel = true;
                    }
                }
                finally
                {
                    if (toggled)
                    {
                        try
                        {
                            if (sel != null) sel.gameObject.SetActive(restoredSel);
                            if (unsel != null) unsel.gameObject.SetActive(restoredUnsel);
                            // Prefer leaving deselected (shop idle).
                            Type omniType = AccessTools.TypeByName("OmniUIButton");
                            Component omniComp = omniType != null ? best.GetComponent(omniType) : best;
                            MethodInfo onDesel = omniType != null
                                ? (AccessTools.Method(omniType, "OnDeselect", new[] { typeof(BaseEventData) })
                                   ?? AccessTools.Method(omniType, "OnDeselect"))
                                : null;
                            if (onDesel != null && omniComp != null && !restoredSel)
                            {
                                ParameterInfo[] ps = onDesel.GetParameters();
                                onDesel.Invoke(omniComp, ps.Length == 1 ? new object[] { null } : new object[0]);
                            }
                        }
                        catch { /* restore best-effort */ }
                    }
                }

                if (!haveUnsel || !haveSel)
                {
                    mechanism = "partial:" + (haveUnsel ? "unsel" : "") + (haveSel ? "sel" : "");
                    return haveUnsel || haveSel;
                }

                // Prefer faceColor when vertex color is near-white but face is dark (Soul idle).
                TryPreferFaceColorIfDarker(best, ref unselTmpColor, ref selTmpColor);

                // 1.0.80: do NOT promote near-white to "light unsel" — OmniUI mainly swaps plates;
                // Soul Buy/SELECT text stays dark on the tan plate. Reject cream/white idle.
                if (IsNearWhiteText(unselTmpColor) && !IsNearWhiteText(selTmpColor))
                {
                    unselTmpColor = selTmpColor;
                    mechanism = (toggled ? "OmniUIButton.OnSelect/OnDeselect+TMP.color" : "liveVisibleState+TMP.color")
                        + "+unselFromSel(rejectWhite)";
                    return true;
                }

                float unselLum = 0.299f * unselTmpColor.r + 0.587f * unselTmpColor.g + 0.114f * unselTmpColor.b;
                float selLum = 0.299f * selTmpColor.r + 0.587f * selTmpColor.g + 0.114f * selTmpColor.b;
                // Only swap when the lighter side is NOT near-white cream (false idle).
                if (unselLum < selLum && !IsNearWhiteText(selTmpColor))
                {
                    Color tmpC = unselTmpColor;
                    unselTmpColor = selTmpColor;
                    selTmpColor = tmpC;
                    mechanism = "OmniUIButton.plateToggle+TMP.color(swappedLum)";
                }
                else
                {
                    mechanism = toggled
                        ? "OmniUIButton.OnSelect/OnDeselect+TMP.color"
                        : "liveVisibleState+TMP.color";
                }

                if (IsNearWhiteText(unselTmpColor))
                    unselTmpColor = NormalizeSoulPickIdleTextColor(unselTmpColor, selTmpColor);
                if (IsNearWhiteText(selTmpColor))
                    selTmpColor = SoulPickTextFallback;
                return true;
            }
            catch (Exception ex)
            {
                mechanism = "ex:" + ex.Message;
                return false;
            }
        }

        private static void TryPreferFaceColorIfDarker(Component best, ref Color unselTmpColor, ref Color selTmpColor)
        {
            if (best == null)
                return;
            try
            {
                TMP_Text tmp = best.GetComponentInChildren<TMP_Text>(true);
                if (tmp == null)
                    return;
                Color face = (Color)tmp.faceColor;
                float faceLum = 0.299f * face.r + 0.587f * face.g + 0.114f * face.b;
                if (IsNearWhiteText(unselTmpColor) && faceLum < 0.55f && face.a > 0.5f)
                    unselTmpColor = new Color(face.r, face.g, face.b, 1f);
                if (IsNearWhiteText(selTmpColor) && faceLum < 0.55f && face.a > 0.5f)
                    selTmpColor = new Color(face.r, face.g, face.b, 1f);
            }
            catch
            {
                // faceColor optional
            }
        }

        private static void ApplyTmpTextColor(TMP_Text tmp, Color c)
        {
            if (tmp == null)
                return;
            // TL-291: native Soul Buy uses tmp.color=dark + faceColor=white (soulTextMech
            // faceRGBA=(1,1,1,1)). Setting faceColor=c washed SDF glyphs ("too light").
            // O3: skip unchanged writes.
            if (!ColorsClose(tmp.color, c))
                tmp.color = c;
            try
            {
                if (!ColorsClose(tmp.faceColor, Color.white))
                    tmp.faceColor = Color.white;
            }
            catch { /* faceColor optional */ }
        }

        private static bool ColorsClose(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.001f
                && Mathf.Abs(a.g - b.g) < 0.001f
                && Mathf.Abs(a.b - b.b) < 0.001f
                && Mathf.Abs(a.a - b.a) < 0.001f;
        }



        /// <summary>
        /// Disable shop OmniUI scripts + localization translators on a cloned Buy/SELECT so
        /// PlayerCard does not NRE or revert text/visibility; keep Graphic / Button / TMP / layout.
        /// </summary>
        private static void NeutralizeClonedShopButton(GameObject root)
        {
            if (root == null)
                return;
            MonoBehaviour[] mbs = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < mbs.Length; i++)
            {
                MonoBehaviour mb = mbs[i];
                if (mb == null)
                    continue;
                if (mb is PlayerCardPickButtonHover)
                    continue;
                if (mb is Graphic || mb is Button || mb is TMP_Text
                    || mb is LayoutGroup || mb is LayoutElement || mb is ContentSizeFitter)
                    continue;
                // OmniUIButton / SoulShop* / Hut* / Localization — disable to avoid ParentEntry null or text reset.
                mb.enabled = false;
            }
        }

        /// <summary>
        /// 1.0.82: True when a prepared PICK Soul clone cache is ready for Instantiate-per-row.
        /// </summary>
        private static bool HasCachedPickButtonTemplate()
        {
            try
            {
                return _pickTplCacheBtn != null && !_pickTplCacheBtn.Equals(null);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 1.0.82 TL-121: Warm PICK chrome cache only when WindowManager exists AND a Buy/SELECT
        /// template is findable. Do <b>not</b> assume Soul Shop exists from Town SceneLoaded alone
        /// (multi-town screens unmapped; 1.0.81 found Buy with sceneValid=0 after Town before CreateEntries).
        /// Retried from LifecycleRunner / SceneLoaded probes; falls back to first PlayerCard rebuild.
        /// </summary>
        public static void TryWarmPickTemplateIfReady(string reason)
        {
            try
            {
                if (HasCachedPickButtonTemplate())
                    return;
                if (!IsWindowManagerPresent())
                    return;
                GameObject src = FindBuyOrSelectButtonTemplate();
                if (src == null)
                    return;
                EnsureCachedPickButtonTemplate(reason ?? "TryWarm", forceRefresh: false);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} TryWarmPickTemplate FAIL {ex.Message}");
            }
        }

        private static bool IsWindowManagerPresent()
        {
            try
            {
                Type wm = AccessTools.TypeByName("WindowManager");
                if (wm == null)
                    return false;
                // Static helper types still count as "present" for pipeline readiness.
                if (!typeof(UnityEngine.Object).IsAssignableFrom(wm))
                    return true;
                UnityEngine.Object[] objs = Resources.FindObjectsOfTypeAll(wm);
                return objs != null && objs.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 1.0.82: Build (once) a hidden DDOL prepared Soul Buy/SELECT clone with chrome applied.
        /// Subsequent rows Instantiate this clone — no per-row FindObjectsOfTypeAll / restyle.
        /// </summary>
        private static GameObject EnsureCachedPickButtonTemplate(string reason, bool forceRefresh)
        {
            try
            {
                if (!forceRefresh && HasCachedPickButtonTemplate())
                    return _pickTplCacheBtn;

                GameObject src = FindBuyOrSelectButtonTemplate();
                if (src == null)
                    return HasCachedPickButtonTemplate() ? _pickTplCacheBtn : null;

                // Tear down prior cache if refreshing.
                if (_pickTplCacheRoot != null)
                {
                    try { UnityEngine.Object.Destroy(_pickTplCacheRoot); }
                    catch { /* ignore */ }
                    _pickTplCacheRoot = null;
                    _pickTplCacheBtn = null;
                }

                var holder = new GameObject("TL_PickTplCache");
                holder.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(holder);
                holder.SetActive(false);

                GameObject btn = UnityEngine.Object.Instantiate(src, holder.transform, false);
                btn.name = "TL_PickBtn_SoulClone";
                btn.SetActive(true);
                ApplySoulShopPickChrome(btn, src);

                // Measure cell size once from source / prepared btn.
                float cellW = PickCellPrefWidth;
                float cellH = 59f;
                var tplRt = src.transform as RectTransform ?? src.GetComponent<RectTransform>();
                var tplLe = src.GetComponent<LayoutElement>();
                if (tplRt != null)
                {
                    if (tplRt.rect.width > 8f) cellW = tplRt.rect.width;
                    if (tplRt.rect.height > 8f) cellH = tplRt.rect.height;
                }
                if (tplLe != null)
                {
                    if (tplLe.preferredWidth > 8f) cellW = tplLe.preferredWidth;
                    if (tplLe.preferredHeight > 8f) cellH = tplLe.preferredHeight;
                }
                _pickTplCellW = Mathf.Clamp(cellW, PickCellMinWidth, 160f);
                _pickTplCellH = Mathf.Clamp(cellH, 28f, 68f);
                _pickTplCachePath = BuildPath(src.transform);
                _pickTplCacheRoot = holder;
                _pickTplCacheBtn = btn;

                return _pickTplCacheBtn;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} EnsureCachedPickButtonTemplate FAIL {ex.Message}");
                return HasCachedPickButtonTemplate() ? _pickTplCacheBtn : null;
            }
        }

        /// <summary>
        /// Prefer Preferential Treatment / Soul Shop Buy or SELECT OmniUI button asset.
        /// 1.0.72: strongly prefers live scene instances (<c>scene.IsValid()</c>, where
        /// <c>Initialize</c>/<c>OnDeselect</c> has run) and custom owned <c>SELECT</c> rows over
        /// uninitialized prefab assets.
        /// </summary>
        private static GameObject FindBuyOrSelectButtonTemplate()
        {
            try
            {
                // Prefer typed SoulShopOmniUIBuyButton when the assembly type exists.
                try
                {
                    Type buyType = AccessTools.TypeByName("SoulShopOmniUIBuyButton");
                    if (buyType != null)
                    {
                        UnityEngine.Object[] typed = Resources.FindObjectsOfTypeAll(buyType);
                        Transform bestTyped = null;
                        int bestTypedScore = -1;
                        for (int i = 0; i < typed.Length; i++)
                        {
                            var mb = typed[i] as Component;
                            if (mb == null || mb.gameObject == null)
                                continue;
                            Transform t = mb.transform;
                            string path = BuildPath(t);
                            if (path.IndexOf("TL_", StringComparison.OrdinalIgnoreCase) >= 0)
                                continue;
                            int score = 80;
                            // Prefer live scene/DDOL SoulShopOmniUI_Window(Clone) over uninitialized prefab asset.
                            if (t.gameObject.scene.IsValid())
                                score += 100;
                            if (path.IndexOf("SoulShopOmniUIEntry_", StringComparison.OrdinalIgnoreCase) >= 0
                                && t.gameObject.activeSelf)
                                score += 60;
                            if (path.IndexOf("ChooseYourClass", StringComparison.OrdinalIgnoreCase) >= 0
                                || path.IndexOf("Preferential", StringComparison.OrdinalIgnoreCase) >= 0)
                                score += 40;
                            if (path.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0)
                                score += 20;
                            Transform unsel = t.Find("Button Unselected");
                            Transform sel = t.Find("Button Selected");
                            if (unsel != null)
                                score += 15;
                            if (sel != null && !sel.gameObject.activeSelf)
                                score += 15;
                            if (score > bestTypedScore)
                            {
                                bestTypedScore = score;
                                bestTyped = t;
                            }
                        }
                        if (bestTyped != null)
                            return bestTyped.gameObject;
                    }
                }
                catch
                {
                    // fall through to name search
                }

                Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
                Transform best = null;
                int bestScore = -1;
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || t.gameObject == null)
                        continue;
                    string n = t.name ?? "";
                    string path = BuildPath(t);
                    if (path.IndexOf("TL_", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    int score = 0;
                    if (n.IndexOf("Buy Button", StringComparison.OrdinalIgnoreCase) >= 0)
                        score = 50;
                    else if (n.IndexOf("BuyButton", StringComparison.OrdinalIgnoreCase) >= 0)
                        score = 45;
                    else if (n.Equals("Buy", StringComparison.OrdinalIgnoreCase))
                        score = 40;
                    else if (n.IndexOf("SELECT", StringComparison.OrdinalIgnoreCase) >= 0
                        && n.IndexOf("TRAIT", StringComparison.OrdinalIgnoreCase) < 0)
                        score = 30;
                    else if (n.IndexOf("UPGRADE", StringComparison.OrdinalIgnoreCase) >= 0)
                        score = 25;
                    else
                        continue;

                    if (t.gameObject.scene.IsValid())
                        score += 80;
                    if (t.GetComponentInChildren<Image>(true) != null)
                        score += 10;
                    if (t.GetComponentInChildren<TMP_Text>(true) != null)
                        score += 5;
                    if (path.IndexOf("ChooseYourClass", StringComparison.OrdinalIgnoreCase) >= 0
                        || path.IndexOf("Preferential", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 40;
                    if (path.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 20;
                    if (path.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 8;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = t;
                    }
                }

                return best != null ? best.gameObject : null;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} FindBuyOrSelectButtonTemplate: {ex.Message}");
                return null;
            }
        }



        /// <summary>
        /// Stretch each split row to parent content width and rebuild its HLG only
        /// (avoid parent VLG canvas pass that resets anchors). <paramref name="label"/> = wrapFix / wrapFix2.
        /// </summary>
        private static void FixSplitRowWidths(
            Transform container,
            string label,
            int onlyRow = -1,
            Transform onlyWrap = null)
        {
            if (container == null)
                return;
            if (string.IsNullOrEmpty(label))
                label = "wrapFix";
            try
            {
                var contentRt = container as RectTransform ?? container.GetComponent<RectTransform>();
                float parentW = contentRt != null ? contentRt.rect.width : 0f;
                if (parentW < 1f)
                    parentW = 788f;

                for (int ci = 0; ci < container.childCount; ci++)
                {
                    Transform wrap = container.GetChild(ci);
                    if (wrap == null)
                        continue;
                    if (onlyWrap != null && !ReferenceEquals(wrap, onlyWrap))
                        continue;
                    string wrapName = wrap.name ?? "";
                    if (!wrapName.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        continue;
                    int row = ParseSplitRowIndex(wrapName);
                    if (onlyRow >= 0 && row != onlyRow)
                        continue;
                    var wrapRt = wrap as RectTransform ?? wrap.GetComponent<RectTransform>();
                    var wrapLe = wrap.GetComponent<LayoutElement>() ?? wrap.gameObject.AddComponent<LayoutElement>();
                    if (wrapRt == null)
                        continue;

                    // Prefer horizontal stretch under content.
                    wrapRt.anchorMin = new Vector2(0f, 1f);
                    wrapRt.anchorMax = new Vector2(1f, 1f);
                    wrapRt.pivot = new Vector2(0.5f, 1f);
                    wrapRt.offsetMin = new Vector2(0f, wrapRt.offsetMin.y);
                    wrapRt.offsetMax = new Vector2(0f, wrapRt.offsetMax.y);
                    wrapRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, parentW);

                    wrapLe.ignoreLayout = false;
                    wrapLe.minWidth = parentW;
                    wrapLe.preferredWidth = parentW;
                    wrapLe.flexibleWidth = 0f;

                    // Rebuild HLG on wrap only — full Canvas.ForceUpdateCanvases lets parent VLG
                    // reset anchors to point (0,1)-(0,1) and wipe width (1.0.57 failure).
                    LayoutRebuilder.ForceRebuildLayoutImmediate(wrapRt);
                    float w = wrapRt.rect.width;

                    // If still narrow (point-anchor regression mid-rebuild), force sizeDelta.x.
                    if (w < 8f)
                    {
                        Vector2 sd = wrapRt.sizeDelta;
                        sd.x = parentW;
                        wrapRt.sizeDelta = sd;
                        wrapRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, parentW);
                        LayoutRebuilder.ForceRebuildLayoutImmediate(wrapRt);
                        w = wrapRt.rect.width;
                    }

                    if (w < 8f)
                    {
                        Plugin.Log?.LogWarning(
                            $"{PlayerCardLogTag} {label} #{row} STILL_NARROW_AFTER_REAPPLY wrap.w={w:0.#} — " +
                            "HLG-wrap needs alternate (non-HLG right dock); stop stretch-only path");
                    }
                    else if (string.Equals(label, "wrapFix2", StringComparison.Ordinal) && w < parentW * 0.5f)
                    {
                        Plugin.Log?.LogWarning(
                            $"{PlayerCardLogTag} {label} #{row} WRAP_ASSERT_FAIL wrap.w={w:0.#} " +
                            $"< contentW*0.5={parentW * 0.5f:0.#}");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} {label} FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.72: re-clamp Empty5 pads from config + top Cat20, removing any E5top/E5bot
        /// spacer GOs when preLinePad/postLinePad is 0. Line color via ApplyProductDividerColor.
        /// </summary>
        private static void ClampInterEntrySpacerHeights(Transform container)
        {
            if (container == null)
                return;
            try
            {
                float pre = PlayerCardUiConfig.PreLinePad;
                float post = PlayerCardUiConfig.PostLinePad;
                for (int i = container.childCount - 1; i >= 0; i--)
                {
                    Transform ch = container.GetChild(i);
                    if (ch == null)
                        continue;
                    string name = ch.name ?? "";
                    if (name.StartsWith(GapSpacerPrefix + "E5line_", StringComparison.Ordinal))
                        continue;

                    float h = -1f;
                    if (name.StartsWith(GapSpacerPrefix + "E5top_", StringComparison.Ordinal))
                    {
                        if (pre <= 0f)
                        {
                            UnityEngine.Object.DestroyImmediate(ch.gameObject);
                            continue;
                        }
                        h = pre;
                    }
                    else if (name.StartsWith(GapSpacerPrefix + "E5bot_", StringComparison.Ordinal))
                    {
                        if (post <= 0f)
                        {
                            UnityEngine.Object.DestroyImmediate(ch.gameObject);
                            continue;
                        }
                        h = post;
                    }
                    else if (name == TopSpacerName || name.StartsWith(TopSpacerName, StringComparison.Ordinal)
                        || name == BottomSpacerName || name.StartsWith(BottomSpacerName, StringComparison.Ordinal))
                        h = TopCategoryGapHeight;
                    else
                        continue;

                    ForceFixedSpacerRectHeight(ch.gameObject, h);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} spacerClamp FAIL {ex.Message}");
            }
        }







        private static Transform FindTraitIconTransform(Transform entry)
        {
            if (entry == null)
                return null;
            try
            {
                Component entryMb = entry.GetComponent("PlayerCardRightPageEntry");
                if (entryMb != null)
                {
                    FieldInfo iconF = AccessTools.Field(entryMb.GetType(), "m_icon");
                    if (iconF != null)
                    {
                        object v = iconF.GetValue(entryMb);
                        if (v is Component comp && comp != null)
                            return comp.transform;
                        if (v is GameObject go && go != null)
                            return go.transform;
                    }
                }
            }
            catch
            {
                // fall through
            }

            Image[] imgs = entry.GetComponentsInChildren<Image>(true);
            Transform best = null;
            for (int i = 0; i < imgs.Length; i++)
            {
                if (imgs[i] == null)
                    continue;
                string n = imgs[i].gameObject.name ?? "";
                if (n.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Trait", StringComparison.OrdinalIgnoreCase) >= 0)
                    return imgs[i].transform;
                if (best == null)
                    best = imgs[i].transform;
            }
            return best;
        }






        private static Transform FindChildNamed(Transform parent, string name)
        {
            if (parent == null || string.IsNullOrEmpty(name))
                return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform ch = parent.GetChild(i);
                if (ch != null && ch.name == name)
                    return ch;
            }
            return null;
        }







        private static bool IsTraitEntryGo(GameObject go)
        {
            if (go == null)
                return false;
            string n = go.name ?? "";
            if (n.StartsWith(TraitClonePrefix, StringComparison.Ordinal)
                || n.StartsWith(DupPrefix, StringComparison.Ordinal)
                || n == TraitOnlyMarkerName)
                return false;
            // Live name from 1.0.45 dump: "Trait Entry"
            if (n.IndexOf("Trait Entry", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.IndexOf("TraitEntry", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            // Avoid "Traits Category"
            if (n.IndexOf("Trait", StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("Category", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Entry", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        private static bool ContainerIsTraitClonesOnly(Transform container)
        {
            if (container == null)
                return false;
            int clones = 0;
            for (int i = 0; i < container.childCount; i++)
            {
                Transform ch = container.GetChild(i);
                if (ch == null)
                    continue;
                string n = ch.name ?? "";
                if (n == TraitOnlyMarkerName || n == DivisionLineSpacerName)
                    continue;
                if (n.StartsWith(GapSpacerPrefix, StringComparison.Ordinal))
                    continue;
                if (n.IndexOf("Division Line", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (n.StartsWith(TraitClonePrefix, StringComparison.Ordinal)
                    || n.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                {
                    clones++;
                    continue;
                }

                return false;
            }

            return clones > 0;
        }

        private static void EnsureLayoutParticipates(GameObject go)
        {
            if (go == null)
                return;
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le != null)
                le.ignoreLayout = false;
        }


        private static string SummarizeEntryTitle(Transform root)
        {
            if (root == null)
                return "?";
            TMP_Text[] tmps = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                TMP_Text tmp = tmps[i];
                if (tmp == null)
                    continue;
                string tn = tmp.gameObject.name ?? "";
                if (tn.IndexOf("Title", StringComparison.OrdinalIgnoreCase) < 0
                    && tn.IndexOf("Name", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                string text = SanitizeRichText(tmp.text ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(text))
                    return Trim(text, 40);
            }

            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] == null)
                    continue;
                string text = SanitizeRichText(tmps[i].text ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(text))
                    return Trim(text, 40);
            }

            return root.name ?? "?";
        }

        private static bool IsSpecialOrBlankTraitEntry(Transform root)
        {
            if (root == null)
                return true;
            string title = SummarizeEntryTitle(root) ?? "";
            string plain = SanitizeRichText(title).Trim();
            if (string.IsNullOrEmpty(plain))
                return true;
            if (plain.IndexOf("(SPECIAL)", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (plain.IndexOf("GUARDIAN SHIELD", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (plain.IndexOf("SPECIAL", StringComparison.OrdinalIgnoreCase) >= 0
                && plain.IndexOf("GUARD", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }


        /// <summary>
        /// PlayerCard rebuild rows (catalog order — not shuffled).
        /// 1.0.88 (TL-147): <b>None</b>, <b>Random</b>, then TraitCatalog heir-spawnable list
        /// (Rarity∈{1,2,3}; Antique product-excluded; expect ~60 traits + 2 sentinels).
        /// Cap via <see cref="TraitCloneTargetCount"/> &gt; 0 still supported for future diag only.
        /// </summary>
        private static List<TraitPickerOption> PickAllSelectableTraitsForRebuild()
        {
            // Prefer shared picker catalog (None, Random, …traits…).
            IReadOnlyList<TraitPickerOption> opts = TraitPickerCatalog.GetPickerOptions();
            var result = new List<TraitPickerOption>(opts != null ? opts.Count : 98);
            int catalogSelectable = 0;
            if (opts != null)
            {
                for (int i = 0; i < opts.Count; i++)
                {
                    TraitPickerOption o = opts[i];
                    result.Add(o);
                    if (o.Kind == TraitPickerKind.Trait)
                        catalogSelectable++;
                }
            }

            if (result.Count == 0)
            {
                result.Add(TraitPickerOption.ForNone());
                result.Add(TraitPickerOption.ForRandom());
            }

            return result;
        }



        /// <summary>
        /// Paint one Trait Entry clone via entry fields m_titleText / m_descriptionText / m_icon
        /// (no TraitType on component — UpdateCard only refreshes slot). Sidecart re-applies after wipe.
        /// 1.0.88: also paints None/Random sentinel rows (Kind + sprite-name icons).
        /// </summary>
        private static void PaintTraitEntryRow(GameObject clone, TraitPickerOption opt)
        {
            if (clone == null)
                return;

            TraitType trait = opt.Kind == TraitPickerKind.Trait ? opt.Trait : TraitType.None;

            string expectTitle = SanitizeRichText(opt.DisplayName).Trim();
            string expectDesc = SanitizeRichText(opt.GetDescription()).Trim();
            if (opt.Kind == TraitPickerKind.Trait)
                expectDesc = TraitCatalog.FormatPickerDescription(expectDesc, opt.Trait);
            string iconName = opt.GetIconSpriteName();
            int id = clone.GetInstanceID();
            CloneTraitById[id] = trait;
            CloneKindById[id] = opt.Kind;
            CloneTitleById[id] = expectTitle;
            CloneDescById[id] = expectDesc;
            if (!string.IsNullOrEmpty(iconName))
                CloneIconNameById[id] = iconName;
            else
                CloneIconNameById.Remove(id);

            Component entry = FindPlayerCardEntryComponent(clone);
            bool iconPainted = false;
            if (entry != null)
            {
                iconPainted = PaintEntryFields(entry, expectTitle, expectDesc, trait, null);
                PaintTraitEntryClone(clone.transform, expectTitle, expectDesc);
            }
            else
            {
                PaintTraitEntryClone(clone.transform, expectTitle, expectDesc);
            }

            if (!iconPainted)
                TryPaintOptionIcon(clone.transform, opt);
        }

        private static bool TryPaintOptionIcon(Transform root, TraitPickerOption opt)
        {
            if (opt.Kind == TraitPickerKind.Trait)
                return TryPaintTraitIcon(root, opt.Trait);

            Sprite sprite = TryGetSentinelSprite(opt);
            if (sprite == null)
                return false;
            return TryAssignSpriteToEntryIcon(root, sprite);
        }

        private static Sprite TryGetSentinelSprite(TraitPickerOption opt)
        {
            string name = opt.GetIconSpriteName();
            if (string.IsNullOrEmpty(name))
                return null;

            // None: prefer IconLibrary.GetSkillTreeLockedIcon (sprite often Skilltree_Locked_Icon).
            if (opt.Kind == TraitPickerKind.None)
            {
                try
                {
                    Sprite locked = IconLibrary.GetSkillTreeLockedIcon();
                    if (locked != null)
                        return locked;
                }
                catch
                {
                    // fall through to name lookup
                }
            }

            return TryGetSpriteByName(name);
        }

        private static Sprite TryGetSpriteByName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            try
            {
                Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
                if (all == null)
                    return null;
                for (int i = 0; i < all.Length; i++)
                {
                    Sprite s = all[i];
                    if (s == null || string.IsNullOrEmpty(s.name))
                        continue;
                    if (string.Equals(s.name, name, StringComparison.OrdinalIgnoreCase))
                        return s;
                }
            }
            catch
            {
                // optional
            }

            return null;
        }

        private static bool TryAssignSpriteToEntryIcon(Transform root, Sprite sprite)
        {
            if (root == null || sprite == null)
                return false;
            try
            {
                Component entry = FindPlayerCardEntryComponent(root.gameObject);
                if (entry != null)
                {
                    FieldInfo iconF = AccessTools.Field(entry.GetType(), "m_icon");
                    if (iconF != null)
                    {
                        var img = iconF.GetValue(entry) as Image;
                        if (img != null)
                        {
                            img.sprite = sprite;
                            img.enabled = true;
                            return true;
                        }
                    }
                }

                Image[] images = root.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    Image img = images[i];
                    if (img == null)
                        continue;
                    string n = img.gameObject.name ?? "";
                    if (n.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("Sprite", StringComparison.OrdinalIgnoreCase) < 0
                        && !string.Equals(n, "Sprite", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (n.IndexOf("BG", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Lock", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    img.sprite = sprite;
                    img.enabled = true;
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
        /// Set m_titleText / m_descriptionText / m_icon on PlayerCardRightPageEntry directly.
        /// Returns true when m_icon.sprite was assigned.
        /// </summary>
        private static bool PaintEntryFields(
            Component entry,
            string title,
            string desc,
            TraitType trait,
            StringBuilder log)
        {
            if (entry == null)
                return false;
            bool iconOk = false;
            try
            {
                Type t = entry.GetType();
                FieldInfo titleF = AccessTools.Field(t, "m_titleText");
                FieldInfo descF = AccessTools.Field(t, "m_descriptionText");
                FieldInfo iconF = AccessTools.Field(t, "m_icon");

                if (titleF != null)
                {
                    var tmp = titleF.GetValue(entry) as TMP_Text;
                    ActivateIfInactive(tmp);
                    if (tmp != null && !string.IsNullOrEmpty(title))
                    {
                        tmp.text = title;
                        try { tmp.ForceMeshUpdate(true); } catch { /* TMP API */ }
                        tmp.enabled = true;
                        if (log != null)
                            log.Append(" m_titleText");
                    }
                }

                if (descF != null)
                {
                    var tmp = descF.GetValue(entry) as TMP_Text;
                    ActivateIfInactive(tmp);
                    if (tmp != null)
                    {
                        tmp.text = !string.IsNullOrEmpty(desc) ? desc : (title ?? "");
                        try { tmp.ForceMeshUpdate(true); } catch { /* TMP API */ }
                        tmp.enabled = true;
                        if (log != null)
                            log.Append(" m_descriptionText");
                    }
                }

                if (iconF != null)
                {
                    var img = iconF.GetValue(entry) as Image;
                    ActivateIfInactive(img);
                    if (trait != TraitType.None)
                    {
                        Sprite sprite = TryGetTraitSprite(trait);
                        if (img != null && sprite != null)
                        {
                            img.sprite = sprite;
                            img.enabled = true;
                            iconOk = true;
                            if (log != null)
                                log.Append(" m_icon=").Append(sprite.name);
                        }
                        else if (log != null)
                        {
                            log.Append(" m_iconFail")
                                .Append(img == null ? ":noImage" : "")
                                .Append(sprite == null ? ":noSprite" : "");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (log != null)
                    log.Append(" paintFieldsEx=").Append(ex.Message);
            }

            return iconOk;
        }

        private static void ActivateIfInactive(Component component)
        {
            if (component == null || component.gameObject == null)
                return;
            if (!component.gameObject.activeSelf)
                component.gameObject.SetActive(true);
        }

        /// <summary>
        /// 1.0.170: once after the paint template is created, turn on the icon parent,
        /// title, and description if they are inactive. Rows still instantiate from this template.
        /// </summary>
        private static void ActivatePaintTemplateFields(GameObject paintTemplate)
        {
            if (paintTemplate == null)
                return;

            Component entry = FindPlayerCardEntryComponent(paintTemplate);
            if (entry == null)
                return;

            try
            {
                Type t = entry.GetType();
                FieldInfo titleF = AccessTools.Field(t, "m_titleText");
                FieldInfo descF = AccessTools.Field(t, "m_descriptionText");
                FieldInfo iconF = AccessTools.Field(t, "m_icon");

                if (titleF != null)
                    ActivateIfInactive(titleF.GetValue(entry) as Component);
                if (descF != null)
                    ActivateIfInactive(descF.GetValue(entry) as Component);
                if (iconF != null)
                {
                    var icon = iconF.GetValue(entry) as Component;
                    if (icon != null && icon.transform != null && icon.transform.parent != null)
                    {
                        GameObject parent = icon.transform.parent.gameObject;
                        if (parent != null && !parent.activeSelf)
                            parent.SetActive(true);
                    }
                }
            }
            catch
            {
                // Template activation is best-effort. Per-row paint still activates fields.
            }
        }


        private static void ReapplyCloneVisualAfterUpdateCard(Component entry)
        {
            if (entry == null || entry.gameObject == null)
                return;
            int id = entry.gameObject.GetInstanceID();
            TraitPickerKind kind;
            bool hasKind = CloneKindById.TryGetValue(id, out kind);
            TraitType trait;
            CloneTraitById.TryGetValue(id, out trait);

            if (hasKind && kind == TraitPickerKind.Trait && trait != TraitType.None)
            {
                string title = CloneTitleById.ContainsKey(id)
                    ? CloneTitleById[id]
                    : SanitizeRichText(TraitCatalog.GetDisplayName(trait)).Trim();
                string desc = CloneDescById.ContainsKey(id)
                    ? CloneDescById[id]
                    : TraitCatalog.FormatPickerDescription(
                        SanitizeRichText(TraitCatalog.GetDescription(trait)).Trim(), trait);
                PaintEntryFields(entry, title, desc, trait, null);
                PaintTraitEntryClone(entry.transform, title, desc);
                TryPaintTraitIcon(entry.transform, trait);
                return;
            }

            // Legacy path: concrete trait without Kind map.
            if ((!hasKind || kind == TraitPickerKind.Trait)
                && CloneTraitById.TryGetValue(id, out trait) && trait != TraitType.None)
            {
                string title = CloneTitleById.ContainsKey(id)
                    ? CloneTitleById[id]
                    : SanitizeRichText(TraitCatalog.GetDisplayName(trait)).Trim();
                string desc = CloneDescById.ContainsKey(id)
                    ? CloneDescById[id]
                    : TraitCatalog.FormatPickerDescription(
                        SanitizeRichText(TraitCatalog.GetDescription(trait)).Trim(), trait);
                PaintEntryFields(entry, title, desc, trait, null);
                PaintTraitEntryClone(entry.transform, title, desc);
                TryPaintTraitIcon(entry.transform, trait);
                return;
            }

            string frozenTitle;
            string frozenDesc;
            if (CloneTitleById.TryGetValue(id, out frozenTitle))
            {
                CloneDescById.TryGetValue(id, out frozenDesc);
                PaintEntryFields(entry, frozenTitle, frozenDesc ?? string.Empty, TraitType.None, null);
                PaintTraitEntryClone(entry.transform, frozenTitle, frozenDesc ?? string.Empty);
                string iconName;
                if (CloneIconNameById.TryGetValue(id, out iconName))
                {
                    Sprite spr = TryGetSpriteByName(iconName);
                    if (spr == null && hasKind && kind == TraitPickerKind.None)
                    {
                        try { spr = IconLibrary.GetSkillTreeLockedIcon(); }
                        catch { /* ignore */ }
                    }
                    if (spr != null)
                        TryAssignSpriteToEntryIcon(entry.transform, spr);
                }
            }
        }

        private static Component FindPlayerCardEntryComponent(GameObject go)
        {
            if (go == null)
                return null;
            Component[] comps = go.GetComponents<Component>();
            for (int i = 0; i < comps.Length; i++)
            {
                Component c = comps[i];
                if (c == null)
                    continue;
                string tn = c.GetType().Name ?? "";
                if (tn.IndexOf("PlayerCardRightPageEntry", StringComparison.Ordinal) >= 0
                    || tn.IndexOf("PlayerCard", StringComparison.OrdinalIgnoreCase) >= 0
                        && tn.IndexOf("Entry", StringComparison.OrdinalIgnoreCase) >= 0)
                    return c;
            }

            return go.GetComponent("PlayerCardRightPageEntry") as Component;
        }







        private static void PaintTraitEntryClone(Transform root, string title, string desc)
        {
            if (root == null)
                return;

            TMP_Text titleTmp = null;
            TMP_Text descTmp = null;
            TMP_Text[] tmps = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                TMP_Text tmp = tmps[i];
                if (tmp == null)
                    continue;
                string tn = tmp.gameObject.name ?? "";
                if (titleTmp == null
                    && (tn.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0))
                    titleTmp = tmp;
                else if (descTmp == null
                    && (tn.IndexOf("Desc", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Flavor", StringComparison.OrdinalIgnoreCase) >= 0))
                    descTmp = tmp;
            }

            // Fallback: longest TMP as desc, shortest non-empty as title among first few.
            if (titleTmp == null || descTmp == null)
            {
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text tmp = tmps[i];
                    if (tmp == null || string.IsNullOrEmpty(tmp.text))
                        continue;
                    if (titleTmp == null)
                        titleTmp = tmp;
                    else if (descTmp == null && tmp != titleTmp)
                        descTmp = tmp;
                }
            }

            if (titleTmp != null && !string.IsNullOrEmpty(title))
            {
                titleTmp.text = title;
                try { titleTmp.ForceMeshUpdate(true); } catch { /* TMP API variance */ }
                titleTmp.enabled = true;
            }

            if (descTmp != null)
            {
                if (!string.IsNullOrEmpty(desc))
                    descTmp.text = desc;
                else if (!string.IsNullOrEmpty(title))
                    descTmp.text = title;
                try { descTmp.ForceMeshUpdate(true); } catch { /* TMP API variance */ }
                descTmp.enabled = true;
            }

            // Overwrite title-like TMPs that still show the template trait.
            if (!string.IsNullOrEmpty(title))
            {
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text tmp = tmps[i];
                    if (tmp == null)
                        continue;
                    string cur = SanitizeRichText(tmp.text ?? "").Trim();
                    if (cur.Length == 0)
                        continue;
                    string tn = tmp.gameObject.name ?? "";
                    if (tn.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0
                        || tn.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!TitlesMatch(cur, SanitizeRichText(title).Trim()))
                        {
                            tmp.text = title;
                            try { tmp.ForceMeshUpdate(true); } catch { /* ignore */ }
                        }
                    }
                }
            }
        }

        private static bool TryPaintTraitIcon(Transform root, TraitType trait)
        {
            if (root == null || trait == TraitType.None)
                return false;
            try
            {
                Sprite sprite = TryGetTraitSprite(trait);
                if (sprite == null)
                    return false;

                // Prefer entry.m_icon when present.
                Component entry = FindPlayerCardEntryComponent(root.gameObject);
                if (entry != null)
                {
                    FieldInfo iconF = AccessTools.Field(entry.GetType(), "m_icon");
                    if (iconF != null)
                    {
                        var img = iconF.GetValue(entry) as Image;
                        if (img != null)
                        {
                            img.sprite = sprite;
                            img.enabled = true;
                            return true;
                        }
                    }
                }

                Image[] images = root.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    Image img = images[i];
                    if (img == null)
                        continue;
                    string n = img.gameObject.name ?? "";
                    if (n.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("Sprite", StringComparison.OrdinalIgnoreCase) < 0
                        && !string.Equals(n, "Sprite", StringComparison.OrdinalIgnoreCase))
                        continue;
                    // Skip full-bleed backgrounds / frames.
                    if (n.IndexOf("BG", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Background", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Lock", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    img.sprite = sprite;
                    img.enabled = true;
                    return true;
                }
            }
            catch
            {
                // icon optional
            }

            return false;
        }

        private static Sprite TryGetTraitSprite(TraitType trait)
        {
            if (trait == TraitType.None)
                return null;

            // Preferred: IconLibrary.GetTraitIcon (same path as Soul Shop trait-icon seed).
            try
            {
                Sprite fromLib = IconLibrary.GetTraitIcon(trait);
                if (fromLib != null)
                    return fromLib;
            }
            catch
            {
                // method may be missing on some builds — fall through
            }

            try
            {
                // Reflective fallback if GetTraitIcon signature differs.
                MethodInfo mi = AccessTools.Method(typeof(IconLibrary), "GetTraitIcon", new[] { typeof(TraitType) });
                if (mi != null)
                {
                    var sp = mi.Invoke(null, new object[] { trait }) as Sprite;
                    if (sp != null)
                        return sp;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                TraitData data = TraitLibrary.GetTraitData(trait);
                if (data == null)
                    return null;
                FieldInfo[] fields = data.GetType().GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo f = fields[i];
                    if (f == null)
                        continue;
                    if (typeof(Sprite).IsAssignableFrom(f.FieldType))
                    {
                        var sp = f.GetValue(data) as Sprite;
                        if (sp != null)
                            return sp;
                    }

                    string fn = f.Name ?? "";
                    if (fn.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) < 0
                        && fn.IndexOf("Sprite", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    object val = f.GetValue(data);
                    if (val is Sprite s)
                        return s;
                    if (val is UnityEngine.Object uo && uo != null)
                    {
                        var asSprite = uo as Sprite;
                        if (asSprite != null)
                            return asSprite;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static bool TitlesMatch(string shown, string expect)
        {
            if (string.IsNullOrEmpty(expect))
                return false;
            if (string.IsNullOrEmpty(shown))
                return false;
            string a = shown.Trim();
            string b = expect.Trim();
            if (a.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (b.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 && a.Length >= 3)
                return true;
            // Title lines often look like "NAME • GOLD +55%" — compare first token.
            string a0 = FirstTitleToken(a);
            string b0 = FirstTitleToken(b);
            return !string.IsNullOrEmpty(a0) && !string.IsNullOrEmpty(b0)
                && string.Equals(a0, b0, StringComparison.OrdinalIgnoreCase);
        }

        private static string FirstTitleToken(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            int cut = s.IndexOfAny(new[] { '•', '|', '-', '\n' });
            string tok = cut > 0 ? s.Substring(0, cut) : s;
            return tok.Trim();
        }




        /// <summary>
        /// Enable/add Mask or RectMask2D on RightPage ScrollRect viewport so trait rows
        /// clip to the parchment bounds (1.0.49: rows drew outside). Prefer RectMask2D;
        /// also enable Mask when an Image graphic is present.
        /// </summary>
        private static void EnsureRightPageViewportClip(Transform from)
        {
            if (from == null)
                return;
            try
            {
                ScrollRect sr = FindRightPageScrollRect(from);
                if (sr == null)
                {
                    return;
                }

                // barDump showed viewport=ScrollRect — often the SR GO itself is the viewport.
                RectTransform viewRt = sr.viewport != null
                    ? sr.viewport
                    : sr.GetComponent<RectTransform>();
                if (viewRt == null)
                {
                    return;
                }

                GameObject viewGo = viewRt.gameObject;
                var rectMask = viewGo.GetComponent<RectMask2D>();
                if (rectMask == null)
                    rectMask = viewGo.AddComponent<RectMask2D>();
                if (rectMask != null)
                    rectMask.enabled = true;

                var mask = viewGo.GetComponent<Mask>();
                var img = viewGo.GetComponent<Image>();
                if (img == null)
                {
                    // Graphic for Mask + native ScrollRect drag (1.0.55: must raycast).
                    img = viewGo.AddComponent<Image>();
                    img.color = new Color(1f, 1f, 1f, 0.002f);
                }

                if (mask == null && img != null)
                    mask = viewGo.AddComponent<Mask>();
                if (mask != null)
                {
                    mask.enabled = true;
                    mask.showMaskGraphic = false;
                }

                // Soft-clip alpha tiny but non-zero for Mask sampling.
                if (img != null && img.color.a < 0.001f)
                {
                    Color c = img.color;
                    c.a = 0.002f;
                    img.color = c;
                }

                // 1.0.55: viewport must receive pointer so ScrollRect gets native drag.
                // 1.0.54 forced raycastTarget=false here — that blocked empty-area drag.
                if (img != null)
                {
                    img.enabled = true;
                    img.raycastTarget = true;
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} viewportClip failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Find <c>RightPage/ScrollRect</c> and set
        /// <see cref="ScrollRect.verticalScrollbarVisibility"/> =
        /// <see cref="ScrollRect.ScrollbarVisibility.Permanent"/> (RL2 — not AutoEnable).
        /// </summary>
        private static void EnsureRightPageScrollPermanent(Transform from)
        {
            if (from == null)
                return;

            try
            {
                ScrollRect sr = FindRightPageScrollRect(from);
                if (sr == null)
                    return;

                // RL2 enum: Permanent / AutoHide / AutoHideAndExpandRect — never AutoEnable.
                if (sr.verticalScrollbarVisibility != ScrollRect.ScrollbarVisibility.Permanent)
                    sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
                if (!sr.enabled)
                    sr.enabled = true;
                if (!sr.vertical)
                    sr.vertical = true;
                // Keep parchment clip healthy on every Permanent pass.
                EnsureRightPageViewportClip(sr.transform);
                // 1.0.66 / TL-12: raise bar above entry list so it receives clicks.
                RaiseScrollbarInFront(sr);

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} ScrollRect Permanent failed: {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.66 / TL-12: RightPage/Scrollbar is a sibling of ScrollRect; later siblings draw
        /// and receive raycasts on top. Raise bar last, enable graphics + raycast + handle.
        /// </summary>
        private static void RaiseScrollbarInFront(ScrollRect sr)
        {
            if (sr == null || sr.verticalScrollbar == null)
                return;
            try
            {
                Scrollbar bar = sr.verticalScrollbar;
                GameObject barGo = bar.gameObject;
                Transform barT = bar.transform;
                Transform parent = barT.parent;
                int sibBefore = barT.GetSiblingIndex();
                int childCount = parent != null ? parent.childCount : -1;

                if (parent != null)
                    barT.SetAsLastSibling();

                if (!barGo.activeSelf)
                    barGo.SetActive(true);
                bar.enabled = true;
                bar.interactable = true;

                Image barImg = bar.GetComponent<Image>()
                    ?? (bar.targetGraphic as Image)
                    ?? bar.GetComponentInChildren<Image>(true);
                if (barImg != null)
                {
                    barImg.enabled = true;
                    barImg.raycastTarget = true;
                    if (barImg.color.a < 0.05f)
                    {
                        Color c = barImg.color;
                        c.a = 1f;
                        barImg.color = c;
                    }
                }

                if (bar.handleRect != null)
                {
                    if (!bar.handleRect.gameObject.activeSelf)
                        bar.handleRect.gameObject.SetActive(true);
                    Image handleImg = bar.handleRect.GetComponent<Image>();
                    if (handleImg != null)
                    {
                        handleImg.enabled = true;
                        handleImg.raycastTarget = true;
                        if (handleImg.color.a < 0.05f)
                        {
                            Color hc = handleImg.color;
                            hc.a = 1f;
                            handleImg.color = hc;
                        }
                    }
                }

                CanvasGroup cg = bar.GetComponent<CanvasGroup>()
                    ?? bar.GetComponentInParent<CanvasGroup>();
                if (cg != null)
                {
                    if (cg.alpha < 0.05f)
                        cg.alpha = 1f;
                    cg.blocksRaycasts = true;
                    cg.interactable = true;
                }

                ApplyScrollbarWidth(sr, "RaiseScrollbarInFront");
                ApplySoulScrollbarThumbOutline(sr, "RaiseScrollbarInFront");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} barFront FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.74: Applies hardcoded scrollbar width <see cref="PlayerCardUiConfig.HardcodedScrollbarWidth"/>
        /// (23) to the PlayerCard RightPage Scrollbar track (<c>barRt</c>), sliding area, and thumb.
        /// Live <c>scrollbarWidth</c> JSON key is no longer used as primary.
        /// </summary>
        private static void ApplyScrollbarWidth(ScrollRect sr, string reason)
        {
            if (sr == null || sr.verticalScrollbar == null)
                return;
            try
            {
                Scrollbar bar = sr.verticalScrollbar;
                var barRt = bar.transform as RectTransform ?? bar.GetComponent<RectTransform>();
                if (barRt == null)
                    return;

                RectTransform handleRt = bar.handleRect;
                RectTransform slidingRt = handleRt != null && handleRt.parent != null && handleRt.parent != barRt
                    ? handleRt.parent as RectTransform
                    : null;

                int id = bar.GetInstanceID();
                OrigScrollbarGeo orig;
                if (!OrigScrollbarGeoById.TryGetValue(id, out orig))
                {
                    float baseW = barRt.sizeDelta.x > 0.5f
                        ? barRt.sizeDelta.x
                        : (barRt.rect.width > 0.5f ? barRt.rect.width : 24.2f);
                    orig = new OrigScrollbarGeo
                    {
                        OrigBarWidth = baseW,
                        OrigBarAnchoredX = barRt.anchoredPosition.x,
                        OrigHandleOffsetMinX = handleRt != null ? handleRt.offsetMin.x : 0f,
                        OrigHandleOffsetMaxX = handleRt != null ? handleRt.offsetMax.x : 0f,
                        OrigHandleSizeDeltaX = handleRt != null
                            ? (handleRt.sizeDelta.x > 0.5f ? handleRt.sizeDelta.x : handleRt.rect.width)
                            : baseW,
                        OrigSlidingOffsetMinX = slidingRt != null ? slidingRt.offsetMin.x : 0f,
                        OrigSlidingOffsetMaxX = slidingRt != null ? slidingRt.offsetMax.x : 0f,
                        OrigSlidingSizeDeltaX = slidingRt != null
                            ? (slidingRt.sizeDelta.x > 0.5f ? slidingRt.sizeDelta.x : slidingRt.rect.width)
                            : baseW
                    };
                    OrigScrollbarGeoById[id] = orig;
                }

                float cfgW = PlayerCardUiConfig.HardcodedScrollbarWidth;
                float targetW = Mathf.Clamp(cfgW, 2f, 200f);
                float ratio = orig.OrigBarWidth > 0.5f ? (targetW / orig.OrigBarWidth) : 1f;

                barRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetW);
                Vector2 bsd = barRt.sizeDelta;
                bsd.x = targetW;
                barRt.sizeDelta = bsd;

                var barLe = bar.GetComponent<LayoutElement>();
                if (barLe != null)
                {
                    barLe.minWidth = targetW;
                    barLe.preferredWidth = targetW;
                }

                if (slidingRt != null)
                {
                    if (Mathf.Abs(slidingRt.anchorMax.x - slidingRt.anchorMin.x) > 0.001f)
                    {
                        slidingRt.offsetMin = new Vector2(orig.OrigSlidingOffsetMinX * ratio, slidingRt.offsetMin.y);
                        slidingRt.offsetMax = new Vector2(orig.OrigSlidingOffsetMaxX * ratio, slidingRt.offsetMax.y);
                    }
                    else
                    {
                        float sw = orig.OrigSlidingSizeDeltaX > 0.5f ? orig.OrigSlidingSizeDeltaX * ratio : targetW;
                        slidingRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, sw);
                    }
                }

                if (handleRt != null)
                {
                    if (Mathf.Abs(handleRt.anchorMax.x - handleRt.anchorMin.x) > 0.001f)
                    {
                        handleRt.offsetMin = new Vector2(orig.OrigHandleOffsetMinX * ratio, handleRt.offsetMin.y);
                        handleRt.offsetMax = new Vector2(orig.OrigHandleOffsetMaxX * ratio, handleRt.offsetMax.y);
                    }
                    else
                    {
                        float hw = orig.OrigHandleSizeDeltaX > 0.5f ? orig.OrigHandleSizeDeltaX * ratio : targetW;
                        handleRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, hw);
                    }
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} barWidth FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// 1.0.73: Copy Soul Shop Buy/SELECT TMP fontAsset / sharedMaterial / size / style / spacing onto PICK.
        /// </summary>
        private static void CopyTmpFontStyle(TMP_Text src, TMP_Text dst)
        {
            if (src == null || dst == null)
                return;
            try
            {
                if (src.font != null)
                    dst.font = src.font;
                if (src.fontSharedMaterial != null)
                    dst.fontSharedMaterial = src.fontSharedMaterial;
                if (src.fontSize > 1f)
                    dst.fontSize = src.fontSize;
                dst.fontStyle = src.fontStyle;
                dst.characterSpacing = src.characterSpacing;
                dst.wordSpacing = src.wordSpacing;
                dst.lineSpacing = src.lineSpacing;
                dst.enableAutoSizing = false;
            }
            catch
            {
                // font optional
            }
        }

        private static bool TryFindSoulBuyTmpFontDonor(out TMP_Text donor)
        {
            donor = null;
            try
            {
                Type buyType = AccessTools.TypeByName("SoulShopOmniUIBuyButton");
                if (buyType == null)
                    return false;
                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(buyType);
                TMP_Text best = null;
                int bestScore = -1;
                for (int i = 0; i < all.Length; i++)
                {
                    var mb = all[i] as Component;
                    if (mb == null || mb.gameObject == null)
                        continue;
                    string path = BuildPath(mb.transform);
                    if (path.IndexOf("TL_", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    TMP_Text tmp = mb.GetComponentInChildren<TMP_Text>(true);
                    if (tmp == null || tmp.font == null)
                        continue;
                    int score = 10;
                    if (mb.gameObject.scene.IsValid())
                        score += 40;
                    if (path.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 20;
                    if (path.IndexOf("ChooseYourClass", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 15;
                    if (tmp.fontSize > 1f)
                        score += 5;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = tmp;
                    }
                }
                donor = best;
                return donor != null;
            }
            catch
            {
                return false;
            }
        }


        /// <summary>
        /// 1.0.77: Apply hardcoded <c>centerIcon</c> on + <c>centerTitleDesc</c> mid-on to every
        /// <c>TL_SplitRow_*</c>. Live keys removed. PICK always mid-pinned in
        /// <see cref="EnforcePickCellOnRight"/> (centerPick removed).
        /// </summary>
        private static void ApplyVerticalCenterConfig(
            Transform container, string reason, Transform onlyWrap = null)
        {
            if (container == null)
                return;
            try
            {
                int rows = 0;
                for (int i = 0; i < container.childCount; i++)
                {
                    Transform wrap = container.GetChild(i);
                    if (wrap == null)
                        continue;
                    if (onlyWrap != null && !ReferenceEquals(wrap, onlyWrap))
                        continue;
                    string wn = wrap.name ?? "";
                    if (!wn.StartsWith(SplitRowPrefix, StringComparison.Ordinal))
                        continue;
                    rows++;
                    Transform left = FindChildNamed(wrap, "TL_TraitChrome_")
                        ?? (wrap.childCount > 0 ? wrap.GetChild(0) : null);
                    // Prefer exact left chrome named TL_TraitChrome_* prefix search
                    if (left == null || !(left.name ?? "").StartsWith("TL_TraitChrome_", StringComparison.Ordinal))
                    {
                        for (int c = 0; c < wrap.childCount; c++)
                        {
                            Transform ch = wrap.GetChild(c);
                            if (ch != null && (ch.name ?? "").StartsWith("TL_TraitChrome_", StringComparison.Ordinal))
                            {
                                left = ch;
                                break;
                            }
                        }
                    }
                    if (left == null || left.childCount == 0)
                        continue;
                    Transform entry = left.GetChild(0);
                    if (entry == null)
                        continue;

                    // 1.0.76/77: mid-pin Icon root (not Sprite child); centerIcon hardcoded on.
                    ApplyCenterIconOnEntry(entry, left, wrap);
                    ApplyCenterTitleDescOnEntry(entry, left);
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} vCenter FAIL {ex.Message}");
            }
        }

        private static OrigRtGeo CaptureOrigRtGeo(RectTransform rt)
        {
            var g = new OrigRtGeo();
            if (rt == null)
                return g;
            g.Valid = true;
            g.AnchorMin = rt.anchorMin;
            g.AnchorMax = rt.anchorMax;
            g.Pivot = rt.pivot;
            g.AnchoredPos = rt.anchoredPosition;
            g.SizeDelta = rt.sizeDelta;
            g.OffsetMin = rt.offsetMin;
            g.OffsetMax = rt.offsetMax;
            return g;
        }


        /// <summary>
        /// 1.0.76: resolve the Trait Entry <c>Icon</c> root (parent of BG/Sprite/Frame).
        /// <see cref="FindTraitIconTransform"/> returns <c>m_icon</c> Sprite — mid-pinning that
        /// only centers Sprite inside top-anchored Icon chrome (looked like a no-op).
        /// </summary>
        private static Transform FindTraitIconRootTransform(Transform entry)
        {
            Transform spriteOrIcon = FindTraitIconTransform(entry);
            if (spriteOrIcon == null)
                return null;
            if (string.Equals(spriteOrIcon.name, "Icon", StringComparison.OrdinalIgnoreCase))
                return spriteOrIcon;
            for (Transform t = spriteOrIcon.parent; t != null && t != entry; t = t.parent)
            {
                if (string.Equals(t.name, "Icon", StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            // Fallback: named Icon under entry.
            Transform[] all = entry.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t != null && string.Equals(t.name, "Icon", StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return spriteOrIcon;
        }

        private static void ApplyCenterIconOnEntry(Transform entry, Transform leftChrome, Transform wrap)
        {
            if (entry == null)
                return;
            Transform iconT = FindTraitIconRootTransform(entry);
            if (iconT == null)
                return;
            var rt = iconT as RectTransform ?? iconT.GetComponent<RectTransform>();
            if (rt == null)
                return;
            int id = rt.GetInstanceID();
            OrigRtGeo orig;
            if (!OrigIconGeoById.TryGetValue(id, out orig) || !orig.Valid)
            {
                orig = CaptureOrigRtGeo(rt);
                OrigIconGeoById[id] = orig;
            }

            var leftRt = leftChrome as RectTransform
                ?? (leftChrome != null ? leftChrome.GetComponent<RectTransform>() : null);
            var entryRt = entry as RectTransform ?? entry.GetComponent<RectTransform>();

            float w = rt.rect.width > 1f ? rt.rect.width : (orig.SizeDelta.x > 1f ? orig.SizeDelta.x : 64f);
            float h = rt.rect.height > 1f ? rt.rect.height : (orig.SizeDelta.y > 1f ? orig.SizeDelta.y : 64f);
            float x = orig.Valid ? orig.AnchoredPos.x : rt.anchoredPosition.x;

            // Ensure entry fills left chrome so mid-Y of entry == mid of row (Icon parent chain).
            if (entryRt != null && leftRt != null && rt.parent != null)
            {
                entryRt.anchorMin = Vector2.zero;
                entryRt.anchorMax = Vector2.one;
                entryRt.offsetMin = Vector2.zero;
                entryRt.offsetMax = Vector2.zero;
            }

            // Keep horizontal anchors/size; pin vertical mid of the full-height chrome/row.
            if (Mathf.Abs(orig.AnchorMax.x - orig.AnchorMin.x) > 0.001f)
            {
                rt.anchorMin = new Vector2(orig.AnchorMin.x, 0.5f);
                rt.anchorMax = new Vector2(orig.AnchorMax.x, 0.5f);
                rt.pivot = new Vector2(orig.Pivot.x, 0.5f);
                rt.sizeDelta = new Vector2(orig.SizeDelta.x, h);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
            }
            else
            {
                rt.anchorMin = new Vector2(orig.AnchorMin.x, 0.5f);
                rt.anchorMax = new Vector2(orig.AnchorMax.x, 0.5f);
                rt.pivot = new Vector2(orig.Pivot.x, 0.5f);
                rt.sizeDelta = new Vector2(w, h);
                rt.anchoredPosition = new Vector2(x, 0f);
            }
        }

        private static void ApplyCenterTitleDescOnEntry(Transform entry, Transform leftSlot)
        {
            if (entry == null)
                return;
            TMP_Text titleTmp;
            TMP_Text descTmp;
            ResolveTitleAndDescTmpForDiag(entry.gameObject, out titleTmp, out descTmp);

            RectTransform titleRt = titleTmp != null ? titleTmp.rectTransform : null;
            RectTransform descRt = descTmp != null ? descTmp.rectTransform : null;

            if (titleRt != null)
            {
                int id = titleRt.GetInstanceID();
                OrigRtGeo orig;
                if (!OrigTitleGeoById.TryGetValue(id, out orig) || !orig.Valid)
                {
                    orig = CaptureOrigRtGeo(titleRt);
                    OrigTitleGeoById[id] = orig;
                }
            }
            if (descRt != null)
            {
                int id = descRt.GetInstanceID();
                OrigRtGeo orig;
                if (!OrigDescGeoById.TryGetValue(id, out orig) || !orig.Valid)
                {
                    orig = CaptureOrigRtGeo(descRt);
                    OrigDescGeoById[id] = orig;
                }
            }

            // Center the title+desc block as a unit inside the left slot / entry.
            var slotRt = (leftSlot as RectTransform) ?? (leftSlot != null ? leftSlot.GetComponent<RectTransform>() : null);
            var entryRt = entry as RectTransform ?? entry.GetComponent<RectTransform>();
            RectTransform refRt = slotRt != null ? slotRt : entryRt;
            if (refRt == null)
                return;

            if (titleTmp != null) try { titleTmp.ForceMeshUpdate(true); } catch { /* ignore */ }
            if (descTmp != null && descTmp != titleTmp) try { descTmp.ForceMeshUpdate(true); } catch { /* ignore */ }

            float titleH = titleTmp != null ? Mathf.Max(titleTmp.preferredHeight, titleRt != null ? titleRt.rect.height : 0f) : 0f;
            float descH = descTmp != null ? Mathf.Max(descTmp.preferredHeight, descRt != null ? descRt.rect.height : 0f) : 0f;
            float gap = 4f;
            float blockH = titleH + (descTmp != null && titleTmp != null ? gap : 0f) + descH;
            if (blockH < 1f)
                return;

            float topY = blockH * 0.5f; // local mid-centered: title top relative to mid
            if (titleRt != null)
            {
                OrigRtGeo orig = OrigTitleGeoById[titleRt.GetInstanceID()];
                float w = titleRt.rect.width > 1f ? titleRt.rect.width : (orig.SizeDelta.x > 1f ? orig.SizeDelta.x : titleRt.sizeDelta.x);
                float h = titleH > 1f ? titleH : (orig.SizeDelta.y > 1f ? orig.SizeDelta.y : 24f);
                titleRt.anchorMin = new Vector2(orig.Valid ? orig.AnchorMin.x : 0f, 0.5f);
                titleRt.anchorMax = new Vector2(orig.Valid ? orig.AnchorMax.x : 0f, 0.5f);
                titleRt.pivot = new Vector2(orig.Valid ? orig.Pivot.x : 0f, 1f);
                if (Mathf.Abs((orig.Valid ? orig.AnchorMax.x : 0f) - (orig.Valid ? orig.AnchorMin.x : 0f)) < 0.001f)
                    titleRt.sizeDelta = new Vector2(w > 1f ? w : titleRt.sizeDelta.x, h);
                else
                    titleRt.sizeDelta = new Vector2(titleRt.sizeDelta.x, h);
                // 1.0.78: hardcoded textLeftInset=10 nudges title/desc right of icons.
                float x = (orig.Valid ? orig.AnchoredPos.x : titleRt.anchoredPosition.x)
                    + PlayerCardUiConfig.TextLeftInset;
                titleRt.anchoredPosition = new Vector2(x, topY);
            }

            if (descRt != null)
            {
                OrigRtGeo orig = OrigDescGeoById[descRt.GetInstanceID()];
                float w = descRt.rect.width > 1f ? descRt.rect.width : (orig.SizeDelta.x > 1f ? orig.SizeDelta.x : descRt.sizeDelta.x);
                float h = descH > 1f ? descH : (orig.SizeDelta.y > 1f ? orig.SizeDelta.y : 40f);
                float y = titleRt != null ? (topY - titleH - gap) : (blockH * 0.5f);
                descRt.anchorMin = new Vector2(orig.Valid ? orig.AnchorMin.x : 0f, 0.5f);
                descRt.anchorMax = new Vector2(orig.Valid ? orig.AnchorMax.x : 0f, 0.5f);
                descRt.pivot = new Vector2(orig.Valid ? orig.Pivot.x : 0f, 1f);
                if (Mathf.Abs((orig.Valid ? orig.AnchorMax.x : 0f) - (orig.Valid ? orig.AnchorMin.x : 0f)) < 0.001f)
                    descRt.sizeDelta = new Vector2(w > 1f ? w : descRt.sizeDelta.x, h);
                else
                    descRt.sizeDelta = new Vector2(descRt.sizeDelta.x, h);
                float x = (orig.Valid ? orig.AnchoredPos.x : descRt.anchoredPosition.x)
                    + PlayerCardUiConfig.TextLeftInset;
                descRt.anchoredPosition = new Vector2(x, y);
            }
        }

        /// <summary>
        /// 1.0.73: Cache Soul Shop scrollbar thumb chrome (sprite / Outline / Shadow / child outline GO)
        /// from live or prefab SoulShopOmniUI_Window via <c>Resources.FindObjectsOfTypeAll</c>.
        /// Prefers native clone over inventing chrome.
        /// </summary>
        private static void CacheSoulScrollbarThumbChrome(string reason)
        {
            try
            {
                Scrollbar soulBar = FindSoulShopScrollbarDeep();
                if (soulBar == null || soulBar.handleRect == null)
                {
                    // Fallback: look for OmniUI_ScrollBar* sprites in memory to paint PlayerCard handle.
                    Sprite omniThumb = FindOmniScrollbarThumbSprite();
                    if (omniThumb != null && (!_soulBarThumbCached || _soulBarThumbChrome.HandleSprite == null))
                    {
                        _soulBarThumbChrome = new SoulBarThumbChrome
                        {
                            Valid = true,
                            SourcePath = "sprite:" + omniThumb.name,
                            HandleSprite = omniThumb,
                            HandleType = Image.Type.Sliced,
                            HandleColor = Color.white,
                            FillCenter = true
                        };
                        _soulBarThumbCached = true;
                    }
                    return;
                }

                Image hImg = soulBar.handleRect.GetComponent<Image>();
                var chrome = new SoulBarThumbChrome
                {
                    Valid = hImg != null && hImg.sprite != null,
                    SourcePath = BuildPath(soulBar.transform),
                    HandleSprite = hImg != null ? hImg.sprite : null,
                    HandleType = hImg != null ? hImg.type : Image.Type.Sliced,
                    HandleColor = hImg != null ? hImg.color : Color.white,
                    HandleMaterial = hImg != null ? hImg.material : null,
                    FillCenter = hImg != null && hImg.fillCenter
                };

                // Outline / Shadow on handle (UnityEngine.UI).
                try
                {
                    var outline = soulBar.handleRect.GetComponent<Outline>();
                    if (outline != null && outline.enabled)
                    {
                        chrome.HasOutline = true;
                        chrome.OutlineEffectColor = outline.effectColor;
                        chrome.OutlineEffectDistance = outline.effectDistance;
                        chrome.OutlineUseGraphicAlpha = outline.useGraphicAlpha;
                    }
                    var shadow = soulBar.handleRect.GetComponent<Shadow>();
                    if (shadow != null && shadow.enabled && !(shadow is Outline))
                    {
                        chrome.HasShadow = true;
                        chrome.ShadowEffectColor = shadow.effectColor;
                        chrome.ShadowEffectDistance = shadow.effectDistance;
                        chrome.ShadowUseGraphicAlpha = shadow.useGraphicAlpha;
                    }
                }
                catch
                {
                    // Outline/Shadow type may be unavailable in some IL2CPP strips — ignore.
                }

                // Child outline-like Images under handle or sliding area.
                Transform root = soulBar.handleRect;
                for (int i = 0; i < root.childCount; i++)
                {
                    Transform ch = root.GetChild(i);
                    if (ch == null)
                        continue;
                    string cn = ch.name ?? "";
                    Image cImg = ch.GetComponent<Image>();
                    if (cImg == null || cImg.sprite == null)
                        continue;
                    if (cn.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) >= 0
                        || cn.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0
                        || cn.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0
                        || (cImg.sprite.name != null
                            && cImg.sprite.name.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        chrome.ChildOutlineSprite = cImg.sprite;
                        chrome.ChildOutlineColor = cImg.color;
                        chrome.ChildOutlineName = cn;
                        break;
                    }
                }

                // If Soul handle sprite is already Omni-styled, mark valid even without Outline.
                if (!chrome.Valid && chrome.HandleSprite != null)
                    chrome.Valid = true;

                if (chrome.Valid)
                {
                    _soulBarThumbChrome = chrome;
                    _soulBarThumbCached = true;
                }
            }
            catch
            {
            }
        }

        private static Sprite FindOmniScrollbarThumbSprite()
        {
            try
            {
                Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
                Sprite best = null;
                int bestScore = -1;
                for (int i = 0; i < all.Length; i++)
                {
                    Sprite s = all[i];
                    if (s == null || string.IsNullOrEmpty(s.name))
                        continue;
                    string n = s.name;
                    int score = 0;
                    if (string.Equals(n, "OmniUI_ScrollBar", StringComparison.OrdinalIgnoreCase))
                        score = 100;
                    else if (string.Equals(n, "OmniUI_ScrollBar_Handle", StringComparison.OrdinalIgnoreCase))
                        score = 95;
                    else if (n.IndexOf("OmniUI_ScrollBar", StringComparison.OrdinalIgnoreCase) >= 0
                             && n.IndexOf("BG", StringComparison.OrdinalIgnoreCase) < 0)
                        score = 80;
                    else if (n.IndexOf("ScrollBar", StringComparison.OrdinalIgnoreCase) >= 0
                             && n.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0
                             && n.IndexOf("BG", StringComparison.OrdinalIgnoreCase) < 0)
                        score = 60;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = s;
                    }
                }
                return best;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 1.0.73: Best-effort product fix — copy cached Soul Shop thumb sprite / Outline / Shadow /
        /// child outline onto PlayerCard <c>handleRect</c>. Prefers native clone values over inventing chrome.
        /// PlayerCard native thumb was <c>ProfileWindow_ScrollBar</c> (1.0.69.1 barThumb); Soul uses OmniUI.
        /// </summary>
        private static void ApplySoulScrollbarThumbOutline(ScrollRect sr, string reason)
        {
            if (sr == null || sr.verticalScrollbar == null)
                return;
            try
            {
                if (!_soulBarThumbCached || !_soulBarThumbChrome.Valid)
                    CacheSoulScrollbarThumbChrome(reason);

                Scrollbar bar = sr.verticalScrollbar;
                if (bar.handleRect == null)
                    return;
                Image hImg = bar.handleRect.GetComponent<Image>();
                if (hImg == null)
                    return;

                SoulBarThumbChrome chrome = _soulBarThumbChrome;
                string beforeSprite = hImg.sprite != null ? hImg.sprite.name : "null";

                if (chrome.Valid && chrome.HandleSprite != null
                    && hImg.sprite == chrome.HandleSprite
                    && hImg.type == chrome.HandleType)
                {
                    return;
                }

                if (chrome.Valid && chrome.HandleSprite != null)
                {
                    hImg.sprite = chrome.HandleSprite;
                    hImg.type = chrome.HandleType;
                    hImg.color = chrome.HandleColor.a > 0.01f ? chrome.HandleColor : Color.white;
                    hImg.fillCenter = chrome.FillCenter;
                    if (chrome.HandleMaterial != null)
                        hImg.material = chrome.HandleMaterial;
                    hImg.enabled = true;
                }
                else
                {
                    // Still try OmniUI sprite swap when Soul bar was never opened.
                    Sprite omni = FindOmniScrollbarThumbSprite();
                    if (omni != null
                        && (hImg.sprite == null
                            || !string.Equals(hImg.sprite.name, omni.name, StringComparison.OrdinalIgnoreCase)))
                    {
                        hImg.sprite = omni;
                        hImg.type = Image.Type.Sliced;
                        hImg.color = Color.white;
                        hImg.enabled = true;
                    }
                }

                // 1.0.76: drop barThumbBorder / PPU / invent-Outline thickness control.
                // Keep default Soul thumb outline path (sprite + native Outline/Shadow/child only).
                Vector4 spriteBorder = Vector4.zero;
                try
                {
                    if (hImg.sprite != null)
                        spriteBorder = hImg.sprite.border;
                    hImg.type = Image.Type.Sliced;
                }
                catch { /* spriteBorder optional */ }

                // Clone Outline / Shadow components when present on Soul thumb (no invented Outline).
                try
                {
                    if (chrome.HasOutline)
                    {
                        var outline = bar.handleRect.GetComponent<Outline>()
                            ?? bar.handleRect.gameObject.AddComponent<Outline>();
                        outline.enabled = true;
                        outline.effectColor = chrome.OutlineEffectColor;
                        outline.effectDistance = chrome.OutlineEffectDistance;
                        outline.useGraphicAlpha = chrome.OutlineUseGraphicAlpha;
                    }
                    if (chrome.HasShadow)
                    {
                        // Avoid adding a second Outline; Shadow is base of Outline.
                        var existingOutline = bar.handleRect.GetComponent<Outline>();
                        if (existingOutline == null)
                        {
                            var shadow = bar.handleRect.GetComponent<Shadow>()
                                ?? bar.handleRect.gameObject.AddComponent<Shadow>();
                            shadow.enabled = true;
                            shadow.effectColor = chrome.ShadowEffectColor;
                            shadow.effectDistance = chrome.ShadowEffectDistance;
                            shadow.useGraphicAlpha = chrome.ShadowUseGraphicAlpha;
                        }
                    }
                }
                catch
                {
                    // Outline/Shadow unavailable — sprite swap alone is the product path.
                }

                // Child outline Image under handle (native clone).
                if (chrome.ChildOutlineSprite != null)
                {
                    Transform existing = null;
                    for (int i = 0; i < bar.handleRect.childCount; i++)
                    {
                        Transform ch = bar.handleRect.GetChild(i);
                        if (ch != null && (ch.name ?? "").StartsWith("TL_BarThumbOutline", StringComparison.Ordinal))
                        {
                            existing = ch;
                            break;
                        }
                    }
                    if (existing == null)
                    {
                        var go = new GameObject("TL_BarThumbOutline");
                        var rt = go.AddComponent<RectTransform>();
                        rt.SetParent(bar.handleRect, false);
                        rt.anchorMin = Vector2.zero;
                        rt.anchorMax = Vector2.one;
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;
                        var img = go.AddComponent<Image>();
                        img.sprite = chrome.ChildOutlineSprite;
                        img.color = chrome.ChildOutlineColor.a > 0.01f ? chrome.ChildOutlineColor : Color.white;
                        img.type = Image.Type.Sliced;
                        img.raycastTarget = false;
                        existing = rt;
                    }
                    else
                    {
                        var img = existing.GetComponent<Image>();
                        if (img != null)
                        {
                            img.sprite = chrome.ChildOutlineSprite;
                            img.color = chrome.ChildOutlineColor.a > 0.01f ? chrome.ChildOutlineColor : Color.white;
                            img.enabled = true;
                        }
                    }
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardLogTag} barOutline FAIL {ex.Message}");
            }
        }



        private static Scrollbar FindSoulShopScrollbarDeep()
        {
            try
            {
                Scrollbar[] all = Resources.FindObjectsOfTypeAll<Scrollbar>();
                Scrollbar best = null;
                int bestScore = -1;
                for (int i = 0; i < all.Length; i++)
                {
                    Scrollbar b = all[i];
                    if (b == null || b.gameObject == null)
                        continue;
                    string path = BuildPath(b.transform);
                    if (path.IndexOf("TL_", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    if (path.IndexOf("PlayerCard", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    int score = 0;
                    if (path.IndexOf("SoulShop", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 80;
                    if (path.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0)
                        score += 20;
                    if (b.gameObject.scene.IsValid())
                        score += 30;
                    if (b.handleRect != null)
                        score += 10;
                    Image hImg = b.handleRect != null ? b.handleRect.GetComponent<Image>() : null;
                    if (hImg != null && hImg.sprite != null)
                    {
                        score += 5;
                        if (hImg.sprite.name.IndexOf("OmniUI", StringComparison.OrdinalIgnoreCase) >= 0)
                            score += 25;
                    }
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = b;
                    }
                }
                return best;
            }
            catch
            {
                return null;
            }
        }








        /// <summary>
        /// 1.0.90.1 public entry: Permanent + RaiseScrollbarInFront (+ viewportClip) for
        /// picker open / chunkFinish. Fixes own-canvas path that skipped Permanent.
        /// </summary>
        public static void EnsurePickerScrollChrome(Transform from, string reason)
        {
            if (from == null)
                return;
            try
            {
                EnsureRightPageScrollPermanent(from);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"{PlayerCardLogTag} EnsurePickerScrollChrome FAIL {ex.Message}");
            }
        }

        private static ScrollRect FindRightPageScrollRect(Transform from)
        {
            if (from == null)
                return null;

            // 1.0.90.1: own-canvas renames RightPage → TL_NestedTraitList. Prefer ancestor
            // ScrollRect (container is under ScrollRect/ScrollRectContainer).
            try
            {
                ScrollRect[] parents = from.GetComponentsInParent<ScrollRect>(true);
                if (parents != null)
                {
                    for (int i = 0; i < parents.Length; i++)
                    {
                        if (parents[i] != null)
                            return parents[i];
                    }
                }
            }
            catch
            {
                // continue to name-based search
            }

            Transform rightPage = null;
            for (Transform t = from; t != null; t = t.parent)
            {
                string n = t.name ?? "";
                if (n.IndexOf("RightPage", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Right Page", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf(SoulShopTraitPicker.NestedListName, StringComparison.Ordinal) >= 0
                    || string.Equals(n, SoulShopTraitPicker.HostRootName, StringComparison.Ordinal))
                {
                    rightPage = t;
                    break;
                }
            }

            if (rightPage == null)
            {
                Transform cardRoot = FindPlayerCardRoot(from);
                if (cardRoot != null)
                {
                    rightPage = FindChildByName(cardRoot, "RightPage")
                        ?? FindChildByName(cardRoot, "Right Page")
                        ?? FindChildByName(cardRoot, SoulShopTraitPicker.NestedListName);
                }
            }

            if (rightPage != null)
            {
                var selfSr = rightPage.GetComponent<ScrollRect>();
                if (selfSr != null)
                    return selfSr;

                Transform direct = rightPage.Find("ScrollRect");
                if (direct != null)
                {
                    var srDirect = direct.GetComponent<ScrollRect>();
                    if (srDirect != null)
                        return srDirect;
                }

                Transform named = FindChildByName(rightPage, "ScrollRect");
                if (named != null)
                {
                    var srNamed = named.GetComponent<ScrollRect>();
                    if (srNamed != null)
                        return srNamed;
                }

                ScrollRect[] under = rightPage.GetComponentsInChildren<ScrollRect>(true);
                if (under != null && under.Length > 0 && under[0] != null)
                    return under[0];
            }

            // Fallback: any ScrollRect whose path contains RightPage / NestedList / Host.
            Transform search = FindPlayerCardRoot(from) ?? from.root ?? from;
            ScrollRect[] all = search.GetComponentsInChildren<ScrollRect>(true);
            if (all == null)
                return null;
            for (int i = 0; i < all.Length; i++)
            {
                ScrollRect cand = all[i];
                if (cand == null || cand.transform == null)
                    continue;
                string path = BuildPath(cand.transform);
                if (path.IndexOf("RightPage", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("Right Page", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf(SoulShopTraitPicker.NestedListName, StringComparison.Ordinal) >= 0
                    || path.IndexOf(SoulShopTraitPicker.HostRootName, StringComparison.Ordinal) >= 0)
                    return cand;
            }

            return null;
        }


        private static Transform FindScrollRectContainer(Transform from)
        {
            if (from == null)
                return null;

            Transform named = null;
            for (Transform t = from; t != null; t = t.parent)
            {
                string n = t.name ?? "";
                if (n.IndexOf("ScrollRectContainer", StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
            }

            Transform cardRoot = FindPlayerCardRoot(from) ?? from.root ?? from;
            named = FindChildByName(cardRoot, "ScrollRectContainer");
            return named;
        }

        private static Transform FindPlayerCardRoot(Transform start)
        {
            if (start == null)
                return null;
            Transform best = start;
            for (Transform t = start; t != null; t = t.parent)
            {
                string n = t.name ?? "";
                if (n.IndexOf("PlayerCard", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("InfoCard", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Right Page", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("RightPage", StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;

                // Prefer ancestor that already contains a Traits header TMP.
                if (FindTraitsRegion(t) != null && t != start)
                    best = t;
            }

            // Parent of LocItem entries often holds Class/Weapon/…/Traits siblings.
            if (start.parent != null)
                return start.parent;
            return best;
        }

        /// <summary>True when the transform name is Traits.</summary>
        private static bool IsTraitsNamedTransform(Transform t)
        {
            if (t == null)
                return false;
            string n = t.name ?? "";
            if (string.Equals(n, "Traits", StringComparison.OrdinalIgnoreCase))
                return true;
            if (n.IndexOf("Traits", StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("Class", StringComparison.OrdinalIgnoreCase) < 0)
                return true;
            return false;
        }

        /// <summary>
        /// Strict Traits region only. Never match Class/Weapon/Talent/Spell LocItems.
        /// No loose "Trait" TMP fallback that returned wrong parents in 1.0.41.
        /// </summary>
        private static Transform FindTraitsRegion(Transform panelRoot)
        {
            if (panelRoot == null)
                return null;

            // If the root GO itself is named Traits (PlayerCard Traits LocItem), use it.
            // Do NOT scan children here — that would return the whole LineageDescriptionUpdater
            // when any "Traits" TMP exists under it.
            if (IsTraitsNamedTransform(panelRoot))
                return panelRoot;

            string[] names =
            {
                "Traits", "Trait List", "TraitList", "Trait Section", "Traits Section",
                "TraitArea", "Traits Area", "Right Page Traits", "Trait Container",
            };
            for (int i = 0; i < names.Length; i++)
            {
                Transform t = FindChildByName(panelRoot, names[i]);
                if (t == null)
                    continue;
                string tn = t.name ?? "";
                // Reject Class/Weapon/Talent/Spell containers even if name partially matches.
                if (tn.IndexOf("Class", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("Talent", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("Spell", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                return t;
            }

            // Strict text header: exact "Traits" / "Trait" only (not trait descriptions).
            TMP_Text[] tmps = panelRoot.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                TMP_Text tmp = tmps[i];
                if (tmp == null)
                    continue;
                string text = (tmp.text ?? string.Empty).Trim();
                text = text.Replace("[TL-PLAYERCARD]", string.Empty).Replace("[TL-LINEAGE]", string.Empty).Trim();
                if (!string.Equals(text, "Traits", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(text, "Trait", StringComparison.OrdinalIgnoreCase))
                    continue;
                // Prefer a Traits-named ancestor; else the TMP's parent if it looks like a section.
                Transform p = tmp.transform;
                for (int up = 0; up < 4 && p != null; up++)
                {
                    if (IsTraitsNamedTransform(p))
                        return p;
                    p = p.parent;
                }

                Transform host = tmp.transform.parent;
                if (host != null)
                    return host;
            }

            return null;
        }

        /// <summary>
        /// Strip RL2/I2 uppercase COLOR tags and broken leftovers that TMP shows literally
        /// (playtest: raw <c>&lt;/COLOR&gt;</c> leaking into parchment).
        /// </summary>
        private static string SanitizeRichText(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;

            // Remove open/close COLOR tags (any case) and orphan closers.
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '<')
                {
                    int close = s.IndexOf('>', i + 1);
                    if (close > i)
                    {
                        string tag = s.Substring(i + 1, close - i - 1).Trim();
                        string tagUpper = tag.ToUpperInvariant();
                        // RL2 / I2 style COLOR tags (TMP does not understand uppercase COLOR).
                        if (tagUpper == "COLOR"
                            || tagUpper == "/COLOR"
                            || tagUpper.StartsWith("COLOR=", StringComparison.Ordinal)
                            || tagUpper.StartsWith("COLOR ", StringComparison.Ordinal)
                            || tagUpper.StartsWith("/COLOR", StringComparison.Ordinal))
                        {
                            i = close;
                            continue;
                        }
                    }
                }

                sb.Append(s[i]);
            }

            return sb.ToString();
        }



        private static Transform FindChildByName(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
                return null;
            if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase))
                return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].name, name, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }

            return null;
        }



        private static string BuildPath(Transform t)
        {
            if (t == null)
                return "?";
            var parts = new List<string>(8);
            for (Transform c = t; c != null && parts.Count < 10; c = c.parent)
                parts.Add(c.name ?? "?");
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        private static string Trim(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s ?? string.Empty;
            return s.Substring(0, max) + "…";
        }


        /// <summary>
        /// 1.0.72/1.0.80: Maintains Soul Shop Buy/SELECT chrome on PlayerCard PICK buttons:
        /// default (unhovered) shows <c>Button Unselected</c> (<c>OmniUI_BuyButton</c>) + Soul dark text;
        /// pointer hover shows <c>Button Selected</c> (<c>OmniUI_BuyButtonSelected</c>) + same/dark text.
        /// Idle must not use cream/white — matches Selected/hover Soul text.
        /// 1.0.89: also handles PICK click → <see cref="SoulShopTraitPicker.ApplyPick"/>.
        /// </summary>
        internal sealed class PlayerCardPickButtonHover : MonoBehaviour,
            IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
            ISelectHandler, IDeselectHandler
        {
            public GameObject UnselectedGo;
            public Image UnselectedImg;
            public GameObject SelectedGo;
            public Image SelectedImg;
            public TMP_Text LabelTmp;
            public Color UnselectedTextColor = new Color(0.2f, 0.2f, 0.2f, 1f);
            public Color SelectedTextColor = new Color(0.2f, 0.2f, 0.2f, 1f);
            public bool IsHovered;
            /// <summary>1.0.89: option this PICK applies when clicked.</summary>
            public TraitPickerOption Option;
            public bool PickEnabled = true;
            public string RowName;
            /// <summary>TL-272: per-PICK unique fontMaterial stash (eager uniquify).</summary>
            public Material OwnedFontMaterial;
            /// <summary>TL-279/272: DisablePick locked paint — skip faceColor rewrite on dimmed PICK.</summary>
            public bool DisablePaintLocked;

            private void OnEnable()
            {
                ApplyHovered(false);
            }

            private void OnDisable()
            {
                ApplyHovered(false);
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (!PickEnabled)
                    return;
                // TL-363: hover only sets internal PICK index → ApplyPickSelection (exclusive
                // highlight + EventSystem). Do not paint alone (dual-highlight bug in 1.0.115).
                try
                {
                    if (SoulShopTraitPicker.IsActive)
                    {
                        PickerInputNav.NotifyHoverPick(this);
                        return;
                    }
                }
                catch { /* fall through */ }
                ApplyHovered(true);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                // TL-480: clear visual hover/selected chrome on mouse exit while picker active.
                // Visual only — does not change pickIndex, EventSystem selection, Confirm,
                // OnPointerClick, or NotifyHoverPick / ApplyPickSelection ownership.
                // Overrides prior TL-363 "exit keeps paint while ES selected" for chrome only.
                // Keyboard/controller Confirm still uses focused pickIndex.
                try
                {
                    if (SoulShopTraitPicker.IsActive)
                    {
                        ApplyHovered(false);
                        return;
                    }
                }
                catch { /* fall through */ }

                // Picker inactive: keep selected chrome if EventSystem still owns this button
                // (prior TL-363 / TL-324/325 keys path).
                try
                {
                    EventSystem es = EventSystem.current;
                    if (es != null
                        && (es.currentSelectedGameObject == gameObject
                            || (es.currentSelectedGameObject != null
                                && es.currentSelectedGameObject.transform.IsChildOf(transform))))
                        return;
                }
                catch { /* optional */ }
                ApplyHovered(false);
            }

            public void OnSelect(BaseEventData eventData)
            {
                if (!PickEnabled)
                    return;
                ApplyHovered(true);
            }

            public void OnDeselect(BaseEventData eventData)
            {
                ApplyHovered(false);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (!PickEnabled)
                    return;
                if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                    return;
                if (!SoulShopTraitPicker.IsActive)
                    return;
                SoulShopTraitPicker.ApplyPick(Option, RowName);
            }

            public void EnsureChromeState()
            {
                ApplyHovered(IsHovered);
            }

            public void ApplyHovered(bool hovered)
            {
                IsHovered = hovered;
                try
                {
                    if (UnselectedGo != null)
                    {
                        bool showUnsel = !hovered || SelectedGo == null || !PickEnabled;
                        if (UnselectedGo.activeSelf != showUnsel)
                            UnselectedGo.SetActive(showUnsel);
                        if (UnselectedImg != null)
                        {
                            UnselectedImg.enabled = showUnsel;
                            UnselectedImg.raycastTarget = true;
                        }
                    }

                    if (SelectedGo != null)
                    {
                        bool showSel = hovered && PickEnabled;
                        if (SelectedGo.activeSelf != showSel)
                            SelectedGo.SetActive(showSel);
                        if (SelectedImg != null)
                        {
                            SelectedImg.enabled = showSel;
                            SelectedImg.raycastTarget = showSel;
                        }
                    }

                    if (LabelTmp != null)
                    {
                        Color textC = hovered && PickEnabled ? SelectedTextColor : UnselectedTextColor;
                        // 1.0.80 belt: never leave idle on cream/white if Selected is good.
                        if ((!hovered || !PickEnabled) && IsNearWhiteText(textC)
                            && !IsNearWhiteText(SelectedTextColor) && !DisablePaintLocked)
                            textC = SelectedTextColor;
                        if (DisablePaintLocked || !PickEnabled)
                        {
                            // TL-279/272: keep disabled paint via vertex color; avoid faceColor bleed.
                            if (!ColorsClose(LabelTmp.color, textC))
                                LabelTmp.color = textC;
                        }
                        else
                            ApplyTmpTextColor(LabelTmp, textC);
                        if (!string.Equals(LabelTmp.text, "PICK", StringComparison.Ordinal))
                            LabelTmp.text = "PICK";
                    }
                }
                catch
                {
                    // ignore
                }
            }
        }
    }
}
