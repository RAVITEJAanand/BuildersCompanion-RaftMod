using HarmonyLib;
using UnityEngine;

namespace RaftModKit
{
    // ============================================================================
    //  KIT CURSOR PATCH  -  keeps the mouse free and the camera still while any
    //  mod menu (kit or legacy sibling) is open. Raft re-locks the cursor and turns
    //  the camera every frame otherwise, which makes a menu unusable with the mouse.
    //  Each kit-based mod applies its own copy via Harmony PatchAll; duplicates are
    //  harmless because every copy asks the same shared question.
    // ============================================================================
    public static class KitCursor
    {
        public static bool ShouldForceCursorFree()
        {
            return KitMenu.OpenKitMenus > 0 || KitMenu.AnyLegacyMenuOpen() || KitControllerHub.PickerOpen;
        }
    }

    [HarmonyPatch(typeof(MouseLook), "Update")]
    public static class KitMouseLookUpdatePatch
    {
        public static bool Prefix() { return !KitCursor.ShouldForceCursorFree(); }
    }

    [HarmonyPatch(typeof(Helper), "SetCursorVisibleAndLockState")]
    public static class KitSetCursorVisibleAndLockStatePatch
    {
        public static void Prefix(ref bool state, ref CursorLockMode mode)
        {
            if (KitCursor.ShouldForceCursorFree()) { state = true; mode = CursorLockMode.None; }
        }
    }

    [HarmonyPatch(typeof(Helper), "SetCursorLockState")]
    public static class KitSetCursorLockStatePatch
    {
        public static void Prefix(ref CursorLockMode mode)
        {
            if (KitCursor.ShouldForceCursorFree()) mode = CursorLockMode.None;
        }
    }

    [HarmonyPatch(typeof(Helper), "SetCursorVisible")]
    public static class KitSetCursorVisiblePatch
    {
        public static void Prefix(ref bool state)
        {
            if (KitCursor.ShouldForceCursorFree()) state = true;
        }
    }
}
