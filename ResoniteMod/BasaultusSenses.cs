// BasaultusSenses - a ResoniteModLoader mod for whoever wears the Basaultus pooltoy. His valve, mouth, pin, leash and touch are in BasaultusGear.cs, how his
// restraints slow him down in BasaultusWeight.cs; here are the mod itself and two first-person effects, switched in his own menu
// (Basaultus > Vision), that Resonite can't do with an avatar alone:
//
//  Blindness         everything is black, except rings that race outwards from every sound another player makes: their voice, and anything
//                    their avatar plays. A ring lights up walls, floors and people where it passes over them (Resonite's PBS_Intersect
//                    material glows where a surface cuts through the world). Louder sounds carry further. Your own voice works too.
//  Printed eye view  each eye sees from the printed eye on its side of the snout, at their real positions: two cameras at the printed eyes,
//                    shown to one eye each (the Projection360 material takes a separate half of the picture per eye). On desktop you
//                    get the left eye.
//
// The two effects are drawn in local slots: nobody else sees it, nothing is sent over the network, and nothing is saved with the avatar.
// The avatar only carries switches and markers (made by BasaultusResoniteSenses.cs in the Unity kit):
//   BAS_Senses / Blind, EyeView, OwnVoice   an active slot = that switch is on
//   BAS_EyeL, BAS_EyeR                      the printed eyes, on the head bone
// Without the avatar on, the mod does nothing at all. Any error switches the effects off and shows the world again.
using System;
using System.Collections.Generic;
using System.Linq;
using Elements.Core;
using FrooxEngine;
using FrooxEngine.CommonAvatar;
using HarmonyLib;
using Renderite.Shared;
using ResoniteModLoader;

namespace BasaultusSenses;

public class SensesMod : ResoniteMod
{
    public override string Name => "BasaultusSenses";
    public override string Author => "Jayty07 and Claude";
    public override string Version => "1.3.0";
    public override string Link => "https://github.com/Jayty07/Basaltruspooltoy";

    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<bool> Enabled = new("enabled", "The mod's effects may run", () => true);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> Threshold = new("sound_threshold", "Blindness: how loud a sound must be to send out a ring (0.001 = everything, 0.1 = shouting)", () => 0.008f);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> RingSpeed = new("ring_speed", "Blindness: ring speed (m/s)", () => 9f);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> RingReach = new("ring_reach", "Blindness: how far the loudest sounds carry (m)", () => 22f);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<int> EyeResolution = new("eye_resolution", "Printed eye view: pixels per eye (lower = faster)", () => 2048);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> EyeFov = new("eye_fov", "Printed eye view in VR: field of view (degrees)", () => 110f);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> EyeFovDesktop = new("eye_fov_desktop", "Printed eye view on desktop: field of view, top to bottom (degrees)", () => 90f);

    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> EyeOutward = new("eye_outward", "Printed eye view in VR: each eye turned outward by this much (degrees, 0 = straight ahead). More shows more to the sides but is harder on your own eyes", () => 6f);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<bool> GearOn = new("gear", "Valve, blowing up by mouth, pin, towing, touch buzz and limb creaks may run", () => true);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<bool> SlowOn = new("slower", "The more restraints are on, the slower you walk", () => true);
    [AutoRegisterConfigKey] internal static readonly ModConfigurationKey<float> Slowest = new("slowest", "How slow the restraints can make you, all together (0.12 = an eighth of your speed)", () => 0.12f);

    static ModConfiguration? config;
    internal static T Get<T>(ModConfigurationKey<T> key, T fallback) => config != null && config.TryGetValue(key, out var v) && v != null ? v : fallback;

    public override void OnEngineInit()
    {
        config = GetConfiguration();
        config?.Save(true);
        var harmony = new Harmony("com.jayty07.basaultussenses");
        // one by one: if a Resonite update changes one of these places, the rest still works
        foreach (var (what, patch) in new[] { ("everything", typeof(Tick)), ("walking slower in VR", typeof(Weight.SlowInVR)), ("walking slower on desktop", typeof(Weight.SlowOnDesktop)), ("the dash's pointer in the paws", typeof(Weight.PointInTheDash)) })
            try { harmony.CreateClassProcessor(patch).Patch(); }
            catch (Exception e) { Error($"BasaultusSenses: {what} doesn't work with this Resonite: {e}"); }
        Msg("ready: Basaultus > Air and Vision in his menu");
    }

    // once per frame for every user in the world: ours runs the effects
    [HarmonyPatch(typeof(UserRoot), "OnCommonUpdate")]
    internal static class Tick
    {
        static readonly Dictionary<World, Senses> running = new();

        static void Postfix(UserRoot __instance)
        {
            var world = __instance.World;
            if (world == null || world.LocalUser == null || world.LocalUser.Root != __instance || world == Userspace.UserspaceWorld) return;
            if (!running.TryGetValue(world, out var s))
            {
                foreach (var dead in running.Keys.Where(w => w.IsDestroyed || w.IsDisposed).ToList()) running.Remove(dead);
                running[world] = s = new Senses(world);
            }
            s.Update(__instance);
        }
    }
}

// the effects in one world
class Senses
{
    readonly World world;
    Slot? switches, eyeL, eyeR;                       // on the avatar
    double nextLook;
    int errors, gearErrors, weightErrors;
    readonly Gear gear;
    readonly Weight weight;
    Blindness? blind;
    EyeView? eyes;

    public Senses(World w) { world = w; gear = new Gear(w); weight = new Weight(w); }

    public void Update(UserRoot root)
    {
        if (gearErrors < 3 && SensesMod.Get(SensesMod.Enabled, true) && SensesMod.Get(SensesMod.GearOn, true))
            try { gear.Update(root); }                     // also while you look at another world: he's still being held there
            catch (Exception e) { gearErrors++; ResoniteMod.Error($"BasaultusSenses: valve, leash and touch skipped ({gearErrors}/3): {e}"); }
        if (weightErrors < 3)
            try { bool on = SensesMod.Get(SensesMod.Enabled, true); weight.Update(root, on && SensesMod.Get(SensesMod.SlowOn, true), on); }
            catch (Exception e) { weightErrors++; Weight.Reset(); ResoniteMod.Error($"BasaultusSenses: full walking speed again ({weightErrors}/3): {e}"); }
        if (errors >= 3) return;
        try
        {
            double now = world.Time.WorldTime;
            if (now >= nextLook || nextLook > now + 5)            // the avatar may have changed: look for its switches once a second
            {
                nextLook = now + 1;
                if (!Alive(switches, root)) switches = root.Slot.FindChildInHierarchy("BAS_Senses");
                if (switches != null && !Alive(eyeL, root)) { eyeL = root.Slot.FindChildInHierarchy("BAS_EyeL"); eyeR = root.Slot.FindChildInHierarchy("BAS_EyeR"); }
            }
            bool here = SensesMod.Get(SensesMod.Enabled, true) && world.Focus == World.WorldFocus.Focused && Alive(switches, root) && root.HeadSlot != null;
            bool On(string name) => here && switches!.FindChild(name)?.ActiveSelf == true;

            bool wantBlind = On("Blind"), wantEyes = On("EyeView") && !wantBlind && Alive(eyeL, root) && Alive(eyeR, root);
            if (wantBlind) (blind ??= new Blindness(world)).Update(root, On("OwnVoice"));
            else if (blind != null) { blind.Destroy(); blind = null; }
            if (wantEyes) (eyes ??= new EyeView(root)).Update(eyeL!, eyeR!);
            else if (eyes != null) { eyes.Destroy(); eyes = null; }
        }
        catch (Exception e)
        {
            errors++;
            ResoniteMod.Error($"BasaultusSenses: effect switched off ({errors}/3): {e}");
            try { blind?.Destroy(); } catch { }
            try { eyes?.Destroy(); } catch { }
            blind = null; eyes = null;
        }
    }

    static bool Alive(Slot? s, UserRoot root) => s != null && !s.IsRemoved && s.ActiveUserRoot == root;
}

// things both effects draw with
static class Draw
{
    // Projection360 can ignore depth (ZTest Always), so nothing close to your eyes, your own snout or hands included, pokes through
    public static Projection360Material Cover(Slot s, int queue)
    {
        var m = s.AttachComponent<Projection360Material>();
        m.BlendMode.Value = BlendMode.Opaque;
        m.Sidedness.Value = Sidedness.Double;
        m.ZWrite.Value = ZWrite.Off;                       // leaves the depth of the world alone: the rings need it
        m.ZTest.Value = ZTest.Always;
        m.RenderQueue.Value = queue;
        return m;
    }

    public static void Show(Slot s, IAssetProvider<Mesh> mesh, IAssetProvider<Material> m)
    {
        var r = s.AttachComponent<MeshRenderer>();
        r.Mesh.Target = mesh;
        r.Materials.Add(m);
        r.ShadowCastMode.Value = ShadowCastMode.Off;
    }
}

// ================================================================================================ blindness
class Blindness
{
    const int MaxRings = 28;
    const int BlackQueue = 3900, RingQueue = 3990;       // on desktop your own menu is at 4000, over both
    const int BlackQueueUnderMenus = 2990;               // in VR it is at the ordinary 3000

    class Ring { public Slot slot = null!; public PBS_IntersectSpecular mat = null!; public float radius, reach, strength; public colorX color; public bool live; }
    class Ear { public User user = null!; public AudioOutput? output; public IWorldAudioDataSource source = null!; public VolumeMeter meter = null!; public Slot slot = null!; public double next; public bool seen; }

    readonly World world;
    readonly Slot holder, black;
    readonly Projection360Material blackMat;
    readonly SphereMesh sphere;
    readonly List<Ring> rings = new();
    readonly List<Ear> ears = new();
    readonly Dictionary<User, double> nextScan = new();

    public Blindness(World w)
    {
        world = w;
        holder = world.AddLocalSlot("Basaultus blindness", false);
        sphere = holder.AttachComponent<SphereMesh>();
        sphere.Radius.Value = 1f; sphere.Segments.Value = 72; sphere.Rings.Value = 36;

        // black: a sphere around your head, painted over the finished picture
        black = holder.AddLocalSlot("Black", false);
        blackMat = Draw.Cover(black, BlackQueue);
        blackMat.Tint.Value = new colorX(0f, 0f, 0f, 1f);
        blackMat.Exposure.Value = 0f;
        Draw.Show(black, sphere, blackMat);
    }

    public void Destroy() { if (!holder.IsRemoved) holder.Destroy(); }

    public void Update(UserRoot root, bool ownVoice)
    {
        float scale = MathX.Max(root.GlobalScale, 1e-3f), dt = world.Time.Delta;
        double now = world.Time.WorldTime;
        black.GlobalPosition = world.LocalUserViewPosition;
        black.GlobalScale = float3.One * scale;

        // your own menu has to stay readable, or you couldn't switch this off again: while it's open the black goes in behind it
        int queue = root.GetRegisteredComponent<ContextMenu>()?.IsVisible == true ? BlackQueueUnderMenus : BlackQueue;
        if (blackMat.RenderQueue.Value != queue) blackMat.RenderQueue.Value = queue;

        Scan(now, ownVoice);
        Listen(now);
        Spread(dt);
    }

    // every sound source on every player gets a volume meter of our own; one player per frame, each about once a second
    void Scan(double now, bool ownVoice)
    {
        User? due = null;
        foreach (var u in world.AllUsers)
            if (!nextScan.TryGetValue(u, out var t) || now >= t || t > now + 5) { due = u; break; }
        if (due == null) return;
        nextScan[due] = now + 1;
        foreach (var gone in nextScan.Keys.Where(u => u.IsRemoved).ToList()) nextScan.Remove(gone);

        foreach (var e in ears) if (e.user == due) e.seen = false;
        bool me = due == world.LocalUser;
        if (due.Root != null && (!me || ownVoice))
        {
            var voice = due.Root.GetRegisteredComponent<AvatarVoiceInfo>()?.AudioSource.Target;
            int n = 0;
            foreach (var o in due.Root.Slot.GetComponentsInChildren<AudioOutput>(o => o.Enabled && o.Source.Target != null))
            {
                if (me && o.Source.Target != voice) continue;                       // of your own sounds, only your voice
                if (o.Source.Target is not { } source || (source != voice && n++ >= 8)) continue;
                Track(due, o, source, o.Slot);
            }
            if (voice != null && !ears.Any(e => e.seen && e.user == due && e.source == voice)) Track(due, null, voice, due.Root.HeadSlot ?? due.Root.Slot);
        }
        foreach (var e in ears.Where(e => e.user.IsRemoved || (e.user == due && !e.seen)).ToList()) { if (!e.meter.IsRemoved) e.meter.Destroy(); ears.Remove(e); }
    }

    void Track(User user, AudioOutput? output, IWorldAudioDataSource source, Slot slot)
    {
        var e = ears.FirstOrDefault(x => x.user == user && x.source == source && x.output == output);
        if (e == null)
        {
            var meter = holder.AttachComponent<VolumeMeter>();
            meter.Source.Target = source;
            ears.Add(e = new Ear { user = user, output = output, source = source, meter = meter });
        }
        e.slot = slot; e.seen = true;
    }

    void Listen(double now)
    {
        float threshold = MathX.Max(SensesMod.Get(SensesMod.Threshold, 0.008f), 1e-4f);
        foreach (var e in ears)
        {
            if (e.slot.IsRemoved || e.meter.IsRemoved || now < e.next && e.next < now + 5) continue;
            float level = e.meter.Volume.Value * (e.output != null && !e.output.IsRemoved ? MathX.Clamp01(e.output.Volume.Value) : 1f);
            if (float.IsNaN(level) || level < threshold) continue;
            // quiet talk about 0.4, a shout 1; steady talk sends a train of rings, faster when louder
            float strength = MathX.Clamp01(0.3f + 0.25f * MathX.Log10(level / threshold));
            e.next = now + MathX.Lerp(0.5f, 0.2f, strength);
            Emit(e.slot.GlobalPosition, strength, e.user == world.LocalUser ? new colorX(1f, 0.45f, 0.08f, 1f) : new colorX(0.25f, 0.85f, 1f, 1f));
        }
    }

    void Emit(float3 at, float strength, colorX color)
    {
        var r = rings.FirstOrDefault(x => !x.live);
        if (r == null)
        {
            if (rings.Count >= MaxRings) return;
            r = new Ring { slot = holder.AddLocalSlot("Ring", false) };
            var m = r.mat = r.slot.AttachComponent<PBS_IntersectSpecular>();
            m.AlbedoColor.Value = new colorX(0f, 0f, 0f, 0f);
            m.EmissiveColor.Value = new colorX(0f, 0f, 0f, 0f);
            m.SpecularColor.Value = new colorX(0f, 0f, 0f, 0f);
            m.IntersectAlbedoColor.Value = new colorX(0f, 0f, 0f, 0f);      // no base colour at all: the glow simply adds to what's there
            m.Culling.Value = Culling.Off;
            m.RenderQueue.Value = RingQueue;
            Draw.Show(r.slot, sphere, m);
            rings.Add(r);
        }
        r.live = true; r.radius = 0.05f; r.strength = strength; r.color = color;
        r.reach = 4f + MathX.Max(1f, SensesMod.Get(SensesMod.RingReach, 22f)) * strength * MathX.Sqrt(strength);
        r.slot.GlobalPosition = at;
        r.slot.ActiveSelf = true;
    }

    void Spread(float dt)
    {
        float speed = MathX.Clamp(SensesMod.Get(SensesMod.RingSpeed, 9f), 0.5f, 60f);
        foreach (var r in rings)
        {
            if (!r.live) continue;
            r.radius += speed * dt;
            float left = 1f - r.radius / r.reach;
            if (left <= 0f) { r.live = false; r.slot.ActiveSelf = false; continue; }
            r.slot.GlobalScale = float3.One * r.radius;
            // a crisp front with a fading trail behind it, a little wider the further it has come
            float glow = r.strength * left * MathX.Sqrt(left), trail = 0.22f + 0.03f * r.radius;
            r.mat.BeginTransitionStart.Value = 0f; r.mat.BeginTransitionEnd.Value = 0.025f;
            r.mat.EndTransitionStart.Value = 0.05f; r.mat.EndTransitionEnd.Value = trail;
            r.mat.IntersectEmissiveColor.Value = new colorX(r.color.r * glow * 1.6f, r.color.g * glow * 1.6f, r.color.b * glow * 1.6f, 1f);
        }
    }
}

// ================================================================================================ printed eye view
class EyeView
{
    const float Distance = 3f, HalfIpd = 0.0315f;         // the picture hangs this far ahead, in your own scale (a real person's metres)
    const float TinyAngle = 3f;                           // see below
    const int PictureQueue = 3950;                        // over everything in the world, under your desktop menu (4000)

    readonly UserRoot root;
    readonly Slot holder, screen, camL, camR;
    readonly Projection360Material mat;
    readonly QuadMesh quad;
    readonly RenderTextureProvider texture;
    readonly Camera left, right;
    Slot? hiddenMenu;

    public EyeView(UserRoot r)
    {
        root = r;
        // on the head, so picture and cameras turn with it in the very same frame. In VR the renderer uses an even newer head
        // pose than we have; the picture stays put in the world meanwhile, so turning your head doesn't make it swim.
        holder = root.HeadSlot.AddLocalSlot("Basaultus eye view", false);
        texture = holder.AttachComponent<RenderTextureProvider>();
        texture.WrapModeU.Value = texture.WrapModeV.Value = TextureWrapMode.Clamp;

        // Projection360 is meant for 360 degree photos. In Perspective mode with a tiny angle, both on the photo and on the mesh, its
        // sphere is flat: it shows the picture as it is, black outside it, with a separate picture for each eye.
        screen = holder.AddLocalSlot("Picture", false);
        quad = screen.AttachComponent<QuadMesh>();
        quad.UVScale.Value = float2.One * 3f; quad.UVOffset.Value = float2.One * -1f;       // three times as big as the picture: the rest is black
        mat = Draw.Cover(screen, PictureQueue);
        mat.Projection.Value = Projection360Material.Mode.Perspective;
        mat.FieldOfView.Value = mat.PerspectiveFieldOfView.Value = float2.One * TinyAngle;
        mat.OutsideMode.Value = Projection360Material.Outside.Color;
        mat.OutsideColor.Value = new colorX(0f, 0f, 0f, 1f);
        mat.Texture.Target = texture;
        Draw.Show(screen, quad, mat);

        camL = holder.AddLocalSlot("Left", false); camR = holder.AddLocalSlot("Right", false);
        left = Eye(camL); right = Eye(camR);
    }

    Camera Eye(Slot s)
    {
        var c = s.AttachComponent<Camera>();
        c.Projection.Value = CameraProjection.Perspective;
        c.Clear.Value = CameraClearMode.Skybox;
        c.Depth.Value = -100f;                             // before your own view, so the picture is never a frame behind
        c.DoubleBuffered.Value = true;                     // each eye drawn on its own, then copied into its half
        c.UseTransformScale.Value = false;
        c.Postprocessing.Value = false; c.ScreenSpaceReflections.Value = false; c.MotionBlur.Value = false;
        c.RenderShadows.Value = true;
        c.RenderPrivateUI = true;                          // your own menus and laser
        c.RenderTexture.Target = texture;
        c.ExcludeRender.Add(screen);
        return c;
    }

    public void Destroy() { if (!holder.IsRemoved) holder.Destroy(); }

    static void Set<T>(IField<T> f, T v) { if (!EqualityComparer<T>.Default.Equals(f.Value, v)) f.Value = v; }

    public void Update(Slot eyeL, Slot eyeR)
    {
        if (holder.IsRemoved || holder.Parent != root.HeadSlot) throw new InvalidOperationException("the head changed");
        bool vr = root.World.InputInterface.VR_Active;
        float scale = MathX.Max(root.GlobalScale, 1e-3f);
        float fov = vr ? MathX.Clamp(SensesMod.Get(SensesMod.EyeFov, 110f), 60f, 140f) : MathX.Clamp(SensesMod.Get(SensesMod.EyeFovDesktop, 90f), 40f, 130f);
        int res = (int)MathX.Clamp(SensesMod.Get(SensesMod.EyeResolution, 2048), 256, 4096);
        // VR: two square pictures side by side. Desktop: one picture twice as wide as high.
        Set(texture.Size, new int2(res * 2, res));
        Set(left.Viewport, vr ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f));
        Set(right.Viewport, new Rect(0.5f, 0f, 0.5f, 1f));
        if (right.Enabled != vr) right.Enabled = vr;

        // your desktop menu is drawn over the picture anyway: don't show it a second time in it
        var menu = vr ? null : root.GetRegisteredComponent<ContextMenu>()?.Slot;
        if (menu != hiddenMenu)
        {
            hiddenMenu = menu;
            foreach (var c in new[] { left, right }) { c.ExcludeRender.Clear(); c.ExcludeRender.Add(screen); if (menu != null) c.ExcludeRender.Add(menu); }
        }

        holder.GlobalPosition = root.ViewPosition;
        holder.GlobalRotation = root.ViewRotation;
        holder.GlobalScale = float3.One * scale;
        // the body has already been posed this frame, so these are the printed eyes where they will be drawn
        camL.GlobalPosition = eyeL.GlobalPosition; camR.GlobalPosition = eyeR.GlobalPosition;
        // turned a little outward, the way the printed eyes sit on the round sides of the snout (the one desktop eye keeps looking ahead)
        float outward = vr ? MathX.Clamp(SensesMod.Get(SensesMod.EyeOutward, 6f), 0f, 25f) : 0f;
        camL.LocalRotation = floatQ.Euler(0f, -outward, 0f); camR.LocalRotation = floatQ.Euler(0f, outward, 0f);
        foreach (var c in new[] { left, right })
        {
            Set(c.FieldOfView, fov);
            Set(c.NearClipping, 0.01f * scale); Set(c.FarClipping, 4096f);
        }

        // what's straight ahead of a camera is shown straight ahead of that eye, so far things sit at infinity as they should
        float high = 2f * Distance * MathX.Tan(fov * 0.5f * MathX.Deg2Rad), wide = vr ? high : high * 2f;
        float shift = vr ? HalfIpd / wide : 0f, used = 1f - 2f * shift - 0.004f, edge = (1f - used) * 0.5f, half = vr ? 0.5f : 1f;
        screen.LocalPosition = new float3(0f, 0f, Distance); screen.LocalRotation = floatQ.Identity;
        Set(quad.Size, new float2(wide, high) * (3f * used));
        Set(mat.StereoTextureTransform, vr);
        Set(mat.TextureScale, new float2(half * used, used)); Set(mat.TextureOffset, new float2(half * (edge + shift), edge));
        Set(mat.RightEyeTextureScale, new float2(half * used, used)); Set(mat.RightEyeTextureOffset, new float2(0.5f + half * (edge - shift), edge));
    }
}
