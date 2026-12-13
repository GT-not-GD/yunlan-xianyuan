#!/usr/bin/env python3
"""TOI ModExportData.cache crypto — algorithm from nozwock/tale-of-immortal-tool
(src/EncryptTool.cs), verified against samples (JSON round-trip parses).

file  = header(21 bytes: validationKey chars XOR 3) + body
body[i] = (pt[i] + modEncryPassword[i % 23]) & 0xFF     # encrypt
pt[i]   = (body[i] - modEncryPassword[i % 23]) & 0xFF   # decrypt

validationKey     = '2a;ad.,&fSf^SX.,:12@D'        (21 B)
modEncryPassword  = ',.?&lt;aH.5:.L;_=-A%K/DF4s'.replace('&lt;','<')  (23 B)  # mod files
cacheEncryPassword= '5:.A%KL;,.?&lt;aH._=-/DF4s'.replace('&lt;','<')   (23 B)  # save files
"""
import sys, json, pathlib

VALIDATION_KEY = b'2a;ad.,&fSf^SX.,:12@D'
MOD_KEY = b',.?<aH.5:.L;_=-A%K/DF4s'          # 23 bytes — ModExportData.cache
SAVE_KEY = b'5:.A%KL;,.?<aH._=-/DF4s'         # 23 bytes — save CacheData files
HEADER = bytes(c ^ 3 for c in VALIDATION_KEY)


def decrypt(data: bytes, key: bytes = MOD_KEY) -> bytes:
    if data[:len(HEADER)] != HEADER:
        raise ValueError('bad magic header')
    body = data[len(HEADER):]
    return bytes((body[i] - key[i % len(key)]) & 0xFF for i in range(len(body)))


def encrypt(pt: bytes, key: bytes = MOD_KEY) -> bytes:
    body = bytes((pt[i] + key[i % len(key)]) & 0xFF for i in range(len(pt)))
    return HEADER + body


def main():
    if len(sys.argv) < 3:
        print(__doc__); sys.exit(1)
    op, src, dst = sys.argv[1], sys.argv[2], sys.argv[3]
    data = pathlib.Path(src).read_bytes()
    out = decrypt(data) if op == 'd' else encrypt(data)
    pathlib.Path(dst).write_bytes(out)
    if op == 'd':
        json.loads(out)  # raises if not valid JSON
        print(f'decrypted OK ({len(out)} B, valid JSON) -> {dst}')
    else:
        print(f'encrypted OK ({len(out)} B) -> {dst}')


if __name__ == '__main__':
    main()
