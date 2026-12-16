#!/usr/bin/env python3
"""Null-guard patch for MOD_nOeGHb.dll ModUITool.CreatePropSelectCountUI.

Problem: the merged function-pack build crashes with NullReferenceException
while assembling the game's PropSelectCount dialog (stack: TransferExp ->
MartialActionTransferExp.Proceed -> ModUITool.CreatePropSelectCountUI).
The dialog opens and the InitData confirm callback is registered before the
crash, so only the node-wiring section must be made null-tolerant.

Approach:
  * Re-emit the whole method body with null guards around every
    Find()/GetComponent() chain and around field-dependent listener blocks.
    Skip paths pad with ldnull so merge depths match the fall-through
    path exactly (the original body carries unread junk slots; Mono runs
    it, and matched depths keep the patched copy equally safe).
  * Relocate the new body into the slack of the .reloc section (extended
    RawSize, executable characteristics, discardable flag cleared) because
    .text has no room.
  * Point MethodDef.Rva at the relocated body; original bytes stay dead.

Verification: path-aware stack simulation (branch target depths must match)
plus final-depth equality with the original body.
"""
import struct
import sys

import dnfile
from dncil.cil.body.reader import read_method_body_from_bytes
from dncil.clr.token import Token

SRC = sys.argv[1] if len(sys.argv) > 1 else "/tmp/fc/MOD_nOeGHb.dll"
DST = sys.argv[2] if len(sys.argv) > 2 else "/tmp/fc/MOD_nOeGHb.patched.dll"
TARGET_RVA = 0x7818
METHOD_RID = 378  # ModUITool.CreatePropSelectCountUI (1-based)
RELOC_RVA_BASE = 0x1C000
NEW_RVA = 0x1C020  # 32B after .reloc start keeps the 0xC reloc data intact

# ---------------------------------------------------------------- original
pe = dnfile.dnPE(SRC)
md = pe.net.mdtables
orig_hdr = bytearray(pe.get_data(TARGET_RVA, 12))
assert orig_hdr[0] & 0x3 == 0x3, "expected fat header"
orig_maxstack = struct.unpack_from("<H", orig_hdr, 2)[0]
orig_codesize = struct.unpack_from("<I", orig_hdr, 4)[0]
code = bytes(pe.get_data(TARGET_RVA + 12, orig_codesize))
assert len(code) == orig_codesize

body = read_method_body_from_bytes(pe.get_data(TARGET_RVA, 8192))
ins_list = list(body.instructions)
ins_by_off = {i.offset: i for i in ins_list}
ordered = sorted(ins_by_off)
RET_OFF = ordered[-1]
assert ins_by_off[RET_OFF].opcode.name == "ret"


def ins_bytes(off):
    start = off - 12
    nxt = min((o for o in ordered if o > off), default=12 + orig_codesize)
    return code[start:nxt - 12]


# ------------------------------------------- original linear stack depths
def psig_of(tbl, r):
    if tbl == 0x0A:
        src = md.MemberRef[r - 1].Signature.value
    elif tbl == 0x06:
        src = md.MethodDef[r - 1].Signature.value
    elif tbl == 0x2B:
        src = md.MethodSpec[r - 1].Method.row.Signature.value
    else:
        return None
    b = bytes(src)
    p = 0
    cc = b[p]
    p += 1
    hasthis = bool(cc & 0x20)
    if cc & 0x10:
        p += 1 if b[p] < 0x80 else (2 if b[p] < 0xC0 else 4)
    pc = b[p]
    p += 1
    # skip return + params types (only need counts / void-ness)
    def skip_type(pp):
        et = b[pp]
        pp += 1
        if et in (0x11, 0x12):
            pp += 1 if b[pp] < 0x80 else (2 if b[pp] < 0xC0 else 4)
        elif et in (0x1F, 0x20):
            pp += 1 if b[pp] < 0x80 else (2 if b[pp] < 0xC0 else 4)
            pp = skip_type(pp)
        elif et == 0x10:
            pp = skip_type(pp)
        elif et == 0x15:
            pp = skip_type(pp)          # generic type (CLASS/VALUETYPE + token)
            # compressed GenArgCount
            if b[pp] < 0x80:
                n = b[pp]
                pp += 1
            elif b[pp] < 0xC0:
                n = ((b[pp] & 0x3F) << 8) | b[pp + 1]
                pp += 2
            else:
                n = ((b[pp] & 0x1F) << 24) | (b[pp + 1] << 16) | (b[pp + 2] << 8) | b[pp + 3]
                pp += 4
            for _ in range(n):
                pp = skip_type(pp)
        return pp
    ret_is_void = b[p] == 0x01
    p = skip_type(p)
    for _ in range(pc):
        p = skip_type(p)
    return hasthis, ret_is_void


def pop_push(t, is_newobj):
    tbl = (t >> 24) & 0xFF
    r = t & 0xFFFFFF
    res = psig_of(tbl, r)
    if res is None:
        raise SystemExit(f"unresolvable token {hex(t)}")
    hasthis, ret_void = res
    if tbl == 0x0A:
        pc = bytes(md.MemberRef[r - 1].Signature.value)
    elif tbl == 0x06:
        pc = bytes(md.MethodDef[r - 1].Signature.value)
    else:
        pc = bytes(md.MethodSpec[r - 1].Method.row.Signature.value)
    # param count: re-walk
    p = 0
    cc = pc[p]
    p += 1
    if cc & 0x10:
        p += 1 if pc[p] < 0x80 else (2 if pc[p] < 0xC0 else 4)
    paramcount = pc[p]
    pops = paramcount + (0 if is_newobj else (1 if hasthis else 0))
    npush = 1 if is_newobj else (0 if ret_void else 1)
    return pops, npush


def simple_effect(n):
    if n in ("ldfld", "ldflda", "ldvirtftn"):
        return 1, 1
    if (n.startswith("ldc") or n in ("ldstr", "ldnull", "ldtoken", "ldsfld",
                                      "ldftn", "newarr") or n.startswith("ldloc")
            or n.startswith("ldarg")):
        return 0, 1
    if n == "dup":
        return 0, 1
    if n == "pop":
        return 1, 0
    if n.startswith("stloc") or n in ("starg.s", "stsfld"):
        return 1, 0
    if n == "stfld":
        return 2, 0
    if n in ("stelem.ref", "stelem.i4"):
        return 3, 0
    if n.startswith("conv"):
        return 0, 1
    if n in ("add", "sub", "mul", "div", "rem", "and", "or", "xor", "shl", "shr", "ceq", "cgt", "clt"):
        return 2, 1
    if n in ("br", "br.s"):
        return 0, 0
    if n.startswith(("brtrue", "brfalse")):
        return 1, 0
    if n.startswith(("ble", "blt", "bge", "bgt", "beq", "bne")):
        return 2, 0
    if n in ("leave", "leave.s", "ret", "nop", "endfinally", "rethrow"):
        return 0, 0
    if n in ("initobj", "switch"):
        return 1, 0
    if n == "throw":
        return 1, 0
    return None


depth_before = {}
depth_after = {}
d = 0
for off in ordered:
    i = ins_by_off[off]
    n = i.opcode.name
    depth_before[off] = d
    if n in ("call", "callvirt", "newobj"):
        pops, npush = pop_push(i.operand.value, n == "newobj")
        d += npush - pops
    else:
        eff = simple_effect(n)
        if eff is None:
            raise SystemExit(f"unhandled original opcode {n}")
        p_, r_ = eff
        d += r_ - p_
    depth_after[off] = d
    if d < 0:
        raise SystemExit(f"original underflow at {hex(off)}")
ORIG_FINAL = d
print(f"original linear final depth = {ORIG_FINAL}")

# ------------------------------------------------------------- guard table
# (after_offset, label_after_offset)
GUARDS = [
    (0x0050, 0x005B), (0x0055, 0x005B),              # title
    (0x006B, 0x009B), (0x0076, 0x009B),              # grade
    (0x00AC, 0x011A), (0x00DF, 0x011A), (0x00FE, 0x011A),  # cost
    (0x012A, 0x0134),                                # sliDay find -> after stloc.2
    (0x013E, 0x015C), (0x0145, 0x015C),              # bottleneck
    (0x0169, 0x0173), (0x016E, 0x0173),              # iptNum
    (0x018A, 0x01AB), (0x018B, 0x01AB),              # slider listener
    (0x01D7, 0x01F1), (0x01DC, 0x01F1),              # btnLeft
    (0x0201, 0x021B), (0x0206, 0x021B),              # btnRight
    (0x022B, 0x0245), (0x0230, 0x0245),              # btnMax
]
PRE_GUARD_BEFORE = 0x018A
PRE_GUARD_FIELDS = ["costText", "goNum"]
PRE_GUARD_END = RET_OFF  # jump to ret

# compute k (ldnull count) per guard: skip path must land at label depth
# skip_arrive = depth_after[A] - 1 (dup +1, brtrue -1, pop -1) + k
# k = depth_at_label - depth_after[A] + 1
# depth_at_label: label sits AFTER instruction L_ins -> depth_after[L_ins]
# (for PRE_GUARD_END label = before ret = depth_before[RET])
label_depth = {}
for _, lab in GUARDS:
    label_depth[lab] = depth_after[lab]
label_depth[PRE_GUARD_END] = depth_before[RET_OFF]

# --------------------------------------------------------------- encodings
def enc_ldfld(token):
    return b"\x7b" + struct.pack("<I", token)


FIELD_RID = {str(f.Name): i for i, f in enumerate(md.Field, start=1)}


def fld(name):
    return 0x04000000 | FIELD_RID[name]


# ------------------------------------------------------------- assemble pass
guards_by_after = {}
for a, lab in GUARDS:
    guards_by_after.setdefault(a, []).append(lab)

out = bytearray()
pos_of = {}
label_pos = {}
pending8 = []   # (pos, label)
pending32 = []  # (pos, label)
linear_expect = {}  # label offset -> depth expected (from skip computation)
taken_expect = {}   # offset -> depth expected at branch target (from brtrue)

ordered_guards = sorted(guards_by_after)


def emit_guard(after_off, label):
    D_A = depth_after[after_off]
    D_L = label_depth[label]
    k = D_L - D_A + 1
    drops = 0
    if k < 0:
        drops = -k
        k = 0
    print(f"guard after {hex(after_off)} -> L {hex(label)}: D_A={D_A} D_L={D_L} k={k} drops={drops}")
    # dup; brtrue.s T; pop x(1+drops); ldnull x k; br L32; T:
    base = len(out)
    out.append(0x25)            # dup
    out.append(0x2D)            # brtrue.s
    rel8_pos = len(out)
    out.append(0x00)            # placeholder
    out.extend(b"\x26" * (1 + drops))
    out.extend(b"\x14" * k)
    out.append(0x38)            # br (long)
    rel32_pos = len(out)
    out.extend(b"\x00\x00\x00\x00")
    t_tgt = len(out)
    # patch brtrue.s: from after its operand to t_tgt
    out[rel8_pos] = (t_tgt - (rel8_pos + 1)) & 0xFF
    pending32.append((rel32_pos, label))
    print(f"    emitted @{hex(base)}: {out[base:].hex()}")
    return t_tgt


pre_done = False
for off in ordered:
    # label BEFORE instruction only for the ret special-case
    if off == PRE_GUARD_END:
        label_pos[off] = len(out)
    # pre-guard before 0x18A
    if off == PRE_GUARD_BEFORE and not pre_done:
        pre_done = True
        D_prev = depth_before[PRE_GUARD_BEFORE]
        D_ret = depth_before[RET_OFF]
        for idx, fname in enumerate(PRE_GUARD_FIELDS):
            enter = D_prev  # T path is net0 vs original entry depth
            k = D_ret - enter
            print(f"pre-guard {fname}: enter={enter} D_ret={D_ret} k={k}")
            if k < 0:
                raise SystemExit("pre-guard k negative")
            base = len(out)
            out.append(0x06)              # ldloc.0
            out += enc_ldfld(fld(fname))
            out.append(0x2D)              # brtrue.s
            rel8_pos = len(out)
            out.append(0x00)
            out.extend(b"\x14" * k)       # ldnull x k: skip-path depth pad
            out.append(0x38)              # br long -> END
            rel32_pos = len(out)
            out.extend(b"\x00\x00\x00\x00")
            t_tgt = len(out)
            out[rel8_pos] = (t_tgt - (rel8_pos + 1)) & 0xFF
            pending32.append((rel32_pos, PRE_GUARD_END))
    pos_of[off] = len(out)
    out += ins_bytes(off)
    if off != PRE_GUARD_END:
        label_pos[off] = len(out)  # labels sit after their instruction
    for lab in guards_by_after.get(off, []):
        emit_guard(off, lab)

# resolve pending branches
for p8, lab in pending8:
    tgt = label_pos[lab]
    rel = tgt - (p8 + 1)
    assert -128 <= rel <= 127, rel
    out[p8] = rel & 0xFF
for p32, lab in pending32:
    tgt = label_pos[lab]
    rel = tgt - (p32 + 4)
    struct.pack_into("<i", out, p32, rel)

# fix original bge.un.s rel8
bge_off = 0x013C
bge_ins = ins_by_off[bge_off]
assert bge_ins.opcode.name == "bge.un.s"
bge_start = pos_of[bge_off]
orig_op = code[bge_off - 12]
assert out[bge_start] == orig_op, (hex(out[bge_start]), hex(orig_op))
tgt_off = bge_ins.operand  # dncil target offset (incl. 12B header)
assert tgt_off in pos_of, hex(tgt_off)
rel = pos_of[tgt_off] - (bge_start + 2)
assert -128 <= rel <= 127, rel
out[bge_start + 1] = rel & 0xFF

code_new = bytes(out)
print(f"codesize {orig_codesize} -> {len(code_new)} (+{len(code_new)-orig_codesize})")

hdr = bytearray(orig_hdr)
hdr[0] |= 0x08   # InitLocals: skipped guards leave locals zeroed (null)
hdr[0] &= ~0x10  # clear MoreSects: IL has no leave/endfinally -> no EH section;
                 # new body would otherwise make the loader read zeroed bytes as one
struct.pack_into("<H", hdr, 2, orig_maxstack + 8)
struct.pack_into("<I", hdr, 4, len(code_new))
new_body = bytes(hdr) + code_new

# ------------------------------------------------------- path-aware verifier
def verify(body_bytes, hdr_bytes):
    b = read_method_body_from_bytes(body_bytes + b"\x00" * 16)
    # rebuild instruction list from raw code with our own light decoder? use dncil on a temp buffer
    return b


# easier: verify on the patched file after writing (below)

# ------------------------------------------------------- relocate into .reloc
data = bytearray(open(SRC, "rb").read())
e_lfanew = struct.unpack_from("<I", data, 0x3C)[0]
num_sec = struct.unpack_from("<H", data, e_lfanew + 6)[0]
size_opt = struct.unpack_from("<H", data, e_lfanew + 20)[0]
sectab = e_lfanew + 24 + size_opt
assert num_sec == 3
r = sectab + 2 * 40
assert data[r:r + 8].startswith(b".reloc")
old_rawptr = struct.unpack_from("<I", data, r + 20)[0]
old_rawsize = struct.unpack_from("<I", data, r + 16)[0]

NEW_OFF = old_rawptr + (NEW_RVA - RELOC_RVA_BASE)
need_end = NEW_OFF + len(new_body)
new_rawsize = (need_end - old_rawptr + 0x1FF) & ~0x1FF
if old_rawptr + new_rawsize > len(data):
    data.extend(b"\x00" * (old_rawptr + new_rawsize - len(data)))
data[NEW_OFF:NEW_OFF + len(new_body)] = new_body
new_vs = (NEW_RVA - RELOC_RVA_BASE) + len(new_body)
struct.pack_into("<I", data, r + 8, new_vs)
struct.pack_into("<I", data, r + 16, new_rawsize)
struct.pack_into("<I", data, r + 36, 0x60000020)  # code|exec|read, not discardable

# --------------------------------------------------- MethodDef.RVA update
meta_rva = struct.unpack_from("<I", data, e_lfanew + 24 + 96 + 14 * 8)[0]


def align4(x):
    return (x + 3) & ~3


def rva_to_off(rva):
    for i in range(num_sec):
        s = sectab + i * 40
        va = struct.unpack_from("<I", data, s + 12)[0]
        vs = struct.unpack_from("<I", data, s + 8)[0]
        rawsz = struct.unpack_from("<I", data, s + 16)[0]
        rawptr = struct.unpack_from("<I", data, s + 20)[0]
        if va <= rva < va + max(vs, rawsz):
            return rawptr + (rva - va)
    raise SystemExit(f"rva {hex(rva)} not mapped")


cli_off = rva_to_off(meta_rva)                 # COR20 header
meta_off = rva_to_off(struct.unpack_from("<I", data, cli_off + 8)[0])  # metadata root
assert data[meta_off:meta_off + 4] == b"BSJB"
verlen = struct.unpack_from("<I", data, meta_off + 12)[0]
nstreams = struct.unpack_from("<H", data, meta_off + align4(16 + verlen) + 2)[0]
pos = meta_off + align4(16 + verlen) + 4
streams = {}
for _ in range(nstreams):
    soff, ssize = struct.unpack_from("<II", data, pos)
    pos += 8
    name = b""
    while data[pos] != 0:
        name += bytes([data[pos]])
        pos += 1
    pos += 1
    pos = meta_off + ((pos - meta_off + 3) & ~3)
    streams[name.decode()] = meta_off + soff

tilde_off = streams["#~"]
heap_sizes = data[tilde_off + 6]
valid = struct.unpack_from("<Q", data, tilde_off + 8)[0]
p = tilde_off + 24
rowcounts = {}
for bit in range(64):
    if valid >> bit & 1:
        rowcounts[bit] = struct.unpack_from("<I", data, p)[0]
        p += 4
tables_start = p


def coded(tagbits, tables):
    mx = max(rowcounts.get(t, 0) for t in tables)
    return 4 if mx >= (1 << (16 - tagbits)) else 2


def simple(t):
    return 4 if rowcounts.get(t, 0) >= 65536 else 2


strsz = 4 if heap_sizes & 1 else 2
guidsz = 4 if heap_sizes & 2 else 2
blobsz = 4 if heap_sizes & 4 else 2
t0 = 2 + strsz + 3 * guidsz
t1 = coded(2, [0, 26, 35, 1]) + 2 * strsz
t2 = 4 + 2 * strsz + coded(2, [2, 1, 27]) + simple(4) + simple(6)
t4 = 2 + strsz + blobsz
t6 = 4 + 2 + 2 + strsz + blobsz + simple(8)
sizes = {0: t0, 1: t1, 2: t2, 4: t4, 6: t6}
acc = tables_start
method_off = None
for bit in range(64):
    if valid >> bit & 1:
        sz = sizes.get(bit)
        if sz is None:
            if bit < 6:
                raise SystemExit(f"unexpected table {bit}")
            break
        if bit == 6:
            method_off = acc
        acc += sz * rowcounts[bit]
assert method_off is not None
row = method_off + (METHOD_RID - 1) * t6
old_rva = struct.unpack_from("<I", data, row)[0]
assert old_rva == TARGET_RVA, hex(old_rva)
struct.pack_into("<I", data, row, NEW_RVA)

open(DST, "wb").write(bytes(data))
print(f"written {DST} ({len(data)} bytes), MethodDef[{METHOD_RID}] -> {hex(NEW_RVA)}")

# ------------------------------------------------------------- verify pass
pe2 = dnfile.dnPE(DST)
md2 = pe2.net.mdtables
assert md2.MethodDef[METHOD_RID - 1].Rva == NEW_RVA
b2 = read_method_body_from_bytes(pe2.get_data(NEW_RVA, 8192))
assert b2.code_size == len(code_new), (b2.code_size, len(code_new))
print(f"verify: ins={len(b2.instructions)} handlers={len(b2.exception_handlers)}")

# path-aware stack simulation
def pop_push2(t, is_newobj):
    tbl = (t >> 24) & 0xFF
    r = t & 0xFFFFFF
    if tbl == 0x0A:
        sig = bytes(md2.MemberRef[r - 1].Signature.value)
    elif tbl == 0x06:
        sig = bytes(md2.MethodDef[r - 1].Signature.value)
    elif tbl == 0x2B:
        sig = bytes(md2.MethodSpec[r - 1].Method.row.Signature.value)
    else:
        raise SystemExit(f"bad token {hex(t)}")
    p = 0
    cc = sig[p]
    p += 1
    hasthis = bool(cc & 0x20)
    if cc & 0x10:
        p += 1 if sig[p] < 0x80 else (2 if sig[p] < 0xC0 else 4)
    pc = sig[p]
    p += 1

    def sk(pp):
        et = sig[pp]
        pp += 1
        if et in (0x11, 0x12):
            pp += 1 if sig[pp] < 0x80 else (2 if sig[pp] < 0xC0 else 4)
        elif et in (0x1F, 0x20):
            pp += 1 if sig[pp] < 0x80 else (2 if sig[pp] < 0xC0 else 4)
            pp = sk(pp)
        elif et == 0x10:
            pp = sk(pp)
        elif et == 0x15:
            pp = sk(pp)
            if sig[pp] < 0x80:
                n = sig[pp]
                pp += 1
            elif sig[pp] < 0xC0:
                n = ((sig[pp] & 0x3F) << 8) | sig[pp + 1]
                pp += 2
            else:
                n = ((sig[pp] & 0x1F) << 24) | (sig[pp + 1] << 16) | (sig[pp + 2] << 8) | sig[pp + 3]
                pp += 4
            for _ in range(n):
                pp = sk(pp)
        return pp

    ret_void = sig[p] == 0x01
    p = sk(p)
    for _ in range(pc):
        p = sk(p)
    pops = pc + (0 if is_newobj else (1 if hasthis else 0))
    npush = 1 if is_newobj else (0 if ret_void else 1)
    return pops, npush


def se(n):
    if n in ("ldfld", "ldflda", "ldvirtftn"):
        return 1, 1
    if (n.startswith("ldc") or n in ("ldstr", "ldnull", "ldtoken", "ldsfld",
                                      "ldftn", "newarr") or n.startswith("ldloc")
            or n.startswith("ldarg")):
        return 0, 1
    if n == "dup":
        return 0, 1
    if n == "pop":
        return 1, 0
    if n.startswith("stloc") or n in ("starg.s", "stsfld"):
        return 1, 0
    if n == "stfld":
        return 2, 0
    if n in ("stelem.ref", "stelem.i4"):
        return 3, 0
    if n.startswith("conv"):
        return 0, 1
    if n in ("add", "sub", "mul", "div", "rem", "and", "or", "xor", "shl", "shr", "ceq", "cgt", "clt"):
        return 2, 1
    if n in ("br", "br.s"):
        return 0, 0
    if n.startswith(("brtrue", "brfalse")):
        return 1, 0
    if n.startswith(("ble", "blt", "bge", "bgt", "beq", "bne")):
        return 2, 0
    if n in ("leave", "leave.s", "ret", "nop", "endfinally", "rethrow"):
        return 0, 0
    if n in ("initobj", "switch"):
        return 1, 0
    if n == "throw":
        return 1, 0
    return None


by_off = {i.offset: i for i in b2.instructions}
seq = sorted(by_off)
seq_index = {o: i for i, o in enumerate(seq)}

def step(off, depth):
    """Return (next_off, depth_after, error_or_None)."""
    i = by_off[off]
    n = i.opcode.name
    if n in ("call", "callvirt", "newobj"):
        pops, npush = pop_push2(i.operand.value, n == "newobj")
        depth += npush - pops
    else:
        eff = se(n)
        if eff is None:
            return None, depth, f"unhandled {n} at {hex(off)}"
        p_, r_ = eff
        depth += r_ - p_
    if depth < 0:
        return None, depth, f"underflow at {hex(off)} {n}"
    return i, depth, None

# worklist dataflow over the forward-only CFG
visited = {}          # offset -> (depth, path_tag)
work = [(seq[0], 0, ())]
errors = []
finals = []
while work:
    off, depth, path = work.pop()
    if off in visited:
        vdepth, vpath = visited[off]
        if vdepth != depth:
            errors.append(f"merge mismatch at {hex(off)}: {vdepth}(path {vpath}) vs {depth}(path {path})")
        continue
    visited[off] = (depth, path)
    i, nd, err = step(off, depth)
    if err:
        errors.append(err)
        break
    n = i.opcode.name
    if n == "ret":
        finals.append((off, nd, path))
        continue
    if n in ("br", "br.s"):
        work.append((i.operand, nd, path))
        continue
    if n.startswith(("brtrue", "brfalse")):
        work.append((i.operand, nd, path + (f"T@{hex(off)}",)))   # taken = guard skip/cond-true
        nxt = seq_index[off] + 1
        if nxt < len(seq):
            work.append((seq[nxt], nd, path))
        continue
    if n.startswith(("ble", "blt", "bge", "bgt", "beq", "bne")):
        work.append((i.operand, nd, path + (f"C@{hex(off)}",)))
        nxt = seq_index[off] + 1
        if nxt < len(seq):
            work.append((seq[nxt], nd, path))
        continue
    nxt = seq_index[off] + 1
    if nxt < len(seq):
        work.append((seq[nxt], nd, path))

print(f"patched sim: ret_arrivals={finals} (original {ORIG_FINAL}) visited={len(visited)}/{len(seq)}")
if len(finals) != 1:
    errors.append(f"expected 1 ret arrival, got {finals}")
print(f"errors={errors}")
# --- all-null path trace: brtrue/cond always fall, br jumps ---
trace = []
t_off = seq[0]
t_depth = 0
seen = set()
while t_off is not None and t_off not in seen:
    seen.add(t_off)
    i2 = by_off[t_off]
    i3, nd2, err2 = step(t_off, t_depth)
    if err2:
        trace.append((t_off, t_depth, 'ERR', err2))
        break
    nn = i3.opcode.name
    trace.append((t_off, t_depth, nn, ''))
    if nn == 'ret':
        break
    if nn in ('br', 'br.s'):
        t_off = i3.operand
        t_depth = nd2
        continue
    t_depth = nd2
    ni = seq_index[t_off] + 1
    t_off = seq[ni] if ni < len(seq) else None

print('--- all-null path trace (offset, depth_at_entry) ---')
for t in trace:
    print(f'  {hex(t[0])}: d={t[1]} {t[2]} {t[3]}')

if errors:
    raise SystemExit("verification failed")
if finals and finals[0][1] != ORIG_FINAL:
    raise SystemExit(f"ret depth {finals[0][1]} != original {ORIG_FINAL}")
print("ALL OK")
