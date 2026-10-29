"""Regenerate the four current tarball deliveries using each source's saved exporter settings."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, hashlib, json, os, shutil, subprocess, tarfile
from validate_optional_firebase_versions import ROOT,SOURCES
STAMP=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
RUN=ROOT/'Validation/VersionedDelivery'/STAMP
DEST=Path('F:/Sam_HDD/Resources/Packages/Ads/Tarballs')
DRIVER='''using System; using System.IO; using System.Reflection; using UnityEngine;
public static class CurrentVersionDelivery {
public static void Run() {
var window=ScriptableObject.CreateInstance<AdsCallerPackageExporter>();
try {
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
var type=typeof(AdsCallerPackageExporter);
var format=type.GetField("exportFormat",flags);format.SetValue(window,Enum.ToObject(format.FieldType,1));
var method=type.GetMethod("ExportUpm",flags);
var kind=Enum.Parse(method.GetParameters()[0].ParameterType,Environment.GetEnvironmentVariable("ADS_DELIVERY_KIND"));
string filename=(string)type.GetMethod("GetPackageFileName",flags).Invoke(window,new[]{kind});
string output=Path.Combine(Environment.GetEnvironmentVariable("ADS_DELIVERY_ROOT"),filename);
method.Invoke(window,new object[]{kind,output});
Debug.Log("CURRENT_VERSION_DELIVERY_PASS "+output);
} finally {UnityEngine.Object.DestroyImmediate(window);}
}}
'''

def export(index):
    source=SOURCES[index];fixture=ROOT/'Validation/UP'/('s'+str(index))
    shutil.copy2(source/'UserSettings/AdsCallerPackageExporter.json',fixture/'UserSettings/AdsCallerPackageExporter.json')
    (fixture/'Assets/Editor/CurrentVersionDelivery.cs').write_text(DRIVER)
    prefs=json.loads((source/'UserSettings/AdsCallerPackageExporter.json').read_text(encoding='utf-8-sig'))
    version=prefs['packageVersion']
    if version.count('.')==1:version+='.0'
    label=prefs['mainPackageName' if index<2 else 'crossPromoPackageName']+'-v'+version+'-UPM'
    env={**os.environ,'ADS_DELIVERY_ROOT':str(RUN),'ADS_DELIVERY_KIND':'Main' if index<2 else 'CrossPromo'}
    log=RUN/(str(index)+'.log');editor='2022.3.62f3' if index==3 else '6000.0.79f1'
    proc=subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor')/editor/'Editor/Unity.exe'),'-batchmode','-nographics','-quit','-projectPath',str(fixture),'-logFile',str(log),'-executeMethod','CurrentVersionDelivery.Run'],env=env,timeout=900,creationflags=subprocess.CREATE_NO_WINDOW)
    text=log.read_text(encoding='utf-8',errors='replace')
    assert proc.returncode==0 and 'CURRENT_VERSION_DELIVERY_PASS' in text and 'error CS' not in text,text[-2000:]
    output=RUN/label;modules=[]
    for tgz in output.glob('*.tgz'):
        with tarfile.open(tgz) as archive:manifest=json.load(archive.extractfile('package/package.json'))
        assert manifest['version']==version,manifest
        assert tgz.name==manifest['name']+'-'+version+'.tgz',tgz
        assert all(v==version for n,v in manifest['dependencies'].items() if n.startswith('com.adscaller.family.'))
        modules.append(manifest['name'])
    assert len(modules)>=2
    return dict(source=str(source),output=str(output),label=label,version=version,modules=modules,preferences=prefs)

if __name__=='__main__':
    RUN.mkdir(parents=True)
    with ThreadPoolExecutor(max_workers=2) as pool:results=list(pool.map(export,range(4)))
    # Deliver only after every source exported and all versions were inspected.
    backup=DEST/('PreviousVersions-'+STAMP)
    for result in results:
        output=Path(result['output']);target=DEST/result['label']
        incoming=DEST/(result['label']+'.staging-'+STAMP)
        shutil.copytree(output,incoming)
        previous=DEST/(result['preferences']['mainPackageName' if 'main.' in ' '.join(result['modules']) else 'crossPromoPackageName']+'-v'+result['preferences']['packageVersion']+'-UPM')
        for old in {previous,target}:
            if old.exists():
                assert old.resolve().parent==DEST.resolve(),old
                backup.mkdir(exist_ok=True);shutil.move(str(old),str(backup/old.name))
        incoming.rename(target)
        result['delivered']=str(target)
        result['sha256']={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in target.iterdir() if p.is_file()}
        assert result['sha256']=={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in output.iterdir() if p.is_file()}
    (RUN/'receipt.json').write_text(json.dumps(dict(backup=str(backup),deliveries=results),indent=2))
    print('VERSIONED_DELIVERY_PASS '+str(RUN/'receipt.json'),flush=True)
