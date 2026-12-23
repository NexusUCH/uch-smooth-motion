using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.LowLevel;

namespace UCHSmoothMotion
{
    // Core of the mod. Four systems are inserted into Unity's player loop:
    //   Capture  - end of every physics step (after physics and block Act coroutines): remember the last two true poses.
    //   Apply    - after LateUpdate, before canvases/renderers: move collider-free visual nodes to the in-between pose.
    //   Restore  - right after rendering: put back the exact saved local values (before end-of-frame coroutines).
    //   Safety   - first thing every frame: restore anything still applied (e.g. after an exception).
    // Nothing that owns an active Collider2D/Rigidbody2D is ever written, so physics never sees a change.
    // The four systems stay in the player loop while the feature is off (also in a match that switches the mod off);
    // they return at once then, and turning off puts every written pose back first.
    internal static class Interp
    {
        private struct SmoothSafety { }
        private struct SmoothCapture { }
        private struct SmoothApply { }
        private struct SmoothRestore { }

        private sealed class Visual
        {
            internal Transform Node;
            internal bool Dynamic;          // subtree may hold colliders: check every frame
            internal Vector3 SavedPos, WrittenPos;
            internal Quaternion SavedRot, WrittenRot;
        }

        private sealed class Track
        {
            internal Transform Anchor;
            internal Visual[] Visuals;
            internal Collider2D Guard;      // character DeadCollider: smoothing pauses while it is active
            internal bool Rotates;
            internal float SnapDistance;
            internal Vector3 PrevPos, CurrPos;
            internal Quaternion PrevRot, CurrRot;
            internal int Valid, LastStep;
            internal int SnapFrame = -1;
            internal bool Invalidate;
        }

        private static readonly PlayerLoopSystem.UpdateFunction safetyFn = RestoreAll, captureFn = Capture, applyFn = Apply, restoreFn = TimedRestore;
        private static readonly Dictionary<Character, Track> chars = new Dictionary<Character, Track>();
        private static readonly Dictionary<Projectile, Track> shots = new Dictionary<Projectile, Track>();
        private static readonly List<Visual> applied = new List<Visual>(64);
        private static readonly List<Collider2D> scratchColliders = new List<Collider2D>(16);
        private static readonly List<Rigidbody2D> scratchBodies = new List<Rigidbody2D>(4);
        private static readonly Dictionary<Cursor, Renderer[]> cursorRenderers = new Dictionary<Cursor, Renderer[]>();
        private static readonly System.Reflection.FieldInfo followingMouse = AccessTools.Field(typeof(Cursor), "followingMouse");

        // Camera (direct visual: its own localPosition + field of view).
        private static Camera cam;
        private static Transform camT;
        private static Vector3 camPrev, camCurr, camSaved, camWritten;
        private static float fovPrev, fovCurr, fovSaved, fovWritten;
        private static int camValid, camLastStep;
        private static bool camApplied;
        private static MirrorCamera[] mirrors;
        private static Camera[] mirrorCams;
        private static Vector3[] mirrorSavedPos;
        private static Quaternion[] mirrorSavedRot;
        private static float[] mirrorSavedFov;
        private static bool[] mirrorApplied;

        private static int step;
        private static bool anyApplied;
        internal static int LastApplyFrame = -1;

        // Counters shown in the menu (invariants should stay 0 except skips).
        internal static long ForeignWrites, GuardSkips, MovedSkips, Failures;
        internal static float CamUpdatesPerSec, CharUpdatesPerSec, CostMicrosPerFrame;
        // Split of the cost (for tuning moving blocks): blocks per physics step / per frame, restore per frame.
        internal static float BlockCaptureMicrosPerStep, BlockApplyMicrosPerFrame, BlockRestoreMicrosPerFrame, RestoreMicrosPerFrame;
        private static long costTicks, blockCaptureTicks, blockApplyTicks, blockRestoreTicks, restoreTicks;
        private static int frames, camChanges, charChanges, windowStartStep;
        private static float windowStart;
        private static Vector3 lastCamRendered, lastCharRendered;

        internal static bool Install()
        {
            try
            {
                PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
                bool ok = Insert(ref root, typeof(UnityEngine.PlayerLoop.Initialization), null, false, typeof(SmoothSafety), safetyFn)
                    && Insert(ref root, typeof(UnityEngine.PlayerLoop.FixedUpdate), null, true, typeof(SmoothCapture), captureFn)
                    && Insert(ref root, typeof(UnityEngine.PlayerLoop.PostLateUpdate), typeof(UnityEngine.PlayerLoop.PostLateUpdate.ScriptRunDelayedDynamicFrameRate), true, typeof(SmoothApply), applyFn)
                    && Insert(ref root, typeof(UnityEngine.PlayerLoop.PostLateUpdate), typeof(UnityEngine.PlayerLoop.PostLateUpdate.FinishFrameRendering), true, typeof(SmoothRestore), restoreFn);
                if (!ok) return false;
                PlayerLoop.SetPlayerLoop(root);
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Player loop: " + e.Message); return false; }
        }

        // anchor == null: at the start (append=false) or end (append=true) of the phase; otherwise right after anchor.
        private static bool Insert(ref PlayerLoopSystem root, Type phase, Type anchor, bool append, Type marker, PlayerLoopSystem.UpdateFunction fn)
        {
            PlayerLoopSystem[] phases = root.subSystemList;
            for (int i = 0; i < phases.Length; i++)
            {
                if (phases[i].type != phase) continue;
                List<PlayerLoopSystem> subs = new List<PlayerLoopSystem>(phases[i].subSystemList ?? new PlayerLoopSystem[0]);
                subs.RemoveAll(delegate(PlayerLoopSystem s) { return s.type == marker; });
                int at;
                if (anchor == null) at = append ? subs.Count : 0;
                else
                {
                    int index = subs.FindIndex(delegate(PlayerLoopSystem s) { return s.type == anchor; });
                    if (index < 0) { Plugin.Log.LogWarning("Player loop system not found: " + anchor.Name); return false; }
                    at = index + 1;
                }
                PlayerLoopSystem system = new PlayerLoopSystem();
                system.type = marker;
                system.updateDelegate = fn;
                subs.Insert(at, system);
                phases[i].subSystemList = subs.ToArray();
                root.subSystemList = phases;
                return true;
            }
            Plugin.Log.LogWarning("Player loop phase not found: " + phase.Name);
            return false;
        }

        internal static void ClearTracks()
        {
            RestoreAll();
            Blocks.Clear();
            chars.Clear(); shots.Clear(); cursorRenderers.Clear();
            cam = null; camT = null; camValid = 0; mirrors = null;
        }

        internal static void Disable() { ClearTracks(); }

        private static void Fail(Exception e)
        {
            Failures++;
            Plugin.Log.LogWarning("Smooth Motion turned itself off after " + e.GetType().Name + ": " + e.Message);
            try { RestoreAll(); } catch (Exception) { }
            Plugin.TurnOffSmoothing();
        }

        internal static void InvalidateCharacter(Character c)
        {
            Track t;
            if (c != null && chars.TryGetValue(c, out t) && t != null) t.Invalidate = true;
        }

        internal static void SnapCharacter(Character c)
        {
            Track t;
            if (c != null && chars.TryGetValue(c, out t) && t != null)
            {
                t.Invalidate = true;
                // Keep the response visible if a catch-up frame captures several physics ticks before rendering.
                t.SnapFrame = Time.frameCount;
            }
        }

        internal static void InvalidateProjectile(Projectile p)
        {
            Track t;
            if (p != null && shots.TryGetValue(p, out t) && t != null) t.Invalidate = true;
        }

        // ---------------------------------------------------------------- capture (once per physics step)
        private static void Capture()
        {
            if (!Plugin.Enabled.Value) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                step++;
                if (Plugin.Camera.Value) CaptureCamera();
                if (Plugin.Characters.Value)
                {
                    List<Character> all = Character.AllCharacters;
                    if (all != null)
                        for (int i = 0; i < all.Count; i++)
                        {
                            Character c = all[i];
                            if (c == null) continue;
                            Track t;
                            if (!chars.TryGetValue(c, out t)) { t = MakeCharacterTrack(c); chars[c] = t; }
                            if (t != null) Sample(t, c.isActiveAndEnabled);
                        }
                }
                if (Plugin.Projectiles.Value)
                {
                    List<Projectile> all = Projectile.AllProjectiles;
                    for (int i = 0; i < all.Count; i++)
                    {
                        Projectile p = all[i];
                        if (p == null) continue;
                        Track t;
                        if (!shots.TryGetValue(p, out t)) { t = MakeProjectileTrack(p); shots[p] = t; }
                        if (t != null) Sample(t, p.isActiveAndEnabled);
                    }
                }
                if (Plugin.MovingBlocks.Value)
                {
                    long b0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    Blocks.Capture(step);
                    blockCaptureTicks += System.Diagnostics.Stopwatch.GetTimestamp() - b0;
                }
            }
            catch (Exception e) { Fail(e); }
            costTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        private static void Sample(Track t, bool active)
        {
            if (!active || t.Anchor == null) { t.Valid = 0; return; }
            Vector3 p = t.Anchor.position;
            Quaternion r = t.Rotates ? t.Anchor.rotation : Quaternion.identity;
            if (t.Valid == 0 || t.Invalidate || t.LastStep != step - 1)
            {
                t.PrevPos = p; t.CurrPos = p; t.PrevRot = r; t.CurrRot = r; t.Valid = 1; t.Invalidate = false;
            }
            else
            {
                t.PrevPos = t.CurrPos; t.PrevRot = t.CurrRot; t.CurrPos = p; t.CurrRot = r; t.Valid = 2;
                // Teleports (respawn, wrap, cannon, teleporter): never draw the jump in between.
                if ((p - t.PrevPos).sqrMagnitude > t.SnapDistance * t.SnapDistance || (t.Rotates && Quaternion.Angle(t.PrevRot, r) > 45f))
                { t.PrevPos = p; t.PrevRot = r; t.Valid = 1; }
            }
            t.LastStep = step;
        }

        private static void CaptureCamera()
        {
            Camera current = ZoomCamera.CurrentZoomCamera;
            if (current == null) { cam = null; camValid = 0; return; }
            if (current != cam) { cam = current; camT = current.transform; camValid = 0; mirrors = null; }
            Vector3 p = camT.localPosition;
            float f = cam.fieldOfView;
            if (camValid == 0 || camLastStep != step - 1) { camPrev = p; camCurr = p; fovPrev = f; fovCurr = f; camValid = 1; }
            else
            {
                camPrev = camCurr; fovPrev = fovCurr; camCurr = p; fovCurr = f; camValid = 2;
                if ((camCurr - camPrev).sqrMagnitude > 25f || Mathf.Abs(fovCurr - fovPrev) > 3f) { camPrev = camCurr; fovPrev = fovCurr; camValid = 1; }
            }
            camLastStep = step;
        }

        // ---------------------------------------------------------------- track construction (once per object)
        private static Track MakeCharacterTrack(Character c)
        {
            Transform root = c.transform;
            Animator animator = c.GetComponentInChildren<Animator>();
            List<Visual> visuals = new List<Visual>();
            if (animator != null && animator.transform != root && animator.transform.parent == root)
                visuals.Add(new Visual { Node = animator.transform, Dynamic = true });
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (animator != null && child == animator.transform) continue;
                if (!PhysicsFree(child)) continue;
                if (child.GetComponentInChildren<Renderer>(true) == null && child.GetComponentInChildren<Canvas>(true) == null) continue;
                visuals.Add(new Visual { Node = child, Dynamic = false });
            }
            if (visuals.Count == 0) return null;
            Track t = new Track();
            t.Anchor = root; t.Visuals = visuals.ToArray(); t.Guard = c.DeadCollider; t.Rotates = false; t.SnapDistance = 3f;
            return t;
        }

        private static Track MakeProjectileTrack(Projectile p)
        {
            Transform root = p.transform;
            if (root.GetComponent<Renderer>() != null) return null;   // sprite on the physics node: cannot be smoothed coherently
            List<Visual> visuals = new List<Visual>();
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (!PhysicsFree(child) || child.GetComponentInChildren<Renderer>(true) == null) continue;
                visuals.Add(new Visual { Node = child, Dynamic = false });
            }
            if (visuals.Count == 0) return null;
            Track t = new Track();
            t.Anchor = root; t.Visuals = visuals.ToArray(); t.Rotates = true; t.SnapDistance = 2f;
            return t;
        }

        // No collider, body or joint anywhere below (including inactive ones).
        internal static bool PhysicsFree(Transform node)
        {
            return node.GetComponentInChildren<Collider2D>(true) == null && node.GetComponentInChildren<Rigidbody2D>(true) == null
                && node.GetComponentInChildren<Joint2D>(true) == null;
        }

        private static bool ActivePhysicsBelow(Transform node)
        {
            node.GetComponentsInChildren(false, scratchColliders);
            for (int i = 0; i < scratchColliders.Count; i++) if (scratchColliders[i].enabled) return true;
            node.GetComponentsInChildren(false, scratchBodies);
            return scratchBodies.Count != 0;
        }

        // ---------------------------------------------------------------- apply (once per rendered frame)
        private static void Apply()
        {
            LastApplyFrame = Time.frameCount;
            if (!Plugin.Enabled.Value) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                if (anyApplied) RestoreAll();
                float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                if (Plugin.Camera.Value) ApplyCamera(a);
                if (Plugin.Characters.Value)
                {
                    List<Character> all = Character.AllCharacters;
                    if (all != null)
                        for (int i = 0; i < all.Count; i++)
                        {
                            Track t;
                            if (all[i] != null && chars.TryGetValue(all[i], out t)) ApplyTrack(t, a);
                        }
                }
                if (Plugin.Projectiles.Value)
                {
                    List<Projectile> all = Projectile.AllProjectiles;
                    for (int i = 0; i < all.Count; i++)
                    {
                        Track t;
                        if (all[i] != null && shots.TryGetValue(all[i], out t)) ApplyTrack(t, a);
                    }
                }
                if (Plugin.MovingBlocks.Value)
                {
                    long b0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    Blocks.Apply(a, step);
                    blockApplyTicks += System.Diagnostics.Stopwatch.GetTimestamp() - b0;
                }
                Measure();
            }
            catch (Exception e) { Fail(e); }
            costTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        private static void ApplyTrack(Track t, float a)
        {
            if (t == null || t.Valid < 2 || t.LastStep != step || t.Anchor == null || t.SnapFrame == Time.frameCount) return;
            // Moved outside the physics step since the capture (screen wrap, black hole...): draw the true pose.
            if (t.Anchor.position != t.CurrPos || (t.Rotates && t.Anchor.rotation != t.CurrRot)) { t.Invalidate = true; MovedSkips++; return; }
            if (t.PrevPos == t.CurrPos && (!t.Rotates || t.PrevRot == t.CurrRot)) return;
            if (t.Guard != null && t.Guard.enabled && t.Guard.gameObject.activeInHierarchy) { GuardSkips++; return; }
            Visual[] visuals = t.Visuals;
            for (int i = 0; i < visuals.Length; i++)
                if (visuals[i].Node != null && visuals[i].Dynamic && ActivePhysicsBelow(visuals[i].Node)) { GuardSkips++; return; }
            Vector3 ip = Vector3.LerpUnclamped(t.PrevPos, t.CurrPos, a);
            Vector3 offset = ip - t.CurrPos;
            Quaternion delta = t.Rotates ? Quaternion.Slerp(t.PrevRot, t.CurrRot, a) * Quaternion.Inverse(t.CurrRot) : Quaternion.identity;
            for (int i = 0; i < visuals.Length; i++)
            {
                Visual v = visuals[i];
                Transform n = v.Node;
                if (n == null || !n.gameObject.activeSelf) continue;
                v.SavedPos = n.localPosition; v.SavedRot = n.localRotation;
                if (t.Rotates)
                {
                    n.SetPositionAndRotation(ip + delta * (n.position - t.CurrPos), delta * n.rotation);
                }
                else n.position = n.position + offset;
                v.WrittenPos = n.localPosition; v.WrittenRot = n.localRotation;
                applied.Add(v);
                anyApplied = true;
            }
        }

        private static void ApplyCamera(float a)
        {
            if (cam == null || camT == null || camValid < 2 || camLastStep != step) return;
            if (!Plugin.CameraWhileMouseCursor.Value && MouseCursorActive()) return;
            if (camT.localPosition != camCurr || cam.fieldOfView != fovCurr) { camValid = 0; return; }   // someone else moves it
            if (camPrev == camCurr && fovPrev == fovCurr) return;
            camSaved = camT.localPosition; fovSaved = cam.fieldOfView;
            camT.localPosition = Vector3.LerpUnclamped(camPrev, camCurr, a);
            cam.fieldOfView = Mathf.LerpUnclamped(fovPrev, fovCurr, a);
            camWritten = camT.localPosition; fovWritten = cam.fieldOfView;
            camApplied = true; anyApplied = true;
            ApplyMirrors();
        }

        // Treehouse mirror cameras copy the main camera in Update; give them the smoothed pose for this frame too.
        private static void ApplyMirrors()
        {
            if (mirrors == null)
            {
                mirrors = UnityEngine.Object.FindObjectsOfType<MirrorCamera>();
                mirrorCams = new Camera[mirrors.Length]; mirrorSavedPos = new Vector3[mirrors.Length]; mirrorSavedRot = new Quaternion[mirrors.Length];
                mirrorSavedFov = new float[mirrors.Length]; mirrorApplied = new bool[mirrors.Length];
                for (int i = 0; i < mirrors.Length; i++) mirrorCams[i] = mirrors[i] == null ? null : mirrors[i].GetComponent<Camera>();
            }
            for (int i = 0; i < mirrors.Length; i++)
            {
                MirrorCamera m = mirrors[i];
                if (m == null || mirrorCams[i] == null || !m.isActiveAndEnabled || m.CameraToMirror != cam) continue;
                Transform mt = mirrorCams[i].transform;
                mirrorSavedPos[i] = mt.position; mirrorSavedRot[i] = mt.rotation; mirrorSavedFov[i] = mirrorCams[i].fieldOfView;
                mt.SetPositionAndRotation(camT.position, camT.rotation);
                mirrorCams[i].fieldOfView = cam.fieldOfView;
                mirrorApplied[i] = true;
            }
        }

        // A cursor matters only while it follows the mouse AND is drawn (cursor sprites are disabled in the play phase).
        private static readonly List<Cursor> cursorKeys = new List<Cursor>(8);
        private static bool MouseCursorActive()
        {
            // The framework keeps the list of the game's cursors (no scene search, no allocation).
            CompUCH.Framework.Objects.Cursors.CopyTo(cursorKeys, false);
            for (int i = 0; i < cursorKeys.Count; i++)
            {
                Cursor c = cursorKeys[i];
                if (c == null || !c.isActiveAndEnabled) continue;
                if (followingMouse != null && !(bool)followingMouse.GetValue(c)) continue;
                Renderer[] renderers;
                if (!cursorRenderers.TryGetValue(c, out renderers)) { renderers = c.GetComponentsInChildren<Renderer>(true); cursorRenderers[c] = renderers; }
                for (int j = 0; j < renderers.Length; j++)
                    if (renderers[j] != null && renderers[j].enabled && renderers[j].isVisible) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- restore (right after rendering, and frame start)
        internal static void MarkApplied() { anyApplied = true; }

        // The restore right after rendering, timed into the mod cost.
        private static void TimedRestore()
        {
            if (!anyApplied) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            RestoreAll();
            long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            costTicks += dt; restoreTicks += dt;
        }

        internal static void RestoreAll()
        {
            if (!anyApplied) return;
            anyApplied = false;
            long b0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Blocks.Restore();
            blockRestoreTicks += System.Diagnostics.Stopwatch.GetTimestamp() - b0;
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                Visual v = applied[i];
                Transform n = v.Node;
                if (n == null) continue;
                if (n.localPosition == v.WrittenPos && n.localRotation == v.WrittenRot) { n.localPosition = v.SavedPos; n.localRotation = v.SavedRot; }
                else ForeignWrites++;
            }
            applied.Clear();
            if (camApplied)
            {
                camApplied = false;
                if (camT != null && cam != null)
                {
                    if (camT.localPosition == camWritten) camT.localPosition = camSaved; else ForeignWrites++;
                    if (cam.fieldOfView == fovWritten) cam.fieldOfView = fovSaved; else ForeignWrites++;
                }
                if (mirrors != null)
                    for (int i = 0; i < mirrors.Length; i++)
                    {
                        if (!mirrorApplied[i]) continue;
                        mirrorApplied[i] = false;
                        if (mirrorCams[i] == null) continue;
                        mirrorCams[i].transform.SetPositionAndRotation(mirrorSavedPos[i], mirrorSavedRot[i]);
                        mirrorCams[i].fieldOfView = mirrorSavedFov[i];
                    }
            }
        }

        // ---------------------------------------------------------------- metrics: how often the drawn picture moves
        private static void Measure()
        {
            frames++;
            Transform ct = camT;
            if (ct == null && ZoomCamera.CurrentZoomCamera != null) ct = ZoomCamera.CurrentZoomCamera.transform;
            if (ct != null)
            {
                Vector3 p = ct.position;
                if (p != lastCamRendered) camChanges++;
                lastCamRendered = p;
            }
            List<Character> all = Character.AllCharacters;
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                {
                    Character c = all[i];
                    if (c == null || !c.isActiveAndEnabled || c.LocalPlayer == null) continue;
                    Track t;
                    Transform n = chars.TryGetValue(c, out t) && t != null && t.Visuals.Length > 0 ? t.Visuals[0].Node : c.transform;
                    if (n == null) break;
                    Vector3 p = n.position;
                    if (p != lastCharRendered) charChanges++;
                    lastCharRendered = p;
                    break;
                }
            float now = Time.unscaledTime;
            if (now - windowStart >= 1f)
            {
                float span = now - windowStart;
                CamUpdatesPerSec = camChanges / span; CharUpdatesPerSec = charChanges / span;
                double us = 1000000.0 / System.Diagnostics.Stopwatch.Frequency;
                int steps = step - windowStartStep;
                CostMicrosPerFrame = frames == 0 ? 0f : (float)(costTicks * us / frames);
                RestoreMicrosPerFrame = frames == 0 ? 0f : (float)(restoreTicks * us / frames);
                BlockApplyMicrosPerFrame = frames == 0 ? 0f : (float)(blockApplyTicks * us / frames);
                BlockRestoreMicrosPerFrame = frames == 0 ? 0f : (float)(blockRestoreTicks * us / frames);
                BlockCaptureMicrosPerStep = steps <= 0 ? 0f : (float)(blockCaptureTicks * us / steps);
                camChanges = 0; charChanges = 0; frames = 0; costTicks = 0; windowStart = now;
                restoreTicks = 0; blockApplyTicks = 0; blockRestoreTicks = 0; blockCaptureTicks = 0; windowStartStep = step;
            }
        }

        internal static string Status()
        {
            return "camUpdates/s=" + CamUpdatesPerSec.ToString("0") + " charUpdates/s=" + CharUpdatesPerSec.ToString("0") + " cost=" + CostMicrosPerFrame.ToString("0.0") +
                "us/frame chars=" + chars.Count + " shots=" + shots.Count + " blocks=" + Blocks.Tracked + " movingBlocks=" + Blocks.Moving + " foreign=" + ForeignWrites + " guardSkips=" + GuardSkips + " movedSkips=" + MovedSkips + " failures=" + Failures +
                " | restore=" + RestoreMicrosPerFrame.ToString("0.0") + "us/frame blockCapture=" + BlockCaptureMicrosPerStep.ToString("0.0") + "us/step blockApply=" +
                BlockApplyMicrosPerFrame.ToString("0.0") + "us/frame blockRestore=" + BlockRestoreMicrosPerFrame.ToString("0.0") + "us/frame blocksDropped=" + Blocks.Dropped +
                " | " + Responsive.Status();
        }
    }
}
