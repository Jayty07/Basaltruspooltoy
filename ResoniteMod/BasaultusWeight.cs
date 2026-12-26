// How the Basaultus pooltoy moves with things on him, run by whoever wears him (see BasaultusSenses.cs for the mod itself and
// Editor/BasaultusResonitePaws.cs in the Unity kit for what the avatar carries):
//
//  Slower   BAS_Weight holds one slot per restriction, active while it's on, with a number: the share of his walking speed that one leaves him. The mod
//           multiplies all that are on, so every further one makes him slower. He can always creep. Turning, falling, being towed and teleporting
//           stay as they are.
//  Paws     with the bapper paws on, his pointer comes out of the stiff paw. In a world the avatar does that by itself, but the dash goes back to the bare
//           controller as soon as the pointer is more than 0.3 m or 45 degrees away from it. Not while BAS_PawPointer is active.
//
// Both only look at the world he's in right now, and only at his own avatar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Elements.Core;
using FrooxEngine;
using HarmonyLib;
using ResoniteModLoader;

namespace BasaultusSenses;

public class Weight
{
    public static float Share { get; private set; } = 1f;          // of his walking speed
    public static bool Paws { get; private set; }

    readonly World world;
    readonly List<(Slot slot, ValueField<float> left)> parts = new();
    Slot? holder, pointer;
    double nextLook;

    internal Weight(World w) { world = w; }

    public void Update(UserRoot root, bool slow, bool paws)
    {
        double now = world.Time.WorldTime;
        if (now >= nextLook || nextLook > now + 10) { nextLook = now + 2; Look(root); }
        if (world.Focus != World.WorldFocus.Focused) return;
        float k = 1f;
        if (slow && holder is { IsRemoved: false })
            foreach (var (slot, left) in parts)
                if (!slot.IsRemoved && slot.IsActive && !left.IsRemoved && left.Value.Value is >= 0f and < 1f and var share) k *= share;      // NaN and nonsense don't count
        Share = MathX.Max(MathX.Clamp(SensesMod.Get(SensesMod.Slowest, 0.12f), 0.02f, 1f), k);
        Paws = paws && pointer is { IsRemoved: false, ActiveSelf: true };
    }

    public static void Reset() { Share = 1f; Paws = false; }

    void Look(UserRoot root)
    {
        if (holder is { IsRemoved: false } && holder.ActiveUserRoot == root) return;
        parts.Clear(); pointer = null;
        holder = root.Slot.FindChildInHierarchy("BAS_Weight");
        if (holder == null) return;
        foreach (var f in holder.GetComponentsInChildren<ValueField<float>>()) if (f.Slot != holder) parts.Add((f.Slot, f));
        pointer = root.Slot.FindChildInHierarchy("BAS_PawPointer");
    }

    // ---- walking and flying: what the sticks or keys say, made smaller
    public static float3? Slowed(float3? move) => Share < 1f && move is { } m ? m * Share : move;

    [HarmonyPatch(typeof(VR_LocomotionDirection), nameof(VR_LocomotionDirection.Evaluate))]
    internal static class SlowInVR { static void Postfix(ref float3? __result) => __result = Slowed(__result); }

    [HarmonyPatch(typeof(ScreenLocomotionDirection), nameof(ScreenLocomotionDirection.Evaluate))]
    internal static class SlowOnDesktop { static void Postfix(ref float3? __result) => __result = Slowed(__result); }

    // ---- the dash's pointer: how far (in his own metres) and how many degrees it may be from the bare controller
    public static float Far() => Paws ? 10f : 0.3f;
    public static float Wide() => Paws ? 360f : 45f;

    [HarmonyPatch(typeof(InteractionHandler), "UpdateUserspaceToolOffsets")]
    internal static class PointInTheDash
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) => Loosen(code.ToList());
    }

    // the two limits are plain numbers in the engine's code: each is swapped for a question to us. If they aren't there exactly once, nothing is touched
    public static List<CodeInstruction> Loosen(List<CodeInstruction> code)
    {
        int At(float v) { var i = Enumerable.Range(0, code.Count).Where(i => code[i].opcode == OpCodes.Ldc_R4 && code[i].operand is float f && f == v).ToList(); return i.Count == 1 ? i[0] : -1; }
        int far = At(0.3f), wide = At(45f);
        if (far < 0 || wide < 0) { ResoniteMod.Error("BasaultusSenses: this Resonite handles the dash's pointer differently, it stays with the controller while the paws are on"); return code; }
        foreach (var (i, ask) in new[] { (far, nameof(Far)), (wide, nameof(Wide)) })
        {
            code[i].opcode = OpCodes.Call;
            code[i].operand = typeof(Weight).GetMethod(ask, BindingFlags.Public | BindingFlags.Static);
        }
        return code;
    }
}
