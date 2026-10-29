"""Exercise Ads Caller UPM installs with real Unity editors in disposable projects."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import argparse, json, os, shutil, subprocess, datetime
from adscaller_upm import install

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Validation/AdsCaller-Branding'
def run(project,label,unity,method=None,**env):
    log=OUT/'Logs'/(label+'.log'); log.parent.mkdir(parents=True,exist_ok=True)
    args=[str(unity),'-batchmode','-nographics','-quit','-projectPath',str(project),'-logFile',str(log)]
    if method: args+=['-executeMethod',method]
    proc=subprocess.run(args,env={**os.environ,**env},timeout=600)
    txt=log.read_text(errors='replace')
    errors=list(dict.fromkeys(line for line in txt.splitlines() if 'error CS' in line or 'ADSCALLER_VALIDATION_FAILED' in line or 'An error occurred while resolving packages' in line))
    ok=proc.returncode==0 and not errors and (method!='AdsCallerPackageValidation.Verify' or 'ADSCALLER_VALIDATION_PASS' in txt)
    result=dict(step=label,passed=ok,exitCode=proc.returncode,errors=errors,log=str(log))
    print(label,'PASS' if ok else 'FAIL',flush=True)
    if not ok: print('\n'.join(errors[:8]) or txt[-2500:],flush=True)
    return result

def prepare(project,old=False):
    (project/'Assets/Editor').mkdir(parents=True,exist_ok=True)
    shutil.copy2(ROOT/'Tools/AdsCallerPackageValidation.cs',project/'Assets/Editor/AdsCallerPackageValidation.cs')
    source=ROOT.parent/('SalonAds-CrossPromo-2022' if old else 'AdsCaller-Android')
    (project/'ProjectSettings').mkdir()
    shutil.copy2(source/'ProjectSettings/ProjectVersion.txt',project/'ProjectSettings/ProjectVersion.txt')
    manifest=json.loads((source/'Packages/manifest.json').read_text())
    manifest['dependencies']={k:v for k,v in manifest['dependencies'].items() if k.startswith('com.unity.modules.') or k=='com.unity.ugui'}
    (project/'Packages').mkdir()
    (project/'Packages/manifest.json').write_text(json.dumps(manifest,indent=2))

def main(release):
    stamp=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    cases=[('android6','android',False,False),('amazon6','amazon',False,False),('cross6',None,True,False),('combined-android6','android',True,False),('combined-amazon6','amazon',True,False),('cross2022',None,True,True)]
    def execute(case):
        name,online,cross,old=case
        project=ROOT/'Validation/GSSv'/stamp[-6:]/name; prepare(project,old)
        install(project,release,online,cross)
        version='2022.3.62f3' if old else '6000.0.79f1'
        unity=Path('C:/Program Files/Unity/Hub/Editor')/version/'Editor/Unity.exe'
        result=run(project,stamp+'-'+name,unity,'AdsCallerPackageValidation.Verify',ADSCALLER_EXPECT_MAIN='1' if online else '0',ADSCALLER_EXPECT_CROSS='1' if cross else '0',ADSCALLER_UPM='1')
        result['project']=str(project)
        return result
    results=[]
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures=[pool.submit(execute,c) for c in cases]
        for future in as_completed(futures):
            try: results.append(future.result())
            except Exception as e: results.append(dict(passed=False,error=str(e))); print(e,flush=True)
            (OUT/'upm-results.json').write_text(json.dumps(results,indent=2))
    print('ADSCALLER_UPM_MATRIX_PASS' if all(r['passed'] for r in results) else 'ADSCALLER_UPM_MATRIX_FAILED',flush=True)
    return 0 if all(r['passed'] for r in results) else 1

if __name__=='__main__':
    p=argparse.ArgumentParser(); p.add_argument('--release',type=Path,required=True)
    raise SystemExit(main(p.parse_args().release.resolve()))
