using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace RaftModKit
{
    // ============================================================================
    //  KIT RUNNER  -  per-frame host for a mod's features.
    //  Raft 1.1.01 destroys BepInEx's manager GameObject right after the main menu
    //  loads, so Update/OnGUI on a BaseUnityPlugin never run. KitRunner.Start()
    //  puts a runner on its own HideAndDontSave object instead.
    //  Each feature runs isolated: if one throws, only that feature is switched off
    //  for the session (and logged); the rest keep working.
    // ============================================================================
    public sealed class KitFeature
    {
        public string Name;
        public Action Tick;            // every frame while in a world
        public Action Gui;             // OnGUI while in a world and no menu is open
        public Action OnWorldExit;     // when the player leaves the world
        internal bool Broken;
    }

    public class KitRunner : MonoBehaviour
    {
        public static KitRunner Instance { get; private set; }
        public static ManualLogSource Log;
        public static readonly List<KitFeature> Features = new List<KitFeature>();
        public static Action AlwaysTick;   // runs every frame even outside a world (hotkeys, menus)
        public static bool InWorldThisFrame { get; private set; }

        bool wasInWorld;

        public static KitRunner Start(string objectName, ManualLogSource log)
        {
            Log = log;
            var go = new GameObject(objectName);
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<KitRunner>();
            return Instance;
        }

        public static void Add(string name, Action tick, Action gui = null, Action onWorldExit = null)
        {
            Features.Add(new KitFeature { Name = name, Tick = tick, Gui = gui, OnWorldExit = onWorldExit });
        }

        void Update()
        {
            if (AlwaysTick != null) { try { AlwaysTick(); } catch (Exception e) { if (Log != null) Log.LogError("AlwaysTick: " + e); } }

            bool inWorld = KitGame.InWorld();
            InWorldThisFrame = inWorld;
            if (!inWorld)
            {
                if (wasInWorld)
                {
                    foreach (var f in Features)
                        if (f.OnWorldExit != null) { try { f.OnWorldExit(); } catch (Exception e) { if (Log != null) Log.LogError(f.Name + " OnWorldExit: " + e); } }
                    wasInWorld = false;
                }
                return;
            }
            wasInWorld = true;

            for (int i = 0; i < Features.Count; i++)
            {
                var f = Features[i];
                if (f.Broken || f.Tick == null) continue;
                try { f.Tick(); }
                catch (Exception e) { Break(f, "Update", e); }
            }
        }

        void OnGUI()
        {
            if (!InWorldThisFrame || KitGame.AnyMenuOpen()) return;
            KitToast.Draw();
            for (int i = 0; i < Features.Count; i++)
            {
                var f = Features[i];
                if (f.Broken || f.Gui == null) continue;
                try { f.Gui(); }
                catch (Exception e) { Break(f, "OnGUI", e); }
            }
        }

        static void Break(KitFeature f, string where, Exception e)
        {
            f.Broken = true;
            if (Log != null) Log.LogError("Feature '" + f.Name + "' disabled after error in " + where + ": " + e);
        }
    }
}
