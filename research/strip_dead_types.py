#!/usr/bin/env python3
"""Strip TypeDef rows (and owned rows) from .NET dlls: rebuild #~ + #Blob in place.

Keeps #Strings/#US/#GUID verbatim and pads the metadata region to its original
size so every method-body RVA stays valid. Remaps RIDs in table columns, blob
signatures and IL token operands. Aborts if a surviving row references a removed
row (audit miss) or on any unparsable construct.

Usage: strip_types.py in.dll out.dll --rows 2,3,5,6 [--no-validate]
"""
import sys, os, struct, json, tempfile
import dnfile
from dncil.cil.body.reader import read_method_body_from_bytes
from dncil.clr.token import Token

TABLE_SCHEMA = {
    'Module': [('Generation','u2'),('Name','str'),('Mvid','guid'),('EncId','guid'),('EncBaseId','guid')],
    'TypeRef': [('ResolutionScope','coded:ResolutionScope'),('TypeName','str'),('TypeNamespace','str')],
    'TypeDef': [('Flags','u4'),('TypeName','str'),('TypeNamespace','str'),('Extends','coded:TypeDefOrRef'),('FieldList','rid:Field'),('MethodList','rid:MethodDef')],
    'Field': [('Flags','u2'),('Name','str'),('Signature','blob')],
    'MethodDef': [('Rva','u4'),('ImplFlags','u2'),('Flags','u2'),('Name','str'),('Signature','blob'),('ParamList','rid:Param')],
    'Param': [('Flags','u2'),('Sequence','u2'),('Name','str')],
    'InterfaceImpl': [('Class','rid:TypeDef'),('Interface','coded:TypeDefOrRef')],
    'MemberRef': [('Class','coded:MemberRefParent'),('Name','str'),('Signature','blob')],
    'Constant': [('Type','u1'),('Padding','u1'),('Parent','coded:HasConstant'),('Value','blob')],
    'CustomAttribute': [('Parent','coded:HasCustomAttribute'),('Type','coded:CustomAttributeType'),('Value','blob')],
    'StandAloneSig': [('Signature','blob')],
    'PropertyMap': [('Parent','rid:TypeDef'),('PropertyList','rid:Property')],
    'Property': [('Flags','u2'),('Name','str'),('Type','blob')],
    'MethodSemantics': [('Semantics','u2'),('Method','rid:MethodDef'),('Association','coded:HasSemantics')],
    'MethodImpl': [('Class','rid:TypeDef'),('MethodBody','coded:MethodDefOrRef'),('MethodDeclaration','coded:MethodDefOrRef')],
    'ModuleRef': [('Name','str')],
    'TypeSpec': [('Signature','blob')],
    'ImplMap': [('MappingFlags','u2'),('MemberForwarded','coded:MemberForwarded'),('ImportName','str'),('ImportScope','rid:ModuleRef')],
    'FieldRVA': [('Rva','u4'),('Field','rid:Field')],
    'FieldMarshal': [('Parent','coded:HasFieldMarshal'),('NativeType','blob')],
    'FieldLayout': [('Offset','u4'),('Field','rid:Field')],
    'EncLog': [('Token','u4'),('FuncCode','u4')],
    'EncMap': [('Token','u4')],
    'Assembly': [('HashAlgId','u4'),('MajorVersion','u2'),('MinorVersion','u2'),('BuildNumber','u2'),('RevisionNumber','u2'),('Flags','u4'),('PublicKey','blob'),('Name','str'),('Culture','str')],
    'AssemblyRef': [('MajorVersion','u2'),('MinorVersion','u2'),('BuildNumber','u2'),('RevisionNumber','u2'),('Flags','u4'),('PublicKey','blob'),('Name','str'),('Culture','str'),('HashValue','blob')],
    'ManifestResource': [('Offset','u4'),('Flags','u4'),('Name','str'),('Implementation','coded:Implementation')],
    'NestedClass': [('NestedClass','rid:TypeDef'),('EnclosingClass','rid:TypeDef')],
    'GenericParam': [('Number','u2'),('Flags','u2'),('Owner','coded:TypeOrMethodDef'),('Name','str')],
    'MethodSpec': [('Method','coded:MethodDefOrRef'),('Instantiation','blob')],
    'GenericParamConstraint': [('Owner','rid:GenericParam'),('Constraint','coded:TypeDefOrRef')],
    'DeclSecurity': [('Action','u2'),('Parent','coded:HasDeclSecurity'),('PermissionSet','blob')],
    'EventMap': [('Parent','rid:TypeDef'),('EventList','rid:Event')],
    'Event': [('Flags','u2'),('Name','str'),('EventType','coded:TypeDefOrRef')],
    'File': [('Flags','u4'),('Name','str'),('HashValue','blob')],
    'ExportedType': [('Flags','u4'),('TypeDefId','u4'),('Name','str'),('Namespace','str'),('Implementation','coded:Implementation')],
    'ClassLayout': [('PackingSize','u2'),('ClassSize','u4'),('Parent','rid:TypeDef')],
}

CODED = {
    'TypeDefOrRef': (2, ['TypeDef','TypeRef','TypeSpec']),
    'HasConstant': (2, ['Field','Param','Property']),
    'HasCustomAttribute': (5, ['MethodDef','Field','TypeRef','TypeDef','Param','InterfaceImpl','MemberRef','Module','DeclSecurity','Property','Event','StandAloneSig','ModuleRef','TypeSpec','Assembly','AssemblyRef','File','ExportedType','ManifestResource','GenericParam','GenericParamConstraint','MethodSpec']),
    'HasFieldMarshal': (1, ['Field','Param']),
    'HasDeclSecurity': (2, ['TypeDef','MethodDef','Assembly']),
    'MemberRefParent': (3, ['TypeDef','TypeRef','ModuleRef','MethodDef','TypeSpec']),
    'HasSemantics': (1, ['Event','Property']),
    'MethodDefOrRef': (1, ['MethodDef','MemberRef']),
    'MemberForwarded': (1, ['Field','MethodDef']),
    'Implementation': (2, ['File','AssemblyRef','ExportedType']),
    'CustomAttributeType': (3, [None,None,'MethodDef','MemberRef',None]),  # ECMA/dnfile: 2=MethodDef, 3=MemberRef
    'ResolutionScope': (2, ['Module','ModuleRef','AssemblyRef','TypeRef']),
    'TypeOrMethodDef': (1, ['TypeDef','MethodDef']),
}
CODED_ALT = dict(CODED)
CODED_ALT['CustomAttributeType'] = CODED['CustomAttributeType']

TABLE_ID = {'Module':0x00,'TypeRef':0x01,'TypeDef':0x02,'Field':0x04,'MethodDef':0x06,
    'Param':0x08,'InterfaceImpl':0x09,'MemberRef':0x0A,'Constant':0x0B,'CustomAttribute':0x0C,
    'DeclSecurity':0x0E,'ClassLayout':0x0F,'FieldLayout':0x10,'StandAloneSig':0x11,'EventMap':0x12,
    'Event':0x14,'PropertyMap':0x15,'Property':0x17,'MethodSemantics':0x18,'MethodImpl':0x19,
    'ModuleRef':0x1A,'TypeSpec':0x1B,'ImplMap':0x1C,'FieldRVA':0x1D,'FieldMarshal':0x0D,'FieldLayout':0x10,'EncLog':0x1E,'EncMap':0x1F,'Assembly':0x20,
    'AssemblyRef':0x23,'File':0x26,'ExportedType':0x27,'ManifestResource':0x28,'NestedClass':0x29,
    'MethodSpec':0x2B,'GenericParam':0x2A,'GenericParamConstraint':0x2C}
ID_TABLE = {v: k for k, v in TABLE_ID.items()}

class StripError(Exception): pass

def read_comp(b, i):
    if i >= len(b): return None, i
    x = b[i]
    if x & 0x80 == 0: return x, i + 1
    if x & 0xC0 == 0x80:
        if i + 1 >= len(b): return None, i
        return ((x & 0x3F) << 8) | b[i + 1], i + 2
    if i + 3 >= len(b): return None, i
    return ((x & 0x1F) << 24) | (b[i+1] << 16) | (b[i+2] << 8) | b[i+3], i + 4

def write_comp(v):
    if v < 0x80: return bytes([v])
    if v < 0x4000: return bytes([0x80 | (v >> 8), v & 0xFF])
    return bytes([0xC0 | (v >> 24), (v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF])

PRIMS = set(range(0x01, 0x0F)) | {0x16, 0x18, 0x19, 0x1C}
PRIM_SIZE = {0x01: 0, 0x02: 1, 0x03: 2, 0x04: 1, 0x05: 1, 0x06: 2, 0x07: 2,
             0x08: 4, 0x09: 4, 0x0A: 8, 0x0B: 8, 0x0C: 4, 0x0D: 8,
             0x18: 4, 0x19: 4, 0x1C: 4, 0x16: 4}

class Rewriter:
    def __init__(self, path, remove_typedef_rows, out_path):
        self.path = path
        self.out_path = out_path
        self.pe = dnfile.dnPE(path)
        self.raw = open(path, 'rb').read()
        self.remove_td = set()
        for r in remove_typedef_rows:
            if not (1 <= r <= 100000):
                raise StripError(f'--rows must be 1-based TypeDef rids, got {r}')
            self.remove_td.add(r)
        self.tables = {}
        self.maps = {}
        self.row_counts = {}
        self.removed = {}
        self._cat_alt = False

    # ---------- load ----------
    def load(self):
        md = self.pe.net.mdtables
        for name in TABLE_SCHEMA:
            t = getattr(md, name, None)
            if t is None: continue
            rows = []
            for i, r in enumerate(t, 1):
                st = r.struct
                keys = [k[0] for k in st.__keys__]
                vals = list(st.__unpacked_data_elms__)
                rows.append({'old': i, 'cols': dict(zip([k.split('_', 1)[0] for k in keys], vals)), 'dnrow': r})
            if rows:
                st0 = rows[0]['dnrow'].struct
                row_keys = [k[0] for k in st0.__keys__]
                fmt_chars = list(st0.__format_str__[1:])  # skip '<'
                import re as _re
                suf = _re.compile(r'_(StringIndex|GuidIndex|BlobIndex|CodedIndex|Index)$')
                if len(row_keys) != len(TABLE_SCHEMA[name]):
                    raise StripError(f'schema arity {name}: {row_keys}')
                for ch, key, (col, typ) in zip(fmt_chars, row_keys, TABLE_SCHEMA[name]):
                    base = suf.sub('', key)
                    if base != col:
                        raise StripError(f'schema mismatch {name}: dnfile col {key} vs mine {col}')
                    if typ in ('u1', 'u2', 'u4'):
                        want = {'u1': 'B', 'u2': 'H', 'u4': 'I'}[typ]
                        if ch != want:
                            raise StripError(f'width mismatch {name}.{col}: dnfile {ch} mine {want}')
                    else:
                        if ch not in ('H', 'I', 'i'):
                            raise StripError(f'index col {name}.{col} has format {ch}')
                    # suffix-type cross-check
                    if key.endswith('_StringIndex') and typ != 'str':
                        raise StripError(f'type mismatch {name}.{col}: key {key} vs {typ}')
                    if key.endswith('_GuidIndex') and typ != 'guid':
                        raise StripError(f'type mismatch {name}.{col}: key {key} vs {typ}')
                    if key.endswith('_BlobIndex') and typ != 'blob':
                        raise StripError(f'type mismatch {name}.{col}: key {key} vs {typ}')
                    if key.endswith('_CodedIndex') and not typ.startswith('coded:'):
                        raise StripError(f'type mismatch {name}.{col}: key {key} vs {typ}')
                    if key.endswith('_Index') and not key.endswith(('_StringIndex','_GuidIndex','_BlobIndex','_CodedIndex')) and not typ.startswith('rid:'):
                        raise StripError(f'type mismatch {name}.{col}: key {key} vs {typ}')
                self.tables[name] = rows
        # original row counts for ALL valid tables (guard against unhandled tables)
        valid = self.tilde_header()['valid']
        for i in range(64):
            if valid & (1 << i):
                if i not in ID_TABLE:
                    raise StripError(f'valid mask table 0x{i:02x} unknown')
                tname = ID_TABLE[i]
                cnt = len(getattr(md, tname, []) or [])
                if cnt and tname not in self.tables:
                    raise StripError(f'table {tname} has {cnt} rows but no schema loaded')

    def coded_tables(self, kind):
        return CODED[kind]

    def decode_coded(self, kind, raw):
        bits, names = self.coded_tables(kind)
        tag = raw & ((1 << bits) - 1)
        rid = raw >> bits
        if rid == 0 or tag >= len(names) or names[tag] is None: return None
        return names[tag], rid

    def row_by_id(self, tbl, rid):
        rows = self.tables.get(tbl)
        if not rows or rid < 1 or rid > len(rows): return None
        return rows[rid - 1]

    def verify_coded(self):
        # verify every coded column against dnfile's own resolution
        for name, rows in self.tables.items():
            for row in rows:
                for col, typ in TABLE_SCHEMA[name]:
                    if not typ.startswith('coded:'): continue
                    kind = typ.split(':')[1]
                    dn_attr = getattr(row['dnrow'], col, None)
                    if dn_attr is None: continue
                    raw = row['cols'][col]
                    res = self.decode_coded(kind, raw)
                    if raw == 0:
                        # null coded index (dnfile returns table[-1] garbage for row_index 0)
                        if res is not None:
                            raise StripError(f'null coded {name}.{col} decoded {res}')
                        continue
                    if res is None:
                        raise StripError(f'coded decode fail {name}.{col} raw=0x{raw:x} kind={kind}')
                    rr = self.row_by_id(*res)
                    dn_row = getattr(dn_attr, 'row', None)
                    if rr is None or rr['dnrow'] is not dn_row:
                        raise StripError(f'coded verify fail {name}.{col} raw=0x{raw:x} kind={kind}')

    # ---------- removal closure ----------
    def compute_removals(self):
        removed = {t: set() for t in self.tables}
        td_rows = self.tables.get('TypeDef', [])
        for r in self.remove_td:
            if not (1 <= r <= len(td_rows)):
                raise StripError(f'--rows out of range: TypeDef rid {r}')
        removed['TypeDef'] = set(self.remove_td)

        def assign(child, owners, col, out):
            rows = self.tables.get(child, [])
            n = len(rows)
            for idx, o in enumerate(owners):
                s = o['cols'][col]
                e = owners[idx+1]['cols'][col] if idx+1 < len(owners) else n + 1
                for rid in range(s, e):
                    out[rid] = o['old']
        field_owner = {}; meth_owner = {}
        assign('Field', td_rows, 'FieldList', field_owner)
        assign('MethodDef', td_rows, 'MethodList', meth_owner)
        param_owner = {}; assign('Param', self.tables.get('MethodDef', []), 'ParamList', param_owner)
        prop_owner = {}; assign('Property', self.tables.get('PropertyMap', []), 'PropertyList', prop_owner)
        pm_by_old = {r['old']: r for r in self.tables.get('PropertyMap', [])}
        event_owner = {}; assign('Event', self.tables.get('EventMap', []), 'EventList', event_owner)
        em_by_old = {r['old']: r for r in self.tables.get('EventMap', [])}

        changed = True
        while changed:
            changed = False
            killed = []
            def kill(tbl, rid1):
                # rid1 = 1-based ECMA rid
                if rid1 and tbl in self.tables and 1 <= rid1 <= len(self.tables[tbl]):
                    if rid1 not in removed[tbl]:
                        removed[tbl].add(rid1); killed.append(tbl)
            def kill_old(tbl, old0):
                if tbl in self.tables and old0 not in removed[tbl]:
                    removed[tbl].add(old0); killed.append(tbl)
            for f, o in field_owner.items():
                if o in removed['TypeDef']: kill('Field', f)
            for m, o in meth_owner.items():
                if o in removed['TypeDef']: kill('MethodDef', m)
            for p, o in param_owner.items():
                if o in removed['MethodDef']: kill('Param', p)
            for p, o in prop_owner.items():
                pm = pm_by_old.get(o)
                if pm and pm['cols']['Parent'] in removed['TypeDef']:
                    kill('Property', p)
            for e, o in event_owner.items():
                em = em_by_old.get(o)
                if em and em['cols']['Parent'] in removed['TypeDef']:
                    kill('Event', e)
            for row in self.tables.get('Event', []):
                if row['old'] in removed['Event']: continue
                res = self.decode_coded('TypeDefOrRef', row['cols']['EventType'])
                if res and res[0] == 'TypeDef' and res[1] in removed['TypeDef']:
                    kill_old('Event', row['old'])
            for row in self.tables.get('MethodSemantics', []):
                if row['cols']['Method'] in removed['MethodDef']:
                    kill_old('MethodSemantics', row['old'])
                res = self.decode_coded('HasSemantics', row['cols']['Association'])
                if res and res[0] == 'Property' and res[1] in removed['Property']:
                    kill_old('MethodSemantics', row['old'])
            for row in self.tables.get('MethodImpl', []):
                if row['cols']['Class'] in removed['TypeDef']:
                    kill_old('MethodImpl', row['old'])
                for c in ('MethodBody', 'MethodDeclaration'):
                    res = self.decode_coded('MethodDefOrRef', row['cols'][c])
                    if res and res[0] == 'MethodDef' and res[1] in removed['MethodDef']:
                        kill_old('MethodImpl', row['old'])
            for row in self.tables.get('InterfaceImpl', []):
                if row['cols']['Class'] in removed['TypeDef']:
                    kill_old('InterfaceImpl', row['old'])
                res = self.decode_coded('TypeDefOrRef', row['cols']['Interface'])
                if res and res[0] == 'TypeDef' and res[1] in removed['TypeDef']:
                    kill_old('InterfaceImpl', row['old'])
            for row in self.tables.get('NestedClass', []):
                if row['cols']['NestedClass'] in removed['TypeDef'] or row['cols']['EnclosingClass'] in removed['TypeDef']:
                    kill_old('NestedClass', row['old'])
            for row in self.tables.get('ClassLayout', []):
                if row['cols']['Parent'] in removed['TypeDef']:
                    kill_old('ClassLayout', row['old'])
            for row in self.tables.get('GenericParam', []):
                res = self.decode_coded('TypeOrMethodDef', row['cols']['Owner'])
                if res and ((res[0] == 'TypeDef' and res[1] in removed['TypeDef']) or
                            (res[0] == 'MethodDef' and res[1] in removed['MethodDef'])):
                    kill_old('GenericParam', row['old'])
            for row in self.tables.get('GenericParamConstraint', []):
                if row['cols']['Owner'] in removed['GenericParam']:
                    kill_old('GenericParamConstraint', row['old'])
            for row in self.tables.get('Constant', []):
                res = self.decode_coded('HasConstant', row['cols']['Parent'])
                if res and res[0] in removed and res[1] in removed[res[0]]:
                    kill_old('Constant', row['old'])
            for row in self.tables.get('FieldRVA', []):
                if row['cols']['Field'] in removed['Field']:
                    kill_old('FieldRVA', row['old'])
            for row in self.tables.get('CustomAttribute', []):
                if row['old'] in removed['CustomAttribute']: continue
                res = self.decode_coded('HasCustomAttribute', row['cols']['Parent'])
                if res and res[0] in removed and res[1] in removed[res[0]]:
                    kill_old('CustomAttribute', row['old'])
                    continue
                # attribute type = ctor of a removed type -> attribute unusable
                res = self.decode_coded('CustomAttributeType', row['cols']['Type'])
                if res and res[0] == 'MethodDef' and res[1] in removed['MethodDef']:
                    kill_old('CustomAttribute', row['old'])
            for row in self.tables.get('MethodSpec', []):
                res = self.decode_coded('MethodDefOrRef', row['cols']['Method'])
                if res and res[0] in removed and res[1] in removed[res[0]]:
                    kill_old('MethodSpec', row['old'])
            for row in self.tables.get('PropertyMap', []):
                if row['cols']['Parent'] in removed['TypeDef']:
                    kill_old('PropertyMap', row['old'])
            for row in self.tables.get('DeclSecurity', []):
                res = self.decode_coded('HasDeclSecurity', row['cols']['Parent'])
                if res and res[0] in removed and res[1] in removed[res[0]]:
                    kill_old('DeclSecurity', row['old'])
            for row in self.tables.get('ImplMap', []):
                res = self.decode_coded('MemberForwarded', row['cols']['MemberForwarded'])
                if res and res[0] in removed and res[1] in removed[res[0]]:
                    kill_old('ImplMap', row['old'])
            for row in self.tables.get('EventMap', []):
                if row['cols']['Parent'] in removed['TypeDef']:
                    kill_old('EventMap', row['old'])
            if killed: changed = True

        # final pass: kill rows reachable only from removed code (IL-token-only tables)
        self.removed = removed  # il_tokens() consults self.removed
        alive_sas = set(); alive_ts = set(); alive_ms = set()
        for pos, tab, idx, mrow, body, ins in self.il_tokens():
            if tab == 0x11: alive_sas.add(idx)
            elif tab == 0x1B: alive_ts.add(idx)
            elif tab == 0x2B: alive_ms.add(idx)
        # method-header LocalVarSigTok references StandAloneSig rows too (locals never
        # appear as instruction operands, so header refs must be collected separately)
        for mrow, rva, off, idx in self.surviving_headers():
            alive_sas.add(idx)
        for tname, rows in self.tables.items():
            for row in rows:
                if row['old'] in removed.get(tname, set()): continue
                for col, typ in TABLE_SCHEMA[tname]:
                    if typ == 'coded:TypeDefOrRef' or typ == 'coded:MemberRefParent':
                        res = self.decode_coded(typ.split(':')[1], row['cols'][col])
                        if res and res[0] == 'TypeSpec':
                            alive_ts.add(res[1])
        changed = True
        while changed:
            changed = False
            for tid in list(alive_ts):
                trow = self.row_by_id('TypeSpec', tid)
                if not trow: continue
                b = self.blob_bytes(trow['cols']['Signature'])
                if not b: continue
                refs = []
                try: self.walk_type(b, 0, refs)
                except StripError: continue
                for tt, rr in refs:
                    if tt == 'TypeSpec' and rr not in alive_ts:
                        alive_ts.add(rr); changed = True
        for row in self.tables.get('MethodSpec', []):
            if row['old'] not in alive_ms:
                removed['MethodSpec'].add(row['old'])
        for row in self.tables.get('StandAloneSig', []):
            if row['old'] not in alive_sas:
                removed['StandAloneSig'].add(row['old'])
        for row in self.tables.get('TypeSpec', []):
            if row['old'] not in alive_ts:
                removed['TypeSpec'].add(row['old'])

        self.removed = removed
        for t in ('Module', 'TypeRef', 'Assembly', 'AssemblyRef', 'ModuleRef'):
            if removed.get(t):
                raise StripError(f'unexpected removal in {t}')
    # ---------- preflight ----------
    def preflight(self):
        problems = []
        SIG_BLOBS = {('Field', 'Signature'), ('MethodDef', 'Signature'), ('MemberRef', 'Signature'),
                     ('StandAloneSig', 'Signature'), ('TypeSpec', 'Signature'), ('Property', 'Type')}
        RANGE_COLS = {'FieldList', 'MethodList', 'ParamList', 'PropertyList', 'EventList'}
        # rows referenced by surviving code (orphaned metadata may keep dead refs safely)
        alive_sas = set(); alive_ts = set()
        for pos, tab, idx, mrow, body, ins in self.il_tokens():
            if tab == 0x11: alive_sas.add(idx)
            elif tab == 0x1B: alive_ts.add(idx)
        for mrow, rva, off, idx in self.surviving_headers():
            alive_sas.add(idx)
        for row in self.tables.get('MemberRef', []):
            if row['old'] in self.removed.get('MemberRef', set()): continue
            res = self.decode_coded('MemberRefParent', row['cols']['Class'])
            if res and res[0] == 'TypeSpec': alive_ts.add(res[1])
        changed = True
        while changed:
            changed = False
            for tid in list(alive_ts):
                trow = self.row_by_id('TypeSpec', tid)
                if not trow: continue
                b = self.blob_bytes(trow['cols']['Signature'])
                if not b: continue
                refs = []
                try: self.walk_type(b, 0, refs)
                except StripError: continue
                for tt, rr in refs:
                    if tt == 'TypeSpec' and rr not in alive_ts:
                        alive_ts.add(rr); changed = True
        for tname, rows in self.tables.items():
            for idx, row in enumerate(rows):
                if row['old'] in self.removed.get(tname, set()): continue
                if tname == 'StandAloneSig' and row['old'] not in alive_sas: continue
                if tname == 'TypeSpec' and row['old'] not in alive_ts: continue
                for col, typ in TABLE_SCHEMA[tname]:
                    v = row['cols'][col]
                    if typ.startswith('rid:'):
                        tt = typ.split(':')[1]
                        if col in RANGE_COLS:
                            n_rows = len(self.tables.get(tt, []))
                            nxt = rows[idx+1]['cols'][col] if idx+1 < len(rows) else n_rows + 1
                            rem_tt = self.removed.get(tt, set())
                            for cr in range(v, min(nxt, n_rows + 1)):
                                if cr in rem_tt:
                                    problems.append(f'{tname}[{row["old"]}].{col} range -> removed {tt}[{cr}]')
                                    break
                        elif v and tt in self.removed and v in self.removed[tt]:
                            problems.append(f'{tname}[{row["old"]}].{col} -> removed {tt}[{v}]')
                    elif typ.startswith('coded:'):
                        res = self.decode_coded(typ.split(':')[1], v)
                        if res and res[0] in self.removed and res[1] in self.removed[res[0]]:
                            problems.append(f'{tname}[{row["old"]}].{col} -> removed {res[0]}[{res[1]}]')
                    elif typ == 'blob':
                        is_sig = (tname, col) in SIG_BLOBS or (tname == 'MethodSpec' and col == 'Instantiation')
                        if not is_sig: continue
                        b = self.blob_bytes(v)
                        if not b: continue
                        try:
                            if tname == 'MethodSpec' and col == 'Instantiation':
                                refs = self.scan_methodspec(b)
                            elif tname == 'TypeSpec':
                                out = []; self.walk_type(b, 0, out); refs = out
                            else:
                                refs = self.scan_sig(b)
                        except StripError as e:
                            problems.append(f'{tname}[{row["old"]}].{col} blob parse: {e}')
                            continue
                        for tt, rr in refs:
                            if tt in self.removed and rr in self.removed[tt]:
                                problems.append(f'{tname}[{row["old"]}].{col} blob -> removed {tt}[{rr}]')
        for row in self.tables.get('CustomAttribute', []):
            if row['old'] in self.removed['CustomAttribute']: continue
            b = self.blob_bytes(row['cols']['Value'])
            if not b: continue
            # sig-driven walk; fall back to byte scan if format not understood
            descs = None
            rt = self.decode_coded('CustomAttributeType', row['cols']['Type'])
            if rt:
                trow = self.row_by_id(*rt)
                if trow:
                    descs = self.ca_param_descs(self.blob_bytes(trow['cols']['Signature']))
            if descs is not None:
                hits, ok = self.scan_ca_value_typed(b, descs)
                if not ok:
                    hits = self.scan_ca_value(b) or []
            else:
                hits = self.scan_ca_value(b) or []
            hits = [h for h in hits if h[0] in self.removed and h[1] in self.removed[h[0]]]
            if hits:
                problems.append(f'CustomAttribute[{row["old"]}].Value structured-type-refs {hits[:6]}')
        if problems:
            raise StripError('PRE-FLIGHT FAILED:\n' + '\n'.join(problems[:50]))

    # ---------- heaps ----------
    def stream_raw(self, name):
        st = self.pe.net.metadata.streams.get(name) or self.pe.net.metadata.streams.get(name.encode())
        for attr in ('_data', 'data'):
            v = getattr(st, attr, None)
            if isinstance(v, (bytes, bytearray)) and v: return bytes(v)
        for v in st.__dict__.values():
            if isinstance(v, (bytes, bytearray)) and len(v) > 4: return bytes(v)
        raise StripError(f'no raw for {name}')

    def blob_bytes(self, offset):
        if offset == 0: return b''
        st = self.pe.net.metadata.streams.get('#Blob') or self.pe.net.metadata.streams.get(b'#Blob')
        item = st.get(offset)
        if isinstance(item, (bytes, bytearray)): return bytes(item)
        v = getattr(item, 'value', None)
        if isinstance(v, (bytes, bytearray)): return bytes(v)
        try: return bytes(item)
        except Exception: return b''

    # ---------- sig walks ----------
    def walk_type(self, b, i, out=None, depth=0):
        if i >= len(b) or depth > 16: raise StripError('type walk overrun')
        et = b[i]; i += 1
        if et in (0x11, 0x12):
            v, i = read_comp(b, i)
            if v is None: raise StripError('bad coded')
            tag, rid = v & 3, v >> 2
            if out is not None:
                out.append((['TypeDef', 'TypeRef', 'TypeSpec'][tag], rid))
        elif et == 0x15:  # GENERICINST
            i = self.walk_type(b, i, out, depth+1)
            n, i = read_comp(b, i)
            if n is None: raise StripError('bad gen count')
            for _ in range(n): i = self.walk_type(b, i, out, depth+1)
        elif et == 0x14:  # ARRAY: Type + Shape
            i = self.walk_type(b, i, out, depth+1)
            rank, i = read_comp(b, i)
            nsz, i = read_comp(b, i)
            for _ in range(nsz or 0): _, i = read_comp(b, i)
            nlp, i = read_comp(b, i)
            for _ in range(nlp or 0): _, i = read_comp(b, i)
        elif et == 0x1B:  # FNPTR: method sig payload
            i = self.walk_methodsig(b, i, out, depth+1)
        elif et in (0x0F, 0x10, 0x1D, 0x1F, 0x20, 0x45):  # ptr/byref/szarray/cmod_reqd/cmod_opt/pinned
            i = self.walk_type(b, i, out, depth+1)
        elif et in (0x13, 0x1E):  # VAR / MVAR
            _, i = read_comp(b, i)
        elif et in PRIMS:
            pass
        else:
            raise StripError(f'unknown element type 0x{et:02x} at {i-1}')
        return i

    def walk_methodsig(self, b, i, out, depth):
        # payload of FNPTR: cc byte, [genargcount], paramcount, ret, params
        if i >= len(b): raise StripError('fnptr overrun')
        cc = b[i]; i += 1
        if cc & 0x10:
            _, i = read_comp(b, i)
        pc, i = read_comp(b, i)
        if pc is None: raise StripError('fnptr pc')
        i = self.walk_type(b, i, out, depth+1)
        for _ in range(pc): i = self.walk_type(b, i, out, depth+1)
        return i
    def scan_sig(self, b):
        out = []
        if not b: return out
        cc = b[0]; i = 1
        if cc == 0x07:  # LOCAL_SIG (StandAloneSig)
            n, i = read_comp(b, i)
            if n is None: raise StripError('bad local count')
            for _ in range(n): i = self.walk_type(b, i, out)
            if i != len(b): raise StripError('local trailing')
            return out
        if cc == 0x06:  # FIELD
            i = self.walk_type(b, i, out)
            if i != len(b): raise StripError('field trailing')
            return out
        if cc & 0x10:
            _, i = read_comp(b, i)
        pc, i = read_comp(b, i)
        if pc is None: raise StripError('bad paramcount')
        i = self.walk_type(b, i, out)  # return type
        for _ in range(pc):
            if i < len(b) and b[i] == 0x41: i += 1  # SENTINEL
            i = self.walk_type(b, i, out)
        if i != len(b): raise StripError(f'sig trailing {i}/{len(b)}: {b.hex()}')
        return out
    def scan_methodspec(self, b):
        # blob = 0x0A marker + compressed genargcount + genarg types
        out = []
        if not b or b[0] != 0x0A:
            raise StripError(f'bad methodspec marker {b[:2].hex() if b else ""}')
        n, i = read_comp(b, 1)
        if n is None: raise StripError('bad ms count')
        for _ in range(n): i = self.walk_type(b, i, out)
        if i != len(b): raise StripError('ms trailing')
        return out
    def enum_size(self, td_rid):
        trow = self.row_by_id('TypeDef', td_rid)
        if not trow: return None
        rows = self.tables.get('Field', [])
        s = trow['cols']['FieldList']
        idx = trow['old'] - 1  # old is 1-based
        nxt = self.tables['TypeDef'][idx] if idx < len(self.tables['TypeDef']) else None
        e = nxt['cols']['FieldList'] if nxt else len(rows) + 1
        for frid in range(s, e):
            frow = self.row_by_id('Field', frid)
            if not frow: continue
            fl = frow['cols']['Flags']
            if (fl & 0x40) and (fl & 0x10):  # literal + static
                fb = self.blob_bytes(frow['cols']['Signature'])
                if fb and len(fb) >= 2 and fb[0] == 0x06:
                    return PRIM_SIZE.get(fb[1])
        return None

    def parse_type_desc(self, b, i):
        """parse one type in a signature -> (desc, new_i). desc: ('prim',sz)|('string',)|
        ('enum',td_rid)|('type',)|('array',elem)|('object',)|('unknown',et)"""
        if i >= len(b): return ('unknown', 0), i
        et = b[i]; i += 1
        if et == 0x0E:
            return ('string',), i
        if et in PRIMS and et not in (0x1C,):
            return ('prim', PRIM_SIZE.get(et, 4)), i
        if et == 0x1C:
            return ('object',), i
        if et in (0x11, 0x12):
            v, i = read_comp(b, i)
            if v is None: return ('unknown', et), i
            tag, rid = v & 3, v >> 2
            tbl = ['TypeDef', 'TypeRef', 'TypeSpec'][tag]
            if tbl == 'TypeRef':
                r = self.row_by_id('TypeRef', rid)
                nm = str(r['dnrow'].TypeName) if r else ''
                ns = str(r['dnrow'].TypeNamespace) if r else ''
                if nm == 'Type' and ns == 'System':
                    return ('type',), i
                return ('unknown', et), i
            if tbl == 'TypeDef':
                # enum or System.Type defined locally? resolve enum size later
                return ('enum', rid), i
            return ('unknown', et), i
        if et == 0x1D:
            elem, i = self.parse_type_desc(b, i)
            return ('array', elem), i
        if et in (0x0F, 0x10, 0x1F, 0x20, 0x45):
            inner, i = self.parse_type_desc(b, i)
            return inner, i  # ptr/byref/cmod -> underlying
        if et in (0x13, 0x1E):
            _, i = read_comp(b, i)
            return ('unknown', et), i
        if et == 0x15:
            # genericinst as a value type: not legal in CA values; skip structure
            return ('unknown', et), i
        return ('unknown', et), i

    def ca_param_descs(self, sigb):
        if not sigb: return None
        i = 0; cc = sigb[i]; i += 1
        if cc & 0x10:
            _, i = read_comp(sigb, i)
        pc, i = read_comp(sigb, i)
        if pc is None: return None
        _, i = self.parse_type_desc(sigb, i)  # return type
        descs = []
        for _ in range(pc):
            d, i = self.parse_type_desc(sigb, i)
            descs.append(d)
        return descs

    def ca_read(self, b, i, desc, hits):
        kind = desc[0]
        if kind == 'prim':
            return i + desc[1]
        if kind == 'string':
            ln, i = read_comp(b, i)
            if ln is None: return len(b)
            return i + ln
        if kind == 'enum':
            sz = self.enum_size(desc[1])
            if sz is None: return -1  # unresolvable
            return i + sz
        if kind == 'type':
            if i >= len(b) or b[i] not in (0x11, 0x12): return -1
            et = b[i]
            v, i = read_comp(b, i + 1)
            if v is None: return -1
            tag, rid = v & 3, v >> 2
            hits.append((['TypeDef', 'TypeRef', 'TypeSpec'][tag], rid))
            return i
        if kind == 'array':
            n, i = read_comp(b, i)
            if n is None: return -1
            for _ in range(n):
                i = self.ca_read(b, i, desc[1], hits)
                if i < 0: return -1
            return i
        if kind == 'object':
            if i >= len(b): return -1
            et = b[i]; i += 1
            if et in (0x11, 0x12):
                v, i = read_comp(b, i)
                if v is None: return -1
                tag, rid = v & 3, v >> 2
                tbl = ['TypeDef', 'TypeRef', 'TypeSpec'][tag]
                hits.append((tbl, rid))
                if tbl == 'TypeDef':
                    sz = self.enum_size(rid)
                    if sz is None: return -1
                    i += sz
                return i
            if et == 0x0E:
                ln, i = read_comp(b, i)
                if ln is None: return -1
                return i + ln
            if et in PRIM_SIZE:
                return i + PRIM_SIZE[et]
            return -1
        return -1  # unknown

    def scan_ca_value_typed(self, b, descs):
        """sig-driven CA value scan; returns (hits, ok)"""
        if not b or len(b) < 2 or b[0] != 0x01 or b[1] != 0x00:
            return [], True
        hits = []
        i = 2
        for d in descs:
            i = self.ca_read(b, i, d, hits)
            if i < 0:
                return hits, False
        # named args
        if i + 2 <= len(b):
            n = b[i] | (b[i + 1] << 8); i += 2
            if n > 512:
                return hits, False
            for _ in range(n):
                if i >= len(b) or b[i] not in (0x53, 0x54):
                    return hits, False
                i += 1
                if i >= len(b): return hits, False
                et = b[i]; i += 1
                ln, i = read_comp(b, i)  # name
                if ln is None or i + ln > len(b): return hits, False
                i += ln
                if et in (0x11, 0x12):
                    v, i2 = read_comp(b, i)
                    if v is None: return hits, False
                    tag, rid = v & 3, v >> 2
                    tbl = ['TypeDef', 'TypeRef', 'TypeSpec'][tag]
                    # could be enum (then underlying value follows) or a Type
                    if tbl == 'TypeDef':
                        sz = self.enum_size(rid)
                        if sz is not None:
                            hits.append((tbl, rid))  # enum type referenced
                            i = i2 + sz
                            continue
                    hits.append((tbl, rid))
                    i = i2
                    continue
                # build pseudo-desc from et
                if et == 0x0E:
                    pd = ('string',)
                elif et in PRIM_SIZE:
                    pd = ('prim', PRIM_SIZE[et])
                elif et == 0x1D:
                    pd = ('array', ('prim', 4))  # coarse; arrays in named args rare
                else:
                    return hits, False
                i = self.ca_read(b, i, pd, hits)
                if i < 0: return hits, False
        return hits, True

    def scan_ca_value(self, b):
        if len(b) < 2 or b[0] != 0x01 or b[1] != 0x00: return None
        hits = []; i = 2
        while i < len(b) - 1:
            if b[i] in (0x11, 0x12):
                v, j = read_comp(b, i+1)
                if v is not None:
                    tag, rid = v & 3, v >> 2
                    if tag in (0, 1, 2) and rid > 0:
                        hits.append((['TypeDef','TypeRef','TypeSpec'][tag], rid))
                        i = j; continue
            i += 1
        return hits or None

    # ---------- blob rewriting ----------
    def rewrite_type_blob(self, b):
        out = bytearray()
        def emit(i, depth=0):
            if i >= len(b) or depth > 16: raise StripError('emit overrun')
            et = b[i]; out.append(et); i += 1
            if et in (0x11, 0x12):
                v, i2 = read_comp(b, i)
                if v is None: raise StripError('bad coded')
                tag, rid = v & 3, v >> 2
                if tag == 0:
                    nrid = self.remap_rid('TypeDef', rid)
                    v = (nrid << 2)
                out.extend(write_comp(v)); i = i2
            elif et == 0x15:
                i = emit(i, depth+1)
                n, i2 = read_comp(b, i)
                if n is None: raise StripError('bad gen count')
                out.extend(write_comp(n)); i = i2
                for _ in range(n): i = emit(i, depth+1)
            elif et == 0x14:  # ARRAY
                i = emit(i, depth+1)
                rank, i2 = read_comp(b, i); out.extend(write_comp(rank)); i = i2
                nsz, i2 = read_comp(b, i); out.extend(write_comp(nsz)); i = i2
                for _ in range(nsz or 0):
                    v, i2 = read_comp(b, i); out.extend(write_comp(v)); i = i2
                nlp, i2 = read_comp(b, i); out.extend(write_comp(nlp)); i = i2
                for _ in range(nlp or 0):
                    v, i2 = read_comp(b, i); out.extend(write_comp(v)); i = i2
            elif et == 0x1B:  # FNPTR
                if i >= len(b): raise StripError('fnptr')
                cc = b[i]; out.append(cc); i += 1
                if cc & 0x10:
                    v, i2 = read_comp(b, i); out.extend(write_comp(v)); i = i2
                pc, i2 = read_comp(b, i)
                if pc is None: raise StripError('fnptr pc')
                out.extend(write_comp(pc)); i = i2
                i = emit(i, depth+1)
                for _ in range(pc): i = emit(i, depth+1)
            elif et in (0x0F, 0x10, 0x1D, 0x1F, 0x20, 0x45):
                i = emit(i, depth+1)
            elif et in (0x13, 0x1E):
                v, i2 = read_comp(b, i); out.extend(write_comp(v)); i = i2
            elif et in PRIMS:
                pass
            else:
                raise StripError(f'unknown et 0x{et:02x}')
            return i
        end = emit(0)
        if end != len(b): raise StripError(f'type blob trailing {end}/{len(b)}')
        return bytes(out)
    def rewrite_sig_blob(self, b):
        if not b: return b
        cc = b[0]
        if cc == 0x07:  # LOCAL_SIG
            out = bytearray([0x07])
            n, i = read_comp(b, 1)
            if n is None: raise StripError('bad local count')
            out.extend(write_comp(n))
            for _ in range(n):
                s = i; i = self.walk_type_end(b, i)
                out.extend(self.rewrite_type_blob(b[s:i]))
            if i != len(b): raise StripError('local trailing')
            return bytes(out)
        if cc == 0x06:  # FIELD
            return bytes([0x06]) + self.rewrite_type_blob(b[1:])
        out = bytearray([cc]); i = 1
        if cc & 0x10:
            v, i2 = read_comp(b, i); out.extend(write_comp(v)); i = i2
        pc, i2 = read_comp(b, i)
        if pc is None: raise StripError('bad pc')
        out.extend(write_comp(pc)); i = i2
        s = i; i = self.walk_type_end(b, i); out.extend(self.rewrite_type_blob(b[s:i]))
        for _ in range(pc):
            if i < len(b) and b[i] == 0x41:
                out.append(0x41); i += 1
            s = i; i = self.walk_type_end(b, i); out.extend(self.rewrite_type_blob(b[s:i]))
        if i != len(b): raise StripError(f'sig trailing {i}/{len(b)}')
        return bytes(out)
    def walk_type_end(self, b, i):
        return self.walk_type(b, i, None)
    def rewrite_methodspec_blob(self, b):
        if not b or b[0] != 0x0A:
            raise StripError(f'bad methodspec marker {b[:2].hex() if b else ""}')
        out = bytearray([0x0A])
        n, i = read_comp(b, 1)
        if n is None: raise StripError('bad ms count')
        out.extend(write_comp(n))
        for _ in range(n):
            s = i; i = self.walk_type_end(b, i)
            out.extend(self.rewrite_type_blob(b[s:i]))
        if i != len(b): raise StripError('ms trailing')
        return bytes(out)
    # ---------- maps ----------
    def build_maps(self):
        for tname, rows in self.tables.items():
            rem = self.removed.get(tname, set())
            m = {}; n = 0
            for r in rows:
                if r['old'] in rem: m[r['old']] = None
                else: n += 1; m[r['old']] = n
            self.maps[tname] = m
            self.row_counts[tname] = n

    def remap_rid(self, tname, rid):
        if not rid: return rid
        m = self.maps.get(tname, {})
        if rid not in m: return rid
        n = m[rid]
        if n is None: raise StripError(f'removed {tname}[{rid}] referenced')
        return n
    def remap_coded(self, kind, raw, ctx=''):
        bits, names = self.coded_tables(kind)
        tag = raw & ((1 << bits) - 1); rid = raw >> bits
        if rid == 0: return raw
        if tag >= len(names) or names[tag] is None:
            raise StripError(f'bad coded tag {kind} raw=0x{raw:x} {ctx}')
        nrid = self.remap_rid(names[tag], rid)
        return (nrid << bits) | tag

    # ---------- range starts ----------
    def compute_range_starts(self, tname, rows):
        fix = {}
        range_child = {'FieldList': 'Field', 'MethodList': 'MethodDef', 'ParamList': 'Param',
                       'PropertyList': 'Property', 'EventList': 'Event'}
        for col, typ in TABLE_SCHEMA[tname]:
            if col not in range_child: continue
            child = typ.split(':')[1]
            child_rows = self.tables.get(child, [])
            child_rem = self.removed.get(child, set())
            n = len(child_rows)
            starts = {}
            for idx, o in enumerate(rows):
                s = o['cols'][col]
                e = rows[idx+1]['cols'][col] if idx + 1 < len(rows) else n + 1
                new_start = None
                for cr in range(s, min(e, n + 1)):
                    if cr in child_rem: continue
                    new_start = self.maps[child][cr]
                    break
                starts[o['old']] = new_start  # may be None (empty)
            # resolve None from next owner, last -> count+1
            for idx in range(len(rows) - 1, -1, -1):
                if starts.get(rows[idx]['old']) is None:
                    if idx + 1 < len(rows):
                        nxt = starts.get(rows[idx+1]['old'])
                        if nxt is None:
                            nxt = self.row_counts.get(child, 0) + 1
                        starts[rows[idx]['old']] = nxt
                    else:
                        starts[rows[idx]['old']] = self.row_counts.get(child, 0) + 1
            fix[(tname, col)] = starts
        return fix

    # ---------- metadata region ----------
    def meta_region(self):
        idx = self.raw.find(b'BSJB')
        if idx < 0: raise StripError('no metadata')
        try:
            md = self.pe.net.net_directory.MetaData
            off = self.pe.get_offset_from_rva(md.VirtualAddress)
            if abs(off - idx) <= 4:
                return idx, md.Size
        except Exception:
            pass
        hs = self.stream_headers()
        size = max(s['data_off'] + s['size'] for s in hs['list'])
        # pad guess: CLI size unknown — extend to cover alignment slack (4)
        return idx, size + 4

    def stream_headers(self):
        idx = self.raw.find(b'BSJB')
        ver_len = struct.unpack_from('<I', self.raw, idx + 12)[0]
        p = idx + 16 + ver_len
        while (p - idx) % 4: p += 1
        _flags, nstreams = struct.unpack_from('<HH', self.raw, p); p += 4
        hdr_start = p
        hdrs = []
        for _ in range(nstreams):
            soff, ssize = struct.unpack_from('<II', self.raw, p); p += 8
            ns = p
            while self.raw[p] != 0: p += 1
            name = self.raw[ns:p].decode(); p += 1
            while (p - idx) % 4: p += 1
            hdrs.append({'name': name, 'data_off': soff, 'size': ssize})
        try: meta_size = self.pe.net.net_directory.MetaData.Size
        except Exception: meta_size = max(h['data_off'] + h['size'] for h in hdrs)
        return {'list': hdrs, 'hdr_start': hdr_start - idx, 'root_end': p - idx,
                'meta_off': idx, 'meta_size': meta_size}

    def tilde_header(self):
        hs = self.stream_headers()
        for s in hs['list']:
            if s['name'] in ('#~', '#-'):
                off = hs['meta_off'] + s['data_off']
                return {'major': self.raw[off+4], 'minor': self.raw[off+5],
                        'heap_sizes': self.raw[off+6], 'reserved': self.raw[off+7],
                        'valid': struct.unpack_from('<Q', self.raw, off+8)[0],
                        'sorted': struct.unpack_from('<Q', self.raw, off+16)[0], 'off': off}
        raise StripError('no #~')

    # ---------- IL ----------
    TOKEN_TABS = {0x01: 'TypeRef', 0x02: 'TypeDef', 0x04: 'Field', 0x06: 'MethodDef',
                  0x0A: 'MemberRef', 0x11: 'StandAloneSig', 0x1B: 'TypeSpec', 0x2B: 'MethodSpec'}

    def il_tokens(self):
        """yield (file_pos, tab, old_idx, method_row) for every token operand in surviving bodies"""
        for row in self.tables.get('MethodDef', []):
            if row['old'] in self.removed['MethodDef']: continue
            rva = row['cols']['Rva']
            if not rva: continue
            try:
                body = read_method_body_from_bytes(self.pe.get_data(rva, 1 << 20))
            except Exception as e:
                raise StripError(f'IL parse fail MethodDef[{row["old"]}]: {e}')
            if body is None: raise StripError(f'IL null MethodDef[{row["old"]}]')
            base = self.pe.get_offset_from_rva(rva)
            for ins in body.instructions:
                op = getattr(ins, 'operand', None)
                if isinstance(op, Token):
                    v = op.value
                    # dncil ins.offset is method-body-relative (header included)
                    yield (base + ins.offset + ins.opcode.size,
                           v >> 24, v & 0xFFFFFF, row['old'], body, ins)

    def surviving_headers(self):
        """yield (mrow_old, rva, file_off, old_lvs_idx) for surviving fat-header
        methods whose header carries a LocalVarSigTok into StandAloneSig."""
        seen = set()
        for row in self.tables.get('MethodDef', []):
            if row['old'] in self.removed['MethodDef']: continue
            rva = row['cols']['Rva']
            if not rva: continue
            try:
                body = read_method_body_from_bytes(self.pe.get_data(rva, 1 << 20))
            except Exception as e:
                raise StripError(f'IL parse fail MethodDef[{row["old"]}]: {e}')
            if body is None: continue
            tok = getattr(body, 'local_var_sig_tok', None)
            if tok is None: continue
            idx = tok.value & 0xFFFFFF
            if idx == 0: continue
            off = self.pe.get_offset_from_rva(rva)
            if self.raw[off] & 3 != 3:
                raise StripError(f'lvs on non-fat header MethodDef[{row["old"]}] @ {hex(off)}')
            if (off, idx) in seen: continue
            seen.add((off, idx))
            yield row['old'], rva, off, idx

    def patch_il(self, out):
        patched = 0
        seen_pos = {}
        for pos, tab, idx, mrow, body, ins in self.il_tokens():
            if pos in seen_pos:
                # multiple methods may share one body (duplicate RVAs)
                if seen_pos[pos] != (tab, idx):
                    raise StripError(f'conflicting tokens at {hex(pos)}: {seen_pos[pos]} vs {(tab, idx)}')
                continue
            seen_pos[pos] = (tab, idx)
            if tab == 0x70:  # ldstr user string (#US heap, never remapped)
                continue
            tname = self.TOKEN_TABS.get(tab)
            if tname is None:
                raise StripError(f'unknown token tab 0x{tab:02x} in MethodDef[{mrow}]')
            if tname not in self.maps: continue
            nidx = self.remap_rid(tname, idx)
            if nidx is None:
                raise StripError(f'REMOVED {tname}[{idx}] referenced by MethodDef[{mrow}] ({ins})')
            if nidx != idx:
                expect = struct.pack('<I', (tab << 24) | idx)
                if out[pos:pos+4] != expect:
                    raise StripError(f'IL patch position mismatch at {hex(pos)} for {expect.hex()}')
                struct.pack_into('<I', out, pos, (tab << 24) | nidx)
                patched += 1
        # remap surviving method-header LocalVarSigTok for StandAloneSig renumbering
        hpatched = 0
        for mrow, rva, off, old_idx in self.surviving_headers():
            nidx = self.remap_rid('StandAloneSig', old_idx)
            if nidx is None:
                raise StripError(f'StandAloneSig[{old_idx}] in header of MethodDef[{mrow}] was removed')
            if nidx == old_idx: continue
            pos = off + 8  # fat header: flags(2)+maxstack(2)+codeSize(4) -> LocalVarSigTok
            expect = struct.pack('<I', 0x11000000 | old_idx)
            if out[pos:pos+4] != expect:
                raise StripError(f'header lvs mismatch at {hex(pos)}: {out[pos:pos+4].hex()} != {expect.hex()}')
            struct.pack_into('<I', out, pos, 0x11000000 | nidx)
            hpatched += 1
        self._patched = patched
        self._hpatched = hpatched

    # ---------- emit ----------
    def run(self, validate=True):
        self.load()
        self.verify_coded()
        self.compute_removals()
        self.preflight()
        self.build_maps()

        def blob_rewrite(tname, col, data):
            if not data: return data
            try:
                if tname == 'TypeSpec': return self.rewrite_type_blob(data)
                if tname == 'MethodSpec' and col == 'Instantiation': return self.rewrite_methodspec_blob(data)
                if tname == 'CustomAttribute' and col == 'Value': return data
                if tname == 'Constant' and col == 'Value': return data
                if col in ('Signature', 'Type'): return self.rewrite_sig_blob(data)
                return data
            except StripError as e:
                # orphaned metadata row (only reachable from removed code) may keep dead refs
                if tname in ('TypeSpec', 'StandAloneSig') and 'removed' in str(e):
                    return data
                raise

        # build new blob heap
        orig_blob = self.stream_raw('#Blob')
        by_content = {}
        out_heap = bytearray(b'\x00')
        def entry_at(off):
            if off == 0: return b''
            v, i = read_comp(orig_blob, off)
            if v is None: raise StripError('bad blob len')
            return orig_blob[i:i+v]
        new_off = {}
        for tname, rows in self.tables.items():
            for row in rows:
                if row['old'] in self.removed.get(tname, set()): continue
                for col, typ in TABLE_SCHEMA[tname]:
                    if typ != 'blob': continue
                    data2 = blob_rewrite(tname, col, entry_at(row['cols'][col]))
                    if data2 == b'':
                        new_off[(tname, row['old'], col)] = 0
                    elif data2 in by_content:
                        new_off[(tname, row['old'], col)] = by_content[data2]
                    else:
                        noff = len(out_heap)
                        out_heap.extend(write_comp(len(data2)))
                        out_heap.extend(data2)
                        by_content[data2] = noff
                        new_off[(tname, row['old'], col)] = noff
        blob_heap = bytes(out_heap)
        if len(blob_heap) > 0xFFFF: raise StripError('new blob heap >=64K')

        # streams
        th = self.tilde_header()
        hs = self.stream_headers()
        str_raw = self.stream_raw('#Strings'); guid_raw = self.stream_raw('#GUID'); us_raw = self.stream_raw('#US')
        str_sz, guid_sz, blob_sz = len(str_raw), len(guid_raw), len(blob_heap)
        str_ix = 2 if str_sz <= 0xFFFF else 4
        guid_ix = 2 if guid_sz <= 0xFFFF else 4
        blob_ix = 2 if blob_sz <= 0xFFFF else 4
        heap_sizes = (1 if str_ix == 4 else 0) | (2 if guid_ix == 4 else 0) | (4 if blob_ix == 4 else 0)

        def rid_sz(t): return 2 if self.row_counts.get(t, 0) < 0x10000 else 4
        def coded_sz(kind):
            bits, names = self.coded_tables(kind)
            mx = max([self.row_counts.get(n, len(self.tables.get(n, []))) for n in names if n] or [0])
            return 2 if (mx << bits) <= 0xFFFF else 4
        def hidx(v, sz): return struct.pack('<H', v) if sz == 2 else struct.pack('<I', v)

        valid = th['valid']
        sortedm = th['sorted']
        # tables with zero surviving rows must be absent from valid/sorted masks
        for i in range(64):
            tname = ID_TABLE.get(i)
            if tname is None: continue
            if (valid & (1 << i)) and self.row_counts.get(tname, 0) == 0:
                valid &= ~(1 << i)
                sortedm &= ~(1 << i)
        # row counts
        tilde_body = bytearray()
        for i in range(64):
            if valid & (1 << i):
                t = ID_TABLE[i]
                tilde_body.extend(struct.pack('<I', self.row_counts.get(t, 0)))
        # rows
        for i in range(64):
            if not (valid & (1 << i)): continue
            t = ID_TABLE[i]
            rows = self.tables.get(t, [])
            rem = self.removed.get(t, set())
            range_fix = self.compute_range_starts(t, rows)
            for row in rows:
                if row['old'] in rem: continue
                b = bytearray()
                for col, typ in TABLE_SCHEMA[t]:
                    v = row['cols'][col]
                    is_range = (t, col) in range_fix
                    if is_range:
                        v = range_fix[(t, col)][row['old']]
                    if typ == 'u1': b.append(v & 0xFF)
                    elif typ == 'u2': b.extend(struct.pack('<H', v & 0xFFFF))
                    elif typ == 'u4': b.extend(struct.pack('<I', v & 0xFFFFFFFF))
                    elif typ == 'str': b.extend(hidx(v, str_ix))
                    elif typ == 'guid': b.extend(hidx(v, guid_ix))
                    elif typ == 'blob': b.extend(hidx(new_off.get((t, row['old'], col), 0), blob_ix))
                    elif typ.startswith('rid:'):
                        child = typ.split(':')[1]
                        nv = v if is_range else self.remap_rid(child, v)
                        b.extend(hidx(nv, rid_sz(child)))
                    elif typ.startswith('coded:'):
                        nv = self.remap_coded(typ.split(':')[1], v, f'{t}.{col}')
                        b.extend(struct.pack('<H' if coded_sz(typ.split(':')[1]) == 2 else '<I', nv))
                    else:
                        raise StripError(f'bad typ {typ} in {t}.{col}')
                tilde_body.extend(b)
        tilde = bytearray()
        tilde.extend(struct.pack('<I', 0))   # Reserved_1
        tilde.append(th['major'])            # MajorVersion (B)
        tilde.append(th['minor'])            # MinorVersion (B)
        tilde.append(heap_sizes)
        tilde.append(th['reserved'])         # Reserved_2
        tilde.extend(struct.pack('<Q', valid))
        tilde.extend(struct.pack('<Q', sortedm))
        tilde.extend(tilde_body)
        tilde = bytes(tilde)

        new_stream = {'#~': tilde, '#Blob': blob_heap,
                      '#Strings': str_raw, '#US': us_raw, '#GUID': guid_raw}
        # rebuild metadata
        meta_off, meta_size = hs['meta_off'], hs['meta_size']
        def name_bytes(n):
            nb = n.encode() + b'\x00'
            while len(nb) % 4: nb += b'\x00'
            return nb
        # layout: root part + headers + data (4-aligned)
        root_part = self.raw[meta_off:meta_off + hs['hdr_start']]
        hdr_len = sum(8 + len(name_bytes(s['name'])) for s in hs['list'])
        cur = hs['hdr_start'] + hdr_len
        if cur % 4: cur += 4 - (cur % 4)
        data_off = {}
        for s in hs['list']:
            data_off[s['name']] = cur
            cur += len(new_stream[s['name']])
            if cur % 4: cur += 4 - (cur % 4)
        if cur > meta_size:
            raise StripError(f'new metadata {cur} > region {meta_size}')
        new_meta = bytearray(root_part)
        for s in hs['list']:
            new_meta.extend(struct.pack('<II', data_off[s['name']], len(new_stream[s['name']])))
            new_meta.extend(name_bytes(s['name']))
        for s in hs['list']:
            while len(new_meta) < data_off[s['name']]: new_meta.append(0)
            new_meta.extend(new_stream[s['name']])
        while len(new_meta) < meta_size: new_meta.append(0)
        new_meta = bytes(new_meta[:meta_size])

        out = bytearray(self.raw)
        out[meta_off:meta_off + meta_size] = new_meta
        self.patch_il(out)
        with open(self.out_path, 'wb') as f:
            f.write(bytes(out))
        info = {'removed': {k: sorted(v) for k, v in self.removed.items() if v},
                'patched_il_tokens': self._patched,
                'patched_header_lvs': getattr(self, '_hpatched', 0),
                'orig_size': len(self.raw), 'new_size': len(out),
                'meta_region': [meta_off, meta_size]}
        if validate:
            self.validate(bytes(out), meta_off, meta_size)
            info['validated'] = True
        return info

    # ---------- validation ----------
    def validate(self, out, meta_off, meta_size):
        errs = []
        if len(out) != len(self.raw): errs.append('size changed')
        fd, tmp = tempfile.mkstemp(suffix='.dll'); os.close(fd)
        try:
            open(tmp, 'wb').write(out)
            pe2 = dnfile.dnPE(tmp)
            t2 = pe2.net.mdtables
            # row counts
            for tname, rows in self.tables.items():
                exp = self.row_counts.get(tname, len(rows))
                got = len(getattr(t2, tname, []) or [])
                if exp != got: errs.append(f'rowcount {tname}: expect {exp} got {got}')
            # removed names absent (count per name)
            from collections import Counter
            for tname in ('TypeDef', 'MethodDef', 'Field', 'Param'):
                rem = self.removed.get(tname, set())
                if not rem: continue
                orig = Counter(str(r['dnrow'].Name) if tname != 'TypeDef' else
                               ((str(r['dnrow'].TypeNamespace) + '.' + str(r['dnrow'].TypeName)).strip('.'))
                               for r in self.tables[tname])
                removed_c = Counter()
                for r in self.tables[tname]:
                    if r['old'] in rem:
                        removed_c[(str(r['dnrow'].Name) if tname != 'TypeDef' else
                                   ((str(r['dnrow'].TypeNamespace) + '.' + str(r['dnrow'].TypeName)).strip('.')))] += 1
                expect = orig - removed_c
                got = Counter((str(x.TypeNamespace) + '.' + str(x.TypeName)).strip('.') if tname == 'TypeDef'
                              else str(x.Name) for x in (getattr(t2, tname) or []))
                if expect != got: errs.append(f'name multiset {tname} differs: {list((expect-got).elements())[:5]} / {list((got-expect).elements())[:5]}')
            # all surviving bodies parse in output
            for row in self.tables.get('MethodDef', []):
                if row['old'] in self.removed['MethodDef']: continue
                rva = row['cols']['Rva']
                if not rva: continue
                try:
                    b = read_method_body_from_bytes(pe2.get_data(rva, 1 << 20))
                    if b is None: errs.append(f'body null {row["old"]}')
                except Exception as e:
                    errs.append(f'body parse {row["old"]}: {e}')
            # no surviving IL references removed rows (scan output IL)
            for row in self.tables.get('MethodDef', []):
                if row['old'] in self.removed['MethodDef']: continue
                rva = row['cols']['Rva']
                if not rva: continue
                try:
                    b = read_method_body_from_bytes(pe2.get_data(rva, 1 << 20))
                except Exception: continue
                if b is None: continue
                for ins in b.instructions:
                    op = getattr(ins, 'operand', None)
                    if isinstance(op, Token):
                        v = op.value; tab = v >> 24; idx = v & 0xFFFFFF
                        tname = self.TOKEN_TABS.get(tab)
                        if tname and tname in self.removed:
                            # output tokens use NEW numbering; stale = beyond new row count
                            if idx > self.row_counts.get(tname, 0) or idx < 1:
                                errs.append(f'output IL MethodDef[{row["old"]}] refs stale {tname}[{idx}] (new count {self.row_counts.get(tname, 0)})')
            # method-header LocalVarSigTok: valid index in output + content == rewrite(old sig)
            n_sas = self.row_counts.get('StandAloneSig', 0)
            old_sas = {r['old']: r for r in self.tables.get('StandAloneSig', [])}
            for mrow, rva, off, old_idx in self.surviving_headers():
                try:
                    ob = read_method_body_from_bytes(pe2.get_data(rva, 1 << 20))
                except Exception as e:
                    errs.append(f'output header parse MethodDef[{mrow}]: {e}'); continue
                tok = getattr(ob, 'local_var_sig_tok', None)
                if tok is None:
                    errs.append(f'output header lost lvs MethodDef[{mrow}]'); continue
                nidx = tok.value & 0xFFFFFF
                if not (1 <= nidx <= n_sas):
                    errs.append(f'output header lvs stale MethodDef[{mrow}]: SAS[{nidx}] vs count {n_sas}'); continue
                orow = old_sas.get(old_idx)
                if orow is None:
                    errs.append(f'old SAS[{old_idx}] missing (header MethodDef[{mrow}])'); continue
                exp = self.rewrite_sig_blob(self.blob_bytes(orow['cols']['Signature']))
                srow = (pe2.net.mdtables.StandAloneSig or [])[nidx - 1]
                got = srow.Signature.value if hasattr(srow.Signature, 'value') else bytes(srow.Signature or b'')
                if bytes(got) != exp:
                    errs.append(f'header lvs content mismatch MethodDef[{mrow}]: old SAS[{old_idx}] -> new [{nidx}]')
            # byte-diff confined to metadata region + IL operand positions
            diffs = [i for i in range(len(out)) if self.raw[i] != out[i]]
            allowed = set(range(meta_off, meta_off + meta_size))
            for pos, tab, idx, mrow, body, ins in self.il_tokens():
                allowed.update(range(pos, pos + 4))
            for mrow, rva, off, old_idx in self.surviving_headers():
                allowed.update(range(off + 8, off + 12))
            bad = [i for i in diffs if i not in allowed]
            if bad:
                errs.append(f'{len(bad)} diffs outside allowed set; first={hex(bad[0])} ctx={self.raw[bad[0]-4:bad[0]+8].hex()} -> {out[bad[0]-4:bad[0]+8].hex()}')
        finally:
            os.unlink(tmp)
        if errs:
            raise StripError('VALIDATION FAILED:\n' + '\n'.join(errs[:30]))


def main():
    args = sys.argv[1:]
    validate = True
    if '--no-validate' in args:
        validate = False; args.remove('--no-validate')
    in_path, out_path = args[0], args[1]
    rows = set(int(x) for x in args[args.index('--rows') + 1].split(',') if x)
    rw = Rewriter(in_path, rows, out_path)
    info = rw.run(validate=validate)
    print(json.dumps(info, ensure_ascii=False, indent=1))

if __name__ == '__main__':
    main()
