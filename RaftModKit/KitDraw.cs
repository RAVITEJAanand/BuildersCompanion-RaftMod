using UnityEngine;

namespace RaftModKit
{
    // ============================================================================
    //  KIT DRAW  -  IMGUI overlay helpers (call only from OnGUI).
    //  Text with a drop shadow, panels, screen projection and simple shapes.
    // ============================================================================
    public static class KitDraw
    {
        static Texture2D white;
        static GUIStyle label;

        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1);
                    white.hideFlags = HideFlags.HideAndDontSave;
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                }
                return white;
            }
        }

        static GUIStyle Style(int size)
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label);
                label.richText = true;
                label.wordWrap = false;
            }
            label.fontSize = size;
            return label;
        }

        public static Vector2 Measure(string text, int size) { return Style(size).CalcSize(new GUIContent(text)); }

        public static void Rect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        public static void Text(float x, float y, string text, Color c, int size)
        {
            GUIStyle st = Style(size);
            Vector2 sz = st.CalcSize(new GUIContent(text));
            Color old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.8f * c.a);
            GUI.Label(new Rect(x + 1, y + 1, sz.x, sz.y), text, st);
            GUI.color = c;
            GUI.Label(new Rect(x, y, sz.x, sz.y), text, st);
            GUI.color = old;
        }

        public static void TextCentered(Vector2 center, string text, Color c, int size)
        {
            Vector2 sz = Measure(text, size);
            Text(center.x - sz.x / 2f, center.y - sz.y / 2f, text, c, size);
        }

        public static void Panel(Rect r, float alpha = 0.55f) { Rect(r, new Color(0.06f, 0.08f, 0.09f, alpha)); }

        /// <summary>Panel with a title and lines, anchored at (x, y) top-left. Returns its rect.</summary>
        public static Rect InfoPanel(float x, float y, string title, string[] lines, int size = 15)
        {
            float w = Measure(title, size + 1).x, h = 0f;
            foreach (var l in lines) { var m = Measure(l, size); w = Mathf.Max(w, m.x); h += m.y; }
            var r = new Rect(x, y, w + 20f, h + Measure(title, size + 1).y + 16f);
            Panel(r);
            Rect(new Rect(r.x, r.y, 3f, r.height), new Color(0.18f, 0.78f, 0.69f, 0.9f));
            float cy = r.y + 6f;
            Text(r.x + 10f, cy, "<b>" + title + "</b>", Color.white, size + 1);
            cy += Measure(title, size + 1).y + 2f;
            foreach (var l in lines) { Text(r.x + 10f, cy, l, new Color(0.85f, 0.92f, 0.9f), size); cy += Measure(l, size).y; }
            return r;
        }

        public static bool WorldToGUI(Vector3 world, out Vector2 gui)
        {
            gui = Vector2.zero;
            Camera cam = KitGame.Camera();
            if (cam == null) return false;
            Vector3 s = cam.WorldToScreenPoint(world);
            gui = new Vector2(s.x, Screen.height - s.y);
            return s.z > 0f;
        }

        public static void Line(Vector2 a, Vector2 b, Color c, float width)
        {
            Matrix4x4 m = GUI.matrix;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            Rect(new Rect(a.x, a.y - width / 2f, Vector2.Distance(a, b), width), c);
            GUI.matrix = m;
        }

        public static void Corners(Vector2 c, float size, Color col, float t)
        {
            float h = size / 2f, l = size / 3f;
            Rect(new Rect(c.x - h, c.y - h, l, t), col); Rect(new Rect(c.x - h, c.y - h, t, l), col);
            Rect(new Rect(c.x + h - l, c.y - h, l, t), col); Rect(new Rect(c.x + h - t, c.y - h, t, l), col);
            Rect(new Rect(c.x - h, c.y + h - t, l, t), col); Rect(new Rect(c.x - h, c.y + h - l, t, l), col);
            Rect(new Rect(c.x + h - l, c.y + h - t, l, t), col); Rect(new Rect(c.x + h - t, c.y + h - l, t, l), col);
        }

        /// <summary>Degrees left (-) / right (+) of the camera's forward, flattened.</summary>
        public static float Bearing(Vector3 world)
        {
            Camera cam = KitGame.Camera();
            if (cam == null) return 0f;
            Vector3 f = cam.transform.forward; f.y = 0f;
            Vector3 d = world - cam.transform.position; d.y = 0f;
            return Vector3.SignedAngle(f, d, Vector3.up);
        }

        public static string BearingText(Vector3 world)
        {
            float b = Bearing(world);
            if (Mathf.Abs(b) < 12f) return "ahead";
            if (Mathf.Abs(b) > 150f) return "behind";
            return (b < 0 ? "left " : "right ") + Mathf.RoundToInt(Mathf.Abs(b)) + " deg";
        }

        /// <summary>Green (full) to red (empty) for a 0..1 health value.</summary>
        public static Color HealthColor(float t)
        {
            t = Mathf.Clamp01(t);
            return t > 0.5f ? Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.35f, 0.9f, 0.45f), (t - 0.5f) * 2f)
                            : Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(1f, 0.85f, 0.2f), t * 2f);
        }
    }
}
