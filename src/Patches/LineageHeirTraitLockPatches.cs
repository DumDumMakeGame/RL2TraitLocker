using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace TraitLocker.Patches
{
    /// <summary>
    /// Apply TraitOne / TraitTwo to the rightmost heir mid-CreateRandomCharacters,
    /// same timing window as Preferential Treatment / Existential Appeasement
    /// (after class/spell for last index, before InitializeLook / SetGoldGain).
    /// Pattern verified in v0.3.7/v0.3.8 investigation (pre-InitializeLook transpiler).
    /// </summary>
    internal static class LineageHeirTraitLock
    {
        private static bool _insideCreateRandomCharacters;
        private static bool _insideRandomizeChildren;
        private static bool _insideUpdateSelected;
        private static bool _applyingLock;
        private static LineageWindowController _activeController;

        public static void BeforeInitializeLookDuringCreate(
            CharacterData characterData,
            LineageWindowController controller)
        {
            try
            {
                if (characterData == null || controller == null)
                    return;

                var dataField = AccessTools.Field(typeof(LineageWindowController), "m_characterDataArray");
                var data = dataField?.GetValue(controller) as CharacterData[];
                if (data == null || data.Length == 0)
                    return;

                int rm = data.Length - 1;
                if (!ReferenceEquals(characterData, data[rm]))
                    return;

                ForceTraits(characterData, "CreateRandomCharacters.pre-InitializeLook");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"BeforeInitializeLookDuringCreate failed: {ex}");
            }
        }

        [HarmonyPatch(typeof(LineageWindowController), "CreateRandomCharacters")]
        public static class CreateRandomCharactersPatch
        {
            static void Prefix(LineageWindowController __instance)
            {
                _insideCreateRandomCharacters = true;
                _activeController = __instance;
            }

            static void Finalizer(LineageWindowController __instance, Exception __exception)
            {
                _insideCreateRandomCharacters = false;
                if (!_insideRandomizeChildren)
                    _activeController = null;
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                MethodInfo initLook = AccessTools.Method(
                    typeof(LookController),
                    nameof(LookController.InitializeLook),
                    new[] { typeof(CharacterData) });
                MethodInfo hook = AccessTools.Method(
                    typeof(LineageHeirTraitLock),
                    nameof(BeforeInitializeLookDuringCreate));

                if (initLook == null || hook == null)
                {
                    Plugin.Log?.LogError(
                        $"CreateRandomCharacters transpiler: missing method initLook={initLook != null} hook={hook != null}");
                    return instructions;
                }

                var list = new List<CodeInstruction>(instructions);
                int injected = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!list[i].Calls(initLook))
                        continue;

                    // stack before callvirt: [lookController, characterData]
                    var inject = new[]
                    {
                        new CodeInstruction(OpCodes.Dup),
                        new CodeInstruction(OpCodes.Ldarg_0),
                        new CodeInstruction(OpCodes.Call, hook)
                    };
                    list.InsertRange(i, inject);
                    i += inject.Length;
                    injected++;
                }

                // 1.0.44: HeirFlow probe noise muted (PlayerCard focus).
                if (injected == 0)
                    Plugin.Log?.LogError("CreateRandomCharacters transpiler found ZERO InitializeLook call sites.");

                return list;
            }
        }

        [HarmonyPatch(typeof(LineageWindowController), "RandomizeChildren")]
        public static class RandomizeChildrenPatch
        {
            static void Prefix(LineageWindowController __instance)
            {
                _insideRandomizeChildren = true;
                _activeController = __instance;
            }

            static void Postfix(LineageWindowController __instance)
            {
                _insideRandomizeChildren = false;
                _activeController = null;
            }
        }

        [HarmonyPatch(typeof(PlayerLookController), nameof(PlayerLookController.InitializeLook))]
        public static class PlayerInitializeLookPatch
        {
            static void Prefix(PlayerLookController __instance, CharacterData charData)
            {
                if (!_insideCreateRandomCharacters || charData == null || _activeController == null)
                    return;

                TryLockIfRightmost(charData, "PlayerLookController.InitializeLook.Prefix");
            }
        }

        [HarmonyPatch(typeof(LineageWindowController), "UpdateSelectedCharacter")]
        public static class UpdateSelectedCharacterPatch
        {
            static void Prefix(LineageWindowController __instance)
            {
                if (_insideUpdateSelected)
                    return;

                _insideUpdateSelected = true;
                try
                {
                    ApplyToRightmost(__instance, "UpdateSelectedCharacter.Prefix", refreshGold: false);
                }
                finally
                {
                    _insideUpdateSelected = false;
                }
            }
        }

        private static void TryLockIfRightmost(CharacterData characterData, string reason)
        {
            var dataField = AccessTools.Field(typeof(LineageWindowController), "m_characterDataArray");
            var data = dataField?.GetValue(_activeController) as CharacterData[];
            if (data == null || data.Length == 0)
                return;

            CharacterData rightmost = data[data.Length - 1];
            if (!ReferenceEquals(characterData, rightmost))
                return;

            ForceTraits(characterData, reason);
        }

        private static void ForceTraits(CharacterData character, string reason)
        {
            if (character == null)
                return;

            // TL-571: owned on vanilla rows, independent slots.
            // Preferential Treatment (110) owned → TraitOne from cfg pick.
            // Existential Appeasement (120) owned → TraitTwo from cfg pick.
            // Random leaves the rolled trait. TL-623: None forces that heir trait empty.
            bool oneOn = TraitShopCatalog.HasOwnedGate(TraitSlot.One);
            bool twoOn = TraitShopCatalog.HasOwnedGate(TraitSlot.Two);
            bool slotOneNone = false;
            if (oneOn || twoOn)
            {
                TraitType desiredOne = TraitType.None;
                TraitType desiredTwo = TraitType.None;

                if (oneOn)
                    desiredOne = TraitLockerSave.TraitOneChosen;
                if (twoOn)
                    desiredTwo = TraitLockerSave.TraitTwoChosen;

                bool slotOneConcrete = oneOn
                    && TraitLockerSave.TraitOneKind == TraitPickerKind.Trait
                    && desiredOne != TraitType.None;
                bool slotTwoConcrete = twoOn
                    && TraitLockerSave.TraitTwoKind == TraitPickerKind.Trait
                    && desiredTwo != TraitType.None;
                slotOneNone = oneOn && TraitLockerSave.TraitOneKind == TraitPickerKind.None;
                bool slotTwoNone = twoOn && TraitLockerSave.TraitTwoKind == TraitPickerKind.None;

                if (slotOneConcrete)
                {
                    character.TraitOne = desiredOne;
                    if (character.TraitTwo == character.TraitOne)
                        character.TraitTwo = TraitType.None;
                }
                else if (slotOneNone)
                {
                    character.TraitOne = TraitType.None;
                }

                if (slotTwoConcrete)
                {
                    // 1.0.165: slot 1 Random keeps the locked TraitTwo.
                    // A conflicting rolled TraitOne is rerolled on the heir only.
                    // Slot 1 None is already empty, so it does not conflict.
                    if (!slotOneConcrete)
                    {
                        character.TraitTwo = desiredTwo;
                        if (!slotOneNone
                            && TraitCatalog.TraitsConflict(character.TraitOne, desiredTwo))
                        {
                            TraitType replacement = TraitCatalog.RerollCompatibleWith(desiredTwo);
                            character.TraitOne = replacement;
                        }
                    }
                    else
                    {
                        TraitType two = desiredTwo;
                        if (TraitCatalog.TraitsConflict(character.TraitOne, two))
                            two = TraitCatalog.EnsureValid(two, character.TraitOne);
                        character.TraitTwo = two;
                        if (character.TraitOne == character.TraitTwo)
                            character.TraitTwo = TraitType.None;
                    }
                }
                else if (slotTwoNone)
                {
                    character.TraitTwo = TraitType.None;
                }
            }

            // TL-622: after the natural roll and the locks, a heir with exactly
            // one trait keeps that trait on TraitOne and TraitTwo blank.
            // This runs regardless of the lock values, including slot 1 locked to None.
            // Config stays.
            bool oneFilled = character.TraitOne != TraitType.None;
            bool twoFilled = character.TraitTwo != TraitType.None;
            if (oneFilled != twoFilled)
            {
                if (!oneFilled)
                    character.TraitOne = character.TraitTwo;
                character.TraitTwo = TraitType.None;
            }
        }

        internal static void ApplyToRightmost(
            LineageWindowController controller,
            string reason,
            bool refreshGold)
        {
            if (controller == null || _applyingLock)
                return;

            _applyingLock = true;
            try
            {
                var dataField = AccessTools.Field(typeof(LineageWindowController), "m_characterDataArray");
                var goldField = AccessTools.Field(typeof(LineageWindowController), "m_goldFlags");
                var data = dataField?.GetValue(controller) as CharacterData[];
                if (data == null || data.Length == 0)
                    return;

                int rightmost = data.Length - 1;
                CharacterData character = data[rightmost];
                ForceTraits(character, reason);

                if (refreshGold)
                    RefreshGoldFlag(controller, goldField, character, rightmost);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"ApplyToRightmost failed ({reason}): {ex}");
            }
            finally
            {
                _applyingLock = false;
            }
        }

        private static void RefreshGoldFlag(
            LineageWindowController controller,
            FieldInfo goldField,
            CharacterData character,
            int rightmost)
        {
            try
            {
                var flags = goldField?.GetValue(controller) as LineageGoldFlagController[];
                if (flags == null || rightmost < 0 || rightmost >= flags.Length || flags[rightmost] == null)
                    return;

                float gold =
                    TraitManager.GetActualTraitGoldGain(character.TraitOne) +
                    TraitManager.GetActualTraitGoldGain(character.TraitTwo);
                flags[rightmost].SetGoldGain(gold);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"RefreshGoldFlag failed: {ex.Message}");
            }
        }
    }
}
