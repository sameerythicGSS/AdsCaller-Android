"""Native UPM install/compile smoke test, plus Combined export from embedded UPM modules."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, json, os, shutil, subprocess, uuid
from validate_tarball_export import ROOT, OUT, CHANGED, inspect

STAMP = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
EDITORS = Path('C:/Program Files/Unity/Hub/Editor')


def combined():
    fixture = ROOT / 'Validation/TB/combined'
    if not fixture.exists():
        for folder in ('Assets', 'Packages', 'ProjectSettings'):
            shutil.copytree(ROOT / folder, fixture / folder)
    cross = ROOT.parent / 'SalonAds-CrossPromo'
    for rel in ('Assets/AdsCaller/SalonAds', 'Assets/AdsCaller/Bootstrap/CrossPromo', 'Assets/AddressableAssetsData'):
        src = cross / rel
        shutil.copytree(src, fixture / rel, dirs_exist_ok=True)
        if Path(str(src) + '.meta').exists(): shutil.copy2(Path(str(src) + '.meta'), Path(str(fixture / rel) + '.meta'))
    manifest = json.loads((fixture / 'Packages/manifest.json').read_text())
    cross_deps = json.loads((cross / 'Packages/manifest.json').read_text())['dependencies']
    for name in ('com.unity.addressables', 'com.unity.nuget.newtonsoft-json'):
        manifest['dependencies'][name] = cross_deps[name]
    (fixture / 'Packages/manifest.json').write_text(json.dumps(manifest, indent=2))
    for rel in CHANGED: shutil.copy2(ROOT / rel, fixture / rel)
    for rel in ('Assets/AdsCaller/Scripts/Providers/Android/Optional/Firebase/AdsCallerFirebaseAdapter.cs',
                'Assets/AdsCaller/Legacy/AdsManager.cs'):
        if (ROOT / rel).exists() and (fixture / rel).exists():
            shutil.copy2(ROOT / rel, fixture / rel)
    shutil.copy2(ROOT / 'Tools/AdsCallerTarballValidation.cs', fixture / 'Assets/Editor/AdsCallerTarballValidation.cs')
    output = OUT / 'Exports/combined' / STAMP
    log = OUT / 'Logs' / ('combined-' + STAMP + '.log')
    env = {**os.environ, 'ADS_TARBALL_FIXTURE': '1', 'ADS_TARBALL_OUTPUT': str(output), 'ADS_TARBALL_COMPOSITION': 'Combined'}
    proc = subprocess.run([str(EDITORS / '6000.0.79f1/Editor/Unity.exe'), '-batchmode', '-nographics', '-quit',
                           '-projectPath', str(fixture), '-logFile', str(log), '-executeMethod', 'AdsCallerTarballValidation.Run'],
                          env=env, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    result = dict(step='combined', passed=proc.returncode == 0 and 'TARBALL_VALIDATION_PASS' in text and 'error CS' not in text,
                  log=str(log), output=str(output))
    if result['passed']:
        try:
            result['modules'] = inspect(output)
        except Exception as exc:
            result.update(passed=False, error=repr(exc))
    print(json.dumps(result), flush=True)
    return result


def install(index, archive_dir):
    fixture = ROOT / 'Validation/TI' / STAMP[-6:] / str(index)
    (fixture / 'Assets/Editor').mkdir(parents=True)
    (fixture / 'Packages').mkdir()
    # A normal Unity project starts with its built-in engine modules enabled.
    module_source = ROOT.parent / 'SalonAds-CrossPromo-2022' if index == 3 else ROOT
    source_manifest = json.loads((module_source / 'Packages/manifest.json').read_text())
    modules = {k:v for k,v in source_manifest['dependencies'].items() if k.startswith('com.unity.modules.')}
    (fixture / 'Packages/manifest.json').write_text(json.dumps({'dependencies': modules}, indent=2))
    (fixture / 'ProjectSettings').mkdir()
    source = ROOT.parent / ('SalonAds-CrossPromo-2022' if index == 3 else 'SalonAds-CrossPromo')
    shutil.copy2(source / 'ProjectSettings/ProjectVersion.txt', fixture / 'ProjectSettings/ProjectVersion.txt')
    shutil.copy2(ROOT / 'Tools/AdsCallerTarballInstallValidation.cs', fixture / 'Assets/Editor/AdsCallerTarballInstallValidation.cs')
    # Reproduce a game's own analytics type plus a separate editor assembly referring to it.
    # A global FbAnalytics in Core makes the custom inspector fail with CS0433.
    (fixture / 'Assets/FbAnalytics.cs').write_text('public class FbAnalytics : UnityEngine.MonoBehaviour {}\n')
    (fixture / 'Assets/Editor/FbAnalyticsInspector.cs').write_text(
        '[UnityEditor.CustomEditor(typeof(FbAnalytics))]\n'
        'public class FbAnalyticsInspector : UnityEditor.Editor {}\n')
    log = OUT / 'Logs' / ('install-' + str(index) + '-' + STAMP + '.log')
    version = '2022.3.62f3' if index == 3 else '6000.0.79f1'
    env = {**os.environ, 'ADS_TARBALL_INSTALL_TOKEN': uuid.uuid4().hex, 'ADS_TARBALL_INSTALL_DIR': str(archive_dir)}
    proc = subprocess.run([str(EDITORS / version / 'Editor/Unity.exe'), '-batchmode', '-nographics',
                           '-projectPath', str(fixture), '-logFile', str(log), '-executeMethod', 'AdsCallerTarballInstallValidation.Run'],
                          env=env, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line or 'TARBALL_INSTALL_FAILED' in line
                               or 'immutable folder' in line))
    result = dict(step='install-' + str(index), passed=proc.returncode == 0 and 'TARBALL_INSTALL_PASS' in text and not errors,
                  exit=proc.returncode, errors=errors, log=str(log), fixture=str(fixture))
    print(json.dumps(result), flush=True)
    return result


if __name__ == '__main__':
    exports = json.loads((OUT / 'results.json').read_text())
    results = [combined()]
    with ThreadPoolExecutor(max_workers=2) as pool:
        results += list(pool.map(lambda i: install(i, Path(exports[i]['output']) / 'full'), range(4)))
    (OUT / 'install-results.json').write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
