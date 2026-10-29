"""Exercise both exporter formats in isolated Unity fixtures and inspect native UPM archives."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, hashlib, io, json, os, re, shutil, subprocess, tarfile, zipfile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/TarballExport'
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
CHANGED = ('Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',
           'Assets/AdsCaller/Editor/Branding/AdsCaller.png',
           'Assets/AdsCaller/Editor/Branding/AdsCallerCrossPromo.png',
           'Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerUpmExport.cs',
           'Assets/AdsCaller/Scripts/Firebase/FbAnalytics.cs',
           'Assets/AdsCaller/AdsCaller-UPM-Guide.md', 'Assets/AdsCaller/CoreRelease.json')


def fingerprint(source):
    return {p.relative_to(source).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in (source / 'Assets/AdsCaller').rglob('*') if p.is_file()}


def inspect(output):
    packages = {}
    for path in sorted((output / 'full').glob('*.tgz')):
        with tarfile.open(path) as archive:
            members = archive.getmembers()
            names = [m.name for m in members]
            assert len(names) == len(set(names)), path
            assert all(n.startswith('package/') and '..' not in Path(n).parts for n in names)
            manifest = json.load(archive.extractfile('package/package.json'))
            assert manifest['author']['name'] == 'Sameer Khan'
            assert path.name == manifest['name'] + '-' + manifest['version'] + '.tgz'
            packages[manifest['name']] = manifest
            assert all(n + '.meta' in names for n in names if not n.endswith('.meta')), path
            # TAR stores files only; Unity also needs metadata for every implicit folder.
            for name in names:
                folder = Path(name).parent
                while folder.as_posix() != 'package':
                    metadata = folder.as_posix() + '.meta'
                    assert metadata in names, (path, 'Missing folder metadata', metadata)
                    assert b'folderAsset: yes' in archive.extractfile(metadata).read(), metadata
                    folder = folder.parent
            # Read every member: verifies checksums/size and gzip integrity.
            for member in members:
                assert len(archive.extractfile(member).read()) == member.size
    for manifest in packages.values():
        if '.main.' in manifest['name'] or '.sdk.' in manifest['name']:
            assert not any('.sdk.' in name for name in manifest['dependencies']), manifest
        for name, version in manifest['dependencies'].items():
            if name.startswith('com.adscaller.family.'):
                assert packages[name]['version'] == version, (name, version)
    # Bundling SDK snapshots must never change the provider's requirements or bytes.
    for path in (output / 'minimal').glob('*main*.tgz'):
        with tarfile.open(path) as minimal, tarfile.open(output / 'full' / path.name) as full:
            assert {m.name: minimal.extractfile(m).read() for m in minimal} == {
                m.name: full.extractfile(m).read() for m in full}, path
    # Compare the module bytes with the existing installer payload from the same source/options.
    with tarfile.open(output / 'installer.unitypackage') as archive:
        for member in archive.getmembers():
            if member.name.endswith('/pathname'):
                if archive.extractfile(member).read().decode().endswith('.adscaller.bytes'):
                    payload = archive.extractfile(member.name.removesuffix('/pathname') + '/asset').read()
                    break
        else:
            raise AssertionError('No installer payload')
    with zipfile.ZipFile(io.BytesIO(payload)) as envelope:
        for name, manifest in packages.items():
            path = output / 'full' / (name + '-' + manifest['version'] + '.tgz')
            with tarfile.open(path) as archive:
                actual = {m.name.removeprefix('package/'): archive.extractfile(m).read() for m in archive.getmembers()}
                prefix = 'packages/' + name + '/'
                expected = {n.removeprefix(prefix): envelope.read(n) for n in envelope.namelist() if n.startswith(prefix)}
                assert actual == expected, name
    with tarfile.open(output / 'long-paths.tar.gz') as archive:
        assert archive.extractfile('package/' + 'a' * 170 + '/test.txt').read() == b'long'
        assert archive.extractfile('package/日本語.txt').read() == b'unicode'
    # Project extras are direct Unity assets, without the custom installer.
    extras = output / 'full/ProjectAssets.unitypackage'
    if extras.exists():
        with tarfile.open(extras) as archive:
            paths = [archive.extractfile(m).read().decode() for m in archive if m.name.endswith('/pathname')]
            assert paths and all(p.startswith('Assets/') and 'AdsCallerInstaller' not in p for p in paths)
    return len(packages)


def execute(index):
    source = ROOT.parent / NAMES[index]
    before = fingerprint(source)
    fixture = ROOT / 'Validation/UP' / ('s' + str(index))
    assert (fixture / 'Assets').is_dir(), fixture
    for relative in CHANGED:
        shutil.copy2(source / relative, fixture / relative)
    for relative in ('Assets/AdsCaller/Scripts/Providers/Android/Optional/Firebase/AdsCallerFirebaseAdapter.cs',
                     'Assets/AdsCaller/Legacy/AdsManager.cs'):
        if (source / relative).exists() and (fixture / relative).exists():
            shutil.copy2(source / relative, fixture / relative)
    shutil.copy2(ROOT / 'Tools/AdsCallerTarballValidation.cs', fixture / 'Assets/Editor/AdsCallerTarballValidation.cs')
    output = OUT / 'Exports' / str(index)
    # Each run writes to a unique directory; archives from earlier runs remain available.
    output = output / datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    version = '2022.3.62f3' if index == 3 else '6000.0.79f1'
    log = OUT / 'Logs' / (str(index) + '-' + output.name + '.log')
    log.parent.mkdir(parents=True, exist_ok=True)
    env = {**os.environ, 'ADS_TARBALL_FIXTURE': '1', 'ADS_TARBALL_OUTPUT': str(output),
           'ADS_TARBALL_COMPOSITION': 'Main' if index < 2 else 'CrossPromo'}
    proc = subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'),
                           '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture),
                           '-logFile', str(log), '-executeMethod', 'AdsCallerTarballValidation.Run'],
                          env=env, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line or 'TARBALL_VALIDATION_FAILED' in line))
    marker = re.search(r'TARBALL_VALIDATION_PASS assertions=(\d+)', text)
    result = dict(project=source.name, passed=False, exit=proc.returncode, errors=errors,
                  assertions=int(marker[1]) if marker else 0, log=str(log), output=str(output))
    if proc.returncode == 0 and marker and not errors:
        try:
            result['modules'] = inspect(output)
            assert before == fingerprint(source), 'Source modified by validation'
            result['passed'] = True
        except Exception as exc:
            result['errors'].append(repr(exc))
    print(json.dumps(result), flush=True)
    return result


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(execute, range(4)))
    (OUT / 'results.json').write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
