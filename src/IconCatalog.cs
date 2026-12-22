using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// FreeRelic icon for the two trait shop rows. TL-575 paints only the upgrade image m_icon.
    /// Does not write Soul Shop icon-library keys for custom save ids.
    /// </summary>
    internal static class IconCatalog
    {
        private static Sprite _freeRelic;
        private static bool _resolved;

        public static void TryRegisterIcons()
        {
            try
            {
                ResolveFreeRelic();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Icon register skipped: {ex.Message}");
            }
        }

        public static Sprite GetTraitRowSprite(TraitSlot slot)
        {
            Sprite free = ResolveFreeRelic();
            if (free != null)
                return free;

            // FB-062: FreeRelic unresolved — copy the vanilla gate icon so the row is not blank.
            SoulShopType from = TraitShopCatalog.GateType(slot);
            try
            {
                return IconLibrary.GetSoulShopIcon(from);
            }
            catch
            {
                return null;
            }
        }

        public static void PaintEntryIcon(SoulShopOmniUIEntry entry)
        {
            if (entry == null)
                return;
            TraitSlot slot = TraitShopCatalog.SlotOf(entry);
            if (slot == TraitSlot.None)
                return;
            Sprite sprite = GetTraitRowSprite(slot);
            if (sprite == null)
                return;

            try
            {
                // TL-575: write the trait sprite only onto the upgrade image m_icon.
                // Do not write m_iconGO or any child, including Icon/BG.
                FieldInfo iconField = AccessTools.Field(typeof(BaseOmniUIEntry), "m_icon")
                    ?? AccessTools.Field(entry.GetType(), "m_icon");
                ImageOrSprite(iconField?.GetValue(entry), sprite);
            }
            catch
            {
                // icon paint is non-fatal
            }
        }

        private static void ImageOrSprite(object icon, Sprite sprite)
        {
            if (icon is UnityEngine.UI.Image img)
                img.sprite = sprite;
            else if (icon is SpriteRenderer sr)
                sr.sprite = sprite;
        }

        private static Sprite ResolveFreeRelic()
        {
            if (_resolved && _freeRelic != null)
                return _freeRelic;
            _resolved = true;
            _freeRelic = TryGetFreeRelicSprite();
            return _freeRelic;
        }

        private static Sprite TryGetFreeRelicSprite()
        {
            try
            {
                Sprite s = IconLibrary.GetTraitIcon(TraitType.FreeRelic);
                if (s != null)
                    return s;
            }
            catch
            {
                // fall through
            }

            try
            {
                MethodInfo mi = AccessTools.Method(typeof(IconLibrary), "GetFreeRelicIcon");
                if (mi != null)
                {
                    object r = mi.Invoke(null, null);
                    if (r is Sprite spr && spr != null)
                        return spr;
                }
            }
            catch
            {
                // fall through
            }

            try
            {
                Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        Sprite s = all[i];
                        if (s == null || string.IsNullOrEmpty(s.name))
                            continue;
                        if (string.Equals(s.name, "Icons_Traits_FreeRelic", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(s.name, "FreeRelic_Trait", StringComparison.OrdinalIgnoreCase))
                            return s;
                    }
                }
            }
            catch
            {
                // optional
            }

            return null;
        }

        internal static void ResetCache()
        {
            _resolved = false;
            _freeRelic = null;
        }
    }
}
