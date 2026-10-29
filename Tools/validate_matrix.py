"""Run real Unity exports/imports in disposable projects. Never mutates SDK settings in source projects."""
import os,subprocess,json,shutil,time
from pathlib import Path
P=Path(__file__).resolve().parents[1]
BASE=P.parent
OUT=P/'Validation/Migration'
UNITY=Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
DRIVER=P/'Tools/PackageValidation.cs'
results=[]

def run(project,name,method=None,**env):
    log=OUT/'Logs'/(name+'.log')
    args=[str(UNITY),'-batchmode','-nographics','-projectPath',str(project),'-logFile',str(log)]
    if method!='PackageValidation.Import': args+=['-quit']
    if method:args+=['-executeMethod',method]
    proc=subprocess.run(args,env={**os.environ,**env},timeout=600)
    text=log.read_text(errors='replace')
    errors=[line for line in text.splitlines() if 'error CS' in line or 'VALIDATION FAILED' in line or 'Core content mismatch' in line]
    ok=proc.returncode==0 and not errors
    results.append({'step':name,'exitCode':proc.returncode,'passed':ok,'errors':errors,'log':str(log)})
    (OUT/'matrix-results.json').write_text(json.dumps(results,indent=2))
    print(name, 'PASS' if ok else 'FAIL',flush=True)
    if not ok:raise RuntimeError('\n'.join(errors[:15]) or str(log))

def prepare(project):
    (project/'Assets/Editor').mkdir(parents=True,exist_ok=True)
    shutil.copy2(DRIVER,project/'Assets/Editor/PackageValidation.cs')
    (project/'Packages').mkdir(exist_ok=True)
    manifest=json.loads((P/'Packages/manifest.json').read_text())
    # Only dependencies needed by runtime providers and SDK UI; no local/network editor tooling.
    manifest['dependencies']={k:v for k,v in manifest['dependencies'].items() if k.startswith('com.unity.modules.') or k in ['com.unity.ugui','com.unity.inputsystem']}
    manifest['dependencies'].update({'com.unity.addressables':'3.1.0','com.unity.nuget.newtonsoft-json':'3.2.2'})
    (project/'Packages/manifest.json').write_text(json.dumps(manifest,indent=2))
    (project/'ProjectSettings').mkdir(exist_ok=True)
    shutil.copy2(P/'ProjectSettings/ProjectVersion.txt',project/'ProjectSettings/ProjectVersion.txt')

def main():
    cross=BASE/'SalonAds-CrossPromo'
    for source in [cross,BASE/'SalonAds-CrossPromo-2022',BASE/'TestingAmazonAds']:
        dest=source/'Assets/AdsCaller/Tests/Editor/PackageValidation.cs'
        dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(DRIVER,dest)
    run(cross,'cross-export','PackageValidation.Export',ADS_PACKAGE_OUTPUT=str(OUT/'AdsCaller-CrossPromo.unitypackage'))
    run(BASE/'TestingAmazonAds','amazon-compile')
    android=OUT/'AdsCaller-Android.unitypackage';crosspackage=OUT/'AdsCaller-CrossPromo.unitypackage'
    stamp=time.strftime('%Y%m%d-%H%M%S')
    for label,first,second in [('android-first',android,crosspackage),('cross-first',crosspackage,android)]:
        project=OUT/'CleanProjects'/stamp/label
        prepare(project)
        run(project,label+'-empty')
        run(project,label+'-import-1','PackageValidation.Import',ADS_IMPORT_PACKAGE=str(first))
        n=first==android;c=first==crosspackage
        run(project,label+'-verify-1','PackageValidation.Verify',ADS_EXPECT_NETWORK=str(int(n)),ADS_EXPECT_CROSS=str(int(c)),ADS_SENTINEL='set' if n else '')
        run(project,label+'-import-2','PackageValidation.Import',ADS_IMPORT_PACKAGE=str(second))
        run(project,label+'-verify-combined','PackageValidation.Verify',ADS_EXPECT_NETWORK='1',ADS_EXPECT_CROSS='1',ADS_SENTINEL='check' if n else 'set')
        # Reimport CrossPromo must preserve network configuration in both orders.
        run(project,label+'-reimport-cross','PackageValidation.Import',ADS_IMPORT_PACKAGE=str(crosspackage))
        run(project,label+'-verify-reimport','PackageValidation.Verify',ADS_EXPECT_NETWORK='1',ADS_EXPECT_CROSS='1',ADS_SENTINEL='check')
        run(project,label+'-reimport-android','PackageValidation.Import',ADS_IMPORT_PACKAGE=str(android))
        run(project,label+'-verify-android-reimport','PackageValidation.Verify',ADS_EXPECT_NETWORK='1',ADS_EXPECT_CROSS='1',ADS_SENTINEL='check')
        run(project,label+'-combined-export','PackageValidation.Export',ADS_COMPOSITION='Combined',ADS_PACKAGE_OUTPUT=str(OUT/(label+'-Combined.unitypackage')))
    print('MATRIX_COMPLETE',flush=True)
if __name__=='__main__':main()
