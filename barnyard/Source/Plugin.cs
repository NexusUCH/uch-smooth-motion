using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using UnityEngine.SceneManagement;

namespace UCHSmoothMotion
{
    using CompUCH.Framework;

    // UCH Smooth Motion: the game moves the camera, players, arrows and moving blocks only in physics steps (60 per
    // second), so higher frame rates show the same picture several times. This mod draws those objects between their
    // last two physics positions on every rendered frame. Render-only: positions are written just before rendering and
    // restored right after, so no game script and no physics step ever sees a changed value.
    // This is the Barnyard (CompUCH framework) version. Settings are on Barnyard's Mods page. Everything is drawing only:
    // no input, physics, time or display setting is changed, so the mod is declared Cosmetic.
    [BepInPlugin(Guid, "UCH Smooth Motion", Version)]
    [BepInDependency("com.barnyard.compuch", "1.0.3")]
    [CompUchMod(Scope.Local, Effect.Cosmetic, MatchPolicy.Allowed)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.nexus.uch.smoothmotion";
        public const string Version = "1.4.3";
        private const string KnownGameMvid = "8091acb1-d32d-4b39-87f0-c4fc4dfe5934";

        // The value in effect right now, pushed by the framework (a feature's gate or a setting's apply point).
        internal sealed class Flag { internal bool Value; }

        internal static ManualLogSource Log;
        internal static readonly Flag Enabled = new Flag(), Camera = new Flag(), Characters = new Flag(), Projectiles = new Flag(),
            MovingBlocks = new Flag(), CameraWhileMouseCursor = new Flag(), SnapOnJump = new Flag();
        private static Feature smoothing;

        private void Awake()
        {
            Log = Logger;
            CompUCH.Framework.Framework.Require(1, 0);
            Mod mod = Mods.Register(this);
            Dictionary<string, string> saved = ReadConfig(Config.ConfigFilePath);   // before the first Bind writes the file

            smoothing = mod.AddFeature("smoothing", "Smooth motion", new FeatureOptions
            {
                // Same key as the plain BepInEx version, so a saved "false" stays off. New players start with it on.
                ExistingSwitch = Config.Bind("General", "Enabled", true, "Smooth motion on/off."),
                DefaultOn = true,
                Apply = ApplyMode.Live,
                Sessions = Sessions.Any,
                Description = "Draws the camera, players and arrows between their last two physics positions, for high refresh rate screens. Changes the picture only: physics, hitboxes and input stay as they are. What you see can trail the game by up to one physics step (about 17 ms).",
            });

            Option(saved, "Targets/Camera", Camera, "Camera", true, "Smooth the camera.");
            Option(saved, "Targets/Characters", Characters, "Players", true, "Smooth players (local, online and replay ghosts).");
            Option(saved, "Targets/Projectiles", Projectiles, "Arrows", true, "Smooth arrows and other flying projectiles.");
            Option(saved, "Targets/MovingBlocks", MovingBlocks, "Moving blocks (experimental)", false,
                "Smooth moving/rotating blocks and Ferris wheels while visible (play phase only). Costs up to ~1 ms per frame on maps with hundreds of moving parts.");
            Option(saved, "Behaviour/CameraWhileMouseCursor", CameraWhileMouseCursor, "Camera while a cursor is shown", false,
                "Keep smoothing the camera while a mouse-driven cursor is on screen (the cursor can trail the mouse pointer by a few pixels).");
            Option(saved, "Responsiveness/SnapOnJump", SnapOnJump, "Snap on jump", false,
                "In the physics step where your own player starts a jump, draw it at its true position, so the jump shows at once. Drawing only. Needs Players.");
            Settings.AddCustomRows(smoothing, Stats);

            smoothing.Gate(SetSmoothing).OnRestore(Interp.Disable);

            string mvid = typeof(Character).Assembly.ManifestModule.ModuleVersionId.ToString();
            string problem = mvid != KnownGameMvid ? "Unknown game build (" + mvid + "); update the mod for this game version."
                : !Interp.Install() ? "Player loop insertion failed." : null;
            if (problem != null)
            {
                Log.LogWarning(problem + " Smooth motion stays off.");
                Reject(smoothing);
                return;
            }
            Snaps.Install(smoothing);
            Responsive.Install(smoothing);
            SceneManager.activeSceneChanged += OnSceneChanged;
            Log.LogInfo("UCH Smooth Motion " + Version + " ready; smoothing=" + smoothing.Requested + " SnapOnJump=" + SnapOnJump.Value);
        }

        private static void OnSceneChanged(Scene a, Scene b)
        {
            if (Enabled.Value) Interp.ClearTracks();
        }

        // ---------------------------------------------------------------- gates (the framework calls them on every change)
        private static void SetSmoothing(bool on)
        {
            if (Enabled.Value && !on) Diagnostics.Log(smoothing, "turning off; " + Interp.Status());
            Enabled.Value = on;
            if (!on) Interp.Disable();   // every written pose goes back at once
        }

        // After an error of its own the mod stops at once and its switch goes off.
        internal static void TurnOffSmoothing() { Enabled.Value = false; smoothing.Switch.Value = false; }

        // A missing target is how the framework is told "this can't work here": the feature reads "Turned off after errors".
        private static void Reject(Feature feature) { feature.Patch(null, new PatchSpec { Hooks = typeof(Plugin), Postfix = "Unsupported" }); }

        private static void Unsupported() { }

        // ---------------------------------------------------------------- settings
        // oldId: where the plain BepInEx version keeps the value. Taken over once, while the new key isn't in the file yet; the old line stays.
        private static void Option(Dictionary<string, string> saved, string oldId, Flag flag, string key, bool byDefault, string description)
        {
            Setting<bool> setting = Settings.Bind<bool>(smoothing, key, byDefault, description, delegate(bool v)
            { flag.Value = v; }, null);
            string text; bool old;
            if (!saved.ContainsKey("General/" + key) && saved.TryGetValue(oldId, out text) && bool.TryParse(text, out old) && old != byDefault)
                setting.Requested = old;
        }

        private static Dictionary<string, string> ReadConfig(string path)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(path)) return values;
                string section = "";
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (line[0] == '[' && line[line.Length - 1] == ']') { section = line.Substring(1, line.Length - 2); continue; }
                    int at = line.IndexOf('=');
                    if (at > 0) values[section + "/" + line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim();
                }
            }
            catch (Exception e) { Log.LogWarning("Old settings not read: " + e.Message); }
            return values;
        }

        // How often the drawn picture moves, and what the mod costs. Read when the settings page opens.
        private static void Stats(SettingsRows rows)
        {
            bool on = Enabled.Value;
            rows.Text("Camera updates", on ? Interp.CamUpdatesPerSec.ToString("0") + " / s" : "off");
            rows.Text("Player updates", on ? Interp.CharUpdatesPerSec.ToString("0") + " / s" : "off");
            rows.Text("Mod cost", on ? Interp.CostMicrosPerFrame.ToString("0.0") + " us / frame" : "off");
            if (Interp.Failures > 0) rows.Text("Errors", Interp.Failures + " (see the log)");
        }
    }
}
