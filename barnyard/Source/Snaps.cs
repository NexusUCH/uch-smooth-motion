using CompUCH.Framework;
using HarmonyLib;
using System;
using System.Reflection;

namespace UCHSmoothMotion
{
    // Read-only hooks: they never change game state, they only tell the interpolator "this object just jumped, do not
    // draw the way in between" (respawn, screen wrap, teleporter, cannon, replay, pooled arrow reuse). The list of
    // cursors (camera smoothing pauses while a cursor follows the mouse) comes from the framework.
    internal static class Snaps
    {
        internal static void Install(Feature smoothing)
        {
            Postfix(smoothing, AccessTools.Method(typeof(Smooth.SmoothSync), "teleport"), "AfterSmoothTeleport");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "PositionCharacter"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "DeadColliderSwitch"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "SetupReplay"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(Character), "StartReplay"), "AfterCharacter");
            Postfix(smoothing, AccessTools.Method(typeof(AnimalCannon), "ShootCharacter"), "AfterCannon");
            Postfix(smoothing, AccessTools.Method(typeof(Projectile), "Launch"), "AfterProjectile");
            Postfix(smoothing, AccessTools.Method(typeof(Projectile), "Reset"), "AfterProjectile");
        }

        private static void Postfix(Feature smoothing, MethodInfo target, string hook)
        {
            smoothing.Patch(target, new PatchSpec { Hooks = typeof(Snaps), Postfix = hook });
        }

        private static void AfterSmoothTeleport(Smooth.SmoothSync __instance)
        {
            if (!Plugin.Enabled.Value) return;
            try { Interp.InvalidateCharacter(__instance.GetComponent<Character>()); } catch (Exception) { }
        }

        private static void AfterCharacter(Character __instance) { if (Plugin.Enabled.Value) Interp.InvalidateCharacter(__instance); }

        private static void AfterCannon(Character character) { if (Plugin.Enabled.Value) Interp.InvalidateCharacter(character); }

        private static void AfterProjectile(Projectile __instance) { if (Plugin.Enabled.Value) Interp.InvalidateProjectile(__instance); }
    }
}
