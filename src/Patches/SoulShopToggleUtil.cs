using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace TraitLocker.Patches
{
    /// <summary>
    /// Enable-disable ToggleButton on cloned-110 custom rows.
    /// 1.0.11: hidden until purchased; equip flip on confirm via parent-entry resolve;
    /// re-ensure immediately after buy so toggle is clickable without shop reopen.
    /// </summary>
    internal static class SoulShopToggleUtil
    {
        public static void ClearConfirmGuard()
        {
            // 1.0.13+: SELECT replaced toggle confirm; guard field removed (was CS0414 unused).
        }

        /// <summary>
        /// Post-purchase path: apply owned chrome (title + name + SELECT). Toggle stays gone.
        /// </summary>
        public static void EnsureToggleAfterPurchase(SoulShopOmniUIEntry entry, string reason)
        {
            if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                return;
            SoulShopEntryChromeUtil.ApplyChrome(entry, "post-buy." + reason);
        }

        public static void ScheduleEnsureAfterPurchase(SoulShopOmniUIEntry entry, string reason)
        {
            if (entry == null || Plugin.Instance == null)
            {
                EnsureToggleAfterPurchase(entry, reason);
                return;
            }

            EnsureToggleAfterPurchase(entry, reason + ".immediate");
            Plugin.Instance.StartCoroutine(EnsureAfterPurchaseNextFrames(entry, reason));
        }

        private static System.Collections.IEnumerator EnsureAfterPurchaseNextFrames(
            SoulShopOmniUIEntry entry,
            string reason)
        {
            // Same-frame vanilla Buy/UpdateState can re-hide or deactivate after our postfix.
            yield return null;
            if (entry != null)
            {
                try { entry.UpdateState(); }
                catch { /* ignore */ }
                EnsureToggleAfterPurchase(entry, reason + ".frame+1");
            }

            yield return null;
            if (entry != null)
                EnsureToggleAfterPurchase(entry, reason + ".frame+2");
        }

        private static void ForceParentCanvasGroups(Component toggle)
        {
            if (toggle == null)
                return;

            try
            {
                Transform t = toggle.transform;
                while (t != null)
                {
                    CanvasGroup cg = t.GetComponent<CanvasGroup>();
                    if (cg != null)
                    {
                        cg.interactable = true;
                        cg.blocksRaycasts = true;
                    }

                    // Stop at entry root — don't poke the whole shop window.
                    if (t.GetComponent<SoulShopOmniUIEntry>() != null)
                        break;
                    t = t.parent;
                }
            }
            catch
            {
                // ignore
            }
        }

        public static void EnsureToggleForCustomEntry(SoulShopOmniUIEntry entry)
        {
            // 1.0.13: Toggle removed — chrome owns visibility (SELECT / hide).
            if (entry != null)
                SoulShopEntryChromeUtil.ApplyChrome(entry, "EnsureToggle→Chrome");
        }

        public static void HandleUpdateStatePostfix(SoulShopOmniUIToggleButton toggle)
        {
            if (toggle == null)
                return;

            SoulShopOmniUIEntry parent = ResolveParentEntry(toggle);
            if (parent == null || !TraitShopCatalog.IsCustomEntry(parent))
                return;

            // Never let vanilla re-show toggle as equip switch on custom rows.
            if (parent != null)
                SoulShopEntryChromeUtil.ApplyChrome(parent, "Toggle.UpdateState");
        }

        /// <summary>Flip CurrentEquippedLevel — unused for custom rows in 1.0.13 (SELECT replaces toggle).</summary>
        public static bool HandleConfirm(SoulShopOmniUIToggleButton toggle)
        {
            if (toggle != null && SoulShopEntryChromeUtil.IsSelectButton(toggle))
                return SoulShopEntryChromeUtil.HandleSelectConfirm(toggle);

            if (ChooseButtonUtil.ResolveSlot(toggle) != TraitSlot.None)
                return false;
            return true;
        }

        private static SoulShopType ReadEntryShopType(SoulShopOmniUIEntry entry)
        {
            if (entry == null)
                return SoulShopType.None;

            try
            {
                // Prefer backing field — property can disagree after clone/rebind.
                FieldInfo field = AccessTools.Field(typeof(SoulShopOmniUIEntry), "m_soulShopType")
                    ?? AccessTools.Field(typeof(SoulShopOmniUIEntry), "<SoulShopType>k__BackingField");
                if (field != null && field.FieldType == typeof(SoulShopType))
                    return (SoulShopType)field.GetValue(entry);
            }
            catch
            {
                // fall through
            }

            try
            {
                return entry.SoulShopType;
            }
            catch
            {
                return SoulShopType.None;
            }
        }

        /// <summary>Prefer parent entry identity — Toggle often lacks a writable SoulShopType.</summary>
        public static TraitSlot ResolveCustomSlot(SoulShopOmniUIToggleButton toggle, SoulShopOmniUIEntry parent)
        {
            TraitSlot fromParent = TraitShopCatalog.SlotOf(parent);
            if (fromParent != TraitSlot.None)
                return fromParent;
            return TraitShopCatalog.SlotOf(toggle);
        }

        public static SoulShopOmniUIEntry ResolveParentEntry(SoulShopOmniUIToggleButton toggle)
        {
            if (toggle == null)
                return null;

            try
            {
                PropertyInfo parentProp = AccessTools.Property(toggle.GetType(), "ParentEntry");
                object parent = parentProp?.GetValue(toggle, null);
                if (parent == null)
                {
                    FieldInfo parentField = AccessTools.Field(toggle.GetType(), "ParentEntry")
                        ?? AccessTools.Field(toggle.GetType(), "m_parentEntry")
                        ?? AccessTools.Field(toggle.GetType(), "<ParentEntry>k__BackingField");
                    // Walk declaring types for ParentEntry without AccessTools spam on missing names.
                    if (parentField == null)
                    {
                        Type t = toggle.GetType();
                        while (t != null && t != typeof(object) && parentField == null)
                        {
                            parentField = t.GetField("m_parentEntry",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                                ?? t.GetField("ParentEntry",
                                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                                ?? t.GetField("<ParentEntry>k__BackingField",
                                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                            t = t.BaseType;
                        }
                    }

                    parent = parentField?.GetValue(toggle);
                }

                if (parent is SoulShopOmniUIEntry entryFromField)
                    return entryFromField;
            }
            catch
            {
                // fall through to hierarchy
            }

            try
            {
                return toggle.GetComponentInParent<SoulShopOmniUIEntry>();
            }
            catch
            {
                return null;
            }
        }

        private static void SetToggleAvailable(SoulShopOmniUIToggleButton toggle, bool available)
        {
            if (toggle == null)
                return;

            try
            {
                if (toggle.gameObject != null && toggle.gameObject.activeSelf != available)
                    toggle.gameObject.SetActive(available);
            }
            catch
            {
                // ignore
            }

            SetIsButtonActive(toggle, available);

            if (!available)
            {
                try
                {
                    CanvasGroup[] groups = toggle.GetComponentsInChildren<CanvasGroup>(true);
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
        }

        private static SoulShopOmniUIToggleButton ReadToggleButton(SoulShopOmniUIEntry entry)
        {
            try
            {
                FieldInfo f = AccessTools.Field(typeof(SoulShopOmniUIEntry), "m_toggleButton");
                SoulShopOmniUIToggleButton toggle = f?.GetValue(entry) as SoulShopOmniUIToggleButton;
                if (toggle != null)
                    return toggle;
            }
            catch
            {
                // fall through
            }

            return entry.GetComponentInChildren<SoulShopOmniUIToggleButton>(true);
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
            catch
            {
                // ignore
            }
        }

        private static void EnsureInButtonArray(SoulShopOmniUIEntry entry, OmniUIButton toggle)
        {
            if (entry == null || toggle == null)
                return;

            try
            {
                FieldInfo arrField = AccessTools.Field(typeof(BaseOmniUIEntry), "m_buttonArray")
                    ?? AccessTools.Field(entry.GetType(), "m_buttonArray");
                if (arrField == null)
                    return;

                OmniUIButton[] arr = arrField.GetValue(entry) as OmniUIButton[];
                if (arr == null)
                {
                    arrField.SetValue(entry, new OmniUIButton[] { toggle });
                    return;
                }

                for (int i = 0; i < arr.Length; i++)
                {
                    if (ReferenceEquals(arr[i], toggle))
                        return;
                }

                var list = new List<OmniUIButton>(arr.Length + 1);
                list.AddRange(arr);
                list.Add(toggle);
                arrField.SetValue(entry, list.ToArray());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[TOGGLE] EnsureInButtonArray failed: {ex.Message}");
            }
        }

        private static bool IsInButtonArray(SoulShopOmniUIEntry entry, OmniUIButton toggle)
        {
            try
            {
                FieldInfo arrField = AccessTools.Field(typeof(BaseOmniUIEntry), "m_buttonArray")
                    ?? AccessTools.Field(entry.GetType(), "m_buttonArray");
                OmniUIButton[] arr = arrField?.GetValue(entry) as OmniUIButton[];
                if (arr == null)
                    return false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (ReferenceEquals(arr[i], toggle))
                        return true;
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        public static void ForceInteractable(OmniUIButton button)
        {
            if (button == null)
                return;

            SetIsButtonActive(button, true);

            try
            {
                if (button.gameObject != null && !button.gameObject.activeSelf)
                    button.gameObject.SetActive(true);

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
                // ignore raycast best-effort
            }
        }

        private static void SetIsButtonActive(OmniUIButton button, bool value)
        {
            if (button == null)
                return;

            try
            {
                PropertyInfo activeProp = AccessTools.Property(typeof(OmniUIButton), "IsButtonActive");
                if (activeProp != null && activeProp.CanWrite)
                    activeProp.SetValue(button, value, null);
                else
                    AccessTools.Method(typeof(OmniUIButton), "set_IsButtonActive", new[] { typeof(bool) })
                        ?.Invoke(button, new object[] { value });
            }
            catch
            {
                // ignore
            }
        }

        public static bool ReadIsButtonActive(OmniUIButton button)
        {
            try
            {
                PropertyInfo activeProp = AccessTools.Property(typeof(OmniUIButton), "IsButtonActive");
                if (activeProp != null)
                    return (bool)activeProp.GetValue(button, null);
            }
            catch
            {
                // ignore
            }

            return false;
        }

        private static void TrySetSoulShopType(object target, SoulShopType shopType)
        {
            if (target == null)
                return;

            try
            {
                Type type = target.GetType();
                PropertyInfo prop = type.GetProperty("SoulShopType",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.PropertyType == typeof(SoulShopType) && prop.CanWrite)
                    prop.SetValue(target, shopType, null);

                FieldInfo field = null;
                Type walk = type;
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
            if (target == null || entry == null)
                return;

            try
            {
                Type type = target.GetType();
                PropertyInfo prop = type.GetProperty("ParentEntry",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.CanWrite && prop.PropertyType.IsInstanceOfType(entry))
                {
                    prop.SetValue(target, entry, null);
                    return;
                }

                FieldInfo field = null;
                Type walk = type;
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

                if (field != null && field.FieldType.IsInstanceOfType(entry))
                    field.SetValue(target, entry);
            }
            catch
            {
                // ignore
            }
        }
    }
}
