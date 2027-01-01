using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using EFT.UI.Screens;
using EFT.UI.WeaponModding;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.Events;

namespace WeaponCustomizer;

public static class EditPatches
{
    private static readonly string[] MovableMods =
    [
        "mod_foregrip",
        "mod_stock",
        "mod_stock_000",
        "mod_stock_001",
        "mod_stock_002",
        "mod_stock_akms",
        "mod_sight_front",
        "mod_sight_rear",
        "mod_scope",
        "mod_scope_000",
        "mod_scope_001",
        "mod_scope_002",
        "mod_scope_003",
        "mod_tactical",
        "mod_tactical001",
        "mod_tactical002",
        "mod_tactical_000",
        "mod_tactical_001",
        "mod_tactical_002",
        "mod_tactical_003",
        "mod_tactical_004",
        "mod_mount",
        "mod_mount_000",
        "mod_mount_001",
        "mod_mount_002",
        "mod_mount_003",
        "mod_mount_004",
        "mod_mount_005",
        "mod_mount_006",
        "mod_bipod"
    ];

    private const string MultitoolId = "544fb5454bdc2df8738b456a";

    private static DefaultUIButton RevertButton;

    public static void Enable()
    {
        new BoneMoverPatch().Enable();
        new EditBuildRevertButtonPatch().Enable();
        new WeaponModdingRevertButtonPatch().Enable();
        new AssemblePatch().Enable();
        new CheckIfAlreadyBuiltPatch().Enable();

        new LoadBuildPatch().Enable();
        new FindBuildPatch().Enable();
        new SaveBuildPatch().Enable();
        new RemoveBuildPatch().Enable();

        new ModdingIsActiveInRaidPatch().Enable();
        new ModdingIsInteractiveInRaidPatch().Enable();
        new ModWeaponInRaidPatch().Enable();
        new SimpleModdingScreenPatch().Enable();
    }

    public class BoneMoverPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show));
        }

        [PatchPostfix]
        public static void Postfix(
            ModdingScreenSlotView __instance,
            Slot slot,
            IItemObserverScreen moddingScreen,
            CompoundItem item,
            Transform modBone)
        {
            if (item is not Weapon weapon)
            {
                return;
            }

            if (!Settings.MoveEverything.Value && !MovableMods.Contains(modBone.name))
            {
                // May need to clean up if the draggable bone was already created
                var draggableBone = __instance._boneIcon.GetComponent<DraggableBone>();
                if (draggableBone != null)
                {
                    draggableBone.Reset();
                    UnityEngine.Object.Destroy(draggableBone);
                }
                else
                {
                    // Or if the mod was customized (otherwise there is no way to reset it)
                    var customizedMod = modBone.GetComponent<CustomizedMod>();
                    if (customizedMod != null)
                    {
                        customizedMod.Reset();
                        UnityEngine.Object.Destroy(customizedMod);
                    }

                    if (weapon.IsCustomized(slot, out _))
                    {
                        weapon.ResetCustomization(slot);
                        OnModMoved(weapon, moddingScreen);
                    }
                }

                return;
            }

            Action updatePositions = null;
            CameraViewporter viewporter = null;
            if (moddingScreen.TryCast<EditBuildScreen>() is { } editBuildScreen)
            {
                updatePositions = editBuildScreen.UpdatePositions;
                viewporter = editBuildScreen._viewporter;
            }
            else if (moddingScreen.TryCast<WeaponModdingScreen>() is { } weaponModdingScreen)
            {
                updatePositions = weaponModdingScreen.UpdatePositions;
                viewporter = weaponModdingScreen._viewporter;
            }
            else
            {
                Plugin.Instance.Log.LogError($"Unhandled type of IItemObserverScreen: {moddingScreen.GetType()}, ilcpp type is {new Il2CppSystem.Object(moddingScreen.Pointer).GetIl2CppType()}");
                return;
            }

            __instance._boneIcon.GetOrAddComponent<DraggableBone>().Init(
                __instance._boneIcon,
                modBone,
                weapon,
                slot,
                viewporter,
                (done) =>
                {
                    updatePositions();

                    if (done)
                    {
                        OnModMoved(weapon, moddingScreen);
                    }
                });
        }

        private static void OnModMoved(Weapon weapon, IItemObserverScreen moddingScreen)
        {
            EditBuildScreen editBuildScreen = moddingScreen.TryCast<EditBuildScreen>();
            if (editBuildScreen != null)
            {
                editBuildScreen.CheckForVitalParts(); // Triggers assemble button
            }

            if (weapon.IsCustomized())
            {
                RevertButton.ShowGameObject();
            }
            else
            {
                RevertButton.HideGameObject();
            }

            if (editBuildScreen != null && !weapon.CustomizationsMatch(editBuildScreen._selectedBuild))
            {
                editBuildScreen.AddOrRemoveFromItem(); // Mark build as dirty
            }
        }
    }

    public class EditBuildRevertButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.UpdateItem));
        }

        [PatchPostfix]
        public static void Postfix(EditBuildScreen __instance, Item newItem)
        {
            CreateRevertButton(__instance, newItem, __instance._backButton);
        }
    }

    public class WeaponModdingRevertButtonPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(WeaponModdingScreen), nameof(WeaponModdingScreen.Show), [typeof(Item), typeof(InventoryController), typeof(Il2CppReferenceArray<CompoundItem>)]);
        }

        [PatchPostfix]
        public static void Postfix(WeaponModdingScreen __instance, Item item)
        {
            CreateRevertButton(__instance, item, __instance._backButton);
        }
    }

    private static void CreateRevertButton(MonoBehaviour __instance, Item item, DefaultUIButton backButton)
    {
        var foundTransform = __instance.transform.Find("RevertButton");
        if (foundTransform != null)
        {
            RevertButton = foundTransform.GetComponent<DefaultUIButton>();
        }
        else
        {
            RevertButton = UnityEngine.Object.Instantiate(backButton, backButton.transform.parent, false);
            RevertButton.name = "RevertButton";
            RevertButton.SetHeaderText("Revert");

            RectTransform revertTransform = RevertButton.RectTransform();
            revertTransform.pivot = Vector2.one;
            revertTransform.anchorMin = revertTransform.anchorMax = Vector2.one;
            revertTransform.anchoredPosition = new Vector2(revertTransform.anchoredPosition.x, -25f);
        }

        RevertButton.OnClick.RemoveAllListeners();
        if (item is Weapon weapon)
        {
            RevertButton.OnClick.AddListener(OnRevert(__instance));

            if (weapon.IsCustomized())
            {
                RevertButton.ShowGameObject();
            }
            else
            {
                RevertButton.HideGameObject();
            }
        }
        else
        {
            RevertButton.HideGameObject();
        }
    }

    private static UnityAction OnRevert(MonoBehaviour screen)
    {
        Action onClick = () =>
        {
            foreach (var bone in screen.GetComponentsInChildren<DraggableBone>())
            {
                bone.Reset();
            }
        };

        return onClick;
    }

    public class AssemblePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponAssembler), nameof(WeaponAssembler.Assemble));
        }

        // itemBody is the real weapon, buildWeapon is the temporary preset being applied to the itemBody
        [PatchPostfix]
        public static async void Postfix(Weapon itemBody, Weapon buildWeapon, Il2CppTasks.Task<bool> __result)
        {
            if (!await __result)
            {
                return;
            }

            buildWeapon.CopyCustomizations(itemBody);
        }
    }

    public class CheckIfAlreadyBuiltPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponAssembler), nameof(WeaponAssembler.IsSameBuild));
        }

        [PatchPostfix]
        //public static void Postfix(IEnumerable<Item> installedMods, Weapon assemblingWeapon, ref bool __result)
        public static void Postfix(CompoundItem first, CompoundItem second, bool ignoreMagazines, ref bool __result)
        {
            if (!__result)
            {
                return;
            }

            if (first is not Weapon firstWeapon || second is not Weapon secondWeapon)
            {
                // Plugin.Instance.Log.LogError("WeaponAssembler.IsSameBuild wasn't passed weapons");
                return;
            }

            __result = firstWeapon.CustomizationsMatch(secondWeapon);
        }
    }

    public class LoadBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.UpdateItem));
        }

        [PatchPrefix]
        public static void Prefix(EditBuildScreen __instance, Item newItem)
        {
            if (newItem is not Weapon weapon || __instance._selectedBuild == null)
            {
                return;
            }

            __instance._selectedBuild.ApplyCustomizations(weapon);
        }
    }

    // FindBuild looks for matching item templates. Assert that the customizations match too.
    // This means you can't have multiple builds with the same mods but different customizations.
    public class FindBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.FindBuild));
        }

        [PatchPostfix]
        public static void Postfix(Item item, ref WeaponBuild __result)
        {
            if (__result == null || item is not Weapon weapon)
            {
                return;
            }

            if (weapon.CustomizationsMatch(__result))
            {
                return;
            }

            __result = null;
            return;
        }
    }

    public class SaveBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.SaveBuild));
        }

        [PatchPostfix]
        public static void Postfix(WeaponBuild build)
        {
            if (build.Item is not Weapon weapon)
            {
                return;
            }

            weapon.SaveAsPreset(build);
        }
    }

    public class RemoveBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.RemoveBuild));
        }

        [PatchPrefix]
        public static void Prefix(WeaponBuildsStorage __instance, MongoID buildId, ref WeaponBuild __state)
        {
            __instance.WeaponBuilds.TryGetValue(buildId, out __state);
        }

        [PatchPostfix]
        public static async void Postfix(Il2CppTasks.Task<IResult> __result, WeaponBuild __state)
        {
            if (__state != null && (await __result).Succeed)
            {
                __state.RemoveCustomizations();
            }
        }
    }

    public class ModdingIsActiveInRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsActive));
        }

        [PatchPostfix]
        public static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref bool __result)
        {
            if (__instance._item is not Weapon || Settings.ModifyRaidWeapons.Value == ModRaidWeapon.Never)
            {
                return;
            }

            if (button == EItemInfoButton.Modding)
            {
                __result = true;
            }
        }
    }

    public class ModdingIsInteractiveInRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive));
        }

        [PatchPostfix]
        public static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
        {
            if (button == EItemInfoButton.Modding && Plugin.InRaid() && __instance._itemController?.TryCast<InventoryController>() is { } inventoryController)
            {
                if (inventoryController.ID == __instance._item.Owner.ID && inventoryController.IsItemEquipped(__instance._item))
                {
                    __result = new FailedResult("You can't edit equipped weapon");
                    return;
                }

                if (Settings.ModifyRaidWeapons.Value == ModRaidWeapon.WithTool && !inventoryController.Inventory.Equipment.GetAllItems().Any(i => i.TemplateId == MultitoolId))
                {
                    __result = new FailedResult("Inventory Errors/Not moddable without multitool");
                    return;
                }

                __result = SuccessfulResult.New;
            }
        }
    }

    // The game refuses to open the modding screen in raid, so open it here instead
    // ItemUiContext.ModWeapon is inlined into this method, so patching ModWeapon itself does nothing
    public class ModWeaponInRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(BaseItemContextInteractions), nameof(BaseItemContextInteractions.ButtonItemOverlook));
        }

        [PatchPrefix]
        public static bool Prefix(BaseItemContextInteractions __instance)
        {
            if (!Plugin.InRaid())
            {
                return true;
            }

            __instance._onCloseAction?.Invoke();

            var itemUiContext = __instance.ItemUiContext;
            new WeaponModdingScreen.WeaponModdingScreenController(
                __instance.Item,
                itemUiContext._inventoryController,
                itemUiContext.PlayerCollections).ShowScreen(EScreenState.Queued);

            return false;
        }
    }

    public class SimpleModdingScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ModdingScreenSlotView), nameof(ModdingScreenSlotView.Show));
        }

        [PatchPostfix]
        public static void Postfix(ModdingScreenSlotView __instance)
        {
            if (!Plugin.InRaid())
            {
                return;
            }

            __instance._lineRenderer.gameObject.SetActive(false);
            __instance._tooltipHoverArea.gameObject.SetActive(false);
        }
    }
}