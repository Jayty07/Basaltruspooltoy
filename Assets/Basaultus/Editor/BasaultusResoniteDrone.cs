// Basaultus pooltoy -> Resonite: the latex drone skin.
//
// Resonite has no custom shaders, so the spreading is made of its own materials: every piece of his skin wears three of them on top of each other. At the
// bottom the vinyl; above it plain light, and above that the latex, both cut out by the colour texture's alpha (how near the chest each hexagon is). One
// number moves both cutoffs, so the latex spreads over the vinyl from the chest outwards, hexagon by hexagon, behind an edge of light. When everything is
// covered the vinyl below turns to latex too, and the light lines come up. Switched off, it draws back. Everybody sees it, without mods.
// The horns turn black as it passes the head; their rings of light brighten with his voice. It can be heard, too: see ResoLatexSounds.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        partial class ResoMenu { public string droneLit, droneGlow, loud, hornMat; }

        const float LatexBegin = 1.05f, LatexEnd = -0.15f, LatexSpeed = 0.45f, LatexEdge = 0.05f;           // the cutoff runs from "nothing shows" to "all of it shows" in about 8 s

        static JObj RC(float r, float g, float b, string profile = "sRGB") => J("$type", "colorX", "value", J("r", r, "g", g, "b", b, "a", 1f, "profile", profile));
        static JObj RLight(float k) => RC(DroneOrangeLight.r * k, DroneOrangeLight.g * k, DroneOrangeLight.b * k, "Linear");

        static void ResoLatex(ResoMenu m, SkinnedMeshRenderer body)
        {
            var link = m.link; string skin = FirstMaterial(link, body != null ? m.find(body.gameObject.name) : null); if (skin == null) { RLog("latex skin: couldn't find the body material, skipped"); return; }
            string pbs = link.ResolveType("PBS_Specular"), tex = link.ResolveType("StaticTexture2D"), pick = link.ResolveType("BooleanReferenceDriver", "[FrooxEngine]FrooxEngine.IAssetProvider<[FrooxEngine]FrooxEngine.ITexture2D>");
            string pickF = link.ResolveType("BooleanValueDriver", "float"), smooth = link.ResolveType("SmoothValue", "float"), same = link.ResolveType("ValueEqualityDriver", "float"), sway = link.ResolveType("Panner1D"), field = link.ResolveType("ValueField", "colorX");
            if (new[] { pbs, tex, pick, pickF, smooth, same, sway, field }.Any(t => t == null)) { RLog("latex skin: a component type is missing, skipped"); return; }
            var vinyl = link.Component(skin); if (Get(vinyl, "members", "SpecularMap") == null) { RLog($"latex skin: his material is a {Str(vinyl, "componentType")} without the glossy coat. Click 'Build, send and set up in Resonite' for a fresh copy"); return; }

            string assets = link.AddSlot(m.sys, "Assets");
            void Give(string comp, string what, params object[] members) => link.Op(J("$type", "updateComponent", "data", J("id", comp, "members", J(members))), what);
            string T(string file, params object[] more) { string id = file != null ? link.Texture(assets, tex, Path.GetFullPath(file)) : null; if (id != null && more.Length > 0) Give(id, Path.GetFileName(file) + " settings", more); return id; }
            string color = T(LatexTex("BaseColor")), relief = T(LatexTex("Normal"), "IsNormalMap", RB(true)), coat = T(LatexTex("SpecularSmoothness")), light = T(DroneLightMap(true));
            if (new[] { color, relief, coat, light }.Any(t => t == null)) { RLog("latex skin: a texture is missing, skipped"); return; }

            // ---- how far it has spread
            string latex = m.latex = m.Bool("Latex skin", false), front = m.Float("Latex front", LatexBegin);
            string ease = link.AddComponent(m.state, smooth, J("TargetValue", RF(LatexBegin), "Speed", RF(LatexSpeed), "WriteBack", RB(false), "Value", Ref(front)), "latex spreads slowly");
            string goal = link.AddComponent(m.state, pickF, J("TargetField", Ref(link.MemberId(ease, "TargetValue")), "FalseValue", RF(LatexBegin), "TrueValue", RF(LatexEnd)), "latex: how far");
            m.Copy(latex, link.MemberId(goal, "State"), "latex on -> it spreads");
            string covered = m.Float("Latex covered", 0f), done = m.Bool("Latex complete", false);
            m.Gradient("float", front, covered, "latex covers him", (LatexEnd, RF(1f)), (-0.03f, RF(1f)), (0f, RF(0f)), (LatexBegin, RF(0f)));
            link.AddComponent(m.state, same, J("TargetValue", Ref(covered), "Reference", RF(1f), "Target", Ref(done), "UseApproximateComparison", RB(true)), "latex complete");

            // ---- the lights: on when he's covered, breathing
            string lights = m.Bool("Drone lights", true), lit = m.droneLit = m.Join("Drone lit", true, done, lights), breath = m.Float("Drone breath", 0f), power = m.Float("Drone power", -1f);
            link.AddComponent(m.state, sway, J("_target", Ref(breath), "_speed", RF(0.4f), "_repeat", RF(1f), "PingPong", RB(true)), "lights breathe");
            string pw = link.AddComponent(m.state, pickF, J("TargetField", Ref(power), "FalseValue", RF(-1f), "TrueValue", RF(0f)), "lights on or off");
            m.Copy(lit, link.MemberId(pw, "State"), "lit -> lights"); m.Copy("float", breath, link.MemberId(pw, "TrueValue"), "breath -> lights");
            string glow = m.droneGlow = link.MemberId(link.AddComponent(m.state, field, J("Value", RC(0f, 0f, 0f, "Linear")), "Drone glow"), "Value");
            m.Gradient("colorX", power, glow, "colour of the lights", (-1f, RC(0f, 0f, 0f, "Linear")), (-0.001f, RC(0f, 0f, 0f, "Linear")), (0f, RLight(0.75f)), (1f, RLight(1.05f)));

            // ---- the two layers over the vinyl
            JObj cut = J("$type", "enum", "value", "Cutout", "enumType", "[FrooxEngine]FrooxEngine.BlendMode"); JObj Order(int q) => J("$type", "int", "value", q);
            string edge = link.AddComponent(assets, pbs, J("AlbedoTexture", Ref(color), "AlbedoColor", RC(0f, 0f, 0f), "SpecularColor", RC(0f, 0f, 0f), "EmissiveColor", RLight(0.9f), "BlendMode", cut, "AlphaCutoff", RF(LatexBegin), "RenderQueue", Order(2451)), "the latex's glowing edge");
            string over = link.AddComponent(assets, pbs, J("AlbedoTexture", Ref(color), "AlbedoColor", RC(1f, 1f, 1f), "NormalMap", Ref(relief), "SpecularMap", Ref(coat), "EmissiveMap", Ref(light), "EmissiveColor", RC(0f, 0f, 0f, "Linear"), "BlendMode", cut, "AlphaCutoff", RF(LatexBegin), "RenderQueue", Order(2452)), "the latex on top");
            if (edge == null || over == null) { RLog("latex skin: couldn't make its materials, skipped"); return; }
            m.Copy("float", front, link.MemberId(over, "AlphaCutoff"), "latex front");
            m.Gradient("float", front, link.MemberId(edge, "AlphaCutoff"), "the edge runs ahead", (LatexEnd, RF(2f)), (LatexEnd + 0.009f, RF(2f)), (LatexEnd + 0.01f, RF(LatexEnd + 0.01f - LatexEdge)), (LatexBegin, RF(LatexBegin - LatexEdge)));
            int pieces = 0;
            void Walk(RNode n)
            {
                foreach (var c in n.comps.Where(c => c.type.EndsWith("SkinnedMeshRenderer")))
                    if (Get(link.Component(c.id), "members", "Materials", "elements") is List<object> l && l.Count > 0 && Str(l[0], "targetId") == skin)
                    { Give(c.id, "layers on " + n.name, "Materials", J("$type", "list", "elements", new List<object> { Ref(skin), Ref(edge), Ref(over) })); pieces++; }
                foreach (var k in n.children) Walk(k);
            }
            Walk(m.av);

            // ---- once he's covered, the vinyl below is latex as well (and stays so if a layer shouldn't show)
            foreach (var (member, id) in new[] { ("AlbedoTexture", color), ("NormalMap", relief), ("SpecularMap", coat), ("EmissiveMap", light) })
            {
                var f = Get(vinyl, "members", member); if (f == null) { RLog($"  latex skin: material has no {member}"); continue; }
                string now = Str(f, "targetId"); var d = J("TargetReference", Ref(Str(f, "id")), "TrueTarget", Ref(id)); if (!string.IsNullOrEmpty(now)) d.Set("FalseTarget", Ref(now));
                m.Copy(done, link.MemberId(link.AddComponent(m.state, pick, d, "covered: " + member), "State"), "covered -> " + member);
            }
            foreach (var mat in new[] { skin, over }) m.Copy("colorX", glow, link.MemberId(mat, "EmissiveColor"), "lights");

            // ---- horns: black as the latex passes the head, rings of light along them
            string horn = m.hornMat = FirstMaterial(link, m.find(Prefix + "HornsSpikes"));
            if (horn != null && Get(link.Component(horn), "members", "AlbedoColor") is object was && Str(was, "id") is string hornColor)
            {
                float N(string k) => Get(was, "value", k) is double v ? (float)v : 0f; var own = RC(N("r"), N("g"), N("b"), Str(Get(was, "value"), "profile") ?? "sRGB"); var black = RC(0.055f, 0.052f, 0.058f);
                m.Gradient("colorX", front, hornColor, "horns turn black", (LatexEnd, black), (0.46f, black), (0.62f, own), (LatexBegin, own));
                JObj clamp = J("$type", "enum", "value", "Clamp", "enumType", "[Renderite.Shared]Renderite.Shared.TextureWrapMode"); string rings = T(LatexTex("HornLight"), "WrapModeU", clamp, "WrapModeV", clamp);
                if (rings != null) Give(horn, "rings on the horns", "EmissiveMap", Ref(rings), "EmissiveColor", RC(0f, 0f, 0f, "Linear"));
            }
            ResoLatexSounds(m, front);
            m.Toggle(m.Item(m.drone, "Null Drone latex", ResoDark), latex, "toggle latex"); m.Toggle(m.Item(m.drone, "Lights", ResoOrange), lights, "drone lights");
            RLog($"latex skin: spreads over {pieces} pieces of skin, number '{DroneNumber(EditorPrefs.GetString(DroneNumberPref, "07"))}'");
        }

        // what it sounds like: the latex stretches for as long as it moves, and a hum rises while the lights come up (and falls as they go out). Two loops that
        // never stop; how far it has spread decides how loud they are, so everybody hears it without a mod
        static void ResoLatexSounds(ResoMenu m, string front)
        {
            var link = m.link; string playT = link.ResolveType("AudioClipPlayer"), outT = link.ResolveType("AudioOutput"), clipT = link.ResolveType("StaticAudioClip"), chest = m.find("spine.003")?.id;
            if (chest == null || playT == null || outT == null || clipT == null) { RLog("latex skin: without sounds (" + (chest == null ? "no chest bone" : "a component type is missing") + ")"); return; }
            string slot = m.Slot(chest, Prefix + "DroneSounds", Vector3.zero, Quaternion.identity, Vector3.one);
            string Loop(string file, float speed, string what)
            {
                string f = Root + "/Sounds/" + file, clip = File.Exists(f) ? link.Clip(slot, clipT, Path.GetFullPath(f)) : null; if (clip == null) { RLog("  latex skin: no " + file); return null; }
                string player = link.AddComponent(slot, playT, J("Clip", Ref(clip), "playback", J("$type", "playback", "play", true, "loop", true, "position", 0f, "speed", speed)), what);
                return link.AddComponent(slot, outT, J("Source", Ref(player), "Volume", RF(0f), "Spatialize", RB(true), "MinDistance", RF(1.5f), "MaxDistance", RF(14f),
                    "DistanceSpace", J("$type", "enum", "value", "Global", "enumType", "[FrooxEngine]FrooxEngine.AudioDistanceSpace")), what + ", for everyone");
            }
            string stretch = Loop("voice_loop.wav", 0.6f, "the latex stretches"), hum = Loop("drone_hum.wav", 1f, "the lights power up");
            if (stretch != null) m.Gradient("float", front, link.MemberId(stretch, "Volume"), "stretches while it moves", (-0.02f, RF(0f)), (0.03f, RF(0.5f)), (0.96f, RF(0.5f)), (1.04f, RF(0f)));
            if (hum == null) return;
            m.Gradient("float", front, link.MemberId(hum, "Volume"), "hums as the lights come up", (-0.11f, RF(0f)), (-0.045f, RF(0.6f)), (0f, RF(0f)));
            m.Gradient("float", front, link.MemberId(hum, "Pitch"), "and rises with them", (-0.07f, RF(1.15f)), (0.01f, RF(0.55f)));
        }

        // the rings on his horns: dim while he's quiet, bright as he talks. After the vinyl voice, whose meter hears how loud he is
        static void ResoHornRings(ResoMenu m)
        {
            var link = m.link; string target = m.hornMat != null ? link.MemberId(m.hornMat, "EmissiveColor") : null; if (target == null || m.droneGlow == null) return;
            string pickC = link.ResolveType("BooleanValueDriver", "colorX"); if (m.loud == null || pickC == null || m.droneLit == null) { m.Copy("colorX", m.droneGlow, target, "rings on the horns"); return; }
            string d = link.AddComponent(m.state, pickC, J("TargetField", Ref(target), "FalseValue", RC(0f, 0f, 0f, "Linear"), "TrueValue", RLight(0.3f)), "rings on the horns");
            m.Copy(m.droneLit, link.MemberId(d, "State"), "lit -> rings"); m.Gradient("colorX", m.loud, link.MemberId(d, "TrueValue"), "his voice lights the rings", (0f, RLight(0.3f)), (0.006f, RLight(0.3f)), (0.09f, RLight(2f)));
        }
    }
}
