"""Exercise the shipped Pop Ad animation in disposable Unity 6/2022 projects."""
from pathlib import Path
import json
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
baseline = '--baseline' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/PopAnimation' / ('2022' if old else '6000') / ('baseline' if baseline else 'fixed')
out.mkdir(parents=True, exist_ok=True)
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
if baseline:
    rel = Path('Assets/AdsCaller/SalonAds/Scripts/Others/NativeUIPunchScaler.cs')
    original = ROOT / 'Validation/PopAnimation/originals' / source.name / rel
    if original.exists(): shutil.copy2(original, fixture / rel)
editor = fixture / 'Assets/BannerValidation/Editor'
shutil.copy2(ROOT / 'Tools/SalonPopAnimationRegression.cs', editor / 'SalonPopAnimationRegression.cs')
version = '2022.3.62f3' if old else '6000.0.79f1'
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
result = subprocess.run([str(unity), '-batchmode', '-projectPath', str(fixture), '-logFile', str(out / 'editor.log'),
                         '-executeMethod', 'SalonPopAnimationRegression.Run'], timeout=300, creationflags=subprocess.CREATE_NO_WINDOW)
results = fixture / 'Validation/PopAnimation/results.txt'
if results.exists(): shutil.copy2(results, out / 'results.txt')
log = (out / 'editor.log').read_text(encoding='utf-8', errors='replace')
errors = [line for line in log.splitlines() if any(x in line for x in ('error CS', 'Exception:', 'MissingReferenceException', 'NullReferenceException'))]
report = dict(exit=result.returncode, passed=result.returncode == 0 and 'POP_ANIMATION_REGRESSION_PASSED' in log and not errors, errors=errors)
(out / 'report.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report), flush=True)
raise SystemExit(0 if report['passed'] else 1)
