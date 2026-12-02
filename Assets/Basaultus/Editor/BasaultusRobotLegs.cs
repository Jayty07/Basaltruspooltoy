// Basaultus pooltoy - robot sword legs (and arms): with both leg (or elbow) clamps on, an articulated mechanical limb hangs from
// under each steel end plate and ends in a sword instead of a foot (or hand). The parts above the knee ride the thigh bone and the parts below ride the shin bone,
// so it bends exactly where the real limb does (walking, sitting, IK). A heavy joint housing swallows the whole clamp, big
// hinge knuckles on its sides at the knee / elbow, a short socket with an orange band -> a diamond-section blade starting at the joint and ending in a sharp point (on the ground under the ankle /
// past where the fingertips were). The hands and feet are gone. Grows with the inflation where it meets the plate.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_RobotLegs = "BAS_RobotLegs", P_RobotArms = "BAS_RobotArms";

        // arms: from the elbow plates, elbow hinge, the blade replacing forearm and hand
        static SkinnedMeshRenderer BuildRobotLegs(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, bool arms = false)
        {
            var go = NewNode(Prefix + (arms ? "RobotArms" : "RobotLegs"), root, root.position, root.rotation);
            var t = go.transform;
            var steel = SolidVinyl("BAS_PortalSteel", new Color(0.52f, 0.53f, 0.57f), 0.93f);
            var dark = SolidVinyl("BAS_RobotJoint", new Color(0.09f, 0.09f, 0.1f), 0.8f);
            var orange = SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f);
            var blade = SolidVinyl("BAS_BladeSteel", new Color(0.8f, 0.82f, 0.86f), 0.98f);

            var bones = new List<Transform>();
            var V = new List<Vector3>(); var D = new List<Vector3>(); var BW = new List<BoneWeight>();
            var sub = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };   // steel, dark, orange, blade
            Vector3 ToModel(Vector3 w) { var d = (w - root.position) / (0.01f * s); return new Vector3(xs * Vector3.Dot(d, right), Vector3.Dot(d, up), Vector3.Dot(d, fwd)); }
            int Bone(Transform b) { int k = bones.IndexOf(b); if (k < 0) { bones.Add(b); k = bones.Count - 1; } return k; }
            int Add(Vector3 m, Vector3 dm, int bone)
            {
                var w = ModelPoint(root, right, up, fwd, s, xs, m);
                V.Add(t.InverseTransformPoint(w)); D.Add(t.InverseTransformVector(ModelPoint(root, right, up, fwd, s, xs, m + dm) - w));
                BW.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                return V.Count - 1;
            }
            // triangles of one part, each turned to face away from the part's (shortened) axis
            void Tris(List<int> into, List<int> tri, Vector3 a, Vector3 b)
            {
                Vector3 wa = ModelPoint(root, right, up, fwd, s, xs, Vector3.Lerp(a, b, 0.1f)), wb = ModelPoint(root, right, up, fwd, s, xs, Vector3.Lerp(a, b, 0.9f));
                for (int q = 0; q + 2 < tri.Count; q += 3)
                {
                    Vector3 w0 = t.TransformPoint(V[tri[q]]), w1 = t.TransformPoint(V[tri[q + 1]]), w2 = t.TransformPoint(V[tri[q + 2]]);
                    var cen = (w0 + w1 + w2) / 3f; var ab = wb - wa;
                    float u = ab.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(cen - wa, ab) / ab.sqrMagnitude) : 0f;
                    bool flip = Vector3.Dot(Vector3.Cross(w1 - w0, w2 - w0), cen - (wa + ab * u)) < 0f;
                    into.Add(tri[q]); into.Add(flip ? tri[q + 2] : tri[q + 1]); into.Add(flip ? tri[q + 1] : tri[q + 2]);
                }
            }
            // a capped tube from a to b; the ends can move by dTop / dBot when inflated
            void Tube(int mat, Vector3 a, Vector3 b, float ra, float rb, int bone, Vector3 dTop, int segs = 20, Vector3 dBot = default)
            {
                var ax = (b - a).normalized;
                var p = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var q = Vector3.Cross(ax, p);
                int r0 = V.Count;
                for (int e = 0; e < 2; e++)
                    for (int i = 0; i < segs; i++)
                    {
                        float ang = 2f * Mathf.PI * i / segs;
                        Add((e == 0 ? a : b) + (Mathf.Cos(ang) * p + Mathf.Sin(ang) * q) * (e == 0 ? ra : rb), e == 0 ? dTop : dBot, bone);
                    }
                int ca = Add(a, dTop, bone), cb = Add(b, dBot, bone);
                var tri = new List<int>();
                for (int i = 0; i < segs; i++)
                {
                    int i1 = (i + 1) % segs;
                    tri.AddRange(new[] { r0 + i, r0 + segs + i, r0 + segs + i1, r0 + i, r0 + segs + i1, r0 + i1 });
                    tri.AddRange(new[] { ca, r0 + i1, r0 + i, cb, r0 + segs + i, r0 + segs + i1 });
                }
                Tris(sub[mat], tri, a, b);
            }
            // a box: centre, three axes (unit), half sizes
            void Box(int mat, Vector3 c, Vector3 ux, Vector3 uy, Vector3 uz, Vector3 h, int bone, Vector3 dm)
            {
                int b0 = V.Count;
                for (int k = 0; k < 8; k++)
                    Add(c + ux * (((k & 1) != 0 ? 1 : -1) * h.x) + uy * (((k & 2) != 0 ? 1 : -1) * h.y) + uz * (((k & 4) != 0 ? 1 : -1) * h.z), dm, bone);
                int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
                var tri = new List<int>();
                foreach (var f in faces) tri.AddRange(new[] { b0 + f[0], b0 + f[1], b0 + f[2], b0 + f[0], b0 + f[2], b0 + f[3] });
                Tris(sub[mat], tri, c, c);
            }

            int made = 0;
            var limbs = arms ? new[] { ("ArmL", "upper_arm.L", "forearm.L", "hand.L"), ("ArmR", "upper_arm.L.001", "forearm.L.001", "hand.L.001") }
                             : new[] { ("LegL", "thigh.L", "shin.L", "foot.L"), ("LegR", "thigh.R", "shin.R", "foot.R") };
            foreach (var (limb, thighN, shinN, footN) in limbs)
            {
                var p = LimbPortals.FirstOrDefault(x => x.name == limb);
                var thigh = FindDeep(root, thighN); var shin = FindDeep(root, shinN); var foot = FindDeep(root, footN);
                if (p.name == null || thigh == null || shin == null || foot == null) { Debug.LogWarning("[Basaultus] Robot legs: missing bones for " + limb); continue; }
                int bT = Bone(proxies.TryGetValue(thigh, out var pt) ? pt : thigh), bS = Bone(proxies.TryGetValue(shin, out var ps) ? ps : shin);
                // model-space layout from the rest pose ("down" = along the lower limb, away from the joint)
                Vector3 c = p.centre, dc = p.centreInflated - p.centre;
                Vector3 K = ToModel(shin.position), A = ToModel(foot.position);
                Vector3 down = (A - K).normalized;
                float L = Vector3.Distance(K, A);
                // the hinge axle: across the knee (left-right), or up-down through the elbow (arms bend forward in the T-pose)
                Vector3 hingeRef = arms ? Vector3.up : Vector3.right;
                Vector3 X = (hingeRef - down * Vector3.Dot(hingeRef, down)).normalized;
                // the piston side: in front of the knee, behind the elbow (where the extensor muscle would be)
                Vector3 Z = Vector3.Cross(X, down); if ((arms ? -Z.z : Z.z) < 0f) Z = -Z;
                Vector3 G = arms ? K + down * (2.1f * L) : new Vector3(A.x, 0.3f, A.z);   // the point: past the fingertips / on the ground under the ankle
                float R = p.outline.Average();                                       // every part is sized from the limb's own thickness at the cut
                Vector3 nM = p.normal.normalized;                                    // the clamp's own frame (same as BuildLimbPortals)
                Vector3 aM = Vector3.Cross(nM, Mathf.Abs(nM.z) < 0.9f ? Vector3.forward : Vector3.up).normalized, bM = Vector3.Cross(nM, aM);
                int NO = p.outline.Length;
                float H = Mathf.Clamp(0.4f * p.radius, 12f, 22f);                   // the clamp's band height
                Vector3 OD(int i) { float th = -Mathf.PI + 2f * Mathf.PI * (i + 0.5f) / NO; return Mathf.Cos(th) * aM + Mathf.Sin(th) * bM; }

                // the joint housing (thigh / upper arm): a heavy shell following the limb's outline that swallows the whole clamp
                // (strap, hinge, latch, end plate) and swells with it; bevelled top and bottom, capped across the stump
                const float Mg = 12f;                                                // past the latch block (10.6 cm out)
                var rings = new[] { (-H / 2f - 4f, Mg - 4f), (-H / 2f - 1.5f, Mg), (H / 2f + 2f, Mg), (H / 2f + 4.5f, Mg - 3f) };
                {
                    int h0 = V.Count; var ht = new List<int>();
                    foreach (var (hh, e) in rings)
                        for (int i = 0; i < NO; i++)
                        {
                            Vector3 pm = c + OD(i) * (p.outline[i] + e) + nM * hh, pi = p.centreInflated + OD(i) * (p.outlineInflated[i] + e) + nM * hh;
                            Add(pm, pi - pm, bT);
                        }
                    int cTop = Add(c + nM * rings[0].Item1, dc, bT), cBot = Add(c + nM * rings[rings.Length - 1].Item1, dc, bT);
                    for (int r = 0; r + 1 < rings.Length; r++)
                        for (int i = 0; i < NO; i++)
                        {
                            int i1 = (i + 1) % NO, q0 = h0 + r * NO + i, q1 = h0 + r * NO + i1, q2 = h0 + (r + 1) * NO + i1, q3 = h0 + (r + 1) * NO + i;
                            ht.AddRange(new[] { q0, q1, q2, q0, q2, q3 });
                        }
                    for (int i = 0; i < NO; i++)
                    {
                        int i1 = (i + 1) % NO;
                        ht.AddRange(new[] { cTop, h0 + i1, h0 + i, cBot, h0 + (rings.Length - 1) * NO + i, h0 + (rings.Length - 1) * NO + i1 });
                    }
                    Tris(sub[0], ht, c - nM * (0.625f * H), c + nM * (0.625f * H));
                    // an orange stripe round the housing's waist
                    int sr0 = V.Count; var st = new List<int>();
                    foreach (float hh in new[] { -1.6f, 1.6f })
                        for (int i = 0; i < NO; i++)
                        {
                            Vector3 pm = c + OD(i) * (p.outline[i] + Mg + 0.4f) + nM * hh, pi = p.centreInflated + OD(i) * (p.outlineInflated[i] + Mg + 0.4f) + nM * hh;
                            Add(pm, pi - pm, bT);
                        }
                    for (int i = 0; i < NO; i++) { int i1 = (i + 1) % NO; st.AddRange(new[] { sr0 + i, sr0 + i1, sr0 + NO + i1, sr0 + i, sr0 + NO + i1, sr0 + NO + i }); }
                    Tris(sub[2], st, c - nM * H, c + nM * H);
                }

                // the hinge: big knuckles on the housing's sides, centred on the knee / elbow, with an axle through them
                float Ext(float sd, bool infl)                                       // how far the housing reaches along +-X from the joint
                {
                    float m = 0f;
                    for (int i = 0; i < NO; i++)
                        m = Mathf.Max(m, Vector3.Dot((infl ? p.centreInflated : c) + OD(i) * ((infl ? p.outlineInflated[i] : p.outline[i]) + Mg) - K, X * sd));
                    return m;
                }
                float ePos = Ext(1f, false), eNeg = Ext(-1f, false), dPos = Ext(1f, true) - ePos, dNeg = Ext(-1f, true) - eNeg;
                Tube(1, K - X * (eNeg + 0.05f * R), K + X * (ePos + 0.05f * R), 0.42f * R, 0.42f * R, bS, -X * dNeg, 28, X * dPos);
                foreach (var (sd, ex, dx) in new[] { (1f, ePos, dPos), (-1f, eNeg, dNeg) })
                {
                    if (Vector3.Dot(X * sd, new Vector3(-Mathf.Sign(K.x), 0f, 0f)) > 0.5f) continue;   // no knuckle between the legs (they'd collide)
                    var mv = X * (sd * dx);
                    Tube(1, K + X * (sd * (ex - 0.1f * R)), K + X * (sd * (ex + 0.16f * R)), 0.66f * R, 0.62f * R, bT, mv, 32, mv);   // knuckle
                    Tube(0, K + X * (sd * (ex + 0.16f * R)), K + X * (sd * (ex + 0.24f * R)), 0.44f * R, 0.38f * R, bT, mv, 28, mv);  // its steel cap
                    Tube(2, K + X * (sd * (ex + 0.24f * R)), K + X * (sd * (ex + 0.32f * R)), 0.2f * R, 0.16f * R, bT, mv, 20, mv);   // orange bolt
                }

                // below the joint (shin / forearm): a short armoured socket with an orange band, then the blade
                var S = K + down * (0.75f * R);
                Tube(0, K, S, 0.74f * R, 0.68f * R, bS, Vector3.zero, 28);
                Tube(2, S - down * (0.16f * R), S, 0.72f * R, 0.7f * R, bS, Vector3.zero, 28);

                // the sword: diamond section, as broad as the old forearm / shin, tapering to a sharp point
                var B0 = S - down * (0.08f * R); var axis = G - B0;              // the blade starts at the joint
                float len = axis.magnitude; var dv = axis / len;
                var zb = (X - dv * Vector3.Dot(X, dv)).normalized; var xb = Vector3.Cross(dv, zb);   // broad side across the hinge, like the limb it replaces
                const int NS = 22; int s0 = V.Count;
                for (int i = 0; i < NS; i++)
                {
                    float u = i / (float)NS;
                    float w = 1.05f * R * Mathf.Pow(1f - u, 0.2f) * (u > 0.7f ? Mathf.Lerp(1f, 0.04f, (u - 0.7f) / 0.3f) : 1f);   // as wide as the forearm / shin was
                    float h = 0.36f * R * Mathf.Pow(1f - u, 0.35f);
                    var cpt = B0 + dv * (len * u);
                    Add(cpt + zb * w, Vector3.zero, bS); Add(cpt + xb * h, Vector3.zero, bS); Add(cpt - zb * w, Vector3.zero, bS); Add(cpt - xb * h, Vector3.zero, bS);
                }
                int tip = Add(G, Vector3.zero, bS), top = Add(B0, Vector3.zero, bS);
                var bt = new List<int>();
                for (int i = 0; i < NS - 1; i++)
                    for (int e = 0; e < 4; e++)
                    {
                        int a0 = s0 + i * 4 + e, a1 = s0 + i * 4 + (e + 1) % 4, b0 = a0 + 4, b1 = a1 + 4;
                        bt.AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                    }
                for (int e = 0; e < 4; e++) { bt.AddRange(new[] { s0 + (NS - 1) * 4 + e, tip, s0 + (NS - 1) * 4 + (e + 1) % 4 }); bt.AddRange(new[] { top, s0 + e, s0 + (e + 1) % 4 }); }
                Tris(sub[3], bt, B0, G);
                made++;
            }
            if (made == 0) { Object.DestroyImmediate(go); return null; }

            var mesh = new Mesh { name = "BAS_RobotLegsMesh" };
            mesh.SetVertices(V);
            mesh.subMeshCount = 4; for (int k = 0; k < 4; k++) mesh.SetTriangles(sub[k], k);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * t.localToWorldMatrix).ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Inflated", 100f, D.ToArray(), null, null);
            var saved = SaveMesh(mesh, mesh.name);
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = bones[0]; smr.bones = bones.ToArray();               // bones first, then the mesh that uses them
            smr.sharedMesh = saved;
            smr.sharedMaterials = new[] { steel, dark, orange, blade };
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (3f * s / Mathf.Max(bones[0].lossyScale.x, 1e-6f)));
            go.SetActive(false);                                               // shown by its toggle
            Step($"robot sword {(arms ? "arms" : "legs")}: {made}, {V.Count} vertices");
            return smr;
        }
    }
}
