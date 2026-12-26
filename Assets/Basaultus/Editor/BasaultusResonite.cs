// Basaultus pooltoy -> Resonite, through ResoniteLink (Resonite's official WebSocket API: Session > Enable ResoniteLink).
//
// 1. "Build for Resonite": the normal build with everything VRChat-only switched off (no restriction proxies, so every
//    mesh is skinned to the real skeleton), then a ResoniteBipedAvatarDescriptor for the Resonite Unity SDK if it's
//    installed, with its viewpoint on the printed eyes.
// 2. The Resonite SDK sends the scene (model, materials, skeleton, horns, gear, handles, jiggle bones).
//    "Build, send and set up in Resonite" does 1-3 in one click, from a clean state every time (BasaultusResoniteSend.cs).
// 3. "Add Basaultus systems in Resonite": connects to ResoniteLink, finds the avatar by name and adds what the SDK can't
//    convert: Dynamic Bone Chains (tail, pecs, horns, muscle jiggle) and a Basaultus context menu (inflate levels,
//    horns and gear toggles) driving the blend shapes and slots directly. Re-running replaces what it added.
// Every component type and member is checked against Resonite's own definitions (ResoniteLink reflection) before use,
// and every step goes to Logs/BasaultusResonite.log, so a mismatch is skipped and reported instead of breaking the build.
// No dependency on the SDK at compile time: this file talks to ResoniteLink itself.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        public const string ResoniteLogPath = "Logs/BasaultusResonite.log";
        const string RestrainitePasswordPref = "Basaultus.RestrainitePassword";
        const string FE = "[FrooxEngine]FrooxEngine.";

        // ============================================================================================ window section
        public static void DrawResoniteGUI(VRCAvatarDescriptor avatar, SkinnedMeshRenderer body, Options opt)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Resonite", EditorStyles.boldLabel);
            bool sdk = ResoniteDescriptorType() != null;
            EditorGUILayout.HelpBox(
                "In Resonite: Session > Settings > Enable ResoniteLink. Then click the big button: it builds him, replaces the old copy in the world, " +
                "sends the new one, checks that every part arrived and adds his systems. Equip him in Resonite when it's done.\n" +
                "Leave the SDK's Realtime Mode off: it breaks the link during a build (the buttons here stop it).\n" +
                (sdk ? "Resonite Unity SDK: found." : "Resonite Unity SDK: not installed (Window > Package Manager > + > Add package from git URL)."),
                MessageType.None);
            using (new EditorGUI.DisabledScope(avatar == null || body == null))
            {
                int port = EditorPrefs.GetInt("Basaultus.ResonitePort", 0);
                int np = EditorGUILayout.IntField(new GUIContent("ResoniteLink port", "The number Resonite shows under Session > Settings after Enable ResoniteLink. The big button finds it by itself when only one world has it on."), port);
                if (np != port) EditorPrefs.SetInt("Basaultus.ResonitePort", np);
                string defName = avatar != null ? avatar.gameObject.name : "";
                string an = EditorPrefs.GetString("Basaultus.ResoniteAvatarName", "");
                string nn = EditorGUILayout.TextField(new GUIContent("Avatar name in Resonite", "The avatar's slot name in Resonite. Leave empty to use the name of the avatar in this scene."), an);
                if (nn != an) EditorPrefs.SetString("Basaultus.ResoniteAvatarName", nn);
                opt.resoniteGravity = EditorGUILayout.Slider(new GUIContent("Jiggle weight (sag)",
                    "How much the pecs, muscles and tail sag at rest in Resonite (9.81 = a little, natural; higher sags more; 0 = none). The horns always float. " +
                    "How long everything bounces is in Resonite's own menu: Basaultus > Jiggle."), opt.resoniteGravity, 0f, 30f);
                opt.restrainite = EditorGUILayout.Toggle(new GUIContent("Restrainite switches",
                    "For wearers who have the Restrainite mod: a locked arm binder or ball mitts also block switching avatar and opening the dash, the mitts " +
                    "block grabbing, and Restraints > Full lockout blocks the context menu too. Does nothing without the mod, and only what you allow in " +
                    "its settings can be restricted. Applied by 'Add Basaultus systems in Resonite'."), opt.restrainite);
                if (opt.restrainite)
                {
                    string pw = EditorPrefs.GetString(RestrainitePasswordPref, "");
                    string npw = EditorGUILayout.TextField(new GUIContent("Restrainite password",
                        "Only if you set a password in Restrainite's settings: the same one here. It isn't secret: it's stored on the avatar, where others can read it. " +
                        "Don't reuse a real password."), pw);
                    if (npw != pw) EditorPrefs.SetString(RestrainitePasswordPref, npw);
                }
                float h = EditorPrefs.GetFloat("Basaultus.ResoniteHeight", 5f);
                float nh = EditorGUILayout.FloatField(new GUIContent("Height in Resonite (m)",
                    "Resizes the avatar in Resonite to this height (top of the head), every time you click a Resonite button below. 0 = leave its size alone. " +
                    "Basaultus is about 2.7 m at his own size; around 1.8 m is human height."), h);
                if (!Mathf.Approximately(nh, h)) EditorPrefs.SetFloat("Basaultus.ResoniteHeight", Mathf.Max(0f, nh));
                float wh = EditorPrefs.GetFloat(WearerHeightPref, 1.80f) * 100f;
                float nwh = EditorGUILayout.FloatField(new GUIContent("Your own height (cm)",
                    "So his arms are straight when yours are: your hands are stretched out to where his would be. 5 ft 11 is 180. In Resonite: Basaultus > Arm reach."), wh);
                if (!Mathf.Approximately(nwh, wh)) EditorPrefs.SetFloat(WearerHeightPref, Mathf.Clamp(nwh, 50f, 250f) * 0.01f);
                using (new EditorGUI.DisabledScope(!sdk))
                    if (GUILayout.Button(new GUIContent("Build, send and set up in Resonite", "Everything in one click. Asks before it deletes an older copy of him from the world."), GUILayout.Height(34)))
                    {
                        try { SendToResonite(avatar, body, np, string.IsNullOrWhiteSpace(nn) ? defName : nn.Trim(), opt); }
                        catch (Exception e)
                        {
                            RLog("FAILED: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                            Debug.LogException(e);
                            EditorUtility.DisplayDialog("Basaultus", "Sending to Resonite stopped: " + e.Message + "\n\nDetails: " + ResoniteLogPath, "OK");
                        }
                        finally { EditorUtility.ClearProgressBar(); }
                        GUIUtility.ExitGUI();
                    }
                EditorGUILayout.LabelField("Or step by step", EditorStyles.miniBoldLabel);
                if (GUILayout.Button("Resonite 1 - Build for Resonite"))
                {
                    try { BuildForResonite(avatar, body, opt); }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        EditorUtility.DisplayDialog("Basaultus", "Build for Resonite failed: " + e.Message + "\n\nSee " + BuildLogPath, "OK");
                    }
                    GUIUtility.ExitGUI();
                }
                EditorGUILayout.LabelField("Resonite 2 - in the Resonite SDK window: connect, then Send Current Scene", EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(np <= 0))
                {
                    using (new EditorGUI.DisabledScope(nh <= 0f))
                        if (GUILayout.Button("Resize the avatar in Resonite only"))
                        {
                            try { ResizeInResonite(avatar, body, np, string.IsNullOrWhiteSpace(nn) ? defName : nn.Trim(), nh); }
                            catch (Exception e)
                            {
                                RLog("FAILED: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                                Debug.LogException(e);
                                EditorUtility.DisplayDialog("Basaultus", "Resizing in Resonite failed: " + e.Message + "\n\nSee " + ResoniteLogPath, "OK");
                            }
                            finally { EditorUtility.ClearProgressBar(); }
                            GUIUtility.ExitGUI();
                        }
                    if (GUILayout.Button("Resonite 3 - Add Basaultus systems in Resonite", GUILayout.Height(26)))
                    {
                        try { AddSystemsInResonite(avatar, body, np, string.IsNullOrWhiteSpace(nn) ? defName : nn.Trim(), opt); }
                        catch (Exception e)
                        {
                            RLog("FAILED: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                            Debug.LogException(e);
                            EditorUtility.DisplayDialog("Basaultus", "Adding the systems in Resonite failed: " + e.Message + "\n\nSee " + ResoniteLogPath, "OK");
                        }
                        finally { EditorUtility.ClearProgressBar(); }
                        GUIUtility.ExitGUI();
                    }
                }
                if (File.Exists(ResoniteLogPath) && GUILayout.Button("Show Resonite log")) EditorUtility.RevealInFinder(ResoniteLogPath);
            }
        }

        // ============================================================================================ 1. build for Resonite
        public static void BuildForResonite(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            int live = StopSdkRealtime();
            if (live > 0) Debug.Log("[Basaultus] Stopped the Resonite SDK's Realtime Mode: it breaks the link while a build runs.");
            var r = o.Clone();
            // VRChat-only systems off: no proxy skeleton (constraints don't convert), no contacts/shader/animator tricks
            r.restrictArms = r.restrictLegs = r.restrictHead = false;
            r.slowWalking = false; r.smoothWalkAnim = false; r.vinylVoice = false; r.visionLimiter = false;
            r.eyeView = false; r.blindness = false; r.insideBlackout = false; r.worldSquish = false; r.squish = false;
            r.wallPress = r.slosh = r.touchSignals = false;   // the pump, binder, mitts, collar... stay: Resonite drives them (BasaultusResoniteGear.cs)
            r.latexSkin = false; r.limbCreaks = false; r.noseSqueak = false; r.physBones = false; r.touchFollowsVisibleHands = false;
            r.handleGrab = false; r.uploadUpright = true; r.resoniteMode = true;
            r.muscleJiggle = false;                           // the squish bones wobble all over (BasaultusResoniteBody.cs)
            Build(desc, body, r);
            if (r.limbPortals)
            {
                SplitPastCuts(body, "Body");
                SplitPastCuts(desc.transform.Find(Prefix + "Handles")?.GetComponent<SkinnedMeshRenderer>(), "Handles");
                AssetDatabase.SaveAssets();
            }
            SwapToResoniteMaterials(desc.transform);
            AddResoniteDescriptor(desc);
            Debug.Log("[Basaultus] Built for Resonite. Send it with the Resonite SDK, then click 'Add Basaultus systems in Resonite'.");
        }

        static Type ResoniteDescriptorType() =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => { try { return a.GetType("ResoniteSDK.ResoniteBipedAvatarDescriptor", false); } catch { return null; } })
                .FirstOrDefault(t => t != null);

        static void AddResoniteDescriptor(VRCAvatarDescriptor desc)
        {
            var t = ResoniteDescriptorType();
            if (t == null) { Debug.Log("[Basaultus] Resonite Unity SDK not installed: skipped the Resonite avatar descriptor."); return; }
            var c = desc.GetComponent(t) ?? Undo.AddComponent(desc.gameObject, t);
            const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var anim = desc.GetComponent<Animator>();
            t.GetField("Biped", BF)?.SetValue(c, anim);
            t.GetMethod("EnsureReferencesExist", BF, null, Type.EmptyTypes, null)?.Invoke(c, null);
            try { t.GetMethod("TryPositionReferences", BF, null, Type.EmptyTypes, null)?.Invoke(c, null); } catch (Exception e) { Debug.LogWarning("[Basaultus] Resonite references: " + e.Message); }
            if (t.GetField("ViewpointReference", BF)?.GetValue(c) is Transform vp)
            {
                Undo.RecordObject(vp, "Resonite viewpoint");
                vp.position = desc.transform.TransformPoint(desc.ViewPosition);          // on the printed eyes, straightened pose
            }
            EditorUtility.SetDirty(c);
            Debug.Log("[Basaultus] Resonite avatar descriptor set up (viewpoint on the printed eyes). Check the hand references in the Scene view.");
        }

        // ============================================================================================ 3. systems over ResoniteLink
        class RNode
        {
            public string id, name, activeId; public RNode parent;
            public Vector3 pos, scl = Vector3.one; public Quaternion rot = Quaternion.identity; public string scaleId, posId, rotId;
            public List<(string type, string id)> comps = new List<(string, string)>();
            public List<RNode> children = new List<RNode>();
        }

        public static void AddSystemsInResonite(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, int port, string avatarName, Options o, string justSent = null)
        {
            if (justSent == null) File.WriteAllText(ResoniteLogPath, $"Basaultus -> Resonite {DateTime.Now:yyyy-MM-dd HH:mm:ss}  port {port}  avatar '{avatarName}'\n");
            string note = "";
            using (var link = new ResoLink())
            {
                Progress("connecting", 0.02f);
                link.Connect(port);
                var sess = link.Send(J("$type", "requestSessionData"));
                RLog($"connected: Resonite {Str(sess, "resoniteVersion")}, ResoniteLink {Str(sess, "resoniteLinkVersion")}");

                Progress("finding the avatar", 0.06f);
                RNode av; HashSet<string> missing;
                if (justSent != null)
                {
                    av = LoadTree(link, justSent);
                    missing = BuiltParts(desc.transform); missing.ExceptWith(NamesIn(av));
                }
                else
                {
                    var best = BestCopy(link, avatarName, desc.transform, out missing);
                    if (best == null) throw new Exception($"No slot named '{avatarName}' in the Resonite world. Click 'Build, send and set up in Resonite', or type its name in 'Avatar name in Resonite'.");
                    av = best.tree;
                }
                string avId = av.id;
                int parts = BuiltParts(desc.transform).Count;
                if (parts == 0) throw new Exception("The avatar in this Unity scene has no Basaultus parts on it yet. Click 'Build, send and set up in Resonite'.");
                if (missing.Count > 0)
                {
                    RLog($"missing {missing.Count} of {parts} built parts: {string.Join(", ", missing.OrderBy(n => n).Take(40))}");
                    if (missing.Count * 4 > parts)
                        throw new Exception($"The copy of him in Resonite is incomplete: {missing.Count} of {parts} parts from the build aren't on it, so nothing was added.\n\n" +
                            "Click 'Build, send and set up in Resonite' to send a fresh one.");
                    note = $"\n\n{missing.Count} of {parts} parts didn't arrive ({string.Join(", ", missing.OrderBy(n => n).Take(4))}{(missing.Count > 4 ? ", ..." : "")}). Send him again if something looks wrong.";
                }
                var byName = new Dictionary<string, List<RNode>>();
                void Index(RNode n) { if (n.name != null) { if (!byName.TryGetValue(n.name, out var l)) byName[n.name] = l = new List<RNode>(); l.Add(n); } foreach (var c in n.children) Index(c); }
                Index(av);
                RNode Find(string n) => byName.TryGetValue(n, out var l) ? l[0] : null;
                RLog($"avatar slot {avId}: {byName.Count} names in its hierarchy");
                float target = EditorPrefs.GetFloat("Basaultus.ResoniteHeight", 5f);
                if (target > 0f) Resize(link, av, desc, body, target);

                // ---- remove what an earlier run added
                Progress("removing the previous Basaultus systems", 0.1f);
                foreach (var old in av.children.Where(c => c.name == "BAS_Resonite").ToList()) link.Op(J("$type", "removeSlot", "slotId", old.id), "remove old BAS_Resonite");
                var chains = PhysicsChains(byName, o);
                foreach (var (node, _) in chains)
                    foreach (var c in node.comps.Where(c => c.type.Contains("DynamicBoneChain")).ToList())
                        link.Op(J("$type", "removeComponent", "componentId", c.id), "remove old Dynamic Bone Chain on " + node.name);

                // ---- physics
                int made = 0, i = 0;
                reportedChains.Clear(); madeChains.Clear(); madeSquish.Clear();
                string dbcType = link.ResolveType("DynamicBoneChain");
                foreach (var (node, p) in chains)
                {
                    Progress("Dynamic Bone Chain on " + node.name, 0.15f + 0.5f * (i++ / (float)Math.Max(1, chains.Count)));
                    if (dbcType != null && AddBoneChain(link, dbcType, node, p, o.resoniteGravity)) made++;
                }
                RLog($"Dynamic Bone Chains: {made} of {chains.Count}");

                // ---- context menu + drivers
                Progress("context menu", 0.7f);
                BuildResoniteMenu(link, av, Find, desc, body, o);
                RLog("DONE");
            }
            EditorUtility.DisplayDialog("Basaultus", (justSent != null ? "Built, sent and set up in Resonite. Equip him there" : "Systems added in Resonite. Equip (or re-equip) the avatar there") +
                " and open your context menu: there's a Basaultus item with the inflation levels and toggles." + note + "\n\nDetails: " + ResoniteLogPath, "OK");
        }

        // ---- size: measure the head's height in the avatar's own space (slot transforms from ResoniteLink), compare with
        //      the same head in Unity to get the full height, and set the avatar root's scale so the top of the head is at the target
        public static void ResizeInResonite(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, int port, string avatarName, float target)
        {
            File.WriteAllText(ResoniteLogPath, $"Basaultus -> Resonite resize {DateTime.Now:yyyy-MM-dd HH:mm:ss}  port {port}  avatar '{avatarName}'  height {target} m\n");
            int changed = 0, same = 0, unmeasured = 0;
            using (var link = new ResoLink())
            {
                Progress("connecting", 0.1f);
                link.Connect(port);
                Progress("finding the avatar", 0.3f);
                var ids = FindCopies(link, new[] { avatarName }).Select(c => c.id).ToList();
                if (ids.Count == 0) { string one = FindSlot(link, avatarName); if (one != null) ids.Add(one); }
                if (ids.Count == 0) throw new Exception($"No slot named '{avatarName}' in the Resonite world.");
                foreach (var id in ids)
                {
                    float was = Resize(link, LoadTree(link, id), desc, body, target);
                    if (was <= 0f) unmeasured++; else if (Mathf.Abs(was - target) < 0.005f * target) same++; else changed++;
                }
            }
            string say = changed > 0 ? $"Resized to {target:0.##} m{(changed > 1 ? $" ({changed} copies)" : "")}. If you're wearing him, take him off and put him back on so Resonite measures him again."
                       : same > 0 ? $"He's already {target:0.##} m tall, so nothing changed. Type another height in 'Height in Resonite' to change it."
                       : "Couldn't measure him in Resonite, so his size wasn't changed.";
            EditorUtility.DisplayDialog("Basaultus", say + "\n\nThis button only changes his size. To update the avatar itself, click 'Build, send and set up in Resonite'.\n\nDetails: " + ResoniteLogPath, "OK");
        }

        // returns the height he had before, or 0 if it couldn't be measured
        static float Resize(ResoLink link, RNode av, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, float target)
        {
            var anim = desc.GetComponent<Animator>();
            var head = anim != null && anim.isHuman ? HumanBone(anim, HumanBodyBones.Head) : null;
            if (head == null) { RLog("resize skipped: no humanoid head in Unity"); return 0f; }
            // Unity: head height and full height (top of the body mesh) in the avatar's own space
            var root = desc.transform;
            float hU = root.InverseTransformPoint(head.position).y;
            float topU = body != null ? root.InverseTransformPoint(body.bounds.max).y : hU * 1.25f;
            if (hU <= 1e-4f || topU <= 1e-4f) { RLog("resize skipped: couldn't measure the Unity avatar"); return 0f; }
            // Resonite: walk from the avatar root to the head slot multiplying local transforms
            RNode FindN(RNode n, string name) { if (n.name == name) return n; foreach (var c in n.children) { var r = FindN(c, name); if (r != null) return r; } return null; }
            var hn = FindN(av, head.name);
            if (hn == null) { RLog($"resize skipped: no slot '{head.name}' under the avatar"); return 0f; }
            var chain = new List<RNode>();
            for (var n = hn; n != null && n != av; n = n.parent) chain.Add(n);
            chain.Reverse();
            var m = Matrix4x4.identity;
            foreach (var n in chain) m = m * Matrix4x4.TRS(n.pos, n.rot, n.scl);
            float hR = m.MultiplyPoint3x4(Vector3.zero).y;
            if (hR <= 1e-5f) { RLog($"resize skipped: head height in Resonite measured {hR}"); return 0f; }
            float fullR = hR * topU / hU;                       // full height at scale 1, in the avatar's own space
            float k = target / fullR;
            RLog($"size: head {hR:0.###} m in Resonite (Unity {hU:0.###}), full height {fullR * av.scl.y:0.##} m now -> {target:0.##} m, root scale {av.scl.y:0.####} -> {k:0.####}");
            link.Op(J("$type", "updateSlot", "data", J("id", av.id, "scale", J("$type", "float3", "value", J("x", k, "y", k, "z", k)))), $"resize avatar to {target:0.##} m");
            float before = fullR * av.scl.y;
            av.scl = Vector3.one * k;
            return before;
        }

        // How each part moves, in terms you can picture. Resonite's DynamicBoneChain works in real units (read in FrooxEngine's
        // DynamicBoneChain.Simulate, simulated in tools/jiggle_sim.py): Elasticity is a spring in 1/s² (its default is 100), Damping is in 1/s
        // (default 5). VRChat's 0..1 numbers there mean no spring at all: parts hang limp or drift and never bounce.
        //   Elasticity   = (2 pi hz)²                       Damping   = 2 damping (2 pi hz)
        //   InertiaForce = Damping (1 - carry)              cancels the drag of moving at a steady speed: only starts, stops and turns swing him
        //   Stiffness    = 1 - sin(swing / 2)               the furthest a segment can lean from its rest direction
        //   Gravity      = just enough to lean by `lean` at rest, 9.81 at most
        struct BoneFeel
        {
            public float hz;         // bounces per second
            public float damping;    // 0 = rings forever, 1 = no bounce at all (0.08: about 4 bounces)
            public float swing;      // furthest swing, degrees
            public float carry;      // 0..1, how much of the body's movement the part simply follows
            public float lean;       // sag at rest, degrees
            public float ball;       // squish: what a hand bumps into, as a share of the segment's length
            public bool grab, hangs; // hangs: a drip, free to swing right down
            public string what;
            public float Elasticity { get { float w = 2f * Mathf.PI * hz; return w * w; } }
            public float Damping => 4f * Mathf.PI * hz * damping;
            public float InertiaForce => Damping * (1f - carry);
            public float Stiffness => hangs ? 0.05f : 1f - Mathf.Sin(0.5f * swing * Mathf.Deg2Rad);
            public float Gravity(float segment, float slider) => (hangs ? 9.81f : Mathf.Min(9.81f, Elasticity * segment * Mathf.Tan(lean * Mathf.Deg2Rad))) * slider / 9.81f;
        }

        static List<(RNode node, BoneFeel feel)> PhysicsChains(Dictionary<string, List<RNode>> byName, Options o)
        {
            var list = new List<(RNode, BoneFeel)>();
            void Add(string name, BoneFeel f) { if (byName.TryGetValue(name, out var l)) list.Add((l[0], f)); else RLog($"  (no slot '{name}': skipped)"); }
            float w = Mathf.Clamp01(o.hornWobble);
            // air-filled horns: slow, and the wobble runs along them for a long time; they float, so no sag
            var horn = new BoneFeel { hz = Mathf.Lerp(1.9f, 1.2f, w), damping = Mathf.Lerp(0.4f, 0.13f, w), swing = 20f, carry = 0.3f, lean = 0f, grab = true, what = "horn" };
            if (o.hornsSpikes) foreach (var n in new[] { "BAS_HornL", "BAS_HornR" }) Add(n, horn);
            Add("spine.006", new BoneFeel { hz = 0.9f, damping = 0.3f, swing = 22f, carry = 0.3f, lean = 6f, grab = true, what = "tail" });
            if (!byName.Keys.Any(k => k.StartsWith(SquishPrefix))) foreach (var n in new[] { "breast.L", "breast.L.001" }) Add(n, new BoneFeel { hz = 1.9f, damping = 0.075f, swing = 28f, carry = 0.2f, lean = 6f, grab = true, what = "pec" });
            foreach (var p in SquishSpots) if (byName.TryGetValue(SquishPrefix + p.name, out var l)) list.Add((l[0], SquishFeel(p)));
            if (o.muscleJiggle)
            {
                var jig = new BoneFeel { hz = 2.5f, damping = 0.085f, swing = 24f, carry = 0.2f, lean = 4f, grab = false, what = "muscle" };
                foreach (var kv in byName)
                    if (kv.Key.StartsWith("BAS_Jiggle_") && !kv.Key.EndsWith("_Tip") && kv.Value[0].children.Any(c => c.name != null && c.name.EndsWith("_Tip")))
                        list.Add((kv.Value[0], jig));
            }
            return list;
        }

        // average length of the chain's segments in the world (m): sag depends on it, bounce speed doesn't
        static float SegmentLength(RNode node)
        {
            float scale = 1f, sum = 0f; int n = 0;
            for (var a = node; a != null; a = a.parent) scale *= Mathf.Abs(a.scl.y);
            for (var b = node; b.children.Count > 0 && n < 40; b = b.children[0], n++) { sum += b.children[0].pos.magnitude * scale; scale *= Mathf.Abs(b.children[0].scl.y); }
            return n > 0 ? sum / n : 0.2f;
        }

        // this run's chains, for the in-game Jiggle menu
        static readonly List<(string id, BoneFeel feel)> madeChains = new List<(string, BoneFeel)>();
        static readonly HashSet<string> reportedChains = new HashSet<string>();
        static readonly Dictionary<string, string> madeSquish = new Dictionary<string, string>();   // spot -> its chain
        static bool AddBoneChain(ResoLink link, string dbcType, RNode node, BoneFeel f, float gravity, JObj extra = null)
        {
            var def = link.Def(dbcType);
            var m = new JObj();
            void F(string name, string kind, object v) { if (!def.HasMember(name)) return; m.RemoveAll(kv => kv.Key == name); m.Set(name, J("$type", kind, "value", v)); }
            float seg = SegmentLength(node), g = f.Gravity(seg, gravity);
            F("Inertia", "float", f.carry); F("InertiaForce", "float", f.InertiaForce); F("Damping", "float", f.Damping);
            F("Elasticity", "float", f.Elasticity); F("Stiffness", "float", f.Stiffness); F("IsGrabbable", "bool", f.grab);
            F("SimulateTerminalBones", "bool", false);                         // every chain here ends in a tip of its own
            // these bones sit inside (or right against) the body: colliding with your own body/head shoves them around
            F("CollideWithOwnBody", "bool", false); F("CollideWithHead", "bool", false); F("CollideWithBody", "bool", false);
            if (f.what == "muscle" || f.what == "pec")
            {
                F("DynamicPlayerCollision", "bool", false);
                F("CollideWithLeftHand", "bool", false); F("CollideWithRightHand", "bool", false);
                F("BaseBoneRadius", "float", 0.01f);
            }
            if (f.what.StartsWith("squish"))
            {
                // anyone's hands, head and body press in; his own hands count where you see them (ResoHandTouch), not where the controllers are
                foreach (var n in new[] { "DynamicPlayerCollision", "CollideWithLeftHand", "CollideWithRightHand", "CollideWithHead", "CollideWithBody", "IgnoreOwnLeftHand", "IgnoreOwnRightHand" }) F(n, "bool", true);
                F("BaseBoneRadius", "float", f.ball * node.children[0].pos.magnitude);
            }
            if (f.what == "binder") { F("DynamicPlayerCollision", "bool", false); F("CollideWithLeftHand", "bool", false); F("CollideWithRightHand", "bool", false); }
            if (def.HasMember("Gravity"))                                     // Resonite's default is none: set it, down
            {
                string gt = Str(Get(def.Members["Gravity"], "valueType"), "type") ?? "";
                if (gt.Contains("float3")) m.Set("Gravity", J("$type", "float3", "value", J("x", 0f, "y", -g, "z", 0f)));
                else if (gt.Contains("float") || gt.Contains("Single")) m.Set("Gravity", J("$type", "float", "value", g));
                else RLog($"  Gravity member type {gt}: left at default");
            }
            if (extra != null) foreach (var kv in extra) if (def.HasMember(kv.Key)) { m.RemoveAll(x => x.Key == kv.Key); m.Set(kv.Key, kv.Value); }
            for (var b = node; b.children.Count > 0; b = b.children[0])
                if (b.children.Count > 1) RLog($"  note: {b.name} has {b.children.Count} children ({string.Join(", ", b.children.Select(c => c.name))}); Resonite only turns a bone that has one");
            string cid = link.NewId("dbc");
            if (!link.Op(J("$type", "addComponent", "containerSlotId", node.id, "data", J("id", cid, "componentType", dbcType, "members", m)), $"Dynamic Bone Chain ({f.what}) on {node.name}"))
                return false;
            madeChains.Add((cid, f)); if (f.what.StartsWith("squish")) madeSquish[node.name.Substring(SquishPrefix.Length)] = cid;
            // "Setup From Children" fills the bone list from the chain under this slot
            var method = def.Method("SetupFromChildren");
            if (method == null) { RLog("  no SetupFromChildren method on DynamicBoneChain; methods: " + string.Join(", ", def.MethodNames())); return true; }
            var args = new JObj();
            foreach (var (pname, ptype) in method)
            {
                if (ptype.Contains("Slot")) args.Set(pname, J("$type", "reference", "targetID", node.id));
                else if (ptype.Contains("Boolean") || ptype == "bool") args.Set(pname, J("$type", "bool", "value", false));
                else RLog($"  SetupFromChildren parameter {pname}: {ptype} (left out)");
            }
            link.Op(J("$type", "callSyncMethod", "targetID", cid, "methodName", "SetupFromChildren", "arguments", args), "  Setup From Children");
            if (reportedChains.Add(f.what))                                    // once per kind: what Resonite ended up with
            {
                var cm = Get(link.Component(cid), "members");
                string Show(string k) { var v = Get(cm, k); return v == null ? "-" : ToJson(Get(v, "value") ?? Get(v, "elements") ?? v); }
                RLog($"  {f.what} chain now: {f.hz:0.##} bounces/s, segments {seg:0.###} m, Elasticity {Show("Elasticity")}, Damping {Show("Damping")}, Stiffness {Show("Stiffness")}, " +
                     $"Inertia {Show("Inertia")}, InertiaForce {Show("InertiaForce")}, Gravity {Show("Gravity")}, bones {(Get(cm, "Bones", "elements") as List<object>)?.Count.ToString() ?? "?"}");
            }
            return true;
        }

        static void BuildResoniteMenu(ResoLink link, RNode av, Func<string, RNode> find, VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            string vfFloat = link.ResolveType("ValueField", "float"), vfBool = link.ResolveType("ValueField", "bool");
            string copyFloat = link.ResolveType("ValueCopy", "float"), copyBool = link.ResolveType("ValueCopy", "bool");
            string setFloat = link.ResolveType("ButtonValueSet", "float"), toggle = link.ResolveType("ButtonToggle");
            string cmis = link.ResolveType("ContextMenuItemSource"), sub = link.ResolveType("ContextMenuSubmenu"), rootItem = link.ResolveType("RootContextMenuItem");
            if (new[] { vfFloat, vfBool, copyFloat, copyBool, setFloat, toggle, cmis, sub, rootItem }.Any(t => t == null))
            { RLog("menu skipped: a component type wasn't found (see above)"); return; }

            string sys = link.AddSlot(av.id, "BAS_Resonite");
            string state = link.AddSlot(sys, "State");

            // ---- state fields
            string inflate = link.AddComponent(state, vfFloat, new JObj(), "Inflate value");
            string inflateField = link.MemberId(inflate, "Value"), flatField = null;
            var m = new ResoMenu { link = link, av = av, find = find, sys = sys, state = state, cmis = cmis, sub = sub, setFloat = setFloat, toggle = toggle, vfBool = vfBool, vfFloat = vfFloat, copyBool = copyBool };
            if (inflateField != null && !ResoAirValue(m, inflateField, out flatField)) RLog("air: a component type is missing, so he inflates but can't go flat or be pumped");
            m.inflated = inflateField; m.flat = flatField;
            var toggles = new List<(string label, string slotName)>();
            if (o.hornsSpikes) toggles.Add(("Horns", "BAS_HornsSpikes"));
            if (o.breathingGear) toggles.Add(("Breathing gear", "BAS_DroneGear"));
            if (o.handles) toggles.Add(("Handles", "BAS_Handles"));
            var boolFields = new List<(string label, string field, string slotName)>();
            foreach (var (label, sn) in toggles)
            {
                if (find(sn) == null) { RLog($"  toggle '{label}': no slot {sn}, skipped"); continue; }
                string c = link.AddComponent(state, vfBool, J("Value", J("$type", "bool", "value", true)), label + " value");
                string f = link.MemberId(c, "Value");
                if (f != null) boolFields.Add((label, f, sn));
            }

            // ---- drivers: inflation -> blend shapes, toggles -> slot active
            if (inflateField != null)
            {
                var targets = new List<(string what, string slot)> { ("body", body != null ? body.gameObject.name : null), ("horns", "BAS_HornsSpikes"),
                                                                     ("handles", "BAS_Handles"), ("breathing gear", "BAS_DroneGear") };
                foreach (var limb in SplitOrder) foreach (var kind in new[] { "Body", "Handles" }) targets.Add(($"{kind.ToLowerInvariant()} past {limb}", SplitName(limb, kind)));
                targets.Add(("arm binder", "BAS_ArmBinder")); targets.Add(("left ball mitt", "BAS_BallMittL")); targets.Add(("right ball mitt", "BAS_BallMittR")); targets.Add(("left bapper paw", "BAS_BapperPawL")); targets.Add(("right bapper paw", "BAS_BapperPawR"));
                targets.Add(("posture collar", "BAS_PostureCollar")); targets.Add(("hobble", "BAS_Hobble")); targets.Add(("visor", "BAS_Visor")); targets.Add(("visor screen", "BAS_VisorScreen"));
                targets.Add(("robot boots", "BAS_RobotLegsBoots")); targets.Add(("robot gloves", "BAS_RobotArmsGloves"));
                foreach (var (what, sn) in targets)
                {
                    var n = sn != null ? find(sn) : null;
                    if (n == null) continue;
                    var smr = n.comps.FirstOrDefault(c => c.type.EndsWith("SkinnedMeshRenderer"));
                    if (smr.id == null) { RLog($"  {what}: no SkinnedMeshRenderer on {sn}"); continue; }
                    string w = link.BlendShapeWeightId(smr.id, 0);
                    if (w == null) { RLog($"  {what}: no blend shape weight on {sn}"); continue; }
                    link.AddComponent(state, copyFloat, J("Source", Ref(inflateField), "Target", Ref(w)), $"inflation drives {what}");
                    int fk = flatField == null ? -1 : desc.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == sn)?.sharedMesh?.GetBlendShapeIndex("Flat") ?? -1;
                    if (fk > 0 && link.BlendShapeWeightId(smr.id, fk) is string fw) link.AddComponent(state, copyFloat, J("Source", Ref(flatField), "Target", Ref(fw)), $"going flat drives {what}");
                }
            }
            // the relief of his skin follows the air: taut when full, deeper folds when limp
            if (m.airShown != null && body != null && m.find(body.gameObject.name) is RNode bn && FirstMaterial(link, bn) is string skin)
                m.Gradient("float", m.airShown, link.MemberId(skin, "NormalScale"), "folds follow his air", (-1f, RF(1.7f)), (0f, RF(1f)), (1f, RF(0.75f)));
            foreach (var (label, f, sn) in boolFields)
            {
                var n = find(sn);
                if (n?.activeId == null) { RLog($"  {label}: no active field on {sn}"); continue; }
                link.AddComponent(state, copyBool, J("Source", Ref(f), "Target", Ref(n.activeId)), $"{label} toggle drives {sn}");
                if (sn == "BAS_DroneGear") m.gear = f;
            }

            // ---- the context menu: Basaultus > Inflate 0 / 25 / 50 / 75 / 100 %, toggles
            string menu = link.AddSlot(sys, "Basaultus Menu");
            string menuItem = link.AddComponent(menu, cmis, new JObj(), "menu item");
            link.SetLabel(menuItem, "Basaultus", new Color(0.94f, 0.41f, 0.06f));
            link.AddComponent(menu, sub, J("ItemsRoot", Ref(menu)), "submenu");
            link.AddComponent(menu, rootItem, J("Item", Ref(menuItem)), "root context menu item");
            m.menu = menu;
            if (inflateField != null && m.air == null)
                foreach (var pct in new[] { 0, 25, 50, 75, 100 })
                {
                    string s = link.AddSlot(menu, $"Inflate {pct}%");
                    string it = link.AddComponent(s, cmis, new JObj(), $"item Inflate {pct}%");
                    link.SetLabel(it, pct == 0 ? "Deflate" : $"Inflate {pct}%", Color.Lerp(new Color(0.55f, 0.55f, 0.58f), new Color(0.94f, 0.41f, 0.06f), pct / 100f));
                    link.AddComponent(s, setFloat, J("TargetValue", Ref(inflateField), "SetValue", J("$type", "float", "value", pct / 100f)), $"button Inflate {pct}%");
                }
            foreach (var (label, f, _) in boolFields)
            {
                string s = link.AddSlot(menu, label);
                string it = link.AddComponent(s, cmis, new JObj(), "item " + label);
                link.SetLabel(it, label, new Color(0.35f, 0.35f, 0.38f));
                link.AddComponent(s, toggle, J("TargetValue", Ref(f)), "toggle " + label);
            }

            // drone, restraints, restriction, nose squeak (BasaultusResoniteSystems.cs)
            BuildResoniteExtras(m, desc, body, o);
        }

        static JObj Ref(string id) => J("$type", "reference", "targetId", id);

        static string FindSlot(ResoLink link, string name)
        {
            var queue = new Queue<string>(); queue.Enqueue("Root");
            int visited = 0;
            while (queue.Count > 0 && visited < 6000)
            {
                var r = link.Send(J("$type", "getSlot", "slotId", queue.Dequeue(), "depth", 0, "includeComponentData", false));
                visited++;
                if (!(Get(r, "data", "children") is List<object> kids)) continue;
                foreach (var k in kids)
                {
                    string id = Str(k, "id"), n = Str(Get(k, "name"), "value");
                    if (n == name) return id;
                    if (id != null) queue.Enqueue(id);
                }
            }
            return null;
        }

        static RNode LoadTree(ResoLink link, string id)
        {
            var r = link.Send(J("$type", "getSlot", "slotId", id, "depth", -1, "includeComponentData", false));
            if (!(Get(r, "data") is Dictionary<string, object> d)) throw new Exception("Couldn't read the avatar's hierarchy: " + Str(r, "errorInfo"));
            RNode Make(Dictionary<string, object> s, RNode parent)
            {
                var n = new RNode { id = Str(s, "id"), name = Str(Get(s, "name"), "value"), activeId = Str(Get(s, "isActive"), "id"), parent = parent };
                float Num(object o, string k) => Get(o, k) is double dv ? (float)dv : 0f;
                var pv = Get(s, "position", "value"); if (pv != null) n.pos = new Vector3(Num(pv, "x"), Num(pv, "y"), Num(pv, "z"));
                var sv = Get(s, "scale", "value"); if (sv != null) n.scl = new Vector3(Num(sv, "x"), Num(sv, "y"), Num(sv, "z"));
                n.scaleId = Str(Get(s, "scale"), "id"); n.posId = Str(Get(s, "position"), "id"); n.rotId = Str(Get(s, "rotation"), "id");
                var rv = Get(s, "rotation", "value"); if (rv != null) n.rot = new Quaternion(Num(rv, "x"), Num(rv, "y"), Num(rv, "z"), Num(rv, "w"));
                if (n.rot.x == 0f && n.rot.y == 0f && n.rot.z == 0f && n.rot.w == 0f) n.rot = Quaternion.identity;
                if (Get(s, "components") is List<object> cs)
                    foreach (var c in cs) n.comps.Add((Str(c, "componentType") ?? "", Str(c, "id")));
                if (Get(s, "children") is List<object> ch)
                    foreach (var c in ch) if (c is Dictionary<string, object> cd) n.children.Add(Make(cd, n));
                return n;
            }
            return Make(d, null);
        }

        static void Progress(string what, float t) => EditorUtility.DisplayProgressBar("Basaultus -> Resonite", what, t);

        static void RLog(string line)
        {
            try { File.AppendAllText(ResoniteLogPath, $"[{DateTime.Now:HH:mm:ss}] {line}\n"); } catch { }
            Debug.Log("[Basaultus Resonite] " + line);
        }

        // ============================================================================================ ResoniteLink client
        class TypeDef
        {
            public Dictionary<string, object> raw;
            public Dictionary<string, object> Members => Get(raw, "members") as Dictionary<string, object> ?? new Dictionary<string, object>();
            public bool HasMember(string n) => Members.ContainsKey(n);
            public IEnumerable<string> MethodNames() => (Get(raw, "methods") as List<object> ?? new List<object>()).Select(m => Str(m, "name"));
            public List<(string name, string type)> Method(string name)
            {
                var m = (Get(raw, "methods") as List<object> ?? new List<object>()).FirstOrDefault(x => Str(x, "name") == name);
                if (m == null) return null;
                var ps = new List<(string, string)>();
                if (Get(m, "parameters") is Dictionary<string, object> pd) foreach (var kv in pd) ps.Add((kv.Key, Str(kv.Value, "type") ?? ""));
                return ps;
            }
        }

        class ResoLink : IDisposable
        {
            ClientWebSocket ws;
            int counter;
            readonly string token = DateTime.Now.Ticks.ToString("x").Substring(8);
            readonly Dictionary<string, TypeDef> defs = new Dictionary<string, TypeDef>();
            readonly Dictionary<string, string> resolved = new Dictionary<string, string>();

            public string NewId(string tag) => $"BAS{token}_{tag}_{++counter}";
            static CancellationToken Timeout(int s) => new CancellationTokenSource(TimeSpan.FromSeconds(s)).Token;
            static void Run(Func<Task> f) => Task.Run(f).GetAwaiter().GetResult();
            static T Run<T>(Func<Task<T>> f) => Task.Run(f).GetAwaiter().GetResult();

            public void Connect(int port)
            {
                ws = new ClientWebSocket();
                try { Run(() => ws.ConnectAsync(new Uri($"ws://localhost:{port}/"), Timeout(10))); }
                catch (Exception e) { throw new Exception($"Couldn't connect to ResoniteLink on port {port}. Is Resonite running with Session > Enable ResoniteLink on, and is the port right? ({e.Message})"); }
            }

            public Dictionary<string, object> Send(JObj msg)
            {
                string id = "m" + token + "_" + (++counter);
                msg.Insert(Math.Min(1, msg.Count), new KeyValuePair<string, object>("messageId", id));     // after $type
                var bytes = Encoding.UTF8.GetBytes(ToJson(msg));
                Run(() => ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, Timeout(30)));
                var until = DateTime.UtcNow.AddSeconds(90);
                while (DateTime.UtcNow < until)
                {
                    var resp = ParseJson(Run(() => Receive())) as Dictionary<string, object>;
                    if (resp != null && Str(resp, "sourceMessageId") == id) return resp;
                }
                throw new TimeoutException("ResoniteLink didn't answer " + Str(msg, "$type"));
            }

            async Task<string> Receive()
            {
                var buf = new byte[1 << 20]; var ms = new MemoryStream(); WebSocketReceiveResult r;
                do { r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), Timeout(90)); ms.Write(buf, 0, r.Count); }
                while (!r.EndOfMessage);
                return Encoding.UTF8.GetString(ms.ToArray());
            }

            // a data model operation: logs the result, returns success
            public bool Op(JObj msg, string what)
            {
                var r = Send(msg);
                bool ok = Get(r, "success") is bool b && b;
                RLog((ok ? "ok    " : "FAIL  ") + what + (ok ? "" : "  -> " + Str(r, "errorInfo")));
                return ok;
            }

            public TypeDef Def(string type)
            {
                if (defs.TryGetValue(type, out var d)) return d;
                var r = Send(J("$type", "getComponentDefinition", "componentType", type, "flattened", true));
                d = Get(r, "success") is bool b && b && Get(r, "definition") is Dictionary<string, object> raw ? new TypeDef { raw = raw } : null;
                defs[type] = d;
                return d;
            }

            // "DynamicBoneChain" -> "[FrooxEngine]FrooxEngine.DynamicBoneChain"; generics tried in the spellings Resonite accepts
            public string ResolveType(string name, string generic = null)
            {
                string key = name + "<" + generic + ">";
                if (resolved.TryGetValue(key, out var t)) return t;
                var tries = new List<string>();
                if (generic == null) tries.Add(FE + name);
                else
                {
                    tries.Add($"{FE}{name}<{generic}>");
                    if (generic == "float3" || generic == "colorX" || generic == "floatQ") tries.Add($"{FE}{name}<[Elements.Core]Elements.Core.{generic}>");
                    else if (!generic.StartsWith("["))
                    {
                        string sys = generic == "float" ? "System.Single" : generic == "bool" ? "System.Boolean" : generic == "int" ? "System.Int32" : generic;
                        tries.Add($"{FE}{name}<[mscorlib]{sys}>"); tries.Add($"{FE}{name}<[System.Private.CoreLib]{sys}>");
                    }
                }
                foreach (var tr in tries)
                {
                    var d = Def(tr);
                    if (d != null)
                    {
                        RLog($"type {tr}: members {string.Join(", ", d.Members.Keys.Where(k => !k.StartsWith("_")).Take(40))}");
                        return resolved[key] = tr;
                    }
                }
                RLog("type NOT FOUND: " + string.Join(" | ", tries));
                return resolved[key] = null;
            }

            public string ResolveRaw(string full)
            {
                if (resolved.TryGetValue(full, out var t)) return t;
                var d = Def(full);
                RLog(d != null ? $"type {full}: members {string.Join(", ", d.Members.Keys.Where(k => !k.StartsWith("_")).Take(40))}" : "type NOT FOUND: " + full);
                return resolved[full] = d != null ? full : null;
            }

            // imports a file from this PC into Resonite and wraps it in a static asset component; returns the component id
            string ImportAsset(string slot, string message, string type, string path, string what)
            {
                if (!File.Exists(path)) { RLog($"  {what}: file not found {path}"); return null; }
                var r = Send(J("$type", message, "filePath", path));
                string url = Str(r, "assetURL");
                if (url == null) { RLog($"FAIL  import {Path.GetFileName(path)} -> {Str(r, "errorInfo")}"); return null; }
                RLog($"ok    imported {Path.GetFileName(path)}");
                var def = Def(type);
                string urlMember = def != null && def.HasMember("URL") ? "URL" : def?.Members.Keys.FirstOrDefault(k => k.ToLowerInvariant().Contains("url"));
                if (urlMember == null) { RLog($"  {what}: {type} has no URL member"); return null; }
                return AddComponent(slot, type, J(urlMember, J("$type", "Uri", "value", url)), what);
            }
            public string Texture(string slot, string type, string path) => ImportAsset(slot, "importTexture2DFile", type, path, "texture " + Path.GetFileName(path));
            public string Clip(string slot, string type, string path) => ImportAsset(slot, "importAudioClipFile", type, path, "sound " + Path.GetFileName(path));

            public List<(string type, string id)> SlotComponents(string slotId)
            {
                var r = Send(J("$type", "getSlot", "slotId", slotId, "depth", 0, "includeComponentData", false));
                var l = new List<(string, string)>();
                if (Get(r, "data", "components") is List<object> cs) foreach (var c in cs) l.Add((Str(c, "componentType") ?? "", Str(c, "id")));
                return l;
            }

            public string AddSlot(string parent, string name)
            {
                string id = NewId("slot");
                Op(J("$type", "addSlot", "data", J("id", id, "parent", J("$type", "reference", "targetId", parent), "name", J("$type", "string", "value", name))), "slot " + name);
                return id;
            }

            // the id of a slot's on/off field, to drive it
            public string SlotActiveId(string slot)
            {
                var id = Str(Get(Send(J("$type", "getSlot", "slotId", slot, "depth", 0, "includeComponentData", false)), "data", "isActive"), "id");
                if (id == null) RLog($"  no on/off field for slot {slot}");
                return id;
            }

            // adds a component, setting only the members its definition has (others are reported)
            public string AddComponent(string slot, string type, JObj members, string what)
            {
                var def = Def(type);
                var m = new JObj();
                foreach (var kv in members)
                {
                    if (def != null && !def.HasMember(kv.Key))
                    {
                        // a reference under another name: use the component's only free reference member, and say so
                        string alt = Str(kv.Value, "$type") != "reference" ? null : def.Members
                            .Where(x => Str(x.Value, "$type") == "reference" && !x.Key.StartsWith("_") && !m.Any(y => y.Key == x.Key) && !members.Any(y => y.Key == x.Key))
                            .Select(x => x.Key).FirstOrDefault();
                        RLog($"  {what}: {type} has no member '{kv.Key}'" + (alt != null ? $", using '{alt}'" : "") + $" (members: {string.Join(", ", def.Members.Keys.Take(30))})");
                        if (alt != null) m.Set(alt, kv.Value);
                        continue;
                    }
                    m.Add(kv);
                }
                string id = NewId("c");
                return Op(J("$type", "addComponent", "containerSlotId", slot, "data", J("id", id, "componentType", type, "members", m)), what) ? id : null;
            }

            public Dictionary<string, object> Component(string id) => Get(Send(J("$type", "getComponent", "componentId", id)), "data") as Dictionary<string, object>;

            public string MemberId(string componentId, string member)
            {
                if (componentId == null) return null;
                var id = Str(Get(Component(componentId), "members", member), "id");
                if (id == null) RLog($"  no member id for {member} on {componentId}");
                return id;
            }

            public string BlendShapeWeightId(string smrId, int index)
            {
                var list = Get(Component(smrId), "members", "BlendShapeWeights", "elements") as List<object>;
                return list != null && list.Count > index ? Str(list[index], "id") : null;
            }

            // label + colour on a ContextMenuItemSource, each tried on its own so a different field type can't block the item
            public void SetLabel(string cmisId, string label, Color c)
            {
                if (cmisId == null) return;
                if (!Op(J("$type", "updateComponent", "data", J("id", cmisId, "members", J("Label", J("$type", "string", "value", label)))), "  label " + label))
                {
                    var lm = Get(Component(cmisId), "members", "Label");
                    RLog("  Label member is: " + ToJson(lm));
                }
                Op(J("$type", "updateComponent", "data", J("id", cmisId, "members", J("Color", J("$type", "colorX", "value",
                    J("r", c.r, "g", c.g, "b", c.b, "a", 1f, "profile", "sRGB"))))), "  colour " + label);
            }

            public void Dispose()
            {
                try { if (ws != null && ws.State == WebSocketState.Open) Run(() => ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", Timeout(5))); } catch { }
                ws?.Dispose();
            }
        }

        // ============================================================================================ minimal JSON
        public class JObj : List<KeyValuePair<string, object>>
        {
            public JObj Set(string k, object v) { Add(new KeyValuePair<string, object>(k, v)); return this; }
        }
        static JObj J(params object[] kv) { var o = new JObj(); for (int i = 0; i + 1 < kv.Length; i += 2) o.Set((string)kv[i], kv[i + 1]); return o; }

        static object Get(object o, params string[] path)
        {
            foreach (var p in path)
            {
                if (o is Dictionary<string, object> d) { if (!d.TryGetValue(p, out o)) return null; }
                else if (o is JObj j) { o = j.FirstOrDefault(kv => kv.Key == p).Value; }
                else return null;
            }
            return o;
        }
        static string Str(object o, string key) => Get(o, key) as string;

        static string ToJson(object v) { var sb = new StringBuilder(); WriteJson(sb, v); return sb.ToString(); }
        static void WriteJson(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string s: WriteString(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case JObj o:
                    sb.Append('{');
                    for (int k = 0; k < o.Count; k++) { if (k > 0) sb.Append(','); WriteString(sb, o[k].Key); sb.Append(':'); WriteJson(sb, o[k].Value); }
                    sb.Append('}');
                    break;
                case Dictionary<string, object> dd:
                    sb.Append('{'); bool first = true;
                    foreach (var kv in dd) { if (!first) sb.Append(','); first = false; WriteString(sb, kv.Key); sb.Append(':'); WriteJson(sb, kv.Value); }
                    sb.Append('}');
                    break;
                case IList list:
                    sb.Append('[');
                    for (int k = 0; k < list.Count; k++) { if (k > 0) sb.Append(','); WriteJson(sb, list[k]); }
                    sb.Append(']');
                    break;
                default: WriteString(sb, v.ToString()); break;
            }
        }
        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        static object ParseJson(string s) { int i = 0; var v = ParseValue(s, ref i); return v; }
        static void SkipWs(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (i < s.Length)
                {
                    SkipWs(s, ref i); string k = ParseString(s, ref i); SkipWs(s, ref i);
                    i++;                                                   // ':'
                    d[k] = ParseValue(s, ref i); SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    i++; break;                                            // '}'
                }
                return d;
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (i < s.Length)
                {
                    l.Add(ParseValue(s, ref i)); SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    i++; break;                                            // ']'
                }
                return l;
            }
            if (c == '"') return ParseString(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eEInfinityNa".IndexOf(s[i]) >= 0) i++;
            double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out double num);
            return num;
        }
        static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;                             // opening quote
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char e = s[++i];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                    i++;
                }
                else sb.Append(s[i++]);
            }
            i++;                                                           // closing quote
            return sb.ToString();
        }
    }
}
