// Basaultus pooltoy -> Resonite: the systems beyond physics and inflation, added over ResoniteLink (see BasaultusResonite.cs).
//
// Drone:        Latex skin (swaps the body material's albedo + metallic maps between the vinyl and Null Drone latex textures,
//               imported straight from this project), Mouth ring (its hole and throat drawn as a dark opening; Resonite has no
//               stencil shaders), Drool (Dynamic Bone Chain strand).
// Restraints:   Arm binder and Ball mitts, put on from your Basaultus menu. While on, your Basaultus menu locks, and only
//               another player can take them off by touching (or clicking) a padlock. The binder's arms are a solid piece that
//               only sways a little (BasaultusResoniteBody.cs), with your hands held behind your back by avatar pose filters;
//               the mitts shrink your fingers into the balls. Bapper paws leave the menu open but are hard to bend, and your pointer
//               comes out of them (BasaultusResonitePaws.cs).
//               With the Restrainite mod installed (and allowed) by the wearer, being locked in also blocks switching avatar
//               and opening the dash, the mitts block grabbing, and the Full lockout toggle blocks the context menu too.
// Restriction:  Off / 25 / 50 / 75 / 100 %: pose filters on your hands keep them in a shrinking box around a rest pose beside
//               your hips and make them heavy (smoothed). The more is on you, the slower you walk (BasaultusResonitePaws.cs).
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
        partial class ResoMenu
        {
            public ResoLink link; public RNode av; public Func<string, RNode> find; public string sys, state, menu;
            public string inflated, flat;                                          // how full / how flat he is now, 0..1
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

            Progress("jiggle menu", 0.71f);
            try { ResoJiggle(m); } catch (Exception e) { RLog("jiggle menu FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("shine menu", 0.715f);
            try { ResoShine(m); } catch (Exception e) { RLog("shine menu FAILED: " + e.Message + "\n" + e.StackTrace); }
            try { ResoSquishAir(m, body, right, up, fwd, s, xs, desc.transform); } catch (Exception e) { RLog("squish and air FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("limb portals", 0.72f);
            try { ResoPortals(m, desc, body, o); } catch (Exception e) { RLog("limb portals FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("drone", 0.75f);
            try { ResoDrone(m, desc, body, o); } catch (Exception e) { RLog("drone FAILED: " + e.Message); }
            Progress("restraints and restriction", 0.85f);
            try { ResoRestraints(m, desc, anim, o, right, up, fwd, s, xs); } catch (Exception e) { RLog("restraints FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("arm binder pose", 0.88f);
            try { ResoBinderBones(m, desc); ResoBinderParts(m); } catch (Exception e) { RLog("arm binder pose FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("arm reach", 0.89f);
            try { ResoReach(m, desc, anim, up, fwd); ResoHandTouch(m, anim, s); } catch (Exception e) { RLog("arm reach FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("vinyl voice", 0.895f);
            try { ResoVinylVoice(m); } catch (Exception e) { RLog("vinyl voice FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("pump and valve", 0.9f);
            try { ResoAir(m, desc, o); } catch (Exception e) { RLog("air FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("control panel and command tablet", 0.92f);
            if (o.restrainite || o.tablet) try { m.blindfold = ResoControlPanel(m); } catch (Exception e) { RLog("control panel FAILED: " + e.Message + "\n" + e.StackTrace); }
            if (o.tablet) try { ResoTablet(m); } catch (Exception e) { RLog("command tablet FAILED: " + e.Message + "\n" + e.StackTrace); }
            try { ResoReleaseAndSafety(m); } catch (Exception e) { RLog("release all FAILED: " + e.Message + "\n" + e.StackTrace); }
            string blindfold = m.Join("Blinded by others", false, m.blindfold, m.sleep);
            try { ResoSlowdown(m, blindfold); } catch (Exception e) { RLog("slowing down FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("vision menu", 0.94f);
            try { ResoSenses(m, desc, anim, right, up, fwd, s, xs, blindfold); } catch (Exception e) { RLog("vision menu FAILED: " + e.Message + "\n" + e.StackTrace); }
            Progress("nose squeak", 0.95f);
            try { ResoNose(m, desc, anim, up, fwd, s); } catch (Exception e) { RLog("nose squeak FAILED: " + e.Message); }
        }

        // ============================================================================================ jiggle
        // Basaultus > Jiggle: Firm / Normal / Bouncy / Off, live. Each kind of part has its own three values, which drive every chain of that kind.
        static void ResoJiggle(ResoMenu m)
        {
            var link = m.link;
            if (madeChains.Count == 0) return;
            string copyFloat = link.ResolveType("ValueCopy", "float");
            if (copyFloat == null) return;
            var sets = new List<(string label, Color c, float damping, float swing)>
            {
                ("Firm", ResoGrey, 2.6f, 0.55f), ("Normal", ResoOrange, 1f, 1f), ("Bouncy", ResoOrange, 0.5f, 1.4f), ("Off", ResoDark, 6f, 0f),
            };
            string menu = m.Submenu(m.menu, "Jiggle", ResoOrange);
            var items = sets.Select(x => m.Item(menu, x.label, x.c)).ToList();
            JObj V(float v) => J("$type", "float", "value", v);
            int driven = 0;
            foreach (var kind in madeChains.GroupBy(c => c.feel.what))
            {
                var f = kind.First().feel;
                BoneFeel With(float damping, float swing) { var q = f; q.damping = Mathf.Min(1f, f.damping * damping); q.swing = f.swing * swing; return q; }
                foreach (var (member, get) in new (string, Func<BoneFeel, float>)[] { ("Damping", q => q.Damping), ("InertiaForce", q => q.InertiaForce), ("Stiffness", q => q.Stiffness) })
                {
                    if (member == "Stiffness" && kind.Key.StartsWith("squish")) continue;                                // how far his skin gives way has its own switch
                    string field = m.Float($"Jiggle {kind.Key} {member}", get(f));
                    if (field == null) continue;
                    foreach (var (id, _) in kind)
                    {
                        string target = link.MemberId(id, member);
                        if (target == null) continue;
                        link.AddComponent(m.state, copyFloat, J("Source", Ref(field), "Target", Ref(target)), $"jiggle {kind.Key} {member}");
                        driven++;
                    }
                    for (int i = 0; i < sets.Count; i++)
                        link.AddComponent(items[i], m.setFloat, J("TargetValue", Ref(field), "SetValue", V(get(With(sets[i].damping, sets[i].swing)))), $"{sets[i].label}: {kind.Key} {member}");
                }
            }
            RLog($"jiggle menu: {madeChains.Count} chains, {driven} values driven");
            ResoSquish(m, menu);
        }

        // ============================================================================================ limb portals
        // "Build for Resonite" splits the body (and handles) at the clamps into pieces of their own (SplitPastCuts in
        // BasaultusPortals.cs), so a portal just shows its clamp and hides its piece. The forearm piece sits inside the shoulder one.
        static void ResoPortals(ResoMenu m, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var link = m.link;
            UndoOldSlicing(m, body);
            var rings = LimbPortals.Select(p => (p, node: m.find(Prefix + "Portal" + p.name))).Where(x => x.node != null).ToList();
            if (rings.Count == 0) { RLog("limb portals: no rings in the avatar (tick 'Limb portals' and Build for Resonite again)"); return; }
            if (!rings.Any(x => m.find(SplitName(x.p.name, "Body")) != null))
            {
                RLog("limb portals: SKIPPED. This avatar was sent before its limbs were split off. Click 'Resonite 1 - Build for Resonite', send it again, then add the systems again.");
                Debug.LogWarning("[Basaultus] Limb portals skipped: click 'Resonite 1 - Build for Resonite', send the avatar again with the Resonite SDK, then add the systems again.");
                return;
            }
            // the pieces wear the very material the body does, so the latex skin swap reaches them too
            string bodyMat = FirstMaterial(link, m.find(body != null ? body.gameObject.name : ""));

            string pmenu = m.Submenu(m.menu, "Limb portals", new Color(0.52f, 0.53f, 0.57f));
            var limbOn = new Dictionary<string, string>();
            foreach (var (p, node) in rings)
            {
                string on = m.Bool("Portal " + p.name, false);
                limbOn[p.name] = on; m.capped.Add((p.name, on));
                m.Copy(on, node.activeId, $"portal {p.name} toggle -> clamp");
                foreach (var kind in new[] { "Body", "Handles" })
                {
                    var pc = m.find(SplitName(p.name, kind));
                    if (pc == null) { if (kind == "Body") RLog($"  portal {p.name}: no body piece past it"); continue; }
                    m.CopyInverted(on, pc.activeId, $"portal {p.name} hides the {kind.ToLowerInvariant()} past it");
                    if (kind != "Body" || bodyMat == null) continue;
                    var r = pc.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer"));
                    if (r.id != null && FirstMaterial(link, pc) != bodyMat)
                        link.Op(J("$type", "updateComponent", "data", J("id", r.id, "members", J("Materials", J("$type", "list", "elements", new List<object> { Ref(bodyMat) })))), $"  {p.name} piece wears the body's material");
                }
                string it = m.Item(pmenu, PortalLabel(p.name), new Color(0.52f, 0.53f, 0.57f));
                link.AddComponent(it, m.toggle, J("TargetValue", Ref(on)), "toggle portal " + p.name);
            }

            // the caps keep their size: while one is on, the vinyl next to it is held there, by as much as he is inflated (or flat)
            string gate = link.ResolveType("BooleanValueDriver", "float"), copyF = link.ResolveType("ValueCopy", "float");
            foreach (var p in LimbPortals)
            {
                if (gate == null || copyF == null || m.inflated == null || !limbOn.TryGetValue(p.name, out var on)) continue;
                string hold = on;
                if (p.name.StartsWith("Arm") && limbOn.TryGetValue("Shoulder" + p.name.Substring(3), out var sh) && m.boolDriverBool != null)          // shoulder off too: that cap holds the vinyl
                {
                    hold = m.Bool("Hold " + p.name, false);
                    string b = link.AddComponent(m.state, m.boolDriverBool, J("TargetField", Ref(hold), "TrueValue", J("$type", "bool", "value", false), "FalseValue", J("$type", "bool", "value", false)), p.name + " holds unless the shoulder is off");
                    m.Copy(sh, link.MemberId(b, "State"), p.name + " (shoulder)"); m.Copy(on, link.MemberId(b, "FalseValue"), p.name + " (cap)");
                }
                foreach (var (kind, source) in new[] { ("", m.inflated), ("Flat", m.flat) })
                {
                    if (source == null) continue;
                    string shape = CinchPrefix + kind + p.name; var weights = new List<string>();
                    foreach (var smr in desc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        int k = smr.sharedMesh != null ? smr.sharedMesh.GetBlendShapeIndex(shape) : -1; if (k < 0) continue;
                        var r = m.find(smr.name)?.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer")) ?? default;
                        if (r.id != null && link.BlendShapeWeightId(r.id, k) is string w) weights.Add(w); else RLog($"  {shape}: no weight on {smr.name}");
                    }
                    if (weights.Count == 0) continue;
                    string v = m.Float(shape, 0f), d = link.AddComponent(m.state, gate, J("TargetField", Ref(v), "TrueValue", RF(0f), "FalseValue", RF(0f)), shape);
                    m.Copy(hold, link.MemberId(d, "State"), shape + " (cap on)");
                    link.AddComponent(m.state, copyF, J("Source", Ref(source), "Target", Ref(link.MemberId(d, "TrueValue"))), shape + " (air)");
                    foreach (var w in weights) link.AddComponent(m.state, copyF, J("Source", Ref(v), "Target", Ref(w)), shape + " drives the vinyl");
                }
            }

            // robot sword legs / arms: on sets both caps on and shows the robot limbs; off takes all three off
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

        static string FirstMaterial(ResoLink link, RNode n)
        {
            var r = n?.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer")) ?? default;
            return r.id != null && Get(link.Component(r.id), "members", "Materials", "elements") is List<object> l && l.Count > 0 ? Str(l[0], "targetId") : null;
        }

        // earlier versions put a slicing material on the body and cut it with planes: those planes ran through the whole avatar and
        // left only a thin sheet of it. Take the slicers off and make the material whole again.
        static void UndoOldSlicing(ResoMenu m, SkinnedMeshRenderer body)
        {
            var link = m.link;
            void Walk(RNode n)
            {
                foreach (var ch in n.children)
                    if (ch.name != null && ch.name.StartsWith("BAS_Slicer")) link.Op(J("$type", "removeSlot", "slotId", ch.id), "remove old " + ch.name);
                    else Walk(ch);
            }
            Walk(m.av);
            foreach (var slot in new[] { body != null ? body.gameObject.name : null, Prefix + "HornsSpikes" })
            {
                string mat = slot != null ? FirstMaterial(link, m.find(slot)) : null;
                if (mat == null || !(Str(link.Component(mat), "componentType") ?? "").Contains("PBS_Slice")) continue;
                link.Op(J("$type", "updateComponent", "data", J("id", mat, "members", J("HideSlicers", J("$type", "bool", "value", true)))),
                        "old slicing material on " + slot + " made whole");
            }
        }

        // ============================================================================================ drone
        static void ResoDrone(ResoMenu m, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var link = m.link;
            string drone = m.drone = m.Submenu(m.menu, "Drone", ResoDark);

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
                    string latex = m.latex = m.Bool("Latex skin", false);
                    foreach (var (member, vinylFile, latexFile) in new[] {
                        ("AlbedoTexture", "Basaultus_BaseColor.png", "Basaultus_Latex_BaseColor.png"),
                        ("MetallicMap", "Basaultus_MetallicSmoothness.png", "Basaultus_Latex_MetallicSmoothness.png") })
                    {
                        var field = Get(mat, "members", member);
                        if (field == null) { if (member != "MetallicMap") RLog($"  latex skin: material has no {member}"); continue; }      // the glossy coat has no metallic map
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
                        AddBoneChain(link, dbc, root, new BoneFeel { hz = 0.32f, damping = 0.45f, carry = 0.3f, hangs = true, grab = true, what = "drool" }, o.resoniteGravity);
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
            var hands = m.hands = new[] { HandNode(true), HandNode(false) };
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
            // a filter + its installer on a hand node. Resonite runs the highest priority first and ignores a filter's Enabled switch, so
            // filters are turned "off" through their settings. The box filter keeps the hand inside a box round the slot the filter
            // itself sits on (home), so that slot is the reference pose, not the hand.
            string Filter(RNode hand, string home, string type, JObj members, int priority, string what)
            {
                string f = link.AddComponent(home, type, members, what);
                if (f != null) link.AddComponent(hand.id, installType, J("Filter", Ref(f), "Priority", J("$type", "int", "value", priority)), what + " installer");
                return f;
            }
            JObj Yes() => J("$type", "bool", "value", true);
            // the hand's pose node usually sits a little off the hand bone: where it goes when the bone is at this place
            (Vector3 pos, Quaternion rot) NodeFor(RNode node, Transform bone, Vector3 pos, Quaternion rot)
            {
                var bn = m.find(bone.name);
                if (bn == null) return (pos, rot);
                Matrix4x4 W(RNode n) { var w = Matrix4x4.identity; for (var x = n; x != null && x != m.av; x = x.parent) w = Matrix4x4.TRS(x.pos, x.rot, x.scl) * w; return w; }
                Quaternion Q(RNode n) { var q = Quaternion.identity; for (var x = n; x != null && x != m.av; x = x.parent) q = x.rot * q; return q; }
                var off = W(bn).inverse.MultiplyPoint3x4(W(node).GetColumn(3));
                var world = Vector3.Scale(off, bone.lossyScale);
                if (world.magnitude > 0.35f * s) return (pos, rot);                 // the hands are off somewhere (avatar worn?): don't trust it
                return (pos + rot * world, rot * (Quaternion.Inverse(Q(bn)) * Q(node)));
            }
            JObj V3(float v) => J("$type", "float3", "value", J("x", v, "y", v, "z", v));

            const float FreeBox = 1000f;                                            // metres: a box this big holds nothing
            // what an earlier run put on the hands
            foreach (var h in hands.Where(h => h != null))
                foreach (var c in h.comps.Where(c => c.type.Contains("AvatarPoseBoxConstraint") || c.type.Contains("AvatarPoseSmoothLerp") || c.type.Contains("AvatarPoseOffset") || c.type.Contains("AvatarPoseFilterInstaller")).ToList())
                    link.Op(J("$type", "removeComponent", "componentId", c.id), "remove old hand filter");
            var hipsNode = hips != null ? m.find(hips.name) : null;
            if (hipsNode != null)
                foreach (var ch in hipsNode.children.Where(c => c.name != null && (c.name.EndsWith(" hand rest") || c.name.EndsWith(" hand binder") || c.name.EndsWith(" hand struggles"))).ToList())
                    link.Op(J("$type", "removeSlot", "slotId", ch.id), "remove old " + ch.name);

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
                    var (np, nr) = NodeFor(hands[i], hd, rest, Quaternion.FromToRotation(hd.position - ua.position, rest - ua.position) * hd.rotation);
                    string r = RefSlot(hips, np, nr, (left ? "Left" : "Right") + " hand rest");
                    if (r == null) continue;
                    // first in line: an untracked hand hangs here too
                    restBox[i] = Filter(hands[i], r, boxType, J("BoxSize", V3(FreeBox), "DefaultPoseReference", Ref(r), "ProcessSimulatedPoses", Yes()), 30, (left ? "left" : "right") + " hand restriction box");
                    restSmooth[i] = Filter(hands[i], hands[i].id, smoothType, J("PositionSmoothSpeed", J("$type", "float", "value", 200f), "RotationSmoothSpeed", J("$type", "float", "value", 200f)), 20,
                                           (left ? "left" : "right") + " hand heaviness");
                }
                string rmenu = m.Submenu(m.menu, "Restriction", ResoGrey);
                m.limbsWalk = m.Float("Limbs: walking speed", 1f);
                (int pct, float box, float speed)[] levels = { (0, FreeBox, 200f), (25, 1.2f, 25f), (50, 0.7f, 12f), (75, 0.35f, 6f), (100, 0.08f, 3f) };
                foreach (var (pct, _, _) in levels) Restrict(m.Item(rmenu, pct == 0 ? "Free" : $"Restrict {pct}%", Color.Lerp(ResoGrey, ResoOrange, pct / 100f)), pct);
                m.restrict = Restrict;
                void Restrict(string it, int pct)                                          // makes this button hold his hands that much
                {
                    var (_, box, speed) = levels.First(l => l.pct == pct);
                    if (m.limbsWalk != null) link.AddComponent(it, m.setFloat, J("TargetValue", Ref(m.limbsWalk), "SetValue", RF(1f - 0.65f * pct / 100f)), $"restrict {pct}% walking");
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
                RLog("restriction: hands kept near their rest pose");
            }

            // ---------------------------------------------------------------- restraints
            string rsub = m.rsub = m.Submenu(m.menu, "Restraints", ResoDark); m.menuLock = m.Bool("Menu locked", false);
            string binder = null, mitts = null, paws = m.find("BAS_BapperPawL") != null && m.find("BAS_BapperPawR") != null ? m.Bool("Bapper paws", false) : null; m.paws = paws;
            var binderNode = m.find("BAS_ArmBinder");
            if (binderNode == null) RLog("arm binder: not in the avatar (tick 'Arm binder' and Build for Resonite again)");
            else
            {
                binder = m.Bool("Arm binder", false);
                m.Copy(binder, binderNode.activeId, "binder shows");
                if (poseOk && hips != null)
                {
                    // his real hands are kept behind his back (out of sight: the sleeve and the arms in it have bones of their own), free to move a little
                    var rest = new (Vector3 pos, bool ok)[2]; float box = BinderBox(hipsNode, hips, s, hipsNode != null ? GlobalScale(hipsNode) : 1f);
                    for (int i = 0; i < 2; i++)
                    {
                        bool left = i == 0; string sd = left ? "left" : "right";
                        var hd = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        if (hd == null || !BinderHand(desc, left, right, up, fwd, s, xs, out var bp, out var br)) { RLog($"  {sd} hand: the binder pose couldn't be worked out"); continue; }
                        var (np, nr) = NodeFor(hands[i], hd, bp, br);
                        string r = RefSlot(hips, np, nr, (left ? "Left" : "Right") + " hand binder");
                        rest[i] = (hips.InverseTransformPoint(np), r != null);
                        if (r == null || m.boolDriverFloat3 == null) continue;
                        // last in line, so nothing moves the hand after it. Off, its box is endless
                        string f = Filter(hands[i], r, boxType, J("BoxSize", V3(FreeBox), "DefaultPoseReference", Ref(r), "ProcessSimulatedPoses", Yes()), 1, sd + " hand binder");
                        string size = link.MemberId(f, "BoxSize");
                        if (size == null) continue;
                        string d = link.AddComponent(m.state, m.boolDriverFloat3, J("TargetField", Ref(size), "FalseValue", V3(FreeBox), "TrueValue", V3(box)), "binder holds the " + sd + " hand");
                        m.Copy(binder, link.MemberId(d, "State"), "binder -> " + sd + " hand hold");
                    }
                    if (hipsNode != null) ResoStruggle(m, hipsNode, rest);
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
                foreach (var (mn, what, sd) in new[] { (mittL, "left mitt", "L"), (mittR, "right mitt", "R") }) m.Worn(mitts, mn, what, m.CutOff(sd).Append(binder).Append(paws).ToArray());
                string it = m.Item(rsub, "Put on ball mitts", ResoDark);
                link.AddComponent(it, m.setBool, J("TargetValue", Ref(mitts), "SetValue", J("$type", "bool", "value", true)), "mitts on");
                Padlock(m, "BAS_MittPadlockL", mitts, "left mitt padlock");
                Padlock(m, "BAS_MittPadlockR", mitts, "right mitt padlock");
            }

            m.binder = binder; m.mitts = mitts;
            if (paws != null) ResoPaws(m, desc, anim); else RLog("bapper paws: not in the avatar (tick 'Bapper paws' and Build for Resonite again)");
            // fingers shrink into the balls and paws (Resonite's finger posing turns bones, it doesn't scale them)
            if (m.Join("Fingers tucked in", false, mitts, paws) is string tucked && m.boolDriverFloat3 != null)
                foreach (var sd in new[] { "", ".001" })
                    foreach (var f in TuckedFingers)
                    {
                        var fn = m.find(f + sd);
                        if (fn?.scaleId == null) continue;
                        string d = link.AddComponent(m.state, m.boolDriverFloat3, J("TargetField", Ref(fn.scaleId), "FalseValue", RF3(fn.scl), "TrueValue", RF3(fn.scl * 0.12f)), "tucks in " + f + sd);
                        m.Copy(tucked, link.MemberId(d, "State"), "tucked -> " + f + sd);
                    }
            try { ResoWear(m, desc, o); } catch (Exception e) { RLog("collar, hobble, leash, visor FAILED: " + e.Message + "\n" + e.StackTrace); }

            // ---- lockout: with the binder on your own Basaultus menu is hidden, with the mitts (or while another player keeps it locked with the
            // tablet's Lock menu) greyed out. Collar, hobble and leash leave it alone. "Basaultus: who may" always stays
            string rootItem = null, menuItem = null;
            var menuSlotComps = link.SlotComponents(m.menu);
            foreach (var c in menuSlotComps)
            {
                if (c.type.EndsWith("RootContextMenuItem")) rootItem = c.id;
                if (c.type.EndsWith("ContextMenuItemSource")) menuItem = c.id;
            }
            if (binder != null && rootItem != null) m.CopyInverted(binder, link.MemberId(rootItem, "Enabled"), "binder locks your menu");
            string locked = m.Join("Locked in", false, mitts, m.menuLock);
            if (locked != null && menuItem != null) m.CopyInverted(locked, link.MemberId(menuItem, "ButtonEnabled"), "restraints lock your menu");

            if (o.restrainite)
            {
                ResoRestrainite(m, rsub, binder, mitts);
                ResoRestrainiteSpace(m, "bapper paws", paws, ("Prevent Equipping Avatar", -1f), ("Prevent Grabbing", -1f));
                ResoRestrainiteSpace(m, "posture collar", m.collar, ("Prevent Equipping Avatar", -1f));
                ResoRestrainiteSpace(m, "hobble", m.hobble, ("Prevent Equipping Avatar", -1f), ("Prevent Running", -1f), ("Prevent Jumping", -1f));      // how slow: ResoSlowdown
            }
            else RLog("Restrainite switches: turned off in the Basaultus window");
        }

        // where the binder pose puts a hand in the pose the scene is in now: worked out on the body mesh's bind pose (the pose the sleeve
        // was modelled on), then carried along with the shoulder
        static bool BinderHand(VRCAvatarDescriptor desc, bool left, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero; rot = Quaternion.identity;
            var body = FindBody(desc);
            if (body == null || body.sharedMesh == null) return false;
            string sfx = left ? "" : ".001"; var bones = body.bones; var bind = body.sharedMesh.bindposes; var root = desc.transform;
            bool Bind(string name, out Matrix4x4 m, out Transform t)
            {
                int i = Array.FindIndex(bones, b => b != null && b.name == name);
                bool ok = i >= 0 && i < bind.Length;
                m = ok ? body.transform.localToWorldMatrix * bind[i].inverse : Matrix4x4.identity; t = ok ? bones[i] : null;
                return ok;
            }
            if (!Bind("shoulder.L" + sfx, out var mS, out var shoulder) || !Bind("upper_arm.L" + sfx, out var m1, out _) || !Bind("forearm.L" + sfx, out var m2, out _) || !Bind("hand.L" + sfx, out var m3, out _)) return false;
            Vector3 p1 = m1.GetColumn(3), p2 = m2.GetColumn(3), p3 = m3.GetColumn(3);
            BinderTurn(left, p1, p2, p3, v => ModelPoint(root, right, up, fwd, s, xs, v), v => ModelDir(right, up, fwd, xs, v), out _, out var fore, out var elbow);
            var hand = elbow + fore * (p3 - p2);
            pos = shoulder.TransformPoint(mS.inverse.MultiplyPoint3x4(hand));
            rot = shoulder.rotation * Quaternion.Inverse(mS.rotation) * fore * m3.rotation;
            return true;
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
            float g = 1f; for (var x = n; x != null; x = x.parent) g *= x.scl.y;
            // a hand's width around the padlock; lasers reach it too. (It must not be a Trigger collider: touches pass through those.)
            if (TouchArea(m, n, Vector3.zero, 0.1f / Mathf.Max(g, 1e-6f), true, false, what) == null) return;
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
            if (clipType == null || player == null) return;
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
            // the nose's radius in the head's own units (g is world scale: take the avatar's own size back out)
            TouchArea(m, new RNode { id = nose }, Vector3.zero, 0.07f * s * m.av.scl.y / Mathf.Max(g, 1e-6f), false, true, "nose");
            var list = new List<object>();
            foreach (var c in clips)
                list.Add(J("$type", "syncObject", "members", J("Clip", Ref(c), "Weight", J("$type", "float", "value", 1f),
                    "MinVolume", J("$type", "float", "value", 0.8f), "MaxVolume", J("$type", "float", "value", 1f),
                    "MinSpeed", J("$type", "float", "value", 0.94f), "MaxSpeed", J("$type", "float", "value", 1.08f))));
            link.AddComponent(nose, player, J("PressedClips", J("$type", "list", "elements", list)), $"nose squeak ({clips.Count} sounds)");
        }
    }
}
