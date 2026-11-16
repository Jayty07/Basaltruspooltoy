"""Builds Basaultus_Pooltoy.unitypackage from /home/claude/pkg/Assets/Basaultus (ZapSplat sounds excluded: their licence
forbids redistribution). Missing .meta files get deterministic GUIDs: md5('basaultus-pooltoy:' + asset path)."""
import os, io, tarfile, hashlib, time
ROOT = '/home/claude/pkg'
BASE = 'Assets/Basaultus'
SKIP = {'ZapSplat'}
def guid(rel): return hashlib.md5(('basaultus-pooltoy:' + rel).encode()).hexdigest()
FOLDER_META = "fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
FILE_META = "fileFormatVersion: 2\nguid: {g}\n"
entries = []
for dirpath, dirnames, filenames in os.walk(os.path.join(ROOT, BASE)):
    dirnames[:] = sorted(d for d in dirnames if d not in SKIP)
    rel_dir = os.path.relpath(dirpath, ROOT).replace(os.sep, '/')
    entries.append((rel_dir, None))
    for fn in sorted(filenames):
        if fn.endswith('.meta') or fn.startswith('ZapSplat'): continue
        entries.append((rel_dir + '/' + fn, os.path.join(dirpath, fn)))
created = []
def add_bytes(tar, name, data):
    ti = tarfile.TarInfo(name); ti.size = len(data); ti.mtime = int(time.time()); ti.mode = 0o644
    tar.addfile(ti, io.BytesIO(data))
out = os.path.join(ROOT, 'Basaultus_Pooltoy.unitypackage')
with tarfile.open(out, 'w:gz') as tar:
    for rel, path in entries:
        meta_path = os.path.join(ROOT, rel + '.meta')
        if not os.path.exists(meta_path):
            g = guid(rel)
            open(meta_path, 'w').write((FOLDER_META if path is None else FILE_META).format(g=g))
            created.append(rel)
        meta = open(meta_path, 'rb').read()
        g = next(l.split(':', 1)[1].strip() for l in meta.decode().splitlines() if l.startswith('guid:'))
        if path is not None: add_bytes(tar, f'{g}/asset', open(path, 'rb').read())
        add_bytes(tar, f'{g}/asset.meta', meta)
        add_bytes(tar, f'{g}/pathname', rel.encode())
print(f'{len(entries)} entries, new metas: {created}')
print(out, os.path.getsize(out) // 1024, 'KB')
