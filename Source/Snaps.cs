using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UCHSmoothMotion
{
    // Read-only hooks: they never change game state, they only tell the interpolator "this object just jumped, do not
    // draw the way in between" (respawn, screen wrap, teleporter, cannon, replay, pooled arrow reuse) and keep the list
    // of cursors (camera smoothing pauses while a cursor follows the mouse).
    internal static class Snaps
    {
        internal static void Install(Harmony harmony)
        {
            Postfix(harmony, AccessTools.Method(typeof(Smooth.SmoothSync), "teleport"), "AfterSmoothTeleport");
            Postfix(harmony, AccessTools.Method(typeof(Character), "PositionCharacter"), "AfterCharacter");
            Postfix(harmony, AccessTools.Method(typeof(Character), "DeadColliderSwitch"), "AfterCharacter");
            Postfix(harmony, AccessTools.Method(typeof(Character), "SetupReplay"), "AfterCharacter");
            Postfix(harmony, AccessTools.Method(typeof(Character), "StartReplay"), "AfterCharacter");
            Postfix(harmony, AccessTools.Method(typeof(AnimalCannon), "ShootCharacter"), "AfterCannon");
            Postfix(harmony, AccessTools.Method(typeof(Projectile), "Launch"), "AfterProjectile");
            Postfix(harmony, AccessTools.Method(typeof(Projectile), "Reset"), "AfterProjectile");
            Postfix(harmony, AccessTools.Method(typeof(Cursor), "Awake"), "AfterCursorAwake");
            Postfix(harmony, AccessTools.Method(typeof(Cursor), "OnDestroy"), "AfterCursorDestroy");
        }

        private static void Postfix(Harmony harmony, MethodInfo target, string hook)
        {
            if (target == null) { Plugin.Log.LogWarning("Snap hook target missing for " + hook); return; }
            try { harmony.Patch(target, null, new HarmonyMethod(typeof(Snaps).GetMethod(hook, BindingFlags.NonPublic | BindingFlags.Static))); }
            catch (Exception e) { Plugin.Log.LogWarning("Snap hook " + target.DeclaringType.Name + "." + target.Name + ": " + e.Message); }
        }

        private static void AfterSmoothTeleport(Smooth.SmoothSync __instance)
        {
            try { Interp.InvalidateCharacter(__instance.GetComponent<Character>()); } catch (Exception) { }
        }

        private static void AfterCharacter(Character __instance) { Interp.InvalidateCharacter(__instance); }

        private static void AfterCannon(Character character) { Interp.InvalidateCharacter(character); }

        private static void AfterProjectile(Projectile __instance) { Interp.InvalidateProjectile(__instance); }

        private static void AfterCursorAwake(Cursor __instance) { if (__instance != null) Interp.Cursors[__instance] = null; }

        private static void AfterCursorDestroy(Cursor __instance) { Interp.Cursors.Remove(__instance); }
    }
}
