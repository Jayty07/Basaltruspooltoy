// Basaultus pooltoy - limb portals: with a limb's portal on, the limb past the cut is gone and a smooth, polished steel cap closes
// it: a rolled rim just above each knee, elbow or shoulder, rounded over like the balloon it holds, with a lock printed in the middle.
// The caps are modelled in Blender (Blender/mech.py -> Model/Basaultus_Limbs.bytes). One menu toggle per limb (Restraints > Portals).
//
// VRChat: every vertex of the body (and of the horns / spikes mesh) carries its signed distance past each limb's cut plane,
//         baked into UV2 (arms) and UV3 (legs) in the rest pose; the vinyl shader discards whatever lies past an active cut,
//         per pixel, so the cut is a clean plane that follows the limb, inflated or not.
// Resonite: the same rings; "Build for Resonite" splits the limbs off at the cuts into renderers of their own (SplitPastCuts), and
// the toggle switches those off.
// The caps ride the visible upper arm / thigh and never change size: with one on, the vinyl next to it is held at the cap's size and
// balloons out from its rim ("Cinch..." shapes, the inflation and the flat shape taken back near the cap).
// Cut planes and outlines measured on the model: Blender/cuts.py -> BasaultusPortalData.cs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        static List<SkinnedMeshRenderer> portalRings;                         // this build's boots and gloves (they inflate with the body)
        static string PortalParam(string limb) => "BAS_Portal" + limb;           // BAS_PortalArmL ...
        static string PortalLabel(string limb) => (limb.EndsWith("L") ? "Left " : "Right ") +
            (limb.StartsWith("Shoulder") ? "Shoulder" : limb.StartsWith("Arm") ? "Elbow" : "Knee");

        static List<(string limb, SkinnedMeshRenderer smr)> BuildLimbPortals(Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            var list = new List<(string, SkinnedMeshRenderer)>();
            var pieces = LoadPieces("Basaultus_Limbs.bytes", "the limb caps and sword limbs");
            var plate = SolidVinyl("BAS_PlateSteel", new Color(0.74f, 0.75f, 0.79f), 0.95f);
            plate.SetTexture("_MainTex", Tex2D(Root + "/Textures/Basaultus_PlateLock.png", true, false));          // white = bare metal, the lock is printed on
            EditorUtility.SetDirty(plate);
            foreach (var p in LimbPortals)
            {
                var orig = FindDeep(root, p.bone);
                if (orig == null || !pieces.TryGetValue("Cap" + p.name, out var pc)) { Debug.LogWarning("[Basaultus] Limb portal: bone " + p.bone + " or its cap not found"); continue; }
                var bone = proxies.TryGetValue(orig, out var px) ? px : orig;
                var smr = BuildRestraintPiece(root, pc, "Portal" + p.name, new[] { bone }, new[] { plate },
                                              m => ModelPoint(root, right, up, fwd, s, xs, m), m => ModelDir(right, up, fwd, xs, m), s);     // hidden until its toggle shows it
                smr.localBounds = new Bounds(Vector3.zero, Vector3.one * (p.radius * 0.03f * s / Mathf.Max(bone.lossyScale.x, 1e-6f)));
                list.Add((p.name, smr));
            }
            Step($"limb portals: {list.Count} caps");
            return list;
        }

        // signed distance (m, rest pose) past each limb's cut into UV2 (elbows L, R), UV3 (knees L, R), UV4 (shoulders L, R); -1 off the limb
        static void BakePortalUVs(SkinnedMeshRenderer smr, Transform root, Dictionary<Transform, Transform> proxies, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            if (smr == null || smr.sharedMesh == null) return;
            var mesh = smr.sharedMesh;
            var bw = mesh.boneWeights;
            if (bw == null || bw.Length != mesh.vertexCount) return;
            var verts = mesh.vertices; var bones = smr.bones; var l2w = smr.transform.localToWorldMatrix;
            int nl = LimbPortals.Length;
            var cut = new Vector3[nl]; var nrm = new Vector3[nl]; var member = new bool[nl][];
            for (int k = 0; k < nl; k++)
            {
                var p = LimbPortals[k];
                var orig = FindDeep(root, p.bone);
                var vis = orig != null && proxies.TryGetValue(orig, out var px) ? px : orig;
                cut[k] = ModelPoint(root, right, up, fwd, s, xs, p.centre); nrm[k] = ModelDir(right, up, fwd, xs, p.normal);
                member[k] = bones.Select(bn => bn != null && vis != null && (bn == vis || bn.IsChildOf(vis) || (orig != null && (bn == orig || bn.IsChildOf(orig))))).ToArray();
            }
            float Wt(BoneWeight b, bool[] m) =>
                (b.boneIndex0 < m.Length && m[b.boneIndex0] ? b.weight0 : 0f) + (b.boneIndex1 < m.Length && m[b.boneIndex1] ? b.weight1 : 0f) +
                (b.boneIndex2 < m.Length && m[b.boneIndex2] ? b.weight2 : 0f) + (b.boneIndex3 < m.Length && m[b.boneIndex3] ? b.weight3 : 0f);
            var uv2 = new List<Vector2>(verts.Length); var uv3 = new List<Vector2>(verts.Length); var uv4 = new List<Vector2>(verts.Length);
            var d = new float[nl];
            int past = 0;
            for (int v = 0; v < verts.Length; v++)
            {
                var w = l2w.MultiplyPoint3x4(verts[v]);
                for (int k = 0; k < nl; k++)
                {
                    // past the plane and on the limb. How far it belongs to the limb runs out smoothly, so the edge is a clean curve there too; on the
                    // legs the skin that is partly tail stays, or there'd be a slit between the cap and the tail
                    d[k] = Mathf.Min(Vector3.Dot(w - cut[k], nrm[k]), (Wt(bw[v], member[k]) - (LimbPortals[k].name.StartsWith("Leg") ? 0.7f : 0.5f)) * 0.4f * s);
                    if (d[k] > 0f) past++;
                }
                uv2.Add(new Vector2(d[0], nl > 1 ? d[1] : -1f)); uv3.Add(new Vector2(nl > 2 ? d[2] : -1f, nl > 3 ? d[3] : -1f));
                uv4.Add(new Vector2(nl > 4 ? d[4] : -1f, nl > 5 ? d[5] : -1f));
            }
            mesh.SetUVs(2, uv2); mesh.SetUVs(3, uv3); mesh.SetUVs(4, uv4);
            EditorUtility.SetDirty(mesh);
            Step($"limb portal cuts baked into {mesh.name}: {past} vertex-limb pairs past a cut");
        }

        // ============================================================================================ held at the cap
        const string CinchPrefix = "Cinch";
        static Dictionary<SkinnedMeshRenderer, HashSet<string>> cinchShapes;          // this build's holding shapes per renderer
        static List<(Transform t, Vector3 l0, Vector3 l1)> cinchMovers;                // things riding on the vinyl near a cap (thigh handles)

        // how firmly the vinyl at p (model cm) is held at this cap: 1 at the cap, fading out up the limb. across: sideways and round the limb;
        // along: towards the end of the limb (held further up, so nothing swells over the rim). Same maths as Blender/cinch.py
        static void CinchHold(LimbPortal c, Vector3 p, out float across, out float along)
        {
            bool leg = c.name.StartsWith("Leg"), arm = c.name.StartsWith("Arm");
            float reach = leg ? 24f : arm ? 17f : 20f, rim = leg ? 7f : arm ? 6.5f : 6f;
            Vector3 n = c.normal.normalized, a = Vector3.Cross(n, Mathf.Abs(n.z) < 0.9f ? Vector3.forward : Vector3.up).normalized, b = Vector3.Cross(n, a), q = p - c.centre;
            float h = Vector3.Dot(q, n), x = Vector3.Dot(q, a), y = Vector3.Dot(q, b), r = Mathf.Sqrt(x * x + y * y);
            int no = c.outline.Length; float u = (Mathf.Atan2(y, x) + Mathf.PI) / (2f * Mathf.PI) * no - 0.5f; int i0 = Mathf.FloorToInt(u);
            float R = Mathf.Lerp(c.outline[((i0 % no) + no) % no], c.outline[(((i0 + 1) % no) + no) % no], u - i0);
            float dh = Mathf.Max(0f, -rim - 2f - h), dr = 0.8f * Mathf.Max(0f, r - R - 3f), d = Mathf.Sqrt(dh * dh + dr * dr);
            float S(float e) { float t = Mathf.Clamp01(d / e); return 1f - t * t * (3f - 2f * t); }
            across = S(reach); along = S(reach * 1.5f);
            if (!leg) return;
            float m = Mathf.Clamp01((p.x * Mathf.Sign(c.centre.x) + 5f) / 10f); m = m * m * (3f - 2f * m);          // each thigh its own side, shared softly in the middle
            across *= m; along *= m;
        }

        // for every cap: a shape that takes the inflation back near it, and one that takes going flat back
        static void BuildCinchShapes(Transform root, IEnumerable<SkinnedMeshRenderer> renderers, List<(Transform t, Vector3 l0, Vector3 l1)> movers, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs)
        {
            cinchShapes = new Dictionary<SkinnedMeshRenderer, HashSet<string>>(); cinchMovers = new List<(Transform t, Vector3 l0, Vector3 l1)>();
            float cm = 100f / s; int made = 0;
            Vector3 Model(Vector3 w) { var d = w - root.position; return new Vector3(Vector3.Dot(d, right) * xs, Vector3.Dot(d, up), Vector3.Dot(d, fwd)) * cm; }
            foreach (var smr in renderers.Where(r => r != null && r.sharedMesh != null).Distinct())
            {
                var mesh = smr.sharedMesh; int nv = mesh.vertexCount; var V = mesh.vertices; var l2w = smr.transform.localToWorldMatrix; var w2l = smr.transform.worldToLocalMatrix;
                var P = V.Select(v => Model(l2w.MultiplyPoint3x4(v))).ToArray(); var names = new HashSet<string>();
                int inf = mesh.GetBlendShapeIndex("MuscleInflate"); if (inf < 0) inf = mesh.GetBlendShapeIndex("Inflated");
                var src = new List<(string name, Vector3[] dv, Vector3[] dn)>();
                foreach (var (name, k) in new[] { ("", inf), ("Flat", mesh.GetBlendShapeIndex("Flat")) })
                {
                    if (k < 0) continue;
                    var dv = new Vector3[nv]; var dn = new Vector3[nv]; mesh.GetBlendShapeFrameVertices(k, mesh.GetBlendShapeFrameCount(k) - 1, dv, dn, null); src.Add((name, dv, dn));
                }
                foreach (var c in LimbPortals)
                {
                    var f = new float[nv]; var g = new float[nv]; bool near = false;
                    for (int i = 0; i < nv; i++) { CinchHold(c, P[i], out f[i], out g[i]); if (g[i] > 0.01f) near = true; }
                    if (!near) continue;
                    var ax = w2l.MultiplyVector(ModelDir(right, up, fwd, xs, c.normal)).normalized; float least = 0.03f * w2l.MultiplyVector(up * (s / 100f)).magnitude;
                    foreach (var (name, dv, dn) in src)
                    {
                        var cv = new Vector3[nv]; var cn = new Vector3[nv]; bool any = false;
                        for (int i = 0; i < nv; i++)
                        {
                            if (g[i] <= 0.001f) continue;
                            var al = ax * Vector3.Dot(dv[i], ax); var o = (dv[i] - al) * f[i] + al * g[i];
                            if (o.magnitude < least) continue;
                            cv[i] = -o; cn[i] = -dn[i] * f[i]; any = true;
                        }
                        if (!any) continue;
                        if (mesh.GetBlendShapeIndex(CinchPrefix + name + c.name) < 0) mesh.AddBlendShapeFrame(CinchPrefix + name + c.name, 100f, cv, cn, null);
                        names.Add(CinchPrefix + name + c.name); made++;
                    }
                }
                if (names.Count > 0) { cinchShapes[smr] = names; EditorUtility.SetDirty(mesh); }
            }
            foreach (var m in movers ?? new List<(Transform, Vector3, Vector3)>())
                if (m.t != null && m.t.name.StartsWith(Prefix + "Handle_") && LimbPortals.Any(c => { CinchHold(c, Model(m.t.position), out _, out float g); return g > 0.03f; })) cinchMovers.Add(m);
            Step($"held at the caps: {made} shapes on {cinchShapes.Count} meshes, {cinchMovers.Count} handle pivots");
        }

        static IEnumerable<(string, System.Type, string, float)> CinchCurves(Transform root, string limb, float inflated, float flat)
        {
            foreach (var kv in cinchShapes ?? new Dictionary<SkinnedMeshRenderer, HashSet<string>>())
                foreach (var (name, v) in new[] { (CinchPrefix + limb, inflated), (CinchPrefix + "Flat" + limb, flat) })
                    if (kv.Value.Contains(name)) yield return (AnimationUtility.CalculateTransformPath(kv.Key.transform, root), typeof(SkinnedMeshRenderer), "blendShape." + name, v);
        }

        // "cap on": the hold follows his air, so it takes back exactly as much as there is
        static Motion CinchMotion(AnimatorController fx, Transform root, string name, string[] limbs, List<(string, System.Type, string, float)> keys)
        {
            if (cinchShapes == null || cinchShapes.Count == 0) return Clip(name, keys.ToArray());
            var (right, up, fwd, s, xs) = frameNow;
            AnimationClip At(string suffix, float inflated, float flat)
            {
                var k = new List<(string, System.Type, string, float)>(keys);
                foreach (var l in limbs) k.AddRange(CinchCurves(root, l, inflated * 100f, flat * 100f));
                foreach (var (t, l0, l1) in cinchMovers)                       // a thigh handle stays on its vinyl
                {
                    Vector3 w0 = t.parent.TransformPoint(l0), d = w0 - root.position; float cm = 100f / s; var p = new Vector3(Vector3.Dot(d, right) * xs, Vector3.Dot(d, up), Vector3.Dot(d, fwd)) * cm;
                    var mv = t.parent.TransformPoint(l1) - w0; var o = mv; bool mine = false;
                    foreach (var c in LimbPortals.Where(c => limbs.Contains(c.name)))
                    {
                        CinchHold(c, p, out float f, out float g); if (g <= 0.03f) continue;
                        mine = true; var ax = ModelDir(right, up, fwd, xs, c.normal).normalized; var al = ax * Vector3.Dot(mv, ax); o -= (mv - al) * f + al * g;
                    }
                    if (!mine) continue;
                    var lp = t.parent.InverseTransformPoint(w0 + o * inflated); string path = AnimationUtility.CalculateTransformPath(t, root);
                    k.Add((path, typeof(Transform), "m_LocalPosition.x", lp.x)); k.Add((path, typeof(Transform), "m_LocalPosition.y", lp.y)); k.Add((path, typeof(Transform), "m_LocalPosition.z", lp.z));
                }
                return Clip(name + suffix, k.ToArray());
            }
            bool goesFlat = cinchShapes.Values.Any(v => v.Any(n => n.StartsWith(CinchPrefix + "Flat")));
            var c0 = At("", 0f, 0f); var c1 = At("_Inflated", 1f, 0f);
            return goesFlat ? (Motion)Tree2D(fx, name + " hold", P_Inflate, P_Flat, c0, c1, At("_Flat", 0f, 1f), At("_Both", 1f, 1f)) : Tree1D(fx, name + " hold", P_Inflate, c0, c1);
        }

        // Resonite has no shader that can hide one limb (its slicing material cuts the whole body along an endless plane), so there
        // the limbs past each cut become renderers of their own, children of the original one: hiding a limb is just switching its
        // slot off. The forearm piece sits inside the shoulder piece, so a shoulder cut takes the whole arm along.
        static readonly string[] SplitOrder = { "ShoulderL", "ShoulderR", "ArmL", "ArmR", "LegL", "LegR" };
        static string SplitName(string limb, string kind) => Prefix + "Past" + limb + "_" + kind;

        static int SplitPastCuts(SkinnedMeshRenderer smr, string kind)
        {
            if (smr == null || smr.sharedMesh == null) return 0;
            var src = smr.sharedMesh; int nv = src.vertexCount;
            var dist = new[] { new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            for (int c = 0; c < 3; c++) { src.GetUVs(2 + c, dist[c]); if (dist[c].Count != nv) return 0; }     // no cuts baked: nothing to split
            // the piece each triangle belongs to: past the elbow or knee cut first, then the shoulder; -1 = stays
            int Limb(string name) => System.Array.FindIndex(LimbPortals, p => p.name == name);
            float Past(int v, int k) => k < 0 ? -1f : dist[k / 2][v][k % 2];
            var order = new[] { "ArmL", "ArmR", "LegL", "LegR", "ShoulderL", "ShoulderR" }.Select(n => (name: n, k: Limb(n))).ToArray();
            int ns = src.subMeshCount;
            var main = new List<int>[ns]; var piece = order.ToDictionary(x => x.name, x => new List<int>[ns]);
            for (int sm = 0; sm < ns; sm++)
            {
                main[sm] = new List<int>(); foreach (var x in order) piece[x.name][sm] = new List<int>();
                var t = src.GetTriangles(sm);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var to = main[sm];
                    foreach (var x in order)
                        if (Past(t[i], x.k) + Past(t[i + 1], x.k) + Past(t[i + 2], x.k) > 0f) { to = piece[x.name][sm]; break; }
                    to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]);
                }
            }
            if (piece.Values.All(p => p.All(l => l.Count == 0))) return 0;

            var made = new Dictionary<string, Transform>();
            foreach (var limb in SplitOrder)
            {
                var tris = piece[limb];
                if (tris.All(l => l.Count == 0)) continue;
                var go = new GameObject(SplitName(limb, kind));
                Undo.RegisterCreatedObjectUndo(go, "Limb piece");
                go.transform.SetParent(limb.StartsWith("Arm") && made.TryGetValue("Shoulder" + limb.Substring(3), out var sh) ? sh : smr.transform, false);
                made[limb] = go.transform;
                var used = Enumerable.Range(0, ns).Where(k => tris[k].Count > 0).ToArray();
                var mesh = SaveMesh(SubsetMesh(src, used.Select(k => tris[k]).ToArray()), SplitName(limb, kind));
                var r = Undo.AddComponent<SkinnedMeshRenderer>(go);
                r.rootBone = smr.rootBone; r.bones = smr.bones; r.sharedMesh = mesh;
                var mats = smr.sharedMaterials;
                r.sharedMaterials = used.Select(k => mats[Mathf.Min(k, mats.Length - 1)]).ToArray();
                r.localBounds = smr.localBounds; r.updateWhenOffscreen = smr.updateWhenOffscreen;
                for (int b = 0; b < mesh.blendShapeCount; b++) r.SetBlendShapeWeight(b, smr.GetBlendShapeWeight(b));
            }
            // what's left; the body's copy keeps its name, so Clean still puts the model's own mesh back
            string keepName = src.name;
            var rest = SaveMesh(SubsetMesh(src, main), Prefix + kind + "Main");
            if (keepName.StartsWith(JiggleMeshPrefix)) { rest.name = keepName; EditorUtility.SetDirty(rest); }
            Undo.RecordObject(smr, "Split limbs");
            smr.sharedMesh = rest;
            Step($"{kind}: {made.Count} limb pieces split off at the clamps");
            return made.Count;
        }

        // a copy of the mesh with only these triangles (one list per submesh) and the vertices they use
        static Mesh SubsetMesh(Mesh src, List<int>[] tris)
        {
            int nv = src.vertexCount;
            var map = Enumerable.Repeat(-1, nv).ToArray(); var keep = new List<int>();
            var nt = new int[tris.Length][];
            for (int k = 0; k < tris.Length; k++)
            {
                nt[k] = new int[tris[k].Count];
                for (int i = 0; i < nt[k].Length; i++)
                {
                    int v = tris[k][i];
                    if (map[v] < 0) { map[v] = keep.Count; keep.Add(v); }
                    nt[k][i] = map[v];
                }
            }
            bool Moves(Vector3[] a) { foreach (int k in keep) if (a[k] != Vector3.zero) return true; return false; }
            T[] Pick<T>(T[] a) { var r = new T[keep.Count]; for (int i = 0; i < r.Length; i++) r[i] = a[keep[i]]; return r; }
            var m = new Mesh();
            if (keep.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = Pick(src.vertices);
            var nrm = src.normals; if (nrm.Length == nv) m.normals = Pick(nrm);
            var tan = src.tangents; if (tan.Length == nv) m.tangents = Pick(tan);
            var uv = src.uv; if (uv.Length == nv) m.uv = Pick(uv);
            m.boneWeights = Pick(src.boneWeights); m.bindposes = src.bindposes;
            m.subMeshCount = nt.Length;
            for (int k = 0; k < nt.Length; k++) m.SetTriangles(nt[k], k);
            var dv = new Vector3[nv]; var dn = new Vector3[nv]; var dt = new Vector3[nv];
            for (int b = 0; b < src.blendShapeCount; b++)
                for (int f = 0; f < src.GetBlendShapeFrameCount(b); f++)
                {
                    src.GetBlendShapeFrameVertices(b, f, dv, dn, dt);
                    if (src.GetBlendShapeName(b).StartsWith(CinchPrefix) && !Moves(dv)) continue;          // this piece is nowhere near that cap
                    m.AddBlendShapeFrame(src.GetBlendShapeName(b), src.GetBlendShapeFrameWeight(b, f), Pick(dv), Pick(dn), Pick(dt));
                }
            m.RecalculateBounds();
            return m;
        }

        // the body needs its own mesh copy for the baked cuts (the same copy muscle jiggle uses; Clean restores the original)
        static void EnsureBodyMeshCopy(SkinnedMeshRenderer body)
        {
            if (body == null || body.sharedMesh == null || body.sharedMesh.name.StartsWith(JiggleMeshPrefix)) return;
            var src = body.sharedMesh;
            var mesh = Object.Instantiate(src);
            mesh.name = JiggleMeshPrefix + src.name;
            string path = Folder("Generated") + "/BAS_BodyJiggle.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            Undo.RecordObject(body, "Body mesh copy");
            body.sharedMesh = mesh;
        }

        // FX: robot limbs: on, the robot shows, those limbs' clamps show and their cuts turn on (a later layer, so it wins over the
        // per-limb toggles while on; off, it lets them through again)
        static void BuildRobotLayer(AnimatorController fx, Transform root, SkinnedMeshRenderer robot, string param, string[] limbs,
                                    List<Renderer> renderers, List<(string limb, SkinnedMeshRenderer smr)> portals)
        {
            Param(fx, param, AnimatorControllerParameterType.Bool);
            string rp = AnimationUtility.CalculateTransformPath(robot.transform, root);
            var k1 = new List<(string, System.Type, string, float)> { (rp, typeof(GameObject), "m_IsActive", 1f) };
            foreach (var limb in limbs)
            {
                var ring = portals.FirstOrDefault(x => x.limb == limb).smr;
                if (ring != null) k1.Add((AnimationUtility.CalculateTransformPath(ring.transform, root), typeof(GameObject), "m_IsActive", 1f));
                foreach (var r in renderers)
                    if (r != null) k1.Add((AnimationUtility.CalculateTransformPath(r.transform, root), r.GetType(), "material._Portal" + limb, 1f));
            }
            var off = Clip(param + "_Off", (rp, typeof(GameObject), "m_IsActive", 0f));
            var on = CinchMotion(fx, root, param + "_On", limbs, k1);
            var sm = NewLayer(fx, "BAS " + param.Replace("BAS_", ""));
            var sOff = St(sm, "Off", off, 300, 0);
            var sOn = St(sm, "On", on, 300, 120);
            sm.defaultState = sOff;
            Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, param);
            Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
        }

        // FX: one layer per limb: the ring shows and the cut turns on (body + horns/spikes materials)
        static void BuildPortalLayers(AnimatorController fx, Transform root, List<Renderer> renderers, List<(string limb, SkinnedMeshRenderer smr)> portals)
        {
            Step("FX: limb portal layers");
            foreach (var (limb, smr) in portals)
            {
                string param = PortalParam(limb);
                Param(fx, param, AnimatorControllerParameterType.Bool);
                var k0 = new List<(string, System.Type, string, float)>(); var k1 = new List<(string, System.Type, string, float)>();
                string rp = AnimationUtility.CalculateTransformPath(smr.transform, root);
                k0.Add((rp, typeof(GameObject), "m_IsActive", 0f)); k1.Add((rp, typeof(GameObject), "m_IsActive", 1f));
                foreach (var r in renderers)                                   // everything carrying the baked cuts
                {
                    if (r == null) continue;
                    string path = AnimationUtility.CalculateTransformPath(r.transform, root);
                    k0.Add((path, r.GetType(), "material._Portal" + limb, 0f)); k1.Add((path, r.GetType(), "material._Portal" + limb, 1f));
                }
                k0.AddRange(CinchCurves(root, limb, 0f, 0f));
                if (limb.StartsWith("Shoulder")) k1.AddRange(CinchCurves(root, "Arm" + limb.Substring(8), 0f, 0f));          // the elbow is gone too: its hold would pull twice (this layer comes after it)
                var off = Clip("BAS_Portal" + limb + "_Off", k0.ToArray());
                var on = CinchMotion(fx, root, "BAS_Portal" + limb + "_On", new[] { limb }, k1);
                var sm = NewLayer(fx, "BAS Portal " + limb);
                var sOff = St(sm, "Off", off, 300, 0);
                var sOn = St(sm, "On", on, 300, 120);
                sm.defaultState = sOff;
                Tr(sOff, sOn).AddCondition(AnimatorConditionMode.If, 0f, param);
                Tr(sOn, sOff).AddCondition(AnimatorConditionMode.IfNot, 0f, param);
            }
        }
    }
}
