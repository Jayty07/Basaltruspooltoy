// Basaultus Pooltoy - restraints (Restraints menu). Part of BasaultusBuilder (see BasaultusSetup.cs).
//
//   Arm Binder: pulls both arms behind the back (elbows back, forearms angled in over the tail base, hands meeting) and
//               holds them there; a form-fitting latex sleeve over each forearm and hand, crisscross lacing between the
//               two, and a padlock where they meet. Uses the arm restriction proxies: the binder sets their rest pose to
//               this one and holds them on it.
//   Ball Mitts: a latex ball over each hand (fingers tucked in), a wrist cuff and a padlock on each.
//   Locks:      once on, neither can be taken off from your own menu (it switches straight back on), and every other
//               Basaultus menu control is frozen while either is on. Another player touching a padlock with a finger
//               unlocks it. Not saved: rejoining or reloading the avatar frees you. VRChat's own menus can't be blocked
//               by an avatar, and neither can picking up world objects.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_Binder = "BAS_ArmBinder";        // synced, not saved
        const string P_Mitts = "BAS_BallMitts";         // synced, not saved
        const string P_BinderPad = "BAS_BinderPadlock"; // receiver: another player's finger on the binder padlock
        const string P_MittPadL = "BAS_MittPadlockL", P_MittPadR = "BAS_MittPadlockR";

        // pose A (model cm): upper arm direction from the shoulder, and where the hand reaches for
        static readonly Vector3 BinderUpperDirL = new Vector3(0.2f, -0.55f, -0.81f), BinderHandAimL = new Vector3(6f, 150f, -78f);

        class ArmSide
        {
            public Transform ua, fa, ha;                         // proxies (visible arm)
            public VRCRotationConstraint uaC, faC, haC;
            public Vector3 uaRestNormal, faRestNormal, uaRestBinder, faRestBinder;   // RotationAtRest (euler)
            public Quaternion R; public Vector3 pivot, elbow;   // forearm/hand world delta in the binder pose: x' = R (x - pivot) + elbow
            public Vector3 Posed(Vector3 x) => R * (x - pivot) + elbow;
            public Vector3 Unposed(Vector3 x) => pivot + Quaternion.Inverse(R) * (x - elbow);
        }
        class RestraintRig
        {
            public GameObject binder, mittL, mittR;
            public ArmSide L, R;
            public List<Transform> fingers = new List<Transform>();
            public AudioSource binderAudio, mittAudioL, mittAudioR;
        }

        static float Unwrap(float a, float reference) { while (a - reference > 180f) a -= 360f; while (a - reference < -180f) a += 360f; return a; }
        static Vector3 Unwrap(Vector3 a, Vector3 r) => new Vector3(Unwrap(a.x, r.x), Unwrap(a.y, r.y), Unwrap(a.z, r.z));

        static RestraintRig BuildRestraints(Transform root, Transform sys, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd,
                                           float s, float xs, Options o)
        {
            var rig = new RestraintRig();
            Transform Prox(string nm) { var t = FindDeep(root, nm); return t != null && proxies.TryGetValue(t, out var p) ? p : null; }
            Transform ProxOrReal(string nm) { var t = FindDeep(root, nm); return t != null && proxies.TryGetValue(t, out var p) ? p : t; }
            var latex = SolidVinyl("BAS_RestraintLatex", new Color(0.03f, 0.03f, 0.035f), 0.96f);
            var strap = SolidVinyl("BAS_RestraintStrap", new Color(0.12f, 0.12f, 0.13f), 0.6f);
            var brass = SolidVinyl("BAS_RestraintLock", new Color(0.82f, 0.68f, 0.32f), 0.9f);
            var orange = SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f);
            float cm = 0.01f * s;
            Vector3 MP(Vector3 m) => ModelPoint(root, right, up, fwd, s, xs, m);
            Vector3 MD(Vector3 m) => ModelDir(right, up, fwd, xs, m);

            // ---------------------------------------------------------------- arm binder
            if (o.armBinder)
            {
                ArmSide Side(bool left)
                {
                    string sfx = left ? "" : ".001";
                    // Resonite: no proxies or constraints; the real arm (its IK puts the hands behind the back)
                    var a = o.resoniteMode ? new ArmSide { ua = ProxOrReal("upper_arm.L" + sfx), fa = ProxOrReal("forearm.L" + sfx), ha = ProxOrReal("hand.L" + sfx) }
                                           : new ArmSide { ua = Prox("upper_arm.L" + sfx), fa = Prox("forearm.L" + sfx), ha = Prox("hand.L" + sfx) };
                    if (a.ua == null || a.fa == null || a.ha == null) return null;
                    a.uaC = a.ua.GetComponent<VRCRotationConstraint>(); a.faC = a.fa.GetComponent<VRCRotationConstraint>(); a.haC = a.ha.GetComponent<VRCRotationConstraint>();
                    if (!o.resoniteMode && (a.uaC == null || a.faC == null)) return null;
                    var dirM = left ? BinderUpperDirL : new Vector3(-BinderUpperDirL.x, BinderUpperDirL.y, BinderUpperDirL.z);
                    var aimM = left ? BinderHandAimL : new Vector3(-BinderHandAimL.x, BinderHandAimL.y, BinderHandAimL.z);
                    Vector3 p1 = a.ua.position, p2 = a.fa.position, p3 = a.ha.position;
                    var R1 = Quaternion.FromToRotation(p2 - p1, MD(dirM));
                    var e = p1 + R1 * (p2 - p1);
                    var R2 = Quaternion.FromToRotation(R1 * (p3 - p2), MP(aimM) - e);
                    var Rf = R2 * R1;
                    a.R = Rf; a.pivot = p2; a.elbow = e;
                    var uaPosed = R1 * a.ua.rotation; var faPosed = Rf * a.fa.rotation;
                    a.uaRestNormal = a.uaC != null ? a.uaC.RotationAtRest : a.ua.localEulerAngles; a.faRestNormal = a.faC != null ? a.faC.RotationAtRest : a.fa.localEulerAngles;
                    a.uaRestBinder = Unwrap((Quaternion.Inverse(a.ua.parent.rotation) * uaPosed).eulerAngles, a.uaRestNormal);
                    a.faRestBinder = Unwrap((Quaternion.Inverse(uaPosed) * faPosed).eulerAngles, a.faRestNormal);
                    return a;
                }
                rig.L = Side(true); rig.R = Side(false);
                if (rig.L == null || rig.R == null)
                {
                    Debug.LogWarning("[Basaultus] Arm binder needs the arm restriction (Restrict arms) for its pose: skipped.");
                    rig.L = rig.R = null;
                }
                else rig.binder = BuildBinderMesh(root, rig, latex, strap, brass, MP, MD, cm, s, fwd, up);
            }

            // ---------------------------------------------------------------- ball mitts
            if (o.ballMitts)
            {
                foreach (bool left in new[] { true, false })
                {
                    string sfx = left ? "" : ".001";
                    var hand = ProxOrReal("hand.L" + sfx);
                    if (hand == null) continue;
                    foreach (var f in new[] { "f_index.01.L", "f_middle.01.L", "f_ring.01.L", "f_pinky.01.L", "thumb.01.L" })
                    {
                        var ft = ProxOrReal(f + sfx);
                        if (ft != null) rig.fingers.Add(ft);
                    }
                    var c = MP(left ? MittLCentre : MittRCentre); float r = (left ? MittLRadius : MittRRadius) * cm;
                    var cuffC = MP(left ? MittLCuffCentre : MittRCuffCentre); var cuffAx = MD(left ? MittLCuffAxis : MittRCuffAxis);
                    float cuffR = (left ? MittLCuffRadius : MittRCuffRadius) * cm;
                    var go = NewNode(Prefix + "BallMitt" + (left ? "L" : "R"), hand, c, Quaternion.LookRotation(fwd, up));
                    var t = go.transform;
                    var V = new List<Vector3>(); var N = new List<Vector3>(); var sub = new[] { new List<int>(), new List<int>(), new List<int>() };
                    // the ball
                    Sphere(V, N, sub[0], t, c, r, 28);
                    // wrist cuff (orange band) and its strap ring
                    Band(V, N, sub[1], t, cuffC, cuffAx, cuffR, 2.4f * cm, 0.9f * cm, 28);
                    // padlock on top of the cuff
                    var lockPos = cuffC + up * (cuffR + 2.2f * cm);
                    Padlock(V, N, sub[2], t, lockPos, up, -cuffAx * (left ? 1f : 1f), cm);
                    var mesh = new Mesh { name = "BAS_BallMittMesh" + (left ? "L" : "R"), subMeshCount = 3 };
                    mesh.SetVertices(V); mesh.SetNormals(N);
                    for (int k = 0; k < 3; k++) mesh.SetTriangles(sub[k], k);
                    mesh.RecalculateBounds();
                    var saved = SaveMesh(mesh, mesh.name);
                    Undo.AddComponent<MeshFilter>(go).sharedMesh = saved;
                    var mr = Undo.AddComponent<MeshRenderer>(go);
                    mr.sharedMaterials = new[] { latex, orange, brass };
                    var pad = NewNode(Prefix + "MittPadlock" + (left ? "L" : "R"), hand, lockPos, Quaternion.LookRotation(fwd, up));
                    PadlockReceiver(pad, left ? P_MittPadL : P_MittPadR, s);
                    var au = MakeAudio(NewNode(Prefix + "MittLockAudio" + (left ? "L" : "R"), hand, lockPos, Quaternion.identity), 2f, 8f, s);
                    if (left) { rig.mittL = go; rig.mittAudioL = au; } else { rig.mittR = go; rig.mittAudioR = au; }
                    go.SetActive(false);
                }
            }
            return rig;
        }

        static void PadlockReceiver(GameObject node, string param, float s)
        {
            var r = Undo.AddComponent<VRCContactReceiver>(node);
            r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 0.06f * s / Mathf.Max(node.transform.lossyScale.x, 1e-6f);
            r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = param;
            r.allowSelf = false; r.allowOthers = true; r.localOnly = false;          // only another player's finger opens it
            r.collisionTags = new List<string> { "Finger" };
        }

        // ------------------------------------------------------------------------------ binder mesh
        static GameObject BuildBinderMesh(Transform root, RestraintRig rig, Material latex, Material strap, Material brass,
                                          Func<Vector3, Vector3> MP, Func<Vector3, Vector3> MD, float cm, float s, Vector3 fwd, Vector3 up)
        {
            Step("arm binder mesh");
            var go = NewNode(Prefix + "ArmBinder", root, root.position, root.rotation);
            var ht = go.transform;
            var bones = new[] { rig.L.fa, rig.L.ha, rig.R.fa, rig.R.ha };
            var V = new List<Vector3>(); var N = new List<Vector3>(); var BW = new List<BoneWeight>();
            var sub = new[] { new List<int>(), new List<int>(), new List<int>() };      // latex, straps, padlock
            void Add(Vector3 world, Vector3 nrm, BoneWeight w) { V.Add(ht.InverseTransformPoint(world)); N.Add(ht.InverseTransformDirection(nrm).normalized); BW.Add(w); }

            // sleeves (rest space, skinned to that arm's forearm and hand)
            var ringWorld = new Dictionary<bool, List<Vector3[]>>();
            foreach (bool left in new[] { true, false })
            {
                var org = left ? SleeveLOrigin : SleeveROrigin; var ax = left ? SleeveLAxis : SleeveRAxis; var upM = left ? SleeveLUp : SleeveRUp;
                var T = left ? SleeveLT : SleeveRT; var Rr = left ? SleeveLR : SleeveRR; float wrist = left ? SleeveLWrist : SleeveRWrist;
                var wM = Vector3.Cross(ax, upM);
                int fi = left ? 0 : 2, hi = left ? 1 : 3;
                BoneWeight Wt(float t)
                {
                    float h = Mathf.Clamp01((t - (wrist - 3f)) / 6f);
                    return new BoneWeight { boneIndex0 = fi, weight0 = 1f - h, boneIndex1 = hi, weight1 = h };
                }
                var rings = new List<Vector3[]>();
                int start = V.Count, nr = T.Length;
                for (int i = 0; i < nr; i++)
                {
                    var ring = new Vector3[SleeveAngles];
                    for (int j = 0; j < SleeveAngles; j++)
                    {
                        float a = -Mathf.PI + 2f * Mathf.PI * (j + 0.5f) / SleeveAngles;
                        var dirM = upM * Mathf.Cos(a) + wM * Mathf.Sin(a);
                        ring[j] = MP(org + ax * T[i] + dirM * Rr[i * SleeveAngles + j]);
                        Add(ring[j], MD(dirM), Wt(T[i]));
                    }
                    rings.Add(ring);
                }
                for (int i = 0; i < nr - 1; i++)
                    for (int j = 0; j < SleeveAngles; j++)
                    {
                        int a0 = start + i * SleeveAngles + j, b0 = start + i * SleeveAngles + (j + 1) % SleeveAngles;
                        AddTriOriented(sub[0], V, N, a0, a0 + SleeveAngles, b0 + SleeveAngles); AddTriOriented(sub[0], V, N, a0, b0 + SleeveAngles, b0);
                    }
                // rounded tip past the fingers
                int last = start + (nr - 1) * SleeveAngles;
                Add(MP(org + ax * (T[nr - 1] + 3f)), MD(ax), Wt(T[nr - 1]));
                int tip = V.Count - 1;
                for (int j = 0; j < SleeveAngles; j++) AddTriOriented(sub[0], V, N, tip, last + j, last + (j + 1) % SleeveAngles);
                // top cuff: a strap band round the elbow end, and a lip tucked in so the open edge never shows
                int c0 = V.Count;
                foreach (var (tc, extra) in new[] { (T[0] - 0.4f, 0.9f), (T[0] + 3.2f, 0.9f) })
                    for (int j = 0; j < SleeveAngles; j++)
                    {
                        float a = -Mathf.PI + 2f * Mathf.PI * (j + 0.5f) / SleeveAngles;
                        var dirM = upM * Mathf.Cos(a) + wM * Mathf.Sin(a);
                        int ri = tc < T[0] + 1f ? 0 : 1;
                        Add(MP(org + ax * tc + dirM * (Rr[ri * SleeveAngles + j] + extra)), MD(dirM), Wt(tc));
                    }
                for (int j = 0; j < SleeveAngles; j++)
                {
                    int a0 = c0 + j, b0 = c0 + (j + 1) % SleeveAngles;
                    AddTriOriented(sub[1], V, N, a0, a0 + SleeveAngles, b0 + SleeveAngles); AddTriOriented(sub[1], V, N, a0, b0 + SleeveAngles, b0);
                }
                int lip = V.Count;
                for (int j = 0; j < SleeveAngles; j++)
                {
                    float a = -Mathf.PI + 2f * Mathf.PI * (j + 0.5f) / SleeveAngles;
                    var dirM = upM * Mathf.Cos(a) + wM * Mathf.Sin(a);
                    Add(MP(org + ax * (T[0] - 0.4f) + dirM * (Rr[j] - 2.2f)), -MD(ax), Wt(T[0]));
                }
                for (int j = 0; j < SleeveAngles; j++)
                {
                    int a0 = c0 + j, b0 = c0 + (j + 1) % SleeveAngles;
                    AddTriOriented(sub[1], V, N, lip + j, a0, b0); AddTriOriented(sub[1], V, N, lip + j, b0, lip + (j + 1) % SleeveAngles);
                }
                ringWorld[left] = rings;
            }

            // crisscross lacing between the sleeves, worked out where the arms are in the binder pose
            var Lr = ringWorld[true]; var Rr2 = ringWorld[false];
            Vector3 Centre(Vector3[] ring) { var c = Vector3.zero; foreach (var p in ring) c += p; return c / ring.Length; }
            Vector3 cLpose = Vector3.zero, cRpose = Vector3.zero;
            foreach (var ring in Lr) cLpose += rig.L.Posed(Centre(ring)); cLpose /= Lr.Count;
            foreach (var ring in Rr2) cRpose += rig.R.Posed(Centre(ring)); cRpose /= Rr2.Count;
            int nl = Mathf.Min(Lr.Count, Rr2.Count);
            var idx = Enumerable.Range(0, 5).Select(k => Mathf.RoundToInt(Mathf.Lerp(3, nl * 0.62f, k / 4f))).ToArray();
            (Vector3 rest, Vector3 posed, int ring) Inner(ArmSide side, List<Vector3[]> rings, int i, Vector3 towards)
            {
                var best = rings[i][0]; float bd = float.MaxValue;
                foreach (var p in rings[i]) { float d = (side.Posed(p) - towards).sqrMagnitude; if (d < bd) { bd = d; best = p; } }
                return (best, side.Posed(best), i);
            }
            var pl = idx.Select(i => Inner(rig.L, Lr, i, cRpose)).ToArray();
            var pr = idx.Select(i => Inner(rig.R, Rr2, i, cLpose)).ToArray();
            BoneWeight Arm(bool left) => new BoneWeight { boneIndex0 = left ? 0 : 2, weight0 = 1f };
            void Strap(Vector3 aPosed, Vector3 bPosed, float rad)
            {
                var d = bPosed - aPosed; if (d.sqrMagnitude < 1e-8f) return;
                var z = d.normalized; var x = Vector3.Cross(z, up); if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(z, fwd); x.Normalize(); var y = Vector3.Cross(z, x);
                int s0 = V.Count; const int n = 8;
                for (int e = 0; e < 2; e++)
                    for (int j = 0; j < n; j++)
                    {
                        float th = 2f * Mathf.PI * j / n; var off = (Mathf.Cos(th) * x + Mathf.Sin(th) * y) * rad;
                        bool left = e == 0; var side = left ? rig.L : rig.R;
                        // each end rides its own arm: store the point where the arm will carry it into place
                        var posed = (left ? aPosed : bPosed) + off;
                        Add(side.Unposed(posed), Quaternion.Inverse(side.R) * off.normalized, Arm(left));
                    }
                for (int j = 0; j < n; j++) { AddTriOriented(sub[1], V, N, s0 + j, s0 + n + j, s0 + n + (j + 1) % n); AddTriOriented(sub[1], V, N, s0 + j, s0 + n + (j + 1) % n, s0 + (j + 1) % n); }
            }
            for (int k = 0; k < idx.Length - 1; k++) { Strap(pl[k].posed, pr[k + 1].posed, 0.8f * cm); Strap(pl[k + 1].posed, pr[k].posed, 0.8f * cm); }

            // padlock where the sleeves meet (by the hands), facing away from the back. It's carried half by each arm, so
            // its rest-pose vertices are solved so the blend lands exactly here in the binder pose.
            var lockPos = 0.5f * (pl[idx.Length - 1].posed + pr[idx.Length - 1].posed) - fwd * (2.5f * cm) - up * (3f * cm);
            var LV = new List<Vector3>(); var LN = new List<Vector3>(); var LT = new List<int>();
            Padlock(LV, LN, LT, null, lockPos, up, -fwd, cm);
            var M = new Matrix4x4();
            var mL = Matrix4x4.TRS(rig.L.elbow - rig.L.R * rig.L.pivot, rig.L.R, Vector3.one);
            var mR = Matrix4x4.TRS(rig.R.elbow - rig.R.R * rig.R.pivot, rig.R.R, Vector3.one);
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) M[i, j] = 0.5f * (mL[i, j] + mR[i, j]);
            var Minv = M.inverse;
            var halfHalf = new BoneWeight { boneIndex0 = 0, weight0 = 0.5f, boneIndex1 = 2, weight1 = 0.5f };
            int l0 = V.Count;
            for (int i = 0; i < LV.Count; i++) Add(Minv.MultiplyPoint3x4(LV[i]), Minv.MultiplyVector(LN[i]), halfHalf);
            foreach (int k in LT) sub[2].Add(l0 + k);
            // the padlock's contact and click sound ride the left forearm, placed so the pose carries them onto the padlock
            var pad = NewNode(Prefix + "BinderPadlock", rig.L.fa, rig.L.Unposed(lockPos), rig.L.fa.rotation);
            PadlockReceiver(pad, P_BinderPad, s);
            rig.binderAudio = MakeAudio(NewNode(Prefix + "BinderLockAudio", rig.L.fa, rig.L.Unposed(lockPos), rig.L.fa.rotation), 2f, 8f, s);

            var mesh = new Mesh { name = "BAS_ArmBinderMesh", subMeshCount = 3 };
            mesh.SetVertices(V); mesh.SetNormals(N);
            for (int k = 0; k < 3; k++) mesh.SetTriangles(sub[k], k);
            mesh.boneWeights = BW.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * ht.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            var saved = SaveMesh(mesh, "BAS_ArmBinderMesh");
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = rig.L.fa; smr.bones = bones;              // bones first, then the skinned mesh that uses them
            smr.sharedMesh = saved;
            smr.sharedMaterials = new[] { latex, strap, brass };
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (3f * s));
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------------------------------------ small shapes (world space, into a renderer's space)
        static void Sphere(List<Vector3> V, List<Vector3> N, List<int> T, Transform space, Vector3 c, float r, int n)
        {
            int s0 = V.Count;
            for (int i = 0; i <= n; i++)
            {
                float th = Mathf.PI * i / n;
                for (int j = 0; j < n; j++)
                {
                    float ph = 2f * Mathf.PI * j / n;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    V.Add(space != null ? space.InverseTransformPoint(c + d * r) : c + d * r); N.Add(space != null ? space.InverseTransformDirection(d) : d);
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int a0 = s0 + i * n + j, b0 = s0 + i * n + (j + 1) % n;
                    AddTriOriented(T, V, N, a0, a0 + n, b0 + n); AddTriOriented(T, V, N, a0, b0 + n, b0);
                }
        }

        // a ring band round an axis: radius r, width w, thickness th
        static void Band(List<Vector3> V, List<Vector3> N, List<int> T, Transform space, Vector3 c, Vector3 axis, float r, float w, float th, int n)
        {
            axis.Normalize();
            var a = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(axis, a);
            var prof = new[] { (r - 0.2f * th, -0.5f * w), (r + th, -0.45f * w), (r + th, 0.45f * w), (r - 0.2f * th, 0.5f * w) };
            int s0 = V.Count;
            foreach (var (rr, h) in prof)
                for (int j = 0; j < n; j++)
                {
                    float ph = 2f * Mathf.PI * j / n; var d = a * Mathf.Cos(ph) + b * Mathf.Sin(ph);
                    var p = c + axis * h + d * rr; var nrm = (d + axis * Mathf.Sign(h) * 0.6f).normalized;
                    V.Add(space != null ? space.InverseTransformPoint(p) : p); N.Add(space != null ? space.InverseTransformDirection(nrm) : nrm);
                }
            for (int k = 0; k < prof.Length - 1; k++)
                for (int j = 0; j < n; j++)
                {
                    int a0 = s0 + k * n + j, b0 = s0 + k * n + (j + 1) % n;
                    AddTriOriented(T, V, N, a0, a0 + n, b0 + n); AddTriOriented(T, V, N, a0, b0 + n, b0);
                }
        }

        // padlock: rounded body plus a shackle arch, centred at c, its shackle towards 'up', its face towards 'face'
        static void Padlock(List<Vector3> V, List<Vector3> N, List<int> T, Transform space, Vector3 c, Vector3 up, Vector3 face, float cm)
        {
            face = (face - up * Vector3.Dot(face, up)).normalized; var side = Vector3.Cross(up, face);
            Vector3 P(Vector3 p) => space != null ? space.InverseTransformPoint(p) : p;
            Vector3 D(Vector3 d) => space != null ? space.InverseTransformDirection(d) : d;
            // body: a box 5 x 4.5 x 2.4 cm
            var hs = new Vector3(2.5f, 2.25f, 1.2f) * cm;
            foreach (var (n, u, w) in new[] { (side, up, face), (-side, up, -face), (up, face, side), (-up, face, -side), (face, side, up), (-face, side, -up) })
            {
                Vector3 Scale(Vector3 dir) => side * (Vector3.Dot(dir, side) * hs.x) + up * (Vector3.Dot(dir, up) * hs.y) + face * (Vector3.Dot(dir, face) * hs.z);
                var fc = c + Scale(n); var du = Scale(u); var dw = Scale(w);
                int k = V.Count;
                V.Add(P(fc - du - dw)); V.Add(P(fc + du - dw)); V.Add(P(fc + du + dw)); V.Add(P(fc - du + dw));
                for (int q = 0; q < 4; q++) N.Add(D(n));
                AddTriOriented(T, V, N, k, k + 1, k + 2); AddTriOriented(T, V, N, k, k + 2, k + 3);
            }
            // shackle: half torus over the top
            float R = 1.6f * cm, r = 0.42f * cm; var top = c + up * hs.y; const int nu = 12, nv = 8;
            int s0 = V.Count;
            for (int i = 0; i <= nu; i++)
            {
                float a = Mathf.PI * i / nu; var dirA = side * Mathf.Cos(a) + up * Mathf.Sin(a); var ctr = top + dirA * R;
                for (int j = 0; j < nv; j++)
                {
                    float b = 2f * Mathf.PI * j / nv; var d = dirA * Mathf.Cos(b) + face * Mathf.Sin(b);
                    V.Add(P(ctr + d * r)); N.Add(D(d));
                }
            }
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    int a0 = s0 + i * nv + j, b0 = s0 + i * nv + (j + 1) % nv;
                    AddTriOriented(T, V, N, a0, a0 + nv, b0 + nv); AddTriOriented(T, V, N, a0, b0 + nv, b0);
                }
        }

        // ------------------------------------------------------------------------------ animator
        static void DriveCopy(AnimatorState st, string from, string to)
        {
            var d = st.behaviours.OfType<VRCAvatarParameterDriver>().FirstOrDefault() ?? st.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
            d.localOnly = true;
            if (d.parameters == null) d.parameters = new List<VRC_AvatarParameterDriver.Parameter>();
            d.parameters.Add(new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Copy, source = from, name = to });
        }

        static void BuildRestraintLayers(AnimatorController fx, Transform root, RestraintRig rig, Options o, List<(string name, bool isFloat)> lockable)
        {
            Step("FX: restraint layers");
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            var clickClips = Sounds("valve_close");
            Param(fx, "IsLocal", AnimatorControllerParameterType.Bool);

            // one restraint: Off <-> On (latched: switches itself straight back on) -> Unlocking (a padlock was touched)
            void Restraint(string layer, string param, string[] pads, (string, Type, string, float)[] offC, (string, Type, string, float)[] onC, AudioSource[] audio, float blend)
            {
                Param(fx, param, AnimatorControllerParameterType.Bool);
                foreach (var p in pads) Param(fx, p, AnimatorControllerParameterType.Bool);
                var off = Clip(layer.Replace(" ", "_") + "_Off", offC);
                var on = Clip(layer.Replace(" ", "_") + "_On", onC);
                var sm = NewLayer(fx, layer);
                var sOff = St(sm, "Off", off, 300, 0);
                var sA = St(sm, "On (latched A)", on, 300, 120);
                var sB = St(sm, "On (latched B)", on, 560, 120);
                var sU = St(sm, "Unlocking", off, 300, 240);
                sm.defaultState = sOff;
                var t = Tr(sOff, sA); t.AddCondition(AnimatorConditionMode.If, 0f, param); t.duration = blend;
                Drive(sA, param, 1f, false); Drive(sB, param, 1f, false);           // can't be switched off from the menu
                // transitions are tried in order: the padlock first, then the latch loop (which also waits while a padlock is touched)
                foreach (var st in new[] { sA, sB })
                    foreach (var p in pads)
                    {
                        var tu = Tr(st, sU); tu.AddCondition(AnimatorConditionMode.If, 0f, p); tu.duration = blend;
                    }
                foreach (var (from, to) in new[] { (sA, sB), (sB, sA) })
                {
                    var tl = Tr(from, to, 0f);
                    foreach (var p in pads) tl.AddCondition(AnimatorConditionMode.IfNot, 0f, p);
                }
                Drive(sU, param, 0f, false);
                foreach (var a in audio)
                    if (a != null && clickClips.Length > 0)
                        PlayAudio(sU, a, root, clickClips, new Vector2(0.8f, 0.9f), new Vector2(1.5f, 1.7f), VRC_AnimatorPlayAudio.Order.Random);
                Tr(sU, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
            }

            if (rig.binder != null)
            {
                var offC = new List<(string, Type, string, float)>(); var onC = new List<(string, Type, string, float)>();
                string bp = Path(rig.binder.transform);
                offC.Add((bp, typeof(GameObject), "m_IsActive", 0f)); onC.Add((bp, typeof(GameObject), "m_IsActive", 1f));
                foreach (var a in new[] { rig.L, rig.R })
                {
                    string up = Path(a.ua), fp = Path(a.fa), hp = Path(a.ha);
                    for (int k = 0; k < 3; k++)
                    {
                        string c = "RotationAtRest." + "xyz"[k];
                        offC.Add((up, typeof(VRCRotationConstraint), c, a.uaRestNormal[k])); onC.Add((up, typeof(VRCRotationConstraint), c, a.uaRestBinder[k]));
                        offC.Add((fp, typeof(VRCRotationConstraint), c, a.faRestNormal[k])); onC.Add((fp, typeof(VRCRotationConstraint), c, a.faRestBinder[k]));
                    }
                    // held fully on the binder pose (the restriction layer sets these the rest of the time)
                    onC.Add((up, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                    onC.Add((fp, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                    if (a.haC != null) onC.Add((hp, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                }
                Restraint("BAS Arm Binder", P_Binder, new[] { P_BinderPad }, offC.ToArray(), onC.ToArray(), new[] { rig.binderAudio }, 0.6f);
            }
            if (rig.mittL != null || rig.mittR != null)
            {
                var offC = new List<(string, Type, string, float)>(); var onC = new List<(string, Type, string, float)>();
                foreach (var m in new[] { rig.mittL, rig.mittR })
                    if (m != null) { offC.Add((Path(m.transform), typeof(GameObject), "m_IsActive", 0f)); onC.Add((Path(m.transform), typeof(GameObject), "m_IsActive", 1f)); }
                foreach (var f in rig.fingers)
                    foreach (var ax in new[] { "x", "y", "z" })
                    {
                        offC.Add((Path(f), typeof(Transform), "m_LocalScale." + ax, f.localScale[ax == "x" ? 0 : ax == "y" ? 1 : 2]));
                        onC.Add((Path(f), typeof(Transform), "m_LocalScale." + ax, 0.12f * f.localScale[ax == "x" ? 0 : ax == "y" ? 1 : 2]));
                    }
                Restraint("BAS Ball Mitts", P_Mitts, new[] { P_MittPadL, P_MittPadR }, offC.ToArray(), onC.ToArray(), new[] { rig.mittAudioL, rig.mittAudioR }, 0.3f);
            }

            // menu lockout: while either restraint is on, every Basaultus menu control is held at the value it had when it
            // went on (copied to a shadow, then copied back every frame, so menu changes snap straight back)
            if ((rig.binder != null || rig.mittL != null || rig.mittR != null) && lockable.Count > 0)
            {
                foreach (var (n, isFloat) in lockable)
                {
                    var ty = isFloat ? AnimatorControllerParameterType.Float : AnimatorControllerParameterType.Bool;
                    Param(fx, n, ty); Param(fx, "BAS_Lk_" + n, ty);
                }
                var sm = NewLayer(fx, "BAS Restraint Menu Lock");
                var free = St(sm, "Free", null, 300, 0);
                var cap = St(sm, "Capture", null, 300, 120);
                var la = St(sm, "Locked A", null, 300, 240);
                var lb = St(sm, "Locked B", null, 560, 240);
                sm.defaultState = free;
                foreach (var (n, _) in lockable) { DriveCopy(cap, n, "BAS_Lk_" + n); DriveCopy(la, "BAS_Lk_" + n, n); DriveCopy(lb, "BAS_Lk_" + n, n); }
                var restraintParams = new List<string>();
                if (rig.binder != null) restraintParams.Add(P_Binder);
                if (rig.mittL != null || rig.mittR != null) restraintParams.Add(P_Mitts);
                foreach (var p in restraintParams) { var t = Tr(free, cap); t.AddCondition(AnimatorConditionMode.If, 0f, p); t.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal"); }
                // order matters: leaving (both restraints off) is tried before the loop
                foreach (var st in new[] { la, lb })
                {
                    var t = Tr(st, free);
                    foreach (var p in restraintParams) t.AddCondition(AnimatorConditionMode.IfNot, 0f, p);
                }
                Tr(cap, la, 0f); Tr(la, lb, 0f); Tr(lb, la, 0f);
            }
        }
    }
}
