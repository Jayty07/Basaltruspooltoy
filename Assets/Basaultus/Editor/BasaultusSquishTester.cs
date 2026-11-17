// Basaultus Pooltoy - editor-only touch-squish tester.
// In VRChat the client writes Material Contact data (nearby hands, fingers...) into the Pooltoy Vinyl shader. None of that
// exists in the Unity editor, so this feeds the same arrays from test spheres and the pump tester's test hand: drag one into
// the body in the Scene view (Edit or Play mode) to see the dents. Nothing here ends up in the uploaded avatar.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    [InitializeOnLoad]
    public static class BasaultusSquishTester
    {
        const string SphereName = "BAS_SquishTester";
        static readonly int TransformsO = Shader.PropertyToID("_VRChatContact_Transforms_BasSqChest");
        static readonly int DataO = Shader.PropertyToID("_VRChatContact_Data_BasSqChest");
        static readonly List<Transform> spheres = new List<Transform>();
        static readonly List<Renderer> bodies = new List<Renderer>();
        static bool dirty = true, wasActive;
        static MaterialPropertyBlock mpb;

        static BasaultusSquishTester()
        {
            EditorApplication.update += Tick;
            EditorApplication.hierarchyChanged += () => dirty = true;
            EditorApplication.playModeStateChanged += _ => dirty = true;
        }

        static void Refresh()
        {
            dirty = false;
            spheres.Clear(); bodies.Clear();
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>())
                if (t.name.StartsWith(SphereName) || t.name.StartsWith(BasaultusPumpTester.HandName)) spheres.Add(t);
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
                if (r.sharedMaterials.Any(m => m != null && m.shader != null && m.shader.name == "Basaultus/Pooltoy Vinyl Squish"
                                               && m.HasProperty("_Squish") && m.GetFloat("_Squish") > 0.5f))
                    bodies.Add(r);
        }

        static void Tick()
        {
            if (dirty) Refresh();
            spheres.RemoveAll(t => t == null);
            var active = spheres.Where(t => t.gameObject.activeInHierarchy).Take(8).ToList();
            if (active.Count == 0)
            {
                if (wasActive)
                {
                    foreach (var r in bodies) if (r != null) r.SetPropertyBlock(null);
                    wasActive = false;
                    SceneView.RepaintAll();
                }
                return;
            }
            wasActive = true;
            // same layout VRChat uses: [0..7] = contact shape matrices (scale = radius), [8].y = contact count (int bits)
            var mats = new Matrix4x4[9];
            var data = new Vector4[9];
            for (int i = 0; i < active.Count; i++)
            {
                var t = active[i];
                float radius = 0.5f * Mathf.Max(Mathf.Abs(t.lossyScale.x), 1e-4f);      // a Unity sphere primitive has radius 0.5
                mats[i] = Matrix4x4.TRS(t.position, t.rotation, Vector3.one * radius);
                data[i] = new Vector4(0f, 1f, 0f, 0f);
            }
            data[8] = new Vector4(0f, BitConverter.ToSingle(BitConverter.GetBytes(active.Count), 0), 0f, 0f);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in bodies)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetMatrixArray(TransformsO, mats);
                mpb.SetVectorArray(DataO, data);
                r.SetPropertyBlock(mpb);
            }
            SceneView.RepaintAll();
        }

        public static void AddSphere(VRCAvatarDescriptor avatar)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = SphereName;
            go.tag = "EditorOnly";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.12f;                          // 6 cm radius, about a hand contact
            var root = avatar != null ? avatar.transform : null;
            go.transform.position = root != null ? root.position + root.up * 1.0f + root.right * 0.8f + root.forward * 0.15f : Vector3.zero;
            Undo.RegisterCreatedObjectUndo(go, "Squish test sphere");
            Selection.activeGameObject = go;
            dirty = true;
        }

        public static void RemoveSpheres()
        {
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>().Where(x => x.name.StartsWith(SphereName)).ToArray())
                Undo.DestroyObjectImmediate(t.gameObject);
            dirty = true;
        }
    }
}
