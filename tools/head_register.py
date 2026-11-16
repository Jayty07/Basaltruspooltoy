import numpy as np, cv2, json
import model, register
M = model.load()
reg = json.load(open('/home/claude/work/registration.json'))
out = {}
for name, win in [('side_L', (480, 0, 900, 230)), ('side_R', (1300, 0, 1800, 260)), ('front', (590, 0, 950, 260))]:
    fid, R = register.REFS[name]
    rm, im = register.ref_mask(f'/mnt/user-data/uploads/{fid}-image.png')
    # model mask of head+neck region only: vertices with y > 200
    v = M['verts']; tris = M['tris']
    keep = (v[tris][:,:,1].min(1) > 205)
    sub = {'verts': v, 'tris': tris[keep]}
    mm, info = register.model_mask(sub, R)
    x0,y0,x1,y1 = win
    g = reg[name]
    best = (-1, g['s'], g['tx'], g['ty'])
    for it,(ds,dt,n) in enumerate([(0.10,40,11),(0.03,10,9),(0.008,3,9),(0.002,1,7)]):
        _, s_c, tx_c, ty_c = best
        for s in np.linspace(s_c*(1-ds), s_c*(1+ds), n):
            for tx in np.linspace(tx_c-dt, tx_c+dt, n):
                for ty in np.linspace(ty_c-dt, ty_c+dt, n):
                    wm = register.warp_model_to_ref(mm, info, s, tx, ty, rm.shape)
                    # restrict to window and to rows above neck cut: model region y>205 -> ref rows < ty - s*205
                    cut = int(ty - s*207)
                    a = wm[y0:min(y1,cut), x0:x1]; b = rm[y0:min(y1,cut), x0:x1]
                    inter = np.logical_and(a,b).sum(); uni = np.logical_or(a,b).sum()
                    sc = inter/max(uni,1)
                    if sc > best[0]: best = (sc, s, tx, ty)
        print(name, it, 'IoU %.4f s %.4f tx %.2f ty %.2f' % best)
    sc, s, tx, ty = best
    wm = register.warp_model_to_ref(mm, info, s, tx, ty, rm.shape)
    over = im.copy()/255.0
    edge = cv2.Canny(wm*255, 50, 150) > 0
    over[edge] = [0,0.7,1]
    crop = over[y0:y1, x0:x1]
    cv2.imwrite(f'/home/claude/work/headreg_{name}.png', cv2.resize((crop[...,::-1]*255).astype(np.uint8), None, fx=2, fy=2, interpolation=cv2.INTER_CUBIC))
    out[name] = {'s': float(s), 'tx': float(tx), 'ty': float(ty), 'iou': float(sc), 'R': R.tolist(), 'file': fid}
json.dump(out, open('/home/claude/work/head_registration.json','w'), indent=1)
