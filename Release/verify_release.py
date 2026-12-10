"""Byte-level release check; does NOT replace Windows runtime or signature verification."""
import argparse
import hashlib
import json
import re
import struct
from pathlib import Path
from zipfile import ZipFile, BadZipFile
from verify_portable import verify_zip

CHECKS = {'coreTests', 'csharpBuild', 'exportSmoke', 'portableSmoke', 'installedSmoke', 'uninstall'}


def digest(path):
    with path.open('rb') as f:
        h = hashlib.sha256()
        for b in iter(lambda: f.read(1024 * 1024), b''):
            h.update(b)
    return h.hexdigest()


def check_pe(stream, machines):
    # Read a bounded PE header instead of trusting the filename or magic alone.
    stream.seek(0)
    dos = stream.read(64)
    if len(dos) != 64 or dos[:2] != b'MZ':
        raise ValueError('Missing DOS executable header')
    offset = struct.unpack_from('<I', dos, 60)[0]
    if not 64 <= offset <= 1024 * 1024:
        raise ValueError('Invalid PE header offset')
    stream.seek(offset)
    header = stream.read(26)
    if len(header) != 26 or header[:4] != b'PE\0\0':
        raise ValueError('Missing PE signature')
    machine, sections = struct.unpack_from('<HH', header, 4)
    optional_size, characteristics, magic = struct.unpack_from('<HHH', header, 20)
    if (machine not in machines or not 1 <= sections <= 96 or optional_size < 96
            or not characteristics & 2 or characteristics & 0x2000
            or magic != (0x20B if machine == 0x8664 else 0x10B)):
        raise ValueError('Unexpected PE machine or executable type')
    stream.seek(0, 2)
    total = stream.tell()
    table = offset + 24 + optional_size
    if table + sections * 40 > total:
        raise ValueError('Truncated PE optional header or section table')
    stream.seek(table)
    for _ in range(sections):
        section = stream.read(40)
        raw_size, raw_offset = struct.unpack_from('<II', section, 16)
        if raw_size and (raw_offset < table + sections * 40 or raw_offset + raw_size > total):
            raise ValueError('PE section lies outside executable')
    return machine


def verify_release(root, version):
    root = Path(root)
    report = json.loads((root / 'release-result.json').read_text(encoding='utf-8-sig'))
    if (report.get('schema') != 1 or report.get('version') != version
            or report.get('platform') != 'windows-x64'
            or report.get('status') != 'automated-release-candidate'
            or report.get('checks') != {key: 'passed' for key in CHECKS}):
        raise ValueError('Missing or unsuccessful required release checks')
    if not re.fullmatch(r'[0-9A-Za-z][0-9A-Za-z.-]{0,63}', version):
        raise ValueError('Unsafe version')
    prefix = f'WillowValley-{version}-Windows-x64-'
    setup_name = prefix + 'Setup.exe'
    portable_name = prefix + 'portable.zip'
    expected = {setup_name, portable_name}
    actual = {p.name for p in root.iterdir()}
    if actual != expected | {'release-result.json', 'SHA256SUMS.txt'}:
        raise ValueError('Unexpected or missing release output')
    records = {}
    for entry in report['files']:
        name = entry['name']
        if name in records or name not in expected:
            raise ValueError('Unexpected or duplicate release entry')
        p = root / name
        if p.is_symlink() or not p.is_file() or type(entry['bytes']) is not int or entry['bytes'] != p.stat().st_size:
            raise ValueError('File missing or size mismatch: ' + name)
        h = digest(p)
        if entry['sha256'] != h:
            raise ValueError('SHA256 mismatch: ' + name)
        records[name] = h
    if set(records) != expected:
        raise ValueError('Missing release entry')
    lines = (root / 'SHA256SUMS.txt').read_text(encoding='ascii').splitlines()
    if sorted(lines) != sorted(f'{h}  {name}' for name, h in records.items()):
        raise ValueError('SHA256SUMS differs from verified artifacts')
    # Inno Setup's own installer can be x86 while installing an x64 game.
    with (root / setup_name).open('rb') as f:
        check_pe(f, {0x14C, 0x8664})
    count = verify_zip(root / portable_name, version)
    with ZipFile(root / portable_name) as archive:
        with archive.open('WillowValley.exe') as game:
            check_pe(game, {0x8664})
        with archive.open('WillowValley.pck') as pack:
            if pack.read(4) != b'GDPC':
                raise ValueError('Invalid Godot resource pack')
        # A managed payload must be present; an empty placeholder EXE is insufficient.
        names = archive.namelist()
        if not any(n.rsplit('/', 1)[-1].lower() == 'willowvalley.dll' for n in names):
            raise ValueError('Missing managed WillowValley.dll')
    return count


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('directory')
    p.add_argument('--version', required=True)
    a = p.parse_args()
    try:
        print(f'RELEASE_BYTES_OK portable_files={verify_release(a.directory, a.version)}')
    except (ValueError, OSError, KeyError, TypeError, BadZipFile, struct.error) as e:
        p.exit(1, f'RELEASE_FAILED: {e}\n')
