using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker.Patches
{
    /// <summary>
    /// Inject two trait rows after Existential Appeasement (ChooseYourSpell=120).
    /// Rows clone Preferential Treatment (110). Identity is the GameObject name.
    /// Clone SoulShopType is the vanilla owned-gate type (110 or 120), not a custom save id.
    /// Child buttons rebound AFTER Initialize. TraitLocker does not write SoulShopTable.
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIWindowController), "CreateEntries")]
    public static class SoulShopCreateEntriesInjectPatch
    {
        private static readonly AccessTools.FieldRef<SoulShopOmniUIEntry, SoulShopType> SoulShopTypeField =
            AccessTools.FieldRefAccess<SoulShopOmniUIEntry, SoulShopType>("m_soulShopType");

        static void Postfix(SoulShopOmniUIWindowController __instance)
        {
            if (__instance == null)
                return;

            try
            {
                TraitCatalog.ResetCache();
                IconCatalog.ResetCache();
                TraitShopCatalog.EnsureLibrary();
                InjectAll(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to inject TraitLocker Soul Shop entries: {ex}");
            }
        }

        private static void InjectAll(SoulShopOmniUIWindowController window)
        {
            VerticalLayoutGroup layout =
                AccessTools.PropertyGetter(
                        typeof(BaseOmniUIWindowController<BaseOmniUICategoryEntry, SoulShopOmniUIEntry>),
                        "EntryLayoutGroup")
                    ?.Invoke(window, null) as VerticalLayoutGroup;

            if (layout == null)
            {
                Plugin.Log?.LogWarning("EntryLayoutGroup was null.");
                return;
            }

            // Always clone ChooseYourClass (110) — choose+toggle family (0.6.3 confirmed).
            SoulShopOmniUIEntry classTemplate = FindEntry(layout, TraitShopCatalog.ChooseClassTemplateType);
            SoulShopOmniUIEntry fallback = FindEntry(layout, TraitShopCatalog.FallbackTemplateType)
                ?? FindAnyVanilla(layout);
            SoulShopOmniUIEntry template = classTemplate ?? fallback;

            if (template == null)
            {
                Plugin.Log?.LogError("No SoulShopOmniUIEntry template found (need ChooseYourClass 110).");
                return;
            }

            if (classTemplate == null)
                Plugin.Log?.LogWarning("ChooseYourClass (110) missing — falling back to another entry shell.");

            EnsureUiEntry(
                window,
                layout,
                template,
                TraitShopCatalog.ChooseClassTemplateType,
                TraitShopCatalog.TraitOneEntryName);

            EnsureUiEntry(
                window,
                layout,
                template,
                TraitShopCatalog.AnchorAfterSoulShopType,
                TraitShopCatalog.TraitTwoEntryName);

            ReorderAfterChooseYourSpell(layout);
            RefreshEntryArray(window, layout);
            RebindAllCustomEntries(layout);
            EnsureChromeOnCustomEntries(layout);
            TraitPickerCatalog.EnsureReady("SoulShop.CreateEntries");
            UiModExperiments.OnSoulShopEntriesReady("SoulShop.CreateEntries");
        }

        private static void EnsureChromeOnCustomEntries(VerticalLayoutGroup layout)
        {
            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && TraitShopCatalog.IsCustomEntry(existing[i]))
                    SoulShopEntryChromeUtil.ApplyChrome(existing[i], "CreateEntries", false);
            }
        }

        private static void ReorderAfterChooseYourSpell(VerticalLayoutGroup layout)
        {
            SoulShopOmniUIEntry spellEntry = null;
            SoulShopOmniUIEntry traitOne = null;
            SoulShopOmniUIEntry traitTwo = null;

            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                SoulShopOmniUIEntry e = existing[i];
                if (e == null)
                    continue;
                TraitSlot slot = TraitShopCatalog.SlotOf(e);
                if (slot == TraitSlot.One)
                    traitOne = e;
                else if (slot == TraitSlot.Two)
                    traitTwo = e;
                else if (e.SoulShopType == TraitShopCatalog.AnchorAfterSoulShopType)
                    spellEntry = e;
            }

            if (spellEntry == null)
            {
                Plugin.Log?.LogWarning("ChooseYourSpell entry not found; leaving custom rows at end.");
                return;
            }

            int anchor = spellEntry.transform.GetSiblingIndex();
            int next = anchor + 1;
            if (traitOne != null)
                traitOne.transform.SetSiblingIndex(next++);
            if (traitTwo != null)
                traitTwo.transform.SetSiblingIndex(next);
        }

        private static SoulShopOmniUIEntry FindEntry(VerticalLayoutGroup layout, SoulShopType type)
        {
            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].SoulShopType == type
                    && !TraitShopCatalog.IsCustomEntry(existing[i]))
                    return existing[i];
            }

            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].SoulShopType == type)
                    return existing[i];
            }

            return null;
        }

        private static SoulShopOmniUIEntry FindAnyVanilla(VerticalLayoutGroup layout)
        {
            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && !TraitShopCatalog.IsCustomEntry(existing[i]))
                    return existing[i];
            }

            return existing.Length > 0 ? existing[0] : null;
        }

        private static void EnsureUiEntry(
            SoulShopOmniUIWindowController window,
            VerticalLayoutGroup layout,
            SoulShopOmniUIEntry template,
            SoulShopType shopType,
            string goName)
        {
            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].gameObject != null
                    && string.Equals(existing[i].gameObject.name, goName, StringComparison.Ordinal))
                {
                    RebindChildButtons(existing[i], shopType);
                    return;
                }
            }

            GameObject cloneGo = UnityEngine.Object.Instantiate(template.gameObject, layout.transform, false);
            cloneGo.name = goName;
            cloneGo.SetActive(true);

            SoulShopOmniUIEntry clone = cloneGo.GetComponent<SoulShopOmniUIEntry>();
            if (clone == null)
            {
                UnityEngine.Object.Destroy(cloneGo);
                return;
            }

            SoulShopTypeField(clone) = shopType;
            // Keep choose+toggle behavior from the 110 template (best-effort).
            TrySetIsToggle(clone, true);

            // Initialize rebuilds m_buttonArray (null → filled); may reset child SoulShopTypes.
            clone.Initialize(window);
            RebindChildButtons(clone, shopType);
        }

        private static void TrySetIsToggle(SoulShopOmniUIEntry entry, bool value)
        {
            try
            {
                FieldInfo field = AccessTools.Field(typeof(SoulShopOmniUIEntry), "m_isToggle")
                    ?? AccessTools.Field(typeof(SoulShopOmniUIEntry), "<IsToggle>k__BackingField");
                if (field != null && field.FieldType == typeof(bool))
                    field.SetValue(entry, value);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Could not set m_isToggle: {ex.Message}");
            }
        }

        private static void RebindAllCustomEntries(VerticalLayoutGroup layout)
        {
            SoulShopOmniUIEntry[] existing = layout.GetComponentsInChildren<SoulShopOmniUIEntry>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                SoulShopOmniUIEntry entry = existing[i];
                if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                    continue;
                RebindChildButtons(entry, TraitShopCatalog.GateType(TraitShopCatalog.SlotOf(entry)));
            }
        }

        /// <summary>
        /// Rebind every child control that carries a SoulShopType (buy / choose / equip-toggle / etc.)
        /// so child controls stay bound to the clone entry. Confirms on these rows never buy.
        /// Always force ParentEntry onto the clone entry even when SoulShopType was already correct.
        /// </summary>
        private static void RebindChildButtons(SoulShopOmniUIEntry entry, SoulShopType shopType)
        {
            try
            {
                // Only OmniUIButton controls carry SoulShopType / ParentEntry — avoid
                // AccessTools spam on Image/TMP (1.0.9 LogOutput noise).
                OmniUIButton[] buttons = entry.GetComponentsInChildren<OmniUIButton>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    OmniUIButton btn = buttons[i];
                    if (btn == null)
                        continue;

                    TrySetSoulShopType(btn, shopType);
                    TrySetParentEntry(btn, entry);
                }

            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"RebindChildButtons failed: {ex.Message}");
            }
        }

        private static readonly Dictionary<Type, PropertyInfo> SoulShopTypeProps =
            new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, FieldInfo> SoulShopTypeFields =
            new Dictionary<Type, FieldInfo>();
        private static readonly Dictionary<Type, PropertyInfo> ParentEntryProps =
            new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, FieldInfo> ParentEntryFields =
            new Dictionary<Type, FieldInfo>();

        private static bool TrySetSoulShopType(object target, SoulShopType shopType)
        {
            Type type = target.GetType();
            bool wrote = false;

            PropertyInfo prop;
            if (!SoulShopTypeProps.TryGetValue(type, out prop))
            {
                prop = type.GetProperty("SoulShopType",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                SoulShopTypeProps[type] = prop;
            }
            if (prop != null && prop.PropertyType == typeof(SoulShopType) && prop.CanWrite)
            {
                prop.SetValue(target, shopType, null);
                wrote = true;
            }

            FieldInfo field;
            if (!SoulShopTypeFields.TryGetValue(type, out field))
            {
                Type walk = type;
                field = null;
                while (walk != null && walk != typeof(object) && field == null)
                {
                    field = walk.GetField("m_soulShopType",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        ?? walk.GetField("SoulShopType",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        ?? walk.GetField("<SoulShopType>k__BackingField",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    walk = walk.BaseType;
                }
                SoulShopTypeFields[type] = field;
            }

            if (field != null && field.FieldType == typeof(SoulShopType))
            {
                field.SetValue(target, shopType);
                wrote = true;
            }

            return wrote;
        }

        private static bool TrySetParentEntry(object target, SoulShopOmniUIEntry entry)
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
                return true;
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
                        ?? walk.GetField("ParentEntry",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        ?? walk.GetField("<ParentEntry>k__BackingField",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    walk = walk.BaseType;
                }
                ParentEntryFields[type] = field;
            }

            if (field != null && field.FieldType.IsInstanceOfType(entry))
            {
                field.SetValue(target, entry);
                return true;
            }

            return false;
        }

        private static void RefreshEntryArray(SoulShopOmniUIWindowController window, VerticalLayoutGroup layout)
        {
            SoulShopOmniUIEntry[] entries = layout.GetComponentsInChildren<SoulShopOmniUIEntry>();
            window.EntryArray = entries;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] != null)
                    entries[i].SetEntryIndex(i);
            }
        }
    }
}
