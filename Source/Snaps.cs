using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UCHSmoothMotion
{
    // Read-only hooks: they never change game state, they only tell the interpolator "this object just jumped, do not
    // draw the way in between" (respawn, screen wrap, teleporter, cannon, replay, pooled arrow reuse), and keep the list
    // of cursors (camera smoothing pauses while a cursor follows the mouse).
    internal static class Snaps
    {
        internal static readonly List<Cursor> Cursors = new List<Cursor>(8);

        internal static void Install(Harmony smoothing)
        {
            Postfix(smoothing, AccessTools.Method(typeof(Smooth.SmoothSync), "teleport"), "AfterSmoothTeleport");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "PositionCharacter"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "DeadColliderSwitch"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "SetupReplay"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "StartReplay"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(AnimalCannon), "ShootCharacter"), "AfterCannon");
            Postfix(smoothing, AccessTools.Method(typeof(Projectile), "Launch"), "AfterProjectile");
            Postfix(smoothing, AccessTools.Method(typeof(Projectile), "Reset"), "AfterProjectile");
            Postfix(smoothing, AccessTools.Method(typeof(Cursor), "Awake"), "AfterCursorAwake");
            Postfix(smoothing, AccessTools.Method(typeof(Cursor), "OnDestroy"), "AfterCursorDestroy");
        }

        private static void Postfix(Harmony smoothing, MethodInfo target, string hook)
        {
            if (target == null) { Plugin.Log.LogWarning("Target for " + hook + " not found; that jump may be drawn in between."); return; }
            smoothing.Patch(target, null, new HarmonyMethod(AccessTools.Method(typeof(Snaps), hook)));
        }

        private static void AfterSmoothTeleport(Smooth.SmoothSync __instance)
        {
            if (!Plugin.Enabled.Value) return;
            try { Interp.InvalidateCharacter(__instance.GetComponent<Character>()); } catch (Exception) { }
        }

        private static void AfterCharacter(Character __instance) { if (Plugin.Enabled.Value) Interp.InvalidateCharacter(__instance); }

        private static void AfterCannon(Character character) { if (Plugin.Enabled.Value) Interp.InvalidateCharacter(character); }

        private static void AfterProjectile(Projectile __instance) { if (Plugin.Enabled.Value) Interp.InvalidateProjectile(__instance); }

        private static void AfterCursorAwake(Cursor __instance) { if (__instance != null && !Cursors.Contains(__instance)) Cursors.Add(__instance); }

        private static void AfterCursorDestroy(Cursor __instance) { Cursors.Remove(__instance); }
    }
}
