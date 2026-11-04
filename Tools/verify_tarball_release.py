"""Validate a staged four-variant release before replacing the resource-folder exports."""
from pathlib import Path, PurePosixPath
import hashlib
import json
import sys
import tarfile
import zipfile


def verify(state_path):
    state = json.loads(Path(state_path).read_text())
    results = []
    for job in state['jobs']:
        project = Path(job['project'])
        output = Path(job['output'])
        log = Path(job['log']).read_text(encoding='utf-8', errors='replace')
        assert 'ADSCALLER_RELEASE_EXPORT_PASS ' in log, job['key'] + ': export did not finish'
        assert 'error CS' not in log, job['key'] + ': compiler errors'
        expected = {'core'}
        if job['composition'] == 'Main':
            expected.add('main.' + job['key'])
            if job['options']['includeNetworkSdk']:
                expected.update(('sdk.max', 'sdk.edm'))
                if job['key'] == 'android':
                    expected.add('sdk.admob')
        else:
            expected.add('cross-promo')
        expected = {'com.adscaller.family.' + name for name in expected}
        found, checksums = set(), {}
        for path in sorted(output.glob('*.tgz')):
            with tarfile.open(path, 'r:gz') as archive:
                members = archive.getmembers()
                names = [m.name for m in members]
                assert len(names) == len(set(names)), (path, 'duplicate archive entries')
                assert all(m.isfile() and m.name.startswith('package/') and '..' not in PurePosixPath(m.name).parts for m in members), (path, 'invalid archive paths')
                payload = {m.name.removeprefix('package/'): archive.extractfile(m).read() for m in members}
            manifest = json.loads(payload['package.json'])
            name = manifest['name']
            assert name not in found and name in expected, (path, 'unexpected module')
            found.add(name)
            assert manifest['version'] == job['version'], (path, 'wrong package version')
            assert path.name == name + '-' + job['version'] + '.tgz', (path, 'filename mismatch')
            for dependency, version in manifest.get('dependencies', {}).items():
                if dependency.startswith('com.adscaller.family.'):
                    assert dependency in expected and version == job['version'], (path, 'private dependency mismatch')
            for entry in payload:
                if not entry.endswith('.meta'):
                    assert entry + '.meta' in payload, (path, 'missing metadata', entry)
            if name.endswith('.core'):
                for relative in ('Scripts/Core/AdsPanelBehaviour.cs', 'Scripts/Core/AdsButtonAction.cs',
                                 'Scripts/Editor/AdsCallerHierarchyMenu.cs', 'Hierarchy-Menu.md'):
                    assert payload[relative] == (project / 'Assets/AdsCaller' / relative).read_bytes(), (path, 'missing/stale Hierarchy feature', relative)
                asm = json.loads(payload['Scripts/Editor/AdsCaller.Editor.asmdef'])
                assert 'UnityEngine.UI' in asm['references'], (path, 'missing UI reference')
                assert b'TryGetInstance(out AdsMediator mediator)' in payload['Scripts/Core/AdsMediator.cs']
            if name.endswith('.cross-promo'):
                assert 'SalonAds/Prefabs/AdBodies/PopAd.prefab' in payload, (path, 'missing PopAd prefab')
                assert b'class SalonPopAd' in payload['SalonAds/Scripts/AdTypes/SalonPopAd.cs']
                database_media = [n for n in payload if n.startswith('SalonAds/Database/') and n.lower().endswith(('.png', '.jpg', '.jpeg', '.mp4', '.webm', '.mp3', '.wav'))]
                if not job['options']['includeCatalogData']:
                    assert not database_media, (path, 'catalog media included against saved preference')
            checksums[path.name] = hashlib.sha256(path.read_bytes()).hexdigest()
        assert found == expected, (job['key'], 'module set mismatch', found, expected)
        assert (output / 'README.md').is_file(), (output, 'missing install instructions')
        extras = output / 'ProjectAssets.unitypackage'
        if job['options']['includeSamples']:
            assert extras.is_file(), (output, 'missing project extras')
        if extras.is_file():
            with tarfile.open(extras, 'r:gz') as archive:
                paths = [archive.extractfile(m).read().decode('utf-8') for m in archive if m.name.endswith('/pathname')]
                assert paths and all(p.startswith('Assets/') and 'AdsCallerInstaller' not in p and 'ReleaseExportRun' not in p for p in paths), (output, 'invalid project extras')
        # Refresh the convenience ZIP too. SDK snapshots remain optional standalone tarballs.
        bundle = output / (job['name'] + '-v' + job['version'] + '.zip')
        bundle_files = sorted(p for p in output.iterdir() if p.is_file() and p.suffix != '.zip' and '.sdk.' not in p.name)
        with zipfile.ZipFile(bundle, 'w', compression=zipfile.ZIP_DEFLATED) as archive:
            for path in bundle_files:
                archive.write(path, path.name)
        with zipfile.ZipFile(bundle) as archive:
            assert archive.testzip() is None
            assert set(archive.namelist()) == {p.name for p in bundle_files}
            for path in bundle_files:
                assert archive.read(path.name) == path.read_bytes(), (bundle, 'stale bundled file', path.name)
        checksums[bundle.name] = hashlib.sha256(bundle.read_bytes()).hexdigest()
        for path in (output / 'README.md', extras):
            if path.is_file():
                checksums[path.name] = hashlib.sha256(path.read_bytes()).hexdigest()
        results.append(dict(variant=job['key'], directory=str(output), packages=sorted(found), options=job['options'], sha256=checksums))
        print(job['key'] + ': PASS (' + str(len(found)) + ' tarballs + verified ZIP)')
    (Path(state['run']) / 'verified.json').write_text(json.dumps(results, indent=2))
    return results


if __name__ == '__main__':
    verify(sys.argv[1])
