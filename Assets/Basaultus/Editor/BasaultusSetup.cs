// Basaultus Pooltoy - one-click avatar setup (VRChat Avatars SDK 3.10.6+, Unity 2022.3)
// Tools > Basaultus Pooltoy > Setup Window
//
// Builds, non-destructively and re-runnably:
//   * Restriction slider (arms / legs / head): visible limbs follow a proxy skeleton driven by VRC Rotation Constraints
//     whose weight drops with the slider; walking slows smoothly with it, then locks; full lock switches tracking to animation;
//     touch contacts + PhysBone collisions move to the visible (restricted) hands; first-person vision limiter.
//   * Muscle inflate slider (blend shape "MuscleInflate").
//   * Touch squish (two Material-Contact receivers feeding the Pooltoy Vinyl shader).
//   * Nose squeak, limb vinyl creaks (contact velocity), vinyl voice toggle (voice origin moved away + talking creaks).
//   * Pooltoy PhysBones on the pecs and tail, and a tail parenting fix.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public class BasaultusSetupWindow : EditorWindow
    {
        VRCAvatarDescriptor avatar;
        SkinnedMeshRenderer body;
        readonly BasaultusBuilder.Options opt = new BasaultusBuilder.Options();
        Vector2 scroll;

        [MenuItem("Tools/Basaultus Pooltoy/Setup Window")]
        static void Open() => GetWindow<BasaultusSetupWindow>("Basaultus Setup");

        string lastStuck;
        int eyePreview;

        void OnEnable()
        {
            lastStuck = BasaultusBuilder.LastUnfinishedStep();
            if (avatar == null) avatar = FindObjectsOfType<VRCAvatarDescriptor>().FirstOrDefault();
            if (avatar != null && body == null) body = BasaultusBuilder.FindBody(avatar);
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Basaultus Pooltoy Setup", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Needs VRChat Avatars SDK 3.10.6 or newer (Material Contacts and Advanced Contact Parameters).", MessageType.Info);
            if (lastStuck != null)
            {
                EditorGUILayout.HelpBox("The last build didn't finish (Unity closed or crashed). It stopped during:\n" + lastStuck +
                    "\nPlease send the build log (button below) so the cause can be fixed.", MessageType.Error);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Show build log")) EditorUtility.RevealInFinder(BasaultusBuilder.BuildLogPath);
                    if (GUILayout.Button("Dismiss")) lastStuck = null;
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Step 1 - Imports", EditorStyles.boldLabel);
            if (GUILayout.Button("Configure imports (humanoid rig, textures, sounds)"))
                BasaultusBuilder.ConfigureImports();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Step 2 - Avatar", EditorStyles.boldLabel);
            if (GUILayout.Button("Create avatar in scene"))
            {
                avatar = BasaultusBuilder.CreateAvatarInScene();
                body = BasaultusBuilder.FindBody(avatar);
            }
            avatar = (VRCAvatarDescriptor)EditorGUILayout.ObjectField("Avatar", avatar, typeof(VRCAvatarDescriptor), true);
            body = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Body mesh", body, typeof(SkinnedMeshRenderer), true);
            if (avatar != null && body == null && GUILayout.Button("Find body mesh")) body = BasaultusBuilder.FindBody(avatar);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Restriction", EditorStyles.boldLabel);
            opt.restrictArms = EditorGUILayout.Toggle("Restrict arms", opt.restrictArms);
            opt.restrictLegs = EditorGUILayout.Toggle("Restrict legs", opt.restrictLegs);
            opt.restrictHead = EditorGUILayout.Toggle("Restrict head", opt.restrictHead);
            opt.armStrength = EditorGUILayout.Slider("Arm strength at 100%", opt.armStrength, 0f, 1f);
            opt.legStrength = EditorGUILayout.Slider("Leg strength at 100%", opt.legStrength, 0f, 1f);
            opt.headStrength = EditorGUILayout.Slider("Head strength at 100%", opt.headStrength, 0f, 1f);
            opt.armRestDown = EditorGUILayout.Slider(new GUIContent("Arms rest angle (down)", "Degrees below the T-pose the restricted arms settle at. Negative raises them above horizontal."), opt.armRestDown, -30f, 85f);
            opt.slowWalking = EditorGUILayout.Toggle(new GUIContent("Restriction slows walking",
                "Below the walking lock you walk slower the more restricted you are: walking is pulsed on and off very quickly and the share " +
                "of each pulse spent walking follows the restriction smoothly (VRChat doesn't let avatars set walk speed directly)."), opt.slowWalking);
            using (new EditorGUI.DisabledScope(!opt.slowWalking))
                opt.slowPulseMs = EditorGUILayout.Slider(new GUIContent("Slow-walk pulse (ms)",
                    "Length of one walk/hold pulse. Shorter feels smoother; very short pulses depend on a steady frame rate. 50 ms is a good start."),
                    opt.slowPulseMs, 30f, 120f);
            opt.autoViewPosition = EditorGUILayout.Toggle(new GUIContent("Set view position",
                "Puts the view position on the printed eyes as they are when the avatar stands upright in game (its straightened humanoid " +
                "pose), on every build. A view position from the leaning scene pose is too low and too far forward, which makes the IK " +
                "crouch and pull the body forward so the legs end up angled back. Untick to keep a view position you placed yourself."), opt.autoViewPosition);
            opt.uploadUpright = EditorGUILayout.Toggle(new GUIContent("Stand upright in the scene",
                "After building, poses the skeleton in the scene the way the avatar stands in game (straight spine and legs, feet on the " +
                "floor). VRChat measures the head-to-camera offset on the uploaded pose; the model's own leaning pose made the head IK pull " +
                "the body forward so the legs ended up behind you. Remove systems puts the model's own pose back."), opt.uploadUpright);
            opt.smoothWalkAnim = EditorGUILayout.Toggle(new GUIContent("Smooth walk animation",
                "Stops the legs jittering while walking is slowed. Uses a copy of your Base (locomotion) controller whose walk/run blend trees " +
                "read a smoothed speed, so the on/off pulses average out into a steady slower walk. Turning it off puts your own Base controller back."), opt.smoothWalkAnim);
            using (new EditorGUI.DisabledScope(!opt.smoothWalkAnim))
                opt.walkSmoothing = EditorGUILayout.Slider(new GUIContent("Walk smoothing (s)",
                    "How quickly the walk animation follows your real speed while the restriction is slowing you. Higher is smoother but starts and stops " +
                    "a little later. When you're not slowed there's no smoothing at all, so normal walking starts and stops instantly."), opt.walkSmoothing, 0.05f, 0.5f);
            opt.locomotionLock = EditorGUILayout.Slider("Walking locks at", opt.locomotionLock, 0.05f, 1f);
            opt.trackingLock = EditorGUILayout.Slider("Full tracking lock at", opt.trackingLock, 0.5f, 1f);
            opt.touchFollowsVisibleHands = EditorGUILayout.Toggle(new GUIContent("Touch follows visible hands",
                "Moves the hand/finger touch contacts and PhysBone hand colliders onto the restricted (visible) hands."), opt.touchFollowsVisibleHands);
            opt.visionLimiter = EditorGUILayout.Toggle("Head restriction limits view", opt.visionLimiter);
            opt.visionCone = EditorGUILayout.Slider("Free view cone (deg)", opt.visionCone, 20f, 110f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Features", EditorStyles.boldLabel);
            opt.squish = EditorGUILayout.Toggle(new GUIContent("Touch squish",
                "Hands, fingers, feet, heads and bodies (yours and other players') dent the vinyl. One contact receiver per body region, " +
                "8 touches each, so up to 184 touches at once."), opt.squish);
            opt.armBinder = EditorGUILayout.Toggle(new GUIContent("Arm binder (menu toggle)",
                "Restraints > Arm Binder: pulls your arms behind your back into a laced latex binder with a padlock. Once on, only another " +
                "player touching the padlock with a finger takes it off, and your other Basaultus menu controls are frozen. Needs Restrict arms. " +
                "Not saved: rejoining frees you. (VRChat's own menus can't be blocked by an avatar.)"), opt.armBinder);
            opt.ballMitts = EditorGUILayout.Toggle(new GUIContent("Ball mitts (menu toggle)",
                "Restraints > Ball Mitts: latex balls over your hands with padlocked wrist cuffs; fingers tucked in. Locked like the binder. " +
                "(Picking up world objects can't be blocked by an avatar.)"), opt.ballMitts);
            opt.bapperPaws = EditorGUILayout.Toggle(new GUIContent("Bapper paws (menu toggle)",
                "Restraints > Bapper Paws: big smooth rubber paws with pink pads, on sleeves up to just before the elbow. Your wrists bend them only a little and slowly. " +
                "Another player takes them off at the padlock near the elbow. Your menu stays open."), opt.bapperPaws);
            opt.postureCollar = EditorGUILayout.Toggle(new GUIContent("Posture collar (menu toggle)",
                "Restraints > Posture Collar: a tall padded collar that holds your visible head nearly straight ahead; your view past that fades out. " +
                "Locked like the binder. Its front ring holds the leash."), opt.postureCollar);
            opt.hobble = EditorGUILayout.Toggle(new GUIContent("Hobble (menu toggle)",
                "Restraints > Hobble: a cuff on each foot with a short chain. Slow, short steps. Locked like the binder."), opt.hobble);
            using (new EditorGUI.DisabledScope(!opt.postureCollar))
                opt.leash = EditorGUILayout.Toggle(new GUIContent("Leash (menu toggle)", "Restraints > Leash and Tablet > Leash: clips to the collar; other players can grab it."), opt.leash);
            opt.towing = EditorGUILayout.Toggle(new GUIContent("Towing by leash and handles",
                "Pulling the leash or a vinyl handle can walk you along. An avatar can't move you by itself: this needs the free program OSCLeash running " +
                "on your PC, and OSC switched on in VRChat. Restraints > Leash and Tablet > Others can tow me switches it off."), opt.towing);
            opt.visor = EditorGUILayout.Toggle(new GUIContent("Visor (menu toggle)",
                "Drone > Visor: a dark glass band over the eyes. It shows the tablet's commands, and rings while you talk."), opt.visor);
            opt.tablet = EditorGUILayout.Toggle(new GUIContent("Command tablet",
                "A badge at the belt opens a board of 24 buttons that only other players can press (index finger): commands and your restrictions. " +
                "Restraints > Leash and Tablet > Others can control me takes it away; that switch is never locked."), opt.tablet);
            opt.touchSignals = EditorGUILayout.Toggle(new GUIContent("Touch signals for haptics",
                "Sends how deep others press into each part of you over OSC (Touch_Chest, Touch_Belly, ...), for haptic vests and straps."), opt.touchSignals);
            opt.insideBlackout = EditorGUILayout.Toggle(new GUIContent("Black inside the body",
                "When your camera goes inside your own body (anywhere but the head), your view goes black instead of seeing through the " +
                "vinyl. Only your own first-person view; not in mirrors or the VRChat camera; off while Printed Eye View is on."), opt.insideBlackout);
            using (new EditorGUI.DisabledScope(!opt.squish))
                opt.worldSquish = EditorGUILayout.Toggle(new GUIContent("World squish (menu toggle)",
                    "Anything else pressing into you dents the vinyl too: floors, walls, props, other avatars' tails and props. Uses the camera " +
                    "depth texture, so it's seen from each viewer's angle and works where the touching surface is between them and you. " +
                    "Adds a tiny invisible shadow light (1 light for performance rank) so every world has a depth texture. On by default, " +
                    "synced, saved; turn it off in the menu (World Squish)."), opt.worldSquish);
            opt.noseSqueak = EditorGUILayout.Toggle("Nose squeak", opt.noseSqueak);
            opt.limbCreaks = EditorGUILayout.Toggle("Limb vinyl creaks", opt.limbCreaks);
            opt.vinylVoice = EditorGUILayout.Toggle("Vinyl voice toggle", opt.vinylVoice);
            opt.physBones = EditorGUILayout.Toggle("Pec + tail PhysBones", opt.physBones);
            opt.creakVolume = EditorGUILayout.Slider("Creak volume", opt.creakVolume, 0f, 1.5f);
            if (GUILayout.Button(new GUIContent("Play a limb creak (test)", "Plays a random limb creak here in the editor, to check the sounds are imported and audible.")))
            {
                int n = BasaultusBuilder.PreviewSound("limb_creak");
                if (n == 0) EditorUtility.DisplayDialog("No limb creaks", "No limb_creak sounds were found under Assets/Basaultus/Sounds. Re-copy the Basaultus folder and click Configure imports.", "OK");
            }
            opt.creakSensitivity = EditorGUILayout.Slider(new GUIContent("Creak sensitivity",
                "How easily hand and foot movement creaks. Higher = slower movement already creaks. At 1 a hand has to move about 0.9 " +
                "(and a foot 1.1) relative to your chest / hips; the default 2 halves that. Check the live values in VRChat's Action Menu > " +
                "Options > Debug (BasLimb_HandL_SenderVelocityMagnitude) to tune it."), opt.creakSensitivity, 0.5f, 5f);
            opt.latexSkin = EditorGUILayout.Toggle(new GUIContent("Null drone latex skin toggle",
                "Adds a Drone > Null Drone Latex toggle: glossy black latex instead of the grey vinyl, orange accents and the light underbelly " +
                "kept, no printed face. Seams and wrinkles stay. Synced and saved."), opt.latexSkin);
            opt.mouthRing = EditorGUILayout.Toggle(new GUIContent("Mouth ring toggle",
                "Adds Drone > Mouth Ring: a rubber hole where the mouth is, with a thick rubber ring round the rim. Synced and saved."), opt.mouthRing);
            using (new EditorGUI.DisabledScope(!opt.mouthRing))
                opt.drool = EditorGUILayout.Toggle(new GUIContent("Drool toggle",
                    "Adds Drone > Drool: a little drool seeping over the bottom of the mouth ring and hanging in a strand (PhysBone: it swings, " +
                    "stretches and can be grabbed). Shows while the mouth ring is on; on by default, synced and saved."), opt.drool);
            opt.breathingGear = EditorGUILayout.Toggle(new GUIContent("Breathing gear toggle",
                "Adds Drone > Breathing Gear: thick ribbed hoses from the sides of the snout over the shoulders to big twin tanks on the back. " +
                "They follow your head and ride out with the inflation. Synced and saved."), opt.breathingGear);
            opt.limbPortals = EditorGUILayout.Toggle(new GUIContent("Limb portals",
                "Restraints > Portals: a toggle per spot (each elbow, knee and shoulder). On, the limb past it is gone and a smooth " +
                "steel cap with a printed lock closes the end. The cap keeps its size: when he inflates, the vinyl is held there and balloons out around it. Not saved (off when you rejoin)."), opt.limbPortals);
            using (new EditorGUI.DisabledScope(!opt.limbPortals))
            {
                opt.robotLegs = EditorGUILayout.Toggle(new GUIContent("Robot sword legs",
                    "Portals > Robot Sword Legs: both knee caps on, and bolted onto each a mechanical leg: hinge, hoses, armoured frame and a blade that goes back to the " +
                    "hock and down to a sharp point on the ground under your ankle."), opt.robotLegs);
                opt.robotArms = EditorGUILayout.Toggle(new GUIContent("Robot sword arms",
                    "Portals > Robot Sword Arms: both elbow caps on, and bolted onto each a mechanical forearm with a sword that ends about where the " +
                    "fingertips were."), opt.robotArms);
            }
            opt.hornsSpikes = EditorGUILayout.Toggle(new GUIContent("Inflated horns",
                "Big inflated dragon horns on the head: seamed vinyl tubes with round tips, " +
                "rooted inside the head. Each has its own PhysBone: they bounce and can be grabbed."), opt.hornsSpikes);
            using (new EditorGUI.DisabledScope(!opt.hornsSpikes))
                opt.hornWobble = EditorGUILayout.Slider(new GUIContent("Horn wobble",
                    "How floppy the horns are. Higher: less damping, so every head turn sets them wobbling and they take a long time to settle."),
                    opt.hornWobble, 0f, 1f);
            opt.muscleJiggle = EditorGUILayout.Toggle(new GUIContent("Muscle jiggle",
                "The big muscles (deltoids, biceps, triceps, forearms, lats, traps, quads, calves) bounce like inflated vinyl " +
                "when you move. Builds a copy of the body mesh with jiggle bones; Clean puts the original back."), opt.muscleJiggle);
            using (new EditorGUI.DisabledScope(!opt.muscleJiggle))
                opt.jiggleAmount = EditorGUILayout.Slider(new GUIContent("Jiggle amount", "How much of each muscle moves with its jiggle bone."), opt.jiggleAmount, 0.2f, 1f);
            opt.creakRange = EditorGUILayout.Slider(new GUIContent("Creak range (m)", "How far away other players can hear your limb creaks."), opt.creakRange, 5f, 40f);

            opt.eyeView = EditorGUILayout.Toggle(new GUIContent("Printed Eye View toggle (VR)",
                "Adds a menu toggle (off by default) that makes each eye see from the printed eye on that side of the snout, looking " +
                "straight ahead (or turned slightly outward), with your own head visible. Only you see it. Can be uncomfortable: wide-set eyes " +
                "make the world look small."), opt.eyeView);
            using (new EditorGUI.DisabledScope(!opt.eyeView))
                opt.eyeOutward = EditorGUILayout.Slider(new GUIContent("Eye view: outward angle (deg)",
                    "Turns each eye's view outward, the way the printed eyes sit on the round sides of the snout (their surface faces about 71 " +
                    "degrees out). 0 = both look straight ahead (most comfortable); the default 18 is a quarter of the printed eyes' angle. " +
                    "More than ~25 makes it hard to see depth straight ahead."), opt.eyeOutward, 0f, 45f);
            opt.blindness = EditorGUILayout.Toggle(new GUIContent("Blindness toggle",
                "Adds a menu toggle (off by default): you see nothing except the world near your hands, and sound-wave rings from moving " +
                "players nearby and from your own voice. Only you see it."), opt.blindness);
            using (new EditorGUI.DisabledScope(!opt.blindness))
            {
                opt.blindRingSpeed = EditorGUILayout.Slider(new GUIContent("Blind: ring speed threshold",
                    "Other players' heads, bodies, hands and feet only send sound-wave rings while moving faster than this (contact sender speed)."),
                    opt.blindRingSpeed, 0.05f, 3f);
                opt.blindTouchReach = EditorGUILayout.Slider(new GUIContent("Blind: hand reach (m)",
                    "How far from each hand the world shows (the long-range way of feeling around)."), opt.blindTouchReach, 0.1f, 1.5f);
                opt.blindBodyReach = EditorGUILayout.Slider(new GUIContent("Blind: body reach (m)",
                    "A short range all round your body: anything this close to you shows, as if it were touching you, without using your hands. 0 = off."),
                    opt.blindBodyReach, 0f, 0.5f);
            }
            using (new EditorGUI.DisabledScope(!opt.eyeView && !opt.blindness))
                opt.eyeViewDepthLight = EditorGUILayout.Toggle(new GUIContent("Depth light (eye view / blindness)",
                    "These effects need the scene's depth texture; many worlds don't make one. This adds a tiny local-only directional light " +
                    "(only while an effect is on) that makes Unity render it. Counts as 1 light for performance rank."), opt.eyeViewDepthLight);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pump, valve & handles", EditorStyles.boldLabel);
            opt.pump = EditorGUILayout.Toggle(new GUIContent("Pump + valve inflation",
                "Other players pump you up with the floor pump. The only way to let air out is opening the belly valve. Replaces the Inflate dial."), opt.pump);
            using (new EditorGUI.DisabledScope(!opt.pump))
            {
                opt.pumpStep = EditorGUILayout.Slider("Air per pump stroke", opt.pumpStep, 0.01f, 0.2f);
                opt.deflateSeconds = EditorGUILayout.Slider("Full deflate time (s)", opt.deflateSeconds, 3f, 60f);
                opt.pumpSelf = EditorGUILayout.Toggle("I can use the pump too", opt.pumpSelf);
                opt.valveSelf = EditorGUILayout.Toggle("I can open my own valve", opt.valveSelf);
            }
            opt.flat = EditorGUILayout.Toggle(new GUIContent("Can go flat",
                "The valve, left open, lets all the air out until you hang flat. Pumping, a mouth at the valve or Air > Refill Me brings you back."), opt.flat);
            using (new EditorGUI.DisabledScope(!opt.pump))
            {
                opt.mouthPuff = EditorGUILayout.Toggle(new GUIContent("Inflate by mouth", "Another player's head at the belly valve blows you up, a puff at a time."), opt.mouthPuff);
                using (new EditorGUI.DisabledScope(!opt.flat))
                    opt.pin = EditorGUILayout.Toggle(new GUIContent("Pin (menu toggle)", "Air > Pin: hangs a pin on the pump. Whoever pricks you with it pops you flat, with a bang. Off until you turn it on."), opt.pin);
            }
            opt.wallPress = EditorGUILayout.Toggle(new GUIContent("Squash against walls and people", "Your front, back or seat flattens where it meets a wall, the floor or another player."), opt.wallPress);
            opt.slosh = EditorGUILayout.Toggle(new GUIContent("Floaty bob", "Sways gently when full of air and bounces when you land."), opt.slosh);
            opt.inflateRestriction = EditorGUILayout.Slider(new GUIContent("Inflation restricts",
                "How much full inflation restricts you. Combined with the menu restriction."), opt.inflateRestriction, 0f, 1f);
            opt.handles = EditorGUILayout.Toggle("Vinyl handles (arms, thighs, back, tail)", opt.handles);
            using (new EditorGUI.DisabledScope(!opt.handles))
                opt.handleGrab = EditorGUILayout.Toggle(new GUIContent("Handles can be grabbed", "Adds a small PhysBone to each handle (8 total)."), opt.handleGrab);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Testing", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Unity doesn't run VRChat's hand contacts. Add a test hand and drag it in the Scene view: it dents the vinyl, " +
                "pushes the pump's T-handle and opens or closes the belly valve. The Pump Tester previews pumping, deflating and the " +
                "restriction and slow walking it adds, without Play mode.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add test hand")) BasaultusPumpTester.AddHand(avatar);
                if (GUILayout.Button("Remove test hands")) { BasaultusPumpTester.RemoveHands(); BasaultusSquishTester.RemoveSpheres(); }
                if (GUILayout.Button("Open Pump Tester")) BasaultusPumpTester.Open(avatar);
            }
            EditorGUILayout.HelpBox("First-person effects (Printed Eye View, Blindness) only draw for a camera inside your head, and Unity's Game " +
                "view normally shows the scene camera. Add the test camera, enter Play mode with Gesture Manager or Av3Emulator, and turn the " +
                "effect on from the menu. Desktop has no separate eyes, so pick Left or Right eye to preview Printed Eye View.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add first-person test camera")) BasaultusBuilder.AddTestCamera(avatar);
                if (GUILayout.Button("Remove test camera")) BasaultusBuilder.RemoveTestCamera();
            }
            int ep = EditorGUILayout.Popup("Eye view preview", eyePreview, new[] { "Off", "Left eye", "Right eye" });
            if (ep != eyePreview) { eyePreview = ep; BasaultusBuilder.SetEyePreview(ep); }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(avatar == null || body == null))
            {
                if (GUILayout.Button("Step 3 - Build / Rebuild all systems", GUILayout.Height(32)))
                {
                    lastStuck = null; eyePreview = 0;           // Build resets the eye view preview
                    try { BasaultusBuilder.Build(avatar, body, opt); }
                    catch (Exception e)
                    {
                        // report it cleanly (the full error and stack are in the build log) instead of breaking this window's layout
                        Debug.LogException(e);
                        var where = (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("Basaultus")).Take(3).Select(l => l.Trim());
                        EditorUtility.DisplayDialog("Basaultus build failed",
                            e.GetType().Name + ": " + e.Message + "\n\nWhere:\n" + string.Join("\n", where) +
                            "\n\nLast step: " + BasaultusBuilder.LastUnfinishedStep() + "\n\nThe full error is in " + BasaultusBuilder.BuildLogPath +
                            " (Show build log).", "OK");
                    }
                    GUIUtility.ExitGUI();                          // the build changed the scene: start this window's layout afresh
                }
                if (GUILayout.Button("Remove systems"))
                    BasaultusBuilder.Clean(avatar, true);
            }
            BasaultusBuilder.DrawResoniteGUI(avatar, body, opt);
            EditorGUILayout.EndScrollView();
        }
    }

    public static partial class BasaultusBuilder
    {
        public class Options
        {
            public Options Clone() => (Options)MemberwiseClone();
            public bool resoniteMode;
            public float resoniteGravity = 9.81f;
            public bool restrainite = true;          // Resonite: restraints also flip the Restrainite mod's switches (needs the mod)
            public bool limbPortals = true;
            public bool robotLegs = true, robotArms = true;   // Portals > Robot Sword Legs / Arms (needs limb portals)          // Restraints > Portals: a steel cap above each knee, elbow and shoulder, limb hidden past it    // gravity on the Resonite jiggle bones, tail and pecs (m/s^2)                // set by Build for Resonite: nothing that needs VRChat components to work
            public bool restrictArms = true, restrictLegs = true, restrictHead = true;
            public float armStrength = 1f, legStrength = 1f, headStrength = 1f;
            public float armRestDown = 30f;          // restricted arms rest raised out from the body (negative = above horizontal)
            public float locomotionLock = 0.6f, trackingLock = 0.98f;
            public bool slowWalking = true;          // walking slows with the restriction amount below the lock
            public float slowPulseMs = 50f;          // length of one slow-walk pulse (walk + hold)
            public bool autoViewPosition = true;
            public bool uploadUpright = true;       // leave the scene skeleton in the straightened standing pose (what VRChat measures)     // set the view position on every build (eyes in the straightened humanoid pose)
            public bool smoothWalkAnim = true;       // Base layer copy whose walk blend trees read smoothed velocity
            public float walkSmoothing = 0.12f;      // smoothing time of that velocity while slowed (s)
            public float creakRange = 20f;           // how far away limb creaks can be heard (m)
            public bool latexSkin = true;            // "Null Drone Latex" skin toggle (synced, saved)
            public bool mouthRing = true;            // Drone > Mouth Ring toggle (rubber hole + ring, synced, saved)
            public bool drool = true;                // Drone > Drool toggle (drool from the ring, PhysBone strand; on by default)
            public bool breathingGear = true;        // Drone > Breathing Gear toggle (hoses + twin tanks, synced, saved)
            public bool hornsSpikes = true;          // inflated dragon horns, each with its own PhysBone
            public float hornWobble = 0.85f;         // 0 = firm horns that settle quickly, 1 = very floppy, wobble for a long time
            public bool muscleJiggle = true;         // inflated jiggle on the big muscles (jiggle bones + PhysBones)
            public float jiggleAmount = 1f;          // how much of each muscle jiggles
            public bool eyeView = true;              // "Printed Eye View" menu toggle (off by default in game)
            public float eyeOutward = 18f;           // each eye turned outward by this much (printed eyes face ~71 deg out)
            public bool eyeViewDepthLight = true;    // tiny shadow-casting light so every world has a depth texture
            public bool blindness = true;            // "Blindness" menu toggle (off by default in game)
            public float blindRingSpeed = 0.5f;      // other players' body parts send sound-wave rings above this speed
            public float blindTouchReach = 0.6f;     // touch vision reach around each hand (m, at the avatar's size): the long range
            public float blindBodyReach = 0.15f;     // short range all round the body (m past each body region)
            public bool pump = true, pumpSelf = false, valveSelf = true;   // floor pump for others; only the valve deflates
            public float pumpStep = 0.04f, deflateSeconds = 12f;
            public float inflateRestriction = 1f;    // how much full inflation restricts (combined with the menu amount)
            public bool flat = true;                 // the valve (left open) and the pin can empty him completely: flat until pumped up again
            public bool mouthPuff = true;            // a head at the belly valve blows him up, puff by puff
            public bool pin = true;                  // Air > Pin: a pin on a cord at the pump that pops him
            public bool wallPress = true;            // the body squashes against walls, floors and other players (VRCRaycast)
            public bool slosh = true;                // floaty bob when full of air, bounce on landing
            public bool handles = true, handleGrab = true;
            public bool touchFollowsVisibleHands = true, visionLimiter = true;
            public float visionCone = 60f;
            public bool armBinder = true;            // Restraints > Arm Binder (needs Restrict arms for the pose)
            public bool ballMitts = true;            // Restraints > Ball Mitts
            public bool bapperPaws = true;           // Restraints > Bapper Paws
            public bool postureCollar = true;        // Restraints > Posture Collar: head held straight, ring for the leash
            public bool hobble = true;               // Restraints > Hobble: foot cuffs with a chain, short slow steps
            public bool leash = true;                // Restraints > Leash (clips to the collar), others can grab it
            public bool towing = true;               // pulling the leash or a handle is offered to OSCLeash (a separate PC program) as movement
            public bool visor = true;                // Drone > Visor: dark band over the eyes, shows commands
            public bool touchSignals = true;         // Touch_... parameters over OSC for haptic gear (local, free)
            public bool tablet = true;               // command tablet at the belt: other players give commands and switch his restrictions
            public bool insideBlackout = true;       // your view goes black when your camera is inside the body (not the head)
            public bool worldSquish = true;          // depth squish from anything (world, other avatars' meshes) + its depth light
            public bool squish = true, noseSqueak = true, limbCreaks = true, vinylVoice = true, physBones = true;
            public float creakVolume = 1f;
            public float creakSensitivity = 2f;      // limb creak speed thresholds are divided by this
        }

        public const string Root = "Assets/Basaultus";
        const string Prefix = "BAS_";
        const string ProxyPrefix = "BAS_P_";
        const string P_RestrictOn = "BAS_RestrictOn";
        const string P_SlowWalk = "BAS_SlowWalk";    // synced: the restriction is pulsing walking (the Base layer smooths only then)
        const string P_WalkOn = "BAS_WalkPulseOn", P_WalkOff = "BAS_WalkPulseOff";   // local: slow-walk phase speeds (animated parameters)
        const string P_EyeView = "BAS_EyeView";      // local: Printed Eye View on
        const string P_EyeViewTest = "BAS_EyeViewTest";  // local: Printed Eye View desktop test (left printed eye)
        const string P_Blind = "BAS_Blind";          // local: Blindness on
        const string P_Latex = "BAS_LatexSkin";      // synced + saved: null drone latex skin
        const string P_WorldSquish = "BAS_WorldSquish"; // synced + saved: depth squish from anything (on by default)
        const string P_Restrict = "BAS_Restriction", P_Inflate = "BAS_Inflate", P_Voice = "BAS_VinylVoice", P_Nose = "BAS_NoseTouch";
        static readonly string[] LimbKeys = { "HandL", "HandR", "FootL", "FootR" };

        // FBX bone -> Unity humanoid bone (the right side of this rig is named *.L.001)
        static readonly string[,] HumanMap =
        {
            {"Hips","spine"}, {"Spine","spine.001"}, {"Chest","spine.002"}, {"UpperChest","spine.003"}, {"Neck","spine.004"}, {"Head","spine.005"},
            {"LeftShoulder","shoulder.L"}, {"LeftUpperArm","upper_arm.L"}, {"LeftLowerArm","forearm.L"}, {"LeftHand","hand.L"},
            {"RightShoulder","shoulder.L.001"}, {"RightUpperArm","upper_arm.L.001"}, {"RightLowerArm","forearm.L.001"}, {"RightHand","hand.L.001"},
            {"LeftUpperLeg","thigh.L"}, {"LeftLowerLeg","shin.L"}, {"LeftFoot","foot.L"}, {"LeftToes","toe.L"},
            {"RightUpperLeg","thigh.R"}, {"RightLowerLeg","shin.R"}, {"RightFoot","foot.R"}, {"RightToes","toe.R"},
            {"Left Thumb Proximal","thumb.01.L"}, {"Left Thumb Intermediate","thumb.02.L"}, {"Left Thumb Distal","thumb.03.L"},
            {"Left Index Proximal","f_index.01.L"}, {"Left Index Intermediate","f_index.02.L"}, {"Left Index Distal","f_index.03.L"},
            {"Left Middle Proximal","f_middle.01.L"}, {"Left Middle Intermediate","f_middle.02.L"}, {"Left Middle Distal","f_middle.03.L"},
            {"Left Ring Proximal","f_ring.01.L"}, {"Left Ring Intermediate","f_ring.02.L"}, {"Left Ring Distal","f_ring.03.L"},
            {"Left Little Proximal","f_pinky.01.L"}, {"Left Little Intermediate","f_pinky.02.L"}, {"Left Little Distal","f_pinky.03.L"},
            {"Right Thumb Proximal","thumb.01.L.001"}, {"Right Thumb Intermediate","thumb.02.L.001"}, {"Right Thumb Distal","thumb.03.L.001"},
            {"Right Index Proximal","f_index.01.L.001"}, {"Right Index Intermediate","f_index.02.L.001"}, {"Right Index Distal","f_index.03.L.001"},
            {"Right Middle Proximal","f_middle.01.L.001"}, {"Right Middle Intermediate","f_middle.02.L.001"}, {"Right Middle Distal","f_middle.03.L.001"},
            {"Right Ring Proximal","f_ring.01.L.001"}, {"Right Ring Intermediate","f_ring.02.L.001"}, {"Right Ring Distal","f_ring.03.L.001"},
            {"Right Little Proximal","f_pinky.01.L.001"}, {"Right Little Intermediate","f_pinky.02.L.001"}, {"Right Little Distal","f_pinky.03.L.001"},
        };

        // ============================================================================================ imports
        public static void ConfigureImports()
        {
            string fbx = Root + "/Model/Basaultus_Pooltoy_v3.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { Debug.LogError("[Basaultus] FBX not found at " + fbx); return; }
            imp.importBlendShapes = true;
            imp.importBlendShapeNormals = ModelImporterNormals.None;   // the FBX has no smoothing groups to calculate them from
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var hd = imp.humanDescription;
            hd.human = BuildHumanBones(model);
            hd.skeleton = BuildSkeleton(model);
            hd.upperArmTwist = 0.5f; hd.lowerArmTwist = 0.5f; hd.upperLegTwist = 0.5f; hd.lowerLegTwist = 0.5f;
            hd.armStretch = 0.05f; hd.legStretch = 0.05f; hd.feetSpacing = 0f; hd.hasTranslationDoF = false;
            imp.humanDescription = hd;
            imp.userData = TPoseMarker;                                  // lets Build tell whether this import step is current
            imp.SaveAndReimport();

            Tex(Root + "/Textures/Basaultus_BaseColor.png", true, false);
            Tex(Root + "/Textures/Basaultus_Normal.png", false, true);
            Tex(Root + "/Textures/Basaultus_Wrinkles.png", false, true);
            Tex(Root + "/Textures/Basaultus_Mask.png", false, false);
            Tex(Root + "/Textures/Basaultus_MetallicSmoothness.png", false, false);
            Tex(Root + "/Textures/Basaultus_Latex_BaseColor.png", true, false);
            Tex(Root + "/Textures/Basaultus_Latex_Mask.png", false, false);
            Tex(Root + "/Textures/Basaultus_Latex_MetallicSmoothness.png", false, false);
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Sounds" }))
            {
                var ai = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as AudioImporter;
                if (ai == null) continue;
                ai.forceToMono = true;
                var s = ai.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.75f;
                ai.defaultSampleSettings = s;
                ai.SaveAndReimport();
            }
            Debug.Log("[Basaultus] Imports configured (humanoid rig mapped explicitly; the right side of this rig uses *.L.001 names).");
        }

        static void Tex(string path, bool srgb, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Basaultus] Missing texture " + path); return; }
            ti.textureShape = TextureImporterShape.Texture2D;          // a Cube shape leaves the material's 2D slots empty
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 4096;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = false;
            ti.streamingMipmaps = true;
            ti.SaveAndReimport();
        }

        static HumanBone[] BuildHumanBones(GameObject model)
        {
            var names = new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            var list = new List<HumanBone>();
            for (int i = 0; i < HumanMap.GetLength(0); i++)
            {
                if (!names.Contains(HumanMap[i, 1])) continue;
                var hb = new HumanBone { humanName = HumanMap[i, 0], boneName = HumanMap[i, 1] };
                hb.limit.useDefaultValues = true;
                list.Add(hb);
            }
            return list.ToArray();
        }

        // The humanoid reference pose. Unity treats this pose as a perfect T-pose and copies any bend in it into every
        // animation, and this model's bind pose isn't one (hips tilted 14 deg forward, neck 13 deg, knees bent 21 deg),
        // which made the avatar lean forward in game. So the reference is a straightened copy of the
        // bind pose: spine and neck vertical, legs straight down, soles flat, arms level. The model and its skinning are untouched.
        const string TPoseMarker = "basaultus-tpose-3";

        static SkeletonBone[] BuildSkeleton(GameObject model)
        {
            var inst = UnityEngine.Object.Instantiate(model);
            inst.name = model.name;
            inst.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;
                var all = inst.GetComponentsInChildren<Transform>(true);
                Transform F(string n) => all.FirstOrDefault(t => t.name == n);
                // rotate a bone (with everything under it) so that it points at its child along dir
                void Aim(string bone, string child, Func<Vector3, Vector3> dir)
                {
                    var b = F(bone); var c = F(child);
                    if (b == null || c == null) return;
                    var cur = c.position - b.position;
                    if (cur.sqrMagnitude < 1e-12f) return;
                    var want = dir(cur);
                    if (want.sqrMagnitude < 1e-12f) return;
                    b.rotation = Quaternion.FromToRotation(cur, want) * b.rotation;
                }
                Func<Vector3, Vector3> Up = _ => Vector3.up, Down = _ => Vector3.down;
                Func<Vector3, Vector3> Out = d => new Vector3(Mathf.Sign(d.x), 0f, 0f);                          // straight out sideways
                // the soles stand flat in the model's own pose. The bone inside the foot slopes from the ankle down to the toes, so
                // levelling that bone would tip the toes 13 degrees up: the feet keep the turn they have in the model instead.
                var flat = new[] { "L", "R" }.Select(sd => F("foot." + sd)).Where(t => t != null).ToDictionary(t => t, t => t.rotation);
                // spine first (it carries the legs and arms with it), then legs, then arms
                string[] chain = { "spine", "spine.001", "spine.002", "spine.003", "spine.004", "spine.005" };
                for (int i = 0; i < chain.Length - 1; i++) Aim(chain[i], chain[i + 1], Up);
                foreach (var sd in new[] { "L", "R" })
                {
                    Aim("thigh." + sd, "shin." + sd, Down);
                    Aim("shin." + sd, "foot." + sd, Down);
                }
                foreach (var f in flat) f.Key.rotation = f.Value;
                foreach (var sd in new[] { ".L", ".L.001" })
                {
                    Aim("upper_arm" + sd, "forearm" + sd, Out);
                    Aim("forearm" + sd, "hand" + sd, Out);
                    Aim("hand" + sd, "f_middle.01" + sd, Out);
                }
                return inst.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
                {
                    name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                }).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(inst); }
        }

        // ============================================================================================ scene avatar
        public static VRCAvatarDescriptor CreateAvatarInScene()
        {
            var mi = AssetImporter.GetAtPath(Root + "/Model/Basaultus_Pooltoy_v3.fbx") as ModelImporter;
            if (mi != null && mi.animationType != ModelImporterAnimationType.Human) ConfigureImports();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Model/Basaultus_Pooltoy_v3.fbx");
            if (fbx == null) { Debug.LogError("[Basaultus] FBX missing."); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            go.name = "Basaultus Pooltoy";
            Undo.RegisterCreatedObjectUndo(go, "Create Basaultus");
            var desc = go.GetComponent<VRCAvatarDescriptor>();
            if (desc == null) desc = Undo.AddComponent<VRCAvatarDescriptor>(go);
            var anim = go.GetComponent<Animator>();
            if (anim != null && anim.isHuman) SetViewPosition(desc, anim);
            else Debug.LogWarning("[Basaultus] Run 'Configure imports' first so the model is humanoid.");
            var smr = FindBody(desc);
            if (smr != null) { var m = BuildMaterial(); if (m != null) AssignMaterial(smr, m); }
            Selection.activeGameObject = go;
            return desc;
        }

        // The eyes, measured on the head. VRChat calibrates (and stands the avatar) in the humanoid reference pose, which for
        // this model is the straightened pose (spine and neck upright, legs straight), not the leaning, knee-bent scene pose.
        // A view position taken from the scene pose sits too low and too far forward: the IK then has to crouch the body and
        // drag it forward under your headset, so the planted feet end up behind you. So the eye point is carried into the
        // straightened pose and grounded on the feet there.
        static void SetViewPosition(VRCAvatarDescriptor desc, Animator anim)
        {
            var root = desc.transform;
            Frame(anim, root, out var fwd, out var up, out var s);
            var head = HumanBone(anim, HumanBodyBones.Head);
            if (head == null) return;
            var eyeWorld = head.position + up * (0.194f * s) + fwd * (0.379f * s);
            Vector3 vp = root.InverseTransformPoint(eyeWorld);
            string how = "scene pose";
            var rest = RestPoseFromAvatar(anim);
            var footL = HumanBone(anim, HumanBodyBones.LeftFoot); var footR = HumanBone(anim, HumanBodyBones.RightFoot);
            if (rest != null && footL != null && footR != null)
            {
                Matrix4x4 Ref(Transform t)                                     // root-local matrix of t in the straightened pose
                {
                    var m = Matrix4x4.identity;
                    for (var x = t; x != null && x != root; x = x.parent)
                        m = Matrix4x4.TRS(x.localPosition, rest.TryGetValue(x.name, out var q) ? q : x.localRotation, x.localScale) * m;
                    return m;
                }
                var eye = Ref(head).MultiplyPoint3x4(head.InverseTransformPoint(eyeWorld));
                float footScene = Mathf.Min(root.InverseTransformPoint(footL.position).y, root.InverseTransformPoint(footR.position).y);
                float footRef = Mathf.Min(Ref(footL).MultiplyPoint3x4(Vector3.zero).y, Ref(footR).MultiplyPoint3x4(Vector3.zero).y);
                eye.y += footScene - footRef;                                  // feet on the ground in both poses
                eye.x = 0f;                                                    // centred
                vp = eye; how = "straightened humanoid pose";
            }
            var old = desc.ViewPosition;
            Undo.RecordObject(desc, "Set view position");
            desc.ViewPosition = vp;
            Step($"view position from the {how}: {old.x:F3}, {old.y:F3}, {old.z:F3} -> {vp.x:F3}, {vp.y:F3}, {vp.z:F3}");
            Debug.Log($"[Basaultus] View position set from the {how}: ({old.x:F3}, {old.y:F3}, {old.z:F3}) -> ({vp.x:F3}, {vp.y:F3}, {vp.z:F3}).");
        }

        // ---- scene pose
        // The model's own (bind) pose leans forward with bent knees. In game the avatar stands in the straightened humanoid pose,
        // and VRChat measures the head-to-camera offset on the pose the avatar is uploaded in. Uploading the leaning pose made the
        // head IK pull the head toward where it sat in that pose (forward and down), dragging the body forward over the planted
        // feet. So the build measures everything on the bind pose, then leaves the skeleton standing upright; Clean undoes it.
        static void RestoreBindPose(Transform root)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Model/Basaultus_Pooltoy_v3.fbx");
            if (model == null) return;
            var src = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t != model.transform && !src.ContainsKey(t.name)) src[t.name] = t;
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root || t.name.StartsWith(Prefix)) continue;
                if (!src.TryGetValue(t.name, out var m)) continue;
                Vector3 lp = m.localPosition, ls = m.localScale; var lr = m.localRotation;
                if (!SameParent(t, m, root, model.transform))                // the tail root after the tail-parent fix
                {
                    // the model's own place for it, measured from the parent it has now
                    if (t.parent == null || !src.TryGetValue(t.parent.name, out var mp)) continue;
                    lp = mp.InverseTransformPoint(m.position); lr = Quaternion.Inverse(mp.rotation) * m.rotation;
                    ls = m.lossyScale * (1f / mp.lossyScale.x);
                }
                if (t.localPosition == lp && t.localRotation == lr && t.localScale == ls) continue;
                Undo.RecordObject(t, "Bind pose");
                t.localPosition = lp; t.localRotation = lr; t.localScale = ls;
                n++;
            }
            if (n > 0) Step($"restored the model's own pose on {n} transforms");
        }

        static bool SameParent(Transform t, Transform m, Transform root, Transform modelRoot) =>
            (t.parent == root && m.parent == modelRoot) || (t.parent != null && m.parent != null && t.parent.name == m.parent.name);

        static void PoseUpright(Transform root, Animator anim)
        {
            var rest = RestPoseFromAvatar(anim);
            if (rest == null) { Step("upright pose skipped: no humanoid skeleton"); return; }
            var footL = HumanBone(anim, HumanBodyBones.LeftFoot); var footR = HumanBone(anim, HumanBodyBones.RightFoot);
            var hips = HumanBone(anim, HumanBodyBones.Hips);
            float FootY() => Mathf.Min(root.InverseTransformPoint(footL.position).y, root.InverseTransformPoint(footR.position).y);
            float before = footL != null && footR != null ? FootY() : 0f;
            int n = 0;
            // the stored rotations are relative to each bone's parent in the model. The tail root hangs on the hips here instead of the
            // armature, so its stored one would turn the tail straight up: it keeps pointing the way the model has it.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Model/Basaultus_Pooltoy_v3.fbx");
            var moved = new List<(Transform t, Quaternion world)>();
            if (model != null)
            {
                var src = new Dictionary<string, Transform>();
                foreach (var m in model.GetComponentsInChildren<Transform>(true)) if (m != model.transform && !src.ContainsKey(m.name)) src[m.name] = m;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t != root && !t.name.StartsWith(Prefix) && !t.name.StartsWith(ProxyPrefix) && src.TryGetValue(t.name, out var m) && !SameParent(t, m, root, model.transform))
                        moved.Add((t, t.rotation));
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                string name = t.name.StartsWith(ProxyPrefix) ? t.name.Substring(ProxyPrefix.Length) : t.name;
                if (t.name.StartsWith(Prefix) && !t.name.StartsWith(ProxyPrefix)) continue;
                if (moved.Any(x => x.t == t) || !rest.TryGetValue(name, out var q) || Quaternion.Angle(t.localRotation, q) < 0.01f) continue;
                Undo.RecordObject(t, "Upright pose");
                t.localRotation = q;
                n++;
            }
            foreach (var (t, world) in moved) { Undo.RecordObject(t, "Upright pose"); t.rotation = world; }
            // straight legs reach lower than bent ones: lift the hips so the feet stand where they did
            if (hips != null && footL != null && footR != null)
            {
                float lift = before - FootY();
                if (Mathf.Abs(lift) > 1e-5f)
                {
                    Undo.RecordObject(hips, "Upright pose");
                    hips.position += root.TransformVector(Vector3.up * lift);
                }
                Step($"upright pose: {n} bones straightened, hips lifted {lift * 100f:0.0} cm (scene units)");
            }
        }

        public static SkinnedMeshRenderer FindBody(VRCAvatarDescriptor desc)
        {
            if (desc == null) return null;
            var smrs = desc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var s in smrs)
                if (s.sharedMesh != null && s.sharedMesh.GetBlendShapeIndex("MuscleInflate") >= 0) return s;
            return smrs.OrderByDescending(s => s.sharedMesh != null ? s.sharedMesh.vertexCount : 0).FirstOrDefault();
        }

        // avatar frame: forward from the toes, up from the root, scale from the head height (model head = 2.1505 m)
        static void Frame(Animator anim, Transform root, out Vector3 fwd, out Vector3 up, out float s)
        {
            up = root.up;
            var foot = HumanBone(anim, HumanBodyBones.LeftFoot);
            var toe = HumanBone(anim, HumanBodyBones.LeftToes);
            fwd = (foot != null && toe != null) ? Vector3.ProjectOnPlane(toe.position - foot.position, up) : root.forward;
            if (fwd.sqrMagnitude < 1e-6f) fwd = root.forward;
            fwd.Normalize();
            var head = HumanBone(anim, HumanBodyBones.Head);
            s = head != null ? Mathf.Max(0.05f, Vector3.Dot(head.position - root.position, up) / 2.1505f) : 1f;
        }

        // ============================================================================================ build log
        // Every build step is appended straight to Logs/BasaultusBuild.log (opened and closed each time, so it survives an
        // editor crash). If Unity dies mid-build, the setup window shows the step it reached on the next launch.
        public const string BuildLogPath = "Logs/BasaultusBuild.log";

        static void BeginBuildLog(VRCAvatarDescriptor desc, Options o)
        {
            warnedBones.Clear();
            try
            {
                System.IO.Directory.CreateDirectory("Logs");
                if (System.IO.File.Exists(BuildLogPath)) System.IO.File.Copy(BuildLogPath, "Logs/BasaultusBuild-prev.log", true);
                System.IO.File.WriteAllText(BuildLogPath,
                    $"Basaultus build log  {DateTime.Now:yyyy-MM-dd HH:mm:ss}  Unity {Application.unityVersion}\n" +
                    $"avatar: {(desc != null ? desc.name : "none")}  pump {o.pump}  handles {o.handles} (grab {o.handleGrab})  slow walking {o.slowWalking} ({o.slowPulseMs:0} ms)  " +
                    $"physbones {o.physBones}  squish {o.squish}  restrict arms/legs/head {o.restrictArms}/{o.restrictLegs}/{o.restrictHead}\n");
            }
            catch (Exception) { }
            Step("BUILD START");
        }

        static void Step(string what)
        {
            try { System.IO.File.AppendAllText(BuildLogPath, $"{DateTime.Now:HH:mm:ss.fff}  {what}\n"); } catch (Exception) { }
        }

        // the last step of a build that never reached "BUILD DONE" (null if the last build finished or failed normally)
        public static string LastUnfinishedStep()
        {
            try
            {
                if (!System.IO.File.Exists(BuildLogPath)) return null;
                var lines = System.IO.File.ReadAllLines(BuildLogPath).Where(l => l.Trim().Length > 0).ToList();
                int start = lines.FindLastIndex(l => l.Contains("BUILD START"));
                if (start < 0) return null;
                if (lines.Skip(start).Any(l => l.Contains("BUILD DONE") || l.Contains("BUILD FAILED") || l.Contains("BUILD STOPPED"))) return null;
                string last = lines[lines.Count - 1];
                return last.Length > 14 ? last.Substring(14) : last;
            }
            catch (Exception) { return null; }
        }

        // ============================================================================================ build
        public static void Build(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            BeginBuildLog(desc, o);
            try
            {
                BuildSteps(desc, body, o);
                Step("BUILD DONE");
            }
            catch (Exception e)
            {
                Step("BUILD FAILED: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                throw;
            }
        }

        static void BuildSteps(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, Options o)
        {
            var mi = AssetImporter.GetAtPath(Root + "/Model/Basaultus_Pooltoy_v3.fbx") as ModelImporter;
            if (mi != null && mi.userData != TPoseMarker)
            {
                Step("re-running Configure imports (humanoid T-pose fix)");
                Debug.Log("[Basaultus] Updating the humanoid setup first (corrected T-pose, fixes the forward lean in game).");
                ConfigureImports();
                // the model was just re-imported: point the Animator at the fresh humanoid avatar and re-bind it, or every
                // bone lookup in this build comes back empty
                AssetDatabase.Refresh();
                var a0 = desc.GetComponent<Animator>();
                if (a0 != null)
                {
                    var av = AssetDatabase.LoadAllAssetsAtPath(Root + "/Model/Basaultus_Pooltoy_v3.fbx").OfType<Avatar>().FirstOrDefault(x => x.isHuman);
                    if (av != null && a0.avatar != av) { Undo.RecordObject(a0, "Avatar"); a0.avatar = av; }
                    a0.Rebind();
                }
                if (body == null) body = FindBody(desc);
                Step("re-bound the Animator after the re-import" + (a0 != null && a0.GetBoneTransform(HumanBodyBones.LeftHand) != null ? " (bones found)" : " (bones still missing: using name fallbacks)"));
            }
            var anim = desc.GetComponent<Animator>();
            if (anim == null || !anim.isHuman)
            {
                Step("BUILD STOPPED: the Animator isn't humanoid");
                EditorUtility.DisplayDialog("Basaultus", "The avatar's Animator must be humanoid. Run 'Configure imports' first.", "OK");
                return;
            }
            BasaultusPumpTester.StopPreview();       // never build on top of previewed (animated) values
            Undo.SetCurrentGroupName("Basaultus Build");
            int group = Undo.GetCurrentGroup();
            Step("removing the previous build");
            Clean(desc, false);
            var root = desc.transform;
            Step("unpacking prefab, tail parent fix");
            UnpackIfNeeded(desc.gameObject);
            FixTailParent(anim);
            Frame(anim, root, out var fwd, out var up, out var s);
            if (o.autoViewPosition || (desc.ViewPosition - new Vector3(0f, 1.6f, 0.2f)).sqrMagnitude < 1e-6f || desc.ViewPosition == Vector3.zero)
                SetViewPosition(desc, anim);

            var sys = NewNode(Prefix + "Systems", root, root.position, root.rotation).transform;
            sys.localScale = Vector3.one;

            Step("material and textures");
            var mat = BuildMaterial();
            if (mat != null) AssignMaterial(body, mat);
            var latexMat = o.latexSkin && mat != null ? BuildLatexMaterial(mat) : null;

            Step("pec + tail PhysBones");
            if (o.physBones) AddPhysBones(anim, sys, s);
            Step("restriction proxy skeleton");

            // ---- restriction proxies
            var proxies = new Dictionary<Transform, Transform>();
            var weighted = new List<(Transform proxy, float strength)>();
            weightedLegs.Clear(); weightedHead.Clear(); girdleNow = null;
            var bones = new HashSet<Transform>(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Where(b => b != null));
            restPoseLocal = RestPoseFromAvatar(anim);
            Step(restPoseLocal != null ? $"restriction rest pose: straightened humanoid pose ({restPoseLocal.Count} bones)" : "restriction rest pose: model bind pose (no humanoid skeleton found)");
            if (o.restrictArms)
            {
                ArmProxies(anim, bones, proxies, up, o.armRestDown);
                foreach (var hb in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                                           HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand })
                    AddWeighted(anim, hb, proxies, weighted, o.armStrength);
            }
            var armsDone = new HashSet<Transform>(weighted.Select(w => w.proxy));
            if (o.restrictLegs)
            {
                ProxyChain(anim, HumanBodyBones.LeftUpperLeg, bones, proxies, up, 0f);
                ProxyChain(anim, HumanBodyBones.RightUpperLeg, bones, proxies, up, 0f);
                foreach (var hb in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                                           HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot })
                    AddWeighted(anim, hb, proxies, weighted, o.legStrength);
                foreach (var (p, _) in weighted) if (!armsDone.Contains(p)) weightedLegs.Add(p);
            }
            var limbsDone = new HashSet<Transform>(weighted.Select(w => w.proxy));
            if (o.restrictHead)
            {
                ProxyChain(anim, HumanBodyBones.Neck, bones, proxies, up, 0f);
                AddWeighted(anim, HumanBodyBones.Neck, proxies, weighted, o.headStrength * 0.6f);
                AddWeighted(anim, HumanBodyBones.Head, proxies, weighted, o.headStrength);
                foreach (var (p, _) in weighted) if (!limbsDone.Contains(p)) weightedHead.Add(p);
            }
            Step("rebinding meshes to the proxy skeleton");
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var b = smr.bones; bool changed = false;
                for (int i = 0; i < b.Length; i++)
                    if (b[i] != null && proxies.TryGetValue(b[i], out var p)) { b[i] = p; changed = true; }
                if (changed) { Undo.RecordObject(smr, "Rebind to proxies"); smr.bones = b; }
            }
            Transform V(HumanBodyBones hb) { var t = HumanBone(anim, hb); return t != null && proxies.TryGetValue(t, out var p) ? p : t; }
            var realHead = HumanBone(anim, HumanBodyBones.Head);
            var visHead = V(HumanBodyBones.Head);
            VRCHeadChop hideChop = null;
            if (visHead != realHead)
            {
                var hc = Undo.AddComponent<VRCHeadChop>(sys.gameObject);
                hideChop = hc;
                hc.globalScaleFactor = 1f;
                hc.targetBones = new[] { new VRCHeadChop.HeadChopBone { transform = visHead, scaleFactor = 0f, applyCondition = VRCHeadChop.HeadChopBone.ApplyCondition.AlwaysApply } };
            }

            // ---- touch / creak senders on the visible limbs
            Step("hand + foot contacts");
            var palm = new Dictionary<string, Transform>();
            palm["HandL"] = HandNode(anim, proxies, HumanBodyBones.LeftHand, "HandL", s);
            palm["HandR"] = HandNode(anim, proxies, HumanBodyBones.RightHand, "HandR", s);
            palm["FootL"] = NewNode(Prefix + "FootL", V(HumanBodyBones.LeftFoot), V(HumanBodyBones.LeftFoot).position, root.rotation).transform;
            palm["FootR"] = NewNode(Prefix + "FootR", V(HumanBodyBones.RightFoot), V(HumanBodyBones.RightFoot).position, root.rotation).transform;
            if (o.touchFollowsVisibleHands && (o.restrictArms))
                MoveTouchToVisibleHands(desc, anim, proxies, palm, s);
            if (o.limbCreaks)
                foreach (var k in LimbKeys)
                {
                    var snd = palm[k].GetComponent<VRCContactSender>();
                    if (snd == null) snd = Sender(palm[k].gameObject, (k.StartsWith("Hand") ? 0.065f : 0.08f) * s, new List<string>());
                    if (!snd.collisionTags.Contains("BasLimb" + k)) snd.collisionTags.Add("BasLimb" + k);
                }

            // ---- contacts: squish, nose, limb velocity
            Step("squish, nose and creak contacts");
            var hips = HumanBone(anim, HumanBodyBones.Hips);
            var chest = HumanBone(anim, HumanBodyBones.UpperChest) ?? HumanBone(anim, HumanBodyBones.Chest);
            Quaternion frameRot = Quaternion.LookRotation(fwd, up);
            if (o.squish) BuildSquishRegions(root, proxies, hips, up, fwd, s, body);
            var nosePos = realHead.position + up * (0.184f * s) + fwd * (0.538f * s);
            var mouthPos = realHead.position + up * (0.07f * s) + fwd * (0.45f * s);
            AudioSource headAudio = null;
            if (o.noseSqueak || o.vinylVoice)
                headAudio = MakeAudio(NewNode(Prefix + "HeadAudio", visHead, mouthPos, root.rotation), 6f, 16f, s);
            if (o.noseSqueak)
            {
                var nose = NewNode(Prefix + "Nose", visHead, nosePos, root.rotation);
                var r = Undo.AddComponent<VRCContactReceiver>(nose);
                r.shapeType = ContactBase.ShapeType.Sphere; r.radius = 0.07f * s;
                r.receiverType = ContactReceiver.ReceiverType.Constant; r.parameter = P_Nose;
                r.allowSelf = true; r.allowOthers = true; r.localOnly = false;
                r.collisionTags = new List<string> { "Hand", "Finger" };
            }
            var limbAudio = new Dictionary<string, AudioSource>();
            if (o.limbCreaks)
            {
                foreach (var k in LimbKeys)
                {
                    bool hand = k.StartsWith("Hand");
                    var anchor = hand ? chest : hips;
                    var node = NewNode(Prefix + "LimbRecv_" + k, anchor, anchor.position, frameRot);
                    var r = Undo.AddComponent<VRCContactReceiver>(node);
                    r.shapeType = ContactBase.ShapeType.Sphere; r.radius = Mathf.Min((hand ? 2.4f : 1.8f) * s, 3f);
                    r.receiverType = ContactReceiver.ReceiverType.Proximity; r.parameter = "BasLimb_" + k;
                    r.allowSelf = true; r.allowOthers = false; r.localOnly = false;
                    r.collisionTags = new List<string> { "BasLimb" + k };
                    r.advancedParameters = ContactReceiver.AdvancedParameter.SenderVelocity;
                    limbAudio[k] = MakeAudio(NewNode(Prefix + "Audio_" + k, palm[k], palm[k].position, root.rotation), 4f, o.creakRange, s, 2f * s);
                }
            }

            // ---- pump + valve + hose, vinyl handles (positions measured on the model, ride outward with the inflation)
            var right = Vector3.Cross(up, fwd).normalized;
            float xs = ModelXSign(root, right);
            var movers = new List<(Transform t, Vector3 l0, Vector3 l1)>();
            PumpRig rig = null;
            if (o.pump) { Step("pump, valve and hose"); rig = BuildPump(anim, root, right, up, fwd, s, xs, o, movers); }
            handleTows.Clear();
            if (o.handles) Step("vinyl handles");
            var handles = o.handles ? BuildHandles(root, sys, proxies, right, up, fwd, s, xs, o, movers) : null;
            GameObject mouthRing = null, drool = null; SkinnedMeshRenderer gear = null;
            if (o.mouthRing) { Step("mouth ring"); mouthRing = BuildMouthRing(root, sys, visHead, right, up, fwd, s, xs, o.drool, out drool); }
            if (o.breathingGear) { Step("breathing gear"); gear = BuildDroneGear(root, proxies, right, up, fwd, s, xs); }
            RestraintRig restraints = null;
            restraintRenderers = null;
            if (o.armBinder || o.ballMitts || o.bapperPaws) { Step("restraints"); restraints = BuildRestraints(anim, root, sys, proxies, right, up, fwd, s, xs, o, movers); }
            restraintRenderers = new List<SkinnedMeshRenderer>(restraints != null ? restraints.renderers : new List<SkinnedMeshRenderer>());
            WearRig wear = null; tabletLit.Clear();
            if (o.postureCollar || o.hobble || o.visor || o.towing) { Step("collar, hobble, visor, leash"); wear = BuildWear(anim, root, sys, proxies, right, up, fwd, s, xs, o, movers); restraintRenderers.AddRange(wear.All); }
            TabletRig tablet = null;
            if (o.tablet && !o.resoniteMode) tablet = BuildTablet(root, HumanBone(anim, HumanBodyBones.Hips), visHead, right, up, fwd, s, xs, o);
            if (o.muscleJiggle) { Step("muscle jiggle"); int nj = BuildMuscleJiggle(root, sys, body, right, up, fwd, s, xs, o.jiggleAmount); Step($"muscle jiggle: {nj} muscles"); }
            if (o.resoniteMode) { Step("squish bones"); int ns = BuildSquishBones(root, body, right, up, fwd, s, xs); Step($"squish: {ns} spots"); }
            SkinnedMeshRenderer inflatables = null;
            if (o.resoniteMode && (o.restrainite || o.tablet)) BuildControlPanel(root, HumanBone(anim, HumanBodyBones.Hips), right, up, fwd, s, xs, o);
            if (o.hornsSpikes) { Step("inflated horns"); inflatables = BuildInflatables(root, sys, proxies, right, up, fwd, s, xs, movers, o.hornWobble); }
            List<(string limb, SkinnedMeshRenderer smr)> portals = null;
            portalRings = null;
            var portalRenderers = new List<Renderer>();
            SkinnedMeshRenderer robotLegs = null, robotArms = null;
            if (o.limbPortals)
            {
                Step("limb portals");
                portals = BuildLimbPortals(root, proxies, right, up, fwd, s, xs);
                portalRings = new List<SkinnedMeshRenderer>();                  // the caps and metal limbs keep their size; the boots and gloves swell
                EnsureBodyMeshCopy(body);
                BakePortalUVs(body, root, proxies, right, up, fwd, s, xs);
                if (inflatables != null) BakePortalUVs(inflatables, root, proxies, right, up, fwd, s, xs);
                if (handles != null) BakePortalUVs(handles, root, proxies, right, up, fwd, s, xs);
                portalRenderers.Add(body);
                if (inflatables != null) portalRenderers.Add(inflatables);
                if (handles != null) portalRenderers.Add(handles);
                if (restraints != null)                                     // binder sleeves and mitts vanish with the limb too
                {
                    foreach (var r in restraints.renderers)
                    {
                        if (r.gameObject == restraints.binder) BakeBinderPortalUVs(r, restraints.binderLeft); else BakePortalUVs(r, root, proxies, right, up, fwd, s, xs);
                        portalRenderers.Add(r);
                    }
                }
                if (wear != null && wear.hobble != null) { BakePortalUVs(wear.hobble, root, proxies, right, up, fwd, s, xs); portalRenderers.Add(wear.hobble); }   // the cuffs vanish with the foot
                if (o.robotLegs)
                {
                    Step("robot sword legs"); robotLegs = BuildRobotLegs(root, proxies, right, up, fwd, s, xs, false);
                    if (robotLegs != null) { var sl = BuildRobotSleeves(robotLegs, body, root, proxies, right, up, fwd, s, xs, false); if (sl != null) portalRings.Add(sl); }
                }
                if (o.robotArms)
                {
                    Step("robot sword arms"); robotArms = BuildRobotLegs(root, proxies, right, up, fwd, s, xs, true);
                    if (robotArms != null) { var sl = BuildRobotSleeves(robotArms, body, root, proxies, right, up, fwd, s, xs, true); if (sl != null) portalRings.Add(sl); }
                }
            }

            // ---- air: flat shape, mouth puff, pin, squashing against things, slosh
            frameNow = (right, up, fwd, s, xs);
            AirRig air = null; airShapes = null;
            if (o.flat || o.mouthPuff || o.wallPress || o.slosh)
            {
                Step("air: flat, mouth puff, pin, wall squash, slosh");
                if (!o.resoniteMode) air = BuildAir(anim, root, sys, rig, right, up, fwd, s, xs, o);
                BuildAirShapes(root, body, right, up, fwd, s, xs, o);
            }
            cinchShapes = null;
            if (portals != null && portals.Count > 0)
            {
                Step("vinyl held at the caps");
                BuildCinchShapes(root, new[] { body, handles }.Concat(portalRings), movers, right, up, fwd, s, xs);
            }

            // ---- vision limiter (first person only)
            Step("vision limiter and vinyl voice");
            GameObject vision = null;
            if (o.visionLimiter && o.restrictHead && visHead != realHead)
                vision = BuildVisionLimiter(anim, sys, visHead, fwd, up, s, o.visionCone);

            // ---- printed eye view (VR, local only, menu toggle)
            GameObject eyeView = null;
            if (o.eyeView)
            {
                Step("printed eye view");
                eyeView = BuildEyeView(anim, root, sys, visHead, body, fwd, up, s, o);
            }

            // ---- blindness (local only, menu toggle)
            BlindRig blind = null;
            if (o.blindness)
            {
                Step("blindness");
                blind = BuildBlindness(anim, root, proxies, sys, visHead, fwd, up, s, o, new[] { palm["HandL"], palm["HandR"] });
            }

            // ---- vinyl voice: move the real (voice) head bone far away; the visible head is the proxy
            VRCPositionConstraint voiceMute = null;
            if (o.vinylVoice)
            {
                var voidT = NewNode(Prefix + "VoiceVoid", sys, root.position - up * 1500f, root.rotation).transform;
                var muteGo = NewNode(Prefix + "VoiceMute", sys, root.position, root.rotation);
                voiceMute = Undo.AddComponent<VRCPositionConstraint>(muteGo);
                voiceMute.TargetTransform = realHead;
                voiceMute.Sources.Add(new VRCConstraintSource { SourceTransform = voidT, Weight = 1f });
                voiceMute.AffectsPositionX = voiceMute.AffectsPositionY = voiceMute.AffectsPositionZ = true;
                voiceMute.PositionOffset = Vector3.zero;
                voiceMute.PositionAtRest = realHead.localPosition;
                voiceMute.Locked = true;
                voiceMute.IsActive = false;              // never activated in the editor; the FX layer turns it on in game
                if (visHead == realHead)
                    Debug.LogWarning("[Basaultus] Vinyl voice works best with head restriction enabled (the visible head is then a proxy). Without it the head mesh would follow the voice origin away.");
            }

            // ---- animator, parameters, menu
            if (o.touchSignals && !o.resoniteMode) { Step("touch signals"); BuildTouch(root, proxies, right, up, fwd, s, xs); }
            Step("FX controller");
            var fx = GetOrCreateFX(desc);
            if (o.resoniteMode) { SaveResoniteMovers(root, movers); int tw = BuildBinderPose(root, restraints); if (tw > 0) Step($"binder pose: {tw} arm bones"); }
            BuildLayers(fx, root, body, weighted, o, vision, voiceMute, headAudio, limbAudio, o.resoniteMode ? null : rig, movers, handles, gear, inflatables);
            if (air != null)
            {
                var airWait = WaitClip("BAS_Wait1s", AnimationUtility.CalculateTransformPath(sys, root), 1f);
                BuildAirLayers(fx, root, air, rig, airWait, o);
                BuildSquashLayers(fx, root, air, o);
            }
            if (eyeView != null) BuildEyeViewLayer(fx, root, eyeView, hideChop);
            if (portals != null && portals.Count > 0)
            {
                BuildPortalLayers(fx, root, portalRenderers, portals);
                if (robotLegs != null) BuildRobotLayer(fx, root, robotLegs, P_RobotLegs, new[] { "LegL", "LegR" }, portalRenderers, portals);
                if (robotArms != null) BuildRobotLayer(fx, root, robotArms, P_RobotArms, new[] { "ArmL", "ArmR" }, portalRenderers, portals);
            }
            if (blind != null) BuildBlindLayers(fx, root, blind, o);
            if (latexMat != null) BuildSkinLayer(fx, root, body, mat, latexMat, eyeView);
            if (o.squish && o.worldSquish) BuildWorldSquish(fx, root, body, fwd, up);
            if (o.insideBlackout) BuildInsideBlackout(fx, root, body, o);
            if (!o.resoniteMode && (restraints != null || wear != null || tablet != null)) BuildRestraintLayers(fx, root, restraints ?? new RestraintRig(), wear, o, LockableParams(o));
            if (wear != null && !o.resoniteMode) BuildWearLayers(fx, root, wear, o);
            if (tablet != null) BuildTabletLayers(fx, root, tablet, o);
            if (mouthRing != null || gear != null) BuildGearLayers(fx, root, mouthRing, gear != null ? gear.gameObject : null, drool);
            if (o.smoothWalkAnim && o.slowWalking) BuildSmoothLocomotion(desc, o); else RemoveSmoothLocomotion(desc);
            Step("expression parameters and menu");
            BuildParameters(desc, o, fx);
            BuildMenu(desc, o);

            if (o.uploadUpright)
            {
                Step("standing the skeleton upright in the scene");
                PoseUpright(root, anim);
            }
            Step("saving assets");
            EditorUtility.SetDirty(desc);
            AssetDatabase.SaveAssets();
            Step("finishing undo group");
            Undo.CollapseUndoOperations(group);
            Debug.Log($"[Basaultus] Build complete: {proxies.Count} proxy bones, {weighted.Count} restricted joints.");
            BasaultusPumpTester.NotifyRebuilt();
        }

        // ============================================================================================ cleanup
        public static void Clean(VRCAvatarDescriptor desc, bool alsoAnimator)
        {
            BasaultusPumpTester.StopPreview();
            if (desc == null) return;
            var root = desc.transform;
            RestoreBindPose(root);                 // builds measure everything on the model's own pose
            var all = root.GetComponentsInChildren<Transform>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in all) if (!t.name.StartsWith(Prefix) && !byName.ContainsKey(t.name)) byName[t.name] = t;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) RestoreJiggleMesh(smr);   // before its bones go
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var b = smr.bones; bool changed = false;
                for (int i = 0; i < b.Length; i++)
                    if (b[i] != null && b[i].name.StartsWith(ProxyPrefix) && byName.TryGetValue(b[i].name.Substring(ProxyPrefix.Length), out var orig))
                    { b[i] = orig; changed = true; }
                if (changed) { Undo.RecordObject(smr, "Restore bones"); smr.bones = b; }
            }
            foreach (var t in all.Where(x => x != null && x.name.StartsWith(Prefix)).ToArray())
                if (t != null && (t.parent == null || !t.parent.name.StartsWith(Prefix))) Undo.DestroyObjectImmediate(t.gameObject);
            // restore descriptor hand / finger colliders that this tool disabled
            Undo.RecordObject(desc, "Restore colliders");
            desc.collider_handL = Restore(desc.collider_handL); desc.collider_handR = Restore(desc.collider_handR);
            desc.collider_fingerIndexL = Restore(desc.collider_fingerIndexL); desc.collider_fingerIndexR = Restore(desc.collider_fingerIndexR);
            desc.collider_fingerMiddleL = Restore(desc.collider_fingerMiddleL); desc.collider_fingerMiddleR = Restore(desc.collider_fingerMiddleR);
            desc.collider_fingerRingL = Restore(desc.collider_fingerRingL); desc.collider_fingerRingR = Restore(desc.collider_fingerRingR);
            desc.collider_fingerLittleL = Restore(desc.collider_fingerLittleL); desc.collider_fingerLittleR = Restore(desc.collider_fingerLittleR);
            if (alsoAnimator)
            {
                var fxL = desc.baseAnimationLayers?.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
                if (fxL.HasValue && fxL.Value.animatorController is AnimatorController fx) RemoveBasLayers(fx);
                if (desc.expressionParameters != null)
                {
                    Undo.RecordObject(desc.expressionParameters, "Remove params");
                    desc.expressionParameters.parameters = (desc.expressionParameters.parameters ?? new VRCExpressionParameters.Parameter[0])
                        .Where(p => p == null || !p.name.StartsWith(Prefix)).ToArray();
                    EditorUtility.SetDirty(desc.expressionParameters);
                }
                if (desc.expressionsMenu != null)
                {
                    Undo.RecordObject(desc.expressionsMenu, "Remove menu");
                    desc.expressionsMenu.controls.RemoveAll(c => c != null && c.name == "Basaultus");
                    EditorUtility.SetDirty(desc.expressionsMenu);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[Basaultus] Systems removed.");
            }
        }

        static VRCAvatarDescriptor.ColliderConfig Restore(VRCAvatarDescriptor.ColliderConfig c)
        {
            if (c.state == VRCAvatarDescriptor.ColliderConfig.State.Disabled) c.state = VRCAvatarDescriptor.ColliderConfig.State.Automatic;
            return c;
        }

        // ============================================================================================ helpers
        static GameObject NewNode(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Basaultus node");
            var t = go.transform;
            t.SetParent(parent, false);
            t.position = worldPos;
            t.rotation = worldRot;
            var ls = parent != null ? parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(1f / Mathf.Max(ls.x, 1e-6f), 1f / Mathf.Max(ls.y, 1e-6f), 1f / Mathf.Max(ls.z, 1e-6f));
            return go;
        }

        static void UnpackIfNeeded(GameObject go)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go)) return;
            var rootGo = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
            PrefabUtility.UnpackPrefabInstance(rootGo, PrefabUnpackMode.Completely, InteractionMode.UserAction);
        }

        // this rig's tail chain starts at the armature root, so it would not follow the hips; parent it to the hips
        static void FixTailParent(Animator anim)
        {
            var hips = HumanBone(anim, HumanBodyBones.Hips);
            var tail = FindTailRoot(anim);
            if (tail == null || hips == null || tail.IsChildOf(hips)) return;
            Undo.SetTransformParent(tail, hips, "Parent tail to hips");
            Debug.Log("[Basaultus] Tail root re-parented under the hips so the tail follows the body.");
        }

        static Transform FindTailRoot(Animator anim)
        {
            return anim.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "spine.006");
        }

        static bool SubtreeHasBone(Transform t, HashSet<Transform> bones)
        {
            if (bones.Contains(t)) return true;
            foreach (Transform c in t) if (SubtreeHasBone(c, bones)) return true;
            return false;
        }

        static void ProxyChain(Animator anim, HumanBodyBones rootBone, HashSet<Transform> bones, Dictionary<Transform, Transform> map, Vector3 up, float lowerAngle)
        {
            var src = HumanBone(anim, rootBone);
            if (src == null || src.parent == null) return;
            var proxyRoot = CloneRecursive(src, src.parent, bones, map);
            if (Mathf.Abs(lowerAngle) > 0.01f)
            {
                // arms rest pose: angled down from the T-pose (or up, for negative angles)
                ArmRest(anim, src, rootBone == HumanBodyBones.LeftUpperArm ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, proxyRoot, up, lowerAngle);
            }
        }

        static void ArmRest(Animator anim, Transform src, HumanBodyBones lower, Transform proxy, Vector3 up, float angle)
        {
            var child = HumanBone(anim, lower);
            if (child == null || Mathf.Abs(angle) <= 0.01f) return;
            var axis = Vector3.Cross((child.position - src.position).normalized, -up);
            if (axis.sqrMagnitude <= 1e-6f) return;
            var restWorld = Quaternion.AngleAxis(angle, axis.normalized) * src.rotation;
            proxy.GetComponent<VRCRotationConstraint>().RotationAtRest = (Quaternion.Inverse(src.parent.rotation) * restWorld).eulerAngles;
        }

        static Dictionary<string, Quaternion> restPoseLocal;     // bone name -> local rotation of the humanoid setup's straightened pose

        static Dictionary<string, Quaternion> RestPoseFromAvatar(Animator anim)
        {
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return null;
            var d = new Dictionary<string, Quaternion>();
            foreach (var b in anim.avatar.humanDescription.skeleton)
                if (!string.IsNullOrEmpty(b.name) && !d.ContainsKey(b.name)) d[b.name] = b.rotation;
            return d.Count > 0 ? d : null;
        }

        static Transform CloneRecursive(Transform src, Transform parent, HashSet<Transform> bones, Dictionary<Transform, Transform> map)
        {
            var go = new GameObject(ProxyPrefix + src.name);
            Undo.RegisterCreatedObjectUndo(go, "Proxy bone");
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = src.localPosition;
            t.localRotation = src.localRotation;
            t.localScale = src.localScale;
            map[src] = t;
            var rc = go.AddComponent<VRCRotationConstraint>();
            rc.Sources.Add(new VRCConstraintSource { SourceTransform = src, Weight = 1f });
            rc.SolveInLocalSpace = true;
            rc.AffectsRotationX = rc.AffectsRotationY = rc.AffectsRotationZ = true;
            // rest pose: the straightened standing pose from the humanoid setup (the model's own bind pose has bent legs and
            // a forward-leaning spine, which the restriction would otherwise pull the limbs into)
            rc.RotationAtRest = restPoseLocal != null && restPoseLocal.TryGetValue(src.name, out var rq) ? rq.eulerAngles : src.localEulerAngles;
            rc.RotationOffset = Vector3.zero;
            rc.GlobalWeight = 1f;
            rc.IsActive = true;
            rc.Locked = true;
            foreach (Transform c in src)
                if (!c.name.StartsWith(Prefix) && SubtreeHasBone(c, bones)) CloneRecursive(c, t, bones, map);
            return t;
        }

        static void AddWeighted(Animator anim, HumanBodyBones hb, Dictionary<Transform, Transform> map, List<(Transform, float)> list, float strength)
        {
            var t = HumanBone(anim, hb);
            if (t != null && map.TryGetValue(t, out var p)) list.Add((p, Mathf.Clamp01(strength)));
        }

        // Unity's humanoid lookup, with fallbacks: if the Animator returns nothing for a bone (it has done so for the hands),
        // the bone named for it in the avatar's humanoid mapping, then this model's own bone names. Logged once per bone.
        static readonly Dictionary<HumanBodyBones, string> ModelBoneNames = new Dictionary<HumanBodyBones, string>
        {
            { HumanBodyBones.LeftHand, "hand.L" }, { HumanBodyBones.RightHand, "hand.L.001" },
            { HumanBodyBones.LeftLowerArm, "forearm.L" }, { HumanBodyBones.RightLowerArm, "forearm.L.001" },
            { HumanBodyBones.LeftUpperArm, "upper_arm.L" }, { HumanBodyBones.RightUpperArm, "upper_arm.L.001" },
            { HumanBodyBones.LeftMiddleProximal, "f_middle.01.L" }, { HumanBodyBones.RightMiddleProximal, "f_middle.01.L.001" },
            { HumanBodyBones.LeftIndexDistal, "f_index.03.L" }, { HumanBodyBones.RightIndexDistal, "f_index.03.L.001" },
            { HumanBodyBones.LeftFoot, "foot.L" }, { HumanBodyBones.RightFoot, "foot.R" },
            { HumanBodyBones.LeftToes, "toe.L" }, { HumanBodyBones.RightToes, "toe.R" },
            { HumanBodyBones.Head, "spine.017" }, { HumanBodyBones.Hips, "spine" },
        };
        static readonly HashSet<HumanBodyBones> warnedBones = new HashSet<HumanBodyBones>();
        static Transform HumanBone(Animator anim, HumanBodyBones hb)
        {
            if (anim == null) return null;
            var t = anim.GetBoneTransform(hb);
            if (t != null) return t;
            string name = null;
            if (anim.avatar != null && anim.avatar.isHuman)
            {
                string human = HumanTrait.BoneName[(int)hb];
                foreach (var m in anim.avatar.humanDescription.human) if (m.humanName == human) { name = m.boneName; break; }
            }
            if (!string.IsNullOrEmpty(name)) t = FindDeep(anim.transform, name);
            if (t == null && ModelBoneNames.TryGetValue(hb, out var mn)) t = FindDeep(anim.transform, mn);
            if (warnedBones.Add(hb))
            {
                string msg = $"humanoid lookup for {hb} returned nothing (avatar {(anim.avatar != null ? anim.avatar.name : "none")}, " +
                             $"human {(anim.avatar != null && anim.avatar.isHuman)}, valid {(anim.avatar != null && anim.avatar.isValid)}); " +
                             (t != null ? "using " + t.name : "no fallback found");
                Step("  " + msg);
                Debug.LogWarning("[Basaultus] " + msg);
            }
            return t;
        }

        static Transform HandNode(Animator anim, Dictionary<Transform, Transform> map, HumanBodyBones handBone, string key, float s)
        {
            var hand = HumanBone(anim, handBone);
            if (hand == null) throw new InvalidOperationException($"Couldn't find the {handBone} bone. Check the avatar's humanoid rig (Configure imports).");
            var vis = map.TryGetValue(hand, out var p) ? p : hand;
            var mid = HumanBone(anim, handBone == HumanBodyBones.LeftHand ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var pos = mid != null ? Vector3.Lerp(hand.position, mid.position, 0.55f) : hand.position;
            return NewNode(Prefix + key, vis, pos, anim.transform.rotation).transform;
        }

        static VRCContactSender Sender(GameObject go, float radius, List<string> tags)
        {
            var snd = Undo.AddComponent<VRCContactSender>(go);
            snd.shapeType = ContactBase.ShapeType.Sphere;
            snd.radius = radius;
            snd.localOnly = false;
            snd.collisionTags = tags;
            return snd;
        }

        static void MoveTouchToVisibleHands(VRCAvatarDescriptor desc, Animator anim, Dictionary<Transform, Transform> map, Dictionary<string, Transform> palm, float s)
        {
            Undo.RecordObject(desc, "Move touch colliders");
            desc.collider_handL = Disabled(desc.collider_handL); desc.collider_handR = Disabled(desc.collider_handR);
            desc.collider_fingerIndexL = Disabled(desc.collider_fingerIndexL); desc.collider_fingerIndexR = Disabled(desc.collider_fingerIndexR);
            desc.collider_fingerMiddleL = Disabled(desc.collider_fingerMiddleL); desc.collider_fingerMiddleR = Disabled(desc.collider_fingerMiddleR);
            desc.collider_fingerRingL = Disabled(desc.collider_fingerRingL); desc.collider_fingerRingR = Disabled(desc.collider_fingerRingR);
            desc.collider_fingerLittleL = Disabled(desc.collider_fingerLittleL); desc.collider_fingerLittleR = Disabled(desc.collider_fingerLittleR);
            foreach (var side in new[] { "L", "R" })
            {
                var h = palm["Hand" + side];
                Sender(h.gameObject, 0.065f * s, new List<string> { "Hand", "Hand" + side });
                GlobalCollider(h.gameObject, 0.065f * s);
                var distal = HumanBone(anim, side == "L" ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
                if (distal == null) continue;
                var vis = map.TryGetValue(distal, out var p) ? p : distal;
                var tip = distal.childCount > 0 ? distal.GetChild(0).position : distal.position + (distal.position - distal.parent.position) * 0.8f;
                var node = NewNode(Prefix + "IndexTip" + side, vis, Vector3.Lerp(distal.position, tip, 0.6f), anim.transform.rotation);
                Sender(node, 0.022f * s, new List<string> { "Finger", "Finger" + side, "FingerIndex", "FingerIndex" + side });
                GlobalCollider(node, 0.022f * s);
            }
        }

        static VRCAvatarDescriptor.ColliderConfig Disabled(VRCAvatarDescriptor.ColliderConfig c)
        {
            c.state = VRCAvatarDescriptor.ColliderConfig.State.Disabled;
            return c;
        }

        static void GlobalCollider(GameObject go, float radius)
        {
            var col = Undo.AddComponent<VRCPhysBoneCollider>(go);
            var so = new SerializedObject(col);
            SetInt(so, "shapeType", 0);                 // Sphere
            SetFloat(so, "radius", radius);
            SetInt(so, "globalCollision", 1);           // AdvancedBool.True
            SetBool(so, "globalCollisionAllowSelf", true);
            SetBool(so, "globalCollisionAllowOthers", true);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetInt(SerializedObject so, string n, int v) { var p = so.FindProperty(n); if (p != null) { if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = v; else p.intValue = v; } }
        static void SetFloat(SerializedObject so, string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
        static void SetBool(SerializedObject so, string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }

        // touch squish: one Material-Contact receiver per body region (BasaultusSquishData.cs), each sending its 8 nearest
        // touches to the vinyl shader, so many more touches show at once. Each receiver rides the bone that moves its region;
        // its transform is scaled to the region's reach, which the shader reads back to skip far-away regions.
        // Other players (and world objects using VRChat's standard tags) on one set, your own hands on the other
        // (your right hand dents your left arm and the other way round, so a hand never dents itself).
        static readonly string[] WorldTouchTags = { "Weapon", "Shield", "Brush", "Projectile", "Ammunition", "Damage", "DamageBlunt", "DamageSharp", "Consumable", "ConsumableFood", "ConsumableDrink", "Dye" };
        static void BuildSquishRegions(Transform root, Dictionary<Transform, Transform> proxies, Transform hips, Vector3 up, Vector3 fwd, float s, SkinnedMeshRenderer body)
        {
            var right = Vector3.Cross(up, fwd).normalized;
            float xs = ModelXSign(root, right);
            foreach (var reg in SquishRegions)
            {
                var bone = FindDeep(root, reg.bone);
                if (bone != null && proxies.TryGetValue(bone, out var pv)) bone = pv;
                if (bone == null) bone = hips;
                var c = ModelPoint(root, right, up, fwd, s, xs, reg.centre);
                var ax = ModelDir(right, up, fwd, xs, reg.axis);
                var go = NewNode(Prefix + "Squish_" + reg.name, bone, c, Quaternion.FromToRotation(Vector3.up, ax));
                float reach = Mathf.Max(reg.bound * 0.01f * s, 0.06f);
                go.transform.localScale *= reach;                    // world scale = the region's reach (read by the shader)
                var r = Undo.AddComponent<VRCContactReceiver>(go);
                float rad = Mathf.Min((reg.radius + 10f) * 0.01f * s, 3f), len = Mathf.Min((2f * (reg.half + reg.radius) + 20f) * 0.01f * s, 6f);
                if (reg.half < 0.5f) { r.shapeType = ContactBase.ShapeType.Sphere; r.radius = rad / reach; }
                else { r.shapeType = ContactBase.ShapeType.Capsule; r.radius = rad / reach; r.height = Mathf.Max(len, 2f * rad) / reach; }
                r.position = Vector3.zero; r.rotation = Quaternion.identity;
                r.receiverType = ContactReceiver.ReceiverType.Proximity;
                r.parameter = "";                                    // shader only, no animator parameter
                r.separateShaderParameter = reg.name;
                r.writeToMaterials = true;
                r.shaderTargetRenderers = new Renderer[] { body };
                r.allowSelf = reg.self; r.allowOthers = !reg.self; r.localOnly = false;
                var tags = reg.tags.Split(',').ToList();
                if (!reg.self) tags.AddRange(WorldTouchTags);
                r.collisionTags = tags;
            }
        }

        static void SquishReceiver(GameObject go, string name, Vector3 size, bool self, bool others, List<string> tags, SkinnedMeshRenderer body)
        {
            var r = Undo.AddComponent<VRCContactReceiver>(go);
            r.shapeType = ContactBase.ShapeType.Box;
            r.size = size;
            r.receiverType = ContactReceiver.ReceiverType.Proximity;
            r.parameter = name;
            r.separateShaderParameter = name;
            r.writeToMaterials = true;
            r.shaderTargetRenderers = new Renderer[] { body };
            r.allowSelf = self; r.allowOthers = others; r.localOnly = false;
            r.collisionTags = tags;
        }

        static AudioSource MakeAudio(GameObject go, float gain, float far, float s, float near = -1f)
        {
            float vrcNear = near > 0f ? Mathf.Min(near, far * 0.5f) : 0.3f * s;   // unchanged for every other sound
            if (near <= 0f) near = 0.5f * s;
            var a = Undo.AddComponent<AudioSource>(go);
            a.playOnAwake = false; a.loop = false; a.spatialBlend = 1f; a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = near; a.maxDistance = far; a.volume = 1f;
            var spat = Undo.AddComponent<VRCSpatialAudioSource>(go);
            var so = new SerializedObject(spat);
            SetFloat(so, "Gain", gain); SetFloat(so, "Far", far); SetFloat(so, "Near", vrcNear);
            SetBool(so, "EnableSpatialization", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            return a;
        }

        // ============================================================================================ PhysBones
        static void AddPhysBones(Animator anim, Transform sys, float s)
        {
            var chest = HumanBone(anim, HumanBodyBones.UpperChest) ?? HumanBone(anim, HumanBodyBones.Chest);
            if (chest != null)
                foreach (Transform c in chest.Cast<Transform>().ToList())
                    if (c.name.ToLowerInvariant().Contains("breast") && c.childCount > 0)
                    {
                        // inflatable pecs: buoyant (almost no gravity), springy rebound, squishy, limited swing
                        var pb = NewPhysBone(sys, c);
                        pb.pull = 0.32f; pb.spring = 0.6f; pb.stiffness = 0.3f;
                        pb.gravity = 0.02f; pb.gravityFalloff = 0.8f;
                        pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.45f;
                        pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = 28f;
                        pb.radius = 0.16f * s / Mathf.Max(c.lossyScale.x, 1e-6f);
                        pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
                        pb.grabMovement = 0.5f;
                        pb.maxStretch = 0.12f; pb.maxSquish = 0.35f; pb.stretchMotion = 0.6f;
                    }
            var tail = FindTailRoot(anim);
            if (tail != null)
            {
                // inflated tube: holds its shape (stiff), light sag, bouncy, barely stretches, squishes a bit
                var pb = NewPhysBone(sys, tail);
                pb.pull = 0.22f; pb.spring = 0.5f; pb.stiffness = 0.62f;
                pb.gravity = 0.07f; pb.gravityFalloff = 0.55f;
                pb.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; pb.immobile = 0.35f;
                pb.limitType = VRCPhysBoneBase.LimitType.Angle; pb.maxAngleX = 22f;
                pb.radius = 0.42f * s / Mathf.Max(tail.lossyScale.x, 1e-6f);
                pb.radiusCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.18f));
                pb.allowPosing = VRCPhysBoneBase.AdvancedBool.True;
                pb.grabMovement = 0.6f;
                pb.maxStretch = 0.08f; pb.maxSquish = 0.25f; pb.stretchMotion = 0.5f;
            }
        }

        static VRCPhysBone NewPhysBone(Transform sys, Transform rootBone)
        {
            // sibling of the chain root (same lossy scale as the bone, but not part of the simulated chain)
            var go = new GameObject(Prefix + "PB_" + rootBone.name);
            Undo.RegisterCreatedObjectUndo(go, "PhysBone node");
            go.transform.SetParent(rootBone.parent != null ? rootBone.parent : sys, false);
            go.transform.localPosition = rootBone.localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var pb = Undo.AddComponent<VRCPhysBone>(go);
            pb.rootTransform = rootBone;
            pb.version = VRCPhysBoneBase.Version.Version_1_1;
            pb.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.True;
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True;
            pb.snapToHand = false;
            pb.isAnimated = false;
            pb.resetWhenDisabled = false;
            return pb;
        }

        // ============================================================================================ vision limiter
        static GameObject BuildVisionLimiter(Animator anim, Transform sys, Transform visHead, Vector3 fwd, Vector3 up, float s, float cone)
        {
            var neck = HumanBone(anim, HumanBodyBones.Neck) ?? HumanBone(anim, HumanBodyBones.Head);
            var go = NewNode(Prefix + "VisionLimiter", sys, neck.position, Quaternion.LookRotation(fwd, up));
            go.transform.localScale = Vector3.one * (1.15f * s);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SphereMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = VisionMaterial(cone);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var pc = go.AddComponent<VRCPositionConstraint>();
            pc.Sources.Add(new VRCConstraintSource { SourceTransform = neck, Weight = 1f });
            pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
            pc.ActivateConstraint();
            var rc = go.AddComponent<VRCRotationConstraint>();
            rc.Sources.Add(new VRCConstraintSource { SourceTransform = visHead, Weight = 1f });
            rc.AffectsRotationX = rc.AffectsRotationY = rc.AffectsRotationZ = true;
            rc.ActivateConstraint();    // keeps the current offset: the sphere's +Z follows where the restricted head faces
            go.SetActive(false);
            return go;
        }

        static Mesh SphereMesh()
        {
            string path = Folder("Generated") + "/BAS_VisionSphere.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int lat = 18, lon = 32;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float th = Mathf.PI * i / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float ph = 2 * Mathf.PI * j / lon;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j, b = a + lon + 1;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            var m = new Mesh { name = "BAS_VisionSphere" };
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material VisionMaterial(float cone)
        {
            string path = Folder("Generated") + "/BAS_VisionLimit.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Basaultus/Vision Limit");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.SetFloat("_Cone", cone);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ============================================================================================ material
        // Solid coloured PVC film as it is on real pool toys: it reflects about 4.4 % of the light head on (refractive index 1.53) and far more at the
        // edges, mostly as a clear picture with a little haze around it; no light comes through the skin. Set once per material, so your own changes stay.
        const string VinylLook = "pvc-1";
        static void RealVinyl(Material m)
        {
            if (m.GetTag("BasaultusLook", false, "") == VinylLook) return;
            void F(string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
            F("_SpecStrength", 0.6f); F("_Clearcoat", 0.5f); F("_ClearcoatSmoothness", 0.93f); F("_FresnelStrength", 1f);      // haze + clear picture = 4.7 % together
            F("_RimStrength", 0.04f); F("_Wrap", 0.04f);                                                                       // no made-up glow, nothing shining through
            F("_BumpScale", 1f); F("_WrinkleStrength", 1f); F("_SeamDarken", 0.12f); F("_AOStrength", 0.7f);
            m.SetOverrideTag("BasaultusLook", VinylLook);
        }

        static Material BuildMaterial()
        {
            var sh = Shader.Find("Basaultus/Pooltoy Vinyl Squish");
            if (sh == null) { Debug.LogError("[Basaultus] Shader 'Basaultus/Pooltoy Vinyl Squish' not found."); return null; }
            string path = Folder("Generated") + "/Basaultus_Vinyl.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.SetTexture("_MainTex", Tex2D(Root + "/Textures/Basaultus_BaseColor.png", true, false));
            mat.SetTexture("_BumpMap", Tex2D(Root + "/Textures/Basaultus_Normal.png", false, true));
            mat.SetTexture("_MaskMap", Tex2D(Root + "/Textures/Basaultus_Mask.png", false, false));
            mat.SetTexture("_WrinkleMap", Tex2D(Root + "/Textures/Basaultus_Wrinkles.png", false, true));
            RealVinyl(mat);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        // every Basaultus menu control the restraints freeze (not the restraints themselves, and not inflation while the pump
        // drives it)
        static List<(string name, bool isFloat)> LockableParams(Options o)
        {
            var l = new List<(string, bool)> { (P_RestrictOn, false), (P_Restrict, true) };
            if (o.pump) { l.Add((P_PumpOut, false)); l.Add((P_PumpPlaced, false)); } else l.Add((P_Inflate, true));
            if (o.vinylVoice) l.Add((P_Voice, false));
            if (o.squish && o.worldSquish) l.Add((P_WorldSquish, false));
            if (o.latexSkin) l.Add((P_Latex, false));
            if (o.mouthRing) l.Add((P_MouthRing, false));
            if (o.mouthRing && o.drool) l.Add((P_Drool, false));
            if (o.breathingGear) l.Add((P_Gear, false));
            if (o.eyeView) { l.Add((P_EyeView, false)); l.Add((P_EyeViewTest, false)); }
            if (o.blindness) l.Add((P_Blind, false));
            if (o.visor) l.Add((P_Visor, false));
            if (o.leash && o.postureCollar) l.Add((P_Leash, false));
            if (o.limbPortals) foreach (var p in LimbPortals) l.Add((PortalParam(p.name), false));
            if (o.limbPortals && o.robotLegs) l.Add((P_RobotLegs, false));
            if (o.limbPortals && o.robotArms) l.Add((P_RobotArms, false));
            return l;
        }

        // inside blackout: on for your own view only (IsLocal), off while Printed Eye View shows your head
        static void BuildInsideBlackout(AnimatorController fx, Transform root, SkinnedMeshRenderer body, Options o)
        {
            Step("inside blackout");
            Param(fx, "IsLocal", AnimatorControllerParameterType.Bool);
            if (o.eyeView) Param(fx, P_EyeView, AnimatorControllerParameterType.Bool);
            string bp = AnimationUtility.CalculateTransformPath(body.transform, root);
            var off = Clip("BAS_InsideBlackout_Off", (bp, typeof(SkinnedMeshRenderer), "material._InsideBlackout", 0f));
            var on = Clip("BAS_InsideBlackout_On", (bp, typeof(SkinnedMeshRenderer), "material._InsideBlackout", 1f));
            var sm = NewLayer(fx, "BAS Inside Blackout");
            var sOff = St(sm, "Off", off, 300, 0);
            var sOn = St(sm, "On (local)", on, 300, 120);
            sm.defaultState = sOff;
            var t = Tr(sOff, sOn); t.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
            if (o.eyeView)
            {
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, P_EyeView);
                Tr(sOn, sOff).AddCondition(AnimatorConditionMode.If, 0f, P_EyeView);
            }
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal");
        }

        // world squish: a tiny invisible shadow light (so every world renders a depth texture for the shader) and a layer that
        // turns it and the shader's depth squish on/off together
        static void BuildWorldSquish(AnimatorController fx, Transform root, SkinnedMeshRenderer body, Vector3 fwd, Vector3 up)
        {
            Step("world squish");
            var holder = NewNode(Prefix + "WorldSquish", root, root.position, root.rotation);
            DepthLight(holder.transform, "WorldSquishDepthLight", fwd, up);
            Param(fx, P_WorldSquish, AnimatorControllerParameterType.Bool);
            string hp = AnimationUtility.CalculateTransformPath(holder.transform, root), bp = AnimationUtility.CalculateTransformPath(body.transform, root);
            var off = Clip("BAS_WorldSquish_Off", (hp, typeof(GameObject), "m_IsActive", 0f), (bp, typeof(SkinnedMeshRenderer), "material._DepthSquish", 0f));
            var on = Clip("BAS_WorldSquish_On", (hp, typeof(GameObject), "m_IsActive", 1f), (bp, typeof(SkinnedMeshRenderer), "material._DepthSquish", 1f));
            var sm = NewLayer(fx, "BAS World Squish");
            var sOff = St(sm, "Off", off, 300, 0);
            var sOn = St(sm, "On", on, 300, 120);
            sm.defaultState = sOn;
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, P_WorldSquish);
            Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, P_WorldSquish);
        }

        // the null drone latex skin: the vinyl material's settings (squish included), latex colours, a little glossier
        static Material BuildLatexMaterial(Material vinyl)
        {
            string path = Folder("Generated") + "/Basaultus_Latex.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(vinyl); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = vinyl.shader;
            mat.CopyPropertiesFromMaterial(vinyl);
            mat.SetTexture("_MainTex", Tex2D(Root + "/Textures/Basaultus_Latex_BaseColor.png", true, false));
            mat.SetTexture("_MaskMap", Tex2D(Root + "/Textures/Basaultus_Latex_Mask.png", false, false));
            if (mat.HasProperty("_Clearcoat")) mat.SetFloat("_Clearcoat", 0.6f);
            if (mat.HasProperty("_ClearcoatSmoothness")) mat.SetFloat("_ClearcoatSmoothness", 0.96f);
            if (mat.HasProperty("_SpecStrength")) mat.SetFloat("_SpecStrength", 1.25f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        // clip with object-reference curves (material swaps), held for one frame
        static AnimationClip ObjClip(string name, params (string path, Type type, string prop, UnityEngine.Object value)[] refs)
        {
            string path = Folder("Generated") + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.ClearCurves();
            foreach (var bnd in AnimationUtility.GetObjectReferenceCurveBindings(clip)) AnimationUtility.SetObjectReferenceCurve(clip, bnd, null);
            foreach (var (p, t, prop, val) in refs)
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(p, t, prop),
                    new[] { new ObjectReferenceKeyframe { time = 0f, value = val }, new ObjectReferenceKeyframe { time = 1f / 60f, value = val } });
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // vinyl <-> latex: swaps every material slot on the body (and the Printed Eye View head copy's texture material)
        static void BuildSkinLayer(AnimatorController fx, Transform root, SkinnedMeshRenderer body, Material vinyl, Material latex, GameObject eyeView)
        {
            Step("FX: skin layer");
            Param(fx, P_Latex, AnimatorControllerParameterType.Bool);
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            int slots = Mathf.Max(1, body.sharedMaterials.Length);
            var v = new List<(string, Type, string, UnityEngine.Object)>(); var l = new List<(string, Type, string, UnityEngine.Object)>();
            for (int i = 0; i < slots; i++)
            {
                v.Add((Path(body.transform), typeof(SkinnedMeshRenderer), $"m_Materials.Array.data[{i}]", vinyl));
                l.Add((Path(body.transform), typeof(SkinnedMeshRenderer), $"m_Materials.Array.data[{i}]", latex));
            }
            var head = eyeView != null ? eyeView.transform.Find(Prefix + "EyeViewHead") : null;
            var headSmr = head != null ? head.GetComponent<SkinnedMeshRenderer>() : null;
            if (headSmr != null && headSmr.sharedMaterial != null)
            {
                string hp = AssetDatabase.GetAssetPath(headSmr.sharedMaterial);
                string lp = hp.Replace(".mat", "Latex.mat");
                var hl = AssetDatabase.LoadAssetAtPath<Material>(lp);
                if (hl == null) { hl = new Material(headSmr.sharedMaterial); AssetDatabase.CreateAsset(hl, lp); }
                hl.CopyPropertiesFromMaterial(headSmr.sharedMaterial);
                hl.SetTexture("_MainTex", latex.GetTexture("_MainTex"));
                EditorUtility.SetDirty(hl);
                v.Add((Path(head), typeof(SkinnedMeshRenderer), "m_Materials.Array.data[0]", headSmr.sharedMaterial));
                l.Add((Path(head), typeof(SkinnedMeshRenderer), "m_Materials.Array.data[0]", hl));
            }
            var cv = ObjClip("BAS_Skin_Vinyl", v.ToArray());
            var cl = ObjClip("BAS_Skin_Latex", l.ToArray());
            var sm = NewLayer(fx, "BAS Skin");
            var sV = St(sm, "Vinyl", cv, 300, 0);
            var sL = St(sm, "Null Drone Latex", cl, 300, 120);
            sm.defaultState = sV;
            Tr(sV, sL).AddCondition(AnimatorConditionMode.If, 0f, P_Latex);
            Tr(sL, sV).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Latex);
        }

        // loads a texture as Texture2D; if it was imported as a Cube (or with the wrong type) it is re-imported first
        static Texture2D Tex2D(string path, bool srgb, bool normal)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            bool wrong = ti != null && (ti.textureShape != TextureImporterShape.Texture2D ||
                                        (normal && ti.textureType != TextureImporterType.NormalMap) || ti.sRGBTexture != srgb);
            if (t == null || wrong)
            {
                Tex(path, srgb, normal);
                t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (t == null) Debug.LogError("[Basaultus] Couldn't load " + path + " as a 2D texture.");
                else Debug.Log("[Basaultus] Re-imported " + path + " as a 2D texture.");
            }
            return t;
        }

        static void AssignMaterial(SkinnedMeshRenderer smr, Material m)
        {
            Undo.RecordObject(smr, "Assign material");
            var mats = smr.sharedMaterials;
            if (mats == null || mats.Length == 0) mats = new Material[1];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            smr.sharedMaterials = mats;
        }

        static string Folder(string sub)
        {
            string p = Root + "/" + sub;
            if (!AssetDatabase.IsValidFolder(p)) AssetDatabase.CreateFolder(Root, sub);
            return p;
        }

        // ============================================================================================ animator
        static AnimatorController GetOrCreateFX(VRCAvatarDescriptor desc)
        {
            Undo.RecordObject(desc, "FX layer");
            desc.customizeAnimationLayers = true;
            var layers = desc.baseAnimationLayers;
            if (layers == null || layers.Length == 0)
            {
                layers = new[]
                {
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Base, isDefault = true, isEnabled = true },
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Additive, isDefault = true, isEnabled = true },
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Gesture, isDefault = true, isEnabled = true },
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Action, isDefault = true, isEnabled = true },
                    new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = true, isEnabled = true },
                };
            }
            int idx = Array.FindIndex(layers, l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
            if (idx < 0)
            {
                layers = layers.Concat(new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = true, isEnabled = true } }).ToArray();
                idx = layers.Length - 1;
            }
            var L = layers[idx];
            string gen = Folder("Generated");
            AnimatorController fx = L.isDefault ? null : L.animatorController as AnimatorController;
            if (fx == null)
            {
                string p = gen + "/BAS_FX.controller";
                fx = AssetDatabase.LoadAssetAtPath<AnimatorController>(p) ?? AnimatorController.CreateAnimatorControllerAtPath(p);
            }
            else if (!AssetDatabase.GetAssetPath(fx).StartsWith(gen))
            {
                // never edit the user's own controller in place: work on a copy
                string copy = AssetDatabase.GenerateUniqueAssetPath(gen + "/" + fx.name + "_BAS.controller");
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(fx), copy);
                fx = AssetDatabase.LoadAssetAtPath<AnimatorController>(copy);
            }
            L.animatorController = fx; L.isDefault = false; L.isEnabled = true;
            layers[idx] = L;
            desc.baseAnimationLayers = layers;
            return fx;
        }

        static void RemoveBasLayers(AnimatorController c)
        {
            for (int i = c.layers.Length - 1; i >= 0; i--)
                if (c.layers[i].name.StartsWith("BAS ")) c.RemoveLayer(i);
            foreach (var p in c.parameters.Where(x => x.name.StartsWith(Prefix) || x.name.StartsWith("BasLimb_")).ToArray())
                c.RemoveParameter(p);
            EditorUtility.SetDirty(c);
        }

        static AnimatorStateMachine NewLayer(AnimatorController c, string name)
        {
            var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, AssetDatabase.GetAssetPath(c));
            c.AddLayer(new AnimatorControllerLayer { name = name, defaultWeight = 1f, stateMachine = sm });
            return sm;
        }

        static AnimatorState St(AnimatorStateMachine sm, string name, Motion m, int x, int y)
        {
            var st = sm.AddState(name, new Vector3(x, y, 0));
            st.writeDefaultValues = false;
            st.motion = m;
            return st;
        }

        static AnimatorStateTransition Tr(AnimatorState a, AnimatorState b, float exitTime = -1f)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = exitTime >= 0f;
            t.exitTime = Mathf.Max(exitTime, 0f);
            t.duration = 0f;
            t.hasFixedDuration = true;
            t.offset = 0f;
            t.interruptionSource = TransitionInterruptionSource.None;
            return t;
        }

        static void Param(AnimatorController c, string name, AnimatorControllerParameterType type)
        {
            if (c.parameters.Any(p => p.name == name)) return;
            c.AddParameter(name, type);
        }

        static AnimationClip Clip(string name, params (string path, Type type, string prop, float value)[] curves)
        {
            string path = Folder("Generated") + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.ClearCurves();
            foreach (var (p, t, prop, val) in curves)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(p, t, prop), AnimationCurve.Constant(0f, 1f / 60f, val));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static AnimationClip WaitClip(string name, string path, float seconds)
        {
            var clip = Clip(name, (path, typeof(Transform), "m_LocalScale.x", 1f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.x"),
                                            AnimationCurve.Constant(0f, seconds, 1f));
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static BlendTree Tree1D(AnimatorController c, string name, string param, AnimationClip a, AnimationClip b)
        {
            var bt = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(bt, AssetDatabase.GetAssetPath(c));
            bt.AddChild(a, 0f);
            bt.AddChild(b, 1f);
            return bt;
        }

        static void PlayAudio(AnimatorState st, AudioSource src, Transform root, AudioClip[] clips, Vector2 vol, Vector2 pitch, VRC_AnimatorPlayAudio.Order order,
                              bool loop = false, bool stopOnExit = false)
        {
            var pa = st.AddStateMachineBehaviour<VRCAnimatorPlayAudio>();
            pa.Source = src;
            pa.SourcePath = AnimationUtility.CalculateTransformPath(src.transform, root);
            pa.Clips = clips;
            pa.PlaybackOrder = order;
            pa.Volume = vol; pa.VolumeApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            pa.Pitch = pitch; pa.PitchApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            pa.ClipsApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            pa.Loop = loop; pa.LoopApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            pa.PlayOnEnter = true; pa.StopOnEnter = false; pa.PlayOnExit = false; pa.StopOnExit = stopOnExit;
            pa.DelayInSeconds = 0f;
        }

        // plays a random clip of a sound set through the editor's preview player; returns how many clips the set has
        public static int PreviewSound(string prefix)
        {
            var clips = Sounds(prefix);
            if (clips.Length == 0) return 0;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(asm => asm.GetType("UnityEditor.AudioUtil")).FirstOrDefault(x => x != null);
            var play = t?.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            try { play?.Invoke(null, new object[] { clip, 0, false }); } catch (Exception) { }
            Debug.Log($"[Basaultus] Playing {clip.name} ({clips.Length} {prefix} clips: {string.Join(", ", clips.Select(c => c.name))})");
            return clips.Length;
        }

        static AudioClip[] Sounds(string prefix)
        {
            return AssetDatabase.FindAssets(prefix + " t:AudioClip", new[] { Root + "/Sounds" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a => a != null && a.name.StartsWith(prefix)).OrderBy(a => a.name).ToArray();
        }

        static readonly HashSet<Transform> weightedLegs = new HashSet<Transform>(), weightedHead = new HashSet<Transform>();   // which restricted joints the hobble / collar adds to

        static void BuildLayers(AnimatorController fx, Transform root, SkinnedMeshRenderer body, List<(Transform proxy, float strength)> weighted,
                                Options o, GameObject vision, VRCPositionConstraint voiceMute, AudioSource headAudio, Dictionary<string, AudioSource> limbAudio,
                                PumpRig rig, List<(Transform t, Vector3 l0, Vector3 l1)> movers, SkinnedMeshRenderer handles, SkinnedMeshRenderer gear = null,
                                SkinnedMeshRenderer inflatables = null)
        {
            RemoveBasLayers(fx);
            Param(fx, P_RestrictOn, AnimatorControllerParameterType.Bool);
            Param(fx, P_Restrict, AnimatorControllerParameterType.Float);
            var ctrlParams = fx.parameters;          // a copy: edit it, then write it back
            for (int pi = 0; pi < ctrlParams.Length; pi++)
                if (ctrlParams[pi].name == P_Restrict) ctrlParams[pi].defaultFloat = 1f;
            fx.parameters = ctrlParams;
            Param(fx, P_Inflate, AnimatorControllerParameterType.Float);
            Param(fx, P_Voice, AnimatorControllerParameterType.Bool);
            Param(fx, P_Nose, AnimatorControllerParameterType.Bool);
            Param(fx, "IsLocal", AnimatorControllerParameterType.Bool);
            Param(fx, "Voice", AnimatorControllerParameterType.Float);
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            var wait = WaitClip("BAS_Wait1s", Path(root.Find(Prefix + "Systems")), 1f);   // 1 s long: exit times are in seconds
            const string RE = P_RestrictEff;

            // ---------- combined restriction: menu amount (when Restrict Limbs is on) and inflation, 1 - (1 - a)(1 - b).
            // Computed with an animated animator parameter (blend tree of constant clips); every restriction layer reads it.
            Param(fx, RE, AnimatorControllerParameterType.Float);
            {
                float ir = Mathf.Clamp01(o.inflateRestriction);
                var e0 = Clip("BAS_Eff_0", ("", typeof(Animator), RE, 0f));
                var e1 = Clip("BAS_Eff_100", ("", typeof(Animator), RE, 1f));
                var ei = Clip("BAS_Eff_Inflated", ("", typeof(Animator), RE, ir));
                var sm = NewLayer(fx, "BAS Restriction Combine");
                var off = St(sm, "Menu Off", Tree1D(fx, "BAS Eff Inflate Only", P_Inflate, e0, ei), 300, 0);
                var on = St(sm, "Menu On", Tree2D(fx, "BAS Eff Combined", P_Restrict, P_Inflate, e0, e1, ei, e1), 300, 100);
                sm.defaultState = off;
                Tr(off, on).AddCondition(AnimatorConditionMode.If, 0f, P_RestrictOn);
                Tr(on, off).AddCondition(AnimatorConditionMode.IfNot, 0f, P_RestrictOn);
            }

            // ---------- the hobble adds to walking and the legs, the posture collar to the head: 1 - (1 - a)(1 - b). The tablet's Stay and Sleep stop walking.
            string WE = RE, HE = RE;
            void Extra(string layer, string target, string wearing, float amount, params int[] stopCommands)
            {
                Param(fx, target, AnimatorControllerParameterType.Float);
                var c0 = Clip(target + "_0", ("", typeof(Animator), target, 0f)); var c1 = Clip(target + "_100", ("", typeof(Animator), target, 1f)); var ca = Clip(target + "_Worn", ("", typeof(Animator), target, amount));
                var sm = NewLayer(fx, layer); var free = St(sm, "As the limbs", Tree1D(fx, target + " Free", RE, c0, c1), 300, 0); sm.defaultState = free;
                AnimatorState worn = null, stop = null;
                if (wearing != null) { Param(fx, wearing, AnimatorControllerParameterType.Bool); worn = St(sm, "Worn", Tree1D(fx, target + " Worn", RE, ca, c1), 300, 120); }
                if (stopCommands.Length > 0)
                {
                    Param(fx, P_Command, AnimatorControllerParameterType.Int); stop = St(sm, "Told to stop", c1, 560, 60);
                    foreach (var k in stopCommands) foreach (var st in new[] { free, worn }) if (st != null) Tr(st, stop).AddCondition(AnimatorConditionMode.Equals, k, P_Command);
                    var back = Tr(stop, free); foreach (var k in stopCommands) back.AddCondition(AnimatorConditionMode.NotEqual, k, P_Command);
                }
                if (worn != null) { Tr(free, worn).AddCondition(AnimatorConditionMode.If, 0f, wearing); Tr(worn, free).AddCondition(AnimatorConditionMode.IfNot, 0f, wearing); }
            }
            if (o.hobble || o.tablet) { WE = P_WalkEff; Extra("BAS Walk Combine", WE, o.hobble ? P_Hobble : null, HobbleAmount, o.tablet ? new[] { CmdStay, CmdSleep } : new int[0]); }
            if (o.postureCollar) { HE = P_HeadEff; Extra("BAS Head Combine", HE, P_Collar, CollarAmount); }

            // ---------- restriction (visual): proxy constraint weights
            foreach (var (part, by, list) in new[] { ("", RE, weighted.Where(w => !weightedLegs.Contains(w.proxy) && !weightedHead.Contains(w.proxy)).ToList()),
                                                     (" Legs", WE, weighted.Where(w => weightedLegs.Contains(w.proxy)).ToList()), (" Head", HE, weighted.Where(w => weightedHead.Contains(w.proxy)).ToList()) })
            {
                if (list.Count == 0) continue;
                string id = part.Trim(); if (id.Length > 0) id += "_";
                var c0 = Clip("BAS_Restrict_" + id + "0", list.Select(w => (Path(w.proxy), typeof(VRCRotationConstraint), "GlobalWeight", 1f)).ToArray());
                var c1 = Clip("BAS_Restrict_" + id + "100", list.Select(w => (Path(w.proxy), typeof(VRCRotationConstraint), "GlobalWeight", 1f - w.strength)).ToArray());
                var sm = NewLayer(fx, "BAS Restriction" + part);
                sm.defaultState = St(sm, "Restriction", Tree1D(fx, "BAS Restrict Blend" + part, by, c0, c1), 300, 100);
            }
            // ---------- restriction (functional): walking slows with the amount, then locks completely.
            // VRChat has no avatar-side walk-speed setting, so below the lock walking is pulsed on and off at a fixed rate
            // (o.slowPulseMs) and the share of each pulse spent walking follows the restriction continuously: two animated
            // parameters set the playback speed (so the length) of the "walk" and "hold" states, and the average speed slides
            // smoothly from ~90 % (barely restricted) to ~10 % (just before the lock) instead of jumping in steps.
            {
                var sm = NewLayer(fx, "BAS Restriction Locomotion");
                float lockAt = o.locomotionLock;
                var free = St(sm, "Free", wait, 300, 0);
                free.AddStateMachineBehaviour<VRCAnimatorLocomotionControl>().disableLocomotion = false;
                var lck = St(sm, "Walking Locked", wait, 300, 450);
                lck.AddStateMachineBehaviour<VRCAnimatorLocomotionControl>().disableLocomotion = true;
                sm.defaultState = free;
                Tr(free, lck).AddCondition(AnimatorConditionMode.Greater, lockAt, WE);
                float r0 = Mathf.Min(0.08f, lockAt * 0.5f);
                bool slow = o.slowWalking && lockAt > 0.12f;
                if (slow)
                {
                    Param(fx, P_WalkOn, AnimatorControllerParameterType.Float);
                    Param(fx, P_WalkOff, AnimatorControllerParameterType.Float);
                    var ps = fx.parameters;          // sane speeds before the rate layer has run once
                    for (int i = 0; i < ps.Length; i++) if (ps[i].name == P_WalkOn || ps[i].name == P_WalkOff) ps[i].defaultFloat = 20f;
                    fx.parameters = ps;

                    // rate layer: phase speed = 1 / (pulse length x share of the pulse), sampled along the restriction
                    float T = Mathf.Clamp(o.slowPulseMs, 20f, 250f) / 1000f;
                    var rate = new BlendTree { name = "BAS Walk Pulse Rate", blendType = BlendTreeType.Simple1D, blendParameter = WE,
                                               useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(rate, AssetDatabase.GetAssetPath(fx));
                    const int N = 9;
                    for (int k = 0; k < N; k++)
                    {
                        float f = k / (N - 1f), share = Mathf.Lerp(0.9f, 0.1f, f);
                        rate.AddChild(Clip($"BAS_WalkPulse_{k}", ("", typeof(Animator), P_WalkOn, 1f / (T * share)),
                                                                 ("", typeof(Animator), P_WalkOff, 1f / (T * (1f - share)))), Mathf.Lerp(r0, lockAt, f));
                    }
                    var rl = NewLayer(fx, "BAS Walk Pulse Rate");
                    rl.defaultState = St(rl, "Rate", rate, 300, 0);

                    var walk = St(sm, "Slow Walk", wait, 620, 150);
                    var hold = St(sm, "Slow Hold", wait, 880, 150);
                    walk.speedParameterActive = true; walk.speedParameter = P_WalkOn;
                    hold.speedParameterActive = true; hold.speedParameter = P_WalkOff;
                    walk.AddStateMachineBehaviour<VRCAnimatorLocomotionControl>().disableLocomotion = false;
                    hold.AddStateMachineBehaviour<VRCAnimatorLocomotionControl>().disableLocomotion = true;
                    if (o.smoothWalkAnim)
                    {
                        Param(fx, P_SlowWalk, AnimatorControllerParameterType.Bool);
                        Drive(walk, P_SlowWalk, 1f, false); Drive(hold, P_SlowWalk, 1f, false);
                        Drive(free, P_SlowWalk, 0f, false); Drive(lck, P_SlowWalk, 0f, false);
                    }
                    Tr(walk, hold, 1f);              // each phase plays the 1 s wait clip once, sped up by its parameter
                    Tr(hold, walk, 1f);
                    var tf = Tr(free, hold);
                    tf.AddCondition(AnimatorConditionMode.Greater, r0, WE);
                    tf.AddCondition(AnimatorConditionMode.Less, lockAt, WE);
                    foreach (var st in new[] { walk, hold })
                    {
                        Tr(st, free).AddCondition(AnimatorConditionMode.Less, r0 - 0.02f, WE);
                        Tr(st, lck).AddCondition(AnimatorConditionMode.Greater, lockAt, WE);
                    }
                    var tl = Tr(lck, hold);
                    tl.AddCondition(AnimatorConditionMode.Less, lockAt - 0.05f, WE);
                    tl.AddCondition(AnimatorConditionMode.Greater, r0, WE);
                }
                Tr(lck, free).AddCondition(AnimatorConditionMode.Less, slow ? r0 - 0.02f : lockAt - 0.05f, WE);
            }
            // ---------- restriction (functional): full tracking lock, re-applied every second (emotes / jumps reset tracking)
            {
                var sm = NewLayer(fx, "BAS Restriction Tracking");
                var idle = St(sm, "Idle", wait, 300, 0);
                var la = St(sm, "Locked A", wait, 300, 100);
                var lb = St(sm, "Locked B", wait, 550, 100);
                var unl = St(sm, "Unlock", wait, 300, 200);
                foreach (var st in new[] { la, lb })
                {
                    var tc = st.AddStateMachineBehaviour<VRCAnimatorTrackingControl>();
                    tc.trackingHead = tc.trackingLeftHand = tc.trackingRightHand = tc.trackingHip = tc.trackingLeftFoot = tc.trackingRightFoot =
                        VRC_AnimatorTrackingControl.TrackingType.Animation;
                }
                var tu = unl.AddStateMachineBehaviour<VRCAnimatorTrackingControl>();
                tu.trackingHead = tu.trackingLeftHand = tu.trackingRightHand = tu.trackingHip = tu.trackingLeftFoot = tu.trackingRightFoot =
                    VRC_AnimatorTrackingControl.TrackingType.Tracking;
                sm.defaultState = idle;
                Tr(idle, la).AddCondition(AnimatorConditionMode.Greater, o.trackingLock, RE);
                foreach (var lst in new[] { la, lb })
                    Tr(lst, unl).AddCondition(AnimatorConditionMode.Less, o.trackingLock - 0.03f, RE);
                Tr(la, lb, 1f);
                Tr(lb, la, 1f);
                Tr(unl, la).AddCondition(AnimatorConditionMode.Greater, o.trackingLock, RE);
                Tr(unl, idle, 0.05f);
            }
            // ---------- vision limiter (wearer only)
            if (vision != null)
            {
                var off = Clip("BAS_Vision_Off", (Path(vision.transform), typeof(GameObject), "m_IsActive", 0f));
                var on = Clip("BAS_Vision_On", (Path(vision.transform), typeof(GameObject), "m_IsActive", 1f));
                var sm = NewLayer(fx, "BAS Vision Limit");
                var a = St(sm, "Off", off, 300, 0);
                var b = St(sm, "On", on, 300, 100);
                sm.defaultState = a;
                var t1 = Tr(a, b);
                t1.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                t1.AddCondition(AnimatorConditionMode.Greater, 0.02f, HE);
                Tr(b, a).AddCondition(AnimatorConditionMode.Less, 0.015f, HE);
                Tr(b, a).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLocal");
            }
            // ---------- muscle inflate
            {
                string bodyPath = Path(body.transform);
                var k0 = new List<(string, Type, string, float)> { (bodyPath, typeof(SkinnedMeshRenderer), "blendShape.MuscleInflate", 0f), (bodyPath, typeof(SkinnedMeshRenderer), WrinkleProp, 1f) };
                var k1 = new List<(string, Type, string, float)> { (bodyPath, typeof(SkinnedMeshRenderer), "blendShape.MuscleInflate", 100f), (bodyPath, typeof(SkinnedMeshRenderer), WrinkleProp, WrinklesFull) };
                if (movers != null)
                    foreach (var (t, l0, l1) in movers)
                    {
                        string mp = Path(t);
                        k0.Add((mp, typeof(Transform), "m_LocalPosition.x", l0.x)); k0.Add((mp, typeof(Transform), "m_LocalPosition.y", l0.y)); k0.Add((mp, typeof(Transform), "m_LocalPosition.z", l0.z));
                        k1.Add((mp, typeof(Transform), "m_LocalPosition.x", l1.x)); k1.Add((mp, typeof(Transform), "m_LocalPosition.y", l1.y)); k1.Add((mp, typeof(Transform), "m_LocalPosition.z", l1.z));
                    }
                foreach (var extra in new[] { handles, gear, inflatables }.Concat(portalRings ?? new List<SkinnedMeshRenderer>()).Concat(restraintRenderers ?? new List<SkinnedMeshRenderer>()))
                {
                    if (extra == null) continue;
                    k0.Add((Path(extra.transform), typeof(SkinnedMeshRenderer), "blendShape.Inflated", 0f));
                    k1.Add((Path(extra.transform), typeof(SkinnedMeshRenderer), "blendShape.Inflated", 100f));
                }
                BuildAirLayer(fx, root, k0, k1, movers, o);
            }
            // ---------- nose squeak
            if (o.noseSqueak && headAudio != null)
            {
                var clips = Sounds("nose_squeak");
                var sm = NewLayer(fx, "BAS Nose Squeak");
                var idle = St(sm, "Idle", wait, 300, 0);
                var sq = St(sm, "Squeak", wait, 300, 100);
                PlayAudio(sq, headAudio, root, clips, new Vector2(0.85f, 1f), new Vector2(0.9f, 1.04f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                sm.defaultState = idle;
                Tr(idle, sq).AddCondition(AnimatorConditionMode.If, 0f, P_Nose);
                Tr(sq, idle, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Nose);
            }
            // ---------- limb creaks: hand / foot speed relative to the chest / hips (contact Advanced Parameters)
            if (o.limbCreaks)
            {
                var clips = Sounds("limb_creak");
                Step($"limb creaks: {clips.Length} clips, {limbAudio.Count} audio sources, sensitivity {o.creakSensitivity:0.0}");
                if (clips.Length == 0) Debug.LogWarning("[Basaultus] No limb_creak sounds found under " + Root + "/Sounds: limb creaks will be silent. Run Configure imports.");
                foreach (var k in LimbKeys)
                {
                    if (!limbAudio.TryGetValue(k, out var src)) continue;
                    // a default clip, so the source isn't empty (VRChat's play-audio behaviour swaps in a random one each time)
                    if (clips.Length > 0) { src.clip = clips[0]; EditorUtility.SetDirty(src); }
                    Step($"  creak {k}: source {AnimationUtility.CalculateTransformPath(src.transform, root)}, clips: {string.Join(", ", clips.Select(c => c.name))}");
                    string vp = "BasLimb_" + k + "_SenderVelocityMagnitude";
                    Param(fx, vp, AnimatorControllerParameterType.Float);
                    Param(fx, "BasLimb_" + k, AnimatorControllerParameterType.Float);
                    bool hand = k.StartsWith("Hand");
                    float sens = Mathf.Max(0.1f, o.creakSensitivity);
                    float t1 = (hand ? 0.9f : 1.1f) / sens, t2 = (hand ? 2.2f : 2.6f) / sens;
                    var sm = NewLayer(fx, "BAS Creak " + k);
                    var idle = St(sm, "Idle", wait, 300, 0);
                    var soft = St(sm, "Soft", wait, 150, 120);
                    var hard = St(sm, "Hard", wait, 450, 120);
                    PlayAudio(soft, src, root, clips, new Vector2(0.45f, 0.6f) * o.creakVolume, new Vector2(0.9f, 1.04f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                    PlayAudio(hard, src, root, clips, new Vector2(0.75f, 1f) * o.creakVolume, new Vector2(0.8f, 0.95f), VRC_AnimatorPlayAudio.Order.UniqueRandom);
                    sm.defaultState = idle;
                    Tr(idle, hard).AddCondition(AnimatorConditionMode.Greater, t2, vp);
                    Tr(idle, soft).AddCondition(AnimatorConditionMode.Greater, t1, vp);
                    Tr(soft, idle, 0.6f);      // long enough for the recorded creaks to play out
                    Tr(hard, idle, 0.8f);
                }
            }
            // ---------- vinyl voice: mute (move voice origin away) + talking creaks
            if (o.vinylVoice && voiceMute != null && headAudio != null)
            {
                string mp = Path(voiceMute.transform);
                var off = Clip("BAS_VoiceMute_Off", new[] { (mp, typeof(VRCPositionConstraint), "IsActive", 0f) }.Concat(Lit(P_Voice, false)).ToArray());
                var on = Clip("BAS_VoiceMute_On", new[] { (mp, typeof(VRCPositionConstraint), "IsActive", 1f) }.Concat(Lit(P_Voice, true)).ToArray());
                var sm = NewLayer(fx, "BAS Vinyl Voice");
                var a = St(sm, "Voice Normal", off, 300, 0);
                var b = St(sm, "Voice Muted", on, 300, 100);
                sm.defaultState = a;
                Tr(a, b).AddCondition(AnimatorConditionMode.If, 0f, P_Voice);
                Tr(b, a).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Voice);

                var clips = Sounds("voice_creak");
                var sm2 = NewLayer(fx, "BAS Vinyl Voice Sounds");
                var silent = St(sm2, "Silent", wait, 300, 0);
                var ta = St(sm2, "Talk A", wait, 150, 120);
                var tb = St(sm2, "Talk B", wait, 450, 120);
                PlayAudio(ta, headAudio, root, clips, new Vector2(0.8f, 1f), new Vector2(0.85f, 1.05f), VRC_AnimatorPlayAudio.Order.Random);
                PlayAudio(tb, headAudio, root, clips, new Vector2(0.8f, 1f), new Vector2(0.85f, 1.05f), VRC_AnimatorPlayAudio.Order.Random);
                sm2.defaultState = silent;
                var go1 = Tr(silent, ta);
                go1.AddCondition(AnimatorConditionMode.If, 0f, P_Voice);
                go1.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Voice");
                foreach (var st in new[] { ta, tb })
                {
                    Tr(st, silent).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Voice);
                    Tr(st, silent, 0.16f).AddCondition(AnimatorConditionMode.Less, 0.06f, "Voice");
                }
                Tr(ta, tb, 0.18f).AddCondition(AnimatorConditionMode.Greater, 0.06f, "Voice");
                Tr(tb, ta, 0.21f).AddCondition(AnimatorConditionMode.Greater, 0.06f, "Voice");
            }
            // ---------- pump, valve, deflation
            if (rig != null)
                BuildPumpLayers(fx, root, o, rig, wait, Path);
            EditorUtility.SetDirty(fx);
        }

        // ============================================================================================ parameters & menu
        static void BuildParameters(VRCAvatarDescriptor desc, Options o, AnimatorController fx)
        {
            string gen = Folder("Generated");
            var ep = desc.expressionParameters;
            if (ep == null) ep = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(gen + "/BAS_Parameters.asset");   // reuse, don't pile up copies
            if (ep == null)
            {
                ep = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                ep.parameters = new VRCExpressionParameters.Parameter[0];
                AssetDatabase.CreateAsset(ep, gen + "/BAS_Parameters.asset");
            }
            else if (!AssetDatabase.GetAssetPath(ep).StartsWith(gen))
            {
                string copy = AssetDatabase.GenerateUniqueAssetPath(gen + "/" + ep.name + "_BAS.asset");
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(ep), copy);
                ep = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(copy);
            }
            var list = (ep.parameters ?? new VRCExpressionParameters.Parameter[0]).Where(p => p != null && !p.name.StartsWith(Prefix)).ToList();
            list.Add(new VRCExpressionParameters.Parameter { name = P_RestrictOn, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            list.Add(new VRCExpressionParameters.Parameter { name = P_Restrict, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = 1f, saved = true, networkSynced = true });
            list.Add(new VRCExpressionParameters.Parameter { name = P_Inflate, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = 0f, saved = true, networkSynced = true });
            if (o.vinylVoice)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Voice, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.armBinder)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Binder, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.ballMitts)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Mitts, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.bapperPaws)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Paws, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.limbPortals)
            {
                foreach (var p in LimbPortals)
                    list.Add(new VRCExpressionParameters.Parameter { name = PortalParam(p.name), valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
                if (o.robotLegs) list.Add(new VRCExpressionParameters.Parameter { name = P_RobotLegs, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
                if (o.robotArms) list.Add(new VRCExpressionParameters.Parameter { name = P_RobotArms, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            }
            if (o.slowWalking && o.smoothWalkAnim)
                list.Add(new VRCExpressionParameters.Parameter { name = P_SlowWalk, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            if (o.squish && o.worldSquish)
                list.Add(new VRCExpressionParameters.Parameter { name = P_WorldSquish, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f, saved = true, networkSynced = true });
            if (o.latexSkin)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Latex, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = true, networkSynced = true });
            if (o.mouthRing)
                list.Add(new VRCExpressionParameters.Parameter { name = P_MouthRing, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = true, networkSynced = true });
            if (o.mouthRing && o.drool)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Drool, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f, saved = true, networkSynced = true });
            if (o.breathingGear)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Gear, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = true, networkSynced = true });
            if (o.blindness)
                list.Add(new VRCExpressionParameters.Parameter { name = P_Blind, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = o.tablet });   // synced only so others see the tablet's switch lit
            if (o.eyeView)   // local only: nobody else needs it, and it always starts off
            {
                list.Add(new VRCExpressionParameters.Parameter { name = P_EyeView, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = false });
                list.Add(new VRCExpressionParameters.Parameter { name = P_EyeViewTest, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = false });
            }
            if (o.pump)
            {
                list.Add(new VRCExpressionParameters.Parameter { name = P_PumpOut, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f, saved = true, networkSynced = true });
                list.Add(new VRCExpressionParameters.Parameter { name = P_PumpPlaced, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
                list.Add(new VRCExpressionParameters.Parameter { name = P_ValveOpen, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
            }
            if (o.flat)
            {
                list.Add(new VRCExpressionParameters.Parameter { name = P_Flat, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = 0f, saved = false, networkSynced = true });
                list.Add(new VRCExpressionParameters.Parameter { name = P_CanFlat, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f, saved = true, networkSynced = true });
                list.Add(new VRCExpressionParameters.Parameter { name = P_Refill, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = false });
                if (o.pump && o.pin)
                {
                    list.Add(new VRCExpressionParameters.Parameter { name = P_PinOut, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = true, networkSynced = true });
                    list.Add(new VRCExpressionParameters.Parameter { name = P_Popped, valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f, saved = false, networkSynced = true });
                }
            }
            WearParameters(list, o); TouchParameters(fx, list, o);
            if (o.tablet) TabletParameters(list);
            ep.parameters = list.ToArray();
            Debug.Log($"[Basaultus] Synced parameters: {ep.CalcTotalCost()} of {VRCExpressionParameters.MAX_PARAMETER_COST} bits.");
            if (ep.CalcTotalCost() > VRCExpressionParameters.MAX_PARAMETER_COST)
                Debug.LogError($"[Basaultus] Synced parameters exceed the {VRCExpressionParameters.MAX_PARAMETER_COST}-bit budget. Remove some parameters.");
            EditorUtility.SetDirty(ep);
            Undo.RecordObject(desc, "Parameters");
            desc.customExpressions = true;
            desc.expressionParameters = ep;
        }

        static void BuildMenu(VRCAvatarDescriptor desc, Options o)
        {
            string gen = Folder("Generated");
            string subPath = gen + "/BAS_Menu.asset";
            var sub = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(subPath);
            if (sub == null) { sub = ScriptableObject.CreateInstance<VRCExpressionsMenu>(); AssetDatabase.CreateAsset(sub, subPath); }
            VRCExpressionsMenu.Control Toggle(string label, string param) => new VRCExpressionsMenu.Control
                { name = label, type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = param }, value = 1f };
            VRCExpressionsMenu.Control Sub(string label, string asset, List<VRCExpressionsMenu.Control> controls)
            {
                string pth = gen + "/" + asset + ".asset";
                var m = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(pth);
                if (m == null) { m = ScriptableObject.CreateInstance<VRCExpressionsMenu>(); AssetDatabase.CreateAsset(m, pth); }
                m.controls = controls;
                EditorUtility.SetDirty(m);
                return new VRCExpressionsMenu.Control { name = label, type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = m };
            }
            sub.controls = new List<VRCExpressionsMenu.Control>
            {
                Toggle("Restrict Limbs", P_RestrictOn),
                new VRCExpressionsMenu.Control { name = "Restriction Amount", type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
                    subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = P_Restrict } } },
            };
            if (o.pump)
            {
                var pump = new List<VRCExpressionsMenu.Control> { Toggle("Show Pump", P_PumpOut), Toggle("Place Pump", P_PumpPlaced) };
                if (o.flat)
                {
                    pump.Add(Toggle("Can Go Flat", P_CanFlat));
                    if (o.pin) pump.Add(Toggle("Pin", P_PinOut));
                    pump.Add(new VRCExpressionsMenu.Control { name = "Refill Me", type = VRCExpressionsMenu.Control.ControlType.Button,
                        parameter = new VRCExpressionsMenu.Control.Parameter { name = P_Refill }, value = 1f });
                }
                sub.controls.Add(Sub("Air", "BAS_Menu_Pump", pump));
            }
            else
                sub.controls.Add(new VRCExpressionsMenu.Control { name = "Inflate", type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
                    subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = P_Inflate } } });
            if (o.vinylVoice) sub.controls.Add(Toggle("Vinyl Voice", P_Voice));
            if (o.squish && o.worldSquish) sub.controls.Add(Toggle("World Squish", P_WorldSquish));
            var drone = new List<VRCExpressionsMenu.Control>();
            if (o.latexSkin) drone.Add(Toggle("Null Drone Latex", P_Latex));
            if (o.mouthRing) drone.Add(Toggle("Mouth Ring", P_MouthRing));
            if (o.mouthRing && o.drool) drone.Add(Toggle("Drool", P_Drool));
            if (o.breathingGear) drone.Add(Toggle("Breathing Gear", P_Gear));
            if (o.visor) drone.Add(Toggle("Visor", P_Visor));
            if (drone.Count > 0) sub.controls.Add(Sub("Drone", "BAS_Menu_Drone", drone));
            var vision = new List<VRCExpressionsMenu.Control>();
            if (o.eyeView) { vision.Add(Toggle("Printed Eye View", P_EyeView)); vision.Add(Toggle("Eye View (Desktop Test)", P_EyeViewTest)); }
            if (o.blindness) vision.Add(Toggle("Blindness", P_Blind));
            if (vision.Count > 0) sub.controls.Add(Sub("Vision", "BAS_Menu_Vision", vision));
            var restraintsMenu = new List<VRCExpressionsMenu.Control>();
            if (o.armBinder && o.restrictArms) restraintsMenu.Add(Toggle("Arm Binder", P_Binder));
            if (o.ballMitts) restraintsMenu.Add(Toggle("Ball Mitts", P_Mitts));
            if (o.bapperPaws) restraintsMenu.Add(Toggle("Bapper Paws", P_Paws));
            if (o.postureCollar) restraintsMenu.Add(Toggle("Posture Collar", P_Collar));
            if (o.hobble) restraintsMenu.Add(Toggle("Hobble", P_Hobble));
            {
                var lead = new List<VRCExpressionsMenu.Control>();
                if (o.leash && o.postureCollar) lead.Add(Toggle("Leash", P_Leash));
                if (o.towing) lead.Add(Toggle("Others can tow me", P_Tow));
                if (o.tablet) lead.Add(Toggle("Others can control me", P_Tablet));
                if (lead.Count > 0) restraintsMenu.Add(Sub("Leash and Tablet", "BAS_Menu_Leash", lead));
            }
            if (o.limbPortals)
            {
                var pm = LimbPortals.Select(p => Toggle(PortalLabel(p.name), PortalParam(p.name))).ToList();
                if (o.robotLegs) pm.Add(Toggle("Robot Sword Legs", P_RobotLegs));
                if (o.robotArms) pm.Add(Toggle("Robot Sword Arms", P_RobotArms));
                restraintsMenu.Add(Sub("Portals", "BAS_Menu_Portals", pm));
            }
            if (restraintsMenu.Count > 0) sub.controls.Add(Sub("Restraints", "BAS_Menu_Restraints", restraintsMenu));
            if (sub.controls.Count > 8) Debug.LogWarning("[Basaultus] The Basaultus menu has more than 8 controls; VRChat only shows 8.");
            EditorUtility.SetDirty(sub);

            var menu = desc.expressionsMenu;
            if (menu == sub) menu = null;                              // never let the root menu be its own submenu
            if (menu == null) menu = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(gen + "/BAS_RootMenu.asset");   // reuse
            if (menu == null)
            {
                menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                menu.controls = new List<VRCExpressionsMenu.Control>();
                AssetDatabase.CreateAsset(menu, gen + "/BAS_RootMenu.asset");
            }
            if (menu.controls == null) menu.controls = new List<VRCExpressionsMenu.Control>();
            else if (!AssetDatabase.GetAssetPath(menu).StartsWith(gen))
            {
                string copy = AssetDatabase.GenerateUniqueAssetPath(gen + "/" + menu.name + "_BAS.asset");
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(menu), copy);
                menu = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(copy);
            }
            menu.controls.RemoveAll(c => c != null && c.name == "Basaultus");
            if (menu.controls.Count >= VRCExpressionsMenu.MAX_CONTROLS)
                Debug.LogError("[Basaultus] Your root expressions menu is full (8 controls). Add Generated/BAS_Menu.asset as a submenu yourself.");
            else
                menu.controls.Add(new VRCExpressionsMenu.Control { name = "Basaultus", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = sub });
            EditorUtility.SetDirty(menu);
            Undo.RecordObject(desc, "Menu");
            desc.customExpressions = true;
            desc.expressionsMenu = menu;
        }
    }
}
