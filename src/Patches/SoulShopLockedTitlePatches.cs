using System;
using HarmonyLib;

namespace TraitLocker.Patches
{
    /// <summary>
    /// Soul Shop entry list title for TraitLocker rows, identified by GameObject name.
    /// Locked and unlocked both show the two-line trait title. Buy is removed (TL-568).
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIEntry), nameof(SoulShopOmniUIEntry.UpdateState))]
    public static class TraitShopLockedTitlePatch
    {
        private static readonly AccessTools.FieldRef<BaseOmniUIEntry, TMPro.TMP_Text> TitleText =
            AccessTools.FieldRefAccess<BaseOmniUIEntry, TMPro.TMP_Text>("m_titleText");

        static void Postfix(SoulShopOmniUIEntry __instance)
        {
            if (__instance == null || !TraitShopCatalog.IsCustomEntry(__instance))
                return;

            try
            {
                TMPro.TMP_Text title = TitleText(__instance);
                if (title == null)
                    return;
                title.text = TraitShopCatalog.GetListTitleOverride(TraitShopCatalog.SlotOf(__instance));
                IconCatalog.PaintEntryIcon(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[TITLE] list title override failed: {ex.Message}");
            }
        }
    }
}
