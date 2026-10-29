"""Compile and export all four editable release sources using their matching Unity editors."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import json
from validate_adscaller import ROOT, OUT, run

def export(name):
    version='2022.3.62f3' if name.endswith('2022') else '6000.0.79f1'
    unity=Path('C:/Program Files/Unity/Hub/Editor')/version/'Editor/Unity.exe'
    project=ROOT.parent/name
    output=OUT/'LegacyExports'/(name+'.unitypackage'); output.parent.mkdir(exist_ok=True)
    return run(project,'final-source-'+name,unity,'AdsCallerPackageValidation.ExportLegacy',ADSCALLER_EXPORT_OUTPUT=str(output))

if __name__=='__main__':
    with ThreadPoolExecutor(max_workers=2) as pool:
        results=list(pool.map(export,['AdsCaller-Android','TestingAmazonAds','SalonAds-CrossPromo','SalonAds-CrossPromo-2022']))
    (OUT/'source-results.json').write_text(json.dumps(results,indent=2))
    print('ADSCALLER_SOURCES_PASS' if all(r['passed'] for r in results) else 'ADSCALLER_SOURCES_FAILED',flush=True)
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
