#!/usr/bin/env python3
"""Add 黑白双子 and the requested RTF fix to the existing portrait collection.

Requires UnityPy, Pillow, Python 3 and the original source ZIP parts from main.
Previous release parts are reconstructed from Git history if not in build/.
Original source archives and existing build artifacts are never overwritten.
"""
import collections
import json
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

from cache_crypto import decrypt, encrypt
from merge_six import assemble, cache_of, check_cross_table_ids, digest, entries, named_parts, table_rows
from merge_xiaoyan import build_manifest, load_manifest, read_rows
from merge_yao import preview

REPO = Path(__file__).resolve().parent.parent
NAME = '立绘整合'
TWINS = '【立绘】吾命客-黑白双子'
OLD_SHA = '1ea76e37404aa440e8ba848d7990658c635000726fb9a6c85d68aebb9b5a9a19'
TWINS_SHA = '0b89a1455b8dba9d9ce62c41260523cf349f50aef0feaf10d8755c9a8e4eb751'
FIXED_SHA = '136e670bad459f276fa011ca47dfb8fdc0e91b5136cc64e915f303dd1eede2c9'
ORIGINAL_RTF_SHA = 'aa22b6956cc3d003557ca1a60c6ff7e3e255c75f21be4e514951e5554b1e1320'
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else REPO / 'build/立绘整合-黑白双子.zip'
BUNDLE = 'ModRes/AssetBundle/AssetBundle'
TABLES = ('DramaModel', 'ModNpcAddWorld', 'RoleDress')


def verify_guids(z, mapping):
    guids = collections.defaultdict(list)
    for path, info in mapping.items():
        if not path.endswith('.meta'): continue
        match = re.search(rb'(?m)^guid:\s*([0-9a-f]{32})', z.read(info))
        if match: guids[match.group(1)].append(path)
    dup = {k: v for k, v in guids.items() if len(v) > 1}
    if dup: raise ValueError('Duplicate GUIDs: ' + repr(dup))
    return len(guids)


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    if OUT.exists(): raise FileExistsError('Refusing to overwrite ' + str(OUT))
    with tempfile.TemporaryDirectory(prefix='twins-merge-') as scratch:
        tmp = Path(scratch)
        previous = REPO / 'build/立绘整合-姚冰云.zip'
        if not previous.is_file() or digest(previous) != OLD_SHA:
            previous = tmp / 'previous.zip'
            with previous.open('wb') as dest:
                for i in range(1, 33):
                    path = f'merged-mod/立绘整合/portrait-collection.zip.part{i:02d}'
                    subprocess.run(['git', 'show', '694d5cd:' + path], cwd=REPO, stdout=dest, check=True)
            if digest(previous) != OLD_SHA: raise ValueError('Previous ZIP checksum mismatch')
        twins = assemble(named_parts(REPO / 'reference-mods' / TWINS, TWINS + '.zip.part', 2), tmp / 'twins.zip', TWINS_SHA, 2)
        fixed = REPO / 'research/compat/eight/RTF.dll'
        if digest(fixed) != FIXED_SHA: raise ValueError('Unexpected RTF fix')
        with zipfile.ZipFile(previous) as base, zipfile.ZipFile(twins) as add:
            bf, tf = entries(base, NAME), entries(add, TWINS)
            if len(bf) != 2157 or len(tf) != 551: raise ValueError('Unexpected file count')
            bc, tc = cache_of(base, bf), cache_of(add, tf)
            if bc['projectData']['soleID'] != 'Yc6DCu' or bc['modNamespace'] != 'MOD_wD3QSa': raise ValueError('Unexpected base identity')
            if tc['projectData']['soleID'] != '3y8Aue' or tc['modNamespace'] not in (None, '') or tc['items']: raise ValueError('Unexpected twin mod metadata')
            if any(p.startswith('ModExcel/') and p.endswith('.json') and p not in {'ModExcel/' + n + '.json' for n in TABLES} for p in tf):
                raise ValueError('Unexpected twin data tables')
            check_cross_table_ids(table_rows(base, bf, bc), table_rows(add, tf, tc))
            special = {'ModExportData.cache', 'ModProjectPreview.png', BUNDLE, BUNDLE + '.manifest'} | {'ModExcel/' + n + '.json' for n in TABLES}
            for path in set(bf) & set(tf):
                if path in special or path.endswith('.meta'): continue
                if base.read(bf[path]) != add.read(tf[path]): raise ValueError('Unexpected conflict: ' + path)
            original = base.read(bf['ModCode/dll/RTF.dll'])
            fix_bytes = fixed.read_bytes()
            import hashlib
            if hashlib.sha256(original).hexdigest() != ORIGINAL_RTF_SHA: raise ValueError('Unexpected original RTF')
            differences = [(i, x, y) for i, (x, y) in enumerate(zip(original, fix_bytes)) if x != y]
            if len(original) != len(fix_bytes) or differences != [(0x48e, 0xfe, 0x16), (0x48f, 0x1a, 0x2a)]:
                raise ValueError('RTF fix differs from expected two-byte patch')
            extra = {'ModCode/dll/RTF.dll': fix_bytes}
            for table in TABLES:
                path = 'ModExcel/' + table + '.json'
                rows = read_rows(base.read(bf[path])) + read_rows(add.read(tf[path]))
                extra[path] = encrypt(json.dumps(rows, ensure_ascii=False, indent=2).encode('utf-8'))
            extra[BUNDLE], extra[BUNDLE + '.manifest'], count, crc = build_manifest(base.read(bf[BUNDLE]), add.read(tf[BUNDLE]), tmp)
            if count != 590: raise ValueError('Unexpected asset bundle manifest count')
            pd = bc['projectData']
            pd['author'] += ' / 吾命客'
            pd['desc'] = '合并模组：菱幽、达令、温清璇、炎帝萧炎、动态立绘、八荒乳业三套立绘、姚冰云·寒凤仙姿、黑白双子。'
            pd['curUpdateDesc'] = '新增黑白双子。'
            for tag in tc['projectData'].get('tags', []):
                if tag not in pd['tags']: pd['tags'].append(tag)
            extra['ModExportData.cache'] = encrypt(json.dumps(bc, ensure_ascii=False, separators=(',', ':')).encode('utf-8'))
            extra['ModProjectPreview.png'] = preview(base.read(bf['ModProjectPreview.png']), add.read(tf['ModProjectPreview.png']))
            paths = set(bf) | set(tf)
            partial = OUT.with_name(OUT.name + '.partial')
            if partial.exists(): raise FileExistsError(partial)
            try:
                with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as out:
                    for rel in sorted(paths):
                        with out.open(NAME + '/' + rel, 'w', force_zip64=True) as dst:
                            if rel in extra: dst.write(extra[rel]); continue
                            z, info = (base, bf[rel]) if rel in bf else (add, tf[rel])
                            with z.open(info) as src: shutil.copyfileobj(src, dst, 1024 * 1024)
                with zipfile.ZipFile(partial) as check:
                    if check.testzip() is not None: raise ValueError('ZIP CRC check failed')
                    got = entries(check, NAME)
                    if set(got) != paths: raise ValueError('Output path mismatch')
                    for rel in paths - set(extra):
                        source = bf.get(rel) or tf[rel]
                        if (got[rel].CRC, got[rel].file_size) != (source.CRC, source.file_size): raise ValueError('Changed source file: ' + rel)
                    for rel, data in extra.items():
                        if check.read(got[rel]) != data: raise ValueError('Modified output mismatch: ' + rel)
                    guids = verify_guids(check, got)
                    _, _, manifest = load_manifest(check.read(got[BUNDLE]))
                    if len(manifest['AssetBundleNames']) != count: raise ValueError('Bad bundle manifest')
                    for table in TABLES:
                        p = 'ModExcel/' + table + '.json'
                        if read_rows(check.read(got[p])) != read_rows(base.read(bf[p])) + read_rows(add.read(tf[p])): raise ValueError('Merged rows differ')
                    if 'ModCode/dll/MOD_PIDICi.dll' in got: raise ValueError('Unexpected 八荒乳业 DLL')
                    restored = cache_of(check, got)
                    if restored['modNamespace'] != 'MOD_wD3QSa' or restored['projectData']['soleID'] != 'Yc6DCu': raise ValueError('Bad entrypoint')
                partial.rename(OUT)
            finally:
                if partial.exists(): partial.unlink()
    print('Output:', OUT, '| files:', len(paths), '| bundle entries:', count, '| GUIDs:', guids, '| manifest CRC:', crc)
    print('Size:', OUT.stat().st_size, '| SHA-256:', digest(OUT))


if __name__ == '__main__': main()
