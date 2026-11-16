// Basaultus Pooltoy - pump & valve tester (editor only; nothing here ends up in the uploaded avatar).
// The pump runs on VRChat contacts and parameter drivers, which plain Unity doesn't run. This window runs the same rules as
// the avatar's FX layers (BasaultusPump.cs) in Edit mode and previews the result on the avatar with Unity's AnimationMode,
// so everything snaps back when you stop. Push the pump with the slider or the buttons, or drag the test hand onto the
// pump's T-handle and the belly valve in the Scene view (the hand also dents the vinyl, see BasaultusSquishTester).
// In Play mode under Gesture Manager or Av3Emulator the same test hand is a real Hand/Finger contact sender.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace Basaultus.Pooltoy
{
    public class BasaultusPumpTester : EditorWindow
    {
        public const string HandName = "BAS_TestHand";
        const string PumpBone = "BAS_Pump", PumpPress = "BAS_Pump_Squish", ValveTouch = "BAS_ValveTouch", InflateParam = "BAS_Inflate";
        const string RestrictEff = "BAS_RestrictEff", WalkOn = "BAS_WalkPulseOn", WalkOff = "BAS_WalkPulseOff";
        const float StrokeSeconds = 0.6f;

        VRCAvatarDescriptor avatar;
        bool preview, sounds = true, loaded;
        string loadError;
        Vector2 scroll;

        // simulated parameters, same rules as the FX layers
        float inflate, press, menuAmount = 1f;
        bool menuOn, valveOpen, pumpOut = true, placed, armed = true, touching, hissing;
        float holdTimer, popTimer = -1f, autoT = -1f, autoEnd;
        int strokes;
        double lastTick;
        string lastKey = "";

        // read from the built FX controller
        float pumpStep = 0.04f, deflateSeconds = 12f, inflateRestriction = 1f, handleLo = 0.15f, handleHi = 0.85f, walkLock = 0.6f;
        AnimationClip rampInflate, rampHandle, rampRestrict, clipShown, clipHidden, clipUnhooked, clipStowed, clipPlaced;
        readonly List<(float r, float on, float off)> walkPulse = new List<(float r, float on, float off)>();
        VRCContactReceiver valveReceiver;
        Transform rod, grip;                     // T-handle PhysBone: rod root at the barrel cap, grip = the T-bar
        Vector3 gripRest; float maxSquish = 0.9f, strokeAt = 0.55f, rearmAt = 0.25f;
        AudioClip[] strokeClips = new AudioClip[0];
        AudioClip valveOpenClip, valveCloseClip, hissClip;

        static bool ownsAnimationMode;

        [MenuItem("Tools/Basaultus Pooltoy/Pump Tester")]
        public static void Open() => GetWindow<BasaultusPumpTester>("Basaultus Pump Tester");

        public static void Open(VRCAvatarDescriptor a)
        {
            var w = GetWindow<BasaultusPumpTester>("Basaultus Pump Tester");
            if (a != null && w.avatar != a) { w.avatar = a; w.loaded = false; }
        }

        // the builder calls these around a rebuild
        public static void StopPreview()
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<BasaultusPumpTester>()) { w.preview = false; w.lastKey = ""; }
            if (ownsAnimationMode && AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            ownsAnimationMode = false;
            SceneView.RepaintAll();
        }

        public static void NotifyRebuilt()
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<BasaultusPumpTester>()) { w.loaded = false; w.Repaint(); }
        }

        void OnEnable()
        {
            if (avatar == null) avatar = FindObjectsOfType<VRCAvatarDescriptor>().FirstOrDefault();
            loaded = false;
            lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            StopPreview();
            StopSounds();
        }

        // ------------------------------------------------------------------------------------------------ reading the build
        void Load()
        {
            loaded = true; loadError = null;
            foreach (var old in new[] { rampInflate, rampHandle, rampRestrict }) if (old != null) DestroyImmediate(old);
            rampInflate = rampHandle = rampRestrict = clipShown = clipHidden = clipUnhooked = clipStowed = clipPlaced = null;
            walkPulse.Clear(); valveReceiver = null; rod = grip = null;
            if (avatar == null) { loadError = "Pick the avatar."; return; }
            AnimatorController fx = null;
            foreach (var l in avatar.baseAnimationLayers)
                if (l.type == VRCAvatarDescriptor.AnimLayerType.FX) fx = l.animatorController as AnimatorController;
            if (fx == null || !fx.layers.Any(l => l.name == "BAS Pump Strokes"))
            {
                loadError = "No pump on this avatar yet. Build it with 'Pump + valve inflation' ticked, then come back.";
                return;
            }
            foreach (var layer in fx.layers)
            {
                var sm = layer.stateMachine;
                var tree = sm.defaultState != null ? sm.defaultState.motion as BlendTree : null;
                switch (layer.name)
                {
                    case "BAS Inflate":
                        if (tree != null && tree.children.Length >= 2) rampInflate = Ramp(tree.children[0].motion as AnimationClip, tree.children[1].motion as AnimationClip);
                        break;
                    case "BAS Pump Handle":
                        if (tree != null && tree.children.Length >= 2)
                        {
                            handleLo = tree.children[0].threshold; handleHi = tree.children[1].threshold;
                            rampHandle = Ramp(tree.children[0].motion as AnimationClip, tree.children[1].motion as AnimationClip);
                        }
                        break;
                    case "BAS Restriction":
                        if (tree != null && tree.children.Length >= 2) rampRestrict = Ramp(tree.children[0].motion as AnimationClip, tree.children[1].motion as AnimationClip);
                        break;
                    case "BAS Pump Show":
                        foreach (var cs in sm.states)
                        {
                            if (cs.state.name == "Shown") clipShown = cs.state.motion as AnimationClip;
                            else if (cs.state.name == "Hidden") clipHidden = cs.state.motion as AnimationClip;
                            else if (cs.state.name == "Unhooked") clipUnhooked = cs.state.motion as AnimationClip;
                        }
                        break;
                    case "BAS Pump Place":
                        foreach (var cs in sm.states)
                        {
                            if (cs.state.name == "Stowed") clipStowed = cs.state.motion as AnimationClip;
                            else if (cs.state.name == "Placed") clipPlaced = cs.state.motion as AnimationClip;
                        }
                        break;
                    case "BAS Pump Strokes":
                        { var v = DriverValue(sm, "Down (+air)"); if (v.HasValue && v.Value > 0f) pumpStep = v.Value; }
                        foreach (var cs in sm.states)
                            foreach (var t in cs.state.transitions)
                                foreach (var c in t.conditions)
                                {
                                    if (c.parameter != PumpPress) continue;
                                    if (c.mode == AnimatorConditionMode.Greater) strokeAt = c.threshold;
                                    else if (c.mode == AnimatorConditionMode.Less) rearmAt = c.threshold;
                                }
                        break;
                    case "BAS Deflate":
                        { var v = DriverValue(sm, "Leak A"); if (v.HasValue && v.Value < 0f) deflateSeconds = 0.1f / -v.Value; }
                        break;
                    case "BAS Restriction Combine":
                        foreach (var cs in sm.states)
                            if (cs.state.name == "Menu Off" && cs.state.motion is BlendTree bt && bt.children.Length >= 2)
                                inflateRestriction = ClipValue(bt.children[1].motion as AnimationClip, RestrictEff, 1f);
                        break;
                    case "BAS Walk Pulse Rate":
                        if (tree != null)
                            foreach (var ch in tree.children)
                                walkPulse.Add((ch.threshold, ClipValue(ch.motion as AnimationClip, WalkOn, 20f), ClipValue(ch.motion as AnimationClip, WalkOff, 20f)));
                        walkPulse.Sort((x, y) => x.r.CompareTo(y.r));
                        break;
                    case "BAS Restriction Locomotion":
                        foreach (var cs in sm.states)
                            if (cs.state.name == "Free")
                                foreach (var t in cs.state.transitions)
                                    if (t.destinationState != null && t.destinationState.name == "Walking Locked")
                                        foreach (var c in t.conditions) if (c.parameter == RestrictEff) walkLock = c.threshold;
                        break;
                }
            }
            foreach (var r in avatar.GetComponentsInChildren<VRCContactReceiver>(true))
                if (r.parameter == ValveTouch) valveReceiver = r;
            // the T-handle PhysBone: preview its slide with a ramp on the grip's height
            var hpb = avatar.GetComponentsInChildren<VRCPhysBone>(true).FirstOrDefault(p => p.parameter == PumpBone);
            if (hpb != null)
            {
                rod = hpb.rootTransform != null ? hpb.rootTransform : hpb.transform;
                grip = rod.Find("BAS_PumpHandle");
                if (grip != null)
                {
                    gripRest = grip.localPosition; maxSquish = Mathf.Clamp01(hpb.maxSquish);
                    handleLo = 0f; handleHi = 1f;
                    rampHandle = new AnimationClip { name = "BAS_TesterHandle", hideFlags = HideFlags.HideAndDontSave };
                    string gp = AnimationUtility.CalculateTransformPath(grip, avatar.transform);
                    float y0 = gripRest.y, y1 = gripRest.y * (1f - maxSquish);
                    AnimationUtility.SetEditorCurve(rampHandle, EditorCurveBinding.FloatCurve(gp, typeof(Transform), "m_LocalPosition.y"),
                        new AnimationCurve(new Keyframe(0f, y0, 0f, y1 - y0), new Keyframe(1f, y1, y1 - y0, 0f)));
                }
            }
            strokeClips = SoundClips("pump_stroke");
            valveOpenClip = SoundClips("valve_open").FirstOrDefault();
            valveCloseClip = SoundClips("valve_close").FirstOrDefault();
            hissClip = SoundClips("valve_hiss").FirstOrDefault();
            lastKey = "";
        }

        static float? DriverValue(AnimatorStateMachine sm, string stateName)
        {
            foreach (var cs in sm.states)
                if (cs.state.name == stateName)
                    foreach (var b in cs.state.behaviours)
                        if (b is VRCAvatarParameterDriver d && d.parameters != null)
                            foreach (var p in d.parameters)
                                if (p.name == InflateParam) return p.value;
            return null;
        }

        static float ClipValue(AnimationClip c, string prop, float fallback)
        {
            if (c == null) return fallback;
            foreach (var b in AnimationUtility.GetCurveBindings(c))
                if (b.propertyName == prop)
                {
                    var cv = AnimationUtility.GetEditorCurve(c, b);
                    if (cv != null && cv.length > 0) return cv.Evaluate(0f);
                }
            return fallback;
        }

        // one clip that goes linearly from clip a (t = 0) to clip b (t = 1): sampling it at t blends the two like the blend tree
        static AnimationClip Ramp(AnimationClip a, AnimationClip b)
        {
            if (a == null || b == null) return null;
            var clip = new AnimationClip { name = "BAS_TesterRamp", hideFlags = HideFlags.HideAndDontSave };
            foreach (var bind in AnimationUtility.GetCurveBindings(a))
            {
                var ca = AnimationUtility.GetEditorCurve(a, bind);
                var cb = AnimationUtility.GetEditorCurve(b, bind);
                float va = ca != null && ca.length > 0 ? ca.Evaluate(0f) : 0f;
                float vb = cb != null && cb.length > 0 ? cb.Evaluate(0f) : va;
                float k = vb - va;
                AnimationUtility.SetEditorCurve(clip, bind, new AnimationCurve(new Keyframe(0f, va, 0f, k), new Keyframe(1f, vb, k, 0f)));
            }
            return clip;
        }

        static AudioClip[] SoundClips(string prefix)
        {
            return AssetDatabase.FindAssets(prefix + " t:AudioClip", new[] { BasaultusBuilder.Root + "/Sounds" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null && a.name.StartsWith(prefix)).OrderBy(a => a.name).ToArray();
        }

        // ------------------------------------------------------------------------------------------------ simulation
        float Restriction => 1f - (1f - (menuOn ? menuAmount : 0f)) * (1f - Mathf.Clamp01(inflate) * inflateRestriction);

        // average walking speed the slow-walk pulse gives at this restriction (the same blend tree the avatar uses)
        float WalkSpeed(float re)
        {
            if (re > walkLock) return 0f;
            if (walkPulse.Count == 0 || re <= walkPulse[0].r) return 1f;
            int k = 0;
            while (k < walkPulse.Count - 2 && re > walkPulse[k + 1].r) k++;
            var a = walkPulse[k]; var b = walkPulse[Mathf.Min(k + 1, walkPulse.Count - 1)];
            float t = Mathf.InverseLerp(a.r, b.r, re);
            float tOn = 1f / Mathf.Max(Mathf.Lerp(a.on, b.on, t), 1e-3f), tOff = 1f / Mathf.Max(Mathf.Lerp(a.off, b.off, t), 1e-3f);
            return tOn / (tOn + tOff);
        }

        static float ScaleOf(Transform t) { var l = t.lossyScale; return Mathf.Max(Mathf.Abs(l.x), Mathf.Abs(l.y), Mathf.Abs(l.z)); }
        static float HandRadius(Transform h) => 0.5f * ScaleOf(h);          // a Unity sphere primitive has radius 0.5

        // how far the test hand pushes the T-bar down (0 = resting on it at the top, 1 = bottom of the stroke), like the
        // PhysBone squish a pushing or grabbing hand produces in game
        float HandPress(Transform hand)
        {
            var up = rod.up;
            var top = rod.TransformPoint(gripRest);
            float len = Vector3.Distance(top, rod.TransformPoint(gripRest * (1f - maxSquish)));
            if (len < 1e-5f) return 0f;
            var rel = hand.position - top;
            if (Vector3.ProjectOnPlane(rel, up).magnitude > 0.6f * len + HandRadius(hand)) return 0f;   // not over the T-bar
            float below = -(Vector3.Dot(rel, up) - HandRadius(hand));                                  // hand bottom under the T-bar top
            if (below > 1.3f * len) return 0f;                                                          // way below: not on the handle
            return Mathf.Clamp01(below / len);
        }

        bool TouchingValve(Transform hand)
        {
            float rad = valveReceiver.radius * ScaleOf(valveReceiver.transform);
            return Vector3.Distance(valveReceiver.transform.position, hand.position) <= rad + HandRadius(hand);
        }

        static Transform FindHand()
        {
            var go = GameObject.Find(HandName);
            return go != null ? go.transform : null;
        }

        void Strokes(int n) { autoT = 0f; autoEnd = n; }

        void SetValve(bool open)
        {
            if (valveOpen == open) return;
            valveOpen = open;
            if (open) { Play(valveOpenClip); popTimer = 0.25f; }
            else { popTimer = -1f; Play(valveCloseClip); }
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - lastTick), 0f, 0.1f);
            lastTick = now;
            if (EditorApplication.isPlayingOrWillChangePlaymode || avatar == null || !loaded || loadError != null) return;
            var hand = FindHand();

            // pump handle: scripted strokes, else the test hand, else the slider
            if (autoT >= 0f)
            {
                autoT += dt / StrokeSeconds;
                if (autoT >= autoEnd) { autoT = -1f; press = 0f; }
                else press = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * autoT);
            }
            else if (hand != null && grip != null) press = HandPress(hand);

            // BAS Pump Strokes: a push past 70 % adds air (valve shut, pump out), then the handle has to come back under 30 %
            if (armed)
            {
                if (press > strokeAt && pumpOut && !valveOpen && inflate < 0.995f)
                {
                    inflate = Mathf.Min(1f, inflate + pumpStep);
                    armed = false; strokes++;
                    if (strokeClips.Length > 0) Play(strokeClips[UnityEngine.Random.Range(0, strokeClips.Length)]);
                }
            }
            else if (press < rearmAt) armed = true;

            // BAS Valve Toggle: touching the valve flips it; the hand has to leave (and 0.25 s pass) before it flips again
            bool touch = hand != null && valveReceiver != null && TouchingValve(hand);
            if (!touching && touch) { touching = true; holdTimer = 0.25f; SetValve(!valveOpen); }
            else if (touching) { holdTimer -= dt; if (!touch && holdTimer <= 0f) touching = false; }

            // BAS Deflate: steady leak while the valve is open
            if (valveOpen && inflate > 0f)
            {
                inflate -= dt / Mathf.Max(deflateSeconds, 0.5f);
                if (inflate < 0.012f) inflate = 0f;
            }

            // BAS Valve Air: pop, then hiss while air is coming out
            if (popTimer >= 0f) { popTimer -= dt; if (popTimer < 0f && valveOpen && inflate > 0.012f) Play(hissClip, true); }
            if (hissing && (!valveOpen || inflate <= 0f)) StopSounds();

            string key = $"{inflate:F4}|{press:F3}|{pumpOut}|{placed}|{valveOpen}|{menuOn}|{menuAmount:F3}|{strokes}";
            if (key != lastKey)
            {
                lastKey = key;
                if (preview) Apply();
                Repaint();
            }
        }

        void Apply()
        {
            if (avatar == null) return;
            if (!AnimationMode.InAnimationMode()) { AnimationMode.StartAnimationMode(); ownsAnimationMode = true; }
            var go = avatar.gameObject;
            AnimationMode.BeginSampling();
            if (rampInflate != null) AnimationMode.SampleAnimationClip(go, rampInflate, Mathf.Clamp01(inflate));
            if (rampHandle != null) AnimationMode.SampleAnimationClip(go, rampHandle, Mathf.InverseLerp(handleLo, handleHi, press));
            var place = placed ? clipPlaced : clipStowed;
            if (place != null) AnimationMode.SampleAnimationClip(go, place, 0f);
            var show = !pumpOut ? clipHidden : valveOpen ? clipUnhooked : clipShown;
            if (show != null) AnimationMode.SampleAnimationClip(go, show, 0f);
            if (rampRestrict != null) AnimationMode.SampleAnimationClip(go, rampRestrict, Restriction);
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------------------------------------ sounds (editor preview player)
        static MethodInfo playPreview, stopAllPreview;
        static bool audioReady;

        static void InitAudio()
        {
            if (audioReady) return;
            audioReady = true;
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(asm => asm.GetType("UnityEditor.AudioUtil")).FirstOrDefault(x => x != null);
            if (t == null) return;
            playPreview = t.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            stopAllPreview = t.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public);
        }

        void Play(AudioClip c, bool loop = false)
        {
            if (!sounds || c == null) return;
            InitAudio();
            try { playPreview?.Invoke(null, new object[] { c, 0, loop }); } catch (Exception) { }
            hissing = loop;
        }

        void StopSounds()
        {
            InitAudio();
            try { stopAllPreview?.Invoke(null, null); } catch (Exception) { }
            hissing = false;
        }

        // ------------------------------------------------------------------------------------------------ test hand
        public static GameObject AddHand(VRCAvatarDescriptor a)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = HandName;
            go.tag = "EditorOnly";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.08f;                   // 4 cm radius, about a hand contact
            var snd = go.AddComponent<VRCContactSender>();                   // real contact for Play mode emulators
            snd.radius = 0.5f;                                               // the sphere's own radius (scales with it)
            snd.collisionTags = new List<string> { "Hand", "Finger", "HandL", "HandR", "FingerL", "FingerR", "FingerIndex", "FingerIndexL", "FingerIndexR" };
            var pos = Vector3.zero;
            if (a != null)
            {
                var root = a.transform;
                pos = root.position + root.up * 1.0f + root.forward * 0.4f;
                var all = root.GetComponentsInChildren<Transform>(true);
                var handle = all.FirstOrDefault(t => t.name == "BAS_PumpHandle");
                var valve = all.FirstOrDefault(t => t.name == "BAS_Valve");
                if (handle != null && handle.gameObject.activeInHierarchy) pos = handle.position + root.up * 0.06f;
                else if (valve != null) pos = valve.position + valve.forward * 0.12f;
            }
            go.transform.position = pos;
            Undo.RegisterCreatedObjectUndo(go, "Basaultus test hand");
            Selection.activeGameObject = go;
            return go;
        }

        public static void RemoveHands()
        {
            foreach (var t in FindObjectsOfType<Transform>().Where(x => x.name.StartsWith(HandName)).ToArray())
                Undo.DestroyObjectImmediate(t.gameObject);
        }

        // ------------------------------------------------------------------------------------------------ window
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();
            avatar = (VRCAvatarDescriptor)EditorGUILayout.ObjectField("Avatar", avatar, typeof(VRCAvatarDescriptor), true);
            if (EditorGUI.EndChangeCheck()) { StopPreview(); loaded = false; }
            if (!loaded) Load();
            if (loadError != null)
            {
                EditorGUILayout.HelpBox(loadError, MessageType.Warning);
                if (GUILayout.Button("Reload")) loaded = false;
                EditorGUILayout.EndScrollView();
                return;
            }

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Play mode: the avatar's own FX layers are running (needs Gesture Manager or Av3Emulator). " +
                    "Drag the test hand down onto the pump's T-handle, or touch it to the belly valve: it is a real Hand/Finger contact.", MessageType.Info);
                HandButtons();
                EditorGUILayout.EndScrollView();
                return;
            }

            bool p = EditorGUILayout.ToggleLeft(new GUIContent("Preview on the avatar (Scene view)",
                "Shows the simulated pump, valve, inflation and restriction on the avatar. Snaps back when you untick it."), preview);
            if (p != preview) { if (p) { preview = true; lastKey = ""; } else StopPreview(); }
            if (preview)
                EditorGUILayout.HelpBox("Previewing. It switches itself off when you close this window, save the scene, press Play or rebuild. " +
                    "Untick it before uploading.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pump", EditorStyles.boldLabel);
            pumpOut = EditorGUILayout.Toggle("Show Pump (menu)", pumpOut);
            using (new EditorGUI.DisabledScope(clipPlaced == null))
                placed = EditorGUILayout.Toggle(new GUIContent("Place Pump (menu)", "Off: on your back. On: set down in front of your right foot " +
                    "(anchored to the world in game; here the avatar doesn't move, so it just stands there)."), placed);
            bool handDrives = FindHand() != null && grip != null;
            using (new EditorGUI.DisabledScope(handDrives || autoT >= 0f))
                press = EditorGUILayout.Slider(new GUIContent("Push on the handle", handDrives ? "The test hand is pushing the handle." :
                    $"Drag past {strokeAt * 100f:0} % and back under {rearmAt * 100f:0} % for one stroke."), press, 0f, 1f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Pump once")) Strokes(1);
                if (GUILayout.Button("Pump x5")) Strokes(5);
                if (GUILayout.Button("Pump to full")) Strokes(Mathf.Clamp(Mathf.CeilToInt((1f - inflate) / Mathf.Max(pumpStep, 0.005f)) + 1, 1, 80));
            }
            EditorGUILayout.LabelField($"Air per stroke {pumpStep * 100f:0.#} %    Strokes {strokes}" + (valveOpen ? "    (valve open: pumping does nothing)" : ""));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Valve", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(valveOpen ? (inflate > 0f ? "Open, letting air out" : "Open, empty") : "Closed", GUILayout.Width(170));
                if (GUILayout.Button(valveOpen ? "Close valve" : "Open valve")) SetValve(!valveOpen);
            }
            EditorGUILayout.LabelField($"Full deflate takes {deflateSeconds:0.#} s");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Inflation and restriction", EditorStyles.boldLabel);
            inflate = EditorGUILayout.Slider("Inflation", inflate, 0f, 1f);
            menuOn = EditorGUILayout.Toggle("Restrict Limbs (menu)", menuOn);
            using (new EditorGUI.DisabledScope(!menuOn))
                menuAmount = EditorGUILayout.Slider("Restriction Amount (menu)", menuAmount, 0f, 1f);
            float re = Restriction, ws = WalkSpeed(re);
            EditorGUILayout.LabelField($"Combined restriction {re * 100f:0} %    Walking: " + (ws <= 0f ? "locked" : $"{ws * 100f:0} % speed"));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Test hand", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Drag the hand in the Scene view: push it down onto the pump's T-handle to pump, touch it to the belly valve to " +
                "open or close it, press it into the body to see the vinyl dent.", MessageType.None);
            HandButtons();
            sounds = EditorGUILayout.ToggleLeft("Play the pump and valve sounds", sounds);
            if (!sounds && hissing) StopSounds();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reset (deflated, valve shut)"))
                {
                    inflate = 0f; press = 0f; autoT = -1f; strokes = 0; armed = true; touching = false;
                    valveOpen = false; popTimer = -1f; StopSounds();
                }
                if (GUILayout.Button("Reload from avatar")) loaded = false;
            }
            EditorGUILayout.EndScrollView();
        }

        void HandButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add test hand")) AddHand(avatar);
                if (GUILayout.Button("Remove test hands")) RemoveHands();
            }
        }
    }

    [InitializeOnLoad]
    static class BasaultusPumpTesterHooks
    {
        static BasaultusPumpTesterHooks()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) BasaultusPumpTester.StopPreview(); };
            AssemblyReloadEvents.beforeAssemblyReload += BasaultusPumpTester.StopPreview;
            EditorSceneManager.sceneSaving += (scene, path) => BasaultusPumpTester.StopPreview();
        }
    }
}
