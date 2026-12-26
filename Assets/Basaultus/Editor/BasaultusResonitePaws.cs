// Basaultus pooltoy -> Resonite: the bapper paws, and how his restraints slow him down.
//
// Stiff paws:   each paw rides on a bone of its own at the wrist (BAS_PawBendL / R on the forearm). It turns towards where his hand points, but only by
//               a third of the way and never more than about 19 degrees, and it gets there slowly, like thick rubber. Rolling the forearm turns it fully.
//               Built from plain Resonite parts, so everybody sees the same.
// Pointer:      Resonite's laser and context menu start at the avatar's tool anchor on the hand. While the paws are on, that anchor sits on the front
//               of the paw and looks where the paw looks. The dash's pointer would go back to the bare controller (the paw's front is too far from it):
//               the BasaultusSenses mod keeps it on the paw while BAS_PawPointer is active.
// Slowdown:     BAS_Weight holds one slot per restriction, active while it's on, with the share of his speed it leaves him; the BasaultusSenses mod
//               multiplies those that are on and walks him that much slower. Without the mod nothing here slows him.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        partial class ResoMenu
        {
            public string paws, latex, visor, gear, limbsWalk;
            public readonly List<(string limb, string field)> capped = new List<(string, string)>();        // which limbs are off
            public string[] CutOff(string side) => capped.Where(c => c.limb == "Arm" + side || c.limb == "Shoulder" + side).Select(c => c.field).ToArray();
            // something worn on a hand: seen while it's on, unless something else covers it or the arm is off
            public void Worn(string on, RNode node, string what, params string[] hidden)
            {
                string off = Join(what + " hidden", false, hidden); if (off == null || boolDriverBool == null) { Copy(on, node.activeId, what + " shows"); return; }
                string d = link.AddComponent(state, boolDriverBool, J("TargetField", Ref(node.activeId), "FalseValue", RB(false), "TrueValue", RB(false)), what + " shows");
                Copy(on, link.MemberId(d, "FalseValue"), what + " -> shown"); Copy(off, link.MemberId(d, "State"), what + " hides");
            }
        }

        const float PawBend = 0.34f;                         // how much of the hand's sideways reach the paw follows
        const float PawBendSpeed = 2.2f, PawRollSpeed = 5f;  // how quickly (per second): bending is slow work, rolling goes along

        static void ResoPaws(ResoMenu m, VRCAvatarDescriptor desc, Animator anim)
        {
            var link = m.link;
            foreach (var sd in new[] { "L", "R" }) m.Worn(m.paws, m.find(Prefix + "BapperPaw" + sd), (sd == "L" ? "left" : "right") + " paw", m.CutOff(sd).Append(m.binder).ToArray());
            m.Set(m.Item(m.rsub, "Put on bapper paws", ResoDark), m.paws, true, "paws on");
            Padlock(m, Prefix + "PawPadlockL", m.paws, "left paw padlock"); Padlock(m, Prefix + "PawPadlockR", m.paws, "right paw padlock");

            string look = link.ResolveType("LookAt"), smooth = link.ResolveType("SmoothValue", "float3"), pickQ = link.ResolveType("BooleanValueDriver", "floatQ"); int stiff = 0, pointers = 0;
            foreach (bool left in new[] { true, false })
            {
                string sd = left ? "L" : "R", what = (left ? "left" : "right") + " paw";
                var hand = HumanBone(anim, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform bend = FindDeep(desc.transform, Prefix + "PawBend" + sd), tip = FindDeep(desc.transform, Prefix + "PawTip" + sd), fore = bend != null ? bend.parent : null;
                RNode hn = hand != null ? m.find(hand.name) : null, fn = fore != null ? m.find(fore.name) : null, bn = m.find(Prefix + "PawBend" + sd), tn = m.find(Prefix + "PawTip" + sd);
                if (look == null || smooth == null || tip == null || hn == null || fn == null || bn == null || tn == null) { RLog($"  {what}: a bone or a type is missing, it follows the forearm only"); continue; }

                // out of the paw and across it, from the hand's point of view: with his wrist straight the paw sits just as it was modelled
                Vector3 along = hand.InverseTransformDirection(tip.forward), side = hand.InverseTransformDirection(tip.right);
                float reach = Vector3.Distance(tip.position, bend.position), inHand = reach / Mathf.Max(hand.lossyScale.x, 1e-9f), inFore = reach / Mathf.Max(fore.lossyScale.x, 1e-9f);
                Vector3 f = fore.InverseTransformDirection(tip.forward), r = fore.InverseTransformDirection(tip.right); var rest = Quaternion.LookRotation(f, r);
                string points = m.Slot(hn.id, "Paw points", along * inHand, Quaternion.identity, Vector3.one), sideways = m.Slot(hn.id, "Paw side", side * inHand, Quaternion.identity, Vector3.one);
                // seen from the forearm: where the hand points, and which way round it is
                string wrist = m.Slot(fn.id, Prefix + "PawWrist" + sd, bn.pos, rest, Vector3.one), plain = m.Slot(fn.id, Prefix + "PawRoll" + sd, bn.pos, Quaternion.identity, Vector3.one);
                string seen = m.Slot(wrist, "Hand", Vector3.forward * inFore, Quaternion.identity, Vector3.one), roll = m.Slot(plain, "Hand side", r * inFore, Quaternion.identity, Vector3.one);
                m.Follow(seen, points, what + ": where the hand points"); m.Follow(roll, sideways, what + ": how the hand is rolled");
                // the same, sideways reach shrunk: the paw looks there
                string less = m.Slot(wrist, "Rubber", Vector3.forward * inFore, Quaternion.identity, new Vector3(PawBend, PawBend, 0.0001f)), goal = m.Slot(less, "Paw goal", Vector3.zero, Quaternion.identity, Vector3.one);
                string ease = link.AddComponent(m.state, smooth, J("TargetValue", RF3(Vector3.forward * inFore), "Speed", RF(PawBendSpeed), "WriteBack", RB(false), "Value", Ref(SlotFields(link, goal).pos)), what + " bends slowly");
                m.Copy("float3", SlotFields(link, seen).pos, link.MemberId(ease, "TargetValue"), what + " follows the hand");
                string la = link.AddComponent(bn.id, look, J("Target", Ref(goal), "Up", RF3(r), "RotationOffset", RQ(Quaternion.Inverse(rest) * bend.localRotation), "_target", Ref(bn.rotId)), what + " looks there");
                string easeRoll = link.AddComponent(m.state, smooth, J("TargetValue", RF3(r * inFore), "Speed", RF(PawRollSpeed), "WriteBack", RB(false), "Value", Ref(link.MemberId(la, "Up"))), what + " rolls along");
                m.Copy("float3", SlotFields(link, roll).pos, link.MemberId(easeRoll, "TargetValue"), what + " follows the roll"); stiff++;

                // the laser and the context menu come out of the paw
                var anchor = Anchor(hn); if (anchor?.posId == null || anchor.rotId == null || pickQ == null || m.boolDriverFloat3 == null) { RLog($"  {what}: no tool anchor on the hand, the pointer stays with the hand"); continue; }
                string front = m.Slot(anchor.parent.id, "Paw front", anchor.pos, anchor.rot, Vector3.one); m.Follow(front, tn.id, what + ": its front"); var at = SlotFields(link, front);
                string dp = link.AddComponent(m.state, m.boolDriverFloat3, J("TargetField", Ref(anchor.posId), "FalseValue", RF3(anchor.pos), "TrueValue", RF3(anchor.pos)), what + ": pointer place");
                string dr = link.AddComponent(m.state, pickQ, J("TargetField", Ref(anchor.rotId), "FalseValue", RQ(anchor.rot), "TrueValue", RQ(anchor.rot)), what + ": pointer direction");
                m.Copy("float3", at.pos, link.MemberId(dp, "TrueValue"), what + ": pointer at its front"); m.Copy("floatQ", at.rot, link.MemberId(dr, "TrueValue"), what + ": pointer looks along it");
                foreach (var d in new[] { dp, dr }) m.Copy(m.paws, link.MemberId(d, "State"), what + " on -> pointer"); pointers++;
            }
            if (pointers > 0) m.Marker(m.sys, "BAS_PawPointer", m.paws);
            RLog($"bapper paws: {stiff} of 2 stiff wrists, {pointers} of 2 pointers come out of the paws");

            // Resonite's own anchor for lasers and tools on this hand
            RNode Anchor(RNode n)
            {
                foreach (var c in n.comps.Where(c => c.type.EndsWith("AvatarToolAnchor")))
                    if (Str(Get(link.Component(c.id), "members", "AnchorPoint"), "value") is "Tool" or "Tooltip") return n;
                foreach (var ch in n.children) if (Anchor(ch) is RNode a) return a;
                return null;
            }
        }

        // what each restriction leaves of his walking speed
        static void ResoSlowdown(ResoMenu m, string blindfold)
        {
            var link = m.link; string on = m.Bool("Restraints slow me down", true), holder = m.Marker(m.sys, "BAS_Weight", on); int n = 0;
            void Weigh(string parent, string name, string field, float share)
            {
                if (field == null || parent == null) return;
                string s = m.Marker(parent, name, field); link.AddComponent(s, m.vfFloat, J("Value", RF(share)), name + ": share of his speed"); n++;
            }
            Weigh(holder, "Arm binder", m.binder, 0.75f); Weigh(holder, "Ball mitts", m.mitts, 0.88f); Weigh(holder, "Bapper paws", m.paws, 0.82f); Weigh(holder, "Posture collar", m.collar, 0.85f);
            Weigh(holder, "Hobble", m.hobble, 0.4f); Weigh(holder, "Leash", m.leash, 0.92f); Weigh(holder, "Blindfold", blindfold, 0.88f); Weigh(holder, "Menu lock", m.menuLock, 0.95f);
            foreach (var (limb, field) in m.capped) Weigh(holder, "Cap " + limb, field, limb.StartsWith("Leg") ? 0.7f : 0.93f);
            if (m.limbsWalk != null)
            {
                string s = link.AddSlot(holder, "Limbs restricted"), v = link.AddComponent(s, m.vfFloat, J("Value", RF(1f)), "limbs restricted: share of his speed");
                m.Copy("float", m.limbsWalk, link.MemberId(v, "Value"), "restriction level -> walking"); n++;
            }
            // the Restrainite board: every switch a little. They only count while others may control him
            if (m.allow != null && m.panelState.Count > 0)
            {
                string board = m.Marker(holder, "Control panel", m.allow);
                foreach (var (key, field) in m.panelState) if (key != "Blindfold" && key != "Freeze") Weigh(board, "Panel " + key, field, 0.95f);
            }
            m.Toggle(m.Item(m.rsub, "Restraints slow me down", ResoGrey), on, "slowing down");
            RLog($"slowing down: {n} things count (needs the BasaultusSenses mod on the wearer's PC)");
        }
    }
}
