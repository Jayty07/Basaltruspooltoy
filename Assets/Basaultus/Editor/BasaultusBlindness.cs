// Basaultus Pooltoy - "Blindness" (local only, menu toggle, off by default).
// Part of BasaultusBuilder (see BasaultusSetup.cs).
//
// You see nothing except:
//   - touch vision: the world within reach of your hands (a sphere on each visible hand shows the scene near it), and a
//     short range all round your body (spheres laid along the body regions, so anything touching you shows);
//   - sound waves: rings from other players' heads, bodies, hands and feet within VRChat's 3 m contact range ("BasBlindO"),
//     sent only while that kind of body part moves faster than a threshold (contact Sender Velocity, one receiver per part),
//     and rings from your own head while you talk (the built-in Voice parameter).
// Everything here has its own receivers and parameters and only feeds the blindness overlay: the touch squish keeps its own
// receivers (BasSq*) on the body, and neither affects the other. The whole rig sits on one object that's
// enabled only for the wearer while the toggle is on, so its contacts and depth light cost nothing otherwise.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        static readonly string[] BlindPartTags = { "Head", "Torso", "Hand", "Foot" };    // order = tag bits in the shader
        static readonly string[] BlindGateProps = { "_GateHead", "_GateTorso", "_GateHand", "_GateFoot" };

        class BlindRig { public GameObject go; public MeshRenderer overlay; public List<GameObject> touch = new List<GameObject>(); }
        static readonly List<GameObject> touchSpheres = new List<GameObject>();

        static Material BlindTouchMaterial(string name = "BAS_BlindTouch", float fadeWidth = 0f, Color? tint = null)
        {
            string path = Folder("Generated") + "/" + name + ".mat";
            var sh = Shader.Find("Basaultus/Blindness Touch");
            if (sh == null) { Debug.LogError("[Basaultus] Shader not found: Basaultus/Blindness Touch"); sh = Shader.Find("Hidden/InternalErrorShader"); }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            if (mat.HasProperty("_FadeWidth")) mat.SetFloat("_FadeWidth", fadeWidth);
            if (mat.HasProperty("_TouchColor")) mat.SetColor("_TouchColor", tint ?? Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static BlindRig BuildBlindness(Animator anim, Transform root, Dictionary<Transform, Transform> proxies, Transform sys, Transform visHead, Vector3 fwd, Vector3 up,
                                       float s, Options o, IEnumerable<Transform> hands)
        {
            touchSpheres.Clear();
            var neck = HumanBone(anim, HumanBodyBones.Neck) ?? HumanBone(anim, HumanBodyBones.Head);
            var go = NewNode(Prefix + "Blindness", sys, neck.position, Quaternion.LookRotation(fwd, up));
            var gt = go.transform;
            var pc = go.AddComponent<VRCPositionConstraint>();
            pc.Sources.Add(new VRCConstraintSource { SourceTransform = neck, Weight = 1f });
            pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
            pc.ActivateConstraint();

            // full-screen overlay: a sphere enclosing your view point
            var sphere = NewNode(Prefix + "BlindOverlay", gt, gt.position, gt.rotation);
            sphere.transform.localScale = Vector3.one * (1.15f * s);
            sphere.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
            var mr = sphere.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BlindMaterial(s, o);
            QuietRenderer(mr);

            // positions for the shader: other players' body parts, and your own hands (Material Contacts, overlay only)
            BlindReceiver(gt, "BlindOthers", "BAS_BlindO", "BasBlindO", false, true, new List<string>(BlindPartTags), mr);
            // touch vision: a sphere on each visible hand (radius = reach) shows the scene near that hand, over the overlay.
            // Tied to the hands directly, so it doesn't depend on contacts. Children of the hands, so the Blindness toggle
            // switches them through the animator (they're listed on the rig).
            var touchMat = BlindTouchMaterial();
            foreach (var h in hands)
            {
                if (h == null) continue;
                var ts = NewNode(Prefix + "BlindTouch_" + h.name, h, h.position, h.rotation);
                ts.transform.localScale *= Mathf.Max(o.blindTouchReach * s, 0.02f);       // unit sphere -> radius = reach
                ts.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var tr = ts.AddComponent<MeshRenderer>();
                tr.sharedMaterial = touchMat;
                QuietRenderer(tr);
                ts.SetActive(false);
                touchSpheres.Add(ts);
            }
            // how fast the nearest of each body part moves (animator gates the rings)
            foreach (var tag in BlindPartTags)
            {
                var node = NewNode(Prefix + "BlindSpeed_" + tag, gt, gt.position, gt.rotation);
                var r = node.AddComponent<VRCContactReceiver>();
                r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 3f;                     // VRChat's maximum
                r.receiverType = ContactReceiver.ReceiverType.Constant;
                r.parameter = "BAS_BlindVel_" + tag;
                r.advancedParameters = ContactReceiver.AdvancedParameter.SenderVelocity;
                r.allowSelf = false; r.allowOthers = true; r.localOnly = true;
                r.collisionTags = new List<string> { tag };
            }
            // short range all round the body: spheres along each body region (the touch-squish regions), each reaching
            // blindBodyReach past the region's surface
            if (o.blindBodyReach > 0.001f)
            {
                var nearMat = BlindTouchMaterial("BAS_BlindNear", o.blindBodyReach * s, new Color(0.85f, 0.85f, 0.9f, 1f));
                var right = Vector3.Cross(up, fwd).normalized; float xs = ModelXSign(root, right);
                int n = 0;
                foreach (var reg in SquishRegions)
                {
                    if (reg.self) continue;
                    var bone = FindDeep(root, reg.bone);
                    if (bone != null && proxies.TryGetValue(bone, out var pv)) bone = pv;
                    if (bone == null) continue;
                    // a capsule as a row of spheres, about one radius apart
                    int count = Mathf.Max(1, Mathf.CeilToInt(2f * reg.half / Mathf.Max(reg.radius, 1f)) + 1);
                    for (int k = 0; k < count; k++)
                    {
                        float tt = count == 1 ? 0f : Mathf.Lerp(-reg.half, reg.half, k / (count - 1f));
                        var c = ModelPoint(root, right, up, fwd, s, xs, reg.centre + reg.axis * tt);
                        var ns = NewNode(Prefix + "BlindNear_" + reg.name + "_" + k, bone, c, bone.rotation);
                        ns.transform.localScale *= reg.radius * 0.01f * s + o.blindBodyReach * s;      // unit sphere -> region + reach
                        ns.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                        var nr = ns.AddComponent<MeshRenderer>();
                        nr.sharedMaterial = nearMat;
                        QuietRenderer(nr);
                        ns.SetActive(false);
                        touchSpheres.Add(ns);
                        n++;
                    }
                }
                Step($"blindness: {n} body-range spheres");
            }
            if (o.eyeViewDepthLight) DepthLight(gt, "BlindDepthLight", fwd, up);
            go.SetActive(false);
            return new BlindRig { go = go, overlay = mr, touch = new List<GameObject>(touchSpheres) };
        }

        static void BlindReceiver(Transform parent, string name, string parameter, string shaderName, bool self, bool others, List<string> tags, Renderer target)
        {
            var node = NewNode(Prefix + name, parent, parent.position, parent.rotation);
            var r = node.AddComponent<VRCContactReceiver>();
            r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 3f;                         // VRChat's maximum
            r.receiverType = ContactReceiver.ReceiverType.Proximity;
            r.parameter = parameter;
            r.separateShaderParameter = shaderName;
            r.writeToMaterials = true;
            r.shaderTargetRenderers = new[] { target };                                          // only the blindness overlay
            r.allowSelf = self; r.allowOthers = others; r.localOnly = true;
            r.collisionTags = tags;
        }

        static Material BlindMaterial(float s, Options o)
        {
            string path = Folder("Generated") + "/BAS_Blindness.mat";
            var sh = Shader.Find("Basaultus/Blindness");
            if (sh == null) { Debug.LogError("[Basaultus] Shader not found: Basaultus/Blindness"); sh = Shader.Find("Hidden/InternalErrorShader"); }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.SetFloat("_TouchRadius", o.blindTouchReach * s);
            mat.SetFloat("_WaveRange", 2f * s);
            mat.SetFloat("_WaveWidth", 0.08f * s);
            mat.SetFloat("_VoiceRange", 4f * s);
            foreach (var g in BlindGateProps) mat.SetFloat(g, 0f);
            mat.SetFloat("_Voice", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildBlindLayers(AnimatorController fx, Transform root, BlindRig rig, Options o)
        {
            Step("FX: blindness layers");
            Param(fx, P_Blind, AnimatorControllerParameterType.Bool);
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            string goP = Path(rig.go.transform), ovP = Path(rig.overlay.transform);
            {
                var offC = new List<(string, System.Type, string, float)> { (goP, typeof(GameObject), "m_IsActive", 0f) };
                var onC = new List<(string, System.Type, string, float)> { (goP, typeof(GameObject), "m_IsActive", 1f) };
                foreach (var ts in rig.touch)
                {
                    if (ts == null) continue;
                    offC.Add((Path(ts.transform), typeof(GameObject), "m_IsActive", 0f));
                    onC.Add((Path(ts.transform), typeof(GameObject), "m_IsActive", 1f));
                }
                var off = Clip("BAS_Blind_Off", offC.ToArray());
                var on = Clip("BAS_Blind_On", onC.ToArray());
                var sm = NewLayer(fx, "BAS Blindness");
                var sOff = St(sm, "Off", off, 300, 0);
                var sOn = St(sm, "On (local)", on, 300, 120);
                sm.defaultState = sOff;
                var t1 = Tr(sOff, sOn); t1.AddCondition(AnimatorConditionMode.If, 0f, P_Blind); t1.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                var t2 = Tr(sOn, sOff); t2.AddCondition(AnimatorConditionMode.IfNot, 0f, P_Blind);
                if (o.tablet)                                    // the tablet's Sleep command blinds him too
                {
                    Param(fx, P_Command, AnimatorControllerParameterType.Int);
                    var t3 = Tr(sOff, sOn); t3.AddCondition(AnimatorConditionMode.Equals, CmdSleep, P_Command); t3.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                    t2.AddCondition(AnimatorConditionMode.NotEqual, CmdSleep, P_Command);
                }
                Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal");
            }
            // a body part sends rings only while the nearest one of that kind moves faster than the threshold
            float thr = Mathf.Max(0.01f, o.blindRingSpeed);
            for (int k = 0; k < BlindPartTags.Length; k++)
            {
                string tag = BlindPartTags[k], vp = "BAS_BlindVel_" + tag + "_SenderVelocityMagnitude";
                Param(fx, vp, AnimatorControllerParameterType.Float);
                Param(fx, "BAS_BlindVel_" + tag, AnimatorControllerParameterType.Bool);
                var still = Clip("BAS_BlindGate_" + tag + "_0", (ovP, typeof(MeshRenderer), "material." + BlindGateProps[k], 0f));
                var moving = Clip("BAS_BlindGate_" + tag + "_1", (ovP, typeof(MeshRenderer), "material." + BlindGateProps[k], 1f));
                var sm = NewLayer(fx, "BAS Blind Gate " + tag);
                var sS = St(sm, "Still", still, 300, 0);
                var sM = St(sm, "Moving", moving, 300, 120);
                sm.defaultState = sS;
                Tr(sS, sM).AddCondition(AnimatorConditionMode.Greater, thr, vp);
                Tr(sM, sS).AddCondition(AnimatorConditionMode.Less, thr * 0.7f, vp);
            }
            // your own voice
            {
                var v0 = Clip("BAS_BlindVoice_0", (ovP, typeof(MeshRenderer), "material._Voice", 0f));
                var v1 = Clip("BAS_BlindVoice_1", (ovP, typeof(MeshRenderer), "material._Voice", 1f));
                var sm = NewLayer(fx, "BAS Blind Voice");
                sm.defaultState = St(sm, "Voice", Tree1D(fx, "BAS Blind Voice Blend", "Voice", v0, v1), 300, 0);
            }
        }
    }
}
