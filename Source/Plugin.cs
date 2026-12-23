using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;

namespace UCHSmoothMotion
{
    // UCH Smooth Motion: the game moves the camera, players, arrows and moving blocks only in physics steps (60 per
    // second), so higher frame rates show the same picture several times. This mod draws those objects between their
    // last two physics positions on every rendered frame. Render-only: positions are written just before rendering and
    // restored right after, so no game script and no physics step ever sees a changed value.
    // This is the plain BepInEx 5 version with its own menu. The Barnyard version shares Interp, Blocks and the hooks.
    [BepInPlugin(Guid, "UCH Smooth Motion", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.nexus.uch.smoothmotion";
        public const string Version = "1.4.3";
        private const string KnownGameMvid = "8091acb1-d32d-4b39-87f0-c4fc4dfe5934";

        // The value in effect right now, and the config entry behind it.
        internal sealed class Flag { internal bool Value; internal ConfigEntry<bool> Entry; }

        internal static ManualLogSource Log;
        internal static readonly Flag Enabled = new Flag(), Camera = new Flag(), Characters = new Flag(), Projectiles = new Flag(),
            MovingBlocks = new Flag(), CameraWhileMouseCursor = new Flag(), SnapOnJump = new Flag();
        private Harmony harmony;
        private Menu menu;
        private bool ready;

        private void Awake()
        {
            Log = Logger;
            Options.Bind(Config);

            string mvid = typeof(Character).Assembly.ManifestModule.ModuleVersionId.ToString();
            string problem = mvid != KnownGameMvid ? "Unknown game build (" + mvid + "); update the mod for this game version."
                : !Interp.Install() ? "Player loop insertion failed." : null;
            if (problem != null)
            {
                Enabled.Value = false;   // the saved setting stays as it is
                Log.LogWarning(problem + " Smooth motion stays off.");
                return;
            }
            harmony = new Harmony(Guid);
            Snaps.Install(harmony);
            Responsive.Install(harmony);
            MenuClicks.Install(harmony);
            menu = gameObject.AddComponent<Menu>();
            menu.enabled = false;
            SceneManager.activeSceneChanged += OnSceneChanged;
            Enabled.Entry.SettingChanged += OnEnabledChanged;
            ready = true;
            Log.LogInfo("UCH Smooth Motion " + Version + " ready; smoothing=" + Enabled.Value + " SnapOnJump=" + SnapOnJump.Value + "; menu key " + Options.MenuKey.Value);
        }

        private void Update()
        {
            if (ready && Options.MenuKey.Value.IsDown()) menu.enabled = !menu.enabled;
        }

        private static void OnSceneChanged(Scene a, Scene b)
        {
            if (Enabled.Value) Interp.ClearTracks();
        }

        private static void OnEnabledChanged(object sender, EventArgs e)
        {
            Enabled.Value = Enabled.Entry.Value;
            if (!Enabled.Value) Interp.Disable();   // every written pose goes back at once
        }

        // After an error of its own the mod stops at once and its switch goes off.
        internal static void TurnOffSmoothing() { Enabled.Value = false; Enabled.Entry.Value = false; }

        // Unloading: every pose back, hooks out, the four steps out of the player loop.
        private void OnDestroy()
        {
            if (!ready) return;
            ready = false;
            Enabled.Value = false;
            Interp.Disable();
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Enabled.Entry.SettingChanged -= OnEnabledChanged;
            harmony.UnpatchSelf();
            RemoveLoopSteps();
        }

        private static void RemoveLoopSteps()
        {
            PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem[] phases = root.subSystemList;
            if (phases == null) return;
            for (int i = 0; i < phases.Length; i++)
            {
                if (phases[i].subSystemList == null) continue;
                List<PlayerLoopSystem> steps = new List<PlayerLoopSystem>(phases[i].subSystemList);
                if (steps.RemoveAll(delegate(PlayerLoopSystem s) { return s.type != null && s.type.DeclaringType == typeof(Interp); }) > 0)
                    phases[i].subSystemList = steps.ToArray();
            }
            root.subSystemList = phases;
            PlayerLoop.SetPlayerLoop(root);
        }
    }
}
