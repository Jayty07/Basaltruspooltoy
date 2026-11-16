"""Minimal binary FBX (7.x) parser: builds a node tree with properties."""
import struct, zlib
import numpy as np


class Node:
    __slots__ = ("name", "props", "children", "types")

    def __init__(self, name, props, children, types=None):
        self.name = name
        self.props = props
        self.children = children
        self.types = types if types is not None else []

    def find(self, name):
        for c in self.children:
            if c.name == name:
                return c
        return None

    def findall(self, name):
        return [c for c in self.children if c.name == name]

    def __repr__(self):
        return f"Node({self.name!r}, {len(self.props)} props, {len(self.children)} children)"


_ARRAY_TYPES = {b"f": ("<f4", 4), b"d": ("<f8", 8), b"l": ("<i8", 8), b"i": ("<i4", 4), b"b": ("<u1", 1)}


def _read_prop(buf, off):
    t = buf[off:off + 1]
    off += 1
    if t == b"Y":
        return struct.unpack_from("<h", buf, off)[0], off + 2
    if t == b"C":
        return bool(buf[off]), off + 1
    if t == b"I":
        return struct.unpack_from("<i", buf, off)[0], off + 4
    if t == b"F":
        return struct.unpack_from("<f", buf, off)[0], off + 4
    if t == b"D":
        return struct.unpack_from("<d", buf, off)[0], off + 8
    if t == b"L":
        return struct.unpack_from("<q", buf, off)[0], off + 8
    if t in _ARRAY_TYPES:
        n, enc, clen = struct.unpack_from("<III", buf, off)
        off += 12
        raw = buf[off:off + clen]
        off += clen
        if enc == 1:
            raw = zlib.decompress(raw)
        dt, _ = _ARRAY_TYPES[t]
        return np.frombuffer(raw, dtype=dt, count=n).copy(), off
    if t in (b"S", b"R"):
        n = struct.unpack_from("<I", buf, off)[0]
        off += 4
        data = buf[off:off + n]
        off += n
        if t == b"S":
            return data.decode("utf-8", "replace"), off
        return bytes(data), off
    raise ValueError(f"Unknown property type {t!r} at {off - 1}")


def _read_node(buf, off, version):
    if version >= 7500:
        end, nprops, plen = struct.unpack_from("<QQQ", buf, off)
        off += 24
        null_len = 25
    else:
        end, nprops, plen = struct.unpack_from("<III", buf, off)
        off += 12
        null_len = 13
    nlen = buf[off]
    off += 1
    if end == 0:
        return None, off + nlen
    name = buf[off:off + nlen].decode("ascii", "replace")
    off += nlen
    props = []
    types = []
    pend = off + plen
    for _ in range(nprops):
        types.append(buf[off:off + 1].decode())
        v, off = _read_prop(buf, off)
        props.append(v)
    off = pend
    children = []
    while off < end:
        # a null record terminates the child list
        if end - off == null_len and buf[off:end] == b"\x00" * null_len:
            off = end
            break
        child, off = _read_node(buf, off, version)
        if child is None:
            break
        children.append(child)
    return Node(name, props, children, types), end


def parse(path):
    buf = open(path, "rb").read()
    assert buf[:20] == b"Kaydara FBX Binary  ", "not a binary FBX"
    version = struct.unpack_from("<I", buf, 23)[0]
    off = 27
    top = []
    while off < len(buf):
        node, off2 = _read_node(buf, off, version)
        if node is None:
            break
        top.append(node)
        off = off2
    return Node("ROOT", [], top), version


def dump(node, depth=0, maxdepth=3, out=None):
    lines = out if out is not None else []
    if depth > 0:
        ps = []
        for p in node.props:
            if isinstance(p, np.ndarray):
                ps.append(f"<{p.dtype}[{len(p)}]>")
            elif isinstance(p, (bytes,)):
                ps.append(f"<raw {len(p)}>")
            elif isinstance(p, str):
                ps.append(repr(p[:60]))
            else:
                ps.append(repr(p))
        lines.append("  " * (depth - 1) + f"{node.name}: " + ", ".join(ps))
    if depth < maxdepth:
        for c in node.children:
            dump(c, depth + 1, maxdepth, lines)
    return lines
