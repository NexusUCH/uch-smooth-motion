using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UCHSmoothMotion
{
    // UCH Smooth Motion: the game moves the camera, players, arrows and moving blocks only in physics steps (60 per
    // second), so higher frame rates show the same picture several times. This mod draws those objects between their
    // last two physics positions on every rendered frame. Render-only: positions are written just before rendering and
    // restored right after, so no game script and no physics step ever sees a changed value.
    [BepInPlugin(Guid, "UCH Smooth Motion", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.nexus.uch.smoothmotion";
        public const string Version = "1.1.0";
        private const string KnownGameMvid = "8091acb1-d32d-4b39-87f0-c4fc4dfe5934";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, Camera, Characters, Projectiles, MovingBlocks, CameraWhileMouseCursor;
        internal static ConfigEntry<KeyboardShortcut> MenuKey;
        private Menu menu;
        private bool ready;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", false, "Smooth motion on/off. Also switchable live in the in-game menu.");
            MenuKey = Config.Bind("General", "MenuKey", new KeyboardShortcut(KeyCode.F11), "Opens/closes the Smooth Motion menu.");
            Camera = Config.Bind("Targets", "Camera", true, "Smooth the camera.");
            Characters = Config.Bind("Targets", "Characters", true, "Smooth players (local, online and replay ghosts).");
            Projectiles = Config.Bind("Targets", "Projectiles", true, "Smooth arrows and other flying projectiles.");
            MovingBlocks = Config.Bind("Targets", "MovingBlocks", false, "EXPERIMENTAL: smooth moving/rotating blocks and Ferris wheels while visible (play phase only). Costs ~1 ms per frame on maps with hundreds of moving parts.");
            CameraWhileMouseCursor = Config.Bind("Behaviour", "CameraWhileMouseCursor", false,
                "Keep smoothing the camera while a mouse-driven cursor is on screen (the cursor can trail the mouse pointer by a few pixels).");

            string mvid = typeof(Character).Assembly.ManifestModule.ModuleVersionId.ToString();
            if (mvid != KnownGameMvid)
            {
                Log.LogWarning("Unknown game build (" + mvid + "); Smooth Motion stays off. Update the mod for this game version.");
                return;
            }
            Harmony harmony = new Harmony(Guid);
            Snaps.Install(harmony);
            if (!Interp.Install()) { Log.LogWarning("Player loop insertion failed; Smooth Motion stays off."); return; }
            menu = gameObject.AddComponent<Menu>();
            menu.enabled = false;
            SceneManager.activeSceneChanged += delegate(Scene a, Scene b) { Interp.ClearTracks(); };
            Enabled.SettingChanged += delegate { if (!Enabled.Value) Interp.Disable(); };
            ready = true;
            Log.LogInfo("UCH Smooth Motion " + Version + " ready; Enabled=" + Enabled.Value + "; menu key " + MenuKey.Value);
        }

        private void Update()
        {
            if (ready && MenuKey.Value.IsDown()) menu.enabled = !menu.enabled;
        }
    }
}
