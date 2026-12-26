// Basaultus Pooltoy - floor pump, belly valve, vinyl handles and the inflation -> restriction link.
// Part of BasaultusBuilder (see BasaultusSetup.cs).
//
//   Pump   : other players push the T-handle down; every stroke adds air (parameter driver on the wearer).
//   Valve  : the only way to let air out. Touch it to open (hiss + air puffs, steady deflation), touch again to close.
//   Hose   : skinned tube from the pump to the valve, kept attached with VRC Position Constraints; unhooks while the
//            valve is open, and while you're more than a couple of metres from a placed pump.
//   Place  : stowed, the pump rides on your back (70 % size) and still works; "Place Pump" sets it down in front of your
//            right foot and anchors it to the world (VRC constraint Freeze To World); turning it off brings it back.
//   Handles: welded vinyl straps on the arms, thighs, back and tail; others can grab them (PhysBones).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_RestrictEff = "BAS_RestrictEff";   // local: menu restriction combined with inflation (animated parameter)
        const string P_PumpOut = "BAS_PumpOut";           // synced: pump shown
        const string P_PumpBone = "BAS_Pump";              // the T-handle PhysBone's parameter name
        const string P_PumpPress = P_PumpBone + "_Squish"; // local: how far the T-handle is pushed down (0 up .. 1 bottom)
        const float PumpStrokeAt = 0.55f, PumpRearmAt = 0.25f;   // a stroke counts a bit past halfway down
        const string P_ValveOpen = "BAS_ValveOpen";       // synced: valve open
        const string P_ValveTouch = "BAS_ValveTouch";     // local receiver
        const string P_PumpPlaced = "BAS_PumpPlaced";     // synced: pump set down in the world (off = on your back)
        const string P_PumpNear = "BAS_PumpNear";         // local receiver: you're close enough to the pump for the hose

        // stowed pump on the right side of the upper back (model cm, measured clear of the crest spikes and the back handle),
        // and the hose route from it around your right side to the belly valve; deltas = movement at full inflation
        static readonly Vector3 PumpBackBase = new Vector3(-42f, 150f, -46.1f), PumpBackDelta = new Vector3(-10.6f, -2.1f, -23.5f);
        static readonly Vector3 HoseBackC1 = new Vector3(-120f, 145f, -10f), HoseBackC1Delta = new Vector3(-2.6f, 2.8f, -1.2f);
        static readonly Vector3 HoseBackC2 = new Vector3(-100f, 138f, 100f), HoseBackC2Delta = new Vector3(-2.3f, -2.5f, 0.7f);
        const string PumpBackBone = "spine.003", HoseBackBone = "spine.001";
        const float PumpBackScale = 0.7f, PumpNearRadius = 2.6f, HoseDrop = 0.75f;

        // valve attachment measured on the model (cm; +y up, +z forward); delta = how far it moves at full inflation
        static readonly Vector3 ValvePos = new Vector3(7.0f, 143.0f, 37.603f), ValveNormal = new Vector3(0.2548f, -0.3296f, 0.9091f);
        static readonly Vector3 ValveDelta = new Vector3(1.94f, -3.17f, 5.86f);
        const float ValveTop = 2.845f;                   // cap height above the valve base (cm)
        const string ValveBone = "pelvis.L";

        public class PumpRig
        {
            public GameObject pump, hose, air;
            public Transform handle;
            public Vector3 handleUp, handleDown;
            public AudioSource pumpAudio, valveAudio;
            public Material dark;
            public Transform anchor, c1, c2;                 // world anchor (freezes), hose control points
            public Vector3 pumpScale;                        // pump's own local scale when placed
        }

        // ============================================================================================ model-space helpers
        static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // the FBX axis conversion can mirror model x; upper_arm.L sits at model x = +53.6, so measure which side it landed on
        static float ModelXSign(Transform root, Vector3 right)
        {
            var t = FindDeep(root, "upper_arm.L");
            if (t == null) return 1f;
            return Vector3.Dot(t.position - root.position, right) >= 0f ? 1f : -1f;
        }
        static Vector3 ModelVec(Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Vector3 cm) =>
            (right * (xs * cm.x) + up * cm.y + fwd * cm.z) * (0.01f * s);
        static Vector3 ModelPoint(Transform root, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Vector3 cm) =>
            root.position + ModelVec(right, up, fwd, s, xs, cm);
        static Vector3 ModelDir(Vector3 right, Vector3 up, Vector3 fwd, float xs, Vector3 d) =>
            (right * (xs * d.x) + up * d.y + fwd * d.z).normalized;

        // ============================================================================================ assets
        static Material SolidVinyl(string name, Color color, float smooth)
        {
            var sh = Shader.Find("Basaultus/Pooltoy Vinyl Squish") ?? Shader.Find("Standard");
            string path = Folder("Generated") + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_SeamDarken", 0f);
            m.SetFloat("_AOStrength", 0f);
            m.SetFloat("_Squish", 0f);
            m.SetFloat("_Metallic", MetalMaterials.Contains(name) ? (name == "BAS_RobotJoint" ? 0.5f : 0.9f) : 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // replaces the generated mesh asset outright (copying new data into the old mesh in place is a riskier path for Unity,
        // especially when the vertex layout, bones or blend shapes change between versions)
        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = Folder("Generated") + "/" + name + ".asset";
            Step("saving mesh " + name);
            m.name = name;
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // small procedural mesh builder: cylinders / elliptic prisms, boxes, swept straps; optional single-bone skinning
        class MeshBuilder
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<BoneWeight> W = new List<BoneWeight>();
            readonly List<List<int>> sub = new List<List<int>> { new List<int>() };
            int cur;
            public int bone;
            public Matrix4x4 xf = Matrix4x4.identity;

            public void UseSubmesh(int i) { while (sub.Count <= i) sub.Add(new List<int>()); cur = i; }
            public List<int> Triangles => sub[0];

            int Add(Vector3 p, Vector3 n, Vector2 uv)
            {
                V.Add(xf.MultiplyPoint3x4(p)); N.Add(xf.MultiplyVector(n).normalized); U.Add(uv);
                W.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                return V.Count - 1;
            }

            // orientation from the vertex normals, so winding never has to be worked out by hand
            void Tri(int a, int b, int c)
            {
                var fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(fn, N[a] + N[b] + N[c]) < 0f) { int k = b; b = c; c = k; }
                var t = sub[cur]; t.Add(a); t.Add(b); t.Add(c);
            }

            static void Basis(Vector3 axis, out Vector3 a, out Vector3 b)
            {
                var r = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
                a = Vector3.Cross(axis, r).normalized; b = Vector3.Cross(axis, a).normalized;
            }

            public void Prism(Vector3 c0, Vector3 axis, float ra, float rb, float h, int seg)
            {
                axis.Normalize(); Basis(axis, out var a, out var b);
                var c1 = c0 + axis * h;
                int s0 = V.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float ang = 2f * Mathf.PI * i / seg, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    var off = a * (ca * ra) + b * (sa * rb);
                    var n = a * (ca / Mathf.Max(ra, 1e-6f)) + b * (sa / Mathf.Max(rb, 1e-6f));
                    Add(c0 + off, n, new Vector2((float)i / seg, 0f));
                    Add(c1 + off, n, new Vector2((float)i / seg, 1f));
                }
                for (int i = 0; i < seg; i++) { int k = s0 + i * 2; Tri(k, k + 1, k + 3); Tri(k, k + 3, k + 2); }
                Cap(c1, axis, a, b, ra, rb, seg);
                Cap(c0, -axis, a, b, ra, rb, seg);
            }

            void Cap(Vector3 c, Vector3 n, Vector3 a, Vector3 b, float ra, float rb, int seg)
            {
                int ctr = Add(c, n, new Vector2(0.5f, 0.5f)); int r0 = V.Count;
                for (int i = 0; i < seg; i++)
                {
                    float ang = 2f * Mathf.PI * i / seg;
                    Add(c + a * (Mathf.Cos(ang) * ra) + b * (Mathf.Sin(ang) * rb), n, new Vector2(0.5f + 0.5f * Mathf.Cos(ang), 0.5f + 0.5f * Mathf.Sin(ang)));
                }
                for (int i = 0; i < seg; i++) Tri(ctr, r0 + i, r0 + (i + 1) % seg);
            }

            public void Cylinder(Vector3 c0, Vector3 axis, float r, float h, int seg) => Prism(c0, axis, r, r, h, seg);

            // rounded-rectangle plate along local x (halfL) and z (halfW), h tall, with a chamfered top edge and a ringed top
            // (so it can be draped onto curved vinyl without the surface poking through)
            public void Plate(Vector3 c0, float halfL, float halfW, float h, float corner, float chamfer, int seg, int rings)
            {
                var O = new List<Vector2>(); var ON = new List<Vector2>();
                var cc = new[] { new Vector2(halfL - corner, halfW - corner), new Vector2(-(halfL - corner), halfW - corner),
                                 new Vector2(-(halfL - corner), -(halfW - corner)), new Vector2(halfL - corner, -(halfW - corner)) };
                for (int c = 0; c < 4; c++)
                    for (int k = 0; k <= seg; k++)
                    {
                        float a = Mathf.PI * 0.5f * (c + k / (float)seg);
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        O.Add(cc[c] + d * corner); ON.Add(d);
                    }
                int m = O.Count;
                Vector3 At(Vector2 q, float y) => c0 + new Vector3(q.x, y, q.y);
                int b0 = V.Count; for (int k = 0; k < m; k++) Add(At(O[k], 0f), new Vector3(ON[k].x, 0f, ON[k].y), new Vector2(k / (float)m, 0f));
                int b1 = V.Count; for (int k = 0; k < m; k++) Add(At(O[k], h - chamfer), new Vector3(ON[k].x, 0f, ON[k].y), new Vector2(k / (float)m, 0.5f));
                for (int k = 0; k < m; k++) { int k1 = (k + 1) % m; Tri(b0 + k, b1 + k, b1 + k1); Tri(b0 + k, b1 + k1, b0 + k1); }
                int e0 = V.Count; for (int k = 0; k < m; k++) Add(At(O[k], h - chamfer), new Vector3(ON[k].x, 1f, ON[k].y), new Vector2(k / (float)m, 0.6f));
                int e1 = V.Count; for (int k = 0; k < m; k++) Add(At(O[k] - ON[k] * chamfer, h), new Vector3(ON[k].x, 1f, ON[k].y), new Vector2(k / (float)m, 0.7f));
                for (int k = 0; k < m; k++) { int k1 = (k + 1) % m; Tri(e0 + k, e1 + k, e1 + k1); Tri(e0 + k, e1 + k1, e0 + k1); }
                int prev = V.Count; for (int k = 0; k < m; k++) Add(At(O[k] - ON[k] * chamfer, h), Vector3.up, new Vector2(0.5f + 0.5f * ON[k].x, 0.5f + 0.5f * ON[k].y));
                for (int r = rings - 1; r >= 1; r--)
                {
                    float f = r / (float)rings;
                    int st = V.Count;
                    for (int k = 0; k < m; k++) Add(At((O[k] - ON[k] * chamfer) * f, h), Vector3.up, new Vector2(0.5f + 0.5f * f * ON[k].x, 0.5f + 0.5f * f * ON[k].y));
                    for (int k = 0; k < m; k++) { int k1 = (k + 1) % m; Tri(prev + k, st + k, st + k1); Tri(prev + k, st + k1, prev + k1); }
                    prev = st;
                }
                int top = Add(At(Vector2.zero, h), Vector3.up, new Vector2(0.5f, 0.5f));
                for (int k = 0; k < m; k++) Tri(prev + k, top, prev + (k + 1) % m);
                int bot = Add(c0, Vector3.down, new Vector2(0.5f, 0.5f));
                int bb = V.Count; for (int k = 0; k < m; k++) Add(At(O[k], 0f), Vector3.down, new Vector2(0.5f, 0.5f));
                for (int k = 0; k < m; k++) Tri(bb + k, bot, bb + (k + 1) % m);
            }

            // flat oval pad along local x (halfAlong) and z (halfAcross), h tall, with a finely ringed top so it can be draped
            // onto curved vinyl without the surface poking through
            public void Pad(Vector3 c0, float halfAlong, float halfAcross, float h, int seg, int rings)
            {
                var c1 = c0 + Vector3.up * h;
                int s0 = V.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float ang = 2f * Mathf.PI * i / seg, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    var off = new Vector3(ca * halfAlong, 0f, sa * halfAcross);
                    var n = new Vector3(ca / Mathf.Max(halfAlong, 1e-6f), 0f, sa / Mathf.Max(halfAcross, 1e-6f));
                    Add(c0 + off, n, new Vector2((float)i / seg, 0f));
                    Add(c1 + off, n, new Vector2((float)i / seg, 1f));
                }
                for (int i = 0; i < seg; i++) { int k = s0 + i * 2; Tri(k, k + 1, k + 3); Tri(k, k + 3, k + 2); }
                int ctr = Add(c1, Vector3.up, new Vector2(0.5f, 0.5f)), prev = -1;
                for (int r = 1; r <= rings; r++)
                {
                    float f = (float)r / rings;
                    int start = V.Count;
                    for (int i = 0; i < seg; i++)
                    {
                        float ang = 2f * Mathf.PI * i / seg, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                        Add(c1 + new Vector3(ca * halfAlong * f, 0f, sa * halfAcross * f), Vector3.up, new Vector2(0.5f + 0.5f * f * ca, 0.5f + 0.5f * f * sa));
                    }
                    for (int i = 0; i < seg; i++)
                    {
                        int j = (i + 1) % seg;
                        if (r == 1) Tri(ctr, start + i, start + j);
                        else { Tri(prev + i, start + i, start + j); Tri(prev + i, start + j, prev + j); }
                    }
                    prev = start;
                }
                Cap(c0, Vector3.down, Vector3.right, Vector3.forward, halfAlong, halfAcross, seg);
            }

            public void Box(Vector3 c, Vector3 size)
            {
                var hs = size * 0.5f;
                foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    var u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                    var w = Vector3.Cross(n, u);
                    var fc = c + Vector3.Scale(n, hs);
                    var du = Vector3.Scale(u, hs); var dw = Vector3.Scale(w, hs);
                    int k = Add(fc - du - dw, n, new Vector2(0, 0)); Add(fc + du - dw, n, new Vector2(1, 0));
                    Add(fc + du + dw, n, new Vector2(1, 1)); Add(fc - du + dw, n, new Vector2(0, 1));
                    Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3);
                }
            }

            // closed profile (x = across the width, y = through the thickness) swept along a path
            public void Sweep(Vector3[] P, Vector3[] side, Vector3[] nrm, Vector2[] prof, Vector2[] profN)
            {
                int m = prof.Length, s0 = V.Count;
                for (int i = 0; i < P.Length; i++)
                    for (int j = 0; j < m; j++)
                        Add(P[i] + side[i] * prof[j].x + nrm[i] * prof[j].y, side[i] * profN[j].x + nrm[i] * profN[j].y,
                            new Vector2((float)j / m, (float)i / (P.Length - 1)));
                for (int i = 0; i < P.Length - 1; i++)
                    for (int j = 0; j < m; j++)
                    {
                        int a = s0 + i * m + j, b = s0 + i * m + (j + 1) % m;
                        Tri(a, a + m, b + m); Tri(a, b + m, b);
                    }
                foreach (int i in new[] { 0, P.Length - 1 })
                {
                    var tan = (i == 0 ? P[0] - P[1] : P[i] - P[i - 1]).normalized;
                    int ctr = Add(P[i], tan, new Vector2(0.5f, 0.5f)); int r0 = V.Count;
                    for (int j = 0; j < m; j++) Add(P[i] + side[i] * prof[j].x + nrm[i] * prof[j].y, tan, prof[j]);
                    for (int j = 0; j < m; j++) Tri(ctr, r0 + j, r0 + (j + 1) % m);
                }
            }

            public Mesh ToMesh(string name, bool skinned = false)
            {
                var mesh = new Mesh { name = name };
                if (V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, U);
                mesh.subMeshCount = sub.Count;
                for (int i = 0; i < sub.Count; i++) mesh.SetTriangles(sub[i], i);
                if (skinned) mesh.boneWeights = W.ToArray();
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        static void AddTriOriented(List<int> T, List<Vector3> V, List<Vector3> N, int a, int b, int c)
        {
            var fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (Vector3.Dot(fn, N[a] + N[b] + N[c]) < 0f) { int k = b; b = c; c = k; }
            T.Add(a); T.Add(b); T.Add(c);
        }

        // ============================================================================================ pump + valve + hose
        // the pump's body and its T-handle, standing on pt
        static void PumpMeshes(Transform pt, float s, Material orange, Material dark, out Transform rod, out Transform handle, out float travel, out float topY, out float capY)
        {
            var mb = new MeshBuilder();
            mb.UseSubmesh(0);                                                                              // orange barrel
            mb.Cylinder(new Vector3(0f, 0.024f, 0f) * s, Vector3.up, 0.065f * s, 0.70f * s, 28);
            mb.UseSubmesh(1);                                                                              // dark plastic
            mb.Box(new Vector3(0f, 0.012f, 0f) * s, new Vector3(0.36f, 0.024f, 0.15f) * s);               // foot plate
            mb.Cylinder(new Vector3(0f, 0.724f, 0f) * s, Vector3.up, 0.052f * s, 0.03f * s, 24);          // top cap
            mb.Cylinder(new Vector3(-0.06f, 0.07f, 0f) * s, Vector3.left, 0.017f * s, 0.06f * s, 14);     // outlet spout (towards the body)
            var bodyGo = NewNode(Prefix + "PumpBody", pt, pt.position, pt.rotation);
            Undo.AddComponent<MeshFilter>(bodyGo).sharedMesh = SaveMesh(mb.ToMesh("BAS_PumpMesh"), "BAS_PumpMesh");
            Undo.AddComponent<MeshRenderer>(bodyGo).sharedMaterials = new[] { orange, dark };

            // T-handle on its rod
            travel = 0.34f * s; topY = 1.12f * s; capY = 0.74f * s;
            rod = NewNode(Prefix + "PumpRod", pt, pt.TransformPoint(new Vector3(0f, capY, 0f)), pt.rotation).transform;
            handle = NewNode(Prefix + "PumpHandle", rod, pt.TransformPoint(new Vector3(0f, topY, 0f)), pt.rotation).transform;
            var hb = new MeshBuilder();
            hb.Cylinder(new Vector3(-0.17f, 0f, 0f) * s, Vector3.right, 0.022f * s, 0.34f * s, 18);       // T-bar
            hb.Cylinder(new Vector3(0f, -0.44f, 0f) * s, Vector3.up, 0.011f * s, 0.44f * s, 12);           // piston rod
            Undo.AddComponent<MeshFilter>(handle.gameObject).sharedMesh = SaveMesh(hb.ToMesh("BAS_PumpHandleMesh"), "BAS_PumpHandleMesh");
            Undo.AddComponent<MeshRenderer>(handle.gameObject).sharedMaterial = dark;
        }

        static PumpRig BuildPump(Animator anim, Transform root, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o,
                                 List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            if (o.resoniteMode) return BuildPumpResonite(anim, root, right, up, fwd, s, xs, o, movers);
            var rig = new PumpRig();
            var frameRot = Quaternion.LookRotation(fwd, up);
            var orange = SolidVinyl("BAS_PropOrange", new Color(0.965f, 0.42f, 0.06f), 0.85f);
            var dark = SolidVinyl("BAS_PropDark", new Color(0.17f, 0.15f, 0.145f), 0.8f);
            rig.dark = dark;

            // ---- valve: anchor on the pelvis, riding outward with the inflation like the vinyl around it
            var vbone = FindDeep(root, ValveBone) ?? HumanBone(anim, HumanBodyBones.Hips);
            var vn = ModelDir(right, up, fwd, xs, ValveNormal);
            var vpos = ModelPoint(root, right, up, fwd, s, xs, ValvePos) + vn * (ValveTop * 0.01f * s);
            var valve = NewNode(Prefix + "Valve", vbone, vpos, Quaternion.LookRotation(vn, up)).transform;
            movers.Add((valve, valve.localPosition, vbone.InverseTransformPoint(vpos + ModelVec(right, up, fwd, s, xs, ValveDelta))));
            var vr = Undo.AddComponent<VRCContactReceiver>(valve.gameObject);
            vr.shapeType = ContactBase.ShapeType.Sphere; vr.radius = 0.06f * s;
            vr.receiverType = ContactReceiver.ReceiverType.Constant; vr.parameter = P_ValveTouch;
            vr.allowSelf = o.valveSelf; vr.allowOthers = true; vr.localOnly = false;
            vr.collisionTags = new List<string> { "Hand", "Finger" };
            rig.valveAudio = MakeAudio(NewNode(Prefix + "ValveAudio", valve, valve.position, valve.rotation), 3f, 8f, s);
            rig.air = NewNode(Prefix + "ValveAir", valve, valve.position + vn * (0.01f * s), valve.rotation);
            AirParticles(rig.air, s);
            rig.air.SetActive(false);

            // ---- floor pump in front of the right foot, under an anchor that can freeze to the world
            var anchorGo = NewNode(Prefix + "PumpAnchor", root, root.position + right * (1.32f * s) + fwd * (1.0f * s), frameRot);
            rig.anchor = anchorGo.transform;
            var pump = NewNode(Prefix + "Pump", rig.anchor, rig.anchor.position, rig.anchor.rotation);
            rig.pump = pump;
            var pt = pump.transform;
            rig.pumpScale = pt.localScale;
            PumpMeshes(pt, s, orange, dark, out var rod, out var handle, out float travel, out float topY, out float capY);
            rig.handle = handle;
            rig.handleUp = handle.localPosition;
            rig.handleDown = handle.localPosition - new Vector3(0f, travel, 0f);

            // T-handle: a one-bone PhysBone (rod root at the barrel cap -> handle) that others can grab or push down; it slides
            // down into the barrel (squish) and springs back up. Its _Squish parameter is the stroke.
            var hpb = NewPhysBone(root, rod);
            hpb.parameter = P_PumpBone;
            hpb.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            hpb.pull = 0.6f; hpb.spring = 0.15f; hpb.stiffness = 0.6f; hpb.gravity = 0f;
            hpb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; hpb.immobile = 1f;      // walking doesn't shake it
            hpb.limitType = VRCPhysBoneBase.LimitType.Angle; hpb.maxAngleX = 4f;              // stays upright
            hpb.maxStretch = 0f; hpb.maxSquish = travel / (topY - capY);                      // slides down the full stroke
            hpb.stretchMotion = 0f;                                                           // only hands squish it
            hpb.radius = 0.07f * s / Mathf.Max(rod.lossyScale.x, 1e-6f);
            hpb.grabMovement = 1f; hpb.snapToHand = false;
            hpb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            hpb.resetWhenDisabled = true;
            if (o.pumpSelf) { hpb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True; hpb.allowCollision = VRCPhysBoneBase.AdvancedBool.True; }
            else
            {
                // other players only: "Other" with the self/others filter (set by name so an SDK change can't break compiling)
                bool g = SetPermissionFilter(hpb, "grabFilter", false, true), c = SetPermissionFilter(hpb, "collisionFilter", false, true);
                hpb.allowGrabbing = g ? VRCPhysBoneBase.AdvancedBool.Other : VRCPhysBoneBase.AdvancedBool.True;
                hpb.allowCollision = c ? VRCPhysBoneBase.AdvancedBool.Other : VRCPhysBoneBase.AdvancedBool.True;
                if (!g || !c) Debug.LogWarning("[Basaultus] Couldn't limit the pump handle to other players on this SDK; you can grab it too.");
            }
            rig.pumpAudio = MakeAudio(NewNode(Prefix + "PumpAudio", pt, pt.TransformPoint(new Vector3(0f, 0.6f * s, 0f)), pt.rotation), 4f, 10f, s);

            // "near" contact: a sender on the pump, a receiver round your hips (each client checks it for itself)
            var near = Undo.AddComponent<VRCContactSender>(NewNode(Prefix + "PumpNearSender", pt, pt.position, pt.rotation));
            near.shapeType = ContactBase.ShapeType.Sphere; near.radius = 0.08f * s;
            near.collisionTags = new List<string> { "BasPumpNear" };
            var hips = HumanBone(anim, HumanBodyBones.Hips);
            var nearR = Undo.AddComponent<VRCContactReceiver>(NewNode(Prefix + "PumpNearReceiver", hips, hips.position, root.rotation));
            nearR.shapeType = ContactBase.ShapeType.Sphere; nearR.radius = PumpNearRadius * s;
            nearR.receiverType = ContactReceiver.ReceiverType.Constant; nearR.parameter = P_PumpNear;
            nearR.allowSelf = true; nearR.allowOthers = false; nearR.localOnly = false;
            nearR.collisionTags = new List<string> { "BasPumpNear" };

            // ---- hose: pump spout -> two control points -> valve (cubic). Placed: both controls sit below the midpoint, so the
            // hose sags to the floor. Stowed: they follow a route round your right side (nodes on the spine, riding out with
            // the inflation).
            var hs = NewNode(Prefix + "HoseStart", pt, pt.TransformPoint(new Vector3(-0.12f * s, 0.07f * s, 0f)), pt.rotation).transform;
            var he = NewNode(Prefix + "HoseEnd", valve, valve.position + vn * (0.012f * s), valve.rotation).transform;
            var mid = NewNode(Prefix + "HoseMid", root, 0.5f * (hs.position + he.position), root.rotation).transform;
            var midC = Undo.AddComponent<VRCPositionConstraint>(mid.gameObject);
            midC.Sources.Add(new VRCConstraintSource { SourceTransform = hs, Weight = 0.5f });
            midC.Sources.Add(new VRCConstraintSource { SourceTransform = he, Weight = 0.5f });
            midC.AffectsPositionX = midC.AffectsPositionY = midC.AffectsPositionZ = true;
            midC.PositionAtRest = mid.localPosition; midC.PositionOffset = Vector3.zero;
            midC.Locked = true; midC.IsActive = true;
            var drop = NewNode(Prefix + "HoseDrop", mid, mid.position - up * (HoseDrop * s), mid.rotation).transform;
            rig.c1 = NewNode(Prefix + "HoseCtrl1", drop, drop.position, drop.rotation).transform;
            rig.c2 = NewNode(Prefix + "HoseCtrl2", drop, drop.position, drop.rotation).transform;
            rig.hose = BuildHose(root, hs, rig.c1, rig.c2, he, 0.022f * s, dark, s);

            var hoseBone = FindDeep(root, HoseBackBone) ?? hips;
            Transform BackNode(string name, Vector3 cm, Vector3 deltaCm, Transform bone)
            {
                var p = ModelPoint(root, right, up, fwd, s, xs, cm);
                var n = NewNode(Prefix + name, bone, p, frameRot).transform;
                movers.Add((n, n.localPosition, bone.InverseTransformPoint(p + ModelVec(right, up, fwd, s, xs, deltaCm))));
                return n;
            }
            var c1Back = BackNode("HoseBack1", HoseBackC1, HoseBackC1Delta, hoseBone);
            var c2Back = BackNode("HoseBack2", HoseBackC2, HoseBackC2Delta, hoseBone);
            foreach (var (c, src) in new[] { (rig.c1, c1Back), (rig.c2, c2Back) })
            {
                // weight 1 (stowed): on the back route; weight 0 (placed): back at rest under the floor drop point
                var cc = Undo.AddComponent<VRCPositionConstraint>(c.gameObject);
                cc.Sources.Add(new VRCConstraintSource { SourceTransform = src, Weight = 1f });
                cc.AffectsPositionX = cc.AffectsPositionY = cc.AffectsPositionZ = true;
                cc.PositionAtRest = Vector3.zero; cc.PositionOffset = Vector3.zero;
                cc.Locked = true; cc.IsActive = true; cc.GlobalWeight = 1f;
            }

            // ---- stowed mount on the back (rotated so the spout points outward), and the pump's constraint to it.
            // Weight 1 = on the back; weight 0 = back at rest on the anchor, which the Place layer freezes to the world.
            var backBone = FindDeep(root, PumpBackBone) ?? HumanBone(anim, HumanBodyBones.Chest) ?? hips;
            var backPos = ModelPoint(root, right, up, fwd, s, xs, PumpBackBase);
            var mount = NewNode(Prefix + "PumpBackMount", backBone, backPos, Quaternion.LookRotation(-fwd, up)).transform;
            movers.Add((mount, mount.localPosition, backBone.InverseTransformPoint(backPos + ModelVec(right, up, fwd, s, xs, PumpBackDelta))));
            var pc = Undo.AddComponent<VRCParentConstraint>(pump);
            pc.Sources.Add(new VRCConstraintSource { SourceTransform = mount, Weight = 1f });
            pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
            pc.AffectsRotationX = pc.AffectsRotationY = pc.AffectsRotationZ = true;
            pc.PositionAtRest = Vector3.zero; pc.RotationAtRest = Vector3.zero;
            pc.Locked = true; pc.IsActive = true; pc.GlobalWeight = 1f;
            // the anchor follows a home point in front of your right foot; Place Pump freezes it to the world there. With a source
            // to follow, unfreezing brings it home again, so the next Place sets the pump down in front of you wherever you are
            // (a constraint with no sources just stays wherever it was last frozen)
            var home = NewNode(Prefix + "PumpHome", root, rig.anchor.position, rig.anchor.rotation).transform;
            var ac = Undo.AddComponent<VRCParentConstraint>(anchorGo);
            ac.Sources.Add(new VRCConstraintSource { SourceTransform = home, Weight = 1f });   // zero offsets: the anchor sits on its home
            ac.AffectsPositionX = ac.AffectsPositionY = ac.AffectsPositionZ = true;
            ac.AffectsRotationX = ac.AffectsRotationY = ac.AffectsRotationZ = true;
            ac.PositionAtRest = rig.anchor.localPosition; ac.RotationAtRest = rig.anchor.localEulerAngles;
            ac.Locked = true; ac.IsActive = true; ac.FreezeToWorld = false; ac.GlobalWeight = 1f;
            pt.localScale = rig.pumpScale * PumpBackScale;                       // starts stowed
            return rig;
        }

        static bool SetPermissionFilter(VRCPhysBoneBase pb, string field, bool self, bool others)
        {
            var f = typeof(VRCPhysBoneBase).GetField(field) ?? pb.GetType().GetField(field);
            if (f == null) return false;
            object filter = f.GetValue(pb);
            if (filter == null) return false;
            var fs = filter.GetType().GetField("allowSelf"); var fo = filter.GetType().GetField("allowOthers");
            if (fs == null || fo == null) return false;
            fs.SetValue(filter, self); fo.SetValue(filter, others);
            f.SetValue(pb, filter);
            return true;
        }

        static GameObject BuildHose(Transform root, Transform start, Transform ctrl, Transform ctrl2, Transform end, float radius, Material mat, float s)
        {
            const int NBONES = 12, SUB = 4, SEG = 12;
            var up = root.up;
            Vector3 B(float t) => (1 - t) * (1 - t) * (1 - t) * start.position + 3 * t * (1 - t) * (1 - t) * ctrl.position
                                  + 3 * t * t * (1 - t) * ctrl2.position + t * t * t * end.position;
            Vector3 D(float t)
            {
                var d = 3 * (1 - t) * (1 - t) * (ctrl.position - start.position) + 6 * t * (1 - t) * (ctrl2.position - ctrl.position)
                        + 3 * t * t * (end.position - ctrl2.position);
                return d.sqrMagnitude > 1e-10f ? d.normalized : root.forward;
            }
            var rigT = NewNode(Prefix + "HoseRig", root, root.position, root.rotation).transform;
            var bones = new Transform[NBONES];
            for (int i = 0; i < NBONES; i++)
            {
                float t = i / (float)(NBONES - 1);
                var d = D(t);
                var bgo = NewNode(Prefix + "HoseBone_" + i, rigT, B(t), Quaternion.LookRotation(d, Mathf.Abs(Vector3.Dot(d, up)) > 0.98f ? root.forward : up));
                // cubic Bezier through the four anchors: weights (1-t)^3, 3t(1-t)^2, 3t^2(1-t), t^3
                var pc = Undo.AddComponent<VRCPositionConstraint>(bgo);
                pc.Sources.Add(new VRCConstraintSource { SourceTransform = start, Weight = (1 - t) * (1 - t) * (1 - t) });
                pc.Sources.Add(new VRCConstraintSource { SourceTransform = ctrl, Weight = 3 * t * (1 - t) * (1 - t) });
                pc.Sources.Add(new VRCConstraintSource { SourceTransform = ctrl2, Weight = 3 * t * t * (1 - t) });
                pc.Sources.Add(new VRCConstraintSource { SourceTransform = end, Weight = t * t * t });
                pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
                pc.PositionAtRest = bgo.transform.localPosition;
                pc.PositionOffset = Vector3.zero;
                pc.SolveInLocalSpace = false;
                pc.Locked = true;
                pc.IsActive = true;
                bones[i] = bgo.transform;
            }
            // each hose section turns to follow the hose (the pump moves between your back and the floor, so the route changes a lot)
            for (int i = 0; i < NBONES; i++)
            {
                var aim = Undo.AddComponent<AimConstraint>(bones[i].gameObject);
                bool last = i == NBONES - 1;
                aim.AddSource(new ConstraintSource { sourceTransform = last ? bones[i - 1] : bones[i + 1], weight = 1f });
                aim.aimVector = last ? Vector3.back : Vector3.forward;
                aim.upVector = Vector3.up;
                aim.worldUpType = AimConstraint.WorldUpType.SceneUp;
                aim.rotationAtRest = bones[i].localEulerAngles;
                aim.rotationOffset = Vector3.zero;
                aim.locked = true;
                aim.constraintActive = true;
            }
            var hose = NewNode(Prefix + "Hose", root, root.position, root.rotation);
            var ht = hose.transform;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var BW = new List<BoneWeight>(); var T = new List<int>();
            int rings = (NBONES - 1) * SUB + 1;
            var prevSide = Vector3.Cross(D(0f), up);
            if (prevSide.sqrMagnitude < 1e-6f) prevSide = root.right;
            prevSide.Normalize();
            for (int r = 0; r < rings; r++)
            {
                float u = r / (float)(rings - 1);
                var c = B(u); var tan = D(u);
                var side = Vector3.Cross(tan, Vector3.Cross(prevSide, tan));          // parallel-transported frame: no twisting
                side = side.sqrMagnitude > 1e-8f ? side.normalized : prevSide;
                prevSide = side;
                var nrm = Vector3.Cross(tan, side).normalized;
                float fb = u * (NBONES - 1); int b0 = Mathf.Min((int)fb, NBONES - 2); float w1 = fb - b0;
                for (int j = 0; j < SEG; j++)
                {
                    float ang = 2 * Mathf.PI * j / SEG;
                    var dir = side * Mathf.Cos(ang) + nrm * Mathf.Sin(ang);
                    V.Add(ht.InverseTransformPoint(c + dir * radius));
                    N.Add(ht.InverseTransformDirection(dir));
                    UV.Add(new Vector2(j / (float)SEG, u * 8f));
                    BW.Add(w1 <= 0.5f ? new BoneWeight { boneIndex0 = b0, weight0 = 1f - w1, boneIndex1 = b0 + 1, weight1 = w1 }
                                      : new BoneWeight { boneIndex0 = b0 + 1, weight0 = w1, boneIndex1 = b0, weight1 = 1f - w1 });
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int j = 0; j < SEG; j++)
                {
                    int a = r * SEG + j, b = r * SEG + (j + 1) % SEG;
                    AddTriOriented(T, V, N, a, a + SEG, b + SEG);
                    AddTriOriented(T, V, N, a, b + SEG, b);
                }
            var mesh = new Mesh { name = "BAS_HoseMesh" };
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * ht.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            var hoseMesh = SaveMesh(mesh, "BAS_HoseMesh");
            Step("hose renderer");
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(hose);
            smr.rootBone = bones[0]; smr.bones = bones;              // bones first, then the skinned mesh that uses them
            smr.sharedMesh = hoseMesh;
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (6f * s));
            return hose;
        }

        static void AirParticles(GameObject go, float s)
        {
            var ps = Undo.AddComponent<ParticleSystem>(go);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);    // duration can't change while playing
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * s, 1.3f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f * s, 0.045f * s);
            main.startColor = new Color(1f, 1f, 1f, 0.3f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 45f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.008f * s;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.4f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
        }

        // ============================================================================================ handles
        // Molded vinyl handles (a loop standing on a bevelled base plate), each a single rigid piece. Built from the surface
        // measured under each one (BasaultusHandleData.cs; spots found by tools/handle_place.py):
        //   - the base plate is draped onto the vinyl vertex by vertex (ringed top, so it follows the curve), and the loop's feet
        //     sit in it; the top bar spans the feet in a clean curve instead of copying bumps in the vinyl;
        //   - the whole handle rides one mount: a child of the bone that moves the vinyl under it, or, where two bones share that
        //     vinyl, a parent constraint blending both. So it never bends with the body's weight paint;
        //   - an "Inflated" blend shape carries it out with the MuscleInflate shape, following the vinyl it sits on;
        //   - the top bar flexes slightly when grabbed (PhysBone pivot); the pivot rides out with the vinyl (mover) and its share
        //     of that motion is taken back out of the blend shape, so nothing moves twice.
        static SkinnedMeshRenderer BuildHandles(Transform root, Transform sys, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up,
                                                Vector3 fwd, float s, float xs, Options o, List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            var dark = SolidVinyl("BAS_PropDark", new Color(0.17f, 0.15f, 0.145f), 0.8f);
            var go = NewNode(Prefix + "Handles", root, root.position, root.rotation);
            var ht = go.transform;
            var bones = new List<Transform>();
            int Idx(Transform t) { int k = bones.IndexOf(t); if (k < 0) { bones.Add(t); k = bones.Count - 1; } return k; }
            Transform Bone(string nm) { var bt = FindDeep(root, nm); if (bt != null && proxies.TryGetValue(bt, out var pv)) bt = pv; return bt; }
            var V = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            var BW = new List<BoneWeight>(); var DV = new List<Vector3>();
            float cm = 0.01f * s;
            foreach (var h in HandleSurfaces)
            {
                Step("handle " + h.name);
                var n = ModelDir(right, up, fwd, xs, h.normal);
                var al = ModelDir(right, up, fwd, xs, h.along);
                var z = Vector3.Cross(al, n).normalized;
                al = Vector3.Cross(n, z).normalized;
                var rot = Quaternion.LookRotation(z, n);                 // local x = along, y = out of the vinyl, z = across
                var p = ModelPoint(root, right, up, fwd, s, xs, h.pos);
                float L = h.length, halfL = 0.5f * L, H = h.archHeight;   // model cm

                // ---- mount: which bones move the vinyl under this handle (summed skin weights over its footprint)
                int nb = h.skinBones.Length;
                var share = new float[nb];
                for (int ix = 0; ix < HandleGridX; ix++)
                    for (int jz = 0; jz < HandleGridZ; jz++)
                    {
                        float gx = HandleGridX0 + ix * HandleGridStep, gz = HandleGridZ0 + jz * HandleGridStep;
                        if (Mathf.Abs(gx) > halfL + 3f || Mathf.Abs(gz) > 0.5f * h.strapWidth + 1.6f) continue;
                        for (int k = 0; k < nb; k++) share[k] += h.skinWeights[(ix * HandleGridZ + jz) * nb + k];
                    }
                var order = Enumerable.Range(0, nb).Where(k => Bone(h.skinBones[k]) != null).OrderByDescending(k => share[k]).ToList();
                if (order.Count == 0) { Debug.LogWarning("[Basaultus] No bones found for handle " + h.name); continue; }
                float total = order.Sum(k => share[k]);
                Transform mount;
                var b1 = Bone(h.skinBones[order[0]]);
                bool twoBones = order.Count > 1 && share[order[1]] >= 0.25f * total;
                int mount2Idx = -1; float f2 = 0f;
                if (o.resoniteMode && twoBones)
                {
                    // Resonite can't run VRChat constraints: skin the handle to an anchor on each bone instead (the same blend,
                    // done by the skinning), so a handle across the shoulder stays put when the arm moves
                    var b2 = Bone(h.skinBones[order[1]]);
                    mount = NewNode(Prefix + "HandleMount_" + h.name, b1, p, rot).transform;
                    mount2Idx = Idx(NewNode(Prefix + "HandleMountB_" + h.name, b2, p, rot).transform);
                    f2 = share[order[1]] / (share[order[0]] + share[order[1]]);
                }
                else if (twoBones)
                {
                    // two bones share it: blend them (parent constraint over two anchor nodes at the handle's pose, zero offsets)
                    var b2 = Bone(h.skinBones[order[1]]);
                    float w1 = share[order[0]], w2 = share[order[1]];
                    mount = NewNode(Prefix + "HandleMount_" + h.name, root, p, rot).transform;
                    var src1 = NewNode(Prefix + "HandleMountA_" + h.name, b1, p, rot).transform;
                    var src2 = NewNode(Prefix + "HandleMountB_" + h.name, b2, p, rot).transform;
                    var mc = Undo.AddComponent<VRCParentConstraint>(mount.gameObject);
                    mc.Sources.Add(new VRCConstraintSource { SourceTransform = src1, Weight = w1 / (w1 + w2) });
                    mc.Sources.Add(new VRCConstraintSource { SourceTransform = src2, Weight = w2 / (w1 + w2) });
                    mc.AffectsPositionX = mc.AffectsPositionY = mc.AffectsPositionZ = true;
                    mc.AffectsRotationX = mc.AffectsRotationY = mc.AffectsRotationZ = true;
                    mc.PositionAtRest = mount.localPosition; mc.RotationAtRest = mount.localEulerAngles;
                    mc.Locked = true; mc.IsActive = true;
                }
                else mount = NewNode(Prefix + "HandleMount_" + h.name, b1, p, rot).transform;
                int mountIdx = Idx(mount);

                // strap baseline / inflation of the top bar: straight between the feet, quadratic through feet and centre
                float hA = HandleGrid(h.h0, -halfL, 0f, 1, 0), hB = HandleGrid(h.h0, halfL, 0f, 1, 0);
                Vector3 DAt(float gx, float gz) => new Vector3(HandleGrid(h.d, gx, gz, 3, 0), HandleGrid(h.d, gx, gz, 3, 1), xs * HandleGrid(h.d, gx, gz, 3, 2));
                var dA = DAt(-halfL, 0f); var dC = DAt(0f, 0f); var dB = DAt(halfL, 0f);
                var pivotMove = rot * (dC * cm);

                int grab = -1;
                if (o.handleGrab)
                {
                    var pivot = NewNode(Prefix + "Handle_" + h.name, mount, p, rot).transform;
                    movers?.Add((pivot, pivot.localPosition, mount.InverseTransformPoint(p + pivotMove)));
                    float top = 0.5f * (hA + hB) + H;
                    NewNode(Prefix + "HandleTip_" + h.name, pivot, p + n * (top * cm), rot);
                    var pb = NewPhysBone(sys, pivot);
                    pb.pull = 0.6f; pb.spring = 0.25f; pb.stiffness = 0.6f; pb.gravity = 0f;
                    pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 1f;
                    pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = 12f;      // a stiff molded handle: it only gives a little
                    pb.radius = 0.5f * H * cm / Mathf.Max(pivot.lossyScale.x, 1e-6f);
                    pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
                    pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
                    pb.grabMovement = 0.8f;
                    pb.isAnimated = true;
                    if (o.towing && !o.resoniteMode)
                    {
                        // towing by a handle: it gives and stretches towards the hand, which shows where and how hard he is pulled
                        pb.parameter = "BAS_Tow_" + h.name; pb.maxAngleX = 55f; pb.maxStretch = 0.9f;
                        handleTows.Add((h.name, mount, pivot, pivot.GetChild(0), pb.parameter));
                    }
                    grab = Idx(pivot);
                }

                var mb = new MeshBuilder();
                int loopVerts = HandleGeometry(mb, h, cm);
                int baseIndex = V.Count;
                for (int i = 0; i < mb.V.Count; i++)
                {
                    var lp = mb.V[i];
                    float gx = lp.x / cm, gz = xs * lp.z / cm, ly = lp.y / cm;   // grid coordinates (model cm; z mirrors with the model)
                    float surf = HandleGrid(h.h0, gx, gz, 1, 0);
                    var dl = DAt(gx, gz);
                    bool loop = i < loopVerts;
                    float wg = 0f;
                    if (loop)
                    {
                        // the feet follow the vinyl; the rest of the loop spans them cleanly
                        float wfoot = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.5f * H, ly));
                        float t = Mathf.InverseLerp(-halfL, halfL, gx);
                        float u = Mathf.Clamp(gx / halfL, -1f, 1f);
                        var dS = dC + (dB - dA) * (0.5f * u) + ((dA + dB) * 0.5f - dC) * (u * u);
                        surf = Mathf.Lerp(Mathf.Lerp(hA, hB, t), surf, wfoot);
                        dl = Vector3.Lerp(dS, dl, wfoot);
                        if (grab >= 0)                                             // only the top bar flexes when grabbed
                        {
                            float tg = Mathf.Clamp01((gx + 0.4f * L) / (0.8f * L));
                            wg = 0.6f * Mathf.Pow(Mathf.Sin(Mathf.PI * tg), 2f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f * H, 0.85f * H, ly));
                        }
                    }
                    else if (ly > 0.3f) dl.y += 0.7f;                              // plate top thickens 7 mm as it inflates
                    var world = p + rot * new Vector3(lp.x, lp.y + surf * cm, lp.z);
                    V.Add(ht.InverseTransformPoint(world));
                    UV.Add(mb.U[i]);
                    var bw = new BoneWeight { boneIndex0 = mountIdx, weight0 = (1f - wg) * (1f - f2) };
                    if (mount2Idx >= 0) { bw.boneIndex1 = mount2Idx; bw.weight1 = (1f - wg) * f2; }
                    if (wg > 0f) { if (mount2Idx >= 0) { bw.boneIndex2 = grab; bw.weight2 = wg; } else { bw.boneIndex1 = grab; bw.weight1 = wg; } }
                    BW.Add(bw);
                    DV.Add(ht.InverseTransformVector(rot * (dl * cm) - wg * pivotMove));
                }
                foreach (int t in mb.Triangles) T.Add(baseIndex + t);
            }
            if (V.Count == 0) { UnityEngine.Object.DestroyImmediate(go); return null; }
            Step($"handles mesh ({V.Count} vertices, {bones.Count} bones)");
            var mesh = new Mesh { name = "BAS_HandlesMesh" };
            mesh.SetVertices(V); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(bt => bt.worldToLocalMatrix * ht.localToWorldMatrix).ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            mesh.AddBlendShapeFrame("Inflated", 100f, DV.ToArray(), null, null);
            var handlesMesh = SaveMesh(mesh, "BAS_HandlesMesh");
            Step("handles renderer");
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = root; smr.bones = bones.ToArray();        // bones first, then the skinned mesh that uses them
            smr.sharedMesh = handlesMesh;
            smr.sharedMaterial = dark;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 1.2f, -1.4f) * s, new Vector3(6f, 4f, 8f) * s);
            return smr;
        }

        // bilinear lookup in a handle grid laid out [x][z][stride] (heights: stride 1, inflation: 3, skin: one per bone)
        static float HandleGrid(float[] g, float gx, float gz, int stride, int comp)
        {
            float fx = Mathf.Clamp((gx - HandleGridX0) / HandleGridStep, 0f, HandleGridX - 1.001f);
            float fz = Mathf.Clamp((gz - HandleGridZ0) / HandleGridStep, 0f, HandleGridZ - 1.001f);
            int i = (int)fx, j = (int)fz; float u = fx - i, w = fz - j;
            float At(int ix, int jz) => g[(ix * HandleGridZ + jz) * stride + comp];
            return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), w);
        }

        // molded handle: a loop (two posts with rounded corners and a slightly dipped grip bar, rounded-rectangle section)
        // standing on a bevelled, rounded base plate. Local x = along, y = out of the surface, z = across. Heights are above the
        // tangent plane; BuildHandles drapes it onto the real surface. Returns the loop's vertex count (the plate follows).
        static int HandleGeometry(MeshBuilder mb, HandleSurface h, float cm)
        {
            float L = h.length * cm, H = h.archHeight * cm, Wd = h.strapWidth * cm, Th = 2.2f * cm;
            float r = Mathf.Min(0.35f * H, 0.3f * L), dip = 0.07f * H, plateH = 0.9f * cm, baseY = plateH - 0.55f * cm;
            float x0 = -0.5f * L, x1 = 0.5f * L;
            var pts = new List<Vector3>();
            const int NV = 6, NA = 8, NT = 14;
            for (int i = 0; i < NV; i++) pts.Add(new Vector3(x0, Mathf.Lerp(baseY, H - r, i / (float)NV), 0f));
            for (int i = 0; i < NA; i++)
            {
                float a = Mathf.PI * (1f - 0.5f * i / NA);
                pts.Add(new Vector3(x0 + r + r * Mathf.Cos(a), H - r + r * Mathf.Sin(a), 0f));
            }
            for (int i = 0; i <= NT; i++)
            {
                float x = Mathf.Lerp(x0 + r, x1 - r, i / (float)NT), u = x / Mathf.Max(0.5f * L - r, 1e-6f);
                pts.Add(new Vector3(x, H - dip * (1f - u * u), 0f));
            }
            for (int i = 1; i <= NA; i++)
            {
                float a = Mathf.PI * 0.5f * (1f - i / (float)NA);
                pts.Add(new Vector3(x1 - r + r * Mathf.Cos(a), H - r + r * Mathf.Sin(a), 0f));
            }
            for (int i = 1; i <= NV; i++) pts.Add(new Vector3(x1, Mathf.Lerp(H - r, baseY, i / (float)NV), 0f));
            var P = pts.ToArray();
            var side = new Vector3[P.Length]; var nrm = new Vector3[P.Length];
            for (int i = 0; i < P.Length; i++)
            {
                var tan = (P[Mathf.Min(i + 1, P.Length - 1)] - P[Mathf.Max(i - 1, 0)]).normalized;
                side[i] = Vector3.forward;
                nrm[i] = new Vector3(-tan.y, tan.x, 0f).normalized;       // outward from the loop
            }
            // rounded-rectangle section: x = across the handle (width), y = through the loop (thickness)
            float hw = 0.5f * Wd, hth = 0.5f * Th, cr = Mathf.Min(0.8f * hth, 0.3f * hw);
            var prof = new List<Vector2>(); var profN = new List<Vector2>();
            var ctrs = new[] { new Vector2(hw - cr, hth - cr), new Vector2(-(hw - cr), hth - cr), new Vector2(-(hw - cr), -(hth - cr)), new Vector2(hw - cr, -(hth - cr)) };
            for (int c = 0; c < 4; c++)
                for (int k = 0; k < 4; k++)
                {
                    float a = Mathf.PI * 0.5f * (c + k / 3f);
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    prof.Add(ctrs[c] + dir * cr); profN.Add(dir);
                }
            mb.Sweep(P, side, nrm, prof.ToArray(), profN.ToArray());
            int loopVerts = mb.V.Count;
            // base plate: sunk 2.5 mm into the vinyl so no edge floats
            mb.Plate(new Vector3(0f, -0.25f * cm, 0f), 0.5f * L + hth + 2.2f * cm, hw + 1.6f * cm, plateH + 0.25f * cm,
                     Mathf.Min(1.6f * cm, 0.6f * (hw + 1.6f * cm)), 0.35f * cm, 4, 5);
            return loopVerts;
        }

        // ============================================================================================ animator helpers
        static BlendTree Tree1DT(AnimatorController c, string name, string param, Motion a, float ta, Motion b, float tb)
        {
            var bt = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(c));
            bt.AddChild(a, ta);
            bt.AddChild(b, tb);
            return bt;
        }

        static BlendTree Tree2D(AnimatorController c, string name, string px, string py, Motion m00, Motion m10, Motion m01, Motion m11)
        {
            var bt = new BlendTree { name = name, blendType = BlendTreeType.FreeformCartesian2D, blendParameter = px, blendParameterY = py, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(c));
            bt.AddChild(m00, new Vector2(0f, 0f));
            bt.AddChild(m10, new Vector2(1f, 0f));
            bt.AddChild(m01, new Vector2(0f, 1f));
            bt.AddChild(m11, new Vector2(1f, 1f));
            return bt;
        }

        static void Drive(AnimatorState st, string param, float value, bool add)
        {
            var d = st.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
            d.localOnly = true;
            if (d.parameters == null) d.parameters = new List<VRC_AvatarParameterDriver.Parameter>();
            d.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = add ? VRC_AvatarParameterDriver.ChangeType.Add : VRC_AvatarParameterDriver.ChangeType.Set,
                name = param,
                value = value
            });
        }

        static void ParamDefaultBool(AnimatorController fx, string name, bool value)
        {
            var ps = fx.parameters;
            for (int i = 0; i < ps.Length; i++) if (ps[i].name == name) ps[i].defaultBool = value;
            fx.parameters = ps;
        }

        // ============================================================================================ pump / valve layers
        static void BuildPumpLayers(AnimatorController fx, Transform root, Options o, PumpRig rig, AnimationClip wait, Func<Transform, string> Path)
        {
            Step("FX: pump and valve layers");
            Param(fx, P_PumpOut, AnimatorControllerParameterType.Bool);
            ParamDefaultBool(fx, P_PumpOut, true);
            Param(fx, P_PumpPress, AnimatorControllerParameterType.Float);
            Param(fx, P_ValveOpen, AnimatorControllerParameterType.Bool);
            Param(fx, P_ValveTouch, AnimatorControllerParameterType.Bool);
            Param(fx, P_PumpPlaced, AnimatorControllerParameterType.Bool);
            Param(fx, P_PumpNear, AnimatorControllerParameterType.Bool);
            ParamDefaultBool(fx, P_PumpNear, true);
            string pumpP = Path(rig.pump.transform), hoseP = Path(rig.hose.transform), airP = Path(rig.air.transform), handleP = Path(rig.handle);

            // ---- placing: stowed on the back <-> anchored to the world in front of the right foot
            {
                string anchorP = Path(rig.anchor), c1P = Path(rig.c1), c2P = Path(rig.c2);
                var sb = rig.pumpScale * PumpBackScale; var sp = rig.pumpScale;
                var stowed = Clip("BAS_Pump_Stowed",
                    (pumpP, typeof(VRCParentConstraint), "GlobalWeight", 1f), (anchorP, typeof(VRCParentConstraint), "FreezeToWorld", 0f),
                    (c1P, typeof(VRCPositionConstraint), "GlobalWeight", 1f), (c2P, typeof(VRCPositionConstraint), "GlobalWeight", 1f),
                    (pumpP, typeof(Transform), "m_LocalScale.x", sb.x), (pumpP, typeof(Transform), "m_LocalScale.y", sb.y), (pumpP, typeof(Transform), "m_LocalScale.z", sb.z));
                var placed = Clip("BAS_Pump_Placed",
                    (pumpP, typeof(VRCParentConstraint), "GlobalWeight", 0f), (anchorP, typeof(VRCParentConstraint), "FreezeToWorld", 1f),
                    (c1P, typeof(VRCPositionConstraint), "GlobalWeight", 0f), (c2P, typeof(VRCPositionConstraint), "GlobalWeight", 0f),
                    (pumpP, typeof(Transform), "m_LocalScale.x", sp.x), (pumpP, typeof(Transform), "m_LocalScale.y", sp.y), (pumpP, typeof(Transform), "m_LocalScale.z", sp.z));
                var sm = NewLayer(fx, "BAS Pump Place");
                var sS = St(sm, "Stowed", stowed, 300, 0);
                var sP = St(sm, "Placed", placed, 300, 120);
                sm.defaultState = sS;
                Tr(sS, sP).AddCondition(AnimatorConditionMode.If, 0f, P_PumpPlaced);
                Tr(sP, sS).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PumpPlaced);
            }

            // ---- pump + hose visibility (the hose unhooks while the valve is open)
            {
                var shown = Clip("BAS_Pump_Shown", (pumpP, typeof(GameObject), "m_IsActive", 1f), (hoseP, typeof(GameObject), "m_IsActive", 1f));
                var hidden = Clip("BAS_Pump_Hidden", (pumpP, typeof(GameObject), "m_IsActive", 0f), (hoseP, typeof(GameObject), "m_IsActive", 0f));
                var unhooked = Clip("BAS_Pump_Unhooked", (pumpP, typeof(GameObject), "m_IsActive", 1f), (hoseP, typeof(GameObject), "m_IsActive", 0f));
                var sm = NewLayer(fx, "BAS Pump Show");
                var sShown = St(sm, "Shown", shown, 300, 0);
                var sHidden = St(sm, "Hidden", hidden, 560, 0);
                var sUnhooked = St(sm, "Unhooked", unhooked, 430, 120);
                sm.defaultState = sShown;
                // hose shown only with the valve shut and you near the pump (always near while it's on your back)
                Tr(sShown, sHidden).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PumpOut);
                Tr(sShown, sUnhooked).AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen);
                Tr(sShown, sUnhooked).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PumpNear);
                Tr(sUnhooked, sHidden).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PumpOut);
                var t0 = Tr(sUnhooked, sShown); t0.AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen); t0.AddCondition(AnimatorConditionMode.If, 0f, P_PumpNear);
                var t1 = Tr(sHidden, sShown); t1.AddCondition(AnimatorConditionMode.If, 0f, P_PumpOut); t1.AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                t1.AddCondition(AnimatorConditionMode.If, 0f, P_PumpNear);
                var t2 = Tr(sHidden, sUnhooked); t2.AddCondition(AnimatorConditionMode.If, 0f, P_PumpOut); t2.AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen);
                var t3 = Tr(sHidden, sUnhooked); t3.AddCondition(AnimatorConditionMode.If, 0f, P_PumpOut); t3.AddCondition(AnimatorConditionMode.IfNot, 0f, P_PumpNear);
            }
            // ---- pump strokes: every full push adds air (only with the valve shut)
            {
                var sm = NewLayer(fx, "BAS Pump Strokes");
                var sUp = St(sm, "Up", wait, 300, 0);
                var sDown = St(sm, "Down (+air)", wait, 300, 120);
                var sFull = St(sm, "Full", wait, 560, 120);
                Drive(sDown, P_Inflate, o.pumpStep, true);
                Drive(sFull, P_Inflate, 1f, false);
                if (o.flat)
                {
                    // flat: strokes fill him back up to normal first
                    Param(fx, P_Flat, AnimatorControllerParameterType.Float);
                    var sFill = St(sm, "Down (fills him up)", wait, 40, 120); var sRound = St(sm, "Back in Shape", wait, 40, 240);
                    Drive(sFill, P_Flat, -FillStep, true); Drive(sRound, P_Flat, 0f, false);
                    PlayAudio(sFill, rig.pumpAudio, root, Sounds("pump_stroke"), new Vector2(0.75f, 0.9f), new Vector2(0.86f, 0.96f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                    var tf = Tr(sUp, sFill);
                    tf.AddCondition(AnimatorConditionMode.Greater, PumpStrokeAt, P_PumpPress); tf.AddCondition(AnimatorConditionMode.If, 0f, P_PumpOut);
                    tf.AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen); tf.AddCondition(AnimatorConditionMode.If, 0f, P_PumpNear);
                    tf.AddCondition(AnimatorConditionMode.Greater, 0.004f, P_Flat);
                    Tr(sFill, sRound).AddCondition(AnimatorConditionMode.Less, 0.02f, P_Flat);
                    foreach (var st in new[] { sFill, sRound }) Tr(st, sUp).AddCondition(AnimatorConditionMode.Less, PumpRearmAt, P_PumpPress);
                }
                PlayAudio(sDown, rig.pumpAudio, root, Sounds("pump_stroke"), new Vector2(0.75f, 0.9f), new Vector2(0.94f, 1.06f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                sm.defaultState = sUp;
                var t = Tr(sUp, sDown);
                t.AddCondition(AnimatorConditionMode.Greater, PumpStrokeAt, P_PumpPress);
                t.AddCondition(AnimatorConditionMode.If, 0f, P_PumpOut);
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                t.AddCondition(AnimatorConditionMode.If, 0f, P_PumpNear);       // no hose, no air
                t.AddCondition(AnimatorConditionMode.Less, 0.995f, P_Inflate);
                if (o.flat) t.AddCondition(AnimatorConditionMode.Less, 0.004f, P_Flat);
                Tr(sDown, sFull).AddCondition(AnimatorConditionMode.Greater, 1f, P_Inflate);
                Tr(sDown, sUp).AddCondition(AnimatorConditionMode.Less, PumpRearmAt, P_PumpPress);
                Tr(sFull, sUp).AddCondition(AnimatorConditionMode.Less, PumpRearmAt, P_PumpPress);
            }
            // ---- valve: touch to open, touch again to close (edge-triggered, held states debounce)
            {
                var sm = NewLayer(fx, "BAS Valve Toggle");
                var closed = St(sm, "Closed", wait, 300, 0);
                var opening = St(sm, "Opening (held)", wait, 560, 0);
                var open = St(sm, "Open", wait, 560, 120);
                var closing = St(sm, "Closing (held)", wait, 300, 120);
                Drive(opening, P_ValveOpen, 1f, false);
                Drive(closing, P_ValveOpen, 0f, false);
                sm.defaultState = closed;
                Tr(closed, opening).AddCondition(AnimatorConditionMode.If, 0f, P_ValveTouch);
                Tr(opening, open, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveTouch);
                Tr(open, closing).AddCondition(AnimatorConditionMode.If, 0f, P_ValveTouch);
                Tr(closing, closed, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveTouch);
                Tr(closed, open).AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen);       // stay in step if it changes elsewhere
                Tr(open, closed).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
            }
            // ---- deflation: while the valve is open the air steadily leaves
            {
                float dt = 0.1f, step = -dt / Mathf.Max(o.deflateSeconds, 0.5f);
                var sm = NewLayer(fx, "BAS Deflate");
                var idle = St(sm, "Idle", wait, 300, 0);
                var ta = St(sm, "Leak A", wait, 300, 120);
                var tb = St(sm, "Leak B", wait, 560, 120);
                var empty = St(sm, "Empty", wait, 430, 240);
                Drive(ta, P_Inflate, step, true);
                Drive(tb, P_Inflate, step, true);
                Drive(empty, P_Inflate, 0f, false);
                sm.defaultState = idle;
                var go = Tr(idle, ta); go.AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen); go.AddCondition(AnimatorConditionMode.Greater, 0.012f, P_Inflate);
                Tr(ta, tb, dt);
                Tr(tb, ta, dt);
                foreach (var st in new[] { ta, tb })
                {
                    Tr(st, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                    Tr(st, empty).AddCondition(AnimatorConditionMode.Less, 0.012f, P_Inflate);
                }
                Tr(empty, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                Tr(empty, idle).AddCondition(AnimatorConditionMode.Greater, 0.03f, P_Inflate);
                if (o.mouthPuff)                                        // a mouth on the valve keeps the air in
                {
                    Param(fx, P_Mouth, AnimatorControllerParameterType.Bool);
                    go.AddCondition(AnimatorConditionMode.IfNot, 0f, P_Mouth);
                    foreach (var st in new[] { ta, tb }) Tr(st, idle).AddCondition(AnimatorConditionMode.If, 0f, P_Mouth);
                }
                if (o.flat)
                {
                    // left open, the valve goes on until there's nothing left in him
                    Param(fx, P_Flat, AnimatorControllerParameterType.Float); Param(fx, P_CanFlat, AnimatorControllerParameterType.Bool);
                    float fs = dt / Mathf.Max(o.deflateSeconds * 0.6f, 0.5f);
                    var fa = St(sm, "Going Flat A", wait, 680, 240); var fb = St(sm, "Going Flat B", wait, 680, 360); var gone = St(sm, "Flat", wait, 430, 360);
                    Drive(fa, P_Flat, fs, true); Drive(fb, P_Flat, fs, true); Drive(gone, P_Flat, 1f, false);
                    foreach (var from in new[] { idle, empty })
                    {
                        var tf = Tr(from, fa); tf.AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen); tf.AddCondition(AnimatorConditionMode.If, 0f, P_CanFlat);
                        tf.AddCondition(AnimatorConditionMode.Less, 0.012f, P_Inflate); tf.AddCondition(AnimatorConditionMode.Less, 0.98f, P_Flat);
                        if (o.mouthPuff) tf.AddCondition(AnimatorConditionMode.IfNot, 0f, P_Mouth);
                    }
                    foreach (var st in new[] { fa, fb })
                    {
                        Tr(st, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                        if (o.mouthPuff) Tr(st, idle).AddCondition(AnimatorConditionMode.If, 0f, P_Mouth);
                        Tr(st, gone).AddCondition(AnimatorConditionMode.Greater, 0.985f, P_Flat);
                    }
                    Tr(fa, fb, dt); Tr(fb, fa, dt);
                    Tr(gone, idle).AddCondition(AnimatorConditionMode.Less, 0.97f, P_Flat);
                    Tr(gone, idle).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                }
            }
            // ---- valve sounds + air puffs (driven by the synced valve state, so everyone hears and sees them)
            {
                var airOn = Clip("BAS_ValveAir_On", (airP, typeof(GameObject), "m_IsActive", 1f));
                var airOff = Clip("BAS_ValveAir_Off", (airP, typeof(GameObject), "m_IsActive", 0f));
                var sm = NewLayer(fx, "BAS Valve Air");
                var shut = St(sm, "Shut", airOff, 300, 0);
                var pop = St(sm, "Pop", airOff, 560, 0);
                var hiss = St(sm, "Hissing", airOn, 560, 120);
                var openEmpty = St(sm, "Open (empty)", airOff, 300, 240);
                var close = St(sm, "Close", airOff, 300, 120);
                PlayAudio(pop, rig.valveAudio, root, Sounds("valve_open"), new Vector2(0.8f, 0.95f), new Vector2(0.95f, 1.05f), VRC_AnimatorPlayAudio.Order.Random);
                PlayAudio(hiss, rig.valveAudio, root, Sounds("valve_hiss"), new Vector2(0.55f, 0.7f), new Vector2(0.92f, 1.08f), VRC_AnimatorPlayAudio.Order.Random, true);
                StopAudio(openEmpty, rig.valveAudio, root);
                PlayAudio(close, rig.valveAudio, root, Sounds("valve_close"), new Vector2(0.8f, 0.95f), new Vector2(0.95f, 1.05f), VRC_AnimatorPlayAudio.Order.Random);
                sm.defaultState = shut; const float PopTime = 0.4f * 60f;                     // 0.4 s to be heard before the hiss takes over the speaker (these clips are 1/60 s long and exit times count in clip lengths)
                Tr(shut, pop).AddCondition(AnimatorConditionMode.If, 0f, P_ValveOpen);
                Tr(pop, hiss, PopTime).AddCondition(AnimatorConditionMode.Greater, 0.012f, P_Inflate);
                if (o.flat)
                {
                    // still hissing while he goes flat
                    foreach (var (from, exit) in new[] { (pop, PopTime), (openEmpty, -1f) })
                    {
                        var th = Tr(from, hiss, exit); th.AddCondition(AnimatorConditionMode.If, 0f, P_CanFlat); th.AddCondition(AnimatorConditionMode.Less, 0.95f, P_Flat);
                    }
                    var te = Tr(hiss, openEmpty); te.AddCondition(AnimatorConditionMode.Less, 0.012f, P_Inflate); te.AddCondition(AnimatorConditionMode.Greater, 0.98f, P_Flat);
                    var tn = Tr(hiss, openEmpty); tn.AddCondition(AnimatorConditionMode.Less, 0.012f, P_Inflate); tn.AddCondition(AnimatorConditionMode.IfNot, 0f, P_CanFlat);
                }
                else Tr(hiss, openEmpty).AddCondition(AnimatorConditionMode.Less, 0.012f, P_Inflate);
                Tr(pop, openEmpty, PopTime).AddCondition(AnimatorConditionMode.Less, 0.013f, P_Inflate);
                Tr(openEmpty, hiss).AddCondition(AnimatorConditionMode.Greater, 0.03f, P_Inflate);
                foreach (var st in new[] { pop, hiss, openEmpty })
                    Tr(st, close).AddCondition(AnimatorConditionMode.IfNot, 0f, P_ValveOpen);
                Tr(close, shut, 0.1f * 60f);
            }
        }
    }
}
