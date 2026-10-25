using UnityEngine;

namespace UCHSmoothMotion
{
    // Small settings window (default key F11). This component is enabled only while the window is open, so it costs
    // nothing while closed. Changes apply immediately and are saved to the BepInEx config.
    internal sealed class Menu : MonoBehaviour
    {
        private Rect window = new Rect(30f, 90f, 360f, 300f);
        private bool cursorVisible;
        private CursorLockMode cursorLock;

        private void OnEnable()
        {
            Interp.Diagnostics = true;
            cursorVisible = UnityEngine.Cursor.visible; cursorLock = UnityEngine.Cursor.lockState;
            UnityEngine.Cursor.visible = true; UnityEngine.Cursor.lockState = CursorLockMode.None;
        }

        private void OnDisable()
        {
            Interp.Diagnostics = false;
            UnityEngine.Cursor.visible = cursorVisible; UnityEngine.Cursor.lockState = cursorLock;
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 860f);   // readable on 1080p and above
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            window = GUILayout.Window(0x5AFE, window, Draw, "UCH Smooth Motion " + Plugin.Version);
        }

        private void Draw(int id)
        {
            Plugin.Enabled.Value = GUILayout.Toggle(Plugin.Enabled.Value, " Smooth motion (on/off)");
            GUILayout.Space(4f);
            GUI.enabled = Plugin.Enabled.Value;
            Plugin.Camera.Value = GUILayout.Toggle(Plugin.Camera.Value, " Camera");
            Plugin.Characters.Value = GUILayout.Toggle(Plugin.Characters.Value, " Players");
            Plugin.Projectiles.Value = GUILayout.Toggle(Plugin.Projectiles.Value, " Arrows / projectiles");
            Plugin.MovingBlocks.Value = GUILayout.Toggle(Plugin.MovingBlocks.Value, " Moving blocks / Ferris wheels (experimental, costly)");
            Plugin.CameraWhileMouseCursor.Value = GUILayout.Toggle(Plugin.CameraWhileMouseCursor.Value, " Camera also while a mouse cursor is shown");
            GUI.enabled = true;
            GUILayout.Space(6f);
            GUILayout.Label("Picture moves per second: camera " + Interp.CamUpdatesPerSec.ToString("0") + ", player " + Interp.CharUpdatesPerSec.ToString("0"));
            GUILayout.Label("FPS " + (Time.unscaledDeltaTime > 0f ? (1f / Time.unscaledDeltaTime).ToString("0") : "-") + " | mod cost " + Interp.CostMicrosPerFrame.ToString("0.0") + " µs/frame");
            GUILayout.Label("Gameplay is unchanged: objects are only drawn between their last two physics positions (adds up to one physics step, avg ~8 ms, of display delay).");
            if (Interp.Failures > 0) GUILayout.Label("Turned itself off after an error; see the BepInEx log.");
            GUILayout.Space(4f);
            if (GUILayout.Button("Close (" + Plugin.MenuKey.Value + ")")) enabled = false;
            GUI.DragWindow();
        }
    }
}
