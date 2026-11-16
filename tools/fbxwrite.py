"""Binary FBX 7.4 writer for fbxparse.Node trees (mirrors Blender's encode_bin rules)."""
import struct, zlib
import numpy as np

_HEAD = b"Kaydara FBX Binary  \x00\x1a\x00"
_SENTINEL = b"\x00" * 13
_ARR = {"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "<u1"}


def _prop_bytes(t, v):
    if t == "Y":
        return b"Y" + struct.pack("<h", v)
    if t == "C":
        return b"C" + struct.pack("<B", 1 if v else 0)
    if t == "I":
        return b"I" + struct.pack("<i", v)
    if t == "F":
        return b"F" + struct.pack("<f", v)
    if t == "D":
        return b"D" + struct.pack("<d", v)
    if t == "L":
        return b"L" + struct.pack("<q", v)
    if t in _ARR:
        a = np.ascontiguousarray(np.asarray(v).astype(_ARR[t]))
        raw = a.tobytes()
        if len(raw) > 128:
            comp = zlib.compress(raw, 1)
            return t.encode() + struct.pack("<III", len(a), 1, len(comp)) + comp
        return t.encode() + struct.pack("<III", len(a), 0, len(raw)) + raw
    if t == "S":
        b = v.encode("utf-8") if isinstance(v, str) else v
        return b"S" + struct.pack("<I", len(b)) + b
    if t == "R":
        return b"R" + struct.pack("<I", len(v)) + v
    raise ValueError(t)


def _node_bytes(node, is_last):
    props = b"".join(_prop_bytes(t, v) for t, v in zip(node.types, node.props))
    name = node.name.encode("ascii")
    children = b""
    if node.children:
        children = b"".join(_node_bytes_placeholder(c) for c in node.children)
    return props, name, children


def _serialize(node, offset, is_last):
    """Returns bytes for node starting at absolute offset."""
    props = b"".join(_prop_bytes(t, v) for t, v in zip(node.types, node.props))
    name = node.name.encode("ascii")
    header_len = 12 + 1 + len(name)
    body_start = offset + header_len + len(props)
    parts = []
    cur = body_start
    if node.children:
        last = node.children[-1]
        for c in node.children:
            b = _serialize(c, cur, c is last)
            parts.append(b)
            cur += len(b)
        parts.append(_SENTINEL)
        cur += len(_SENTINEL)
    elif not node.props and not is_last:
        parts.append(_SENTINEL)
        cur += len(_SENTINEL)
    end = cur
    head = struct.pack("<III", end, len(node.props), len(props)) + bytes((len(name),)) + name
    return head + props + b"".join(parts)


def write(path, root, version=7400, foot_id=None):
    out = bytearray()
    out += _HEAD
    out += struct.pack("<I", version)
    off = len(out)
    last = root.children[-1]
    for c in root.children:
        b = _serialize(c, off, c is last)
        out += b
        off += len(b)
    out += _SENTINEL
    # footer
    out += foot_id if foot_id is not None else b"\xfa\xbc\xab\x09\xd0\xc8\xd4\x66\xb1\x76\xfb\x83\x1c\xf7\x26\x7e"
    out += b"\x00" * 4
    pad = ((len(out) + 15) & ~15) - len(out)
    if pad == 0:
        pad = 16
    out += b"\x00" * pad
    out += struct.pack("<I", version)
    out += b"\x00" * 120
    out += b"\xf8\x5a\x8c\x6a\xde\xf5\xd9\x7e\xec\xe9\x0c\xe3\x75\x8f\x29\x0b"
    open(path, "wb").write(bytes(out))
