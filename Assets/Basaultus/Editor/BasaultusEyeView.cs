// Basaultus Pooltoy - "Printed Eye View" (VR, local only, menu toggle, off by default).
// Part of BasaultusBuilder (see BasaultusSetup.cs).
//
// Each eye sees from the printed eye on its side of the snout (about 20 cm apart instead of ~6.3 cm), looking straight ahead
// the way the visible head faces, with your own head visible:
//   - a sphere around your view runs "Printed Eye View": it re-creates each eye's view from that printed eye using the frame
//     your real eye rendered plus the depth buffer (screen-space ray march);
//   - a head-only copy of the body mesh is drawn from the printed eyes on top ("Printed Eye Head"), because the real view
//     point sits inside the head and can't show it;
//   - a VRC Head Chop keeps the head bone full size in first person while it's on (VRChat normally shrinks it);
//   - a tiny shadow-casting directional light makes Unity render the depth texture in worlds that don't (optional).
// The object turns with the visible (possibly restricted) head and is enabled only on the local client.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.Dynamics;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        // printed eyes: model cm from the middle of the snout (measured on the face print), plus 0.5 cm so the eye sits just
        // outside the vinyl instead of exactly on it
        const float PrintedEyeHalfSpreadCm = 10.7f;
        // the printed eyes' centres on the model (model cm, 0.5 cm out from the vinyl along its normal); left = model +x
        static readonly Vector3 PrintedEyeL = new Vector3(11.12f, 234.46f, 34.36f), PrintedEyeR = new Vector3(-11.12f, 234.46f, 34.36f);

        static GameObject BuildEyeView(Animator anim, Transform root, Transform sys, Transform visHead, SkinnedMeshRenderer body,
                                       Vector3 fwd, Vector3 up, float s, Options o)
        {
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck) ?? anim.GetBoneTransform(HumanBodyBones.Head);
            // sits on the visible head bone and turns with it (offsets kept), so the printed eyes are fixed points in its frame
            var go = NewNode(Prefix + "EyeView", sys, visHead.position, Quaternion.LookRotation(fwd, up));
            var gt = go.transform;
            var pc = go.AddComponent<VRCPositionConstraint>();
            pc.Sources.Add(new VRCConstraintSource { SourceTransform = visHead, Weight = 1f });
            pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
            pc.ActivateConstraint();
            var rc = go.AddComponent<VRCRotationConstraint>();
            rc.Sources.Add(new VRCConstraintSource { SourceTransform = visHead, Weight = 1f });
            rc.AffectsRotationX = rc.AffectsRotationY = rc.AffectsRotationZ = true;
            rc.ActivateConstraint();

            float half = PrintedEyeHalfSpreadCm * 0.01f * s;
            var right = Vector3.Cross(up, fwd).normalized;
            float xs = ModelXSign(root, right);
            Vector4 EyeOffset(Vector3 cm)
            {
                var d = ModelPoint(root, right, up, fwd, s, xs, cm) - gt.position;
                return new Vector4(Vector3.Dot(d, right), Vector3.Dot(d, up), Vector3.Dot(d, fwd), 0f);
            }
            // the avatar's left eye is on its left: model +x when upper_arm.L is on the left (the usual), else model -x
            var eyeLeft = EyeOffset(xs < 0f ? PrintedEyeL : PrintedEyeR);
            var eyeRight = EyeOffset(xs < 0f ? PrintedEyeR : PrintedEyeL);
            if (eyeLeft.x > eyeRight.x) { var tmp = eyeLeft; eyeLeft = eyeRight; eyeRight = tmp; }     // left eye = smaller "right" offset

            // the warped view: a sphere enclosing your view point
            var sphere = NewNode(Prefix + "EyeViewSphere", gt, gt.position, gt.rotation);
            sphere.transform.localScale = Vector3.one * (1.15f * s);
            sphere.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
            var mr = sphere.AddComponent<MeshRenderer>();
            mr.sharedMaterial = EyeViewMaterial("BAS_PrintedEyeView", "Basaultus/Printed Eye View", half, null);
            mr.sharedMaterial.SetVector("_EyeLeft", eyeLeft); mr.sharedMaterial.SetVector("_EyeRight", eyeRight);
            mr.sharedMaterial.SetFloat("_EyeOutward", o.eyeOutward);
            QuietRenderer(mr);

            // your head, drawn from the printed eyes
            var headMesh = HeadCopyMesh(body, visHead);
            if (headMesh != null)
            {
                var hgo = NewNode(Prefix + "EyeViewHead", gt, gt.position, gt.rotation);
                var smr = hgo.AddComponent<SkinnedMeshRenderer>();
                smr.rootBone = gt; smr.bones = body.bones;              // same bones (and proxies) as the body
                smr.sharedMesh = headMesh;
                var tex = body.sharedMaterial != null && body.sharedMaterial.HasProperty("_MainTex") ? body.sharedMaterial.GetTexture("_MainTex") : null;
                smr.sharedMaterial = EyeViewMaterial("BAS_PrintedEyeHead", "Basaultus/Printed Eye Head", half, tex);
                smr.sharedMaterial.SetVector("_EyeLeft", eyeLeft); smr.sharedMaterial.SetVector("_EyeRight", eyeRight);
                smr.sharedMaterial.SetFloat("_EyeOutward", o.eyeOutward);
                smr.updateWhenOffscreen = true;
                QuietRenderer(smr);
            }
            else Debug.LogWarning("[Basaultus] Printed Eye View: couldn't make the head copy (no head-weighted triangles found); the head won't show.");

            // keep the head bone full size in first person while this is on (component lives on this object, so it's only
            // active while the effect is)
            var chopGo = NewNode(Prefix + "EyeViewHeadChop", gt, gt.position, gt.rotation);
            var chop = chopGo.AddComponent<VRCHeadChop>();
            chop.globalScaleFactor = 1f;
            chop.targetBones = new[] { new VRCHeadChop.HeadChopBone { transform = visHead, scaleFactor = 1f, applyCondition = VRCHeadChop.HeadChopBone.ApplyCondition.AlwaysApply } };

            if (o.eyeViewDepthLight) DepthLight(gt, "EyeViewDepthLight", fwd, up);
            go.SetActive(false);
            return go;
        }

        // a directional light with shadows makes Unity render the camera depth texture, which these effects need; it's far too
        // faint to light anything and only affects your own (local) layer
        static void DepthLight(Transform parent, string name, Vector3 fwd, Vector3 up)
        {
            var lgo = NewNode(Prefix + name, parent, parent.position, Quaternion.LookRotation(-up, fwd));
            var light = lgo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.01f;
            light.color = Color.white;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = 0f;
            int localLayer = LayerMask.NameToLayer("PlayerLocal");
            light.cullingMask = 1 << (localLayer >= 0 ? localLayer : 10);
            light.renderMode = LightRenderMode.Auto;
        }

        static void QuietRenderer(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        static Material EyeViewMaterial(string name, string shader, float halfSpread, Texture tex)
        {
            string path = Folder("Generated") + "/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("[Basaultus] Shader not found: " + shader); sh = Shader.Find("Hidden/InternalErrorShader"); }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.SetFloat("_HalfSpread", halfSpread);
            mat.SetFloat("_DesktopPreview", 0f);
            if (tex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // the triangles of the body mesh that move with the visible head (head bone and everything under it), same skinning
        static Mesh HeadCopyMesh(SkinnedMeshRenderer body, Transform visHead)
        {
            var src = body.sharedMesh;
            if (src == null) return null;
            var bones = body.bones;
            var isHead = bones.Select(b => b != null && (b == visHead || b.IsChildOf(visHead))).ToArray();
            var bw = src.boneWeights;
            if (bw == null || bw.Length != src.vertexCount) return null;
            var hw = new float[bw.Length];
            for (int i = 0; i < bw.Length; i++)
            {
                var w = bw[i]; float h = 0f;
                if (w.boneIndex0 < isHead.Length && isHead[w.boneIndex0]) h += w.weight0;
                if (w.boneIndex1 < isHead.Length && isHead[w.boneIndex1]) h += w.weight1;
                if (w.boneIndex2 < isHead.Length && isHead[w.boneIndex2]) h += w.weight2;
                if (w.boneIndex3 < isHead.Length && isHead[w.boneIndex3]) h += w.weight3;
                hw[i] = h;
            }
            var verts = src.vertices; var nrms = src.normals; var uvs = src.uv;
            var map = new Dictionary<int, int>();
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var W = new List<BoneWeight>(); var T = new List<int>();
            int Map(int i)
            {
                if (map.TryGetValue(i, out int j)) return j;
                j = V.Count; map[i] = j;
                V.Add(verts[i]); N.Add(nrms.Length > i ? nrms[i] : Vector3.up); U.Add(uvs.Length > i ? uvs[i] : Vector2.zero); W.Add(bw[i]);
                return j;
            }
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                var tri = src.GetTriangles(sm);
                for (int t = 0; t + 2 < tri.Length; t += 3)
                {
                    int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                    if ((hw[a] + hw[b] + hw[c]) / 3f < 0.5f) continue;
                    T.Add(Map(a)); T.Add(Map(b)); T.Add(Map(c));
                }
            }
            if (T.Count == 0) return null;
            var mesh = new Mesh { name = "BAS_EyeViewHeadMesh" };
            if (V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, U); mesh.SetTriangles(T, 0);
            mesh.boneWeights = W.ToArray();
            mesh.bindposes = src.bindposes;
            mesh.RecalculateBounds();
            return SaveMesh(mesh, "BAS_EyeViewHeadMesh");
        }

        // on only for the wearer, while the menu toggle is on; the proxy-head hiding Head Chop steps aside meanwhile
        static void BuildEyeViewLayer(AnimatorController fx, Transform root, GameObject eyeView, VRCHeadChop hideChop)
        {
            Step("FX: printed eye view layer");
            Param(fx, P_EyeView, AnimatorControllerParameterType.Bool);
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            var offCurves = new List<(string, System.Type, string, float)> { (Path(eyeView.transform), typeof(GameObject), "m_IsActive", 0f) };
            var onCurves = new List<(string, System.Type, string, float)> { (Path(eyeView.transform), typeof(GameObject), "m_IsActive", 1f) };
            if (hideChop != null)
            {
                offCurves.Add((Path(hideChop.transform), typeof(VRCHeadChop), "m_Enabled", 1f));
                onCurves.Add((Path(hideChop.transform), typeof(VRCHeadChop), "m_Enabled", 0f));
            }
            // desktop test: same as on, plus Desktop Preview (left printed eye) on both renderers, since desktop has no
            // separate eyes and the effect otherwise does nothing there
            var testCurves = new List<(string, System.Type, string, float)>(onCurves);
            var sphere = eyeView.transform.Find(Prefix + "EyeViewSphere");
            var head = eyeView.transform.Find(Prefix + "EyeViewHead");
            foreach (var (r, type) in new[] { (sphere, typeof(MeshRenderer)), (head, typeof(SkinnedMeshRenderer)) })
            {
                if (r == null) continue;
                offCurves.Add((Path(r), type, "material._DesktopPreview", 0f));
                onCurves.Add((Path(r), type, "material._DesktopPreview", 0f));
                testCurves.Add((Path(r), type, "material._DesktopPreview", 1f));
            }
            Param(fx, P_EyeViewTest, AnimatorControllerParameterType.Bool);
            var off = Clip("BAS_EyeView_Off", offCurves.ToArray());
            var on = Clip("BAS_EyeView_On", onCurves.ToArray());
            var test = Clip("BAS_EyeView_DesktopTest", testCurves.ToArray());
            var sm = NewLayer(fx, "BAS Eye View");
            var sOff = St(sm, "Off", off, 300, 0);
            var sOn = St(sm, "On (local)", on, 300, 120);
            var sTest = St(sm, "Desktop Test (local)", test, 560, 60);
            sm.defaultState = sOff;
            var t0 = Tr(sOff, sTest); t0.AddCondition(AnimatorConditionMode.If, 0f, P_EyeViewTest); t0.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
            var t1 = Tr(sOff, sOn); t1.AddCondition(AnimatorConditionMode.If, 0f, P_EyeView); t1.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
            Tr(sOn, sTest).AddCondition(AnimatorConditionMode.If, 0f, P_EyeViewTest);
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, P_EyeView);
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal");
            var t2 = Tr(sTest, sOn); t2.AddCondition(AnimatorConditionMode.IfNot, 0f, P_EyeViewTest); t2.AddCondition(AnimatorConditionMode.If, 0f, P_EyeView);
            var t3 = Tr(sTest, sOff); t3.AddCondition(AnimatorConditionMode.IfNot, 0f, P_EyeViewTest); t3.AddCondition(AnimatorConditionMode.IfNot, 0f, P_EyeView);
            Tr(sTest, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal");
        }

        // ---- editor testing: a camera at the avatar's eyes (Unity's Game view otherwise shows the scene camera, which is never
        // inside your head, so first-person effects don't show), and the desktop preview switch on the two materials
        const string TestCameraName = "BAS_TestCamera";

        public static void AddTestCamera(VRCAvatarDescriptor desc)
        {
            if (desc == null) { Debug.LogWarning("[Basaultus] Pick the avatar first."); return; }
            RemoveTestCamera();
            var anim = desc.GetComponent<Animator>();
            var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var parent = head != null ? head : desc.transform;
            var go = new GameObject(TestCameraName);
            go.tag = "EditorOnly";                                     // never uploads
            go.transform.SetParent(parent, false);
            go.transform.position = desc.transform.TransformPoint(desc.ViewPosition);
            go.transform.rotation = Quaternion.LookRotation(desc.transform.forward, desc.transform.up);
            var ls = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(ls.x, 1e-6f), 1f / Mathf.Max(ls.y, 1e-6f), 1f / Mathf.Max(ls.z, 1e-6f));
            var cam = go.AddComponent<Camera>();
            cam.depth = 100f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 1000f; cam.fieldOfView = 75f;
            cam.depthTextureMode = DepthTextureMode.Depth;
            Undo.RegisterCreatedObjectUndo(go, "Basaultus test camera");
            Selection.activeGameObject = go;
            Debug.Log("[Basaultus] Added a first-person test camera at the avatar's view position. Enter Play mode (with Gesture Manager or " +
                      "Av3Emulator to use the menu); the Game view now looks through your avatar's eyes.");
        }

        public static void RemoveTestCamera()
        {
            foreach (var t in Object.FindObjectsOfType<Transform>(true).Where(x => x.name == TestCameraName).ToArray())
                Undo.DestroyObjectImmediate(t.gameObject);
        }

        // 0 = off, 1 = left printed eye, 2 = right printed eye (Build resets it to off)
        public static void SetEyePreview(int mode)
        {
            foreach (var n in new[] { "BAS_PrintedEyeView", "BAS_PrintedEyeHead" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Generated/" + n + ".mat");
                if (m == null) continue;
                m.SetFloat("_DesktopPreview", mode);
                EditorUtility.SetDirty(m);
            }
        }
    }
}
