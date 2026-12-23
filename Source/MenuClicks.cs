using System;
using System.Reflection;
using HarmonyLib;

namespace UCHSmoothMotion
{
    // Keeps a left click on the open menu from also reaching the game behind it. The game sends a mouse click to its
    // cursors, treehouse props and menus as an "Accept" event through Controller.Notify. An Accept that starts while the
    // mouse pointer is on the open menu is dropped there, together with its hold and release. Every other event, every
    // other controller and everything while the menu is closed passes unchanged.
    internal static class MenuClicks
    {
        private static Controller blocked;   // the mouse whose current click started on the menu

        internal static void Install(Harmony harmony)
        {
            MethodInfo target = AccessTools.DeclaredMethod(typeof(Controller), "Notify");
            if (target == null) { Plugin.Log.LogWarning("Controller.Notify not found; clicks on the menu also reach the game."); return; }
            harmony.Patch(target, new HarmonyMethod(AccessTools.Method(typeof(MenuClicks), "BeforeNotify")));
        }

        private static bool BeforeNotify(Controller __instance, InputEvent e)
        {
            if (!Menu.Open && ReferenceEquals(blocked, null)) return true;
            try
            {
                if (e.Key != InputEvent.InputKey.Accept) return true;
                bool mine = ReferenceEquals(blocked, __instance);
                if (e.Valueb && e.Changed)
                {
                    bool onMenu = Menu.Open && __instance.IsUsingPosition() && Menu.PointerOver();
                    if (onMenu) blocked = __instance;
                    else if (mine) blocked = null;
                    mine = onMenu;
                }
                if (!mine) return true;
                if (!e.Valueb) blocked = null;
                e.Consume();   // hands the pooled event back, as Notify does at its end
                return false;
            }
            catch (Exception) { blocked = null; return true; }
        }
    }
}
