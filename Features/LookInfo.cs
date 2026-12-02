using System.Collections.Generic;
using System.Linq;
using RaftModKit;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  LOOK-AT INFO  -  a small panel next to the crosshair for the block you look at:
    //    storage chests     -> what's inside (largest stacks first) and slots used
    //    tanks              -> water tank, fuel tank, engine fuel, biofuel, recycler levels
    //    batteries          -> charge left
    //    damaged hull block -> its health and whether it is reinforced
    //  Read-only: it never opens, moves or changes anything. Refreshed 6-7 times a second.
    // ============================================================================
    public static class LookInfo
    {
        static string title;
        static string[] lines;
        static float nextUpdate;
        const float Reach = 6f;

        public static void Register()
        {
            KitRunner.Add("LookInfo", Tick, Gui, () => { title = null; lines = null; });
        }

        static void Tick()
        {
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.15f;
            title = null; lines = null;
            if (!ModConfig.LookInfoEnabled.Value || KitGame.AnyMenuOpen()) return;

            Block block = LookedAtBlock();
            if (block == null || block.buildableItem == null) return;

            var list = new List<string>();
            if (ModConfig.LookInfoStorage.Value) AddStorage(block, list);
            if (ModConfig.LookInfoTanks.Value) AddTanksAndBatteries(block, list);
            if (KitGame.IsHull(block) && block.CanBeRepaired())
                list.Add("Health " + Mathf.FloorToInt(block.NormalizedHealth * 100f) + "%" + (block is Block_Foundation ? (block.Reinforced ? ", reinforced" : ", not reinforced") : ""));
            if (list.Count == 0) return;

            var inv = block.buildableItem.settings_Inventory;
            title = inv != null && !string.IsNullOrEmpty(inv.DisplayName) ? inv.DisplayName : block.buildableItem.UniqueName;
            lines = list.ToArray();
        }

        static Block LookedAtBlock()
        {
            var cam = KitGame.Camera();
            if (cam == null) return null;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var hits = Physics.RaycastAll(ray, Reach, ~0, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return null;
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var me = KitGame.LocalPlayer();
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (me != null && h.collider.transform.IsChildOf(me.transform)) continue;
                var b = h.collider.GetComponentInParent<Block>();
                if (b != null) return b;
                if (!h.collider.isTrigger) return null;   // a solid non-block surface is in the way
            }
            return null;
        }

        static void AddStorage(Block block, List<string> list)
        {
            var storage = block.GetComponentInChildren<Storage_Small>();
            if (storage == null) return;
            var inv = storage.GetInventoryReference();
            if (inv == null) return;

            var counts = new Dictionary<string, int>();
            int used = 0, total = inv.GetSlotCount();
            for (int i = 0; i < total; i++)
            {
                var slot = inv.GetSlot(i);
                if (slot == null || slot.IsEmpty || slot.itemInstance == null || slot.itemInstance.baseItem == null) continue;
                used++;
                var item = slot.itemInstance.baseItem;
                string name = item.settings_Inventory != null && !string.IsNullOrEmpty(item.settings_Inventory.DisplayName) ? item.settings_Inventory.DisplayName : item.UniqueName;
                int c; counts.TryGetValue(name, out c);
                counts[name] = c + slot.itemInstance.Amount;
            }
            list.Add("Slots " + used + " / " + total);
            if (counts.Count == 0) { list.Add("Empty"); return; }
            int max = Mathf.Max(1, ModConfig.LookInfoMaxLines.Value);
            foreach (var kv in counts.OrderByDescending(k => k.Value).Take(max)) list.Add(kv.Value + "  " + kv.Key);
            if (counts.Count > max) list.Add("+" + (counts.Count - max) + " more");
        }

        static void AddTanksAndBatteries(Block block, List<string> list)
        {
            foreach (var tank in block.GetComponentsInChildren<Tank>())
            {
                if (tank == null || tank.maxCapacity <= 0f) continue;
                list.Add(TankName(tank) + " " + Mathf.FloorToInt(tank.CurrentTankAmount) + " / " + Mathf.RoundToInt(tank.maxCapacity));
            }
            foreach (var battery in block.GetComponentsInChildren<Battery>())
            {
                if (battery == null) continue;
                list.Add(battery.BatterySlotIsEmpty ? "Battery: empty slot"
                                                    : "Battery " + Mathf.RoundToInt(battery.NormalizedBatteryLeft * 100f) + "% (" + battery.BatteryUses + " uses)");
            }
        }

        static string TankName(Tank tank)
        {
            switch (tank.tankFiltrationType)
            {
                case FuelValue_FiltrationType.FV_WATERTANK: return "Water";
                case FuelValue_FiltrationType.FV_MOTORTANK: return "Engine fuel";
                case FuelValue_FiltrationType.FV_FUELTANK: return "Fuel";
                case FuelValue_FiltrationType.FV_COMPOSTHONEYTANK: return "Honey";
                case FuelValue_FiltrationType.FV_COMPOSTCOMPOSTTANK: return "Compost";
                case FuelValue_FiltrationType.FV_RECYCLER: return "Recycler";
                default: return "Tank";
            }
        }

        static void Gui()
        {
            if (Event.current.type != EventType.Repaint || title == null || lines == null) return;
            KitDraw.InfoPanel(Screen.width / 2f + 40f, Screen.height / 2f - 20f, title, lines, 14);
        }
    }
}
