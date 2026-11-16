"""Builds Basaultus_Pooltoy_v3.fbx: original mesh + modelled stomach valve + 'MuscleInflate' blend shape."""
import numpy as np, copy, json
import fbxparse, fbxwrite, fbxscene, model

SRC = "/mnt/user-data/uploads/c4952c22-Basaultus_Pooltoy_v2.fbx"
OUT = "/home/claude/work"

VALVE_XY = (7.0, 143.0)          # world cm (x, y): character-left mid ab block
VALVE_UV_CENTER = (0.0605, 0.7158)
VALVE_UV_RADIUS = 0.028
SEG = 40

# lathe profile: (radius cm, height mode, value) -> 'surf' = offset above conformed body surface, 'base' = above base plane
PROFILE = [
    (3.30, "surf", -0.30), (3.30, "surf", 0.04), (3.22, "surf", 0.17), (3.05, "surf", 0.27),
    (2.60, "surf", 0.33), (2.00, "surf", 0.36), (1.58, "surf", 0.38),
    (1.36, "base", 0.62), (1.25, "base", 0.95), (1.24, "base", 1.70), (1.31, "base", 1.92),
    (1.40, "base", 2.08), (1.43, "base", 2.32), (1.39, "base", 2.55), (1.22, "base", 2.72),
    (0.85, "base", 2.80), (0.40, "base", 2.835), (0.0, "base", 2.845),
]


def ray_mesh(orig, d, v, tris):
    p0, p1, p2 = v[tris[:, 0]], v[tris[:, 1]], v[tris[:, 2]]
    e1 = p1 - p0; e2 = p2 - p0
    h = np.cross(d, e2)
    a = (e1 * h).sum(1)
    ok = np.abs(a) > 1e-9
    f = np.where(ok, 1.0 / np.where(ok, a, 1), 0)
    s = orig - p0
    u = f * (s * h).sum(1)
    q = np.cross(s, e1)
    vv = f * (q @ d)
    t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (vv >= 0) & (u + vv <= 1) & (t > 1e-6)
    if not hit.any():
        return None, None
    i = np.where(hit)[0][np.argmin(t[hit])]
    return orig + d * t[i], i


def build_valve(M):
    v = M["verts"]; tris = M["tris"]
    hit, ti = ray_mesh(np.array([VALVE_XY[0], VALVE_XY[1], 200.0]), np.array([0, 0, -1.0]), v, tris)
    base = hit
    # smooth normal: area-weighted face normals within 4.5 cm
    fc = v[tris].mean(1)
    fn = np.cross(v[tris[:, 1]] - v[tris[:, 0]], v[tris[:, 2]] - v[tris[:, 0]])
    near = np.linalg.norm(fc - base, axis=1) < 4.5
    n = fn[near].sum(0); n /= np.linalg.norm(n)
    u = np.cross([0, 1, 0], n); u /= np.linalg.norm(u)
    w = np.cross(n, u)
    local = np.linalg.norm(fc - base, axis=1) < 12
    ltris = tris[local]
    th = np.linspace(0, 2 * np.pi, SEG, endpoint=False)
    # conformed surface offsets along n for each (r, theta)
    def surf_h(r, t):
        o = base + n * 8 + r * (np.cos(t) * u + np.sin(t) * w)
        p, _ = ray_mesh(o, -n, v, ltris)
        if p is None:
            return 0.0
        return float((p - base) @ n)
    rings = []
    hb = np.mean([surf_h(1.55, t) for t in th])
    for (r, mode, val) in PROFILE:
        ring = []
        for t in th if r > 0 else [0.0]:
            hh = (surf_h(r, t) + val) if mode == "surf" else (hb + val)
            ring.append(base + n * hh + r * (np.cos(t) * u + np.sin(t) * w))
        rings.append(np.array(ring))
    # assemble vertices
    verts = []; ring_start = []
    for ring in rings:
        ring_start.append(len(verts)); verts.extend(ring)
    verts = np.array(verts)
    polys = []
    for k in range(len(rings) - 1):
        a0, b0 = ring_start[k], ring_start[k + 1]
        if len(rings[k + 1]) == 1:   # fan to center
            for j in range(SEG):
                polys.append([a0 + j, a0 + (j + 1) % SEG, b0])
        else:
            for j in range(SEG):
                j1 = (j + 1) % SEG
                # outward-facing winding (outer ring -> inner ring)
                polys.append([a0 + j, a0 + j1, b0 + j1, b0 + j])
    # UV: radial unwrap by profile arc length (center = 0)
    prof = np.array([[r, 0.0] for (r, _, _) in PROFILE])
    hs = np.array([rings[k][0] - base for k in range(len(rings))]) @ n
    prof[:, 1] = hs
    seglen = np.linalg.norm(np.diff(prof, axis=0), axis=1)
    arc_from_center = np.r_[np.cumsum(seglen[::-1])[::-1], 0.0]
    rho = arc_from_center / arc_from_center.max()
    uvs = []
    for k, ring in enumerate(rings):
        if len(ring) == 1:
            uvs.append([VALVE_UV_CENTER[0], VALVE_UV_CENTER[1]])
        else:
            for t in th:
                uvs.append([VALVE_UV_CENTER[0] + rho[k] * VALVE_UV_RADIUS * np.cos(t),
                            VALVE_UV_CENTER[1] + rho[k] * VALVE_UV_RADIUS * np.sin(t)])
    uvs = np.array(uvs)
    # smooth vertex normals
    vn = np.zeros_like(verts)
    for p in polys:
        pts = verts[p]
        nn = np.zeros(3)
        for i in range(len(p)):
            nn += np.cross(pts[i], pts[(i + 1) % len(p)])
        for idx in p:
            vn[idx] += nn
    vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-12
    # make sure normals point away from the body
    if ((vn * (verts - base)).sum(1) + (vn @ n) * 0.01).mean() < 0:
        vn = -vn; polys = [p[::-1] for p in polys]
    info = {"base": base.tolist(), "normal": n.tolist(), "u": u.tolist(), "w": w.tolist(), "hb": hb,
            "rings": ring_start, "profile": PROFILE, "rho": rho.tolist()}
    return verts, polys, uvs, vn, info


def main():
    M = model.load()
    root, ver = fbxparse.parse(SRC)
    buf = open(SRC, "rb").read()
    import struct
    off = 27
    while True:
        end = struct.unpack_from("<I", buf, off)[0]
        if end == 0:
            break
        off = end
    foot_id = buf[off + 13: off + 29]
    objs = root.find("Objects")
    geo = [o for o in objs.children if o.name == "Geometry"][0]
    sc = M["sc"]
    Wm = fbxscene.local_matrix([m for m in sc["models"].values() if m["type"] == "Mesh"][0])
    Winv = np.linalg.inv(Wm)
    nv0 = len(sc["verts"])

    vverts, vpolys, vuvs, vnorms, vinfo = build_valve(M)
    json.dump(vinfo, open(f"{OUT}/valve_info.json", "w"), indent=1)
    nvv = len(vverts)
    # --- geometry arrays
    V = geo.find("Vertices")
    loc = (np.c_[vverts, np.ones(nvv)] @ Winv.T)[:, :3]
    V.props[0] = np.r_[V.props[0], loc.ravel()]
    PVI = geo.find("PolygonVertexIndex")
    pvi_old = PVI.props[0]
    npv0 = len(pvi_old)
    new_pvi = []
    for p in vpolys:
        idx = [nv0 + i for i in p]
        new_pvi.extend(idx[:-1] + [~idx[-1]])
    PVI.props[0] = np.r_[pvi_old, np.array(new_pvi, np.int32)].astype(np.int32)
    # edges
    E = geo.find("Edges")
    seen = set(); new_e = []
    pos = npv0
    for p in vpolys:
        for k in range(len(p)):
            a, b = nv0 + p[k], nv0 + p[(k + 1) % len(p)]
            key = (min(a, b), max(a, b))
            if key not in seen:
                seen.add(key); new_e.append(pos + k)
        pos += len(p)
    E.props[0] = np.r_[E.props[0], np.array(new_e, np.int32)].astype(np.int32)
    # normals (ByPolygonVertex, IndexToDirect)
    LN = geo.find("LayerElementNormal")
    Nn = LN.find("Normals"); Ni = LN.find("NormalsIndex")
    R = Wm[:3, :3]
    nloc = vnorms @ R  # inverse-transpose of uniform scale*rotation ~ R^T^-1 ; normalize after
    nloc /= np.linalg.norm(nloc, axis=1, keepdims=True)
    base_n = len(Nn.props[0]) // 3
    Nn.props[0] = np.r_[Nn.props[0], nloc.ravel()]
    ni_new = []
    for p in vpolys:
        ni_new.extend([base_n + i for i in p])
    Ni.props[0] = np.r_[Ni.props[0], np.array(ni_new, np.int32)].astype(np.int32)
    # UVs
    LU = geo.find("LayerElementUV")
    Uu = LU.find("UV"); Ui = LU.find("UVIndex")
    base_u = len(Uu.props[0]) // 2
    Uu.props[0] = np.r_[Uu.props[0], vuvs.ravel()]
    ui_new = []
    for p in vpolys:
        ui_new.extend([base_u + i for i in p])
    Ui.props[0] = np.r_[Ui.props[0], np.array(ui_new, np.int32)].astype(np.int32)

    # --- skin: copy weights of the nearest body vertex to the valve base
    base = np.array(vinfo["base"])
    nearest = np.argmin(np.linalg.norm(M["verts"] - base, axis=1))
    for cnode in [o for o in objs.children if o.name == "Deformer" and o.props[2] == "Cluster"]:
        idx = cnode.find("Indexes"); wts = cnode.find("Weights")
        if idx is None:
            continue
        m = np.where(idx.props[0] == nearest)[0]
        if len(m):
            wv = float(wts.props[0][m[0]])
            idx.props[0] = np.r_[idx.props[0], np.arange(nv0, nv0 + nvv, dtype=np.int32)].astype(np.int32)
            wts.props[0] = np.r_[wts.props[0], np.full(nvv, wv)]

    # --- blend shape: body deltas + rigid valve translation
    delta = np.load(f"{OUT}/inflate_delta.npy").astype(np.float64)
    d_base = delta[nearest]
    # use a small neighbourhood average for stability
    nb = np.argsort(np.linalg.norm(M["verts"] - base, axis=1))[:6]
    d_base = delta[nb].mean(0)
    full = np.r_[delta, np.repeat(d_base[None], nvv, 0)]
    dloc = full @ Winv[:3, :3].T
    mag = np.linalg.norm(full, axis=1)
    use = np.where(mag > 1e-4)[0].astype(np.int32)
    ids = set(o.props[0] for o in objs.children)
    def newid():
        x = 900000000 + np.random.randint(1, 99999999)
        while x in ids:
            x += 1
        ids.add(x); return int(x)
    shape_id, bs_id, ch_id = newid(), newid(), newid()
    N = fbxparse.Node
    shape = N("Geometry", [shape_id, "MuscleInflate\x00\x01Geometry", "Shape"], [
        N("Version", [100], [], ["I"]),
        N("Indexes", [use], [], ["i"]),
        N("Vertices", [dloc[use].ravel()], [], ["d"]),
        N("Normals", [np.zeros(len(use) * 3)], [], ["d"]),
    ], ["L", "S", "S"])
    bsdef = N("Deformer", [bs_id, "MuscleInflate\x00\x01Deformer", "BlendShape"], [
        N("Version", [100], [], ["I"]),
    ], ["L", "S", "S"])
    chdef = N("Deformer", [ch_id, "MuscleInflate\x00\x01SubDeformer", "BlendShapeChannel"], [
        N("Version", [100], [], ["I"]),
        N("DeformPercent", [0.0], [], ["D"]),
        N("FullWeights", [np.array([100.0])], [], ["d"]),
    ], ["L", "S", "S"])
    # insert after the main geometry
    gi = objs.children.index(geo)
    objs.children[gi + 1:gi + 1] = [shape]
    objs.children.append(bsdef); objs.children.append(chdef)
    conns = root.find("Connections")
    geo_id = geo.props[0]
    for src, dst in [(bs_id, geo_id), (ch_id, bs_id), (shape_id, ch_id)]:
        conns.children.append(N("C", ["OO", src, dst], [], ["S", "L", "L"]))
    defs = root.find("Definitions")
    defs.find("Count").props[0] += 3
    for ot in defs.findall("ObjectType"):
        if ot.props[0] == "Geometry":
            ot.find("Count").props[0] += 1
        if ot.props[0] == "Deformer":
            ot.find("Count").props[0] += 2
    # rename the texture reference to the new base color
    for o in objs.children:
        if o.name in ("Texture", "Video"):
            for c in o.children:
                if c.name in ("FileName", "Filename", "RelativeFilename"):
                    c.props[0] = "Basaultus_BaseColor.png"
    out = f"{OUT}/Basaultus_Pooltoy_v3.fbx"
    fbxwrite.write(out, root, ver, foot_id=foot_id)
    print("wrote", out, "valve verts", nvv, "polys", len(vpolys), "shape verts", len(use))
    np.savez(f"{OUT}/valve_mesh.npz", verts=vverts, polys=np.array([p + [-1] * (4 - len(p)) for p in vpolys]), uvs=vuvs, normals=vnorms)


if __name__ == "__main__":
    np.random.seed(7)
    main()
