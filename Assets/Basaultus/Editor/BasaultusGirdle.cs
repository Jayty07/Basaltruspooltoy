// Basaultus pooltoy - what the arm binder hangs on.
//
// The binder is one sleeve round both arms, so it only fits while both arms sit exactly in the pose it was modelled on. Shoulders, elbows and hands
// that keep following the wearer one by one pull it out of shape. So while it's on, both visible arms from the shoulder down and the sleeve are one
// solid piece that hangs on the "girdle", a point between the shoulders. Only the girdle moves, and only a little: it follows the wearer's own hands
// (struggling) and lags behind the body (sway).
//
// VRChat:   the girdle carries the visible shoulders all the time (they simply follow the real ones). With the binder on, their constraints hold the
//           binder pose, a position constraint takes a few percent of the hands' movement, and a PhysBone swings it by up to 5 degrees.
// Resonite: the real arms keep their IK. A second set of arm bones stands ready in the binder pose, and every mesh on the arms is switched over to
//           it while the binder is on (BasaultusResoniteBody.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string PosePrefix = "BAS_Pose_";               // Resonite: the second arm bones, in the binder pose
        const float StruggleShare = 0.07f;                   // VRChat: this much of how his hands move
        const float SwayDegrees = 5f;

        class Girdle
        {
            public Transform chest, move, hold;              // move = shifted by the hands; hold = swings, and carries shoulders and sleeve
            public Transform[] shoulders = new Transform[2]; // the model's own: left, right
            public VRCPositionConstraint struggle; public VRCPhysBone sway; public Vector3 struggleRest;
        }
        static Girdle girdleNow;

        // the point between the shoulder joints, under the bone both shoulders hang on
        static Girdle NewGirdle(Animator anim)
        {
            var ua = new[] { HumanBone(anim, HumanBodyBones.LeftUpperArm), HumanBone(anim, HumanBodyBones.RightUpperArm) };
            if (ua.Any(t => t == null || t.parent == null)) return null;
            var sh = ua.Select(t => t.parent).ToArray();
            if (sh[0] == sh[1] || sh[0].parent == null || sh[0].parent != sh[1].parent) return null;
            var g = new Girdle { chest = sh[0].parent, shoulders = sh };
            Transform Node(string n, Transform parent)
            {
                var t = new GameObject(Prefix + n).transform; Undo.RegisterCreatedObjectUndo(t.gameObject, "Girdle");
                t.SetParent(parent, false); t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one; return t;
            }
            g.move = Node("Girdle", g.chest); g.move.position = (ua[0].position + ua[1].position) * 0.5f;
            g.hold = Node("GirdleSway", g.move);
            return g;
        }

        // VRChat: the visible arms, shoulders included. Without collar bones in the rig only the arms, as before (then there's no binder)
        static void ArmProxies(Animator anim, HashSet<Transform> bones, Dictionary<Transform, Transform> map, Vector3 up, float lower)
        {
            var g = girdleNow = NewGirdle(anim);
            if (g == null) { ProxyChain(anim, HumanBodyBones.LeftUpperArm, bones, map, up, lower); ProxyChain(anim, HumanBodyBones.RightUpperArm, bones, map, up, lower); return; }
            for (int i = 0; i < 2; i++)
            {
                var src = g.shoulders[i];
                var p = CloneRecursive(src, g.hold, bones, map);
                p.localPosition = g.hold.InverseTransformPoint(src.position);                         // the girdle isn't where the chest bone is
                p.GetComponent<VRCRotationConstraint>().RotationAtRest = src.localEulerAngles;        // as modelled: the sleeve was made round this
                var ua = HumanBone(anim, i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                ArmRest(anim, ua, i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, map[ua], up, lower);
            }
        }

        // the parts that move it, switched on by the binder's own layer
        static void BuildGirdleMotion(Animator anim, Transform root, Transform sys, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var g = girdleNow; if (g == null) return;
            var c = g.struggle = Undo.AddComponent<VRCPositionConstraint>(g.move.gameObject);
            foreach (var hb in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                if (HumanBone(anim, hb) is Transform h && h != null) c.Sources.Add(new VRCConstraintSource { SourceTransform = h, Weight = 0.5f });
            c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true;
            c.PositionAtRest = g.move.localPosition; c.PositionOffset = Vector3.zero;
            c.GlobalWeight = 0f; c.IsActive = true; c.Locked = true;
            // with his hands where they usually are, in front of the hips, the arms sit where they were modelled
            var usual = g.chest.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, new Vector3(0f, 125f, 30f)));
            g.struggleRest = (g.move.localPosition - StruggleShare * usual) / (1f - StruggleShare);

            var tip = new GameObject(Prefix + "GirdleTip").transform; Undo.RegisterCreatedObjectUndo(tip.gameObject, "Girdle tip");
            tip.SetParent(g.hold, false); tip.position = ModelPoint(root, right, up, fwd, s, xs, new Vector3(0f, BinderHandAimL.y, BinderHandAimL.z));
            var pb = g.sway = NewPhysBone(sys, g.hold);
            pb.ignoreTransforms = g.hold.Cast<Transform>().Where(t => t != tip).ToList();
            pb.pull = 0.4f; pb.spring = 0.5f; pb.stiffness = 0.25f; pb.gravity = 0f; pb.gravityFalloff = 1f;
            pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.35f;
            pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = SwayDegrees; pb.radius = 0f;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False; pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False; pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            pb.maxStretch = 0f; pb.maxSquish = 0f; pb.resetWhenDisabled = true; pb.enabled = false;
        }

        // Resonite: the girdle sits at the end of two slots that repeat where his hands are (seen from the hips), shrunk to StruggleGain, so moving a
        // hand by 10 cm shifts it by 1.2 cm. BAS_Sway next to it swings like a stiff spring and the girdle copies its turn.
        const float StruggleGain = 0.12f;
        static void BuildResoniteGirdle(Animator anim, Transform root, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Vector3 handL, Vector3 handR)
        {
            var g = girdleNow = NewGirdle(anim); var hips = HumanBone(anim, HumanBodyBones.Hips); if (g == null || hips == null) { girdleNow = null; return; }
            Transform Node(string n, Transform parent) { var t = new GameObject(Prefix + n).transform; Undo.RegisterCreatedObjectUndo(t.gameObject, "Girdle"); t.SetParent(parent, false); return t; }
            var at = g.move.position; var turn = g.move.rotation;
            var k = Node("Struggle", g.chest); k.rotation = hips.rotation;
            k.localScale = Vector3.one * (StruggleGain * hips.lossyScale.x / Mathf.Max(g.chest.lossyScale.x, 1e-9f));
            var a = Node("StruggleL", k); a.localPosition = hips.InverseTransformPoint(handL);
            var b = Node("StruggleR", a); b.localPosition = hips.InverseTransformPoint(handR);
            k.position += at - b.position;
            g.move.SetParent(b, false); g.move.position = at; g.move.rotation = turn; g.move.localScale = Vector3.one / k.localScale.x;
            UnityEngine.Object.DestroyImmediate(g.hold.gameObject); g.hold = g.move;
            var sway = Node("Sway", b); sway.position = at; sway.rotation = turn; sway.localScale = g.move.localScale;
            var tip = Node("Sway_Tip", sway); tip.position = ModelPoint(root, right, up, fwd, s, xs, new Vector3(0f, BinderHandAimL.y, BinderHandAimL.z));
        }

        // Resonite: once everything on the arms is built, the second set of bones. Whatever a mesh uses below the shoulders gets its twin.
        static int BuildBinderPose(Transform root, RestraintRig rig)
        {
            var g = girdleNow; if (g == null || rig?.L == null || rig.R == null) return 0;
            var twins = new Dictionary<Transform, Transform>();
            Transform Twin(Transform t)
            {
                if (twins.TryGetValue(t, out var have)) return have;
                bool shoulder = g.shoulders.Contains(t); var parent = shoulder ? g.hold : Twin(t.parent);
                var n = new GameObject(PosePrefix + t.name).transform; Undo.RegisterCreatedObjectUndo(n.gameObject, "Binder pose");
                n.SetParent(parent, false); n.localScale = t.localScale; n.localRotation = t.localRotation; n.localPosition = t.localPosition;
                if (shoulder) { n.position = t.position; n.rotation = t.rotation; }
                foreach (var side in new[] { rig.L, rig.R })
                    if (t == side.ua) n.rotation = side.Ru * t.rotation; else if (t == side.fa) n.rotation = side.R * t.rotation;
                return twins[t] = n;
            }
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in r.bones)
                    if (b != null && g.shoulders.Any(q => b == q || b.IsChildOf(q))) Twin(b);
            return twins.Count;
        }
    }
}
