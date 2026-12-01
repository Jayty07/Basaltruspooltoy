// Basaultus pooltoy - robot sword legs (and arms): with both leg (or elbow) clamps on, an articulated mechanical limb hangs from
// under each steel end plate and ends in a sword instead of a foot (or hand). The parts above the knee ride the thigh bone and the parts below ride the shin bone,
// so the robot leg bends at the knee exactly where the real leg does (walking, sitting, IK). Mount -> side brackets -> knee
// axle with bolt caps -> armoured shin strut (orange band) -> hydraulic piston across the knee -> crossguard and collar ->
// a diamond-section blade whose tip meets the ground under the ankle. Grows with the inflation where it meets the plate.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_RobotLegs = "BAS_RobotLegs", P_RobotArms = "BAS_RobotArms";

        // arms: from the elbow plates, elbow hinge, forearm strut, the sword replacing the hand (it rides the hand bone, so the wrist aims it)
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
            // a capped tube from a to b; the top end (a) can move by dTop when inflated
            void Tube(int mat, Vector3 a, Vector3 b, float ra, float rb, int bone, Vector3 dTop, int segs = 20)
            {
                var ax = (b - a).normalized;
                var p = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var q = Vector3.Cross(ax, p);
                int r0 = V.Count;
                for (int e = 0; e < 2; e++)
                    for (int i = 0; i < segs; i++)
                    {
                        float ang = 2f * Mathf.PI * i / segs;
                        Add((e == 0 ? a : b) + (Mathf.Cos(ang) * p + Mathf.Sin(ang) * q) * (e == 0 ? ra : rb), e == 0 ? dTop : Vector3.zero, bone);
                    }
                int ca = Add(a, dTop, bone), cb = Add(b, Vector3.zero, bone);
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
                int bE = arms ? Bone(proxies.TryGetValue(foot, out var pf) ? pf : foot) : bS;   // what the sword rides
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
                Vector3 G = arms ? A + down * (1.45f * L) : new Vector3(A.x, 0.3f, A.z);   // the sword's point
                float k = Mathf.Clamp(p.radius / 48f, 0.55f, 1.2f);                  // part size from the limb's size
                var S = K + down * ((arms ? 0.55f : 0.42f) * L);                     // bottom of the strut

                // above the knee (thigh): mount from under the plate, side brackets down to the axle, the piston's cylinder
                Tube(0, c + p.normal * 0.5f, K, 22f * k, 14f * k, bT, dc, 24);
                var mid = Vector3.Lerp(c, K, 0.45f); var bracketDir = (c - K).normalized; float bl = Vector3.Distance(c, K) * 0.55f + 6f * k;
                foreach (float sd in new[] { -1f, 1f })
                    Box(0, mid + X * (sd * 15f * k), X, Z, bracketDir, new Vector3(1.4f * k, 8f * k, bl), bT, dc * 0.5f);
                var pistonTop = c + Z * (16f * k) + p.normal * 3f; var pistonMid = K + Z * (15f * k) + down * (4f * k);
                Tube(1, pistonTop, pistonMid, 3.6f * k, 3.6f * k, bT, dc, 14);

                // the joint (lower bone): axle, bolt caps
                Tube(1, K - X * (14f * k), K + X * (14f * k), 12f * k, 12f * k, bS, Vector3.zero, 24);
                foreach (float sd in new[] { -1f, 1f }) Tube(2, K + X * (sd * 14f * k), K + X * (sd * 16.5f * k), 7f * k, 6f * k, bS, Vector3.zero, 16);

                // below the joint: strut with an orange band, the piston's rod; then crossguard, collar, blade (on the hand for arms)
                Tube(0, K + down * (4f * k), S, 11f * k, 8f * k, bS, Vector3.zero, 20);
                Tube(2, K + down * (0.18f * L), K + down * (0.18f * L + 3.5f * k), 11.6f * k, 11.4f * k, bS, Vector3.zero, 20);
                Tube(0, K + Z * (13f * k) + down * (0.34f * L), pistonMid - down * (3f * k), 1.8f * k, 1.8f * k, bS, Vector3.zero, 10);
                if (arms) Tube(0, S - down * (2f * k), A, 7f * k, 6f * k, bE, Vector3.zero, 18);   // wrist sleeve up to the hand
                var guardAt = arms ? A + down * (3f * k) : S;
                Box(1, guardAt, X, Z, down, new Vector3(17f * k, 3.4f * k, 2.4f * k), bE, Vector3.zero);
                Tube(1, guardAt - down * (2f * k), guardAt + down * (5f * k), 5f * k, 5f * k, bE, Vector3.zero, 16);
                S = guardAt;

                // the sword: diamond section, edges front and back, tapering to a sharp point on the ground
                var B0 = S + down * (2.4f * k); var axis = G - B0; float len = axis.magnitude; var dv = axis / len;
                var zb = (Z - dv * Vector3.Dot(Z, dv)).normalized; var xb = Vector3.Cross(dv, zb);
                const int NS = 22; int s0 = V.Count;
                for (int i = 0; i < NS; i++)
                {
                    float u = i / (float)NS;
                    float w = 5.2f * k * Mathf.Pow(1f - u, 0.35f) * (u > 0.82f ? Mathf.Lerp(1f, 0.15f, (u - 0.82f) / 0.18f) : 1f);
                    float h = 1.1f * k * Mathf.Pow(1f - u, 0.4f);
                    var cpt = B0 + dv * (len * u);
                    Add(cpt + zb * w, Vector3.zero, bE); Add(cpt + xb * h, Vector3.zero, bE); Add(cpt - zb * w, Vector3.zero, bE); Add(cpt - xb * h, Vector3.zero, bE);
                }
                int tip = Add(G, Vector3.zero, bE), top = Add(B0, Vector3.zero, bE);
                var bt = new List<int>();
                for (int i = 0; i < NS - 1; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        int a0 = s0 + i * 4 + k, a1 = s0 + i * 4 + (k + 1) % 4, b0 = a0 + 4, b1 = a1 + 4;
                        bt.AddRange(new[] { a0, b0, b1, a0, b1, a1 });
                    }
                for (int k = 0; k < 4; k++) { bt.AddRange(new[] { s0 + (NS - 1) * 4 + k, tip, s0 + (NS - 1) * 4 + (k + 1) % 4 }); bt.AddRange(new[] { top, s0 + k, s0 + (k + 1) % 4 }); }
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
