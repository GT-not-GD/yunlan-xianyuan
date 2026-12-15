#!/usr/bin/env python3
"""Merge the two 无名 dynamic-器灵 mods (菱幽 + 达令) into one combined mod.

Usage: python3 research/merge_qiling.py   (writes /tmp/merged_build/out; needs UnityPy + PIL;

Steps:
 1. Read both reference zips via zipfile (UTF-8 names).
 2. Copy ly tree as base; overlay dl tree, resolving the few real conflicts:
      - root AssetBundle / AssetBundle.manifest  -> regenerated merged manifest
      - *.meta with same path (different GUID)   -> keep ly's (same shape)
      - ModExportData.cache / ModProjectPreview  -> regenerated
      - ModAssets/*.txt                          -> identical, keep one
 3. Patch dl ModExcel files (encrypted with cache_crypto):
      RoleEffect.json         drop duplicated 9967101 row; 9967102->9967104, 9967103->9967105
      RoleCreateFeature.json  effect 9967102->9967104; duplicate row id 9967002->9967019, effect 9967103->9967105
      DramaOptions.json       addFeature_9967002 -> addFeature_9967019 (feature 达令相助)
      LocalText.json          ids 99617102..99617107 -> 99617500..99617505
 4. Build merged root AssetBundle (UnityPy: ly indices kept, dl indices offset +143, deps remapped)
    and matching AssetBundle.manifest text with CRC = crc32(inner SerializedFile bytes).
 5. Build merged ModExportData.cache from ly's export json (name/desc/ver/tags updated).
 6. Build combined ModProjectPreview.png (ly | dl side by side, 2000x600) and encrypt it.
 7. Write folder tree and zip.
"""
import copy, io, json, os, re, shutil, sys, zipfile, zlib
from pathlib import Path

sys.path.insert(0, '/home/user/yunlan-xianyuan/research')
from cache_crypto import decrypt, encrypt, HEADER

import UnityPy
from PIL import Image

REPO = Path('/home/user/yunlan-xianyuan')
LY_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-菱幽/【立绘】无名-动态器灵-菱幽.zip'
DL_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-达令/【立绘】无名-动态器灵-达令.zip'
OUT_ROOT = Path('/tmp/merged_build/out')
NAME = '【立绘】无名-动态器灵-菱幽&达令'
ROOT = OUT_ROOT / NAME

LY_PREFIX = '【立绘】无名-动态器灵-菱幽/'
DL_PREFIX = '【立绘】无名-动态器灵-达令/'

def zip_entries(zpath):
    z = zipfile.ZipFile(zpath)
    dirs, files = [], {}
    for info in z.infolist():
        n = info.filename
        if not n.startswith(LY_PREFIX if 'LY' not in globals() else ''):
            pass
    return z

def read_zip(zpath, prefix):
    z = zipfile.ZipFile(zpath)
    dirs = []
    files = {}
    for info in z.infolist():
        n = info.filename
        if not n.startswith(prefix):
            continue
        rel = n[len(prefix):]
        if rel == '':
            continue
        if info.is_dir():
            dirs.append(rel.rstrip('/'))
        else:
            files[rel] = z.read(info)
    return dirs, files

def main():
    if OUT_ROOT.exists():
        shutil.rmtree(OUT_ROOT)
    ROOT.mkdir(parents=True)

    ly_dirs, ly_files = read_zip(LY_ZIP, LY_PREFIX)
    dl_dirs, dl_files = read_zip(DL_ZIP, DL_PREFIX)
    print('ly entries', len(ly_files), 'dl entries', len(dl_files))

    special_skip = {
        'ModExportData.cache', 'ModProjectPreview.png',
        'ModRes/AssetBundle/AssetBundle', 'ModRes/AssetBundle/AssetBundle.manifest',
    }
    dl_edit = {
        'ModExcel/patch_无名的器灵/RoleEffect.json',
        'ModExcel/patch_无名的器灵/RoleCreateFeature.json',
        'ModExcel/patch_无名的器灵/DramaOptions.json',
        'ModExcel/patch_无名的器灵/LocalText.json',
    }

    files = dict(ly_files)   # base: ly (all files kept as-is)
    for rel, data in dl_files.items():
        if rel in special_skip or rel in dl_edit:
            continue
        if rel in files:
            if files[rel] != data:
                # same path, different content: only .meta allowed here -> keep ly (same shape, different guid)
                assert rel.endswith('.meta'), f'unexpected differing file: {rel}'
            continue
        files[rel] = data
    print('merged files so far', len(files))

    # ---------------- ModExcel patches on dl side ----------------
    def patch_text(rel, edits):
        raw = dl_files[rel]
        txt = decrypt(raw)
        assert raw[:len(HEADER)] == HEADER
        for old, new, count in edits:
            c = txt.count(old)
            assert c == count, (rel, old, c, count)
            txt = txt.replace(old, new)
        files[rel] = encrypt(txt)
        print('patched', rel, len(raw), '->', len(files[rel]))

    # RoleEffect: drop duplicate 9967101 row, renumber 9967102->9967104, 9967103->9967105
    dup_block = b'{\r\n  "id": 9967101,//\xe4\xb8\xbbid\r\n  "effectType": 1,\r\n  "value": "luck_1_&9967101_zjxy&|basMgAll_1_&9967101_zjlg&"//\xe4\xb8\xbbid\r\n},\r\n'
    patch_text('ModExcel/patch_无名的器灵/RoleEffect.json', [
        (dup_block, b'', 1),
        (b'"id": 9967102,', b'"id": 9967104,', 1),
        (b'"id": 9967103,', b'"id": 9967105,', 1),
    ])
    # RoleCreateFeature: row1 effect 9967102->9967104; row2 (level 4) duplicate id 9967002->9967019, effect 9967103->9967105
    patch_text('ModExcel/patch_无名的器灵/RoleCreateFeature.json', [
        (b'"name": "spriteArt99600703",//\xe4\xb8\xbbid\r\n  "effect": "9967102",',
         b'"name": "spriteArt99600703",//\xe4\xb8\xbbid\r\n  "effect": "9967104",', 1),
        (b'"id": 9967002,//\xe4\xb8\xbbid\r\n  "type": 2,\r\n  "group": 0,\r\n  "level": 4,',
         b'"id": 9967019,//\xe4\xb8\xbbid\r\n  "type": 2,\r\n  "group": 0,\r\n  "level": 4,', 1),
        (b'"effect": "9967103",', b'"effect": "9967105",', 1),
    ])
    # DramaOptions: repoint addFeature to row2's new id (达令相助 / 天劫对话)
    patch_text('ModExcel/patch_无名的器灵/DramaOptions.json', [
        (b'"function": "addFeature_9967002"', b'"function": "addFeature_9967019"', 1),
    ])
    # LocalText: renumber colliding ids 99617102..99617107 -> 99617500..99617505
    lt_edits = []
    for i, old in enumerate(range(99617102, 99617108)):
        new = 99617500 + i
        lt_edits.append((f'"id": {old},'.encode(), f'"id": {new},'.encode(), 1))
    patch_text('ModExcel/patch_无名的器灵/LocalText.json', lt_edits)

    # ---------------- merged root AssetBundle (manifest) ----------------
    def cab_bytes(env):
        for bf in env.files.values():
            for cab, af in bf.files.items():
                return af.reader.bytes
        raise RuntimeError

    ly_bundle = ly_files['ModRes/AssetBundle/AssetBundle']
    dl_bundle = dl_files['ModRes/AssetBundle/AssetBundle']

    env = UnityPy.load(io.BytesIO(ly_bundle))
    mo = [o for o in env.objects if o.type.name == 'AssetBundleManifest'][0]
    tt = mo.read_typetree()

    env_dl = UnityPy.load(io.BytesIO(dl_bundle))
    dmo = [o for o in env_dl.objects if o.type.name == 'AssetBundleManifest'][0]
    dtt = dmo.read_typetree()

    OFF = max(k for k, _ in tt['AssetBundleNames']) + 1  # 143
    assert min(k for k, _ in dtt['AssetBundleNames']) + OFF > max(k for k, _ in tt['AssetBundleNames'])

    names = list(tt['AssetBundleNames']) + [(k + OFF, n) for k, n in dtt['AssetBundleNames']]
    names.sort(key=lambda kv: kv[0])
    assert len({k for k, _ in names}) == len(names)

    infos = []
    for k, info in tt['AssetBundleInfos']:
        infos.append((k, copy.deepcopy(info)))
    for k, info in dtt['AssetBundleInfos']:
        infos.append((k + OFF, {
            'AssetBundleHash': copy.deepcopy(info['AssetBundleHash']),
            'AssetBundleDependencies': [d + OFF for d in info['AssetBundleDependencies']],
        }))
    infos.sort(key=lambda kv: kv[0])

    keys = {k for k, _ in names}
    assert keys == {k for k, _ in infos}
    for k, info in infos:
        for d in info['AssetBundleDependencies']:
            assert d in keys, (k, d)

    merged_tt = copy.deepcopy(tt)
    merged_tt['AssetBundleNames'] = names
    merged_tt['AssetBundleInfos'] = infos
    mo.save_typetree(merged_tt)

    tmp_out = OUT_ROOT / '_bundle_tmp'
    tmp_out.mkdir()
    env.save(pack='original', out_path=str(tmp_out))
    outs = [f for f in tmp_out.iterdir() if f.is_file()]
    assert len(outs) == 1, outs
    out_bundle = outs[0]

    # reload + CRC
    env2 = UnityPy.load(str(out_bundle))
    mo2 = [o for o in env2.objects if o.type.name == 'AssetBundleManifest'][0]
    inner = mo2.assets_file.reader.bytes
    crc = zlib.crc32(inner)
    tt2 = mo2.read_typetree()
    assert len(tt2['AssetBundleNames']) == len(names) == len(tt2['AssetBundleInfos'])
    assert [n for _, n in tt2['AssetBundleNames']] == [n for _, n in names]

    def manifest_text(t, crc_val):
        lines = ['ManifestFileVersion: 0', f'CRC: {crc_val}', 'AssetBundleManifest:', '  AssetBundleInfos:']
        nm = dict(t['AssetBundleNames'])
        for i, (k, info) in enumerate(t['AssetBundleInfos']):
            lines.append(f'    Info_{i}:')
            lines.append(f'      Name: {nm[k]}')
            deps = info['AssetBundleDependencies']
            if deps:
                lines.append('      Dependencies:')
                for j, d in enumerate(deps):
                    lines.append(f'        Dependency_{j}: {nm[d]}')
            else:
                lines.append('      Dependencies: {}')
        return ('\n'.join(lines) + '\n').encode('utf-8')

    manifest_txt = manifest_text(tt2, crc)
    files['ModRes/AssetBundle/AssetBundle'] = out_bundle.read_bytes()
    files['ModRes/AssetBundle/AssetBundle.manifest'] = manifest_txt
    print('merged bundle', len(files['ModRes/AssetBundle/AssetBundle']), 'bytes, crc', crc, 'entries', len(tt2['AssetBundleNames']))

    # ---------------- merged cache ----------------
    ly_export = json.loads(Path('/tmp/merge/ly_export.json').read_text())
    dl_export = json.loads(Path('/tmp/merge/dl_export.json').read_text())
    pd = ly_export['projectData']
    pd_merged = copy.deepcopy(pd)
    pd_merged['name'] = NAME
    pd_merged['desc'] = (
        '[合并版] 无名动态器灵：菱幽 + 达令\n'
        '================================\n'
        '本整合包合并了两个模组：\n'
        '  · 菱幽（原作者 v 1.0.3）\n'
        '  · 达令（原作者 v 1.0.4）\n'
        '两个器灵共存于同一模组中。\n'
        '合并时处理了以下 ID 冲突：\n'
        '  · RoleEffect 达令 9967102 → 9967104，9967103 → 9967105\n'
        '  · RoleEffect 9967101 两模组完全相同，去重保留一份\n'
        '  · RoleCreateFeature 达令重复行 9967002 → 9967019（对话选项同步指向新 id）\n'
        '  · LocalText 达令 99617102–99617107 → 99617500–99617505\n'
        '  · 根 AssetBundle / AssetBundle.manifest 已合并为双器灵清单\n'
        '================================\n'
        '\n'
        '######## 菱幽（原作者说明）########\n' + pd['desc'] + '\n\n'
        '######## 达令（原作者说明）########\n' + dl_export['projectData']['desc']
    )
    pd_merged['ver'] = 'v 1.0.5 合并版'
    pd_merged['curUpdateDesc'] = '合并菱幽 + 达令，修复两模组 ID 冲突'
    tags = list(pd.get('tags', []))
    for t in dl_export['projectData'].get('tags', []):
        if t not in tags:
            tags.append(t)
    pd_merged['tags'] = tags
    merged_export = {'projectData': pd_merged, 'items': copy.deepcopy(ly_export['items']), 'modNamespace': ly_export.get('modNamespace')}
    plain = json.dumps(merged_export, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    json.loads(plain)
    files['ModExportData.cache'] = encrypt(plain)
    print('cache', len(files['ModExportData.cache']), 'bytes')

    # ---------------- combined preview ----------------
    def dec_png(b):
        return decrypt(b) if b[:len(HEADER)] == HEADER else b
    ly_prev = Image.open(io.BytesIO(dec_png(ly_files['ModProjectPreview.png']))).convert('RGB')
    dl_prev = Image.open(io.BytesIO(dec_png(dl_files['ModProjectPreview.png']))).convert('RGBA')
    H = 600
    ly_r = ly_prev.resize((round(ly_prev.width * H / ly_prev.height), H), Image.LANCZOS)
    dl_r = dl_prev.resize((round(dl_prev.width * H / dl_prev.height), H), Image.LANCZOS)
    W = ly_r.width + dl_r.width
    canvas = Image.new('RGB', (W, H), (255, 255, 255))
    canvas.paste(ly_r, (0, 0))
    canvas.paste(dl_r, (ly_r.width, 0), dl_r)
    buf = io.BytesIO()
    canvas.save(buf, format='PNG', optimize=True)
    files['ModProjectPreview.png'] = encrypt(buf.getvalue())
    print('preview', canvas.size, len(buf.getvalue()), 'bytes -> encrypted', len(files['ModProjectPreview.png']))

    # ---------------- write folder tree ----------------
    all_dirs = set(ly_dirs) | set(dl_dirs)
    for rel in files:
        parts = rel.split('/')
        for i in range(1, len(parts)):
            all_dirs.add('/'.join(parts[:i]))
    # drop dirs that would collide with files
    for d in sorted(all_dirs):
        (ROOT / d).mkdir(parents=True, exist_ok=True)
    for rel, data in sorted(files.items()):
        p = ROOT / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(data)
    print('wrote tree', sum(1 for _ in ROOT.rglob('*') if _.is_file()), 'files')

    # ---------------- write zip ----------------
    zpath = OUT_ROOT / (NAME + '.zip')
    with zipfile.ZipFile(zpath, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        def add_dir(rel):
            arc = NAME + '/' + (rel + '/' if rel else '')
            zi = zipfile.ZipInfo(arc)
            zi.create_system = 3
            zi.external_attr = 0x41ff0000
            zi.compress_type = zipfile.ZIP_STORED
            zf.writestr(zi, b'')
        add_dir('')
        for d in sorted(all_dirs):
            add_dir(d)
        for rel in sorted(files):
            arc = NAME + '/' + rel
            zi = zipfile.ZipInfo(arc, date_time=(2026, 12, 15, 23, 15, 26))
            zi.create_system = 3
            zi.external_attr = 0x81b60000
            zi.compress_type = zipfile.ZIP_DEFLATED
            zf.writestr(zi, files[rel])
    print('zip', zpath, zpath.stat().st_size)

if __name__ == '__main__':
    main()
