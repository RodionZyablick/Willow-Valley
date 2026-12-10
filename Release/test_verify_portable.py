"""Runnable integrity-format fixtures. No actual game executables are generated."""
import hashlib
import json
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile
from verify_portable import verify_zip, MANIFEST

VERSION = '0.6.6-alpha'


class PortableTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.path = Path(self.temp.name) / 'fixture.zip'
        self.payload = {
            'WillowValley.exe': b'fixture-exe',
            'WillowValley.pck': b'fixture-pck',
            'data_WillowValley_windows_x86_64/WillowValley.dll': b'fixture-dll',
            'build-info.json': json.dumps(dict(version=VERSION, platform='windows-x64', coreTests='passed', exportSmoke='passed')).encode(),
        }
        self.manifest = dict(schema=1, version=VERSION, algorithm='SHA256', files=[
            dict(path=name, bytes=len(data), sha256=hashlib.sha256(data).hexdigest())
            for name, data in self.payload.items()])

    def tearDown(self):
        self.temp.cleanup()

    def write_zip(self):
        with ZipFile(self.path, 'w') as z:
            for name, data in self.payload.items():
                z.writestr(name, data)
            z.writestr(MANIFEST, json.dumps(self.manifest).encode('utf-8-sig'))

    def reject(self):
        self.write_zip()
        with self.assertRaises((ValueError, KeyError)):
            verify_zip(self.path, VERSION)

    def test_valid(self):
        self.write_zip()
        self.assertEqual(verify_zip(self.path, VERSION), 4)

    def test_wrong_version(self):
        self.write_zip()
        with self.assertRaises(ValueError):
            verify_zip(self.path, '0.0.0')

    def test_same_size_corruption(self):
        self.payload['WillowValley.pck'] = b'changed-pck'
        self.reject()

    def test_missing_companion(self):
        del self.payload['data_WillowValley_windows_x86_64/WillowValley.dll']
        self.reject()

    def test_extra_file(self):
        self.payload['extra.dll'] = b'unexpected'
        self.reject()

    def test_case_collision(self):
        self.payload['WILLOWVALLEY.EXE'] = b'duplicate'
        self.reject()

    def test_path_traversal(self):
        self.manifest['files'][0]['path'] = '../outside.exe'
        self.reject()

    def test_duplicate_manifest_entry(self):
        self.manifest['files'].append(self.manifest['files'][0])
        self.reject()

    def test_missing_required_file_even_if_unlisted(self):
        del self.payload['WillowValley.pck']
        self.manifest['files'] = [e for e in self.manifest['files'] if e['path'] != 'WillowValley.pck']
        self.reject()

    def test_false_build_metadata(self):
        bad = b'{"version":"0.6.6-alpha","platform":"windows-x64","coreTests":"failed","exportSmoke":"passed"}'
        self.payload['build-info.json'] = bad
        entry = next(e for e in self.manifest['files'] if e['path'] == 'build-info.json')
        entry.update(bytes=len(bad), sha256=hashlib.sha256(bad).hexdigest())
        self.reject()


if __name__ == '__main__':
    unittest.main(verbosity=2)
