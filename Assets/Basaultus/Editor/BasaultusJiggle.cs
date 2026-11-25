// Basaultus pooltoy - inflated dragon horns, elbow / knee spikes, and inflated jiggle on the big muscles.
//
// Horns + spikes: one skinned mesh of inflated tubes (seamed segments, round domed tips). Each piece carries on into the
//                 body and is closed there, so its edge is never visible. An "Inflated" blend shape moves the spikes out with
//                 the body (knee spikes swing outward) so the swelling muscles don't swallow them. Every piece hangs on its own short bone chain with
//                 a PhysBone: the horns wobble with a lot of momentum and take a long time to settle; the spikes are firmer.
//                 Horns follow the visible head (hidden in first person with it); spikes follow the visible forearms / shins
//                 and ride out with the inflation.
// Muscle jiggle:  a copy of the body mesh where part of each big muscle's weight moves from its limb bone to a jiggle bone
//                 pivoting just under the muscle. Only vertices mostly on that limb bone, on the muscle's side and close to it
//                 take part, so joints and the torso never get pulled along. PhysBones (one per limb bone) make them bounce.
//                 Clean / rebuild puts the original mesh back.
// Data measured on the model: tools/jiggle_data.py -> BasaultusJiggleData.cs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string JiggleMeshPrefix = "BAS_BodyJiggle__";
        const string ModelPath = "/Model/Basaultus_Pooltoy_v3.fbx";

        // ------------------------------------------------------------------------------------------------ muscle jiggle
        static int BuildMuscleJiggle(Transform root, Transform sys, SkinnedMeshRenderer body, Vector3 right, Vector3 up, Vector3 fwd,
                                     float s, float xs, float amount)
        {
            if (body == null || body.sharedMesh == null) return 0;
            var src = body.sharedMesh;
            var bw = src.boneWeights;
            if (bw == null || bw.Length != src.vertexCount) { Debug.LogWarning("[Basaultus] Muscle jiggle skipped: the body mesh has no bone weights."); return 0; }
            var verts = src.vertices;
            var bones = body.bones.ToList();
            var bind = src.bindposes.ToList();
            var groups = new Dictionary<int, List<(Transform jb, Transform tip)>>();
            int made = 0;

            foreach (var m in JiggleMuscles)
            {
                int pi = bones.FindIndex(b => b != null && (b.name == m.bone || b.name == ProxyPrefix + m.bone));
                var orig = FindDeep(root, m.bone);
                if (pi < 0 || orig == null) { Debug.LogWarning($"[Basaultus] Muscle jiggle: bone {m.bone} not found, skipping {m.name}."); continue; }
                var parent = bones[pi];
                // everything in the bone's local space (proxy and original share it), so the current pose doesn't matter
                Vector3 al = orig.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, m.anchor));
                Vector3 sl = orig.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, m.surface));
                float rl = orig.InverseTransformVector(ModelVec(right, up, fwd, s, xs, new Vector3(m.radius, 0f, 0f))).magnitude;
                var lr = Quaternion.FromToRotation(Vector3.up, (sl - al).normalized);

                if (!groups.TryGetValue(pi, out var g)) groups[pi] = g = new List<(Transform, Transform)>();
                Transform holder = parent.Find(Prefix + "Jiggle_" + m.bone);
                if (holder == null)
                {
                    holder = new GameObject(Prefix + "Jiggle_" + m.bone).transform;
                    Undo.RegisterCreatedObjectUndo(holder.gameObject, "Jiggle holder");
                    holder.SetParent(parent, false);
                    holder.localPosition = Vector3.zero; holder.localRotation = Quaternion.identity; holder.localScale = Vector3.one;
                }
                var jb = new GameObject(Prefix + "Jiggle_" + m.name).transform;
                Undo.RegisterCreatedObjectUndo(jb.gameObject, "Jiggle bone");
                jb.SetParent(holder, false);
                jb.localPosition = al; jb.localRotation = lr; jb.localScale = Vector3.one;
                var tip = new GameObject(Prefix + "Jiggle_" + m.name + "_Tip").transform;
                Undo.RegisterCreatedObjectUndo(tip.gameObject, "Jiggle tip");
                tip.SetParent(jb, false);
                tip.localPosition = Quaternion.Inverse(lr) * (sl - al); tip.localRotation = Quaternion.identity; tip.localScale = Vector3.one;
                g.Add((jb, tip));

                int ji = bones.Count;
                bones.Add(jb);
                bind.Add(Matrix4x4.TRS(al, lr, Vector3.one).inverse * bind[pi]);   // rest: jb x this == parent x its bindpose

                var bp = bind[pi];
                var outDir = (sl - al).normalized;
                int moved = 0;
                for (int v = 0; v < verts.Length; v++)
                {
                    float wp = WeightOf(bw[v], pi);
                    if (wp < 0.4f) continue;                                   // mostly this limb: never joints / torso
                    var vl = bp.MultiplyPoint3x4(verts[v]);
                    if (Vector3.Dot(vl - al, outDir) < -0.25f * rl) continue;   // the muscle's side of the limb only
                    float d = Vector3.Distance(vl, sl) / rl;
                    if (d >= 1f) continue;
                    float f = 1f - d; f = f * f * (3f - 2f * f);
                    float a = wp * f * m.share * amount;
                    if (a < 0.002f) continue;
                    bw[v] = MoveWeight(bw[v], pi, ji, a);
                    moved++;
                }
                made++;
                Step($"muscle jiggle {m.name}: {moved} vertices on {m.bone}");
            }
            if (made == 0) return 0;

            var mesh = Object.Instantiate(src);
            mesh.name = JiggleMeshPrefix + src.name;
            mesh.boneWeights = bw;
            mesh.bindposes = bind.ToArray();
            string path = Folder("Generated") + "/BAS_BodyJiggle.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Undo.RecordObject(body, "Muscle jiggle mesh");
            body.sharedMesh = mesh;
            body.bones = bones.ToArray();

            // PhysBones: one per limb bone. Several muscles: the holder is ignored and each muscle bone swings on its own.
            foreach (var kv in groups)
            {
                var list = kv.Value;
                var rootT = list.Count > 1 ? list[0].jb.parent : list[0].jb;
                var pb = NewPhysBone(sys, rootT);
                if (list.Count > 1) pb.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
                // inflated vinyl: light, springy, keeps bobbing a little after a move, never sags
                pb.pull = 0.2f; pb.spring = 0.85f; pb.stiffness = 0.12f;
                pb.gravity = 0f; pb.gravityFalloff = 1f;
                pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.2f;
                pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = 16f;
                pb.radius = 0f;
                pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
                pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False;
                pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
                pb.maxStretch = 0f; pb.maxSquish = 0f;
            }
            return made;
        }

        static float WeightOf(BoneWeight b, int i) =>
            (b.boneIndex0 == i ? b.weight0 : 0f) + (b.boneIndex1 == i ? b.weight1 : 0f) + (b.boneIndex2 == i ? b.weight2 : 0f) + (b.boneIndex3 == i ? b.weight3 : 0f);

        // moves `amount` of the weight on bone `from` to bone `to` (4 influences max: the smallest other influence gives way)
        static BoneWeight MoveWeight(BoneWeight b, int from, int to, float amount)
        {
            var idx = new[] { b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3 };
            var w = new[] { b.weight0, b.weight1, b.weight2, b.weight3 };
            int sf = System.Array.FindIndex(idx, x => x == from);
            if (sf < 0 || w[sf] <= 0f) return b;
            for (int k = 0; k < 4; k++) if (w[k] <= 0f && k != sf) idx[k] = -1;
            amount = Mathf.Min(amount, w[sf]);
            w[sf] -= amount;
            int st = System.Array.FindIndex(idx, x => x == to);
            if (st < 0) st = System.Array.FindIndex(idx, x => x == -1);
            if (st < 0)
            {
                st = -1; float least = float.MaxValue;
                for (int k = 0; k < 4; k++) if (k != sf && w[k] < least) { least = w[k]; st = k; }
                w[sf] += w[st]; w[st] = 0f;                // the smallest influence's share goes back to the limb bone
            }
            if (idx[st] != to) { idx[st] = to; w[st] = 0f; }
            w[st] += amount;
            float sum = w.Sum();
            var order = Enumerable.Range(0, 4).OrderByDescending(k => w[k]).ToArray();
            var r = new BoneWeight();
            int I(int k) => idx[order[k]] < 0 ? 0 : idx[order[k]];
            float W(int k) => idx[order[k]] < 0 ? 0f : w[order[k]] / sum;
            r.boneIndex0 = I(0); r.weight0 = W(0); r.boneIndex1 = I(1); r.weight1 = W(1);
            r.boneIndex2 = I(2); r.weight2 = W(2); r.boneIndex3 = I(3); r.weight3 = W(3);
            return r;
        }

        // puts the model's own body mesh back (and drops the jiggle bones from the bone list)
        static void RestoreJiggleMesh(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.name.StartsWith(JiggleMeshPrefix)) return;
            string origName = smr.sharedMesh.name.Substring(JiggleMeshPrefix.Length);
            var orig = AssetDatabase.LoadAllAssetsAtPath(Root + ModelPath).OfType<Mesh>().FirstOrDefault(x => x.name == origName);
            if (orig == null) { Debug.LogWarning($"[Basaultus] Couldn't find the original mesh {origName} to restore."); return; }
            Undo.RecordObject(smr, "Restore body mesh");
            int n = orig.bindposes.Length;
            smr.sharedMesh = orig;
            smr.bones = smr.bones.Take(n).ToArray();
        }

        // ------------------------------------------------------------------------------------------------ horns + spikes
        static SkinnedMeshRenderer BuildInflatables(Transform root, Transform sys, Dictionary<Transform, Transform> proxies,
                                                    Vector3 right, Vector3 up, Vector3 fwd, float s, float xs,
                                                    List<(Transform t, Vector3 l0, Vector3 l1)> movers, float hornWobble)
        {
            var go = NewNode(Prefix + "HornsSpikes", root, root.position, root.rotation);
            var smrT = go.transform;
            var bones = new List<Transform>(); var binds = new List<Matrix4x4>();
            int BoneIndex(Transform t, Matrix4x4 restWorld)
            {
                int k = bones.IndexOf(t);
                if (k >= 0) return k;
                bones.Add(t); binds.Add(restWorld.inverse * smrT.localToWorldMatrix); return bones.Count - 1;
            }
            var V = new List<Vector3>(); var N = new List<Vector3>(); var BW = new List<BoneWeight>(); var DV = new List<Vector3>();
            var tris = new List<int>();
            const int seg = 20;

            foreach (var pc in InflatedPieces)
            {
                var orig = FindDeep(root, pc.bone);
                if (orig == null) { Debug.LogWarning($"[Basaultus] Horns / spikes: bone {pc.bone} not found, skipping {pc.name}."); continue; }
                var parent = proxies.TryGetValue(orig, out var px) ? px : orig;
                var boneL2W = orig.localToWorldMatrix;           // rest pose of the bone (the proxy shares its local space)
                int n = pc.path.Length, b0 = pc.baseIndex;
                var P = pc.path.Select(p => ModelPoint(root, right, up, fwd, s, xs, p)).ToArray();
                var bl = P.Select(p => orig.InverseTransformPoint(p)).ToArray();

                // arc length over the visible part
                var arc = new float[n];
                for (int i = b0 + 1; i < n; i++) arc[i] = arc[i - 1] + Vector3.Distance(pc.path[i], pc.path[i - 1]);
                float total = arc[n - 1];
                Vector3 AtArc(float a)
                {
                    for (int i = b0 + 1; i < n; i++)
                        if (arc[i] >= a) { float t = (a - arc[i - 1]) / Mathf.Max(arc[i] - arc[i - 1], 1e-6f); return Vector3.Lerp(bl[i - 1], bl[i], t); }
                    return bl[n - 1];
                }

                // a mount at the surface base (spikes: animated outward with the inflation; never part of a PhysBone), then
                // the bone chain from the base (chain root) to the tip. Mount and chain share one rotation.
                int k = pc.horn ? 5 : 3;
                var hr = Quaternion.Inverse(orig.rotation) * root.rotation;
                var mount = new GameObject(Prefix + pc.name + "_Mount").transform;
                Undo.RegisterCreatedObjectUndo(mount.gameObject, "Inflatable mount");
                mount.SetParent(parent, false);
                var chain = new Transform[k + 1];
                var chainL = new Vector3[k + 1];
                for (int c = 0; c <= k; c++) chainL[c] = AtArc(total * c / k);
                mount.localPosition = chainL[0]; mount.localRotation = hr; mount.localScale = Vector3.one;
                for (int c = 0; c <= k; c++)
                {
                    var t = new GameObject(Prefix + pc.name + (c == 0 ? "" : "_" + c)).transform;
                    Undo.RegisterCreatedObjectUndo(t.gameObject, "Inflatable bone");
                    t.SetParent(c == 0 ? mount : chain[c - 1], false);
                    t.localPosition = c == 0 ? Vector3.zero : Quaternion.Inverse(hr) * (chainL[c] - chainL[c - 1]);
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one;
                    chain[c] = t;
                }
                int ip = BoneIndex(mount, boneL2W * Matrix4x4.TRS(chainL[0], hr, Vector3.one));   // the buried part rides the mount
                var ic = new int[k + 1];
                for (int c = 0; c <= k; c++) ic[c] = BoneIndex(chain[c], boneL2W * Matrix4x4.TRS(chainL[c], hr, Vector3.one));

                // spikes ride out with the inflation through the mesh's "Inflated" blend shape: to the inflated surface along
                // their base normal, knee spikes swinging outward too, so the swelling muscles never swallow them
                Vector3 Inflated(Vector3 p)
                {
                    var d = p - pc.inflBase;
                    return pc.inflBase + new Vector3(Vector3.Dot(pc.inflRx, d), Vector3.Dot(pc.inflRy, d), Vector3.Dot(pc.inflRz, d)) + pc.inflMove;
                }

                // tube rings: parallel-transported frame in model space
                int vStart = V.Count;
                Vector3 prev = Vector3.Cross(pc.path[Mathf.Min(b0 + 1, n - 1)] - pc.path[b0], new Vector3(0.2f, 1f, 0.3f)).normalized;
                for (int i = 0; i < n; i++)
                {
                    int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, n - 1);
                    Vector3 tg = pc.path[i1] - pc.path[i0];
                    if (tg.sqrMagnitude < 1e-8f) tg = pc.path[Mathf.Min(i + 2, n - 1)] - pc.path[i];
                    tg.Normalize();
                    Vector3 sd = Vector3.Cross(tg, Vector3.Cross(prev, tg)).normalized; prev = sd;
                    Vector3 nm = Vector3.Cross(tg, sd);
                    float ds = Vector3.Distance(pc.path[i1], pc.path[i0]);
                    float drds = ds > 1e-5f ? (pc.radius[i1] - pc.radius[i0]) / ds : 0f;
                    if (i == n - 1) drds = -1e4f;               // the very tip faces straight out
                    if (i == 0) drds = 1e4f;                    // the closed inner end faces straight in

                    BoneWeight w = default;
                    if (i < b0 + 1) { w.boneIndex0 = ip; w.weight0 = 1f; }
                    else
                    {
                        float u = arc[i] / total * k;
                        int g = Mathf.Min(Mathf.FloorToInt(u), k - 1);
                        float fr = u - g;
                        int prevB = g == 0 ? ip : ic[g - 1];
                        float wPrev = g == 0 ? 1f - Mathf.SmoothStep(0f, 1f, fr / 0.6f) : 0.5f * Mathf.Clamp01(1f - fr / 0.35f);
                        w.boneIndex0 = ic[g]; w.weight0 = 1f - wPrev;
                        w.boneIndex1 = prevB; w.weight1 = wPrev;
                        if (w.weight1 > w.weight0) { (w.boneIndex0, w.boneIndex1) = (w.boneIndex1, w.boneIndex0); (w.weight0, w.weight1) = (w.weight1, w.weight0); }
                    }
                    for (int j = 0; j < seg; j++)
                    {
                        float a = 2f * Mathf.PI * j / seg;
                        Vector3 radial = Mathf.Cos(a) * sd + Mathf.Sin(a) * nm;
                        Vector3 pm = pc.path[i] + radial * pc.radius[i];
                        Vector3 nmod = (radial - tg * drds).normalized;
                        var lp = smrT.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, pm));
                        V.Add(lp);
                        DV.Add(smrT.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, Inflated(pm))) - lp);
                        N.Add(smrT.InverseTransformDirection(ModelDir(right, up, fwd, xs, nmod)));
                        BW.Add(w);
                    }
                }
                // faces, wound so they face outward (checked against the normals: the model frame may be mirrored)
                int mid = vStart + (b0 + 2) * seg;
                Vector3 c0 = Vector3.Cross(V[mid + seg] - V[mid], V[mid + seg + 1] - V[mid]);
                bool flip = Vector3.Dot(c0, N[mid]) < 0f;
                for (int i = 0; i < n - 1; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a0 = vStart + i * seg + j, a1 = vStart + i * seg + (j + 1) % seg;
                        int c1 = a0 + seg, d1 = a1 + seg;
                        if (!flip) { tris.Add(a0); tris.Add(c1); tris.Add(d1); tris.Add(a0); tris.Add(d1); tris.Add(a1); }
                        else { tris.Add(a0); tris.Add(d1); tris.Add(c1); tris.Add(a0); tris.Add(a1); tris.Add(d1); }
                    }

                // PhysBone for this piece
                var pb = NewPhysBone(sys, chain[0]);
                float baseR = orig.InverseTransformVector(ModelVec(right, up, fwd, s, xs, new Vector3(pc.radius[b0], 0f, 0f))).magnitude;
                pb.radius = baseR * 0.8f;
                pb.radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
                pb.allowCollision = VRCPhysBoneBase.AdvancedBool.True;
                pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True;
                pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
                pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion;
                pb.limitType = VRCPhysBoneBase.LimitType.Angle;
                if (pc.horn)
                {
                    // air-filled vinyl horn: almost no stiffness or damping, so every head turn sets it wobbling and the
                    // wobble rolls along the horn for a long time before it settles
                    pb.pull = Mathf.Lerp(0.2f, 0.07f, hornWobble);
                    pb.spring = Mathf.Lerp(0.85f, 0.985f, hornWobble);
                    pb.stiffness = Mathf.Lerp(0.15f, 0.03f, hornWobble);
                    pb.gravity = 0.015f; pb.gravityFalloff = 1f;
                    pb.immobile = 0.1f;
                    pb.maxAngleX = 38f;
                    pb.maxStretch = 0.06f; pb.maxSquish = 0.18f; pb.stretchMotion = 0.85f;
                    pb.grabMovement = 0.35f;
                }
                else
                {
                    pb.pull = 0.2f; pb.spring = 0.86f; pb.stiffness = 0.18f;
                    pb.gravity = 0.01f; pb.gravityFalloff = 1f;
                    pb.immobile = 0.2f;
                    pb.maxAngleX = 22f;
                    pb.maxStretch = 0.04f; pb.maxSquish = 0.15f; pb.stretchMotion = 0.7f;
                    pb.grabMovement = 0.4f;
                }
            }

            var mesh = new Mesh { name = "BAS_HornsSpikes" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetTriangles(tris, 0);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = binds.ToArray();
            mesh.AddBlendShapeFrame("Inflated", 100f, DV.ToArray(), null, null);
            mesh.RecalculateBounds();
            string path = Folder("Generated") + "/BAS_HornsSpikes.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = root; smr.bones = bones.ToArray();      // bones first, then the mesh that uses them
            smr.sharedMesh = mesh;
            smr.sharedMaterials = new[] { SolidVinyl("BAS_HornOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f) };
            smr.updateWhenOffscreen = false;
            // no shadow casting = not in the camera depth texture, so World Squish doesn't treat them as something pressing in
            // (it would dent the body round their bases and uncover the buried part)
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float rs = Mathf.Max(root.lossyScale.x, 1e-6f);
            smr.localBounds = new Bounds(root.InverseTransformVector(up * (1.4f * s)), Vector3.one * (3.6f * s / rs));
            return smr;
        }
    }
}
