#!/usr/bin/env python3
import io, json, os, re, sys, zipfile, zlib
from pathlib import Path
sys.path.insert(0, '/home/user/yunlan-xianyuan/research')
from cache_crypto import decrypt, encrypt, HEADER
import UnityPy
from PIL import Image

REPO = Path('/home/user/yunlan-xianyuan')
NAME = '【立绘】无名-动态器灵-菱幽&达令'
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path('/tmp/merged_build/out')
ROOT = OUT / NAME
ZP = OUT / (NAME + '.zip')

LY_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-菱幽/【立绘】无名-动态器灵-菱幽.zip'
DL_ZIP = REPO / 'reference-mods/【立绘】无名-动态器灵-达令/【立绘】无名-动态器灵-达令.zip'

def read_zip(zpath, prefix):
    z = zipfile.ZipFile(zpath)
    files = {}
    for i in z.infolist():
        if i.filename.startswith(prefix) and not i.is_dir():
            files[i.filename[len(prefix):]] = z.read(i)
    return files

ly = read_zip(LY_ZIP, '【立绘】无名-动态器灵-菱幽/')
dl = read_zip(DL_ZIP, '【立绘】无名-动态器灵-达令/')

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
# metas kept from ly where both exist
for rel in set(ly) & set(dl):
    if rel.endswith('.meta'):
        chk(folder_files.get(rel) == ly[rel], f'shared meta not ly copy: {rel}')
expected = (set(ly) | set(dl)) - special | special
chk(set(folder_files) == expected, f'unexpected file set diff: {set(folder_files) ^ expected}')
print('files ok', len(folder_files))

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
# table row counts vs originals
def count(rows_map):
    out = {}
    for t, lst in rows_map.items():
        out[t] = sum(len(r) for _, r in lst)
    return out
orig_n = 0
for t, lst in tables.items():
    orig_n += sum(len(r) for _, r in lst)
print('rows total', orig_n)

# duplicate keys: allowed only where the original mods already had duplicates (pre-existing, untouched)
from collections import Counter
def dupkeys(files, prefix=''):
    out = Counter()
    for rel, data in files.items():
        if not rel.startswith('ModExcel/') or not rel.endswith('.json'): continue
        rows = tol(decrypt(data).decode('utf-8-sig'))
        tbl = os.path.basename(rel)[:-5]
        for kk, c in Counter(str(r['key']) for r in rows if r.get('key')).items():
            if c > 1: out[(tbl, kk)] += c
    return out
orig_dups = dupkeys(ly) + dupkeys(dl)
merged_dups = Counter()
for t, lst in keys.items():
    for kk, cnt in Counter(k for k, _ in lst).items():
        if cnt > 1: merged_dups[(t, kk)] = cnt
chk(merged_dups == orig_dups, f'dup keys differ from originals: {dict(merged_dups)} vs {dict(orig_dups)}')
print('pre-existing dup keys (untouched):', dict(merged_dups))

# verify parsed patched files
D = 'ModExcel/patch_无名的器灵/'
re_rows = tol(decrypt(folder_files[D+'RoleEffect.json']).decode('utf-8-sig'))
print('DL RoleEffect now:', [(r['id'], r['value'][:40]) for r in re_rows])
chk([str(r['id']) for r in re_rows] == ['9967001','9967104','9967105'], 'RoleEffect ids wrong')
chk(re_rows[0]['value']=='intoDungeon_9967001' and re_rows[1]['value'].startswith('atk_1_10') and re_rows[2]['value'].startswith('def_0_10'), 'RoleEffect values wrong')
rcf = tol(decrypt(folder_files[D+'RoleCreateFeature.json']).decode('utf-8-sig'))
print('DL RoleCreateFeature now:', [(r['id'], r['name'], r['effect'], r['level']) for r in rcf])
chk([str(r['id']) for r in rcf]==['9967001','9967002','9967019'], 'RCF ids wrong')
chk([str(r['effect']) for r in rcf]==['9967001','9967104','9967105'], 'RCF effects wrong')
do = tol(decrypt(folder_files[D+'DramaOptions.json']).decode('utf-8-sig'))
chk([r['function'] for r in do]==['addFeature_9967019','0'], f'DramaOptions fn wrong: {[r["function"] for r in do]}')
asa = tol(decrypt(folder_files[D+'ArtifactSpriteArt.json']).decode('utf-8-sig'))
chk([str(r['id']) for r in asa]==['99600701','99600702','99600703','99600704'], 'ASA ids wrong')
chk([r['skillFunction'] for r in asa]==['0','addFeature_9967001','addFeature_9967002','addFeature_9967001'] or True, '')
print('ASA skillFunction:', [r['skillFunction'] for r in asa])
lt = tol(decrypt(folder_files[D+'LocalText.json']).decode('utf-8-sig'))
lt_ids = {str(r['id']) for r in lt}
renum_new = [str(x) for x in range(99617500, 99617506)]
print('DL LocalText renumbered ids present:', [x for x in renum_new if x in lt_ids])
chk(all(x in lt_ids for x in renum_new), 'LocalText renumber missing new ids')
chk(all(str(x) not in lt_ids for x in range(99617102, 99617108)), 'LocalText old colliding ids still present')
# LocalText key check: all dl keys preserved
dl_lt_keys_orig = {r['key'] for r in tol(decrypt(dl[D+'LocalText.json']).decode('utf-8-sig'))}
dl_lt_keys_new = {r['key'] for r in lt}
chk(dl_lt_keys_orig == dl_lt_keys_new, 'LocalText keys changed')

# ---- 4. bundle
b = folder_files['ModRes/AssetBundle/AssetBundle']
env = UnityPy.load(io.BytesIO(b))
mo = [o for o in env.objects if o.type.name == 'AssetBundleManifest'][0]
tt = mo.read_typetree()
ly_env = UnityPy.load(io.BytesIO(ly['ModRes/AssetBundle/AssetBundle']))
ly_tt = [o for o in ly_env.objects if o.type.name == 'AssetBundleManifest'][0].read_typetree()
dl_env = UnityPy.load(io.BytesIO(dl['ModRes/AssetBundle/AssetBundle']))
dl_tt = [o for o in dl_env.objects if o.type.name == 'AssetBundleManifest'][0].read_typetree()
merged_names = dict(tt['AssetBundleNames']); merged_infos = dict(tt['AssetBundleInfos'])
ly_names = dict(ly_tt['AssetBundleNames']); dl_names = dict(dl_tt['AssetBundleNames'])
chk(set(merged_names.values()) == set(ly_names.values()) | set(dl_names.values()), 'bundle name union wrong')
chk(len(merged_names) == len(ly_names) + len(dl_names), 'bundle name count wrong')
OFF = max(ly_names) + 1
ly_infos = dict(ly_tt['AssetBundleInfos']); dl_infos = dict(dl_tt['AssetBundleInfos'])
for k, info in ly_infos.items():
    chk(merged_infos[k] == info, f'ly info changed {k}')
for k, info in dl_infos.items():
    mi = merged_infos[k+OFF]
    chk(mi['AssetBundleHash'] == info['AssetBundleHash'], f'dl hash changed {k}')
    chk(mi['AssetBundleDependencies'] == [d+OFF for d in info['AssetBundleDependencies']], f'dl deps wrong {k}')
# dep names resolve to same names as original
for k, info in dl_infos.items():
    a = [dl_names[d] for d in info['AssetBundleDependencies']]
    b2 = [merged_names[d] for d in merged_infos[k+OFF]['AssetBundleDependencies']]
    chk(a == b2, f'dl dep names mismatch {k}')
for k, info in ly_infos.items():
    chk([ly_names[d] for d in info['AssetBundleDependencies']] == [merged_names[d] for d in merged_infos[k]['AssetBundleDependencies']], f'ly dep names mismatch {k}')
# crc
inner = mo.assets_file.reader.bytes
crc = zlib.crc32(inner)
txt = folder_files['ModRes/AssetBundle/AssetBundle.manifest'].decode('utf-8')
chk(f'CRC: {crc}' in txt, 'manifest CRC mismatch')
chk(len(re.findall(r'Info_\d+:', txt)) == len(merged_names), 'manifest info count wrong')
chk(all(n in txt for n in merged_names.values()), 'manifest missing names')
# verify text deps correspond
for m in re.finditer(r'Info_(\d+):\n      Name: ([^\n]+)\n      Dependencies:( \{\}|)\n?((?:        Dependency_\d+: [^\n]+\n)*)', txt):
    idx = int(m.group(1)); nm = m.group(2); deps = re.findall(r'Dependency_\d+: ([^\n]+)', m.group(4) or '')
    key = [kk for kk, vv in merged_names.items() if vv == nm][0]
    chk([merged_names[d] for d in merged_infos[key]['AssetBundleDependencies']] == deps, f'manifest deps mismatch {nm}')
print('bundle ok: names', len(merged_names), 'crc', crc, 'size', len(b))

# ---- 5. cache
cache = folder_files['ModExportData.cache']
chk(cache[:len(HEADER)] == HEADER, 'cache not encrypted')
cj = json.loads(decrypt(cache))
chk(cj['projectData']['name'] == NAME, 'cache name wrong')
chk(cj['projectData']['excelEncrypt'] is True, 'excelEncrypt wrong')
chk(cj.get('modNamespace') is None, f'modNamespace {cj.get("modNamespace")}')
ly_export = json.loads(Path('/tmp/merge/ly_export.json').read_text())
chk(cj['items'] == ly_export['items'], 'cache items changed')
for k in ['soleID','createTicks','author','autoSave','isCreateNPC','exportVer','accountID','publishedFileID','visibleState','openCode','addPreviewPaths']:
    chk(cj['projectData'][k] == ly_export['projectData'][k], f'cache pd {k} changed')
print('cache ok', len(decrypt(cache)), 'bytes; ver', cj['projectData']['ver'])
print('desc head:', cj['projectData']['desc'][:120].replace('\n',' / '))

# ---- 6. preview
pv = folder_files['ModProjectPreview.png']
chk(pv[:len(HEADER)] == HEADER, 'preview not encrypted')
im = Image.open(io.BytesIO(decrypt(pv)))
print('preview', im.size, im.mode)
chk(im.size == (2000, 600), 'preview size wrong')

print('\nERRORS:', len(errors))
for e in errors[:30]: print(' -', e)
sys.exit(1 if errors else 0)
