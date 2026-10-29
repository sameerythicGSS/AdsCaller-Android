"""Verify Android + the matching Unity 2022 CrossPromo release in a clean 2022 project."""
from pathlib import Path
import json, shutil, time
import validate_final_packages as v

v.UNITY = Path('C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Unity.exe')
v.RESULTS_PATH = v.OUT / 'unity2022-package-results.json'
source = v.P.parent / 'SalonAds-CrossPromo-2022'
# Unity 2022's Mono filesystem APIs still hit MAX_PATH for long sample filenames.
project = v.P / 'Validation' / ('U2022-' + time.strftime('%Y%m%d-%H%M%S'))
for folder in ['Assets/Editor', 'Packages', 'ProjectSettings']: (project / folder).mkdir(parents=True, exist_ok=True)
shutil.copy2(v.P / 'Tools/PackageValidation.cs', project / 'Assets/Editor/PackageValidation.cs')
shutil.copy2(source / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
manifest = json.loads((source / 'Packages/manifest.json').read_text())
manifest['dependencies'] = {k: value for k, value in manifest['dependencies'].items() if k.startswith('com.unity.modules.') or k in ['com.unity.ugui', 'com.unity.textmeshpro', 'com.unity.addressables', 'com.unity.nuget.newtonsoft-json', 'com.unity.inputsystem']}
(project / 'Packages/manifest.json').write_text(json.dumps(manifest, indent=2))
android = v.OUT / 'AdsCaller-Android.unitypackage'
cross = v.OUT / 'AdsCaller-CrossPromo-2022.unitypackage'
v.run(project, 'unity2022-import-android', 'PackageValidation.Import', ADS_IMPORT_PACKAGE=str(android))
v.run(project, 'unity2022-verify-android', 'PackageValidation.Verify', ADS_EXPECT_NETWORK='1', ADS_EXPECT_CROSS='0', ADS_SENTINEL='set')
v.run(project, 'unity2022-import-cross', 'PackageValidation.Import', ADS_IMPORT_PACKAGE=str(cross))
v.run(project, 'unity2022-verify-combined', 'PackageValidation.Verify', ADS_EXPECT_NETWORK='1', ADS_EXPECT_CROSS='1', ADS_SENTINEL='check')
v.run(project, 'unity2022-reimport-android', 'PackageValidation.Import', ADS_IMPORT_PACKAGE=str(android))
v.run(project, 'unity2022-verify-upgrade', 'PackageValidation.Verify', ADS_EXPECT_NETWORK='1', ADS_EXPECT_CROSS='1', ADS_SENTINEL='check')
v.run(project, 'unity2022-export-combined', 'PackageValidation.Export', ADS_COMPOSITION='Combined', ADS_PACKAGE_OUTPUT=str(v.OUT / 'unity2022-Combined.unitypackage'))
print('UNITY2022_PACKAGES_PASS', flush=True)
