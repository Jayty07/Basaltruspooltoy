// Basaultus Pooltoy - smooth slow-walk animation. Part of BasaultusBuilder (see BasaultusSetup.cs).
//
// The restriction slows walking by switching locomotion on and off many times a second (VRChat has no avatar-side walk
// speed). VRChat's walk/run blend trees read VelocityX / VelocityZ, which drop to 0 on every "off" pulse, so the legs
// snapped between walking and standing: the jitter. This makes a copy of the Base (locomotion) controller whose blend
// trees read smoothed copies instead (BAS_VelX / BAS_VelZ / BAS_VelMag), computed in the same controller with the usual
// animated-parameter damping trick (each frame: value = keep x value + take x target, keep + take = 1). The pulses average out, so the legs
// walk steadily at the slower average speed. Remote players run the same layer on the synced values, so they see it too.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string LocoSourceKey = "basaultus-loco-source:";
        const string DefaultLocoName = "vrc_AvatarV3LocomotionLayer";
        static readonly (string raw, string smooth, float lo, float hi)[] LocoParams =
        {
            ("VelocityX", "BAS_VelX", -10f, 10f), ("VelocityZ", "BAS_VelZ", -10f, 10f), ("VelocityMagnitude", "BAS_VelMag", 0f, 14f),
        };

        static void BuildSmoothLocomotion(VRCAvatarDescriptor desc, Options o)
        {
            Step("smooth locomotion (Base layer copy)");
            var layers = desc.baseAnimationLayers;
            int idx = layers == null ? -1 : Array.FindIndex(layers, l => l.type == VRCAvatarDescriptor.AnimLayerType.Base);
            if (idx < 0) { Debug.LogWarning("[Basaultus] No Base layer slot on the descriptor: walk smoothing skipped."); return; }
            string gen = Folder("Generated");
            string copyPath = gen + "/BAS_Locomotion.controller";

            // source: the avatar's own Base controller, or VRChat's default; if it's already our copy, the one it was made from
            string src = null;
            var cur = layers[idx].isDefault ? null : layers[idx].animatorController as AnimatorController;
            if (cur != null)
            {
                string cp = AssetDatabase.GetAssetPath(cur);
                if (cp == copyPath)
                {
                    var imp = AssetImporter.GetAtPath(copyPath);
                    if (imp != null && imp.userData.StartsWith(LocoSourceKey)) src = imp.userData.Substring(LocoSourceKey.Length);
                }
                else src = cp;
            }
            if (string.IsNullOrEmpty(src) || AssetDatabase.LoadAssetAtPath<AnimatorController>(src) == null)
            {
                src = AssetDatabase.FindAssets(DefaultLocoName + " t:AnimatorController").Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == DefaultLocoName);
                if (src == null) { Debug.LogWarning("[Basaultus] Couldn't find VRChat's default locomotion controller: walk smoothing skipped."); return; }
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(copyPath) != null) AssetDatabase.DeleteAsset(copyPath);
            if (!AssetDatabase.CopyAsset(src, copyPath)) { Debug.LogWarning("[Basaultus] Couldn't copy " + src + ": walk smoothing skipped."); return; }
            AssetDatabase.ImportAsset(copyPath);
            var imp2 = AssetImporter.GetAtPath(copyPath);
            if (imp2 != null) { imp2.userData = LocoSourceKey + src; imp2.SaveAndReimport(); }
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(copyPath);
            if (ctrl == null) return;

            // 1) every blend tree / state speed that reads the raw velocity reads the smoothed copy instead
            var map = LocoParams.ToDictionary(p => p.raw, p => p.smooth);
            int changed = 0;
            foreach (var layer in ctrl.layers) changed += RetargetMachine(layer.stateMachine, map, copyPath);
            if (changed == 0)
            {
                Debug.LogWarning("[Basaultus] The Base controller doesn't use VelocityX/Z: walk smoothing has nothing to do.");
                RemoveSmoothLocomotion(desc);                 // point the descriptor back at the source before the copy goes
                AssetDatabase.DeleteAsset(copyPath);
                return;
            }

            // 2) the damping layer. Per frame: value = keep x value + take x target, with keep + take = 1 exactly (the standard
            //    animated-parameter smoothing, which Unity blends the same way whatever the write-defaults setting).
            //    Animated parameters are read from the previous frame, which is what makes "value from itself" work.
            float tau = Mathf.Clamp(o.walkSmoothing, 0.03f, 1f);
            float take = Mathf.Clamp(1f - Mathf.Exp(-(1f / 72f) / tau), 0.01f, 1f);   // per frame at a typical VR frame rate
            void AddFloat(string n, float def)
            {
                var ps = ctrl.parameters;
                int i = Array.FindIndex(ps, q => q.name == n);
                if (i >= 0) { ps[i].type = AnimatorControllerParameterType.Float; ps[i].defaultFloat = def; ctrl.parameters = ps; return; }
                ctrl.AddParameter(new AnimatorControllerParameter { name = n, type = AnimatorControllerParameterType.Float, defaultFloat = def });
            }
            AddFloat("BAS_LocoKeep", 1f - take); AddFloat("BAS_LocoTake", take); AddFloat("BAS_One", 1f);
            if (!ctrl.parameters.Any(q => q.name == P_SlowWalk))
                ctrl.AddParameter(new AnimatorControllerParameter { name = P_SlowWalk, type = AnimatorControllerParameterType.Bool, defaultBool = false });
            foreach (var p in LocoParams) { if (!ctrl.parameters.Any(q => q.name == p.raw)) AddFloat(p.raw, 0f); AddFloat(p.smooth, 0f); }

            BlendTree Map(string name, string input, float x0, float x1, string output, float y0, float y1)
            {
                var t = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = input, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(t, ctrl);
                t.AddChild(Clip($"BAS_Loco_{output}_{y0:0.###}", ("", typeof(Animator), output, y0)), x0);
                t.AddChild(Clip($"BAS_Loco_{output}_{y1:0.###}", ("", typeof(Animator), output, y1)), x1);
                return t;
            }
            // two states: Follow (no smoothing: the copies just follow the real speed) and Smooth (only while the restriction
            // pulses walking, flagged by BAS_SlowWalk from the FX layer). So normal walking starts and stops instantly.
            var smooth = new List<ChildMotion>(); var follow = new List<ChildMotion>();
            foreach (var p in LocoParams)
            {
                var takeTree = Map($"BAS {p.smooth} take", p.raw, p.lo, p.hi, p.smooth, p.lo, p.hi);
                smooth.Add(new ChildMotion { motion = Map($"BAS {p.smooth} keep", p.smooth, p.lo, p.hi, p.smooth, p.lo, p.hi), directBlendParameter = "BAS_LocoKeep", timeScale = 1f });
                smooth.Add(new ChildMotion { motion = takeTree, directBlendParameter = "BAS_LocoTake", timeScale = 1f });
                follow.Add(new ChildMotion { motion = takeTree, directBlendParameter = "BAS_One", timeScale = 1f });
            }
            BlendTree Direct(string name, List<ChildMotion> kids)
            {
                var t = new BlendTree { name = name, blendType = BlendTreeType.Direct, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(t, ctrl);
                t.children = kids.ToArray();
                return t;
            }
            var sm = new AnimatorStateMachine { name = "BAS Velocity Smoothing", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ctrl);
            var sFollow = sm.AddState("Follow", new Vector3(300, 0, 0)); sFollow.motion = Direct("BAS Velocity Follow", follow); sFollow.writeDefaultValues = false;
            var sSmooth = sm.AddState("Smooth (slowed)", new Vector3(300, 120, 0)); sSmooth.motion = Direct("BAS Velocity Smoothing", smooth); sSmooth.writeDefaultValues = false;
            sm.defaultState = sFollow;
            foreach (var (from, to, cond) in new[] { (sFollow, sSmooth, AnimatorConditionMode.If), (sSmooth, sFollow, AnimatorConditionMode.IfNot) })
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false; t.duration = 0f; t.hasFixedDuration = true;
                t.AddCondition(cond, 0f, P_SlowWalk);
            }
            // the mask is essential: on a humanoid, a layer without one takes over the whole body, and with no muscle curves of
            // its own it would hold the model's rest pose (legs pushed back). With every body part masked out it only sets parameters.
            ctrl.AddLayer(new AnimatorControllerLayer { name = "BAS Velocity Smoothing", defaultWeight = 1f, stateMachine = sm, avatarMask = EmptyMask() });
            EditorUtility.SetDirty(ctrl);

            Undo.RecordObject(desc, "Base layer");
            layers[idx].isDefault = false; layers[idx].isEnabled = true; layers[idx].animatorController = ctrl;
            desc.baseAnimationLayers = layers;
            desc.customizeAnimationLayers = true;
            EditorUtility.SetDirty(desc);
            Step($"smooth locomotion: {changed} blend inputs retargeted, smoothing {Mathf.Clamp(o.walkSmoothing, 0.03f, 1f):0.00} s");
        }

        static void AddParamLayer(AnimatorController ctrl, string name, Motion m)
        {
            var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ctrl);
            var st = sm.AddState("Run", new Vector3(300, 100, 0));
            st.motion = m; st.writeDefaultValues = false;
            sm.defaultState = st;
            ctrl.AddLayer(new AnimatorControllerLayer { name = name, defaultWeight = 1f, stateMachine = sm, avatarMask = EmptyMask() });   // body masked out: parameters only
        }

        // turning the option off puts the avatar's own Base controller (or VRChat's default) back
        static void RemoveSmoothLocomotion(VRCAvatarDescriptor desc)
        {
            var layers = desc.baseAnimationLayers;
            int idx = layers == null ? -1 : Array.FindIndex(layers, l => l.type == VRCAvatarDescriptor.AnimLayerType.Base);
            if (idx < 0 || layers[idx].animatorController == null) return;
            string copyPath = Folder("Generated") + "/BAS_Locomotion.controller";
            if (AssetDatabase.GetAssetPath(layers[idx].animatorController) != copyPath) return;
            var imp = AssetImporter.GetAtPath(copyPath);
            string src = imp != null && imp.userData.StartsWith(LocoSourceKey) ? imp.userData.Substring(LocoSourceKey.Length) : null;
            var orig = src != null ? AssetDatabase.LoadAssetAtPath<AnimatorController>(src) : null;
            Undo.RecordObject(desc, "Base layer");
            bool isDefaultSrc = orig == null || System.IO.Path.GetFileNameWithoutExtension(src) == DefaultLocoName;
            layers[idx].animatorController = isDefaultSrc ? null : orig;
            layers[idx].isDefault = isDefaultSrc;
            desc.baseAnimationLayers = layers;
            EditorUtility.SetDirty(desc);
        }

        // a mask with nothing in it, so the parameter-only layer can't touch the pose
        static AvatarMask EmptyMask()
        {
            string path = Folder("Generated") + "/BAS_EmptyMask.mask";
            var m = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (m == null) { m = new AvatarMask(); AssetDatabase.CreateAsset(m, path); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            m.transformCount = 0;
            EditorUtility.SetDirty(m);
            return m;
        }

        static int RetargetMachine(AnimatorStateMachine sm, Dictionary<string, string> map, string assetPath)
        {
            int n = 0;
            foreach (var cs in sm.states)
            {
                var st = cs.state;
                if (st.speedParameterActive && map.TryGetValue(st.speedParameter ?? "", out var sp)) { st.speedParameter = sp; n++; }
                if (st.timeParameterActive && map.TryGetValue(st.timeParameter ?? "", out var tp)) { st.timeParameter = tp; n++; }
                if (st.motion is BlendTree bt) { var nb = RetargetTree(bt, map, assetPath, ref n); if (nb != bt) st.motion = nb; }
            }
            foreach (var c in sm.stateMachines) n += RetargetMachine(c.stateMachine, map, assetPath);
            return n;
        }

        static BlendTree CloneTree(BlendTree src, string assetPath)
        {
            var bt = new BlendTree
            {
                name = src.name, hideFlags = HideFlags.HideInHierarchy,
                blendType = src.blendType, blendParameter = src.blendParameter, blendParameterY = src.blendParameterY,
                useAutomaticThresholds = false, minThreshold = src.minThreshold, maxThreshold = src.maxThreshold,
            };
            AssetDatabase.AddObjectToAsset(bt, assetPath);
            var ch = src.children;
            for (int i = 0; i < ch.Length; i++)
                if (ch[i].motion is BlendTree sub) ch[i].motion = CloneTree(sub, assetPath);   // clips stay shared
            bt.children = ch;                                    // thresholds, positions, speeds, mirror, direct weights
            bt.useAutomaticThresholds = src.useAutomaticThresholds;
            return bt;
        }

        static BlendTree RetargetTree(BlendTree bt, Dictionary<string, string> map, string assetPath, ref int n)
        {
            if (AssetDatabase.GetAssetPath(bt) != assetPath)
            {
                // a blend tree saved outside the controller (VRChat's walk/run trees are separate files in the SDK): work on our
                // own copy. Built field by field: Object.Instantiate on a saved BlendTree trips a Unity assertion.
                bt = CloneTree(bt, assetPath);
            }
            if (map.TryGetValue(bt.blendParameter ?? "", out var a)) { bt.blendParameter = a; n++; }
            if (map.TryGetValue(bt.blendParameterY ?? "", out var b)) { bt.blendParameterY = b; n++; }
            var ch = bt.children;
            for (int i = 0; i < ch.Length; i++)
            {
                if (map.TryGetValue(ch[i].directBlendParameter ?? "", out var d)) { ch[i].directBlendParameter = d; n++; }
                if (ch[i].motion is BlendTree sub) ch[i].motion = RetargetTree(sub, map, assetPath, ref n);
            }
            bt.children = ch;
            EditorUtility.SetDirty(bt);
            return bt;
        }
    }
}
