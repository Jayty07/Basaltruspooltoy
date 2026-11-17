// Basaultus Pooltoy - null drone gear (Drone menu). Part of BasaultusBuilder (see BasaultusSetup.cs).
//
//   Mouth Ring    : a rubber hole where the mouth was, with a thick rubber ring round the rim. The hole is real depth: a
//                   stencil "portal" on the snout surface lets a dark rubber throat show through the vinyl (no mesh edit).
//                   Rides on the visible head, so it hides in first person like the rest of the head.
//   Breathing Gear: two thick ribbed hoses from the sides of the snout, over the shoulders, down to big twin tanks that stand
//                   off the upper back on brackets (behind the spine spikes, between the back handles). The hoses are skinned
//                   to the body bones under them, so they follow head turns and shrugs; everything rides out with the
//                   inflation ("Inflated" blend shape, same as the handles). Positions measured on the model
//                   (tools/gear.py, gear_route.py -> BasaultusGearData.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_MouthRing = "BAS_MouthRing";        // synced + saved
        const string P_Gear = "BAS_BreathingGear";         // synced + saved

        static float MouthGrid(float x, float y)
        {
            float fx = Mathf.Clamp(x + 7f, 0f, 13.999f), fy = Mathf.Clamp(y + 7f, 0f, 13.999f);
            int i = (int)fx, j = (int)fy; float u = fx - i, w = fy - j;
            float At(int a, int b) => MouthH[a * 15 + b];
            return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), w);
        }

        static Material HoleMaterial(string name, string shader)
        {
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogWarning("[Basaultus] Shader not found: " + shader); return null; }
            string path = Folder("Generated") + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ============================================================================================ mouth ring
        static GameObject BuildMouthRing(Transform root, Transform visHead, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var rubber = SolidVinyl("BAS_DroneRubber", new Color(0.035f, 0.033f, 0.037f), 0.92f);
            var portal = HoleMaterial("BAS_MouthHolePortal", "Basaultus/Rubber Hole Portal");
            var inside = HoleMaterial("BAS_MouthHoleInside", "Basaultus/Rubber Hole Inside");
            float cm = 0.01f * s;
            var c = ModelPoint(root, right, up, fwd, s, xs, MouthPos);
            var n = ModelDir(right, up, fwd, xs, MouthNormal);
            var ax = ModelDir(right, up, fwd, xs, MouthAcross);
            var ay = ModelDir(right, up, fwd, xs, Vector3.Cross(MouthNormal, MouthAcross));
            var go = NewNode(Prefix + "MouthRing", visHead, c, Quaternion.LookRotation(n, ay));
            var t = go.transform;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>();
            var sub = new[] { new List<int>(), new List<int>(), new List<int>() };
            int Add(float x, float y, float h, Vector3 nrm, Vector2 uv)
            {
                V.Add(t.InverseTransformPoint(c + (ax * x + ay * y + n * h) * cm));
                N.Add(t.InverseTransformDirection(nrm).normalized); UV.Add(uv);
                return V.Count - 1;
            }
            Vector3 SurfN(float x, float y)
            {
                float e = 0.4f;
                float gx = (MouthGrid(x + e, y) - MouthGrid(x - e, y)) / (2 * e), gy = (MouthGrid(x, y + e) - MouthGrid(x, y - e)) / (2 * e);
                return (n - ax * gx - ay * gy).normalized;
            }

            // ring: a torus laid onto the snout, its cross-section in the local surface frame (so it sits flush at the sides too)
            const int SEG = 48, MSEG = 14;
            int r0 = V.Count;
            for (int i = 0; i < SEG; i++)
            {
                float th = 2f * Mathf.PI * i / SEG, ct = Mathf.Cos(th), st = Mathf.Sin(th);
                float bx = MouthRingR * ct, by = MouthRingR * st;
                var nl = SurfN(bx, by);
                var nlm = new Vector3(Vector3.Dot(nl, ax), Vector3.Dot(nl, ay), Vector3.Dot(nl, n));     // in mouth-frame coordinates
                var rad = new Vector3(ct, st, 0f); rad = (rad - nlm * Vector3.Dot(rad, nlm)).normalized;
                var basePt = new Vector3(bx, by, MouthGrid(bx, by));
                for (int j = 0; j < MSEG; j++)
                {
                    float ph = 2f * Mathf.PI * j / MSEG;
                    var dir = rad * Mathf.Cos(ph) + nlm * Mathf.Sin(ph);
                    var p = basePt + dir * MouthRingT + nlm * (0.55f * MouthRingT);
                    Add(p.x, p.y, p.z, ax * dir.x + ay * dir.y + n * dir.z, new Vector2(i / (float)SEG, j / (float)MSEG));
                }
            }
            for (int i = 0; i < SEG; i++)
                for (int j = 0; j < MSEG; j++)
                {
                    int a = r0 + i * MSEG + j, b = r0 + ((i + 1) % SEG) * MSEG + j, d = r0 + i * MSEG + (j + 1) % MSEG, e = r0 + ((i + 1) % SEG) * MSEG + (j + 1) % MSEG;
                    AddTriOriented(sub[0], V, N, a, b, e); AddTriOriented(sub[0], V, N, a, e, d);
                }

            // portal: the opening, laid on the snout just under the ring's inner edge (writes the stencil only)
            const int HS = 32;
            float pr = MouthHoleR + 0.3f;
            int pc = Add(0f, 0f, MouthGrid(0f, 0f) + 0.12f, n, new Vector2(0.5f, 0.5f));
            int prev = -1;
            for (int k = 1; k <= 4; k++)
            {
                float f = k / 4f; int st0 = V.Count;
                for (int i = 0; i < HS; i++)
                {
                    float th = 2f * Mathf.PI * i / HS, x = pr * f * Mathf.Cos(th), y = pr * f * Mathf.Sin(th);
                    Add(x, y, MouthGrid(x, y) + 0.12f, SurfN(x, y), new Vector2(0.5f + 0.5f * f * Mathf.Cos(th), 0.5f + 0.5f * f * Mathf.Sin(th)));
                }
                for (int i = 0; i < HS; i++)
                {
                    int i1 = (i + 1) % HS;
                    if (k == 1) AddTriOriented(sub[1], V, N, pc, st0 + i, st0 + i1);
                    else { AddTriOriented(sub[1], V, N, prev + i, st0 + i, st0 + i1); AddTriOriented(sub[1], V, N, prev + i, st0 + i1, prev + i1); }
                }
                prev = st0;
            }

            // throat: a rubber cup going into the head; normals face out of the cup (the shader draws its far side)
            var prof = new[] { (pr, 0.2f), (MouthHoleR, -0.8f), (MouthHoleR * 0.92f, -2.4f), (MouthHoleR * 0.7f, -MouthHoleDepth + 0.4f) };
            int cup0 = V.Count;
            for (int k = 0; k < prof.Length; k++)
                for (int i = 0; i < HS; i++)
                {
                    float th = 2f * Mathf.PI * i / HS, x = prof[k].Item1 * Mathf.Cos(th), y = prof[k].Item1 * Mathf.Sin(th);
                    Add(x, y, MouthGrid(x, y) + prof[k].Item2, ax * Mathf.Cos(th) + ay * Mathf.Sin(th) - n * 0.25f, new Vector2(i / (float)HS, k / (float)prof.Length));
                }
            for (int k = 0; k < prof.Length - 1; k++)
                for (int i = 0; i < HS; i++)
                {
                    int a = cup0 + k * HS + i, b = cup0 + k * HS + (i + 1) % HS;
                    AddTriOriented(sub[2], V, N, a, a + HS, b + HS); AddTriOriented(sub[2], V, N, a, b + HS, b);
                }
            int bot = Add(0f, 0f, MouthGrid(0f, 0f) - MouthHoleDepth, -n, new Vector2(0.5f, 1f));
            int lastRing = cup0 + (prof.Length - 1) * HS;
            for (int i = 0; i < HS; i++) AddTriOriented(sub[2], V, N, bot, lastRing + i, lastRing + (i + 1) % HS);

            var mesh = new Mesh { name = "BAS_MouthRingMesh", subMeshCount = 3 };
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV);
            for (int k = 0; k < 3; k++) mesh.SetTriangles(sub[k], k);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            var saved = SaveMesh(mesh, "BAS_MouthRingMesh");
            Undo.AddComponent<MeshFilter>(go).sharedMesh = saved;
            var mr = Undo.AddComponent<MeshRenderer>(go);
            mr.sharedMaterials = new[] { rubber, portal, inside };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);                                     // the Mouth Ring toggle turns it on
            return go;
        }

        // ============================================================================================ hoses + tanks
        static SkinnedMeshRenderer BuildDroneGear(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up,
                                                  Vector3 fwd, float s, float xs)
        {
            var rubber = SolidVinyl("BAS_DroneRubber", new Color(0.035f, 0.033f, 0.037f), 0.92f);
            var orange = SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f);
            var fitting = SolidVinyl("BAS_DroneFitting", new Color(0.15f, 0.15f, 0.16f), 0.75f);
            var go = NewNode(Prefix + "DroneGear", root, root.position, root.rotation);
            var ht = go.transform;
            var bones = new List<Transform>();
            int Idx(Transform bt) { int k = bones.IndexOf(bt); if (k < 0) { bones.Add(bt); k = bones.Count - 1; } return k; }
            Transform Bone(string nm) { var bt = FindDeep(root, nm); if (bt != null && proxies.TryGetValue(bt, out var pv)) bt = pv; return bt; }
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var BW = new List<BoneWeight>(); var DV = new List<Vector3>();
            var sub = new[] { new List<int>(), new List<int>(), new List<int>() };     // rubber, orange, fittings
            int AddV(Vector3 m, Vector3 mn, Vector2 uv, BoneWeight bw, Vector3 md)
            {
                V.Add(ht.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, m)));
                N.Add(ht.InverseTransformDirection(ModelDir(right, up, fwd, xs, mn)));
                UV.Add(uv); BW.Add(bw); DV.Add(ht.InverseTransformVector(ModelVec(right, up, fwd, s, xs, md)));
                return V.Count - 1;
            }
            void Quads(int k, int start, int rings, int seg)
            {
                for (int r = 0; r < rings - 1; r++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = start + r * seg + j, b = start + r * seg + (j + 1) % seg;
                        AddTriOriented(sub[k], V, N, a, a + seg, b + seg); AddTriOriented(sub[k], V, N, a, b + seg, b);
                    }
            }
            void Basis(Vector3 axis, out Vector3 a, out Vector3 b)
            {
                var r = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
                a = Vector3.Cross(axis, r).normalized; b = Vector3.Cross(axis, a).normalized;
            }
            // solid of revolution: profile (radius, height) from bottom to top, closed at both ends when the radius is 0
            void Lathe(int k, Vector3 c, Vector3 axis, (float r, float h)[] prof, int seg, BoneWeight bw, Func<float, Vector3> delta)
            {
                Basis(axis, out var a, out var b);
                int start = V.Count;
                for (int p = 0; p < prof.Length; p++)
                {
                    var p0 = prof[Mathf.Max(p - 1, 0)]; var p1 = prof[Mathf.Min(p + 1, prof.Length - 1)];
                    float dr = p1.r - p0.r, dh = p1.h - p0.h;
                    for (int j = 0; j < seg; j++)
                    {
                        float th = 2f * Mathf.PI * j / seg;
                        var rad = a * Mathf.Cos(th) + b * Mathf.Sin(th);
                        var nm = (rad * dh - axis * dr).normalized;
                        if (nm.sqrMagnitude < 1e-6f) nm = prof[p].h > 0.5f * (prof[0].h + prof[prof.Length - 1].h) ? axis : -axis;
                        AddV(c + rad * prof[p].r + axis * prof[p].h, nm, new Vector2(j / (float)seg, p / (float)prof.Length), bw, delta(prof[p].h));
                    }
                }
                Quads(k, start, prof.Length, seg);
            }

            int nRings = 0;
            foreach (var side in new[] { 1, -1 })
            {
                bool L = side > 0;
                string sn = L ? "L" : "R";
                Step("drone gear " + sn);
                var tank = L ? TankL : TankR; var tankD = L ? TankLDelta : TankRDelta;
                float h0 = L ? TankLH0 : TankRH0, h1 = L ? TankLH1 : TankRH1;
                var chest = Bone("spine.003");
                if (chest == null) { Debug.LogWarning("[Basaultus] spine.003 not found: no breathing gear"); break; }
                var rigid = new BoneWeight { boneIndex0 = Idx(chest), weight0 = 1f };
                Vector3 TD(float h) => tankD;
                var ax = Vector3.up;

                // ---- tank: a long cylinder with domed ends
                var prof = new List<(float, float)>();
                float capH = 0.42f * TankRadius;
                for (int k = 0; k <= 6; k++) { float a = 0.5f * Mathf.PI * k / 6f; prof.Add((TankRadius * Mathf.Sin(a), h0 + capH * (1f - Mathf.Cos(a)))); }
                for (int k = 6; k >= 0; k--) { float a = 0.5f * Mathf.PI * k / 6f; prof.Add((TankRadius * Mathf.Sin(a), h1 - capH * (1f - Mathf.Cos(a)))); }
                Lathe(0, tank, ax, prof.ToArray(), 32, rigid, TD);
                // orange bands
                foreach (float hb in new[] { h1 - 9f, h0 + 6f })
                    Lathe(1, tank, ax, new[] { (TankRadius - 0.1f, hb), (TankRadius + 0.5f, hb + 0.35f), (TankRadius + 0.5f, hb + 2.05f), (TankRadius - 0.1f, hb + 2.4f) }, 32, rigid, TD);
                // valve on top (the hose plugs into it)
                Lathe(2, tank, ax, new[] { (0f, h1 - 1f), (3.2f, h1 - 1f), (3.2f, h1 + 1.2f), (2.6f, h1 + 1.6f), (2.6f, h1 + 3.6f), (0f, h1 + 3.6f) }, 20, rigid, TD);

                // ---- brackets: from the vinyl to the tank; the foot follows the vinyl, the top follows the tank
                var brackets = L ? TankLBrackets : TankRBrackets; var bracketD = L ? TankLBracketDelta : TankRBracketDelta;
                for (int q = 0; q < brackets.Length; q++)
                {
                    var bp = brackets[q];
                    var target = new Vector3(bp.x, bp.y, tank.z);
                    var dir = target - bp; float len = dir.magnitude; dir /= len;
                    var footD = bracketD[q];
                    var start = bp - dir * 1.0f;
                    Func<float, Vector3> bd = h => Vector3.Lerp(footD, tankD, Mathf.Clamp01(h / len));
                    Lathe(2, start, dir, new[] { (0f, 0f), (3.6f, 0f), (3.6f, 1.0f), (BracketR, 1.6f), (BracketR, len + 1.0f), (0f, len + 1.0f) }, 16, rigid, bd);
                }

                // ---- port on the side of the snout: a rubber collar the hose plugs into, rigid on the head
                var headBone = Bone("spine.017") ?? chest;
                var onHead = new BoneWeight { boneIndex0 = Idx(headBone), weight0 = 1f };
                Lathe(2, L ? PortL : PortR, (L ? PortLNormal : PortRNormal).normalized,
                      new[] { (0f, -1.6f), (4.4f, -1.6f), (4.4f, 0.4f), (3.8f, 0.9f), (3.8f, 2.4f), (3.1f, 2.7f), (0f, 2.7f) }, 24, onHead, hh => Vector3.zero);

                // ---- hose: ribbed tube along the measured path, skinned like the vinyl under it, cuffs at both ends
                var path = (L ? HoseLPath : HoseRPath).ToList(); var pd = (L ? HoseLDelta : HoseRDelta).ToList();
                var bn = L ? HoseLBones : HoseRBones; var bi = L ? HoseLBoneIdx : HoseRBoneIdx; var bwt = L ? HoseLWeight : HoseRWeight;
                var boneMap = bn.Select(nm => { var bt = Bone(nm); return bt != null ? Idx(bt) : Idx(chest); }).ToArray();
                int R = path.Count;
                // plug the ends in: 1.6 cm into the snout and into the valve
                var tStart = (path[1] - path[0]).normalized; var tEnd = (path[R - 1] - path[R - 2]).normalized;
                path.Insert(0, path[0] - tStart * 1.6f); pd.Insert(0, pd[0]);
                path.Add(path[path.Count - 1] + tEnd * 1.6f); pd.Add(pd[pd.Count - 1]);
                int RR = path.Count;
                var arc = new float[RR];
                for (int i = 1; i < RR; i++) arc[i] = arc[i - 1] + (path[i] - path[i - 1]).magnitude;
                const int HSEG = 18;
                var prevSide = Vector3.Cross(path[1] - path[0], Vector3.up).normalized;
                int h0i = V.Count;
                for (int i = 0; i < RR; i++)
                {
                    int src = Mathf.Clamp(i - 1, 0, R - 1);
                    var tan = (path[Mathf.Min(i + 1, RR - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var sd = Vector3.Cross(tan, Vector3.Cross(prevSide, tan)); sd = sd.sqrMagnitude > 1e-8f ? sd.normalized : prevSide; prevSide = sd;
                    var nm = Vector3.Cross(tan, sd).normalized;
                    float endDist = Mathf.Min(arc[i], arc[RR - 1] - arc[i]);
                    float rr = HoseR * (1f + 0.07f * Mathf.Cos(2f * Mathf.PI * arc[i] / 1.8f));
                    if (endDist < 4.5f) rr = HoseR * 1.3f;                  // cuffs
                    var bw = new BoneWeight
                    {
                        boneIndex0 = boneMap[bi[src * 4]], weight0 = bwt[src * 4],
                        boneIndex1 = boneMap[bi[src * 4 + 1]], weight1 = bwt[src * 4 + 1],
                        boneIndex2 = boneMap[bi[src * 4 + 2]], weight2 = bwt[src * 4 + 2],
                        boneIndex3 = boneMap[bi[src * 4 + 3]], weight3 = bwt[src * 4 + 3],
                    };
                    for (int j = 0; j < HSEG; j++)
                    {
                        float th = 2f * Mathf.PI * j / HSEG;
                        var d = sd * Mathf.Cos(th) + nm * Mathf.Sin(th);
                        AddV(path[i] + d * rr, d, new Vector2(j / (float)HSEG, arc[i] / 10f), bw, pd[i]);
                    }
                }
                Quads(0, h0i, RR, HSEG);
                // end caps
                foreach (var (ring, c0, cn) in new[] { (h0i, path[0], -tStart), (h0i + (RR - 1) * HSEG, path[RR - 1], tEnd) })
                {
                    int ci = AddV(c0, cn, new Vector2(0.5f, 0.5f), BW[ring], ring == h0i ? pd[0] : pd[RR - 1]);
                    for (int j = 0; j < HSEG; j++) AddTriOriented(sub[0], V, N, ci, ring + j, ring + (j + 1) % HSEG);
                }
                nRings += RR;
            }

            // ---- crossbars between the tanks, and the crossover pipe over the valves
            if (BW.Count > 0)
            {
                var chest = Bone("spine.003");
                var rigid = new BoneWeight { boneIndex0 = Idx(chest), weight0 = 1f };
                var dAvg = 0.5f * (TankLDelta + TankRDelta);
                foreach (float hh in new[] { TankLH1 - 13f, TankLH0 + 11f })
                {
                    var a = TankL + Vector3.up * hh; var b = TankR + Vector3.up * hh;
                    Lathe(2, a, (b - a).normalized, new[] { (0f, 0f), (1.8f, 0f), (1.8f, (b - a).magnitude), (0f, (b - a).magnitude) }, 14, rigid, h => dAvg);
                }
            }

            if (V.Count == 0) { UnityEngine.Object.DestroyImmediate(go); return null; }
            Step($"drone gear mesh ({V.Count} vertices, {bones.Count} bones)");
            var mesh = new Mesh { name = "BAS_DroneGearMesh", subMeshCount = 3 };
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV);
            for (int k = 0; k < 3; k++) mesh.SetTriangles(sub[k], k);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(bt => bt.worldToLocalMatrix * ht.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            mesh.AddBlendShapeFrame("Inflated", 100f, DV.ToArray(), null, null);
            var saved = SaveMesh(mesh, "BAS_DroneGearMesh");
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = root; smr.bones = bones.ToArray();        // bones first, then the skinned mesh that uses them
            smr.sharedMesh = saved;
            smr.sharedMaterials = new[] { rubber, orange, fitting };
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 1.9f, -0.3f) * s, new Vector3(1.6f, 1.0f, 2.2f) * s);
            go.SetActive(false);                                     // the Breathing Gear toggle turns it on
            return smr;
        }

        // Mouth Ring / Breathing Gear toggles (object on/off)
        static void BuildGearLayers(AnimatorController fx, Transform root, GameObject mouth, GameObject gear)
        {
            Step("FX: drone gear layers");
            foreach (var (obj, param, layer) in new[] { (mouth, P_MouthRing, "BAS Mouth Ring"), (gear, P_Gear, "BAS Breathing Gear") })
            {
                if (obj == null) continue;
                Param(fx, param, AnimatorControllerParameterType.Bool);
                string path = AnimationUtility.CalculateTransformPath(obj.transform, root);
                var off = Clip(layer.Replace(" ", "_") + "_Off", (path, typeof(GameObject), "m_IsActive", 0f));
                var on = Clip(layer.Replace(" ", "_") + "_On", (path, typeof(GameObject), "m_IsActive", 1f));
                var sm = NewLayer(fx, layer);
                var sOff = St(sm, "Off", off, 300, 0);
                var sOn = St(sm, "On", on, 300, 120);
                sm.defaultState = sOff;
                Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, param);
                Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
            }
        }
    }
}
