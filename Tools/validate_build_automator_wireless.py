"""Compile the complete standalone tool and exercise discovery/identity regression paths."""
from pathlib import Path
import argparse
import json
import os
import re
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/BuildAutomatorWireless'
FILES = ('Adb.cs', 'MachineSettings.cs', 'BuildController.cs')


def validate(version, baseline):
    label = version + ('-baseline' if baseline else '-fixed')
    fixture = OUT / label
    target = fixture / 'Assets/Editor/BuildAutomator'
    shutil.copytree(ROOT / 'Assets/Editor/BuildAutomator', target, dirs_exist_ok=True)
    if baseline:
        for name in FILES:
            (target / name).write_bytes(subprocess.check_output(
                ['git', 'show', 'HEAD:Assets/Editor/BuildAutomator/' + name], cwd=ROOT))
    shutil.copyfile(ROOT / 'Tools/BuildAutomatorWirelessRegression.cs', target / 'BuildAutomatorWirelessRegression.cs')
    (fixture / 'Packages').mkdir(parents=True, exist_ok=True)
    (fixture / 'Packages/manifest.json').write_text('{"dependencies":{}}')
    (fixture / 'ProjectSettings').mkdir(parents=True, exist_ok=True)
    (fixture / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: ' + version + '\n')
    # Every run starts with disposable preferences; never touch the real shared settings.
    for name in ('registry.json', 'controller.json', 'shared.json'):
        path = fixture / name
        if path.exists():
            path.unlink()
    settings = fixture / 'UserSettings/OutBuildAutomator.json'
    if settings.exists():
        settings.unlink()
    log = OUT / (label + '.log')
    unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
    result = subprocess.run([str(unity), '-batchmode', '-nographics', '-projectPath', str(fixture),
                             '-logFile', str(log), '-executeMethod', 'OutBuild.BuildAutomatorWirelessRegression.Run'],
                            env={**os.environ, 'OUT_BUILD_SETTINGS_PATH': str(fixture / 'shared.json')},
                            timeout=600, creationflags=subprocess.CREATE_NO_WINDOW)
    content = log.read_text(encoding='utf-8', errors='replace')
    summary = dict(version=version, baseline=baseline, exit=result.returncode,
                   result=re.findall(r'BUILD_AUTOMATOR_WIRELESS_RESULT checks=\d+ failed=\d+', content),
                   failures=re.findall(r'WIRELESS_FAIL [^\r\n]+', content),
                   errors=list(dict.fromkeys(re.findall(r'.*error CS[^\r\n]+', content))), log=str(log))
    (OUT / (label + '.json')).write_text(json.dumps(summary, indent=2))
    print(json.dumps(summary), flush=True)
    return summary


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--version', default='6000.0.79f1')
    parser.add_argument('--baseline', action='store_true')
    args = parser.parse_args()
    result = validate(args.version, args.baseline)
    raise SystemExit(0 if (result['failures'] if args.baseline else result['exit'] == 0 and result['result'] and not result['errors']) else 1)
