// Tests Source/Responsive.cs against small stand-in classes written for this test (no game or framework code).
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine {
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x=a; y=b; } }
    public static class Time { public static int frameCount = 1; }
}
namespace HarmonyLib {
    public static class AccessTools {
        public static MethodInfo Method(Type type, string name) {
            return type.GetMethod(name, BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
        }
    }
}
namespace CompUCH.Framework {
    public class PatchSpec { public Type Hooks; public string Prefix, Postfix; }
    public class Feature {
        public int Patches;
        public void Patch(MethodBase target, PatchSpec spec) {
            BindingFlags f = BindingFlags.Static|BindingFlags.NonPublic;
            if (target==null || (spec.Prefix!=null && spec.Hooks.GetMethod(spec.Prefix,f)==null) || (spec.Postfix!=null && spec.Hooks.GetMethod(spec.Postfix,f)==null)) throw new Exception("bad patch");
            Patches++;
        }
    }
}
public class Character {
    public object LocalPlayer = new object();
    public bool isActiveAndEnabled = true, Enabled = true;
    public bool Paused, SoftPaused, Frozen, Dead, Dying, Waiting, Success;
    public float left, right, up, down;
    public bool jump, sprint, jumpDown, jumpUp, sprintDown, sprintUp;
    public UnityEngine.Vector2 Velocity;
    private void fullUpdate() { }
}
namespace UCHSmoothMotion {
    public class Setting { public bool Value; public Setting(bool v) { Value=v; } }
    public static class Plugin {
        public static Setting Enabled=new Setting(true), Characters=new Setting(true), SnapOnJump=new Setting(false);
    }
    public static class Interp {
        public static List<Character> Snapped = new List<Character>();
        public static void SnapCharacter(Character c) { Snapped.Add(c); }
    }
    public static class SnapOnJumpTests {
        static readonly BindingFlags P = BindingFlags.Static|BindingFlags.NonPublic;
        static readonly MethodInfo Before = typeof(Responsive).GetMethod("BeforeFullUpdate",P);
        static readonly MethodInfo After = typeof(Responsive).GetMethod("AfterFullUpdate",P);
        static int checks, steps;
        static void Check(bool ok, string label) { checks++; if (!ok) throw new Exception("FAIL: "+label); }
        static string Fingerprint(Character c) {
            return string.Join("|", new object[] { c.LocalPlayer,c.left,c.right,c.up,c.down,c.jump,c.sprint,c.jumpDown,
                c.jumpUp,c.sprintDown,c.sprintUp,c.Velocity.x,c.Velocity.y,c.Enabled,c.Paused,c.SoftPaused,
                c.Frozen,c.Dead,c.Dying,c.Waiting,c.Success,c.isActiveAndEnabled });
        }
        static void Step(Character c, bool expect, string label, Action physics = null) {
            steps++;
            string initial = Fingerprint(c);
            object[] args = { c, null };
            int n = Interp.Snapped.Count;
            Before.Invoke(null,args);
            Check(Fingerprint(c)==initial,label+" prefix leaves game state untouched");
            if (physics!=null) physics();
            // The real game consumes these flags before the postfix. Detection must survive ResetInput.
            c.jumpDown=c.jumpUp=c.sprintDown=c.sprintUp=false;
            string consumed = Fingerprint(c);
            After.Invoke(null,new object[] { c,args[1] });
            Check(Fingerprint(c)==consumed,label+" postfix leaves game state untouched");
            Check(Interp.Snapped.Count==n+(expect?1:0),label+" snap count");
            if (expect) Check(Interp.Snapped[Interp.Snapped.Count-1]==c,label+" correct player");
            UnityEngine.Time.frameCount++;
        }
        public static int Main() {
            try {
                Character a = new Character(), b = new Character();
                Action lift = delegate { a.Velocity=new UnityEngine.Vector2(2,19); };
                Action ground = delegate { a.Velocity=new UnityEngine.Vector2(2,0); };
                Plugin.SnapOnJump.Value=true;
                // jumps and landings
                ground();
                Step(a,true,"actual jump",lift);
                Step(a,false,"held jumping velocity");
                a.Velocity=new UnityEngine.Vector2(2,-15);
                Step(a,false,"landing is not jump",ground);
                a.Velocity=new UnityEngine.Vector2(2,-8);
                Step(a,true,"wall jump",delegate { a.Velocity=new UnityEngine.Vector2(-2,19); });
                ground(); a.jump=true; a.jumpDown=true;
                Step(a,true,"jump plus input emits one snap",lift);
                a.jump=false; ground();
                Plugin.SnapOnJump.Value=false; Step(a,false,"option off neutral");
                // a real jump in every state that must not snap, and right after it
                Step(a,false,"jump option off",lift); ground(); Plugin.SnapOnJump.Value=true;
                Plugin.Enabled.Value=false; Step(a,false,"smoothing off",lift); ground();
                Plugin.Enabled.Value=true; Step(a,true,"smoothing reenabled",lift); ground();
                Plugin.Characters.Value=false; Step(a,false,"players target off",lift); ground();
                Plugin.Characters.Value=true; Step(a,true,"players target reenabled",lift); ground();
                a.Paused=true; Step(a,false,"paused ignored",lift); ground();
                a.Paused=false; Step(a,true,"unpaused",lift); ground();
                a.Dead=true; Step(a,false,"dead player ignored",lift); ground();
                a.Dead=false; Step(a,true,"respawned",lift); ground();
                a.LocalPlayer=null; Step(a,false,"nonlocal player ignored",lift); ground();
                a.LocalPlayer=new object();
                a.Frozen=true; Step(a,false,"frozen ignored",lift); ground(); a.Frozen=false;
                Step(b,true,"second player",delegate { b.Velocity=new UnityEngine.Vector2(0,19); });
                // input changes without a jump never snap
                a.right=1; Step(a,false,"move press");
                a.right=0; a.left=1; Step(a,false,"reverse");
                a.left=0; Step(a,false,"movement release");
                a.jump=true; a.jumpDown=true; Step(a,false,"jump press without a jump");
                a.jump=false; a.jumpUp=true; Step(a,false,"jump release");
                a.sprint=true; a.sprintDown=true; Step(a,false,"sprint press");
                a.sprint=false; a.sprintUp=true; Step(a,false,"sprint release");
                a.down=1; Step(a,false,"crouch press"); a.down=0;
                CompUCH.Framework.Feature smoothing=new CompUCH.Framework.Feature();
                Responsive.Install(smoothing);
                Check(smoothing.Patches==1,"one framework patch");
                Console.WriteLine("PASS: "+steps+" physics-step scenarios, "+checks+" assertions.");
                return 0;
            } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}