using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using RaftModKit;

namespace BuildersCompanion
{
    // ============================================================================
    //  CHAT COMMANDS  -  "/bc <command>" typed in Raft's chat box (Enter).
    //  A prefix on ChatTextFieldController.PreHandleChatMessage catches our commands before the
    //  game sends the line to the network, so other players never see them. Replies are local
    //  chat lines only you can see. Everything else typed in chat is left to the game.
    // ============================================================================
    public static class ChatCommands
    {
        public const string Prefix = "/bc";

        public static bool IsOurs(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();
            return t.Equals(Prefix, StringComparison.OrdinalIgnoreCase)
                || t.StartsWith(Prefix + " ", StringComparison.OrdinalIgnoreCase);
        }

        // Raft's chat panels are two lines tall: a longer message spills over the next one.
        // So a reply goes out as several short local messages, split at sentence ends.
        const int MaxChunk = 64;
        const string Tag = "[BC] ";

        public static void Reply(string message)
        {
            try
            {
                var chat = UnityEngine.Object.FindObjectOfType<ChatTextFieldController>();
                if (chat == null) return;
                foreach (var piece in Chunks(message)) chat.CreateLocalChatMessage(Tag + piece);
            }
            catch { }
        }

        public static List<string> Chunks(string message)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(message)) return result;
            var current = new StringBuilder();
            foreach (var sentence in Regex.Split(message.Replace('\n', ' ').Trim(), @"(?<=[.!?])\s+"))
            {
                if (sentence.Length == 0) continue;
                if (current.Length > 0 && current.Length + 1 + sentence.Length <= MaxChunk) { current.Append(' ').Append(sentence); continue; }
                if (current.Length > 0) { result.Add(current.ToString()); current.Length = 0; }
                if (sentence.Length <= MaxChunk) { current.Append(sentence); continue; }
                // A single long sentence: wrap it at word boundaries.
                foreach (var word in sentence.Split(' '))
                {
                    if (current.Length > 0 && current.Length + 1 + word.Length > MaxChunk) { result.Add(current.ToString()); current.Length = 0; }
                    if (current.Length > 0) current.Append(' ');
                    current.Append(word);
                }
            }
            if (current.Length > 0) result.Add(current.ToString());
            return result;
        }

        public static void Handle(string text)
        {
            string[] parts = text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts.Length > 1 ? parts[1].ToLowerInvariant() : "help";
            string arg = parts.Length > 2 ? parts[2].ToLowerInvariant() : null;
            Plugin.Log.LogInfo("Chat command: " + text.Trim());

            switch (cmd)
            {
                case "help":
                case "?":
                    Reply("Commands: /bc status, /bc repair, /bc reinforce");
                    Reply("/bc scan, /bc info, /bc alert (on or off)");
                    Reply("/bc return (on, off or 50-100). Menu key: " + ModConfig.MenuKey.Value);
                    break;
                case "status":
                    Reply(RaftHealth.StatusText());
                    break;
                case "repair":
                    RaftHealth.RepairAllFromChat();
                    break;
                case "reinforce":
                    RaftHealth.ReinforceAllFromChat();
                    break;
                case "scan":
                case "scanner":
                    SetBool(ModConfig.ScannerVisible, arg, "Health Scanner overlay");
                    if (ModConfig.ScannerVisible.Value && !ModConfig.ScannerEnabled.Value) { ModConfig.ScannerEnabled.Value = true; }
                    break;
                case "info":
                    SetBool(ModConfig.LookInfoEnabled, arg, "Look-at Info");
                    break;
                case "alert":
                case "shark":
                    SetBool(ModConfig.SharkAlertEnabled, arg, "Shark Alert");
                    break;
                case "return":
                {
                    int pct;
                    if (arg != null && int.TryParse(arg.TrimEnd('%'), out pct))
                    {
                        if (pct < 50 || pct > 100) { Reply("Full Return takes 50 to 100 (percent). It is " + ModConfig.ReturnPercent.Value + "%."); break; }
                        ModConfig.ReturnPercent.Value = pct;
                        ModConfig.FullReturnEnabled.Value = true;
                        Reply("Full Return is on at " + pct + "%.");
                    }
                    else if (arg == null)
                    {
                        Reply("Full Return is " + (ModConfig.FullReturnEnabled.Value ? "on at " + ModConfig.ReturnPercent.Value + "%" : "off (the game gives back 50%)")
                            + ". Use /bc return on|off|50-100.");
                    }
                    else
                    {
                        SetBool(ModConfig.FullReturnEnabled, arg, "Full Return");
                    }
                    break;
                }
                default:
                    Reply("Unknown command '" + cmd + "'. Type /bc help.");
                    break;
            }
        }

        static void SetBool(BepInEx.Configuration.ConfigEntry<bool> entry, string arg, string name)
        {
            if (arg == "on" || arg == "1" || arg == "true") entry.Value = true;
            else if (arg == "off" || arg == "0" || arg == "false") entry.Value = false;
            else if (arg == null) entry.Value = !entry.Value;
            else { Reply("Use on or off, e.g. /bc " + name.Split(' ')[0].ToLowerInvariant() + " on."); return; }
            Reply(name + " is " + (entry.Value ? "on" : "off") + ".");
        }
    }

    [HarmonyPatch(typeof(ChatTextFieldController), nameof(ChatTextFieldController.PreHandleChatMessage))]
    static class ChatTextFieldController_PreHandle_CommandsPatch
    {
        static bool Prefix(ChatTextFieldController __instance, string p_message)
        {
            if (!ChatCommands.IsOurs(p_message)) return true;
            try { ChatCommands.Handle(p_message); }
            catch (Exception e) { Plugin.Log.LogError("Chat command failed: " + e); ChatCommands.Reply("That command failed; see the BepInEx log."); }

            // The rest of what the original does for a sent line, minus sending it to the network:
            // keep it in the Up-arrow history, then clear and close the input field.
            try
            {
                var t = Traverse.Create(__instance);
                t.Field("currentPrevMessageIndex").SetValue(0);
                t.Method("StoreMessageToPreviousMessages", new object[] { p_message }).GetValue();
                t.Method("ClearPreviousMessagesStorage").GetValue();
                t.Method("HandleOnSendMessageInputField").GetValue();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Chat input cleanup failed: " + e.Message); }
            return false;
        }
    }
}
