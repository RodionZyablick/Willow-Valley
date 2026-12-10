"""Synthetic fixture tests only. No actual game or installer is executed."""
import hashlib
import json
import struct
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile
from verify_release import CHECKS, verify_release

VERSION = '0.6.6-alpha'
PREFIX = f'WillowValley-{VERSION}-Windows-x64-'


def header_fixture(machine=0x8664):
    # Non-executable dummy bytes with a structurally plausible header.
    b = bytearray(1024)
    b[:2] = b'MZ'
    struct.pack_into('<I', b, 60, 128)
    b[128:132] = b'PE\0\0'
    size = 240 if machine == 0x8664 else 224
    struct.pack_into('<HHIIIHH', b, 132, machine, 1, 0, 0, 0, size, 2)
    struct.pack_into('<H', b, 152, 0x20B if machine == 0x8664 else 0x10B)
    struct.pack_into('<II', b, 152 + size + 16, 512, 512)
    return bytes(b)


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.setup = self.root / (PREFIX + 'Setup.exe')
        self.portable = self.root / (PREFIX + 'portable.zip')
        self.setup.write_bytes(header_fixture(0x14C))
        self.payload = {
            'WillowValley.exe': header_fixture(),
            'WillowValley.pck': b'GDPCfixture',
            'data_WillowValley_windows_x86_64/WillowValley.dll': b'fixture-dll',
            'build-info.json': json.dumps(dict(version=VERSION, platform='windows-x64', coreTests='passed', exportSmoke='passed')).encode(),
        }
        self.report = dict(schema=1, version=VERSION, platform='windows-x64', status='automated-release-candidate', checks={key:'passed' for key in CHECKS})
        self.write_portable()
        self.write_report()

    def tearDown(self):
        self.temp.cleanup()

    def write_portable(self):
        manifest = dict(schema=1, version=VERSION, algorithm='SHA256', files=[dict(path=n, bytes=len(d), sha256=hashlib.sha256(d).hexdigest()) for n,d in self.payload.items()])
        with ZipFile(self.portable, 'w') as z:
            for n,d in self.payload.items():
                z.writestr(n,d)
            z.writestr('package-manifest.json',json.dumps(manifest))

    def write_report(self):
        self.report['files'] = [dict(name=f.name, bytes=f.stat().st_size, sha256=hashlib.sha256(f.read_bytes()).hexdigest()) for f in (self.setup,self.portable)]
        (self.root/'release-result.json').write_text(json.dumps(self.report),encoding='utf-8-sig')
        (self.root/'SHA256SUMS.txt').write_text(''.join(f"{e['sha256']}  {e['name']}\n" for e in self.report['files']),encoding='ascii')

    def reject(self):
        with self.assertRaises((ValueError, KeyError, OSError)):
            verify_release(self.root, VERSION)

    def test_valid_fixture(self):
        self.assertEqual(verify_release(self.root, VERSION),4)

    def test_untested_install(self):
        self.report['checks']['installedSmoke']='failed'
        self.write_report()
        self.reject()

    def test_missing_setup(self):
        self.setup.unlink()
        self.reject()

    def test_changed_setup(self):
        self.setup.write_bytes(b'x'*1024)
        self.reject()

    def test_non_pe_with_new_hash(self):
        self.setup.write_bytes(b'x'*1024)
        self.write_report()
        self.reject()

    def test_truncated_setup_with_new_hash(self):
        self.setup.write_bytes(header_fixture(0x14C)[:500])
        self.write_report()
        self.reject()

    def test_wrong_game_architecture(self):
        self.payload['WillowValley.exe']=header_fixture(0x14C)
        self.write_portable();self.write_report();self.reject()

    def test_wrong_pck(self):
        self.payload['WillowValley.pck']=b'bad'
        self.write_portable();self.write_report();self.reject()

    def test_missing_managed_dll(self):
        del self.payload['data_WillowValley_windows_x86_64/WillowValley.dll']
        self.write_portable();self.write_report();self.reject()

    def test_extra_output(self):
        (self.root/'old-build.exe').write_bytes(b'old')
        self.reject()

    def test_wrong_checksums(self):
        (self.root/'SHA256SUMS.txt').write_text('bad\n')
        self.reject()


if __name__=='__main__':
    unittest.main(verbosity=2)
