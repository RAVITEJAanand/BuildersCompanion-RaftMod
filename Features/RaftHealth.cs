using System;
using System.Collections.Generic;
using FMODUnity;
using RaftModKit;
using Steamworks;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  RAFT HEALTH  -  Health Scanner, Repair All and Reinforce All.
    //  Works on the hull blocks the Building Hammer itself repairs (KitGame.HullBlockIndices).
    //  Costs and amounts are read from the player's own Hammer (repairItem, reinforceItem,
    //  blockRepairAmount), so they always match vanilla. Every change goes through the game's
    //  own calls and network messages:
    //    repair     -> Block.Repair(), which sends Message_BlockCreator_UpdateHealth
    //    reinforce  -> the same steps as Hammer.ReinforceBlock + Message_BlockCreator_SetReinforced
    //                  (host applies and broadcasts; a client asks the host, like the hammer does)
    //  Work runs as a queue, a few blocks per step, so a big raft never hitches or floods the network.
    // ============================================================================
    public static class RaftHealth
    {
        public struct Summary
        {
            public bool Valid;
            public int Hull, Damaged, Foundations, Unreinforced, LowestPct, RepairHits, MissingHealth;
        }

        public static Summary Last;
        public static bool Busy { get { return job != Job.None; } }

        static readonly List<Block> damaged = new List<Block>();
        static readonly List<Block> unreinforced = new List<Block>();
        static float nextScan;

        // Marker drawing: the nearest few get corners and a % label, the rest a coloured dot.
        const int DetailedMarkers = 15;
        static readonly string[] PctText = BuildPctText();
        static string[] BuildPctText() { var a = new string[101]; for (int i = 0; i <= 100; i++) a[i] = i + "%"; return a; }

        enum Job { None, Repair, Reinforce }
        static Job job;
        static readonly List<Block> queue = new List<Block>();
        static int queuePos, done, hpRestored, payments, clientBudget;
        static bool outOfMaterials, fromChat;
        static float nextStep;
        const float StepInterval = 0.06f;

        public static void Register()
        {
            KitRunner.Add("RaftHealth", Tick, Gui, () => { job = Job.None; queue.Clear(); damaged.Clear(); unreinforced.Clear(); Last = default(Summary); panelLines = null; });
        }

        // ---------------------------------------------------------------- hammer data
        static Hammer PlayerHammer()
        {
            var p = KitGame.LocalPlayer();
            return p != null ? p.HammerScript : null;
        }

        public static CostMultiple[] RepairCost()
        {
            var h = PlayerHammer();
            var item = h != null ? KitGame.Field<Item_Base>(h, "repairItem") : null;
            return item != null && item.settings_recipe != null ? item.settings_recipe.NewCost : null;
        }

        public static CostMultiple[] ReinforceCost()
        {
            var h = PlayerHammer();
            var item = h != null ? KitGame.Field<Item_Base>(h, "reinforceItem") : null;
            return item != null && item.settings_recipe != null ? item.settings_recipe.NewCost : null;
        }

        public static int RepairAmountPerHit()
        {
            var h = PlayerHammer();
            int amount = h != null ? KitGame.Field<int>(h, "blockRepairAmount") : 0;
            return amount > 0 ? amount : 1;
        }

        static bool CanReinforce(Block b)
        {
            return KitGame.IsHull(b) && b is Block_Foundation && b.CanBeReinforced();
        }

        // ---------------------------------------------------------------- scanning
        static void Scan()
        {
            damaged.Clear();
            unreinforced.Clear();
            var s = new Summary { Valid = true, LowestPct = 100 };
            int perHit = RepairAmountPerHit();
            var blocks = KitGame.PlacedBlocks();
            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                if (b == null || !b.hasBeenPlaced || !KitGame.IsHull(b)) continue;
                s.Hull++;
                if (b is Block_Foundation) s.Foundations++;
                if (b.CanBeRepaired() && b.Health > 0)
                {
                    damaged.Add(b);
                    int missing = b.MaxHealth - b.Health;
                    s.MissingHealth += missing;
                    s.RepairHits += Mathf.CeilToInt(missing / (float)perHit);
                    s.LowestPct = Mathf.Min(s.LowestPct, Mathf.FloorToInt(b.NormalizedHealth * 100f));
                }
                if (CanReinforce(b)) unreinforced.Add(b);
            }
            s.Damaged = damaged.Count;
            s.Unreinforced = unreinforced.Count;
            Last = s;
            BuildPanelLines();

            // Nearest first, so the marker cap in Gui() always covers the blocks around the player.
            var p = KitGame.LocalPlayer();
            if (p != null)
            {
                Vector3 pos = p.transform.position;
                damaged.Sort((a, b) => (a.transform.position - pos).sqrMagnitude.CompareTo((b.transform.position - pos).sqrMagnitude));
                unreinforced.Sort((a, b) => (a.transform.position - pos).sqrMagnitude.CompareTo((b.transform.position - pos).sqrMagnitude));
            }
        }

        public static string StatusText()
        {
            Scan();
            var s = Last;
            // Short sentences: the chat reply is split at sentence ends (see ChatCommands.Reply).
            string text = "Hull: " + s.Hull + " blocks, " + s.Damaged + " damaged"
                        + (s.Damaged > 0 ? " (lowest " + s.LowestPct + "%)" : "") + "."
                        + " Reinforced: " + (s.Foundations - s.Unreinforced) + "/" + s.Foundations + " foundations.";
            if (s.Damaged > 0) text += " Repair All: " + KitGame.CostText(RepairCost(), s.RepairHits) + ".";
            if (s.Unreinforced > 0) text += " Reinforce All: " + KitGame.CostText(ReinforceCost(), s.Unreinforced) + ".";
            return text;
        }

        // ---------------------------------------------------------------- actions
        public static void RepairAll() { Start(Job.Repair, false); }
        public static void ReinforceAll() { Start(Job.Reinforce, false); }
        public static void RepairAllFromChat() { Start(Job.Repair, true); }
        public static void ReinforceAllFromChat() { Start(Job.Reinforce, true); }

        public static void ToggleScanner()
        {
            ModConfig.ScannerVisible.Value = !ModConfig.ScannerVisible.Value;
            KitToast.Show("Health Scanner " + (ModConfig.ScannerVisible.Value ? "on" : "off"));
        }

        static void Start(Job what, bool chat)
        {
            if (!KitGame.InWorld()) { Notify.Say("Load a world first.", chat); return; }
            if (job != Job.None) { Notify.Say((job == Job.Repair ? "Repair All" : "Reinforce All") + " is already running.", chat); return; }

            Scan();
            var cost = what == Job.Repair ? RepairCost() : ReinforceCost();
            if (cost == null) { Notify.Say("Couldn't read the hammer's costs, nothing was changed.", chat); return; }

            queue.Clear();
            if (what == Job.Repair)
            {
                queue.AddRange(damaged);
                queue.Sort((a, b) => a.NormalizedHealth.CompareTo(b.NormalizedHealth));   // worst first
            }
            else
            {
                // Nearest first, so a short supply of materials protects the area around the player.
                var p = KitGame.LocalPlayer();
                Vector3 pos = p != null ? p.transform.position : Vector3.zero;
                queue.AddRange(unreinforced);
                queue.Sort((a, b) => (a.transform.position - pos).sqrMagnitude.CompareTo((b.transform.position - pos).sqrMagnitude));
            }

            if (queue.Count == 0)
            {
                Notify.Say(what == Job.Repair ? "Nothing to repair: every hull block is at full health." : "Nothing to reinforce: every foundation is already reinforced.", chat);
                return;
            }

            job = what;
            fromChat = chat;
            queuePos = done = hpRestored = payments = 0;
            outOfMaterials = false;
            clientBudget = KitGame.IsHost ? int.MaxValue : KitGame.Affordable(cost, KitGame.LocalPlayer().Inventory);
            nextStep = 0f;
            Plugin.Log.LogInfo((what == Job.Repair ? "Repair All" : "Reinforce All") + " started: " + queue.Count + " block(s) queued.");
        }

        static void Finish()
        {
            string msg;
            if (job == Job.Repair)
            {
                msg = done == 0 ? "Repair All: not enough materials. Each hit costs " + KitGame.CostText(RepairCost()) + "."
                                : "Repair All: repaired " + done + " block(s), +" + hpRestored + " health. Used " + KitGame.CostText(RepairCost(), payments) + "."
                                  + (outOfMaterials ? " Ran out of materials." : "");
            }
            else
            {
                msg = done == 0 ? "Reinforce All: not enough materials. Each foundation costs " + KitGame.CostText(ReinforceCost()) + "."
                                : "Reinforce All: reinforced " + done + " foundation(s). Used " + KitGame.CostText(ReinforceCost(), done) + "."
                                  + (outOfMaterials ? " Ran out of materials." : "");
            }
            job = Job.None;
            queue.Clear();
            Scan();
            Notify.Say(msg, fromChat, done == 0 ? new Color(1f, 0.6f, 0.4f) : new Color(0.6f, 1f, 0.7f));
        }

        static void StepRepair(Network_Player player)
        {
            var b = queue[queuePos++];
            if (b == null || !b.CanBeRepaired() || b.Health <= 0) return;
            var cost = RepairCost();
            int perHit = RepairAmountPerHit();
            int hits = Mathf.CeilToInt((b.MaxHealth - b.Health) / (float)perHit);
            int paid = 0;
            // Same check and payment as the hammer, one hit at a time, so Sailor's Companion's
            // craft-from-storage / free-crafting options apply exactly as they do to the hammer.
            while (paid < hits && player.BlockCreator.HasEnoughResourcesToBuild(cost))
            {
                player.Inventory.RemoveCostMultiple(cost);
                paid++;
            }
            if (paid == 0) { outOfMaterials = true; return; }
            int before = b.Health;
            b.Repair(paid * perHit);   // clamps to MaxHealth and sends the health update
            hpRestored += b.Health - before;
            payments += paid;
            done++;
            if (paid < hits) outOfMaterials = true;
        }

        static void StepReinforce(Network_Player player)
        {
            var b = queue[queuePos++];
            if (!CanReinforce(b)) return;
            var cost = ReinforceCost();
            var msg = new Message_BlockCreator_SetReinforced(Messages.BlockCreator_SetReinforced, player.BlockCreator, player.steamID, b.ObjectIndex, true);
            if (KitGame.IsHost)
            {
                if (!player.BlockCreator.HasEnoughResourcesToBuild(cost)) { outOfMaterials = true; return; }
                // Hammer.ReinforceBlock without its swing animation (it would replay once per block).
                b.Reinforced = true;
                b.SetHealth(b.MaxHealth);
                if (!Cheat.UseGodMode) player.Inventory.RemoveCostMultiple(cost);
                if (done % 3 == 0) PlayReinforceSound(player, b);
                player.Network.RPC(msg, Target.Other, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
            }
            else
            {
                // A client asks the host, exactly like the hammer. The host applies it and relays it
                // back, and the game's own handler then charges this player and plays the sound.
                if (clientBudget <= 0) { outOfMaterials = true; return; }
                clientBudget--;
                player.SendP2P(msg, EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
            }
            done++;
        }

        static void PlayReinforceSound(Network_Player player, Block b)
        {
            try
            {
                var h = player.HammerScript;
                if (h != null) RuntimeManager.PlayOneShot(h.er_reinforce, b.transform.position);
            }
            catch { }
        }

        // ---------------------------------------------------------------- per frame
        static void Tick()
        {
            if (!KitGame.AnyMenuOpen() && !ChatTextFieldController.IsChatWindowSelected)
            {
                if (ModConfig.ScannerEnabled.Value && Pressed(ModConfig.ScannerKey.Value)) ToggleScanner();
                if (Pressed(ModConfig.RepairAllKey.Value)) RepairAll();
                if (Pressed(ModConfig.ReinforceAllKey.Value)) ReinforceAll();
            }

            if (job != Job.None)
            {
                if (Time.unscaledTime < nextStep) return;
                nextStep = Time.unscaledTime + StepInterval;
                var player = KitGame.LocalPlayer();
                if (player == null) { job = Job.None; queue.Clear(); return; }
                for (int i = 0; i < 2 && queuePos < queue.Count && !outOfMaterials; i++)
                {
                    if (job == Job.Repair) StepRepair(player); else StepReinforce(player);
                }
                if (queuePos >= queue.Count || outOfMaterials) Finish();
                return;
            }

            if (Time.unscaledTime >= nextScan && ModConfig.ScannerEnabled.Value)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan();
            }
        }

        static bool Pressed(BepInEx.Configuration.KeyboardShortcut k)
        {
            return k.MainKey != KeyCode.None && k.IsDown();
        }

        static void Gui()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!ModConfig.ScannerEnabled.Value || !ModConfig.ScannerVisible.Value || !Last.Valid) return;

            var p = KitGame.LocalPlayer();
            if (p == null) return;
            Vector3 pos = p.transform.position;
            float range = ModConfig.ScannerRange.Value;

            // Markers stay out of the hotbar strip at the bottom of the screen.
            float maxY = Screen.height * 0.86f;
            int drawn = 0;
            foreach (var b in damaged)
            {
                // 60 nearest is plenty to find the damage (the panel has the totals) and keeps
                // the IMGUI cost small even after mass damage (147 markers cost ~4 FPS in testing).
                if (b == null || drawn >= 60) continue;
                Vector3 w = b.transform.position + Vector3.up * 0.25f;
                if ((w - pos).sqrMagnitude > range * range) continue;
                Vector2 g;
                if (!KitDraw.WorldToGUI(w, out g) || g.y > maxY) continue;
                Color c = KitDraw.HealthColor(b.NormalizedHealth);
                if (drawn < DetailedMarkers)
                {
                    KitDraw.Corners(g, 22f, c, 2f);
                    KitDraw.TextCentered(g + new Vector2(0f, 20f), PctText[Mathf.Clamp(Mathf.FloorToInt(b.NormalizedHealth * 100f), 0, 100)], c, 13);
                }
                else
                {
                    // Farther blocks: a health-coloured dot only (one draw call instead of ~12).
                    KitDraw.Rect(new Rect(g.x - 4f, g.y - 4f, 8f, 8f), c);
                }
                drawn++;
            }
            if (ModConfig.ScannerShowUnreinforced.Value)
            {
                int blue = 0;
                foreach (var b in unreinforced)
                {
                    if (b == null || blue >= 150) continue;
                    Vector3 w = b.transform.position + Vector3.up * 0.1f;
                    if ((w - pos).sqrMagnitude > range * range) continue;
                    Vector2 g;
                    if (!KitDraw.WorldToGUI(w, out g) || g.y > maxY) continue;
                    KitDraw.Rect(new Rect(g.x - 3f, g.y - 3f, 6f, 6f), new Color(0.35f, 0.65f, 1f, 0.85f));
                    blue++;
                }
            }

            string[] lines = panelLines;
            if (lines == null) return;
            if (job != Job.None)
            {
                var withProgress = new string[lines.Length + 1];
                lines.CopyTo(withProgress, 0);
                withProgress[lines.Length] = (job == Job.Repair ? "Repairing " : "Reinforcing ") + queuePos + " / " + queue.Count + "...";
                lines = withProgress;
            }
            KitDraw.InfoPanel(16f, Screen.height * 0.34f, "Raft Health", lines, 14);
        }

        // The panel text, rebuilt by Scan() twice a second rather than every frame.
        static string[] panelLines;

        static void BuildPanelLines()
        {
            var s = Last;
            var lines = new List<string>
            {
                "Hull blocks: " + s.Hull,
                s.Damaged == 0 ? "Damaged: none" : "Damaged: " + s.Damaged + "  (lowest " + s.LowestPct + "%)",
                "Reinforced: " + (s.Foundations - s.Unreinforced) + " / " + s.Foundations,
            };
            if (s.Damaged > 0) lines.Add("Repair All: " + KitGame.CostText(RepairCost(), s.RepairHits));
            if (s.Unreinforced > 0) lines.Add("Reinforce All: " + KitGame.CostText(ReinforceCost(), s.Unreinforced));
            panelLines = lines.ToArray();
        }
    }
}
