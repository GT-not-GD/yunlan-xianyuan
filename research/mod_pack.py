#!/usr/bin/env python3
"""Offline ModExportData.cache packer — equivalent of `toi mod pack` (mod-side),
based on nozwock/tale-of-immortal-tool (CookMod / EncryptTool) and verified
against 8 real workshop/local samples.

Subcommands:
  new      build a plain export JSON template (local-mod profile)
  pack     plain JSON  -> encrypted ModExportData.cache
  unpack   ModExportData.cache -> plain JSON (validated)
  cook     cook a mod folder: write ModExportData.cache, strip project files,
           encrypt ModExcel/*.json (if excelEncrypt) and loose *.png
           (except ModAssets/ModCode/ModExcel), mirroring toi CookMod.

Crypto: see cache_crypto.py (header=validationKey^3, rolling-add modEncryPassword).
"""
import argparse
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cache_crypto import decrypt, encrypt, MOD_KEY, HEADER  # noqa: E402

EXPORT_NAME = 'ModExportData.cache'
PROJECT_NAME = 'ModProject.cache'
MODDATA_NAME = 'ModData.cache'

# Local-mod profile observed across samples (constants: autoSave/openCode).
TEMPLATE = {
    'projectData': {
        'soleID': 'YunLanXianYuan',
        'createTicks': 638000000000000000,
        'name': 'YunLan XianYuan',
        'author': 'yunlan',
        'desc': '',
        'ver': '1.0.0',
        'autoSave': True,
        'isCreateNPC': True,
        'exportVer': 6,
        'accountID': 0,
        'publishedFileID': 0,
        'visibleState': 0,
        'openCode': 0,
        'curUpdateDesc': '',
        'tags': [],
        'addPreviewPaths': ['', '', '', '', ''],
        'excelEncrypt': False,
    },
    'items': {},
    'modNamespace': 'YunLanXianYuan',
}


def minify(obj) -> bytes:
    # game exports are minified (nl=0 in all samples); UTF-8, no BOM
    return json.dumps(obj, ensure_ascii=False, separators=(',', ':')).encode('utf-8')


def cmd_new(a):
    obj = json.loads(json.dumps(TEMPLATE))  # deep copy
    pd = obj['projectData']
    for k in ('soleID', 'name', 'author', 'desc', 'ver', 'exportVer'):
        v = getattr(a, k, None)
        if v is not None:
            pd[k] = v
    if a.namespace:
        obj['modNamespace'] = a.namespace
    if a.tags:
        obj['tags'] = [t for t in a.tags.split(',') if t]
    out = Path(a.output)
    out.write_bytes(minify(obj))
    print(f'wrote template {out} ({out.stat().st_size} B)')


def cmd_pack(a):
    pt = Path(a.plain).read_bytes()
    obj = json.loads(pt)  # validate
    if not isinstance(obj, dict) or 'projectData' not in obj:
        raise SystemExit('not an export JSON (need top-level projectData)')
    out = Path(a.output)
    out.write_bytes(encrypt(pt))
    print(f'packed {out} ({out.stat().st_size} B)')


def cmd_unpack(a):
    data = Path(a.cache).read_bytes()
    if data[:len(HEADER)] != HEADER:
        raise SystemExit('bad magic header (not an encrypted mod file)')
    pt = decrypt(data)
    obj = json.loads(pt)  # raises if corrupt
    out = Path(a.output)
    out.write_bytes(pt)
    print(f'unpacked {out} ({len(pt)} B, valid JSON, keys={list(obj)})')


def _encrypt_if_needed(path: Path, want_encrypted: bool):
    data = path.read_bytes()
    is_enc = data[:len(HEADER)] == HEADER
    if is_enc == want_encrypted:
        return 'kept'
    path.write_bytes(encrypt(data) if want_encrypted else decrypt(data))
    return 'encrypted' if want_encrypted else 'decrypted'


def cmd_cook(a):
    src = Path(a.folder).resolve()
    dst = Path(a.output).resolve()
    if dst == src:
        raise SystemExit('output must differ from input folder')
    if dst.exists():
        if not a.clean:
            raise SystemExit(f'{dst} exists (use --clean to replace)')
        shutil.rmtree(dst)
    shutil.copytree(src, dst)

    # 1) export cache from plain JSON (given or already in folder)
    if a.plain:
        obj = json.loads(Path(a.plain).read_bytes())
    else:
        existing = dst / EXPORT_NAME
        if existing.exists():
            obj = json.loads(decrypt(existing.read_bytes()))
        else:
            raise SystemExit('no plain JSON given and no existing ModExportData.cache')
    (dst / EXPORT_NAME).write_bytes(encrypt(minify(obj)))
    print(f'wrote {EXPORT_NAME} ({(dst / EXPORT_NAME).stat().st_size} B)')

    # 2) strip project files (toi CookMod deletes them from output)
    for name in (PROJECT_NAME, MODDATA_NAME):
        p = dst / name
        if p.exists():
            p.unlink()
            print(f'removed {name}')

    excel_enc = bool(obj.get('projectData', {}).get('excelEncrypt'))
    # 3) ModExcel/**/*.json per excelEncrypt flag
    excel_dir = dst / 'ModExcel'
    if excel_dir.is_dir():
        for f in excel_dir.rglob('*.json'):
            act = _encrypt_if_needed(f, excel_enc)
            if act != 'kept':
                print(f'{act} {f.relative_to(dst)}')

    # 4) loose *.png outside ModAssets/ModCode/ModExcel
    for f in dst.rglob('*.png'):
        parts = f.relative_to(dst).parts
        if parts and parts[0] in ('ModAssets', 'ModCode', 'ModExcel'):
            continue
        act = _encrypt_if_needed(f, True)
        if act != 'kept':
            print(f'{act} {f.relative_to(dst)}')

    print(f'cooked -> {dst}')


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest='cmd', required=True)

    p = sub.add_parser('new', help='build plain export JSON template')
    p.add_argument('-o', '--output', required=True)
    p.add_argument('--sole'); p.add_argument('--name'); p.add_argument('--author')
    p.add_argument('--desc'); p.add_argument('--ver'); p.add_argument('--namespace')
    p.add_argument('--export-ver', dest='exportVer', type=int)
    p.add_argument('--tags', help='comma-separated')
    p.set_defaults(func=cmd_new)

    p = sub.add_parser('pack', help='plain JSON -> ModExportData.cache')
    p.add_argument('plain'); p.add_argument('-o', '--output', required=True)
    p.set_defaults(func=cmd_pack)

    p = sub.add_parser('unpack', help='ModExportData.cache -> plain JSON')
    p.add_argument('cache'); p.add_argument('-o', '--output', required=True)
    p.set_defaults(func=cmd_unpack)

    p = sub.add_parser('cook', help='cook a mod folder (cache + strip + excel/png crypto)')
    p.add_argument('folder'); p.add_argument('-o', '--output', required=True)
    p.add_argument('--plain', help='plain export JSON to embed (else decrypt existing)')
    p.add_argument('--clean', action='store_true')
    p.set_defaults(func=cmd_cook)

    a = ap.parse_args()
    a.func(a)


if __name__ == '__main__':
    main()
