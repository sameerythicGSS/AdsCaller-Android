"""Verify the final distributed package revision and optional Combined samples."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import json,shutil
from validate_adscaller import ROOT,OUT,run,prepare
from adscaller_upm import install

RELEASE=ROOT/'PackageExports/AdsCaller-UPM/Release-20260909'
def verify(name):
    project=next(Path(r['project']) for r in json.loads((OUT/'upm-results.json').read_text()) if Path(r['project']).name==name)
    online='android' if 'android' in name else 'amazon' if 'amazon' in name else None
    install(project,RELEASE,online,True)
    shutil.copy2(ROOT/'Tools/AdsCallerPackageValidation.cs',project/'Assets/Editor/AdsCallerPackageValidation.cs')
    version='2022.3.62f3' if name.endswith('2022') else '6000.0.79f1'
    unity=Path('C:/Program Files/Unity/Hub/Editor')/version/'Editor/Unity.exe'
    method='AdsCallerPackageValidation.VerifySample' if online else 'AdsCallerPackageValidation.Verify'
    return run(project,'release-'+name,unity,method,ADSCALLER_UPM='1')

if __name__=='__main__':
    with ThreadPoolExecutor(max_workers=2) as pool: results=list(pool.map(verify,['combined-android6','combined-amazon6','cross2022']))
    project=ROOT/'Validation/AdsCallerFixtures/tarball-branding'
    prepare(project)
    manifest=json.loads((project/'Packages/manifest.json').read_text())
    manifest['dependencies'].update({
        'com.gss.adscaller.core':'file:'+(RELEASE/'com.gss.adscaller.core@3.1.1.tgz').as_posix(),
        'com.gss.adscaller.crosspromo':'file:'+(RELEASE/'com.gss.adscaller.crosspromo@4.1.1.tgz').as_posix()})
    (project/'Packages/manifest.json').write_text(json.dumps(manifest,indent=2))
    unity=Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
    results.append(run(project,'release-tarballs',unity,'AdsCallerPackageValidation.Verify',ADSCALLER_UPM='1',ADSCALLER_EXPECT_MAIN='0',ADSCALLER_EXPECT_CROSS='1'))
    (OUT/'release-results.json').write_text(json.dumps(results,indent=2))
    print('ADSCALLER_RELEASE_PASS' if all(r['passed'] for r in results) else 'ADSCALLER_RELEASE_FAILED',flush=True)
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
