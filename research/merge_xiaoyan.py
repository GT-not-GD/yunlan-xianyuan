#!/usr/bin/env python3
"""Build the four-character package from the verified three-mod ZIP and 萧炎 parts.

Requires Python 3, UnityPy and Pillow. Output is a ZIP only; source archives are
never changed. By default generated artifacts are placed in build/ (not Git).
"""
import copy
import hashlib
import io
import json
import re
import shutil
import sys
import tempfile
import zipfile
import zlib
from pathlib import Path

import UnityPy
from PIL import Image
from cache_crypto import decrypt, encrypt, HEADER
from merge_qiling import manifest_text

REPO = Path(__file__).resolve().parent.parent
BASE_NAME = '【立绘】动态器灵-菱幽&达令&温清璇'
XY_NAME = '【立绘】无邪-炎帝萧炎'
NAME = '【立绘】动态器灵-菱幽&达令&温清璇&萧炎'
BASE_ZIP = REPO / 'merged-mod' / (BASE_NAME + '.zip')
PARTS = REPO / 'reference-mods' / XY_NAME
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else REPO / 'build' / (NAME + '.zip')
SPECIAL = {'ModExportData.cache', 'ModProjectPreview.png', 'ModRes/AssetBundle/AssetBundle',
           'ModRes/AssetBundle/AssetBundle.manifest', 'ModExcel/RoleDress.json', 'ModExcel/LocalText.json'}


def read_rows(data):
    assert data.startswith(HEADER), 'expected encrypted ModExcel'
    text = decrypt(data).decode('utf-8-sig')
    text = re.sub(r'//[^\n\r]*', '', text)
    text = re.sub(r',(\s*[}\]])', r'\1', text)
    return json.loads(text)


def load_manifest(data):
    env = UnityPy.load(data)
    obj = next(x for x in env.objects if x.type.name == 'AssetBundleManifest')
    return env, obj, obj.read_typetree()


def files(z, name):
    prefix = name + '/'
    result = {}
    for info in z.infolist():
        if info.is_dir():
            continue
        if not info.filename.startswith(prefix):
            raise ValueError('unexpected ZIP root: ' + info.filename)
        rel = info.filename[len(prefix):]
        if rel in result or not rel or '..' in Path(rel).parts:
            raise ValueError('invalid or duplicate ZIP entry: ' + rel)
        result[rel] = info
    return result


def build_manifest(a, b, scratch):
    env, obj, left = load_manifest(a)
    _, _, right = load_manifest(b)
    names = list(left['AssetBundleNames'])
    infos = copy.deepcopy(left['AssetBundleInfos'])
    off = max(k for k, _ in names) + 1
    names += [(k + off, name) for k, name in right['AssetBundleNames']]
    infos += [(k + off, {'AssetBundleHash': copy.deepcopy(info['AssetBundleHash']),
                         'AssetBundleDependencies': [x + off for x in info['AssetBundleDependencies']]})
              for k, info in right['AssetBundleInfos']]
    names.sort(); infos.sort(key=lambda x: x[0])
    keys = {k for k, _ in names}
    assert len(keys) == len(names) == len({n for _, n in names}) == len(infos)
    assert keys == {k for k, _ in infos}
    assert all(dep in keys for _, x in infos for dep in x['AssetBundleDependencies'])
    merged = copy.deepcopy(left)
    merged['AssetBundleNames'] = names
    merged['AssetBundleInfos'] = infos
    obj.save_typetree(merged)
    target = scratch / 'bundle'
    target.mkdir()
    env.save(pack='original', out_path=str(target))
    saved = [p for p in target.iterdir() if p.is_file()]
    assert len(saved) == 1
    bundle = saved[0].read_bytes()
    _, saved_obj, check = load_manifest(bundle)
    assert check['AssetBundleNames'] == names and check['AssetBundleInfos'] == infos
    crc = zlib.crc32(saved_obj.assets_file.reader.bytes)
    return bundle, manifest_text(check, crc), len(names), crc


def main():
    if not BASE_ZIP.is_file():
        raise FileNotFoundError('three-mod base ZIP not found: ' + str(BASE_ZIP))
    def digest(path):
        h = hashlib.sha256()
        with path.open('rb') as f:
            for block in iter(lambda: f.read(1024 * 1024), b''): h.update(block)
        return h.hexdigest()
    if digest(BASE_ZIP) != '8d7de31fd7bdcb84b39e048d0bbb7fd5082b65229bc8822e5e2b9f883d5cb6f9':
        raise ValueError('unexpected three-mod ZIP; refusing to merge an unverified base')
    parts = sorted(PARTS.glob('*.zip.part*'), key=lambda p: int(p.name.rsplit('part', 1)[1]))
    if [int(p.name.rsplit('part', 1)[1]) for p in parts] != list(range(1, 12)):
        raise ValueError('萧炎 ZIP parts 1–11 are required')
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='xiaoyan-merge-') as tmp:
        tmp = Path(tmp)
        xyzip = tmp / 'xiaoyan.zip'
        with xyzip.open('wb') as out:
            for part in parts:
                with part.open('rb') as src:
                    shutil.copyfileobj(src, out, 1024 * 1024)
        if digest(xyzip) != '10f29ab1e950e58962e8ee92a28255fb228d2d19ad7d3e51e4d9ab81fe469b1b':
            raise ValueError('萧炎 ZIP parts do not match the verified source')
        with zipfile.ZipFile(BASE_ZIP) as base, zipfile.ZipFile(xyzip) as xy:
            bf, xf = files(base, BASE_NAME), files(xy, XY_NAME)
            extra = {}
            collisions = set(bf) & set(xf)
            for rel in collisions - SPECIAL:
                # Retain base's shared directory/asset metadata; all other
                # shared files must be identical, never silently overwrite.
                if rel.endswith('.meta'):
                    continue
                assert base.read(bf[rel]) == xy.read(xf[rel]), 'unexpected conflict: ' + rel
            for table in ('RoleDress', 'LocalText'):
                rel = 'ModExcel/' + table + '.json'
                left, right = read_rows(base.read(bf[rel])), read_rows(xy.read(xf[rel]))
                # Check 萧炎 rows against all files of the same table in base.
                other = [row for path, info in bf.items() if path.startswith('ModExcel/')
                         and path.endswith('/' + table + '.json') for row in read_rows(base.read(info))]
                ids = {str(r['id']) for r in other if 'id' in r}
                keys = {str(r['key']) for r in other if r.get('key')}
                for row in right:
                    assert str(row.get('id')) not in ids, (table, row)
                    if row.get('key'): assert str(row['key']) not in keys, (table, row)
                extra[rel] = encrypt(json.dumps(left + right, ensure_ascii=False, indent=2).encode('utf-8'))
            bm = 'ModRes/AssetBundle/AssetBundle'
            extra[bm], extra[bm + '.manifest'], count, crc = build_manifest(base.read(bf[bm]), xy.read(xf[bm]), tmp)
            cache = json.loads(decrypt(base.read(bf['ModExportData.cache'])))
            xycache = json.loads(decrypt(xy.read(xf['ModExportData.cache'])))
            assert xycache['modNamespace'] == 'MOD_wD3QSa' and not xycache['items']
            assert cache.get('modNamespace') in (None, '')
            cache['modNamespace'] = xycache['modNamespace']
            pd = cache['projectData']
            pd['name'] = NAME
            pd['ver'] = 'v 1.0.7 四角色合并版'
            pd['desc'] += '\n\n######## 萧炎（知无邪）########\n' + xycache['projectData']['desc']
            pd['curUpdateDesc'] = '合并萧炎；使用其图集加载代码，温清璇标识仍需实机验证。'
            for tag in xycache['projectData'].get('tags', []):
                if tag not in pd['tags']: pd['tags'].append(tag)
            extra['ModExportData.cache'] = encrypt(json.dumps(cache, ensure_ascii=False, separators=(',', ':')).encode('utf-8'))
            def preview(data):
                return Image.open(io.BytesIO(decrypt(data) if data.startswith(HEADER) else data)).convert('RGB')
            old, new = preview(base.read(bf['ModProjectPreview.png'])), preview(xy.read(xf['ModProjectPreview.png']))
            h = 600
            old = old.resize((round(old.width * h / old.height), h), Image.Resampling.LANCZOS)
            new = new.resize((round(new.width * h / new.height), h), Image.Resampling.LANCZOS)
            canvas = Image.new('RGB', (old.width + new.width, h), 'white')
            canvas.paste(old, (0, 0)); canvas.paste(new, (old.width, 0))
            buf = io.BytesIO(); canvas.save(buf, format='PNG', optimize=True)
            extra['ModProjectPreview.png'] = encrypt(buf.getvalue())
            assert 'ModCode/dll/MOD_wD3QSa.dll' in xf
            assert 'ModCode/dll/MOD_wD3QSa.dll' not in bf
            paths = sorted(set(bf) | set(xf))
            partial = OUT.with_suffix(OUT.suffix + '.partial')
            try:
                with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as out:
                    for rel in paths:
                        with out.open(NAME + '/' + rel, 'w', force_zip64=True) as dst:
                            if rel in extra:
                                dst.write(extra[rel])
                            else:
                                source, info = (base, bf[rel]) if rel in bf else (xy, xf[rel])
                                with source.open(info) as src: shutil.copyfileobj(src, dst, 1024 * 1024)
                with zipfile.ZipFile(partial) as check:
                    assert check.testzip() is None
                    got = files(check, NAME)
                    assert set(got) == set(paths)
                    assert check.read(got['ModCode/dll/MOD_wD3QSa.dll']) == xy.read(xf['ModCode/dll/MOD_wD3QSa.dll'])
                    assert check.read(got['ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png']) == base.read(bf['ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png'])
                    assert json.loads(decrypt(check.read(got['ModExportData.cache'])))['modNamespace'] == 'MOD_wD3QSa'
                    for rel in set(paths) - set(extra):
                        source = bf.get(rel) or xf[rel]
                        assert (got[rel].CRC, got[rel].file_size) == (source.CRC, source.file_size), rel
                partial.replace(OUT)
            finally:
                if partial.exists(): partial.unlink()
            print('Saved:', OUT, '| files:', len(paths), '| bundles:', count, '| CRC:', crc)
    h = hashlib.sha256()
    with OUT.open('rb') as f:
        for block in iter(lambda: f.read(1024 * 1024), b''): h.update(block)
    print('SHA256:', h.hexdigest())


if __name__ == '__main__':
    main()
