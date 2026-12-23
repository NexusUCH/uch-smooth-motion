using UnityEngine;

namespace UCHSmoothMotion
{
    // Settings window (default key F11). This component is enabled only while the window is open, so it costs nothing
    // while closed. Changes apply immediately and are saved to the BepInEx config. Drawn with its own small generated
    // textures (dark panel, switches) instead of Unity's default skin. Every size is multiplied by the screen scale
    // instead of scaling GUI.matrix, so text is rendered at its real pixel size and stays sharp.
    internal sealed class Menu : MonoBehaviour
    {
        private const float Width = 320f;
        private static readonly Color TextColor = new Color(0.94f, 0.95f, 0.97f), MutedColor = new Color(0.60f, 0.63f, 0.68f),
            AccentColor = new Color(0.33f, 0.80f, 0.52f), TrackColor = new Color(0.30f, 0.32f, 0.36f),
            BadgeColor = new Color(0.98f, 0.70f, 0.35f), ErrorColor = new Color(1f, 0.55f, 0.45f), LineColor = new Color(1f, 1f, 1f, 0.08f);

        private Rect window = new Rect(40f, 110f, Width, 10f);
        private static Rect area;            // the window's place on screen while it is open
        internal static bool Open;

        internal static bool PointerOver()
        {
            Vector3 p = Input.mousePosition;
            return area.Contains(new Vector2(p.x, Screen.height - p.y));
        }

        private bool cursorVisible;
        private CursorLockMode cursorLock;
        private int fpsFrames;
        private float fpsStart, fps;

        private static float k = -1f;   // screen scale the skin was built for
        private static Texture2D panel, hover, pill, dot;
        private static GUIStyle windowStyle, hoverStyle, title, version, close, closeHot, bigLabel, label, badge, hint, statName, statValue, footer, error;

        private void OnEnable()
        {
            Open = true;
            cursorVisible = UnityEngine.Cursor.visible; cursorLock = UnityEngine.Cursor.lockState;
            UnityEngine.Cursor.visible = true; UnityEngine.Cursor.lockState = CursorLockMode.None;
            fpsFrames = 0; fpsStart = Time.unscaledTime;
        }

        private void OnDisable()
        {
            Open = false;
            UnityEngine.Cursor.visible = cursorVisible; UnityEngine.Cursor.lockState = cursorLock;
        }

        // FPS averaged over half a second, so the number is readable.
        private void Update()
        {
            fpsFrames++;
            float now = Time.unscaledTime;
            if (now - fpsStart >= 0.5f) { fps = fpsFrames / (now - fpsStart); fpsFrames = 0; fpsStart = now; }
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 860f);   // readable on 1080p and above
            if (scale != k || panel == null || hover == null || pill == null || dot == null) BuildSkin(scale);
            window = GUILayout.Window(0x5AFE, window, Draw, GUIContent.none, windowStyle, GUILayout.Width(Width * k));
            window.x = Mathf.Clamp(window.x, 0f, Mathf.Max(0f, Screen.width - window.width));
            window.y = Mathf.Clamp(window.y, 0f, Mathf.Max(0f, Screen.height - window.height));
            area = window;
        }

        private void Draw(int id)
        {
            Rect bar = GUILayoutUtility.GetRect(10f, 26f * k, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(bar.x + 10f * k, bar.y, bar.width, bar.height), "Smooth Motion", title);
            GUI.Label(new Rect(bar.x, bar.y, bar.width - 30f * k, bar.height), "v" + Plugin.Version, version);
            Rect x = new Rect(bar.xMax - 24f * k, bar.y + k, 24f * k, 24f * k);
            GUI.Label(x, "×", x.Contains(Event.current.mousePosition) ? closeHot : close);
            if (GUI.Button(x, GUIContent.none, GUIStyle.none)) enabled = false;
            GUILayout.Space(8f * k);

            Switch(Plugin.Enabled, "Smooth motion", null, true, true);
            Note("Changes only what you see, never gameplay.", hint);
            Divider();
            bool on = Plugin.Enabled.Value;
            Switch(Plugin.Camera, "Camera", null, on, false);
            Switch(Plugin.Characters, "Players", null, on, false);
            Switch(Plugin.Projectiles, "Arrows", null, on, false);
            Switch(Plugin.MovingBlocks, "Moving blocks", "EXPERIMENTAL", on, false);
            Switch(Plugin.CameraWhileMouseCursor, "Camera while a cursor is shown", null, on && Plugin.Camera.Value, false);
            Switch(Plugin.SnapOnJump, "Snap on jump", "NEW", on && Plugin.Characters.Value, false);
            Note("Your player shows a jump the moment it starts.", hint);
            Divider();
            Stat("Camera updates", Interp.CamUpdatesPerSec.ToString("0") + " / s");
            Stat("Player updates", Interp.CharUpdatesPerSec.ToString("0") + " / s");
            Stat("FPS", fps.ToString("0"));
            Stat("Mod cost", Interp.CostMicrosPerFrame.ToString("0.0") + " µs / frame");
            Note("When moving: near your FPS = smooth, 60 = off.", hint);
            if (Interp.Failures > 0) Note("Turned off after an error (see BepInEx log).", error);
            GUILayout.Space(6f * k);
            GUILayout.Label(Options.MenuKey.Value + " to close  ·  drag the title to move", footer);
            GUI.DragWindow(new Rect(0f, 0f, window.width, bar.yMax));
        }

        // One clickable row: label on the left, switch on the right; the whole row toggles.
        private static void Switch(Plugin.Flag flag, string text, string tag, bool active, bool big)
        {
            float h = (big ? 36f : 30f) * k;
            Rect r = GUILayoutUtility.GetRect(10f, h, GUILayout.ExpandWidth(true));
            bool value = flag.Value;
            if (Event.current.type == EventType.Repaint)
            {
                if (active && r.Contains(Event.current.mousePosition)) hoverStyle.Draw(r, false, false, false, false);
                Color old = GUI.color;
                if (!active) GUI.color = new Color(old.r, old.g, old.b, old.a * 0.38f);
                GUIStyle style = big ? bigLabel : label;
                Rect labelRect = new Rect(r.x + 10f * k, r.y, r.width - 66f * k, h);
                GUI.Label(labelRect, text, style);
                if (tag != null)
                    GUI.Label(new Rect(labelRect.x + style.CalcSize(new GUIContent(text)).x + 8f * k, r.y, 100f * k, h), tag, badge);
                DrawSwitch(new Rect(r.xMax - 48f * k, r.y + (h - 22f * k) * 0.5f, 38f * k, 22f * k), value);
                GUI.color = old;
            }
            if (active && GUI.Button(r, GUIContent.none, GUIStyle.none)) flag.Entry.Value = !value;
        }

        private static void DrawSwitch(Rect r, bool on)
        {
            Color old = GUI.color;
            Color track = on ? AccentColor : TrackColor;
            GUI.color = new Color(track.r, track.g, track.b, old.a);
            GUI.DrawTexture(r, pill, ScaleMode.StretchToFill);
            float inset = 3f * k, knob = r.height - 2f * inset;
            GUI.color = new Color(1f, 1f, 1f, old.a);
            GUI.DrawTexture(new Rect(on ? r.xMax - knob - inset : r.x + inset, r.y + inset, knob, knob), dot, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        private static void Divider()
        {
            Rect r = GUILayoutUtility.GetRect(10f, 13f * k, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = LineColor;
            GUI.DrawTexture(new Rect(r.x + 6f * k, r.y + 6f * k, r.width - 12f * k, Mathf.Max(1f, Mathf.Round(k))), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Stat(string name, string text)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 20f * k, GUILayout.ExpandWidth(true));
            Rect inner = new Rect(r.x + 10f * k, r.y, r.width - 20f * k, r.height);
            GUI.Label(inner, name, statName);
            GUI.Label(inner, text, statValue);
        }

        // One line of small text, indented like the row labels.
        private static void Note(string text, GUIStyle style)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 18f * k, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(r.x + 10f * k, r.y, r.width - 20f * k, r.height), text, style);
        }

        // ---------------------------------------------------------------- skin (rebuilt only when the screen scale changes)
        private static void BuildSkin(float scale)
        {
            k = scale;
            Free(panel); Free(hover); Free(pill); Free(dot);
            int radius = Px(10f), edge = radius + Px(2f);
            panel = Rounded(edge * 2 + 8, edge * 2 + 8, radius, new Color(0.082f, 0.086f, 0.102f, 0.97f), new Color(0.20f, 0.21f, 0.24f, 0.97f), false);
            int hoverRadius = Px(7f), hoverEdge = hoverRadius + 1;
            hover = Rounded(hoverEdge * 2 + 8, hoverEdge * 2 + 8, hoverRadius, new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.06f), false);
            pill = Rounded(152, 88, 44f, Color.white, Color.white, true);
            dot = Rounded(64, 64, 32f, Color.white, Color.white, true);

            windowStyle = new GUIStyle();
            windowStyle.normal.background = panel; windowStyle.onNormal.background = panel;
            windowStyle.border = new RectOffset(edge, edge, edge, edge);
            windowStyle.padding = Pad(14f, 14f, 12f, 14f);
            hoverStyle = new GUIStyle();
            hoverStyle.normal.background = hover;
            hoverStyle.border = new RectOffset(hoverEdge, hoverEdge, hoverEdge, hoverEdge);

            title = TextStyle(15, TextColor, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            version = TextStyle(11, MutedColor, FontStyle.Normal, TextAnchor.MiddleRight, false);
            close = TextStyle(20, MutedColor, FontStyle.Normal, TextAnchor.MiddleCenter, false);
            closeHot = TextStyle(20, TextColor, FontStyle.Normal, TextAnchor.MiddleCenter, false);
            bigLabel = TextStyle(14, TextColor, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            label = TextStyle(13, TextColor, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            badge = TextStyle(9, BadgeColor, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            hint = TextStyle(11, MutedColor, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            statName = TextStyle(12, MutedColor, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            statValue = TextStyle(12, TextColor, FontStyle.Normal, TextAnchor.MiddleRight, false);
            footer = TextStyle(11, MutedColor, FontStyle.Normal, TextAnchor.MiddleCenter, false);
            error = TextStyle(11, ErrorColor, FontStyle.Bold, TextAnchor.MiddleLeft, false);
        }

        private static int Px(float v) { return Mathf.Max(1, Mathf.RoundToInt(v * k)); }

        private static RectOffset Pad(float left, float right, float top, float bottom)
        {
            return new RectOffset(Mathf.RoundToInt(left * k), Mathf.RoundToInt(right * k), Mathf.RoundToInt(top * k), Mathf.RoundToInt(bottom * k));
        }

        private static void Free(Texture2D t) { if (t != null) Object.Destroy(t); }

        private static GUIStyle TextStyle(int size, Color color, FontStyle fontStyle, TextAnchor anchor, bool wrap)
        {
            GUIStyle s = new GUIStyle(GUI.skin.label);
            s.fontSize = Px(size); s.fontStyle = fontStyle; s.alignment = anchor; s.wordWrap = wrap; s.richText = false;
            s.padding = new RectOffset(0, 0, 0, 0); s.margin = new RectOffset(0, 0, 0, 0);
            s.normal.textColor = color; s.hover.textColor = color; s.active.textColor = color;
            return s;
        }

        // Anti-aliased rounded rectangle; pixels within ~1 px of the edge take the outline colour.
        private static Texture2D Rounded(int w, int h, float radius, Color fill, Color outline, bool mips)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, mips);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear;
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float dx = px - Mathf.Clamp(px, radius, w - radius), dy = py - Mathf.Clamp(py, radius, h - radius);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;     // signed distance to the edge, < 0 inside
                    Color c = Color.Lerp(fill, outline, Mathf.Clamp01(d + 1.5f));
                    c.a *= Mathf.Clamp01(0.5f - d);
                    pixels[y * w + x] = c;
                }
            t.SetPixels(pixels);
            t.Apply(mips, true);
            return t;
        }
    }
}
