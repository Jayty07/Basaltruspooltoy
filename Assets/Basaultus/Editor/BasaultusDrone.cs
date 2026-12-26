// Basaultus pooltoy - the latex drone skin (VRChat side; Resonite's is in BasaultusResoniteDrone.cs).
//
// Drone > Null Drone Latex:  black latex with satin hexagon panels, flat glued seams and lines of light: a grin and eyes on the face, the chevron on the
//                            chest, seams on arms, legs and tail, an emblem and his number. It doesn't just switch on: it spreads over the vinyl from
//                            the chest outwards, hexagon by hexagon, then the lights come up. Switched off, it draws back the same way.
//                            The horns turn black with rings of light that climb as he talks.
// Drone > Lights:            the light lines on or off. While he's AFK they're dim.
//
// Textures:  Latex_BaseColor (alpha = how near the chest, one value per hexagon), Latex_Mask, Latex_Normal, Latex_Glow (distance to the nearest line of light).
//            Painted by tools/drone_skin. The number is written into the light map here, with the drone's own lettering, whenever it changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDKBase;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        public const string DroneNumberPref = "Basaultus.DroneNumber";
        public const int DroneNumberLength = 4;
        const string P_DroneLights = "BAS_DroneLights";                 // synced + saved, on by default
        const float ConvertSeconds = 9f, LightsUpSeconds = 1.6f, RevertSeconds = 4f;
        const float DroneStandby = 0.2f;                                // his lights while he's AFK
        static readonly Color DroneOrangeLight = new Color(1.9f, 0.42f, 0.03f, 1f);               // linear, brighter than white so it blooms
        const float LightRange = 1.6f;                                  // the light map stores distances up to this far (model cm) either side of a line's edge

        static string LatexTex(string n) => Root + "/Textures/Basaultus_Latex_" + n + ".png";

        // what may stand on him: up to four of the letters he has, big ones
        public static string DroneNumber(string s) =>
            new string((s ?? "").ToUpperInvariant().Where(c => DroneLetters.ContainsKey(c)).Take(DroneNumberLength).ToArray()).Trim();

        static void DroneImports()
        {
            Tex(LatexTex("BaseColor"), true, false); Tex(LatexTex("Mask"), false, false); Tex(LatexTex("Normal"), false, true);
            Tex(LatexTex("MetallicSmoothness"), false, false); Tex(LatexTex("SpecularSmoothness"), true, false);
            Tex(LatexTex("Horns"), true, false, true); Tex(LatexTex("HornGlow"), false, false, true); Tex(LatexTex("HornLight"), true, false, true);
            GreyTex(LatexTex("Glow")); GreyTex(LatexTex("HornGlow"));
        }

        // one channel is enough for a light map: a quarter of the memory
        static void GreyTex(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) return;
            ti.sRGBTexture = false; ti.maxTextureSize = 4096; ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.anisoLevel = 4;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.BC4 });
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------------------------------------ the number
        // distance inside the letters (cm, + = inside) at a place on the sticker: x to the reader's right, y up, from the middle of the word
        static float LetterField(string text, float x, float y, float height)
        {
            const float hw = 0.56f, adv = 4f + 2f * hw + 0.75f; float k = (6f + 2f * hw) / height, X = x * k + (text.Length * adv - 0.75f) / 2f - hw, Y = y * k + 3f, d = 1e9f;
            for (int i = 0; i < text.Length; i++)
                foreach (var (ax, ay, bx, by) in LetterStrokes(text[i]))
                {
                    float px = X - i * adv - ax, py = Y - ay, vx = bx - ax, vy = by - ay, u = Mathf.Clamp01((px * vx + py * vy) / Mathf.Max(vx * vx + vy * vy, 1e-9f));
                    px -= u * vx; py -= u * vy; d = Mathf.Min(d, Mathf.Sqrt(px * px + py * py));
                }
            return (hw - d) / k;
        }

        static readonly Dictionary<char, (float, float, float, float)[]> letterStrokes = new Dictionary<char, (float, float, float, float)[]>();
        static (float ax, float ay, float bx, float by)[] LetterStrokes(char c)
        {
            if (letterStrokes.TryGetValue(c, out var known)) return known;
            var l = new List<(float, float, float, float)>(); float N(string t) => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
            if (DroneLetters.TryGetValue(c, out var text))
                foreach (var stroke in text.Split(';'))
                {
                    var p = stroke.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Contains(',') ? (N(t.Split(',')[0]), N(t.Split(',')[1])) : (t[0] - '0', (float)(t[1] - '0'))).ToArray();
                    for (int i = 0; i + 1 < p.Length; i++) l.Add((p[i].Item1, p[i].Item2, p[i + 1].Item1, p[i + 1].Item2));
                }
            return letterStrokes[c] = l.ToArray();
        }

        // how tall the letters can be so that the whole number fits its place
        static float LetterHeight(string text, NumberPlace p) =>
            Mathf.Min(p.letter, 2f * (p.halfWidth - 1.3f) * (6f + 1.12f) / Mathf.Max(text.Length * 5.87f - 0.75f, 0.1f));

        // the light map with his number in it. plain = as light instead of distances, for Resonite's own material. Only made anew when something changed
        static string DroneLightMap(bool plain)
        {
            string number = DroneNumber(EditorPrefs.GetString(DroneNumberPref, "07")), src = LatexTex("Glow"), path = Folder("Generated") + (plain ? "/Basaultus_Latex_Light.png" : "/Basaultus_Latex_Glow.png");
            if (!File.Exists(src)) { Debug.LogWarning("[Basaultus] Missing texture " + src); return null; }
            var bytes = File.ReadAllBytes(src); uint sum = 2166136261; foreach (var b in bytes) sum = (sum ^ b) * 16777619;
            string stamp = $"drone 1|{number}|{sum:x8}"; var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.userData == stamp && File.Exists(path)) return path;
            Step($"drone light map, number '{number}'" + (plain ? " (Resonite)" : ""));
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            if (!t.LoadImage(bytes)) { UnityEngine.Object.DestroyImmediate(t); return src; }
            int w = t.width, h = t.height; var px = t.GetPixels32(); UnityEngine.Object.DestroyImmediate(t);
            if (w == 4096 && h == 4096 && number.Length > 0) foreach (var p in NumberPlaces) WriteNumber(px, w, h, p, number);
            // a line of light with soft edges and a faint glow round it, stored like a colour
            var light = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                float d = (i / 255f - 0.5f) * 2f * LightRange, l = Mathf.Max(Mathf.Clamp01(d / 0.25f + 0.5f), i == 0 ? 0f : 0.09f * Mathf.Exp(-Mathf.Max(-d, 0f) / 0.8f));
                light[i] = (byte)Mathf.RoundToInt(255f * Mathf.Pow(l, 1f / 2.2f));
            }
            for (int i = 0; i < px.Length; i++) { byte v = plain ? light[px[i].r] : px[i].r; px[i] = new Color32(v, v, v, 255); }
            var o = new Texture2D(w, h, TextureFormat.RGB24, false, true); o.SetPixels32(px); File.WriteAllBytes(path, o.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti != null) ti.userData = stamp;
            if (plain) Tex(path, true, false); else GreyTex(path);                  // both save the importer's settings
            return path;
        }

        static void WriteNumber(Color32[] px, int w, int h, NumberPlace p, string number)
        {
            float tall = LetterHeight(number, p);
            for (int y = Mathf.Max(p.y0, 0); y < Mathf.Min(p.y1, h); y++)
                for (int x = Mathf.Max(p.x0, 0); x < Mathf.Min(p.x1, w); x++)
                {
                    float X = (x - p.cx) / 100f, Y = (y - p.cy) / 100f, a = 0f, b = 0f, xp = 1f; int k = 0;
                    for (int i = 0; i < 5; i++, xp *= X) { float yq = 1f; for (int j = 0; j < 5 - i; j++, yq *= Y, k++) { a += p.a[k] * xp * yq; b += p.b[k] * xp * yq; } }
                    if (Mathf.Abs(a) > p.halfWidth || Mathf.Abs(b) > p.halfHeight) continue;
                    int at = (h - 1 - y) * w + x; byte v = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(0.5f + LetterField(number, a, b, tall) / (2f * LightRange)));      // Unity counts rows from the bottom
                    if (v > px[at].r) px[at].r = v;
                }
        }

        // ------------------------------------------------------------------------------------------------ materials
        static Material LatexCopy(string name, Material vinyl)
        {
            string path = Folder("Generated") + "/" + name + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(vinyl); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = vinyl.shader; mat.CopyPropertiesFromMaterial(vinyl);
            // the vinyl it spreads over
            mat.SetTexture("_VinylTex", vinyl.GetTexture("_MainTex")); mat.SetTexture("_VinylMask", vinyl.GetTexture("_MaskMap")); mat.SetTexture("_VinylBump", vinyl.GetTexture("_BumpMap"));
            mat.SetColor("_VinylTint", vinyl.GetColor("_Color")); mat.SetFloat("_VinylSmoothness", vinyl.GetFloat("_Smoothness"));
            // wet black latex: tight, so no folds next to the seams
            mat.SetColor("_Color", Color.white); mat.SetTexture("_WrinkleMap", null); mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_SeamDarken", 0f);
            mat.SetFloat("_Clearcoat", 0.6f); mat.SetFloat("_ClearcoatSmoothness", 0.96f); mat.SetFloat("_SpecStrength", 1.25f);
            mat.SetFloat("_Drone", 1f); mat.EnableKeyword("_DRONE"); mat.SetColor("_GlowColor", DroneOrangeLight);
            foreach (var one in new[] { "_Spread", "_Glow", "_GlowOn" }) mat.SetFloat(one, 1f); mat.SetFloat("_GlowVoice", 0f);
            return mat;
        }

        static Material BuildLatexMaterial(Material vinyl)
        {
            if (AssetImporter.GetAtPath(LatexTex("HornGlow")) is TextureImporter known && known.wrapMode != TextureWrapMode.Clamp) { Step("drone textures (first time)"); DroneImports(); }
            var mat = LatexCopy("Basaultus_Latex", vinyl);
            mat.SetTexture("_MainTex", Tex2D(LatexTex("BaseColor"), true, false)); mat.SetTexture("_MaskMap", Tex2D(LatexTex("Mask"), false, false));
            mat.SetTexture("_BumpMap", Tex2D(LatexTex("Normal"), false, true)); mat.SetFloat("_BumpScale", 1f);
            string lines = DroneLightMap(false); if (lines != null) mat.SetTexture("_GlowMap", AssetDatabase.LoadAssetAtPath<Texture2D>(lines));
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        // the horns: black, with rings of light. Their texture runs along the horn, base to tip
        static Material HornLatex(Material horn)
        {
            var mat = LatexCopy("Basaultus_LatexHorns", horn);
            mat.SetTexture("_MainTex", Tex2D(LatexTex("Horns"), true, false)); mat.SetTexture("_GlowMap", Tex2D(LatexTex("HornGlow"), false, false));
            mat.SetFloat("_Smoothness", 0.965f); mat.SetFloat("_GlowMeter", 1f);
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------------------------------------ animator
        static void BuildSkinLayer(AnimatorController fx, Transform root, SkinnedMeshRenderer body, Material vinyl, Material latex, GameObject eyeView, SkinnedMeshRenderer horns, SkinnedMeshRenderer handles, AudioSource audio)
        {
            Step("FX: latex drone");
            Param(fx, P_Latex, AnimatorControllerParameterType.Bool);
            string Path(Transform t) => AnimationUtility.CalculateTransformPath(t, root);
            var wears = new List<(string path, int slot, Material vinyl, Material latex)>();
            for (int i = 0; i < Mathf.Max(1, body.sharedMaterials.Length); i++) wears.Add((Path(body.transform), i, vinyl, latex));
            var lit = new List<string> { Path(body.transform) };                    // whose light lines there are
            if (horns != null && horns.sharedMaterial != null && horns.sharedMaterial.HasProperty("_Drone")) { wears.Add((Path(horns.transform), 0, horns.sharedMaterial, HornLatex(horns.sharedMaterial))); lit.Add(Path(horns.transform)); }
            if (handles != null && handles.sharedMaterial != null) wears.Add((Path(handles.transform), 0, handles.sharedMaterial, SolidVinyl("BAS_HandleLatex", new Color(0.2f, 0.2f, 0.215f), 0.9f)));
            var head = eyeView != null ? eyeView.transform.Find(Prefix + "EyeViewHead") : null;
            var headSmr = head != null ? head.GetComponent<SkinnedMeshRenderer>() : null;
            if (headSmr != null && headSmr.sharedMaterial != null)
            {
                string hp = AssetDatabase.GetAssetPath(headSmr.sharedMaterial), lp = hp.Replace(".mat", "Latex.mat");
                var hl = AssetDatabase.LoadAssetAtPath<Material>(lp);
                if (hl == null) { hl = new Material(headSmr.sharedMaterial); AssetDatabase.CreateAsset(hl, lp); }
                hl.CopyPropertiesFromMaterial(headSmr.sharedMaterial); hl.SetTexture("_MainTex", latex.GetTexture("_MainTex")); EditorUtility.SetDirty(hl);
                wears.Add((Path(head), 0, headSmr.sharedMaterial, hl));
            }

            // one clip: who wears what, how far the latex has spread, how bright the lights are
            AnimationClip Skin(string name, bool isLatex, float seconds, AnimationCurve spread, AnimationCurve glow)
            {
                var clip = ObjClip(name, wears.Select(x => (x.path, typeof(SkinnedMeshRenderer), $"m_Materials.Array.data[{x.slot}]", (UnityEngine.Object)(isLatex ? x.latex : x.vinyl))).ToArray());
                foreach (var p in lit)
                {
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(p, typeof(SkinnedMeshRenderer), "material._Spread"), spread);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(p, typeof(SkinnedMeshRenderer), "material._Glow"), glow);
                }
                EditorUtility.SetDirty(clip); return clip;
            }
            AnimationCurve Still(float v) => AnimationCurve.Constant(0f, 1f / 60f, v);
            AnimationCurve Line(params (float t, float v)[] k)
            {
                var c = new AnimationCurve();
                for (int i = 0; i < k.Length; i++)
                {
                    float In = i > 0 ? (k[i].v - k[i - 1].v) / (k[i].t - k[i - 1].t) : 0f, Out = i + 1 < k.Length ? (k[i + 1].v - k[i].v) / (k[i + 1].t - k[i].t) : 0f;
                    c.AddKey(new Keyframe(k[i].t, k[i].v, In, Out));
                }
                return c;
            }
            float whole = ConvertSeconds + LightsUpSeconds;
            var onVinyl = Skin("BAS_Skin_Vinyl", false, 0f, Still(0f), Still(0f)); var onLatex = Skin("BAS_Skin_Latex", true, 0f, Still(1f), Still(1f));
            var spreads = Skin("BAS_Skin_Converting", true, whole, Line((0f, 0f), (ConvertSeconds, 1f), (whole, 1f)), Line((0f, 0f), (ConvertSeconds, 0f), (whole, 1f)));
            var recedes = Skin("BAS_Skin_Reverting", true, RevertSeconds + 0.5f, Line((0f, 1f), (0.5f, 1f), (RevertSeconds + 0.5f, 0f)), Line((0f, 1f), (0.4f, 0f), (RevertSeconds + 0.5f, 0f)));

            var sm = NewLayer(fx, "BAS Skin");
            var sStart = St(sm, "Just arrived", onVinyl, 40, 0); var sV = St(sm, "Vinyl", onVinyl, 300, 0); var sC = St(sm, "Converting", spreads, 300, 120);
            var sL = St(sm, "Null Drone Latex", onLatex, 560, 60); var sR = St(sm, "Reverting", recedes, 560, 180);
            sm.defaultState = sStart;
            // already a drone when he loads in: no show. (Clips are 1/60 s long, exit times count in clip lengths)
            Tr(sStart, sL).AddCondition(AnimatorConditionMode.If, 0f, P_Latex); Tr(sStart, sV, 2f * 60f);
            Tr(sV, sC).AddCondition(AnimatorConditionMode.If, 0f, P_Latex); Tr(sC, sL, 1f);                     // once it has begun it runs to the end
            Tr(sL, sR).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Latex); Tr(sR, sV, 1f);
            if (audio != null)
            {
                var stretch = Sounds("voice_creak"); var chime = Sounds("visor_chime"); var hiss = Sounds("valve_hiss");
                if (stretch.Length > 0) PlayAudio(sC, audio, root, stretch, new Vector2(0.55f, 0.7f), new Vector2(0.55f, 0.65f), VRC_AnimatorPlayAudio.Order.Random);
                if (chime.Length > 0) { var up = St(sm, "Online", onLatex, 560, -60); Drop(sC, sL); Tr(sC, up, 1f); Tr(up, sL, 60f); Tr(up, sR).AddCondition(AnimatorConditionMode.IfNot, 0f, P_Latex); PlayAudio(up, audio, root, chime, new Vector2(0.7f, 0.7f), new Vector2(0.8f, 0.8f), VRC_AnimatorPlayAudio.Order.Random); }
                if (hiss.Length > 0) PlayAudio(sR, audio, root, hiss, new Vector2(0.4f, 0.4f), new Vector2(0.8f, 0.8f), VRC_AnimatorPlayAudio.Order.Random);
            }

            // ---- the switch, and dim while he's away
            Param(fx, P_DroneLights, AnimatorControllerParameterType.Bool); Param(fx, "AFK", AnimatorControllerParameterType.Bool); Param(fx, "Voice", AnimatorControllerParameterType.Float);
            AnimationClip Lights(string n, float v) => Clip("BAS_Drone_Lights_" + n, lit.Select(p => (p, typeof(SkinnedMeshRenderer), "material._GlowOn", v)).ToArray());
            var ls = NewLayer(fx, "BAS Drone Lights");
            var lOff = St(ls, "Off", Lights("Off", 0f), 300, 0); var lOn = St(ls, "On", Lights("On", 1f), 300, 120); var lAway = St(ls, "Standby (AFK)", Lights("Standby", DroneStandby), 560, 120);
            ls.defaultState = lOff;
            void Go(AnimatorState a, AnimatorState b, float blend, params (AnimatorConditionMode mode, string param)[] when) { var t = Tr(a, b); t.duration = blend; foreach (var (mode, param) in when) t.AddCondition(mode, 0f, param); }
            const AnimatorConditionMode If = AnimatorConditionMode.If, Not = AnimatorConditionMode.IfNot;
            Go(lOff, lOn, 0.4f, (If, P_DroneLights), (Not, "AFK")); Go(lOff, lAway, 0.4f, (If, P_DroneLights), (If, "AFK"));
            Go(lOn, lOff, 0.4f, (Not, P_DroneLights)); Go(lOn, lAway, 2f, (If, "AFK")); Go(lAway, lOff, 0.4f, (Not, P_DroneLights)); Go(lAway, lOn, 0.4f, (Not, "AFK"));

            // ---- his voice lights them up, and climbs the rings on the horns
            AnimationClip Loud(float v) => Clip("BAS_Drone_Voice_" + v, lit.Select(p => (p, typeof(SkinnedMeshRenderer), "material._GlowVoice", v)).ToArray());
            var vs = NewLayer(fx, "BAS Drone Voice"); vs.defaultState = St(vs, "Voice", Tree1D(fx, "BAS Drone Voice", "Voice", Loud(0f), Loud(1f)), 300, 0);
        }

        static void Drop(AnimatorState from, AnimatorState to) { foreach (var t in from.transitions.Where(t => t.destinationState == to).ToArray()) from.RemoveTransition(t); }
    }
}
