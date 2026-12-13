#!/usr/bin/env python3
"""Save (CacheData) unpack/pack — SaveToolDe / SaveToolEn equivalent, ported
from nozwock/tale-of-immortal-tool (Program.cs RunSaveUnpack / RunSavePack).

Save file format (PC, per toi source):
  content  = EncryptMult(gzip(minified_json), cacheEncryPassword)   # rolling add
  basename = EncryptDES(name, cacheEncryPassword)                   # only when the
             # MD5(cacheEncryPassword) -> DES key=hash[0:8], IV=hash[8:16], CBC,
             # PKCS7; standard base64 with '/' replaced by '@'

unpack: magic-header files -> decrypt name (best effort) -> DecryptMult ->
        gunzip -> pretty-print if JSON -> write in place; directory mode also
        writes toi-compatible unpack_metadata.json.
pack:   directory mode requires unpack_metadata.json (records which files were
        encrypted and whether names were decrypted); minify JSON -> gzip ->
        EncryptMult -> restore encrypted names -> delete metadata.

Usage:
  save_pack.py unpack <file-or-dir> [--keep-names]
  save_pack.py pack   <file-or-dir> [--keep-names]
"""
import argparse
import base64
import gzip
import hashlib
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cache_crypto import decrypt, encrypt, SAVE_KEY, HEADER  # noqa: E402

META_NAME = 'unpack_metadata.json'


# ---------- name crypto (DES) ----------
def _des(key: bytes):
    from Crypto.Cipher import DES
    from Crypto.Util.Padding import pad, unpad
    h = hashlib.md5(key).digest()
    return DES, h[:8], h[8:16], pad, unpad


def encrypt_name(basename: str) -> str:
    DES, k, iv, pad, _ = _des(SAVE_KEY)
    ct = DES.new(k, DES.MODE_CBC, iv).encrypt(
        pad(basename.encode('utf-8'), 8))
    return base64.b64encode(ct).decode('ascii').replace('/', '@')


def decrypt_name(enc: str) -> str:
    DES, k, iv, _, unpad = _des(SAVE_KEY)
    raw = base64.b64decode(enc.replace('@', '/'))
    pt = unpad(DES.new(k, DES.MODE_CBC, iv).decrypt(raw), 8)
    return pt.decode('utf-8')


def try_decrypt_name(enc: str):
    try:
        return decrypt_name(enc)
    except Exception:
        return None


# ---------- content ----------
def _minify(data: bytes) -> bytes:
    try:
        obj = json.loads(data)
    except Exception:
        return data
    return json.dumps(obj, ensure_ascii=False, separators=(',', ':')).encode()


def _pretty(data: bytes) -> bytes:
    try:
        obj = json.loads(data)
    except Exception:
        return data
    return json.dumps(obj, ensure_ascii=False, indent=2).encode()


def _looks_encrypted(path: Path) -> bool:
    with open(path, 'rb') as f:
        return f.read(len(HEADER)) == HEADER


def _meta_write(root: Path, files: dict):
    (root / META_NAME).write_text(
        json.dumps({'Files': files}, ensure_ascii=False, indent=2),
        encoding='utf-8')


def _meta_read(root: Path) -> dict:
    return json.loads((root / META_NAME).read_text(encoding='utf-8'))['Files']


# ---------- commands ----------
def cmd_unpack(a):
    target = Path(a.path)
    files = ([target] if target.is_file()
             else sorted(p for p in target.rglob('*')
                         if p.is_file() and p.name != META_NAME))
    metas = {}
    for fp in files:
        if not _looks_encrypted(fp):
            print(f'`{fp}` isn\'t encrypted, skipped.')
            if target.is_dir():
                metas[str(fp.relative_to(target))] = {
                    'IsFileEncrypted': False,
                    'IsOriginalNameEncrypted': False,
                    'IsNameDecrypted': False,
                }
            continue
        base = fp.stem  # name without final extension
        out_base = base
        name_dec = try_decrypt_name(base)
        name_was_enc = name_dec is not None
        if name_was_enc and not a.keep_names:
            out_base = name_dec
        body = decrypt(fp.read_bytes())
        body = gzip.decompress(body)
        body = _pretty(body)
        out = fp.with_name(out_base + fp.suffix)
        print(f'`{fp}` >> `{out}`')
        fp.unlink()
        out.write_bytes(body)
        if target.is_dir():
            metas[str(out.relative_to(target))] = {
                'IsFileEncrypted': True,
                'IsOriginalNameEncrypted': name_was_enc,
                'IsNameDecrypted': name_was_enc and not a.keep_names,
            }
    if target.is_dir():
        _meta_write(target, metas)
        print(f'wrote {META_NAME}')


def cmd_pack(a):
    target = Path(a.path)
    if target.is_file():
        files = [target]
        metas = {None: None}
    else:
        meta_path = target / META_NAME
        if not meta_path.exists():
            raise SystemExit(f'{META_NAME} not found. Run save_pack.py unpack first.')
        meta = _meta_read(target)
        files, metas = [], {}
        for rel, m in meta.items():
            fp = target / rel
            if fp.exists() and m.get('IsFileEncrypted') is not False:
                files.append(fp)
                metas[fp] = m
    for fp in files:
        m = metas.get(fp) if target.is_dir() else None
        data = _minify(fp.read_bytes())
        data = gzip.compress(data)
        data = encrypt(data)
        base = fp.stem
        do_name = (not a.keep_names and (
            m is None or (m.get('IsOriginalNameEncrypted') and m.get('IsNameDecrypted'))))
        out_base = encrypt_name(base) if do_name else base
        out = fp.with_name(out_base + fp.suffix)
        print(f'`{fp}` >> `{out}`')
        fp.unlink()
        out.write_bytes(data)
    if target.is_dir():
        (target / META_NAME).unlink()
        print('pack complete, removed metadata')


def main():
    ap = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest='cmd', required=True)
    for name, fn in (('unpack', cmd_unpack), ('pack', cmd_pack)):
        p = sub.add_parser(name)
        p.add_argument('path')
        p.add_argument('--keep-names', action='store_true')
        p.set_defaults(func=fn)
    a = ap.parse_args()
    a.func(a)


if __name__ == '__main__':
    main()
