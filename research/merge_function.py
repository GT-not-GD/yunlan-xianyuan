#!/usr/bin/env python3
"""Build the six-mod 功能整合 ZIP.

Inputs: the six original archives under reference-mods and the checked-in IL
compatibility DLLs. The selected conflict policy keeps 大妖兽随时打's version of
24 colliding FortuitousEvent rows and adds 熄灭's non-colliding rows. Original
sources are read-only. Requires Pillow, UnityPy (via merge_six), and the repo's
cache/merge research modules.
"""
import collections
import copy
import io
import json
import re
import sys
import zipfile
from pathlib import Path

from PIL import Image

from cache_crypto import decrypt, encrypt, HEADER
import merge_six
from merge_six import cache_of, digest, entries, table_rows

ROOT = Path(__file__).resolve().parent.parent
NAME = '【功能】功能整合'
EVENT_PATH = 'ModExcel/FortuitousEvent.json'
SOURCE_SPECS = [
    ('【功能】Addk1k-大地图操作优化合集', 'd276b8fd6d5250c7763eb3d355690ae69ecdfa4e7dc7d13fce473f341252d3f3', 'MOD_Addk05', 'Addk05'),
    ('【功能】含羞草-小地图任意传送', '2755950f234067550ecb3ba2c9bf59e610da1f4dbb71ad3e34ef59d6dbd8913f', 'MOD_a2OmCa', 'a2OmCa'),
    ('【功能】含羞草-宗门自由存取灵石', '2a44dd871f6b64ca2d07d522cd4d564d08573abb4b5958bf95c45413ab7403db', 'MOD_hdUSic', 'hdUSic'),
    ('【功能】大妖兽随时打', 'eed553ce8bafbd0f63dd06373e144b8774cc7c2fade8bd707e5e6c23bc9bd8a9', 'MOD_t9Gylm', 't9Gylm'),
    ('【功能】太阳球-我是老板', '8cc6ebf3100b975f1ccd942a74363a0af03e26a0f51101636a544cc139adbc15', 'MOD_TaiYangQiu', 'TaiYangQiu'),
    ('【功能】熄灭-告别传统八荒', '2aa839aa13e12cb6aaef561c6a40fa55e22ca0653c06ef17be48d2b45930e7bc', None, 'lpSZ0A'),
]
PATCHED_FILES = {
    'ModCode/dll/MOD_Addk05.dll': (
        ROOT / 'research/compat/function6/MOD_Addk05.dll',
        '6c66613faf26af2811cc82157a5d653472b6f4246b135589588434833b14664c',
    ),
    'ModCode/dll/MOD_t9Gylm.dll': (
        ROOT / 'research/compat/function/MOD_t9Gylm.dll',
        'bbb1f6774e17a20347dbb02b8375bd7228c3613435516001597b07122b11de90',
    ),
}
EXPECTED_EVENT_COLLISIONS = {str(x) for x in (
    9001, 9002, 9003, 9004, 9005, 9006, 9007, 9008, 9009,
    9101, 9102, 9103, 9104, 9105,
    9501, 9502, 9503, 9504, 9505,
    9601, 9602, 9603, 9604, 9605,
)}
EXPECTED_SOURCE_DUPLICATES = {
    ('RoleTrains', 'id', '1'): 2,
    ('RoleTrains', 'id', '4'): 2,
    ('RoleTrains', 'id', '5'): 2,
    ('RoleTrains', 'key', 'expAddPara'): 2,
    ('RoleTrains', 'key', 'costDay'): 2,
    ('RoleTrains', 'key', 'trainsCD'): 2,
}
DESC = (
    '合并模组：\n'
    '1. 【功能】Addk1k-大地图操作优化合集\n'
    '2. 【功能】含羞草-小地图任意传送\n'
    '3. 【功能】含羞草-宗门自由存取灵石\n'
    '4. 【功能】大妖兽随时打\n'
    '5. 【功能】太阳球-我是老板\n'
    '6. 【功能】熄灭-告别传统八荒'
)
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / '功能整合六模.zip'


def read_rows_permissive(data):
    """Parse encrypted ModExcel, allowing the raw CR characters in 熄灭 LocalText."""
    if not data.startswith(HEADER):
        raise ValueError('Expected encrypted ModExcel JSON')
    text = decrypt(data).decode('utf-8-sig')
    text = re.sub(r'//[^\n\r]*', '', text)
    text = re.sub(r',(\s*[}\]])', r'\1', text)
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return json.loads(text, strict=False)


# merge_six.table_rows uses its module-global parser; make the known control-
# character fallback available there without changing the shared parser module.
merge_six.read_rows = read_rows_permissive


def id_or_key_collisions(groups):
    found = set()
    for i in range(len(groups)):
        for j in range(i + 1, len(groups)):
            left, right = groups[i], groups[j]
            for table in set(left) & set(right):
                for field in ('id', 'key'):
                    indexed = {str(row[field]) for _, row in left[table]
                               if row.get(field) not in (None, '', '0', 0)}
                    for _, row in right[table]:
                        value = row.get(field)
                        if value not in (None, '', '0', 0) and str(value) in indexed:
                            found.add((i, j, table, field, str(value)))
    return found


def duplicate_signature(groups):
    rows_by_table = collections.defaultdict(list)
    for group in groups:
        for table, rows in group.items():
            rows_by_table[table].extend(rows)
    found = {}
    for table, rows in rows_by_table.items():
        for field in ('id', 'key'):
            counts = collections.Counter(
                str(row[field]) for _, row in rows
                if row.get(field) not in (None, '', '0', 0)
            )
            for value, count in counts.items():
                if count > 1:
                    found[(table, field, value)] = count
    return found


def source_internal_duplicate_signature(groups):
    found = {}
    for group in groups:
        for key, count in duplicate_signature([group]).items():
            if key in found:
                raise ValueError('Same duplicate key appears within multiple sources: ' + repr(key))
            found[key] = count
    return found


def expected_cross_collisions():
    return {(3, 5, 'FortuitousEvent', 'id', value) for value in EXPECTED_EVENT_COLLISIONS}


def verify_cross_conflicts(groups):
    actual = id_or_key_collisions(groups)
    expected = expected_cross_collisions()
    if actual != expected:
        raise ValueError('Unexpected cross-source ID/key collisions: missing=%r extra=%r' %
                         (sorted(expected - actual), sorted(actual - expected)))


def build_event_table(archives, mappings, groups):
    """Keep beast rows on the 24 conflicting IDs; append only 熄灭-only rows."""
    contributors = []
    for i, mapping in enumerate(mappings):
        if EVENT_PATH in mapping:
            contributors.append(i)
    if contributors != [3, 5]:
        raise ValueError('Unexpected FortuitousEvent file contributors: ' + repr(contributors))

    beast_rows = read_rows_permissive(archives[3].read(mappings[3][EVENT_PATH]))
    gone_rows = read_rows_permissive(archives[5].read(mappings[5][EVENT_PATH]))
    beast_ids = [str(row.get('id')) for row in beast_rows]
    gone_ids = [str(row.get('id')) for row in gone_rows]
    if len(beast_rows) != 34 or len(set(beast_ids)) != len(beast_ids):
        raise ValueError('Unexpected 大妖兽 FortuitousEvent row set')
    if len(gone_rows) != 50 or len(set(gone_ids)) != len(gone_ids):
        raise ValueError('Unexpected 熄灭 FortuitousEvent row set')
    collisions = set(beast_ids) & set(gone_ids)
    if collisions != EXPECTED_EVENT_COLLISIONS:
        raise ValueError('FortuitousEvent collision set changed: ' + repr(sorted(collisions)))

    # The selection is explicit and narrow: keep the user's chosen existing
    # rows, and preserve every 熄灭 event row whose ID is not in that set.
    gone_unique = [row for row in gone_rows if str(row.get('id')) not in collisions]
    if {str(row.get('id')) for row in gone_unique} != {str(x) for x in range(9401, 9427)}:
        raise ValueError('Unexpected 熄灭-only FortuitousEvent IDs')
    combined = beast_rows + gone_unique
    combined_ids = [str(row.get('id')) for row in combined]
    if len(gone_unique) != 26 or len(combined) != 60 or len(set(combined_ids)) != len(combined_ids):
        raise ValueError('Unexpected row count/duplicate after FortuitousEvent resolution')
    beast_by_id = {str(row['id']): row for row in beast_rows}
    combined_by_id = {str(row['id']): row for row in combined}
    if any(combined_by_id[value] != beast_by_id[value] for value in collisions):
        raise ValueError('Selected 大妖兽 FortuitousEvent row was not retained')

    # Remove the rejected duplicate rows from 熄灭's table contribution before
    # validating the merged set; its one cache-only event row remains untouched.
    filtered = copy.deepcopy(groups[5])
    filtered['FortuitousEvent'] = [
        (path, row) for path, row in filtered.get('FortuitousEvent', [])
        if not (path == EVENT_PATH and str(row.get('id')) in collisions)
    ]
    effective = list(groups)
    effective[5] = filtered
    if id_or_key_collisions(effective):
        raise ValueError('Cross-source collisions remain after the chosen event policy')

    payload = json.dumps(combined, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    return encrypt(payload), combined, len(gone_unique)


def render_preview(images):
    """Make a 3x2 preview from the six original mod previews."""
    cell_w, cell_h = 640, 360
    canvas = Image.new('RGB', (cell_w * 3, cell_h * 2), (24, 24, 24))
    for index, raw in enumerate(images):
        decoded = decrypt(raw) if raw.startswith(HEADER) else raw
        image = Image.open(io.BytesIO(decoded)).convert('RGB')
        image.thumbnail((cell_w, cell_h), Image.Resampling.LANCZOS)
        tile = Image.new('RGB', (cell_w, cell_h), (24, 24, 24))
        tile.paste(image, ((cell_w - image.width) // 2, (cell_h - image.height) // 2))
        canvas.paste(tile, ((index % 3) * cell_w, (index // 3) * cell_h))
    output = io.BytesIO()
    canvas.save(output, format='PNG', optimize=True)
    return encrypt(output.getvalue())


def source_path(name):
    return ROOT / 'reference-mods' / name / (name + '.zip')


def main():
    if OUT.exists():
        raise FileExistsError('Refusing to overwrite output ' + str(OUT))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    partial = OUT.with_name(OUT.name + '.partial')
    if partial.exists():
        raise FileExistsError('Refusing to overwrite partial output ' + str(partial))

    archives = []
    try:
        mappings, caches, groups = [], [], []
        for name, expected_hash, namespace, sole_id in SOURCE_SPECS:
            path = source_path(name)
            if digest(path) != expected_hash:
                raise ValueError('Source checksum mismatch: ' + str(path))
            archive = zipfile.ZipFile(path)
            archives.append(archive)
            if archive.testzip() is not None:
                raise ValueError('Source ZIP CRC mismatch: ' + name)
            mapping = entries(archive, name)
            cache = cache_of(archive, mapping)
            if cache.get('projectData', {}).get('soleID') != sole_id:
                raise ValueError('Unexpected soleID in ' + name)
            if cache.get('modNamespace') != namespace:
                raise ValueError('Unexpected namespace in ' + name)
            if namespace and 'ModCode/dll/' + namespace + '.dll' not in mapping:
                raise ValueError('Missing source entrypoint DLL in ' + name)
            mappings.append(mapping)
            caches.append(cache)
            groups.append(table_rows(archive, mapping, cache))

        # Fully enumerate every source-pair id/key collision. Only the 24
        # reviewed FortuitousEvent IDs between 大妖兽 and 熄灭 are permitted.
        verify_cross_conflicts(groups)
        expected_roles = EXPECTED_SOURCE_DUPLICATES
        source_dups = source_internal_duplicate_signature(groups)
        if source_dups != expected_roles:
            raise ValueError('Unexpected source-internal duplicate IDs/keys: ' + repr(source_dups))

        event_bytes, merged_events, added_event_count = build_event_table(archives, mappings, groups)

        # The cache starts from Addk1k as in the existing pack, then items from
        # the remaining five sources are appended in source order.
        cache = copy.deepcopy(caches[0])
        if cache['items']:
            raise ValueError('Unexpected non-empty base cache items')
        expected_items = {}
        for source_cache in caches:
            for table, rows in source_cache['items'].items():
                expected_items.setdefault(table, []).extend(copy.deepcopy(rows))
        cache['items'] = copy.deepcopy(expected_items)

        pd = cache['projectData']
        pd['name'] = NAME
        authors = []
        for source_cache in caches:
            for author in str(source_cache['projectData'].get('author', '')).split(' / '):
                if author and author not in authors:
                    authors.append(author)
        pd['author'] = ' / '.join(authors)
        pd['ver'] = 'v1.1.0 六模整合版'
        pd['desc'] = DESC
        pd['curUpdateDesc'] = (
            '扩展为六模组合；奇遇表保留大妖兽随时打的24条冲突行，'
            '追加熄灭的26条独有事件。'
        )
        for source_cache in caches[1:]:
            for tag in source_cache['projectData'].get('tags', []):
                if tag not in pd.setdefault('tags', []):
                    pd['tags'].append(tag)

        paths = set().union(*(set(mapping) for mapping in mappings))
        for rel in paths:
            matches = [(archive, mapping[rel]) for archive, mapping in zip(archives, mappings) if rel in mapping]
            if rel in ('ModExportData.cache', 'ModProjectPreview.png', EVENT_PATH):
                continue
            first_bytes = matches[0][0].read(matches[0][1])
            if any(archive.read(info) != first_bytes for archive, info in matches[1:]):
                raise ValueError('Conflicting non-special path: ' + rel)

        for rel, (path, expected_hash) in PATCHED_FILES.items():
            if digest(path) != expected_hash:
                raise ValueError('Unexpected patched DLL: ' + str(path))
            if rel not in paths:
                raise ValueError('Patched DLL path is absent from sources: ' + rel)

        special = {
            'ModExportData.cache': encrypt(json.dumps(cache, ensure_ascii=False, separators=(',', ':')).encode('utf-8')),
            'ModProjectPreview.png': render_preview([
                archive.read(mapping['ModProjectPreview.png']) for archive, mapping in zip(archives, mappings)
            ]),
            EVENT_PATH: event_bytes,
        }
        for rel, (path, _) in PATCHED_FILES.items():
            special[rel] = path.read_bytes()

        with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as output:
            for rel in sorted(paths):
                if rel in special:
                    data = special[rel]
                else:
                    source_index = next(i for i, mapping in enumerate(mappings) if rel in mapping)
                    data = archives[source_index].read(mappings[source_index][rel])
                output.writestr(NAME + '/' + rel, data)

        with zipfile.ZipFile(partial) as check:
            if check.testzip() is not None:
                raise ValueError('Output ZIP CRC check failed')
            got = entries(check, NAME)
            if set(got) != paths:
                raise ValueError('Output file set differs from source union')
            for rel in paths:
                if rel in special:
                    expected = special[rel]
                else:
                    source_index = next(i for i, mapping in enumerate(mappings) if rel in mapping)
                    expected = archives[source_index].read(mappings[source_index][rel])
                if check.read(got[rel]) != expected:
                    raise ValueError('Output file verification failed: ' + rel)

            output_cache = cache_of(check, got)
            if output_cache['modNamespace'] != 'MOD_Addk05':
                raise ValueError('Wrong output entrypoint namespace')
            if output_cache['projectData']['soleID'] != 'Addk05':
                raise ValueError('Wrong output soleID')
            if output_cache['projectData']['desc'] != DESC:
                raise ValueError('Cache description does not enumerate all six mods')
            if output_cache['items'] != expected_items:
                raise ValueError('Merged cache item rows do not match all six source caches')
            if not all(path in got for path in (
                'ModCode/dll/MOD_Addk05.dll', 'ModCode/dll/MOD_a2OmCa.dll',
                'ModCode/dll/MOD_hdUSic.dll', 'ModCode/dll/MOD_t9Gylm.dll',
                'ModCode/dll/MOD_TaiYangQiu.dll',
            )):
                raise ValueError('One or more required DLLs are missing')

            output_events = read_rows_permissive(check.read(got[EVENT_PATH]))
            output_ids = [str(row.get('id')) for row in output_events]
            if len(output_events) != 60 or len(set(output_ids)) != 60:
                raise ValueError('Output FortuitousEvent file has unexpected duplicates/count')
            all_output_rows = table_rows(check, got, output_cache)
            if len(all_output_rows.get('FortuitousEvent', [])) != 61:
                raise ValueError('Expected 60 file rows plus one cache row in FortuitousEvent')
            output_dups = duplicate_signature([all_output_rows])
            if output_dups != EXPECTED_SOURCE_DUPLICATES:
                raise ValueError('Unexpected output-internal duplicates: ' + repr(output_dups))

        partial.replace(OUT)
        print('Output:', OUT)
        print('Sources:', len(SOURCE_SPECS), '| files:', len(paths), '| bytes:', OUT.stat().st_size)
        print('FortuitousEvent.json rows:', len(merged_events),
              '| kept existing conflicts:', len(EXPECTED_EVENT_COLLISIONS),
              '| added 熄灭-only rows:', added_event_count)
        print('Known original 熄灭 RoleTrains duplicate IDs/keys preserved:', len(EXPECTED_SOURCE_DUPLICATES))
        print('SHA-256:', digest(OUT))
    finally:
        if partial.exists():
            partial.unlink()
        for archive in archives:
            archive.close()


if __name__ == '__main__':
    main()
