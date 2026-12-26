// Basaultus Pooltoy - restraints (Restraints menu). Part of BasaultusBuilder (see BasaultusSetup.cs).
//
//   Arm Binder: pulls both arms behind the back (elbows back, hands meeting just above the tail) and holds them there, laced
//               into one tapered latex sleeve: buckled cuffs and straps, brass eyelets, an end cap with a D-ring and a padlock.
//               Uses the arm restriction proxies: the binder sets their rest pose to this one and holds them on it.
//   Ball Mitts: a padded, panelled latex ball over each hand (fingers tucked in) with a buckled cuff, a D-ring and a padlock.
//   Bapper Paws: big smooth rubber mitts with flat pink paw pads, on sleeves that reach to just before the elbow. The rubber is thick: his wrist
//               bends a paw only a little and slowly. They leave his menu open (in Resonite the pointer comes out of the paw).
//   Both are modelled in Blender (Blender/ in the repository), come in from Model/Basaultus_Restraints.bytes, and swell with
//   the muscle inflation through their own "Inflated" blend shape.
//   Locks:      once on, none can be taken off from your own menu (it switches straight back on), and every other
//               Basaultus menu control is frozen while the binder or the ball mitts are on. Another player touching a padlock
//               with a finger unlocks it. Not saved: rejoining or reloading the avatar frees you. VRChat's own menus can't be blocked
//               by an avatar, and neither can picking up world objects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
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
        const string P_Binder = "BAS_ArmBinder";        // synced, not saved
        const string P_Mitts = "BAS_BallMitts";         // synced, not saved
        const string P_BinderPad = "BAS_BinderPadlock"; // receiver: another player's finger on the binder padlock
        const string P_MittPadL = "BAS_MittPadlockL", P_MittPadR = "BAS_MittPadlockR";
        const string P_Paws = "BAS_BapperPaws";         // synced, not saved
        const string P_PawPadL = "BAS_PawPadlockL", P_PawPadR = "BAS_PawPadlockR";
        const float PawGive = 0.22f;                    // how much of his wrist's bend gets through the thick rubber
        const float PawWobble = 14f;                    // and how far the heavy paw may lag behind that (degrees)

        class ArmSide
        {
            public Transform ua, fa, ha;                         // proxies (visible arm)
            public VRCRotationConstraint uaC, faC, haC;
            public Vector3 uaRestNormal, faRestNormal, uaRestBinder, faRestBinder;   // RotationAtRest (euler)
            public Quaternion R, Ru; public Vector3 joint, pivot, elbow;   // how the binder pose moves the forearm and hand, x' = R (x - pivot) + elbow, and the upper arm, x' = Ru (x - joint) + joint
            public Matrix4x4 Fore => Matrix4x4.TRS(elbow, R, Vector3.one) * Matrix4x4.Translate(-pivot);
            public Matrix4x4 Upper => Matrix4x4.TRS(joint, Ru, Vector3.one) * Matrix4x4.Translate(-joint);
        }
        class RestraintRig
        {
            public GameObject binder, mittL, mittR, pawL, pawR;
            public ArmSide L, R;
            public List<Transform> fingers = new List<Transform>();
            public AudioSource binderAudio, mittAudioL, mittAudioR, pawAudioL, pawAudioR;
            public List<VRCRotationConstraint> wrists = new List<VRCRotationConstraint>();      // the visible hands, held stiff by the paws
            public List<VRCPhysBone> pawSway = new List<VRCPhysBone>();
            public List<SkinnedMeshRenderer> renderers = new List<SkinnedMeshRenderer>();
            public float[] binderLeft;                       // how much each point of the sleeve belongs to the left arm
        }
        static List<SkinnedMeshRenderer> restraintRenderers;                  // this build's restraints (they inflate with the body)

        // the binder pose: how the forearm and hand (and the upper arm) turn, from three joint positions, in any space
        static void BinderTurn(bool left, Vector3 p1, Vector3 p2, Vector3 p3, Func<Vector3, Vector3> MP, Func<Vector3, Vector3> MD,
                               out Quaternion upper, out Quaternion fore, out Vector3 elbow)
        {
            var dirM = left ? BinderUpperDirL : new Vector3(-BinderUpperDirL.x, BinderUpperDirL.y, BinderUpperDirL.z);
            var aimM = left ? BinderHandAimL : new Vector3(-BinderHandAimL.x, BinderHandAimL.y, BinderHandAimL.z);
            upper = Quaternion.FromToRotation(p2 - p1, MD(dirM));
            elbow = p1 + upper * (p2 - p1);
            fore = Quaternion.FromToRotation(upper * (p3 - p2), MP(aimM) - elbow) * upper;
        }

        static float Unwrap(float a, float reference) { while (a - reference > 180f) a -= 360f; while (a - reference < -180f) a += 360f; return a; }
        static Vector3 Unwrap(Vector3 a, Vector3 r) => new Vector3(Unwrap(a.x, r.x), Unwrap(a.y, r.y), Unwrap(a.z, r.z));

        static RestraintRig BuildRestraints(Animator anim, Transform root, Transform sys, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd,
                                           float s, float xs, Options o, List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            var rig = new RestraintRig();
            restraintRenderers = rig.renderers;
            var pieces = LoadRestraintPieces();
            Transform Prox(string nm) { var t = FindDeep(root, nm); return t != null && proxies.TryGetValue(t, out var p) ? p : null; }
            Transform ProxOrReal(string nm) { var t = FindDeep(root, nm); return t != null && proxies.TryGetValue(t, out var p) ? p : t; }
            var latex = SolidVinyl("BAS_RestraintLatex", new Color(0.03f, 0.03f, 0.035f), 0.96f);
            var strap = SolidVinyl("BAS_RestraintStrap", new Color(0.12f, 0.12f, 0.13f), 0.6f);
            var brass = SolidVinyl("BAS_RestraintLock", new Color(0.82f, 0.68f, 0.32f), 0.9f);
            var orange = SolidVinyl("BAS_DroneOrange", new Color(0.94f, 0.41f, 0.055f), 0.86f);
            var mats = new[] { latex, strap, brass, orange };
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
                    Vector3 p1 = a.ua.position, p2 = a.fa.position, p3 = a.ha.position;
                    BinderTurn(left, p1, p2, p3, MP, MD, out var R1, out var Rf, out var e);
                    a.R = Rf; a.Ru = R1; a.joint = p1; a.pivot = p2; a.elbow = e;
                    var uaPosed = R1 * a.ua.rotation; var faPosed = Rf * a.fa.rotation;
                    a.uaRestNormal = a.uaC != null ? a.uaC.RotationAtRest : a.ua.localEulerAngles; a.faRestNormal = a.faC != null ? a.faC.RotationAtRest : a.fa.localEulerAngles;
                    a.uaRestBinder = Unwrap((Quaternion.Inverse(a.ua.parent.rotation) * uaPosed).eulerAngles, a.uaRestNormal);
                    a.faRestBinder = Unwrap((Quaternion.Inverse(uaPosed) * faPosed).eulerAngles, a.faRestNormal);
                    return a;
                }
                rig.L = Side(true); rig.R = Side(false);
                if (rig.L != null && rig.R != null)
                {
                    if (o.resoniteMode) BuildResoniteGirdle(anim, root, right, up, fwd, s, xs, rig.L.Fore.MultiplyPoint3x4(rig.L.ha.position), rig.R.Fore.MultiplyPoint3x4(rig.R.ha.position));
                    else BuildGirdleMotion(anim, root, sys, right, up, fwd, s, xs);
                }
                if (rig.L == null || rig.R == null || girdleNow == null)
                {
                    Debug.LogWarning("[Basaultus] Arm binder needs the arm restriction (Restrict arms) for its pose: skipped.");
                    rig.L = rig.R = null;
                }
                else
                {
                    Step("arm binder");
                    var pc = pieces["ArmBinder"];
                    // the file has the sleeve straightened out along both arms: folded into its pose here, once, and then one solid piece on the girdle
                    var hold = girdleNow.hold;
                    var smr = BuildRestraintPiece(root, pc, "ArmBinder", new[] { hold }, mats, MP, MD, s, new[] { rig.L.Upper, rig.L.Fore, rig.R.Upper, rig.R.Fore });
                    rig.binder = smr.gameObject; rig.renderers.Add(smr);
                    int nv = pc.v.Length, nb = pc.bones.Length; rig.binderLeft = new float[nv];
                    for (int i = 0; i < nv; i++) rig.binderLeft[i] = pc.w[i * nb] + pc.w[i * nb + 1];
                    var at = MP(pc.lockPos);
                    var pad = NewNode(Prefix + "BinderPadlock", hold, at, hold.rotation);
                    PadlockReceiver(pad, P_BinderPad, s);
                    movers?.Add((pad.transform, pad.transform.localPosition, hold.InverseTransformPoint(MP(pc.lockInflated))));
                    rig.binderAudio = MakeAudio(NewNode(Prefix + "BinderLockAudio", hold, at, hold.rotation), 2f, 8f, s);
                }
            }

            // fingers tuck into mitts and paws
            if (o.ballMitts || o.bapperPaws)
                foreach (var sfx in new[] { "", ".001" })
                    foreach (var f in TuckedFingers)
                    {
                        var ft = ProxOrReal(f + sfx);
                        if (ft != null) rig.fingers.Add(ft);
                    }

            // ---------------------------------------------------------------- ball mitts
            if (o.ballMitts)
            {
                foreach (bool left in new[] { true, false })
                {
                    string sfx = left ? "" : ".001";
                    var hand = ProxOrReal("hand.L" + sfx);
                    if (hand == null) continue;
                    var fore = ProxOrReal("forearm.L" + sfx);
                    if (fore == null) continue;
                    Step("ball mitt " + (left ? "L" : "R"));
                    var pc = pieces[left ? "BallMittL" : "BallMittR"];
                    var smr = BuildRestraintPiece(root, pc, pc.name, new[] { fore, hand }, mats, MP, MD, s);
                    var go = smr.gameObject; rig.renderers.Add(smr);
                    var lockPos = MP(pc.lockPos);
                    var pad = NewNode(Prefix + "MittPadlock" + (left ? "L" : "R"), hand, lockPos, Quaternion.LookRotation(fwd, up));
                    PadlockReceiver(pad, left ? P_MittPadL : P_MittPadR, s);
                    movers?.Add((pad.transform, pad.transform.localPosition, hand.InverseTransformPoint(MP(pc.lockInflated))));
                    var au = MakeAudio(NewNode(Prefix + "MittLockAudio" + (left ? "L" : "R"), hand, lockPos, Quaternion.identity), 2f, 8f, s);
                    if (left) { rig.mittL = go; rig.mittAudioL = au; } else { rig.mittR = go; rig.mittAudioR = au; }
                }
            }

            // ---------------------------------------------------------------- bapper paws
            if (o.bapperPaws)
            {
                var pink = SolidVinyl("BAS_PawPink", new Color(0.95f, 0.70f, 0.72f), 0.80f);
                foreach (bool left in new[] { true, false })
                {
                    string sfx = left ? "" : ".001", sd = left ? "L" : "R";
                    Transform ua = ProxOrReal("upper_arm.L" + sfx), fore = ProxOrReal("forearm.L" + sfx), hand = ProxOrReal("hand.L" + sfx);
                    if (ua == null || fore == null || hand == null) continue;
                    Step("bapper paw " + sd);
                    var pc = pieces["BapperPaw" + sd];
                    // the paw rides on a bone of its own at the wrist. VRChat: on the visible hand, which the paws hold stiff, swinging after it like a heavy
                    // lump of rubber. Resonite: on the forearm, turned towards where the hand points (BasaultusResonitePaws.cs)
                    var tipAt = MP(new Vector3(left ? PawTip.x : -PawTip.x, PawTip.y, PawTip.z));
                    var bend = NewNode(Prefix + "PawBend" + sd, o.resoniteMode ? fore : hand, hand.position, hand.rotation).transform;
                    NewNode(Prefix + "PawTip" + sd, bend, tipAt, Quaternion.LookRotation(tipAt - hand.position, up));                    // looks out along the paw
                    if (!o.resoniteMode)
                    {
                        var wrist = hand.GetComponent<VRCRotationConstraint>(); if (wrist != null) rig.wrists.Add(wrist);
                        var pb = NewPhysBone(sys, bend);
                        pb.pull = 0.12f; pb.spring = 0.35f; pb.stiffness = 0.05f; pb.gravity = 0f; pb.gravityFalloff = 1f;
                        pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.45f;
                        pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = PawWobble; pb.radius = 0f;
                        pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False; pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False; pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
                        pb.maxStretch = 0f; pb.maxSquish = 0f; pb.resetWhenDisabled = true; pb.enabled = false;
                        rig.pawSway.Add(pb);
                    }
                    var smr = BuildRestraintPiece(root, pc, pc.name, new[] { ua, fore, bend }, new[] { latex, strap, brass, pink }, MP, MD, s);
                    rig.renderers.Add(smr);
                    var lockPos = MP(pc.lockPos);
                    var pad = NewNode(Prefix + "PawPadlock" + sd, fore, lockPos, Quaternion.LookRotation(fwd, up));
                    PadlockReceiver(pad, left ? P_PawPadL : P_PawPadR, s);
                    movers?.Add((pad.transform, pad.transform.localPosition, fore.InverseTransformPoint(MP(pc.lockInflated))));
                    var au = MakeAudio(NewNode(Prefix + "PawLockAudio" + sd, fore, lockPos, Quaternion.identity), 2f, 8f, s);
                    if (left) { rig.pawL = smr.gameObject; rig.pawAudioL = au; } else { rig.pawR = smr.gameObject; rig.pawAudioR = au; }
                }
            }
            return rig;
        }

        static readonly string[] TuckedFingers = { "f_index.01.L", "f_middle.01.L", "f_ring.01.L", "f_pinky.01.L", "thumb.01.L" };
        static readonly Vector3 PawTip = new Vector3(217f, 208f, 5.5f);              // the front of the left paw (model cm)

        static void PadlockReceiver(GameObject node, string param, float s)
        {
            var r = Undo.AddComponent<VRCContactReceiver>(node);
            r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 0.06f * s / Mathf.Max(node.transform.lossyScale.x, 1e-6f);
            r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = param;
            r.allowSelf = false; r.allowOthers = true; r.localOnly = false;          // only another player's finger opens it
            r.collisionTags = new List<string> { "Finger" };
        }

        // ------------------------------------------------------------------------------ the modelled pieces
        class RestraintPiece
        {
            public string name; public string[] bones;
            public Vector3[] v, n, d;                        // model cm: rest position, normal, how far it moves when fully inflated
            public float[] w;                                // one weight per bone and vertex
            public int[][] tris;                             // latex, straps, brass, orange trim
            public Vector2[] uv;                             // parts with a print on them
            public Vector3 lockPos, lockInflated;            // padlock centre (the binder's: in the binder pose)
        }

        // Blender/pack.py writes this file: positions etc. are little-endian floats in model space (cm, x = character left, y up, z forward)
        // (version 2, Blender/pack_limbs.py: the same with UVs and without a padlock)
        static Dictionary<string, RestraintPiece> LoadRestraintPieces() => LoadPieces("Basaultus_Restraints.bytes", "the arm binder, ball mitts and bapper paws");
        static Dictionary<string, RestraintPiece> LoadPieces(string file, string what)
        {
            string path = Root + "/Model/" + file;
            if (!File.Exists(path)) throw new Exception("Missing " + path + " (" + what + "): copy the whole Assets/Basaultus folder again.");
            var all = new Dictionary<string, RestraintPiece>();
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                int ver = new string(r.ReadChars(4)) == "BASR" ? r.ReadInt32() : 0;
                if (ver != 1 && ver != 2) throw new Exception(path + " isn't a parts file this version can read.");
                string Str8() => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
                Vector3 V3() { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }
                Vector3[] Many(int n) { var a = new Vector3[n]; for (int i = 0; i < n; i++) a[i] = V3(); return a; }
                int count = r.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    var p = new RestraintPiece { name = Str8() };
                    p.bones = new string[r.ReadByte()];
                    for (int i = 0; i < p.bones.Length; i++) p.bones[i] = Str8();
                    int nv = r.ReadInt32(), ns = r.ReadInt32();
                    p.v = Many(nv); p.n = Many(nv); p.d = Many(nv);
                    p.w = new float[nv * p.bones.Length];
                    for (int i = 0; i < p.w.Length; i++) p.w[i] = r.ReadSingle();
                    if (ver >= 2) { p.uv = new Vector2[nv]; for (int i = 0; i < nv; i++) { float u = r.ReadSingle(); p.uv[i] = new Vector2(u, r.ReadSingle()); } }
                    p.tris = new int[ns][];
                    for (int m = 0; m < ns; m++)
                    {
                        p.tris[m] = new int[r.ReadInt32()];
                        for (int i = 0; i < p.tris[m].Length; i++) p.tris[m][i] = nv < 65536 ? r.ReadUInt16() : r.ReadInt32();
                    }
                    if (ver < 2) { p.lockPos = V3(); p.lockInflated = V3(); V3(); }
                    all[p.name] = p;
                }
            }
            return all;
        }

        static SkinnedMeshRenderer BuildRestraintPiece(Transform root, RestraintPiece pc, string name, Transform[] bones, Material[] mats,
                                                       Func<Vector3, Vector3> MP, Func<Vector3, Vector3> MD, float s, Matrix4x4[] pose = null)
        {
            var go = NewNode(Prefix + name, root, root.position, root.rotation);
            var ht = go.transform;
            int nv = pc.v.Length, nb = pc.bones.Length;
            var V = new Vector3[nv]; var N = new Vector3[nv]; var D = new Vector3[nv]; var BW = new BoneWeight[nv];
            var order = new int[nb]; var w = new float[nb];
            if (pose != null)
                for (int i = 0; i < nv; i++)                                       // every point carried by the parts that hold it, by their share
                {
                    var m = Matrix4x4.zero;
                    for (int b = 0; b < nb; b++) for (int q = 0; q < 16; q++) m[q] += pose[b][q] * pc.w[i * nb + b];
                    V[i] = ht.InverseTransformPoint(m.MultiplyPoint3x4(MP(pc.v[i]))); D[i] = ht.InverseTransformPoint(m.MultiplyPoint3x4(MP(pc.v[i] + pc.d[i]))) - V[i];
                    N[i] = ht.InverseTransformDirection(m.MultiplyVector(MD(pc.n[i]))).normalized; BW[i] = new BoneWeight { weight0 = 1f };
                }
            else for (int i = 0; i < nv; i++)
            {
                V[i] = ht.InverseTransformPoint(MP(pc.v[i]));
                N[i] = ht.InverseTransformDirection(MD(pc.n[i])).normalized;
                D[i] = ht.InverseTransformPoint(MP(pc.v[i] + pc.d[i])) - V[i];
                for (int b = 0; b < nb; b++) { order[b] = b; w[b] = pc.w[i * nb + b]; }
                Array.Sort(order, (x, y) => w[y].CompareTo(w[x]));                // strongest first
                float W(int k) => k < nb ? w[order[k]] : 0f;
                int B(int k) => k < nb ? order[k] : 0;
                BW[i] = new BoneWeight { boneIndex0 = B(0), weight0 = W(0), boneIndex1 = B(1), weight1 = W(1), boneIndex2 = B(2), weight2 = W(2), boneIndex3 = B(3), weight3 = W(3) };
            }
            // the model frame may be mirrored in this scene: if so, every triangle turns round
            float facing = 0f;
            var t0 = pc.tris[0];
            for (int i = 0; i < t0.Length; i += 3) facing += Vector3.Dot(Vector3.Cross(V[t0[i + 1]] - V[t0[i]], V[t0[i + 2]] - V[t0[i]]).normalized, N[t0[i]]);
            var mesh = new Mesh { subMeshCount = pc.tris.Length };
            mesh.vertices = V; mesh.normals = N;
            if (pc.uv != null) mesh.uv = pc.uv;
            for (int m = 0; m < pc.tris.Length; m++)
            {
                var t = (int[])pc.tris[m].Clone();
                if (facing < 0f) for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
                mesh.SetTriangles(t, m);
            }
            mesh.boneWeights = BW;
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * ht.localToWorldMatrix).ToArray();
            var zero = new Vector3[nv];
            if (pc.d.Any(d => d != Vector3.zero)) mesh.AddBlendShapeFrame("Inflated", 100f, D, zero, zero);          // steel parts don't swell
            mesh.RecalculateBounds();
            var saved = SaveMesh(mesh, Prefix + name + "Mesh");
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = bones[0]; smr.bones = bones;              // bones first, then the skinned mesh that uses them
            smr.sharedMesh = saved;
            smr.sharedMaterials = mats.Take(pc.tris.Length).ToArray();
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (3f * s));
            go.SetActive(false);
            return smr;
        }

        // the binder past a limb portal: each half of the sleeve goes with its own arm, cut down the middle (its rest-pose shape is only
        // meaningful in the binder pose, so distances to the cut planes can't be measured on it)
        static void BakeBinderPortalUVs(SkinnedMeshRenderer smr, float[] leftShare)
        {
            var mesh = smr.sharedMesh;
            int Limb(string n) => Array.FindIndex(LimbPortals, p => p.name == n);
            var uv = new[] { new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            foreach (float left in leftShare)
            {
                float side = Mathf.Clamp((left - 0.5f) * 4f, -1f, 1f);
                var d = new[] { -1f, -1f, -1f, -1f, -1f, -1f };
                foreach (var (n, v) in new[] { ("ArmL", side), ("ShoulderL", side), ("ArmR", -side), ("ShoulderR", -side) }) { int k = Limb(n); if (k >= 0) d[k] = v; }
                for (int c = 0; c < 3; c++) uv[c].Add(new Vector2(d[2 * c], d[2 * c + 1]));
            }
            for (int c = 0; c < 3; c++) mesh.SetUVs(2 + c, uv[c]);
            EditorUtility.SetDirty(mesh);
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

        static void BuildRestraintLayers(AnimatorController fx, Transform root, RestraintRig rig, WearRig wear, Options o, List<(string name, bool isFloat)> lockable)
        {
            Step("FX: restraint layers");
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            var clickClips = Sounds("valve_close");
            Param(fx, "IsLocal", AnimatorControllerParameterType.Bool);

            // one restraint: Off <-> On (latched: switches itself straight back on) -> Unlocking (a padlock was touched)
            void Restraint(string layer, string param, string[] pads, (string, Type, string, float)[] offC, (string, Type, string, float)[] onC, AudioSource[] audio, float blend)
            {
                string free = o.tablet ? FreeParam(param) : null;                    // the command tablet opens it like a padlock does
                if (free != null) pads = pads.Append(free).ToArray();
                offC = offC.Concat(Lit(param, false)).ToArray(); onC = onC.Concat(Lit(param, true)).ToArray();
                Param(fx, param, AnimatorControllerParameterType.Bool);
                foreach (var p in pads) Param(fx, p, AnimatorControllerParameterType.Bool);
                var off = Clip(layer.Replace(" ", "_") + "_Off", offC);
                var on = Clip(layer.Replace(" ", "_") + "_On", onC);
                var sm = NewLayer(fx, layer);
                var sOff = St(sm, "Off", off, 300, 0);
                var sC = St(sm, "Closing", on, 80, 120);
                var sA = St(sm, "On (latched A)", on, 300, 120);
                var sB = St(sm, "On (latched B)", on, 560, 120);
                var sU = St(sm, "Unlocking", off, 300, 240);
                sm.defaultState = sOff;
                var t = Tr(sOff, sC); t.AddCondition(AnimatorConditionMode.If, 0f, param); t.duration = blend;
                Tr(sC, sA, 0f);
                if (free != null) { Drive(sC, free, 0f, false); }                    // a "let go" from before it was on doesn't count
                // everyone else follows the synced switch (they may have missed the finger on the padlock)
                foreach (var st in new[] { sA, sB }) { var tr = Tr(st, sOff); tr.duration = blend; tr.AddCondition(AnimatorConditionMode.IfNot, 0f, param); tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal"); }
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
                if (free != null) Drive(sU, free, 0f, false);
                foreach (var a in audio)
                    if (a != null && clickClips.Length > 0)
                        PlayAudio(sU, a, root, clickClips, new Vector2(0.8f, 0.9f), new Vector2(1.5f, 1.7f), VRC_AnimatorPlayAudio.Order.Random);
                Tr(sU, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
                Tr(sU, sC, 90f).AddCondition(AnimatorConditionMode.If, 0f, param);   // still on after 1.5 s (someone else's view of a finger that didn't open it for him)
            }

            // thick rubber: his wrists bend the paws only a little, less still with his limbs restricted. Before the binder's layer, which holds the hands completely
            if (rig.wrists.Count > 0)
            {
                Param(fx, P_Paws, AnimatorControllerParameterType.Bool); Param(fx, P_RestrictEff, AnimatorControllerParameterType.Float);
                AnimationClip Wrists(string n, float w) => Clip("BAS_Paw_Wrist_" + n, rig.wrists.Select(c => (Path(c.transform), typeof(VRCRotationConstraint), "GlobalWeight", w)).ToArray());
                var sm = NewLayer(fx, "BAS Paw Wrists");
                var sFree = St(sm, "As the limbs", null, 300, 0);
                var sStiff = St(sm, "Stiff", Tree1D(fx, "BAS Paw Wrists", P_RestrictEff, Wrists("Stiff", PawGive), Wrists("Held", PawGive * (1f - Mathf.Clamp01(o.armStrength)))), 300, 120);
                sm.defaultState = sFree;
                Tr(sFree, sStiff).AddCondition(AnimatorConditionMode.If, 0f, P_Paws); Tr(sStiff, sFree).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Paws);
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
                    // the shoulder and every finger as modelled too, or the skin round them would still follow the real ones
                    foreach (var rc in a.ha.GetComponentsInChildren<VRCRotationConstraint>(true).Where(q => q != a.haC).Append(a.ua.parent.GetComponent<VRCRotationConstraint>()))
                    {
                        if (rc == null) continue; string p = Path(rc.transform);
                        offC.Add((p, typeof(VRCRotationConstraint), "GlobalWeight", 1f)); onC.Add((p, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                    }
                    // held fully on the binder pose (the restriction layer sets these the rest of the time)
                    onC.Add((up, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                    onC.Add((fp, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                    if (a.haC != null) onC.Add((hp, typeof(VRCRotationConstraint), "GlobalWeight", 0f));
                }
                // the whole of it moves a little: with his hands, and with a swing
                if (girdleNow?.struggle != null)
                {
                    string gp = Path(girdleNow.move), sp = Path(girdleNow.sway.transform); var c0 = girdleNow.struggle.PositionAtRest; var c1 = girdleNow.struggleRest;
                    offC.Add((gp, typeof(VRCPositionConstraint), "GlobalWeight", 0f)); onC.Add((gp, typeof(VRCPositionConstraint), "GlobalWeight", StruggleShare));
                    for (int k = 0; k < 3; k++) { offC.Add((gp, typeof(VRCPositionConstraint), "PositionAtRest." + "xyz"[k], c0[k])); onC.Add((gp, typeof(VRCPositionConstraint), "PositionAtRest." + "xyz"[k], c1[k])); }
                    offC.Add((sp, typeof(VRCPhysBone), "m_Enabled", 0f)); onC.Add((sp, typeof(VRCPhysBone), "m_Enabled", 1f));
                }
                Restraint("BAS Arm Binder", P_Binder, new[] { P_BinderPad }, offC.ToArray(), onC.ToArray(), new[] { rig.binderAudio }, 0.6f);
            }
            foreach (var (l, r, layer, param, pads, audio) in new[] {
                         (rig.mittL, rig.mittR, "BAS Ball Mitts", P_Mitts, new[] { P_MittPadL, P_MittPadR }, new[] { rig.mittAudioL, rig.mittAudioR }),
                         (rig.pawL, rig.pawR, "BAS Bapper Paws", P_Paws, new[] { P_PawPadL, P_PawPadR }, new[] { rig.pawAudioL, rig.pawAudioR }) })
            {
                if (l == null && r == null) continue;
                (string, Type, string, float)[] Worn(float v) => new[] { l, r }.Where(m => m != null).Select(m => (Path(m.transform), typeof(GameObject), "m_IsActive", v))
                    .Concat(param == P_Paws ? rig.pawSway.Select(p => (Path(p.transform), typeof(VRCPhysBone), "m_Enabled", v)) : Enumerable.Empty<(string, Type, string, float)>()).ToArray();
                Restraint(layer, param, pads, Worn(0f), Worn(1f), audio, 0.3f);
            }
            // fingers are tucked in while either is on
            bool mitts = rig.mittL != null || rig.mittR != null, paws = rig.pawL != null || rig.pawR != null;
            if (rig.fingers.Count > 0 && (mitts || paws))
            {
                (string, Type, string, float)[] Fingers(float k) => rig.fingers.SelectMany(f => new[] { "x", "y", "z" }.Select((ax, i) => (Path(f), typeof(Transform), "m_LocalScale." + ax, k * f.localScale[i]))).ToArray();
                var on = new List<string>(); if (mitts) on.Add(P_Mitts); if (paws) on.Add(P_Paws);
                var sm = NewLayer(fx, "BAS Fingers Tucked");
                var sOut = St(sm, "Free", Clip("BAS_Fingers_Free", Fingers(1f)), 300, 0);
                var sIn = St(sm, "Tucked in", Clip("BAS_Fingers_Tucked", Fingers(0.12f)), 300, 120);
                sm.defaultState = sOut;
                var back = Tr(sIn, sOut); back.duration = 0.3f;
                foreach (var p in on) { var t = Tr(sOut, sIn); t.duration = 0.3f; t.AddCondition(AnimatorConditionMode.If, 0f, p); back.AddCondition(AnimatorConditionMode.IfNot, 0f, p); }
            }

            if (wear != null && wear.collar != null)
                Restraint("BAS Posture Collar", P_Collar, new[] { P_CollarPad }, Shown(wear.collar, 0f), Shown(wear.collar, 1f), new[] { wear.collarAudio }, 0f);
            if (wear != null && wear.hobble != null)
                Restraint("BAS Hobble", P_Hobble, new[] { P_HobblePad }, Shown(wear.hobble, 0f), Shown(wear.hobble, 1f), new[] { wear.hobbleAudio }, 0f);
            (string, Type, string, float)[] Shown(SkinnedMeshRenderer r, float v) => new[] { (Path(r.transform), typeof(GameObject), "m_IsActive", v) };

            // worn over each other: mitts and paws disappear in the binder's sleeve, mitts in the paws. Later layers, so they win.
            void Hidden(string layer, string clip, GameObject[] what, string worn, params string[] inside)
            {
                var hide = what.Where(m => m != null).Select(m => (Path(m.transform), typeof(GameObject), "m_IsActive", 0f)).ToArray(); if (hide.Length == 0 || inside.Length == 0) return;
                var sm = NewLayer(fx, layer);
                var sShow = St(sm, "Free", null, 300, 0);
                var sHide = St(sm, "Inside", Clip(clip, hide), 300, 120);
                sm.defaultState = sShow;
                foreach (var p in inside) { var tIn = Tr(sShow, sHide); tIn.AddCondition(AnimatorConditionMode.If, 0f, p); tIn.AddCondition(AnimatorConditionMode.If, 0f, worn); }
                var tOut = Tr(sHide, sShow); foreach (var p in inside) tOut.AddCondition(AnimatorConditionMode.IfNot, 0f, p);
                Tr(sHide, sShow).AddCondition(AnimatorConditionMode.IfNot, 0f, worn);
            }
            if (mitts) Hidden("BAS Mitts Covered", "BAS_Mitts_In_Binder", new[] { rig.mittL, rig.mittR }, P_Mitts, new[] { rig.binder != null ? P_Binder : null, paws ? P_Paws : null }.Where(p => p != null).ToArray());
            if (paws && rig.binder != null) Hidden("BAS Paws Covered", "BAS_Paws_In_Binder", new[] { rig.pawL, rig.pawR }, P_Paws, P_Binder);

            // menu lockout: while the arm binder or the ball mitts are on (or another player pressed the tablet's Lock menu; not the paws, collar or hobble), every Basaultus menu control is held at the value it had when it
            // went on (copied to a shadow, then copied back every frame, so menu changes snap straight back)
            var restraintParams = new List<string>();
            if (rig.binder != null) restraintParams.Add(P_Binder);
            if (mitts) restraintParams.Add(P_Mitts);
            if (o.tablet) { restraintParams.Add(P_MenuLock); Param(fx, P_MenuLock, AnimatorControllerParameterType.Bool); }
            if (restraintParams.Count > 0 && lockable.Count > 0)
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
