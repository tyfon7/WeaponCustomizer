using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using SPTushonka.Reflection.Il2Cpp;

namespace WeaponCustomizer;

[BepInPlugin("com.tyfon.weaponcustomizer", "Tyfon.WeaponCustomizer", "5.0.0")]
public class Plugin : BasePlugin
{
    public static Plugin Instance;

    public new ManualLogSource Log => base.Log;

    public override void Load()
    {
        Instance = this;

        Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);

        Settings.Init(Config);

        LoadPatches.Enable();
        EditPatches.Enable();
        ClonePatches.Enable();
        ApplyPatches.Enable();
    }

    public static bool InRaid()
    {
        var instance = Singleton<AbstractGame>.Instance;
        return instance != null && instance.InRaid;
    }
}