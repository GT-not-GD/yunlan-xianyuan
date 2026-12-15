#!/usr/bin/env python3
"""Verify the 3-mod merged mod (菱幽 + 达令 + 温清璇). Usage: verify_merged.py [out_dir]"""
import io, json, os, re, sys, zipfile, zlib
from collections import Counter
from pathlib import Path
sys.path.insert(0, '/home/user/yunlan-xianyuan/research')
from cache_crypto import decrypt, encrypt, HEADER
import UnityPy
from PIL import Image

REPO = Path('/home/user/yunlan-xianyuan')
NAME = '【立绘】动态器灵-菱幽&达令&温清璇'
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path('/tmp/merged_build/out')
ROOT = OUT / NAME
ZP = OUT / (NAME + '.zip')

LY_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-菱幽/【立绘】无名-动态器灵-菱幽.zip'
DL_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-达令/【立绘】无名-动态器灵-达令.zip'
WEN_ZIP = REPO / 'reference-mods/【立绘】江遇-八荒仙姿榜-温清璇/【立绘】江遇-八荒仙姿榜-温清璇.zip'


def read_zip(zpath, prefix):
    z = zipfile.ZipFile(zpath)
    files = {}
    for i in z.infolist():
        if i.filename.startswith(prefix) and not i.is_dir():
            files[i.filename[len(prefix):]] = z.read(i)
    return files


ly = read_zip(LY_ZIP, '【立绘】无名-动态器灵-菱幽/')
dl = read_zip(DL_ZIP, '【立绘】无名-动态器灵-达令/')
wen = read_zip(WEN_ZIP, '【立绘】江遇-八荒仙姿榜-温清璇/')

errors = []
def chk(cond, msg):
    if not cond:
        errors.append(msg)
        print('FAIL:', msg)

# ---- 1. folder vs zip equality
zf = zipfile.ZipFile(ZP)
zip_files = {i.filename[len(NAME)+1:]: zf.read(i) for i in zf.infolist() if not i.is_dir() and i.filename.startswith(NAME+'/')}
folder_files = {str(p.relative_to(ROOT)): p.read_bytes() for p in ROOT.rglob('*') if p.is_file()}
chk(zip_files == folder_files, f'zip vs folder mismatch: only zip {set(zip_files)^set(folder_files)}')
print('zip entries', len(zf.infolist()), 'files', len(zip_files))
chk(any(i.is_dir() for i in zf.infolist()), 'no dir entries in zip')
chk({i.filename.split('/')[0] for i in zf.infolist()} == {NAME}, 'zip root dir wrong')

# ---- 2. expected union and untouched copies
special = {'ModExportData.cache','ModProjectPreview.png','ModRes/AssetBundle/AssetBundle','ModRes/AssetBundle/AssetBundle.manifest'}
patched = {'ModExcel/patch_无名的器灵/RoleEffect.json','ModExcel/patch_无名的器灵/RoleCreateFeature.json','ModExcel/patch_无名的器灵/DramaOptions.json','ModExcel/patch_无名的器灵/LocalText.json'}
for rel, data in ly.items():
    if rel in special: continue
    chk(folder_files.get(rel) == data, f'ly file changed/missing: {rel}')
for rel, data in dl.items():
    if rel in special or rel in patched: continue
    if rel in ly: continue  # kept ly's copy (metas, txt)
    chk(folder_files.get(rel) == data, f'dl file changed/missing: {rel}')
for rel, data in wen.items():
    if rel in special: continue
    if rel in ly or rel in dl:
        base_data = ly.get(rel, dl.get(rel))
        if base_data == data:
            chk(folder_files.get(rel) == data, f'shared identical file differs: {rel}')
            continue
        chk(rel.endswith('.meta'), f'unexpected wen overlapping file: {rel}')
        chk(folder_files.get(rel) == base_data, f'shared meta not kept from base: {rel}')
        continue
    chk(folder_files.get(rel) == data, f'wen file changed/missing: {rel}')
expected = set(ly) | set(dl) | set(wen) | special
chk(set(folder_files) == expected, f'unexpected file set diff: {set(folder_files) ^ expected}')
print('files ok', len(folder_files), '| union', len(expected))
# wen ModExcel lives directly under ModExcel/ (no patch_ dir)
for f in ['AppellationTitle.json','DramaModel.json','LocalText.json','ModNpcAddWorld.json','RoleDress.json']:
    chk('ModExcel/'+f in folder_files, f'wen ModExcel missing: {f}')
# wen plain png copied untouched
chk(folder_files.get('ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png') == wen['ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png'], 'xzb3.png changed')
print('wen files ok', sum(1 for f in wen if f not in special and f not in ly and f not in dl))

# ---- 3. ModExcel parse + ID uniqueness
def tol(txt):
    s = re.sub(r'//[^\n\r]*', '', txt)
    s = re.sub(r',(\s*[}\]])', r'\1', s)
    return json.loads(s)
tables = {}
for rel, data in sorted(folder_files.items()):
    if not rel.startswith('ModExcel/') or not rel.endswith('.json'): continue
    chk(data[:len(HEADER)] == HEADER, f'ModExcel not encrypted: {rel}')
    txt = decrypt(data).decode('utf-8-sig')
    rows = tol(txt)
    tables.setdefault(os.path.basename(rel)[:-5], []).append((rel, rows))
ids = {}
keys = {}
for t, lst in tables.items():
    for rel, rows in lst:
        for r in rows:
            if 'id' in r:
                k = str(r['id'])
                if k in ids.setdefault(t, {}):
                    chk(False, f'dup id {t}/{k}: {ids[t][k]} vs {rel}')
                ids[t][k] = rel
            if 'key' in r and r.get('key'):
                kk = str(r['key'])
                keys.setdefault(t, []).append((kk, rel))
print('tables', len(tables), 'total ids', sum(len(v) for v in ids.values()))
print('rows total', sum(len(r) for lst in tables.values() for _, r in lst))
# wen tables parsed content checks
chk([str(r['id']) for r in tables['AppellationTitle'][0][1]] == ['119501'], 'AppellationTitle row wrong')
chk([str(r['id']) for r in tables['ModNpcAddWorld'][0][1]] == ['1195100125'], 'ModNpcAddWorld row wrong')
chk([str(r['id']) for r in tables['RoleDress'][0][1]] == ['119500125'], 'RoleDress row wrong')
chk([str(r['id']) for r in tables['DramaModel'][0][1]] == ['119500125'], 'DramaModel row wrong')
wen_lt = [r for rel, rows in tables['LocalText'] if rel == 'ModExcel/LocalText.json' for r in rows]
chk(sorted(str(r['id']) for r in wen_lt) == ['119501','1195011','1195012','1195013','1195014'], f'wen LocalText ids wrong: {[r["id"] for r in wen_lt]}')

# duplicate keys: allowed only where the original mods already had duplicates
def dupkeys(files):
    out = Counter()
    for rel, data in files.items():
        if not rel.startswith('ModExcel/') or not rel.endswith('.json'): continue
        rows = tol(decrypt(data).decode('utf-8-sig'))
        tbl = os.path.basename(rel)[:-5]
        for kk, c in Counter(str(r['key']) for r in rows if r.get('key')).items():
            if c > 1: out[(tbl, kk)] += c
    return out
orig_dups = dupkeys(ly) + dupkeys(dl) + dupkeys(wen)
merged_dups = Counter()
for t, lst in keys.items():
    for kk, cnt in Counter(k for k, _ in lst).items():
        if cnt > 1: merged_dups[(t, kk)] = cnt
chk(merged_dups == orig_dups, f'dup keys differ from originals: {dict(merged_dups)} vs {dict(orig_dups)}')
print('pre-existing dup keys (untouched):', dict(merged_dups))

# verify parsed patched files
D = 'ModExcel/patch_无名的器灵/'
re_rows = tol(decrypt(folder_files[D+'RoleEffect.json']).decode('utf-8-sig'))
chk([str(r['id']) for r in re_rows] == ['9967001','9967104','9967105'], 'RoleEffect ids wrong')
chk(re_rows[0]['value']=='intoDungeon_9967001' and re_rows[1]['value'].startswith('atk_1_10') and re_rows[2]['value'].startswith('def_0_10'), 'RoleEffect values wrong')
rcf = tol(decrypt(folder_files[D+'RoleCreateFeature.json']).decode('utf-8-sig'))
chk([str(r['id']) for r in rcf]==['9967001','9967002','9967019'], 'RCF ids wrong')
chk([str(r['effect']) for r in rcf]==['9967001','9967104','9967105'], 'RCF effects wrong')
do = tol(decrypt(folder_files[D+'DramaOptions.json']).decode('utf-8-sig'))
chk([r['function'] for r in do]==['addFeature_9967019','0'], f'DramaOptions fn wrong: {[r["function"] for r in do]}')
asa = tol(decrypt(folder_files[D+'ArtifactSpriteArt.json']).decode('utf-8-sig'))
chk([str(r['id']) for r in asa]==['99600701','99600702','99600703','99600704'], 'ASA ids wrong')
lt = tol(decrypt(folder_files[D+'LocalText.json']).decode('utf-8-sig'))
lt_ids = {str(r['id']) for r in lt}
renum_new = [str(x) for x in range(99617500, 99617506)]
chk(all(x in lt_ids for x in renum_new), 'LocalText renumber missing new ids')
chk(all(str(x) not in lt_ids for x in range(99617102, 99617108)), 'LocalText old colliding ids still present')
dl_lt_keys_orig = {r['key'] for r in tol(decrypt(dl[D+'LocalText.json']).decode('utf-8-sig'))}
dl_lt_keys_new = {r['key'] for r in lt}
chk(dl_lt_keys_orig == dl_lt_keys_new, 'LocalText keys changed')
print('ModExcel patches ok; rows', sum(len(r) for lst in tables.values() for _, r in lst))

# ---- 3b. meta coverage + GUID uniqueness
metas = {f for f in folder_files if f.endswith('.meta')}
chk(all(f[:-5] in folder_files or f[:-5] in {str(p.relative_to(ROOT)) for p in ROOT.rglob('*') if p.is_dir()} for f in metas), 'stray meta (no matching file/dir)')
modres_files = [f for f in folder_files if f.startswith('ModRes/') and not f.endswith('.meta')]
chk(all(f + '.meta' in metas for f in modres_files), 'ModRes file lacking .meta: ' + str([f for f in modres_files if f+'.meta' not in metas][:5]))
modres_dirs = {str(p.relative_to(ROOT)) for p in ROOT.rglob('*') if p.is_dir() and str(p.relative_to(ROOT)).startswith('ModRes/')}
missing_dirmeta = sorted(d for d in modres_dirs if d != 'ModRes/AssetBundle' and d + '.meta' not in metas)
chk(not missing_dirmeta, f'ModRes dirs lacking .meta: {missing_dirmeta}')
guids = {}
for f in metas:
    g = re.search(r'guid: ([0-9a-f]+)', folder_files[f].decode('utf-8', 'replace'))
    chk(g is not None, f'meta without guid: {f}')
    if g: guids.setdefault(g.group(1), []).append(f)
dupg = {k: v for k, v in guids.items() if len(v) > 1}
chk(not dupg, f'duplicate meta GUIDs: {dupg}')
print('metas', len(metas), 'unique guids', len(guids))

# ---- 4. bundle
b = folder_files['ModRes/AssetBundle/AssetBundle']
env = UnityPy.load(io.BytesIO(b))
mo = [o for o in env.objects if o.type.name == 'AssetBundleManifest'][0]
tt = mo.read_typetree()
def load_tt(data):
    e = UnityPy.load(io.BytesIO(data))
    return [o for o in e.objects if o.type.name == 'AssetBundleManifest'][0].read_typetree()
ly_tt = load_tt(ly['ModRes/AssetBundle/AssetBundle'])
dl_tt = load_tt(dl['ModRes/AssetBundle/AssetBundle'])
wen_tt = load_tt(wen['ModRes/AssetBundle/AssetBundle'])
merged_names = dict(tt['AssetBundleNames']); merged_infos = dict(tt['AssetBundleInfos'])
ly_names = dict(ly_tt['AssetBundleNames']); dl_names = dict(dl_tt['AssetBundleNames']); wen_names = dict(wen_tt['AssetBundleNames'])
chk(set(merged_names.values()) == set(ly_names.values()) | set(dl_names.values()) | set(wen_names.values()), 'bundle name union wrong')
chk(len(merged_names) == len(ly_names) + len(dl_names) + len(wen_names), 'bundle name count wrong')
chk(len(set(merged_names.values())) == len(merged_names), 'bundle has duplicate names')
OFF = max(ly_names) + 1
OFF_WEN = max(k + OFF for k in dl_names) + 1
ly_infos = dict(ly_tt['AssetBundleInfos']); dl_infos = dict(dl_tt['AssetBundleInfos']); wen_infos = dict(wen_tt['AssetBundleInfos'])
for k, info in ly_infos.items():
    chk(merged_infos[k] == info, f'ly info changed {k}')
for k, info in dl_infos.items():
    mi = merged_infos[k+OFF]
    chk(mi['AssetBundleHash'] == info['AssetBundleHash'], f'dl hash changed {k}')
    chk(mi['AssetBundleDependencies'] == [d+OFF for d in info['AssetBundleDependencies']], f'dl deps wrong {k}')
    chk([dl_names[d] for d in info['AssetBundleDependencies']] == [merged_names[d] for d in mi['AssetBundleDependencies']], f'dl dep names mismatch {k}')
for k, info in wen_infos.items():
    mi = merged_infos[k+OFF_WEN]
    chk(mi['AssetBundleHash'] == info['AssetBundleHash'], f'wen hash changed {k}')
    chk(mi['AssetBundleDependencies'] == [d+OFF_WEN for d in info['AssetBundleDependencies']], f'wen deps wrong {k}')
    chk([wen_names[d] for d in info['AssetBundleDependencies']] == [merged_names[d] for d in mi['AssetBundleDependencies']], f'wen dep names mismatch {k}')
for k, info in ly_infos.items():
    chk([ly_names[d] for d in info['AssetBundleDependencies']] == [merged_names[d] for d in merged_infos[k]['AssetBundleDependencies']], f'ly dep names mismatch {k}')
# every manifest name has a matching .ab file on disk (wen includes Chinese paths), or is a pre-existing extra
base = ROOT / 'ModRes/AssetBundle'
ab_files = {str(p.relative_to(base)) for p in base.rglob('*.ab')}
manifest_names = set(merged_names.values())
chk(manifest_names <= ab_files, f'manifest names missing on disk: {sorted(manifest_names - ab_files)[:5]}')
# pre-existing "ab file not in manifest" must match originals exactly
def ab_minus_manifest(files_map, root_nm, nms):
    return {f[len('ModRes/AssetBundle/'):] for f in files_map if f.startswith('ModRes/AssetBundle/') and f.endswith('.ab')} - nms
orig_extra = (ab_minus_manifest(ly, 'ly', set(ly_names.values())) | ab_minus_manifest(dl, 'dl', set(dl_names.values())) | ab_minus_manifest(wen, 'wen', set(wen_names.values())))
merged_extra = ab_files - manifest_names
chk(merged_extra == orig_extra, f'ab-not-in-manifest differs from originals: {sorted(merged_extra ^ orig_extra)[:5]}')
# crc + manifest text byte-exact rebuild
inner = mo.assets_file.reader.bytes
crc = zlib.crc32(inner)

def yaml_scalar(s):
    if all(0x20 <= ord(c) < 0x7f for c in s) and s == s.strip():
        return s
    out = []
    for c in s:
        o = ord(c)
        if o < 0x80:
            out.append('\\"' if c == '"' else ('\\\\' if c == '\\' else c))
        elif o <= 0xFFFF:
            out.append('\\u%04X' % o)
        else:
            out.append('\\U%08X' % o)
    return '"' + ''.join(out) + '"'

def manifest_text(t, crc_val):
    lines = ['ManifestFileVersion: 0', f'CRC: {crc_val}', 'AssetBundleManifest:', '  AssetBundleInfos:']
    nm = dict(t['AssetBundleNames'])
    for i, (k, info) in enumerate(t['AssetBundleInfos']):
        lines.append(f'    Info_{i}:')
        lines.append(f'      Name: {yaml_scalar(nm[k])}')
        deps = info['AssetBundleDependencies']
        if deps:
            lines.append('      Dependencies:')
            for j, d in enumerate(deps):
                lines.append(f'        Dependency_{j}: {yaml_scalar(nm[d])}')
        else:
            lines.append('      Dependencies: {}')
    return ('\n'.join(lines) + '\n').encode('utf-8')

txt = folder_files['ModRes/AssetBundle/AssetBundle.manifest']
chk(f'CRC: {crc}'.encode() in txt, 'manifest CRC mismatch')
chk(txt == manifest_text(tt, crc), 'manifest text not byte-exact regeneration of bundle')
chk(len(re.findall(rb'Info_\d+:', txt)) == len(merged_names), 'manifest info count wrong')
print('bundle ok: names', len(merged_names), 'crc', crc, 'size', len(b), 'extra-only-on-disk', len(merged_extra))

# ---- 5. cache
cache = folder_files['ModExportData.cache']
chk(cache[:len(HEADER)] == HEADER, 'cache not encrypted')
cj = json.loads(decrypt(cache))
chk(cj['projectData']['name'] == NAME, 'cache name wrong')
chk(cj['projectData']['excelEncrypt'] is True, 'excelEncrypt wrong')
chk(cj.get('modNamespace') is None, f'modNamespace {cj.get("modNamespace")}')
ly_export = json.loads(Path('/tmp/merge/ly_export.json').read_text())
wen_export = json.loads(Path('/tmp/merge/wen_export.json').read_text())
exp_items = dict(ly_export['items']); exp_items.update(wen_export['items'])
chk(cj['items'] == exp_items, 'cache items != ly items + wen items')
for k in ['soleID','createTicks','author','autoSave','isCreateNPC','exportVer','accountID','publishedFileID','visibleState','openCode','addPreviewPaths']:
    chk(cj['projectData'][k] == ly_export['projectData'][k], f'cache pd {k} changed')
exp_tags = list(ly_export['projectData']['tags'])
for src in ('dl', 'wen'):
    pass
for t in json.loads(Path('/tmp/merge/dl_export.json').read_text())['projectData']['tags'] + wen_export['projectData']['tags']:
    if t not in exp_tags: exp_tags.append(t)
chk(cj['projectData']['tags'] == exp_tags, f'cache tags wrong: {cj["projectData"]["tags"]}')
chk(cj['projectData']['desc'].count('######## ') == 3, 'desc missing author sections')
chk('v 1.0.6' in cj['projectData']['ver'], 'ver wrong')
print('cache ok', len(decrypt(cache)), 'bytes; ver', cj['projectData']['ver'], '; tags', cj['projectData']['tags'])

# ---- 6. preview
pv = folder_files['ModProjectPreview.png']
chk(pv[:len(HEADER)] == HEADER, 'preview not encrypted')
im = Image.open(io.BytesIO(decrypt(pv)))
print('preview', im.size, im.mode)
chk(im.mode == 'RGB', 'preview mode wrong')
# 600-high composite: 1000 + 1000 + round(1672*600/941)=1066
chk(im.size == (1000 + 1000 + round(1672 * 600 / 941), 600), f'preview size wrong: {im.size}')

print('\nERRORS:', len(errors))
for e in errors[:30]: print(' -', e)
sys.exit(1 if errors else 0)
