"""Publish verified Core tarballs only, retaining the previous archives and size audit."""
from pathlib import Path
import datetime
import hashlib
import json
import shutil
import struct
import tarfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DEST = Path('F:/Sam_HDD/Resources/Packages/Ads')
LABELS = ('AdsCaller-Android-v2.5-UPM', 'AdsCaller-Amazon-v2.5-UPM',
          'AdsCaller-CrossPromo-v2.5-UPM', 'AdsCaller-CrossPromo-2022-v2.1-UPM')


def contents(path):
    with tarfile.open(path) as archive:
        return {m.name: archive.extractfile(m).read() for m in archive if m.isfile()}


def refresh_bundles(backup, receipt):
    receipt['bundles'] = []
    for label in LABELS:
        folder = DEST / 'Tarballs' / label
        core = next(folder.glob('*core-*.tgz'))
        for bundle in folder.glob('*.zip'):
            temporary = bundle.with_suffix('.optimized.zip.tmp')
            with zipfile.ZipFile(bundle) as archive:
                entries = [(item, archive.read(item)) for item in archive.infolist()]
            matched = [item.filename for item, data in entries if Path(item.filename).name == core.name]
            if not matched:
                continue
            saved = backup / label / bundle.name
            saved.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(bundle, saved)
            with zipfile.ZipFile(temporary, 'w') as archive:
                for item, data in entries:
                    archive.writestr(item, core.read_bytes() if item.filename in matched else data)
            with zipfile.ZipFile(temporary) as archive:
                assert archive.testzip() is None
                for item, data in entries:
                    assert archive.read(item.filename) == (core.read_bytes() if item.filename in matched else data)
            temporary.replace(bundle)
            receipt['bundles'].append(dict(path=str(bundle), updatedMembers=matched))


def deploy():
    results = json.loads((ROOT / 'Validation/TarballExport/results.json').read_text())
    assert len(results) == len(LABELS) and all(r['passed'] for r in results)
    output = ROOT / 'Validation/CoreMediaOptimization' / datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    backup = DEST / 'Backups' / ('CoreMediaOptimization-' + output.name)
    staged = []
    for result, label in zip(results, LABELS):
        source = next((Path(result['output']) / 'full').glob('*core-*.tgz'))
        target = DEST / 'Tarballs' / label / source.name
        before, after = contents(target), contents(source)
        assert before.keys() == after.keys(), 'Core asset set must be preserved'
        changed = sorted(k for k in before if before[k] != after[k])
        allowed = {'package/Editor/Branding/AdsCaller.png', 'package/Editor/Branding/AdsCallerCrossPromo.png',
                   'package/CoreRelease.json', 'package/AdsCaller-UPM-Guide.md',
                   'package/Scripts/Editor/Distribution/AdsCallerUpmExport.cs'}
        assert set(changed) <= allowed, changed
        assert all(before[k] == after[k] for k in before if k.endswith('.meta')), 'Asset GUID/settings changed'
        for name in ('AdsCaller.png', 'AdsCallerCrossPromo.png'):
            assert struct.unpack('>II', after['package/Editor/Branding/' + name][16:24]) == (256, 256)
        assert source.stat().st_size < target.stat().st_size * 0.2, 'Expected at least 80% smaller Core'
        staged.append((source, target, changed))
    output.mkdir(parents=True)
    receipt = dict(backup=str(backup), packages=[])
    for source, target, changed in staged:
        destination = backup / target.parent.name / target.name
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(target, destination)
        old_size = target.stat().st_size
        shutil.copy2(source, target)
        assert hashlib.sha256(target.read_bytes()).digest() == hashlib.sha256(source.read_bytes()).digest()
        item = dict(path=str(target), beforeBytes=old_size, afterBytes=target.stat().st_size,
                    reductionPercent=round(100 * (1 - target.stat().st_size / old_size), 2),
                    changedMembers=changed, metadataUnchanged=True,
                    sha256=hashlib.sha256(target.read_bytes()).hexdigest())
        receipt['packages'].append(item)
        print(target.parent.name, old_size, '->', item['afterBytes'], item['reductionPercent'], '% smaller')
    report = output / 'deployment.json'
    refresh_bundles(backup, receipt)
    report.write_text(json.dumps(receipt, indent=2) + '\n')
    print('CORE_MEDIA_DEPLOY_PASS', report)


if __name__ == '__main__':
    deploy()
