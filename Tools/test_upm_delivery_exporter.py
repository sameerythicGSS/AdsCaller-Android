from pathlib import Path
import shutil
from prepare_upm_delivery import ROOT, OUT, NAMES
from validate_upm_delivery import FIXTURES, run
from report_upm_delivery import payload

for index, name in enumerate(NAMES):
    fixture = FIXTURES / ('s' + str(index))
    shutil.copy2(ROOT / 'Tools/AdsCallerExporterValidation.cs', fixture / 'Assets/Editor/AdsCallerExporterValidation.cs')
    output = OUT / 'Regression' / (name + '.unitypackage'); output.parent.mkdir(exist_ok=True)
    result = run(fixture, name.endswith('2022'), 'AdsCallerExporterValidation.Run', 'exporter-controls-' + name,
                 ADSCALLER_EXPORTER_FIXTURE='1', ADSCALLER_EXPORT_OUTPUT=str(output))
    if result['passed']:
        with payload(output) as package:
            prefab = next(p for p in package.namelist() if p.endswith('/Prefabs/AdsMediator.prefab'))
            assert b'intentional local prefab edit' in package.read(prefab)
        print('CURRENT_PREFAB_EXPORT_PASS', name, flush=True)
