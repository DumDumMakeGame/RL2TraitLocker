using System;
using UnityEngine.SceneManagement;

namespace TraitLocker
{
    /// <summary>
    /// SceneLoaded / sceneUnloaded hooks for PICK template warm, Town picker preload,
    /// and TL-588 open-shop handle clear. Never Harmony-patches OmniUI / Blacksmith window lifecycle.
    /// </summary>
    internal static class LoadPerf
    {
        private static bool _sceneHooked;

        public static void InstallSceneHook()
        {
            if (_sceneHooked)
                return;
            _sceneHooked = true;
            try
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"SceneHookInstall FAIL {ex.Message}");
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                string name = scene.IsValid() ? scene.name : "(invalid)";

                try
                {
                    Patches.UiModExperiments.TryWarmPickTemplateIfReady("SceneLoaded." + name);
                }
                catch
                {
                    // ignore — warm is best-effort
                }

                try
                {
                    SoulShopTraitPicker.OnSceneLoaded(name);
                }
                catch (Exception preloadEx)
                {
                    Plugin.Log?.LogWarning($"pickerPreload FAIL {preloadEx.Message}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"SceneLoaded FAIL {ex.Message}");
            }
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            try
            {
                SoulShopConfirmSteal.ClearOpenSoulShop();
            }
            catch
            {
                // TL-588 handle clear is best-effort
            }
        }
    }
}
