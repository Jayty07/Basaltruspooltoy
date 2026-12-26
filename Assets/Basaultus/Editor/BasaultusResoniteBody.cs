// Basaultus pooltoy -> Resonite: how his body behaves when others touch it and when he wears it.
//
// Squish:       skin that gives way wherever a hand, head or body presses. Spots spread over the whole body (BasaultusSquishBoneData.cs) each get a
//               bone that lies flat under the skin like a lever: pressing pushes its end in, the skin round it follows, and it springs back with a
//               wobble. (A Dynamic Bone keeps its length, so a bone pointing out of the skin couldn't be pressed in at all.) The same levers make
//               all of him wobble as he moves, so VRChat's muscle bones aren't built here.
// Visible hands: his own hands count as where you see them, for his own squish and for everyone else's dynamic bones.
// Arm reach:    his arms are longer than the wearer's. The hands' poses are stretched away from the shoulders by just that much, so the dragon's
//               arms are straight when the wearer's are.
// Arm binder:   a second set of arm bones stands ready in the binder pose (BasaultusGirdle.cs). While the binder is on every mesh on the arms hangs
//               on those, so nothing can pull the sleeve out of shape; his real hands stay behind his back and only nudge the whole of it.
// Vinyl voice:  his voice is swapped for squeaks that follow how loud he speaks.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string SquishPrefix = Prefix + "Squish_";
        const float SquishEarly = 1f;           // cm his skin gives way before the hand quite touches

        // ============================================================================================ squish bones (Build for Resonite)
        static int BuildSquishBones(Transform root, SkinnedMeshRenderer body, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            if (body == null || body.sharedMesh == null) return 0;
            EnsureBodyMeshCopy(body);
            var mesh = body.sharedMesh; var bw = mesh.boneWeights; var verts = mesh.vertices; int nv = verts.Length;
            if (bw == null || bw.Length != nv) { Debug.LogWarning("[Basaultus] Squish skipped: the body mesh has no bone weights."); return 0; }
            var bones = body.bones.ToList(); var bind = mesh.bindposes.ToList(); var bt = body.transform;
            Vector3 P(Vector3 cm) => bt.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, cm));
            Vector3 D(Vector3 cm) => bt.InverseTransformDirection(ModelDir(right, up, fwd, xs, cm)).normalized;
            float unit = bt.InverseTransformVector(ModelVec(right, up, fwd, s, xs, Vector3.up)).magnitude;      // one cm of the model
            Vector3 origin = P(Vector3.zero), side = D(Vector3.right);

            // what is fixed on the skin holds it still: handles, valve, pump, horns, the mouth ring, the tail's base and the edge of each limb cap
            var hold = new List<(Vector3 a, Vector3 b, float inner, float outer)>();
            foreach (var h in HandleSurfaces) { var d = h.along.normalized * (h.length * 0.5f + h.padHalfLength); hold.Add((P(h.pos - d), P(h.pos + d), 6f, 22f)); }
            hold.Add((P(ValvePos), P(ValvePos), 6f, 15f)); hold.Add((P(PumpBackBase), P(PumpBackBase), 9f, 22f)); hold.Add((P(MouthPos), P(MouthPos), 11f, 20f));
            foreach (var pc in InflatedPieces) { var b = P(pc.path[pc.baseIndex]); hold.Add((b, b, pc.radius[pc.baseIndex] + 2f, pc.radius[pc.baseIndex] + 11f)); }
            if (FindDeep(root, "spine.006") is Transform tail && tail != null) { var b = bt.InverseTransformPoint(tail.position); hold.Add((b, b, 24f, 40f)); }
            var caps = LimbPortals.Select(p => (c: P(p.centre), n: D(p.normal), r: p.radius * 1.3f * unit)).ToArray();
            float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
            float Free(Vector3 v)
            {
                float f = 1f;
                foreach (var (a, b, inner, outer) in hold)
                {
                    var ab = b - a; float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(v - a, ab) / ab.sqrMagnitude) : 0f;
                    f = Mathf.Min(f, Smooth(inner, outer, Vector3.Distance(v, a + ab * t) / unit)); if (f <= 0f) return 0f;
                }
                foreach (var (c, n, r) in caps) if ((v - c).sqrMagnitude < r * r) f = Mathf.Min(f, 0.3f + 0.7f * Smooth(2f, 12f, Mathf.Abs(Vector3.Dot(v - c, n)) / unit));
                return f;
            }
            // Bones that never turn by themselves (pelvis, heels, palms, the pecs: they wobble with the levers here) count as the bone they sit on. A lever
            // on a bone moves the skin exactly as that bone does, until it's pressed
            var family = new int[bones.Count];
            for (int i = 0; i < family.Length; i++)
            {
                var t = bones[i]; while (t != null && t.parent != null && (t.name.StartsWith(Prefix) || SitsStill.Any(t.name.StartsWith))) t = t.parent;
                int k = bones.IndexOf(t); family[i] = k < 0 ? i : k;
            }
            var near = new List<(int spot, float f)>[nv]; var spotBone = new int[SquishSpots.Length]; var spotLever = new int[SquishSpots.Length]; int made = 0; var holders = new Dictionary<Transform, Transform>();
            (int i, float w)[] Weights(BoneWeight b) => new[] { (b.boneIndex0, b.weight0), (b.boneIndex1, b.weight1), (b.boneIndex2, b.weight2), (b.boneIndex3, b.weight3) };
            Transform Node(string name, Transform under, Vector3 p, Quaternion r)
            {
                var t = new GameObject(name).transform; Undo.RegisterCreatedObjectUndo(t.gameObject, "Squish bone");
                t.SetParent(under, false); t.localPosition = p; t.localRotation = r; t.localScale = Vector3.one; return t;
            }
            for (int j = 0; j < SquishSpots.Length; j++)
            {
                var m = SquishSpots[j]; var at = P(m.at); if (Free(at) < 0.3f) continue;
                Vector3 n = D(m.normal), tipM = at - n * ((m.ball - SquishEarly) * unit), rootM = tipM - D(m.along) * (m.lever * unit);
                float R = m.reach * unit, sign = Mathf.Abs(m.at.x) < 1f ? 0f : Mathf.Sign(m.at.x), all = 0f; var share = new Dictionary<int, float>();
                for (int v = 0; v < nv; v++)
                {
                    float d2 = (verts[v] - at).sqrMagnitude; if (d2 >= R * R) continue;
                    if (sign != 0f && Vector3.Dot(verts[v] - origin, side) * sign < -2f * unit) continue;                     // never the other leg
                    float f = 1f - d2 / (R * R); f *= f * (1f - Smooth(1.5f, 2.6f, Vector3.Dot(at - verts[v], n) / (m.ball * unit)));   // nor the limb's far side
                    if (f <= 0.004f) continue;
                    (near[v] ?? (near[v] = new List<(int, float)>())).Add((j, f)); all += f * f;
                    foreach (var (i, w) in Weights(bw[v])) if (w > 0f) { share.TryGetValue(family[i], out var x); share[family[i]] = x + w * f * f; }
                }
                // its lever sits on the bone the skin there hangs on most
                int pi = -1; foreach (var kv in share) if (bones[kv.Key] != null && !IsTailBone(bones[kv.Key].name) && (pi < 0 || kv.Value > share[pi])) pi = kv.Key;
                spotBone[j] = pi; if (pi < 0) continue;
                var parent = bones[pi]; Vector3 rl = bind[pi].MultiplyPoint3x4(rootM), tl = bind[pi].MultiplyPoint3x4(tipM); var lr = Quaternion.FromToRotation(Vector3.up, (tl - rl).normalized);
                if (!holders.TryGetValue(parent, out var holder)) holder = holders[parent] = Node(Prefix + "SquishOn_" + parent.name, parent, Vector3.zero, Quaternion.identity);
                var jb = Node(SquishPrefix + m.name, holder, rl, lr); Node(SquishPrefix + m.name + "_Tip", jb, Quaternion.Inverse(lr) * (tl - rl), Quaternion.identity);
                spotLever[j] = bones.Count; bones.Add(jb); bind.Add(Matrix4x4.TRS(rl, lr, Vector3.one).inverse * bind[pi]); made++;
            }
            if (made == 0) return 0;

            for (int v = 0; v < nv; v++)
            {
                if (near[v] == null) continue;
                float free = Free(verts[v]); if (free <= 0f) continue;
                var list = new List<(int bone, float w, int family)>();
                foreach (var fam in Weights(bw[v]).Where(x => x.w > 0f).GroupBy(x => family[x.i]))
                {
                    // Only what hangs on a lever's own bone goes over to it, so his skin bends at the joints exactly as before. The two nearest spots
                    // on that bone share it; a third fades out before a new one takes its place, so no edge shows.
                    float own = fam.Sum(x => x.w); var on = near[v].Where(x => spotBone[x.spot] == fam.Key).OrderByDescending(x => x.f).ToList(); float left = 1f;
                    if (on.Count > 0)
                    {
                        float third = on.Count > 2 ? on[2].f : 0f, a = on[0].f - third, b = on.Count > 1 ? on[1].f - third : 0f, sum = a * a + b * b, take = Smooth(0f, 0.55f, on.Sum(x => x.f)) * free;
                        if (sum > 1e-9f) { left = 1f - take; list.Add((spotLever[on[0].spot], own * take * a * a / sum, fam.Key)); if (b > 0f) list.Add((spotLever[on[1].spot], own * take * b * b / sum, fam.Key)); }
                    }
                    if (left > 1e-4f) list.Add((fam.Key, own * left, fam.Key));
                }
                // four bones per corner: the least of them joins another one on the same bone if there is one
                while (list.Count > 4)
                {
                    int least = 0; for (int i = 1; i < list.Count; i++) if (list[i].w < list[least].w) least = i;
                    int into = -1; for (int i = 0; i < list.Count; i++) if (i != least && list[i].family == list[least].family && (into < 0 || list[i].w > list[into].w)) into = i;
                    if (into >= 0) list[into] = (list[into].bone, list[into].w + list[least].w, list[into].family);
                    list.RemoveAt(least);
                }
                var top = list.OrderByDescending(x => x.w).ToList(); float total = top.Sum(x => x.w); while (top.Count < 4) top.Add((0, 0f, 0));
                bw[v] = new BoneWeight { boneIndex0 = top[0].bone, weight0 = top[0].w / total, boneIndex1 = top[1].bone, weight1 = top[1].w / total,
                                         boneIndex2 = top[2].bone, weight2 = top[2].w / total, boneIndex3 = top[3].bone, weight3 = top[3].w / total };
            }
            mesh.boneWeights = bw; mesh.bindposes = bind.ToArray(); EditorUtility.SetDirty(mesh);
            Undo.RecordObject(body, "Squish bones"); body.bones = bones.ToArray();
            return made;
        }
        static readonly string[] SitsStill = { "breast", "pelvis", "heel", "palm" };
        static bool IsTailBone(string n) => n.StartsWith("spine.0") && int.TryParse(n.Substring(6), out int k) && k >= 6 && k <= 16;

        static BoneFeel SquishFeel(SquishSpot p) => new BoneFeel
        {
            // his big round parts wobble with every step and turn, head and feet hardly (the face is printed on there).
            // Whole degrees, so that spots that give way alike share one switch in the menu
            hz = SquishFirm(p) ? 3.2f : 2.4f, damping = SquishFirm(p) ? 0.2f : 0.1f, carry = SquishFirm(p) ? 0.85f : 0.3f, swing = Mathf.Round(2f * Mathf.Asin(Mathf.Clamp01(0.5f * p.dent / p.lever)) * Mathf.Rad2Deg), ball = p.ball / p.lever, what = SquishFirm(p) ? "squish, head and feet" : "squish",
        };
        static bool SquishFirm(SquishSpot p) => p.bone.StartsWith("foot") || p.bone == "spine.004" || p.bone == "spine.005" || p.bone == "spine.017";

        // ============================================================================================ wiring
        // position / rotation / scale / active fields of a slot
        static (string pos, string rot, string scl) SlotFields(ResoLink link, string slot)
        {
            var d = Get(link.Send(J("$type", "getSlot", "slotId", slot, "depth", 0, "includeComponentData", false)), "data");
            return (Str(Get(d, "position"), "id"), Str(Get(d, "rotation"), "id"), Str(Get(d, "scale"), "id"));
        }
        static JObj RQ(Quaternion q) => J("$type", "floatQ", "value", J("x", q.x, "y", q.y, "z", q.z, "w", q.w));

        partial class ResoMenu
        {
            public RNode[] hands = new RNode[2];                                    // the poses his hands follow: left, right
            public string vinylVoice;

            public string Slot(string parent, string name, Vector3 pos, Quaternion rot, Vector3 scl)
            {
                string id = link.NewId("slot");
                link.Op(J("$type", "addSlot", "data", J("id", id, "parent", Ref(parent), "name", J("$type", "string", "value", name), "position", RF3(pos), "rotation", RQ(rot), "scale", RF3(scl))), "slot " + name);
                return id;
            }
            // a slot that goes wherever another one is
            public string Follow(string slot, string source, string what)
            {
                string type = link.ResolveType("CopyGlobalTransform"); var (p, r, _) = SlotFields(link, slot);
                return type == null || p == null || r == null ? null : link.AddComponent(slot, type, J("Source", Ref(source), "_posDrive", Ref(p), "_rotDrive", Ref(r)), what);
            }
            public bool Copy(string type, string from, string to, string what)
            {
                string t = link.ResolveType("ValueCopy", type); if (t == null || from == null || to == null) { RLog($"  {what}: skipped"); return false; }
                return link.AddComponent(state, t, J("Source", Ref(from), "Target", Ref(to)), what) != null;
            }
        }

        // Basaultus > Jiggle > Squish: how far the skin gives way
        static void ResoSquish(ResoMenu m, string menu)
        {
            var link = m.link; var groups = madeChains.Where(c => c.feel.what.StartsWith("squish")).GroupBy(c => c.feel.swing).ToList(); if (groups.Count == 0) { RLog("squish: no spots on the avatar (Build for Resonite again)"); return; }
            var sets = new[] { ("Squish: firm", 0.6f, ResoGrey), ("Squish: normal", 1f, ResoOrange), ("Squish: very soft", 1.5f, ResoOrange), ("Squish: off", 0f, ResoDark) };
            var items = sets.Select(x => m.Item(menu, x.Item1, x.Item3)).ToList(); int n = 0;
            foreach (var g in groups)
            {
                float S(float k) { var f = g.First().feel; f.swing *= k; return f.Stiffness; }
                string field = m.Float($"Squish {g.Key} degrees", S(1f)); if (field == null) continue;
                foreach (var (id, _) in g) if (link.MemberId(id, "Stiffness") is string t && m.Copy("float", field, t, "squish depth")) n++;
                for (int i = 0; i < sets.Length; i++) link.AddComponent(items[i], m.setFloat, J("TargetValue", Ref(field), "SetValue", RF(S(sets[i].Item2))), $"{sets[i].Item1} ({g.Key} degrees)");
            }
            RLog($"squish: {n} spots give way under a touch");
        }

        // the skin stands further out when he's full of air: what a hand bumps into grows along
        static void ResoSquishAir(ResoMenu m, SkinnedMeshRenderer body, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Transform root)
        {
            var link = m.link; if (m.airShown == null || body == null || body.sharedMesh == null) return;
            var mesh = body.sharedMesh; var verts = mesh.vertices; int full = mesh.GetBlendShapeIndex("MuscleInflate"), flat = mesh.GetBlendShapeIndex("Flat"); if (full < 0) return;
            var dFull = new Vector3[verts.Length]; var dFlat = new Vector3[verts.Length]; mesh.GetBlendShapeFrameVertices(full, 0, dFull, null, null); if (flat >= 0) mesh.GetBlendShapeFrameVertices(flat, 0, dFlat, null, null);
            var bt = body.transform; float unit = bt.InverseTransformVector(ModelVec(right, up, fwd, s, xs, Vector3.up)).magnitude; int n = 0;
            foreach (var p in SquishSpots)
            {
                var node = m.find(SquishPrefix + p.name); if (node == null || node.children.Count == 0) continue;
                string radius = link.MemberId(madeSquish.TryGetValue(p.name, out var id) ? id : null, "BaseBoneRadius"); if (radius == null) continue;
                Vector3 at = bt.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, p.at)), nrm = bt.InverseTransformDirection(ModelDir(right, up, fwd, xs, p.normal)).normalized;
                int near = 0; float best = float.MaxValue; for (int v = 0; v < verts.Length; v++) { float d = (verts[v] - at).sqrMagnitude; if (d < best) { best = d; near = v; } }
                float cm = node.children[0].pos.magnitude / p.lever, r0 = p.ball * cm; float Out(Vector3 d) => Vector3.Dot(d, nrm) / unit * cm;
                m.Gradient("float", m.airShown, radius, "squish " + p.name + " follows the air", (-1f, RF(Mathf.Max(r0 * 0.4f, r0 + Out(dFlat[near])))), (0f, RF(r0)), (1f, RF(Mathf.Max(r0, r0 + Out(dFull[near]))))); n++;
            }
            RLog($"squish: {n} spots grow with the air");
        }

        // his own hands, as seen: big soft balls in palm and fingers instead of Resonite's small ones round the controllers
        static void ResoHandTouch(ResoMenu m, Animator anim, float s)
        {
            var link = m.link; string players = link.ResolveType("DynamicBonePlayerColliders"), ball = link.ResolveType("DynamicBoneSphereCollider"); if (players == null || ball == null) return;
            var list = new List<object>();
            foreach (var (hb, tip) in new[] { (HumanBodyBones.LeftHand, "f_middle.03.L"), (HumanBodyBones.RightHand, "f_middle.03.L.001") })
            {
                var h = HumanBone(anim, hb); var hn = h != null ? m.find(h.name) : null; var f = FindDeep(anim.transform, tip); if (hn == null || f == null) continue;
                var end = h.InverseTransformPoint(f.position); float cm = h.InverseTransformVector(Vector3.up * (0.01f * s)).magnitude;
                foreach (var (at, r) in new[] { (0.62f, 8f), (1f, 7f) })
                {
                    string slot = m.Slot(hn.id, Prefix + "HandTouch", end * at, Quaternion.identity, Vector3.one), c = link.AddComponent(slot, ball, J("Radius", RF(r * cm)), "hand touches"); if (c != null) list.Add(Ref(c));
                    if (m.binder != null) m.CopyInverted(m.binder, link.SlotActiveId(slot), "no touching from inside the binder");
                }
            }
            if (list.Count == 4) link.AddComponent(m.sys, players, J("DisableDefaultLeftHandColliders", RB(true), "DisableDefaultRightHandColliders", RB(true), "Colliders", J("$type", "list", "elements", list)), "his hands touch where you see them");
        }

        // ============================================================================================ arm reach
        const string WearerHeightPref = "Basaultus.WearerHeight";                   // metres
        const float ResoHeightCompensation = 0.925f;                                // Resonite's own 0.95 leaves his legs bent all the time
        // The wearer's proportions, as shares of their height (Winter, Biomechanics and Motor Control of Human Movement): eyes above and in front of the
        // shoulder joints, middle of the shoulders to a wrist held out sideways, shoulder to wrist.
        const float EyeAboveShoulder = 0.132f, EyeBeforeShoulder = 0.055f, HalfSpan = 0.427f, ArmLength = 0.33f;

        static void ResoReach(ResoMenu m, VRCAvatarDescriptor desc, Animator anim, Vector3 up, Vector3 fwd)
        {
            var link = m.link; string ik = null; void Find(RNode n) { foreach (var c in n.comps) if (c.type.EndsWith("VRIKAvatar")) ik = c.id; foreach (var ch in n.children) Find(ch); } Find(m.av);
            if (ik == null) { RLog("arm reach: no VRIKAvatar on the avatar (Resonite's avatar setup didn't run)"); return; }
            link.Op(J("$type", "updateComponent", "data", J("id", ik, "members", J("HeightCompensation", RF(ResoHeightCompensation)))), "legs can straighten (height compensation)");
            float tall = Get(link.Component(ik), "members", "AvatarHeight", "value") is object hv ? Convert.ToSingle(hv, System.Globalization.CultureInfo.InvariantCulture) : 0f;
            string offset = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarPoseOffset"), install = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarPoseFilterInstaller");
            Transform B(HumanBodyBones b) => HumanBone(anim, b);
            var ua = new[] { B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.RightUpperArm) }; Transform fa = B(HumanBodyBones.LeftLowerArm), ha = B(HumanBodyBones.LeftHand);
            var chest = ua[0]?.parent?.parent; var cn = chest != null ? m.find(chest.name) : null; var root = desc.transform;
            if (offset == null || install == null || cn == null || fa == null || ha == null || ua[1] == null || m.hands.Any(h => h == null)) { RLog("arm reach: skipped (a type, a bone or a hand node is missing)"); return; }

            // lengths in the avatar's own units; one of them is this many metres of the wearer's room while worn
            float w = 1f / Mathf.Max(root.lossyScale.y, 1e-9f), height = Mathf.Clamp(EditorPrefs.GetFloat(WearerHeightPref, 1.80f), 1.2f, 2.3f);
            var eye = root.TransformPoint(desc.ViewPosition); if (tall <= 0f) tall = Vector3.Dot(eye - root.position, up) * w; float metre = height * ResoHeightCompensation / tall;
            var mid = (ua[0].position + ua[1].position) * 0.5f; float arm = (Vector3.Distance(ua[0].position, fa.position) + Vector3.Distance(fa.position, ha.position)) * w, span = Vector3.Distance(mid, ua[0].position) * w + arm;
            // the dragon's hand = its shoulders + stretch x (the wearer's hand - the wearer's shoulders). Slightly more than needed, so the elbows really straighten
            float sx = Mathf.Clamp(1.04f * span * metre / (HalfSpan * height), 1f, 1.9f), sy = Mathf.Clamp(1.04f * arm * metre / (ArmLength * height), 1f, 1.9f);
            var shoulders = new Vector3(0f, Vector3.Dot(eye - mid, up) * w - EyeAboveShoulder * height / metre, Vector3.Dot(eye - mid, fwd) * w - EyeBeforeShoulder * height / metre);
            // The filter only sees where the hand ends up, so what it adds is worked out from that: added = (1 - 1/stretch) x (hand - dragon's shoulders) - the
            // shift between the two pairs of shoulders. Each frame closes in on it by at least half.
            Vector3 Gain(float x, float y) => new Vector3(Mathf.Max(1f - 1f / x, 1e-4f), Mathf.Max(1f - 1f / y, 1e-4f), Mathf.Max(1f - 1f / y, 1e-4f));

            string c = m.Slot(cn.id, "BAS_Reach", chest.InverseTransformPoint(mid), Quaternion.Inverse(chest.rotation) * Quaternion.LookRotation(fwd, up), Vector3.one * (root.lossyScale.y / Mathf.Max(chest.lossyScale.y, 1e-9f)));
            string g = m.Slot(c, "Stretch", -shoulders, Quaternion.identity, Gain(sx, sy));
            string here = m.Slot(m.sys, "Reach shoulders", Vector3.zero, Quaternion.identity, Vector3.one), room = m.Slot(m.sys, "Reach room", Vector3.zero, Quaternion.identity, Vector3.one / metre);
            m.Follow(here, c, "where his shoulders are"); if (!m.Copy("float3", SlotFields(link, here).pos, SlotFields(link, room).pos, "reach is measured from there")) return;
            for (int i = 0; i < 2; i++)
            {
                string sd = i == 0 ? "left" : "right";
                string hand = m.Slot(c, sd + " hand", Vector3.zero, Quaternion.identity, Vector3.one), far = m.Slot(g, sd + " hand", Vector3.zero, Quaternion.identity, Vector3.one), add = m.Slot(room, sd + " hand", Vector3.zero, Quaternion.identity, Vector3.one);
                m.Follow(hand, m.hands[i].id, sd + " hand, seen from his shoulders"); m.Copy("float3", SlotFields(link, hand).pos, SlotFields(link, far).pos, sd + " hand, stretched"); m.Follow(add, far, sd + " hand: what to add");
                string f = link.AddComponent(m.hands[i].id, offset, new JObj(), sd + " arm reach"); string to = link.MemberId(f, "PositionOffset"); if (to == null) continue;
                m.Copy("float3", SlotFields(link, add).pos, to, sd + " arm reach");
                link.AddComponent(m.hands[i].id, install, J("Filter", Ref(f), "Priority", J("$type", "int", "value", 40)), sd + " arm reach installer");
            }
            string menu = m.Submenu(m.menu, "Arm reach", ResoOrange); var (gp, _, gs) = SlotFields(link, g);
            foreach (var (label, k, col) in new[] { ("Like my own arms", 0f, ResoGrey), ("As long as his arms", 1f, ResoOrange), ("Longer", 1.2f, ResoOrange), ("Much longer", 1.45f, ResoOrange) })
            {
                string it = m.Item(menu, label, col);
                link.AddComponent(it, m.setFloat3, J("TargetValue", Ref(gs), "SetValue", RF3(k == 0f ? Gain(1f, 1f) : Gain(sx * k, sy * k))), "reach " + label); link.AddComponent(it, m.setFloat3, J("TargetValue", Ref(gp), "SetValue", RF3(k == 0f ? Vector3.zero : -shoulders)), "reach shoulders " + label);
            }
            RLog($"arm reach: for a wearer of {height:0.00} m, hands go {sx:0.00} x as far sideways and {sy:0.00} x forward, up and down; shoulders {shoulders.y:0.#} up, {shoulders.z:0.#} ahead (his own {arm:0.#} long arms, {tall:0.#} to his eyes)");
        }

        // ============================================================================================ arm binder
        // his real hands may move inside a box behind his back; each shifts the whole binder a little
        static float BinderBox(RNode hipsNode, Transform hips, float s, float globalScale) => 0.3f * s / Mathf.Max(hips.lossyScale.y, 1e-9f) * globalScale;
        static void ResoStruggle(ResoMenu m, RNode hipsNode, (Vector3 pos, bool ok)[] rest)
        {
            var link = m.link; RNode k = m.find(Prefix + "Struggle"), a = m.find(Prefix + "StruggleL"), b = m.find(Prefix + "StruggleR"), hold = m.find(Prefix + "Girdle"), sway = m.find(Prefix + "Sway");
            if (k == null || a?.posId == null || b?.posId == null || hold == null) { RLog("arm binder: nothing for it to hang on in the avatar (Build for Resonite again)"); return; }
            if (rest.All(r => r.ok))
            {
                // with both hands in the middle of their boxes the binder sits exactly where it was modelled
                var off = k.rot * Vector3.Scale(k.scl, rest[0].pos - a.pos + rest[1].pos - b.pos);
                link.Op(J("$type", "updateSlot", "data", J("id", k.id, "position", RF3(k.pos - off))), "binder at rest");
                foreach (var (node, hand, sd) in new[] { (a, m.hands[0], "left"), (b, m.hands[1], "right") })
                {
                    string seen = m.Slot(hipsNode.id, sd + " hand struggles", Vector3.zero, Quaternion.identity, Vector3.one);
                    m.Follow(seen, hand.id, sd + " hand, seen from the hips"); m.Copy("float3", SlotFields(link, seen).pos, node.posId, sd + " hand tugs at the binder");
                }
            }
            string dbc = link.ResolveType("DynamicBoneChain");
            if (sway != null && dbc != null && sway.children.Count > 0 && hold.rotId != null && sway.rotId != null &&
                AddBoneChain(link, dbc, sway, new BoneFeel { hz = 1.6f, damping = 0.35f, swing = SwayDegrees, carry = 0.45f, grab = false, what = "binder" }, 0f))
                m.Copy("floatQ", sway.rotId, hold.rotId, "the binder sways");
        }

        // every mesh that uses a bone below his shoulders uses its twin in the binder pose while the binder is on
        static void ResoBinderBones(ResoMenu m, VRCAvatarDescriptor desc)
        {
            var link = m.link; if (m.binder == null) return;
            string pick = link.ResolveType("BooleanReferenceDriver", "[FrooxEngine]FrooxEngine.Slot"), many = link.ResolveType("ValueMultiDriver", "bool"); if (pick == null || many == null) return;
            var real = new Dictionary<string, RNode>(); var twin = new Dictionary<string, RNode>(); var names = new Dictionary<string, string>();
            void Walk(RNode n) { if (n.name != null) { names[n.id] = n.name; if (n.name.StartsWith(PosePrefix)) twin[n.name.Substring(PosePrefix.Length)] = n; else if (!real.ContainsKey(n.name)) real[n.name] = n; } foreach (var c in n.children) Walk(c); }
            Walk(m.av); if (twin.Count == 0) { RLog("arm binder: no second set of arm bones on the avatar (Build for Resonite again)"); return; }
            var states = new List<object>(); int meshes = 0; string slot = link.AddSlot(m.sys, "Binder bones");
            foreach (var smr in desc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var r = m.find(smr.name)?.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer")) ?? default; if (r.id == null || smr.sharedMesh == null) continue;
                var ub = smr.bones; var used = new HashSet<string>(); foreach (var w in smr.sharedMesh.boneWeights) foreach (var (i, x) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) }) if (x > 0f && i < ub.Length && ub[i] != null) used.Add(ub[i].name);
                if (!used.Any(twin.ContainsKey)) continue; int n = 0;
                if (!(Get(link.Component(r.id), "members", "Bones", "elements") is List<object> list)) { RLog($"  {smr.name}: no bone list"); continue; }
                foreach (var e in list)
                {
                    string to = Str(e, "targetId"), id = Str(e, "id"); if (to == null || id == null || !names.TryGetValue(to, out var name) || !used.Contains(name) || !twin.TryGetValue(name, out var pose)) continue;
                    string d = link.AddComponent(slot, pick, J("TargetReference", Ref(id), "FalseTarget", Ref(to), "TrueTarget", Ref(pose.id)), $"{smr.name}: {name}"), st = link.MemberId(d, "State"); if (st != null) { states.Add(Ref(st)); n++; }
                }
                if (n > 0) meshes++; else RLog($"  {smr.name}: its bones weren't recognised");
            }
            if (states.Count > 0 && link.MemberId(link.AddComponent(slot, many, J("Drives", J("$type", "list", "elements", states)), "binder switches the bones"), "Value") is string all) m.Copy(m.binder, all, "binder on -> binder pose");
            RLog($"arm binder: {states.Count} bones of {meshes} meshes switch over to the binder pose");
        }

        // parts that aren't skinned but fixed to an arm (caps, sword arms, padlocks): carried along the same way
        static void ResoBinderParts(ResoMenu m)
        {
            var link = m.link; string pick = link.ResolveType("BooleanReferenceDriver", "[FrooxEngine]FrooxEngine.Slot"); if (m.binder == null || pick == null) return; int n = 0;
            foreach (var p in LimbPortals.Where(p => !p.name.StartsWith("Leg")).Select(p => Prefix + "Portal" + p.name))
            {
                var node = m.find(p); var twin = node?.parent?.name != null ? m.find(PosePrefix + node.parent.name) : null; if (twin == null) continue;
                string a = m.Slot(node.parent.id, p + " place", node.pos, node.rot, node.scl), b = m.Slot(twin.id, p + " place in the binder", node.pos, node.rot, node.scl), f = m.Follow(node.id, a, p + " stays on its arm"); if (f == null) continue;
                string d = link.AddComponent(m.state, pick, J("TargetReference", Ref(link.MemberId(f, "Source")), "FalseTarget", Ref(a), "TrueTarget", Ref(b)), p + ": which arm"); m.Copy(m.binder, link.MemberId(d, "State"), p + " (binder)"); n++;
            }
            if (n > 0) RLog($"arm binder: {n} limb caps come along");
        }

        // ============================================================================================ vinyl voice
        static void ResoVinylVoice(ResoMenu m)
        {
            var link = m.link; RNode at = null; void Find(RNode n) { if (at == null && n.comps.Any(c => c.type.EndsWith("AvatarAudioOutputManager")) && n.comps.Any(c => c.type.EndsWith(".AudioOutput"))) at = n; foreach (var ch in n.children) Find(ch); } Find(m.av);
            string Of(string end) => at.comps.FirstOrDefault(c => c.type.EndsWith(end)).id;
            const string Voice = "[FrooxEngine]FrooxEngine.IWorldAudioDataSource";
            string pick = link.ResolveType("BooleanReferenceDriver", Voice), meterT = link.ResolveType("VolumeMeter"), mapT = link.ResolveType("LinearMapper1D"), playT = link.ResolveType("AudioClipPlayer"), outT = link.ResolveType("AudioOutput"), clipT = link.ResolveType("StaticAudioClip");
            string assignT = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarVoiceSourceAssigner"), file = Root + "/Sounds/voice_loop.wav";
            if (at == null || new[] { pick, meterT, mapT, playT, outT, clipT, assignT }.Any(t => t == null) || !System.IO.File.Exists(file)) { RLog("vinyl voice: skipped (" + (at == null ? "Resonite gave the avatar no voice output" : "a type or voice_loop.wav is missing") + ")"); return; }
            string source = link.MemberId(Of(".AudioOutput"), "Source"), assigner = at.comps.Where(c => c.type.EndsWith("AvatarVoiceSourceAssigner")).Select(c => c.id).FirstOrDefault(id => Str(Get(link.Component(id), "members", "TargetReference"), "targetId") == source);
            if (source == null || assigner == null) { RLog("vinyl voice: skipped (nothing hands his voice to the output)"); return; }

            string on = m.vinylVoice = m.Bool("Vinyl voice", false), slot = m.Slot(at.id, Prefix + "VinylVoice", Vector3.zero, Quaternion.identity, Vector3.one);
            // his real voice reaches the output only while it's off
            string d = link.AddComponent(slot, pick, J("TargetReference", Ref(source)), "voice or silence"), real = link.MemberId(d, "FalseTarget");
            link.Op(J("$type", "updateComponent", "data", J("id", assigner, "members", J("TargetReference", Ref(real)))), "his voice goes through the switch"); m.Copy(on, link.MemberId(d, "State"), "vinyl voice mutes the real one");
            // how loud he speaks -> how loud and high it squeaks
            string meter = link.AddComponent(slot, meterT, J("Smoothing", RF(0.55f), "Power", RF(1f)), "how loud he speaks"); link.AddComponent(slot, assignT, J("TargetReference", Ref(link.MemberId(meter, "Source"))), "listens to his voice");
            string clip = link.Clip(slot, clipT, System.IO.Path.GetFullPath(file)), player = link.AddComponent(slot, playT, J("Clip", Ref(clip), "playback", J("$type", "playback", "play", true, "loop", true, "position", 0f, "speed", 1f)), "squeaks, over and over");
            string squeak = link.AddComponent(slot, outT, J("Source", Ref(player), "Volume", RF(0f), "Spatialize", RB(true), "AudioTypeGroup", J("$type", "enum", "value", "Voice", "enumType", "[FrooxEngine]FrooxEngine.AudioTypeGroup")), "squeaks for everyone");
            string loud = m.loud = link.MemberId(meter, "Volume");
            foreach (var (field, from, to, a, b) in new[] { ("Volume", 0.006f, 0.09f, 0f, 1f), ("Pitch", 0.01f, 0.16f, 0.86f, 1.22f) })
                link.AddComponent(slot, mapT, J("Source", Ref(loud), "Target", Ref(link.MemberId(squeak, field)), "SourceMin", RF(from), "SourceMax", RF(to), "TargetMin", RF(a), "TargetMax", RF(b), "Clamp", RB(true)), "his voice sets the squeaks' " + field.ToLowerInvariant());
            m.Copy(on, link.MemberId(squeak, "Enabled"), "squeaks only while it's on"); m.Toggle(m.Item(m.drone ?? m.menu, "Vinyl Voice", ResoDark), on, "vinyl voice"); m.released.Add(on);
            RLog("vinyl voice: his voice drives the squeaks");
        }
    }
}
