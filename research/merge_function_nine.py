#!/usr/bin/env python3
"""Build the nine-mod 功能整合 ZIP from the pinned six-mod release plus three sources.

Inputs are read-only. The six-mod base is retrieved from Git history so this
script remains reproducible after the published ZIP is replaced. Requires
Pillow and the repo's cache/ZIP helper modules. The host DLL is patched
separately with merge_function_entry_nine.csproj.
"""
import collections
import copy
import hashlib
import io
import json
import re
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path, PurePosixPath

from PIL import Image

from cache_crypto import decrypt, encrypt, HEADER
from merge_six import cache_of, digest, entries

ROOT = Path(__file__).resolve().parent.parent
NAME = '【功能】功能整合'
BASE_COMMIT = 'b4ee0e07f10967e225b84c33f8fa71e1cc1a7eaa'
BASE_RELPATH = 'merged-mod/功能整合/function-collection.zip'
BASE_SHA256 = 'd9e5758046e96d0a5ea609a0cdd4f03900723410a5ca54b86859b08a99fbd390'
EVENT_PATH = 'ModExcel/FortuitousEvent.json'
SOURCES = [
    ('【功能】sigma-成长型功法体系', 'acb737d894e756ddaa3cee1d36f3e5d81c800fd27bbb343fd90035d781d99148', 'MOD_nOeGHb', 'nOeGHb'),
    ('【功能】sigma-道法神通', 'efc934287c105632e1ee433e98d4ce08e677b6df401f12885714b2964a0e05b6', 'MOD_V8F5sl', 'V8F5sl'),
    ('【功能】更真实的NPC称呼', '73e687457138cbc1c4e098f9dd5ffa08748f90a354fe842ab38a53d3fb26f673', 'MOD_7NHPzN', '7NHPzN'),
]
PATCHED_HOST = ROOT / 'research/compat/function9/MOD_Addk05.dll'
PATCHED_HOST_SHA256 = '8c22d165a6d49f8c4081fdb42f6bfd1cac2f6bbd8b3678222c7343c1503e84be'
EXPECTED_BASE_DUPLICATES = {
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
    '6. 【功能】熄灭-告别传统八荒\n'
    '7. 【功能】sigma-成长型功法体系\n'
    '8. 【功能】sigma-道法神通\n'
    '9. 【功能】更真实的NPC称呼'
)
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / 'build' / 'function-collection-nine.zip'


def strip_json_comments(text):
    """Remove // comments only outside quoted strings; preserve line breaks."""
    out = []
    i = 0
    in_string = False
    escaped = False
    while i < len(text):
        ch = text[i]
        if in_string:
            out.append(ch)
            if escaped:
                escaped = False
            elif ch == '\\':
                escaped = True
            elif ch == '"':
                in_string = False
            i += 1
            continue
        if ch == '"':
            in_string = True
            out.append(ch)
            i += 1
            continue
        if ch == '/' and i + 1 < len(text) and text[i + 1] == '/':
            i += 2
            while i < len(text) and text[i] not in '\r\n':
                i += 1
            continue
        out.append(ch)
        i += 1
    return ''.join(out)


def remove_trailing_commas(text):
    """Remove a trailing comma before ] or } without touching string values."""
    out = []
    i = 0
    in_string = False
    escaped = False
    while i < len(text):
        ch = text[i]
        if in_string:
            out.append(ch)
            if escaped:
                escaped = False
            elif ch == '\\':
                escaped = True
            elif ch == '"':
                in_string = False
            i += 1
            continue
        if ch == '"':
            in_string = True
            out.append(ch)
            i += 1
            continue
        if ch == ',':
            j = i + 1
            while j < len(text) and text[j].isspace():
                j += 1
            if j < len(text) and text[j] in '}]':
                i += 1
                continue
        out.append(ch)
        i += 1
    return ''.join(out)


def parse_table_plain(data):
    text = data.decode('utf-8-sig')
    text = remove_trailing_commas(strip_json_comments(text))
    try:
        rows = json.loads(text)
    except json.JSONDecodeError:
        # 熄灭's LocalText source has literal CR characters inside strings.
        rows = json.loads(text, strict=False)
    if not isinstance(rows, list):
        raise ValueError('ModExcel table is not a JSON array')
    return rows


def read_rows_permissive(data):
    if not data.startswith(HEADER):
        raise ValueError('Expected encrypted ModExcel JSON')
    return parse_table_plain(decrypt(data))


def locate_outer_array(text):
    """Return top-level array open/close and the last significant interior char."""
    i = 0
    depth = 0
    open_index = None
    last_significant = None
    in_string = False
    escaped = False
    while i < len(text):
        ch = text[i]
        if in_string:
            last_significant = i
            if escaped:
                escaped = False
            elif ch == '\\':
                escaped = True
            elif ch == '"':
                in_string = False
            i += 1
            continue
        if ch == '"':
            if depth:
                last_significant = i
            in_string = True
            i += 1
            continue
        if ch == '/' and i + 1 < len(text) and text[i + 1] == '/':
            i += 2
            while i < len(text) and text[i] not in '\r\n':
                i += 1
            continue
        if ch == '[':
            if depth == 0:
                open_index = i
                depth = 1
            else:
                depth += 1
                last_significant = i
            i += 1
            continue
        if ch == ']' and depth:
            if depth == 1:
                return open_index, i, last_significant
            depth -= 1
            last_significant = i
            i += 1
            continue
        if depth and not ch.isspace():
            last_significant = i
        i += 1
    raise ValueError('Could not locate the complete top-level JSON array')


def append_rows_preserving_existing(base_encrypted, additions):
    """Append rows while keeping the old decrypted table text byte-for-byte intact."""
    if not additions:
        return base_encrypted
    if not base_encrypted.startswith(HEADER):
        raise ValueError('Expected encrypted existing ModExcel table')
    base_plain = decrypt(base_encrypted)
    base_rows = parse_table_plain(base_plain)
    text = base_plain.decode('utf-8')  # retain any leading BOM and original control chars
    open_index, close_index, last_significant = locate_outer_array(text)
    if open_index is None or text[open_index] != '[':
        raise ValueError('Expected top-level ModExcel JSON array')

    encoded_rows = ','.join(
        json.dumps(row, ensure_ascii=False, separators=(',', ':')) for row in additions
    )
    if last_significant is None:
        insert_at = open_index + 1
        separator = ''
    else:
        insert_at = last_significant + 1
        separator = '' if text[last_significant] == ',' else ','
    merged_text = text[:insert_at] + separator + encoded_rows + text[insert_at:]
    merged = encrypt(merged_text.encode('utf-8'))
    if read_rows_permissive(merged) != base_rows + additions:
        raise ValueError('Appended ModExcel rows did not round-trip')
    if not (open_index < insert_at <= close_index):
        raise ValueError('Internal append position error')
    return merged


def table_rows(archive, mapping, cache):
    groups = collections.defaultdict(list)
    for table, rows in cache.get('items', {}).items():
        groups[table].extend(('ModExportData.cache', row) for row in rows)
    for rel, info in mapping.items():
        if rel.startswith('ModExcel/') and rel.endswith('.json'):
            rows = read_rows_permissive(archive.read(info))
            groups[PurePosixPath(rel).name[:-5]].extend((rel, row) for row in rows)
    return groups


def id_or_key_collisions(groups):
    found = set()
    for i in range(len(groups)):
        for j in range(i + 1, len(groups)):
            left, right = groups[i], groups[j]
            for table in set(left) & set(right):
                for field in ('id', 'key'):
                    indexed = {
                        str(row[field]) for _, row in left[table]
                        if row.get(field) not in (None, '', '0', 0)
                    }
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


def source_path(name):
    return ROOT / 'reference-mods' / name / (name + '.zip')


def load_historical_base(temp_dir):
    path = Path(temp_dir) / 'function-collection-six-mod-base.zip'
    with path.open('wb') as output:
        subprocess.run(
            ['git', 'show', BASE_COMMIT + ':' + BASE_RELPATH],
            cwd=ROOT, stdout=output, check=True,
        )
    if digest(path) != BASE_SHA256:
        raise ValueError('Historical six-mod ZIP checksum mismatch')
    archive = zipfile.ZipFile(path)
    if archive.testzip() is not None:
        archive.close()
        raise ValueError('Historical six-mod ZIP CRC mismatch')
    mapping = entries(archive, NAME)
    cache = cache_of(archive, mapping)
    if cache.get('modNamespace') != 'MOD_Addk05' or cache.get('projectData', {}).get('soleID') != 'Addk05':
        archive.close()
        raise ValueError('Unexpected historical six-mod entrypoint')
    if cache.get('projectData', {}).get('desc') is None or len(mapping) != 63:
        archive.close()
        raise ValueError('Unexpected historical six-mod package metadata/files')
    return archive, mapping, cache


def decode_image(data):
    decoded = decrypt(data) if data.startswith(HEADER) else data
    return Image.open(io.BytesIO(decoded)).convert('RGB')


def render_preview(existing_preview, new_previews):
    """Keep the existing six tiles; append three source previews in a 3x3 layout."""
    base = decode_image(existing_preview)
    if base.size != (1920, 720):
        raise ValueError('Unexpected six-mod preview dimensions: ' + repr(base.size))
    cell_w, cell_h = 640, 360
    tiles = [
        base.crop((col * cell_w, row * cell_h, (col + 1) * cell_w, (row + 1) * cell_h))
        for row in range(2) for col in range(3)
    ]
    for raw in new_previews:
        image = decode_image(raw)
        image.thumbnail((cell_w, cell_h), Image.Resampling.LANCZOS)
        tile = Image.new('RGB', (cell_w, cell_h), (24, 24, 24))
        tile.paste(image, ((cell_w - image.width) // 2, (cell_h - image.height) // 2))
        tiles.append(tile)
    canvas = Image.new('RGB', (cell_w * 3, cell_h * 3), (24, 24, 24))
    for index, tile in enumerate(tiles):
        canvas.paste(tile, ((index % 3) * cell_w, (index // 3) * cell_h))
    output = io.BytesIO()
    canvas.save(output, format='PNG', optimize=True)
    return encrypt(output.getvalue())


def canonical_row(row):
    return json.dumps(row, ensure_ascii=False, sort_keys=True, separators=(',', ':'))


def main():
    if OUT.exists():
        raise FileExistsError('Refusing to overwrite output ' + str(OUT))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    partial = OUT.with_name(OUT.name + '.partial')
    if partial.exists():
        raise FileExistsError('Refusing to overwrite partial output ' + str(partial))

    archives = []
    try:
        with tempfile.TemporaryDirectory(prefix='function-nine-') as temp_dir:
            base_archive, base_mapping, base_cache = load_historical_base(temp_dir)
            archives.append(base_archive)
            mappings = [base_mapping]
            caches = [base_cache]
            groups = [table_rows(base_archive, base_mapping, base_cache)]

            for name, expected_hash, namespace, sole_id in SOURCES:
                path = source_path(name)
                if not path.is_file() or digest(path) != expected_hash:
                    raise ValueError('Missing or unexpected source archive: ' + str(path))
                archive = zipfile.ZipFile(path)
                archives.append(archive)
                if archive.testzip() is not None:
                    raise ValueError('Source ZIP CRC mismatch: ' + name)
                mapping = entries(archive, name)
                cache = cache_of(archive, mapping)
                pd = cache.get('projectData', {})
                if pd.get('soleID') != sole_id or cache.get('modNamespace') != namespace:
                    raise ValueError('Unexpected source cache identity: ' + name)
                if 'ModCode/dll/' + namespace + '.dll' not in mapping:
                    raise ValueError('Source entrypoint DLL is missing: ' + name)
                mappings.append(mapping)
                caches.append(cache)
                groups.append(table_rows(archive, mapping, cache))

            base_dups = duplicate_signature([groups[0]])
            if base_dups != EXPECTED_BASE_DUPLICATES:
                raise ValueError('Unexpected pre-existing six-mod duplicate IDs/keys: ' + repr(base_dups))
            for index, group in enumerate(groups[1:], start=1):
                source_dups = duplicate_signature([group])
                if source_dups:
                    raise ValueError('Unexpected duplicate IDs/keys within new source %d: %r' % (index, source_dups))
            collisions = id_or_key_collisions(groups)
            if collisions:
                raise ValueError('Unexpected cross-source ID/key collisions: ' + repr(sorted(collisions)))

            # Assert no identical rows are being re-added under the same table
            # name. (The prior six-mod FortuitousEvent decision is already
            # encoded in its pinned base ZIP and remains unchanged.)
            for i in range(len(groups)):
                for j in range(i + 1, len(groups)):
                    for table in set(groups[i]) & set(groups[j]):
                        old_rows = {canonical_row(row) for _, row in groups[i][table]}
                        duplicates = [row for _, row in groups[j][table] if canonical_row(row) in old_rows]
                        if duplicates:
                            raise ValueError('Exact cross-source duplicate rows in %s: %d' % (table, len(duplicates)))

            # Build one merged cache, appending each new source's cache rows.
            merged_cache = copy.deepcopy(base_cache)
            expected_items = copy.deepcopy(base_cache['items'])
            for source_cache in caches[1:]:
                for table, rows in source_cache.get('items', {}).items():
                    expected_items.setdefault(table, []).extend(copy.deepcopy(rows))
            merged_cache['items'] = copy.deepcopy(expected_items)

            pd = merged_cache['projectData']
            pd['name'] = NAME
            authors = []
            for source_cache in caches:
                for author in str(source_cache.get('projectData', {}).get('author', '')).split(' / '):
                    if author and author not in authors:
                        authors.append(author)
            pd['author'] = ' / '.join(authors)
            pd['ver'] = 'v1.2.0 九模整合版'
            pd['desc'] = DESC
            pd['curUpdateDesc'] = (
                '扩展为九模整合；保留六模版既有的24条奇遇冲突选择，'
                '追加道法神通的5条独有奇遇。'
            )
            for source_cache in caches[1:]:
                for tag in source_cache.get('projectData', {}).get('tags', []):
                    if tag not in pd.setdefault('tags', []):
                        pd['tags'].append(tag)

            paths = set().union(*(set(mapping) for mapping in mappings))
            merged_tables = {}
            first_payload = {}
            for rel in sorted(paths):
                contributors = [(i, archive, mapping[rel])
                                for i, (archive, mapping) in enumerate(zip(archives, mappings))
                                if rel in mapping]
                if rel in ('ModExportData.cache', 'ModProjectPreview.png'):
                    continue
                payloads = [(i, archive.read(info)) for i, archive, info in contributors]
                first_payload[rel] = payloads[0][1]
                if len(payloads) == 1:
                    continue
                if rel.startswith('ModExcel/') and rel.endswith('.json'):
                    merged = payloads[0][1]
                    expected_rows = read_rows_permissive(merged)
                    for _, payload in payloads[1:]:
                        added_rows = read_rows_permissive(payload)
                        expected_rows.extend(added_rows)
                        merged = append_rows_preserving_existing(merged, added_rows)
                    if read_rows_permissive(merged) != expected_rows:
                        raise ValueError('Merged ModExcel row sequence mismatch: ' + rel)
                    merged_tables[rel] = merged
                    continue
                if rel == 'ModAssets/这个目录下的所有文件都会被一起导出（打开查看说明）.txt':
                    normalize_eol = lambda data: data.replace(b'\r\n', b'\n').replace(b'\r', b'\n')
                    if any(normalize_eol(data) != normalize_eol(payloads[0][1]) for _, data in payloads[1:]):
                        raise ValueError('Unexpected differing ModAssets instruction file: ' + rel)
                    continue
                if any(data != payloads[0][1] for _, data in payloads[1:]):
                    raise ValueError('Unexpected non-table path collision: ' + rel)

            # Replace the patched host with a lifecycle wrapper that starts and
            # stops each new source module. Its source DLLs remain byte-identical.
            if not PATCHED_HOST.is_file() or digest(PATCHED_HOST) != PATCHED_HOST_SHA256:
                raise ValueError('Missing or unexpected nine-mod host DLL: ' + str(PATCHED_HOST))
            if 'ModCode/dll/MOD_Addk05.dll' not in paths:
                raise ValueError('Combined host DLL path is missing')

            base_events = read_rows_permissive(base_archive.read(base_mapping[EVENT_PATH]))
            if len(base_events) != 60 or len({str(row.get('id')) for row in base_events}) != 60:
                raise ValueError('Unexpected FortuitousEvent rows in the pinned six-mod package')
            new_event_rows = []
            for i, mapping in enumerate(mappings[1:], start=1):
                if EVENT_PATH in mapping:
                    new_event_rows.extend(read_rows_permissive(archives[i].read(mapping[EVENT_PATH])))
            if len(new_event_rows) != 5:
                raise ValueError('Expected five new DaoFa FortuitousEvent rows')
            event_bytes = merged_tables.get(EVENT_PATH)
            if event_bytes is None:
                raise ValueError('FortuitousEvent table was not merged')
            expected_events = base_events + new_event_rows
            if read_rows_permissive(event_bytes) != expected_events:
                raise ValueError('New event rows changed the pinned six-mod event sequence')
            event_ids = [str(row.get('id')) for row in expected_events]
            if len(expected_events) != 65 or len(set(event_ids)) != 65:
                raise ValueError('Expected 65 unique FortuitousEvent file rows after merge')

            special = {
                'ModExportData.cache': encrypt(json.dumps(merged_cache, ensure_ascii=False, separators=(',', ':')).encode('utf-8')),
                'ModProjectPreview.png': render_preview(
                    base_archive.read(base_mapping['ModProjectPreview.png']),
                    [archives[i].read(mappings[i]['ModProjectPreview.png']) for i in range(1, 4)],
                ),
                'ModCode/dll/MOD_Addk05.dll': PATCHED_HOST.read_bytes(),
                **merged_tables,
            }

            with zipfile.ZipFile(partial, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as output:
                for rel in sorted(paths):
                    if rel in special:
                        data = special[rel]
                    else:
                        data = first_payload.get(rel)
                        if data is None:
                            source_index = next(i for i, mapping in enumerate(mappings) if rel in mapping)
                            data = archives[source_index].read(mappings[source_index][rel])
                    info = zipfile.ZipInfo(NAME + '/' + rel, date_time=(1980, 1, 1, 0, 0, 0))
                    info.compress_type = zipfile.ZIP_DEFLATED
                    info.create_system = 3
                    info.external_attr = (0o100644 & 0xFFFF) << 16
                    output.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)

            with zipfile.ZipFile(partial) as check:
                if check.testzip() is not None:
                    raise ValueError('Output ZIP CRC check failed')
                got = entries(check, NAME)
                if set(got) != paths:
                    raise ValueError('Output file set differs from the source union')
                for rel in paths:
                    actual = check.read(got[rel])
                    if rel in special:
                        expected = special[rel]
                    else:
                        expected = first_payload.get(rel)
                        if expected is None:
                            source_index = next(i for i, mapping in enumerate(mappings) if rel in mapping)
                            expected = archives[source_index].read(mappings[source_index][rel])
                    if actual != expected:
                        raise ValueError('Output file verification failed: ' + rel)

                output_cache = cache_of(check, got)
                if output_cache.get('modNamespace') != 'MOD_Addk05':
                    raise ValueError('Wrong output entrypoint namespace')
                if output_cache.get('projectData', {}).get('soleID') != 'Addk05':
                    raise ValueError('Wrong output soleID')
                if output_cache['projectData'].get('desc') != DESC:
                    raise ValueError('Cache description does not enumerate all nine mods')
                if output_cache.get('items') != expected_items:
                    raise ValueError('Merged cache item rows do not match all source caches')

                required_dlls = [
                    'ModCode/dll/MOD_Addk05.dll', 'ModCode/dll/MOD_TaiYangQiu.dll',
                    'ModCode/dll/MOD_a2OmCa.dll', 'ModCode/dll/MOD_hdUSic.dll',
                    'ModCode/dll/MOD_t9Gylm.dll', 'ModCode/dll/MOD_nOeGHb.dll',
                    'ModCode/dll/MOD_V8F5sl.dll', 'ModCode/dll/MOD_7NHPzN.dll',
                ]
                if not all(rel in got for rel in required_dlls):
                    raise ValueError('One or more required code DLLs are missing')
                for i, (_, _, namespace, _) in enumerate(SOURCES, start=1):
                    rel = 'ModCode/dll/' + namespace + '.dll'
                    source_bytes = archives[i].read(mappings[i][rel])
                    if check.read(got[rel]) != source_bytes:
                        raise ValueError('New source DLL was not preserved: ' + rel)

                output_events = read_rows_permissive(check.read(got[EVENT_PATH]))
                if output_events != expected_events:
                    raise ValueError('Output FortuitousEvent data differs from the reviewed sequence')
                output_groups = table_rows(check, got, output_cache)
                if duplicate_signature([output_groups]) != EXPECTED_BASE_DUPLICATES:
                    raise ValueError('Unexpected duplicate IDs/keys after merge')
                if len(output_groups.get('FortuitousEvent', [])) != 66:
                    raise ValueError('Expected 65 event file rows plus the existing cache event row')

            partial.replace(OUT)
            print('Output:', OUT)
            print('Base:', BASE_COMMIT + ':' + BASE_RELPATH, '| new source archives:', len(SOURCES))
            print('Files:', len(paths), '| bytes:', OUT.stat().st_size)
            print('FortuitousEvent.json rows:', len(expected_events), '| added DaoFa rows:', len(new_event_rows))
            print('Preserved pre-existing RoleTrains duplicate IDs/keys:', len(EXPECTED_BASE_DUPLICATES))
            print('SHA-256:', digest(OUT))
    finally:
        if partial.exists():
            partial.unlink()
        for archive in archives:
            archive.close()


if __name__ == '__main__':
    main()
