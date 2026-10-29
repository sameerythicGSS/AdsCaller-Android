"""Import the final unitypackages, then exercise removal and reopening in disposable projects."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, json, os, shutil, subprocess, re
import validate_provider_manager as v

ROOT, OUT = v.ROOT, v.OUT
STAMP = datetime.datetime.now().strftime('%H%M%S')
PACKAGES = ROOT / 'PackageExports/AdsCaller-ProviderManager-20261012'
UNITY = Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')

def execute(removal):
    label = 'legacy-remove-' + removal
    fixture = ROOT / 'Validation/PM' / STAMP / label
    (fixture / 'Assets/Editor').mkdir(parents=True)
    (fixture / 'Packages').mkdir()
    (fixture / 'ProjectSettings').mkdir()
    shutil.copy2(ROOT / 'ProjectSettings/ProjectVersion.txt', fixture / 'ProjectSettings/ProjectVersion.txt')
    deps = {k: value for k, value in json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'].items()
            if k.startswith('com.unity.modules.') or k == 'com.unity.ugui'}
    deps.update({'com.unity.addressables': '3.1.0', 'com.unity.nuget.newtonsoft-json': '3.2.2'})
    (fixture / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
    shutil.copy2(ROOT / 'Tools/PackageValidation.cs', fixture / 'Assets/Editor/PackageValidation.cs')
    results = []
    order = ['AdsCaller-Android.unitypackage', 'SalonAds-CrossPromo.unitypackage']
    if removal == 'cross': order.reverse()
    for index, filename in enumerate(order):
        log = OUT / 'Logs' / (STAMP + '-' + label + '-import-' + str(index) + '.log')
        proc = subprocess.run([str(UNITY), '-batchmode', '-nographics', '-projectPath', str(fixture), '-logFile', str(log),
                               '-executeMethod', 'PackageValidation.Import'],
                              env={**os.environ, 'ADS_IMPORT_PACKAGE': str(PACKAGES / filename)},
                              creationflags=subprocess.CREATE_NO_WINDOW, timeout=900)
        text = log.read_text(encoding='utf-8', errors='replace')
        passed = proc.returncode == 0 and 'PACKAGE_IMPORT_PASS' in text and 'error CS' not in text
        results.append(dict(step='import-' + str(index), passed=passed, log=str(log)))
        print(label, 'IMPORT_PASS' if passed else 'IMPORT_FAIL', index, flush=True)
        if not passed: return dict(case=label, passed=False, steps=results)
    shutil.copy2(ROOT / 'Tools/ProviderManagerValidation.cs', fixture / 'Assets/Editor/ProviderManagerValidation.cs')
    (fixture / 'Assets/GameProviderDependency.cs').write_text('// Disposable preflight dependency fixture.\n')
    (fixture / 'Assets/Plugins/Android/mainTemplate.gradle').write_text("dependencies {\n    implementation 'com.applovin:applovin-sdk:13.5.1'\n    implementation 'com.other.game:unrelated-sdk:1.2.3'\n}\n")
    os.environ['ADSCALLER_PROVIDER_LEGACY'] = '1'
    for method in ('Verify', 'Remove', 'AfterReload'):
        result = v.run(fixture, False, 'ProviderManagerValidation.' + method, label + '-' + method, removal)
        results.append(result)
        if not result['passed']: break
    return dict(case=label, passed=len(results) == 5 and all(r['passed'] for r in results), fixture=str(fixture), steps=results)

if __name__ == '__main__':
    assert all((PACKAGES / name).exists() for name in ('AdsCaller-Android.unitypackage', 'SalonAds-CrossPromo.unitypackage'))
    with ThreadPoolExecutor(max_workers=2) as pool: results = list(pool.map(execute, ('online', 'cross')))
    (OUT / 'legacy-results.json').write_text(json.dumps(results, indent=2))
    print('PROVIDER_MANAGER_LEGACY_PASS' if all(r['passed'] for r in results) else 'PROVIDER_MANAGER_LEGACY_FAILED', flush=True)
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
