using System.Collections.Generic;
using HarmonyLib;
using RaftModKit;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  FULL RETURN  -  more materials back when a building piece is removed.
    //  Vanilla: Axe.DestroyBlock -> RemovePlaceables.ReturnItemsFromBlock(giveItems: true), which
    //  gives CeilToInt(amount * 0.5) of each cost's first item for pieces without an
    //  itemToReturnOnDestroy (floors, walls, foundations, ...). Placeables that return themselves
    //  (chests, tables, ...) already come back whole and are left alone.
    //  This postfix tops the vanilla amount up to ReturnPercent of the cost, never above 100%,
    //  so building and removing can never create materials. Only the local player who removed
    //  the piece gets them (vanilla's own rule), and a full inventory drops the rest at their feet.
    // ============================================================================
    public static class FullReturn
    {
        public static int ExtraItemsThisSession;

        public static void Apply(Block block, Network_Player player)
        {
            if (!ModConfig.FullReturnEnabled.Value || block == null || player == null || !player.IsLocalPlayer) return;
            if (block.itemToReturnOnDestroy != null || block.buildableItem == null || block.buildableItem.settings_recipe == null) return;
            if (GameModeValueManager.GetCurrentGameModeValue().playerSpecificVariables.unlimitedResources) return;

            int pct = Mathf.Clamp(ModConfig.ReturnPercent.Value, 50, 100);
            if (pct <= 50) return;

            var given = new List<string>();
            foreach (var cost in block.buildableItem.settings_recipe.NewCost)
            {
                if (cost == null || cost.amount <= 0 || cost.items == null || cost.items.Length == 0 || cost.items[0] == null) continue;
                int vanilla = Mathf.CeilToInt(cost.amount * 0.5f);
                int target = Mathf.Min(cost.amount, Mathf.CeilToInt(cost.amount * pct / 100f));
                int extra = target - vanilla;
                if (extra <= 0) continue;
                player.Inventory.AddItem(cost.items[0].UniqueName, extra);
                ExtraItemsThisSession += extra;
                given.Add("+" + extra + " " + cost.items[0].UniqueName);
            }
            if (given.Count > 0)
                Plugin.Log.LogInfo("Full Return (" + pct + "%): " + string.Join(", ", given.ToArray()) + " for " + block.buildableItem.UniqueName);
        }
    }

    [HarmonyPatch(typeof(RemovePlaceables), nameof(RemovePlaceables.ReturnItemsFromBlock))]
    static class RemovePlaceables_ReturnItems_FullReturnPatch
    {
        static void Postfix(Block block, Network_Player player, bool giveItems, bool __result)
        {
            if (!__result || !giveItems) return;
            try { FullReturn.Apply(block, player); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Full Return failed: " + e.Message); }
        }
    }
}
