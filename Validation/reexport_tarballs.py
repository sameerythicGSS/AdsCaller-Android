from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, hashlib, json, os, shutil, subprocess, tarfile, zipfile

ROOT = Path(__file__).resolve().parents[1]
RUN = Path((ROOT / 'Validation/tarball-reexport-run.txt').read_text().strip())
AMAZON = ROOT.parent.parent / 'Projects_Amazon/_TestProjects'
SOURCES = [ROOT, AMAZON/'AdsCaller_Amazon', AMAZON/'AdsCaller-CrossPromo', AMAZON/'SalonAds-CrossPromo-2022']
DEST = Path('F:/Sam_HDD/Resources/Packages/Ads/Tarballs')
DRIVER = '''using System;
using System.IO;
using UnityEngine;
public static class AdsCallerReexport {
    public static void Run() {
        string output = Environment.GetEnvironmentVariable("ADS_REEXPORT_OUTPUT");
        AdsCallerPackageExporter.ExportTarballsWithCatalogForValidation(
            Environment.GetEnvironmentVariable("ADS_REEXPORT_KIND"), output,
            Environment.GetEnvironmentVariable("ADS_REEXPORT_SAMPLES") == "1",
            Environment.GetEnvironmentVariable("ADS_REEXPORT_SDKS") == "1",
            Environment.GetEnvironmentVariable("ADS_REEXPORT_CATALOG") == "1");
        if (Directory.GetFiles(output, "*.tgz").Length < 2) throw new Exception("Missing exported modules");
        Debug.Log("ADS_REEXPORT_PASS " + output);
    }
}
'''

def export(index):
    source = SOURCES[index]
    prefs = json.loads((source/'UserSettings/AdsCallerPackageExporter.json').read_text(encoding='utf-8-sig'))
    fixture = ROOT / ('Validation/UP/s' + str(index))
    assert (fixture/'Library').is_dir(), fixture
    # Refresh all source assets in the cached, disposable exporter project.
    source_assets = source/'Assets'
    fixture_assets = (fixture/'Assets').resolve()
    assert fixture_assets.is_relative_to((ROOT/'Validation/UP').resolve())
    for old in fixture_assets.rglob('*'):
        if old.is_file() and not (source_assets/old.relative_to(fixture_assets)).exists():
            old.unlink()
    shutil.copytree(source_assets, fixture_assets, dirs_exist_ok=True)
    (fixture/'Assets/Editor/AdsCallerReexport.cs').write_text(DRIVER)
    (fixture/'UserSettings').mkdir(exist_ok=True)
    shutil.copy2(source/'UserSettings/AdsCallerPackageExporter.json', fixture/'UserSettings/AdsCallerPackageExporter.json')
    key = 'mainPackageName' if index < 2 else 'crossPromoPackageName'
    label = prefs[key] + '-v' + prefs['packageVersion'] + '-UPM'
    output = RUN/label
    log = RUN/(source.name + '.log')
    version = '2022.3.62f3' if index == 3 else '6000.0.79f1'
    env = {**os.environ, 'ADS_REEXPORT_OUTPUT':str(output), 'ADS_REEXPORT_KIND':'Main' if index < 2 else 'CrossPromo'}
    for option, field in [('SAMPLES','includeSamples'),('SDKS','includeNetworkSdk'),('CATALOG','includeCatalogData')]:
        env['ADS_REEXPORT_'+option] = '1' if prefs.get(field, True) else '0'
    proc = subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor')/version/'Editor/Unity.exe'),
        '-batchmode','-nographics','-quit','-projectPath',str(fixture),'-logFile',str(log),
        '-executeMethod','AdsCallerReexport.Run'],env=env,timeout=900,creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8',errors='replace')
    errors = [line for line in text.splitlines() if 'error CS' in line or 'Exception:' in line]
    result = dict(project=source.name,output=str(output),log=str(log),exit=proc.returncode,errors=errors,options=prefs)
    assert proc.returncode == 0 and 'ADS_REEXPORT_PASS' in text, result
    modules = []
    found_copy_feature = False
    for archive in output.glob('*.tgz'):
        with tarfile.open(archive,'r:gz') as tar:
            members = tar.getmembers()
            assert all(m.isfile() and m.name.startswith('package/') and '..' not in Path(m.name).parts for m in members)
            payload = {m.name:tar.extractfile(m).read() for m in members}
            manifest = json.loads(payload['package/package.json'])
            assert archive.name == manifest['name']+'-'+manifest['version']+'.tgz'
            modules.append(manifest['name'])
            for name, data in payload.items():
                if name.endswith('/BuildAutomator/MachineSettings.cs'):
                    assert b'additionalOutputFolders' in data
                    found_copy_feature = True
    assert found_copy_feature, 'Latest Build Automator missing: '+source.name
    assert (output/'README.md').is_file()
    if (output/'ProjectAssets.unitypackage').exists():
        with tarfile.open(output/'ProjectAssets.unitypackage','r:gz') as tar:
            for member in tar:
                if member.isfile(): assert len(tar.extractfile(member).read()) == member.size
    result['modules'] = modules
    result['passed'] = True
    print(json.dumps(result),flush=True)
    return result

with ThreadPoolExecutor(max_workers=2) as pool:
    results = list(pool.map(export,range(4)))
(RUN/'results.json').write_text(json.dumps(results,indent=2))
# All four exports are verified before replacing any delivery.
backup = DEST.parent/'Backups'/('TarballReexport-'+RUN.name)
backup.mkdir(parents=True,exist_ok=True)
for result in results:
    output = Path(result['output'])
    target = DEST/output.name
    old_zip = target/(target.name+'.zip')
    if old_zip.exists():
        with zipfile.ZipFile(output/old_zip.name,'w',zipfile.ZIP_DEFLATED) as bundle:
            for path in output.iterdir():
                if path.is_file() and path.suffix != '.zip': bundle.write(path,path.name)
    incoming = DEST/(output.name+'.staging-'+RUN.name)
    shutil.copytree(output,incoming)
    if target.exists(): shutil.move(str(target),str(backup/target.name))
    try: incoming.rename(target)
    except:
        if (backup/target.name).exists(): shutil.move(str(backup/target.name),str(target))
        raise
    result['delivered'] = str(target)
    result['sha256'] = {p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in output.iterdir() if p.is_file()}
    assert result['sha256'] == {p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in target.iterdir() if p.is_file()}
(RUN/'receipt.json').write_text(json.dumps(dict(backup=str(backup),projects=results),indent=2))
print('ALL_TARBALL_REEXPORTS_PASS '+str(RUN/'receipt.json'),flush=True)
