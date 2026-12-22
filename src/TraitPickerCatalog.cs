using System;
using System.Collections.Generic;

namespace TraitLocker
{
    /// <summary>Picker row kind — sentinels never collide with real <see cref="TraitType"/> values.</summary>
    internal enum TraitPickerKind : byte
    {
        /// <summary>Clear / no trait. Maps to <see cref="TraitType.None"/> when applied.</summary>
        None = 0,

        /// <summary>Leave slot to vanilla random. Not a TraitType — Kind discriminates.</summary>
        Random = 1,

        /// <summary>Concrete selectable trait from TraitLibrary / TraitCatalog.</summary>
        Trait = 2,
    }

    /// <summary>
    /// One row for PlayerCard / future Hut-style trait picker list.
    /// <see cref="Trait"/> is meaningful only when <see cref="Kind"/> == <see cref="TraitPickerKind.Trait"/>.
    /// Random uses Kind=Random (Trait stays None as unused payload).
    /// None uses Kind=None and Trait=None.
    /// </summary>
    internal readonly struct TraitPickerOption : IEquatable<TraitPickerOption>
    {
        public TraitPickerKind Kind { get; }
        public TraitType Trait { get; }
        public string DisplayName { get; }

        private TraitPickerOption(TraitPickerKind kind, TraitType trait, string displayName)
        {
            Kind = kind;
            Trait = trait;
            DisplayName = displayName ?? string.Empty;
        }

        public static TraitPickerOption ForNone()
        {
            return new TraitPickerOption(TraitPickerKind.None, TraitType.None, "None");
        }

        public static TraitPickerOption ForRandom()
        {
            return new TraitPickerOption(TraitPickerKind.Random, TraitType.None, "Random");
        }

        public static TraitPickerOption ForTrait(TraitType trait)
        {
            return new TraitPickerOption(TraitPickerKind.Trait, trait, TraitCatalog.GetDisplayName(trait));
        }

        public bool IsSentinel => Kind == TraitPickerKind.None || Kind == TraitPickerKind.Random;

        /// <summary>
        /// PlayerCard / picker description. Sentinels match native trait paint:
        /// flavor + line break + bold effect (TRAITDUMP uses <c>&lt;b&gt;</c> on the second sentence).
        /// </summary>
        public string GetDescription()
        {
            if (Kind == TraitPickerKind.None)
                return TraitPickerCatalog.NoneDescription;
            if (Kind == TraitPickerKind.Random)
                return TraitPickerCatalog.RandomDescription;
            return TraitCatalog.GetDescription(Trait);
        }

        /// <summary>Preferred sprite name for sentinel icons (prefs / IconViewer).</summary>
        public string GetIconSpriteName()
        {
            if (Kind == TraitPickerKind.None)
                return TraitPickerCatalog.NoneIconSpriteName;
            if (Kind == TraitPickerKind.Random)
                return TraitPickerCatalog.RandomIconSpriteName;
            return null;
        }

        public bool Equals(TraitPickerOption other)
        {
            if (Kind != other.Kind)
                return false;
            if (Kind == TraitPickerKind.Trait)
                return Trait == other.Trait;
            return true;
        }

        public override bool Equals(object obj)
        {
            return obj is TraitPickerOption other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (int)Kind * 397;
                if (Kind == TraitPickerKind.Trait)
                    h ^= (int)Trait;
                return h;
            }
        }

        public override string ToString()
        {
            if (Kind == TraitPickerKind.Trait)
                return "Trait:" + Trait + "/" + DisplayName;
            return Kind.ToString();
        }
    }

    /// <summary>
    /// Ordered selectable list for PlayerCard + future SELECT→picker:
    /// <b>None</b>, <b>Random</b>, then all TraitCatalog selectable traits (TraitLibrary-backed).
    /// 1.0.88 (TL-147): None then Random are first/second ahead of spawnable Rarity 1–3 traits.
    /// </summary>
    internal static class TraitPickerCatalog
    {
        /// <summary>Prefs: None icon sprite name.</summary>
        public const string NoneIconSpriteName = "Skilltree_Locked_Icon";

        /// <summary>Prefs: Random icon sprite name.</summary>
        public const string RandomIconSpriteName = "Icon_Skilltree_RandomizeChildren";

        /// <summary>
        /// Prefs two-line copy; second sentence bold like native TRAITDUMP / PlayerCard rows.
        /// Uses <c>\n</c> between sentences (existing trait descs bold the effect clause).
        /// </summary>
        public const string NoneDescription =
            "Elevator music is a bit too exciting for you.\n" +
            "<b>Trait is empty during Character Select.</b>";

        /// <summary>
        /// Prefs two-line copy; second sentence bold like native TRAITDUMP / PlayerCard rows.
        /// </summary>
        public const string RandomDescription =
            "You thrive in the chaos of the world!\n" +
            "<b>Trait is random during Character Select.</b>";

        private static List<TraitPickerOption> _options;

        /// <summary>
        /// Full list: [None, Random, …traits…].
        /// Safe to call before assets exist — rebuilds when TraitCatalog gains data.
        /// </summary>
        public static IReadOnlyList<TraitPickerOption> GetPickerOptions()
        {
            EnsureBuilt(forceRebuildIfEmptyTraits: true);
            return _options;
        }

        /// <summary>Early hook — populate and cache picker options.</summary>
        public static void EnsureReady(string phase)
        {
            try
            {
                // After Awake, libraries are usually loaded — refresh TraitCatalog so picker
                // is not stuck on the empty-library enum fallback from boot.
                if (phase != null
                    && phase.IndexOf("Awake", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    TraitCatalog.ResetCache();
                    _options = null;
                }

                EnsureBuilt(forceRebuildIfEmptyTraits: true);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[TRAITPICKER] EnsureReady({phase}) failed: {ex.Message}");
            }
        }

        public static void ResetCache()
        {
            _options = null;
        }

        private static void EnsureBuilt(bool forceRebuildIfEmptyTraits)
        {
            IReadOnlyList<TraitType> traits = TraitCatalog.GetSelectableTraits();
            int traitCount = traits != null ? traits.Count : 0;
            int existingConcrete = CountTraitOptions(_options);

            if (_options != null && existingConcrete == traitCount && (traitCount > 0 || !forceRebuildIfEmptyTraits))
                return;

            // TL-147 / 1.0.88: None then Random, ahead of spawnable traits.
            var list = new List<TraitPickerOption>(traitCount + 2)
            {
                TraitPickerOption.ForNone(),
                TraitPickerOption.ForRandom(),
            };

            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                    list.Add(TraitPickerOption.ForTrait(traits[i]));
            }

            _options = list;
        }

        private static int CountTraitOptions(List<TraitPickerOption> options)
        {
            if (options == null)
                return -1;
            int n = 0;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Kind == TraitPickerKind.Trait)
                    n++;
            }

            return n;
        }
    }
}
