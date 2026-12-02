using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using RaftModKit;

namespace BuildersCompanion
{
    // ============================================================================
    //  Builder's Companion  -  BepInEx 5 plugin entry
    //  Repair, reinforce and look after your raft: Health Scanner, Repair All,
    //  Reinforce All, Shark Alert, Full Return, Look-at Info and /bc chat commands.
    //  Binds the config, applies Harmony patches (this assembly's, which include
    //  RaftModKit's cursor patch), registers the features on a KitRunner and builds
    //  the settings menu.
    // ============================================================================
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID    = "com.antigravity.builderscompanion";   // never change after release
        public const string NAME    = "Builder's Companion";
        public const string VERSION = "1.0.0";

        public static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            ModConfig.Bind(Config);

            try { new Harmony(GUID).PatchAll(); }
            catch (Exception e) { Log.LogError("Failed to apply Harmony patches: " + e); }

            // Raft 1.1.01 destroys BepInEx's manager object, so per-frame work lives on KitRunner.
            KitRunner.Start("BuildersCompanion_Runner", Log);
            RaftHealth.Register();
            SharkAlert.Register();
            LookInfo.Register();
            Menu.Build();   // also joins the Konduri controller picker (MenuSpec.ControllerMenu)

            Log.LogInfo(NAME + " " + VERSION + " loaded. " + ModConfig.MenuKey.Value + " opens the menu, "
                        + ModConfig.ScannerKey.Value + " toggles the Health Scanner, /bc help in chat lists the commands.");
        }
    }
}
