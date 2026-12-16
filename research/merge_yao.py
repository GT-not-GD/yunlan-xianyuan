#!/usr/bin/env python3
"""Build the Yao-inclusive 立绘整合 archive without altering source archives.

Requires UnityPy, Pillow, Python 3. The previous six-source ZIP is taken from
build/ if present, otherwise restored from Git history to a temporary file.
See merged-mod/立绘整合/README.md for use and limitations.
"""
import hashlib
import io
import json
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

from PIL import Image
from cache_crypto import decrypt, encrypt
from merge_six import assemble, cache_of, digest, entries, named_parts

REPO = Path(__file__).resolve().parent.parent
NAME = '立绘整合'
YAO = '【立绘】仙逆-姚冰云·寒凤仙姿'
OLD_SHA = 'da8e365388501d999986d9e6ab8e67699d442ee44803bed60f6e6357a97d47cc'
YAO_SHA = '8dd43a413bd4a4b644bfc1b5bb9dcb0b6f4f5bd6442246c8a72ae48a4b400fcd'
XY_SHA = 'a932ed9475f7f9aae7c5a92f970332797a4e2f926229940ca92158bc167efc04'
PATCHED_YAO_SHA = 'bb50232db78745ec5f8a5d3fbdc312fedfae0655c4b770dfeb41890ac15f81d4'
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else REPO / 'build/立绘整合-姚冰云.zip'


def preview(left, right):
    imgs = [Image.open(io.BytesIO(decrypt(x))).convert('RGB') for x in (left, right)]
    imgs = [x.resize((round(x.width * 600 / x.height), 600), Image.Resampling.LANCZOS) for x in imgs]
    canvas = Image.new('RGB', (sum(x.width for x in imgs), 600), 'white')
    offset = 0
    for image in imgs:
        canvas.paste(image, (offset, 0)); offset += image.width
    b = io.BytesIO(); canvas.save(b, format='PNG', optimize=True)
    return encrypt(b.getvalue())


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    if OUT.exists(): raise FileExistsError('Refusing to overwrite ' + str(OUT))
    with tempfile.TemporaryDirectory(prefix='yao-merge-') as scratch:
        tmp = Path(scratch)
        previous = REPO / 'build/立绘整合.zip'
        if not previous.is_file() or digest(previous) != OLD_SHA:
            previous = tmp / 'previous.zip'
            with previous.open('wb') as output:
                for i in range(1, 30):
                    p = f'merged-mod/立绘整合/six-mods.zip.part{i:02d}'
                    subprocess.run(['git', 'show', '027c15f:' + p], cwd=REPO, stdout=output, check=True)
            if digest(previous) != OLD_SHA: raise ValueError('Previous archive checksum mismatch')
        parts = named_parts(REPO / 'reference-mods' / YAO, YAO + '.zip.part', 4)
        yao = assemble(parts, tmp / 'yao.zip', YAO_SHA, 4)
        xy = REPO / 'research/compat/seven/MOD_wD3QSa.dll'
        yd = REPO / 'research/compat/seven/MOD_Y83Nsc.dll'
        if digest(xy) != XY_SHA or digest(yd) != PATCHED_YAO_SHA: raise ValueError('Patched DLL checksum mismatch')
        with zipfile.ZipFile(previous) as a, zipfile.ZipFile(yao) as b:
            af, bf = entries(a, NAME), entries(b, YAO)
            if len(af) != 1753 or len(bf) != 406: raise ValueError('Unexpected source file count')
            conflicts = set(af) & set(bf)
            if conflicts != {'ModExportData.cache', 'ModProjectPreview.png'}: raise ValueError('Unexpected path conflicts: ' + repr(conflicts))
            ac, bc = cache_of(a, af), cache_of(b, bf)
            if ac['projectData']['soleID'] != 'Yc6DCu' or ac['modNamespace'] != 'MOD_wD3QSa': raise ValueError('Unexpected combined identity')
            if bc['projectData']['soleID'] != 'Y83Nsc' or bc['modNamespace'] != 'MOD_Y83Nsc' or bc['items']: raise ValueError('Unexpected Yao data')
            if any(p.startswith('ModExcel/') for p in bf): raise ValueError('Unexpected Yao ModExcel tables')
            pd = ac['projectData']
            pd['desc'] = '合并模组：菱幽、达令、温清璇、炎帝萧炎、动态立绘、八荒乳业三套立绘、姚冰云·寒凤仙姿。'
            pd['curUpdateDesc'] = '新增姚冰云·寒凤仙姿。'
            pd['author'] += ' / 1052366032'
            for tag in bc['projectData'].get('tags', []):
                if tag not in pd['tags']: pd['tags'].append(tag)
            extras = {
                'ModExportData.cache': encrypt(json.dumps(ac, ensure_ascii=False, separators=(',', ':')).encode('utf-8')),
                'ModProjectPreview.png': preview(a.read(af['ModProjectPreview.png']), b.read(bf['ModProjectPreview.png'])),
                'ModCode/dll/MOD_wD3QSa.dll': xy.read_bytes(),
                'ModCode/dll/MOD_Y83Nsc.dll': yd.read_bytes(),
            }
            files = set(af) | set(bf)
            partial = OUT.with_name(OUT.name + '.partial')
            if partial.exists(): raise FileExistsError(partial)
            try:
                with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as dest:
                    for rel in sorted(files):
                        with dest.open(NAME + '/' + rel, 'w', force_zip64=True) as out:
                            if rel in extras: out.write(extras[rel]); continue
                            source, info = (a, af[rel]) if rel in af else (b, bf[rel])
                            with source.open(info) as src: shutil.copyfileobj(src, out, 1024 * 1024)
                with zipfile.ZipFile(partial) as test:
                    if test.testzip() is not None: raise ValueError('ZIP CRC validation failed')
                    got = entries(test, NAME)
                    if set(got) != files: raise ValueError('Output file mismatch')
                    for rel in files - set(extras):
                        source = af.get(rel) or bf[rel]
                        if (got[rel].CRC, got[rel].file_size) != (source.CRC, source.file_size): raise ValueError('Changed: ' + rel)
                    for rel, data in extras.items():
                        if test.read(got[rel]) != data: raise ValueError('Bad output: ' + rel)
                    if 'ModCode/dll/MOD_PIDICi.dll' in got: raise ValueError('Unexpected milk DLL')
                    restored = cache_of(test, got)
                    if restored['projectData']['name'] != NAME or restored['projectData']['desc'] != pd['desc']: raise ValueError('Bad metadata')
                partial.rename(OUT)
            finally:
                if partial.exists(): partial.unlink()
    print('Output:', OUT, '| files:', len(files), '| size:', OUT.stat().st_size, '| sha256:', digest(OUT))


if __name__ == '__main__': main()
