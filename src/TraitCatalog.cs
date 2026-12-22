using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// Selectable TraitType list + display names for LOCK TRAIT cycling / PlayerCard / picker source.
    /// 1.0.87 (TL-157): only runtime heir-spawnable traits — <c>TraitData.Rarity ∈ {1,2,3}</c>
    /// (same bucket rule as <c>CharacterCreator.GetRandomTraits</c>). Soft-disabled rarity
    /// 51/91/92/93 rows (incl. loc DISABLED / placeholder) stay out via that gate.
    /// Product exclusion: <see cref="TraitType.Antique"/> (valid in-game; out of mod scope).
    /// 1.0.88 (TL-147): PlayerCard / picker rows prepend None then Random via
    /// <see cref="TraitPickerCatalog"/> — this list stays concrete spawnable traits only.
    /// </summary>
    internal static class TraitCatalog
    {
        private static List<TraitType> _traits;
        private static Dictionary<TraitType, HashSet<TraitType>> _incompat;
        private static readonly System.Random RerollRng = new System.Random();
        private static readonly MethodInfo AreTraitsCompatibleMethod =
            AccessTools.Method(typeof(CharacterCreator), "AreTraitsCompatible", new[] { typeof(TraitType), typeof(TraitType) });

        /// <summary>True when TraitData.Rarity is in the GetRandomTraits pool buckets {1,2,3}.</summary>
        public static bool IsHeirSpawnableRarity(int rarity)
        {
            return rarity == 1 || rarity == 2 || rarity == 3;
        }

        /// <summary>Product-scoped exclusion (not a spawn soft-disable).</summary>
        public static bool IsProductExcluded(TraitType trait)
        {
            return trait == TraitType.Antique;
        }

        public static IReadOnlyList<TraitType> GetSelectableTraits()
        {
            EnsureBuilt();
            return _traits;
        }

        /// <summary>
        /// PlayerCard / future picker rows: None + Random sentinels, then selectable traits.
        /// See <see cref="TraitPickerCatalog.GetPickerOptions"/>.
        /// </summary>
        public static IReadOnlyList<TraitPickerOption> GetPickerOptions()
        {
            return TraitPickerCatalog.GetPickerOptions();
        }

        public static TraitType Cycle(TraitType current, int delta)
        {
            EnsureBuilt();
            if (_traits.Count == 0)
                return TraitType.None;

            int idx = _traits.IndexOf(current);
            if (idx < 0)
                idx = 0;
            idx = (idx + delta) % _traits.Count;
            if (idx < 0)
                idx += _traits.Count;
            return _traits[idx];
        }

        public static string GetDisplayName(TraitType trait)
        {
            if (trait == TraitType.None)
                return "None";

            try
            {
                TraitData data = TraitLibrary.GetTraitData(trait);
                if (data != null)
                {
                    // TraitData field names vary slightly across builds — probe common ones.
                    string titleKey = ReadStringField(data, "Title")
                        ?? ReadStringField(data, "TitleLocID")
                        ?? ReadStringField(data, "Name");
                    if (!string.IsNullOrEmpty(titleKey))
                    {
                        try
                        {
                            string localized = LocalizationManager.GetString(titleKey, false, false);
                            if (!string.IsNullOrEmpty(localized) && localized != titleKey)
                                return localized;
                        }
                        catch
                        {
                            // ignore loc failures
                        }

                        if (!titleKey.StartsWith("LOC_", StringComparison.Ordinal))
                            return titleKey;
                    }

                    // Antique / known titles sometimes come from a helper.
                    var titleMethod = AccessTools.Method(data.GetType(), "GetTraitTitleLocID");
                    if (titleMethod != null)
                    {
                        string key = titleMethod.Invoke(data, null) as string;
                        if (!string.IsNullOrEmpty(key))
                        {
                            try
                            {
                                string localized = LocalizationManager.GetString(key, false, false);
                                if (!string.IsNullOrEmpty(localized))
                                    return localized;
                            }
                            catch
                            {
                                // ignore
                            }
                        }
                    }
                }
            }
            catch
            {
                // Retired: do not log per-trait NRE/miss (boot flood). Fall back to enum name.
            }

            return trait.ToString();
        }

        /// <summary>Localized trait description when TraitData exposes one; else empty.</summary>
        public static string GetDescription(TraitType trait)
        {
            if (trait == TraitType.None)
                return string.Empty;

            try
            {
                TraitData data = TraitLibrary.GetTraitData(trait);
                if (data == null)
                    return string.Empty;

                string descKey = ReadStringField(data, "Description")
                    ?? ReadStringField(data, "DescriptionLocID")
                    ?? ReadStringField(data, "Desc")
                    ?? ReadStringField(data, "Flavor");
                if (!string.IsNullOrEmpty(descKey))
                {
                    try
                    {
                        string localized = LocalizationManager.GetString(descKey, false, false);
                        if (!string.IsNullOrEmpty(localized) && localized != descKey)
                            return localized;
                    }
                    catch
                    {
                        // ignore loc failures
                    }

                    if (!descKey.StartsWith("LOC_", StringComparison.Ordinal))
                        return descKey;
                }

                var descMethod = AccessTools.Method(data.GetType(), "GetTraitDescriptionLocID")
                    ?? AccessTools.Method(data.GetType(), "GetDescriptionLocID");
                if (descMethod != null)
                {
                    string key = descMethod.Invoke(data, null) as string;
                    if (!string.IsNullOrEmpty(key))
                    {
                        try
                        {
                            string localized = LocalizationManager.GetString(key, false, false);
                            if (!string.IsNullOrEmpty(localized))
                                return localized;
                        }
                        catch
                        {
                            // ignore
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Trait description failed for {trait}: {ex.Message}");
            }

            return string.Empty;
        }

        private static string ReadStringField(object obj, string name)
        {
            var field = AccessTools.Field(obj.GetType(), name);
            return field?.GetValue(obj) as string;
        }

        public static bool AreCompatible(TraitType one, TraitType two)
        {
            if (one == TraitType.None || two == TraitType.None)
                return true;
            if (one == two)
                return false;

            try
            {
                if (AreTraitsCompatibleMethod != null)
                    return (bool)AreTraitsCompatibleMethod.Invoke(null, new object[] { one, two });
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"AreTraitsCompatible invoke failed: {ex.Message}");
            }

            return true;
        }

        /// <summary>
        /// TL-610: true when the cached both-directions set for <paramref name="owner"/> contains
        /// <paramref name="candidate"/>. Missing cache or key is not incompatible.
        /// </summary>
        public static bool CachedSetContains(TraitType owner, TraitType candidate)
        {
            EnsureBuilt();
            if (_incompat == null || owner == TraitType.None || candidate == TraitType.None)
                return false;

            HashSet<TraitType> set;
            if (!_incompat.TryGetValue(owner, out set) || set == null)
                return false;
            return set.Contains(candidate);
        }

        /// <summary>
        /// True when two concrete traits cannot sit together: same trait, or the cached
        /// both-directions set. Cache miss falls back to <see cref="AreCompatible"/>.
        /// None stays compatible.
        /// </summary>
        public static bool TraitsConflict(TraitType one, TraitType two)
        {
            EnsureBuilt();
            if (one == TraitType.None || two == TraitType.None)
                return false;
            if (one == two)
                return true;
            if (_incompat != null)
                return CachedSetContains(one, two);
            return !AreCompatible(one, two);
        }

        public static TraitType EnsureValid(TraitType preferred, TraitType otherSlot)
        {
            EnsureBuilt();
            if (preferred != TraitType.None
                && _traits.Contains(preferred)
                && preferred != otherSlot
                && !IsCachedIncompatible(preferred, otherSlot))
                return preferred;

            // TL-611: reroll TraitTwo from catalog traits that are not otherSlot and not in
            // otherSlot's cached incompatible set. Do not call the game reroll.
            return RerollCompatibleTrait(otherSlot);
        }

        private static bool IsCachedIncompatible(TraitType one, TraitType two)
        {
            if (one == TraitType.None || two == TraitType.None)
                return false;
            if (one == two)
                return true;
            if (_incompat == null)
                return !AreCompatible(one, two);
            return CachedSetContains(one, two);
        }

        private static TraitType RerollCompatibleTrait(TraitType otherSlot)
        {
            if (_traits == null || _traits.Count == 0)
                return TraitType.None;

            HashSet<TraitType> blocked = null;
            if (_incompat != null && otherSlot != TraitType.None)
                _incompat.TryGetValue(otherSlot, out blocked);

            var candidates = new List<TraitType>(_traits.Count);
            for (int i = 0; i < _traits.Count; i++)
            {
                TraitType trait = _traits[i];
                if (trait == otherSlot)
                    continue;
                if (blocked != null && blocked.Contains(trait))
                    continue;
                if (_incompat == null && otherSlot != TraitType.None && !AreCompatible(trait, otherSlot))
                    continue;
                candidates.Add(trait);
            }

            if (candidates.Count == 0)
                return _traits[0];

            return candidates[RerollRng.Next(candidates.Count)];
        }

        /// <summary>
        /// True when the library-ready rarity 1/2/3 catalog and both-directions
        /// incompatibility cache are both present. Config repair uses this gate.
        /// </summary>
        internal static bool HasTrimmedCatalogAndCache()
        {
            return _traits != null && _traits.Count > 0 && _incompat != null;
        }

        /// <summary>
        /// TL-630: true when the trimmed catalog is built and <paramref name="trait"/> is on it.
        /// None is not a catalog trait.
        /// </summary>
        internal static bool IsCatalogTrait(TraitType trait)
        {
            return HasTrimmedCatalogAndCache()
                && trait != TraitType.None
                && _traits.Contains(trait);
        }

        /// <summary>
        /// 1.0.174: picker description. Append gold text when the rounded gold percent is not 0.
        /// Three leading spaces stay outside the bold tags. Wrap `(`, the gold mark, then ` +XX%)`
        /// in `<b>` and `</b>`. No color tags.
        /// The gold mark is the Coin_Icon tag when TextGlyphLibrary returns one; otherwise `Gold`.
        /// An empty description still gets the gold text. None leaves the text unchanged.
        /// </summary>
        internal static string FormatPickerDescription(string sanitizedDesc, TraitType trait)
        {
            if (trait == TraitType.None)
                return sanitizedDesc ?? string.Empty;

            int percent;
            try
            {
                percent = Mathf.RoundToInt(TraitManager.GetActualTraitGoldGain(trait) * 100f);
            }
            catch
            {
                return sanitizedDesc ?? string.Empty;
            }

            if (percent == 0)
                return sanitizedDesc ?? string.Empty;

            string mark = "Gold";
            try
            {
                string icon = TextGlyphLibrary.GetTextGlyphRichTextString("Coin_Icon");
                if (!string.IsNullOrEmpty(icon) && icon.IndexOf('<') >= 0 && icon.IndexOf('>') > icon.IndexOf('<'))
                    mark = icon;
            }
            catch
            {
                mark = "Gold";
            }

            string sign = percent > 0 ? "+" : string.Empty;
            string gold = "   <b>(" + mark + " " + sign + percent.ToString() + "%)</b>";
            return (sanitizedDesc ?? string.Empty) + gold;
        }

        /// <summary>
        /// Random catalog trait that is not <paramref name="otherSlot"/> and is not in
        /// that trait's cached incompatible set. Does not write config.
        /// </summary>
        internal static TraitType RerollCompatibleWith(TraitType otherSlot)
        {
            EnsureBuilt();
            return RerollCompatibleTrait(otherSlot);
        }

        /// <summary>
        /// Cached both-directions incompatible set for <paramref name="owner"/>.
        /// Missing cache or key returns false. The set is the live cache; do not mutate it.
        /// </summary>
        internal static bool TryGetCachedIncompatibleSet(TraitType owner, out HashSet<TraitType> set)
        {
            set = null;
            EnsureBuilt();
            if (_incompat == null || owner == TraitType.None)
                return false;
            return _incompat.TryGetValue(owner, out set) && set != null;
        }

        internal static void EnsureBuilt()
        {
            if (_traits != null)
                return;

            _traits = new List<TraitType>();
            foreach (TraitType value in Enum.GetValues(typeof(TraitType)))
            {
                if (value == TraitType.None)
                    continue;

                if (IsProductExcluded(value))
                    continue;

                TraitData data;
                try
                {
                    data = TraitLibrary.GetTraitData(value);
                }
                catch
                {
                    continue;
                }

                if (data == null)
                    continue;

                // Mirror GetRandomTraits: only Rarity 1/2/3 enter heir roll pools.
                int rarity;
                try
                {
                    rarity = data.Rarity;
                }
                catch
                {
                    continue;
                }

                if (!IsHeirSpawnableRarity(rarity))
                    continue;

                _traits.Add(value);
            }

            bool libraryReady = _traits.Count > 0;
            if (!libraryReady)
            {
                // Asset bundles not ready yet — temporary enum fallback (rarity re-filter on ResetCache).
                foreach (TraitType value in Enum.GetValues(typeof(TraitType)))
                {
                    if (value == TraitType.None || IsProductExcluded(value))
                        continue;
                    _traits.Add(value);
                }
            }

            // TL-610: both-directions cache for picker DisablePick and TraitTwo reroll.
            // TL-627: catalog incompatibility dump is gone. The cache stays.
            if (libraryReady)
            {
                BuildIncompatibilityCache();
            }
        }

        /// <summary>
        /// TL-610: fill catalog trait → incompatible catalog traits, inserting both directions.
        /// Off-catalog names stay out. None and Random are not catalog rows.
        /// </summary>
        private static void BuildIncompatibilityCache()
        {
            _incompat = new Dictionary<TraitType, HashSet<TraitType>>();
            if (_traits == null || _traits.Count == 0)
                return;

            var catalog = new HashSet<TraitType>();
            for (int i = 0; i < _traits.Count; i++)
            {
                TraitType trait = _traits[i];
                catalog.Add(trait);
                _incompat[trait] = new HashSet<TraitType>();
            }

            for (int i = 0; i < _traits.Count; i++)
            {
                TraitType trait = _traits[i];
                TraitType[] list;
                try
                {
                    BaseTrait data = TraitLibrary.GetTrait(trait);
                    if (data == null)
                        continue;
                    list = data.IncompatibleTraits;
                }
                catch
                {
                    continue;
                }

                if (list == null || list.Length == 0)
                    continue;

                for (int n = 0; n < list.Length; n++)
                {
                    TraitType other = list[n];
                    if (other == TraitType.None || other == trait)
                        continue;
                    if (!catalog.Contains(other))
                        continue;

                    _incompat[trait].Add(other);
                    HashSet<TraitType> reverse;
                    if (_incompat.TryGetValue(other, out reverse) && reverse != null)
                        reverse.Add(trait);
                }
            }
        }

        internal static void ResetCache()
        {
            _traits = null;
            _incompat = null;
            TraitPickerCatalog.ResetCache();
        }
    }
}
