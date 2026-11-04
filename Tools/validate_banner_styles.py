"""Validate actual banner prefabs and transition lifecycle in Unity 6 and 2022 fixtures."""
from pathlib import Path
import json
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
old = '--2022' in sys.argv
source = Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-CrossPromo')
fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
out = ROOT / 'Validation/BannerStyles' / ('2022' if old else '6000')
out.mkdir(parents=True, exist_ok=True)
for rel in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/SalonAds/Tests',
            'Assets/AdsCaller/SalonAds/Prefabs', 'Assets/AdsCaller/Scripts'):
    shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
for rel in ('Assets/AdsCaller/SalonAds/AdsConfiguration.asset', 'Assets/AdsCaller/SalonAds/AdsConfiguration.asset.meta'):
    shutil.copy2(source / rel, fixture / rel)
editor = fixture / 'Assets/BannerValidation/Editor'
editor.mkdir(parents=True, exist_ok=True)
shutil.copy2(ROOT / 'Tools/SalonBannerStyleRegression.cs', editor / 'SalonBannerStyleRegression.cs')
version = '2022.3.62f3' if old else '6000.0.79f1'
unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
command = [str(unity), '-batchmode', '-projectPath', str(fixture), '-logFile', str(out / 'editor.log'),
           '-executeMethod', 'SalonBannerStyleRegression.Run']
result = subprocess.run(command, timeout=600, creationflags=subprocess.CREATE_NO_WINDOW)
results = fixture / 'Validation/BannerStyles/results.txt'
if results.exists(): shutil.copy2(results, out / 'results.txt')
text = (out / 'editor.log').read_text(encoding='utf-8', errors='replace')
errors = [line for line in text.splitlines() if any(x in line for x in ('error CS', 'Exception:', 'MissingReferenceException', 'NullReferenceException'))]
report = dict(exit=result.returncode, passed=result.returncode == 0 and 'BANNER_STYLE_REGRESSION_PASSED' in text and not errors,
              errors=errors, results=str(out / 'results.txt'), log=str(out / 'editor.log'))
(out / 'report.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report), flush=True)
raise SystemExit(0 if report['passed'] else 1)
