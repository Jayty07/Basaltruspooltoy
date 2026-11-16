"""Loads the avatar FBX into convenient numpy arrays (world space, cm)."""
import numpy as np
import fbxscene

FBX = "/mnt/user-data/uploads/c4952c22-Basaultus_Pooltoy_v2.fbx"


def mesh_world_matrix(sc):
    mesh = [m for m in sc["models"].values() if m["type"] == "Mesh"][0]
    return fbxscene.local_matrix(mesh)


def load(path=FBX):
    sc = fbxscene.load(path)
    Wm = mesh_world_matrix(sc)
    v = sc["verts"]
    vw = (np.c_[v, np.ones(len(v))] @ Wm.T)[:, :3]
    tri_pv = sc["tri_pv"]
    pv_vert = sc["pv_vert"]
    tris = pv_vert[tri_pv]  # (N,3) vertex indices
    tri_uv = sc["uv"][sc["uvidx"][tri_pv]]  # (N,3,2)
    nrm = sc["nrm"][sc["nidx"]]  # per polygon-vertex normal (local)
    R = Wm[:3, :3]
    nrm_w = nrm @ np.linalg.inv(R).T
    nrm_w /= np.linalg.norm(nrm_w, axis=1, keepdims=True)
    tri_n = nrm_w[tri_pv]  # (N,3,3)

    # skin weights
    models = sc["models"]
    bones = []
    bone_index = {}
    for c in sc["clusters"]:
        if c["bone"] is None:
            continue
        bone_index[c["bone"]] = len(bones)
        bones.append(c["bone"])
    nv = len(v)
    Wt = np.zeros((nv, len(bones)), np.float32)
    for c in sc["clusters"]:
        if c["bone"] is None:
            continue
        j = bone_index[c["bone"]]
        Wt[c["idx"], j] += c["w"].astype(np.float32)
    s = Wt.sum(1, keepdims=True)
    Wt = Wt / np.maximum(s, 1e-8)
    bone_names = [models[b]["name"] for b in bones]
    bw = fbxscene.world_matrices(sc)
    bone_pos = {models[m]["name"]: bw[m][:3, 3] for m in models if models[m]["type"] == "LimbNode"}
    bone_mat = {models[m]["name"]: bw[m] for m in models if models[m]["type"] == "LimbNode"}
    parent = {}
    for m in models.values():
        if m["type"] == "LimbNode":
            p = m["parent"]
            parent[m["name"]] = models[p]["name"] if p is not None and models[p]["type"] == "LimbNode" else None
    return {
        "sc": sc,
        "verts": vw,
        "tris": tris,
        "tri_uv": tri_uv,
        "tri_n": tri_n,
        "tri_pv": tri_pv,
        "weights": Wt,
        "bone_names": bone_names,
        "bone_pos": bone_pos,
        "bone_mat": bone_mat,
        "bone_parent": parent,
        "unweighted": (s[:, 0] < 1e-6),
    }
