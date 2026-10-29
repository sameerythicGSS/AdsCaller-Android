"""Install real Ads Caller tarballs with vendor Assets imports, without private SDK packages."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime
import json
import os
import re
import shutil
import subprocess
import tarfile
import uuid
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/OfficialSdkCompatibility'
EDITORS = Path('C:/Program Files/Unity/Hub/Editor')
STAMP = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
OFFICIAL_RELEASES = (
    ('googleads/googleads-mobile-unity', 'v11.6.0', 'GoogleMobileAds-v11.6.0.unitypackage'),
    ('AppLovin/AppLovin-MAX-Unity-Plugin', 'release_8_6_6',
     'AppLovin-MAX-Unity-Plugin-8.6.6-Android-13.6.4-iOS-13.6.4.unitypackage'),
)


def download_official():
    folder = OUT / 'Downloads'
    folder.mkdir(parents=True, exist_ok=True)
    sources = []
    for repo, version, filename in OFFICIAL_RELEASES:
        path = folder / filename
        url = 'https://github.com/' + repo + '/releases/download/' + version + '/' + filename
        if not path.exists():
            urllib.request.urlretrieve(url, path)
        sources.append(dict(repo=repo, version=version, path=str(path), url=url))
    (folder / 'sources.json').write_text(json.dumps(sources, indent=2))


def unpack(archive, project):
    """Unitypackage pathname entries are authoritative; never use TAR member paths as destinations."""
    with tarfile.open(archive) as tar:
        entries = {m.name: m for m in tar.getmembers()}
        for name, member in entries.items():
            if not name.endswith('/pathname'):
                continue
            relative = tar.extractfile(member).read().decode('utf-8').strip()
            path = (project / relative).resolve()
            assert relative.startswith('Assets/') and path.is_relative_to(project.resolve()), relative
            prefix = name.removesuffix('/pathname')
            if prefix + '/asset' in entries:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(tar.extractfile(entries[prefix + '/asset']).read())
            else:
                path.mkdir(parents=True, exist_ok=True)
            if prefix + '/asset.meta' in entries:
                Path(str(path) + '.meta').write_bytes(tar.extractfile(entries[prefix + '/asset.meta']).read())


def run(project, method, label, env, quit=False):
    log = OUT / 'Logs' / (label + '-' + STAMP + '.log')
    log.parent.mkdir(parents=True, exist_ok=True)
    command = [str(EDITORS / '6000.0.79f1/Editor/Unity.exe'), '-batchmode', '-nographics',
               '-projectPath', str(project), '-logFile', str(log), '-executeMethod', method]
    if quit:
        command.append('-quit')
    proc = subprocess.run(command, env={**os.environ, **env}, timeout=900,
                          creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    markers = [line for line in text.splitlines() if any(m in line for m in (
        'OFFICIAL_SDK_INSTALL_PASS', 'OFFICIAL_SDK_FIREBASE_PASS', 'ADSCALLER_VALIDATION_PASS', 'TARBALL_INSTALL_PASS'))]
    errors = list(dict.fromkeys(line for line in text.splitlines() if any(m in line for m in (
        'error CS', 'TARBALL_INSTALL_FAILED', 'TARBALL_INSTALL_TIMEOUT', 'ADSCALLER_VALIDATION_FAILED', 'immutable folder'))))
    expected = 'ADSCALLER_VALIDATION_PASS' if quit else 'OFFICIAL_SDK_INSTALL_PASS'
    result = dict(step=label, passed=proc.returncode == 0 and expected in text and not errors,
                  exit=proc.returncode, markers=markers, errors=errors, log=str(log), fixture=str(project))
    print(json.dumps(result), flush=True)
    return result


def validate(case):
    label, provider, firebase, snapshots, source_edm = case
    # Vendor iOS framework paths approach Windows' path limit even for Android-only imports.
    project = ROOT / 'Validation/OS' / STAMP[-6:] / (('f' if firebase else 'a' if provider == 'android' else 'm') + ('s' if snapshots else '') + ('r' if source_edm else ''))
    (project / 'Assets/Editor').mkdir(parents=True)
    (project / 'Packages').mkdir()
    (project / 'ProjectSettings').mkdir()
    shutil.copy2(ROOT / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
    dependencies = {k: v for k, v in json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'].items()
                    if k.startswith('com.unity.modules.')}
    dependencies['com.unity.ugui'] = '2.0.0'
    (project / 'Packages/manifest.json').write_text(json.dumps({'dependencies': dependencies}, indent=2))
    downloads = json.loads((OUT / 'Downloads/sources.json').read_text())
    for item in downloads:
        if provider == 'amazon' and item['repo'].startswith('googleads/'):
            continue
        unpack(Path(item['path']), project)
    if source_edm:
        shutil.rmtree(project / 'Assets/ExternalDependencyManager')
        shutil.copytree(ROOT / 'Assets/ExternalDependencyManager', project / 'Assets/ExternalDependencyManager')
    if snapshots:
        # Retain only official EDM; load the optional SDK snapshots through UPM.
        for relative in ('Assets/MaxSdk', 'Assets/GoogleMobileAds',
                         'Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib'):
            path = project / relative
            if path.is_dir():
                shutil.rmtree(path)
            Path(str(path) + '.meta').unlink(missing_ok=True)
        for path in (project / 'Assets/Plugins/Android').glob('*googlemobileads*'):
            path.unlink()
    if firebase:
        # Preserve the real vendor DLLs, import settings, editor scripts and native plugins.
        # Version 13.3.0 is already imported from Firebase's official distribution in the source.
        shutil.copytree(ROOT / 'Assets/Firebase', project / 'Assets/Firebase')
        shutil.copy2(ROOT / 'Assets/Firebase.meta', project / 'Assets/Firebase.meta')
    shutil.copy2(ROOT / 'Tools/AdsCallerTarballInstallValidation.cs', project / 'Assets/Editor/AdsCallerTarballInstallValidation.cs')
    (project / 'Assets/FbAnalytics.cs').write_text('public class FbAnalytics : UnityEngine.MonoBehaviour {}\n')
    (project / 'Assets/Editor/FbAnalyticsInspector.cs').write_text(
        '[UnityEditor.CustomEditor(typeof(FbAnalytics))] public class FbAnalyticsInspector : UnityEditor.Editor {}\n')
    exports = json.loads((ROOT / 'Validation/TarballExport/results.json').read_text())
    source = Path(exports[0 if provider == 'android' else 1]['output']) / 'full'
    selected = project / 'InputTarballs'
    selected.mkdir()
    for path in source.glob('*.tgz'):
        if '.sdk.' not in path.name or (snapshots and '.sdk.edm-' not in path.name):
            shutil.copy2(path, selected / path.name)
    max_version = '8.6.6'
    if snapshots:
        with tarfile.open(next(selected.glob('*sdk.max-*.tgz'))) as archive:
            wrapper = archive.extractfile('package/MaxSdk/Scripts/MaxSdk.cs').read().decode()
            max_version = re.search(r'_version\s*=\s*"([^"]+)"', wrapper)[1]
    env = dict(ADS_TARBALL_INSTALL_TOKEN=uuid.uuid4().hex, ADS_TARBALL_INSTALL_DIR=str(selected),
               ADS_OFFICIAL_PROVIDER=provider, ADS_OFFICIAL_FIREBASE='1' if firebase else '0',
               ADS_OFFICIAL_MAX_VERSION=max_version,
               ADS_OFFICIAL_SNAPSHOTS='1' if snapshots else '0')
    result = run(project, 'AdsCallerTarballInstallValidation.Run', label + '-install', env)
    results = [result]
    if result['passed']:
        shutil.copy2(ROOT / 'Tools/AdsCallerPackageValidation.cs', project / 'Assets/Editor/AdsCallerPackageValidation.cs')
        results.append(run(project, 'AdsCallerPackageValidation.Verify', label + '-setup',
                           dict(ADSCALLER_UPM='1', ADSCALLER_EXPECT_MAIN='1', ADSCALLER_EXPECT_CROSS='0'), quit=True))
    return results


if __name__ == '__main__':
    download_official()
    cases = [('android-official-edm186', 'android', False, False, False),
             ('android-firebase-edm187', 'android', True, False, True),
             ('amazon-official-edm186', 'amazon', False, False, False),
             ('android-snapshots-official-edm186', 'android', False, True, False),
             ('amazon-snapshots-official-edm187', 'amazon', False, True, True)]
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = [item for group in pool.map(validate, cases) for item in group]
    (OUT / ('results-' + STAMP + '.json')).write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
