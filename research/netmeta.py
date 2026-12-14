#!/usr/bin/env python3
"""Fast raw .NET metadata walker: locate methods by name, dump IL, decode calls."""
import struct, sys

def parse(path):
    d = open(path, 'rb').read()
    e_lfanew = struct.unpack_from('<I', d, 0x3c)[0]
    # PE32+
    magic = struct.unpack_from('<H', d, e_lfanew + 24)[0]
    if magic == 0x20b:  # PE32+
        num_sec = struct.unpack_from('<H', d, e_lfanew + 6)[0]
        opt_size = struct.unpack_from('<H', d, e_lfanew + 20)[0]
        sec_off = e_lfanew + 24 + opt_size
        dd_off = e_lfanew + 24 + 112  # data directories
    else:
        num_sec = struct.unpack_from('<H', d, e_lfanew + 6)[0]
        opt_size = struct.unpack_from('<H', d, e_lfanew + 20)[0]
        sec_off = e_lfanew + 24 + opt_size
        dd_off = e_lfanew + 24 + 96
    cli_rva = struct.unpack_from('<I', d, dd_off + 14 * 8)[0]
    secs = []
    for i in range(num_sec):
        o = sec_off + i * 40
        vsz, va, rsz, raw = struct.unpack_from('<IIII', d, o + 8)
        secs.append((va, vsz, raw, rsz))
    def rva2off(rva):
        for va, vsz, raw, rsz in secs:
            if va <= rva < va + max(vsz, rsz):
                return raw + (rva - va)
        raise ValueError('rva')
    cli = rva2off(cli_rva)
    md_rva = struct.unpack_from('<I', d, cli + 8)[0]
    md = rva2off(md_rva)
    assert d[md:md+4] == b'BSJB'
    ver_len = struct.unpack_from('<I', d, md + 12)[0]
    p = md + 16 + ver_len
    p += 2  # flags
    n_streams = struct.unpack_from('<H', d, p)[0]; p += 2
    heaps = {}
    tables_off = None
    for _ in range(n_streams):
        off, sz = struct.unpack_from('<II', d, p); p += 8
        name = b''
        while d[p] != 0:
            name += bytes([d[p]]); p += 1
        p += 1
        p = (p - md + 3) // 4 * 4 + md  # align4
        heaps[name.decode()] = (md + off, sz)
    strings_off = heaps['#Strings'][0]
    def get_str(idx):
        o = strings_off + idx
        e = d.index(b'\x00', o)
        return d[o:e].decode('utf-8', 'replace')
    tables = heaps.get('#~') or heaps.get('#-')
    t_off = tables[0]
    # #~ header: Reserved4, Major1, Minor1, HeapSizes1, Reserved1, Valid8, Sorted8
    heap_sizes = d[t_off + 6]
    str_i = 4 if heap_sizes & 1 else 2
    guid_i = 4 if heap_sizes & 2 else 2
    blob_i = 4 if heap_sizes & 4 else 2
    valid = struct.unpack_from('<Q', d, t_off + 8)[0]
    p = t_off + 24
    rowcounts = {}
    for t in range(64):
        if valid & (1 << t):
            rowcounts[t] = struct.unpack_from('<I', d, p)[0]; p += 4
    # table row sizes (only tables0..6 needed to reach MethodDef, plus later for tokens)
    def tidx(tid):
        return 4 if rowcounts.get(tid, 0) >= 65536 else 2
    def coded(bits, *tids):
        mx = max(rowcounts.get(t, 0) for t in tids)
        return 4 if mx >= (1 << (16 - bits)) else 2
    schemas = {}
    schemas[0x00] = 2 + str_i + guid_i * 3                                  # Module
    schemas[0x01] = coded(2,0,26,35,1) + str_i * 2                          # TypeRef
    schemas[0x02] = 4 + str_i * 2 + coded(2,1,2,27) + tidx(4) + tidx(6)     # TypeDef
    schemas[0x04] = 2 + str_i + blob_i                                      # Field
    schemas[0x06] = 4 + 2 + 2 + str_i + blob_i + tidx(8)                    # MethodDef
    schemas[0x08] = 2 + str_i + blob_i                                      # Param
    # compute MethodDef table start
    cur = p
    md_start = None
    for t in range(0x07):
        if t in rowcounts:
            if t == 0x06:
                md_start = cur
            cur += rowcounts[t] * schemas[t]
    # walk MethodDef rows
    row_sz = schemas[0x06]
    wanted = sys.argv[2:] if len(sys.argv) > 2 else []
    results = []
    for i in range(rowcounts.get(0x06, 0)):
        o = md_start + i * row_sz
        rva, impl, flags = struct.unpack_from('<IHH', d, o)
        name_idx = struct.unpack_from('<I' if str_i == 4 else '<H', d, o + 8)[0]
        name = get_str(name_idx)
        if any(w in name for w in wanted):
            results.append((i + 1, name, rva))
    return d, rva2off, results, rowcounts, get_str, md_start, schemas, str_i, blob_i, tidx, coded

def dump_il(d, rva2off, rva, label, get_str, resolve):
    if not rva:
        print(f'{label}: abstract/no-RVA')
        return
    o = rva2off(rva)
    b0 = d[o]
    if b0 & 3 == 2:  # tiny
        code_sz = b0 >> 2
        il = d[o + 1:o + 1 + code_sz]
        max_stack = 8
    else:
        flags_sz = struct.unpack_from('<H', d, o)[0]
        code_sz = struct.unpack_from('<I', d, o + 4)[0]
        il = d[o + 12:o + 12 + code_sz]
    print(f'{label}: IL {len(il)} bytes')
    # decode: print calls
    i = 0
    while i < len(il):
        op = il[i]
        if op in (0x28, 0x6F, 0x73, 0x74, 0x75, 0x79, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x81, 0x8C, 0x8D, 0xA3, 0xA4, 0xA5, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xD0, 0x70, 0x71, 0x72, 0x74, 0x79):
            if op in (0x28, 0x6F, 0x73, 0x74, 0x75, 0x79, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x81, 0x8C, 0x8D, 0xA3, 0xA4, 0xA5, 0xD0, 0x70, 0x71, 0x72):
                if i + 5 <= len(il):
                    tok = struct.unpack_from('<I', il, i + 1)[0]
                    r = resolve(tok)
                    if r:
                        print(f'  @{i:04x} op={op:02x} token={tok:08x} -> {r}')
                    i += 5
                    continue
        i += 1

if __name__ == '__main__':
    path = sys.argv[1]
    d, rva2off, results, rowcounts, get_str, md_start, schemas, str_i, blob_i, tidx, coded = parse(path)
    print('tables:', {hex(k): v for k, v in sorted(rowcounts.items())})
    for row, name, rva in results:
        print(f'MethodDef #{row} {name} RVA={hex(rva)}')
