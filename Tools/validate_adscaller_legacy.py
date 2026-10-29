"""Check real Unity legacy package imports in both orders, including reimport preservation."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import json, os, shutil, subprocess
from validate_adscaller import ROOT, OUT, prepare, run

UNITY=Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
def validate(label,order):
    project=ROOT/'Validation/GSSv'/label; prepare(project)
    # This import driver compiles before Ads Caller is present.
    (project/'Assets/Editor/AdsCallerPackageValidation.cs').unlink()
    shutil.copy2(ROOT/'Tools/PackageValidation.cs',project/'Assets/Editor/PackageValidation.cs')
    manifest=json.loads((project/'Packages/manifest.json').read_text())
    manifest['dependencies'].update({'com.unity.addressables':'3.1.0','com.unity.nuget.newtonsoft-json':'3.2.2','com.unity.inputsystem':'1.7.0'})
    (project/'Packages/manifest.json').write_text(json.dumps(manifest,indent=2))
    results=[]; have_main=False;have_cross=False
    for i,package in enumerate(order):
        name=label+'-import-'+str(i);log=OUT/'Logs'/(name+'.log')
        args=[str(UNITY),'-batchmode','-nographics','-projectPath',str(project),'-logFile',str(log),'-executeMethod','PackageValidation.Import']
        proc=subprocess.run(args,env={**os.environ,'ADS_IMPORT_PACKAGE':str(OUT/'LegacyExports'/package)},timeout=600)
        txt=log.read_text(errors='replace')
        ok=proc.returncode==0 and 'PACKAGE_IMPORT_PASS' in txt and 'error CS' not in txt
        results.append(dict(step=name,passed=ok,log=str(log)));print(name,'PASS' if ok else 'FAIL',flush=True)
        if not ok: return results
        have_main |= package.startswith('AdsCaller-Android');have_cross |= package.startswith('SalonAds-')
        r=run(project,label+'-verify-'+str(i),UNITY,'PackageValidation.Verify',ADS_EXPECT_NETWORK='1' if have_main else '0',ADS_EXPECT_CROSS='1' if have_cross else '0',ADS_SENTINEL='set' if i==0 and have_main else 'check' if have_main and label=='legacy-main-first' else '')
        results.append(r)
        if not r['passed']: return results
    results.append(run(project,label+'-export-combined',UNITY,'PackageValidation.Export',ADS_COMPOSITION='Combined',ADS_PACKAGE_OUTPUT=str(OUT/'LegacyExports'/(label+'-combined.unitypackage'))))
    return results

if __name__=='__main__':
    main='AdsCaller-Android.unitypackage';cross='SalonAds-CrossPromo.unitypackage'
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures=[pool.submit(validate,'legacy-main-first',[main,cross,main]),pool.submit(validate,'legacy-cross-first',[cross,main,cross])]
        results=[r for future in futures for r in future.result()]
    (OUT/'legacy-results.json').write_text(json.dumps(results,indent=2))
    print('ADSCALLER_LEGACY_MATRIX_PASS' if all(r['passed'] for r in results) else 'ADSCALLER_LEGACY_MATRIX_FAILED',flush=True)
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
