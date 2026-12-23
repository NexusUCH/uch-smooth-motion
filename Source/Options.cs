using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace UCHSmoothMotion
{
    // The config file. Sections and keys are the ones the Barnyard version uses, so one file works for both.
    internal static class Options
    {
        internal static ConfigEntry<KeyboardShortcut> MenuKey;

        internal static void Bind(ConfigFile config)
        {
            Dictionary<string, string> saved = ReadConfig(config.ConfigFilePath);   // before the first Bind writes the file

            // A saved "false" stays off. New players start with it on.
            Plugin.Enabled.Entry = config.Bind("General", "Enabled", true, "Smooth motion on/off.");
            Plugin.Enabled.Value = Plugin.Enabled.Entry.Value;
            MenuKey = config.Bind("General", "MenuKey", new KeyboardShortcut(KeyCode.F11), "Opens/closes the Smooth Motion menu.");

            Option(config, saved, "Targets/Camera", Plugin.Camera, "Camera", true, "Smooth the camera.");
            Option(config, saved, "Targets/Characters", Plugin.Characters, "Players", true, "Smooth players (local, online and replay ghosts).");
            Option(config, saved, "Targets/Projectiles", Plugin.Projectiles, "Arrows", true, "Smooth arrows and other flying projectiles.");
            Option(config, saved, "Targets/MovingBlocks", Plugin.MovingBlocks, "Moving blocks (experimental)", false,
                "Smooth moving/rotating blocks and Ferris wheels while visible (play phase only). Costs up to ~1 ms per frame on maps with hundreds of moving parts.");
            Option(config, saved, "Behaviour/CameraWhileMouseCursor", Plugin.CameraWhileMouseCursor, "Camera while a cursor is shown", false,
                "Keep smoothing the camera while a mouse-driven cursor is on screen (the cursor can trail the mouse pointer by a few pixels).");
            Option(config, saved, "Responsiveness/SnapOnJump", Plugin.SnapOnJump, "Snap on jump", false,
                "In the physics step where your own player starts a jump, draw it at its true position, so the jump shows at once. Drawing only. Needs Players.");
        }

        // oldId: where version 1.1.0 keeps the value. Taken over once, while the new key isn't in the file yet; the old line stays.
        private static void Option(ConfigFile config, Dictionary<string, string> saved, string oldId, Plugin.Flag flag, string key, bool byDefault, string description)
        {
            ConfigEntry<bool> entry = config.Bind("General", key, byDefault, description);
            string text; bool old;
            if (!saved.ContainsKey("General/" + key) && saved.TryGetValue(oldId, out text) && bool.TryParse(text, out old) && old != byDefault)
                entry.Value = old;
            flag.Entry = entry;
            flag.Value = entry.Value;
            entry.SettingChanged += delegate { flag.Value = entry.Value; };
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
            catch (Exception e) { Plugin.Log.LogWarning("Old settings not read: " + e.Message); }
            return values;
        }
    }
}
