using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker.Patches
{
    /// <summary>
    /// 1.0.8 — selection wiring only on ChooseClass/Spell (cycle traits/icons).
    /// Equip enable/disable is owned by ToggleButton via SoulShopToggleUtil — NOT choose confirm.
    /// Title / Description / StatsTitle come from SoulShopLibrary SLOT (no entry display overrides).
    /// </summary>
    internal static class ChooseButtonUtil
    {
        private static readonly string[] TitleFieldNames =
        {
            "m_titleText",
            "m_text",
            "m_nameText",
            "m_label",
            "m_chosenText",
            "m_selectionText",
        };

        public static bool IsOurs(Component button)
        {
            return TraitShopCatalog.SlotOf(button) != TraitSlot.None;
        }

        public static TraitSlot ResolveSlot(Component button)
        {
            return TraitShopCatalog.SlotOf(button);
        }

        public static void EnsureDefaults()
        {
            // 1.0.165: same gated Random repair as save-load and Soul Shop open.
            // None, Random, unowned slots, and a missing catalog or cache stay unchanged.
            // TL-630: off-catalog saved ids become Random after the trimmed catalog is built.
            TraitLockerSave.RepairOffCatalogSlotIds();
            TraitLockerSave.RepairLockedConcreteIncompatiblePair();
        }

        public static string BuildTraitButtonLabel(TraitSlot slot)
        {
            EnsureDefaults();
            if (TraitShopCatalog.HasOwnedGate(slot))
                return TraitLockerSave.GetTraitSlotDisplayName(slot == TraitSlot.One);
            return slot == TraitSlot.One ? TraitShopCatalog.LockTraitOneLabel : TraitShopCatalog.LockTraitTwoLabel;
        }

        public static string BuildLabel(TraitSlot slot)
        {
            return BuildTraitButtonLabel(slot);
        }

        // TL-426: cache resolved title TMP fields — never AccessTools.Field crawl (HarmonyX miss spam).
        private static readonly Dictionary<Type, FieldInfo[]> TitleFieldCache =
            new Dictionary<Type, FieldInfo[]>();

        public static void ApplySelectionLabel(Component button, string text)
        {
            if (button == null || text == null)
                return;

            bool wrote = false;
            Type buttonType = button.GetType();
            FieldInfo[] cached;
            if (!TitleFieldCache.TryGetValue(buttonType, out cached))
            {
                var list = new System.Collections.Generic.List<FieldInfo>(4);
                Type t = buttonType;
                while (t != null && t != typeof(object))
                {
                    for (int i = 0; i < TitleFieldNames.Length; i++)
                    {
                        // Quiet DeclaredOnly — no AccessTools.Field inheritance crawl.
                        FieldInfo field = QuietAccess.DeclaredField(t, TitleFieldNames[i]);
                        if (field == null || !typeof(TMPro.TMP_Text).IsAssignableFrom(field.FieldType))
                            continue;
                        bool dup = false;
                        for (int d = 0; d < list.Count; d++)
                        {
                            if (ReferenceEquals(list[d], field))
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (!dup)
                            list.Add(field);
                    }

                    FieldInfo[] declared = t.GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly);
                    for (int i = 0; i < declared.Length; i++)
                    {
                        FieldInfo field = declared[i];
                        if (field == null || !typeof(TMPro.TMP_Text).IsAssignableFrom(field.FieldType))
                            continue;
                        bool dup = false;
                        for (int d = 0; d < list.Count; d++)
                        {
                            if (ReferenceEquals(list[d], field))
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (!dup)
                            list.Add(field);
                    }

                    t = t.BaseType;
                }
                cached = list.ToArray();
                TitleFieldCache[buttonType] = cached;
            }

            for (int i = 0; i < cached.Length; i++)
            {
                FieldInfo field = cached[i];
                if (field == null)
                    continue;
                TMPro.TMP_Text tmp = field.GetValue(button) as TMPro.TMP_Text;
                if (tmp == null)
                    continue;
                tmp.text = text;
                wrote = true;
            }

            // ChooseClass/Spell may not expose m_titleText (BuyButton does). Paint every TMP under the control.
            TMPro.TMP_Text[] tmps = button.GetComponentsInChildren<TMPro.TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] == null)
                    continue;
                tmps[i].text = text;
                wrote = true;
            }

            if (!wrote)
                Plugin.Log?.LogWarning($"No TMP_Text found to set choose label on {button.GetType().Name}");
        }

        public static void RefreshButton(Component button)
        {
            if (button == null)
                return;

            TraitSlot slot = ResolveSlot(button);
            if (slot == TraitSlot.None)
                return;

            ApplySelectionLabel(button, BuildLabel(slot));
        }

        /// <summary>
        /// Resolve custom shop type from the button, its backing field, or ParentEntry.
        /// Cloned PT/EA buttons sometimes keep type 110/120 on the control while the entry is 10000+.
        /// </summary>
        public static SoulShopType ResolveShopType(object button)
        {
            if (button == null)
                return SoulShopType.None;

            // 1.0.23: Enchantress/Blacksmith OmniUI controls have no SoulShopType —
            // AccessTools.Property/Field misses flooded LogOutput (b7f2) and slowed probes.
            if (IsForeignShopOmniControl(button))
                return SoulShopType.None;

            SoulShopType direct = ReadSoulShopType(button);
            SoulShopType parentType = ReadParentEntryShopType(button);
            return direct != SoulShopType.None ? direct : parentType;
        }

        /// <summary>
        /// True for Enchantress/Blacksmith OmniUI buttons/entries — never SoulShopType owners.
        /// </summary>
        public static bool IsForeignShopOmniControl(object button)
        {
            if (button == null)
                return false;
            var comp = button as Component;
            if (comp != null && comp.gameObject != null)
            {
                string gn = comp.gameObject.name ?? string.Empty;
                if (gn.StartsWith("TL_PickBtn", StringComparison.Ordinal))
                    return true;
            }
            Type t = button.GetType();
            string n = t.Name ?? string.Empty;
            if (n.StartsWith("Enchantress", StringComparison.Ordinal)
                || n.StartsWith("Blacksmith", StringComparison.Ordinal))
                return true;
            string fn = t.FullName ?? string.Empty;
            return fn.IndexOf("Enchantress", StringComparison.Ordinal) >= 0
                || fn.IndexOf("Blacksmith", StringComparison.Ordinal) >= 0;
        }

        public static SoulShopType ReadSoulShopType(object button)
        {
            if (button == null)
                return SoulShopType.None;
            if (IsForeignShopOmniControl(button))
                return SoulShopType.None;
            try
            {
                // TL-426: QuietAccess — no AccessTools.Field inheritance crawl spam.
                PropertyInfo prop = QuietAccess.Property(button.GetType(), "SoulShopType");
                if (prop != null && prop.PropertyType == typeof(SoulShopType))
                    return (SoulShopType)prop.GetValue(button, null);

                FieldInfo field = QuietAccess.Field(button.GetType(), "SoulShopType")
                    ?? QuietAccess.Field(button.GetType(), "m_soulShopType")
                    ?? QuietAccess.Field(button.GetType(), "<SoulShopType>k__BackingField");
                if (field != null && field.FieldType == typeof(SoulShopType))
                    return (SoulShopType)field.GetValue(button);
            }
            catch
            {
                // ignore
            }

            return SoulShopType.None;
        }

        public static SoulShopType ReadParentEntryShopType(object button)
        {
            if (IsForeignShopOmniControl(button))
                return SoulShopType.None;
            try
            {
                PropertyInfo parentProp = QuietAccess.Property(button.GetType(), "ParentEntry");
                object parent = parentProp?.GetValue(button, null);
                if (parent == null)
                {
                    FieldInfo parentField = QuietAccess.Field(button.GetType(), "ParentEntry")
                        ?? QuietAccess.Field(button.GetType(), "m_parentEntry")
                        ?? QuietAccess.Field(button.GetType(), "<ParentEntry>k__BackingField");
                    parent = parentField?.GetValue(button);
                }

                if (parent == null)
                    return SoulShopType.None;

                PropertyInfo typeProp = QuietAccess.Property(parent.GetType(), "SoulShopType");
                if (typeProp != null && typeProp.PropertyType == typeof(SoulShopType))
                    return (SoulShopType)typeProp.GetValue(parent, null);

                FieldInfo typeField = QuietAccess.Field(parent.GetType(), "m_soulShopType");
                if (typeField != null && typeField.FieldType == typeof(SoulShopType))
                    return (SoulShopType)typeField.GetValue(parent);
            }
            catch
            {
                // ignore
            }

            return SoulShopType.None;
        }

        public static bool HandleConfirm(Component button)
        {
            TraitSlot slot = ResolveSlot(button);
            if (slot == TraitSlot.None)
                return true;

            try
            {
                var omni = button as OmniUIButton;
                if (omni != null && SoulShopEntryChromeUtil.IsSelectButton(omni))
                    return SoulShopEntryChromeUtil.HandleSelectConfirm(omni);

                if (omni != null && SoulShopEntryChromeUtil.IsDisplayOnlyButton(omni))
                    return false; // name display — no cycle

                if (!TraitShopCatalog.HasOwnedGate(slot))
                    return false;

                ApplySelectionLabel(button, BuildLabel(slot));
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Choose confirm override failed: {ex}");
                return false;
            }
        }

        /// <summary>
        /// Prefix path: skip vanilla UpdateState (class/spell paint) and write our label.
        /// </summary>
        public static bool HandleUpdateStatePrefix(Component button)
        {
            TraitSlot slot = ResolveSlot(button);
            if (slot == TraitSlot.None)
                return true;

            try
            {
                EnsureDefaults();
                var omni = button as OmniUIButton;
                if (omni != null && SoulShopEntryChromeUtil.IsSelectButton(omni))
                {
                    ApplySelectionLabel(button, SoulShopEntryChromeUtil.SelectLabel);
                    return false;
                }

                if (!TraitShopCatalog.HasOwnedGate(slot))
                    return false;

                if (omni != null && SoulShopEntryChromeUtil.IsDisplayOnlyButton(omni))
                {
                    ApplySelectionLabel(button, SoulShopEntryChromeUtil.GetSelectedNameOnly(slot));
                    return false;
                }

                ApplySelectionLabel(button, BuildLabel(slot));
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Choose UpdateState prefix failed: {ex.Message}");
                return true;
            }
        }

        public static void HandleUpdateStatePostfix(Component button)
        {
            TraitSlot slot = ResolveSlot(button);
            if (slot == TraitSlot.None)
                return;

            try
            {
                SoulShopOmniUIEntry entry = button.GetComponentInParent<SoulShopOmniUIEntry>();
                if (entry != null)
                    SoulShopEntryChromeUtil.ApplyChrome(entry, "Choose.UpdateState");
                else if (TraitShopCatalog.HasOwnedGate(slot))
                {
                    var omni = button as OmniUIButton;
                    if (omni != null && SoulShopEntryChromeUtil.IsDisplayOnlyButton(omni))
                        ApplySelectionLabel(button, SoulShopEntryChromeUtil.GetSelectedNameOnly(slot));
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Choose UpdateState override failed: {ex.Message}");
            }
        }

        public static void HandleArrow(Component button, int delta)
        {
            // 1.0.13: arrows removed from custom rows — never cycle here.
            if (ResolveSlot(button) == TraitSlot.None)
                return;
        }

        private static void InvokeUpdateState(Component button)
        {
            MethodInfo method = AccessTools.Method(button.GetType(), "UpdateState");
            method?.Invoke(button, null);
        }

        private static void InvokeParentEntryUpdate(Component button)
        {
            try
            {
                PropertyInfo parentProp = AccessTools.Property(button.GetType(), "ParentEntry");
                object parent = parentProp?.GetValue(button, null);
                if (parent == null)
                {
                    FieldInfo parentField = AccessTools.Field(button.GetType(), "ParentEntry")
                        ?? AccessTools.Field(button.GetType(), "m_parentEntry")
                        ?? AccessTools.Field(button.GetType(), "<ParentEntry>k__BackingField");
                    parent = parentField?.GetValue(button);
                }

                MethodInfo update = parent != null ? AccessTools.Method(parent.GetType(), "UpdateState") : null;
                update?.Invoke(parent, null);
            }
            catch
            {
                // ignore
            }
        }

        public static int ReadHorizontalDelta()
        {
            // OmniUI may fire OnConfirm for activate; left/right often land here with axis held.
            // Also accept keyboard arrows / A-D because Rewired may not feed Unity's Horizontal axis.
            try
            {
                if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)
                    || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
                    return 1;
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)
                    || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                    return -1;
            }
            catch
            {
                // ignore keyboard probe failures
            }

            try
            {
                float axis = Input.GetAxisRaw("Horizontal");
                if (axis > 0.5f)
                    return 1;
                if (axis < -0.5f)
                    return -1;
            }
            catch
            {
                // Input module may be unavailable at runtime.
            }

            // Rewired (RL2 uses Rewired_Core) — best-effort reflection.
            try
            {
                int rewired = TryReadRewiredHorizontal();
                if (rewired != 0)
                    return rewired;
            }
            catch
            {
                // ignore
            }

            return 0;
        }

        private static int TryReadRewiredHorizontal()
        {
            // Common pattern: ReInput.players.GetPlayer(0).GetAxis("Horizontal" / UIHorizontal)
            Type reInput = AccessTools.TypeByName("Rewired.ReInput");
            if (reInput == null)
                return 0;

            PropertyInfo playersProp = AccessTools.Property(reInput, "players");
            object players = playersProp?.GetValue(null, null);
            if (players == null)
                return 0;

            MethodInfo getPlayer = AccessTools.Method(players.GetType(), "GetPlayer", new[] { typeof(int) });
            object player = getPlayer?.Invoke(players, new object[] { 0 });
            if (player == null)
                return 0;

            MethodInfo getAxis = AccessTools.Method(player.GetType(), "GetAxis", new[] { typeof(string) });
            if (getAxis == null)
                return 0;

            string[] axisNames = { "UIHorizontal", "Horizontal", "Move Horizontal", "MenuHorizontal" };
            for (int i = 0; i < axisNames.Length; i++)
            {
                object result = getAxis.Invoke(player, new object[] { axisNames[i] });
                if (result is float axis)
                {
                    if (axis > 0.5f)
                        return 1;
                    if (axis < -0.5f)
                        return -1;
                }
            }

            MethodInfo getButton = AccessTools.Method(player.GetType(), "GetButton", new[] { typeof(string) });
            if (getButton != null)
            {
                string[] right = { "UIRight", "Right", "MenuRight" };
                string[] left = { "UILeft", "Left", "MenuLeft" };
                for (int i = 0; i < right.Length; i++)
                {
                    object pressed = getButton.Invoke(player, new object[] { right[i] });
                    if (pressed is bool b && b)
                        return 1;
                }

                for (int i = 0; i < left.Length; i++)
                {
                    object pressed = getButton.Invoke(player, new object[] { left[i] });
                    if (pressed is bool b && b)
                        return -1;
                }
            }

            return 0;
        }
    }

    /// <summary>
    /// After vanilla entry UpdateState: re-apply chrome (1.0.15 — also on leave/nav via nav-watch).
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIEntry), nameof(SoulShopOmniUIEntry.UpdateState))]
    public static class TraitShopSelectionRefreshPatch
    {
        static void Postfix(SoulShopOmniUIEntry __instance)
        {
            if (__instance == null || !TraitShopCatalog.IsCustomEntry(__instance))
                return;

            try
            {
                SoulShopEntryChromeUtil.ApplyChrome(__instance, "Entry.UpdateState");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Selection refresh failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Focus / hover leave often re-enables Choose arrows without Entry.UpdateState.
    /// Patch whatever select/deselect/pointer methods exist on entry types (Prepare skips if none).
    /// </summary>
    [HarmonyPatch]
    public static class TraitShopEntryFocusChromePatches
    {
        private static readonly string[] MethodNames =
        {
            "OnSelect", "OnDeselect", "SetSelected", "OnFocus", "OnUnfocus",
            "OnPointerEnter", "OnPointerExit", "OnHighlight", "OnUnhighlight",
        };

        static bool Prepare()
        {
            return CollectTargets().Count > 0;
        }

        static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            return CollectTargets();
        }

        private static System.Collections.Generic.List<MethodBase> CollectTargets()
        {
            var list = new System.Collections.Generic.List<MethodBase>();
            var seen = new System.Collections.Generic.HashSet<MethodBase>();
            Type[] types =
            {
                typeof(SoulShopOmniUIEntry),
                typeof(BaseOmniUIEntry),
            };
            for (int t = 0; t < types.Length; t++)
            {
                Type type = types[t];
                if (type == null)
                    continue;
                for (int i = 0; i < MethodNames.Length; i++)
                {
                    // TL-426: QuietAccess — skip missing focus methods without HarmonyX spam.
                    MethodInfo m = QuietAccess.DeclaredMethod(type, MethodNames[i])
                        ?? QuietAccess.Method(type, MethodNames[i]);
                    if (m == null || !seen.Add(m))
                        continue;
                    list.Add(m);
                }
            }

            return list;
        }

        static void Postfix(object __instance, MethodBase __originalMethod)
        {
            try
            {
                var entry = __instance as SoulShopOmniUIEntry;
                if (entry == null)
                {
                    var c = __instance as Component;
                    entry = c != null ? c.GetComponentInParent<SoulShopOmniUIEntry>() : null;
                }

                if (entry == null || !TraitShopCatalog.IsCustomEntry(entry))
                    return;

                string reason = "focus." + (__originalMethod != null ? __originalMethod.Name : "unknown");
                SoulShopEntryChromeUtil.ApplyChrome(entry, reason);
                // One-shot discovery that this focus method exists (nav path probe).
                // 1.0.83: [BTN] focus-hook dump removed.
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CHROME] focus postfix failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// ChooseClass/Spell select/deselect (if present) — re-apply chrome when hover leaves arrows.
    /// </summary>
    [HarmonyPatch]
    public static class TraitShopChooseFocusChromePatches
    {
        private static readonly string[] MethodNames =
        {
            "OnSelect", "OnDeselect", "OnPointerEnter", "OnPointerExit",
            "OnHighlight", "OnUnhighlight",
        };

        static bool Prepare()
        {
            return CollectTargets().Count > 0;
        }

        static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            return CollectTargets();
        }

        private static System.Collections.Generic.List<MethodBase> CollectTargets()
        {
            var list = new System.Collections.Generic.List<MethodBase>();
            var seen = new System.Collections.Generic.HashSet<MethodBase>();
            // TL-426: DeclaredOnly on leaf types; fall back to OmniUIButton base once.
            // Never AccessTools.Method miss crawl on ChooseClass/Spell.
            Type[] leafTypes =
            {
                typeof(SoulShopOmniUIChooseClassButton),
                typeof(SoulShopOmniUIChooseSpellButton),
            };
            for (int t = 0; t < leafTypes.Length; t++)
            {
                Type type = leafTypes[t];
                if (type == null)
                    continue;
                for (int i = 0; i < MethodNames.Length; i++)
                {
                    MethodInfo m = QuietAccess.DeclaredMethod(type, MethodNames[i]);
                    if (m == null || !seen.Add(m))
                        continue;
                    list.Add(m);
                }
            }

            Type baseBtn = typeof(OmniUIButton);
            for (int i = 0; i < MethodNames.Length; i++)
            {
                MethodInfo m = QuietAccess.DeclaredMethod(baseBtn, MethodNames[i])
                    ?? QuietAccess.Method(baseBtn, MethodNames[i]);
                if (m == null || !seen.Add(m))
                    continue;
                list.Add(m);
            }

            return list;
        }

        static void Postfix(object __instance, MethodBase __originalMethod)
        {
            try
            {
                var button = __instance as Component;
                // Bail before AccessTools SoulShopType walk on Hut/Blacksmith controls.
                if (button == null || ChooseButtonUtil.IsForeignShopOmniControl(button))
                    return;
                if (!ChooseButtonUtil.IsOurs(button))
                    return;
                string method = __originalMethod != null ? __originalMethod.Name : "unknown";
                string reason = "choose-focus." + method;
                // TL-425: OnSelect → name-only (ApplyChrome gates choose-focus); no Buy re-hold.
                SoulShopEntryChromeUtil.ApplyChromeFromButton(button, reason);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CHROME] choose-focus postfix failed: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(SoulShopOmniUIChooseClassButton), nameof(SoulShopOmniUIChooseClassButton.UpdateState))]
    public static class ChooseClassUpdatePatch
    {
        static bool Prefix(SoulShopOmniUIChooseClassButton __instance)
        {
            return ChooseButtonUtil.HandleUpdateStatePrefix(__instance);
        }

        static void Postfix(SoulShopOmniUIChooseClassButton __instance)
        {
            ChooseButtonUtil.HandleUpdateStatePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(SoulShopOmniUIChooseClassButton), nameof(SoulShopOmniUIChooseClassButton.OnConfirmButtonPressed))]
    public static class ChooseClassConfirmPatch
    {
        static bool Prefix(SoulShopOmniUIChooseClassButton __instance)
        {
            return ChooseButtonUtil.HandleConfirm(__instance);
        }
    }

    [HarmonyPatch(typeof(SoulShopOmniUIChooseSpellButton), nameof(SoulShopOmniUIChooseSpellButton.UpdateState))]
    public static class ChooseSpellUpdatePatch
    {
        static bool Prefix(SoulShopOmniUIChooseSpellButton __instance)
        {
            return ChooseButtonUtil.HandleUpdateStatePrefix(__instance);
        }

        static void Postfix(SoulShopOmniUIChooseSpellButton __instance)
        {
            ChooseButtonUtil.HandleUpdateStatePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(SoulShopOmniUIChooseSpellButton), nameof(SoulShopOmniUIChooseSpellButton.OnConfirmButtonPressed))]
    public static class ChooseSpellConfirmPatch
    {
        static bool Prefix(SoulShopOmniUIChooseSpellButton __instance)
        {
            return ChooseButtonUtil.HandleConfirm(__instance);
        }
    }

    /// <summary>
    /// Some OmniUI builds route D-pad left/right to dedicated methods instead of OnConfirm + axis.
    /// Prepare() skips the patch entirely when those methods are absent (avoids empty TargetMethods).
    /// </summary>
    [HarmonyPatch]
    public static class ChooseClassArrowPatches
    {
        static bool Prepare()
        {
            return FindArrowMethods(typeof(SoulShopOmniUIChooseClassButton)).Count > 0;
        }

        static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            return FindArrowMethods(typeof(SoulShopOmniUIChooseClassButton));
        }

        static bool Prefix(SoulShopOmniUIChooseClassButton __instance, MethodBase __originalMethod)
        {
            if (__instance == null || !ChooseButtonUtil.IsOurs(__instance))
                return true;

            int delta = DeltaFromName(__originalMethod?.Name);
            if (delta == 0)
                delta = ChooseButtonUtil.ReadHorizontalDelta();
            if (delta == 0)
                delta = 1;
            ChooseButtonUtil.HandleArrow(__instance, delta);
            return false;
        }

        internal static System.Collections.Generic.List<MethodBase> FindArrowMethods(Type type)
        {
            var list = new System.Collections.Generic.List<MethodBase>();
            string[] names =
            {
                "OnLeftButtonPressed",
                "OnRightButtonPressed",
                "OnLeftArrowPressed",
                "OnRightArrowPressed",
                "DecrementSelection",
                "IncrementSelection",
                "OnLeft",
                "OnRight",
                "MoveLeft",
                "MoveRight",
            };
            // QuietAccess — AccessTools.Method on missing Choose L/R names flooded HarmonyX.
            for (int i = 0; i < names.Length; i++)
            {
                MethodInfo method = QuietAccess.Method(type, names[i]);
                if (method != null && !list.Contains(method))
                    list.Add(method);
            }

            return list;
        }

        internal static int DeltaFromName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return 0;
            if (name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Decrement", StringComparison.OrdinalIgnoreCase) >= 0)
                return -1;
            if (name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Increment", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;
            return 0;
        }
    }

    [HarmonyPatch]
    public static class ChooseSpellArrowPatches
    {
        static bool Prepare()
        {
            return ChooseClassArrowPatches.FindArrowMethods(typeof(SoulShopOmniUIChooseSpellButton)).Count > 0;
        }

        static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            return ChooseClassArrowPatches.FindArrowMethods(typeof(SoulShopOmniUIChooseSpellButton));
        }

        static bool Prefix(SoulShopOmniUIChooseSpellButton __instance, MethodBase __originalMethod)
        {
            if (__instance == null || !ChooseButtonUtil.IsOurs(__instance))
                return true;

            int delta = ChooseClassArrowPatches.DeltaFromName(__originalMethod?.Name);
            if (delta == 0)
                delta = ChooseButtonUtil.ReadHorizontalDelta();
            if (delta == 0)
                delta = 1;
            ChooseButtonUtil.HandleArrow(__instance, delta);
            return false;
        }
    }

    [HarmonyPatch]
    public static class TraitShopToggleUpdatePatch
    {
        static bool Prepare()
        {
            return AccessTools.Method(typeof(SoulShopOmniUIToggleButton), "UpdateState") != null;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SoulShopOmniUIToggleButton), "UpdateState");
        }

        static void Postfix(SoulShopOmniUIToggleButton __instance)
        {
            SoulShopToggleUtil.HandleUpdateStatePostfix(__instance);
        }
    }

    /// <summary>
    /// Toggle permanently hidden on custom rows. SELECT is BuyButton (UPGRADE asset).
    /// </summary>
    [HarmonyPatch]
    public static class TraitShopToggleConfirmPatch
    {
        static bool Prepare()
        {
            MethodBase m = AccessTools.DeclaredMethod(typeof(SoulShopOmniUIToggleButton), "OnConfirmButtonPressed");
            return m != null;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(SoulShopOmniUIToggleButton), "OnConfirmButtonPressed");
        }

        static bool Prefix(SoulShopOmniUIToggleButton __instance)
        {
            // Custom row toggle should stay hidden; never equip-flip.
            if (ChooseButtonUtil.ResolveSlot(__instance) != TraitSlot.None)
                return false;
            return true;
        }
    }

    /// <summary>
    /// OmniUIButton gate: SELECT on owned BuyButton, or block custom Toggle equip.
    /// </summary>
    [HarmonyPatch]
    public static class TraitShopOmniUIButtonToggleGatePatch
    {
        static bool Prepare()
        {
            return AccessTools.Method(typeof(OmniUIButton), "OnConfirmButtonPressed") != null;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(OmniUIButton), "OnConfirmButtonPressed");
        }

        static bool Prefix(OmniUIButton __instance)
        {
            if (__instance == null)
                return true;

            // 1.0.83: Hut overlay retired — no Confirm swallow for picker.

            if (SoulShopEntryChromeUtil.IsSelectButton(__instance))
                return SoulShopEntryChromeUtil.HandleSelectConfirm(__instance);
            if (__instance is SoulShopOmniUIToggleButton)
            {
                if (ChooseButtonUtil.ResolveSlot(__instance) != TraitSlot.None)
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// BuyButton UpdateState: TL-519 skip vanilla hide on owned custom rows so SELECT stays active
    /// through entry UpdateState. Postfix still applies SELECT chrome while the button stays active.
    /// </summary>
    [HarmonyPatch]
    public static class TraitShopBuyButtonUpdatePatch
    {
        static bool Prepare()
        {
            return AccessTools.Method(typeof(SoulShopOmniUIBuyButton), "UpdateState") != null;
        }

        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(SoulShopOmniUIBuyButton), "UpdateState");
        }

        static bool Prefix(SoulShopOmniUIBuyButton __instance)
        {
            if (__instance == null)
                return true;
            try
            {
                TraitSlot slot = ChooseButtonUtil.ResolveSlot(__instance);
                if (slot == TraitSlot.None)
                    return true;
                // TL-568: no buy. Owned gate shows SELECT; otherwise hide the buy control.
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CHROME] Buy UpdateState prefix: {ex.Message}");
                return true;
            }
        }

        static void Postfix(SoulShopOmniUIBuyButton __instance)
        {
            if (__instance == null)
                return;
            try
            {
                SoulShopOmniUIEntry entry = __instance.ParentEntry
                    ?? __instance.GetComponentInParent<SoulShopOmniUIEntry>();
                if (entry != null && TraitShopCatalog.IsCustomEntry(entry))
                    SoulShopEntryChromeUtil.ApplyChrome(entry, "BuyButton.UpdateState");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CHROME] Buy UpdateState postfix: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// BuyButton confirm: pre-buy = vanilla purchase; post-buy = SELECT (same UPGRADE asset).
    /// </summary>
    [HarmonyPatch(typeof(SoulShopOmniUIBuyButton), nameof(SoulShopOmniUIBuyButton.OnConfirmButtonPressed))]
    public static class TraitShopBuyConfirmPatch
    {
        [ThreadStatic]
        private static bool _selectPress;

        static bool Prefix(SoulShopOmniUIBuyButton __instance)
        {
            _selectPress = false;
            if (__instance == null || ChooseButtonUtil.ResolveSlot(__instance) == TraitSlot.None)
                return true;

            // TL-568: TraitLocker rows never buy. Owned gate → SELECT; otherwise swallow.
            if (SoulShopEntryChromeUtil.IsSelectButton(__instance))
            {
                _selectPress = true;
                return SoulShopEntryChromeUtil.HandleSelectConfirm(__instance);
            }

            return false;
        }

        static void Postfix(SoulShopOmniUIBuyButton __instance)
        {
            if (_selectPress)
            {
                _selectPress = false;
                return;
            }

            // Prefix already consumed custom-row confirms. No native save writes.
        }
    }
}
