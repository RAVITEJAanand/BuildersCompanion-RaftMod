using RaftModKit;
using UnityEngine;

namespace BuildersCompanion
{
    // ============================================================================
    //  NOTIFY  -  one place for user-facing results: an on-screen toast, a Player.log
    //  line (the test tools read these), and a chat reply when the action came from a
    //  /bc chat command.
    // ============================================================================
    public static class Notify
    {
        public static void Say(string message, bool chat) { Say(message, chat, new Color(1f, 1f, 0.8f)); }

        public static void Say(string message, bool chat, Color color)
        {
            KitToast.Show(message, 5f, color);
            Plugin.Log.LogInfo(message);
            if (chat) ChatCommands.Reply(message);
        }
    }
}
