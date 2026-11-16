"""Refresh isolated exporter fixtures, regenerate all current releases, verify, then replace."""
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path
import hashlib
import json
import os
import shutil
import tarfile
import reexport_current_versions as delivery

ROOT = Path(__file__).resolve().parents[1]
delivery.RUN = ROOT / 'Validation/BuildAutomatorWireless/TarballRegeneration' / delivery.STAMP
TOOL = 'Assets/Editor/BuildAutomator'
ROOTS = ('Assets/AdsCaller', 'Assets/MMPHandler', TOOL, 'Assets/Editor/OutBuildAutomator.cs',
         'Assets/MaxSdk', 'Assets/ExternalDependencyManager', 'Assets/GoogleMobileAds',
         'Assets/Plugins/Android/googlemobileads-unity.aar',
         'Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib')


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def fingerprint(source):
    result = {}
    for relative in ROOTS + ('UserSettings/AdsCallerPackageExporter.json',):
        path = source / relative
        paths = list(path.rglob('*')) if path.is_dir() else [path]
        paths.append(Path(str(path) + '.meta'))
        result.update({p.relative_to(source).as_posix(): sha(p) for p in paths if p.is_file()})
    return result


def refresh(source, fixture, relative):
    origin, target = source / relative, fixture / relative
    assert target.resolve().is_relative_to((ROOT / 'Validation/UP').resolve())
    if not origin.exists():
        return
    if origin.is_dir():
        # Retire stale files only inside the disposable mirrored subtree.
        if target.exists():
            for old in target.rglob('*'):
                if old.is_file() and not (origin / old.relative_to(target)).is_file():
                    assert old.resolve().is_relative_to(fixture.resolve())
                    old.unlink()
        shutil.copytree(origin, target, dirs_exist_ok=True)
    else:
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(origin, target)
    meta = Path(str(origin) + '.meta')
    if meta.exists():
        shutil.copy2(meta, Path(str(target) + '.meta'))


def inspect(result, source):
    output = Path(result['output'])
    manifests, counts = {}, {}
    for path in output.glob('*.tgz'):
        with tarfile.open(path) as archive:
            members = archive.getmembers()
            names = [m.name for m in members]
            assert len(names) == len(set(names)), path
            assert all(m.isfile() and m.name.startswith('package/') and '..' not in Path(m.name).parts for m in members), path
            manifest = json.load(archive.extractfile('package/package.json'))
            manifests[manifest['name']] = manifest
            counts[path.name] = len(members)
            for member in members:
                assert len(archive.extractfile(member).read()) == member.size
                if not member.name.endswith('.meta'):
                    assert member.name + '.meta' in names, (path, member.name)
                folder = Path(member.name).parent
                while folder.as_posix() != 'package':
                    assert folder.as_posix() + '.meta' in names, (path, folder)
                    folder = folder.parent
            if manifest['name'] == 'com.adscaller.family.core':
                for original in (source / TOOL).rglob('*'):
                    if original.is_file() and (original.suffix == '.cs' or original.name == 'README.md'):
                        packaged = 'package/Editor/BuildAutomator/' + original.relative_to(source / TOOL).as_posix()
                        assert archive.extractfile(packaged).read() == original.read_bytes(), (path, packaged)
    assert 'com.adscaller.family.core' in manifests
    for manifest in manifests.values():
        assert manifest['version'] == result['version']
        assert not any('.sdk.' in name for name in manifest['dependencies'])
        for name, version in manifest['dependencies'].items():
            if name.startswith('com.adscaller.family.'):
                assert manifests[name]['version'] == version
    extras = output / 'ProjectAssets.unitypackage'
    if extras.exists():
        with tarfile.open(extras) as archive:
            for member in archive:
                if member.isfile():
                    assert len(archive.extractfile(member).read()) == member.size
    result['verifiedArchiveEntries'] = counts
    result['buildAutomatorMatchesSource'] = True


def export(index):
    source = delivery.SOURCES[index]
    before = fingerprint(source)
    fixture = ROOT / 'Validation/UP' / ('s' + str(index))
    for relative in ROOTS:
        refresh(source, fixture, relative)
    result = delivery.export(index)
    inspect(result, source)
    assert fingerprint(source) == before, 'Exporter changed source files: ' + str(source)
    result['sourceUnchanged'] = True
    print('REGENERATED_VERIFIED ' + result['label'], flush=True)
    return result


def main():
    delivery.RUN.mkdir(parents=True, exist_ok=False)
    os.environ['OUT_BUILD_SETTINGS_PATH'] = str(delivery.RUN / 'isolated-machine-settings.json')
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = [future.result() for future in as_completed([pool.submit(export, i) for i in range(4)])]
    dest = delivery.DEST.resolve()
    backup = dest / ('PreviousVersions-' + delivery.STAMP)
    for result in results:
        output = Path(result['output'])
        target = dest / result['label']
        incoming = dest / (result['label'] + '.staging-' + delivery.STAMP)
        assert target.resolve().parent == dest and incoming.resolve().parent == dest
        shutil.copytree(output, incoming)
        if target.exists():
            previous = backup / target.name
            assert previous.resolve().is_relative_to(dest) and not previous.exists()
            backup.mkdir(exist_ok=True)
            shutil.move(str(target), str(previous))
        incoming.rename(target)
        result['delivered'] = str(target)
        result['sha256'] = {p.name: sha(p) for p in target.iterdir() if p.is_file()}
        assert result['sha256'] == {p.name: sha(p) for p in output.iterdir() if p.is_file()}
    receipt = delivery.RUN / 'receipt.json'
    receipt.write_text(json.dumps({'backup': str(backup), 'deliveries': results}, indent=2))
    print('CURRENT_TARBALL_REGENERATION_PASS ' + str(receipt), flush=True)


if __name__ == '__main__':
    main()
