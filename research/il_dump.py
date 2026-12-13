#!/usr/bin/env python3
"""IL/method dumper for Assembly-CSharp.dll (dnfile + dncil).

Usage:
  python3 research/il_dump.py --sig "MartialTool|UnitActionMartialEquip" ...
  python3 research/il_dump.py --il "MartialTool" --il "UnitCtrlBase:Attack"

One process = one slow PE parse (~2 min), so batch all requests per run.
Output: stdout (redirect to file).
"""
import argparse
import re
import sys

import dnfile
from dncil.cil.body import CilMethodBody
from dncil.cil.body.reader import CilMethodBodyReaderBytes

DLL = "/tmp/modkit/Assembly-CSharp.dll"


def resolve(pe, token):
    t = int(token)
    table = t >> 24
    idx = (t & 0xFFFFFF) - 1
    try:
        if table == 0x06:
            m = pe.net.mdtables.MethodDef[idx]
            return "method:" + str(m.Name)
        if table == 0x0A:
            r = pe.net.mdtables.MemberRef[idx]
            cname = ""
            try:
                cr = r.Class.row
                cname = str(getattr(cr, "TypeName", "") or getattr(cr, "Name", ""))
            except Exception:
                pass
            return "member:" + (cname + "::" if cname else "") + str(r.Name)
        if table == 0x01:
            r = pe.net.mdtables.TypeRef[idx]
            return "typeref:" + str(r.TypeNamespace) + "." + str(r.TypeName)
        if table == 0x02:
            r = pe.net.mdtables.TypeDef[idx]
            return "typedef:" + str(r.TypeName)
        if table == 0x04:
            r = pe.net.mdtables.Field[idx]
            return "field:" + str(r.Name)
        if table == 0x70:
            try:
                s = pe.net.user_strings.get(t & 0xFFFFFF)
                return "str:" + repr(str(s))
            except Exception:
                return "str#%x" % (t & 0xFFFFFF)
        if table == 0x1B:
            return "typespec#%x" % (t & 0xFFFFFF)
        if table == 0x2B:
            return "methodspec#%x" % (t & 0xFFFFFF)
    except Exception as e:
        return "tok_%x(err:%s)" % (t, e)
    return "tok_%x" % t


def param_names(m):
    try:
        names = []
        for p in m.ParamList:
            row = p.row
            seq = int(row.Sequence)
            if seq == 0:
                continue
            names.append(str(row.Name))
        return names
    except Exception:
        return []


def method_body(pe, m):
    rva = int(m.Rva) if m.Rva else 0
    if not rva:
        return None, "no-body"
    try:
        raw = pe.get_data(rva, 16)
        b0 = raw[0]
        fmt = b0 & 0x3
        if fmt == 0x2:  # tiny (CORILMETHOD_TINYFORMAT=0x2)
            hdr_size = 1
            code_size = b0 >> 2
        elif fmt == 0x3:  # fat (CORILMETHOD_FATFORMAT=0x3)
            hdr_size = ((int.from_bytes(raw[0:2], "little") >> 12) & 0xF) * 4
            code_size = int.from_bytes(raw[4:8], "little")
        else:
            return None, "bad-fmt:%d" % fmt
        if code_size <= 0 or code_size > 2_000_000:
            return None, "bad-size:%d" % code_size
        data = pe.get_data(rva + hdr_size, code_size)
        body = CilMethodBody(CilMethodBodyReaderBytes(data))
        return body, None
    except Exception as e:
        return None, "parse-fail:%s" % e


def dump_type_sig(pe, td, out):
    tname = str(td.TypeName)
    out.append("== %s ==" % tname)
    # fields
    try:
        for f in td.FieldList:
            fr = f.row
            out.append("  field %s" % str(fr.Name))
    except Exception:
        pass
    for m in td.MethodList:
        try:
            mr = m.row
        except Exception:
            continue
        name = str(mr.Name)
        ps = param_names(mr)
        out.append("  fn %s(%s)" % (name, ", ".join(ps)))


def dump_type_il(pe, td, filt, out):
    tname = str(td.TypeName)
    out.append("== IL %s (filter=%s) ==" % (tname, filt or "*"))
    for m in td.MethodList:
        try:
            mr = m.row
        except Exception:
            continue
        name = str(mr.Name)
        if filt and not re.search(filt, name, re.I):
            continue
        ps = param_names(mr)
        out.append("  --- %s(%s) ---" % (name, ", ".join(ps)))
        body, err = method_body(pe, mr)
        if err:
            out.append("      [%s]" % err)
            continue
        for ins in body.instructions:
            op = ins.operand
            if op is None:
                txt = ""
            elif hasattr(op, "value") and not isinstance(op, (str, bytes, int, float)):
                txt = "-> " + resolve(pe, op.value)
            elif isinstance(op, int) and ins.operand and str(ins.opcode).startswith(("call", "stfld", "ldfld", "newobj", "ldsfld")):
                txt = "-> " + resolve(pe, op)
            elif isinstance(op, int) and op > 0x06000000:
                txt = "-> " + resolve(pe, op)
            else:
                txt = str(op)
            out.append("      %04x %-14s %s" % (ins.offset, str(ins.opcode), txt))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dll", default=DLL)
    ap.add_argument("--sig", action="append", default=[], help="type-name regex: signatures only")
    ap.add_argument("--il", action="append", default=[], help="TypeName or TypeName:methodfilter")
    ap.add_argument("--out", default="-")
    ap.add_argument("--find", action="append", default=[], help="method-name regex: list declaring types")
    args = ap.parse_args()

    pe = dnfile.dnPE(args.dll)
    md = pe.net.mdtables
    wanted_sig = [re.compile(p, re.I) for p in args.sig]
    wanted_il = []
    for spec in args.il:
        if ":" in spec:
            tn, mf = spec.split(":", 1)
        else:
            tn, mf = spec, ""
        wanted_il.append((re.compile(tn, re.I), mf))
    wanted_find = [re.compile(p, re.I) for p in args.find]
    out = []
    for td in md.TypeDef:
        tname = str(td.TypeName)
        if wanted_find:
            for m in td.MethodList:
                try:
                    mn = str(m.row.Name)
                except Exception:
                    continue
                for rx in wanted_find:
                    if rx.search(mn):
                        out.append("find: %s::%s" % (tname, mn))
                        break
        for rx in wanted_sig:
            if rx.search(tname):
                dump_type_sig(pe, td, out)
                break
        for rx, mf in wanted_il:
            if rx.search(tname):
                dump_type_il(pe, td, mf, out)
                break
    text = "\n".join(out)
    if args.out == "-":
        sys.stdout.write(text + "\n")
    else:
        open(args.out, "w", encoding="utf-8").write(text + "\n")
        print("wrote %s (%d lines)" % (args.out, len(out)), file=sys.stderr)


if __name__ == "__main__":
    main()
