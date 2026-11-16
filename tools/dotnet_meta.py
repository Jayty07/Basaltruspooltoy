"""Minimal ECMA-335 metadata reader: lists TypeDefs with their fields, properties and methods (names only).
Reads the DLL as data; nothing is executed."""
import struct, sys

TABLE_NAMES = {0x00: "Module", 0x01: "TypeRef", 0x02: "TypeDef", 0x03: "FieldPtr", 0x04: "Field", 0x05: "MethodPtr",
               0x06: "MethodDef", 0x07: "ParamPtr", 0x08: "Param", 0x09: "InterfaceImpl", 0x0A: "MemberRef",
               0x0B: "Constant", 0x0C: "CustomAttribute", 0x0D: "FieldMarshal", 0x0E: "DeclSecurity",
               0x0F: "ClassLayout", 0x10: "FieldLayout", 0x11: "StandAloneSig", 0x12: "EventMap", 0x13: "EventPtr",
               0x14: "Event", 0x15: "PropertyMap", 0x16: "PropertyPtr", 0x17: "Property", 0x18: "MethodSemantics",
               0x19: "MethodImpl", 0x1A: "ModuleRef", 0x1B: "TypeSpec", 0x1C: "ImplMap", 0x1D: "FieldRVA",
               0x1E: "EncLog", 0x1F: "EncMap", 0x20: "Assembly", 0x21: "AssemblyProcessor", 0x22: "AssemblyOS",
               0x23: "AssemblyRef", 0x24: "AssemblyRefProcessor", 0x25: "AssemblyRefOS", 0x26: "File",
               0x27: "ExportedType", 0x28: "ManifestResource", 0x29: "NestedClass", 0x2A: "GenericParam",
               0x2B: "MethodSpec", 0x2C: "GenericParamConstraint"}


class Meta:
    def __init__(self, path):
        d = open(path, "rb").read()
        self.d = d
        pe = struct.unpack_from("<I", d, 0x3C)[0]
        assert d[pe:pe + 4] == b"PE\0\0"
        nsec = struct.unpack_from("<H", d, pe + 6)[0]
        optsz = struct.unpack_from("<H", d, pe + 20)[0]
        opt = pe + 24
        magic = struct.unpack_from("<H", d, opt)[0]
        dd = opt + (96 if magic == 0x10B else 112)
        cli_rva, cli_sz = struct.unpack_from("<II", d, dd + 14 * 8)
        sec = opt + optsz
        self.secs = []
        for i in range(nsec):
            o = sec + i * 40
            vsize, vaddr, rsize, rptr = struct.unpack_from("<IIII", d, o + 8)
            self.secs.append((vaddr, max(vsize, rsize), rptr))
        cli = self.rva(cli_rva)
        md_rva, md_sz = struct.unpack_from("<II", d, cli + 8)
        md = self.rva(md_rva)
        assert struct.unpack_from("<I", d, md)[0] == 0x424A5342
        vlen = struct.unpack_from("<I", d, md + 12)[0]
        o = md + 16 + vlen
        nstreams = struct.unpack_from("<H", d, o + 2)[0]
        o += 4
        self.streams = {}
        for _ in range(nstreams):
            off, size = struct.unpack_from("<II", d, o)
            o += 8
            e = d.index(b"\0", o)
            name = d[o:e].decode()
            o = (e + 4) & ~3
            self.streams[name] = (md + off, size)
        self.strings = self.streams["#Strings"][0]
        t = self.streams.get("#~") or self.streams.get("#-")
        self.parse_tables(t[0])

    def rva(self, r):
        for va, sz, ptr in self.secs:
            if va <= r < va + sz:
                return r - va + ptr
        raise ValueError(hex(r))

    def s(self, idx):
        o = self.strings + idx
        e = self.d.index(b"\0", o)
        return self.d[o:e].decode("utf-8", "replace")

    def parse_tables(self, o):
        d = self.d
        heap = d[o + 6]
        valid = struct.unpack_from("<Q", d, o + 8)[0]
        o += 24
        self.rows = {}
        for i in range(64):
            if valid >> i & 1:
                self.rows[i] = struct.unpack_from("<I", d, o)[0]
                o += 4
        sz_str = 4 if heap & 1 else 2
        sz_guid = 4 if heap & 2 else 2
        sz_blob = 4 if heap & 4 else 2
        R = lambda t: self.rows.get(t, 0)
        idx = lambda t: 2 if R(t) < 65536 else 4
        def coded(tables, bits):
            m = max(R(t) for t in tables)
            return 2 if m < (1 << (16 - bits)) else 4
        TypeDefOrRef = coded([0x02, 0x01, 0x1B], 2)
        HasConstant = coded([0x04, 0x08, 0x17], 2)
        HasCA = coded([0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11, 0x1A, 0x1B, 0x20,
                       0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B], 5)
        HasFM = coded([0x04, 0x08], 1)
        HasDS = coded([0x02, 0x06, 0x20], 2)
        MRP = coded([0x02, 0x01, 0x1A, 0x06, 0x1B], 3)
        HasSem = coded([0x14, 0x17], 1)
        MDOR = coded([0x06, 0x0A], 1)
        MF = coded([0x04, 0x06], 1)
        Impl = coded([0x26, 0x23, 0x27], 2)
        CAT = coded([0x06, 0x0A], 3)
        RS = coded([0x00, 0x1A, 0x23, 0x01], 2)
        TOMD = coded([0x02, 0x06], 1)
        layout = {
            0x00: [2, sz_str, sz_guid, sz_guid, sz_guid],
            0x01: [RS, sz_str, sz_str],
            0x02: [4, sz_str, sz_str, TypeDefOrRef, idx(0x04), idx(0x06)],
            0x03: [idx(0x04)], 0x04: [2, sz_str, sz_blob], 0x05: [idx(0x06)],
            0x06: [4, 2, 2, sz_str, sz_blob, idx(0x08)], 0x07: [idx(0x08)], 0x08: [2, 2, sz_str],
            0x09: [idx(0x02), TypeDefOrRef], 0x0A: [MRP, sz_str, sz_blob], 0x0B: [1, 1, HasConstant, sz_blob],
            0x0C: [HasCA, CAT, sz_blob], 0x0D: [HasFM, sz_blob], 0x0E: [2, HasDS, sz_blob],
            0x0F: [2, 4, idx(0x02)], 0x10: [4, idx(0x04)], 0x11: [sz_blob], 0x12: [idx(0x02), idx(0x14)],
            0x13: [idx(0x14)], 0x14: [2, sz_str, TypeDefOrRef], 0x15: [idx(0x02), idx(0x17)], 0x16: [idx(0x17)],
            0x17: [2, sz_str, sz_blob], 0x18: [2, idx(0x06), HasSem], 0x19: [idx(0x02), MDOR, MDOR],
            0x1A: [sz_str], 0x1B: [sz_blob], 0x1C: [2, MF, sz_str, idx(0x1A)], 0x1D: [4, idx(0x04)],
            0x1E: [4, 4], 0x1F: [4], 0x20: [4, 2, 2, 2, 2, 4, sz_blob, sz_str, sz_str], 0x21: [4], 0x22: [4, 4, 4],
            0x23: [2, 2, 2, 2, 4, sz_blob, sz_str, sz_str, sz_blob], 0x24: [4, idx(0x23)], 0x25: [4, 4, 4, idx(0x23)],
            0x26: [4, sz_str, sz_blob], 0x27: [4, 4, sz_str, sz_str, Impl], 0x28: [4, 4, sz_str, Impl],
            0x29: [idx(0x02), idx(0x02)], 0x2A: [2, 2, TOMD, sz_str], 0x2B: [MDOR, sz_blob], 0x2C: [idx(0x2A), TypeDefOrRef],
        }
        self.tables = {}
        for t in sorted(self.rows):
            cols = layout[t]
            rs = sum(cols)
            rows = []
            for r in range(self.rows[t]):
                vals = []
                p = o + r * rs
                for c in cols:
                    vals.append(struct.unpack_from({1: "<B", 2: "<H", 4: "<I"}[c], d, p)[0])
                    p += c
                rows.append(vals)
            self.tables[t] = rows
            o += rs * self.rows[t]

    def types(self):
        td = self.tables.get(0x02, []); fl = self.tables.get(0x04, []); md = self.tables.get(0x06, [])
        props = self.tables.get(0x17, []); pmap = self.tables.get(0x15, [])
        nested = {r[0]: r[1] for r in self.tables.get(0x29, [])}
        pm = {r[0]: r[1] for r in pmap}
        pm_sorted = sorted(pm.items())
        out = []
        for i, r in enumerate(td):
            flags, name, ns, ext, fstart, mstart = r
            fend = td[i + 1][4] if i + 1 < len(td) else len(fl) + 1
            mend = td[i + 1][5] if i + 1 < len(td) else len(md) + 1
            fields = [(self.s(fl[j - 1][1]), fl[j - 1][0]) for j in range(fstart, fend) if 0 < j <= len(fl)]
            methods = [self.s(md[j - 1][3]) for j in range(mstart, mend) if 0 < j <= len(md)]
            plist = []
            if (i + 1) in pm:
                k = [x[0] for x in pm_sorted].index(i + 1)
                ps = pm_sorted[k][1]
                pe = pm_sorted[k + 1][1] if k + 1 < len(pm_sorted) else len(props) + 1
                plist = [self.s(props[j - 1][1]) for j in range(ps, pe) if 0 < j <= len(props)]
            parent = None
            if (i + 1) in nested:
                p = td[nested[i + 1] - 1]
                parent = self.s(p[1])
            out.append({"name": self.s(name), "ns": self.s(ns), "fields": fields, "methods": methods,
                        "props": plist, "nested_in": parent, "flags": flags})
        return out


if __name__ == "__main__":
    m = Meta(sys.argv[1])
    pat = sys.argv[2:] if len(sys.argv) > 2 else None
    for t in m.types():
        full = (t["ns"] + "." if t["ns"] else "") + (t["nested_in"] + "+" if t["nested_in"] else "") + t["name"]
        if pat and not any(p in full for p in pat):
            continue
        pub_fields = [f for f, fl in t["fields"] if fl & 0x7 == 0x6 or fl & 0x40]   # public or literal (enum)
        print(f"== {full}")
        if pub_fields:
            print("   fields:", ", ".join(pub_fields))
        if t["props"]:
            print("   props:", ", ".join(t["props"]))
        meths = [x for x in t["methods"] if not x.startswith("get_") and not x.startswith("set_") and x not in (".ctor", ".cctor")]
        if meths:
            print("   methods:", ", ".join(sorted(set(meths)))[:600])


def field_types(m, type_filter):
    """Decode field signature blobs for types whose name contains type_filter."""
    blob_off = m.streams["#Blob"][0]
    d = m.d
    def comp(o):
        b = d[o]
        if b & 0x80 == 0: return b, o + 1
        if b & 0xC0 == 0x80: return ((b & 0x3F) << 8) | d[o + 1], o + 2
        return ((b & 0x1F) << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3], o + 4
    def tdor(tok):
        tag = tok & 3; idx = tok >> 2
        if tag == 0: r = m.tables[0x02][idx - 1]; return m.s(r[1])
        if tag == 1: r = m.tables[0x01][idx - 1]; return (m.s(r[2]) + "." if m.s(r[2]) else "") + m.s(r[1])
        return "TypeSpec"
    prim = {0x01: "void", 0x02: "bool", 0x03: "char", 0x04: "sbyte", 0x05: "byte", 0x06: "short", 0x07: "ushort",
            0x08: "int", 0x09: "uint", 0x0A: "long", 0x0B: "ulong", 0x0C: "float", 0x0D: "double", 0x0E: "string", 0x1C: "object"}
    def typ(o):
        e = d[o]; o += 1
        if e in prim: return prim[e], o
        if e in (0x11, 0x12):
            t, o = comp(o); return tdor(t), o
        if e == 0x1D:
            t, o = typ(o); return t + "[]", o
        if e == 0x15:
            g, o = typ(o); n, o = comp(o); args = []
            for _ in range(n):
                a, o = typ(o); args.append(a)
            return f"{g}<{', '.join(args)}>", o
        if e == 0x13:
            n, o = comp(o); return f"!{n}", o
        return f"et{e:#x}", o
    td = m.tables[0x02]; fl = m.tables[0x04]
    for i, r in enumerate(td):
        if type_filter not in m.s(r[1]):
            continue
        fs, fe = r[4], (td[i + 1][4] if i + 1 < len(td) else len(fl) + 1)
        print("==", m.s(r[1]))
        for j in range(fs, fe):
            if not (0 < j <= len(fl)): continue
            flags, name, sig = fl[j - 1]
            o = blob_off + sig
            ln, o = comp(o)
            o += 1  # FIELD 0x06
            try:
                t, _ = typ(o)
            except Exception as ex:
                t = "?"
            print(f"   {m.s(name)} : {t}")
