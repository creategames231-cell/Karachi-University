// Simple on-screen info: where you are on campus, compass heading, stamina, and the controls (H toggles them).
using UnityEngine;
using UnityEngine.InputSystem;

namespace KU
{
    public class KUHud : MonoBehaviour
    {
        public KUPlayer player;
        public KUInteriorStreamer streamer;
        bool help = true;
        float helpUntil;
        GUIStyle big, small, box;

        void Start() { helpUntil = Time.time + 20f; }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) { help = !help; helpUntil = float.MaxValue; }
            if (Time.time > helpUntil) { help = false; helpUntil = float.MaxValue; }
        }

        void OnGUI()
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
                big.normal.textColor = Color.white;
                small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                small.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
                box = new GUIStyle(GUI.skin.box);
            }
            if (player == null || streamer == null) return;
            // design for 1280x720 and scale up on bigger screens
            float k = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
            float sw = Screen.width / k, sh = Screen.height / k;

            string where, sub;
            if (streamer.Inside != null)
            {
                where = Nice(streamer.Inside.displayName, "Building");
                sub = "Andar";
            }
            else if (streamer.Nearest != null && streamer.NearestDistance < 25f)
            {
                where = streamer.Nearest.displayName;
                sub = $"Saamne, {Mathf.RoundToInt(streamer.NearestDistance)} m";
            }
            else { where = "University of Karachi"; sub = "Campus"; }

            GUI.color = new Color(0, 0, 0, 0.45f);
            GUI.Box(new Rect(12, 12, 430, 64), GUIContent.none, box);
            GUI.color = Color.white;
            GUI.Label(new Rect(24, 16, 420, 30), where, big);
            GUI.Label(new Rect(24, 46, 420, 24), sub + "   ·   " + Heading(), small);

            // stamina
            float w = 200;
            GUI.color = new Color(0, 0, 0, 0.45f);
            GUI.Box(new Rect(sw - w - 22, 18, w + 8, 18), GUIContent.none, box);
            GUI.color = player.Stamina < 0.3f ? new Color(1f, 0.45f, 0.3f) : new Color(0.55f, 0.9f, 0.45f);
            GUI.DrawTexture(new Rect(sw - w - 18, 22, w * player.Stamina, 10), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(sw - w - 22, 38, w + 8, 22), player.Crouching ? "Jhuke hue" : player.Running ? "Bhaag rahe ho" : "Stamina", small);

            if (player.FirstPerson)
                GUI.DrawTexture(new Rect(sw * 0.5f - 2, sh * 0.5f - 2, 4, 4), Texture2D.whiteTexture);

            if (help)
            {
                const string t = "WASD chalna  ·  Shift bhaagna  ·  C jhukna  ·  Space jump\nMouse dekhna  ·  Scroll zoom  ·  V first-person  ·  Esc mouse chhoro  ·  H help";
                GUI.color = new Color(0, 0, 0, 0.45f);
                GUI.Box(new Rect(sw * 0.5f - 330, sh - 74, 660, 56), GUIContent.none, box);
                GUI.color = Color.white;
                var c = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(sw * 0.5f - 330, sh - 74, 660, 56), t, c);
            }
        }

        static string Nice(string s, string fallback) => string.IsNullOrEmpty(s) ? fallback : s;

        string Heading()
        {
            if (player.cam == null) return "";
            var f = player.cam.transform.forward; float a = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; if (a < 0) a += 360;
            string[] n = { "Shimal (N)", "Shimal-Mashriq (NE)", "Mashriq (E)", "Junoob-Mashriq (SE)", "Junoob (S)", "Junoob-Maghrib (SW)", "Maghrib (W)", "Shimal-Maghrib (NW)" };
            return n[Mathf.RoundToInt(a / 45f) % 8];
        }
    }
}
