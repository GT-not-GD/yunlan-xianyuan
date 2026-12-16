#!/usr/bin/env python3
"""Remap the mod-sole-id string consumed by GetModPathRoot inside a TOI mod dll.

A merged package only registers its own soleID with the game.  A dll that
still asks GetModPathRoot for its original standalone id gets the game root
back, so its config helper degrades to <game>\\ModAssets\\... and the config
files have to be copied outside the package.  Retargeting that id string to
the package soleID makes GetConfFilePath resolve to the package folder, and
the package's own ModAssets directory is used instead.

Method:
  * find every call site of MemberRef GetModPathRoot and resolve the id
    string feeding it (an inline ldstr, or a single-ldstr getter method);
  * assert each resolved id equals OLD_ID, then rewrite that exact #US heap
    entry in place (OLD_ID and NEW_ID must be equal length, so file size,
    heap offsets and every token stay identical);
  * verify: byte diff is exactly the UTF-16 low bytes of the id, the file
    re-parses, and the resolved id now equals NEW_ID.

Usage:
  python3 patch_pathroot.py SRC DST OLD_ID NEW_ID
  python3 patch_pathroot.py SRC DST OLD_ID NEW_ID --print-ids   (no write)
"""
import argparse
import struct
import sys

import dnfile
from dncil.cil.body.reader import read_method_body_from_bytes

GMPR_NAME = 'GetModPathRoot'


def rva_to_off(pe, rva):
    for s in pe.sections:
        va = s.VirtualAddress
        size = max(s.Misc_VirtualSize, s.SizeOfRawData)
        if va <= rva < va + size:
            return s.PointerToRawData + (rva - va)
    raise ValueError('RVA not in any section: 0x%x' % rva)


def us_location(pe):
    """File offset of the #US heap payload (metadata-relative stream offset)."""
    meta_off = rva_to_off(pe, pe.net.struct.MetaDataRva)
    stream = pe.net.metadata.streams[b'#US']
    return meta_off + stream.struct.Offset


def _compressed_uint(data, p):
    b = data[p]
    if b & 0x80 == 0:
        return b, p + 1
    if b & 0xC0 == 0x80:
        return ((b & 0x3F) << 8) | data[p + 1], p + 2
    return (((b & 0x1F) << 24) | (data[p + 1] << 16)
            | (data[p + 2] << 8) | data[p + 3]), p + 4


def gmp_tokens(pe):
    """Token set of MemberRef/MethodDef entries named GetModPathRoot."""
    md = pe.net.mdtables
    tokens = set()
    for table, table_id in ((md.MemberRef, 0x0A), (md.MethodDef, 0x06)):
        for i, row in enumerate(table):
            try:
                if str(row.Name) == GMPR_NAME:
                    tokens.add((table_id << 24) | (i + 1))
            except Exception:
                continue
    if not tokens:
        raise SystemExit('no %s reference found' % GMPR_NAME)
    return tokens


def _ldstr_value(pe, ins):
    tok = getattr(ins.operand, 'value', ins.operand)
    return str(pe.net.user_strings.get(tok & 0xFFFFFF)), tok


def _const_string_method(pe, rid):
    """MethodDef rid must be exactly 'ldstr X; ret' -> X (and its token)."""
    row = pe.net.mdtables.MethodDef[rid - 1]
    if not row.Rva:
        return None
    body = read_method_body_from_bytes(pe.get_data(row.Rva, 8192))
    ins = [i for i in body.instructions if i.opcode.name != 'nop']
    if len(ins) != 2 or ins[0].opcode.name != 'ldstr' or ins[1].opcode.name != 'ret':
        return None
    return _ldstr_value(pe, ins[0])


def resolve_ids(path_or_pe):
    """Yield (method_name, id_string, us_index) for each GetModPathRoot call."""
    pe = path_or_pe if isinstance(path_or_pe, dnfile.dnPE) else dnfile.dnPE(path_or_pe)
    tokens = gmp_tokens(pe)
    md = pe.net.mdtables
    found = []
    for row in md.MethodDef:
        if not row.Rva:
            continue
        try:
            body = read_method_body_from_bytes(pe.get_data(row.Rva, 8192))
        except Exception:
            continue
        ins_list = list(body.instructions)
        for i, ins in enumerate(ins_list):
            if ins.opcode.name not in ('call', 'callvirt'):
                continue
            tok = getattr(ins.operand, 'value', ins.operand)
            if not isinstance(tok, int) or tok not in tokens:
                continue
            prev = ins_list[i - 1] if i > 0 else None
            if prev is None:
                raise SystemExit('no id operand before %s in %s' % (GMPR_NAME, row.Name))
            if prev.opcode.name == 'ldstr':
                value, ldstr_tok = _ldstr_value(pe, prev)
            elif prev.opcode.name in ('call', 'callvirt'):
                ptok = getattr(prev.operand, 'value', prev.operand)
                if (ptok >> 24) != 0x06:
                    raise SystemExit('unexpected id producer in %s' % row.Name)
                const = _const_string_method(pe, ptok & 0xFFFFFF)
                if const is None:
                    raise SystemExit('id producer not a const-string method in %s' % row.Name)
                value, ldstr_tok = const
            else:
                raise SystemExit('unexpected id producer %s in %s' % (prev.opcode.name, row.Name))
            found.append((str(row.Name), value, ldstr_tok & 0xFFFFFF))
    if not found:
        raise SystemExit('no %s call sites found' % GMPR_NAME)
    return pe, found


def patch(src, dst, old_id, new_id):
    if len(old_id) != len(new_id):
        raise SystemExit('id length mismatch: %r vs %r (in-place edit needs equal length)'
                         % (old_id, new_id))
    data = bytearray(open(src, 'rb').read())
    pe, sites = resolve_ids(src)
    for method, value, _idx in sites:
        if value != old_id:
            raise SystemExit('unexpected id %r feeding %s in %s (want %r)'
                             % (value, GMPR_NAME, method, old_id))
    us_off = us_location(pe)
    patched_offsets = set()
    for _method, _value, idx in sites:
        p = us_off + idx
        length, data_start = _compressed_uint(data, p)
        if length < 1:
            raise SystemExit('bad US entry at idx %d' % idx)
        current = bytes(data[data_start:data_start + length - 1])  # drop terminal flag byte
        if current.decode('utf-16-le') != old_id:
            raise SystemExit('US entry %d bytes %r != %r' % (idx, current, old_id))
        patched_offsets.add((data_start, length - 1))
    before = bytes(data)
    for data_start, nbytes in patched_offsets:
        data[data_start:data_start + nbytes] = new_id.encode('utf-16-le')
    if len(data) != len(before):
        raise SystemExit('file size changed')
    diff = [i for i in range(len(before)) if before[i] != data[i]]
    expected = set()
    for data_start, nbytes in patched_offsets:
        expected.update(i for i in range(data_start, data_start + nbytes)
                        if before[i] != data[i])
    if set(diff) != expected:
        raise SystemExit('unexpected byte diff: %r' % (diff,))
    with open(dst, 'wb') as f:
        f.write(bytes(data))
    # verify the written file
    pe2, sites2 = resolve_ids(dst)
    if len(sites2) != len(sites):
        raise SystemExit('call site count changed after patch')
    for method, value, _idx in sites2:
        if value != new_id:
            raise SystemExit('post-patch id %r in %s != %r' % (value, method, new_id))
    print('[OK] %s: %d site(s) %r -> %r, %d byte(s) differ, size %d'
          % (dst.rsplit('/', 1)[-1], len(sites2), old_id, new_id, len(diff), len(data)))
    return len(diff)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('src')
    ap.add_argument('dst')
    ap.add_argument('old_id')
    ap.add_argument('new_id')
    ap.add_argument('--print-ids', action='store_true',
                    help='only print resolved ids, write nothing')
    a = ap.parse_args()
    if a.print_ids:
        _pe, sites = resolve_ids(a.src)
        for method, value, idx in sites:
            print('%s: id=%r us_idx=%d' % (method, value, idx))
        return
    patch(a.src, a.dst, a.old_id, a.new_id)


if __name__ == '__main__':
    main()
