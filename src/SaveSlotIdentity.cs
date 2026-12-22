using System;
using System.Reflection;
using HarmonyLib;

namespace TraitLocker
{
    /// <summary>
    /// TL-585: save-slot identity for config section names.
    /// User id comes only from StoreAPIManager.GetUserIDString, and only when the store instance exists.
    /// </summary>
    internal static class SaveSlotIdentity
    {
        private static FieldInfo _storeField;
        private static bool _storeFieldResolved;

        /// <summary>Section token StoreName-UserID-SaveSlot. Fallbacks NoStore and NoID.</summary>
        public static string BuildSectionName()
        {
            string store = "NoStore";
            string user = "NoID";
            string slot = "0";
            try { slot = SaveManager.CurrentProfile.ToString(); }
            catch { slot = "0"; }

            object inst = ReadStoreInstance();
            if (inst != null)
            {
                string named = ReadStoreName(inst);
                if (!string.IsNullOrEmpty(named) && named != "missing" && named != "NoStore")
                    store = Sanitize(named);
                string id = ReadUserIdOrSkip(inst);
                if (!string.IsNullOrEmpty(id) && id != "skipped" && id != "empty" && !id.StartsWith("err:", StringComparison.Ordinal))
                    user = Sanitize(id);
            }
            return store + "-" + user + "-" + slot;
        }

        public static object ReadStoreInstance()
        {
            try
            {
                if (!_storeFieldResolved)
                {
                    _storeFieldResolved = true;
                    _storeField = QuietAccess.DeclaredField(typeof(StoreAPIManager), "m_storeInstance");
                }
                if (_storeField == null)
                    return null;
                return _storeField.GetValue(null);
            }
            catch
            {
                return null;
            }
        }

        private static string ReadStoreName(object inst)
        {
            try
            {
                PropertyInfo p = QuietAccess.DeclaredProperty(inst.GetType(), "StoreType")
                    ?? QuietAccess.Property(inst.GetType(), "StoreType");
                if (p != null)
                {
                    object v = p.GetValue(inst, null);
                    if (v != null)
                    {
                        string name = v.ToString();
                        if (!string.IsNullOrEmpty(name) && name != "None")
                            return name;
                    }
                }
            }
            catch { /* fall through */ }

            try
            {
                string platform = StoreAPIManager.GetPlatformDirectoryName();
                if (!string.IsNullOrEmpty(platform))
                    return platform;
            }
            catch { /* optional */ }
            return "NoStore";
        }

        private static string ReadUserIdOrSkip(object inst)
        {
            if (inst == null)
                return "skipped";
            try
            {
                string id = StoreAPIManager.GetUserIDString();
                if (string.IsNullOrEmpty(id))
                    return "empty";
                return id;
            }
            catch (Exception ex)
            {
                return "err:" + ex.GetType().Name;
            }
        }

        private static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return raw ?? "";
            char[] chars = raw.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')
                    || (c >= '0' && c <= '9') || c == '_';
                if (!ok)
                    chars[i] = '_';
            }
            return new string(chars);
        }
    }

    /// <summary>TL-584: load chosen traits once the selected save slot has finished loading.</summary>
    [HarmonyPatch(typeof(SaveManager), "LoadCurrentProfileData")]
    public static class TraitSaveLoadPatch
    {
        static void Postfix()
        {
            try
            {
                TraitLockerSave.LoadAfterSaveSlot(Plugin.ProductConfig);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"LoadCurrentProfileData postfix FAIL {ex.GetType().Name}:{ex.Message}");
            }

            // 1.0.165: rebuild the trimmed rarity 1/2/3 catalog and both-directions
            // incompatibility cache after the save slot loads, before lineage or Town.
            try
            {
                TraitCatalog.ResetCache();
                TraitCatalog.EnsureBuilt();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"LoadCurrentProfileData catalog rebuild FAIL {ex.GetType().Name}:{ex.Message}");
            }

            // TL-630: after the rebuilt catalog, rewrite a saved id that is not a
            // catalog trait, None, or Random to -1 (Random).
            try
            {
                TraitLockerSave.RepairOffCatalogSlotIds();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"LoadCurrentProfileData off-catalog repair FAIL {ex.GetType().Name}:{ex.Message}");
            }

            // After the rebuilt catalog and cache, set TraitTwo to Random only
            // when both slots are locked to concrete incompatible traits.
            try
            {
                TraitLockerSave.RepairLockedConcreteIncompatiblePair();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning(
                    $"LoadCurrentProfileData config repair FAIL {ex.GetType().Name}:{ex.Message}");
            }
        }
    }
}
