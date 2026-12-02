using System.Collections.Generic;
using RaftModKit;

namespace BuildersCompanion
{
    // ============================================================================
    //  MENU  -  describes the settings window; RaftModKit's KitMenu builds it.
    //  One ScreenSpec per rail entry. Rows bind straight to ModConfig entries.
    //  Every action here also has a hotkey option and a /bc chat command.
    // ============================================================================
    public static class Menu
    {
        public static KitMenu Instance;

        static string Key(BepInEx.Configuration.KeyboardShortcut k) { return k.MainKey == UnityEngine.KeyCode.None ? "(no key)" : k.ToString(); }

        public static void Build()
        {
            Instance = KitMenu.Create(new MenuSpec
            {
                ModName = Plugin.NAME,
                Subtitle = "Raft Upkeep",
                Monogram = "B",
                Version = Plugin.VERSION,
                ObjectPrefix = "BuildersCompanion",
                MenuKeyPressed = () => ModConfig.MenuKey.Value.IsDown() && !ChatTextFieldController.IsChatWindowSelected,
                MenuKeyLabel = () => ModConfig.MenuKey.Value.ToString(),
                ControllerMenu = () => ModConfig.ControllerMenu.Value,
                FooterHint = () => ModConfig.MenuKey.Value + " Menu  |  " + Key(ModConfig.ScannerKey.Value) + " Scanner  |  chat: /bc help",
                OverviewDescription = "Repair, reinforce and look after your raft.",
                CalloutTitle = "Chat commands",
                CalloutText = "Press Enter and type /bc help. /bc status, /bc repair, /bc reinforce, /bc scan, /bc info, /bc alert, /bc return 50-100.",
                Hotkeys = () => new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>(ModConfig.MenuKey.Value.ToString(), "Open / close this settings menu."),
                    new KeyValuePair<string, string>("L3 + R3", "Controller: both sticks pressed together open the Konduri Mods picker (this menu directly if it is the only Konduri mod). B closes this menu."),
                    new KeyValuePair<string, string>(Key(ModConfig.ScannerKey.Value), "Show / hide the Health Scanner overlay."),
                    new KeyValuePair<string, string>(Key(ModConfig.RepairAllKey.Value), "Repair All (set a key in the .cfg file)."),
                    new KeyValuePair<string, string>(Key(ModConfig.ReinforceAllKey.Value), "Reinforce All (set a key in the .cfg file)."),
                },
                Screens =
                {
                    new ScreenSpec
                    {
                        Title = "Raft Health",
                        Monogram = "H",
                        Description = "Find damaged foundations, then repair or reinforce the whole raft in one go. Costs are the same as the Building Hammer's.",
                        CardDescription = "Health Scanner, Repair All, Reinforce All.",
                        Build = s =>
                        {
                            var scan = s.Group("Health Scanner");
                            s.Toggle(scan, "S", "Health Scanner", "Marks damaged foundations with their health and shows a raft health panel.", ModConfig.ScannerEnabled);
                            s.Toggle(scan, "V", "Show Overlay", "The scanner overlay itself (also the " + Key(ModConfig.ScannerKey.Value) + " key or /bc scan).", ModConfig.ScannerVisible, true);
                            s.Slider(scan, "R", "Marker Range", "Damaged foundations within this distance get a marker.", ModConfig.ScannerRange, 10f, 200f, 10f, " m");
                            s.Toggle(scan, "U", "Mark Unreinforced", "Small blue markers on foundations that are not reinforced yet.", ModConfig.ScannerShowUnreinforced, true);

                            var work = s.Group("Repair and Reinforce");
                            s.Button(work, "R", "Repair All", "Repairs every damaged hull block, worst first, at the hammer's cost. Also /bc repair.", "Repair", RaftHealth.RepairAll);
                            s.Button(work, "F", "Reinforce All", "Reinforces every bare foundation, nearest first, at the hammer's cost. Also /bc reinforce.", "Reinforce", RaftHealth.ReinforceAll);
                            s.Hotkey(work, Key(ModConfig.RepairAllKey.Value), "Repair All hotkey (RepairAllKey in the .cfg file).");
                            s.Hotkey(work, Key(ModConfig.ReinforceAllKey.Value), "Reinforce All hotkey (ReinforceAllKey in the .cfg file).");
                        }
                    },
                    new ScreenSpec
                    {
                        Title = "Shark Alert",
                        Monogram = "A",
                        Description = "A warning the moment a shark bites your raft: where it is, how badly, and a red marker on the block.",
                        CardDescription = "On-screen warning and sound when a shark bites.",
                        Build = s =>
                        {
                            var card = s.Group("Shark Alert");
                            s.Toggle(card, "A", "Shark Alert", "Warn when a shark bites a foundation (also /bc alert).", ModConfig.SharkAlertEnabled);
                            s.Toggle(card, "S", "Sound", "Play a sound with the warning.", ModConfig.SharkAlertSound, true);
                            s.Slider(card, "V", "Volume", "How loud the warning sound is.", ModConfig.SharkAlertVolume, 0f, 100f, 5f, "%", 100f);
                            s.Callout("Note", "If another mod stops sharks from biting the raft (for example Sailor's Companion's Anti-Shark Raft Damage), there is nothing to warn about while that option is on.");
                        }
                    },
                    new ScreenSpec
                    {
                        Title = "Full Return",
                        Monogram = "R",
                        Description = "Get more of your materials back when you remove building pieces with the axe. The game gives back 50%.",
                        CardDescription = "Up to 100% of materials back when deconstructing.",
                        Build = s =>
                        {
                            var card = s.Group("Full Return");
                            s.Toggle(card, "R", "Full Return", "Give back more than the game's 50% when you remove a building piece.", ModConfig.FullReturnEnabled);
                            s.Slider(card, "%", "Materials Back", "Share of the building cost you get back. Never more than it cost.", ModConfig.ReturnPercent, 50, 100, 5, "%");
                        }
                    },
                    new ScreenSpec
                    {
                        Title = "Look-at Info",
                        Monogram = "I",
                        Description = "Look at a chest, tank or battery to see what's in it, without opening it.",
                        CardDescription = "Chest contents, tank and battery levels.",
                        Build = s =>
                        {
                            var card = s.Group("Look-at Info");
                            s.Toggle(card, "I", "Look-at Info", "A small panel next to the crosshair (also /bc info).", ModConfig.LookInfoEnabled);
                            s.Toggle(card, "C", "Chest Contents", "List what's inside storage chests, largest stacks first.", ModConfig.LookInfoStorage, true);
                            s.Toggle(card, "T", "Tanks and Batteries", "Water, fuel, engine, honey and compost levels, and battery charge.", ModConfig.LookInfoTanks, true);
                            s.Slider(card, "#", "Items Listed", "How many different items a chest panel lists.", ModConfig.LookInfoMaxLines, 3, 20, 1, "");
                        }
                    },
                },
            });
        }
    }
}
