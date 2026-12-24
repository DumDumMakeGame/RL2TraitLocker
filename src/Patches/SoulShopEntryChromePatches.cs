using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker.Patches
{
    /// <summary>
    /// 1.0.15 custom-row chrome (10000/10001/10002).
    /// Prefab (clone-110): Title | ChooseClass×2 (L/R arrows + label) | BuyButton (BUY/UPGRADE) | Toggle.
    ///   !owned → title + BUY only (hide choose cluster + toggle)
    ///   owned  → title + trait/icon name (no arrows) + SELECT on BuyButton (same asset as UPGRADE)
    /// Re-apply on every UpdateState / focus / nav-watch — vanilla re-enables arrows on leave.
    /// </summary>
    internal static class SoulShopEntryChromeUtil
    {
        public const string SelectLabel = "SELECT";
        private static readonly List<WeakReference> WatchedEntries = new List<WeakReference>();
        private static Sprite _cachedSilverFrame;
        private static Sprite _cachedGoldFrame;
        private static bool _frameSpritesResolved;
        private static PropertyInfo _isButtonActiveProp;
        private static MethodInfo _setIsButtonActive;
        private static bool _isButtonActiveResolved;
        private static FieldInfo _buttonArrayField;
        private static bool _buttonArrayResolved;
        private static readonly Dictionary<Type, PropertyInfo> SoulShopTypeProps =
            new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, FieldInfo> SoulShopTypeFields =
            new Dictionary<Type, FieldInfo>();
        private static readonly Dictionary<Type, PropertyInfo> ParentEntryProps =
            new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, FieldInfo> ParentEntryFields =
            new Dictionary<Type, FieldInfo>();





        public static void ApplyChrome(SoulShopOmniUIEntry entry, string reason, bool nameOnly)
        {
            if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                return;

            try
            {
                if (nameOnly)
                {
                    ApplyChosenNameOnly(entry, reason);
                    return;
                }

                ChooseButtonUtil.EnsureDefaults();
                WatchEntry(entry);
                bool owned = TraitShopCatalog.HasOwnedGate(entry);
                List<OmniUIButton> chooses = CollectChooseButtons(entry);
                SoulShopOmniUIToggleButton toggle = ReadToggle(entry);
                SoulShopOmniUIBuyButton buy = ReadBuyButton(entry);
                Transform cluster = FindChooseClusterRoot(entry, chooses);

                HideToggleCompletely(toggle);

                // TL-172: frame probe/apply on Soul Shop custom rows (owned or not).
                ProbeAndApplySoulShopEntryFrame(entry, reason);

                if (!owned)
                {
                    if (cluster != null)
                        SetGoActive(cluster.gameObject, false);
                    for (int i = 0; i < chooses.Count; i++)
                        SetControlVisible(chooses[i], false);
                    if (buy != null)
                        SetControlVisible(buy, false);
                    return;
                }

                if (cluster != null)
                    SetGoActive(cluster.gameObject, true);

                for (int i = 0; i < chooses.Count; i++)
                {
                    OmniUIButton choose = chooses[i];
                    if (choose == null)
                        continue;
                    SetGoActive(choose.gameObject, true);
                    HideArrowAffordances(choose);
                    SetIsButtonActive(choose, false);
                    DisableRaycasts(choose);
                }

                if (cluster != null)
                    HideArrowAffordances(cluster);

                PaintNameInCluster(entry, chooses, cluster);

                if (buy != null)
                {
                    TrySetSoulShopType(buy, TraitShopCatalog.GateType(TraitShopCatalog.SlotOf(entry)));
                    TrySetParentEntry(buy, entry);
                    SetGoActive(buy.gameObject, true);
                    SetIsButtonActive(buy, true);
                    ForceInteractable(buy);
                    EnsureInButtonArray(entry, buy);
                    ChooseButtonUtil.ApplySelectionLabel(buy, SelectLabel);
                    PaintAllTmp(buy.gameObject, SelectLabel);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CHROME] ApplyChrome failed: {ex.Message}");
            }
        }


        /// <summary>
        /// TL-425: paint chosen trait/icon name only — no SetActive / IsButtonActive /
        /// ForceInteractable. Used by choose-focus.OnSelect and immediate Confirm.
        /// </summary>
        public static void ApplyChosenNameOnly(SoulShopOmniUIEntry entry, string reason)
        {
            if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                return;
            try
            {
                if (!TraitShopCatalog.HasOwnedGate(entry))
                    return;
                ChooseButtonUtil.EnsureDefaults();
                List<OmniUIButton> chooses = CollectChooseButtons(entry);
                Transform cluster = FindChooseClusterRoot(entry, chooses);
                PaintNameInCluster(entry, chooses, cluster);
                // Retired: nameOnly success LogInfo (dup postfix flood on choose-focus).
            }
            catch
            {
                // Retired FAIL log — silent; paint miss is non-fatal.
            }
        }

        /// <summary>TL-425: immediate chosen name after PICK confirm (before close churn).</summary>
        public static void PaintChosenNameImmediate(TraitSlot slot, string reason)
        {
            if (slot != TraitSlot.One && slot != TraitSlot.Two)
                return;
            try
            {
                SoulShopOmniUIEntry stashed = SoulShopTraitPicker.TryGetLiveSelectShopEntry(slot);
                if (stashed != null)
                {
                    ApplyChosenNameOnly(stashed, reason ?? "confirmName");
                    return;
                }

                SoulShopOmniUIEntry[] entries =
                    Resources.FindObjectsOfTypeAll<SoulShopOmniUIEntry>();
                for (int i = 0; i < entries.Length; i++)
                {
                    SoulShopOmniUIEntry e = entries[i];
                    if (e == null || e.gameObject == null || !e.gameObject.scene.IsValid())
                        continue;
                    if (TraitShopCatalog.SlotOf(e) != slot)
                        continue;
                    if (!e.gameObject.activeInHierarchy)
                        continue;
                    ApplyChosenNameOnly(e, reason ?? "confirmName");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"[CHROME] confirmName FAIL ex={ex.GetType().Name}:{ex.Message}");
            }
        }

        /// <summary>
        /// Apply silver/gold frame sprite on custom Soul Shop entries (10000/10001).
        /// SHOPFRAME dump / apply success logs retired (1123/1124) — keep product assign only.
        /// </summary>
        private static void ProbeAndApplySoulShopEntryFrame(SoulShopOmniUIEntry entry, string reason)
        {
            if (entry == null || entry.gameObject == null)
                return;
            TraitSlot slot = TraitShopCatalog.SlotOf(entry);
            if (slot != TraitSlot.One && slot != TraitSlot.Two)
                return;

            try
            {
                EnsureShopFrameSprites();
                Sprite want = slot == TraitSlot.Two
                    ? _cachedGoldFrame
                    : _cachedSilverFrame;
                if (want == null)
                    return;

                Image[] imgs = entry.GetComponentsInChildren<Image>(true);
                if (imgs == null)
                    return;

                Image frameImg = FindLikelySoulShopFrameImage(imgs);
                if (frameImg == null)
                    return;

                frameImg.sprite = want;
            }
            catch
            {
                // silent — frame paint is non-fatal
            }
        }

        private static Image FindLikelySoulShopFrameImage(Image[] imgs)
        {
            if (imgs == null)
                return null;
            Image byName = null;
            Image bySprite = null;
            for (int i = 0; i < imgs.Length; i++)
            {
                Image im = imgs[i];
                if (im == null || im.gameObject == null)
                    continue;
                string gn = im.gameObject.name ?? "";
                string sn = im.sprite != null ? im.sprite.name ?? "" : "";
                if (string.Equals(gn, "Frame", StringComparison.OrdinalIgnoreCase)
                    || gn.IndexOf("Icon_Frame", StringComparison.OrdinalIgnoreCase) >= 0
                    || (gn.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0
                        && gn.IndexOf("Background", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    byName = im;
                    break;
                }
                if (bySprite == null
                    && (sn.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0
                        || sn.IndexOf("Icon_Frame", StringComparison.OrdinalIgnoreCase) >= 0))
                    bySprite = im;
            }
            return byName ?? bySprite;
        }

        private static void EnsureShopFrameSprites()
        {
            if (_frameSpritesResolved)
                return;
            _frameSpritesResolved = true;
            _cachedSilverFrame = TryFindSpriteByName("Icon_Frame_Silver_Texture");
            _cachedGoldFrame = TryFindSpriteByName("Icon_Frame_Gold_Texture");
            // Retired: SHOPFRAME sprites resolve LogInfo.
        }

        private static Sprite TryFindSpriteByName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            try
            {
                Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
                for (int i = 0; i < all.Length; i++)
                {
                    Sprite s = all[i];
                    if (s != null && string.Equals(s.name, name, StringComparison.OrdinalIgnoreCase))
                        return s;
                }
            }
            catch
            {
                // optional
            }
            return null;
        }

        /// <summary>
        /// Per-frame safety net: vanilla re-enables Choose arrows on hover-leave / up-down nav
        /// without always calling Entry.UpdateState on the left-behind custom row.
        /// </summary>
        public static void NavWatchTick()
        {
            for (int i = WatchedEntries.Count - 1; i >= 0; i--)
            {
                WeakReference wr = WatchedEntries[i];
                SoulShopOmniUIEntry entry = wr != null ? wr.Target as SoulShopOmniUIEntry : null;
                if (entry == null)
                {
                    WatchedEntries.RemoveAt(i);
                    continue;
                }

                try
                {
                    if (!TraitShopCatalog.IsCustomEntry(entry))
                        continue;
                    if (!TraitShopCatalog.HasOwnedGate(entry))
                        continue;
                    if (entry.gameObject == null || !entry.gameObject.activeInHierarchy)
                        continue;

                    List<OmniUIButton> chooses = CollectChooseButtons(entry);
                    Transform cluster = FindChooseClusterRoot(entry, chooses);
                    if (!DetectArrowsVisible(chooses, cluster) && SelectLabelOk(entry))
                        continue;

                    ApplyChrome(entry, "nav-watch", false);
                }
                catch
                {
                    // ignore per-entry
                }
            }
        }

        public static void ApplyChromeFromButton(Component button, string reason, bool nameOnly)
        {
            if (button == null)
                return;
            SoulShopOmniUIEntry entry = button as SoulShopOmniUIEntry
                ?? button.GetComponentInParent<SoulShopOmniUIEntry>();
            if (entry != null)
                ApplyChrome(entry, reason, nameOnly);
        }

        public static void HandleToggleUpdateState(SoulShopOmniUIToggleButton toggle)
        {
            if (toggle == null)
                return;
            SoulShopOmniUIEntry parent = toggle.ParentEntry
                ?? toggle.GetComponentInParent<SoulShopOmniUIEntry>();
            if (parent == null || !TraitShopCatalog.IsCustomEntry(parent))
                return;
            ApplyChrome(parent, "Toggle.UpdateState", false);
        }

        public static string GetSelectedNameOnly(TraitSlot slot)
        {
            ChooseButtonUtil.EnsureDefaults();
            if (slot == TraitSlot.One)
                return TraitLockerSave.GetTraitSlotDisplayName(traitOne: true);
            if (slot == TraitSlot.Two)
                return TraitLockerSave.GetTraitSlotDisplayName(traitOne: false);
            return string.Empty;
        }

        public static bool IsSelectButton(OmniUIButton button)
        {
            if (!(button is SoulShopOmniUIBuyButton))
                return false;
            SoulShopOmniUIEntry entry = button.GetComponentInParent<SoulShopOmniUIEntry>();
            if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                return false;
            if (!TraitShopCatalog.HasOwnedGate(entry))
                return false;
            return button.gameObject != null && button.gameObject.activeInHierarchy;
        }

        public static bool IsDisplayOnlyButton(OmniUIButton button)
        {
            if (button == null || button is SoulShopOmniUIToggleButton || button is SoulShopOmniUIBuyButton)
                return false;
            if (!(button is SoulShopOmniUIChooseClassButton) && !(button is SoulShopOmniUIChooseSpellButton))
                return false;
            SoulShopOmniUIEntry entry = button.GetComponentInParent<SoulShopOmniUIEntry>();
            if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                return false;
            return TraitShopCatalog.HasOwnedGate(entry);
        }

        public static bool HandleSelectConfirm(OmniUIButton button)
        {
            if (!IsSelectButton(button))
                return true;

            SoulShopOmniUIEntry entry = button.GetComponentInParent<SoulShopOmniUIEntry>();
            TraitSlot slot = TraitShopCatalog.SlotOf(entry);
            try { SoulShopTraitPicker.NoteSelectShopEntry(entry); }
            catch { /* optional */ }

            // TL-405/417: stash Buy/SELECT + arm OnDeselect hold BEFORE click deselect /
            // BeginFromSelect. Force ES stash = button.gameObject (typed OmniUIBuyButton) —
            // PreferBuy Selectable walk alone never upgrades Entry→Buy.
            try
            {
                SoulShopConfirmSteal.StashShopBuyBeforeMute("mouseSelect");
                if (button != null && button.gameObject != null)
                    SoulShopConfirmSteal.ForceStashEventSystemSelection(
                        button.gameObject, "mouseSelect.forceBuy");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"[SELECT] stashBeforeClick FAIL ex={ex.GetType().Name}:{ex.Message}");
            }

            // 1.0.89.6: restore BeginFromSelect; clone OnOpen probe runs inside picker open.
            return SoulShopTraitPicker.BeginFromSelect(slot);
        }

        private static void WatchEntry(SoulShopOmniUIEntry entry)
        {
            if (entry == null)
                return;
            for (int i = 0; i < WatchedEntries.Count; i++)
            {
                if (ReferenceEquals(WatchedEntries[i].Target, entry))
                    return;
            }

            WatchedEntries.Add(new WeakReference(entry));
        }

        private static bool SelectLabelOk(SoulShopOmniUIEntry entry)
        {
            SoulShopOmniUIBuyButton buy = ReadBuyButton(entry);
            if (buy == null || buy.gameObject == null || !buy.gameObject.activeInHierarchy)
                return false;
            string label = ChromeButtonProbe.PeekLabel(buy);
            return !string.IsNullOrEmpty(label)
                && label.IndexOf(SelectLabel, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool DetectArrowsVisible(List<OmniUIButton> chooses, Transform cluster)
        {
            if (chooses != null)
            {
                for (int i = 0; i < chooses.Count; i++)
                {
                    if (ArrowAffordancesVisible(chooses[i]))
                        return true;
                }
            }

            return ArrowAffordancesVisible(cluster);
        }

        private static bool ArrowAffordancesVisible(Component root)
        {
            if (root == null)
                return false;
            try
            {
                Transform[] all = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || !t.gameObject.activeSelf)
                        continue;
                    if (ReferenceEquals(t, root.transform))
                        continue;
                    string n = t.name ?? "";
                    if (!IsArrowishName(n))
                        continue;
                    if (t.gameObject.activeInHierarchy)
                        return true;
                }

                if (root is SoulShopOmniUIChooseClassButton || root is SoulShopOmniUIChooseSpellButton)
                {
                    Image[] imgs = root.GetComponents<Image>();
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        if (imgs[i] != null && imgs[i].enabled && root.GetComponent<TMPro.TMP_Text>() == null)
                            return true;
                    }

                    Image[] childImgs = root.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < childImgs.Length; i++)
                    {
                        Image img = childImgs[i];
                        if (img == null || !img.enabled || !img.gameObject.activeInHierarchy)
                            continue;
                        if (img.GetComponent<TMPro.TMP_Text>() != null)
                            continue;
                        string n = img.gameObject.name ?? "";
                        if (IsArrowishName(n) || img.transform.parent == root.transform)
                            return true;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        private static bool IsArrowishName(string n)
        {
            return n.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Increment", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Decrement", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Prev", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Next", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Chevron", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void PaintNameInCluster(
            SoulShopOmniUIEntry entry,
            List<OmniUIButton> chooses,
            Transform cluster)
        {
            string name = GetSelectedNameOnly(TraitShopCatalog.SlotOf(entry));
            if (cluster != null)
            {
                TMPro.TMP_Text[] tmps = cluster.GetComponentsInChildren<TMPro.TMP_Text>(true);
                int painted = 0;
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] == null)
                        continue;
                    if (tmps[i].GetComponentInParent<SoulShopOmniUIBuyButton>() != null)
                        continue;
                    tmps[i].text = name;
                    painted++;
                }

                if (painted > 0)
                    return;
            }

            for (int i = 0; i < chooses.Count; i++)
            {
                if (chooses[i] != null)
                    ChooseButtonUtil.ApplySelectionLabel(chooses[i], name);
            }
        }

        private static void PaintAllTmp(GameObject go, string text)
        {
            if (go == null || text == null)
                return;
            TMPro.TMP_Text[] tmps = go.GetComponentsInChildren<TMPro.TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] != null)
                    tmps[i].text = text;
            }
        }

        private static Transform FindChooseClusterRoot(SoulShopOmniUIEntry entry, List<OmniUIButton> chooses)
        {
            if (entry == null || chooses == null || chooses.Count == 0 || chooses[0] == null)
                return null;

            Transform a = chooses[0].transform;
            Transform b = chooses.Count > 1 && chooses[1] != null ? chooses[1].transform : a;
            Transform common = FindCommonAncestor(a, b);
            if (common == null)
                common = a.parent;

            if (common == null || common == entry.transform)
                return a.parent != entry.transform ? a.parent : null;

            Transform stop = entry.transform;
            Transform cur = common;
            Transform best = common;
            while (cur != null && cur != stop)
            {
                best = cur;
                if (cur.parent == stop)
                    return cur;
                cur = cur.parent;
            }

            return best != stop ? best : null;
        }

        private static Transform FindCommonAncestor(Transform a, Transform b)
        {
            if (a == null || b == null)
                return null;
            var seen = new HashSet<Transform>();
            Transform t = a;
            int guard = 0;
            while (t != null && guard++ < 16)
            {
                seen.Add(t);
                t = t.parent;
            }

            t = b;
            guard = 0;
            while (t != null && guard++ < 16)
            {
                if (seen.Contains(t))
                    return t;
                t = t.parent;
            }

            return null;
        }

        private static List<OmniUIButton> CollectChooseButtons(SoulShopOmniUIEntry entry)
        {
            var list = new List<OmniUIButton>();
            var classBtns = entry.GetComponentsInChildren<SoulShopOmniUIChooseClassButton>(true);
            for (int i = 0; i < classBtns.Length; i++)
            {
                if (classBtns[i] != null)
                    list.Add(classBtns[i]);
            }

            var spellBtns = entry.GetComponentsInChildren<SoulShopOmniUIChooseSpellButton>(true);
            for (int i = 0; i < spellBtns.Length; i++)
            {
                if (spellBtns[i] != null)
                    list.Add(spellBtns[i]);
            }

            return list;
        }

        private static SoulShopOmniUIBuyButton ReadBuyButton(SoulShopOmniUIEntry entry)
        {
            if (entry == null)
                return null;
            try
            {
                string[] names = { "m_buyButton", "m_BuyButton", "<BuyButton>k__BackingField" };
                Type walk = entry.GetType();
                while (walk != null && walk != typeof(object))
                {
                    for (int i = 0; i < names.Length; i++)
                    {
                        FieldInfo f = walk.GetField(names[i],
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (f != null && typeof(SoulShopOmniUIBuyButton).IsAssignableFrom(f.FieldType))
                        {
                            var b = f.GetValue(entry) as SoulShopOmniUIBuyButton;
                            if (b != null)
                                return b;
                        }
                    }

                    walk = walk.BaseType;
                }
            }
            catch
            {
                // fall through
            }

            return entry.GetComponentInChildren<SoulShopOmniUIBuyButton>(true);
        }

        private static SoulShopOmniUIToggleButton ReadToggle(SoulShopOmniUIEntry entry)
        {
            try
            {
                FieldInfo f = AccessTools.Field(typeof(SoulShopOmniUIEntry), "m_toggleButton");
                var t = f?.GetValue(entry) as SoulShopOmniUIToggleButton;
                if (t != null)
                    return t;
            }
            catch
            {
                // fall through
            }

            return entry.GetComponentInChildren<SoulShopOmniUIToggleButton>(true);
        }

        private static void HideToggleCompletely(SoulShopOmniUIToggleButton toggle)
        {
            if (toggle == null)
                return;
            SetControlVisible(toggle, false);
            SetIsButtonActive(toggle, false);
        }

        private static void HideArrowAffordances(Component root)
        {
            if (root == null)
                return;

            try
            {
                Transform[] all = root.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Transform t = all[i];
                    if (t == null || ReferenceEquals(t, root.transform))
                        continue;
                    string n = t.name ?? "";
                    bool nameHit = IsArrowishName(n);

                    bool imageOnly = t.GetComponent<TMPro.TMP_Text>() == null
                        && t.GetComponent<OmniUIButton>() == null
                        && t.GetComponent<Image>() != null;

                    if (nameHit || (imageOnly && t.parent == root.transform))
                        SetGoActive(t.gameObject, false);
                }

                Image[] imgs = root.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < imgs.Length; i++)
                {
                    Image img = imgs[i];
                    if (img == null)
                        continue;
                    if (img.GetComponent<TMPro.TMP_Text>() != null)
                        continue;
                    if (img.GetComponentInParent<SoulShopOmniUIBuyButton>() != null
                        && !(root is SoulShopOmniUIBuyButton))
                        continue;
                    string n = img.gameObject.name ?? "";
                    if (IsArrowishName(n)
                        || img.transform == root.transform
                        || img.transform.parent == root.transform)
                        img.enabled = false;
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void DisableRaycasts(Component root)
        {
            if (root == null)
                return;
            try
            {
                Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < graphics.Length; i++)
                {
                    if (graphics[i] != null)
                        graphics[i].raycastTarget = false;
                }

                CanvasGroup[] groups = root.GetComponentsInChildren<CanvasGroup>(true);
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] == null)
                        continue;
                    groups[i].interactable = false;
                    groups[i].blocksRaycasts = false;
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void SetControlVisible(Component c, bool visible)
        {
            if (c == null || c.gameObject == null)
                return;
            SetGoActive(c.gameObject, visible);
        }

        private static void SetGoActive(GameObject go, bool visible)
        {
            if (go == null)
                return;
            try
            {
                if (go.activeSelf != visible)
                    go.SetActive(visible);
            }
            catch
            {
                // ignore
            }
        }

        private static void SetIsButtonActive(OmniUIButton button, bool value)
        {
            if (button == null)
                return;
            try
            {
                if (!_isButtonActiveResolved)
                {
                    _isButtonActiveProp = AccessTools.Property(typeof(OmniUIButton), "IsButtonActive");
                    if (_isButtonActiveProp == null || !_isButtonActiveProp.CanWrite)
                        _setIsButtonActive = AccessTools.Method(
                            typeof(OmniUIButton), "set_IsButtonActive", new[] { typeof(bool) });
                    _isButtonActiveResolved = true;
                }
                if (_isButtonActiveProp != null && _isButtonActiveProp.CanWrite)
                    _isButtonActiveProp.SetValue(button, value, null);
                else
                    _setIsButtonActive?.Invoke(button, new object[] { value });
            }
            catch
            {
                // ignore
            }
        }

        private static void ForceInteractable(OmniUIButton button)
        {
            if (button == null)
                return;
            SetIsButtonActive(button, true);
            try
            {
                CanvasGroup[] groups = button.GetComponentsInChildren<CanvasGroup>(true);
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] == null)
                        continue;
                    groups[i].interactable = true;
                    groups[i].blocksRaycasts = true;
                }

                Graphic[] graphics = button.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < graphics.Length; i++)
                {
                    if (graphics[i] != null)
                        graphics[i].raycastTarget = true;
                }
            }
            catch
            {
                // ignore
            }
        }

        private static void EnsureInButtonArray(SoulShopOmniUIEntry entry, OmniUIButton button)
        {
            if (entry == null || button == null)
                return;
            try
            {
                if (!_buttonArrayResolved)
                {
                    _buttonArrayField = AccessTools.Field(typeof(BaseOmniUIEntry), "m_buttonArray")
                        ?? AccessTools.Field(entry.GetType(), "m_buttonArray");
                    _buttonArrayResolved = true;
                }
                FieldInfo arrField = _buttonArrayField;
                if (arrField == null)
                    return;
                OmniUIButton[] arr = arrField.GetValue(entry) as OmniUIButton[];
                if (arr == null)
                {
                    arrField.SetValue(entry, new OmniUIButton[] { button });
                    return;
                }

                for (int i = 0; i < arr.Length; i++)
                {
                    if (ReferenceEquals(arr[i], button))
                        return;
                }

                var list = new List<OmniUIButton>(arr.Length + 1);
                list.AddRange(arr);
                list.Add(button);
                arrField.SetValue(entry, list.ToArray());
            }
            catch
            {
                // ignore
            }
        }

        private static void TrySetSoulShopType(object target, SoulShopType shopType)
        {
            try
            {
                Type type = target.GetType();
                PropertyInfo prop;
                if (!SoulShopTypeProps.TryGetValue(type, out prop))
                {
                    prop = type.GetProperty("SoulShopType",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    SoulShopTypeProps[type] = prop;
                }
                if (prop != null && prop.PropertyType == typeof(SoulShopType) && prop.CanWrite)
                    prop.SetValue(target, shopType, null);

                FieldInfo field;
                if (!SoulShopTypeFields.TryGetValue(type, out field))
                {
                    Type walk = type;
                    while (walk != null && walk != typeof(object) && field == null)
                    {
                        field = walk.GetField("m_soulShopType",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                            ?? walk.GetField("<SoulShopType>k__BackingField",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        walk = walk.BaseType;
                    }
                    SoulShopTypeFields[type] = field;
                }

                if (field != null && field.FieldType == typeof(SoulShopType))
                    field.SetValue(target, shopType);
            }
            catch
            {
                // ignore
            }
        }

        private static void TrySetParentEntry(object target, SoulShopOmniUIEntry entry)
        {
            try
            {
                Type type = target.GetType();
                PropertyInfo prop;
                if (!ParentEntryProps.TryGetValue(type, out prop))
                {
                    prop = type.GetProperty("ParentEntry",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    ParentEntryProps[type] = prop;
                }
                if (prop != null && prop.CanWrite && prop.PropertyType.IsInstanceOfType(entry))
                {
                    prop.SetValue(target, entry, null);
                    return;
                }

                FieldInfo field;
                if (!ParentEntryFields.TryGetValue(type, out field))
                {
                    Type walk = type;
                    field = null;
                    while (walk != null && walk != typeof(object) && field == null)
                    {
                        field = walk.GetField("m_parentEntry",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                            ?? walk.GetField("<ParentEntry>k__BackingField",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        walk = walk.BaseType;
                    }
                    ParentEntryFields[type] = field;
                }

                if (field != null && field.FieldType.IsInstanceOfType(entry))
                    field.SetValue(target, entry);
            }
            catch
            {
                // ignore
            }
        }
    }

    /// <summary>
    /// TL-138 / 1.0.84: keep. [BTN] dumps removed in 1.0.83; PeekLabel still used by
    /// SelectLabelOk (product SELECT chrome). Not probe-only.
    /// IconCatalog paints the FreeRelic sprite on the two trait shop rows.
    /// </summary>
    internal static class ChromeButtonProbe
    {
        public static string PeekLabel(Component c) => SafeLabel(c);

        private static string SafeLabel(Component c)
        {
            if (c == null)
                return "";
            try
            {
                TMPro.TMP_Text[] tmps = c.GetComponentsInChildren<TMPro.TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] != null && !string.IsNullOrEmpty(tmps[i].text))
                        return tmps[i].text.Replace('\n', ' ').Trim();
                }
            }
            catch
            {
                // ignore
            }

            return "";
        }
    }
}
