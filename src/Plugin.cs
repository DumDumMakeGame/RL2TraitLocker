using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TraitLocker.Patches;

namespace TraitLocker
{
    /// <summary>
    /// TraitLocker 1.0.174 — picker description gold text is bold.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.traitlocker.rl2";
        public const string PluginName = "TraitLocker";
        public const string PluginVersion = "1.0.174";
        public const string ConfigFileName = "RL2TraitLocker.cfg";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static ConfigFile ProductConfig;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Log.LogMessage($"{PluginName} {PluginVersion} Awake starting.");

            try
            {
                enabled = true;
                if (gameObject != null)
                {
                    if (!gameObject.activeSelf)
                        gameObject.SetActive(true);
                    try
                    {
                        gameObject.hideFlags |= UnityEngine.HideFlags.HideAndDontSave;
                        UnityEngine.Object.DontDestroyOnLoad(gameObject);
                    }
                    catch
                    {
                        // ignore
                    }
                }

                OpenProductConfig();
                BindConfig();

                // TL-584: chosen traits load after the selected save slot finishes, not here.
                TraitShopCatalog.CreateShopDataShells();
                TraitPickerCatalog.EnsureReady("Awake");
                PlayerCardUiConfig.Init();
                LoadPerf.InstallSceneHook();

                var harmony = new Harmony(PluginGuid);
                int productPatched = SafePatchAll(harmony, typeof(Plugin).Assembly);

                int pickerPatched = 0;
                try
                {
                    pickerPatched = SoulShopTraitPicker.Install(harmony);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{SoulShopTraitPicker.LogTag} Install failed: {ex}");
                }

                int blurPatched = 0;
                try
                {
                    blurPatched = SoulShopBehindSolo.Install(harmony);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{SoulShopBehindSolo.LogTag} Install failed: {ex}");
                }

                int stealPatched = 0;
                try
                {
                    stealPatched = SoulShopConfirmSteal.Install(harmony);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{SoulShopConfirmSteal.LogTag} Install failed: {ex}");
                }

                int pickInputPatched = 0;
                try
                {
                    pickInputPatched = PickerInputNav.Install(harmony);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{PickerInputNav.LogTag} Install failed: {ex}");
                }

                int uiModPatched = 0;
                try
                {
                    uiModPatched = UiModExperiments.Install(harmony);
                }
                catch (Exception ex)
                {
                    Log.LogError($"{UiModExperiments.LogTag} Install failed: {ex}");
                }

                Log.LogMessage(
                    $"{PluginName} {PluginVersion} Harmony patched. picker1174=1. " +
                    $"productTypes={productPatched} uiMod={uiModPatched} picker={pickerPatched} " +
                    $"blur={blurPatched} steal={stealPatched} pickInput={pickInputPatched}. " +
                    "Make picker description gold text bold.");
            }
            catch (Exception ex)
            {
                Log.LogError($"{PluginName} {PluginVersion} Awake FAILED: {ex}");
            }
        }

        private void OpenProductConfig()
        {
            // TL-577: bind RL2TraitLocker.cfg. Leave com.traitlocker.rl2.cfg untouched.
            string path = Path.Combine(Paths.ConfigPath, ConfigFileName);
            ProductConfig = new ConfigFile(path, true);
            Log?.LogInfo($"TraitLocker cfg path={path}");
        }

        private void BindConfig()
        {
            ConfigFile cfg = ProductConfig ?? Config;
            SoulShopUiDim.Bind(cfg);
        }

        private static int SafePatchAll(Harmony harmony, Assembly assembly)
        {
            int ok = 0;
            int failed = 0;
            Type[] types;
            try
            {
                types = AccessTools.GetTypesFromAssembly(assembly);
            }
            catch (Exception ex)
            {
                Log?.LogWarning($"SafePatchAll GetTypes failed, falling back to PatchAll: {ex.Message}");
                try
                {
                    harmony.PatchAll(assembly);
                    return -1;
                }
                catch (Exception ex2)
                {
                    Log?.LogError($"SafePatchAll fallback PatchAll failed: {ex2}");
                    return 0;
                }
            }

            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                if (t == null)
                    continue;
                // Manual Install types — skip auto PatchAll.
                if (t == typeof(SoulShopTraitPicker)
                    || t == typeof(SoulShopBehindSolo)
                    || t == typeof(SoulShopConfirmSteal)
                    || t == typeof(PickerInputNav)
                    || t == typeof(UiModExperiments)
                    || t == typeof(SoulShopOverlaySession)
                    || (t.DeclaringType != null && (t.DeclaringType == typeof(SoulShopTraitPicker)
                        || t.DeclaringType == typeof(SoulShopBehindSolo)
                        || t.DeclaringType == typeof(SoulShopConfirmSteal)
                        || t.DeclaringType == typeof(PickerInputNav)
                        || t.DeclaringType == typeof(UiModExperiments)
                        || t.DeclaringType == typeof(SoulShopOverlaySession)))
                    || (t.FullName != null && (t.FullName.IndexOf("SoulShopTraitPicker", StringComparison.Ordinal) >= 0
                        || t.FullName.IndexOf("SoulShopBehindSolo", StringComparison.Ordinal) >= 0
                        || t.FullName.IndexOf("SoulShopConfirmSteal", StringComparison.Ordinal) >= 0
                        || t.FullName.IndexOf("PickerInputNav", StringComparison.Ordinal) >= 0
                        || t.FullName.IndexOf("UiModExperiments", StringComparison.Ordinal) >= 0
                        || t.FullName.IndexOf("SoulShopOverlaySession", StringComparison.Ordinal) >= 0)))
                    continue;

                try
                {
                    harmony.CreateClassProcessor(t).Patch();
                    ok++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Log?.LogWarning(
                        $"SafePatchAll skip {t.FullName}: {ex.GetType().Name}: {ex.Message}");
                }
            }

            Log?.LogInfo($"SafePatchAll done ok={ok} failed={failed}");
            return ok;
        }

        private void Update()
        {
            RunUpdateTicks();
        }

        private void RunUpdateTicks()
        {
            try
            {
                SoulShopTraitPicker.Tick();
            }
            catch (Exception ex)
            {
                Log?.LogWarning($"TraitPicker.Tick FAIL {ex.GetType().Name}:{ex.Message}");
            }

            try
            {
                SoulShopEntryChromeUtil.NavWatchTick();
            }
            catch (Exception ex)
            {
                Log?.LogWarning($"[CHROME] NavWatchTick outer: {ex.Message}");
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (Instance == this)
                    Instance = null;
            }
            catch
            {
                // ignore
            }
        }
    }
}
