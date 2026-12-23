// Basaultus pooltoy - the wet vinyl and latex shine in Resonite.
//
// Resonite has no custom shaders, so the Resonite Unity SDK converts materials by their settings. The vinyl shader has none it knows,
// and arrives as a matte PBS_Metallic. "Build for Resonite" therefore gives every vinyl part a copy of its material on Unity's
// "Standard (Specular setup)", which the SDK turns into PBS_Specular: same colours, textures and seams, a glossy coat (specular colour,
// smoothness in its alpha), and shading in the creases (occlusion). Metal parts reflect in their own colour. VRChat keeps the vinyl
// shader: the normal build puts the original materials back.
// In Resonite: Basaultus > Shine > Soft / Vinyl / Latex / Mirror drives the coat of all vinyl parts at once.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const string VinylShaderName = "Basaultus/Pooltoy Vinyl Squish";
        static readonly string[] MetalMaterials = { "BAS_RestraintLock", "BAS_PortalSteel", "BAS_PlateSteel", "BAS_BladeSteel", "BAS_BladeEdge", "BAS_RobotJoint", "BAS_DroneFitting", "BAS_PinSteel" };

        // the coat, as an sRGB grey (how much it reflects) and a smoothness (how sharp the reflection is)
        static readonly (string label, float grey, float gloss)[] ShineLevels =
        {
            ("Soft vinyl", 0.20f, 0.70f), ("Vinyl", 0.235f, 0.88f), ("Latex", 0.33f, 0.93f), ("Mirror", 0.48f, 0.985f),          // Vinyl = real PVC: 4.4 % head on
        };
        const int ShineDefault = 1;

        static int SwapToResoniteMaterials(Transform avatar)
        {
            var glossy = Shader.Find("Standard (Specular setup)");
            if (glossy == null) { Debug.LogWarning("[Basaultus] Shader 'Standard (Specular setup)' not found: the vinyl will look matte in Resonite."); return 0; }
            var done = new Dictionary<Material, Material>();
            Texture2D ao = null, relief = null;
            Material Convert(Material src)
            {
                if (src == null || src.shader == null || src.shader.name != VinylShaderName) return src;
                if (done.TryGetValue(src, out var m)) return m;
                string path = Folder("Generated") + "/Resonite_" + src.name + ".mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(glossy); AssetDatabase.CreateAsset(m, path); }
                m.shader = glossy;
                var c = src.GetColor("_Color");
                m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
                m.mainTextureScale = src.mainTextureScale; m.mainTextureOffset = src.mainTextureOffset;
                bool isBody = src.GetTexture("_MaskMap") != null;                 // only the body has a mask, and so creases to shade
                if (isBody && relief == null) relief = Tex2D(Root + "/Textures/Basaultus_NormalResonite.png", false, true);      // welds and folds in one map
                var bump = isBody && relief != null ? relief : src.GetTexture("_BumpMap");
                m.SetTexture("_BumpMap", bump);
                m.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
                if (bump != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                if (isBody && ao == null) ao = Tex2D(Root + "/Textures/Basaultus_Occlusion.png", false, false);
                m.SetTexture("_OcclusionMap", isBody ? ao : null);
                if (MetalMaterials.Contains(src.name))
                {
                    // part metal, part paint: still readable in worlds with nothing to reflect
                    m.SetColor("_Color", new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 1f));
                    m.SetColor("_SpecColor", new Color(Mathf.Max(0.3f, c.r * 0.85f), Mathf.Max(0.3f, c.g * 0.85f), Mathf.Max(0.3f, c.b * 0.85f), 1f));   // dark steel still glints
                    m.SetFloat("_Glossiness", 0.88f);
                }
                else
                {
                    float g = ShineLevels[ShineDefault].grey;
                    m.SetColor("_Color", c);
                    m.SetColor("_SpecColor", new Color(g, g, g, 1f));
                    m.SetFloat("_Glossiness", ShineLevels[ShineDefault].gloss);
                }
                EditorUtility.SetDirty(m);
                return done[src] = m;
            }
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var swapped = mats.Select(Convert).ToArray();
                if (mats.SequenceEqual(swapped)) continue;
                Undo.RecordObject(r, "Resonite materials");
                r.sharedMaterials = swapped;
            }
            AssetDatabase.SaveAssets();
            Step($"Resonite shine: {done.Count} glossy materials");
            return done.Count;
        }

        // Basaultus > Shine: one colour value (grey + smoothness) drives the coat of every vinyl material
        static void ResoShine(ResoMenu m)
        {
            var link = m.link;
            string vf = link.ResolveType("ValueField", "colorX"), set = link.ResolveType("ButtonValueSet", "colorX"), copy = link.ResolveType("ValueCopy", "colorX");
            if (vf == null || set == null || copy == null) return;
            var (_, grey, gloss) = ShineLevels[ShineDefault];
            JObj Coat(float g, float a) => J("$type", "colorX", "value", J("r", g, "g", g, "b", g, "a", a, "profile", "sRGB"));

            // every material on the avatar that still has the build's vinyl coat (the metals have another one)
            var ids = new HashSet<string>();
            void Walk(RNode n)
            {
                foreach (var c in n.comps.Where(c => c.type.EndsWith("MeshRenderer")))
                    if (Get(link.Component(c.id), "members", "Materials", "elements") is List<object> l)
                        foreach (var e in l) if (Str(e, "targetId") is string id) ids.Add(id);
                foreach (var k in n.children) Walk(k);
            }
            Walk(m.av);
            var coats = new List<string>();
            int others = 0;
            foreach (var id in ids)
            {
                var comp = link.Component(id);
                var spec = Get(comp, "members", "SpecularColor");
                if (spec == null) { others++; continue; }
                float N(string k) => Get(spec, "value", k) is double d ? (float)d : -1f;
                bool vinyl = ShineLevels.Any(x => Mathf.Abs(N("r") - x.grey) < 0.01f && Mathf.Abs(N("a") - x.gloss) < 0.005f);
                if (vinyl && Str(spec, "id") is string f) coats.Add(f);
            }
            if (coats.Count == 0) { RLog($"shine menu skipped: none of the {ids.Count} materials has the glossy coat (sent before this version? Build and send him again)"); return; }

            string field = link.MemberId(link.AddComponent(m.state, vf, J("Value", Coat(grey, gloss)), "Shine value"), "Value");
            if (field == null) return;
            foreach (var c in coats) link.AddComponent(m.state, copy, J("Source", Ref(field), "Target", Ref(c)), "shine drives a coat");
            string menu = m.Submenu(m.menu, "Shine", ResoOrange);
            for (int i = 0; i < ShineLevels.Length; i++)
            {
                var (label, g, a) = ShineLevels[i];
                string it = m.Item(menu, label, Color.Lerp(ResoGrey, ResoOrange, i / (ShineLevels.Length - 1f)));
                link.AddComponent(it, set, J("TargetValue", Ref(field), "SetValue", Coat(g, a)), "shine " + label);
            }
            RLog($"shine menu: {coats.Count} coats driven, {others} other materials left alone");
        }
    }
}
