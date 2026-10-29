"""Compile SDK-free/installed/removed Android compositions in a disposable Unity project."""
from pathlib import Path
import json
import os
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / 'Validation/ThirdPartySdks'
PROJECT = OUTPUT / 'project'
UNITY = Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
VENDORS = ('MaxSdk', 'GoogleMobileAds', 'AppsFlyer', 'ExternalDependencyManager')


def run(label, max_sdk, google, apps, method="ThirdPartySdkValidation.Run", marker="THIRD_PARTY_SDK_PASS", quit_editor=True):
    log = OUTPUT / (label + '.log')
    env = {**os.environ, 'ADS_EXPECT_MAX': str(int(max_sdk)),
           'ADS_EXPECT_GOOGLE': str(int(google)), 'ADS_EXPECT_APPS': str(int(apps)),
           'ADS_SDK_EXPORT': str(OUTPUT / 'export')}
    command = [str(UNITY), '-batchmode', '-nographics']
    if quit_editor:
        command.append('-quit')
    command += ['-projectPath', str(PROJECT), '-logFile', str(log), '-executeMethod', method]
    result = subprocess.run(command,
                            env=env, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = [line for line in text.splitlines() if 'error CS' in line or 'Exception:' in line]
    passed = result.returncode == 0 and marker in text and not errors
    record = dict(case=label, passed=passed, exit=result.returncode, log=str(log), errors=errors)
    print(json.dumps(record), flush=True)
    if not passed:
        raise RuntimeError(record)
    return record


def vendor(name, present):
    destination = (PROJECT / 'Assets' / name).resolve()
    assert destination.is_relative_to(OUTPUT.resolve())
    if present:
        shutil.copytree(ROOT / 'Assets' / name, destination, dirs_exist_ok=True)
        shutil.copy2(ROOT / 'Assets' / (name + '.meta'), Path(str(destination) + '.meta'))
    else:
        if destination.exists():
            shutil.rmtree(destination)
        Path(str(destination) + '.meta').unlink(missing_ok=True)


if __name__ == '__main__':
    OUTPUT.mkdir(parents=True, exist_ok=True)
    # Copy tracked first-party files from the working tree, never the local SDK installations.
    paths = subprocess.check_output(['git', '-C', str(ROOT), 'ls-files', '-z']).decode().split('\0')
    for relative in filter(None, paths):
        source = ROOT / relative
        if source.is_file():
            destination = PROJECT / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)
    shutil.copy2(ROOT / 'Tools/ThirdPartySdkValidation.cs', PROJECT / 'Assets/Editor/ThirdPartySdkValidation.cs')
    for name in VENDORS:
        vendor(name, False)
    results = [run('sdk-free', False, False, False)]
    for name in VENDORS:
        vendor(name, True)
    results.append(run('all-installed', True, True, True))
    vendor('GoogleMobileAds', False)
    results.append(run('admob-removed-saved-defines', True, False, True))
    vendor('GoogleMobileAds', True)
    vendor('MaxSdk', False)
    results.append(run('max-removed-saved-defines', False, True, True))
    for name in VENDORS:
        vendor(name, False)
    results.append(run('all-removed-saved-defines', False, False, False))
    results.append(run('sdk-free-export', False, False, False, method='ThirdPartySdkValidation.Export', marker='SDK_FREE_EXPORT_PASS'))
    results.append(run('playmode', False, False, False, method='AdsCallerPlayModeValidation.RunPlayMode', marker='ADS_PLAYMODE_PASS', quit_editor=False))
    (OUTPUT / 'results.json').write_text(json.dumps(results, indent=2))
