"""Regenerate and verify both CrossPromo deliveries with saved source options."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime
import hashlib
import json
import os
import shutil
import subprocess
import tarfile
from verify_tarball_release import verify

ROOT = Path(__file__).resolve().parents[1]
DEST = Path('F:/Sam_HDD/Resources/Packages/Ads/Tarballs')
STAMP = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
RUN = ROOT / 'Validation/PopAnimation/TarballDelivery' / STAMP


def export(old):
    key = 'crosspromo2022' if old else 'crosspromo6'
    source = ROOT.parent.parent / 'Projects_Amazon/_TestProjects' / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
    fixture = ROOT / 'Validation/UP' / ('s3' if old else 's2')
    prefs = json.loads((source / 'UserSettings/AdsCallerPackageExporter.json').read_text(encoding='utf-8-sig'))
    version = prefs['packageVersion']
    if version.count('.') == 1: version += '.0'
    name = prefs['crossPromoPackageName']
    output = RUN / (name + '-v' + version + '-UPM')
    for relative in ('Assets/AdsCaller', 'Assets/MMPHandler', 'Assets/Editor/BuildAutomator', 'Assets/AddressableAssetsData'):
        shutil.copytree(source / relative, fixture / relative, dirs_exist_ok=True)
        meta = source / (relative + '.meta')
        if meta.exists(): shutil.copy2(meta, fixture / (relative + '.meta'))
    shutil.copy2(source / 'Assets/Editor/OutBuildAutomator.cs', fixture / 'Assets/Editor/OutBuildAutomator.cs')
    shutil.copy2(source / 'UserSettings/AdsCallerPackageExporter.json', fixture / 'UserSettings/AdsCallerPackageExporter.json')
    shutil.copy2(ROOT / 'Tools/AdsCallerTarballReleaseExport.cs', fixture / 'Assets/Editor/AdsCallerTarballReleaseExport.cs')
    editor = '2022.3.62f3' if old else '6000.0.79f1'
    log = RUN / (key + '.log')
    env = {**os.environ, 'ADSCALLER_RELEASE_OUTPUT': str(output), 'ADSCALLER_RELEASE_COMPOSITION': 'CrossPromo'}
    proc = subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor') / editor / 'Editor/Unity.exe'),
                           '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture), '-logFile', str(log),
                           '-executeMethod', 'AdsCallerTarballReleaseExport.Run'], env=env, timeout=900,
                          creationflags=subprocess.CREATE_NO_WINDOW)
    assert proc.returncode == 0, str(log)
    # Check actual tarball bytes against the fixed production script, not just export success.
    relative = 'SalonAds/Scripts/Others/NativeUIPunchScaler.cs'
    with tarfile.open(output / ('com.adscaller.family.cross-promo-' + version + '.tgz')) as package:
        script = package.extractfile('package/' + relative).read()
        assert script == (source / 'Assets/AdsCaller' / relative).read_bytes()
        assert b'Time.unscaledDeltaTime' in script and b'public void StopAnimation()' in script
    return dict(key=key, project=str(source), output=str(output), log=str(log), composition='CrossPromo',
                version=version, name=name, options={k: prefs[k] for k in ('includeSamples', 'includeNetworkSdk', 'includeCatalogData')})


if __name__ == '__main__':
    RUN.mkdir(parents=True)
    with ThreadPoolExecutor(max_workers=2) as pool:
        jobs = list(pool.map(export, (False, True)))
    state = RUN / 'state.json'
    state.write_text(json.dumps(dict(run=str(RUN), jobs=jobs), indent=2))
    verified = verify(state)
    backup = DEST / ('PreviousVersions-' + STAMP)
    for job, result in zip(jobs, verified):
        output = Path(job['output'])
        target = DEST / output.name
        incoming = DEST / (output.name + '.staging-' + STAMP)
        assert target.resolve().parent == DEST.resolve()
        shutil.copytree(output, incoming)
        assert all(hashlib.sha256((incoming / name).read_bytes()).hexdigest() == digest for name, digest in result['sha256'].items())
        if target.exists():
            backup.mkdir(exist_ok=True)
            shutil.move(str(target), str(backup / target.name))
        incoming.rename(target)
        result['delivered'] = str(target)
    receipt = RUN / 'receipt.json'
    receipt.write_text(json.dumps(dict(backup=str(backup), deliveries=verified), indent=2))
    print('CROSSPROMO_DELIVERY_PASS ' + str(receipt), flush=True)
