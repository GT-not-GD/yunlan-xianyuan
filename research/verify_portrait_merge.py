#!/usr/bin/env python3
"""Check specific claims in the 立绘整合 README, without starting the game.

Usage: python research/verify_portrait_merge.py path/to/six-mods.zip
Requires dnfile, dncil, UnityPy and Pillow (the latter two via merge_xiaoyan).
"""
import hashlib
import io
import json
import sys
import zipfile
from pathlib import Path

import dnfile
from dncil.cil.body.reader import read_method_body_from_bytes
from cache_crypto import decrypt
from merge_xiaoyan import read_rows

EXPECTED = 'da8e365388501d999986d9e6ab8e67699d442ee44803bed60f6e6357a97d47cc'
ROOT = '立绘整合/'


def type_methods(pe, typename):
    types = [t for t in pe.net.mdtables.TypeDef.rows if str(t.TypeNamespace) + '.' + str(t.TypeName) == typename]
    assert len(types) == 1, typename
    return {str(x.row.Name): x.row for x in types[0].MethodList}


def instructions(pe, method):
    return read_method_body_from_bytes(pe.get_data(method.Rva, 65536)).instructions


def target(pe, token):
    value = getattr(token, 'value', 0)
    if value >> 24 != 10: return None
    row = pe.net.mdtables.MemberRef.rows[(value & 0xffffff) - 1]
    owner = row.Class.row
    return (str(getattr(owner, 'TypeNamespace', '')), str(getattr(owner, 'TypeName', '')), str(row.Name))


def main(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for block in iter(lambda: f.read(1048576), b''): h.update(block)
    assert h.hexdigest() == EXPECTED, 'ZIP does not match the release checksum'
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
        names = {s[len(ROOT):] for s in z.namelist() if s.startswith(ROOT) and not s.endswith('/')}
        assert len(names) == 1753
        def data(p): return z.read(ROOT + p)
        def rows(p): return read_rows(data('ModExcel/' + p))
        def one(p):
            x = rows(p)
            assert len(x) == 1, p
            return x[0]
        cache = json.loads(decrypt(data('ModExportData.cache')))
        assert cache['projectData']['name'] == '立绘整合'
        assert cache['projectData']['soleID'] == 'Yc6DCu' and cache['modNamespace'] == 'MOD_wD3QSa'
        ly = 'patch_[无名]菱幽器灵/'
        dl = 'patch_无名的器灵/'
        assert str(one(ly + 'ArtifactSprite.json')['id']) == '99611701'
        assert len(rows(ly + 'ArtifactSpriteTalent.json')) == 53
        assert str(one(dl + 'ArtifactSprite.json')['id']) == '99600701'
        assert len(rows(dl + 'ArtifactSpriteTalent.json')) == 53
        for p in ('patch_[无名]菱幽妖塔/DramaDialogue.json', 'patch_[无名]菱幽副本/DungeonBase.json',
                  'patch_[无名]菱幽跟随/BattleUnitBase.json', dl + 'ArtifactSpriteDialogue.json'):
            assert rows(p), p
        dresses = {str(r['id']): r for r in rows('RoleDress.json')}
        assert dresses['119500125']['flag'] == 'xzb3' and dresses['119500125']['dressID'] == '11950125'
        assert dresses['851520585']['flag'] == 'yandi' and dresses['851520585']['gamerFlag'] == 'zhiwuxie'
        npc = one('ModNpcAddWorld.json')
        assert (npc['name1'], npc['name2'], npc['dressWoman']) == ('温', '清璇', '119500125')
        assert str(one('AppellationTitle.json')['id']) == '119501'
        for n in ('xzb3', 'yandi', 'zhiwuxie'):
            assert 'ModAssets/SpriteAtlas/CreatePlayerCommon/' + n + '.png' in names
        dialogues = rows('patch_酒馆抽妹妹/DramaDialogue.json')
        for n in (80112223, 80112225, 80112226):
            repeated = [r for r in dialogues if str(r['id']) == str(n)]
            assert len(repeated) == 2 and repeated[0] == repeated[1]
        xy = dnfile.dnPE(data=data('ModCode/dll/MOD_wD3QSa.dll'))
        rtf = dnfile.dnPE(data=data('ModCode/dll/RTF.dll'))
        xy_methods = type_methods(xy, 'MOD_wD3QSa.ModMain')
        for method in ('Init', 'Destroy'):
            calls = [target(xy, i.operand) for i in instructions(xy, xy_methods[method]) if i.opcode.name in ('call', 'callvirt')]
            assert ('RTF', 'ModMain', method) in calls, (method, calls)
        assert 'GetSprite' in type_methods(xy, '.Patch_SpriteAtlas_GetSprite')
        assert 'Prefix' in type_methods(rtf, 'RTF.AddFeaturePatch')
        cctor = type_methods(rtf, 'RTF.UILoginPatch')['.cctor']
        strings = [str(rtf.net.user_strings.get(i.operand.value & 0xffffff)) for i in instructions(rtf, cctor) if i.opcode.name == 'ldstr']
        assert 'Yc6DCu' in strings
        for number in (241, 242, 243):
            prefix = f'ModAssets/Fatury/Game/Portrait/Woman/Body/{number}/'
            for suffix in ('asset.yml', 'asset.yml.back.20210809141747', '_child/sprite/asset.yml', '_child/sprite/sprite.dat'):
                assert prefix + suffix in names
            assert f'ModAssets/Fatury/Game/PortraitDynamic/Woman/Body/{number}/Shenti-1.dat' in names
        assert 'ModCode/dll/MOD_PIDICi.dll' not in names
        print('OK: ZIP checksum/CRC; 1753 files; role, talent, dialogue and dress data; two DLL entrypoints; 15 selected milk resources.')
        print('Static inspection only; no game execution or compatibility test.')


if __name__ == '__main__':
    if len(sys.argv) != 2: raise SystemExit(__doc__)
    main(Path(sys.argv[1]))
