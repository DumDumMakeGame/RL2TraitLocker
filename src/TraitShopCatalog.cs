using System;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// Trait slots for the two custom Soul Shop rows. Not SoulShopType save ids.
    /// Sovereign Selection follows Preferential Treatment (110) owned.
    /// Predestined Predilection follows Existential Appeasement (120) owned.
    /// Rows are identified by GameObject name, not by a custom enum value.
    /// </summary>
    internal enum TraitSlot
    {
        None = 0,
        One = 1,
        Two = 2,
    }

    /// <summary>
    /// Custom Soul Shop rows cloned from Preferential Treatment (110):
    ///   Sovereign Selection (trait slot 1)
    ///   Predestined Predilection (trait slot 2)
    /// 110/120 remain vanilla Preferential Treatment / Existential Appeasement.
    /// TraitLocker does not write SoulShopTable rows for these clones.
    /// </summary>
    internal static class TraitShopCatalog
    {
        public const string TraitOneEntryName = "SoulShopOmniUIEntry_SovereignSelection";
        public const string TraitTwoEntryName = "SoulShopOmniUIEntry_PredestinedPredilection";

        /// <summary>Vanilla Preferential Treatment — clone source and slot-1 owned gate.</summary>
        public const SoulShopType ChooseClassTemplateType = SoulShopType.ChooseYourClass;

        /// <summary>Vanilla Existential Appeasement — slot-2 owned gate; insert after this.</summary>
        public const SoulShopType AnchorAfterSoulShopType = SoulShopType.ChooseYourSpell;

        public const SoulShopType FallbackTemplateType = SoulShopType.BaseStats01MaxUp;

        public const int CustomUpgradeBaseCost = 0;

        public const string TraitOneDisplayName = "Sovereign Selection";
        public const string TraitTwoDisplayName = "Predestined Predilection";

        public static string ToTwoLineListTitle(string oneLine)
        {
            if (string.IsNullOrEmpty(oneLine))
                return oneLine ?? string.Empty;
            int sp = oneLine.IndexOf(' ');
            if (sp <= 0 || sp >= oneLine.Length - 1)
                return oneLine;
            return oneLine.Substring(0, sp) + "\n" + oneLine.Substring(sp + 1);
        }

        public static string GetListTitleOverride(TraitSlot slot)
        {
            return ToTwoLineListTitle(GetDisplayTitle(slot));
        }

        public const string TraitOneLockedListTitle = "Buy preferential treatment to unlock.";
        public const string TraitTwoLockedListTitle = "Buy existential appeasement to unlock.";

        /// <summary>
        /// List title while the matching gate upgrade is unowned.
        /// Unlocked rows keep GetListTitleOverride.
        /// </summary>
        public static string GetLockedListTitle(TraitSlot slot)
        {
            if (slot == TraitSlot.One)
                return TraitOneLockedListTitle;
            if (slot == TraitSlot.Two)
                return TraitTwoLockedListTitle;
            return string.Empty;
        }

        public const string SharedFlavor = "You always had a favorite (trait).";
        public const string SharedDescription =
            "Lock the right-most hero during Character Select to always have a specific Trait.";

        public const string LockTraitOneLabel = "LOCK TRAIT 1";
        public const string LockTraitTwoLabel = "LOCK TRAIT 2";

        public const string TraitOneStatsValue = LockTraitOneLabel;
        public const string TraitTwoStatsValue = LockTraitTwoLabel;

        public const float TraitOneStatGain = 1f;
        public const float TraitTwoStatGain = 1f;

        public const string TraitOneInternalName = "TraitLocker_SovereignSelection";
        public const string TraitTwoInternalName = "TraitLocker_PredestinedPredilection";

        public static SoulShopData TraitOneData { get; private set; }
        public static SoulShopData TraitTwoData { get; private set; }

        public static void CreateShopDataShells()
        {
            TraitOneData = ScriptableObject.CreateInstance<SoulShopData>();
            ApplyTextAndStats(TraitOneData, TraitOneInternalName, 1010, baseCost: CustomUpgradeBaseCost,
                unlockLevel: 0, firstLevelStatGain: TraitOneStatGain,
                statsLabel: TraitOneStatsValue,
                title: TraitOneDisplayName, flavor: SharedFlavor, description: SharedDescription);

            TraitTwoData = ScriptableObject.CreateInstance<SoulShopData>();
            ApplyTextAndStats(TraitTwoData, TraitTwoInternalName, 1011, baseCost: CustomUpgradeBaseCost,
                unlockLevel: 0, firstLevelStatGain: TraitTwoStatGain, statsLabel: TraitTwoStatsValue,
                title: TraitTwoDisplayName, flavor: SharedFlavor, description: SharedDescription);
        }

        public static string GetDisplayTitle(TraitSlot slot)
        {
            if (slot == TraitSlot.One)
                return TraitOneDisplayName;
            if (slot == TraitSlot.Two)
                return TraitTwoDisplayName;
            return string.Empty;
        }

        public static string GetDescriptionBody(TraitSlot slot)
        {
            if (slot == TraitSlot.One || slot == TraitSlot.Two)
                return CombineFlavorAndDescription(SharedFlavor, SharedDescription);
            return string.Empty;
        }

        public static string GetStatsTitleLabel(TraitSlot slot)
        {
            if (slot == TraitSlot.One)
                return LockTraitOneLabel;
            if (slot == TraitSlot.Two)
                return LockTraitTwoLabel;
            return string.Empty;
        }

        public static SoulShopData GetShell(TraitSlot slot)
        {
            if (slot == TraitSlot.One)
                return TraitOneData;
            if (slot == TraitSlot.Two)
                return TraitTwoData;
            return null;
        }

        public static string CombineFlavorAndDescription(string flavor, string description)
        {
            if (string.IsNullOrEmpty(flavor))
                return BoldSecondParagraph(description ?? string.Empty);
            if (string.IsNullOrEmpty(description))
                return BoldSecondParagraph(flavor);
            return BoldSecondParagraph(flavor + "\n\n" + description);
        }

        public static string BoldSecondParagraph(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            int split = text.IndexOf("\n\n", StringComparison.Ordinal);
            if (split < 0)
                return text;

            string first = text.Substring(0, split);
            string second = text.Substring(split + 2);
            if (string.IsNullOrEmpty(second))
                return first;

            string trimmed = second.TrimStart();
            if (trimmed.StartsWith("<b>", StringComparison.OrdinalIgnoreCase))
                return first + "\n\n" + second;

            return first + "\n\n" + "<b>" + second + "</b>";
        }

        public static bool IsCustomEntry(SoulShopOmniUIEntry entry)
        {
            return SlotOf(entry) != TraitSlot.None;
        }

        public static TraitSlot SlotOf(SoulShopOmniUIEntry entry)
        {
            if (entry == null || entry.gameObject == null)
                return TraitSlot.None;
            string name = entry.gameObject.name ?? string.Empty;
            if (name == TraitOneEntryName
                || name.StartsWith(TraitOneEntryName, StringComparison.Ordinal))
                return TraitSlot.One;
            if (name == TraitTwoEntryName
                || name.StartsWith(TraitTwoEntryName, StringComparison.Ordinal))
                return TraitSlot.Two;
            return TraitSlot.None;
        }

        public static TraitSlot SlotOf(Component component)
        {
            if (component == null)
                return TraitSlot.None;
            SoulShopOmniUIEntry entry = component as SoulShopOmniUIEntry
                ?? component.GetComponentInParent<SoulShopOmniUIEntry>();
            return SlotOf(entry);
        }

        /// <summary>Vanilla SoulShopType whose owned level gates this trait slot.</summary>
        public static SoulShopType GateType(TraitSlot slot)
        {
            if (slot == TraitSlot.Two)
                return AnchorAfterSoulShopType;
            return ChooseClassTemplateType;
        }

        /// <summary>
        /// TL-568 / TL-571: owned, not equipped. Reads vanilla SoulShopTable rows 110 and 120 only.
        /// </summary>
        public static bool HasOwnedGate(TraitSlot slot)
        {
            if (slot != TraitSlot.One && slot != TraitSlot.Two)
                return false;
            ModeSaveData mode = SaveManager.ModeSaveData;
            if (mode == null)
                return false;
            SoulShopObj obj = mode.GetSoulShopObj(GateType(slot));
            return obj != null && obj.CurrentOwnedLevel > 0;
        }

        public static bool HasOwnedGate(SoulShopOmniUIEntry entry)
        {
            return HasOwnedGate(SlotOf(entry));
        }

        public static void EnsureLibrary()
        {
            if (TraitOneData == null || TraitTwoData == null)
                CreateShopDataShells();
            IconCatalog.TryRegisterIcons();
        }

        /// <summary>
        /// In-memory shells only. Does not add SoulShopLibrary keys or SoulShopTable rows.
        /// </summary>
        private static void ApplyTextAndStats(
            SoulShopData data,
            string name,
            int position,
            int baseCost,
            int unlockLevel,
            float firstLevelStatGain,
            string statsLabel,
            string title,
            string flavor,
            string description)
        {
            data.name = name;
            data.Name = name;
            data.Disabled = false;
            data.FirstLevelStatGain = firstLevelStatGain;
            data.AdditionalLevelStatGain = 0f;
            data.Position = position;
            data.BaseCost = baseCost;
            data.ScalingCost = 0;
            data.MaxLevel = 1;
            data.UnlockLevel = unlockLevel;
            data.OverloadMaxLevel = 1;
            data.MaxLevelScalingCap = 0;
            data.MaxSoulCostCap = 0;
            data.TotalCostCapFalseOverloadFalse = 0;
            data.TotalCostCapTrueOverloadFalse = 0;

            data.Title = title;
            data.Description = CombineFlavorAndDescription(flavor, description);
            data.StatsTitle = statsLabel;

        }
    }
}
