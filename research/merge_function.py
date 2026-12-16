#!/usr/bin/env python3
"""Build the standalone four-source 功能整合 archive.

Inputs: the four original ZIPs from reference-mods (main), and the two patched
DLLs in research/compat/function. Requires UnityPy and Pillow. The output is a
new ZIP; no source ZIPs or portrait packages are changed.
"""
import collections
import copy
import io
import json
import shutil
import sys
import zipfile
from pathlib import Path

from PIL import Image
from cache_crypto import decrypt, encrypt, HEADER
from merge_six import cache_of, check_cross_table_ids, digest, entries, table_rows

ROOT = Path(__file__).resolve().parent.parent
NAME = '【功能】功能整合'
SOURCES = [
    ('【功能】Addk1k-大地图操作优化合集', 'd276b8fd6d5250c7763eb3d355690ae69ecdfa4e7dc7d13fce473f341252d3f3', 'MOD_Addk05'),
    ('【功能】含羞草-小地图任意传送', '2755950f234067550ecb3ba2c9bf59e610da1f4dbb71ad3e34ef59d6dbd8913f', 'MOD_a2OmCa'),
    ('【功能】含羞草-宗门自由存取灵石', '2a44dd871f6b64ca2d07d522cd4d564d08573abb4b5958bf95c45413ab7403db', 'MOD_hdUSic'),
    ('【功能】大妖兽随时打', 'eed553ce8bafbd0f63dd06373e144b8774cc7c2fade8bd707e5e6c23bc9bd8a9', 'MOD_t9Gylm'),
]
PATCHED = {'MOD_Addk05.dll': '523ffbe822d794c848466c90d24eff98769320bc662a51b10a5e8df2f4898e23',
           'MOD_t9Gylm.dll': 'bbb1f6774e17a20347dbb02b8375bd7228c3613435516001597b07122b11de90'}
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / 'build/功能整合.zip'


def preview(images):
    tiles = []
    for b in images:
        image = Image.open(io.BytesIO(decrypt(b) if b.startswith(HEADER) else b)).convert('RGB')
        image.thumbnail((640, 360), Image.Resampling.LANCZOS)
        tile = Image.new('RGB', (640, 360), (25, 25, 25))
        tile.paste(image, ((640-image.width)//2, (360-image.height)//2))
        tiles.append(tile)
    canvas = Image.new('RGB', (1280, 720))
    for i, tile in enumerate(tiles): canvas.paste(tile, ((i % 2) * 640, (i // 2) * 360))
    out = io.BytesIO(); canvas.save(out, format='PNG', optimize=True)
    return encrypt(out.getvalue())


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    if OUT.exists(): raise FileExistsError('Refusing to overwrite output ' + str(OUT))
    archives = []
    try:
        mappings, caches, groups = [], [], []
        for name, sha, namespace in SOURCES:
            path = ROOT / 'reference-mods' / name / (name + '.zip')
            if digest(path) != sha: raise ValueError('Source checksum mismatch: ' + str(path))
            z = zipfile.ZipFile(path); archives.append(z)
            if z.testzip() is not None: raise ValueError('Source ZIP CRC mismatch: ' + name)
            files = entries(z, name); cache = cache_of(z, files)
            if cache['modNamespace'] != namespace: raise ValueError('Unexpected source namespace: ' + name)
            if 'ModCode/dll/' + namespace + '.dll' not in files: raise ValueError('Missing entrypoint: ' + name)
            mappings.append(files); caches.append(cache); groups.append(table_rows(z, files, cache))
        for i in range(len(groups)):
            for j in range(i + 1, len(groups)): check_cross_table_ids(groups[i], groups[j])
        for dll, sha in PATCHED.items():
            if digest(ROOT / 'research/compat/function' / dll) != sha: raise ValueError('Unexpected patched DLL: ' + dll)
        cache = copy.deepcopy(caches[0])
        if cache['projectData']['soleID'] != 'Addk05' or cache['items']: raise ValueError('Unexpected base cache')
        for other in caches[1:]:
            for table, rows in other['items'].items(): cache['items'].setdefault(table, []).extend(rows)
        pd = cache['projectData']
        pd['name'] = NAME
        pd['author'] = 'SolidStateLight / 轻抚含羞草 / sigma'
        pd['ver'] = 'v1.0.0 功能整合版'
        pd['desc'] = '合并模组：大地图操作优化合集、小地图任意传送、宗门自由存取灵石、大妖兽随时打。'
        pd['curUpdateDesc'] = '合并四个功能模组。'
        for other in caches[1:]:
            for tag in other['projectData'].get('tags', []):
                if tag not in pd['tags']: pd['tags'].append(tag)
        special = {
            'ModExportData.cache': encrypt(json.dumps(cache, ensure_ascii=False, separators=(',', ':')).encode('utf-8')),
            'ModProjectPreview.png': preview([z.read(f['ModProjectPreview.png']) for z, f in zip(archives, mappings)]),
        }
        for dll in PATCHED:
            special['ModCode/dll/' + dll] = (ROOT / 'research/compat/function' / dll).read_bytes()
        paths = set().union(*[set(m) for m in mappings])
        for rel in paths:
            matches = [(z, f[rel]) for z, f in zip(archives, mappings) if rel in f]
            if len(matches) > 1 and rel not in ('ModExportData.cache', 'ModProjectPreview.png'):
                orig = matches[0][0].read(matches[0][1])
                if any(z.read(info) != orig for z, info in matches[1:]): raise ValueError('Conflicting path: ' + rel)
        partial = OUT.with_name(OUT.name + '.partial')
        if partial.exists(): raise FileExistsError(partial)
        try:
            with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as dst:
                for rel in sorted(paths):
                    if rel in special: data = special[rel]
                    else:
                        for z, f in zip(archives, mappings):
                            if rel in f: data = z.read(f[rel]); break
                    dst.writestr(NAME + '/' + rel, data)
            with zipfile.ZipFile(partial) as check:
                if check.testzip() is not None: raise ValueError('Bad output ZIP CRC')
                got = entries(check, NAME)
                if set(got) != paths: raise ValueError('Wrong output file set')
                for rel in paths:
                    if rel in special: expected = special[rel]
                    else:
                        z, info = next((z, f[rel]) for z, f in zip(archives, mappings) if rel in f)
                        expected = z.read(info)
                    if check.read(got[rel]) != expected: raise ValueError('Bad output file: ' + rel)
                output = cache_of(check, got)
                if output['modNamespace'] != 'MOD_Addk05' or output['projectData']['soleID'] != 'Addk05': raise ValueError('Bad entrypoint')
                for table in ('LocalText', 'WorldFortuitousEventBase', 'RingBase', 'ItemProps', 'DramaDialogue'):
                    expected = [r for source in caches for r in source['items'].get(table, [])]
                    if output['items'].get(table, []) != expected: raise ValueError('Bad merged cache table ' + table)
                allgroups = table_rows(check, got, output)
                for table, rows in allgroups.items():
                    for key in ('id', 'key'):
                        counts = collections.Counter(str(r[key]) for _, r in rows if key in r and str(r[key]) not in ('', '0'))
                        repeated = [v for v, n in counts.items() if n > 1]
                        if repeated: raise ValueError('Repeated data %s.%s: %s' % (table, key, repeated))
            partial.rename(OUT)
        finally:
            if partial.exists(): partial.unlink()
        print('Output:', OUT, '| files:', len(paths), '| bytes:', OUT.stat().st_size, '| SHA-256:', digest(OUT))
    finally:
        for z in archives: z.close()


if __name__ == '__main__': main()
