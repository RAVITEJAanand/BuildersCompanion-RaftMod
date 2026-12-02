using BepInEx.Configuration;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  CONFIG  -  every setting is a ConfigEntry, bound once in Plugin.Awake().
    //  The menu rows bind straight to these, so changes save to the .cfg file.
    //  Sections are numbered so the .cfg reads in menu order.
    // ============================================================================
    public static class ModConfig
    {
        public static ConfigEntry<KeyboardShortcut> MenuKey;
        public static ConfigEntry<bool> ControllerMenu;

        // Health Scanner
        public static ConfigEntry<bool> ScannerEnabled;
        public static ConfigEntry<KeyboardShortcut> ScannerKey;
        public static ConfigEntry<bool> ScannerVisible;
        public static ConfigEntry<float> ScannerRange;
        public static ConfigEntry<bool> ScannerShowUnreinforced;

        // Repair All / Reinforce All
        public static ConfigEntry<KeyboardShortcut> RepairAllKey;
        public static ConfigEntry<KeyboardShortcut> ReinforceAllKey;

        // Shark alert
        public static ConfigEntry<bool> SharkAlertEnabled;
        public static ConfigEntry<bool> SharkAlertSound;
        public static ConfigEntry<float> SharkAlertVolume;

        // Full Return
        public static ConfigEntry<bool> FullReturnEnabled;
        public static ConfigEntry<int> ReturnPercent;

        // Look-at info
        public static ConfigEntry<bool> LookInfoEnabled;
        public static ConfigEntry<bool> LookInfoStorage;
        public static ConfigEntry<bool> LookInfoTanks;
        public static ConfigEntry<int> LookInfoMaxLines;

        public static void Bind(ConfigFile cfg)
        {
            MenuKey = cfg.Bind("00 General", "MenuKey", new KeyboardShortcut(KeyCode.Home), "Opens / closes the settings menu.");
            ControllerMenu = cfg.Bind("00 General", "ControllerMenu", true, "Controller: press both sticks together (L3 + R3) to open the Konduri Mods picker (or this menu when it is the only Konduri mod installed), and B to close the menu.");

            ScannerEnabled = cfg.Bind("01 Health Scanner", "Enabled", true, "Raft Health Scanner: marks damaged foundations with their health and shows a raft health summary.");
            ScannerKey = cfg.Bind("01 Health Scanner", "ToggleKey", new KeyboardShortcut(KeyCode.End), "Shows / hides the scanner overlay (None = no hotkey).");
            ScannerVisible = cfg.Bind("01 Health Scanner", "Visible", true, "Whether the scanner overlay is currently shown (the toggle key flips this).");
            ScannerRange = cfg.Bind("01 Health Scanner", "Range", 60f, new ConfigDescription("Damaged foundations within this many metres get a marker.", new AcceptableValueRange<float>(10f, 200f)));
            ScannerShowUnreinforced = cfg.Bind("01 Health Scanner", "MarkUnreinforced", false, "Also mark foundations that are not reinforced yet (small blue markers).");

            RepairAllKey = cfg.Bind("02 Repair and Reinforce", "RepairAllKey", new KeyboardShortcut(KeyCode.None), "Hotkey for Repair All (None = menu button only).");
            ReinforceAllKey = cfg.Bind("02 Repair and Reinforce", "ReinforceAllKey", new KeyboardShortcut(KeyCode.None), "Hotkey for Reinforce All (None = menu button only).");

            SharkAlertEnabled = cfg.Bind("03 Shark Alert", "Enabled", true, "Warns you when a shark bites a foundation: on-screen alert with the direction, and a sound.");
            SharkAlertSound = cfg.Bind("03 Shark Alert", "Sound", true, "Play a sound with the alert.");
            SharkAlertVolume = cfg.Bind("03 Shark Alert", "Volume", 0.6f, new ConfigDescription("Alert sound volume.", new AcceptableValueRange<float>(0f, 1f)));

            FullReturnEnabled = cfg.Bind("04 Full Return", "Enabled", true, "Get more materials back when you remove building pieces with the axe (the game gives back 50%).");
            ReturnPercent = cfg.Bind("04 Full Return", "ReturnPercent", 100, new ConfigDescription("Share of the building cost you get back (50 = the game's normal amount).", new AcceptableValueRange<int>(50, 100)));

            LookInfoEnabled = cfg.Bind("05 Look-at Info", "Enabled", true, "Shows what is inside the chest, tank or battery you are looking at.");
            LookInfoStorage = cfg.Bind("05 Look-at Info", "StorageContents", true, "Show the contents of storage chests.");
            LookInfoTanks = cfg.Bind("05 Look-at Info", "TanksAndBatteries", true, "Show fill levels of water tanks, fuel tanks, engines and batteries.");
            LookInfoMaxLines = cfg.Bind("05 Look-at Info", "MaxStorageLines", 8, new ConfigDescription("How many different items a chest panel lists before '+N more'.", new AcceptableValueRange<int>(3, 20)));
        }
    }
}
