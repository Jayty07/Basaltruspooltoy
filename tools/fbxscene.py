"""Extracts mesh, UVs, skeleton and skin weights from the parsed FBX."""
import numpy as np
import fbxparse


def props70(node):
    out = {}
    p70 = node.find("Properties70")
    if p70 is None:
        return out
    for p in p70.children:
        out[p.props[0]] = p.props[4:]
    return out


def clean(name):
    return name.split("\x00")[0]


def euler_xyz_to_mat(deg):
    # FBX default rotation order eEulerXYZ: R = Rz * Ry * Rx (applied X first)
    rx, ry, rz = np.radians(deg)
    cx, sx = np.cos(rx), np.sin(rx)
    cy, sy = np.cos(ry), np.sin(ry)
    cz, sz = np.cos(rz), np.sin(rz)
    Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


def load(path):
    root, ver = fbxparse.parse(path)
    objs = root.find("Objects")
    byid = {}
    for o in objs.children:
        byid[o.props[0]] = o
    # connections
    parent_of = {}
    children_of = {}
    conns = []
    for c in root.find("Connections").children:
        kind, src, dst = c.props[0], c.props[1], c.props[2]
        extra = c.props[3] if len(c.props) > 3 else None
        conns.append((kind, src, dst, extra))
        if kind == "OO":
            parent_of.setdefault(src, []).append(dst)
            children_of.setdefault(dst, []).append(src)

    scene = {"root": root, "byid": byid, "conns": conns, "parent_of": parent_of, "children_of": children_of}

    # ---- geometry
    geo = [o for o in objs.children if o.name == "Geometry"][0]
    verts = geo.find("Vertices").props[0].reshape(-1, 3)
    pvi = geo.find("PolygonVertexIndex").props[0]
    # polygons
    polys = []
    cur = []
    for i, v in enumerate(pvi):
        if v < 0:
            cur.append(~v)
            polys.append(cur)
            cur = []
        else:
            cur.append(v)
    uvl = geo.find("LayerElementUV")
    uv = uvl.find("UV").props[0].reshape(-1, 2)
    uvidx = uvl.find("UVIndex").props[0]
    nl = geo.find("LayerElementNormal")
    nrm = nl.find("Normals").props[0].reshape(-1, 3)
    nidx = nl.find("NormalsIndex").props[0] if nl.find("NormalsIndex") is not None else np.arange(len(pvi))
    # triangulate (fan), keeping polygon-vertex indices
    tri_pv = []
    start = 0
    for p in polys:
        n = len(p)
        for k in range(1, n - 1):
            tri_pv.append((start, start + k, start + k + 1))
        start += n
    tri_pv = np.array(tri_pv, dtype=np.int64)
    pv_vert = np.where(pvi < 0, ~pvi, pvi)
    scene.update(
        verts=verts,
        polys=polys,
        tri_pv=tri_pv,
        pv_vert=pv_vert,
        uv=uv,
        uvidx=uvidx,
        nrm=nrm,
        nidx=nidx,
        poly_sizes=np.array([len(p) for p in polys]),
    )

    # ---- models (bones)
    models = {}
    for o in objs.children:
        if o.name == "Model":
            p = props70(o)
            models[o.props[0]] = {
                "id": o.props[0],
                "name": clean(o.props[1]),
                "type": o.props[2],
                "T": np.array(p.get("Lcl Translation", (0, 0, 0)), float),
                "R": np.array(p.get("Lcl Rotation", (0, 0, 0)), float),
                "S": np.array(p.get("Lcl Scaling", (1, 1, 1)), float),
                "PreR": np.array(p.get("PreRotation", (0, 0, 0)), float),
                "PostR": np.array(p.get("PostRotation", (0, 0, 0)), float),
                "props": p,
            }
    for mid, m in models.items():
        par = [d for d in parent_of.get(mid, []) if d in models]
        m["parent"] = par[0] if par else None
    scene["models"] = models

    # ---- skin clusters
    clusters = []
    for o in objs.children:
        if o.name == "Deformer" and o.props[2] == "Cluster":
            idx = o.find("Indexes")
            w = o.find("Weights")
            tl = o.find("TransformLink").props[0].reshape(4, 4).T  # column-major -> row-major math
            t = o.find("Transform").props[0].reshape(4, 4).T
            # bone connected to cluster: bone -> cluster (OO src=bone, dst=cluster)
            bone = [s for s in children_of.get(o.props[0], []) if s in models]
            clusters.append({
                "name": clean(o.props[1]),
                "bone": bone[0] if bone else None,
                "idx": idx.props[0] if idx is not None else np.zeros(0, int),
                "w": w.props[0] if w is not None else np.zeros(0),
                "TransformLink": tl,
                "Transform": t,
            })
    scene["clusters"] = clusters

    # ---- bind pose
    pose = [o for o in objs.children if o.name == "Pose"]
    bind = {}
    if pose:
        for pn in pose[0].findall("PoseNode"):
            nid = pn.find("Node").props[0]
            mat = pn.find("Matrix").props[0].reshape(4, 4).T
            bind[nid] = mat
    scene["bind"] = bind
    return scene


def local_matrix(m):
    M = np.eye(4)
    R = euler_xyz_to_mat(m["PreR"]) @ euler_xyz_to_mat(m["R"]) @ np.linalg.inv(euler_xyz_to_mat(m["PostR"]))
    M[:3, :3] = R @ np.diag(m["S"])
    M[:3, 3] = m["T"]
    return M


def world_matrices(scene):
    models = scene["models"]
    cache = {}

    def wm(mid):
        if mid in cache:
            return cache[mid]
        m = models[mid]
        L = local_matrix(m)
        if m["parent"] is not None:
            W = wm(m["parent"]) @ L
        else:
            W = L
        cache[mid] = W
        return W

    for mid in models:
        wm(mid)
    return cache
