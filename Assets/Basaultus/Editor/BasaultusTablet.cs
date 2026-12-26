// Basaultus Pooltoy - the command tablet (VRChat). Part of BasaultusBuilder. The Resonite board is in BasaultusResonitePanel.cs.
//
//   A round badge at his belt opens a floating board of 24 buttons. Only OTHER players can press them, with an index finger:
//   - commands (Stand, Kneel, Follow, Stay, Quiet, Speak, Sleep, Good drone) show on his visor with a chime. Stay stops walking, Quiet and Speak
//     switch Vinyl Voice, Sleep stops walking and blinds him. Stand (or any other command) ends Stay and Sleep.
//   - his restrictions: limbs free / half / stiff, arm binder, ball mitts, bapper paws, posture collar, hobble, leash, blindfold, no voice, menu lock,
//     release all.
//   - his drone outfit: latex, visor, breathing gear.
//   He stays in charge: Restraints > Leash and Tablet > "Others can control me" takes badge and board away, unlocks the menu and ends any
//   command, and that switch is never locked. Nothing here is saved: rejoining frees him too.
//   Artwork: tools/tablet_atlas.py (same button order).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string P_Tablet = "BAS_Tablet";             // synced + saved: others can control me
        const string P_TabletOpen = "BAS_TabletOpen";     // synced: the board is showing
        const string P_MenuLock = "BAS_MenuLock";         // synced: the tablet froze his menu
        const int CmdStand = 1, CmdKneel = 2, CmdFollow = 3, CmdStay = 4, CmdQuiet = 5, CmdSpeak = 6, CmdSleep = 7, CmdGood = 8;
        const float CommandShows = 10f;                   // seconds a command stays up (Stay and Sleep stay until the next one)

        // order = the picture's: 4 a row
        static readonly string[] TabletButtons =
        {
            "Stand", "Kneel", "Follow", "Stay",  "Quiet", "Speak", "Sleep", "Good",  "LimbsFree", "LimbsHalf", "LimbsStiff", "LockMenu",
            "ArmBinder", "BallMitts", "BapperPaws", "Collar",  "Hobble", "Leash", "Blindfold", "NoVoice",  "DroneLatex", "Visor", "Gear", "ReleaseAll",
        };
        // one row more than the Restrainite panel, so its board is a row higher (picture: 1152 x 1043 at 0, 768; the badge at 1280, 830)
        const float TabletBoardH = PanelBoardH + PanelBtnH + 0.35f;
        static int TabletIndex(string key) => Array.IndexOf(TabletButtons, key);
        static string FreeParam(string restraint) => restraint + "_Free";       // animator only: the tablet opens this restraint

        // which button shows which switch; clips that turn the thing on also light its button
        static readonly Dictionary<string, int> tabletLit = new Dictionary<string, int>(); static string tabletPath;
        static IEnumerable<(string, Type, string, float)> Lit(string param, bool on) =>
            tabletLit.TryGetValue(param, out int k) ? new[] { LitCurve(k, on) } : Enumerable.Empty<(string, Type, string, float)>();
        static (string, Type, string, float) LitCurve(int k, bool on) => (tabletPath, typeof(MeshRenderer), "material._Lit" + k, on ? 1f : 0f);

        class TabletRig { public GameObject badge, board; public AudioSource click, chime; }

        // flat cards facing +z in cm, all in one mesh; uv = where on the 2048 picture, uv2.x = button number (-1 = not a button)
        static Mesh TabletMesh(string name, params (Vector3 at, float w, float h, float px, float py, float pw, float ph, int button)[] cards)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var u2 = new List<Vector2>(); var t = new List<int>();
            foreach (var c in cards)
            {
                float u0 = c.px / 2048f, u1 = (c.px + c.pw) / 2048f, v1 = 1f - c.py / 2048f, v0 = 1f - (c.py + c.ph) / 2048f; int q = v.Count;
                // seen from the front, +x is on the left
                foreach (var (x, y, u, w) in new[] { (0.5f, -0.5f, u0, v0), (0.5f, 0.5f, u0, v1), (-0.5f, 0.5f, u1, v1), (-0.5f, -0.5f, u1, v0) })
                { v.Add(c.at + new Vector3(x * c.w, y * c.h, 0f)); uv.Add(new Vector2(u, w)); u2.Add(new Vector2(c.button, 0f)); }
                t.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, u2); m.SetNormals(Enumerable.Repeat(Vector3.forward, v.Count).ToList()); m.SetTriangles(t, 0); m.RecalculateBounds();
            return SaveMesh(m, name);
        }

        static TabletRig BuildTablet(Transform root, Transform hips, Transform visHead, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, Options o)
        {
            Step("command tablet");
            var tex = Tex2D(Root + "/Textures/Basaultus_Tablet.png", true, false); var sh = Shader.Find("Basaultus/Tablet");
            if (tex == null || sh == null || hips == null) { Debug.LogWarning("[Basaultus] Command tablet skipped: texture, shader or hips missing."); return null; }
            string matPath = Folder("Generated") + "/BAS_Tablet.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = sh; mat.mainTexture = tex; EditorUtility.SetDirty(mat);
            var rig = new TabletRig();
            GameObject Holder(string name, Vector3 at, Vector3 facing, Mesh mesh)
            {
                var n = NewNode(Prefix + name, hips, ModelPoint(root, right, up, fwd, s, xs, at), Quaternion.LookRotation(facing, up));
                n.transform.localScale *= 0.01f * s;                           // everything inside is in cm
                n.AddComponent<MeshFilter>().sharedMesh = mesh; var r = n.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                return n;
            }
            void Touch(GameObject holder, string name, Vector3 at, float radius, float length, string param)
            {
                var n = new GameObject(Prefix + name); Undo.RegisterCreatedObjectUndo(n, "Tablet button");
                n.transform.SetParent(holder.transform, false); n.transform.localPosition = at; n.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);      // capsules run along y: lay them along the button
                var r = Undo.AddComponent<VRCContactReceiver>(n);
                r.shapeType = length > 2f * radius ? ContactBase.ShapeType.Capsule : ContactBase.ShapeType.Sphere; r.radius = radius; r.height = length;
                r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = param;
                r.allowSelf = false; r.allowOthers = true; r.localOnly = false;                  // everyone sees the button light under the finger; only his own client acts on it
                r.collisionTags = new List<string> { "FingerIndex" };
            }

            rig.badge = Holder("TabletBadge", PanelBadgeAt, fwd, TabletMesh("BAS_TabletBadgeMesh", (Vector3.zero, PanelBadgeSize, PanelBadgeSize, 1280, 830, 512, 512, -1)));
            Touch(rig.badge, "TabletBadgeTouch", new Vector3(0f, 0f, 1.5f), 5.5f, 0f, "BAS_Tb_Badge");
            var cards = new List<(Vector3, float, float, float, float, float, float, int)> { (Vector3.zero, PanelBoardW, TabletBoardH, 0, 768, 1152, 1043, -1) };
            Vector3 At(int i) => new Vector3(-(i % 4 - 1.5f) * (PanelBtnW + 0.9f), TabletBoardH / 2f - 12.6f - i / 4 * (PanelBtnH + 0.35f), 0.6f);
            for (int i = 0; i < TabletButtons.Length; i++) cards.Add((At(i), PanelBtnW, PanelBtnH, i * 2 % 8 * 256, i * 2 / 8 * 128, 256, 128, i));
            rig.board = Holder("TabletBoard", PanelBoardAt, (fwd - 0.12f * up).normalized, TabletMesh("BAS_TabletBoardMesh", cards.ToArray()));
            for (int i = 0; i < TabletButtons.Length; i++) Touch(rig.board, "TabletBtn" + TabletButtons[i], At(i) + new Vector3(0f, 0f, 1.2f), 2.3f, PanelBtnW - 1.5f, "BAS_Tb_" + TabletButtons[i]);
            rig.click = MakeAudio(NewNode(Prefix + "TabletAudio", rig.board.transform.parent, rig.board.transform.position, root.rotation), 2f, 8f, s);
            rig.chime = MakeAudio(NewNode(Prefix + "CommandAudio", visHead, visHead.position, root.rotation), 3f, 12f, s);
            rig.badge.SetActive(false); rig.board.SetActive(false);

            tabletPath = AnimationUtility.CalculateTransformPath(rig.board.transform, root);
            void Shows(string param, string key, bool there) { if (there) tabletLit[param] = TabletIndex(key); }
            Shows(P_Binder, "ArmBinder", o.armBinder); Shows(P_Mitts, "BallMitts", o.ballMitts); Shows(P_Paws, "BapperPaws", o.bapperPaws); Shows(P_Collar, "Collar", o.postureCollar); Shows(P_Hobble, "Hobble", o.hobble);
            Shows(P_Leash, "Leash", o.leash && o.postureCollar); Shows(P_Voice, "NoVoice", o.vinylVoice);
            return rig;
        }

        static void BuildTabletLayers(AnimatorController fx, Transform root, TabletRig rig, Options o)
        {
            Step("FX: command tablet");
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            string bd = Path(rig.badge.transform), br = Path(rig.board.transform); const float Sec = 60f;      // constant clips are 1/60 s long and exit times count in clip lengths
            const AnimatorConditionMode If = AnimatorConditionMode.If, IfNot = AnimatorConditionMode.IfNot, Is = AnimatorConditionMode.Equals;
            foreach (var p in new[] { P_Tablet, P_TabletOpen, P_MenuLock, "BAS_Tb_Badge", "IsLocal", P_RestrictOn }) Param(fx, p, AnimatorControllerParameterType.Bool);
            Param(fx, P_Command, AnimatorControllerParameterType.Int); Param(fx, P_Restrict, AnimatorControllerParameterType.Float);

            // ---- badge and board
            {
                AnimationClip Show(string n, float badge, float board) => Clip("BAS_Tablet_" + n, (bd, typeof(GameObject), "m_IsActive", badge), (br, typeof(GameObject), "m_IsActive", board));
                var sm = NewLayer(fx, "BAS Tablet");
                var off = St(sm, "Not allowed", Show("Off", 0f, 0f), 300, 0); var shut = St(sm, "Badge", Show("Badge", 1f, 0f), 300, 120); var open = St(sm, "Board", Show("Board", 1f, 1f), 300, 240);
                sm.defaultState = off;
                Drive(off, P_TabletOpen, 0f, false); Drive(off, P_MenuLock, 0f, false); Drive(off, P_Command, 0f, false);        // his own switch ends the menu lock and any command
                Tr(off, shut).AddCondition(If, 0f, P_Tablet); Tr(shut, off).AddCondition(IfNot, 0f, P_Tablet); Tr(open, off).AddCondition(IfNot, 0f, P_Tablet);
                Tr(shut, open).AddCondition(If, 0f, P_TabletOpen); Tr(open, shut).AddCondition(IfNot, 0f, P_TabletOpen);

                var bs = NewLayer(fx, "BAS Tablet Badge"); var idle = St(bs, "Idle", null, 300, 0); bs.defaultState = idle; var rest = St(bs, "Wait", Clip("BAS_Tablet_Tick", (bd, typeof(MeshRenderer), "material._Press", -2f)), 300, 240);
                foreach (bool to in new[] { true, false })
                {
                    var st = St(bs, to ? "Open" : "Close", null, to ? 180 : 420, 120); Drive(st, P_TabletOpen, to ? 1f : 0f, false);
                    var t = Tr(idle, st); t.AddCondition(If, 0f, "BAS_Tb_Badge"); t.AddCondition(to ? IfNot : If, 0f, P_TabletOpen);
                    PlayAudio(st, rig.click, root, Sounds("valve_close"), new Vector2(0.6f, 0.7f), new Vector2(1.7f, 1.9f), VRC_AnimatorPlayAudio.Order.Random);
                    Tr(st, rest).AddCondition(IfNot, 0f, "BAS_Tb_Badge");
                }
                Tr(rest, idle, 0.4f * Sec);
            }

            // ---- the buttons
            {
                var sm = NewLayer(fx, "BAS Tablet Press"); AnimationClip Glow(int k) => Clip("BAS_Tablet_Press_" + (k < 0 ? "None" : TabletButtons[k]), (br, typeof(MeshRenderer), "material._Press", k));
                var idle = St(sm, "Idle", Glow(-1), 300, 0); var rest = St(sm, "Wait", Glow(-1), 300, 900); sm.defaultState = idle; Tr(rest, idle, 0.25f * Sec);
                var lockable = new HashSet<string>(LockableParams(o).Select(l => l.name));
                void Set(AnimatorState st, string param, float v)
                {
                    Drive(st, param, v, false);
                    if (lockable.Contains(param)) Drive(st, "BAS_Lk_" + param, v, false);              // a frozen menu keeps putting back this copy: change it too
                }
                // on: only when the switch is in this position (null = always)
                void Press(string key, string whenParam, bool when, Action<AnimatorState> act)
                {
                    int k = TabletIndex(key); string c = "BAS_Tb_" + key; Param(fx, c, AnimatorControllerParameterType.Bool);
                    var st = St(sm, key + (whenParam == null ? "" : when ? " off" : " on"), Glow(k), 20 + 260 * (k % 4) + (whenParam != null && when ? 30 : 0), 140 + 140 * (k / 4) + (whenParam != null && when ? 60 : 0));
                    act(st);
                    PlayAudio(st, rig.click, root, Sounds("valve_close"), new Vector2(0.55f, 0.65f), new Vector2(1.9f, 2.1f), VRC_AnimatorPlayAudio.Order.Random);
                    var t = Tr(idle, st); t.AddCondition(If, 0f, c); if (whenParam != null) { Param(fx, whenParam, AnimatorControllerParameterType.Bool); t.AddCondition(when ? If : IfNot, 0f, whenParam); }
                    Tr(st, rest).AddCondition(IfNot, 0f, c);
                }
                void Switch(string key, string param, bool there) { if (!there) return; Press(key, param, false, st => Set(st, param, 1f)); Press(key, param, true, st => Set(st, param, 0f)); }
                void Lock(string key, string param, bool there) { if (!there) return; Press(key, param, false, st => Set(st, param, 1f)); Press(key, param, true, st => Drive(st, FreeParam(param), 1f, false)); Param(fx, FreeParam(param), AnimatorControllerParameterType.Bool); }

                for (int k = CmdStand; k <= CmdGood; k++)
                {
                    int c = k;
                    Press(TabletButtons[k - 1], null, true, st => { Drive(st, P_Command, c, false); if (o.vinylVoice && (c == CmdQuiet || c == CmdSpeak)) Set(st, P_Voice, c == CmdQuiet ? 1f : 0f); });
                }
                Press("LimbsFree", null, true, st => Set(st, P_RestrictOn, 0f));
                Press("LimbsHalf", null, true, st => { Set(st, P_RestrictOn, 1f); Set(st, P_Restrict, 0.5f); });
                Press("LimbsStiff", null, true, st => { Set(st, P_RestrictOn, 1f); Set(st, P_Restrict, 1f); });
                Switch("LockMenu", P_MenuLock, true); Switch("Blindfold", P_Blind, o.blindness); Switch("NoVoice", P_Voice, o.vinylVoice);
                Switch("DroneLatex", P_Latex, o.latexSkin); Switch("Visor", P_Visor, o.visor); Switch("Gear", P_Gear, o.breathingGear);
                Lock("ArmBinder", P_Binder, o.armBinder && o.restrictArms); Lock("BallMitts", P_Mitts, o.ballMitts); Lock("BapperPaws", P_Paws, o.bapperPaws); Lock("Collar", P_Collar, o.postureCollar); Lock("Hobble", P_Hobble, o.hobble);
                if (o.leash && o.postureCollar)
                {
                    Press("Leash", P_Leash, false, st => { Set(st, P_Leash, 1f); Set(st, P_Collar, 1f); });       // it clips to the collar, so that goes on too
                    Press("Leash", P_Leash, true, st => Set(st, P_Leash, 0f));
                }
                Press("ReleaseAll", null, true, st =>
                {
                    Set(st, P_RestrictOn, 0f); if (o.vinylVoice) Set(st, P_Voice, 0f); if (o.blindness) Set(st, P_Blind, 0f); if (o.leash && o.postureCollar) Set(st, P_Leash, 0f);
                    Drive(st, P_MenuLock, 0f, false); Drive(st, P_Command, 0f, false);
                    foreach (var (p, there) in new[] { (P_Binder, o.armBinder && o.restrictArms), (P_Mitts, o.ballMitts), (P_Paws, o.bapperPaws), (P_Collar, o.postureCollar), (P_Hobble, o.hobble) }) if (there) Drive(st, FreeParam(p), 1f, false);
                });
            }

            // ---- the command that's up: its button lit, a chime, and gone again after a while (Stay and Sleep last)
            {
                var sm = NewLayer(fx, "BAS Tablet Command");
                AnimationClip Only(int k) => Clip("BAS_Tablet_Cmd_" + k, Enumerable.Range(0, 8).Select(i => LitCurve(i, i == k - 1)).ToArray());
                var none = St(sm, "None", Only(0), 300, 0); sm.defaultState = none; var clear = St(sm, "Clear", Only(0), 300, 500); Drive(clear, P_Command, 0f, false); Tr(clear, none, 0.1f * Sec);
                var chimes = Sounds("visor_chime");
                for (int k = 0; k <= 8; k++)
                {
                    var st = k == 0 ? none : St(sm, TabletButtons[k - 1], Only(k), 40 + 180 * ((k - 1) % 4), 140 + 120 * ((k - 1) / 4));
                    var t = sm.AddAnyStateTransition(st); t.hasExitTime = false; t.duration = 0f; t.canTransitionToSelf = false; t.AddCondition(Is, k, P_Command);
                    if (k == 0) continue;
                    if (chimes.Length > 0) PlayAudio(st, rig.chime, root, chimes, new Vector2(0.8f, 0.8f), new Vector2(k == CmdGood ? 1.2f : 1f, k == CmdGood ? 1.2f : 1f), VRC_AnimatorPlayAudio.Order.Random);
                    if (k != CmdStay && k != CmdSleep) Tr(st, clear, CommandShows * Sec);
                }
            }

            // ---- lights without a clip of their own
            {
                int f = TabletIndex("LimbsFree");
                AnimationClip Limbs(int on) => Clip("BAS_Tablet_Limbs_" + on, Enumerable.Range(0, 3).Select(i => LitCurve(f + i, i == on)).ToArray());
                var bt = new BlendTree { name = "BAS Tablet Limbs", blendType = BlendTreeType.Simple1D, blendParameter = P_Restrict, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(fx));
                foreach (var (at, on) in new[] { (0f, 0), (0.05f, 1), (0.74f, 1), (0.76f, 2) }) bt.AddChild(Limbs(on), at);
                var sm = NewLayer(fx, "BAS Tablet Limbs"); var a = St(sm, "Free", Limbs(0), 300, 0); var b = St(sm, "Restricted", bt, 300, 120); sm.defaultState = a;
                Tr(a, b).AddCondition(If, 0f, P_RestrictOn); Tr(b, a).AddCondition(IfNot, 0f, P_RestrictOn);
            }
            foreach (var (param, key, there) in new[] { (P_MenuLock, "LockMenu", true), (P_Blind, "Blindfold", o.blindness), (P_Latex, "DroneLatex", o.latexSkin), (P_Visor, "Visor", o.visor), (P_Gear, "Gear", o.breathingGear) })
            {
                if (!there) continue;
                int k = TabletIndex(key); Param(fx, param, AnimatorControllerParameterType.Bool);
                var sm = NewLayer(fx, "BAS Tablet " + key); var a = St(sm, "Off", Clip("BAS_Tablet_Lit_" + key + "_0", LitCurve(k, false)), 300, 0); var b = St(sm, "On", Clip("BAS_Tablet_Lit_" + key + "_1", LitCurve(k, true)), 300, 120); sm.defaultState = a;
                Tr(a, b).AddCondition(If, 0f, param); Tr(b, a).AddCondition(IfNot, 0f, param);
            }
        }

        static void TabletParameters(List<VRCExpressionParameters.Parameter> list)
        {
            foreach (var (n, def, saved) in new[] { (P_Tablet, 1f, true), (P_TabletOpen, 0f, false), (P_MenuLock, 0f, false) })
                list.Add(new VRCExpressionParameters.Parameter { name = n, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = def, saved = saved, networkSynced = true });
        }
    }
}
