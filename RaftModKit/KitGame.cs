using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RaftModKit
{
    // ============================================================================
    //  KIT GAME  -  safe lookups into Raft's game state, shared by the Konduri mods.
    //  Everything returns null/false instead of throwing when the player is in the
    //  main menu, on a loading screen, or the game object isn't ready yet.
    // ============================================================================
    public static class KitGame
    {
        // Hull blocks the Building Hammer can repair (see Hammer.HandleRepairingAndReinforcement).
        public static readonly HashSet<int> HullBlockIndices = new HashSet<int> { 2, 8, 189, 382, 383, 387, 503 };

        public static Network_Player LocalPlayer()
        {
            try
            {
                var net = ComponentManager<Raft_Network>.Value;
                if (net != null)
                {
                    var p = net.GetLocalPlayer();
                    if (p != null) return p;
                }
                return ComponentManager<Network_Player>.Value;
            }
            catch { return null; }
        }

        /// <summary>True once a world is fully loaded and playable (not the menu, not a loading screen).</summary>
        public static bool InWorld()
        {
            try
            {
                if (LoadSceneManager.IsLoadingScene || !LoadSceneManager.IsGameSceneLoaded) return false;
                if (SaveAndLoad.IsGameLoading) return false;
                return LocalPlayer() != null;
            }
            catch { return false; }
        }

        public static bool IsHost { get { try { return Raft_Network.IsHost; } catch { return true; } } }

        public static Camera Camera()
        {
            var c = UnityEngine.Camera.main;
            if (c != null) return c;
            var p = LocalPlayer();
            return p != null ? p.GetComponentInChildren<Camera>() : null;
        }

        /// <summary>Some game UI (inventory, crafting, pause) or any mod menu is open.</summary>
        public static bool AnyMenuOpen()
        {
            try { if (CanvasHelper.ActiveMenu != MenuType.None) return true; } catch { }
            return KitMenu.OpenKitMenus > 0 || KitMenu.AnyLegacyMenuOpen();
        }

        public static Item_Base HeldItem()
        {
            try
            {
                var p = LocalPlayer();
                return p != null ? p.PlayerItemManager.useItemController.GetCurrentItemInHand() : null;
            }
            catch { return null; }
        }

        public static bool HoldingHammer()
        {
            var item = HeldItem();
            return item != null && item.UniqueName.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static List<Block> PlacedBlocks()
        {
            try { return BlockCreator.GetPlacedBlocks(); }
            catch { return new List<Block>(); }
        }

        public static bool IsHull(Block b)
        {
            return b != null && b.buildableItem != null && HullBlockIndices.Contains(b.buildableItem.UniqueIndex);
        }

        /// <summary>Reads a private field (e.g. Hammer.repairItem) without a publicized assembly.</summary>
        public static T Field<T>(object instance, string name)
        {
            return Traverse.Create(instance).Field(name).GetValue<T>();
        }

        /// <summary>How many times a cost can be paid from the player's own inventory.</summary>
        public static int Affordable(CostMultiple[] cost, Inventory inv)
        {
            if (cost == null || inv == null) return 0;
            if (Cheat.UseGodMode) return int.MaxValue;
            int best = int.MaxValue;
            foreach (var c in cost)
            {
                if (c == null || c.amount <= 0) continue;
                int have = 0;
                foreach (var item in c.items) if (item != null) have += inv.GetItemCount(item.UniqueName);
                best = Mathf.Min(best, have / c.amount);
            }
            return best;
        }

        public static string CostText(CostMultiple[] cost, int times = 1)
        {
            if (cost == null) return "";
            var parts = new List<string>();
            foreach (var c in cost)
            {
                if (c == null || c.items == null || c.items.Length == 0) continue;
                string n = c.items[0].settings_Inventory != null ? c.items[0].settings_Inventory.DisplayName : c.items[0].UniqueName;
                parts.Add(c.amount * times + " " + n);
            }
            return string.Join(", ", parts.ToArray());
        }

        public static string Label(KeyboardShortcut k) { return k.ToString(); }
    }
}
