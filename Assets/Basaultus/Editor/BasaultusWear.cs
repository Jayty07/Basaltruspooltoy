// Basaultus Pooltoy - posture collar, leash and towing, hobble cuffs with a chain, and the drone visor. Part of BasaultusBuilder.
//
//   Posture collar : a tall padded band from the throat up under the mane. Your visible head stays nearly straight ahead, and the view past
//                    that fades out like with the head restriction. Its front ring holds the leash.
//   Leash          : a strap other players can grab. Towing needs the separate program OSCLeash on your PC (an avatar can't move you): the avatar
//                    works out which way and how hard you are pulled and offers it under OSCLeash's standard names (Leash_IsGrabbed, Leash_Stretch,
//                    Leash_X+ ...). The vinyl handles tow the same way. Leash > "Others can tow me" switches it off.
//   Hobble         : a cuff on each foot with a short chain: walking slows down and your visible steps get short.
//   Visor          : a dark band over the eyes, shaped to his own head. Rings run out from the middle when you talk; commands show on it.
//   Collar and hobble lock like the binder and mitts: another player touches the padlock (or uses the command tablet) to take them off.
//   Fit measured on the model: BasaultusWearData.cs (Blender/wear_data.py).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_Collar = "BAS_Collar", P_Hobble = "BAS_Hobble";               // synced, not saved
        const string P_CollarPad = "BAS_CollarPadlock", P_HobblePad = "BAS_HobblePadlock";
        const string P_Leash = "BAS_Leash";               // synced + saved: leash clipped on
        const string P_Tow = "BAS_TowAllowed";            // local + saved: others can tow me
        const string P_Visor = "BAS_Visor";               // synced + saved
        const string P_Command = "BAS_Command";           // synced: the command shown on the visor (0 = none)
        const string P_WalkEff = "BAS_WalkEff", P_HeadEff = "BAS_HeadEff";   // animated: restriction of walking and legs (+ hobble), of the head (+ collar)
        const float HobbleAmount = 0.5f, CollarAmount = 0.85f;
        const int LeashBones = 7; const float LeashBone = 0.21f;                    // m at the model's size

        // ============================================================================================ skinned parts laid out in model cm
        class WearMesh
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), D = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<BoneWeight> BW = new List<BoneWeight>();
            public readonly List<List<int>> sub = new List<List<int>>();
            public int Add(Vector3 rest, Vector3 inflated, Vector3 normal, Vector2 uv, BoneWeight w)
            { V.Add(rest); D.Add(inflated - rest); N.Add(normal.normalized); UV.Add(uv); BW.Add(w); return V.Count - 1; }
            public List<int> Sub(int k) { while (sub.Count <= k) sub.Add(new List<int>()); return sub[k]; }
            public void Tri(int k, int a, int b, int c)
            {
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (n.sqrMagnitude < 1e-12f) return;
                var t = Sub(k); bool ok = Vector3.Dot(n, N[a] + N[b] + N[c]) >= 0f;
                t.Add(a); t.Add(ok ? b : c); t.Add(ok ? c : b);
            }
            public void Quad(int k, int a, int b, int c, int d) { Tri(k, a, b, c); Tri(k, a, c, d); }
        }
        static BoneWeight W1(int b) => new BoneWeight { boneIndex0 = b, weight0 = 1f };
        static BoneWeight W2(int a, int b, float wb)
        {
            wb = Mathf.Clamp01(wb);
            return wb <= 0.5f ? new BoneWeight { boneIndex0 = a, weight0 = 1f - wb, boneIndex1 = b, weight1 = wb } : new BoneWeight { boneIndex0 = b, weight0 = wb, boneIndex1 = a, weight1 = 1f - wb };
        }

        // a measured ring round the neck or a foot: points on it by angle, distance out from the skin and height along it
        class RingFrame
        {
            readonly WearRing[] rings; readonly float step; readonly WearRing r; readonly Vector3 n, a, b;
            public RingFrame(WearRing r) : this(new[] { r }, 1f) { }
            // several rings, "step" cm apart along the normal: the band follows the skin from one to the next
            public RingFrame(WearRing[] rings, float step)
            {
                this.rings = rings; this.step = step; r = rings[0]; n = r.normal.normalized; a = Vector3.Cross(n, Mathf.Abs(n.z) < 0.9f ? Vector3.forward : Vector3.up).normalized; b = Vector3.Cross(n, a);
            }
            float R(float[] o, float th)
            {
                float u = (th + Mathf.PI) / (2f * Mathf.PI) * o.Length - 0.5f; int i = Mathf.FloorToInt(u), m = o.Length;
                return Mathf.Lerp(o[((i % m) + m) % m], o[(((i + 1) % m) + m) % m], u - i);
            }
            public Vector3 Out(float th) => Mathf.Cos(th) * a + Mathf.Sin(th) * b;
            public Vector3 Along => n;
            public Vector3 Tangent(float th) => Vector3.Cross(n, Out(th));
            float Skin(float th, float h, bool infl)
            {
                float k = Mathf.Clamp(h / step, 0f, rings.Length - 1f); int i = Mathf.Min((int)k, rings.Length - 1), j = Mathf.Min(i + 1, rings.Length - 1);
                return Mathf.Lerp(R(infl ? rings[i].outlineInflated : rings[i].outline, th), R(infl ? rings[j].outlineInflated : rings[j].outline, th), k - i);
            }
            public Vector3 At(float th, float dr, float h, bool infl) => (infl ? r.centreInflated : r.centre) + Out(th) * (Skin(th, h, infl) + dr) + n * h;
        }

        // a closed band: profile points (out from the skin, along), swept round the ring; each stretch of the profile can go to its own material
        static void Band(WearMesh m, RingFrame f, Vector2[] prof, Func<int, int> mat, Func<Vector3, float, BoneWeight> w, int seg = 96)
        {
            int np = prof.Length;
            for (int j = 0; j < np; j++)
            {
                Vector2 p0 = prof[j], p1 = prof[(j + 1) % np], e = p1 - p0; var pn = new Vector2(e.y, -e.x).normalized;      // outward: the profile runs anticlockwise seen with "out" to the right
                int s0 = m.V.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float th = -Mathf.PI + 2f * Mathf.PI * i / seg;
                    foreach (var p in new[] { p0, p1 })
                    {
                        var c = f.At(th, p.x, p.y, false);
                        m.Add(c, f.At(th, p.x, p.y, true), f.Out(th) * pn.x + f.Along * pn.y, new Vector2(i / (float)seg * 6f, p == p0 ? 0f : 1f), w(c, p.y));
                    }
                }
                for (int i = 0; i < seg; i++) { int q = s0 + 2 * i; m.Quad(mat(j), q, q + 1, q + 3, q + 2); }
            }
        }

        // a round tube along a path (rest and inflated), optionally closed
        static void Tube(WearMesh m, int k, Vector3[] p, Vector3[] pi, float r, int sides, bool closed, Func<int, BoneWeight> w)
        {
            int n = p.Length, s0 = m.V.Count; var side = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var t = (closed ? p[(i + 1) % n] - p[(i + n - 1) % n] : p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0) side = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                side = (side - t * Vector3.Dot(side, t)).normalized; var up = Vector3.Cross(t, side);
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides; var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    m.Add(p[i] + d * r, pi[i] + d * r, d, new Vector2(j / (float)sides, i * 0.2f), w(i));
                }
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
                for (int j = 0; j < sides; j++)
                {
                    int i1 = (i + 1) % n, j1 = (j + 1) % sides;
                    m.Quad(k, s0 + i * sides + j, s0 + i1 * sides + j, s0 + i1 * sides + j1, s0 + i * sides + j1);
                }
            if (closed) return;
            foreach (int e in new[] { 0, n - 1 })
            {
                var t = (e == 0 ? p[0] - p[1] : p[n - 1] - p[n - 2]).normalized; int c = m.Add(p[e], pi[e], t, Vector2.zero, w(e)), c0 = m.V.Count;
                for (int j = 0; j < sides; j++) m.Add(m.V[s0 + e * sides + j], pi[e] + (m.V[s0 + e * sides + j] - p[e]), t, Vector2.zero, w(e));
                for (int j = 0; j < sides; j++) m.Tri(k, c, c0 + j, c0 + (j + 1) % sides);
            }
        }

        // a D-ring / chain link: a stretched ring in the plane of u and v
        static void Link(WearMesh m, int k, Vector3 c, Vector3 move, Vector3 u, Vector3 v, float half, float straight, float r, BoneWeight w)
        {
            const int S = 20; var p = new Vector3[S]; u.Normalize(); v.Normalize();
            for (int i = 0; i < S; i++) { float a = 2f * Mathf.PI * i / S; p[i] = c + v * (half * Mathf.Cos(a)) + u * (half * Mathf.Sin(a) + straight * Mathf.Sign(Mathf.Sin(a) + 1e-4f)); }
            Tube(m, k, p, p.Select(x => x + move).ToArray(), r, 7, true, i => w);
        }

        static void Block(WearMesh m, int k, Vector3 c, Vector3 move, Vector3 x, Vector3 y, Vector3 z, Vector3 size, BoneWeight w)
        {
            x.Normalize(); y.Normalize(); z.Normalize(); var h = size * 0.5f;
            foreach (var (n, a, b, hn, ha, hb) in new[] { (x, y, z, h.x, h.y, h.z), (-x, y, z, h.x, h.y, h.z), (y, z, x, h.y, h.z, h.x), (-y, z, x, h.y, h.z, h.x), (z, x, y, h.z, h.x, h.y), (-z, x, y, h.z, h.x, h.y) })
            {
                var o = c + n * hn; int q = m.V.Count;
                foreach (var (sa, sb) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) { var p = o + a * (ha * sa) + b * (hb * sb); m.Add(p, p + move, n, new Vector2(sa, sb), w); }
                m.Quad(k, q, q + 1, q + 2, q + 3);
            }
        }

        static void PadlockCm(WearMesh m, int brass, Vector3 c, Vector3 move, Vector3 up, Vector3 face, float size, BoneWeight w)
        {
            face = (face - up * Vector3.Dot(face, up)).normalized; var side = Vector3.Cross(up, face);
            Block(m, brass, c, move, side, up, face, new Vector3(5f, 4.5f, 2.4f) * size, w);
            var p = Enumerable.Range(0, 13).Select(i => { float a = Mathf.PI * i / 12f; return c + up * (2.2f * size) + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * (1.6f * size); }).ToArray();
            Tube(m, brass, p, p.Select(x => x + move).ToArray(), 0.42f * size, 8, false, i => w);
        }

        // turns a WearMesh into a renderer on the avatar
        static SkinnedMeshRenderer WearRenderer(WearMesh m, string name, Transform root, Transform[] bones, Material[] mats, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var go = NewNode(Prefix + name, root, root.position, root.rotation); var t = go.transform;
            Vector3 P(Vector3 c) => t.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, c));
            var mesh = new Mesh { name = Prefix + name + "Mesh" };
            if (m.V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(m.V.Select(P).ToList());
            mesh.SetNormals(m.N.Select(n => t.InverseTransformDirection(ModelDir(right, up, fwd, xs, n))).ToList());
            mesh.SetUVs(0, m.UV);
            mesh.subMeshCount = m.sub.Count;
            // model x can run against the scene's right (xs = -1): that mirrors the triangles, so turn them round
            bool flip = Vector3.Dot(Vector3.Cross(right * xs, up), fwd) * Vector3.Dot(Vector3.Cross(Vector3.right, Vector3.up), Vector3.forward) < 0f;
            for (int k = 0; k < m.sub.Count; k++)
            {
                var tri = m.sub[k].ToArray();
                if (flip) for (int i = 0; i + 2 < tri.Length; i += 3) { int q = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = q; }
                mesh.SetTriangles(tri, k);
            }
            mesh.boneWeights = m.BW.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * t.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            mesh.AddBlendShapeFrame("Inflated", 100f, m.D.Select(d => t.InverseTransformVector(ModelVec(right, up, fwd, s, xs, d))).ToArray(), null, null);
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = bones[0]; smr.bones = bones; smr.sharedMesh = SaveMesh(mesh, Prefix + name + "Mesh");
            smr.sharedMaterials = mats.Take(m.sub.Count).ToArray();
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (4f * s / Mathf.Max(bones[0].lossyScale.x, 1e-6f)));
            return smr;
        }

        // ============================================================================================ parts
        class WearRig
        {
            public SkinnedMeshRenderer collar, hobble, visor, screen, leash;
            public Transform ring; public Transform[] leashBones; public VRCPhysBone leashPb;
            public Transform compass, target; public List<(string param, Transform from, Transform to)> tow = new List<(string, Transform, Transform)>();
            public AudioSource collarAudio, hobbleAudio; public Material screenMat;
            public GameObject compassGo;
            public IEnumerable<SkinnedMeshRenderer> All => new[] { collar, hobble, visor, screen }.Where(r => r != null);
        }
        static readonly List<(string name, Transform mount, Transform pivot, Transform tip, string param)> handleTows = new List<(string, Transform, Transform, Transform, string)>();   // filled by BuildHandles

        static Vector3 leashAt;                                                     // the collar's front ring (model cm), set by BuildWear

        static WearRig BuildWear(Animator anim, Transform root, Transform sys, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd,
                                 float s, float xs, Options o, List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            var rig = new WearRig();
            Transform Bone(string n) { var t = FindDeep(root, n); return t != null && proxies.TryGetValue(t, out var p) ? p : t; }
            var latex = SolidVinyl("BAS_RestraintLatex", new Color(0.03f, 0.03f, 0.035f), 0.96f);
            var strap = SolidVinyl("BAS_RestraintStrap", new Color(0.12f, 0.12f, 0.13f), 0.6f);
            var brass = SolidVinyl("BAS_RestraintLock", new Color(0.82f, 0.68f, 0.32f), 0.9f);
            var orange = SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f);
            var mats = new[] { latex, strap, brass, orange };
            Vector3 MP(Vector3 c) => ModelPoint(root, right, up, fwd, s, xs, c);
            RingFrame Ring(string n) => new RingFrame(WearRings.First(r => r.name == n));
            Vector2[] Pad(float h, float t, float flare) => new[]                   // a padded cuff's cross-section: soft shoulders, a little fuller in the middle
            {
                new Vector2(-1.2f, -h / 2f), new Vector2(t * 0.55f, -h / 2f), new Vector2(t * 0.95f, -h / 2f + 0.9f), new Vector2(t * 1.12f, -h * 0.17f), new Vector2(t * 1.12f, h * 0.17f),
                new Vector2(t * 0.95f + flare * 0.7f, h / 2f - 0.9f), new Vector2(t * 0.55f + flare, h / 2f), new Vector2(-1.2f + flare * 0.5f, h / 2f),
            };
            Vector3[] Loop(RingFrame f, float dr, float h, bool infl, int n = 96) => Enumerable.Range(0, n).Select(i => f.At(-Mathf.PI + 2f * Mathf.PI * i / n, dr, h, infl)).ToArray();

            void Lock(Transform bone, Vector3 at, Vector3 atInfl, string param, out AudioSource audio, string name)
            {
                var pad = NewNode(Prefix + name + "Padlock", bone, MP(at), root.rotation);
                if (!o.resoniteMode)
                {
                    PadlockReceiver(pad, param, s);
                    audio = MakeAudio(NewNode(Prefix + name + "LockAudio", bone, MP(at), root.rotation), 2f, 8f, s);
                }
                else audio = null;
                movers?.Add((pad.transform, pad.transform.localPosition, bone.InverseTransformPoint(MP(atInfl))));
            }

            // ---------------------------------------------------------------- posture collar
            Transform neck = Bone("spine.004"), chest = Bone("spine.003"), head = Bone("spine.005");
            if (o.postureCollar && neck != null && chest != null)
            {
                Step("posture collar");
                // tall and snug: from the throat to just under the jaw, following the neck all the way, with a soft rolled top that flares out
                var f = new RingFrame(WearRings.Where(r => r.name.StartsWith("Collar")).OrderBy(r => r.name).ToArray(), 4.5f); var m = new WearMesh(); const float H0 = -1.2f, H1 = 13.2f, T = 2.1f, Mid = 5.2f;
                BoneWeight W(Vector3 c, float h) => W2(0, 1, Mathf.InverseLerp(H0, H1, h) * 0.6f);
                Band(m, f, new[]
                {
                    new Vector2(-1.4f, H0), new Vector2(T * 0.6f, H0), new Vector2(T, H0 + 0.8f), new Vector2(T * 1.15f, 2.2f), new Vector2(T * 1.15f, Mid), new Vector2(T * 1.1f, 8.4f),
                    new Vector2(T * 1.1f, 11.2f), new Vector2(T * 1.25f + 0.5f, H1 - 0.5f), new Vector2(T * 0.9f + 0.5f, H1 + 0.4f), new Vector2(0.5f, H1), new Vector2(-1.4f, H1 - 1.4f),
                }, j => 0, W);
                foreach (var (h, dr) in new[] { (H0, T * 0.55f), (H1 + 0.3f, T * 0.9f + 0.5f) })                                    // orange piping along both edges
                    Tube(m, 3, Loop(f, dr, h, false), Loop(f, dr, h, true), 0.6f, 8, true, i => W(Vector3.zero, h));
                Band(m, f, new[] { new Vector2(T * 0.9f, Mid - 1.8f), new Vector2(T * 1.15f + 0.55f, Mid - 1.6f), new Vector2(T * 1.15f + 0.55f, Mid + 1.6f), new Vector2(T * 0.9f, Mid + 1.8f) }, j => 1, W);   // the strap round its waist
                foreach (float th in Enumerable.Range(0, 16).Select(i => -Mathf.PI / 2f + (i - 7.5f) * 0.36f))                       // stitched panels: thin ribs up the padding, above and below the strap
                {
                    if (Mathf.Abs(th + Mathf.PI / 2f) < 0.3f) continue;
                    foreach (var (h0, h1) in new[] { (H0 + 1f, Mid - 2f), (Mid + 2f, H1 - 1f) })
                    {
                        Vector3[] Rib(bool infl) => Enumerable.Range(0, 6).Select(k => f.At(th, T * 1.12f + 0.05f, Mathf.Lerp(h0, h1, k / 5f), infl)).ToArray();
                        var c = Rib(false); Tube(m, 1, c, Rib(true), 0.28f, 5, false, i => W(c[i], Mathf.Lerp(h0, h1, i / 5f)));
                    }
                }
                for (int i = 0; i < 14; i++)                                                                                     // brass studs on the strap, front half
                {
                    float th = -Mathf.PI / 2f + (i - 6.5f) * 0.21f; if (Mathf.Abs(i - 6.5f) < 1.2f) continue;
                    var c = f.At(th, T * 1.15f + 0.7f, Mid, false);
                    Block(m, 2, c, f.At(th, T * 1.15f + 0.7f, Mid, true) - c, f.Tangent(th), f.Along, f.Out(th), new Vector3(1.1f, 1.1f, 0.7f), W(c, Mid));
                }
                Vector3 leashRing, leashMove;
                {
                    // the front ring for the leash: a plate, a bracket and a big D-ring
                    float th = -Mathf.PI / 2f; Vector3 c = f.At(th, T * 1.15f + 0.9f, Mid, false), mv = f.At(th, T * 1.15f + 0.9f, Mid, true) - c; var w = W(c, Mid);
                    Block(m, 2, c, mv, f.Tangent(th), f.Along, f.Out(th), new Vector3(5.2f, 4.2f, 0.9f), w);
                    Block(m, 2, c + f.Out(th) * 0.9f - f.Along * 1f, mv, f.Tangent(th), f.Along, f.Out(th), new Vector3(3.4f, 1.3f, 1.6f), w);
                    leashRing = c + f.Out(th) * 1.9f - f.Along * 3.4f; leashMove = mv;
                    Link(m, 2, leashRing + f.Along * 1.6f, mv, f.Along, f.Tangent(th), 2.6f, 0.5f, 0.5f, w);
                    leashRing -= f.Along * 1.3f;                                                                                     // the leash hangs in the bottom of the D
                }
                {
                    // padlock on his left side, where others can reach it
                    float th = -Mathf.PI / 2f + 0.95f; Vector3 c = f.At(th, T * 1.15f + 2.1f, Mid - 0.6f, false), ci = f.At(th, T * 1.15f + 2.1f, Mid - 0.6f, true);
                    PadlockCm(m, 2, c, ci - c, f.Along, f.Out(th), 1.15f, W(c, Mid));
                    Lock(chest, c, ci, P_CollarPad, out rig.collarAudio, "Collar");
                }
                rig.collar = WearRenderer(m, "PostureCollar", root, new[] { chest, neck }, mats, right, up, fwd, s, xs);
                rig.collar.gameObject.SetActive(false);
                var ring = NewNode(Prefix + "LeashRing", chest, MP(leashRing), root.rotation).transform; rig.ring = ring; leashAt = leashRing;
                movers?.Add((ring, ring.localPosition, chest.InverseTransformPoint(MP(leashRing + leashMove))));
            }

            // ---------------------------------------------------------------- hobble cuffs + chain
            Transform footL = Bone("foot.L"), footR = Bone("foot.R"), shinL = Bone("shin.L"), shinR = Bone("shin.R");
            if (o.hobble && footL != null && footR != null && shinL != null && shinR != null)
            {
                Step("hobble");
                var m = new WearMesh(); const float H = 9.5f, T = 2.3f; var ends = new Vector3[2]; var endsI = new Vector3[2];
                const float OnFoot = 0.5f;                      // the skin there follows the shin and the foot half and half
                for (int k = 0; k < 2; k++)
                {
                    var f = Ring(k == 0 ? "HobbleL" : "HobbleR"); var w = W2(k, k + 2, OnFoot);
                    Band(m, f, Pad(H, T, 0f), j => 0, (c, h) => w);
                    foreach (float h in new[] { -H / 2f, H / 2f }) Tube(m, 3, Loop(f, T * 0.45f, h, false), Loop(f, T * 0.45f, h, true), 0.6f, 8, true, i => w);
                    Band(m, f, new[] { new Vector2(T * 0.9f, -1.8f), new Vector2(T * 1.12f + 0.55f, -1.6f), new Vector2(T * 1.12f + 0.55f, 1.6f), new Vector2(T * 0.9f, 1.8f) }, j => 1, (c, h) => w);
                    // the ring on the inner side, facing the other foot
                    float th = Enumerable.Range(0, 72).Select(i => -Mathf.PI + i * Mathf.PI / 36f).OrderBy(x => f.Out(x).x * (k == 0 ? 1f : -1f) + 0.25f * f.Out(x).y).First();
                    Vector3 c0 = f.At(th, T * 1.12f + 0.9f, 0f, false), mv = f.At(th, T * 1.12f + 0.9f, 0f, true) - c0;
                    Block(m, 2, c0, mv, f.Tangent(th), f.Along, f.Out(th), new Vector3(4.2f, 3.8f, 0.9f), w);
                    var rc = c0 + f.Out(th) * 2.1f; Link(m, 2, rc, mv, f.Out(th), f.Along, 1.9f, 0.4f, 0.42f, w);
                    ends[k] = c0 + f.Out(th) * 4f; endsI[k] = ends[k] + mv;
                    // buckle on top, padlock on the left cuff
                    float tt = -Mathf.PI / 2f; var b0 = f.At(tt, T * 1.12f + 0.8f, 0f, false); var bm = f.At(tt, T * 1.12f + 0.8f, 0f, true) - b0;
                    Block(m, 2, b0, bm, f.Tangent(tt), f.Along, f.Out(tt), new Vector3(3.2f, 4.6f, 0.8f), w);
                    if (k == 0)
                    {
                        var pc = f.At(tt, T * 1.12f + 2.5f, 0.4f, false); var pi = f.At(tt, T * 1.12f + 2.5f, 0.4f, true);
                        PadlockCm(m, 2, pc, pi - pc, f.Along * -1f, f.Out(tt), 1.1f, w);
                        Lock(shinL, pc, pi, P_HobblePad, out rig.hobbleAudio, "Hobble");
                    }
                }
                // the chain: links hanging between the rings, each shared between both feet by where it hangs
                const int NL = 11; Vector3 C(float t, bool infl)
                {
                    var p = Vector3.Lerp(infl ? endsI[0] : ends[0], infl ? endsI[1] : ends[1], t); p.y = Mathf.Max(p.y - 4f * t * (1f - t) * (infl ? 8f : 13f), 1.6f); return p;
                }
                for (int i = 0; i < NL; i++)
                {
                    float t = (i + 0.5f) / NL; Vector3 c = C(t, false), d = (C(t + 0.5f / NL, false) - C(t - 0.5f / NL, false)); float len = d.magnitude; d /= len;
                    var side = Vector3.Cross(d, Vector3.up).normalized; var v = i % 2 == 0 ? side : Vector3.Cross(side, d);
                    Link(m, 2, c, C(t, true) - c, d, v, 1.25f, Mathf.Max(len * 0.62f - 1.25f, 0.2f), 0.42f,
                         new BoneWeight { boneIndex0 = 0, weight0 = (1f - t) * (1f - OnFoot), boneIndex1 = 2, weight1 = (1f - t) * OnFoot, boneIndex2 = 1, weight2 = t * (1f - OnFoot), boneIndex3 = 3, weight3 = t * OnFoot });
                }
                rig.hobble = WearRenderer(m, "Hobble", root, new[] { shinL, shinR, footL, footR }, mats, right, up, fwd, s, xs);
                rig.hobble.gameObject.SetActive(false);
            }

            // ---------------------------------------------------------------- visor
            if (o.visor && head != null)
            {
                Step("visor");
                float Rad(float[] g, int i, int j) => g[Mathf.Clamp(i, 0, VisorNA - 1) * VisorNZ + Mathf.Clamp(j, 0, VisorNZ - 1)];
                float A(int i) => Mathf.Lerp(VisorA0, VisorA1, i / (VisorNA - 1f)) * Mathf.Deg2Rad; float Z(float j) => Mathf.Lerp(VisorZ0, VisorZ1, j / (VisorNZ - 1f));
                Vector3 Dir(float a) => new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                // the band narrows over the bridge and is tall over the eyes: which rows of the grid it covers, by angle
                float J0(float a) => Mathf.Lerp(4.6f, 3.1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 58f, Mathf.Abs(a) * Mathf.Rad2Deg)));
                float J1(float a) => Mathf.Lerp(8.6f, 11.6f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 58f, Mathf.Abs(a) * Mathf.Rad2Deg)));
                Vector3 On(float[] g, int i, float j, float lift)
                {
                    int j0 = Mathf.FloorToInt(j); float r = Mathf.Lerp(Rad(g, i, j0), Rad(g, i, j0 + 1), j - j0);
                    return new Vector3(0f, VisorAxisY, Z(j)) + Dir(A(i)) * (r + lift);
                }
                var m = new WearMesh(); var sc = new WearMesh(); const int NJ = 10; var w0 = W1(0);
                void Sheet(WearMesh to, int k, int i0, int i1, Func<int, float, float> row, Func<float, float> lift, bool outward, Func<int, float, Vector2> uv)
                {
                    int s0 = to.V.Count, nj = NJ + 1;
                    for (int i = i0; i <= i1; i++)
                        for (int q = 0; q <= NJ; q++)
                        {
                            float t = q / (float)NJ, j = row(i, t); Vector3 c = On(VisorR, i, j, lift(t)), ci = On(VisorRInflated, i, j, lift(t));
                            int ia = Mathf.Max(i - 1, 0), ib = Mathf.Min(i + 1, VisorNA - 1);
                            var n = Vector3.Cross(On(VisorR, ib, j, lift(t)) - On(VisorR, ia, j, lift(t)), On(VisorR, i, Mathf.Min(j + 0.4f, VisorNZ - 1f), lift(Mathf.Min(t + 0.04f, 1f))) - On(VisorR, i, Mathf.Max(j - 0.4f, 0f), lift(Mathf.Max(t - 0.04f, 0f))));
                            if ((Vector3.Dot(n, Dir(A(i))) < 0f) == outward) n = -n;
                            to.Add(c, ci, n, uv(i, t), w0);
                        }
                    for (int i = 0; i < i1 - i0; i++) for (int q = 0; q < NJ; q++) { int a = s0 + i * nj + q; to.Quad(k, a, a + 1, a + 1 + nj, a + nj); }
                }
                float Row(int i, float t) => Mathf.Lerp(J0(A(i)), J1(A(i)), t);
                float Dome(float t) => 0.75f + 1.05f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(2f * t - 1f, 4f)));          // stands 0.75 cm off at the rim, 1.8 in the middle
                Sheet(m, 0, 0, VisorNA - 1, Row, Dome, true, (i, t) => new Vector2(i / (VisorNA - 1f), t));
                Sheet(m, 0, 0, VisorNA - 1, Row, t => 0.25f, false, (i, t) => new Vector2(i / (VisorNA - 1f), t));
                // orange trim all round its edge
                var rim = new List<Vector3>(); var rimI = new List<Vector3>();
                void Rim(int i, float t) { rim.Add(On(VisorR, i, Row(i, t), 0.5f)); rimI.Add(On(VisorRInflated, i, Row(i, t), 0.5f)); }
                for (int i = 0; i < VisorNA; i++) Rim(i, 0f);
                for (int q = 1; q < NJ; q++) Rim(VisorNA - 1, q / (float)NJ);
                for (int i = VisorNA - 1; i >= 0; i--) Rim(i, 1f);
                for (int q = NJ - 1; q > 0; q--) Rim(0, q / (float)NJ);
                Tube(m, 3, rim.ToArray(), rimI.ToArray(), 0.5f, 8, true, i => w0); m.Sub(1); m.Sub(2);
                rig.visor = WearRenderer(m, "Visor", root, new[] { head }, mats, right, up, fwd, s, xs);
                // the screens: one over each eye, text running from the snout backwards on his left and backwards to the snout on his right, so both read properly
                int iq = Enumerable.Range(0, VisorNA).First(i => A(i) * Mathf.Rad2Deg > 37f), ie = VisorNA - 2;
                foreach (bool left in new[] { true, false })
                {
                    int i0 = left ? iq : VisorNA - 1 - ie, i1 = left ? ie : VisorNA - 1 - iq;
                    Sheet(sc, 0, i0, i1, (i, t) => Row(i, 0.06f + 0.88f * t), t => Dome(0.06f + 0.88f * t) + 0.12f, true,
                          (i, t) => new Vector2(left ? 1f - t : t, left ? 1f - (i - i0) / (float)(i1 - i0) : (i - i0) / (float)(i1 - i0)));
                }
                rig.screenMat = VisorMaterial(o.resoniteMode);
                rig.screen = WearRenderer(sc, "VisorScreen", root, new[] { head }, new[] { rig.screenMat }, right, up, fwd, s, xs);
                rig.visor.gameObject.SetActive(false); rig.screen.gameObject.SetActive(false);
            }

            // ---------------------------------------------------------------- leash
            if (o.leash && rig.ring != null) BuildLeash(root, sys, rig, right, up, fwd, s, xs, o, strap, brass, orange);
            if (o.towing && !o.resoniteMode && (rig.leashPb != null || handleTows.Count > 0)) BuildTow(root, rig, s);
            return rig;
        }

        static Material VisorMaterial(bool resonite)
        {
            var tex = Tex2D(Root + "/Textures/Basaultus_Visor.png", true, false);
            var sh = Shader.Find(resonite ? "Unlit/Transparent" : "Basaultus/Visor") ?? Shader.Find("Unlit/Transparent");
            string path = Folder("Generated") + (resonite ? "/BAS_VisorScreenResonite.mat" : "/BAS_VisorScreen.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.mainTexture = tex;
            if (resonite) { m.mainTextureScale = new Vector2(0.25f, 0.25f); m.mainTextureOffset = new Vector2(0f, 0.75f); }      // cell 0
            EditorUtility.SetDirty(m);
            return m;
        }

        // a strap that hangs from the collar's ring, with a loop to hold at the end
        static void BuildLeash(Transform root, Transform sys, WearRig rig, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o, Material strap, Material brass, Material orange)
        {
            Step("leash");
            var dir = new Vector3(0f, -0.25f, 0.97f).normalized; float L = LeashBone * 100f;
            Vector3 MP(Vector3 c) => ModelPoint(root, right, up, fwd, s, xs, c);
            var bones = new List<Transform>(); Transform par = rig.ring;
            for (int i = 0; i <= LeashBones; i++)
            {
                var n = NewNode(Prefix + (i == LeashBones ? "LeashHand" : "Leash" + i), par, MP(leashAt + dir * (L * i)), root.rotation).transform;
                bones.Add(n); par = n;
            }
            rig.leashBones = bones.ToArray();
            var m = new WearMesh(); var side = Vector3.right; var nrm = Vector3.Cross(dir, side).normalized;
            BoneWeight At(float t) { float u = Mathf.Clamp(t, 0f, LeashBones - 1e-3f); int b = Mathf.Min((int)u, LeashBones - 1); return W2(b, b + 1, u - b); }
            // strap: rounded flat section
            const int RINGS = LeashBones * 6; const float hw = 1.7f, ht = 0.42f; int s0 = m.V.Count; const int NP = 12;
            Vector2 Sec(int j) { float a = 2f * Mathf.PI * j / NP; return new Vector2(hw * Mathf.Sign(Mathf.Cos(a)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 0.45f), ht * Mathf.Sign(Mathf.Sin(a)) * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 0.6f)); }
            for (int r = 0; r <= RINGS; r++)
                for (int j = 0; j < NP; j++)
                {
                    float t = LeashBones * r / (float)RINGS; var q = Sec(j); var c = leashAt + dir * (2.2f + (L * LeashBones - 2.2f) * r / RINGS) + side * q.x + nrm * q.y;
                    m.Add(c, c, side * (q.x / (hw * hw)) + nrm * (q.y / (ht * ht)), new Vector2(j / (float)NP, r * 0.5f), At(t));
                }
            for (int r = 0; r < RINGS; r++) for (int j = 0; j < NP; j++) { int j1 = (j + 1) % NP; m.Quad(0, s0 + r * NP + j, s0 + (r + 1) * NP + j, s0 + (r + 1) * NP + j1, s0 + r * NP + j1); }
            // snap hook at the ring, loop handle at the end
            Link(m, 1, leashAt + dir * 1.1f, Vector3.zero, dir, nrm, 1.0f, 0.9f, 0.36f, W1(0));
            Block(m, 1, leashAt + dir * 2.7f, Vector3.zero, side, nrm, dir, new Vector3(4f, 1.5f, 1.4f), W1(0));
            var end = leashAt + dir * (L * LeashBones); var wEnd = W1(LeashBones);
            var loop = Enumerable.Range(0, 36).Select(i => { float a = 2f * Mathf.PI * i / 36f; return end + dir * (8.5f - 8.5f * Mathf.Cos(a)) + side * (5.6f * Mathf.Sin(a)); }).ToArray();
            Tube(m, 0, loop, loop, 1.05f, 10, true, i => wEnd);
            Block(m, 2, end + dir * 0.6f, Vector3.zero, side, nrm, dir, new Vector3(4.4f, 1.8f, 2.4f), wEnd);
            rig.leash = WearRenderer(m, "LeashStrap", root, rig.leashBones, new[] { strap, brass, orange }, right, up, fwd, s, xs);
            rig.leash.localBounds = new Bounds(Vector3.zero, Vector3.one * (5f * s / Mathf.Max(rig.leashBones[0].lossyScale.x, 1e-6f)));
            rig.leash.gameObject.SetActive(false);
            if (o.resoniteMode) return;

            var pb = NewPhysBone(sys, rig.leashBones[0]);
            pb.parameter = "BAS_Tow_Leash";
            pb.pull = 0.06f; pb.spring = 0.35f; pb.stiffness = 0.02f; pb.gravity = 0.75f; pb.gravityFalloff = 0f;
            pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.1f;
            pb.limitType = VRCPhysBoneBase.LimitType.None; pb.maxStretch = 0.5f; pb.maxSquish = 0f; pb.stretchMotion = 0f;
            pb.radius = 0.03f * s / Mathf.Max(rig.leashBones[0].lossyScale.x, 1e-6f);
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False; pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            pb.grabMovement = 0.9f; pb.snapToHand = true;
            // it lies on the chest and belly instead of falling through them
            var cols = new List<VRCPhysBoneColliderBase>();
            foreach (var (name, bone, a, b, r) in new[] { ("Chest", "spine.003", new Vector3(-22, 186, 22), new Vector3(22, 186, 22), 31f), ("Belly", "spine.001", new Vector3(0, 172, 6), new Vector3(0, 128, 6), 34f) })
            {
                var t = FindDeep(root, bone); if (t == null) continue;
                Vector3 pa = MP(a), pbp = MP(b); var n = NewNode(Prefix + "LeashCollider" + name, t, 0.5f * (pa + pbp), Quaternion.FromToRotation(Vector3.up, (pbp - pa).normalized));
                var c = Undo.AddComponent<VRCPhysBoneCollider>(n); c.shapeType = VRCPhysBoneColliderBase.ShapeType.Capsule; c.radius = r * 0.01f * s; c.height = (pbp - pa).magnitude + 2f * c.radius;
                cols.Add(c);
            }
            pb.colliders = cols;
            rig.leashPb = pb;
        }

        // ============================================================================================ towing
        // A compass that sits wherever he is being pulled from (leash ring or handle) and looks at the hand end; one contact out along that line
        // is seen by six local receivers, one per direction, which gives OSCLeash the direction in your own frame.
        static void BuildTow(Transform root, WearRig rig, float s)
        {
            Step("towing");
            if (rig.leashPb != null) rig.tow.Add(("BAS_Tow_Leash", rig.ring, rig.leashBones[LeashBones]));
            foreach (var h in handleTows.Where(h => h.pivot != null && h.tip != null)) rig.tow.Add((h.param, h.mount, h.tip));
            VRCPositionConstraint Follow(Transform n, Func<(string, Transform from, Transform to), Transform> pick)
            {
                var c = Undo.AddComponent<VRCPositionConstraint>(n.gameObject);
                for (int i = 0; i < rig.tow.Count; i++) c.Sources.Add(new VRCConstraintSource { SourceTransform = pick(rig.tow[i]), Weight = i == 0 ? 1f : 0f });
                c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true; c.PositionAtRest = n.localPosition; c.PositionOffset = Vector3.zero;
                c.Locked = true; c.IsActive = true;
                return c;
            }
            var holder = NewNode(Prefix + "Tow", root, root.position, root.rotation); rig.compassGo = holder;
            rig.compass = NewNode(Prefix + "TowCompass", holder.transform, rig.tow[0].from.position, root.rotation).transform;
            rig.target = NewNode(Prefix + "TowTarget", holder.transform, rig.tow[0].to.position, root.rotation).transform;
            Follow(rig.compass, t => t.from); Follow(rig.target, t => t.to);
            var aim = NewNode(Prefix + "TowAim", rig.compass, rig.compass.position, root.rotation).transform;
            var ac = Undo.AddComponent<AimConstraint>(aim.gameObject);
            ac.AddSource(new ConstraintSource { sourceTransform = rig.target, weight = 1f });
            ac.aimVector = Vector3.forward; ac.upVector = Vector3.up; ac.worldUpType = AimConstraint.WorldUpType.SceneUp;
            ac.rotationAtRest = aim.localEulerAngles; ac.rotationOffset = Vector3.zero; ac.locked = true; ac.constraintActive = true;
            float R = 0.5f * s;
            var sd = Undo.AddComponent<VRCContactSender>(NewNode(Prefix + "TowNeedle", aim, aim.position + aim.forward * R, aim.rotation));
            sd.shapeType = ContactBase.ShapeType.Sphere; sd.radius = 0.005f * s; sd.localOnly = true; sd.collisionTags = new List<string> { "BasTowDir" };
            foreach (var (n, d) in new[] { ("X+", root.right), ("X-", -root.right), ("Y+", root.up), ("Y-", -root.up), ("Z+", root.forward), ("Z-", -root.forward) })
            {
                // a sphere of radius 1.42 R centred R out: 1 when pulled straight that way, 0 at right angles
                var c = Undo.AddComponent<VRCContactReceiver>(NewNode(Prefix + "Tow" + n.Replace("+", "Plus").Replace("-", "Minus"), rig.compass, rig.compass.position + d * R, rig.compass.rotation));
                c.shapeType = ContactBase.ShapeType.Sphere; c.radius = 1.42f * R; c.receiverType = ContactReceiver.ReceiverType.Proximity; c.parameter = "Leash_" + n;
                c.allowSelf = true; c.allowOthers = false; c.localOnly = true; c.collisionTags = new List<string> { "BasTowDir" };
            }
            holder.SetActive(false);
        }

        // ============================================================================================ animator
        static readonly string[] LeashOut = { "Leash_X+", "Leash_X-", "Leash_Y+", "Leash_Y-", "Leash_Z+", "Leash_Z-" };

        static void BuildWearLayers(AnimatorController fx, Transform root, WearRig rig, Options o)
        {
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            // on while every one of these switches is on; the first one's tablet button lights with it
            void OnOff(string layer, string[] all, params GameObject[] gos)
            {
                foreach (var p in all) Param(fx, p, AnimatorControllerParameterType.Bool);
                var off = Clip(layer.Replace(" ", "_") + "_Off", gos.Select(g => (Path(g.transform), typeof(GameObject), "m_IsActive", 0f)).Concat(Lit(all[0], false)).ToArray());
                var on = Clip(layer.Replace(" ", "_") + "_On", gos.Select(g => (Path(g.transform), typeof(GameObject), "m_IsActive", 1f)).Concat(Lit(all[0], true)).ToArray());
                var sm = NewLayer(fx, layer); var a = St(sm, "Off", off, 300, 0); var b = St(sm, "On", on, 300, 120); sm.defaultState = a;
                var t = Tr(a, b); foreach (var p in all) { t.AddCondition(AnimatorConditionMode.If, 0f, p); Tr(b, a).AddCondition(AnimatorConditionMode.IfNot, 0f, p); }
                if (all.Length > 1)                                    // switching it on puts on what it needs (the leash: the collar)
                {
                    var w = St(sm, "Needs the rest", off, 560, 60); foreach (var p in all.Skip(1)) Drive(w, p, 1f, false);
                    foreach (var p in all.Skip(1)) { var tn = Tr(a, w); tn.AddCondition(AnimatorConditionMode.If, 0f, all[0]); tn.AddCondition(AnimatorConditionMode.IfNot, 0f, p); }
                    Tr(w, a, 6f);
                }
            }

            if (rig.visor != null)
            {
                Step("FX: visor");
                OnOff("BAS Visor", new[] { P_Visor }, rig.visor.gameObject, rig.screen.gameObject);
                string sp = Path(rig.screen.transform);
                {
                    Param(fx, P_Command, AnimatorControllerParameterType.Int);
                    var sm = NewLayer(fx, "BAS Visor Display");
                    for (int k = 0; k < VisorCells; k++)
                    {
                        var st = St(sm, k == 0 ? "Idle" : "Command " + k, Clip("BAS_VisorCell_" + k, (sp, typeof(SkinnedMeshRenderer), "material._Cell", k)), 300 + 260 * (k % 4), 120 * (k / 4));
                        if (k == 0) sm.defaultState = st;
                        bool noAir = k == VisorNoAir; if (noAir && !o.flat) continue;
                        var t = sm.AddAnyStateTransition(st); t.hasExitTime = false; t.duration = 0f; t.canTransitionToSelf = false; t.AddCondition(AnimatorConditionMode.Equals, noAir ? 0 : k, P_Command);
                        if ((k == 0 || noAir) && o.flat) { Param(fx, P_Flat, AnimatorControllerParameterType.Float); t.AddCondition(noAir ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, noAir ? 0.8f : 0.78f, P_Flat); }
                    }
                }
                {
                    Param(fx, "Voice", AnimatorControllerParameterType.Float);
                    var sm = NewLayer(fx, "BAS Visor Voice");
                    var bt = new BlendTree { name = "BAS Visor Voice", blendType = BlendTreeType.Simple1D, blendParameter = "Voice", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(fx));
                    bt.AddChild(Clip("BAS_VisorVoice_0", (sp, typeof(SkinnedMeshRenderer), "material._Voice", 0f)), 0.02f);
                    bt.AddChild(Clip("BAS_VisorVoice_1", (sp, typeof(SkinnedMeshRenderer), "material._Voice", 1f)), 0.5f);
                    sm.defaultState = St(sm, "Voice", bt, 300, 0);
                }
            }
            if (rig.leash != null) OnOff("BAS Leash", new[] { P_Leash, P_Collar }, new[] { rig.leash.gameObject, rig.leashPb != null ? rig.leashPb.gameObject : null }.Where(g => g != null).ToArray());

            // ---- towing: one state pair per thing he can be pulled by, repeating so the strength stays fresh
            if (rig.compass != null && rig.tow.Count > 0)
            {
                Step("FX: towing");
                Param(fx, "IsLocal", AnimatorControllerParameterType.Bool); Param(fx, P_Tow, AnimatorControllerParameterType.Bool);
                Param(fx, "Leash_IsGrabbed", AnimatorControllerParameterType.Bool); Param(fx, "Leash_Stretch", AnimatorControllerParameterType.Float);
                foreach (var n in LeashOut) Param(fx, n, AnimatorControllerParameterType.Float);
                string cp = Path(rig.compass), tp = Path(rig.target), hp = Path(rig.compassGo.transform);
                (string, Type, string, float)[] Curves(int which) => Enumerable.Range(0, rig.tow.Count).SelectMany(i => new[] { cp, tp }.Select(p => (p, typeof(VRCPositionConstraint), $"Sources.source{i}.Weight", i == which ? 1f : 0f)))
                    .Append((hp, typeof(GameObject), "m_IsActive", which >= 0 ? 1f : 0f)).ToArray();
                var sm = NewLayer(fx, "BAS Tow");
                var idleC = Curves(-1); idleC[0].Item4 = 1f; idleC[1].Item4 = 1f;
                var idle = St(sm, "Free", Clip("BAS_Tow_Free", idleC), 300, 0);
                Drive(idle, "Leash_IsGrabbed", 0f, false); Drive(idle, "Leash_Stretch", 0f, false);
                sm.defaultState = idle;
                for (int i = 0; i < rig.tow.Count; i++)
                {
                    string g = rig.tow[i].param + "_IsGrabbed", str = rig.tow[i].param + "_Stretch";
                    Param(fx, g, AnimatorControllerParameterType.Bool); Param(fx, str, AnimatorControllerParameterType.Float);
                    var clip = Clip("BAS_Tow_" + i, Curves(i));
                    var a = St(sm, rig.tow[i].param + " A", clip, 300 + 240 * (i % 5), 140 + 200 * (i / 5)); var b = St(sm, rig.tow[i].param + " B", clip, 300 + 240 * (i % 5), 210 + 200 * (i / 5));
                    foreach (var st in new[] { a, b }) { DriveCopy(st, str, "Leash_Stretch"); Drive(st, "Leash_IsGrabbed", 1f, false); }
                    var go = Tr(idle, a); go.AddCondition(AnimatorConditionMode.If, 0f, g); go.AddCondition(AnimatorConditionMode.If, 0f, P_Tow); go.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                    if (rig.tow[i].param == "BAS_Tow_Leash") { Param(fx, P_Leash, AnimatorControllerParameterType.Bool); go.AddCondition(AnimatorConditionMode.If, 0f, P_Leash); }
                    foreach (var st in new[] { a, b })
                    {
                        Tr(st, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, g);
                        Tr(st, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Tow);
                    }
                    // clips are 1/60 s long: exit time counts in clip lengths
                    Tr(a, b, 4f); Tr(b, a, 4f);
                }
            }
        }

        static void WearParameters(List<VRCExpressionParameters.Parameter> list, Options o)
        {
            void B(string n, bool def, bool saved, bool synced) => list.Add(new VRCExpressionParameters.Parameter { name = n, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = def ? 1f : 0f, saved = saved, networkSynced = synced });
            if (o.postureCollar) B(P_Collar, false, false, true);
            if (o.hobble) B(P_Hobble, false, false, true);
            if (o.leash && o.postureCollar) B(P_Leash, false, true, true);
            if (o.visor) B(P_Visor, false, true, true);
            if (o.visor || o.tablet) list.Add(new VRCExpressionParameters.Parameter { name = P_Command, valueType = VRCExpressionParameters.ValueType.Int, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.towing)
            {
                B(P_Tow, true, true, false);
                // OSCLeash reads these over OSC: VRChat sends out what's in this list. Local only, so they cost nothing
                list.RemoveAll(p => p.name.StartsWith("Leash_"));
                B("Leash_IsGrabbed", false, false, false);
                foreach (var n in LeashOut.Append("Leash_Stretch"))
                    list.Add(new VRCExpressionParameters.Parameter { name = n, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = 0f, saved = false, networkSynced = false });
            }
        }
        const int VisorCells = 10, VisorNoAir = 9;            // cells of Basaultus_Visor.png used: 0 standing by, 1-8 the commands, 9 no air
    }
}
