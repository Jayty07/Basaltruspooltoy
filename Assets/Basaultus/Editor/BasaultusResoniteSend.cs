// Basaultus pooltoy -> Resonite in one click: build, replace the old copies in the world, send with the Resonite Unity SDK, check that
// every part arrived, then add the systems (BasaultusResonite.cs).
//
// Why the SDK's own "Send Current Scene" isn't enough for a second send (read in SDK 855d822 and in FrooxEngine's ResoniteLinkService):
//  - Realtime Mode subscribes the SDK's converter to Unity's change events. When the converter is reset or the link reconnects, that
//    version drops the converter without unsubscribing it, so it goes on sending changes with IDs Resonite no longer knows, even though
//    the button says realtime mode is off. A build changes hundreds of objects at once, which breaks the link mid-build.
//  - Two converters at once can each cache the same mesh or material under "__UnityAssets"; the next converter then stops on the
//    duplicate before it sends anything.
//  - The avatar descriptor remembers "already converted" until scripts reload, so a second copy arrives as a plain model.
//  - A reset converter counts its IDs from 0 again: on the same connection Resonite refuses them as "already in use".
// So every send here starts clean: no leftover sync, no cache, a new connection (Resonite gives each one its own ID prefix).
// The SDK is optional, so all of it is reached by name (reflection), and anything that isn't found is reported instead of guessed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        const BindingFlags SdkInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags SdkStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const string SdkConverterName = "ResoniteSDK.Editor.SceneConverter", SdkWindowName = "ResoniteSDK.Editor.ResoniteLinkWindow";

        static Type SdkType(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => { try { return a.GetType(name, false); } catch { return null; } }).FirstOrDefault(t => t != null);

        // ============================================================================================ leftover Realtime Mode
        // every handler reachable from a field value (Unity wraps its event in a private struct whose layout differs per version)
        static void CollectDelegates(object o, int depth, List<Delegate> into)
        {
            if (o == null || depth > 7) return;
            if (o is Delegate d) { into.AddRange(d.GetInvocationList()); return; }
            var t = o.GetType();
            if (t.IsPrimitive || t.IsEnum || t.IsPointer || o is string || o is Type || o is UnityEngine.Object) return;
            if (o is IEnumerable list) { foreach (var x in list) CollectDelegates(x, depth + 1, into); return; }
            for (var b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
                foreach (var f in b.GetFields(SdkInst | BindingFlags.DeclaredOnly))
                {
                    if (f.FieldType.IsPrimitive || f.FieldType.IsPointer || f.FieldType.IsEnum) continue;
                    CollectDelegates(f.GetValue(o), depth + 1, into);
                }
        }

        // stops the SDK's Realtime Mode, the visible one and any that outlived its window or converter; returns how many were running
        static int StopSdkRealtime()
        {
            int stopped = 0;
            try
            {
                var found = new List<Delegate>();
                foreach (var f in typeof(ObjectChangeEvents).GetFields(SdkStatic)) CollectDelegates(f.GetValue(null), 0, found);
                var ev = typeof(ObjectChangeEvents).GetEvent("changesPublished", SdkStatic);
                foreach (var d in found)
                {
                    if (ev == null || d.Target == null || d.Target.GetType().FullName != SdkConverterName) continue;
                    ev.RemoveEventHandler(null, d);
                    stopped++;
                }
                var wt = SdkType(SdkWindowName);
                if (wt != null)
                    foreach (var w in Resources.FindObjectsOfTypeAll(wt))
                    {
                        var conv = wt.GetField("_converter", SdkInst)?.GetValue(w);
                        if (conv == null || !(conv.GetType().GetProperty("IsRealtimeModeActive", SdkInst)?.GetValue(conv) is bool on) || !on) continue;
                        conv.GetType().GetMethod("StopRealtimeMode", SdkInst, null, Type.EmptyTypes, null)?.Invoke(conv, null);
                        stopped = Math.Max(stopped, 1);
                    }
            }
            catch (Exception e) { Debug.LogWarning("[Basaultus] Couldn't check the Resonite SDK's Realtime Mode: " + e.Message); }
            return stopped;
        }

        // the scene as if it had never been sent: the SDK's asset cache, its components on the avatar and its "already an avatar" mark
        static void ForgetSdkConversion(GameObject avatar)
        {
            int roots = 0, comps = 0;
            var scenes = new List<Scene> { SceneManager.GetActiveScene() };
            if (avatar.scene.IsValid() && avatar.scene != scenes[0]) scenes.Add(avatar.scene);
            foreach (var sc in scenes)
                foreach (var g in sc.GetRootGameObjects())
                    if (g.name == "__UnityAssets" || g.name == "__StaticMeshes") { UnityEngine.Object.DestroyImmediate(g); roots++; }
            foreach (var n in new[] { "ResoniteSDK.ResoniteComponentConverter", "ResoniteComponent" })      // converters first: they clean up after themselves
            {
                var t = SdkType(n);
                if (t == null) continue;
                foreach (var c in avatar.GetComponentsInChildren(t, true)) if (c != null) { UnityEngine.Object.DestroyImmediate(c); comps++; }
            }
            var dt = ResoniteDescriptorType();
            if (dt != null)
                foreach (var c in avatar.GetComponentsInChildren(dt, true)) dt.GetField("AvatarConverted", SdkInst)?.SetValue(c, false);
            RLog($"cleared the SDK's cache in the scene: {roots} asset roots, {comps} components");
        }

        // ============================================================================================ the SDK's window
        static string SdkState(EditorWindow w) => w.GetType().GetProperty("State", SdkInst)?.GetValue(w)?.ToString() ?? "?";

        static EditorWindow SdkWindow()
        {
            var t = SdkType(SdkWindowName) ?? throw new Exception("The Resonite Unity SDK isn't installed in this project (Window > Package Manager > + > Add package from git URL).");
            var open = Resources.FindObjectsOfTypeAll(t).OfType<EditorWindow>().ToList();
            return open.FirstOrDefault(w => SdkState(w) == "Connected") ?? open.FirstOrDefault() ?? EditorWindow.GetWindow(t);
        }

        // the ResoniteLink sessions the SDK has heard on this PC: (world, port)
        static List<(string name, int port)> SdkSessions(EditorWindow w)
        {
            var res = new List<(string, int)>();
            try
            {
                var lf = w.GetType().GetField("_listener", SdkInst);
                var listener = lf?.GetValue(w);
                var get = listener?.GetType().GetMethod("GetDiscoveredSessions", SdkInst);
                if (get == null) return res;
                var list = Activator.CreateInstance(get.GetParameters()[0].ParameterType) as IList;
                if (list == null) return res;
                get.Invoke(listener, new object[] { list });
                foreach (var s in list)
                    res.Add((s.GetType().GetProperty("SessionName", SdkInst)?.GetValue(s) as string ?? "?",
                             Convert.ToInt32(s.GetType().GetProperty("LinkPort", SdkInst).GetValue(s), CultureInfo.InvariantCulture)));
            }
            catch (Exception e) { RLog("  (couldn't list the ResoniteLink sessions: " + e.Message + ")"); }
            return res;
        }

        // the world to send to: the one the SDK is connected to, else the port in the box, else the only one there is
        static int ChoosePort(EditorWindow w, int typed)
        {
            var found = SdkSessions(w);
            RLog("ResoniteLink sessions on this PC: " + (found.Count == 0 ? "none heard" : string.Join(", ", found.Select(f => $"'{f.name}' {f.port}"))));
            bool typedAlive = found.Any(f => f.port == typed);
            if (SdkState(w) == "Connected")
            {
                int p = Convert.ToInt32(w.GetType().GetField("Port", SdkInst).GetValue(w), CultureInfo.InvariantCulture);
                if (!typedAlive || typed == p) return p;
                string N(int port) => found.Where(f => f.port == port).Select(f => $"\"{f.name}\" (port {port})").FirstOrDefault() ?? "port " + port;
                return EditorUtility.DisplayDialog("Basaultus", $"Two Resonite worlds have ResoniteLink on. Send him to which one?\n\nThe SDK is connected to {N(p)}.\nThe port box says {N(typed)}.",
                    N(p), N(typed)) ? p : typed;
            }
            if (typedAlive) return typed;
            if (found.Count == 1) return found[0].port;
            if (typed > 0) return typed;
            throw new Exception("No Resonite world with ResoniteLink found. In Resonite open Session > Settings, click Enable ResoniteLink, and type the port it shows into the port box.");
        }

        static bool WaitUntil(Func<bool> done, float seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (!done()) { if (DateTime.UtcNow > until) return false; Thread.Sleep(50); }
            return true;
        }

        // always a new connection: Resonite numbers them, and the SDK puts that number in every ID it makes
        static void SdkReconnect(EditorWindow w, int port)
        {
            var t = w.GetType();
            var press = t.GetMethod("ConnectPressed", SdkInst, null, Type.EmptyTypes, null);
            var reset = t.GetMethod("ResetConversionState", SdkInst, null, Type.EmptyTypes, null);
            var portF = t.GetField("Port", SdkInst);
            if (press == null || reset == null || portF == null) throw new Exception("This version of the Resonite SDK works differently inside. Use the step-by-step buttons, and send me Logs/BasaultusResonite.log.");
            WaitUntil(() => SdkState(w) != "Connecting" && SdkState(w) != "Initializing", 10f);
            if (SdkState(w) != "Disconnected") { press.Invoke(w, null); WaitUntil(() => SdkState(w) == "Disconnected", 5f); }
            portF.SetValue(w, port);
            t.GetField("ConvertSkybox", SdkInst)?.SetValue(w, false);
            press.Invoke(w, null);
            WaitUntil(() => SdkState(w) == "Connected" || SdkState(w) == "Disconnected", 20f);
            if (SdkState(w) != "Connected")
                throw new Exception($"The Resonite SDK couldn't connect to port {port}. Is ResoniteLink still on in Resonite (Session > Settings)? {t.GetField("_lastConnectionError", SdkInst)?.GetValue(w)}");
            reset.Invoke(w, null);
            w.Repaint();
            RLog($"SDK connected to port {port}, link session {t.GetProperty("UniqueSessionId", SdkInst)?.GetValue(w)}");
        }

        // sends only the avatar and its assets (not the scene's camera and lights); returns the new avatar's slot ID
        static string SdkSend(EditorWindow w, Transform avatar, List<string> errors)
        {
            var conv = w.GetType().GetField("_converter", SdkInst)?.GetValue(w) ?? throw new Exception("The Resonite SDK has no scene converter.");
            var ct = conv.GetType();
            var ensure = ct.GetMethod("EnsureAssetConverter", SdkInst, null, Type.EmptyTypes, null);
            var send = ct.GetMethod("Convert", SdkInst, null, new[] { typeof(IEnumerable<Transform>) }, null);
            var slotId = ct.GetMethod("GetTransformSlotId", SdkInst, null, new[] { typeof(Transform) }, null);
            if (ensure == null || send == null || slotId == null) throw new Exception("This version of the Resonite SDK works differently inside. Use the step-by-step buttons, and send me Logs/BasaultusResonite.log.");

            void Grab(string msg, string stack, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                lock (errors) errors.Add(msg.Length > 700 ? msg.Substring(0, 700) + "..." : msg);
            }
            Application.logMessageReceivedThreaded += Grab;
            try
            {
                ensure.Invoke(conv, null);
                var mgr = ct.GetField("_assetConverter", SdkInst)?.GetValue(conv);
                var assets = mgr?.GetType().GetProperty("AssetsRoot", SdkInst)?.GetValue(mgr) as Transform;
                var roots = new List<Transform> { avatar.root };
                if (assets != null && assets != avatar.root) roots.Add(assets);
                send.Invoke(conv, new object[] { roots });
            }
            catch (TargetInvocationException e) when (e.InnerException != null) { throw new Exception("The Resonite SDK stopped while sending: " + e.InnerException.Message, e.InnerException); }
            finally { Application.logMessageReceivedThreaded -= Grab; }

            List<string> got; lock (errors) got = errors.ToList();
            foreach (var g in got.GroupBy(x => x).Take(25)) RLog($"  SDK error{(g.Count() > 1 ? " x" + g.Count() : "")}: {g.Key}");
            if (ct.GetProperty("IsCorrupted", SdkInst)?.GetValue(conv) is bool bad && bad)
                throw new Exception("The Resonite SDK hit an error while sending:\n" + (got.LastOrDefault() ?? "(see the Unity console)"));
            return slotId.Invoke(conv, new object[] { avatar }) as string;
        }

        // ============================================================================================ copies already in the world
        class AvatarCopy
        {
            public string id; public bool worn; public RNode tree; public int have;
            public bool FromUnity => id != null && id.StartsWith("Unity_", StringComparison.Ordinal);
        }

        // "Unity_12__49B5" -> 12: which connection sent it (higher = newer)
        static int SendNumber(string id)
        {
            var p = (id ?? "").Split('_');
            return p.Length > 1 && p[0] == "Unity" && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : -1;
        }

        // every slot with one of these names in the top of the world, and whether a user is wearing it
        static List<AvatarCopy> FindCopies(ResoLink link, ICollection<string> names, List<string> assetRoots = null)
        {
            var res = new List<AvatarCopy>();
            var r = link.Send(J("$type", "getSlot", "slotId", "Root", "depth", 5, "includeComponentData", false));
            void Walk(object s, bool worn, int depth)
            {
                string id = Str(s, "id"), n = Str(Get(s, "name"), "value");
                if (depth > 0 && id != null && n != null)
                {
                    if (names.Contains(n)) { res.Add(new AvatarCopy { id = id, worn = worn }); return; }
                    if (assetRoots != null && depth == 1 && (n == "__UnityAssets" || n == "__StaticMeshes") && id.StartsWith("Unity_", StringComparison.Ordinal)) assetRoots.Add(id);
                    if (n.StartsWith("User ", StringComparison.Ordinal)) worn = true;
                }
                if (Get(s, "children") is List<object> kids) foreach (var k in kids) Walk(k, worn, depth + 1);
            }
            var root = Get(r, "data");
            if (root != null) Walk(root, false, 0);
            return res;
        }

        static HashSet<string> NamesIn(RNode n, HashSet<string> into = null)
        {
            into = into ?? new HashSet<string>();
            if (n.name != null) into.Add(n.name);
            foreach (var c in n.children) NamesIn(c, into);
            return into;
        }

        // the parts this build put on him in Unity: all of them have to be on the copy in Resonite
        static HashSet<string> BuiltParts(Transform avatar) =>
            new HashSet<string>(avatar.GetComponentsInChildren<Transform>(true).Where(t => t != avatar).Select(t => t.name).Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)));

        // the copy to work on: the most complete one, then the newest
        static AvatarCopy BestCopy(ResoLink link, string name, Transform avatar, out HashSet<string> missing)
        {
            var parts = BuiltParts(avatar);
            missing = new HashSet<string>(parts);
            var copies = FindCopies(link, new[] { name });
            if (copies.Count == 0) { string id = FindSlot(link, name); if (id != null) copies.Add(new AvatarCopy { id = id }); }
            if (copies.Count == 0) return null;
            foreach (var c in copies)
            {
                c.tree = LoadTree(link, c.id);
                var names = NamesIn(c.tree);
                c.have = parts.Count(names.Contains);
                RLog($"copy {c.id}{(c.worn ? " (being worn)" : "")}: {names.Count} names, {c.have} of {parts.Count} built parts");
            }
            var best = copies.OrderByDescending(c => c.have).ThenByDescending(c => SendNumber(c.id)).First();
            missing.ExceptWith(NamesIn(best.tree));
            return best;
        }

        // ============================================================================================ the one button
        public static void SendToResonite(VRCAvatarDescriptor desc, SkinnedMeshRenderer body, int typedPort, string avatarName, Options o)
        {
            File.WriteAllText(ResoniteLogPath, $"Basaultus -> Resonite, one click {DateTime.Now:yyyy-MM-dd HH:mm:ss}  avatar '{desc.gameObject.name}'\n");
            Progress("looking for Resonite", 0.02f);
            var w = SdkWindow();
            int port = ChoosePort(w, typedPort);
            EditorPrefs.SetInt("Basaultus.ResonitePort", port);

            // ---- old copies: ask first, delete once the new build is ready
            var remove = new List<string>();
            using (var link = new ResoLink())
            {
                link.Connect(port);
                var assets = new List<string>();
                var copies = FindCopies(link, new HashSet<string> { desc.gameObject.name, avatarName }, assets);
                foreach (var c in copies) RLog($"already in the world: {c.id}{(c.worn ? " (being worn)" : "")}");
                var old = copies.Where(c => !c.worn && c.FromUnity).ToList();
                if (old.Count > 0)
                {
                    int choice = EditorUtility.DisplayDialogComplex("Basaultus",
                        $"There {(old.Count == 1 ? "is 1 older copy" : $"are {old.Count} older copies")} of him in the Resonite world, sent from Unity earlier. Delete {(old.Count == 1 ? "it" : "them")}?\n\n" +
                        "A copy you're wearing and anything saved in your inventory stay as they are.", "Delete and send", "Cancel", "Keep and send");
                    if (choice == 1) { RLog("cancelled"); return; }
                    if (choice == 0)
                    {
                        remove.AddRange(old.Select(c => c.id));
                        var inUse = new HashSet<int>(copies.Where(c => !remove.Contains(c.id)).Select(c => SendNumber(c.id)));
                        remove.AddRange(assets.Where(a => !inUse.Contains(SendNumber(a))));     // their meshes and textures, unless a copy that stays uses them
                    }
                }
            }

            // ---- build with nothing listening
            Progress("building", 0.08f);
            int live = StopSdkRealtime();
            RLog(live > 0 ? $"stopped {live} running Realtime Mode sync(s)" : "Realtime Mode: not running");
            ForgetSdkConversion(desc.gameObject);
            BuildForResonite(desc, body, o);
            RLog($"built: {BuiltParts(desc.transform).Count} parts");

            // ---- send
            Progress("sending to Resonite", 0.35f);
            if (remove.Count > 0)
                using (var link = new ResoLink())
                {
                    link.Connect(port);
                    foreach (var id in remove) link.Op(J("$type", "removeSlot", "slotId", id), "remove old " + id);
                }
            SdkReconnect(w, port);
            var errors = new List<string>();
            var time = System.Diagnostics.Stopwatch.StartNew();
            string sent = SdkSend(w, desc.transform, errors);
            RLog($"sent in {time.Elapsed.TotalSeconds:0.0} s as {sent}, {errors.Count} SDK errors");

            // ---- check, then the systems
            AddSystemsInResonite(desc, body, port, desc.gameObject.name, o, sent);
        }
    }
}
