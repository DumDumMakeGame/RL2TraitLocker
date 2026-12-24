using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker.Patches
{
    /// <summary>
    /// TL-568: custom trait rows unlock for SELECT only when the matching vanilla row is owned.
    /// Slot 1 follows Preferential Treatment (110). Slot 2 follows Existential Appeasement (120).
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIEntry), "get_IsUnlocked")]
    public static class TraitShopUnlockPatch
    {
        static void Postfix(SoulShopOmniUIEntry __instance, ref bool __result)
        {
            if (__instance == null || !TraitShopCatalog.IsCustomEntry(__instance))
                return;

            try
            {
                __result = TraitShopCatalog.HasOwnedGate(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Trait shop unlock check failed: {ex}");
            }
        }
    }

    /// <summary>
    /// TL-588: remember the open Soul Shop so TL-580 does not scan the scene.
    /// Patches the concrete SoulShopOmniUIWindowController only.
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIWindowController), "OnOpen")]
    public static class TraitShopSoulShopOpenPatch
    {
        static void Postfix(SoulShopOmniUIWindowController __instance)
        {
            SoulShopConfirmSteal.NoteSoulShopOpened(__instance);
            try
            {
                TraitLockerSave.RepairOffCatalogSlotIds();
                TraitLockerSave.RepairLockedConcreteIncompatiblePair();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"Soul Shop open config repair FAIL {ex.GetType().Name}:{ex.Message}");
            }
        }
    }

    /// <summary>
    /// TL-588: clear the open-shop handle when the Soul Shop actually closes.
    /// A swallowed close while the picker is open leaves the handle set.
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIWindowController), "OnClose")]
    public static class TraitShopSoulShopClosePatch
    {
        static void Postfix(SoulShopOmniUIWindowController __instance)
        {
            SoulShopConfirmSteal.NoteSoulShopClosed(__instance);
        }
    }

    /// <summary>
    /// TL-580: after GetSoulShopData, swap in TraitLocker shell title, description, and
    /// stats title only when the selected shop entry is a mod row. Does not key off
    /// SoulShopType alone, and does not write the vanilla SoulShopData.
    /// TL-588: return before any Unity call unless the type is gate 110 or 120 and
    /// the tracked shop is open. No scene scan.
    /// 1.0.158 TL-580: selected row comes from ActiveEntryArray[SelectedEntryIndex].
    /// </summary>
    [HarmonyPatch(typeof(SoulShopLibrary), "GetSoulShopData")]
    public static class TraitShopSoulShopDataPatch
    {
        private static SoulShopData _swapOne;
        private static SoulShopData _swapTwo;
        private static bool _selectedResolved;
        private static PropertyInfo _selectedProp;
        private static FieldInfo _selectedField;

        static void Postfix(SoulShopType soulShopType, ref SoulShopData __result)
        {
            try
            {
                if (soulShopType != TraitShopCatalog.GateType(TraitSlot.One)
                    && soulShopType != TraitShopCatalog.GateType(TraitSlot.Two))
                    return;

                SoulShopOmniUIWindowController shop = SoulShopConfirmSteal.OpenShop;
                if (shop == null || !shop.gameObject.activeInHierarchy)
                    return;

                TraitSlot slot = FindSelectedModSlot(shop);
                if (slot != TraitSlot.One && slot != TraitSlot.Two)
                    return;
                SoulShopData vanilla = __result;
                SoulShopData shell = TraitShopCatalog.GetShell(slot);
                if (vanilla == null || shell == null)
                    return;
                __result = CopyWithShellText(slot, vanilla, shell);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[DESC] GetSoulShopData swap failed: {ex.Message}");
            }
        }

        private static TraitSlot FindSelectedModSlot(SoulShopOmniUIWindowController window)
        {
            if (window == null)
                return TraitSlot.None;

            SoulShopOmniUIEntry[] entries = null;
            try { entries = window.ActiveEntryArray; }
            catch { entries = null; }

            int selectedIndex = ReadSelectedEntryIndex(window);
            if (entries == null || selectedIndex < 0 || selectedIndex >= entries.Length)
                return TraitSlot.None;
            return TraitShopCatalog.SlotOf(entries[selectedIndex]);
        }

        private static int ReadSelectedEntryIndex(SoulShopOmniUIWindowController window)
        {
            if (window == null)
                return -1;
            try
            {
                EnsureSelectedAccessor(window.GetType());
                if (_selectedProp != null)
                    return Convert.ToInt32(_selectedProp.GetValue(window, null));
                if (_selectedField != null)
                    return Convert.ToInt32(_selectedField.GetValue(window));
            }
            catch
            {
                // ignore
            }
            return -1;
        }

        private static void EnsureSelectedAccessor(Type windowType)
        {
            if (_selectedResolved)
                return;
            _selectedResolved = true;
            _selectedProp = QuietAccess.Property(windowType, "SelectedEntryIndex");
            if (_selectedProp != null)
                return;
            _selectedField = QuietAccess.Field(windowType, "<SelectedEntryIndex>k__BackingField")
                ?? QuietAccess.Field(windowType, "m_selectedEntryIndex");
        }

        private static SoulShopData CopyWithShellText(TraitSlot slot, SoulShopData vanilla, SoulShopData shell)
        {
            SoulShopData copy = slot == TraitSlot.Two ? _swapTwo : _swapOne;
            if (copy == null)
            {
                copy = UnityEngine.ScriptableObject.CreateInstance<SoulShopData>();
                if (slot == TraitSlot.Two)
                    _swapTwo = copy;
                else
                    _swapOne = copy;
            }

            copy.name = vanilla.name;
            copy.Name = vanilla.Name;
            copy.Disabled = vanilla.Disabled;
            copy.FirstLevelStatGain = vanilla.FirstLevelStatGain;
            copy.AdditionalLevelStatGain = vanilla.AdditionalLevelStatGain;
            copy.Position = vanilla.Position;
            copy.BaseCost = vanilla.BaseCost;
            copy.ScalingCost = vanilla.ScalingCost;
            copy.MaxLevel = vanilla.MaxLevel;
            copy.UnlockLevel = vanilla.UnlockLevel;
            copy.OverloadMaxLevel = vanilla.OverloadMaxLevel;
            copy.MaxLevelScalingCap = vanilla.MaxLevelScalingCap;
            copy.MaxSoulCostCap = vanilla.MaxSoulCostCap;
            copy.TotalCostCapFalseOverloadFalse = vanilla.TotalCostCapFalseOverloadFalse;
            copy.TotalCostCapTrueOverloadFalse = vanilla.TotalCostCapTrueOverloadFalse;
            copy.Title = shell.Title;
            copy.Description = shell.Description;
            copy.StatsTitle = shell.StatsTitle;
            return copy;
        }
    }

    /// <summary>
    /// Description boxes key off SoulShopType. Clones share the vanilla gate type, so
    /// repaint title / body / stats when the selected shop entry is a TraitLocker row.
    /// 1.0.159 TL-580: Description box writes the body onto m_titleText.
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIDescriptionBoxEntry), "DisplayDescriptionBox")]
    public static class TraitShopDescriptionPatch
    {
        static void Postfix(SoulShopOmniUIDescriptionBoxEntry __instance)
        {
            if (__instance == null)
                return;
            try
            {
                SoulShopOmniUIEntry selected = FindSelectedCustomEntry(__instance);
                if (selected == null)
                    return;
                TraitSlot slot = TraitShopCatalog.SlotOf(selected);
                if (!TraitShopCatalog.HasOwnedGate(slot))
                    return;
                PaintBox(__instance, slot);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[DESC] custom description paint failed: {ex.Message}");
            }
        }

        internal static SoulShopOmniUIEntry FindSelectedCustomEntry(SoulShopOmniUIDescriptionBoxEntry box)
        {
            SoulShopOmniUIWindowController window =
                box.GetComponentInParent<SoulShopOmniUIWindowController>();
            if (window == null)
                return null;

            SoulShopOmniUIEntry[] entries = null;
            try
            {
                entries = window.ActiveEntryArray;
            }
            catch
            {
                entries = null;
            }

            int selectedIndex = ReadSelectedEntryIndex(window);

            if (entries != null && selectedIndex >= 0 && selectedIndex < entries.Length)
            {
                SoulShopOmniUIEntry at = entries[selectedIndex];
                if (TraitShopCatalog.IsCustomEntry(at))
                    return at;
                return null;
            }

            return null;
        }

        private static int ReadSelectedEntryIndex(SoulShopOmniUIWindowController window)
        {
            if (window == null)
                return -1;
            try
            {
                var prop = AccessTools.Property(window.GetType(), "SelectedEntryIndex");
                if (prop != null)
                    return Convert.ToInt32(prop.GetValue(window, null));
                var field = AccessTools.Field(window.GetType(), "<SelectedEntryIndex>k__BackingField")
                    ?? AccessTools.Field(window.GetType(), "m_selectedEntryIndex");
                if (field != null)
                    return Convert.ToInt32(field.GetValue(window));
            }
            catch
            {
                // ignore
            }
            return -1;
        }

        private static void PaintBox(SoulShopOmniUIDescriptionBoxEntry box, TraitSlot slot)
        {
            string title = TraitShopCatalog.GetDisplayTitle(slot);
            string body = TraitShopCatalog.GetDescriptionBody(slot);
            string stats = TraitShopCatalog.GetStatsTitleLabel(slot);

            object descType = ReadField(box, "m_descriptionType");
            string typeName = descType != null ? descType.ToString() : string.Empty;

            TMPro.TMP_Text titleText = ReadField(box, "m_titleText") as TMPro.TMP_Text;
            TMPro.TMP_Text text1 = ReadField(box, "m_text1") as TMPro.TMP_Text;

            if (typeName.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (titleText != null)
                    titleText.text = title;
                if (text1 != null)
                    text1.text = title;
            }
            else if (typeName.IndexOf("Stats", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (titleText != null)
                    titleText.text = stats;
                if (text1 != null)
                    text1.text = stats;
            }
            else
            {
                // TL-580: vanilla DisplayDescriptionBox writes Description onto m_titleText.
                // Leave m_text1 and m_text2 as vanilla wrote them.
                if (titleText != null)
                    titleText.text = body;
            }

            Sprite sprite = IconCatalog.GetTraitRowSprite(slot);
            if (sprite == null)
                return;
            object icon = ReadField(box, "m_icon");
            if (icon is UnityEngine.UI.Image img)
                img.sprite = sprite;
        }

        internal static object ReadField(object target, string name)
        {
            if (target == null)
                return null;
            Type t = target.GetType();
            while (t != null && t != typeof(object))
            {
                var field = QuietAccess.DeclaredField(t, name);
                if (field != null)
                    return field.GetValue(target);
                t = t.BaseType;
            }
            return null;
        }
    }

    /// <summary>
    /// Locked custom rows use DisplayNullDescriptionBox. Clones share the gate
    /// SoulShopType, so while that gate upgrade is still locked vanilla writes
    /// the purchase-count line onto the description box. Restore the blank null
    /// description for those custom rows. Once the gate is available to purchase,
    /// vanilla already leaves that panel blank — do not change it.
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIDescriptionBoxEntry), "DisplayNullDescriptionBox")]
    public static class TraitShopNullDescriptionPatch
    {
        static void Postfix(SoulShopOmniUIDescriptionBoxEntry __instance)
        {
            if (__instance == null)
                return;
            try
            {
                SoulShopOmniUIEntry selected = TraitShopDescriptionPatch.FindSelectedCustomEntry(__instance);
                if (selected == null)
                    return;
                TraitSlot slot = TraitShopCatalog.SlotOf(selected);
                if (TraitShopCatalog.HasOwnedGate(slot))
                    return;
                if (!GateUpgradeStillLocked(slot))
                    return;
                BlankPurchaseCountDescription(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[DESC] locked custom null panel failed: {ex.Message}");
            }
        }

        private static bool GateUpgradeStillLocked(TraitSlot slot)
        {
            if (slot != TraitSlot.One && slot != TraitSlot.Two)
                return false;
            ModeSaveData mode = SaveManager.ModeSaveData;
            if (mode == null)
                return false;
            SoulShopData data = SoulShopLibrary.GetSoulShopData(TraitShopCatalog.GateType(slot));
            if (data == null)
                return false;
            return mode.GetTotalSoulShopObjOwnedLevel() < data.UnlockLevel;
        }

        private static void BlankPurchaseCountDescription(SoulShopOmniUIDescriptionBoxEntry box)
        {
            object descType = TraitShopDescriptionPatch.ReadField(box, "m_descriptionType");
            string typeName = descType != null ? descType.ToString() : string.Empty;
            if (typeName.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0)
                return;
            if (typeName.IndexOf("Stats", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            TMPro.TMP_Text titleText = TraitShopDescriptionPatch.ReadField(box, "m_titleText") as TMPro.TMP_Text;
            if (titleText != null)
                titleText.text = string.Empty;
            TMPro.TMP_Text text1 = TraitShopDescriptionPatch.ReadField(box, "m_text1") as TMPro.TMP_Text;
            if (text1 != null)
                text1.text = string.Empty;
            TMPro.TMP_Text text2 = TraitShopDescriptionPatch.ReadField(box, "m_text2") as TMPro.TMP_Text;
            if (text2 != null)
                text2.text = string.Empty;

            object iconGo = TraitShopDescriptionPatch.ReadField(box, "m_iconGO");
            if (iconGo is UnityEngine.GameObject go)
                go.SetActive(false);
        }
    }
}
