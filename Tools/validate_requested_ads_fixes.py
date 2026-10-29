"""Real Unity compilation, package export, and paused-time runtime checks in disposable projects."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import argparse, json, os, re, shutil, subprocess, tarfile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/RequestedAdsFixes'
FIXTURES = ROOT / 'Validation/RF'
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')

def run(fixture, version, method, label, quit=True, **env):
    log = OUT / 'Logs' / (label + '.log'); log.parent.mkdir(parents=True, exist_ok=True)
    unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
    args = [str(unity), '-batchmode', '-nographics', '-projectPath', str(fixture), '-logFile', str(log), '-executeMethod', method]
    if quit: args.append('-quit')
    result = subprocess.run(args, env={**os.environ, **env}, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line or 'Exception:' in line or 'Aborting batchmode' in line))
    environment_warnings = []
    # Unity 2022's platform module can race an already-exited ADB scanner before project code runs.
    # Keep the native stack in the log and report it separately from compilation/test failures.
    for line in list(errors):
        if 'Cannot process request because the process' in line and 'UnityEditor.Android.AndroidDeploymentTargetsExtension.GetKnownTargets' in text:
            environment_warnings.append(line); errors.remove(line)
    return dict(exit=result.returncode, errors=errors, environmentWarnings=environment_warnings, log=str(log), markers=re.findall(r'ADS_FIX_[A-Z_]+(?: assertions=\d+)?|ADS_PLAYMODE_PASS \d+', text))

def generate():
    fixture = FIXTURES / 'ui'
    core = fixture / 'Assets/AdsCaller/Scripts'
    for relative in ('Core', 'Data', 'General'):
        shutil.copytree(ROOT / 'Assets/AdsCaller/Scripts' / relative, core / relative, dirs_exist_ok=True)
    core.mkdir(parents=True, exist_ok=True)
    for name in ('AdsCaller.Core.asmdef', 'AdsCaller.Core.asmdef.meta'):
        shutil.copyfile(ROOT / 'Assets/AdsCaller/Scripts' / name, core / name)
    shutil.copytree(ROOT / 'Assets/Editor/BuildAutomator', fixture / 'Assets/Editor/BuildAutomator', dirs_exist_ok=True)
    # Generator is independent of the source editor assemblies.
    driver = (ROOT / 'Tools/RequestedAdsFixValidation.cs').read_text()
    driver = driver[:driver.index('    public static void Verify()')] + '}\n'
    (fixture / 'Assets/Editor/RequestedAdsFixValidation.cs').write_text(driver)
    (fixture / 'Packages').mkdir(parents=True, exist_ok=True)
    (fixture / 'Packages/manifest.json').write_text(json.dumps({'dependencies': {'com.unity.ugui': '2.0.0'}}))
    (fixture / 'ProjectSettings').mkdir(parents=True, exist_ok=True)
    shutil.copyfile(ROOT / 'ProjectSettings/ProjectVersion.txt', fixture / 'ProjectSettings/ProjectVersion.txt')
    result = run(fixture, '6000.0.79f1', 'RequestedAdsFixValidation.GeneratePopup', 'generate-popup')
    print(json.dumps(result), flush=True)
    if result['exit'] or result['errors'] or 'ADS_FIX_POPUP_GENERATED' not in result['markers']: raise RuntimeError('Popup generation failed')

def prepare(name, no_input):
    source = ROOT.parent / name
    fixture = FIXTURES / {'AdsCaller-Android': 'a', 'TestingAmazonAds': 'm', 'SalonAds-CrossPromo': 'c', 'SalonAds-CrossPromo-2022': 'c22'}[name]
    if no_input: fixture = fixture.with_name(fixture.name + '-legacy')
    for folder in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(source / folder, fixture / folder, dirs_exist_ok=True)
    # These fixture-only changes avoid unrelated MCP/AI downloads and explicitly exercise absent Input System.
    manifest = json.loads((fixture / 'Packages/manifest.json').read_text(encoding='utf-8-sig'))
    deps = manifest['dependencies']
    for key in list(deps):
        if any(term in key for term in ('ai.', 'mcp', 'feature.development', 'collab-proxy', 'multiplayer.center')) or no_input and key == 'com.unity.inputsystem': del deps[key]
    original_lock = json.loads((source / 'Packages/packages-lock.json').read_text(encoding='utf-8-sig'))
    if 'com.unity.test-framework' in original_lock.get('dependencies', {}):
        deps['com.unity.test-framework'] = original_lock['dependencies']['com.unity.test-framework']['version']
    (fixture / 'Packages/manifest.json').write_text(json.dumps(manifest, indent=2))
    lock = fixture / 'Packages/packages-lock.json'
    if lock.exists(): lock.unlink()  # disposable fixture only; resolve its deliberately smaller manifest
    if no_input:
        settings = fixture / 'ProjectSettings/ProjectSettings.asset'
        settings.write_text(re.sub(r'(?m)^  activeInputHandler: .*$', '  activeInputHandler: 0', settings.read_text(encoding='utf-8-sig')))
    shutil.copyfile(ROOT / 'Tools/RequestedAdsFixValidation.cs', fixture / 'Assets/Editor/RequestedAdsFixValidation.cs')
    shutil.copyfile(ROOT / 'Tools/RequestedAdsFixRuntimeValidation.cs', fixture / 'Assets/RequestedAdsFixRuntimeValidation.cs')
    return fixture

def validate(name, no_input):
    fixture = prepare(name, no_input)
    label = name + ('-without-input' if no_input else '')
    version = '2022.3.62f3' if name.endswith('2022') else '6000.0.79f1'
    package = OUT / 'Packages' / (label + '-BuildAutomator.unitypackage')
    result = dict(project=name, noInputSystem=no_input, fixture=str(fixture))
    result['edit'] = run(fixture, version, 'RequestedAdsFixValidation.Verify', label + '-edit', ADS_FIX_STANDALONE_OUTPUT=str(package))
    if result['edit']['exit'] == 0 and not result['edit']['errors']:
        with tarfile.open(package, 'r:gz') as archive:
            paths = [archive.extractfile(m).read().decode('utf-8') for m in archive.getmembers() if m.name.endswith('/pathname')]
        result['standaloneArchive'] = dict(assets=len(paths), complete=all(any(p.endswith('/' + f) for p in paths) for f in ('BuildDashboard.cs', 'BuildController.cs', 'OutBuildAutomator.Editor.asmdef', 'README.md')), isolated=all(p.startswith('Assets/Editor/BuildAutomator') for p in paths))
        ads_package = Path(str(package).replace('-BuildAutomator.unitypackage', '-AdsCaller.unitypackage'))
        with tarfile.open(ads_package, 'r:gz') as archive:
            ads_paths = [archive.extractfile(m).read().decode('utf-8') for m in archive.getmembers() if m.name.endswith('/pathname')]
        result['adsArchive'] = dict(assets=len(ads_paths), includesPopup=all(any(p.endswith('/' + f) for p in ads_paths) for f in ('AdNotAvailable.prefab', 'AdNotAvailablePopup.cs', 'AdsUiInput.cs', 'link.xml')))
        result['runtime'] = run(fixture, version, 'RequestedAdsFixRuntimeValidation.Run', label + '-runtime', quit=False)
        if name == 'AdsCaller-Android':
            result['androidRegression'] = run(fixture, version, 'AdsCallerPlayModeValidation.RunPlayMode', label + '-android-regression', quit=False)
    result['passed'] = result['edit']['exit'] == 0 and not result['edit']['errors'] and any(m.startswith('ADS_FIX_EDIT_PASS') for m in result['edit']['markers']) and result.get('runtime', {}).get('exit') == 0 and any(m.startswith('ADS_FIX_RUNTIME_PASS') for m in result.get('runtime', {}).get('markers', [])) and all(result.get('standaloneArchive', {}).get(k) for k in ('complete', 'isolated')) and result.get('adsArchive', {}).get('includesPopup', False)
    if name == 'AdsCaller-Android': result['passed'] &= result.get('androidRegression', {}).get('exit') == 0 and any(m.startswith('ADS_PLAYMODE_PASS') for m in result.get('androidRegression', {}).get('markers', []))
    result['passed'] &= not result.get('runtime', {}).get('errors') and not result.get('androidRegression', {}).get('errors')
    print(json.dumps(result), flush=True)
    return result

if __name__ == '__main__':
    parser = argparse.ArgumentParser(); parser.add_argument('--generate', action='store_true'); parser.add_argument('--project', choices=NAMES); parser.add_argument('--no-input', action='store_true'); parser.add_argument('--workers', type=int, default=2)
    args = parser.parse_args()
    if args.generate: generate()
    else:
        selected = [args.project] if args.project else list(NAMES)
        results = []
        with ThreadPoolExecutor(max_workers=args.workers) as pool:
            for task in as_completed([pool.submit(validate, name, args.no_input) for name in selected]):
                try: results.append(task.result())
                except Exception as exc: results.append(dict(passed=False, error=str(exc))); print(str(exc), flush=True)
                OUT.mkdir(parents=True, exist_ok=True)
                (OUT / ('results-' + (args.project or 'all') + ('-without-input' if args.no_input else '') + '.json')).write_text(json.dumps(results, indent=2))
        raise SystemExit(0 if all(r['passed'] for r in results) else 1)
