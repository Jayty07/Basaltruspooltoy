// Basaultus Pooltoy - air: going flat, being puffed up by mouth, the pin, and vinyl that gives way to walls, floors and people.
// Part of BasaultusBuilder (see BasaultusSetup.cs).
//
//   Flat       : one smooth field over the model (AirParts: a centre line, a direction to collapse in and how far, per part) flattens the
//                body and everything on it alike, so handles, horns, clamps and cuffs go down with the vinyl they sit on. It is baked
//                into every mesh as the blend shape "Flat". Letting all the air out (valve left open) or the pin makes him flat;
//                pumping or puffing fills him again before it inflates him.
//   Mouth puff : another player's head at the belly valve blows air in, puff by puff.
//   Pin        : a big pin on a cord at the pump. Anyone can grab it; poking the body with it pops him.
//   Press      : short rays from the chest (front, back) and the hips (down) flatten whatever they come up against: walls, floors,
//                other players. Shapes "PressFront", "PressBack", "PressSeat".
//   Slosh      : air swaying between chest and belly ("SloshUp", "SloshDown"): a slow floaty bob when he's full, and a bounce on landing.
//
// The numbers are the same as in Blender/flatshape.py, which is where the shapes were designed and checked.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_Flat = "BAS_Flat";                 // synced: 0 = normal, 1 = no air at all
        const string P_CanFlat = "BAS_CanGoFlat";         // synced + saved: an open valve empties him completely
        const string P_Refill = "BAS_Refill";             // local menu button: back to normal
        const string P_Popped = "BAS_Popped";             // synced: rises when the pin pops him (bang and burst for everyone)
        const string P_Mouth = "BAS_MouthAtValve";        // receiver: someone's head at the valve
        const string P_PinOut = "BAS_PinOut";             // synced + saved: the pin hangs on the pump
        const string P_PinBone = "BAS_Pin";               // the pin's PhysBone parameter name
        const string P_PinHit = "BAS_PinHit";             // local receiver: the pin touches him
        const string P_WallFront = "BAS_RayFront", P_WallBack = "BAS_RayBack", P_WallSeat = "BAS_RaySeat";   // ray parameters (+ _Ratio)
        const float FillStep = 0.1f, MouthStep = 0.05f;   // air per stroke while flat, air per puff

        // this build's frame: the model's directions in the scene, its size, and which way x runs
        static (Vector3 right, Vector3 up, Vector3 fwd, float s, float xs) frameNow;

        // ============================================================================================ shapes (model cm)
        struct AirPart
        {
            public string name; public Vector3 a, b, axis; public float r, keep, widen;
            public AirPart(string n, Vector3 a, Vector3 b, float r, Vector3 axis, float keep, float widen)
            { name = n; this.a = a; this.b = b; this.r = r; this.axis = axis; this.keep = keep; this.widen = widen; }
        }
        static AirPart[] airParts;
        static AirPart[] AirParts
        {
            get
            {
                if (airParts != null) return airParts;
                Vector3 X = new Vector3(1, 0, 0), Y = new Vector3(0, 1, 0), Z = new Vector3(0, 0, 1);
                var one = new List<AirPart>
                {
                    new AirPart("torso", new Vector3(0, 146, 0), new Vector3(0, 205, 2), 34, Z, .13f, 1.14f),
                    new AirPart("hips", new Vector3(0, 118, 2), new Vector3(0, 146, 0), 34, Z, .15f, 1.10f),
                    new AirPart("neck", new Vector3(0, 212, -6), new Vector3(0, 226, -2), 15, Z, .30f, 1.05f),
                    new AirPart("head", new Vector3(0, 232, -8), new Vector3(0, 229, 40), 17, X, .30f, 1.10f),
                    new AirPart("armL", new Vector3(52, 198, -3), new Vector3(150, 197, -2), 20, Z, .14f, 1.22f),
                    new AirPart("handL", new Vector3(156, 197, 0), new Vector3(190, 196, 0), 12, Y, .30f, 1.10f),
                    new AirPart("thighL", new Vector3(28, 124, 4), new Vector3(36, 94, 26), 27, Z, .14f, 1.12f),
                    new AirPart("shinL", new Vector3(37, 80, 36), new Vector3(38, 54, -36), 15, X, .16f, 1.12f),
                    new AirPart("footL", new Vector3(38, 47, -42), new Vector3(39, 14, 18), 19, X, .16f, 1.10f),
                    new AirPart("toesL", new Vector3(40, 4, 24), new Vector3(42, 4, 58), 15, Y, .20f, 1.05f),
                    new AirPart("tail1", new Vector3(0, 113, -46), new Vector3(0, 116, -160), 36, Y, .13f, 1.18f),
                    new AirPart("tail2", new Vector3(0, 116, -160), new Vector3(0, 113, -466), 28, Y, .13f, 1.22f),
                };
                Vector3 M(Vector3 p) => new Vector3(-p.x, p.y, p.z);
                foreach (var p in one.Where(p => p.name.EndsWith("L")).ToList())
                    one.Add(new AirPart(p.name.Substring(0, p.name.Length - 1) + "R", M(p.a), M(p.b), p.r, p.axis, p.keep, p.widen));
                return airParts = one.ToArray();
            }
        }

        static readonly float[] airS = new float[24]; static readonly Vector3[] airC = new Vector3[24];
        // how much each part owns this point (smooth, adds up to 1) and the nearest point on each part's centre line
        static void AirShares(Vector3 p)
        {
            var P = AirParts; float min = float.MaxValue, sum = 0f;
            for (int i = 0; i < P.Length; i++)
            {
                var ab = P[i].b - P[i].a; float t = Vector3.Dot(p - P[i].a, ab) / Vector3.Dot(ab, ab);
                airS[i] = (p - (P[i].a + ab * Mathf.Clamp01(t))).magnitude / P[i].r;
                airC[i] = P[i].a + ab * Mathf.Clamp(t, -.25f, 1.25f);
                if (airS[i] < min) min = airS[i];
            }
            for (int i = 0; i < P.Length; i++) { airS[i] = Mathf.Exp(-(airS[i] - min) / .16f); sum += airS[i]; }
            for (int i = 0; i < P.Length; i++) airS[i] /= sum;
        }

        // no air: every part collapses into a sheet along its axis, a little wider than before; slow waves crumple both skins together
        static Vector3 AirFlat(Vector3 p)
        {
            AirShares(p);
            var P = AirParts; var o = Vector3.zero;
            float wave = 1.5f * Mathf.Sin(p.y * .115f + p.x * .05f + 1.3f * Mathf.Sin(p.z * .04f)) + 1.1f * Mathf.Sin(p.x * .13f - p.y * .06f + p.z * .09f)
                       + .8f * Mathf.Sin(p.y * .27f + p.z * .21f - p.x * .17f);
            for (int i = 0; i < P.Length; i++)
            {
                if (airS[i] < 1e-5f) continue;
                var d = (P[i].b - P[i].a).normalized; var ax = (P[i].axis - d * Vector3.Dot(P[i].axis, d)).normalized; var m = Vector3.Cross(ax, d);
                var q = p - airC[i];
                o += airS[i] * (((P[i].keep - 1f) * Vector3.Dot(q, ax) + (P[i].name.StartsWith("foot") || P[i].name.StartsWith("toes") ? 0f : wave)) * ax + (P[i].widen - 1f) * Vector3.Dot(q, m) * m);
            }
            if (p.y + o.y < .6f) o.y = .6f - p.y;
            return o;
        }

        // past the knee, the skin is squeezed to `keep` of the way
        static float AirSoft(float u, float keep, float knee) { float e = Mathf.Max(u - knee, 0f); return -(1f - keep) * e * e / (e + 6f); }

        static Vector3 AirPress(Vector3 p, float side)
        {
            AirShares(p);
            var P = AirParts; var o = Vector3.zero;
            for (int i = 0; i < P.Length; i++)
            {
                string n = P[i].name;
                float g = n == "torso" || n == "hips" ? 1f : n.StartsWith("thigh") ? .9f : n.StartsWith("shin") ? .5f : 0f;
                if (g == 0f || airS[i] < 1e-5f) continue;
                var q = p - airC[i]; float u = q.z * side, near = Mathf.Exp(-(u / 34f) * (u / 34f)) * g;
                o += airS[i] * new Vector3(q.x * .13f * near, 0f, AirSoft(u, .42f, 8f) * g * side);
            }
            return o;
        }

        static Vector3 AirSeat(Vector3 p)
        {
            AirShares(p);
            var P = AirParts; var o = Vector3.zero;
            for (int i = 0; i < P.Length; i++)
            {
                bool hips = P[i].name == "hips";
                if (!hips && !P[i].name.StartsWith("thigh")) continue;
                var q = p - airC[i]; float u = -q.z, k = (u - 6f) / 26f;
                o += airS[i] * new Vector3(q.x * .16f * Mathf.Exp(-k * k), 0f, -AirSoft(u, .4f, 5f));
                if (hips && p.z < 20f) o.y += airS[i] * Mathf.Max(128f - p.y, 0f) * .35f;
            }
            return o;
        }

        static Vector3 AirSlosh(Vector3 p, bool up)
        {
            AirShares(p);
            var P = AirParts; var o = Vector3.zero;
            float a = (p.y - 192f) / 24f, b = (p.y - 128f) / 30f, c = (p.y - 165f) / 34f, hi = Mathf.Exp(-a * a), lo = Mathf.Exp(-b * b);
            float g = up ? .075f * hi - .055f * lo : .085f * lo - .05f * hi;
            for (int i = 0; i < P.Length; i++)
            {
                string n = P[i].name; bool trunk = n == "torso" || n == "hips", arm = n.StartsWith("arm");
                if (!trunk && !arm && !n.StartsWith("thigh")) continue;
                var q = p - airC[i]; float w = airS[i] * (arm ? .5f : 1f) * g;
                o += arm ? new Vector3(0f, w * q.y, w * q.z * 1.25f) : new Vector3(w * q.x, 0f, w * q.z * 1.25f);
                if (trunk) o.y += airS[i] * (up ? 1.6f : -2.2f) * Mathf.Exp(-c * c) * Mathf.Clamp01(p.z / 30f);
            }
            return o;
        }

        // bakes the shapes into a renderer's own mesh (never the model's), after "Inflated"/"MuscleInflate", which stays shape 0.
        // Normals follow each shape's own bending (its gradient), so seams between split vertices stay smooth.
        static HashSet<string> AddAirShapes(SkinnedMeshRenderer smr, Transform root, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs,
                                            IEnumerable<(string name, Func<Vector3, Vector3> f)> shapes)
        {
            var made = new HashSet<string>();
            var mesh = smr != null ? smr.sharedMesh : null;
            if (mesh == null) return made;
            var have = new HashSet<string>(Enumerable.Range(0, mesh.blendShapeCount).Select(i => mesh.GetBlendShapeName(i)));
            int nv = mesh.vertexCount;
            var V = mesh.vertices; var N = mesh.normals; bool nn = N != null && N.Length == nv;
            var l2w = smr.transform.localToWorldMatrix; var w2l = smr.transform.worldToLocalMatrix;
            float cm = 100f / s;
            var P = new Vector3[nv]; var M = new Vector3[nv];
            for (int i = 0; i < nv; i++)
            {
                var d = l2w.MultiplyPoint3x4(V[i]) - root.position;
                P[i] = new Vector3(Vector3.Dot(d, right) * xs, Vector3.Dot(d, up), Vector3.Dot(d, fwd)) * cm;
                if (nn) { var n = l2w.MultiplyVector(N[i]); M[i] = new Vector3(Vector3.Dot(n, right) * xs, Vector3.Dot(n, up), Vector3.Dot(n, fwd)).normalized; }
            }
            foreach (var (name, f) in shapes)
            {
                if (have.Contains(name)) { made.Add(name); continue; }
                var dv = new Vector3[nv]; var dn = new Vector3[nv]; bool any = false;
                const float h = .5f;
                for (int i = 0; i < nv; i++)
                {
                    var o = f(P[i]);
                    if (o.sqrMagnitude < 4e-4f) continue;                        // under 0.2 mm
                    any = true;
                    dv[i] = w2l.MultiplyVector(ModelVec(right, up, fwd, s, xs, o));
                    if (!nn) continue;
                    // the skin's new normal: cross products of the bent tangents
                    var t = Vector3.Cross(M[i], Mathf.Abs(M[i].y) < .9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(M[i], t);
                    var t2 = t * h + f(P[i] + t * h) - o; var b2 = b * h + f(P[i] + b * h) - o;
                    var n2 = Vector3.Cross(t2, b2);
                    if (n2.sqrMagnitude < 1e-10f) continue;
                    if (Vector3.Dot(Vector3.Cross(t, b), M[i]) < 0f) n2 = -n2;
                    var nl = w2l.MultiplyVector(right * (xs * n2.x) + up * n2.y + fwd * n2.z).normalized;
                    dn[i] = nl - N[i];
                }
                if (!any) continue;
                mesh.AddBlendShapeFrame(name, 100f, dv, nn ? dn : null, null);
                made.Add(name);
            }
            EditorUtility.SetDirty(mesh);
            return made;
        }

        static Dictionary<SkinnedMeshRenderer, HashSet<string>> airShapes;       // this build's shapes per renderer
        static bool AirHard(string n) => n == "BAS_RobotLegs" || n == "BAS_RobotArms" || n.StartsWith("BAS_Portal");          // metal keeps its shape

        static void BuildAirShapes(Transform root, SkinnedMeshRenderer body, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o)
        {
            airShapes = new Dictionary<SkinnedMeshRenderer, HashSet<string>>();
            var list = new List<(string, Func<Vector3, Vector3>)>();
            if (o.flat) list.Add(("Flat", AirFlat));
            if (o.wallPress) { list.Add(("PressFront", p => AirPress(p, 1f))); list.Add(("PressBack", p => AirPress(p, -1f))); list.Add(("PressSeat", AirSeat)); }
            if (o.slosh) { list.Add(("SloshDown", p => AirSlosh(p, false))); list.Add(("SloshUp", p => AirSlosh(p, true))); }
            if (list.Count == 0) return;
            EnsureBodyMeshCopy(body);
            int n = 0;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || AirHard(smr.name) || smr.name.StartsWith("BAS_Hose") || smr.name.StartsWith("BAS_Pin") || smr.name.StartsWith("BAS_Leash")) continue;
                if (smr != body && !smr.name.StartsWith(Prefix)) continue;
                if (!AssetDatabase.GetAssetPath(smr.sharedMesh).StartsWith(Folder("Generated"))) continue;       // only meshes this kit made
                Step("air shapes: " + smr.name);
                var made = AddAirShapes(smr, root, right, up, fwd, s, xs, list);
                if (made.Count > 0) { airShapes[smr] = made; n++; }
            }
            Step($"air shapes on {n} meshes");
        }

        // animation curves that set one air shape on every mesh that has it
        static IEnumerable<(string, Type, string, float)> AirCurves(Transform root, string shape, float weight) =>
            (airShapes ?? new Dictionary<SkinnedMeshRenderer, HashSet<string>>()).Where(k => k.Key != null && k.Value.Contains(shape))
                .Select(k => (AnimationUtility.CalculateTransformPath(k.Key.transform, root), typeof(SkinnedMeshRenderer), "blendShape." + shape, weight));

        // ============================================================================================ parts
        class AirRig
        {
            public GameObject pin, pinSender, burst; public AudioSource audio; public bool mouth, rays;
        }

        static AirRig BuildAir(Animator anim, Transform root, Transform sys, PumpRig pump, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o)
        {
            var rig = new AirRig();
            var spine = FindDeep(root, "spine.002") ?? HumanBone(anim, HumanBodyBones.Chest); var hips = HumanBone(anim, HumanBodyBones.Hips);
            var frame = Quaternion.LookRotation(fwd, up);
            if (o.flat || pump != null)
            {
                rig.audio = MakeAudio(NewNode(Prefix + "AirAudio", spine, ModelPoint(root, right, up, fwd, s, xs, new Vector3(0, 165, 10)), frame), 6f, 16f, s);
            }
            if (pump != null && o.mouthPuff)
            {
                var valve = pump.valveAudio.transform.parent;
                var r = Undo.AddComponent<VRCContactReceiver>(NewNode(Prefix + "MouthPuff", valve, valve.position + valve.forward * (0.10f * s), valve.rotation));
                r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 0.14f * s;
                r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = P_Mouth;
                r.allowSelf = false; r.allowOthers = true; r.localOnly = false;
                r.collisionTags = new List<string> { "Head" };                 // every avatar has one of these at its head
                rig.mouth = true;
            }
            if (pump != null && o.flat && o.pin) BuildPin(root, sys, pump, spine, hips, right, up, fwd, s, xs, rig);
            if (o.wallPress)
            {
                // front and back from inside the chest, down from the hips. They hit worlds and other players' capsules, never yourself
                Ray("RayFront", spine, new Vector3(0, 166, 0), Vector3.forward, 0.9f, P_WallFront);
                Ray("RayBack", spine, new Vector3(0, 166, 0), Vector3.back, 0.9f, P_WallBack);
                Ray("RaySeat", hips, new Vector3(0, 125, 0), Vector3.down, 0.6f, P_WallSeat);
                rig.rays = true;
            }
            return rig;

            void Ray(string name, Transform bone, Vector3 at, Vector3 dir, float length, string param)
            {
                var n = NewNode(Prefix + name, bone, ModelPoint(root, right, up, fwd, s, xs, at), frame);
                var c = Undo.AddComponent<VRCRaycast>(n);
                var so = new SerializedObject(c);
                var pd = so.FindProperty("raycastDirection"); if (pd != null) pd.vector3Value = dir;
                SetFloat(so, "distance", length * s); SetBool(so, "applyTransformScale", true);
                SetEnum(so, "version", "1_1"); SetEnum(so, "collisionMode", "HitWorldsAndPlayers"); SetEnum(so, "behaviorOnMiss", "End");
                var pp = so.FindProperty("parameter"); if (pp != null) pp.stringValue = param;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // picks an enum value by (part of) its name, so its number can change between SDK versions
        static bool SetEnum(SerializedObject so, string prop, string contains)
        {
            var p = so.FindProperty(prop);
            if (p == null || p.propertyType != SerializedPropertyType.Enum) { Debug.LogWarning($"[Basaultus] {so.targetObject.GetType().Name} has no option '{prop}'."); return false; }
            string want = contains.Replace(" ", "").Replace("_", "");
            int k = Array.FindIndex(p.enumNames, n => n.Replace(" ", "").Replace("_", "").Equals(want, StringComparison.OrdinalIgnoreCase));
            if (k < 0) k = Array.FindIndex(p.enumNames, n => n.Replace(" ", "").Replace("_", "").IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0);
            if (k < 0) { Debug.LogWarning($"[Basaultus] {prop}: no choice like '{contains}' ({string.Join(", ", p.enumNames)})."); return false; }
            p.enumValueIndex = k; return true;
        }

        // a hat pin the size of a hand on a stretchy cord, hanging beside the pump's barrel. Its point only counts while someone holds it
        static void BuildPin(Transform root, Transform sys, PumpRig pump, Transform spine, Transform hips, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, AirRig rig, bool partsOnly = false)
        {
            var pt = pump.pump.transform;
            var steel = SolidVinyl("BAS_PinSteel", new Color(0.72f, 0.74f, 0.78f), 0.95f);
            var red = SolidVinyl("BAS_PinRed", new Color(0.85f, 0.08f, 0.07f), 0.9f);
            const float cord = 0.34f, len = 0.17f;                                    // m at the model's size
            var holder = NewNode(Prefix + "PinHolder", pt, pt.TransformPoint(new Vector3(0.085f, 0.66f, 0f) * s), pt.rotation);
            rig.pin = holder;
            var hook = NewNode(Prefix + "PinHook", holder.transform, holder.transform.position, pt.rotation).transform;
            var tip = NewNode(Prefix + "PinTip", hook, hook.position - pt.up * (cord * s), pt.rotation).transform;
            var bones = new[] { hook, tip };

            var mb = new MeshBuilder();
            mb.UseSubmesh(0); mb.bone = 1;                                            // steel: shaft with a sharp end
            var p0 = new Vector3(0f, -cord, 0f) * s;
            const int seg = 10;
            for (int k = 0; k < 6; k++) { float f = k / 6f, r = Mathf.Lerp(0.0042f, 0.0007f, f * f); mb.Cylinder(p0 + Vector3.down * ((0.02f + (len - 0.02f) * f) * s), Vector3.down, r * s, (len - 0.02f) / 6f * s, seg); }
            mb.UseSubmesh(1);                                                         // red ball head
            for (int k = 0; k < 7; k++)
            {
                float a0 = Mathf.PI * k / 7f, a1 = Mathf.PI * (k + 1) / 7f, y0 = Mathf.Cos(a0), y1 = Mathf.Cos(a1);
                mb.Cylinder(p0 + Vector3.up * (0.024f * y1 * s), Vector3.up, 0.024f * Mathf.Sin(0.5f * (a0 + a1)) * s, 0.024f * (y0 - y1) * s, 16);
            }
            mb.UseSubmesh(2); mb.bone = 0;                                            // the cord: many short rings, shared between hook and pin
            int c0 = mb.V.Count; const int N = 16;
            for (int k = 0; k < N; k++) mb.Cylinder(new Vector3(0.006f * Mathf.Sin(k * 1.9f), -cord * k / N, 0.006f * Mathf.Cos(k * 1.9f)) * s, Vector3.down, 0.0035f * s, cord / N * 1.05f * s, 6);
            var go = NewNode(Prefix + "PinMesh", holder.transform, holder.transform.position, pt.rotation);
            var mesh = mb.ToMesh("BAS_PinMesh", true);
            var bw = mesh.boneWeights;
            for (int i = c0; i < bw.Length; i++)
            {
                float w = Mathf.Clamp01(-mb.V[i].y / (cord * s));
                bw[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - w, boneIndex1 = 1, weight1 = w };
            }
            mesh.boneWeights = bw;
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * go.transform.localToWorldMatrix).ToArray();
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go);
            smr.rootBone = hook; smr.bones = bones; smr.sharedMesh = SaveMesh(mesh, "BAS_PinMesh");
            smr.sharedMaterials = new[] { steel, red, pump.dark };
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (4f * s));

            if (partsOnly) { NewNode(Prefix + "PinPoint", tip, tip.position - pt.up * (len * s), pt.rotation); return; }      // Resonite: a Dynamic Bone Chain and the mod do the rest

            var pb = NewPhysBone(sys, hook);
            pb.parameter = P_PinBone;
            pb.pull = 0.25f; pb.spring = 0.6f; pb.stiffness = 0f; pb.gravity = 0.6f; pb.gravityFalloff = 0f;
            pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.3f;
            pb.limitType = VRCPhysBoneBase.LimitType.None;
            pb.maxStretch = 5f; pb.maxSquish = 0.5f; pb.stretchMotion = 0f;           // the cord gives up to 1.7 m x his size
            pb.radius = 0.05f * s / Mathf.Max(hook.lossyScale.x, 1e-6f);
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False; pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            pb.grabMovement = 1f; pb.snapToHand = true;

            // the point: a small contact that follows the pin, switched on only while the pin is held
            var sg = NewNode(Prefix + "PinPoint", holder.transform, tip.position, pt.rotation);
            var snd = Undo.AddComponent<VRCContactSender>(sg);
            snd.rootTransform = tip; snd.shapeType = ContactBase.ShapeType.Sphere; snd.radius = 0.02f * s / Mathf.Max(tip.lossyScale.x, 1e-6f);
            snd.position = tip.InverseTransformPoint(tip.position - pt.up * (len * s));
            snd.collisionTags = new List<string> { "BasPin" };
            sg.SetActive(false);
            rig.pinSender = sg;

            // where it hurts: trunk and thighs, from anyone's pin (only you need to notice)
            void Hit(string name, Transform bone, Vector3 a, Vector3 b, float r)
            {
                var pa = ModelPoint(root, right, up, fwd, s, xs, a); var pbp = ModelPoint(root, right, up, fwd, s, xs, b);
                var n = NewNode(Prefix + name, bone, 0.5f * (pa + pbp), Quaternion.FromToRotation(Vector3.up, (pbp - pa).normalized));
                var c = Undo.AddComponent<VRCContactReceiver>(n);
                c.shapeType = ContactBase.ShapeType.Capsule; c.radius = r * 0.01f * s; c.height = (pbp - pa).magnitude + 2f * c.radius;
                c.receiverType = ContactReceiver.ReceiverType.Constant; c.parameter = P_PinHit;
                c.allowSelf = true; c.allowOthers = true; c.localOnly = true;
                c.collisionTags = new List<string> { "BasPin" };
            }
            Hit("PinHitTrunk", spine, new Vector3(0, 128, 4), new Vector3(0, 200, 6), 44f);
            Hit("PinHitLegs", hips, new Vector3(-34, 100, 6), new Vector3(34, 100, 6), 34f);

            // the burst: one short blast of air from the middle of him
            rig.burst = NewNode(Prefix + "PopBurst", spine, ModelPoint(root, right, up, fwd, s, xs, new Vector3(0, 165, 0)), root.rotation);
            AirParticles(rig.burst, s);
            var ps = rig.burst.GetComponent<ParticleSystem>();
            var main = ps.main; main.loop = false; main.duration = 0.6f; main.maxParticles = 160;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * s, 5f * s); main.startSize = new ParticleSystem.MinMaxCurve(0.05f * s, 0.16f * s);
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.35f * s;
            rig.burst.SetActive(false);
        }

        // ============================================================================================ animator
        // the small folds next to the welds: pulled nearly flat when he's full, deeper when he's limp
        const string WrinkleProp = "material._WrinkleStrength";
        const float WrinklesFull = 0.35f, WrinklesFlat = 2f;

        // "Inflate" layer: his air from normal to full, and from normal to flat. Both clips set every mover, so nodes riding on the vinyl
        // (valve, hose, handle pivots, the pump's place on his back) go down with it too.
        static void BuildAirLayer(AnimatorController fx, Transform root, List<(string, Type, string, float)> k0, List<(string, Type, string, float)> k1,
                                  List<(Transform t, Vector3 l0, Vector3 l1)> movers, Options o)
        {
            var (right, up, fwd, s, xs) = frameNow;
            var sm = NewLayer(fx, "BAS Inflate");
            if (o.flat)
            {
                var kf = new List<(string, Type, string, float)>(k0);
                for (int i = 0; i < kf.Count; i++) if (kf[i].Item3 == WrinkleProp) kf[i] = (kf[i].Item1, kf[i].Item2, WrinkleProp, WrinklesFlat);
                k0.AddRange(AirCurves(root, "Flat", 0f)); k1.AddRange(AirCurves(root, "Flat", 0f)); kf.AddRange(AirCurves(root, "Flat", 100f));
                foreach (var (t, l0, _) in movers ?? new List<(Transform, Vector3, Vector3)>())
                {
                    var lf = MoverFlat(t, l0, root);
                    string mp = AnimationUtility.CalculateTransformPath(t, root);
                    kf.RemoveAll(k => k.Item1 == mp && k.Item3.StartsWith("m_LocalPosition"));
                    kf.Add((mp, typeof(Transform), "m_LocalPosition.x", lf.x)); kf.Add((mp, typeof(Transform), "m_LocalPosition.y", lf.y)); kf.Add((mp, typeof(Transform), "m_LocalPosition.z", lf.z));
                }
                var i0 = Clip("BAS_Inflate_0", k0.ToArray()); var i1 = Clip("BAS_Inflate_100", k1.ToArray()); var fl = Clip("BAS_Flat_100", kf.ToArray());
                Param(fx, P_Flat, AnimatorControllerParameterType.Float);
                var air = St(sm, "Inflate", Tree1D(fx, "BAS Inflate Blend", P_Inflate, i0, i1), 300, 100);
                var flat = St(sm, "Flat", Tree1D(fx, "BAS Flat Blend", P_Flat, i0, fl), 560, 100);
                sm.defaultState = air;
                var down = Tr(air, flat); down.AddCondition(AnimatorConditionMode.Greater, 0.004f, P_Flat); down.duration = 0.28f;      // a pop collapses in a blink, not in one frame
                var back = Tr(flat, air); back.AddCondition(AnimatorConditionMode.Less, 0.004f, P_Flat); back.duration = 0.12f;
            }
            else sm.defaultState = St(sm, "Inflate", Tree1D(fx, "BAS Inflate Blend", P_Inflate, Clip("BAS_Inflate_0", k0.ToArray()), Clip("BAS_Inflate_100", k1.ToArray())), 300, 100);
        }

        // where something that rides on the vinyl ends up (in its parent's space) when he's flat
        static Vector3 MoverFlat(Transform t, Vector3 l0, Transform root)
        {
            var (right, up, fwd, s, xs) = frameNow; var parent = t.parent; var w = parent.TransformPoint(l0); var d = w - root.position; float cm = 100f / s;
            var mv = AirFlat(new Vector3(Vector3.Dot(d, right) * xs, Vector3.Dot(d, up), Vector3.Dot(d, fwd)) * cm);
            if (t.name.StartsWith(Prefix + "Handle_")) mv = Vector3.zero;                     // the handle meshes carry their own flat shape
            return parent.InverseTransformPoint(w + ModelVec(right, up, fwd, s, xs, mv));
        }

        static void BuildAirLayers(AnimatorController fx, Transform root, AirRig rig, PumpRig pump, AnimationClip wait, Options o)
        {
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            Param(fx, "IsLocal", AnimatorControllerParameterType.Bool);

            // ---- puffed up by mouth: every 0.8 s another breath, for as long as a head stays at the valve
            if (rig.mouth)
            {
                Step("FX: mouth puff");
                Param(fx, P_Mouth, AnimatorControllerParameterType.Bool);
                var sm = NewLayer(fx, "BAS Mouth Puff");
                var idle = St(sm, "Idle", wait, 300, 0);
                var a = St(sm, "Puff", wait, 300, 120); var b = St(sm, "Breathe In", wait, 560, 120);
                var fill = St(sm, "Puff (flat)", wait, 40, 120); var top = St(sm, "Full", wait, 300, 240); var zero = St(sm, "Filled", wait, 40, 240);
                Drive(a, P_Inflate, MouthStep, true); Drive(top, P_Inflate, 1f, false);
                if (o.flat) { Drive(fill, P_Flat, -FillStep * 0.8f, true); Drive(zero, P_Flat, 0f, false); }
                foreach (var st in new[] { a, fill })
                    PlayAudio(st, rig.audio, root, Sounds("mouth_puff"), new Vector2(0.7f, 0.9f), new Vector2(0.92f, 1.08f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                sm.defaultState = idle;
                foreach (var from in new[] { idle, b })
                {
                    if (o.flat)
                    {
                        var tf = from == b ? Tr(from, fill, 0.8f) : Tr(from, fill); tf.AddCondition(AnimatorConditionMode.If, 0f, P_Mouth); tf.AddCondition(AnimatorConditionMode.Greater, 0.004f, P_Flat);
                    }
                    var ta = from == b ? Tr(from, a, 0.8f) : Tr(from, a);
                    ta.AddCondition(AnimatorConditionMode.If, 0f, P_Mouth); ta.AddCondition(AnimatorConditionMode.Less, 0.995f, P_Inflate);
                    if (o.flat) ta.AddCondition(AnimatorConditionMode.Less, 0.004f, P_Flat);
                }
                Tr(a, top).AddCondition(AnimatorConditionMode.Greater, 1f, P_Inflate);
                Tr(a, b, 0.05f); Tr(top, b, 0.05f);
                if (o.flat) { Tr(fill, zero).AddCondition(AnimatorConditionMode.Less, 0.02f, P_Flat); Tr(fill, b, 0.05f); Tr(zero, b, 0.05f); }
                Tr(b, idle, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Mouth);
            }
            if (!o.flat) return;

            // ---- "Refill Me" in your own menu: back to normal, so nobody has to stay flat
            {
                Param(fx, P_Refill, AnimatorControllerParameterType.Bool);
                var sm = NewLayer(fx, "BAS Refill");
                var idle = St(sm, "Idle", wait, 300, 0); var go = St(sm, "Refill", wait, 300, 120);
                Drive(go, P_Flat, 0f, false); Drive(go, P_ValveOpen, 0f, false);
                if (pump != null) PlayAudio(go, rig.audio, root, Sounds("mouth_puff"), new Vector2(0.7f, 0.9f), new Vector2(0.8f, 0.9f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                sm.defaultState = idle;
                Tr(idle, go).AddCondition(AnimatorConditionMode.If, 0f, P_Refill);
                Tr(go, idle, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Refill);
            }

            // ---- the pin
            if (rig.pin != null)
            {
                Step("FX: pin and pop");
                Param(fx, P_PinOut, AnimatorControllerParameterType.Bool); Param(fx, P_PinHit, AnimatorControllerParameterType.Bool);
                Param(fx, P_Popped, AnimatorControllerParameterType.Bool); Param(fx, P_PinBone + "_IsGrabbed", AnimatorControllerParameterType.Bool);
                string pp = Path(rig.pin.transform), sp = Path(rig.pinSender.transform), bp = Path(rig.burst.transform);
                {
                    var hidden = Clip("BAS_Pin_Hidden", (pp, typeof(GameObject), "m_IsActive", 0f), (sp, typeof(GameObject), "m_IsActive", 0f));
                    var hang = Clip("BAS_Pin_Hanging", (pp, typeof(GameObject), "m_IsActive", 1f), (sp, typeof(GameObject), "m_IsActive", 0f));
                    var held = Clip("BAS_Pin_Held", (pp, typeof(GameObject), "m_IsActive", 1f), (sp, typeof(GameObject), "m_IsActive", 1f));
                    var sm = NewLayer(fx, "BAS Pin");
                    var h = St(sm, "Hidden", hidden, 300, 0); var n = St(sm, "Hanging", hang, 300, 120); var g = St(sm, "Held", held, 560, 120);
                    sm.defaultState = h;
                    Tr(h, n).AddCondition(AnimatorConditionMode.If, 0f, P_PinOut);
                    foreach (var st in new[] { n, g }) Tr(st, h).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PinOut);
                    Tr(n, g).AddCondition(AnimatorConditionMode.If, 0f, P_PinBone + "_IsGrabbed");
                    Tr(g, n).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PinBone + "_IsGrabbed");
                }
                {
                    // your own copy decides: flat at once, then the leftover inflation is cleared behind the collapse
                    var sm = NewLayer(fx, "BAS Pop");
                    var idle = St(sm, "Whole", wait, 300, 0); var pop = St(sm, "Pop!", wait, 300, 120); var after = St(sm, "Popped", wait, 560, 120); var rest = St(sm, "Rearm", wait, 560, 0);
                    Drive(pop, P_Flat, 1f, false); Drive(pop, P_Popped, 1f, false); Drive(pop, P_ValveOpen, 0f, false);
                    Drive(after, P_Inflate, 0f, false); Drive(rest, P_Popped, 0f, false);
                    sm.defaultState = idle;
                    var t = Tr(idle, pop); t.AddCondition(AnimatorConditionMode.If, 0f, P_PinHit); t.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal"); t.AddCondition(AnimatorConditionMode.Less, 0.6f, P_Flat);
                    Tr(pop, after, 0.35f);
                    Tr(after, rest, 1.2f);
                    Tr(rest, idle, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_PinHit);
                }
                {
                    var off = Clip("BAS_Pop_Off", (bp, typeof(GameObject), "m_IsActive", 0f)); var on = Clip("BAS_Pop_On", (bp, typeof(GameObject), "m_IsActive", 1f));
                    var sm = NewLayer(fx, "BAS Pop Bang");
                    var a = St(sm, "Quiet", off, 300, 0); var b = St(sm, "Bang", on, 300, 120);
                    PlayAudio(b, rig.audio, root, Sounds("air_pop"), new Vector2(0.95f, 1f), new Vector2(0.94f, 1.05f), VRC_AnimatorPlayAudio.Order.Random);
                    sm.defaultState = a;
                    Tr(a, b).AddCondition(AnimatorConditionMode.If, 0f, P_Popped);
                    Tr(b, a, 1f / 60f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Popped);
                }
            }
        }

        static void BuildSquashLayers(AnimatorController fx, Transform root, AirRig rig, Options o)
        {
            if (rig.rays)
            {
                Step("FX: squash against walls, floors and people");
                // how close (metres at the model's size) the surface is when the vinyl starts to give, and when it's fully squashed
                foreach (var (param, shape, length, touch, full) in new[] { (P_WallFront, "PressFront", 0.9f, 0.68f, 0.30f), (P_WallBack, "PressBack", 0.9f, 0.52f, 0.22f), (P_WallSeat, "PressSeat", 0.6f, 0.44f, 0.24f) })
                {
                    string ratio = param + "_Ratio";
                    var ps = fx.parameters;
                    if (!ps.Any(p => p.name == ratio)) fx.AddParameter(new AnimatorControllerParameter { name = ratio, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                    var c0 = Clip("BAS_" + shape + "_0", AirCurves(root, shape, 0f).ToArray()); var c1 = Clip("BAS_" + shape + "_100", AirCurves(root, shape, 100f).ToArray());
                    var bt = new BlendTree { name = "BAS " + shape, blendType = BlendTreeType.Simple1D, blendParameter = ratio, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(fx));
                    bt.AddChild(c1, full / length); bt.AddChild(c0, touch / length);
                    var sm = NewLayer(fx, "BAS " + shape);
                    sm.defaultState = St(sm, shape, bt, 300, 0);
                }
            }
            if (o.slosh)
            {
                Step("FX: floaty bob and landing bounce");
                Param(fx, "Grounded", AnimatorControllerParameterType.Bool); Param(fx, "VelocityY", AnimatorControllerParameterType.Float);
                AnimationClip Wave(string name, float seconds, bool loop, params (float t, float w)[] keys)          // w: + = down, - = up (percent)
                {
                    var clip = Clip(name, AirCurves(root, "SloshDown", 0f).Concat(AirCurves(root, "SloshUp", 0f)).ToArray());
                    foreach (var (shape, sign) in new[] { ("SloshDown", 1f), ("SloshUp", -1f) })
                    {
                        // sampled finely: a smooth wave cut at zero has a corner there
                        var src = new AnimationCurve(keys.Select(k => new Keyframe(k.t, k.w)).ToArray());
                        int n = Mathf.Max(8, Mathf.CeilToInt(seconds * 20f));
                        var cv = new AnimationCurve(Enumerable.Range(0, n + 1).Select(i => { float t = seconds * i / n; return new Keyframe(t, Mathf.Max(0f, sign * src.Evaluate(t)), 0f, 0f); }).ToArray());
                        for (int i = 0; i < cv.length; i++) { AnimationUtility.SetKeyLeftTangentMode(cv, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(cv, i, AnimationUtility.TangentMode.Linear); }
                        foreach (var c in AirCurves(root, shape, 0f)) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(c.Item1, c.Item2, c.Item3), cv);
                    }
                    var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = loop; AnimationUtility.SetAnimationClipSettings(clip, set);
                    EditorUtility.SetDirty(clip);
                    return clip;
                }
                var still = Wave("BAS_Slosh_Still", 3.4f, true, (0f, 0f), (3.4f, 0f));         // as long as the bob: a blend of two lengths would speed it up
                var bob = Wave("BAS_Slosh_Bob", 3.4f, true, (0f, 0f), (0.85f, 34f), (1.7f, 0f), (2.55f, -34f), (3.4f, 0f));
                var land = Wave("BAS_Slosh_Land", 1.5f, false, (0f, 0f), (0.09f, 100f), (0.3f, -72f), (0.52f, 48f), (0.75f, -30f), (1f, 16f), (1.25f, -7f), (1.5f, 0f));
                var bt = new BlendTree { name = "BAS Slosh Bob", blendType = BlendTreeType.Simple1D, blendParameter = P_Inflate, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(fx));
                bt.AddChild(still, 0.4f); bt.AddChild(bob, 1f);                    // only sways once there's plenty of air in him
                var sm = NewLayer(fx, "BAS Slosh");
                var sBob = St(sm, "Floating", bt, 300, 0); var sFall = St(sm, "Falling", bt, 560, 0); var sLand = St(sm, "Landing", land, 560, 120);
                sm.defaultState = sBob;
                var tf = Tr(sBob, sFall); tf.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded"); tf.AddCondition(AnimatorConditionMode.Less, -2.2f, "VelocityY");
                var tl = Tr(sFall, sLand); tl.AddCondition(AnimatorConditionMode.If, 0f, "Grounded"); tl.duration = 0.03f;
                var tb = Tr(sLand, sBob, 1f); tb.duration = 0.2f;
            }
        }
    }
}
