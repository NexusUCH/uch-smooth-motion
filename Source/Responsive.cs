using System;
using HarmonyLib;

namespace UCHSmoothMotion
{
    // Opt-in responsiveness option (off by default).
    //   Snap on jump - in the physics step where the local player starts a jump (ground, wall or buffered jump), that
    //                  player is drawn at its true pose instead of between the last two steps, so the jump shows at once.
    //                  Smoothing resumes in the next step (the interpolator's existing teleport path). Render-only.
    internal static class Responsive
    {
        internal static long Snaps;

        internal struct StepState
        {
            internal bool CheckJump;
            internal float VerticalVelocity;
        }

        internal static void Install(Harmony smoothing)
        {
            smoothing.Patch(AccessTools.Method(typeof(Character), "fullUpdate"),
                new HarmonyMethod(AccessTools.Method(typeof(Responsive), "BeforeFullUpdate")),
                new HarmonyMethod(AccessTools.Method(typeof(Responsive), "AfterFullUpdate")));
        }

        // fullUpdate is the game's local-player physics path. Reads only.
        private static void BeforeFullUpdate(Character __instance, out StepState __state)
        {
            __state = new StepState();
            if (!Plugin.SnapOnJump.Value || !Plugin.Enabled.Value || !Plugin.Characters.Value || __instance.LocalPlayer == null
                || !__instance.isActiveAndEnabled || !__instance.Enabled || __instance.Paused || __instance.SoftPaused
                || __instance.Frozen || __instance.Dead || __instance.Dying || __instance.Waiting || __instance.Success) return;
            try { __state.VerticalVelocity = __instance.Velocity.y; __state.CheckJump = true; }
            catch (Exception) { __state = new StepState(); }
        }

        // A jump start lifts vy to ~19 in one step (ground ~+19, wall ~+26); a landing ends at vy 0 and is excluded.
        private static void AfterFullUpdate(Character __instance, StepState __state)
        {
            if (!__state.CheckJump) return;
            try
            {
                float vy = __instance.Velocity.y;
                if (!(vy > 5f && vy - __state.VerticalVelocity > 8f)) return;
                Interp.SnapCharacter(__instance);
                Snaps++;
            }
            catch (Exception) { }
        }

        internal static string Status()
        {
            return "snaps=" + Snaps;
        }
    }
}
