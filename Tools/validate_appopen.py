"""Run real prefab AppOpen regressions in the existing disposable Unity fixtures."""
from pathlib import Path
import json, shutil, subprocess, sys

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/AppOpen' / ('2022' if old else '6000')
out.mkdir(parents=True, exist_ok=True)
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
editor = fixture / 'Assets/BannerValidation/Editor'
shutil.copy2(ROOT / 'Tools/SalonAppOpenRegression.cs', editor / 'SalonAppOpenRegression.cs')
result_file = fixture/'Validation/AppOpen/results.txt'
if result_file.exists(): result_file.unlink()
version = '2022.3.62f3' if old else '6000.0.79f1'
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
result = subprocess.run([str(unity), '-batchmode', '-projectPath', str(fixture), '-logFile', str(out/'editor.log'),
    '-executeMethod', 'SalonAppOpenRegression.Run'], timeout=300, creationflags=subprocess.CREATE_NO_WINDOW)
if result_file.exists(): shutil.copy2(result_file, out/'results.txt')
log=(out/'editor.log').read_text(encoding='utf-8',errors='replace')
errors=[x for x in log.splitlines() if any(s in x for s in ('error CS','Exception:', 'MissingReferenceException','NullReferenceException'))]
report=dict(exit=result.returncode, passed=result.returncode==0 and 'APPOPEN_REGRESSION_PASSED' in log and not errors, errors=errors)
(out/'report.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report),flush=True)
raise SystemExit(0 if report['passed'] else 1)
