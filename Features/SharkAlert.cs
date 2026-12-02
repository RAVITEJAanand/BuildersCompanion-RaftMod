using System.Collections.Generic;
using HarmonyLib;
using RaftModKit;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  SHARK ALERT  -  warns when a shark bites a hull block.
    //  Detection is a prefix on Block.SetHealth: a hull block's health going down. That
    //  covers the host (the shark's DealDamageToBlock -> Block.Damage) and clients (the
    //  host's UpdateHealth message -> SetHealth), so it works in multiplayer either way.
    //  The bitten block gets a red marker for a few seconds, with the direction on screen.
    //  Note: Sailor's Companion's Anti-Shark Raft Damage stops bites completely, so there
    //  is nothing to alert while that option is on.
    // ============================================================================
    public static class SharkAlert
    {
        struct Mark { public Vector3 Pos; public float Until; public bool Destroyed; }

        static readonly Dictionary<Block, float> lastAlertPerBlock = new Dictionary<Block, float>();
        static readonly List<Mark> marks = new List<Mark>();
        static float inWorldSince = -1f, lastSound = -100f;
        public static int AlertsThisSession;

        public static void Register()
        {
            KitRunner.Add("SharkAlert", Tick, Gui, () => { inWorldSince = -1f; marks.Clear(); lastAlertPerBlock.Clear(); });
        }

        static void Tick()
        {
            if (inWorldSince < 0f) inWorldSince = Time.unscaledTime;
            marks.RemoveAll(m => Time.unscaledTime > m.Until);
            if (lastAlertPerBlock.Count > 200)
            {
                var stale = new List<Block>();
                foreach (var kv in lastAlertPerBlock) if (kv.Key == null || Time.unscaledTime - kv.Value > 60f) stale.Add(kv.Key);
                foreach (var b in stale) lastAlertPerBlock.Remove(b);
            }
        }

        /// <summary>Called before a block's health changes (Harmony prefix on Block.SetHealth).</summary>
        public static void OnHealthChanging(Block block, int newHealth)
        {
            if (!ModConfig.SharkAlertEnabled.Value || block == null || !KitRunner.InWorldThisFrame) return;
            // Saves restore block health while a world loads; ignore the first seconds in a world.
            if (inWorldSince < 0f || Time.unscaledTime - inWorldSince < 5f) return;
            if (!block.hasBeenPlaced || !KitGame.IsHull(block) || newHealth >= block.Health) return;

            bool destroyed = newHealth <= 0;
            Vector3 pos = block.transform.position;
            marks.Add(new Mark { Pos = pos, Until = Time.unscaledTime + 8f, Destroyed = destroyed });

            float last;
            if (!destroyed && lastAlertPerBlock.TryGetValue(block, out last) && Time.unscaledTime - last < 6f) return;   // same bite, already announced
            lastAlertPerBlock[block] = Time.unscaledTime;
            AlertsThisSession++;

            var p = KitGame.LocalPlayer();
            string where = p != null ? Mathf.RoundToInt(Vector3.Distance(p.transform.position, pos)) + " m, " + KitDraw.BearingText(pos) : "";
            int pct = Mathf.Clamp(Mathf.FloorToInt(newHealth * 100f / Mathf.Max(1, block.MaxHealth)), 0, 100);
            string text = destroyed ? "A shark destroyed a foundation! (" + where + ")"
                                    : "Shark is biting your raft! (" + where + ", " + pct + "% health)";
            KitToast.Show(text, 4f, new Color(1f, 0.45f, 0.4f));
            Plugin.Log.LogInfo("Shark alert: " + (destroyed ? "destroyed" : "bite") + " " + block.buildableItem.UniqueName
                               + " at " + pos.ToString("F1") + ", health " + newHealth + "/" + block.MaxHealth);

            if (ModConfig.SharkAlertSound.Value && Time.unscaledTime - lastSound > 2.5f)
            {
                lastSound = Time.unscaledTime;
                KitSound.Play(Sounds.UiFail, ModConfig.SharkAlertVolume.Value);
            }
        }

        static void Gui()
        {
            if (Event.current.type != EventType.Repaint || marks.Count == 0) return;
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 8f);
            float maxY = Screen.height * 0.86f;   // keep clear of the hotbar
            foreach (var m in marks)
            {
                Vector2 g;
                if (!KitDraw.WorldToGUI(m.Pos + Vector3.up * 0.3f, out g) || g.y > maxY) continue;
                var c = new Color(1f, 0.25f, 0.2f, pulse);
                KitDraw.Corners(g, 34f, c, 3f);
                KitDraw.TextCentered(g + new Vector2(0f, 26f), m.Destroyed ? "DESTROYED" : "SHARK", c, 14);
            }
        }
    }

    [HarmonyPatch(typeof(Block), nameof(Block.SetHealth))]
    static class Block_SetHealth_SharkAlertPatch
    {
        static void Prefix(Block __instance, int newHealth)
        {
            try { SharkAlert.OnHealthChanging(__instance, newHealth); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Shark alert check failed: " + e.Message); }
        }
    }
}
