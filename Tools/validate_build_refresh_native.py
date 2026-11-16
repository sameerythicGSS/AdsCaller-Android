from pathlib import Path
import json, os, shutil, subprocess, sys
root = Path(__file__).resolve().parents[1]
version = sys.argv[1] if len(sys.argv) > 1 else '6000.0.79f1'
fixture = root / 'Validation/BuildRefreshPause/Native' / version
target = fixture / 'Assets/Editor/BuildAutomator'
shutil.copytree(root / 'Assets/Editor/BuildAutomator', target, dirs_exist_ok=True)
shutil.copy2(root / 'Tools/BuildRefreshNativeRegression.cs', target / 'BuildRefreshNativeRegression.cs')
(fixture / 'Packages').mkdir(parents=True, exist_ok=True)
(fixture / 'Packages/manifest.json').write_text('{"dependencies":{}}')
(fixture / 'ProjectSettings').mkdir(exist_ok=True)
(fixture / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: ' + version + '\n')
log = fixture / 'editor.log'
r = subprocess.run([f'C:/Program Files/Unity/Hub/Editor/{version}/Editor/Unity.exe', '-batchmode', '-nographics',
    '-projectPath', str(fixture), '-logFile', str(log), '-executeMethod', 'OutBuild.BuildRefreshNativeRegression.Run'],
    timeout=600, creationflags=subprocess.CREATE_NO_WINDOW,
    env={**os.environ, 'OUT_BUILD_SETTINGS_PATH': str(fixture / 'settings.json')})
text = log.read_text(errors='replace')
report = {'exit': r.returncode, 'successBuild': 'BUILD_REFRESH_NATIVE_SUCCESS_PASS' in text,
          'nativeFailureRecovery': 'BUILD_REFRESH_NATIVE_FAILURE_RECOVERY_PASS' in text, 'log': str(log)}
(fixture / 'report.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report), flush=True)
raise SystemExit(0 if r.returncode == 0 and report['successBuild'] and report['nativeFailureRecovery'] else 1)
