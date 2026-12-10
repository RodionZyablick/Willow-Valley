"""Independent developer-side verifier of the portable ZIP format, no dependencies.
Usage: python Release/verify_portable.py path/to/portable.zip --version 0.6.6-alpha
This validates bytes and metadata, not authenticity, the EXE or the simulation.
"""
import argparse
import hashlib
import json
import re
import stat
from zipfile import ZipFile, BadZipFile

MANIFEST = 'package-manifest.json'
REQUIRED = {'WillowValley.exe', 'WillowValley.pck', 'build-info.json'}


def safe_name(name):
    return (isinstance(name, str) and bool(name) and
            not re.search(r'[\\:<>"|?*\x00-\x1f]', name) and
            all(part and part not in ('.', '..') and not part.endswith(('.', ' '))
                for part in name.split('/')))


def verify_zip(path, version=None):
    with ZipFile(path) as archive:
        files = {}
        seen = set()
        for item in archive.infolist():
            name = item.filename[:-1] if item.is_dir() else item.filename
            if not safe_name(name) or name.casefold() in seen or stat.S_ISLNK(item.external_attr >> 16):
                raise ValueError(f'Unsafe or duplicate ZIP entry: {name!r}')
            seen.add(name.casefold())
            if not item.is_dir():
                files[name] = item
        manifest = json.loads(archive.read(MANIFEST).decode('utf-8-sig'))
        if (manifest.get('schema') != 1 or manifest.get('algorithm') != 'SHA256'
            or not isinstance(manifest.get('version'), str) or not manifest['version'].strip()
            or (version and manifest['version'] != version)):
            raise ValueError('Unsupported manifest or wrong version')
        listed = set()
        folded = set()
        for entry in manifest['files']:
            name = entry['path']
            if (not safe_name(name) or name.casefold() == MANIFEST.casefold()
                or name.casefold() in folded or name not in files):
                raise ValueError(f'Unsafe, duplicate or missing manifest entry: {name!r}')
            listed.add(name)
            folded.add(name.casefold())
            if type(entry['bytes']) is not int or entry['bytes'] != files[name].file_size or not re.fullmatch('[a-f0-9]{64}', entry['sha256']):
                raise ValueError(f'Invalid size or hash: {name}')
            digest = hashlib.sha256()
            with archive.open(files[name]) as stream:
                for chunk in iter(lambda: stream.read(1 << 20), b''):
                    digest.update(chunk)
            if digest.hexdigest() != entry['sha256']:
                raise ValueError(f'Hash mismatch: {name}')
        if listed != files.keys() - {MANIFEST} or not REQUIRED <= listed:
            raise ValueError('Unexpected or missing package files')
        info = json.loads(archive.read('build-info.json').decode('utf-8-sig'))
        if (info.get('version') != manifest['version'] or info.get('platform') != 'windows-x64'
            or info.get('coreTests') != 'passed' or info.get('exportSmoke') != 'passed'):
            raise ValueError('Invalid build metadata')
        return len(listed)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('zip')
    parser.add_argument('--version')
    args = parser.parse_args()
    try:
        count = verify_zip(args.zip, args.version)
        print(f'PACKAGE_OK files={count} (integrity only)')
    except (ValueError, OSError, KeyError, TypeError, BadZipFile) as exc:
        parser.exit(1, f'PACKAGE_FAILED: {exc}\n')
