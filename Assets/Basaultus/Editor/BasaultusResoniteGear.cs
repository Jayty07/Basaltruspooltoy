// Basaultus pooltoy -> Resonite: air (pump, valve, going flat, mouth, pin), the worn restraints beyond binder and mitts (posture collar, hobble, leash,
// visor) and the command tablet. See BasaultusResonite.cs for how it is sent and BasaultusResoniteSystems.cs for the shared menu helpers.
//
// Air:     one synced value, -1 (flat) .. 0 (his normal shape) .. 1 (full), eased and turned into the Inflated and Flat blend shapes on every part.
//          Works without a mod: the pump handle (each push by another player adds air) and the Air menu.
//          Needs BasaultusSenses on the wearer's PC, because only a program can keep adding things up: the valve letting air out over time, being blown
//          up by mouth, the pin, towing by the leash and handles, and the wearer's controllers buzzing when touched. The avatar carries what it looks for:
//            BAS_Air (its ValueField<float> is the air) / Valve, CanFlat, Mouth, Pin (active = on), Sounds / hiss, puff, pop
//            BAS_Tow (active = others may tow him), BAS_LeashRing + BAS_Leash0, BAS_Pull_<handle>
//            BAS_Touch (active = buzz)
// Tablet:  the same board as in VRChat, beside the Restrainite board, both opened by the badge at his belt. Other players only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const float ResoStroke = 0.06f;                  // air per push on the pump's handle (-1 .. 1)
        const string ResoMoversPath = "Logs/BasaultusResoniteMovers.txt";      // written by the build, read by the wiring step

        // ============================================================================================ parts (Build for Resonite)
        // the pump on his back, its hose to the belly valve and the pin: no constraints, everything hangs on bones
        static PumpRig BuildPumpResonite(Animator anim, Transform root, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o, List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            var rig = new PumpRig(); var frameRot = Quaternion.LookRotation(fwd, up); var hips = HumanBone(anim, HumanBodyBones.Hips);
            var orange = SolidVinyl("BAS_PropOrange", new Color(0.965f, 0.42f, 0.06f), 0.85f); var dark = SolidVinyl("BAS_PropDark", new Color(0.17f, 0.15f, 0.145f), 0.8f); rig.dark = dark;
            Transform On(string name, Transform bone, Vector3 at, Vector3 moved, Quaternion rot)
            {
                var n = NewNode(Prefix + name, bone, at, rot).transform; movers.Add((n, n.localPosition, bone.InverseTransformPoint(at + moved))); return n;
            }
            var vbone = FindDeep(root, ValveBone) ?? hips; var vn = ModelDir(right, up, fwd, xs, ValveNormal);
            var valve = On("Valve", vbone, ModelPoint(root, right, up, fwd, s, xs, ValvePos) + vn * (ValveTop * 0.01f * s), ModelVec(right, up, fwd, s, xs, ValveDelta), Quaternion.LookRotation(vn, up));
            var backBone = FindDeep(root, PumpBackBone) ?? hips; var hoseBone = FindDeep(root, HoseBackBone) ?? hips;
            var mount = On("PumpBackMount", backBone, ModelPoint(root, right, up, fwd, s, xs, PumpBackBase), ModelVec(right, up, fwd, s, xs, PumpBackDelta), Quaternion.LookRotation(-fwd, up));
            var pump = NewNode(Prefix + "Pump", mount, mount.position, mount.rotation); rig.pump = pump; var pt = pump.transform;
            PumpMeshes(pt, s, orange, dark, out _, out var handle, out _, out _, out _); rig.handle = handle;
            if (o.flat && o.pin) BuildPin(root, null, rig, null, hips, right, up, fwd, s, xs, new AirRig(), true);
            pt.localScale *= PumpBackScale;                                          // everything on it shrinks along
            var hs = NewNode(Prefix + "HoseStart", pt, pt.TransformPoint(new Vector3(-0.12f * s, 0.07f * s, 0f)), pt.rotation).transform;
            var he = NewNode(Prefix + "HoseEnd", valve, valve.position + vn * (0.012f * s), valve.rotation).transform;
            var c1 = On("HoseBack1", hoseBone, ModelPoint(root, right, up, fwd, s, xs, HoseBackC1), ModelVec(right, up, fwd, s, xs, HoseBackC1Delta), frameRot);
            var c2 = On("HoseBack2", hoseBone, ModelPoint(root, right, up, fwd, s, xs, HoseBackC2), ModelVec(right, up, fwd, s, xs, HoseBackC2Delta), frameRot);
            rig.hose = HoseOnBones(root, new[] { hs, c1, c2, he }, 0.022f * s, dark, s);
            return rig;
        }

        // a hose along the curve through its four anchors, skinned to them with the curve's own weights: it follows them exactly
        static GameObject HoseOnBones(Transform root, Transform[] b, float radius, Material mat, float s)
        {
            const int Rings = 45, Seg = 10; var go = NewNode(Prefix + "Hose", root, root.position, root.rotation); var t0 = go.transform;
            float[] W(float t) => new[] { (1 - t) * (1 - t) * (1 - t), 3 * t * (1 - t) * (1 - t), 3 * t * t * (1 - t), t * t * t };
            Vector3 P(float t) { var w = W(t); return b[0].position * w[0] + b[1].position * w[1] + b[2].position * w[2] + b[3].position * w[3]; }
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var BW = new List<BoneWeight>(); var T = new List<int>(); var side = root.right;
            for (int r = 0; r < Rings; r++)
            {
                float t = r / (Rings - 1f); var tan = (P(Mathf.Min(t + 0.01f, 1f)) - P(Mathf.Max(t - 0.01f, 0f))).normalized; side = (side - tan * Vector3.Dot(side, tan)).normalized; var bin = Vector3.Cross(tan, side); var w = W(t);
                for (int k = 0; k <= Seg; k++)
                {
                    float a = 2f * Mathf.PI * k / Seg; var d = side * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    V.Add(t0.InverseTransformPoint(P(t) + d * radius)); N.Add(t0.InverseTransformDirection(d)); U.Add(new Vector2(k / (float)Seg, t * 12f));
                    BW.Add(new BoneWeight { boneIndex0 = 0, weight0 = w[0], boneIndex1 = 1, weight1 = w[1], boneIndex2 = 2, weight2 = w[2], boneIndex3 = 3, weight3 = w[3] });
                }
            }
            for (int r = 0; r < Rings - 1; r++) for (int k = 0; k < Seg; k++) { int q = r * (Seg + 1) + k, n = q + Seg + 1; T.AddRange(new[] { q, q + 1, n, q + 1, n + 1, n }); }
            if (Vector3.Dot(Vector3.Cross(V[T[1]] - V[T[0]], V[T[2]] - V[T[0]]), N[T[0]]) < 0f) for (int i = 0; i < T.Count; i += 3) (T[i + 1], T[i + 2]) = (T[i + 2], T[i + 1]);
            var m = new Mesh { name = "BAS_HoseMesh" }; m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.boneWeights = BW.ToArray();
            m.bindposes = b.Select(x => x.worldToLocalMatrix * t0.localToWorldMatrix).ToArray(); m.RecalculateBounds(); m.RecalculateTangents();
            var smr = Undo.AddComponent<SkinnedMeshRenderer>(go); smr.rootBone = b[0]; smr.bones = b; smr.sharedMesh = SaveMesh(m, "BAS_HoseMesh"); smr.sharedMaterial = mat; smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (6f * s));
            return go;
        }

        // where everything that rides on the vinyl sits when flat, normal and full: written down for the wiring step, which can run in another session
        static void SaveResoniteMovers(Transform root, List<(Transform t, Vector3 l0, Vector3 l1)> movers)
        {
            string F(Vector3 v) => string.Join(",", new[] { v.x, v.y, v.z }.Select(x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            Directory.CreateDirectory("Logs"); File.WriteAllLines(ResoMoversPath, movers.Where(m => m.t != null).Select(m => $"{m.t.name}|{F(MoverFlat(m.t, m.l0, root))}|{F(m.l0)}|{F(m.l1)}"));
        }

        // ============================================================================================ small helpers for the wiring
        static JObj RB(bool v) => J("$type", "bool", "value", v);
        static JObj RF(float v) => J("$type", "float", "value", v);
        static JObj RF3(Vector3 v) => J("$type", "float3", "value", J("x", v.x, "y", v.y, "z", v.z));
        static JObj RF2(float x, float y) => J("$type", "float2", "value", J("x", x, "y", y));

        partial class ResoMenu
        {
            // a new field that is on while any (or all) of these are
            public string Join(string label, bool all, params string[] fields)
            {
                var src = fields.Where(f => f != null).ToArray(); if (src.Length == 0) return null; if (src.Length == 1) return src[0];
                string type = link.ResolveType("MultiBoolConditionDriver"); if (type == null) { RLog($"  {label}: no MultiBoolConditionDriver, only the first condition counts"); return src[0]; }
                string f0 = Bool(label, false);
                link.AddComponent(state, type, J("Target", Ref(f0), "Mode", J("$type", "enum", "value", all ? "All" : "Any", "enumType", "[FrooxEngine]FrooxEngine.MultiBoolConditionDriver+ConditionMode"),
                    "Conditions", J("$type", "list", "elements", src.Select(x => (object)J("$type", "syncObject", "members", J("Field", Ref(x), "Invert", RB(false)))).ToList())), label);
                return f0;
            }
            // target follows progress along these points
            public void Gradient(string type, string progress, string target, string what, params (float at, JObj value)[] points)
            {
                string g = link.ResolveType("ValueGradientDriver", type), copy = link.ResolveType("ValueCopy", "float"); if (g == null || copy == null || progress == null || target == null) { RLog($"  {what}: skipped"); return; }
                string d = link.AddComponent(state, g, J("Target", Ref(target), "Interpolate", RB(true),
                    "Points", J("$type", "list", "elements", points.Select(p => (object)J("$type", "syncObject", "members", J("Position", RF(p.at), "Value", p.value))).ToList())), what);
                link.AddComponent(state, copy, J("Source", Ref(progress), "Target", Ref(link.MemberId(d, "Progress"))), what + " (follows)");
            }
            public void Set(string slot, string field, bool v, string what) { if (field != null) link.AddComponent(slot, setBool, J("TargetValue", Ref(field), "SetValue", RB(v)), what); }
            public void Toggle(string slot, string field, string what) { if (field != null) link.AddComponent(slot, toggle, J("TargetValue", Ref(field)), what); }
            // slot active = field
            public string Marker(string parent, string name, string field) { string s = link.AddSlot(parent, name); Copy(field, link.SlotActiveId(s), name + " marker"); return s; }

            string soundSlot; readonly Dictionary<string, List<string>> clips = new Dictionary<string, List<string>>();
            public List<string> Clips(string prefix)
            {
                if (clips.TryGetValue(prefix, out var l)) return l;
                l = clips[prefix] = new List<string>(); string type = link.ResolveType("StaticAudioClip"); if (type == null || !Directory.Exists(Root + "/Sounds")) return l;
                soundSlot = soundSlot ?? link.AddSlot(sys, "Gear sounds");
                foreach (var f in Directory.GetFiles(Root + "/Sounds", prefix + "*.wav", SearchOption.AllDirectories).OrderBy(x => x).Take(4)) { var c = link.Clip(soundSlot, type, Path.GetFullPath(f)); if (c != null) l.Add(c); }
                return l;
            }
            public void Sound(string slot, string prefix, float volume, float speed, string what)
            {
                string player = link.ResolveType("ButtonAudioClipPlayer"); var l = Clips(prefix); if (player == null || l.Count == 0) return;
                link.AddComponent(slot, player, J("PressedClips", J("$type", "list", "elements", l.Select(c => (object)J("$type", "syncObject", "members", J("Clip", Ref(c), "Weight", RF(1f),
                    "MinVolume", RF(volume * 0.85f), "MaxVolume", RF(volume), "MinSpeed", RF(speed * 0.95f), "MaxSpeed", RF(speed * 1.05f)))).ToList())), what + " sound");
            }

            public string air, airShown, airSlot, allow, menuLock, rsub, drone, binder, mitts, collar, hobble, leash, blindfold, sleep;
            public Action<string, int> restrict;                                    // puts "restrict 0 / 50 / 100 %" on a button slot
            public readonly Dictionary<string, string> panelState = new Dictionary<string, string>();   // the Restrainite board's switches
            public readonly List<string> released = new List<string>(), releaseButtons = new List<string>();
        }

        // ============================================================================================ air
        // the one air value, eased, split into "inflated" and "flat". Returns false (and leaves inflation as it was) if Resonite lacks a part for it
        static bool ResoAirValue(ResoMenu m, string inflate, out string flat)
        {
            var link = m.link; flat = null; string vf = m.vfFloat, smooth = link.ResolveType("SmoothValue", "float"), copy = link.ResolveType("ValueCopy", "float");
            if (smooth == null || copy == null || link.ResolveType("ValueGradientDriver", "float") == null) return false;
            m.airSlot = link.AddSlot(m.sys, "BAS_Air"); m.air = link.MemberId(link.AddComponent(m.airSlot, vf, J("Value", RF(0f)), "the air in him"), "Value"); m.airShown = m.Float("Air shown", 0f); flat = m.Float("Flat", 0f);
            string sm = link.AddComponent(m.state, smooth, J("TargetValue", RF(0f), "Speed", RF(7f), "WriteBack", RB(false), "Value", Ref(m.airShown)), "air moves softly");
            link.AddComponent(m.state, copy, J("Source", Ref(m.air), "Target", Ref(link.MemberId(sm, "TargetValue"))), "air");
            m.Gradient("float", m.airShown, inflate, "air -> inflated", (-1f, RF(0f)), (0f, RF(0f)), (1f, RF(1f)));
            m.Gradient("float", m.airShown, flat, "air -> flat", (-1f, RF(1f)), (0f, RF(0f)), (1f, RF(0f)));
            return true;
        }

        static void ResoAir(ResoMenu m, VRCAvatarDescriptor desc, Options o)
        {
            var link = m.link; if (m.air == null) return;
            string menu = m.Submenu(m.menu, "Air", ResoOrange);
            foreach (var (label, v) in new[] { ("Flat", -1f), ("Normal", 0f), ("25 %", 0.25f), ("50 %", 0.5f), ("75 %", 0.75f), ("Full", 1f) })
                link.AddComponent(m.Item(menu, label, Color.Lerp(ResoGrey, ResoOrange, (v + 1f) / 2f)), m.setFloat, J("TargetValue", Ref(m.air), "SetValue", RF(v)), "air " + label);

            // things that ride on the vinyl: flat, normal and full positions
            if (File.Exists(ResoMoversPath))
                foreach (var line in File.ReadAllLines(ResoMoversPath))
                {
                    var q = line.Split('|'); if (q.Length != 4) continue; var n = m.find(q[0]); if (n?.posId == null) continue;
                    Vector3 V(string t) { var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(f[0], f[1], f[2]); }
                    m.Gradient("float3", m.airShown, n.posId, q[0] + " rides on the vinyl", (-1f, RF3(V(q[1]))), (0f, RF3(V(q[2]))), (1f, RF3(V(q[3]))));
                }

            RNode valve = m.find(Prefix + "Valve"), handle = m.find(Prefix + "PumpHandle"), pump = m.find(Prefix + "Pump"), hose = m.find(Prefix + "Hose");
            float Global(RNode n) { float g = 1f; for (var x = n; x != null; x = x.parent) g *= x.scl.y; return g; }
            string open = m.Bool("Valve open", false), canFlat = m.Bool("Valve can empty him", true), mouth = m.Bool("Blown up by mouth", true);
            m.Marker(m.airSlot, "Valve", open); m.Marker(m.airSlot, "CanFlat", canFlat); m.Marker(m.airSlot, "Mouth", mouth);
            // sounds the mod plays for everyone
            string snd = link.AddSlot(m.airSlot, "Sounds"), clipType = link.ResolveType("StaticAudioClip");
            if (clipType != null)
                foreach (var (name, prefix) in new[] { ("hiss", "valve_hiss"), ("puff", "mouth_puff"), ("pop", "air_pop"), ("creak", "limb_creak") })
                {
                    string sl = link.AddSlot(snd, name);
                    foreach (var f in Directory.GetFiles(Root + "/Sounds", prefix + "*.wav", SearchOption.AllDirectories).OrderBy(x => x).Take(3)) link.Clip(sl, clipType, Path.GetFullPath(f));
                }
            // his elbows and knees creak as they bend: the mod listens to them while this is on
            string creaks = m.Bool("Limbs creak", true); m.Marker(m.airSlot, "Creaks", creaks); m.Toggle(m.Item(menu, "Limbs creak", ResoGrey), creaks, "limb creaks");
            if (valve == null) { RLog("pump and valve: not in the avatar (tick 'Pump' and Build for Resonite again)"); return; }
            TouchArea(m, valve, Vector3.zero, 0.09f / Mathf.Max(Global(valve), 1e-6f), false, false, "valve");
            m.Toggle(valve.id, open, "valve opens and closes"); m.Sound(valve.id, "valve_open", 0.9f, 1f, "valve");
            m.Toggle(m.Item(menu, "Open / close valve", ResoGrey), open, "valve"); m.Toggle(m.Item(menu, "Valve can empty me", ResoGrey), canFlat, "valve can empty him"); m.Toggle(m.Item(menu, "Others can blow me up", ResoGrey), mouth, "by mouth");

            if (handle != null)
            {
                // every push on the T-handle is a stroke; the handle dips while it's held
                string shift = link.ResolveType("ButtonValueShift", "float"), smooth3 = link.ResolveType("SmoothValue", "float3");
                string touch = TouchArea(m, handle, new Vector3(0.40f, 0.14f, 0.14f) * ResoUnit(desc), 0f, true, false, "pump handle");
                if (shift != null && touch != null)
                {
                    link.AddComponent(handle.id, shift, J("TargetValue", Ref(m.air), "Delta", RF(ResoStroke), "Min", RF(-1f), "Max", RF(1f), "WrapAround", RB(false)), "a stroke adds air");
                    m.Sound(handle.id, "pump_stroke", 0.9f, 1f, "pump"); m.CopyInverted(open, link.MemberId(touch, "Enabled"), "no pumping with the valve open");
                    if (smooth3 != null && handle.posId != null && m.boolDriverFloat3 != null)
                    {
                        string sm = link.AddComponent(m.state, smooth3, J("TargetValue", RF3(handle.pos), "Speed", RF(14f), "Value", Ref(handle.posId)), "pump handle moves softly");
                        string d = link.AddComponent(m.state, m.boolDriverFloat3, J("TargetField", Ref(link.MemberId(sm, "TargetValue")), "FalseValue", RF3(handle.pos), "TrueValue", RF3(handle.pos - new Vector3(0f, handle.pos.y * 0.85f, 0f))), "pump handle goes down");
                        m.Copy(link.MemberId(touch, "IsPressed"), link.MemberId(d, "State"), "pump handle pressed");
                    }
                }
                string shown = m.Bool("Pump shown", true); m.Copy(shown, pump?.activeId, "pump shows"); m.Copy(shown, hose?.activeId, "hose shows"); m.Toggle(m.Item(menu, "Pump", ResoGrey), shown, "pump");
            }
            RNode pinHolder = m.find(Prefix + "PinHolder"), hook = m.find(Prefix + "PinHook"); string dbc = link.ResolveType("DynamicBoneChain");
            if (pinHolder != null && hook != null && dbc != null)
            {
                string pin = m.Bool("Pin", false); m.Copy(pin, pinHolder.activeId, "pin shows"); m.Marker(m.airSlot, "Pin", pin); m.Toggle(m.Item(menu, "Pin", ResoGrey), pin, "pin");
                AddBoneChain(link, dbc, hook, new BoneFeel { hz = 0.8f, damping = 0.25f, swing = 40f, carry = 0.3f, hangs = true, grab = true, what = "pin" }, o.resoniteGravity, J("MaxStretchRatio", RF(6f), "GrabReleaseDistance", RF(8f), "CollideWithLeftHand", RB(false), "CollideWithRightHand", RB(false), "DynamicPlayerCollision", RB(false)));
            }
            RLog("air: pump, valve" + (pinHolder != null ? ", pin" : "") + ". The valve, mouth, pin and creaking limbs need the BasaultusSenses mod on the wearer's PC.");
        }
        // parts are built in Unity world units (NewNode): this is how many of them one metre of the 2.5 m model takes
        static float ResoUnit(VRCAvatarDescriptor desc) { Frame(desc.GetComponent<Animator>(), desc.transform, out _, out _, out var s); return s; }

        // ============================================================================================ collar, hobble, leash, visor
        static void ResoWear(ResoMenu m, VRCAvatarDescriptor desc, Options o)
        {
            var link = m.link;
            string Worn(string slot, string label, string item, string padlock, string sound)
            {
                var n = m.find(Prefix + slot); if (n == null) { RLog($"{label.ToLowerInvariant()}: not in the avatar (tick it and Build for Resonite again)"); return null; }
                string f = m.Bool(label, false); m.Copy(f, n.activeId, label + " shows"); m.Set(m.Item(m.rsub, item, ResoDark), f, true, label + " on");
                Padlock(m, Prefix + padlock, f, label + " padlock"); m.released.Add(f); return f;
            }
            m.collar = Worn("PostureCollar", "Posture collar", "Put on posture collar", "CollarPadlock", "valve_close");
            m.hobble = Worn("Hobble", "Hobble", "Put on hobble", "HobblePadlock", "valve_close");

            RNode leash = m.find(Prefix + "LeashStrap"), leash0 = m.find(Prefix + "Leash0"); string dbc = link.ResolveType("DynamicBoneChain");
            if (leash != null && leash0 != null && m.collar != null && dbc != null)
            {
                m.leash = m.Bool("Leash", false); m.released.Add(m.leash); string both = m.Join("Leash on the collar", true, m.leash, m.collar);
                m.Copy(both, leash.activeId, "leash shows"); m.Copy(both, leash0.activeId, "leash hangs"); m.Toggle(m.Item(m.rsub, "Leash (needs the collar)", ResoDark), m.leash, "leash");
                AddBoneChain(link, dbc, leash0, new BoneFeel { hz = 0.5f, damping = 0.35f, swing = 70f, carry = 0.15f, hangs = true, grab = true, what = "leash" }, o.resoniteGravity,
                    J("MaxStretchRatio", RF(1.6f), "GrabReleaseDistance", RF(12f), "GrabRadiusTolerance", RF(0.06f), "DynamicPlayerCollision", RB(false), "CollideWithLeftHand", RB(false), "CollideWithRightHand", RB(false)));
            }

            // handles: an invisible little chain at each, so another player can take hold and pull
            string tow = m.Bool("Others can tow me", true); m.Marker(m.sys, "BAS_Tow", tow); m.tow = tow;
            if (dbc != null)
                foreach (var h in HandleSurfaces)
                {
                    var mount = m.find(Prefix + "HandleMount_" + h.name); if (mount == null) continue;
                    float cm = 0.01f * ResoUnit(desc); string a = link.NewId("pull"), b = link.NewId("pull");
                    foreach (var (id, parent, name, at) in new[] { (a, mount.id, Prefix + "Pull_" + h.name, new Vector3(0f, 2f * cm, 0f)), (b, a, Prefix + "PullEnd_" + h.name, new Vector3(0f, (h.archHeight - 2f) * cm, 0f)) })
                        link.Op(J("$type", "addSlot", "data", J("id", id, "parent", Ref(parent), "name", J("$type", "string", "value", name), "position", RF3(at))), name);
                    var n = new RNode { id = a, name = Prefix + "Pull_" + h.name, parent = mount }; n.children.Add(new RNode { id = b, name = Prefix + "PullEnd_" + h.name, parent = n, pos = new Vector3(0f, (h.archHeight - 2f) * cm, 0f) });
                    AddBoneChain(link, dbc, n, new BoneFeel { hz = 4f, damping = 0.6f, swing = 10f, carry = 1f, grab = true, what = "handle" }, 0f,
                        J("MaxStretchRatio", RF(1f), "GrabReleaseDistance", RF(6f), "GrabRadiusTolerance", RF(0.08f), "DynamicPlayerCollision", RB(false), "CollideWithLeftHand", RB(false), "CollideWithRightHand", RB(false)));
                }
            string touch = m.Bool("Buzz when touched", true); m.Marker(m.sys, "BAS_Touch", touch); m.Toggle(m.Item(m.rsub, "My controllers buzz when touched", ResoGrey), touch, "buzz when touched");

            RNode visor = m.find(Prefix + "Visor"), screen = m.find(Prefix + "VisorScreen");
            if (visor != null && screen != null && m.drone != null)
            {
                string on = m.visor = m.Bool("Visor", false); m.Copy(on, visor.activeId, "visor shows"); m.Copy(on, screen.activeId, "visor screen shows"); m.Toggle(m.Item(m.drone, "Visor", ResoDark), on, "visor");
                string mat = FirstMaterial(link, screen); var md = mat != null ? link.Component(mat) : null;
                if (Get(md, "members", "TextureOffset") != null)
                {
                    link.Op(J("$type", "updateComponent", "data", J("id", mat, "members", J("TextureScale", RF2(0.25f, 0.25f), "TextureOffset", RF2(0f, 0.75f)))), "visor picture 0");
                    m.visorOffset = Str(Get(md, "members", "TextureOffset"), "id");
                }
                else RLog("visor: its screen material can't switch pictures (" + Str(md, "componentType") + ")");
            }
        }
        partial class ResoMenu { public string tow, visorOffset; }

        // ============================================================================================ the command tablet
        static void ResoTablet(ResoMenu m)
        {
            var link = m.link; RNode board = m.find(Prefix + "CmdBoard"); if (board == null) { RLog("command tablet: not in the avatar (Build for Resonite again to add it)"); return; }
            string set2 = link.ResolveType("ButtonValueSet", "float2"); var N = TabletButtons.ToDictionary(k => k, k => (n: m.find(Prefix + "Cmd" + k), on: m.find(Prefix + "Cmd" + k + "_On")));
            var cmd = Enumerable.Range(1, 8).Select(k => m.Bool("Command " + TabletButtons[k - 1], false)).ToArray(); m.released.AddRange(cmd);
            var limbs = new[] { "LimbsFree", "LimbsHalf", "LimbsStiff" }.Select((k, i) => m.Bool("Tablet " + k, i == 0)).ToArray();
            int wired = 0;
            string Button(string key, string lit)
            {
                var (n, on) = N[key]; if (n == null) { RLog("  command tablet: no button " + key); return null; }
                if (TouchArea(m, n, new Vector3(PanelBtnW, PanelBtnH, 1.5f), 0f, true, false, "tablet " + key) == null) return null;
                if (on?.activeId != null) { if (lit != null) m.Copy(lit, on.activeId, "tablet " + key + " lights up"); else link.Op(J("$type", "updateSlot", "data", J("id", on.id, "isActive", RB(false))), key + " unlit"); }
                m.Sound(n.id, "valve_close", 0.5f, 2f, "tablet " + key); wired++; return n.id;
            }
            void Picture(string slot, int cell) { if (m.visorOffset != null && set2 != null) link.AddComponent(slot, set2, J("TargetValue", Ref(m.visorOffset), "SetValue", RF2(cell % 4 * 0.25f, 0.75f - cell / 4 * 0.25f)), "visor picture " + cell); }

            m.panelState.TryGetValue("Mute", out var mute); mute = m.vinylVoice ?? mute; m.panelState.TryGetValue("Blindfold", out var blind);
            for (int k = 1; k <= 8; k++)
            {
                string b = Button(TabletButtons[k - 1], cmd[k - 1]); if (b == null) continue;
                for (int j = 0; j < 8; j++) m.Set(b, cmd[j], j == k - 1, $"command {TabletButtons[k - 1]}: {TabletButtons[j]}");
                Picture(b, k); m.Sound(b, "visor_chime", 0.8f, k == CmdGood ? 1.2f : 1f, "command");
                if (k == CmdQuiet || k == CmdSpeak) m.Set(b, mute, k == CmdQuiet, "command: his voice");
            }
            for (int i = 0; i < 3; i++) { string b = Button(TabletButtons[8 + i], limbs[i]); if (b == null) continue; for (int j = 0; j < 3; j++) m.Set(b, limbs[j], j == i, "limbs"); m.restrict?.Invoke(b, new[] { 0, 50, 100 }[i]); }
            foreach (var (key, field) in new[] { ("LockMenu", m.menuLock), ("ArmBinder", m.binder), ("BallMitts", m.mitts), ("BapperPaws", m.paws), ("Collar", m.collar), ("Hobble", m.hobble), ("Leash", m.leash), ("Blindfold", blind), ("NoVoice", mute), ("DroneLatex", m.latex), ("Visor", m.visor), ("Gear", m.gear) })
            {
                string b = field == null ? null : Button(key, field); if (b == null) continue;
                m.Toggle(b, field, "tablet " + key); if (key == "Leash") m.Set(b, m.collar, true, "the leash needs the collar");
            }
            foreach (var f in new[] { m.binder, m.mitts, m.paws, m.menuLock }) if (f != null) m.released.Add(f);
            string rel = Button("ReleaseAll", null);
            if (rel != null) { m.releaseButtons.Add(rel); m.restrict?.Invoke(rel, 0); for (int j = 0; j < 3; j++) m.Set(rel, limbs[j], j == 0, "limbs free"); Picture(rel, 0); }

            // Stay and Sleep hold him still (Restrainite), Sleep blinds him too (the mod)
            m.sleep = m.Join("Told to sleep", true, m.allow, cmd[CmdSleep - 1]); string still = m.Join("Told to stop", true, m.allow, m.Join("Stay or sleep", false, cmd[CmdStay - 1], cmd[CmdSleep - 1]));
            ResoRestrainiteSpace(m, "tablet", still, ("Prevent Movement", -1f));
            RLog($"command tablet: {wired} of {TabletButtons.Length} buttons");
        }

        // "Release all" on both boards and in his menu, once every switch is known; and his own switches, in a menu item of their own that nothing locks
        static void ResoReleaseAndSafety(ResoMenu m)
        {
            var link = m.link; var all = m.released.Where(f => f != null).Distinct().ToList();
            foreach (var b in m.releaseButtons) foreach (var f in all) m.Set(b, f, false, "release");
            string root = link.ResolveType("RootContextMenuItem"); if (root == null || (m.allow == null && m.tow == null)) return;
            string s = link.AddSlot(m.sys, "Basaultus Safety"), it = link.AddComponent(s, m.cmis, new JObj(), "safety item"); link.SetLabel(it, "Basaultus: who may", new Color(0.15f, 0.6f, 0.3f));
            link.AddComponent(s, m.sub, J("ItemsRoot", Ref(s)), "safety submenu"); link.AddComponent(s, root, J("Item", Ref(it)), "safety root item");
            if (m.allow != null)
            {
                string who = m.Item(s, "Others can control me", ResoOrange); m.Toggle(who, m.allow, "others can control me");
                m.Set(who, m.menuLock, false, "and his menu unlocks");
            }
            if (m.tow != null) m.Toggle(m.Item(s, "Others can tow me", ResoOrange), m.tow, "others can tow me");
        }

        // a Restrainite space of its own whose restrictions follow one switch (value < 0 = on/off, else the reduced amount while on)
        static void ResoRestrainiteSpace(ResoMenu m, string what, string on, params (string name, float value)[] restrictions)
        {
            var link = m.link; if (on == null) return;
            string space = link.ResolveType("DynamicVariableSpace"), dynBool = link.ResolveType("DynamicValueVariable", "bool"), dynFloat = link.ResolveType("DynamicValueVariable", "float"), dynString = link.ResolveType("DynamicValueVariable", "string");
            string dynUser = link.ResolveType("DynamicReferenceVariable", "[FrooxEngine]FrooxEngine.User"), assigner = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner"), gate = link.ResolveType("BooleanValueDriver", "float");
            if (space == null || dynBool == null || dynUser == null || assigner == null) return;
            JObj S(string v) => J("$type", "string", "value", v); string slot = link.AddSlot(m.sys, "Restrainite " + what); link.AddComponent(slot, space, J("SpaceName", S("Restrainite")), $"Restrainite space ({what})");
            string userRef = link.MemberId(link.AddComponent(slot, dynUser, J("VariableName", S("Restrainite/Target User")), $"Restrainite target user ({what})"), "Reference");
            string asg = userRef == null ? null : link.AddComponent(slot, assigner, J("References", J("$type", "list", "elements", new List<object> { Ref(userRef) })), $"Restrainite wearer ({what})");
            if (asg != null) link.Op(J("$type", "updateComponent", "data", J("id", asg, "members", J("AssignMode", J("$type", "enum", "value", "Whitelist", "enumType", "[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner+Mode")))), $"Restrainite wearer mode ({what})");
            string password = EditorPrefs.GetString(RestrainitePasswordPref, ""); if (password.Length > 0 && dynString != null) link.AddComponent(slot, dynString, J("VariableName", S("Restrainite/Password"), "Value", S(password)), $"Restrainite password ({what})");
            foreach (var (name, value) in restrictions)
            {
                if (value < 0f) { m.Copy(on, link.MemberId(link.AddComponent(slot, dynBool, J("VariableName", S("Restrainite/" + name), "Value", RB(false)), $"Restrainite {name} ({what})"), "Value"), $"{what}: {name}"); continue; }
                if (dynFloat == null || gate == null) continue;
                string v = link.AddComponent(slot, dynFloat, J("VariableName", S("Restrainite/" + name), "Value", RF(1f)), $"Restrainite {name} ({what})");
                string d = link.AddComponent(m.state, gate, J("TargetField", Ref(link.MemberId(v, "Value")), "TrueValue", RF(value), "FalseValue", RF(1f)), $"{what}: {name}"); m.Copy(on, link.MemberId(d, "State"), $"{what}: {name} on");
            }
        }
    }
}
