// Basaultus > Vision in Resonite: blindness with echo rings, and the printed eye view. The effects themselves need the BasaultusSenses
// mod on the wearer's PC (ResoniteMod/ in the repository: an avatar can't hear other players' voices, nor show each eye its own camera).
// The avatar carries what the mod looks for:
//   BAS_Senses / Blind, EyeView, OwnVoice   active = switched on
//   BAS_EyeL, BAS_EyeR                      the printed eyes, on the head bone
// Without the mod these switches do nothing.
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        // 1.5 cm out from the printed eyes (model cm), clear of the skin when he's inflated
        static readonly Vector3 SenseEyeL = new Vector3(12.47f, 234.95f, 34.81f), SenseEyeR = new Vector3(-12.47f, 234.95f, 34.81f);

        // `blindfold`: the control panel's switch (already off when others may not control him), or null
        static void ResoSenses(ResoMenu m, VRCAvatarDescriptor desc, Animator anim, Vector3 right, Vector3 up, Vector3 fwd, float s, float xs, string blindfold)
        {
            var link = m.link;
            JObj B(bool v) => J("$type", "bool", "value", v);
            string holder = link.AddSlot(m.sys, "BAS_Senses");
            string Switch(string name)
            {
                string slot = link.AddSlot(holder, name);
                return link.SlotActiveId(slot);
            }
            string menu = m.Submenu(m.menu, "Vision", ResoOrange);
            string Toggle(string label, bool value)
            {
                string f = m.Bool("Vision " + label, value);
                string it = m.Item(menu, label, ResoOrange);
                link.AddComponent(it, m.toggle, J("TargetValue", Ref(f)), "toggle " + label);
                return f;
            }

            // blind = his own switch, or the panel's blindfold
            string own = Toggle("Blindness", false), blind = Switch("Blind");
            if (blindfold != null && blind != null && m.boolDriverBool != null)
            {
                string d = link.AddComponent(m.state, m.boolDriverBool, J("TargetField", Ref(blind), "TrueValue", B(true), "FalseValue", B(false)), "blindness");
                m.Copy(own, link.MemberId(d, "FalseValue"), "blindness: own switch");
                m.Copy(blindfold, link.MemberId(d, "State"), "blindness: blindfold");
            }
            else m.Copy(own, blind, "blindness");
            m.Copy(Toggle("My voice echoes too", true), Switch("OwnVoice"), "own voice echoes");
            m.Copy(Toggle("Printed eye view", false), Switch("EyeView"), "printed eye view");

            // the printed eyes
            var head = HumanBone(anim, HumanBodyBones.Head);
            var hn = head != null ? m.find(head.name) : null;
            if (hn == null) { RLog("vision: no head slot, so no printed eye view"); return; }
            foreach (var (name, cm) in new[] { ("BAS_EyeL", SenseEyeL), ("BAS_EyeR", SenseEyeR) })
            {
                var lp = head.InverseTransformPoint(ModelPoint(desc.transform, right, up, fwd, s, xs, cm));
                link.Op(J("$type", "addSlot", "data", J("id", link.NewId("eye"), "parent", Ref(hn.id), "name", J("$type", "string", "value", name),
                    "position", J("$type", "float3", "value", J("x", lp.x, "y", lp.y, "z", lp.z)))), name);
            }
            RLog("vision menu: blindness, printed eye view" + (blindfold != null ? ", and the panel's blindfold" : "") + ". They work once the BasaultusSenses mod is in Resonite's rml_mods folder.");
        }
    }
}
