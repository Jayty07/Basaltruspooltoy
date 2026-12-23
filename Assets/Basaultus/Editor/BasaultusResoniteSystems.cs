// Basaultus pooltoy -> Resonite: the systems beyond physics and inflation, added over ResoniteLink (see BasaultusResonite.cs).
//
// Drone:        Latex skin (swaps the body material's albedo + metallic maps between the vinyl and Null Drone latex textures,
//               imported straight from this project), Mouth ring (its hole and throat drawn as a dark opening; Resonite has no
//               stencil shaders), Drool (Dynamic Bone Chain strand).
// Restraints:   Arm binder and Ball mitts, put on from your Basaultus menu. While on, your Basaultus menu locks, and only
//               another player can take them off by touching (or clicking) a padlock. The binder holds your hands behind your
//               back with avatar pose filters on your hand nodes; the mitts shrink your fingers into the balls.
//               With the Restrainite mod installed (and allowed) by the wearer, being locked in also blocks switching avatar
//               and opening the dash, the mitts block grabbing, and the Full lockout toggle blocks the context menu too.
// Restriction:  Off / 25 / 50 / 75 / 100 %: pose filters on your hands keep them in a shrinking box around a rest pose beside
//               your hips and make them heavy (smoothed). Resonite gives avatars no way to slow your walking.
// Nose squeak:  boop the snout.
// Everything is checked against Resonite's own type definitions first and logged; anything missing is skipped.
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
        class ResoMenu
        {
            public ResoLink link; public RNode av; public Func<string, RNode> find; public string sys, state, menu;
            public string cmis, sub, setFloat, setBool, setFloat3, toggle, vfBool, vfFloat, copyBool, boolDriverBool, boolDriverFloat3;

            public string Item(string parent, string label, Color c)
            {
                string s = link.AddSlot(parent, label);
                string it = link.AddComponent(s, cmis, new JObj(), "item " + label);
                link.SetLabel(it, label, c);
                return s;
            }
            public string Submenu(string parent, string label, Color c)
            {
                string s = Item(parent, label, c);
                link.AddComponent(s, sub, J("ItemsRoot", Ref(s)), "submenu " + label);
                return s;
            }
            public string Bool(string label, bool value)
            {
                string c = link.AddComponent(state, vfBool, J("Value", J("$type", "bool", "value", value)), label + " value");
                return link.MemberId(c, "Value");
            }
            public string Float(string label, float value)
            {
                string c = link.AddComponent(state, vfFloat, J("Value", J("$type", "float", "value", value)), label + " value");
                return link.MemberId(c, "Value");
            }
            public void Copy(string from, string to, string what)
            {
                if (from == null || to == null) { RLog($"  {what}: missing field, skipped"); return; }
                link.AddComponent(state, copyBool, J("Source", Ref(from), "Target", Ref(to)), what);
            }
            // drives a bool field to the opposite of `from`
            public void CopyInverted(string from, string to, string what)
            {
                if (from == null || to == null || boolDriverBool == null) { RLog($"  {what}: missing field, skipped"); return; }
                string d = link.AddComponent(state, boolDriverBool, J("TargetField", Ref(to), "FalseValue", J("$type", "bool", "value", true), "TrueValue", J("$type", "bool", "value", false)), what);
                Copy(from, link.MemberId(d, "State"), what + " (state)");
            }
        }

        static readonly Color ResoGrey = new Color(0.35f, 0.35f, 0.38f), ResoOrange = new Color(0.94f, 0.41f, 0.06f), ResoDark = new Color(0.1f, 0.1f, 0.11f);

        static void BuildResoniteExtras(ResoMenu m, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var link = m.link;
            m.setBool = link.ResolveType("ButtonValueSet", "bool");
            m.setFloat3 = link.ResolveType("ButtonValueSet", "float3");
            m.boolDriverBool = link.ResolveType("BooleanValueDriver", "bool");
            m.boolDriverFloat3 = link.ResolveType("BooleanValueDriver", "float3");

            var anim = desc.GetComponent<Animator>();
            Frame(anim, desc.transform, out var fwd, out var up, out var s);
            var right = Vector3.Cross(up, fwd).normalized;
            float xs = ModelXSign(desc.transform, right);

            Progress("limb portals", 0.72f);
            try { ResoPortals(m, desc, body, o); } catch (Exception e) { RLog("limb portals FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("drone", 0.75f);
            try { ResoDrone(m, desc, body, o); } catch (Exception e) { RLog("drone FAILED: " + e.Message); }
            Progress("restraints and restriction", 0.85f);
            try { ResoRestraints(m, desc, anim, o, right, up, fwd, s, xs); } catch (Exception e) { RLog("restraints FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("nose squeak", 0.95f);
            try { ResoNose(m, desc, anim, up, fwd, s); } catch (Exception e) { RLog("nose squeak FAILED: " + e.Message); }
        }

        // ============================================================================================ limb portals
        // Resonite has no custom shaders, but it has a slicing material: the body (and horns / spikes) get a PBS_SliceMetallic
        // copy of their material, and a GenericSlicer on a slot riding each upper arm / thigh at the cut drives one of its slice
        // planes. Off, the plane sits far down the limb so nothing is cut.
        static void ResoPortals(ResoMenu m, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var link = m.link;
            var rings = LimbPortals.Select(p => (p, node: m.find(Prefix + "Portal" + p.name), go: desc.transform.Find(Prefix + "Portal" + p.name))).Where(x => x.node != null && x.go != null).ToList();
            if (rings.Count == 0) { RLog("limb portals: no rings in the avatar (tick 'Limb portals' and Build for Resonite again)"); return; }
            string sliceType = link.ResolveRaw("[FrooxEngine]FrooxEngine.PBS_SliceMetallic"), slicerType = link.ResolveRaw("[FrooxEngine]FrooxEngine.GenericSlicer");
            string drv3 = m.boolDriverFloat3;
            if (sliceType == null || slicerType == null) return;

            // persistent home for the slicing materials (re-runs keep and reuse them)
            var matHome = m.av.children.FirstOrDefault(c => c.name == "BAS_ResoniteMaterials");
            string home = matHome != null ? matHome.id : link.AddSlot(m.av.id, "BAS_ResoniteMaterials");

            // the slicing copy of a renderer's first material (or the one it already has)
            string SliceMaterial(string rendererSlot, string what)
            {
                var n = rendererSlot != null ? m.find(rendererSlot) : null;
                var r = n?.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer")) ?? default;
                if (r.id == null) { RLog($"  {what}: no renderer"); return null; }
                var rd = link.Component(r.id);
                var mats = Get(rd, "members", "Materials", "elements") as List<object>;
                string cur = mats != null && mats.Count > 0 ? Str(mats[0], "targetId") : null;
                if (cur == null) { RLog($"  {what}: no material"); return null; }
                var curData = link.Component(cur);
                if ((Str(curData, "componentType") ?? "").Contains("PBS_Slice")) { RLog($"  {what}: already slicing ({cur}), reused"); return cur; }
                var def = link.Def(sliceType);
                var mem = new JObj();
                foreach (var name in new[] { "AlbedoColor", "AlbedoTexture", "NormalMap", "NormalScale", "MetallicMap", "Metallic", "Smoothness", "OcclusionMap",
                                             "EmissiveColor", "EmissiveMap", "TextureScale", "TextureOffset" })
                {
                    if (!def.HasMember(name) || !(Get(curData, "members", name) is Dictionary<string, object> f)) continue;
                    var copy = new Dictionary<string, object>(f); copy.Remove("id");
                    mem.Set(name, copy);
                }
                var slicers = new List<object>();
                for (int i = 0; i < LimbPortals.Length; i++)
                    slicers.Add(J("$type", "syncObject", "members", J("Position", J("$type", "float3", "value", J("x", 0f, "y", -100000f, "z", 0f)),
                                                                     "Normal", J("$type", "float3", "value", J("x", 0f, "y", -1f, "z", 0f)))));
                mem.Set("Slicers", J("$type", "list", "elements", slicers));
                // the cut edge hides under the steel end plate: dark, no glow
                if (def.HasMember("EdgeEmissiveColor")) mem.Set("EdgeEmissiveColor", J("$type", "colorX", "value", J("r", 0f, "g", 0f, "b", 0f, "a", 1f, "profile", "sRGB")));
                if (def.HasMember("EdgeColor")) mem.Set("EdgeColor", J("$type", "colorX", "value", J("r", 0.2f, "g", 0.2f, "b", 0.22f, "a", 1f, "profile", "sRGB")));
                string sm = link.AddComponent(home, sliceType, mem, what + " slicing material");
                if (sm == null) return null;
                var els = new List<object>();
                for (int i = 0; i < mats.Count; i++) els.Add(Ref(i == 0 ? sm : Str(mats[i], "targetId")));
                link.Op(J("$type", "updateComponent", "data", J("id", r.id, "members", J("Materials", J("$type", "list", "elements", els)))), what + " uses the slicing material");
                return sm;
            }
            var sliced = new List<string>();
            foreach (var (slot, what) in new[] { (body != null ? body.gameObject.name : null, "body"), (Prefix + "HornsSpikes", "horns & spikes") })
            {
                string sm = SliceMaterial(slot, what);
                if (sm != null) sliced.Add(sm);
            }
            if (sliced.Count == 0) return;
            // the slice planes' field ids, per material
            var planes = sliced.Select(id => Get(link.Component(id), "members", "Slicers", "elements") as List<object> ?? new List<object>()).ToList();

            string pmenu = m.Submenu(m.menu, "Limb portals", new Color(0.52f, 0.53f, 0.57f));
            var limbOn = new Dictionary<string, string>();
            foreach (var (p, node, go) in rings)
            {
                int i = Array.IndexOf(LimbPortals, p);
                var ringSmr = go.GetComponent<SkinnedMeshRenderer>();
                var rc = node.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer"));
                string boneSlot = rc.id != null ? Str((Get(link.Component(rc.id), "members", "Bones", "elements") as List<object>)?.FirstOrDefault(), "targetId") : null;
                if (ringSmr == null || ringSmr.sharedMesh == null || boneSlot == null) { RLog($"  portal {p.name}: ring or bone missing"); continue; }
                // the cut in the bone's own space (from the ring mesh's bind pose: valid whatever pose the scene is in now)
                var root = desc.transform; var anim = desc.GetComponent<Animator>();
                Frame(anim, root, out var fwd, out var up, out var s);
                var right = Vector3.Cross(up, fwd).normalized; float xs = ModelXSign(root, right);
                var bp = ringSmr.sharedMesh.bindposes[0];
                var c = bp.MultiplyPoint3x4(go.transform.InverseTransformPoint(ModelPoint(root, right, up, fwd, s, xs, p.centre)));
                var n = bp.MultiplyVector(go.transform.InverseTransformDirection(ModelDir(right, up, fwd, xs, p.normal))).normalized;
                float boneScale = bp.MultiplyVector(go.transform.InverseTransformVector(up)).magnitude / Mathf.Max(up.magnitude, 1e-6f);   // bone units per metre
                var far = c + n * (1000f * boneScale);
                var ns = o.resonitePortalFlip ? -n : n;
                var q = Quaternion.FromToRotation(Vector3.up, ns);
                string sl = link.NewId("slicer");
                link.Op(J("$type", "addSlot", "data", J("id", sl, "parent", Ref(boneSlot), "name", J("$type", "string", "value", "BAS_Slicer" + p.name),
                    "position", J("$type", "float3", "value", J("x", far.x, "y", far.y, "z", far.z)),
                    "rotation", J("$type", "floatQ", "value", J("x", q.x, "y", q.y, "z", q.z, "w", q.w)))), "portal slicer " + p.name);
                var drives = new List<object>();
                foreach (var pl in planes)
                {
                    if (i >= pl.Count) continue;
                    string pos = Str(Get(pl[i], "members", "Position"), "id"), nor = Str(Get(pl[i], "members", "Normal"), "id");
                    if (pos != null && nor != null) drives.Add(J("$type", "syncObject", "members", J("Position", Ref(pos), "Normal", Ref(nor))));
                }
                link.AddComponent(sl, slicerType, J("Targets", J("$type", "list", "elements", drives)), $"portal {p.name} slices {drives.Count} materials");
                string on = m.Bool("Portal " + p.name, false);
                limbOn[p.name] = on;
                // on: the plane at the cut; off: far down the limb
                string posField = Str(Get(Get(link.Send(J("$type", "getSlot", "slotId", sl, "depth", 0, "includeComponentData", false)), "data"), "position"), "id");
                if (drv3 != null && posField != null)
                {
                    string d = link.AddComponent(m.state, drv3, J("TargetField", Ref(posField),
                        "FalseValue", J("$type", "float3", "value", J("x", far.x, "y", far.y, "z", far.z)),
                        "TrueValue", J("$type", "float3", "value", J("x", c.x, "y", c.y, "z", c.z))), $"portal {p.name} moves its cut");
                    m.Copy(on, link.MemberId(d, "State"), $"portal {p.name} toggle -> cut");
                }
                m.Copy(on, node.activeId, $"portal {p.name} toggle -> ring");
                string it = m.Item(pmenu, PortalLabel(p.name), new Color(0.52f, 0.53f, 0.57f));
                link.AddComponent(it, m.toggle, J("TargetValue", Ref(on)), "toggle portal " + p.name);
            }

            // robot sword legs / arms: on sets both clamps on and shows the robot limbs; off takes all three off
            foreach (var (slot, label, pair) in new[] { (Prefix + "RobotLegs", "Robot sword legs", new[] { "LegL", "LegR" }), (Prefix + "RobotArms", "Robot sword arms", new[] { "ArmL", "ArmR" }) })
            {
                var rn = m.find(slot);
                if (rn == null) { RLog($"{label}: not in the avatar (tick it and Build for Resonite again)"); continue; }
                string rb = m.Bool(label, false);
                m.Copy(rb, rn.activeId, label + " shows");
                foreach (var (suffix, val) in new[] { (" on", true), (" off", false) })
                {
                    string it = m.Item(pmenu, label + suffix, val ? ResoOrange : ResoGrey);
                    link.AddComponent(it, m.setBool, J("TargetValue", Ref(rb), "SetValue", J("$type", "bool", "value", val)), label + suffix);
                    foreach (var l in pair)
                        if (limbOn.TryGetValue(l, out var f))
                            link.AddComponent(it, m.setBool, J("TargetValue", Ref(f), "SetValue", J("$type", "bool", "value", val)), $"{label}{suffix}: {l} clamp");
                }
            }
        }

        // ============================================================================================ drone
        static void ResoDrone(ResoMenu m, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var link = m.link;
            string drone = m.Submenu(m.menu, "Drone", ResoDark);

            // ---- latex skin: swap the body material's textures
            var bodyNode = body != null ? m.find(body.gameObject.name) : null;
            var smr = bodyNode?.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer")) ?? default;
            string matId = smr.id != null ? Str(Get(link.Component(smr.id), "members", "Materials", "elements") is List<object> ml && ml.Count > 0 ? ml[0] : null, "targetId") : null;
            if (matId == null) RLog("latex skin: couldn't find the body material, skipped");
            else
            {
                var mat = link.Component(matId);
                RLog($"body material: {Str(mat, "componentType")}");
                string texType = link.ResolveType("StaticTexture2D");
                string refDriver = link.ResolveType("BooleanReferenceDriver", "[FrooxEngine]FrooxEngine.IAssetProvider<[FrooxEngine]FrooxEngine.ITexture2D>");
                if (texType != null && refDriver != null)
                {
                    string assets = link.AddSlot(m.sys, "Assets");
                    string latex = m.Bool("Latex skin", false);
                    foreach (var (member, vinylFile, latexFile) in new[] {
                        ("AlbedoTexture", "Basaultus_BaseColor.png", "Basaultus_Latex_BaseColor.png"),
                        ("MetallicMap", "Basaultus_MetallicSmoothness.png", "Basaultus_Latex_MetallicSmoothness.png") })
                    {
                        var field = Get(mat, "members", member);
                        if (field == null) { RLog($"  latex skin: material has no {member}"); continue; }
                        string current = Str(field, "targetId");
                        string vinyl = !string.IsNullOrEmpty(current) ? current : link.Texture(assets, texType, Path.GetFullPath(Root + "/Textures/" + vinylFile));
                        string lat = link.Texture(assets, texType, Path.GetFullPath(Root + "/Textures/" + latexFile));
                        if (vinyl == null || lat == null) { RLog($"  latex skin: {member} textures missing"); continue; }
                        string d = link.AddComponent(m.state, refDriver, J("TargetReference", Ref(Str(field, "id")), "FalseTarget", Ref(vinyl), "TrueTarget", Ref(lat)), "latex skin drives " + member);
                        m.Copy(latex, link.MemberId(d, "State"), "latex toggle -> " + member);
                    }
                    string it = m.Item(drone, "Null Drone latex", ResoDark);
                    link.AddComponent(it, m.toggle, J("TargetValue", Ref(latex)), "toggle latex");
                }
            }

            // ---- mouth ring: the hole and throat as a dark opening (no stencil shaders in Resonite)
            var ring = m.find("BAS_MouthRing");
            if (ring == null) RLog("mouth ring: not in the avatar (tick 'Mouth ring' and Build for Resonite again)");
            else
            {
                var mr = ring.comps.FirstOrDefault(c => c.type.EndsWith("MeshRenderer"));
                if (mr.id != null && Get(link.Component(mr.id), "members", "Materials", "elements") is List<object> mats)
                    for (int k = 1; k < mats.Count; k++)                        // 0 = rubber ring; 1 = hole, 2 = throat
                    {
                        string id = Str(mats[k], "targetId");
                        if (id == null) continue;
                        var md = link.Component(id);
                        var mem = J();
                        foreach (var col in new[] { "AlbedoColor", "TintColor", "Color" })
                            if (Get(md, "members", col) != null) { mem.Set(col, J("$type", "colorX", "value", J("r", 0.01f, "g", 0.005f, "b", 0.008f, "a", 1f, "profile", "sRGB"))); break; }
                        if (Get(md, "members", "Smoothness") != null) mem.Set("Smoothness", J("$type", "float", "value", 0.2f));
                        if (Get(md, "members", "EmissiveColor") != null) mem.Set("EmissiveColor", J("$type", "colorX", "value", J("r", 0f, "g", 0f, "b", 0f, "a", 1f, "profile", "sRGB")));
                        if (Get(md, "members", "AlbedoTexture") != null) mem.Set("AlbedoTexture", J("$type", "reference", "targetId", null));
                        link.Op(J("$type", "updateComponent", "data", J("id", id, "members", mem)), $"mouth {(k == 1 ? "hole" : "throat")} dark ({Str(md, "componentType")})");
                    }
                string ringOn = m.Bool("Mouth ring", true);
                m.Copy(ringOn, ring.activeId, "mouth ring toggle");
                string it = m.Item(drone, "Mouth ring", ResoDark);
                link.AddComponent(it, m.toggle, J("TargetValue", Ref(ringOn)), "toggle mouth ring");

                var drool = m.find("BAS_Drool");
                if (drool != null)
                {
                    string droolOn = m.Bool("Drool", true);
                    m.Copy(droolOn, drool.activeId, "drool toggle");
                    string di = m.Item(drone, "Drool", ResoDark);
                    link.AddComponent(di, m.toggle, J("TargetValue", Ref(droolOn)), "toggle drool");
                    var root = m.find("BAS_DroolBone_1");
                    string dbc = link.ResolveType("DynamicBoneChain");
                    if (root != null && dbc != null)
                        AddBoneChain(link, dbc, root, new BoneFeel { inertia = 0.3f, force = 1f, damping = 0.15f, elasticity = 0.08f, stiffness = 0.05f, grab = true, what = "drool" }, o.resoniteGravity);
                }
            }
        }

        // ============================================================================================ restraints + restriction
        static void ResoRestraints(ResoMenu m, VRCAvatarDescriptor desc, Animator anim, Options o, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var link = m.link;
            // pose filters live in the CommonAvatar namespace
            string boxType = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarPoseBoxConstraint");
            string smoothType = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarPoseSmoothLerp");
            string installType = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarPoseFilterInstaller");

            // the avatar's hand pose nodes (made by Resonite's Avatar Creator)
            var nodes = new Dictionary<string, RNode>();
            void Walk(RNode n)
            {
                foreach (var c in n.comps.Where(c => c.type.EndsWith("AvatarPoseNode")))
                {
                    string node = Str(Get(link.Component(c.id), "members", "Node"), "value");
                    if (node != null && !nodes.ContainsKey(node)) nodes[node] = n;
                }
                foreach (var ch in n.children) Walk(ch);
            }
            Walk(m.av);
            RLog("pose nodes: " + string.Join(", ", nodes.Keys));
            RNode HandNode(bool left)
            {
                string sd = left ? "Left" : "Right";
                return nodes.TryGetValue(sd + "Hand", out var n) ? n : nodes.TryGetValue(sd + "Controller", out n) ? n : null;
            }
            var hands = new[] { HandNode(true), HandNode(false) };
            bool poseOk = boxType != null && smoothType != null && installType != null && hands.All(h => h != null);
            if (!poseOk) RLog("pose filters unavailable (types or hand nodes missing): restriction and the binder pose are skipped");

            // Unity bones -> Resonite slots (same names, same local transforms)
            Transform B(HumanBodyBones hb) => HumanBone(anim, hb);
            var chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest);
            var hips = B(HumanBodyBones.Hips);
            float GlobalScale(RNode n) { float g = 1f; for (var x = n; x != null; x = x.parent) g *= x.scl.y; return g; }
            // a reference slot under a bone at a Unity world position, scaled so its own space is metres
            string RefSlot(Transform bone, Vector3 world, Quaternion rot, string name)
            {
                var bn = bone != null ? m.find(bone.name) : null;
                if (bn == null) { RLog($"  no slot for bone {bone?.name}"); return null; }
                string id = link.NewId("ref");
                var lp = bone.InverseTransformPoint(world); var lr = Quaternion.Inverse(bone.rotation) * rot;
                float k = 1f / Mathf.Max(GlobalScale(bn), 1e-6f);
                link.Op(J("$type", "addSlot", "data", J("id", id, "parent", Ref(bn.id), "name", J("$type", "string", "value", name),
                    "position", J("$type", "float3", "value", J("x", lp.x, "y", lp.y, "z", lp.z)),
                    "rotation", J("$type", "floatQ", "value", J("x", lr.x, "y", lr.y, "z", lr.z, "w", lr.w)),
                    "scale", J("$type", "float3", "value", J("x", k, "y", k, "z", k)))), "reference " + name);
                return id;
            }
            // a filter + its installer on a hand node
            (string filter, string enabled) Filter(RNode hand, string type, JObj members, int priority, string what)
            {
                string f = link.AddComponent(hand.id, type, members, what);
                if (f == null) return (null, null);
                link.AddComponent(hand.id, installType, J("Filter", Ref(f), "Priority", J("$type", "int", "value", priority)), what + " installer");
                return (f, link.MemberId(f, "Enabled"));
            }
            JObj V3(float v) => J("$type", "float3", "value", J("x", v, "y", v, "z", v));

            // ---------------------------------------------------------------- restriction: rest pose beside the hips
            var restBox = new string[2]; var restSmooth = new string[2];
            if (poseOk && hips != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    bool left = i == 0;
                    var ua = B(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    var hd = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    if (ua == null || hd == null) continue;
                    // the arm lowered from the T-pose by the restricted rest angle (same as VRChat's restricted rest)
                    var axis = Vector3.Cross(hd.position - ua.position, up).normalized;
                    var rest = ua.position + Quaternion.AngleAxis(-o.armRestDown - 45f, axis) * (hd.position - ua.position);
                    if (Vector3.Dot(rest - ua.position, up) > 0f) rest = ua.position + Quaternion.AngleAxis(o.armRestDown + 45f, axis) * (hd.position - ua.position);
                    string r = RefSlot(hips, rest, hd.rotation, (left ? "Left" : "Right") + " hand rest");
                    restBox[i] = Filter(hands[i], boxType, J("BoxSize", V3(10f), "DefaultPoseReference", Ref(r)), 10, (left ? "left" : "right") + " hand restriction box").filter;
                    restSmooth[i] = Filter(hands[i], smoothType, J("PositionSmoothSpeed", J("$type", "float", "value", 200f), "RotationSmoothSpeed", J("$type", "float", "value", 200f)), 5,
                                           (left ? "left" : "right") + " hand heaviness").filter;
                }
                string rmenu = m.Submenu(m.menu, "Restriction", ResoGrey);
                foreach (var (pct, box, speed) in new[] { (0, 10f, 200f), (25, 1.2f, 25f), (50, 0.7f, 12f), (75, 0.35f, 6f), (100, 0.08f, 3f) })
                {
                    string it = m.Item(rmenu, pct == 0 ? "Free" : $"Restrict {pct}%", Color.Lerp(ResoGrey, ResoOrange, pct / 100f));
                    for (int i = 0; i < 2; i++)
                    {
                        if (restBox[i] != null && m.setFloat3 != null)
                            link.AddComponent(it, m.setFloat3, J("TargetValue", Ref(link.MemberId(restBox[i], "BoxSize")), "SetValue", V3(box)), $"restrict {pct}% box {i}");
                        if (restSmooth[i] != null)
                        {
                            link.AddComponent(it, m.setFloat, J("TargetValue", Ref(link.MemberId(restSmooth[i], "PositionSmoothSpeed")), "SetValue", J("$type", "float", "value", speed)), $"restrict {pct}% speed {i}");
                            link.AddComponent(it, m.setFloat, J("TargetValue", Ref(link.MemberId(restSmooth[i], "RotationSmoothSpeed")), "SetValue", J("$type", "float", "value", speed)), $"restrict {pct}% turn {i}");
                        }
                    }
                }
                RLog("restriction: hands kept near their rest pose (Resonite has no avatar walking-speed control)");
            }

            // ---------------------------------------------------------------- restraints
            string rsub = m.Submenu(m.menu, "Restraints", ResoDark);
            string binder = null, mitts = null;
            var binderNode = m.find("BAS_ArmBinder");
            if (binderNode == null) RLog("arm binder: not in the avatar (tick 'Arm binder' and Build for Resonite again)");
            else
            {
                binder = m.Bool("Arm binder", false);
                m.Copy(binder, binderNode.activeId, "binder shows");
                if (poseOk && hips != null)
                {
                    // hands held behind the back, where the binder's sleeves meet (measured binder pose)
                    for (int i = 0; i < 2; i++)
                    {
                        bool left = i == 0;
                        var aim = left ? BinderHandAimL : new Vector3(-BinderHandAimL.x, BinderHandAimL.y, BinderHandAimL.z);
                        var hd = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        string r = RefSlot(hips, ModelPoint(desc.transform, right, up, fwd, s, xs, aim), hd != null ? hd.rotation : Quaternion.identity, (left ? "Left" : "Right") + " hand binder");
                        var (f, en) = Filter(hands[i], boxType, J("BoxSize", V3(0.06f), "DefaultPoseReference", Ref(r), "Enabled", J("$type", "bool", "value", false)), 20,
                                             (left ? "left" : "right") + " hand binder");
                        m.Copy(binder, en, "binder holds " + (left ? "left" : "right") + " hand");
                    }
                }
                string it = m.Item(rsub, "Put on arm binder", ResoDark);
                link.AddComponent(it, m.setBool, J("TargetValue", Ref(binder), "SetValue", J("$type", "bool", "value", true)), "binder on");
                Padlock(m, "BAS_BinderPadlock", binder, "binder padlock");
            }

            var mittL = m.find("BAS_BallMittL"); var mittR = m.find("BAS_BallMittR");
            if (mittL == null || mittR == null) RLog("ball mitts: not in the avatar (tick 'Ball mitts' and Build for Resonite again)");
            else
            {
                mitts = m.Bool("Ball mitts", false);
                m.Copy(mitts, mittL.activeId, "left mitt shows"); m.Copy(mitts, mittR.activeId, "right mitt shows");
                // fingers shrink into the balls (Resonite's finger posing turns bones, it doesn't scale them)
                foreach (var sd in new[] { "", ".001" })
                    foreach (var f in new[] { "f_index.01.L", "f_middle.01.L", "f_ring.01.L", "f_pinky.01.L", "thumb.01.L" })
                    {
                        var fn = m.find(f + sd);
                        if (fn?.scaleId == null || m.boolDriverFloat3 == null) continue;
                        var s0 = fn.scl; var s1 = fn.scl * 0.12f;
                        string d = link.AddComponent(m.state, m.boolDriverFloat3, J("TargetField", Ref(fn.scaleId),
                            "FalseValue", J("$type", "float3", "value", J("x", s0.x, "y", s0.y, "z", s0.z)),
                            "TrueValue", J("$type", "float3", "value", J("x", s1.x, "y", s1.y, "z", s1.z))), "mitts shrink " + f + sd);
                        m.Copy(mitts, link.MemberId(d, "State"), "mitts -> " + f + sd);
                    }
                string it = m.Item(rsub, "Put on ball mitts", ResoDark);
                link.AddComponent(it, m.setBool, J("TargetValue", Ref(mitts), "SetValue", J("$type", "bool", "value", true)), "mitts on");
                Padlock(m, "BAS_MittPadlockL", mitts, "left mitt padlock");
                Padlock(m, "BAS_MittPadlockR", mitts, "right mitt padlock");
            }

            // ---- lockout: while restrained, your own Basaultus menu is hidden (binder) or greyed out (mitts)
            string rootItem = null, menuItem = null;
            var menuSlotComps = link.SlotComponents(m.menu);
            foreach (var c in menuSlotComps)
            {
                if (c.type.EndsWith("RootContextMenuItem")) rootItem = c.id;
                if (c.type.EndsWith("ContextMenuItemSource")) menuItem = c.id;
            }
            if (binder != null && rootItem != null) m.CopyInverted(binder, link.MemberId(rootItem, "Enabled"), "binder locks your menu");
            if (mitts != null && menuItem != null) m.CopyInverted(mitts, link.MemberId(menuItem, "ButtonEnabled"), "mitts lock your menu");

            if (o.restrainite) ResoRestrainite(m, rsub, binder, mitts);
            else RLog("Restrainite switches: turned off in the Basaultus window");
        }

        // ---- Restrainite (https://restrainite.github.io), an optional Resonite mod the wearer installs: it restricts its user when
        // a dynamic variable space named "Restrainite" has that user as "Target User" and a bool named after the restriction set.
        // Only restrictions the wearer ticked in the mod's own settings work; without the mod these variables do nothing.
        // One space per restraint: Restrainite adds spaces together, so either lock is enough. The bools are driven from the lock
        // itself, so they can't be left on after the padlock opens, or switched on without it.
        static void ResoRestrainite(ResoMenu m, string rsub, string binder, string mitts)
        {
            var link = m.link;
            string space = link.ResolveType("DynamicVariableSpace");
            string dynBool = link.ResolveType("DynamicValueVariable", "bool"), dynString = link.ResolveType("DynamicValueVariable", "string");
            string dynUser = link.ResolveType("DynamicReferenceVariable", "[FrooxEngine]FrooxEngine.User");
            string assigner = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner");
            if (space == null || dynBool == null || dynUser == null || assigner == null) { RLog("Restrainite switches skipped: a component type wasn't found (see above)"); return; }
            JObj S(string v) => J("$type", "string", "value", v);
            string password = EditorPrefs.GetString(RestrainitePasswordPref, "");

            string full = null;
            if (m.boolDriverBool != null && (binder != null || mitts != null))
            {
                full = m.Bool("Full lockout", false);
                string it = m.Item(rsub, "Full lockout", ResoGrey);
                link.AddComponent(it, m.toggle, J("TargetValue", Ref(full)), "toggle full lockout");
            }

            foreach (var (what, locked, grab) in new[] { ("arm binder", binder, false), ("ball mitts", mitts, true) })
            {
                if (locked == null) continue;
                string slot = link.AddSlot(m.sys, "Restrainite " + what);
                if (link.AddComponent(slot, space, J("SpaceName", S("Restrainite")), $"Restrainite space ({what})") == null) continue;

                // the wearer: filled in by Resonite whenever someone equips the avatar
                string user = link.AddComponent(slot, dynUser, J("VariableName", S("Restrainite/Target User")), $"Restrainite target user ({what})");
                string userRef = link.MemberId(user, "Reference");
                if (userRef == null) { RLog($"  Restrainite ({what}): no user reference, skipped"); continue; }
                string asg = link.AddComponent(slot, assigner, J("References", J("$type", "list", "elements", new List<object> { Ref(userRef) })), $"Restrainite wearer ({what})");
                if (asg != null)
                    link.Op(J("$type", "updateComponent", "data", J("id", asg, "members", J("AssignMode", J("$type", "enum", "value", "Whitelist",
                        "enumType", "[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner+Mode")))), $"Restrainite wearer mode ({what})");
                if (password.Length > 0 && dynString != null)
                    link.AddComponent(slot, dynString, J("VariableName", S("Restrainite/Password"), "Value", S(password)), $"Restrainite password ({what})");

                string Restriction(string name)
                {
                    string v = link.AddComponent(slot, dynBool, J("VariableName", S("Restrainite/" + name), "Value", J("$type", "bool", "value", false)), $"Restrainite {name} ({what})");
                    return link.MemberId(v, "Value");
                }
                m.Copy(locked, Restriction("Prevent Equipping Avatar"), what + " blocks switching avatar");
                m.Copy(locked, Restriction("Prevent Opening Dash"), what + " blocks the dash");
                if (grab) m.Copy(locked, Restriction("Prevent Grabbing"), what + " blocks grabbing");
                if (full != null)
                {
                    // context menu = locked AND full lockout
                    string field = Restriction("Prevent Opening Context Menu");
                    string d = field == null ? null : link.AddComponent(m.state, m.boolDriverBool, J("TargetField", Ref(field),
                        "FalseValue", J("$type", "bool", "value", false), "TrueValue", J("$type", "bool", "value", false)), what + " + full lockout blocks the context menu");
                    if (d != null)
                    {
                        m.Copy(full, link.MemberId(d, "TrueValue"), what + ": full lockout");
                        m.Copy(locked, link.MemberId(d, "State"), what + ": locked");
                    }
                }
            }
            RLog("Restrainite switches added" + (password.Length > 0 ? " (with a password)" : "") + ". Re-equip the avatar once so they know who is wearing it.");
        }

        // a padlock only another player can open: touch or click it
        static void Padlock(ResoMenu m, string slotName, string lockField, string what)
        {
            var link = m.link;
            var n = m.find(slotName);
            if (n == null) { RLog($"  {what}: no slot {slotName}"); return; }
            string collider = link.ResolveType("SphereCollider"), button = link.ResolveType("PhysicalButton");
            if (collider == null || button == null) return;
            float g = 1f; for (var x = n; x != null; x = x.parent) g *= x.scl.y;
            link.AddComponent(n.id, collider, J("Radius", J("$type", "float", "value", 0.06f / Mathf.Max(g, 1e-6f)),
                "Type", J("$type", "enum", "value", "Trigger", "enumType", "[FrooxEngine]FrooxEngine.ColliderType")), what + " collider");
            link.AddComponent(n.id, button, J("AcceptPhysicalTouch", J("$type", "bool", "value", true), "AcceptRemoteTouch", J("$type", "bool", "value", true),
                "ActiveUserFilter", J("$type", "enum", "value", "ExcludeActiveUser", "enumType", "[FrooxEngine]FrooxEngine.ActiveUserHandling")), what + " button (others only)");
            link.AddComponent(n.id, m.setBool, J("TargetValue", Ref(lockField), "SetValue", J("$type", "bool", "value", false)), what + " unlocks");
        }

        // ============================================================================================ nose squeak
        static void ResoNose(ResoMenu m, VRCAvatarDescriptor desc, Animator anim, Vector3 up, Vector3 fwd, float s)
        {
            var link = m.link;
            var head = HumanBone(anim, HumanBodyBones.Head);
            var hn = head != null ? m.find(head.name) : null;
            if (hn == null) { RLog("nose squeak: no head slot"); return; }
            string clipType = link.ResolveType("StaticAudioClip"), player = link.ResolveType("ButtonAudioClipPlayer");
            string collider = link.ResolveType("SphereCollider"), button = link.ResolveType("PhysicalButton");
            if (clipType == null || player == null || collider == null || button == null) return;
            var files = Directory.Exists(Root + "/Sounds") ? Directory.GetFiles(Root + "/Sounds", "nose_squeak*.wav", SearchOption.AllDirectories).Take(6).ToArray() : new string[0];
            if (files.Length == 0) { RLog("nose squeak: no nose_squeak*.wav in " + Root + "/Sounds"); return; }
            string assets = link.AddSlot(m.sys, "Sounds");
            var clips = files.Select(f => link.Clip(assets, clipType, Path.GetFullPath(f))).Where(c => c != null).ToList();
            if (clips.Count == 0) return;
            var nosePos = head.position + up * (0.184f * s) + fwd * (0.538f * s);           // same spot as the VRChat nose
            var lp = head.InverseTransformPoint(nosePos);
            float g = 1f; for (var x = hn; x != null; x = x.parent) g *= x.scl.y;
            string nose = link.NewId("nose");
            link.Op(J("$type", "addSlot", "data", J("id", nose, "parent", Ref(hn.id), "name", J("$type", "string", "value", "BAS_Nose"),
                "position", J("$type", "float3", "value", J("x", lp.x, "y", lp.y, "z", lp.z)))), "nose");
            link.AddComponent(nose, collider, J("Radius", J("$type", "float", "value", 0.07f * s / Mathf.Max(g, 1e-6f)),
                "Type", J("$type", "enum", "value", "Trigger", "enumType", "[FrooxEngine]FrooxEngine.ColliderType")), "nose collider");
            link.AddComponent(nose, button, J("AcceptPhysicalTouch", J("$type", "bool", "value", true), "AcceptRemoteTouch", J("$type", "bool", "value", false)), "nose button");
            var list = new List<object>();
            foreach (var c in clips)
                list.Add(J("$type", "syncObject", "members", J("Clip", Ref(c), "Weight", J("$type", "float", "value", 1f),
                    "MinVolume", J("$type", "float", "value", 0.8f), "MaxVolume", J("$type", "float", "value", 1f),
                    "MinSpeed", J("$type", "float", "value", 0.94f), "MaxSpeed", J("$type", "float", "value", 1.08f))));
            link.AddComponent(nose, player, J("PressedClips", J("$type", "list", "elements", list)), $"nose squeak ({clips.Count} sounds)");
        }
    }
}
