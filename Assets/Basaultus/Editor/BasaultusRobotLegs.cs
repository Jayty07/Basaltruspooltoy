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
            var honed = SolidVinyl("BAS_BladeEdge", new Color(0.97f, 0.98f, 1f), 1f);   // the polished bevels

            var bones = new List<Transform>();
            var V = new List<Vector3>(); var D = new List<Vector3>(); var BW = new List<BoneWeight>();
            var sub = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };   // steel, dark, orange, blade, honed edge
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
                Vector3 G = arms ? K + down * (2.8f * L) : new Vector3(A.x, 0.3f, A.z);   // the point: well past where the fingertips were / on the ground under the ankle
                float R = p.outline.Average();                                       // every part is sized from the limb's own thickness at the cut
                Vector3 nM = p.normal.normalized;                                    // the clamp's own frame (same as BuildLimbPortals)
                Vector3 aM = Vector3.Cross(nM, Mathf.Abs(nM.z) < 0.9f ? Vector3.forward : Vector3.up).normalized, bM = Vector3.Cross(nM, aM);
                int NO = p.outline.Length;
                float H = Mathf.Clamp(0.4f * p.radius, 12f, 22f);                   // the clamp's band height
                Vector3 OD(int i) { float th = -Mathf.PI + 2f * Mathf.PI * (i + 0.5f) / NO; return Mathf.Cos(th) * aM + Mathf.Sin(th) * bM; }

                // the joint housing (thigh / upper arm): a heavy shell following the limb's outline that swallows the whole clamp
                // (strap, hinge, latch, end plate) and swells with it; bevelled top and bottom, capped across the stump
                const float Mg = 7.5f;                                               // just past the slim clamp's latch block (6.2 cm out)
                var rings = new[] { (-H / 2f - 3f, Mg - 4.5f), (-H / 2f - 1f, Mg), (H / 2f + 1.5f, Mg), (H / 2f + 3.5f, Mg - 2.5f) };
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
                var bro = arms ? X : Z;                                               // arms: broad side across the hinge; legs: turned 90 deg, broad side front-to-back
                var zb = (bro - dv * Vector3.Dot(bro, dv)).normalized; var xb = Vector3.Cross(dv, zb);
                // cross-section (12 corners): honed edge, bevel line, fuller lip, centre (sunk into a fuller near the base), mirrored.
                // Bright polished bevels along both edges, a dark fuller groove down each face, serrated teeth on the back edge
                const int NS = 64, NC = 12; int s0 = V.Count;
                bool Fuller(float u) => u > 0.06f && u < 0.62f;
                for (int i = 0; i < NS; i++)
                {
                    float u = i / (float)NS;
                    float w = 0.7f * R * Mathf.Pow(1f - u, 0.2f) * (u > 0.7f ? Mathf.Lerp(1f, 0.04f, (u - 0.7f) / 0.3f) : 1f);   // a little narrower than the forearm / shin was
                    float h = 0.25f * R * Mathf.Pow(1f - u, 0.35f);
                    float wb = u > 0.06f && u < 0.42f ? w * (1f - 0.075f * (i % 4)) : w;    // the serrations: saw teeth raked toward the point
                    float hc = h * (Fuller(u) ? 0.55f : 1f);
                    var cpt = B0 + dv * (len * u);
                    var ring = new[] { zb * w, zb * (0.72f * w) + xb * (0.5f * h), zb * (0.28f * w) + xb * (0.9f * h), xb * hc, -zb * (0.28f * w) + xb * (0.9f * h),
                                       -zb * (0.72f * w) + xb * (0.5f * h), -zb * wb, -zb * (0.72f * w) - xb * (0.5f * h), -zb * (0.28f * w) - xb * (0.9f * h), -xb * hc,
                                       zb * (0.28f * w) - xb * (0.9f * h), zb * (0.72f * w) - xb * (0.5f * h) };
                    foreach (var r in ring) Add(cpt + r, Vector3.zero, bS);
                }
                int tip = Add(G, Vector3.zero, bS), top = Add(B0, Vector3.zero, bS);
                var bt = new List<int>(); var be = new List<int>(); var bf = new List<int>();
                for (int i = 0; i < NS - 1; i++)
                {
                    bool fu = Fuller(i / (float)NS) && Fuller((i + 1) / (float)NS);
                    for (int e = 0; e < NC; e++)
                    {
                        int a0 = s0 + i * NC + e, a1 = s0 + i * NC + (e + 1) % NC, b0 = a0 + NC, b1 = a1 + NC;
                        bool edge = e == 0 || e == 5 || e == 6 || e == 11, groove = fu && (e == 2 || e == 3 || e == 8 || e == 9);
                        (edge ? be : groove ? bf : bt).AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                    }
                }
                for (int e = 0; e < NC; e++)
                {
                    bool edge = e == 0 || e == 5 || e == 6 || e == 11;
                    (edge ? be : bt).AddRange(new[] { s0 + (NS - 1) * NC + e, tip, s0 + (NS - 1) * NC + (e + 1) % NC });
                    bt.AddRange(new[] { top, s0 + e, s0 + (e + 1) % NC });
                }
                Tris(sub[3], bt, B0, G); Tris(sub[4], be, B0, G); Tris(sub[1], bf, B0, G);
                made++;
            }
            if (made == 0) { Object.DestroyImmediate(go); return null; }

            var mesh = new Mesh { name = arms ? "BAS_RobotArmsMesh" : "BAS_RobotLegsMesh" };          // each its own: saving one under the other's name would delete it
            mesh.SetVertices(V);
            mesh.subMeshCount = 5; for (int k = 0; k < 5; k++) mesh.SetTriangles(sub[k], k);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * t.localToWorldMatrix).ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Inflated", 100f, D.ToArray(), null, null);
            var saved = SaveMesh(mesh, mesh.name);
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = bones[0]; smr.bones = bones.ToArray();               // bones first, then the mesh that uses them
            smr.sharedMesh = saved;
            smr.sharedMaterials = new[] { steel, dark, orange, blade, honed };
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (3f * s / Mathf.Max(bones[0].lossyScale.x, 1e-6f)));
            go.SetActive(false);                                               // shown by its toggle
            Step($"robot sword {(arms ? "arms" : "legs")}: {made}, {V.Count} vertices");
            return smr;
        }

        // thigh-high boots / upper-arm-high gloves: a glossy latex sleeve lifted off the body's own surface from the joint housing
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
                const float dBot = 2f;                                           // a little past the cut: tucked into the housing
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
