// Basaultus pooltoy - mechanical sword legs and arms, modelled in Blender (Blender/mech.py -> Model/Basaultus_Limbs.bytes): a mounting
// plate bolted onto the limb's steel cap, a fork hinge with a cog at the real knee / elbow, hoses across it, an armoured frame with
// hydraulic rams, and out of its collar a sword. The arms are as thick as his own forearms and end where his fingertips would be; the
// legs go back to the hock and down to a point on the ground, along his own digitigrade line. The parts above the joint ride the thigh
// (upper arm), the parts below ride the shin (forearm), the hoses bend in between.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_RobotLegs = "BAS_RobotLegs", P_RobotArms = "BAS_RobotArms";

        static SkinnedMeshRenderer BuildRobotLegs(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, bool arms = false)
        {
            var pc = LoadPieces("Basaultus_Limbs.bytes", "the limb caps and sword limbs")[arms ? "SwordArms" : "SwordLegs"];
            var bones = pc.bones.Select(n => FindDeep(root, n)).ToArray();
            if (bones.Any(b => b == null)) { Debug.LogWarning("[Basaultus] Robot limbs: missing bones"); return null; }
            for (int i = 0; i < bones.Length; i++) if (proxies.TryGetValue(bones[i], out var px)) bones[i] = px;
            var mats = new[]
            {
                SolidVinyl("BAS_PortalSteel", new Color(0.62f, 0.63f, 0.67f), 0.9f), SolidVinyl("BAS_RobotJoint", new Color(0.09f, 0.09f, 0.1f), 0.8f),
                SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f), SolidVinyl("BAS_BladeSteel", new Color(0.8f, 0.82f, 0.86f), 0.96f),
                SolidVinyl("BAS_BladeEdge", new Color(0.97f, 0.98f, 1f), 1f)                                     // the polished edges and the rams' rods
            };
            var smr = BuildRestraintPiece(root, pc, arms ? "RobotArms" : "RobotLegs", bones, mats,
                                          m => ModelPoint(root, right, up, fwd, s, xs, m), m => ModelDir(right, up, fwd, xs, m), s);          // hidden until its toggle shows it
            smr.rootBone = bones[0]; smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (4f * s / Mathf.Max(bones[0].lossyScale.x, 1e-6f)));
            Step($"robot sword {(arms ? "arms" : "legs")}: {pc.v.Length} vertices");
            return smr;
        }

        // thigh-high boots / upper-arm-high gloves: a glossy latex sleeve lifted off the body's own surface from the steel cap
        // up to near the hip (shoulder), with a thicker rolled cuff and an orange trim stripe at the top and a lip down to the
        // skin. It uses the body's own bones, weights and bind poses, so it hugs the limb through every pose and the muscle
        // jiggle, and copies the body's MuscleInflate shape as its own "Inflated". A child of the robot limbs, so it shows with them.
        static SkinnedMeshRenderer BuildRobotSleeves(SkinnedMeshRenderer robot, SkinnedMeshRenderer body, Transform root, Dictionary<Transform, Transform> proxies,
                                                    Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, bool arms)
        {
            if (robot == null || body == null || body.sharedMesh == null) return null;
            var bm = body.sharedMesh; var bw = bm.boneWeights; var bv = bm.vertices; var bn = bm.normals; var bones = body.bones;
            if (bw == null || bw.Length != bv.Length || bn == null || bn.Length != bv.Length) return null;
            var go = NewNode(Prefix + (arms ? "RobotArmsGloves" : "RobotLegsBoots"), robot.transform, body.transform.position, body.transform.rotation);
            var t = go.transform;                                                // same frame as the body, so the body's bind poses fit
            var ps = t.parent.lossyScale; var bs = body.transform.lossyScale;
            t.localScale = new Vector3(bs.x / Mathf.Max(ps.x, 1e-8f), bs.y / Mathf.Max(ps.y, 1e-8f), bs.z / Mathf.Max(ps.z, 1e-8f));
            var l2w = body.transform.localToWorldMatrix; var w2l = body.transform.worldToLocalMatrix;
            float cmL = 0.01f * s / Mathf.Max(bs.x, 1e-8f);                    // one model cm in body-local units
            int si = bm.GetBlendShapeIndex("MuscleInflate");
            var dI = new Vector3[bv.Length]; var nI = new Vector3[bv.Length];
            if (si >= 0) bm.GetBlendShapeFrameVertices(si, bm.GetBlendShapeFrameCount(si) - 1, dI, nI, null);

            var V = new List<Vector3>(); var D = new List<Vector3>(); var BW = new List<BoneWeight>();
            var latex = new List<int>(); var trim = new List<int>();
            int built = 0;
            foreach (var limb in arms ? new[] { "ArmL", "ArmR" } : new[] { "LegL", "LegR" })
            {
                var p = LimbPortals.FirstOrDefault(x => x.name == limb);
                if (p.name == null) continue;
                var orig = FindDeep(root, p.bone); if (orig == null) continue;
                var vis = proxies.TryGetValue(orig, out var px) ? px : orig;
                var member = bones.Select(b => b != null && (b == vis || b.IsChildOf(vis) || b == orig || b.IsChildOf(orig))).ToArray();
                float Share(BoneWeight b, bool[] of) => (b.boneIndex0 < of.Length && of[b.boneIndex0] ? b.weight0 : 0f) + (b.boneIndex1 < of.Length && of[b.boneIndex1] ? b.weight1 : 0f) +
                                                        (b.boneIndex2 < of.Length && of[b.boneIndex2] ? b.weight2 : 0f) + (b.boneIndex3 < of.Length && of[b.boneIndex3] ? b.weight3 : 0f);
                float Wt(BoneWeight b) => Share(b, member);
                var tailRoot = FindTailRoot(root.GetComponentInChildren<Animator>());          // the tail base touches the thighs: that skin isn't boot
                var tail = bones.Select(b => b != null && tailRoot != null && (b == tailRoot || b.IsChildOf(tailRoot))).ToArray();
                var cut = ModelPoint(root, right, up, fwd, s, xs, p.centre); var nrm = ModelDir(right, up, fwd, xs, p.normal).normalized;
                float cmW = 0.01f * s;
                float dTop = 0.9f * Vector3.Dot(orig.position - cut, nrm) / cmW;     // just short of the hip / shoulder joint (cm, negative)
                const float dBot = 0f;                                           // down to the cut: tucked into the cap
                float rMax = 1.4f * p.outline.Max();
                int[] tris = bm.triangles;
                var dv = new float[bv.Length]; var okv = new bool[bv.Length];
                for (int v = 0; v < bv.Length; v++)
                {
                    var w = l2w.MultiplyPoint3x4(bv[v]) - cut; float d = Vector3.Dot(w, nrm);
                    dv[v] = d / cmW; okv[v] = Wt(bw[v]) > 0.05f && Share(bw[v], tail) <= 0.6f * Wt(bw[v]) && (w - nrm * d).magnitude / cmW < rMax && dv[v] <= dBot;
                }
                float[] LV = { 0f, 1.6f, 4.4f, 1e9f };                           // slabs below the cuff line: cuff, orange trim, the rest
                float Thick(float tt) => Mathf.Lerp(2.6f, 1.1f, Mathf.InverseLerp(6f, 8.5f, tt));   // the rolled cuff, then the shaft
                var Skin = new Dictionary<int, Vector3>(); var cache = new Dictionary<(int, int, int), int>();
                // a polygon corner: an original body vertex (j = -1) or where the body edge i-j crosses level li
                float TtOf((int i, int j, int li) c) => c.j < 0 ? dv[c.i] - dTop : LV[c.li];
                int Mk((int i, int j, int li) c)
                {
                    var key = c.j < 0 ? (c.i, -1, -1) : (Mathf.Min(c.i, c.j), Mathf.Max(c.i, c.j), c.li);
                    if (cache.TryGetValue(key, out int k)) return k;
                    Vector3 pos, n, dl; BoneWeight w; float tt = TtOf(c);
                    if (c.j < 0) { pos = bv[c.i]; n = bn[c.i]; dl = dI[c.i]; w = bw[c.i]; }
                    else
                    {
                        float f = (dTop + LV[c.li] - dv[c.i]) / (dv[c.j] - dv[c.i]);
                        pos = Vector3.Lerp(bv[c.i], bv[c.j], f); n = Vector3.Lerp(bn[c.i], bn[c.j], f); dl = Vector3.Lerp(dI[c.i], dI[c.j], f);
                        w = f < 0.5f ? bw[c.i] : bw[c.j];
                    }
                    n = n.normalized; V.Add(pos + n * (Thick(tt) * cmL)); D.Add(dl); BW.Add(w); Skin[V.Count - 1] = pos - n * (0.3f * cmL);
                    return cache[key] = V.Count - 1;
                }
                List<(int i, int j, int li)> Clip(List<(int i, int j, int li)> poly, int li, bool keepAbove)
                {
                    var outP = new List<(int i, int j, int li)>();
                    for (int k = 0; k < poly.Count; k++)
                    {
                        var A = poly[k]; var B = poly[(k + 1) % poly.Count];
                        bool ia = keepAbove ? TtOf(A) >= LV[li] : TtOf(A) < LV[li], ib = keepAbove ? TtOf(B) >= LV[li] : TtOf(B) < LV[li];
                        if (ia) outP.Add(A);
                        if (ia == ib) continue;
                        // the crossing lies on an original body edge: both ends original, or along the edge a cut corner sits on
                        var e = A.j < 0 && B.j < 0 ? (A.i, B.i) : A.j < 0 ? (B.i, B.j) : (A.i, A.j);
                        outP.Add((e.Item1, e.Item2, li));
                    }
                    return outP;
                }
                var mine = new List<int>(); var mat = new List<bool>();
                for (int q = 0; q + 2 < tris.Length; q += 3)
                {
                    int t0 = tris[q], t1 = tris[q + 1], t2 = tris[q + 2];
                    if (!okv[t0] || !okv[t1] || !okv[t2]) continue;
                    float a0 = dv[t0] - dTop, a1 = dv[t1] - dTop, a2 = dv[t2] - dTop;
                    if (a0 < 0f && a1 < 0f && a2 < 0f) continue;
                    for (int sl = 0; sl < 3; sl++)                               // clip into the slabs: a straight cuff line and a crisp trim stripe
                    {
                        float lo = LV[sl], hi = LV[sl + 1];
                        if ((a0 < lo && a1 < lo && a2 < lo) || (a0 >= hi && a1 >= hi && a2 >= hi)) continue;
                        var poly = new List<(int i, int j, int li)> { (t0, -1, -1), (t1, -1, -1), (t2, -1, -1) };
                        poly = Clip(poly, sl, true); if (poly.Count >= 3) poly = Clip(poly, sl + 1, false);
                        if (poly.Count < 3) continue;
                        int c0 = Mk(poly[0]);
                        for (int e = 1; e + 1 < poly.Count; e++) { mine.Add(c0); mine.Add(Mk(poly[e])); mine.Add(Mk(poly[e + 1])); mat.Add(sl == 1); }
                    }
                }
                var edgeUse = new Dictionary<(int, int), int>();
                for (int q = 0; q + 2 < mine.Count; q += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = mine[q + e], b = mine[q + (e + 1) % 3]; var key = a < b ? (a, b) : (b, a);
                        edgeUse[key] = edgeUse.TryGetValue(key, out int u) ? u + 1 : 1;
                    }
                for (int q = 0; q + 2 < mine.Count; q += 3)
                {
                    (mat[q / 3] ? trim : latex).AddRange(new[] { mine[q], mine[q + 1], mine[q + 2] });   // the body's winding: faces out
                    for (int e = 0; e < 3; e++)                                  // the lip: wherever the sleeve ends, a wall back down to the skin
                    {
                        int a = mine[q + e], b = mine[q + (e + 1) % 3];
                        if (edgeUse[a < b ? (a, b) : (b, a)] != 1) continue;
                        int ia = V.Count; V.Add(Skin[a]); D.Add(D[a]); BW.Add(BW[a]);
                        int ib = V.Count; V.Add(Skin[b]); D.Add(D[b]); BW.Add(BW[b]);
                        latex.AddRange(new[] { b, a, ia, b, ia, ib });
                    }
                }
                built += mine.Count / 3;

            }
            if (built == 0) { Object.DestroyImmediate(go); return null; }
            var mesh = new Mesh { name = arms ? "BAS_RobotGlovesMesh" : "BAS_RobotBootsMesh" };
            if (V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(V); mesh.subMeshCount = 2; mesh.SetTriangles(latex, 0); mesh.SetTriangles(trim, 1);
            mesh.boneWeights = BW.ToArray(); mesh.bindposes = bm.bindposes;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Inflated", 100f, D.ToArray(), null, null);
            var saved = SaveMesh(mesh, mesh.name);
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = body.rootBone; smr.bones = bones; smr.sharedMesh = saved;
            smr.sharedMaterials = new[] { SolidVinyl("BAS_BootLatex", new Color(0.045f, 0.045f, 0.055f), 0.96f), SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f) };
            smr.updateWhenOffscreen = false; smr.localBounds = body.localBounds;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Step($"robot {(arms ? "gloves" : "boots")}: {built} triangles");
            return smr;
        }
    }
}
