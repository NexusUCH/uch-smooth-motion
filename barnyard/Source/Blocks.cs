using System;
using System.Collections.Generic;
using UnityEngine;

namespace UCHSmoothMotion
{
    // Moving/rotating blocks. Anchors are the blocks' kinematic bodies (movers, rotators, Ferris wheel pivots, saw
    // arms) plus each Ferris wheel's collider-free SpinnerNew. Only collider-free child visuals of an anchor are written,
    // only for anchors that moved in the last physics step, only while visible, and only in the PLAY phase (held
    // pieces in the build phase snap to the grid on purpose). Kept cheap: no world-space reads per visual.
    internal static class Blocks
    {
        private sealed class Anchor
        {
            internal Transform Node;
            internal bool LocalRotation;        // Ferris wheel spinner: the node itself is the visual
            internal Transform[] Visuals;
            internal Vector3[] SavedPos;
            internal Quaternion[] SavedRot;
            internal Renderer Probe;
            internal Vector3 PrevPos, CurrPos;
            internal Quaternion PrevRot, CurrRot;
            internal int Valid, LastStep;
            internal bool Turning, RotationWritten;  // Turning: rotated in the last step; else the cheap slide path
            internal Matrix4x4 InverseLinear;        // world -> anchor-local vectors, valid for InverseRot
            internal Quaternion InverseRot;
            internal bool InverseValid;
        }

        private static readonly List<Anchor> anchors = new List<Anchor>(256);
        private static readonly List<Anchor> moving = new List<Anchor>(256);
        private static readonly List<Anchor> applied = new List<Anchor>(256);
        private static readonly HashSet<Placeable> seen = new HashSet<Placeable>();
        // A node may belong to one anchor only. A Ferris wheel's parts and attached blocks are reachable from several
        // blocks; registering them twice saved an already-moved pose and made decorations drift (1.0.0 test bug).
        private static readonly HashSet<Transform> claimed = new HashSet<Transform>();
        private static readonly List<Rigidbody2D> scratchBodies = new List<Rigidbody2D>(8);
        private static readonly List<Transform> scratchVisuals = new List<Transform>(8);
        private static int lastScanStep = -100000;
        private static bool wasPlaying;
        internal static int Tracked { get { return anchors.Count; } }
        internal static int Moving { get { return moving.Count; } }

        internal static void Clear()
        {
            Restore();
            anchors.Clear(); moving.Clear(); seen.Clear(); claimed.Clear(); lastScanStep = -100000; wasPlaying = false;
        }

        private static bool Playing()
        {
            LobbyManager lobby = LobbyManager.instance;
            GameControl gc = lobby == null ? null : lobby.CurrentGameController;
            return gc != null && gc.Phase == GameControl.GamePhase.PLAY;
        }

        // Once per physics step.
        internal static void Capture(int step)
        {
            moving.Clear();
            bool playing = Playing();
            if (!playing) { wasPlaying = false; return; }
            if (!wasPlaying)
            {
                // Attachments can change in the build phase: rebuild everything at each play start.
                Restore(); anchors.Clear(); seen.Clear(); claimed.Clear();
                Scan(); lastScanStep = step;
            }
            else if (step - lastScanStep >= 120) { Scan(); lastScanStep = step; }
            wasPlaying = true;
            Validate();
            for (int i = anchors.Count - 1; i >= 0; i--)
            {
                Anchor a = anchors[i];
                if (a.Node == null) { anchors.RemoveAt(i); continue; }
                if (!a.Node.gameObject.activeInHierarchy) { a.Valid = 0; continue; }
                Vector3 p; Quaternion r;
                if (a.LocalRotation) { p = Vector3.zero; r = a.Node.localRotation; }
                else { p = a.Node.position; r = a.Node.rotation; }
                if (a.Valid == 0 || a.LastStep != step - 1) { a.PrevPos = p; a.CurrPos = p; a.PrevRot = r; a.CurrRot = r; a.Valid = 1; }
                else
                {
                    a.PrevPos = a.CurrPos; a.PrevRot = a.CurrRot; a.CurrPos = p; a.CurrRot = r; a.Valid = 2;
                    float moved = (p - a.PrevPos).sqrMagnitude, turned = Quaternion.Angle(a.PrevRot, r);
                    if (moved > 4f || turned > 45f) { a.PrevPos = p; a.PrevRot = r; a.Valid = 1; }
                    // Under ~0.5 px per step the in-between pose is invisible: skip it.
                    else if (moved > 0.0001f || turned > 0.25f) { a.Turning = turned > 0.0001f; moving.Add(a); }
                }
                a.LastStep = step;
            }
        }

        // Re-check a few anchors per step: a visual that gained a collider/body below it (e.g. something attached at
        // runtime) must never be moved again, so its anchor is dropped.
        private static int validateCursor;
        internal static long Dropped;
        private static void Validate()
        {
            int n = Math.Min(16, anchors.Count);
            for (int k = 0; k < n; k++)
            {
                if (validateCursor >= anchors.Count) validateCursor = 0;
                Anchor a = anchors[validateCursor];
                bool ok = a.Node != null;
                if (ok && !a.LocalRotation)
                    for (int j = 0; j < a.Visuals.Length && ok; j++) ok = a.Visuals[j] != null && Interp.PhysicsFree(a.Visuals[j]);
                else if (ok) ok = Interp.PhysicsFree(a.Node);
                if (!ok) { anchors.RemoveAt(validateCursor); Dropped++; continue; }
                validateCursor++;
            }
        }

        private static void Scan()
        {
            List<Placeable> all = Placeable.AllPlaceables;
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                Placeable p = all[i];
                if (p == null || seen.Contains(p)) continue;
                seen.Add(p);
                ActiveBlock block = p as ActiveBlock;
                if (block == null) continue;
                Add(block);
            }
        }

        private static void Add(ActiveBlock block)
        {
            Transform exclude1 = null, exclude2 = null;
            HorizontalMovingPlatform hmp = block as HorizontalMovingPlatform;
            if (hmp != null) exclude1 = hmp.LineHolder;
            RotateBlock rot = block as RotateBlock;
            if (rot != null) exclude2 = rot.counterRotateHolder;
            FerrisWheel ferris = block as FerrisWheel;
            if (ferris != null && ferris.SpinnerNew != null && !claimed.Contains(ferris.SpinnerNew) && Interp.PhysicsFree(ferris.SpinnerNew))
            {
                Anchor spinner = Make(ferris.SpinnerNew, true, null, null);
                if (spinner != null) Claim(spinner);
            }
            block.GetComponentsInChildren(true, scratchBodies);
            for (int i = 0; i < scratchBodies.Count; i++)
            {
                Rigidbody2D rb = scratchBodies[i];
                if (rb == null || rb.bodyType != RigidbodyType2D.Kinematic) continue;
                Transform node = rb.transform;
                if (claimed.Contains(node)) continue;
                if (node.GetComponent<Renderer>() != null) continue;    // sprite on the physics node: leave the whole anchor
                Anchor a = Make(node, false, exclude1, exclude2);
                if (a != null) Claim(a);
            }
        }

        private static void Claim(Anchor a)
        {
            claimed.Add(a.Node);
            for (int i = 0; i < a.Visuals.Length; i++) claimed.Add(a.Visuals[i]);
            anchors.Add(a);
        }

        private static Anchor Make(Transform node, bool localRotation, Transform exclude1, Transform exclude2)
        {
            scratchVisuals.Clear();
            Renderer probe = null;
            if (localRotation)
            {
                probe = node.GetComponentInChildren<Renderer>(true);
                if (probe == null) return null;
            }
            else
            {
                for (int i = 0; i < node.childCount; i++)
                {
                    Transform child = node.GetChild(i);
                    if (child == exclude1 || child == exclude2 || claimed.Contains(child) || !Interp.PhysicsFree(child)) continue;
                    Renderer r = child.GetComponentInChildren<Renderer>(true);
                    if (r == null) continue;
                    scratchVisuals.Add(child);
                    if (probe == null) probe = r;
                }
                if (scratchVisuals.Count == 0) return null;
            }
            Anchor a = new Anchor();
            a.Node = node; a.LocalRotation = localRotation; a.Probe = probe;
            a.Visuals = localRotation ? new Transform[] { node } : scratchVisuals.ToArray();
            a.SavedPos = new Vector3[a.Visuals.Length]; a.SavedRot = new Quaternion[a.Visuals.Length];
            return a;
        }

        // Once per rendered frame (inside the render window).
        internal static void Apply(float alpha, int step)
        {
            for (int i = 0; i < moving.Count; i++)
            {
                Anchor a = moving[i];
                if (a.Node == null || a.Valid < 2 || a.LastStep != step) continue;
                if (a.Probe != null && !a.Probe.isVisible) continue;
                if (a.LocalRotation)
                {
                    Quaternion now = a.Node.localRotation;
                    if (now != a.CurrRot) { a.Valid = 0; continue; }
                    a.SavedRot[0] = now;
                    a.Node.localRotation = Quaternion.Slerp(a.PrevRot, a.CurrRot, alpha);
                    applied.Add(a);
                    continue;
                }
                if (a.Node.position != a.CurrPos) { a.Valid = 0; continue; }   // reset/moved since capture
                Transform[] v = a.Visuals;
                if (!a.Turning)
                {
                    // Slide only: one cached world->local matrix and one position write per visual.
                    if (!a.InverseValid || a.InverseRot != a.CurrRot) { a.InverseLinear = a.Node.localToWorldMatrix.inverse; a.InverseRot = a.CurrRot; a.InverseValid = true; }
                    Vector3 dl = a.InverseLinear.MultiplyVector(Vector3.LerpUnclamped(a.PrevPos, a.CurrPos, alpha) - a.CurrPos);
                    for (int j = 0; j < v.Length; j++)
                    {
                        Transform n = v[j];
                        if (n == null) continue;
                        Vector3 lp = n.localPosition;
                        a.SavedPos[j] = lp;
                        n.localPosition = lp + dl;
                    }
                    a.RotationWritten = false;
                    applied.Add(a);
                    continue;
                }
                if (a.Node.rotation != a.CurrRot) { a.Valid = 0; continue; }
                // Local-space delta that moves the visual like the anchor would move from its true to its in-between pose.
                Matrix4x4 m = a.Node.localToWorldMatrix;
                Quaternion turn = Quaternion.Slerp(a.PrevRot, a.CurrRot, alpha) * Quaternion.Inverse(a.CurrRot);
                Matrix4x4 delta = Matrix4x4.TRS(Vector3.LerpUnclamped(a.PrevPos, a.CurrPos, alpha), turn, Vector3.one) * Matrix4x4.Translate(-a.CurrPos);
                Matrix4x4 k = m.inverse * delta * m;
                float sign = (m.m00 * m.m11 - m.m01 * m.m10) < 0f ? -1f : 1f;
                float angle; Vector3 axis;
                turn.ToAngleAxis(out angle, out axis);
                Quaternion localTurn = Quaternion.AngleAxis(angle * sign * (axis.z < 0f ? -1f : 1f), Vector3.forward);
                a.RotationWritten = true;
                for (int j = 0; j < v.Length; j++)
                {
                    Transform n = v[j];
                    if (n == null) continue;
                    Vector3 lp = n.localPosition; Quaternion lr = n.localRotation;
                    a.SavedPos[j] = lp; a.SavedRot[j] = lr;
                    n.localPosition = k.MultiplyPoint3x4(lp);
                    n.localRotation = localTurn * lr;
                }
                applied.Add(a);
            }
            if (applied.Count != 0) Interp.MarkApplied();
        }

        // Reverse order: even an accidental second write to a node unwinds back to the true value.
        internal static void Restore()
        {
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                Anchor a = applied[i];
                Transform[] v = a.Visuals;
                if (a.LocalRotation) { if (v[0] != null) v[0].localRotation = a.SavedRot[0]; continue; }
                for (int j = v.Length - 1; j >= 0; j--)
                {
                    if (v[j] == null) continue;
                    v[j].localPosition = a.SavedPos[j];
                    if (a.RotationWritten) v[j].localRotation = a.SavedRot[j];
                }
            }
            applied.Clear();
        }
    }
}
