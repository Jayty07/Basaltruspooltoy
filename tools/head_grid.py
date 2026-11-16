import model, raster, numpy as np, cv2
M = model.load(); v = M['verts']; tris = M['tris']
tri_n = np.load('/home/claude/work/tri_n_fixed.npy')
grey = np.full((len(tris),3),0.78)
def render(R, ctr, scale, W, H, name, axes):
    img, zb = raster.render_view(v, tris, W, H, R, scale, ctr, colors=grey, tri_n=tri_n)
    img = (img[...,::-1]*255).astype(np.uint8).copy()
    # grid: screen u = R[0]·(p-ctr), v = R[1]·(p-ctr)
    au, av = axes
    for val in np.arange(-200, 300, 2):
        # vertical lines for u coordinate value
        u = (val - ctr @ R[0]) if False else None
    cu = ctr @ R[0]; cv = ctr @ R[1]
    for k in range(-300, 300, 2):
        x = int(round((k - cu) * scale + W/2))
        if 0 <= x < W:
            col = (0,0,255) if k % 10 == 0 else (200,200,255)
            cv2.line(img, (x,0), (x,H-1), col, 1 if k%10 else 1)
            if k % 10 == 0: cv2.putText(img, str(k), (x+2, 12), cv2.FONT_HERSHEY_SIMPLEX, 0.35, (0,0,200), 1)
        y = int(round(-(k - cv) * scale + H/2))
        if 0 <= y < H:
            col = (0,140,0) if k % 10 == 0 else (190,255,190)
            cv2.line(img, (0,y), (W-1,y), col, 1)
            if k % 10 == 0: cv2.putText(img, str(k), (2, y-2), cv2.FONT_HERSHEY_SIMPLEX, 0.35, (0,120,0), 1)
    # redraw model over grid lightly
    cv2.imwrite(f'/home/claude/work/{name}.png', img)
    return zb
# side: screen x = +z, y = +y ; camera at -X (character right side) -> depth axis = x? R rows: [0,0,1],[0,1,0],[-1,0,0]
R = np.array([[0,0,1.0],[0,1,0],[-1,0,0]])
render(R, np.array([0,226,25.0]), 11.0, 900, 640, 'grid_head_side', ('z','y'))
R = np.array([[1,0,0],[0,1,0],[0,0,1.0]])
render(R, np.array([0,226,25.0]), 11.0, 900, 640, 'grid_head_front', ('x','y'))
