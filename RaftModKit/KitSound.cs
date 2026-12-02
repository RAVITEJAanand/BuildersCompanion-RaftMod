using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace RaftModKit
{
    // ============================================================================
    //  KIT SOUND  -  plays Raft's own FMOD events, level-matched.
    //  Raft disables Unity's built-in audio (AudioManager m_DisableAudio = 1), so
    //  AudioSource/AudioClip never make a sound there. Every alert goes through
    //  FMOD instead, placed on the camera (the listener) so 3D events play centred.
    //
    //  Each event is lifted to a full-scale peak using its measured peak level
    //  (_Toolkit/fmod/fmod_render.py measures any event offline). Volume 1.0 is
    //  then a full-scale peak; 0.35 lands at about the game's own UI sounds.
    //  The Sounds class below lists events already measured, all one-shots.
    // ============================================================================
    public static class Sounds
    {
        public const string UiClick    = "event:/ui/click";               // -12.7 dBFS
        public const string UiPickup   = "event:/ui/pickup";              // -23.4
        public const string UiMenu     = "event:/ui/menu";                // -12.0
        public const string UiFail     = "event:/ui/fail";                // -7.2
        public const string RadarOn    = "event:/raft/radar/radar_on";    // -23.9
        public const string RadarBip   = "event:/raft/radar/radar_bip";   // -26.4
        public const string NewTier    = "event:/exploring/shop/new_tier";// -12.1
        public const string Learn      = "event:/crafting/learn";         // -14.7
        public const string ShopOpen   = "event:/exploring/shop/open";    // -11.8
        public const string NetGround  = "event:/coll/netground";         // -11.7

        internal static readonly Dictionary<string, float> PeakDb = new Dictionary<string, float>
        {
            { UiClick, -12.7f }, { UiPickup, -23.4f }, { UiMenu, -12.0f }, { UiFail, -7.2f },
            { RadarOn, -23.9f }, { RadarBip, -26.4f }, { NewTier, -12.1f }, { Learn, -14.7f },
            { ShopOpen, -11.8f }, { NetGround, -11.7f },
        };
    }

    public static class KitSound
    {
        static readonly Dictionary<string, EventDescription> cache = new Dictionary<string, EventDescription>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>Plays an FMOD event path at volume (0..1, level-matched). Same event is throttled to 4/sec.</summary>
        public static void Play(string path, float volume = 0.35f, float peakDb = float.NaN)
        {
            float last;
            if (lastPlayed.TryGetValue(path, out last) && Time.unscaledTime - last < 0.25f) return;
            lastPlayed[path] = Time.unscaledTime;

            EventDescription desc;
            if (!TryGet(path, out desc)) return;
            EventInstance inst;
            if (desc.createInstance(out inst) != FMOD.RESULT.OK) return;

            if (float.IsNaN(peakDb)) { float p; peakDb = Sounds.PeakDb.TryGetValue(path, out p) ? p : -12f; }
            float gain = Mathf.Pow(10f, -peakDb / 20f);

            Camera cam = KitGame.Camera();
            inst.set3DAttributes(RuntimeUtils.To3DAttributes(cam != null ? cam.transform.position : Vector3.zero));
            inst.setVolume(Mathf.Max(0f, volume) * gain);
            inst.start();
            inst.release();   // FMOD frees it once it finishes
        }

        static bool TryGet(string path, out EventDescription desc)
        {
            if (cache.TryGetValue(path, out desc) && desc.isValid()) return true;
            if (!RuntimeManager.IsInitialized) return false;   // reading StudioSystem would start FMOD ourselves
            if (RuntimeManager.StudioSystem.getEvent(path, out desc) != FMOD.RESULT.OK)
            {
                if (warned.Add(path)) Debug.LogWarning("[RaftModKit] FMOD event not found: " + path);
                return false;
            }
            cache[path] = desc;
            return true;
        }
    }

    // ============================================================================
    //  KIT TOAST  -  short centred message on screen. Call Draw() from OnGUI.
    // ============================================================================
    public static class KitToast
    {
        static string text;
        static float until;
        static Color color = new Color(1f, 1f, 0.8f);

        public static void Show(string message, float seconds = 2.5f) { Show(message, seconds, new Color(1f, 1f, 0.8f)); }

        public static void Show(string message, float seconds, Color c)
        {
            text = message;
            until = Time.unscaledTime + seconds;
            color = c;
        }

        public static void Draw()
        {
            if (string.IsNullOrEmpty(text) || Time.unscaledTime > until) return;
            float a = Mathf.Clamp01(until - Time.unscaledTime);
            KitDraw.TextCentered(new Vector2(Screen.width / 2f, Screen.height * 0.22f), text, new Color(color.r, color.g, color.b, a), 18);
        }
    }
}
