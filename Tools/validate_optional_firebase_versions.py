"""Validate release versions and Firebase-installed/removed compilation in disposable Unity projects."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, json, os, re, shutil, subprocess, tarfile, zipfile, io
ROOT=Path(__file__).resolve().parents[1]
SOURCES=[ROOT]+[ROOT.parent.parent/'Projects_Amazon/_TestProjects'/n for n in ('AdsCaller_Amazon','AdsCaller-CrossPromo','SalonAds-CrossPromo-2022')]
OUT=ROOT/'Validation/OptionalFirebaseVersions'/datetime.datetime.now().strftime('%Y%m%d-%H%M%S')

def inspect(output, version):
    with tarfile.open(output/'installer.unitypackage') as installer:
        for entry in installer:
            if entry.name.endswith('/pathname') and installer.extractfile(entry).read().endswith(b'.adscaller.bytes'):
                payload=installer.extractfile(entry.name.removesuffix('/pathname')+'/asset').read();break
        else: raise AssertionError('No installer payload')
    manifests=[]
    with zipfile.ZipFile(io.BytesIO(payload)) as envelope:
        for tgz in (output/'tarballs').glob('*.tgz'):
            with tarfile.open(tgz) as package:
                manifest=json.load(package.extractfile('package/package.json'))
                assert manifest['version']==version,manifest
                assert tgz.name==manifest['name']+'-'+version+'.tgz',tgz
                for dep,ver in manifest['dependencies'].items():
                    if dep.startswith('com.adscaller.family.'):assert ver==version,(dep,ver)
                for member in package:
                    path='packages/'+manifest['name']+'/'+member.name.removeprefix('package/')
                    assert package.extractfile(member).read()==envelope.read(path),path
                manifests.append(manifest)
    assert len(manifests)>=2
    return [p['name'] for p in manifests]

def run(index):
    source=SOURCES[index]; fixture=ROOT/'Validation/UP'/('s'+str(index))
    assert fixture.resolve().is_relative_to((ROOT/'Validation/UP').resolve())
    for relative in ('Assets/AdsCaller','Assets/MMPHandler','Assets/Editor/BuildAutomator'):
        shutil.copytree(source/relative,fixture/relative,dirs_exist_ok=True)
    # Remove the former compiled location of the archived, unused legacy manager.
    for relative in ('Assets/AdsCaller/Legacy/FirebaseManager.cs','Assets/AdsCaller/Legacy/FirebaseManager.cs.meta'):
        if not (source/relative).exists():(fixture/relative).unlink(missing_ok=True)
    shutil.copy2(source/'Assets/Editor/OutBuildAutomator.cs',fixture/'Assets/Editor/OutBuildAutomator.cs')
    shutil.copy2(ROOT/'Tools/OptionalFirebaseVersionValidation.cs',fixture/'Assets/Editor/OptionalFirebaseVersionValidation.cs')
    (fixture/'UserSettings').mkdir(exist_ok=True)
    shutil.copy2(source/'UserSettings/AdsCallerPackageExporter.json',fixture/'UserSettings/AdsCallerPackageExporter.json')
    version=json.loads((fixture/'UserSettings/AdsCallerPackageExporter.json').read_text(encoding='utf-8-sig'))['packageVersion']
    if version.count('.')==1:version+='.0'
    if index==0:
        for rel in ('Assets/Firebase','Assets/Editor Default Resources/Firebase','Assets/Plugins/iOS/Firebase','Assets/Plugins/tvOS/Firebase'):
            shutil.copytree(source/rel,fixture/rel,dirs_exist_ok=True)
        for rel in ('Assets/Plugins/Android/mainTemplate.gradle','Assets/Plugins/Android/settingsTemplate.gradle','Assets/Plugins/Android/AndroidManifest.xml'):
            shutil.copy2(source/rel,fixture/rel)
    results=[]
    for firebase in ([True,False] if index==0 else [False]):
        label=str(index)+('-firebase' if firebase else '-no-firebase');output=OUT/label;output.mkdir(parents=True)
        if index==0 and not firebase:
            # Delete only disposable vendor fixture content, leaving local SDK files intact.
            for rel in ('Assets/Firebase','Assets/Editor Default Resources/Firebase','Assets/Plugins/iOS/Firebase','Assets/Plugins/tvOS/Firebase'):
                path=fixture/rel
                if path.exists():shutil.rmtree(path)
                Path(str(path)+'.meta').unlink(missing_ok=True)
            # Reproduce the old compile deadlock with both saved symbols still present.
            p=fixture/'ProjectSettings/ProjectSettings.asset';s=p.read_text()
            s=re.sub(r'(?m)^(    (?:Android|Standalone):).*$',r'\1 ADSCALLER_FIREBASE;ADSCALLER_APPSFLYER',s);p.write_text(s)
        env={**os.environ,'ADS_VERIFY_OUTPUT':str(output),'ADS_VERIFY_ANDROID':str(int(index==0)),'ADS_VERIFY_FIREBASE':str(int(firebase)),'ADS_VERIFY_KIND':'Main' if index<2 else 'CrossPromo'}
        log=output/'editor.log';editor='2022.3.62f3' if index==3 else '6000.0.79f1'
        proc=subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor')/editor/'Editor/Unity.exe'),'-batchmode','-nographics','-quit','-projectPath',str(fixture),'-logFile',str(log),'-executeMethod','OptionalFirebaseVersionValidation.Run'],env=env,timeout=900,creationflags=subprocess.CREATE_NO_WINDOW)
        text=log.read_text(encoding='utf-8',errors='replace')
        errors=[line for line in text.splitlines() if 'error CS' in line or 'Exception:' in line]
        result=dict(project=str(source),firebase=firebase,log=str(log),exit=proc.returncode,errors=errors)
        try:
            assert proc.returncode==0 and 'OPTIONAL_FIREBASE_VERSION_PASS' in text and not errors,result
            result['modules']=inspect(output,version);result['passed']=True
        except Exception as exc:result['passed']=False;result['failure']=str(exc)
        print(json.dumps(result),flush=True);results.append(result)
        if not result['passed']:break
    return results

if __name__=='__main__':
    OUT.mkdir(parents=True)
    with ThreadPoolExecutor(max_workers=2) as pool:results=sum(pool.map(run,range(4)),[])
    (OUT/'results.json').write_text(json.dumps(results,indent=2))
    print(OUT/'results.json',flush=True)
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
