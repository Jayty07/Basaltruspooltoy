// The parts of the Basaultus pooltoy that have to keep adding things up, run by whoever wears him (see BasaultusSenses.cs for the mod itself and
// Editor/BasaultusResoniteGear.cs in the Unity kit for what the avatar carries):
//
//  Air      BAS_Air's number is the air in him, -1 (flat) .. 0 (normal) .. 1 (full). The pump's handle adds to it by itself; here the open valve lets it
//           out, a head at the valve blows him up puff by puff, and the pin pops him.
//  Towing   another player holding the leash, or one of the vinyl handles, pulls him along once it's taut.
//  Touch    his controllers buzz when another player's hand presses into him.
//  Creaks   his elbows and knees creak like stretched vinyl as they bend, louder the faster he moves.
//
// Unlike the vision effects these are seen by everybody: the air is an ordinary synced value, sounds are played for all, and he really moves.
using System;
using System.Collections.Generic;
using System.Linq;
using Elements.Core;
using FrooxEngine;

namespace BasaultusSenses;

class Gear
{
    const float FullSeconds = 12f, FlatSeconds = 7f;      // valve: from full to normal, then from normal to flat
    const float PuffEvery = 0.8f, PuffAir = 0.05f, PuffFlat = 0.08f;
    const float MaxPull = 4f;                             // towing speed (m/s) at normal size

    // his body as rounded sticks between bones: thickness as a share of the bone's length
    static readonly (string a, string b, float r)[] Sticks =
    {
        ("spine", "spine.004", 0.55f), ("thigh.L", "shin.L", 0.65f), ("thigh.R", "shin.R", 0.65f), ("shin.L", "foot.L", 0.5f), ("shin.R", "foot.R", 0.5f), ("spine.005", "spine.017", 0.9f),
        ("upper_arm.L", "forearm.L", 0.65f), ("upper_arm.L.001", "forearm.L.001", 0.65f), ("forearm.L", "hand.L", 0.5f), ("forearm.L.001", "hand.L.001", 0.5f), ("spine.006", "spine.010", 0.25f),
    };

    readonly World world;
    readonly Dictionary<string, Slot> parts = new();
    readonly List<(DynamicBoneChain chain, Slot from, float slack)> lines = new();
    readonly Dictionary<(User, bool), (bool inside, float3 at, double next)> hands = new();
    readonly Random random = new();
    ValueField<float>? air;
    double nextLook, nextHiss, nextPuff, nextPop, nextWrite;
    float pending;                                        // air to let out at the next write

    public Gear(World w) { world = w; }

    public void Update(UserRoot root)
    {
        double now = world.Time.WorldTime;
        if (now >= nextLook || nextLook > now + 10) { nextLook = now + (parts.Count == 0 ? 3 : 2); Look(root); }
        if (air == null || air.IsRemoved) return;
        Air(root, now, MathX.Clamp(world.Time.Delta, 0f, 0.1f));
        Tow(root, MathX.Clamp(world.Time.Delta, 0f, 0.1f));
        Touch(root, now);
        Creaks(now, MathX.Clamp(world.Time.Delta, 0.001f, 0.1f));
    }

    Slot? Part(string name) => parts.TryGetValue(name, out var s) && !s.IsRemoved ? s : null;
    bool On(string name) => Part(name)?.ActiveSelf == true;

    void Look(UserRoot root)
    {
        if (parts.Count > 0 && parts.Values.All(s => !s.IsRemoved && s.ActiveUserRoot == root)) return;
        parts.Clear(); lines.Clear(); air = null;
        var holder = root.Slot.FindChildInHierarchy("BAS_Air");
        if (holder == null) return;
        parts["BAS_Air"] = holder; air = holder.GetComponent<ValueField<float>>();
        foreach (var n in new[] { "Valve", "CanFlat", "Mouth", "Pin", "Creaks", "Sounds" }) if (holder.FindChild(n) is { } s) parts[n] = s;
        foreach (var n in new[] { "BAS_Tow", "BAS_Touch", "BAS_Valve", "BAS_PinHook", "BAS_PinPoint", "BAS_LeashRing", "BAS_Leash0", "BAS_Leash1" }.Concat(Sticks.SelectMany(x => new[] { x.a, x.b })).Concat(Limbs.SelectMany(x => new[] { x.body, x.a, x.b, x.c })).Distinct())
            if (root.Slot.FindChildInHierarchy(n) is { } s) parts[n] = s;
        if (Part("BAS_LeashRing") is { } ring && Part("BAS_Leash0") is { } l0 && Part("BAS_Leash1") is { } l1 && l0.GetComponent<DynamicBoneChain>() is { } leash)
            lines.Add((leash, ring, 7f * MathX.Distance(l0.GlobalPosition, l1.GlobalPosition)));
        foreach (var c in root.Slot.GetComponentsInChildren<DynamicBoneChain>(c => c.Slot.Name != null && c.Slot.Name.StartsWith("BAS_Pull_"))) lines.Add((c, c.Slot, 0f));
    }

    // ------------------------------------------------------------------------------------------------ air
    void Air(UserRoot root, double now, float dt)
    {
        float a = air!.Value.Value, low = On("CanFlat") ? -1f : 0f;
        if (float.IsNaN(a)) { air.Value.Value = 0f; return; }
        bool mouth = On("Mouth") && Part("BAS_Valve") is { } v && world.AllUsers.Any(u => u != world.LocalUser && !u.IsRemoved && u.Root?.HeadSlot is { } h &&
                         MathX.Distance(h.GlobalPosition, v.GlobalPosition) < 0.35f * MathX.Clamp(u.Root.GlobalScale, 0.3f, 6f));
        if (mouth)
        {
            pending = 0f;
            if ((now >= nextPuff || nextPuff > now + 5) && a < 1f)
            {
                nextPuff = now + PuffEvery;
                air.Value.Value = a < 0f ? MathX.Min(0f, a + PuffFlat) : MathX.Min(1f, a + PuffAir);
                Play("puff", Part("BAS_Valve")!, 0.8f);
            }
        }
        else if (On("Valve") && a > low + 0.001f)
        {
            pending += dt / (a > 0f ? FullSeconds : FlatSeconds);
            if (now >= nextWrite || nextWrite > now + 1) { nextWrite = now + 0.1; air.Value.Value = MathX.Max(low, a - pending); pending = 0f; }      // ten steps a second are plenty: the avatar eases between them
            if (now >= nextHiss || nextHiss > now + 5) { nextHiss = now + 1.9; Play("hiss", Part("BAS_Valve"), 0.55f); }
        }
        else pending = 0f;

        // the pin only counts while somebody holds it
        if (On("Pin") && a > -0.6f && (now >= nextPop || nextPop > now + 10) && Part("BAS_PinPoint") is { } p && Part("BAS_PinHook")?.GetComponent<DynamicBoneChain>() is { IsGrabbed: true } && Depth(p.GlobalPosition, a) > 0f)
        {
            nextPop = now + 3; air.Value.Value = -1f;
            Play("pop", Part("spine.003") ?? Part("spine"), 1f);
        }
    }

    void Play(string kind, Slot? at, float volume, float pitch = 1f)
    {
        var clips = Part("Sounds")?.FindChild(kind)?.GetComponentsInChildren<StaticAudioClip>();
        if (clips == null || clips.Count == 0 || at == null) return;
        world.PlayOneShot(at.GlobalPosition, clips[random.Next(clips.Count)], volume, speed: pitch * (0.95f + 0.1f * (float)random.NextDouble()));
    }

    // how far inside him a point is (m), 0 or less = outside
    float Depth(float3 p, float a)
    {
        float best = float.MinValue, fat = a > 0f ? 1f + 0.3f * a : 1f + 0.4f * a;
        foreach (var (n0, n1, r) in Sticks)
        {
            if (Part(n0) is not { } s0 || Part(n1) is not { } s1) continue;
            float3 p0 = s0.GlobalPosition, d = s1.GlobalPosition - p0; float len2 = MathX.Dot(d, d); if (len2 < 1e-8f) continue;
            float t = MathX.Clamp01(MathX.Dot(p - p0, d) / len2);
            best = MathX.Max(best, r * fat * MathX.Sqrt(len2) - MathX.Distance(p, p0 + d * t));
        }
        return best;
    }

    // ------------------------------------------------------------------------------------------------ towing
    void Tow(UserRoot root, float dt)
    {
        if (!On("BAS_Tow")) return;
        float scale = MathX.Clamp(root.GlobalScale, 0.2f, 20f); float3 pull = float3.Zero;
        foreach (var (chain, from, slack) in lines)
        {
            if (chain.IsRemoved || from.IsRemoved || !chain.IsGrabbed || chain.Grabber is not { } g || g.Slot.ActiveUserRoot is not { } who || who == root) continue;
            float3 d = g.Slot.GlobalPosition - from.GlobalPosition; d = new float3(d.x, 0f, d.z);
            float far = MathX.Sqrt(MathX.Dot(d, d)), over = far - MathX.Max(slack, 0.35f * scale);
            if (over <= 0f) continue;                      // slack: he can stand and walk as he likes
            float3 v = d * (MathX.Min(MaxPull * scale, over * 3f) / far);
            if (MathX.Dot(v, v) > MathX.Dot(pull, pull)) pull = v;
        }
        if (MathX.Dot(pull, pull) < 1e-6f) return;
        if (root.GetRegisteredComponent<LocomotionController>()?.ActiveModule is PhysicalLocomotion walk)
        {
            var v = walk.LinearVelocity; float k = 1f - MathX.Exp(-8f * dt);          // catches up in about an eighth of a second; falling and jumping stay his own
            walk.LinearVelocity = new float3(v.x + (pull.x - v.x) * k, v.y, v.z + (pull.z - v.z) * k);
        }
        else root.Slot.GlobalPosition += pull * dt;                                   // flying, or no walking at all
    }

    // ------------------------------------------------------------------------------------------------ creaks
    // each limb: what it hangs on, its two bones and its end. Turning or walking as a whole doesn't count, only bending does
    static readonly (string body, string a, string b, string c)[] Limbs =
    {
        ("spine.003", "upper_arm.L", "forearm.L", "hand.L"), ("spine.003", "upper_arm.L.001", "forearm.L.001", "hand.L.001"),
        ("spine", "thigh.L", "shin.L", "foot.L"), ("spine", "thigh.R", "shin.R", "foot.R"),
    };
    readonly (float3 up, float3 low, float speed, float bent, float need, double next, bool known)[] creak = new (float3, float3, float, float, float, double, bool)[4];

    void Creaks(double now, float dt)
    {
        if (!On("Creaks")) return;
        for (int i = 0; i < Limbs.Length; i++)
        {
            var (n0, na, nb, nc) = Limbs[i]; ref var k = ref creak[i];
            if (Part(n0) is not { } body || Part(na) is not { } a || Part(nb) is not { } b || Part(nc) is not { } c) { k.known = false; continue; }
            float3 up = body.GlobalDirectionToLocal((b.GlobalPosition - a.GlobalPosition).Normalized), low = body.GlobalDirectionToLocal((c.GlobalPosition - b.GlobalPosition).Normalized);
            if (!k.known) { k = (up, low, 0f, 0f, 20f, now, true); continue; }
            float turned = MathX.Angle(k.up, up) + MathX.Angle(k.low, low); k.up = up; k.low = low;
            if (turned > 120f) continue;                   // a jump, not a movement (just equipped, or tracking came back)
            k.speed += (turned / dt - k.speed) * (1f - MathX.Exp(-12f * dt));
            if (k.speed < 25f) { k.bent *= MathX.Exp(-3f * dt); continue; }
            k.bent += turned;
            if (k.bent < k.need || (now < k.next && k.next < now + 2)) continue;
            float hard = MathX.Clamp01((k.speed - 25f) / 450f);
            Play("creak", b, 0.35f + 0.65f * hard, 0.86f + 0.22f * hard);
            k.bent = 0f; k.need = 26f + 34f * (float)random.NextDouble(); k.next = now + 0.22 + 0.25 * random.NextDouble();
        }
    }

    // ------------------------------------------------------------------------------------------------ touch
    void Touch(UserRoot root, double now)
    {
        if (!On("BAS_Touch") || !world.InputInterface.VR_Active) return;
        float a = air!.Value.Value;
        foreach (var gone in hands.Keys.Where(k => k.Item1.IsRemoved).ToList()) hands.Remove(gone);
        foreach (var u in world.AllUsers)
        {
            if (u == world.LocalUser || u.IsRemoved || u.Root is not { } r) continue;
            foreach (bool left in new[] { true, false })
            {
                if ((left ? r.LeftHandSlot : r.RightHandSlot) is not { } hand) continue;
                var p = hand.GlobalPosition; hands.TryGetValue((u, left), out var was);
                bool inside = Depth(p, a) > -0.04f * MathX.Clamp(r.GlobalScale, 0.3f, 6f);          // a hand's thickness
                bool moved = MathX.Distance(p, was.at) > 0.03f * r.GlobalScale;
                if (inside && (!was.inside || moved) && now >= was.next)
                {
                    // the controller on the side he's touched on, or both for the middle
                    float x = root.HeadSlot is { } h && Part("spine") is { } mid ? MathX.Dot(p - mid.GlobalPosition, h.Right) / MathX.Max(root.GlobalScale, 1e-3f) : 0f;
                    var kind = was.inside ? VibratePreset.Short : VibratePreset.Medium;
                    if (x < 0.12f && root.LeftHandSlot is { } l) HapticHelper.TryVibrate(l, kind);
                    if (x > -0.12f && root.RightHandSlot is { } q) HapticHelper.TryVibrate(q, kind);
                    hands[(u, left)] = (true, p, now + 0.18);
                }
                else hands[(u, left)] = (inside, inside && was.inside ? was.at : p, was.next);
            }
        }
    }
}
