using System;
using BepInEx.Configuration;

namespace TraitLocker
{
    /// <summary>
    /// Persists chosen traits in BepInEx config only.
    /// TL-578: one key per slot. -1 Random, 0 None, any other value is that trait id.
    /// TL-584: first read is after the selected save slot loads, not in Plugin.Awake.
    /// TL-585: keys live under [StoreName-UserID-SaveSlot].
    /// 1.0.154 TL-567: fresh defaults are Random.
    /// </summary>
    internal static class TraitLockerSave
    {
        private static ConfigEntry<int> _traitOne;
        private static ConfigEntry<int> _traitTwo;
        private static ConfigFile _config;
        private static string _section;
        private static bool _loaded;

        public static TraitType TraitOneChosen { get; private set; } = TraitType.None;
        public static TraitType TraitTwoChosen { get; private set; } = TraitType.None;

        /// <summary>Picker kind for slot 1 — Random/None/Trait. Derived from the single slot key.</summary>
        public static TraitPickerKind TraitOneKind { get; private set; } = TraitPickerKind.Random;

        /// <summary>Picker kind for slot 2 — Random/None/Trait. Derived from the single slot key.</summary>
        public static TraitPickerKind TraitTwoKind { get; private set; } = TraitPickerKind.Random;

        public static void LoadAfterSaveSlot(ConfigFile config)
        {
            if (config == null)
                return;

            string section = SaveSlotIdentity.BuildSectionName();
            if (_loaded && string.Equals(_section, section, StringComparison.Ordinal))
                return;

            _config = config;
            _section = section;
            _traitOne = config.Bind(
                section,
                "SoulShopTraitOne",
                -1,
                "Sovereign Selection pick. -1 Random, 0 None, any other value is that trait id.");
            _traitTwo = config.Bind(
                section,
                "SoulShopTraitTwo",
                -1,
                "Predestined Predilection pick. -1 Random, 0 None, any other value is that trait id.");

            ApplySlotValue(_traitOne.Value, traitOne: true);
            ApplySlotValue(_traitTwo.Value, traitOne: false);
            _loaded = true;

            Plugin.Log?.LogInfo(
                $"TraitLockerSave loaded TraitOne={TraitOneChosen}/{TraitOneKind} " +
                $"TraitTwo={TraitTwoChosen}/{TraitTwoKind}.");
        }

        /// <summary>
        /// TL-630: after the trimmed catalog is built, a saved slot id that is not a
        /// catalog trait, None, or Random is written as -1 (Random).
        /// </summary>
        public static void RepairOffCatalogSlotIds()
        {
            if (!TraitCatalog.HasTrimmedCatalogAndCache())
                return;
            RepairOffCatalogSlot(_traitOne, traitOne: true);
            RepairOffCatalogSlot(_traitTwo, traitOne: false);
        }

        private static void RepairOffCatalogSlot(ConfigEntry<int> entry, bool traitOne)
        {
            if (entry == null)
                return;

            int value = entry.Value;
            if (value == -1 || value == 0)
                return;
            if (Enum.IsDefined(typeof(TraitType), value)
                && TraitCatalog.IsCatalogTrait((TraitType)value))
                return;

            if (traitOne)
                SetTraitOneOption(TraitPickerOption.ForRandom());
            else
                SetTraitTwoOption(TraitPickerOption.ForRandom());
        }

        /// <summary>
        /// 1.0.165: when both slots are owned concrete locks whose traits conflict,
        /// set TraitTwo to Random. Leave TraitOne unchanged. Skip None, Random, a
        /// missing catalog, or a missing incompatibility cache.
        /// </summary>
        public static void RepairLockedConcreteIncompatiblePair()
        {
            if (!TraitCatalog.HasTrimmedCatalogAndCache())
                return;
            if (!TraitShopCatalog.HasOwnedGate(TraitSlot.One)
                || !TraitShopCatalog.HasOwnedGate(TraitSlot.Two))
                return;
            if (TraitOneKind != TraitPickerKind.Trait || TraitTwoKind != TraitPickerKind.Trait)
                return;
            if (TraitOneChosen == TraitType.None || TraitTwoChosen == TraitType.None)
                return;
            if (!TraitCatalog.TraitsConflict(TraitOneChosen, TraitTwoChosen))
                return;

            SetTraitTwoOption(TraitPickerOption.ForRandom());
        }

        public static void Save(ConfigFile config)
        {
            if (_traitOne == null || _traitTwo == null)
                return;

            _traitOne.Value = EncodeSlot(TraitOneKind, TraitOneChosen);
            _traitTwo.Value = EncodeSlot(TraitTwoKind, TraitTwoChosen);
            (config ?? _config)?.Save();
        }

        /// <summary>
        /// Legacy concrete setter — Kind=Trait when trait≠None, else Kind=None.
        /// Prefer <see cref="SetTraitOneOption"/> from the picker so Random is preserved.
        /// </summary>
        public static void SetTraitOne(TraitType trait)
        {
            if (trait == TraitType.None)
                SetTraitOneOption(TraitPickerOption.ForNone());
            else
                SetTraitOneOption(TraitPickerOption.ForTrait(trait));
        }

        /// <summary>
        /// Legacy concrete setter — Kind=Trait when trait≠None, else Kind=None.
        /// Prefer <see cref="SetTraitTwoOption"/> from the picker so Random is preserved.
        /// </summary>
        public static void SetTraitTwo(TraitType trait)
        {
            if (trait == TraitType.None)
                SetTraitTwoOption(TraitPickerOption.ForNone());
            else
                SetTraitTwoOption(TraitPickerOption.ForTrait(trait));
        }

        public static void SetTraitOneOption(TraitPickerOption opt)
        {
            TraitOneKind = opt.Kind;
            TraitOneChosen = opt.Kind == TraitPickerKind.Trait ? opt.Trait : TraitType.None;
            if (_traitOne != null)
                _traitOne.Value = EncodeSlot(TraitOneKind, TraitOneChosen);
        }

        public static void SetTraitTwoOption(TraitPickerOption opt)
        {
            TraitTwoKind = opt.Kind;
            TraitTwoChosen = opt.Kind == TraitPickerKind.Trait ? opt.Trait : TraitType.None;
            if (_traitTwo != null)
                _traitTwo.Value = EncodeSlot(TraitTwoKind, TraitTwoChosen);
        }

        /// <summary>Soul Shop label for a trait slot — Random stays "Random", not "None".</summary>
        public static string GetTraitSlotDisplayName(bool traitOne)
        {
            TraitPickerKind kind = traitOne ? TraitOneKind : TraitTwoKind;
            TraitType trait = traitOne ? TraitOneChosen : TraitTwoChosen;
            if (kind == TraitPickerKind.Random)
                return "Random";
            if (kind == TraitPickerKind.None)
                return "None";
            return TraitCatalog.GetDisplayName(trait);
        }

        public static TraitPickerOption GetTraitOneOption()
        {
            return ToOption(TraitOneKind, TraitOneChosen);
        }

        public static TraitPickerOption GetTraitTwoOption()
        {
            return ToOption(TraitTwoKind, TraitTwoChosen);
        }

        private static TraitPickerOption ToOption(TraitPickerKind kind, TraitType trait)
        {
            if (kind == TraitPickerKind.Random)
                return TraitPickerOption.ForRandom();
            if (kind == TraitPickerKind.None || trait == TraitType.None)
                return TraitPickerOption.ForNone();
            return TraitPickerOption.ForTrait(trait);
        }

        private static void ApplySlotValue(int value, bool traitOne)
        {
            TraitPickerKind kind;
            TraitType trait;
            DecodeSlot(value, out kind, out trait);
            if (traitOne)
            {
                TraitOneKind = kind;
                TraitOneChosen = trait;
            }
            else
            {
                TraitTwoKind = kind;
                TraitTwoChosen = trait;
            }
        }

        private static void DecodeSlot(int value, out TraitPickerKind kind, out TraitType trait)
        {
            if (value == -1)
            {
                kind = TraitPickerKind.Random;
                trait = TraitType.None;
                return;
            }
            if (value == 0)
            {
                kind = TraitPickerKind.None;
                trait = TraitType.None;
                return;
            }
            if (Enum.IsDefined(typeof(TraitType), value))
            {
                kind = TraitPickerKind.Trait;
                trait = (TraitType)value;
                return;
            }
            kind = TraitPickerKind.None;
            trait = TraitType.None;
        }

        private static int EncodeSlot(TraitPickerKind kind, TraitType trait)
        {
            if (kind == TraitPickerKind.Random)
                return -1;
            if (kind == TraitPickerKind.None || trait == TraitType.None)
                return 0;
            return (int)trait;
        }
    }
}
