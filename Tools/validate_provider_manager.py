"""Real Unity provider-manager integration tests in disposable UPM projects."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import argparse, datetime, json, os, re, shutil, subprocess
from adscaller_upm import install

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/ProviderManager'
RELEASE = OUT / 'Release8'
STAMP = datetime.datetime.now().strftime('%H%M%S')

def prepare(name, online, cross, old):
    fixture = ROOT / 'Validation/PM' / STAMP / name
    (fixture / 'Assets/Editor').mkdir(parents=True)
    (fixture / 'ProjectSettings').mkdir()
    (fixture / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: ' + ('2022.3.62f3' if old else '6000.0.79f1') + '\n')
    (fixture / 'Packages').mkdir()
    module_source = ROOT.parent / 'SalonAds-CrossPromo-2022' if old else ROOT
    deps = {k: v for k, v in json.loads((module_source / 'Packages/manifest.json').read_text())['dependencies'].items()
            if k.startswith('com.unity.modules.')}
    deps['com.unity.ugui'] = '1.0.0' if old else '2.0.0'
    # Match the compatible CrossPromo line selected by the external installer.
    if cross: deps['com.unity.addressables'] = '1.29.0' if old else '3.1.0'
    (fixture / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps}, indent=2))
    install(fixture, RELEASE, online, cross)
    shutil.copy2(ROOT / 'Tools/ProviderManagerValidation.cs', fixture / 'Assets/Editor/ProviderManagerValidation.cs')
    (fixture / 'Assets/GameProviderDependency.cs').write_text('// Disposable preflight dependency fixture.\n')
    if online:
        (fixture / 'Assets/Plugins/Android').mkdir(parents=True, exist_ok=True)
        (fixture / 'Assets/Plugins/Android/mainTemplate.gradle').write_text("// Disposable native dependency fixture.\ndependencies {\n    implementation 'com.applovin:applovin-sdk:13.5.1'\n    implementation 'com.other.game:unrelated-sdk:1.2.3'\n}\n")
    return fixture

def run(fixture, old, method, label, removal):
    log = OUT / 'Logs' / (STAMP + '-' + label + '.log')
    log.parent.mkdir(parents=True, exist_ok=True)
    unity = Path('C:/Program Files/Unity/Hub/Editor') / ('2022.3.62f3' if old else '6000.0.79f1') / 'Editor/Unity.exe'
    proc = subprocess.run([str(unity), '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture),
                           '-logFile', str(log), '-executeMethod', method],
                          env={**os.environ, 'ADSCALLER_PROVIDER_FIXTURE': '1', 'ADSCALLER_REMOVE_PROVIDER': removal},
                          creationflags=subprocess.CREATE_NO_WINDOW, timeout=900)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line
                               or 'PROVIDER_MANAGER_FAILED' in line or 'Aborting batchmode' in line
                               or "Can't remove" in line or 'The referenced script' in line
                               or 'An error occurred while resolving packages' in line))
    marker = 'PROVIDER_MANAGER_RELOAD_PASS' if method.endswith('AfterReload') else 'PROVIDER_MANAGER_REMOVAL_PASS' if method.endswith('.Remove') else 'PROVIDER_MANAGER_PASS'
    match = re.search(marker + r' assertions=(\d+)', text)
    result = dict(step=label, passed=proc.returncode == 0 and bool(match) and not errors,
                  exit=proc.returncode, assertions=int(match[1]) if match else 0, errors=errors, log=str(log))
    print(label, 'PASS' if result['passed'] else 'FAIL', result['assertions'], flush=True)
    if not result['passed']: print('\n'.join(errors[:10]) or text[-2000:], flush=True)
    return result

def execute(case):
    name, online, cross, old, removal = case
    fixture = prepare(name, online, cross, old)
    result = dict(case=name, fixture=str(fixture))
    result['edit'] = run(fixture, old, 'ProviderManagerValidation.Verify', name + '-edit', removal)
    if result['edit']['passed'] and online and cross:
        result['remove'] = run(fixture, old, 'ProviderManagerValidation.Remove', name + '-remove', removal)
        if result['remove']['passed']:
            result['reload'] = run(fixture, old, 'ProviderManagerValidation.AfterReload', name + '-reload', removal)
    result['passed'] = result['edit']['passed'] and result.get('remove', {'passed': True})['passed'] and result.get('reload', {'passed': True})['passed']
    return result

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--case')
    args = parser.parse_args()
    cases = [('android-only', 'android', False, False, ''), ('amazon-only', 'amazon', False, False, ''),
             ('cross6-only', None, True, False, ''), ('cross22-only', None, True, True, ''),
             ('android-remove-cross', 'android', True, False, 'cross'),
             ('android-remove-online', 'android', True, False, 'online'),
             ('amazon-remove-cross', 'amazon', True, False, 'cross'),
             ('amazon-remove-online', 'amazon', True, False, 'online'),
             ('cross22-remove-online', 'android', True, True, 'online')]
    cases = [c for c in cases if not args.case or args.case == c[0]]
    results = []
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures = [pool.submit(execute, case) for case in cases]
        for future in as_completed(futures):
            try: results.append(future.result())
            except Exception as e: results.append(dict(passed=False, error=str(e))); print(e, flush=True)
            (OUT / ('results-' + (args.case or STAMP) + '.json')).write_text(json.dumps(results, indent=2))
    print('PROVIDER_MANAGER_MATRIX_PASS' if all(r['passed'] for r in results) else 'PROVIDER_MANAGER_MATRIX_FAILED', flush=True)
    raise SystemExit(0 if results and all(r['passed'] for r in results) else 1)
