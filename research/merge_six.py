#!/usr/bin/env python3
"""Merge the four-character package, 动态立绘, and the two selected 八荒乳业 trees.

Outputs a ZIP under build/ by default. Requires UnityPy and Pillow. Inputs are
SHA-256 checked; no source files are modified. See merged-mod/六模组整合包/README.md.
"""
import collections
import hashlib
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

from PIL import Image
from cache_crypto import decrypt, encrypt, HEADER
from merge_xiaoyan import read_rows

REPO = Path(__file__).resolve().parent.parent
FOUR = '【立绘】动态器灵-菱幽&达令&温清璇&萧炎'
DYNAMIC = '【立绘】动态立绘'
MILK = '【立绘】八荒乳业-巨乳马年古风水墨立绘'
NAME = '【整合】动态立绘&菱幽&达令&温清璇&萧炎'
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else REPO / 'build' / (NAME + '.zip')
HASH_FOUR = 'c92ea0d788336c69b54944f35807bf8dab87d088332b27dcb44d4d470be482b8'
HASH_DYNAMIC = '8e78c48c05a97fe69971ab780434a4540cd1fc5375fc5ab9c356f40ae633596b'
HASH_MILK = '384d958cac228a302155a6bca36c76b7b681eaf387202e0687e1286ecae16fcc'
PATCHED_XY = 'a28751387e39f1f942f444503ddbd61e0856979540151e000183b2cc8d4270d7'
PATCHED_RTF = 'aa22b6956cc3d003557ca1a60c6ff7e3e255c75f21be4e514951e5554b1e1320'
INCLUDE_MILK = ('ModAssets/Fatury/Game/Portrait/', 'ModAssets/Fatury/Game/PortraitDynamic/')
SPECIAL = {'ModExportData.cache', 'ModProjectPreview.png', 'ModCode/dll/MOD_wD3QSa.dll', 'ModCode/dll/RTF.dll'}


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as f:
        for b in iter(lambda: f.read(1024 * 1024), b''): h.update(b)
    return h.hexdigest()


def assemble(parts, target, expected, expected_count):
    parts = list(parts)
    if len(parts) != expected_count:
        raise ValueError('Expected %d archive parts; found %d' % (expected_count, len(parts)))
    with target.open('wb') as dst:
        for part in parts:
            with part.open('rb') as src: shutil.copyfileobj(src, dst, 1024 * 1024)
    if digest(target) != expected: raise ValueError('Input archive checksum mismatch: ' + str(target))
    return target


def named_parts(directory, prefix, count, padded=False):
    return [directory / (prefix + (('%02d' % i) if padded else str(i))) for i in range(1, count + 1)]


def entries(z, root):
    prefix = root + '/'
    result = {}
    for info in z.infolist():
        if info.is_dir(): continue
        if not info.filename.startswith(prefix): raise ValueError('Unexpected root: ' + info.filename)
        rel = info.filename[len(prefix):]
        if not rel or rel in result or '..' in Path(rel).parts: raise ValueError('Invalid ZIP path: ' + rel)
        result[rel] = info
    return result


def cache_of(z, mapping):
    b = z.read(mapping['ModExportData.cache'])
    if not b.startswith(HEADER): raise ValueError('Unencrypted source cache')
    return json.loads(decrypt(b))


def table_rows(z, mapping, cache):
    groups = collections.defaultdict(list)
    for name, rows in cache['items'].items():
        for row in rows: groups[name].append(('ModExportData.cache', row))
    for rel, info in mapping.items():
        if rel.startswith('ModExcel/') and rel.endswith('.json'):
            for row in read_rows(z.read(info)):
                groups[Path(rel).name[:-5]].append((rel, row))
    return groups


def check_cross_table_ids(left, right):
    for table in set(left) & set(right):
        for field in ('id', 'key'):
            index = {str(r[field]) for _, r in left[table] if r.get(field) not in (None, '', '0', 0)}
            for path, row in right[table]:
                if row.get(field) not in (None, '', '0', 0) and str(row[field]) in index:
                    raise ValueError('Cross-source collision %s.%s=%s in %s' % (table, field, row[field], path))


def render_preview(b1, b2, b3):
    def image(b): return Image.open(io.BytesIO(decrypt(b) if b.startswith(HEADER) else b)).convert('RGB')
    images = [image(x) for x in (b1, b2, b3)]
    imgs = [x.resize((round(x.width * 600 / x.height), 600), Image.Resampling.LANCZOS) for x in images]
    canvas = Image.new('RGB', (sum(x.width for x in imgs), 600), 'white')
    left = 0
    for img in imgs: canvas.paste(img, (left, 0)); left += img.width
    buf = io.BytesIO(); canvas.save(buf, format='PNG', optimize=True)
    return encrypt(buf.getvalue())


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='sixmod-') as t:
        tmp = Path(t)
        base = REPO / 'build' / (FOUR + '.zip')
        if not base.is_file() or digest(base) != HASH_FOUR:
            # Old release files were removed from the current tree; Git history
            # retains the exact verified inputs used for this experimental build.
            base = tmp / 'four.zip'
            with base.open('wb') as dst:
                for i in range(1, 14):
                    path = 'merged-mod/四角色合并包/four-characters.zip.part%02d' % i
                    subprocess.run(['git', 'show', '5907456:' + path], cwd=REPO,
                                   stdout=dst, check=True)
            if digest(base) != HASH_FOUR:
                raise ValueError('Historical four-character archive checksum mismatch')
        dynamic_dir = REPO / 'reference-mods' / DYNAMIC
        dyn = assemble(named_parts(dynamic_dir, DYNAMIC + '.zip.part', 17), tmp / 'dynamic.zip', HASH_DYNAMIC, 17)
        milk_dir = REPO / 'reference-mods' / MILK
        milk = assemble(named_parts(milk_dir, MILK + '.zip.part', 2), tmp / 'milk.zip', HASH_MILK, 2)
        px = REPO / 'research/compat/MOD_wD3QSa.dll'
        pr = REPO / 'research/compat/RTF.dll'
        if digest(px) != PATCHED_XY or digest(pr) != PATCHED_RTF:
            raise ValueError('Patched entrypoint DLL checksum mismatch')
        with zipfile.ZipFile(base) as bz, zipfile.ZipFile(dyn) as dz, zipfile.ZipFile(milk) as mz:
            bf, df, mf = entries(bz, FOUR), entries(dz, DYNAMIC), entries(mz, MILK)
            selected = {p: i for p, i in mf.items() if p.startswith(INCLUDE_MILK)}
            if len(selected) != 15: raise ValueError('Unexpected selected milk resource count')
            for p in set(bf) & set(df) - SPECIAL:
                a, b = bf[p], df[p]
                if (a.file_size, a.CRC) != (b.file_size, b.CRC) or bz.read(a) != dz.read(b):
                    raise ValueError('Unexpected file conflict: ' + p)
            milk_collisions = set(selected) & (set(bf) | set(df))
            if milk_collisions: raise ValueError('Selected milk path collisions: ' + repr(milk_collisions))
            bc, dc = cache_of(bz, bf), cache_of(dz, df)
            if bc['modNamespace'] != 'MOD_wD3QSa' or dc['modNamespace'] != 'RTF': raise ValueError('Unexpected code entrypoints')
            if bc['projectData']['soleID'] != 'Yc6DCu': raise ValueError('Unexpected base soleID')
            if not bc['projectData']['excelEncrypt'] or not dc['projectData']['excelEncrypt']: raise ValueError('Expected encrypted ModExcel')
            check_cross_table_ids(table_rows(bz, bf, bc), table_rows(dz, df, dc))
            for table, rows in dc['items'].items(): bc['items'].setdefault(table, []).extend(rows)
            pd = bc['projectData']
            pd['name'] = NAME
            pd['author'] = '无名 / 江遇 / 知无邪 / 软甜废 / 一一'
            pd['ver'] = 'v 1.0.8 六模组合并版'
            pd['desc'] = '合并模组：菱幽、达令、温清璇、炎帝萧炎、动态立绘、八荒乳业三套立绘。'
            pd['curUpdateDesc'] = '合并六个模组的指定内容。'
            for tag in dc['projectData'].get('tags', []):
                if tag not in pd['tags']: pd['tags'].append(tag)
            extras = {
                'ModExportData.cache': encrypt(json.dumps(bc, ensure_ascii=False, separators=(',', ':')).encode('utf-8')),
                'ModProjectPreview.png': render_preview(bz.read(bf['ModProjectPreview.png']), dz.read(df['ModProjectPreview.png']), mz.read(mf['ModProjectPreview.png'])),
                'ModCode/dll/MOD_wD3QSa.dll': px.read_bytes(),
                'ModCode/dll/RTF.dll': pr.read_bytes(),
            }
            if 'ModCode/dll/RTF.dll' not in df or 'ModCode/dll/MOD_wD3QSa.dll' not in bf:
                raise ValueError('Missing original entrypoint DLL')
            files = set(bf) | set(df) | set(selected)
            partial = OUT.with_name(OUT.name + '.partial')
            if OUT.exists() or partial.exists(): raise FileExistsError('Refusing to overwrite output: ' + str(OUT))
            try:
                with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as dest:
                    for rel in sorted(files):
                        with dest.open(NAME + '/' + rel, 'w', force_zip64=True) as dst:
                            if rel in extras: dst.write(extras[rel]); continue
                            if rel in bf: source, info = bz, bf[rel]
                            elif rel in df: source, info = dz, df[rel]
                            else: source, info = mz, selected[rel]
                            with source.open(info) as src: shutil.copyfileobj(src, dst, 1024 * 1024)
                with zipfile.ZipFile(partial) as check:
                    if check.testzip() is not None: raise ValueError('ZIP integrity check failed')
                    got = entries(check, NAME)
                    if set(got) != files: raise ValueError('Unexpected output file list')
                    for rel in files - set(extras):
                        source = bf.get(rel) or df.get(rel) or selected[rel]
                        assert (got[rel].CRC, got[rel].file_size) == (source.CRC, source.file_size), rel
                    for rel,data in extras.items(): assert check.read(got[rel]) == data, rel
                    assert 'ModCode/dll/MOD_PIDICi.dll' not in got
                    assert all(p not in got for p in mf if p not in selected and p not in bf and p not in df)
                    check_cache = cache_of(check, got)
                    assert check_cache['projectData']['desc'] == pd['desc']
                    assert check_cache['modNamespace'] == 'MOD_wD3QSa'
                    all_groups = table_rows(check, got, check_cache)
                    duplicate_ids = []
                    for table, rows in all_groups.items():
                        counts = collections.Counter(str(r['id']) for _,r in rows if 'id' in r)
                        duplicate_ids += [(table, k, v) for k,v in counts.items() if v > 1]
                    expected_dups = [('DramaDialogue','80112223',2), ('DramaDialogue','80112225',2), ('DramaDialogue','80112226',2)]
                    if sorted(duplicate_ids) != sorted(expected_dups): raise ValueError('Unexpected duplicate IDs: ' + repr(duplicate_ids))
                partial.rename(OUT)
            finally:
                if partial.exists(): partial.unlink()
            print('Output:', OUT, '\nFiles:', len(files), '| Selected milk files:', len(selected), '| Cache tables:', len(bc['items']))
            print('Pre-existing identical dynamic DramaDialogue duplicate IDs: 80112223, 80112225, 80112226')
    print('Size:', OUT.stat().st_size, 'SHA-256:', digest(OUT))


if __name__ == '__main__': main()
