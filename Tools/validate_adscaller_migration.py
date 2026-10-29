"""Recovery, order-of-installation, legacy GUID preservation, and final-package regression checks."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import argparse, json, shutil, re, tarfile, hashlib, os
from validate_adscaller import ROOT, OUT, prepare, run
from adscaller_upm import install, write

UNITY=Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
def execute(release):
    results=[]
    def checked(project,label,method='AdsCallerPackageValidation.Verify',**env):
        r=run(project,label,UNITY,method,**env); results.append(r)
        if not r['passed']: raise RuntimeError('Failed '+label)
        return r
    # Upgrade already-passing clean projects to the exact final package revision.
    previous=json.loads((OUT/'upm-results.json').read_text())
    def upgrade(row):
        project=Path(row['project']); old=project.name=='cross2022'
        shutil.copy2(ROOT/'Tools/AdsCallerPackageValidation.cs',project/'Assets/Editor/AdsCallerPackageValidation.cs')
        online='android' if 'android' in project.name else 'amazon' if 'amazon' in project.name else None
        cross='cross' in project.name or 'combined' in project.name
        install(project,release,online,cross)
        unity=Path('C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Unity.exe') if old else UNITY
        result=run(project,'final-upgrade-'+project.name,unity,'AdsCallerPackageValidation.VerifyExisting',ADSCALLER_UPM='1')
        result['project']=str(project)
        return result
    with ThreadPoolExecutor(max_workers=2) as pool:
        for r in pool.map(upgrade,previous): results.append(r)
    if not all(r['passed'] for r in results): return results
    for label,first_online,first_cross,second_online,second_cross in [
        ('main-then-cross','android',False,None,True),('cross-then-main',None,True,'android',False)]:
        project=ROOT/'Validation/GSSv'/label
        if project.exists(): raise RuntimeError('Choose a fresh validation target: '+str(project))
        prepare(project); install(project,release,first_online,first_cross)
        checked(project,label+'-first',ADSCALLER_UPM='1')
        install(project,release,second_online,second_cross)
        # Add the missing provider while retaining existing settings.
        checked(project,label+'-combined',ADSCALLER_UPM='1')
    broken=ROOT/'Validation/GSSv/broken-before-install'
    prepare(broken)
    script=broken/'Assets/BrokenGame.cs'; write(script,'public class BrokenGame { ThisIsAnIntentionalCompileError value; }\n')
    install(broken,release,'android',True)
    expected=run(broken,'broken-before-install',UNITY)
    log=Path(expected['log']).read_text(errors='replace')
    lock=json.loads((broken/'Packages/packages-lock.json').read_text())
    if expected['passed'] or 'BrokenGame.cs' not in log: raise RuntimeError('Expected deliberate game compile failure')
    if any(n not in lock['dependencies'] for n in ('com.unity.addressables','com.unity.nuget.newtonsoft-json')): raise RuntimeError('UPM did not resolve dependencies while game scripts were broken')
    write(script,'public class BrokenGame { }\n')
    results.append(dict(step='dependencies-resolve-with-broken-game',passed=True,log=expected['log']))
    checked(broken,'broken-game-recovered',ADSCALLER_UPM='1')
    legacy=ROOT/'Validation/GSSv/legacy-upgrade'
    prepare(legacy)
    archive=ROOT/'Validation/FixValidation/AdsCaller-Android.unitypackage'
    if not archive.exists(): raise RuntimeError('Missing legacy package fixture')
    with tarfile.open(archive,'r:gz') as tar:
        members={m.name:m for m in tar.getmembers()}
        for key,member in members.items():
            if not key.endswith('/pathname'): continue
            name=tar.extractfile(member).read().decode('utf-8').strip()
            target=(legacy/name).resolve()
            if not target.is_relative_to(legacy/'Assets'): raise RuntimeError('Unsafe fixture path')
            folder=key.rsplit('/',1)[0]
            data=members.get(folder+'/asset'); meta=members.get(folder+'/asset.meta')
            if data: write(target,tar.extractfile(data).read())
            else: target.mkdir(parents=True,exist_ok=True)
            if meta: write(Path(str(target)+'.meta'),tar.extractfile(meta).read())
    config=legacy/'Assets/AdsCaller/Data/AdsCallerConfig.asset'
    data=config.read_bytes(); metadata=Path(str(config)+'.meta').read_bytes()
    scenes={p:p.read_bytes() for p in (legacy/'Assets').rglob('*.unity')}
    install(legacy,release,'android',False,True)
    if config.read_bytes()!=data or Path(str(config)+'.meta').read_bytes()!=metadata: raise RuntimeError('Legacy config changed during migration')
    if any(p.read_bytes()!=content for p,content in scenes.items()): raise RuntimeError('Legacy scene changed during migration')
    results.append(dict(step='legacy-config-and-scene-bytes-preserved',passed=True))
    checked(legacy,'legacy-upgrade',ADSCALLER_UPM='1')
    return results

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--release',type=Path,required=True);args=p.parse_args()
    results=[]
    try: results=execute(args.release.resolve())
    except Exception as e: print(str(e),flush=True); results.append(dict(passed=False,error=str(e)))
    (OUT/'migration-results.json').write_text(json.dumps(results,indent=2))
    print('ADSCALLER_MIGRATION_PASS' if results and all(r['passed'] for r in results) else 'ADSCALLER_MIGRATION_FAILED',flush=True)
    raise SystemExit(0 if results and all(r['passed'] for r in results) else 1)
