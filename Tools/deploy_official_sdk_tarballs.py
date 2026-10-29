"""Deploy validated Android/Amazon tarball sets, preserving previous deliveries."""
from pathlib import Path
import datetime
import hashlib
import json
import shutil
import tarfile

ROOT = Path(__file__).resolve().parents[1]
DEST = Path('F:/Sam_HDD/Resources/Packages/Ads')


def deploy():
    exports = json.loads((ROOT / 'Validation/TarballExport/results.json').read_text())
    reports = sorted((ROOT / 'Validation/OfficialSdkCompatibility').glob('results-*.json'))
    validation = json.loads(reports[-1].read_text())
    assert len(validation) == 10 and all(r['passed'] for r in validation), reports[-1]
    stamp = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    backup = DEST / 'Backups' / ('OfficialSdkCompatibility-' + stamp)
    receipt = dict(validation=str(reports[-1]), backup=str(backup), files=[])
    for index, label in ((0, 'Android'), (1, 'Amazon')):
        result = exports[index]
        assert result['passed'], result
        source = Path(result['output']) / 'full'
        target = DEST / 'Tarballs' / ('AdsCaller-' + label + '-v2.5-UPM')
        # Inspect every shipped manifest before replacing any delivery files.
        for archive in source.glob('*.tgz'):
            with tarfile.open(archive) as tar:
                manifest = json.load(tar.extractfile('package/package.json'))
                assert not any('.sdk.' in name for name in manifest['dependencies']), manifest
        shutil.copytree(target, backup / target.name)
        for path in source.iterdir():
            if path.is_file():
                destination = target / path.name
                shutil.copy2(path, destination)
                digest = hashlib.sha256(path.read_bytes()).hexdigest()
                assert hashlib.sha256(destination.read_bytes()).hexdigest() == digest
                receipt['files'].append(dict(path=str(destination), sha256=digest))
    report = ROOT / 'Validation/OfficialSdkCompatibility' / ('deployment-' + stamp + '.json')
    report.write_text(json.dumps(receipt, indent=2) + '\n')
    print('OFFICIAL_SDK_TARBALL_DEPLOY_PASS', report, flush=True)


if __name__ == '__main__':
    deploy()
