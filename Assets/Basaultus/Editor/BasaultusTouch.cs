// Basaultus Pooltoy - touch signals for haptic gear (VRChat). Part of BasaultusBuilder.
//
//   An avatar can't make your controllers or a haptic vest buzz by itself. These receivers offer how deep another player presses into each part of him
//   (0 = not touched, 1 = all the way in) over OSC, as /avatar/parameters/Touch_Chest and so on. Point your haptics program (Giggletech, OscGoesBrrr,
//   bHaptics bridges, ...) at the names in TouchZones. Only your own game computes them, and nothing is synced.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Contact.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        // name (parameter Touch_<name>), bone, centre and size in model cm
        static readonly (string name, string bone, Vector3 at, float radius)[] TouchZones =
        {
            ("Head", "spine.005", new Vector3(0, 236, 22), 27), ("Chest", "spine.003", new Vector3(0, 186, 20), 36), ("Belly", "spine.001", new Vector3(0, 146, 8), 27), ("Back", "spine.003", new Vector3(0, 182, -22), 32),
            ("ArmL", "forearm.L", Vector3.zero, 30), ("ArmR", "forearm.L.001", Vector3.zero, 30), ("LegL", "thigh.L", new Vector3(38, 100, 12), 40), ("LegR", "thigh.R", new Vector3(-38, 100, 12), 40),
            ("Tail", "spine.010", Vector3.zero, 36),
        };

        static void BuildTouch(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            foreach (var z in TouchZones)
            {
                var b = FindDeep(root, z.bone); if (b == null) continue;
                if (proxies.TryGetValue(b, out var p)) b = p;
                var n = NewNode(Prefix + "Touch" + z.name, b, z.at == Vector3.zero ? b.position : ModelPoint(root, right, up, fwd, s, xs, z.at), root.rotation);
                var r = Undo.AddComponent<VRCContactReceiver>(n);
                r.shapeType = ContactBase.ShapeType.Sphere; r.radius = z.radius * 0.01f * s / Mathf.Max(n.transform.lossyScale.x, 1e-6f);
                r.receiverType = ContactReceiver.ReceiverType.Proximity; r.parameter = "Touch_" + z.name;
                r.allowSelf = false; r.allowOthers = true; r.localOnly = true; r.collisionTags = new List<string> { "Hand", "Finger", "Foot", "Head", "Torso" };
            }
        }

        static void TouchParameters(AnimatorController fx, List<VRCExpressionParameters.Parameter> list, Options o)
        {
            list.RemoveAll(p => TouchZones.Any(z => p.name == "Touch_" + z.name));
            if (!o.touchSignals) return;
            foreach (var z in TouchZones)
            {
                if (fx != null) Param(fx, "Touch_" + z.name, AnimatorControllerParameterType.Float);
                list.Add(new VRCExpressionParameters.Parameter { name = "Touch_" + z.name, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = 0f, saved = false, networkSynced = false });
            }
        }
    }
}
