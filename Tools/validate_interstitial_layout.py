"""Run actual interstitial prefab and lifecycle checks in isolated Unity fixtures."""
from pathlib import Path
import json
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/InterstitialLayout' / ('2022' if old else '6000')
out.mkdir(parents=True, exist_ok=True)
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Tests',
            'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
version = '2022.3.62f3' if old else '6000.0.79f1'
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
command = [str(unity), '-batchmode', '-projectPath', str(fixture), '-logFile', str(out / 'editor.log'),
           '-executeMethod', 'SalonFullscreenAdRegression.Run']
result = subprocess.run(command, timeout=600, creationflags=subprocess.CREATE_NO_WINDOW)
results = fixture / 'Validation/FullscreenAds/results.txt'
if results.exists():
    shutil.copytree(results.parent, out, dirs_exist_ok=True)
text = (out / 'editor.log').read_text(encoding='utf-8', errors='replace')
report = dict(exit=result.returncode, passed=result.returncode == 0 and 'FULLSCREEN_AD_REGRESSION_PASSED' in text,
              results=str(out / 'results.txt'), log=str(out / 'editor.log'))
(out / 'report.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report), flush=True)
raise SystemExit(0 if report['passed'] else 1)
