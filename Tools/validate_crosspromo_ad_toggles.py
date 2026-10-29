"""Compile both compatibility lines and run policy checks in cached disposable fixtures."""
from pathlib import Path
import json
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/CrossPromoAdToggles'

def validate(old):
    name = 'SalonAds-CrossPromo' + ('-2022' if old else '')
    source = ROOT.parent / name
    fixture = ROOT / 'Validation/RF' / ('c22' if old else 'c')
    for relative in ('Assets/AdsCaller/SalonAds/Scripts', 'Assets/AdsCaller/Scripts'):
        shutil.copytree(source / relative, fixture / relative, dirs_exist_ok=True)
    relative = 'Assets/AdsCaller/SalonAds/AdsConfiguration.asset'
    shutil.copyfile(source / relative, fixture / relative)
    shutil.copyfile(ROOT / 'Tools/CrossPromoAdToggleValidation.cs', fixture / 'Assets/Editor/CrossPromoAdToggleValidation.cs')
    version = '2022.3.62f3' if old else '6000.0.79f1'
    unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
    log = OUT / (name + '.log')
    command = [str(unity), '-batchmode', '-nographics', '-projectPath', str(fixture), '-logFile', str(log),
               '-executeMethod', 'CrossPromoAdToggleValidation.Run']
    print('Validating ' + name, flush=True)
    result = subprocess.run(command, timeout=600, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line or 'Exception:' in line))
    markers = re.findall(r'CROSSPROMO_TOGGLES_PASS assertions=\d+', text)
    report = dict(project=name, exit=result.returncode, errors=errors, markers=markers, log=str(log),
                  passed=result.returncode == 0 and not errors and bool(markers))
    (OUT / (name + '-results.json')).write_text(json.dumps(report, indent=2))
    print(json.dumps(report), flush=True)
    return report['passed']

if __name__ == '__main__':
    raise SystemExit(0 if validate('--2022' in sys.argv) else 1)
