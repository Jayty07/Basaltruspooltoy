// Basaultus pooltoy - the control panel for other players in Resonite: a round badge at his belt opens a floating board of switches for the
// Restrainite mod (freeze, mute, no grabbing, ...), with "Release all". Built as real parts by "Build for Resonite", wired by "Add systems".
//
// - Only other players can press the switches; anyone can open and close the board with the badge.
// - He stays in charge: Basaultus > Restrainite > Others can control me switches the whole panel off (and everything it had on), and his own
//   Restrainite settings decide which restrictions may work at all. Without the mod nothing on the board does anything to him.
// - Resonite's emergency respawn is never touched ("Prevent Emergency Respawning" is not on the board).
// - Touch areas are Static colliders: Resonite's lasers and hands pass through Trigger colliders (FrooxEngine HitHandlerHelper.AllowTest).
// Artwork: tools/panel_atlas.py (same button order).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        // label (log and slot name), the Restrainite variable it switches, and for the "a bit of it" kind the value while on
        static readonly (string key, string variable, float value)[] PanelButtons =
        {
            ("Freeze", "Prevent Movement", -1f), ("SlowWalk", "Movement Speed Multiplier", 0.3f), ("NoRunning", "Prevent Running", -1f), ("NoJumping", "Prevent Jumping", -1f),
            ("NoCrouching", "Prevent Crouching", -1f), ("NoTurning", "Prevent Turning", -1f), ("Mute", "Prevent Speaking", -1f), ("QuietVoice", "Speaking Volume", 0.25f),
            ("Deafen", "Prevent Hearing", -1f), ("Muffle", "Hearing Volume", 0.25f), ("NoGrabbing", "Prevent Grabbing", -1f), ("NoTools", "Prevent Using Tools", -1f),
            ("NoLasers", "Prevent Laser Touch", -1f), ("NoTouching", "Prevent Physical Touch", -1f), ("NoMenu", "Prevent Opening Context Menu", -1f), ("NoDash", "Prevent Opening Dash", -1f),
            ("LockAvatar", "Prevent Equipping Avatar", -1f), ("LockWorld", "Prevent Switching World", -1f), ("Blindfold", null, -1f), ("ReleaseAll", null, -1f),
        };
        // model cm, in front of him at hip height: about 1.9 m up when he stands 5 m tall, where a normal-sized player looks and reaches
        static readonly Vector3 PanelBadgeAt = new Vector3(0f, 128f, 51f), PanelBoardAt = new Vector3(0f, 94f, 92f);
        const float PanelBadgeSize = 13f, PanelBoardW = 66f, PanelBoardH = 52f, PanelBtnW = 14.8f, PanelBtnH = 7.4f;

        // ============================================================================================ parts (Build for Resonite)
        static void BuildControlPanel(Transform root, Transform hips, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            Step("control panel for other players");
            var tex = Tex2D(Root + "/Textures/Basaultus_Panel.png", true, false);
            var sh = Shader.Find("Unlit/Transparent");
            if (tex == null || sh == null || hips == null) { Debug.LogWarning("[Basaultus] Control panel skipped: texture, shader or hips missing."); return; }
            string folder = Folder("Generated"), matPath = folder + "/BAS_Panel.mat", meshPath = folder + "/BAS_PanelMeshes.asset";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = sh; mat.mainTexture = tex; EditorUtility.SetDirty(mat);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            bool first = true;

            // a flat card of w x h cm facing out of the panel (+z), showing a rectangle of the texture (pixels from its top left)
            Mesh Card(string name, float w, float h, float px, float py, float pw, float ph)
            {
                float u0 = px / 2048f, u1 = (px + pw) / 2048f, v1 = 1f - py / 2048f, v0 = 1f - (py + ph) / 2048f;
                var m = new Mesh
                {
                    name = name,
                    // seen from the front, the panel's +x is on the left
                    vertices = new[] { new Vector3(w / 2f, -h / 2f, 0f), new Vector3(w / 2f, h / 2f, 0f), new Vector3(-w / 2f, h / 2f, 0f), new Vector3(-w / 2f, -h / 2f, 0f) },
                    normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                    uv = new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 },
                };
                m.RecalculateBounds();
                if (first) AssetDatabase.CreateAsset(m, meshPath); else AssetDatabase.AddObjectToAsset(m, meshPath);
                first = false;
                return m;
            }
            Transform Part(string name, Transform parent, Vector3 at, Mesh mesh)
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Control panel");
                var t = go.transform;
                t.SetParent(parent, false);
                t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                if (mesh != null) { go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat; }
                return t;
            }
            Transform Holder(string name, Vector3 at, Vector3 facing)
            {
                var n = NewNode(Prefix + name, hips, ModelPoint(root, right, up, fwd, s, xs, at), Quaternion.LookRotation(facing, up)).transform;
                n.localScale *= 0.01f * s;                                     // everything inside is in cm
                return n;
            }

            var badge = Holder("PanelBadge", PanelBadgeAt, fwd);
            Part(Prefix + "PanelBadgeFace", badge, Vector3.zero, Card("BAS_PanelBadge", PanelBadgeSize, PanelBadgeSize, 1280, 700, 512, 512));
            var board = Holder("PanelBoard", PanelBoardAt, (fwd - 0.12f * up).normalized);          // tilted a little towards people below
            Part(Prefix + "PanelBack", board, Vector3.zero, Card("BAS_PanelBack", PanelBoardW, PanelBoardH, 0, 640, 1152, 908));
            for (int i = 0; i < PanelButtons.Length; i++)
            {
                int col = i % 4, row = i / 4;
                var at = new Vector3(-(col - 1.5f) * (PanelBtnW + 0.9f), PanelBoardH / 2f - 12.6f - row * (PanelBtnH + 0.35f), 0.6f);
                for (int lit = 0; lit < 2; lit++)
                {
                    int k = i * 2 + lit;
                    var mesh = Card("BAS_Panel" + PanelButtons[i].key + (lit == 1 ? "On" : ""), PanelBtnW, PanelBtnH, k % 8 * 256, k / 8 * 128, 256, 128);
                    if (lit == 0) Part(Prefix + "Btn" + PanelButtons[i].key, board, at, mesh);
                    else Part(Prefix + "Btn" + PanelButtons[i].key + "_On", board, at + new Vector3(0f, 0f, 0.35f), mesh);
                }
            }
            AssetDatabase.SaveAssets();
            Step($"control panel: {PanelButtons.Length} buttons");
        }

        // ============================================================================================ a touch area other players can use
        // size in metres on him as he is now; others = only other players can press it
        static string TouchArea(ResoMenu m, RNode n, Vector3 sizeCm, float radius, bool others, bool byHandOnly, string what)
        {
            var link = m.link;
            string button = link.ResolveType("TouchButton");
            string shape = link.ResolveType(radius > 0f ? "SphereCollider" : "BoxCollider");
            if (button == null || shape == null || n == null) return null;
            JObj fixedArea = J("$type", "enum", "value", "Static", "enumType", "[FrooxEngine]FrooxEngine.ColliderType"), no = J("$type", "bool", "value", false), yes = J("$type", "bool", "value", true);
            var area = radius > 0f ? J("Radius", J("$type", "float", "value", radius)) : J("Size", J("$type", "float3", "value", J("x", sizeCm.x, "y", sizeCm.y, "z", sizeCm.z)));
            area.Set("Type", fixedArea); area.Set("CharacterCollider", no); area.Set("IgnoreRaycasts", no);
            if (link.AddComponent(n.id, shape, area, what + " touch area") == null) return null;
            return link.AddComponent(n.id, button, J("AcceptPhysicalTouch", yes, "AcceptRemoteTouch", byHandOnly ? no : yes, "AcceptOutOfSightTouch", yes,
                "ActiveUserFilter", J("$type", "enum", "value", others ? "ExcludeActiveUser" : "Disabled", "enumType", "[FrooxEngine]FrooxEngine.ActiveUserHandling")), what + " button");
        }

        // ============================================================================================ wiring (Add systems)
        // returns the networked field behind the Blindfold switch, already gated by "Others can control me"
        static string ResoControlPanel(ResoMenu m)
        {
            var link = m.link;
            RNode badge = m.find(Prefix + "PanelBadgeFace"), board = m.find(Prefix + "PanelBoard"), holder = m.find(Prefix + "PanelBadge");
            if (badge == null || board == null) { RLog("control panel: no panel on the avatar (Build for Resonite again to add it)"); return null; }
            string space = link.ResolveType("DynamicVariableSpace"), dynBool = link.ResolveType("DynamicValueVariable", "bool"), dynFloat = link.ResolveType("DynamicValueVariable", "float");
            string dynString = link.ResolveType("DynamicValueVariable", "string"), dynUser = link.ResolveType("DynamicReferenceVariable", "[FrooxEngine]FrooxEngine.User");
            string assigner = link.ResolveRaw("[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner"), gateFloat = link.ResolveType("BooleanValueDriver", "float");
            JObj S(string v) => J("$type", "string", "value", v); JObj B(bool v) => J("$type", "bool", "value", v); JObj F(float v) => J("$type", "float", "value", v);

            // ---- his own switch, and the board's
            string menu = m.Submenu(m.menu, "Restrainite", ResoGrey);
            string allow = m.Bool("Others can control me", true), open = m.Bool("Panel open", false);
            string ai = m.Item(menu, "Others can control me", ResoOrange);
            link.AddComponent(ai, m.toggle, J("TargetValue", Ref(allow)), "toggle others can control me");
            m.Copy(allow, holder.activeId, "panel badge shows");
            Gate(open, board.activeId, "board opens");
            TouchArea(m, badge, new Vector3(PanelBadgeSize, PanelBadgeSize, 3f), 0f, false, false, "panel badge");
            link.AddComponent(badge.id, m.toggle, J("TargetValue", Ref(open)), "badge opens the board");

            // target = source while others are allowed to control him, else off
            void Gate(string source, string target, string what)
            {
                if (source == null || target == null || m.boolDriverBool == null) { RLog($"  {what}: missing field, skipped"); return; }
                string d = link.AddComponent(m.state, m.boolDriverBool, J("TargetField", Ref(target), "TrueValue", B(false), "FalseValue", B(false)), what);
                m.Copy(source, link.MemberId(d, "TrueValue"), what + ": switch"); m.Copy(allow, link.MemberId(d, "State"), what + ": allowed");
            }

            // ---- the Restrainite variables, for whoever wears him
            string slot = null;
            if (space != null && dynBool != null && dynUser != null && assigner != null)
            {
                slot = link.AddSlot(m.sys, "Restrainite panel");
                link.AddComponent(slot, space, J("SpaceName", S("Restrainite")), "Restrainite space (panel)");
                string user = link.AddComponent(slot, dynUser, J("VariableName", S("Restrainite/Target User")), "Restrainite target user (panel)");
                string userRef = link.MemberId(user, "Reference");
                string asg = userRef == null ? null : link.AddComponent(slot, assigner, J("References", J("$type", "list", "elements", new List<object> { Ref(userRef) })), "Restrainite wearer (panel)");
                if (asg != null)
                    link.Op(J("$type", "updateComponent", "data", J("id", asg, "members", J("AssignMode", J("$type", "enum", "value", "Whitelist",
                        "enumType", "[FrooxEngine]FrooxEngine.CommonAvatar.AvatarUserReferenceAssigner+Mode")))), "Restrainite wearer mode (panel)");
                string password = EditorPrefs.GetString(RestrainitePasswordPref, "");
                if (password.Length > 0 && dynString != null)
                    link.AddComponent(slot, dynString, J("VariableName", S("Restrainite/Password"), "Value", S(password)), "Restrainite password (panel)");
            }
            else RLog("  control panel: Restrainite variables skipped, a component type wasn't found (see above)");

            // ---- the switches
            string blindfold = null; int wired = 0;
            var all = new List<string>();
            RNode release = null;
            foreach (var (key, variable, value) in PanelButtons)
            {
                RNode n = m.find(Prefix + "Btn" + key), on = m.find(Prefix + "Btn" + key + "_On");
                if (n == null) { RLog($"  control panel: no button {key}"); continue; }
                if (TouchArea(m, n, new Vector3(PanelBtnW, PanelBtnH, 1.5f), 0f, true, false, "panel " + key) == null) continue;
                if (key == "ReleaseAll") { release = n; if (on?.activeId != null) link.Op(J("$type", "updateSlot", "data", J("id", on.id, "isActive", B(false))), "release button unlit"); continue; }
                string state = m.Bool("Panel " + key, false);
                all.Add(state);
                link.AddComponent(n.id, m.toggle, J("TargetValue", Ref(state)), "panel " + key + " switch");
                m.Copy(state, on?.activeId, "panel " + key + " lights up");
                if (key == "Blindfold") { blindfold = m.Bool("Blindfold on", false); Gate(state, blindfold, "blindfold"); wired++; continue; }
                if (slot == null) continue;
                if (value < 0f)
                {
                    string v = link.AddComponent(slot, dynBool, J("VariableName", S("Restrainite/" + variable), "Value", B(false)), "Restrainite " + variable + " (panel)");
                    Gate(state, link.MemberId(v, "Value"), "panel " + key);
                }
                else if (dynFloat != null && gateFloat != null)
                {
                    // on AND allowed -> the reduced value, else 1 (no restriction)
                    string v = link.AddComponent(slot, dynFloat, J("VariableName", S("Restrainite/" + variable), "Value", F(1f)), "Restrainite " + variable + " (panel)");
                    string both = m.Bool("Panel " + key + " on", false);
                    Gate(state, both, "panel " + key);
                    string d = link.AddComponent(m.state, gateFloat, J("TargetField", Ref(link.MemberId(v, "Value")), "TrueValue", F(value), "FalseValue", F(1f)), "panel " + key + " amount");
                    m.Copy(both, link.MemberId(d, "State"), "panel " + key + " amount on");
                }
                wired++;
            }
            if (release != null) foreach (var st in all) link.AddComponent(release.id, m.setBool, J("TargetValue", Ref(st), "SetValue", B(false)), "release");
            string own = m.Item(menu, "Release all", ResoGrey);
            foreach (var st in all) link.AddComponent(own, m.setBool, J("TargetValue", Ref(st), "SetValue", B(false)), "own release");
            RLog($"control panel: {wired} switches wired, {all.Count} released by Release all. Re-equip him once so Restrainite knows who is wearing him.");
            return blindfold;
        }
    }
}
