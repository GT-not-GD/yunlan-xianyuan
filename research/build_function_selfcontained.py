#!/usr/bin/env python3
"""Rebuild function-collection.zip as a self-contained package.

The merged package must run when dropped into <game>\\ModExportData without
copying anything to the game root, so this build:

  1. MOD_nOeGHb.dll : stock -> transfer-exp NRE guard (patch_transferexp)
                      -> sole-id remap nOeGHb -> Addk05 (patch_pathroot);
  2. MOD_V8F5sl.dll : stock -> sole-id remap V8F5sl -> Addk05;
  3. ModAssets/BasisGrowthExp.json : upgrade to the sigma v1.9 config
                      (exp table zeroed, e7c17cfd...);
  4. ModExportData.cache : projectData.ver -> v1.2.00 (surgical text
                      replace; every other field byte-preserved);
  5. top folder renamed to 【整合】功能v1.2.00 (matches the installed name);
  6. full self-verification: zip CRC, manifest, per-entry byte equality,
      chain hashes, and GetConfFilePath resolving to Addk05.

Usage:
  python3 build_function_selfcontained.py [--base SRC.zip] [--out DST.zip]
  Default base == default out == merged-mod/功能整合/function-collection.zip
  (the pristine v1.2.0 build, sha f7f287cd..., must be the base; use git
  history to restore it if the output has already replaced it).
"""
import argparse
import copy
import hashlib
import json
import subprocess
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
sys.path.insert(0, str(HERE))
from cache_crypto import decrypt, encrypt  # noqa: E402
import patch_pathroot as pr  # noqa: E402

OLD_TOP = '【功能】功能整合'
NEW_TOP = '【整合】功能v1.2.00'
DEFAULT_ZIP = ROOT / 'merged-mod' / '功能整合' / 'function-collection.zip'
BASE_SHA = 'f7f287cda3b12cedd8ff0700911ce400bcee4252b5552fe08203131a263892c9'
STOCK_NOE = 'b4ed93990503218996aa35d7e7894bbd61b9c7d58db6d6a6090d1dff178d3fbb'
XFER_NOE = '8d997eb8c7e68467c55a4abd46584d2521114317dc9f39d5d72c516340bd2abe'
STOCK_V8F = '103da1184ce832f1ea6eddeb50a822cea3364637bf72a4be96cf5e612491b40a'
OLD_BASIS = 'f1253a4804cb403ee7fb08c7089f9a72c88dcd23e52d1a8de3f40b95081564de'
V19_BASIS = 'e7c17cfdadc023d9873ad712bb57a5cd32093fd888c0e5a22e69e868e94df0ac'
OLD_VER = 'v1.2.0 九模整合版'
NEW_VER = 'v1.2.00'
OLD_NAME = '【功能】功能整合'
NEW_NAME = '【功能】功能整合v1.2.00'  # displayed in the mod list/panel (cache name)
PACKAGE_SOLE = 'Addk05'

REL_NOE = 'ModCode/dll/MOD_nOeGHb.dll'
REL_V8F = 'ModCode/dll/MOD_V8F5sl.dll'
REL_BASIS = 'ModAssets/BasisGrowthExp.json'
REL_CACHE = 'ModExportData.cache'
CHANGED = (REL_NOE, REL_V8F, REL_BASIS, REL_CACHE)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def run(script, *args):
    cmd = [sys.executable, str(HERE / script)] + [str(a) for a in args]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        sys.stderr.write(proc.stdout)
        sys.stderr.write(proc.stderr)
        raise SystemExit('FAILED: %s' % ' '.join(cmd))
    return proc.stdout.strip()


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--base', default=str(DEFAULT_ZIP))
    ap.add_argument('--out', default=str(DEFAULT_ZIP))
    a = ap.parse_args()

    base_path, out_path = Path(a.base), Path(a.out)
    base_bytes = base_path.read_bytes()
    base_sha = sha256(base_bytes)
    if base_sha != BASE_SHA:
        raise SystemExit('base zip sha %s != expected %s'
                         % (base_sha, BASE_SHA))
    print('[OK] base zip %s (%d B)' % (base_sha, len(base_bytes)))

    base = zipfile.ZipFile(base_path)
    infos = base.infolist()
    for info in infos:
        if not info.filename.startswith(OLD_TOP + '/'):
            raise SystemExit('unexpected top folder in base: %s' % info.filename)
    rels = [info.filename[len(OLD_TOP) + 1:] for info in infos]
    data = {rel: base.read(OLD_TOP + '/' + rel) for rel in rels}
    base_map = dict(data)  # keep pristine bytes; base and out may share a path
    print('[OK] %d entries, all under %s/' % (len(rels), OLD_TOP))

    for rel in CHANGED:
        if rel not in data:
            raise SystemExit('missing expected entry: %s' % rel)
    if sha256(data[REL_NOE]) != STOCK_NOE:
        raise SystemExit('stock MOD_nOeGHb.dll hash mismatch')
    if sha256(data[REL_V8F]) != STOCK_V8F:
        raise SystemExit('stock MOD_V8F5sl.dll hash mismatch')
    if sha256(data[REL_BASIS]) != OLD_BASIS:
        raise SystemExit('base BasisGrowthExp.json is not the v1.2 copy')

    tmp = Path('/tmp/function-build')
    tmp.mkdir(parents=True, exist_ok=True)

    # 1) MOD_nOeGHb.dll: stock -> transfer-exp NRE guard -> id remap
    stock = tmp / 'MOD_nOeGHb.stock.dll'
    xfer = tmp / 'MOD_nOeGHb.xfer.dll'
    noe = tmp / 'MOD_nOeGHb.final.dll'
    stock.write_bytes(data[REL_NOE])
    run('patch_transferexp.py', stock, xfer)
    if sha256(xfer.read_bytes()) != XFER_NOE:
        raise SystemExit('transfer-exp patch output hash mismatch')
    print('[OK] transfer-exp patch -> %s' % XFER_NOE)
    run('patch_pathroot.py', xfer, noe, 'nOeGHb', PACKAGE_SOLE)
    noe_bytes = noe.read_bytes()
    if len(noe_bytes) != xfer.stat().st_size:
        raise SystemExit('MOD_nOeGHb.dll size changed by id remap')
    pr.resolve_ids(noe)

    # 2) MOD_V8F5sl.dll: stock -> id remap
    v8f = tmp / 'MOD_V8F5sl.final.dll'
    (tmp / 'MOD_V8F5sl.stock.dll').write_bytes(data[REL_V8F])
    run('patch_pathroot.py', tmp / 'MOD_V8F5sl.stock.dll', v8f, 'V8F5sl', PACKAGE_SOLE)
    v8f_bytes = v8f.read_bytes()
    if len(v8f_bytes) != len(data[REL_V8F]):
        raise SystemExit('MOD_V8F5sl.dll size changed')

    data[REL_NOE] = noe_bytes
    data[REL_V8F] = v8f_bytes

    # 3) sigma v1.9 config
    v19 = (HERE / 'sigma-v1.9-config' / 'BasisGrowthExp.json').read_bytes()
    if sha256(v19) != V19_BASIS:
        raise SystemExit('v1.9 BasisGrowthExp.json hash mismatch')
    data[REL_BASIS] = v19

    # 4) cache: surgical ver replacement
    pt = decrypt(data[REL_CACHE])
    if not pt.startswith(b'{"projectData":{"soleID":"'):
        raise SystemExit('cache plaintext has unexpected layout')
    old_ver_json = json.dumps(OLD_VER, ensure_ascii=False).encode('utf-8')
    new_ver_json = json.dumps(NEW_VER, ensure_ascii=False).encode('utf-8')
    needle = b'"ver":' + old_ver_json
    if pt.count(needle) != 1:
        raise SystemExit('cache ver field not found exactly once')
    new_pt = pt.replace(needle, b'"ver":' + new_ver_json)
    # embed the version into the displayed name (the details panel has no
    # dedicated version row; it renders projectData.name as-is)
    name_needle = b'"name":' + json.dumps(OLD_NAME, ensure_ascii=False).encode('utf-8')
    if new_pt.count(name_needle) != 1:
        raise SystemExit('cache name field not found exactly once')
    new_pt = new_pt.replace(name_needle, b'"name":' + json.dumps(NEW_NAME, ensure_ascii=False).encode('utf-8'))
    old_obj = json.loads(pt)
    new_obj = json.loads(new_pt)
    expected_obj = json.loads(json.dumps(old_obj))
    expected_obj['projectData']['ver'] = NEW_VER
    expected_obj['projectData']['name'] = NEW_NAME
    if new_obj != expected_obj:
        raise SystemExit('cache edit changed more than ver/name')
    if new_obj['projectData']['soleID'] != PACKAGE_SOLE:
        raise SystemExit('cache soleID is not the package soleID')
    file_keys = [k for k in old_obj.get('items', {}) if '/' in k or k.endswith('.dll')]
    print('[OK] cache: ver %r -> %r; name %r -> %r; items untouched (%d keys, %d file-path keys)'
          % (OLD_VER, NEW_VER, OLD_NAME, NEW_NAME, len(old_obj.get('items', {})), len(file_keys)))
    new_cache = encrypt(new_pt)
    if decrypt(new_cache) != new_pt:
        raise SystemExit('cache re-encrypt roundtrip failed')
    data[REL_CACHE] = new_cache

    # 5) rebuild zip, same order/attributes, renamed top folder
    out_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out_path, 'w') as out:
        for info, rel in zip(infos, rels):
            ni = copy.copy(info)
            ni.filename = NEW_TOP + '/' + rel
            out.writestr(ni, data[rel])

    # 6) verify the artifact
    base.close()
    check = zipfile.ZipFile(out_path)
    bad = check.testzip()
    if bad is not None:
        raise SystemExit('CRC failure at %s' % bad)
    out_infos = check.infolist()
    out_rels = [i.filename[len(NEW_TOP) + 1:] for i in out_infos]
    if out_rels != rels:
        raise SystemExit('entry order/manifest changed')
    for rel in rels:
        got = check.read(NEW_TOP + '/' + rel)
        if rel == REL_NOE:
            if sha256(got) != sha256(noe_bytes):
                raise SystemExit('nOeGHb entry wrong in output')
        elif rel == REL_V8F:
            if sha256(got) != sha256(v8f_bytes) or len(got) != len(base_map[rel]):
                raise SystemExit('V8F5sl entry wrong in output')
        elif rel == REL_BASIS:
            if sha256(got) != V19_BASIS:
                raise SystemExit('Basis entry wrong in output')
        elif rel == REL_CACHE:
            obj = json.loads(decrypt(got))
            if obj != expected_obj:
                raise SystemExit('cache entry wrong in output')
        elif got != base_map[rel]:
            raise SystemExit('unexpected content change at %s' % rel)
    # both dlls in the artifact must resolve the package sole id
    for rel in (REL_NOE, REL_V8F):
        p = tmp / Path(rel).name
        p.write_bytes(check.read(NEW_TOP + '/' + rel))
        _pe, sites = pr.resolve_ids(p)
        for method, value, _idx in sites:
            if value != PACKAGE_SOLE:
                raise SystemExit('%s resolves %r in artifact' % (rel, value))
    out_sha = sha256(out_path.read_bytes())
    print('[OK] verified %s' % out_path)
    print('     zip    %d B  sha256=%s' % (out_path.stat().st_size, out_sha))
    print('     nOeGHb %d B  sha256=%s' % (len(noe_bytes), sha256(noe_bytes)))
    print('     V8F5sl %d B  sha256=%s' % (len(v8f_bytes), sha256(v8f_bytes)))
    print('     Basis  %d B  sha256=%s' % (len(v19), V19_BASIS))
    print('     cache  %d B  ver=%s' % (len(new_cache), NEW_VER))


if __name__ == '__main__':
    main()
