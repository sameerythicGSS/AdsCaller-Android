"""Add CrossPromo to the already validated disposable Amazon fixture; verify all export actions."""
from pathlib import Path
import json, os, shutil, subprocess, re
from migrate_adscaller import ROOT, write

output=ROOT/'Validation/ExporterFix'
individual=sorted(output.glob('results-TestingAmazonAds.json'),key=lambda p:p.stat().st_mtime,reverse=True)
results=json.loads((individual[0] if individual else output/'results.json').read_text())
fixture=Path(next(r['fixture'] for r in results if r.get('project')=='TestingAmazonAds' and r['passed']))
assert fixture.resolve().is_relative_to((ROOT/'Validation/EF').resolve()) or fixture.resolve().is_relative_to((output/'Fixtures').resolve())
assert not (fixture/'Temp/UnityLockfile').exists()
cross=ROOT.parent/'SalonAds-CrossPromo'
for rel in ('Assets/AddressableAssetsData','Assets/AdsCaller/SalonAds','Assets/AdsCaller/Bootstrap/CrossPromo'):
    shutil.copytree(cross/rel,fixture/rel,dirs_exist_ok=True)
    if Path(str(cross/rel)+'.meta').exists(): shutil.copy2(Path(str(cross/rel)+'.meta'),Path(str(fixture/rel)+'.meta'))
manifest=json.loads((fixture/'Packages/manifest.json').read_text())
cross_manifest=json.loads((cross/'Packages/manifest.json').read_text())
for name in ('com.unity.addressables','com.unity.nuget.newtonsoft-json','com.unity.inputsystem'):
    manifest['dependencies'][name]=cross_manifest['dependencies'][name]
write(fixture/'Packages/manifest.json',json.dumps(manifest,indent=2)+'\n')
write(fixture/'Assets/Editor/AdsCallerExporterValidation.cs',(ROOT/'Tools/AdsCallerExporterValidation.cs').read_bytes())
log=output/'Logs/combined.log'
package=output/'Packages/Combined-ExporterFix.unitypackage'
unity='C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe'
proc=subprocess.run([unity,'-batchmode','-nographics','-quit','-projectPath',str(fixture),'-logFile',str(log),'-executeMethod','AdsCallerExporterValidation.RunCombined'],env={**os.environ,'ADSCALLER_EXPORTER_FIXTURE':'1','ADSCALLER_EXPORT_OUTPUT':str(package)},timeout=600)
text=log.read_text(encoding='utf-8',errors='replace')
matched=re.search(r'EXPORTER_COMBINED_PASS assertions=(\d+)',text)
result=dict(passed=proc.returncode==0 and bool(matched) and package.exists() and 'error CS' not in text,assertions=int(matched[1]) if matched else 0,log=str(log),package=str(package))
write(output/'combined-results.json',json.dumps(result,indent=2)+'\n')
print(result)
if not result['passed']: print(text[-2500:])
raise SystemExit(0 if result['passed'] else 1)
