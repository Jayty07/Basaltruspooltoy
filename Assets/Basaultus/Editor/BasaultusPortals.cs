// Basaultus pooltoy - limb portals: a heavy steel clamp just above each knee and elbow, shaped to the limb and pinching it, with
// a hinge at the back and a bolted clasp at the front; with a limb's portal on, the limb past the clamp is gone and a steel end
// plate with a big brass padlock emblem caps it. One menu toggle per limb (Restraints > Portals).
//
// VRChat: every vertex of the body (and of the horns / spikes mesh) carries its signed distance past each limb's cut plane,
//         baked into UV2 (arms) and UV3 (legs) in the rest pose; the vinyl shader discards whatever lies past an active cut,
//         per pixel, so the cut is a clean plane that follows the limb, inflated or not.
// Resonite: the same rings; "Build for Resonite" splits the limbs off at the cuts into renderers of their own (SplitPastCuts), and
// the toggle switches those off.
// The rings follow the limb (skinned to the visible upper arm / thigh) and grow with the inflation ("Inflated" blend shape).
// Cut planes measured on the model: tools/portal_data.py -> BasaultusPortalData.cs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        static List<SkinnedMeshRenderer> portalRings;                         // this build's rings (they inflate with the body)
        static string PortalParam(string limb) => "BAS_Portal" + limb;           // BAS_PortalArmL ...
        static string PortalLabel(string limb) => (limb.EndsWith("L") ? "Left " : "Right ") +
            (limb.StartsWith("Shoulder") ? "Shoulder" : limb.StartsWith("Arm") ? "Elbow" : "Knee");

        static List<(string limb, SkinnedMeshRenderer smr)> BuildLimbPortals(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var list = new List<(string, SkinnedMeshRenderer)>();
            var brass = SolidVinyl("BAS_RestraintLock", new Color(0.82f, 0.68f, 0.32f), 0.9f);
            var keyDark = SolidVinyl("BAS_RestraintLatex", new Color(0.03f, 0.03f, 0.035f), 0.96f);
            var steel = SolidVinyl("BAS_PortalSteel", new Color(0.52f, 0.53f, 0.57f), 0.93f);
            foreach (var p in LimbPortals)
            {
                var orig = FindDeep(root, p.bone);
                if (orig == null) { Debug.LogWarning("[Basaultus] Limb portal: bone " + p.bone + " not found"); continue; }
                var bone = proxies.TryGetValue(orig, out var px) ? px : orig;
                var go = NewNode(Prefix + "Portal" + p.name, root, root.position, root.rotation);
                var t = go.transform;
                // everything is laid out in model cm (basis as in tools/portal_data.py), then mapped to the scene
                Vector3 nM = p.normal.normalized;
                Vector3 aM = Vector3.Cross(nM, Mathf.Abs(nM.z) < 0.9f ? Vector3.forward : Vector3.up).normalized, bM = Vector3.Cross(nM, aM);
                int NO = p.outline.Length;
                float Outline(float[] o, float th)
                {
                    float u = (th + Mathf.PI) / (2f * Mathf.PI) * NO - 0.5f;
                    int i0 = Mathf.FloorToInt(u); float f = u - i0;
                    return Mathf.Lerp(o[((i0 % NO) + NO) % NO], o[(((i0 + 1) % NO) + NO) % NO], f);
                }
                Vector3 Dir(float th) => Mathf.Cos(th) * aM + Mathf.Sin(th) * bM;
                // a point on the clamp: angle round the limb, offset out from the limb's surface, height along the limb (cm)
                Vector3 OnLimb(float th, float dr, float h, bool infl) =>
                    (infl ? p.centreInflated : p.centre) + Dir(th) * (Outline(infl ? p.outlineInflated : p.outline, th) + dr) + nM * h;
                // a point in a rigid frame riding the clamp at angle th (radial, tangential, axial cm from the limb surface)
                Vector3 OnFrame(float th, Vector3 local, bool infl)
                {
                    var u = Dir(th); var tg = Vector3.Cross(nM, u);
                    return (infl ? p.centreInflated : p.centre) + u * (Outline(infl ? p.outlineInflated : p.outline, th) + local.x) + tg * local.y + nM * local.z;
                }

                var V = new List<Vector3>(); var D = new List<Vector3>(); var UV = new List<Vector2>(); var metal = new List<int>(); var lockT = new List<int>(); var keyT = new List<int>();
                int Add(Vector3 restM, Vector3 inflM, Vector2 uv)
                {
                    var w = ModelPoint(root, right, up, fwd, s, xs, restM); var wi = ModelPoint(root, right, up, fwd, s, xs, inflM);
                    V.Add(t.InverseTransformPoint(w)); D.Add(t.InverseTransformVector(wi - w)); UV.Add(uv);
                    return V.Count - 1;
                }
                // flips a run of triangles if they face in (checked on the first one against a point that's inside)
                void Orient(List<int> tris, int from, Vector3 insideM)
                {
                    if (from + 2 >= tris.Count) return;
                    Vector3 w0 = t.TransformPoint(V[tris[from]]), w1 = t.TransformPoint(V[tris[from + 1]]), w2 = t.TransformPoint(V[tris[from + 2]]);
                    var inside = ModelPoint(root, right, up, fwd, s, xs, insideM);
                    if (Vector3.Dot(Vector3.Cross(w1 - w0, w2 - w0), (w0 + w1 + w2) / 3f - inside) < 0f)
                        for (int q = from; q + 2 < tris.Count; q += 3) { int tmp = tris[q + 1]; tris[q + 1] = tris[q + 2]; tris[q + 2] = tmp; }
                }

                float H = Mathf.Clamp(0.4f * p.radius, 12f, 22f), T = 2.4f;   // a slim strap hugging the limb
                // ---- the band: a thick steel strap following the limb's outline, raised lips top and bottom, pinching the vinyl
                var prof = new[] { new Vector2(-0.8f, -H / 2), new Vector2(T + 0.9f, -H / 2), new Vector2(T + 0.9f, -H / 2 + 1.6f), new Vector2(T, -H / 2 + 2.2f),
                                   new Vector2(T, H / 2 - 2.2f), new Vector2(T + 0.9f, H / 2 - 1.6f), new Vector2(T + 0.9f, H / 2), new Vector2(-0.8f, H / 2) };
                const int NA = 96; int NP = prof.Length, b0 = V.Count, t0 = metal.Count;
                for (int i = 0; i < NA; i++)
                {
                    float th = -Mathf.PI + 2f * Mathf.PI * i / NA;
                    foreach (var pr in prof) Add(OnLimb(th, pr.x, pr.y, false), OnLimb(th, pr.x, pr.y, true), new Vector2(i / (float)NA, pr.y / H + 0.5f));
                }
                for (int i = 0; i < NA; i++)
                    for (int j = 0; j < NP; j++)
                    {
                        int p0 = b0 + i * NP + j, p1 = b0 + ((i + 1) % NA) * NP + j, p2 = b0 + ((i + 1) % NA) * NP + (j + 1) % NP, p3 = b0 + i * NP + (j + 1) % NP;
                        metal.AddRange(new[] { p0, p1, p2, p0, p2, p3 });
                    }
                // orient on an outer-face triangle (profile segment 3 -> 4 is the strap's outside)
                {
                    int tri = t0 + 3 * 6;                                       // i = 0, j = 3
                    var tmp = metal.GetRange(tri, 3); metal.RemoveRange(tri, 3); metal.InsertRange(t0, tmp);
                    Orient(metal, t0, p.centre);
                }

                // ---- the hinge at the back: a fat knuckled pin standing proud of the strap
                float thH = Mathf.PI / 2f, thC = -Mathf.PI / 2f;
                {
                    const int CS = 18, CH = 9; int h0 = V.Count, ht0 = metal.Count;
                    for (int k = 0; k <= CH; k++)
                    {
                        float z = -H * 0.52f + H * 1.04f * k / CH;
                        float rr = 1.4f + ((k % 3 == 0) ? 0.25f : 0f);           // knuckles
                        for (int j = 0; j < CS; j++)
                        {
                            float a = 2f * Mathf.PI * j / CS;
                            var loc = new Vector3(T + 1.4f + rr * Mathf.Cos(a), rr * Mathf.Sin(a), z);
                            Add(OnFrame(thH, loc, false), OnFrame(thH, loc, true), new Vector2(j / (float)CS, k / (float)CH));
                        }
                    }
                    for (int k = 0; k < CH; k++)
                        for (int j = 0; j < CS; j++)
                        {
                            int q0 = h0 + k * CS + j, q1 = h0 + k * CS + (j + 1) % CS, q2 = h0 + (k + 1) * CS + (j + 1) % CS, q3 = h0 + (k + 1) * CS + j;
                            metal.AddRange(new[] { q0, q1, q2, q0, q2, q3 });
                        }
                    for (int e = 0; e < 2; e++)                                   // end caps
                    {
                        int ring = h0 + (e == 0 ? 0 : CH * CS);
                        var cz = new Vector3(T + 1.4f, 0f, e == 0 ? -H * 0.52f : H * 0.52f);
                        int cc = Add(OnFrame(thH, cz, false), OnFrame(thH, cz, true), new Vector2(0.5f, 0.5f));
                        int capStart = metal.Count;
                        for (int j = 0; j < CS; j++) metal.AddRange(new[] { cc, ring + j, ring + (j + 1) % CS });
                        Orient(metal, capStart, OnFrame(thH, new Vector3(T + 1.4f, 0f, 0f), false));
                    }
                    Orient(metal, ht0, OnFrame(thH, new Vector3(T + 1.4f, 0f, -H * 0.52f + H * 1.04f * 0.5f / CH), false));
                }

                // ---- the clasp at the front: a heavy latch block with two bolt heads
                {
                    float w = 6.5f, dep = 2.8f, hh = H * 0.8f;
                    var c0 = new Vector3(T + dep / 2f, 0f, 0f);
                    void Box(Vector3 centre, Vector3 size)
                    {
                        var corners = new Vector3[8];
                        for (int k = 0; k < 8; k++)
                            corners[k] = centre + new Vector3(((k & 1) != 0 ? 0.5f : -0.5f) * size.x, ((k & 2) != 0 ? 0.5f : -0.5f) * size.y, ((k & 4) != 0 ? 0.5f : -0.5f) * size.z);
                        int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
                        foreach (var f in faces)
                        {
                            int s0 = V.Count;
                            foreach (int k in f) Add(OnFrame(thC, corners[k], false), OnFrame(thC, corners[k], true), new Vector2((k & 1), (k & 4) >> 2));
                            int start = metal.Count;
                            metal.AddRange(new[] { s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 });
                            Orient(metal, start, OnFrame(thC, centre, false));
                        }
                    }
                    Box(c0, new Vector3(dep, w, hh));                                       // the latch block
                    Box(new Vector3(T + dep + 0.5f, 0f, hh * 0.25f), new Vector3(1.0f, 2.2f, 2.2f));     // bolt heads
                    Box(new Vector3(T + dep + 0.5f, 0f, -hh * 0.25f), new Vector3(1.0f, 2.2f, 2.2f));
                    Box(new Vector3(T + dep * 0.5f, 0f, 0f), new Vector3(dep * 0.7f, w + 2.4f, 1.6f));  // the seam bar across it
                }

                // ---- the end plate: steel across the cut, inside the strap, facing out of the stump
                {
                    int cc = Add(p.centre + nM * 0.3f, p.centreInflated + nM * 0.3f, new Vector2(0.5f, 0.5f));
                    const int DS = 64; int pt0 = metal.Count;
                    for (int i = 0; i < DS; i++)
                    {
                        float th = -Mathf.PI + 2f * Mathf.PI * i / DS;
                        Add(OnLimb(th, 0.2f, 0.3f, false), OnLimb(th, 0.2f, 0.3f, true), new Vector2(0.5f + 0.5f * Mathf.Cos(th), 0.5f + 0.5f * Mathf.Sin(th)));
                    }
                    for (int i = 0; i < DS; i++) metal.AddRange(new[] { cc, cc + 1 + i, cc + 1 + (i + 1) % DS });
                    Orient(metal, pt0, p.centre - nM * 10f);                    // seen from outside the stump
                }

                // ---- the lock emblem in the middle of the plate: a big raised brass padlock with a dark keyhole
                {
                    float kL = Mathf.Clamp(p.radius * 0.09f, 2.5f, 4.5f);                 // padlock size: 5 cm wide x kL
                    Vector3 wC = ModelPoint(root, right, up, fwd, s, xs, p.centre), wCi = ModelPoint(root, right, up, fwd, s, xs, p.centreInflated);
                    Vector3 wN = ModelDir(right, up, fwd, xs, nM);
                    Vector3 refUp = Mathf.Abs(Vector3.Dot(wN, up)) < 0.8f ? up : fwd;      // shackle up on the arms, forward on the legs
                    Vector3 lockUp = (refUp - wN * Vector3.Dot(refUp, wN)).normalized;
                    float cmW = 0.01f * s * kL;
                    var lockC = wC + wN * (0.3f * 0.01f * s + 1.2f * cmW) - lockUp * (0.8f * cmW);  // sits on the plate, centred with its shackle
                    var tmpV = new List<Vector3>(); var tmpN = new List<Vector3>(); var tmpT = new List<int>();
                    Padlock(tmpV, tmpN, tmpT, null, lockC, lockUp, wN, cmW);
                    var move = t.InverseTransformVector(wCi - wC);                         // rides the plate's centre as it inflates
                    int l0 = V.Count;
                    foreach (var w in tmpV) { V.Add(t.InverseTransformPoint(w)); D.Add(move); UV.Add(Vector2.zero); }
                    foreach (int ti in tmpT) lockT.Add(l0 + ti);
                    // keyhole: a round hole over a tapering slot, just proud of the padlock's face
                    var side = Vector3.Cross(lockUp, wN);
                    var kc = lockC + wN * (1.2f * cmW + 0.02f * cmW) + lockUp * (0.35f * cmW);
                    int k0 = V.Count; V.Add(t.InverseTransformPoint(kc)); D.Add(move); UV.Add(Vector2.zero);
                    const int KS = 14;
                    for (int i = 0; i < KS; i++)
                    {
                        float ang = 2f * Mathf.PI * i / KS;
                        V.Add(t.InverseTransformPoint(kc + (side * Mathf.Cos(ang) + lockUp * Mathf.Sin(ang)) * (0.5f * cmW))); D.Add(move); UV.Add(Vector2.zero);
                    }
                    int kt0 = keyT.Count;
                    for (int i = 0; i < KS; i++) keyT.AddRange(new[] { k0, k0 + 1 + i, k0 + 1 + (i + 1) % KS });
                    int q0 = V.Count;
                    foreach (var off in new[] { side * 0.22f - lockUp * 0.1f, -side * 0.22f - lockUp * 0.1f, -side * 0.38f - lockUp * 1.35f, side * 0.38f - lockUp * 1.35f })
                    { V.Add(t.InverseTransformPoint(kc + off * cmW)); D.Add(move); UV.Add(Vector2.zero); }
                    keyT.AddRange(new[] { q0, q0 + 1, q0 + 2, q0, q0 + 2, q0 + 3 });
                    // face out of the plate
                    for (int q = kt0; q + 2 < keyT.Count; q += 3)
                    {
                        Vector3 w0 = t.TransformPoint(V[keyT[q]]), w1 = t.TransformPoint(V[keyT[q + 1]]), w2 = t.TransformPoint(V[keyT[q + 2]]);
                        if (Vector3.Dot(Vector3.Cross(w1 - w0, w2 - w0), wN) < 0f) { int tmp = keyT[q + 1]; keyT[q + 1] = keyT[q + 2]; keyT[q + 2] = tmp; }
                    }
                }

                var mesh = new Mesh { name = "BAS_Portal" + p.name + "Mesh" };
                mesh.SetVertices(V); mesh.SetUVs(0, UV);
                mesh.subMeshCount = 3; mesh.SetTriangles(metal, 0); mesh.SetTriangles(lockT, 1); mesh.SetTriangles(keyT, 2);
                mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1f }, V.Count).ToArray();
                mesh.bindposes = new[] { bone.worldToLocalMatrix * t.localToWorldMatrix };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                mesh.AddBlendShapeFrame("Inflated", 100f, D.ToArray(), null, null);
                var saved = SaveMesh(mesh, mesh.name);
                var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
                smr.rootBone = bone; smr.bones = new[] { bone };                 // bones first, then the mesh that uses them
                smr.sharedMesh = saved;
                smr.sharedMaterials = new[] { steel, brass, keyDark };
                smr.updateWhenOffscreen = false;
                float big = p.radiusInflated * 0.03f * s / Mathf.Max(bone.lossyScale.x, 1e-6f);
                smr.localBounds = new Bounds(Vector3.zero, Vector3.one * big);
                go.SetActive(false);                                           // shown by its toggle
                list.Add((p.name, smr));
            }
            Step($"limb portals: {list.Count} rings");
            return list;
        }

        // signed distance (m, rest pose) past each limb's cut into UV2 (elbows L, R), UV3 (knees L, R), UV4 (shoulders L, R); -1 off the limb
        static void BakePortalUVs(SkinnedMeshRenderer smr, Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            if (smr == null || smr.sharedMesh == null) return;
            var mesh = smr.sharedMesh;
            var bw = mesh.boneWeights;
            if (bw == null || bw.Length != mesh.vertexCount) return;
            var verts = mesh.vertices; var bones = smr.bones; var l2w = smr.transform.localToWorldMatrix;
            int nl = LimbPortals.Length;
            var cut = new Vector3[nl]; var nrm = new Vector3[nl]; var member = new bool[nl][];
            for (int k = 0; k < nl; k++)
            {
                var p = LimbPortals[k];
                var orig = FindDeep(root, p.bone);
                var vis = orig != null && proxies.TryGetValue(orig, out var px) ? px : orig;
                cut[k] = ModelPoint(root, right, up, fwd, s, xs, p.centre); nrm[k] = ModelDir(right, up, fwd, xs, p.normal);
                member[k] = bones.Select(bn => bn != null && vis != null && (bn == vis || bn.IsChildOf(vis) || (orig != null && (bn == orig || bn.IsChildOf(orig))))).ToArray();
            }
            float Wt(BoneWeight b, bool[] m) =>
                (b.boneIndex0 < m.Length && m[b.boneIndex0] ? b.weight0 : 0f) + (b.boneIndex1 < m.Length && m[b.boneIndex1] ? b.weight1 : 0f) +
                (b.boneIndex2 < m.Length && m[b.boneIndex2] ? b.weight2 : 0f) + (b.boneIndex3 < m.Length && m[b.boneIndex3] ? b.weight3 : 0f);
            var uv2 = new List<Vector2>(verts.Length); var uv3 = new List<Vector2>(verts.Length); var uv4 = new List<Vector2>(verts.Length);
            var d = new float[nl];
            int past = 0;
            for (int v = 0; v < verts.Length; v++)
            {
                var w = l2w.MultiplyPoint3x4(verts[v]);
                for (int k = 0; k < nl; k++) { d[k] = Wt(bw[v], member[k]) > 0.5f ? Vector3.Dot(w - cut[k], nrm[k]) : -1f; if (d[k] > 0f) past++; }
                uv2.Add(new Vector2(d[0], nl > 1 ? d[1] : -1f)); uv3.Add(new Vector2(nl > 2 ? d[2] : -1f, nl > 3 ? d[3] : -1f));
                uv4.Add(new Vector2(nl > 4 ? d[4] : -1f, nl > 5 ? d[5] : -1f));
            }
            mesh.SetUVs(2, uv2); mesh.SetUVs(3, uv3); mesh.SetUVs(4, uv4);
            EditorUtility.SetDirty(mesh);
            Step($"limb portal cuts baked into {mesh.name}: {past} vertex-limb pairs past a cut");
        }

        // the same for an unskinned mesh riding a bone (the ball mitts): every vertex belongs to its parent bone
        static void BakePortalUVsRigid(MeshFilter mf, Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            if (mf == null || mf.sharedMesh == null) return;
            var mesh = mf.sharedMesh; var verts = mesh.vertices; var l2w = mf.transform.localToWorldMatrix;
            int nl = LimbPortals.Length;
            var d = new float[6];
            var cut = new Vector3[nl]; var nrm = new Vector3[nl]; var on = new bool[nl];
            for (int k = 0; k < nl; k++)
            {
                var p = LimbPortals[k];
                var orig = FindDeep(root, p.bone);
                var vis = orig != null && proxies.TryGetValue(orig, out var px) ? px : orig;
                on[k] = (vis != null && mf.transform.IsChildOf(vis)) || (orig != null && mf.transform.IsChildOf(orig));
                cut[k] = ModelPoint(root, right, up, fwd, s, xs, p.centre); nrm[k] = ModelDir(right, up, fwd, xs, p.normal);
            }
            var uv2 = new List<Vector2>(); var uv3 = new List<Vector2>(); var uv4 = new List<Vector2>();
            foreach (var v in verts)
            {
                var w = l2w.MultiplyPoint3x4(v);
                for (int k = 0; k < 6; k++) d[k] = k < nl && on[k] ? Vector3.Dot(w - cut[k], nrm[k]) : -1f;
                uv2.Add(new Vector2(d[0], d[1])); uv3.Add(new Vector2(d[2], d[3])); uv4.Add(new Vector2(d[4], d[5]));
            }
            mesh.SetUVs(2, uv2); mesh.SetUVs(3, uv3); mesh.SetUVs(4, uv4);
            EditorUtility.SetDirty(mesh);
        }

        // Resonite has no shader that can hide one limb (its slicing material cuts the whole body along an endless plane), so there
        // the limbs past each cut become renderers of their own, children of the original one: hiding a limb is just switching its
        // slot off. The forearm piece sits inside the shoulder piece, so a shoulder cut takes the whole arm along.
        static readonly string[] SplitOrder = { "ShoulderL", "ShoulderR", "ArmL", "ArmR", "LegL", "LegR" };
        static string SplitName(string limb, string kind) => Prefix + "Past" + limb + "_" + kind;

        static int SplitPastCuts(SkinnedMeshRenderer smr, string kind)
        {
            if (smr == null || smr.sharedMesh == null) return 0;
            var src = smr.sharedMesh; int nv = src.vertexCount;
            var dist = new[] { new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            for (int c = 0; c < 3; c++) { src.GetUVs(2 + c, dist[c]); if (dist[c].Count != nv) return 0; }     // no cuts baked: nothing to split
            // the piece each triangle belongs to: past the elbow or knee cut first, then the shoulder; -1 = stays
            int Limb(string name) => System.Array.FindIndex(LimbPortals, p => p.name == name);
            float Past(int v, int k) => k < 0 ? -1f : dist[k / 2][v][k % 2];
            var order = new[] { "ArmL", "ArmR", "LegL", "LegR", "ShoulderL", "ShoulderR" }.Select(n => (name: n, k: Limb(n))).ToArray();
            int ns = src.subMeshCount;
            var main = new List<int>[ns]; var piece = order.ToDictionary(x => x.name, x => new List<int>[ns]);
            for (int sm = 0; sm < ns; sm++)
            {
                main[sm] = new List<int>(); foreach (var x in order) piece[x.name][sm] = new List<int>();
                var t = src.GetTriangles(sm);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var to = main[sm];
                    foreach (var x in order)
                        if (Past(t[i], x.k) + Past(t[i + 1], x.k) + Past(t[i + 2], x.k) > 0f) { to = piece[x.name][sm]; break; }
                    to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]);
                }
            }
            if (piece.Values.All(p => p.All(l => l.Count == 0))) return 0;

            var made = new Dictionary<string, Transform>();
            foreach (var limb in SplitOrder)
            {
                var tris = piece[limb];
                if (tris.All(l => l.Count == 0)) continue;
                var go = new GameObject(SplitName(limb, kind));
                Undo.RegisterCreatedObjectUndo(go, "Limb piece");
                go.transform.SetParent(limb.StartsWith("Arm") && made.TryGetValue("Shoulder" + limb.Substring(3), out var sh) ? sh : smr.transform, false);
                made[limb] = go.transform;
                var used = Enumerable.Range(0, ns).Where(k => tris[k].Count > 0).ToArray();
                var mesh = SaveMesh(SubsetMesh(src, used.Select(k => tris[k]).ToArray()), SplitName(limb, kind));
                var r = Undo.AddComponent<SkinnedMeshRenderer>(go);
                r.rootBone = smr.rootBone; r.bones = smr.bones; r.sharedMesh = mesh;
                var mats = smr.sharedMaterials;
                r.sharedMaterials = used.Select(k => mats[Mathf.Min(k, mats.Length - 1)]).ToArray();
                r.localBounds = smr.localBounds; r.updateWhenOffscreen = smr.updateWhenOffscreen;
                for (int b = 0; b < mesh.blendShapeCount; b++) r.SetBlendShapeWeight(b, smr.GetBlendShapeWeight(b));
            }
            // what's left; the body's copy keeps its name, so Clean still puts the model's own mesh back
            string keepName = src.name;
            var rest = SaveMesh(SubsetMesh(src, main), Prefix + kind + "Main");
            if (keepName.StartsWith(JiggleMeshPrefix)) { rest.name = keepName; EditorUtility.SetDirty(rest); }
            Undo.RecordObject(smr, "Split limbs");
            smr.sharedMesh = rest;
            Step($"{kind}: {made.Count} limb pieces split off at the clamps");
            return made.Count;
        }

        // a copy of the mesh with only these triangles (one list per submesh) and the vertices they use
        static Mesh SubsetMesh(Mesh src, List<int>[] tris)
        {
            int nv = src.vertexCount;
            var map = Enumerable.Repeat(-1, nv).ToArray(); var keep = new List<int>();
            var nt = new int[tris.Length][];
            for (int k = 0; k < tris.Length; k++)
            {
                nt[k] = new int[tris[k].Count];
                for (int i = 0; i < nt[k].Length; i++)
                {
                    int v = tris[k][i];
                    if (map[v] < 0) { map[v] = keep.Count; keep.Add(v); }
                    nt[k][i] = map[v];
                }
            }
            T[] Pick<T>(T[] a) { var r = new T[keep.Count]; for (int i = 0; i < r.Length; i++) r[i] = a[keep[i]]; return r; }
            var m = new Mesh();
            if (keep.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = Pick(src.vertices);
            var nrm = src.normals; if (nrm.Length == nv) m.normals = Pick(nrm);
            var tan = src.tangents; if (tan.Length == nv) m.tangents = Pick(tan);
            var uv = src.uv; if (uv.Length == nv) m.uv = Pick(uv);
            m.boneWeights = Pick(src.boneWeights); m.bindposes = src.bindposes;
            m.subMeshCount = nt.Length;
            for (int k = 0; k < nt.Length; k++) m.SetTriangles(nt[k], k);
            var dv = new Vector3[nv]; var dn = new Vector3[nv]; var dt = new Vector3[nv];
            for (int b = 0; b < src.blendShapeCount; b++)
                for (int f = 0; f < src.GetBlendShapeFrameCount(b); f++)
                {
                    src.GetBlendShapeFrameVertices(b, f, dv, dn, dt);
                    m.AddBlendShapeFrame(src.GetBlendShapeName(b), src.GetBlendShapeFrameWeight(b, f), Pick(dv), Pick(dn), Pick(dt));
                }
            m.RecalculateBounds();
            return m;
        }

        // the body needs its own mesh copy for the baked cuts (the same copy muscle jiggle uses; Clean restores the original)
        static void EnsureBodyMeshCopy(SkinnedMeshRenderer body)
        {
            if (body == null || body.sharedMesh == null || body.sharedMesh.name.StartsWith(JiggleMeshPrefix)) return;
            var src = body.sharedMesh;
            var mesh = Object.Instantiate(src);
            mesh.name = JiggleMeshPrefix + src.name;
            string path = Folder("Generated") + "/BAS_BodyJiggle.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Undo.RecordObject(body, "Body mesh copy");
            body.sharedMesh = mesh;
        }

        // FX: robot limbs: on, the robot shows, those limbs' clamps show and their cuts turn on (a later layer, so it wins over the
        // per-limb toggles while on; off, it lets them through again)
        static void BuildRobotLayer(AnimatorController fx, Transform root, SkinnedMeshRenderer robot, string param, string[] limbs,
                                    List<Renderer> renderers, List<(string limb, SkinnedMeshRenderer smr)> portals)
        {
            Param(fx, param, AnimatorControllerParameterType.Bool);
            string rp = AnimationUtility.CalculateTransformPath(robot.transform, root);
            var k1 = new List<(string, System.Type, string, float)> { (rp, typeof(GameObject), "m_IsActive", 1f) };
            foreach (var limb in limbs)
            {
                var ring = portals.FirstOrDefault(x => x.limb == limb).smr;
                if (ring != null) k1.Add((AnimationUtility.CalculateTransformPath(ring.transform, root), typeof(GameObject), "m_IsActive", 1f));
                foreach (var r in renderers)
                    if (r != null) k1.Add((AnimationUtility.CalculateTransformPath(r.transform, root), r.GetType(), "material._Portal" + limb, 1f));
            }
            var off = Clip(param + "_Off", (rp, typeof(GameObject), "m_IsActive", 0f));
            var on = Clip(param + "_On", k1.ToArray());
            var sm = NewLayer(fx, "BAS " + param.Replace("BAS_", ""));
            var sOff = St(sm, "Off", off, 300, 0);
            var sOn = St(sm, "On", on, 300, 120);
            sm.defaultState = sOff;
            Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, param);
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
        }

        // FX: one layer per limb: the ring shows and the cut turns on (body + horns/spikes materials)
        static void BuildPortalLayers(AnimatorController fx, Transform root, List<Renderer> renderers, List<(string limb, SkinnedMeshRenderer smr)> portals)
        {
            Step("FX: limb portal layers");
            foreach (var (limb, smr) in portals)
            {
                string param = PortalParam(limb);
                Param(fx, param, AnimatorControllerParameterType.Bool);
                var k0 = new List<(string, System.Type, string, float)>(); var k1 = new List<(string, System.Type, string, float)>();
                string rp = AnimationUtility.CalculateTransformPath(smr.transform, root);
                k0.Add((rp, typeof(GameObject), "m_IsActive", 0f)); k1.Add((rp, typeof(GameObject), "m_IsActive", 1f));
                foreach (var r in renderers)                                   // everything carrying the baked cuts
                {
                    if (r == null) continue;
                    string path = AnimationUtility.CalculateTransformPath(r.transform, root);
                    k0.Add((path, r.GetType(), "material._Portal" + limb, 0f)); k1.Add((path, r.GetType(), "material._Portal" + limb, 1f));
                }
                var off = Clip("BAS_Portal" + limb + "_Off", k0.ToArray());
                var on = Clip("BAS_Portal" + limb + "_On", k1.ToArray());
                var sm = NewLayer(fx, "BAS Portal " + limb);
                var sOff = St(sm, "Off", off, 300, 0);
                var sOn = St(sm, "On", on, 300, 120);
                sm.defaultState = sOff;
                Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, param);
                Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
            }
        }
    }
}
