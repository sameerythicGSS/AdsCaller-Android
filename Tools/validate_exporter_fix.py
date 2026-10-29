"""Compile, exercise button preflight, and export in isolated copies of all four sources."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import argparse, datetime, hashlib, json, os, re, shutil, subprocess, tarfile
from migrate_adscaller import ROOT, PROJECTS, write

OUTPUT=ROOT/'Validation/ExporterFix'
STAMP=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')

def fingerprint(project):
    return {p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in (project/'Assets/AdsCaller').rglob('*') if p.is_file() and p.suffix in ('.prefab','.asset','.meta')}

def execute(source):
    before=fingerprint(source)
    short_name={'AdsCaller-Android':'a','TestingAmazonAds':'m','SalonAds-CrossPromo':'c','SalonAds-CrossPromo-2022':'c22'}[source.name]
    # Keep native Unity/SDK paths below Windows' legacy path-length limit.
    fixture=ROOT/'Validation/EF'/STAMP[-6:]/short_name
    for folder in ('Assets','Packages','ProjectSettings'):
        shutil.copytree(source/folder,fixture/folder)
    driver=fixture/'Assets/Editor/AdsCallerExporterValidation.cs'
    write(driver,(ROOT/'Tools/AdsCallerExporterValidation.cs').read_bytes())
    version='2022.3.62f3' if source.name.endswith('2022') else '6000.0.79f1'
    unity=Path('C:/Program Files/Unity/Hub/Editor')/version/'Editor/Unity.exe'
    log=OUTPUT/'Logs'/(STAMP+'-'+source.name+'.log'); log.parent.mkdir(parents=True,exist_ok=True)
    package=OUTPUT/'Packages'/STAMP/(source.name+'.unitypackage')
    env={**os.environ,'ADSCALLER_EXPORTER_FIXTURE':'1','ADSCALLER_EXPORT_OUTPUT':str(package)}
    proc=subprocess.run([str(unity),'-batchmode','-nographics','-quit','-projectPath',str(fixture),'-logFile',str(log),'-executeMethod','AdsCallerExporterValidation.Run'],env=env,timeout=900)
    text=log.read_text(encoding='utf-8',errors='replace')
    errors=list(dict.fromkeys(line for line in text.splitlines() if 'error CS' in line or 'EXPORTER_VALIDATION_FAILED' in line))
    matched=re.search(r'EXPORTER_VALIDATION_PASS assertions=(\d+)',text)
    packaged_edit=False
    if package.exists():
        with tarfile.open(package,'r:gz') as archive:
            guid='7b34bc23d9aa1524b9c40a1cc3602f05'
            member=next(m for m in archive.getmembers() if m.name.endswith(guid+'/asset'))
            packaged_edit=b'intentional local prefab edit' in archive.extractfile(member).read()
    result=dict(project=source.name,passed=proc.returncode==0 and bool(matched) and not errors and packaged_edit and before==fingerprint(source),
                assertions=int(matched[1]) if matched else 0,exportedCurrentPrefab=packaged_edit,sourceAssetsPreserved=before==fingerprint(source),errors=errors,log=str(log),fixture=str(fixture),package=str(package))
    print(source.name,'PASS' if result['passed'] else 'FAIL',result['assertions'],flush=True)
    if not result['passed']: print('\n'.join(errors) or text[-2000:],flush=True)
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--project',choices=[p.name for p in PROJECTS])
    args=parser.parse_args()
    selected=[p for p in PROJECTS if not args.project or p.name==args.project]
    result_path=OUTPUT/('results-'+args.project+'.json' if args.project else 'results.json')
    results=[]
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures=[pool.submit(execute,project) for project in selected]
        for task in as_completed(futures):
            try: results.append(task.result())
            except Exception as exc: results.append(dict(passed=False,error=str(exc))); print(exc,flush=True)
            write(result_path,json.dumps(results,indent=2)+'\n')
    raise SystemExit(0 if len(results)==len(selected) and all(r['passed'] for r in results) else 1)
