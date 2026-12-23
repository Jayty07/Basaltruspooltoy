// The arm binder's pose (model cm). The binder and ball mitts themselves are in Model/Basaultus_Restraints.bytes, written by Blender/pack.py;
// the binder is modelled round the arms in exactly this pose, so change both together (UPD and AIM in Blender/posebody.py).
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        // upper arm direction from the shoulder, and the point the forearm aims at (left arm; the right one mirrors x)
        static readonly Vector3 BinderUpperDirL = new Vector3(0.12f, -0.52f, -0.846f), BinderHandAimL = new Vector3(5f, 163f, -92f);
    }
}
