"""Export current legacy plugins/addons through Unity in isolated fixtures."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import datetime, hashlib, json, os, re, shutil, subprocess, tarfile

ROOT = Path(__file__).resolve().parents[1]
DEST = Path(r'F:\Sam_HDD\Resources\Packages\Ads')
STAMP = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
WORK = ROOT / 'Validation' / 'XP' / STAMP[-6:]
REPORT = DEST / ('AdsCaller-export-' + STAMP + '.json')
PY_SOURCE = 'Assets/AdsCaller/Scripts/Core/AdsMediator.cs'

DRIVER = r'''
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public static class CurrentReleaseExport {
    public static void Run() {
        string output = Environment.GetEnvironmentVariable("ADS_RELEASE_OUTPUT");
        string composition = Environment.GetEnvironmentVariable("ADS_RELEASE_COMPOSITION");
        Type exporter = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("AdsCallerPackageExporter")).First(t => t != null);
        exporter.GetMethod("ExportForValidation").Invoke(null, new object[] { composition, output, true, composition == "Main" });
        if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new Exception("Export is missing: " + output);
        if (Environment.GetEnvironmentVariable("ADS_RELEASE_ADDONS") == "1") {
            string addonDir = Path.GetDirectoryName(output);
            string suffix = Environment.GetEnvironmentVariable("ADS_RELEASE_SUFFIX");
            ExportAddon(addonDir, "AdsCaller-Firebase-Adapter-" + suffix, new[] { "Assets/AdsCaller/Scripts/Providers/Android/Optional/Firebase" });
            ExportAddon(addonDir, "AdsCaller-AppsFlyer-Adapter-" + suffix, new[] { "Assets/AdsCaller/Scripts/Providers/Android/Optional/AppsFlyer" });
            ExportAddon(addonDir, "AdsCaller-ProjectReporter-" + suffix, new[] { "Assets/AdsCaller/Editor/ProjectReporter" });
            ExportAddon(addonDir, "BuildAutomator-v2.5.1-" + suffix, new[] { "Assets/Editor/BuildAutomator", "Assets/Editor/OutBuildAutomator.cs" });
        }
        Debug.Log("CURRENT_RELEASE_EXPORT_PASS " + output);
    }
    private static void ExportAddon(string folder, string name, string[] paths) {
        foreach (string path in paths) if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path))) throw new Exception("Missing addon asset: " + path);
        string output = Path.Combine(folder, name + ".unitypackage");
        if (File.Exists(output)) throw new Exception("Refusing to overwrite " + output);
        AssetDatabase.ExportPackage(paths, output, ExportPackageOptions.Recurse);
        if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new Exception("Missing addon export: " + output);
    }
}
'''

def asset_array(text, name):
    match = re.search(r'string\[\]\s+' + name + r'\s*=\s*\{(.*?)\};', text, re.S)
    if not match:
        raise RuntimeError('Missing exporter array: ' + name)
    return re.findall(r'"(Assets/[^\"]+)"', match[1])

def copy_asset(source, fixture, relative):
    src = source / relative
    dst = fixture / relative
    if not src.exists():
        raise RuntimeError('Missing asset: ' + str(src))
    dst.parent.mkdir(parents=True, exist_ok=True)
    if src.is_dir():
        shutil.copytree(src, dst, dirs_exist_ok=True)
    else:
        shutil.copy2(src, dst)
    meta = Path(str(src) + '.meta')
    if meta.exists():
        shutil.copy2(meta, Path(str(dst) + '.meta'))
    for ancestor in src.parents:
        if ancestor == source or ancestor == source / 'Assets':
            break
        ancestor_meta = Path(str(ancestor) + '.meta')
        if ancestor_meta.exists():
            target_meta = fixture / ancestor_meta.relative_to(source)
            target_meta.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(ancestor_meta, target_meta)

def prepare(project_name, short_name, composition):
    source = ROOT.parent / project_name
    fixture = WORK / short_name
    preferences = json.loads((source / 'UserSettings/AdsCallerPackageExporter.json').read_text())
    name_key = 'mainPackageName' if composition == 'Main' else 'crossPromoPackageName'
    package = DEST / (preferences[name_key] + '-v' + preferences['packageVersion'] + '-' + STAMP + '.unitypackage')
    if package.exists():
        raise RuntimeError('Refusing to overwrite ' + str(package))
    exporter = (source / 'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs').read_text()
    mapping = json.loads((source / 'Tools/adscaller-moves.json').read_text())
    roots = asset_array(exporter, 'CoreAssets')
    core_manifest = json.loads((source / 'Assets/AdsCaller/CoreRelease.json').read_text())
    roots += [entry['path'] for entry in core_manifest['files']]
    if composition == 'Main':
        module = source / 'Assets/AdsCaller/AndroidNetworkModule.json'
        if module.exists():
            network = json.loads(module.read_text())
            roots += network['assets'] + network['sdks']
        else:
            roots += asset_array(exporter, 'AmazonNetworkAssets') + asset_array(exporter, 'AmazonNetworkSdkAssets')
        roots += [path for path in asset_array(exporter, 'NetworkSampleAssets') if (source / mapping.get(path, path)).exists()]
    else:
        roots += asset_array(exporter, 'CrossPromoAssets')
        roots += [path for path in asset_array(exporter, 'CrossPromoSampleAssets') if (source / mapping.get(path, path)).exists()]
    for relative in sorted(set(mapping.get(path, path) for path in roots)):
        copy_asset(source, fixture, relative)
    # Use only Unity dependencies needed by the exported composition.
    manifest = json.loads((source / 'Packages/manifest.json').read_text())
    keep = {'com.unity.ugui', 'com.unity.inputsystem', 'com.unity.addressables', 'com.unity.nuget.newtonsoft-json'}
    manifest['dependencies'] = {key: value for key, value in manifest['dependencies'].items() if key.startswith('com.unity.modules.') or key in keep}
    (fixture / 'Packages').mkdir(parents=True, exist_ok=True)
    (fixture / 'Packages/manifest.json').write_text(json.dumps(manifest, indent=2))
    shutil.copytree(source / 'ProjectSettings', fixture / 'ProjectSettings')
    # Analytics SDKs are separately installed addons, so disable their source-project
    # symbols in this SDK-free export fixture before the initial compilation.
    settings = fixture / 'ProjectSettings/ProjectSettings.asset'
    settings.write_text(re.sub(r'ADSCALLER_(?:FIREBASE|APPSFLYER);?', '', settings.read_text()))
    (fixture / 'Assets/Editor/CurrentReleaseExport.cs').write_text(DRIVER)
    return dict(source=str(source), fixture=str(fixture), composition=composition, package=str(package),
                unity='2022.3.62f3' if project_name.endswith('2022') else '6000.0.79f1', addons=project_name == 'AdsCaller-Android')

def export(job):
    fixture = Path(job['fixture'])
    log = WORK / (fixture.name + '.log')
    editor = Path('C:/Program Files/Unity/Hub/Editor') / job['unity'] / 'Editor/Unity.exe'
    env = dict(os.environ, ADS_RELEASE_OUTPUT=job['package'], ADS_RELEASE_COMPOSITION=job['composition'],
               ADS_RELEASE_ADDONS='1' if job['addons'] else '0', ADS_RELEASE_SUFFIX=STAMP)
    print('EXPORT_START ' + Path(job['source']).name, flush=True)
    process = subprocess.run([str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture),
                              '-logFile', str(log), '-executeMethod', 'CurrentReleaseExport.Run'], env=env, timeout=1200)
    content = log.read_text(encoding='utf-8', errors='replace')
    errors = [line for line in content.splitlines() if 'error CS' in line or 'Package preflight failed' in line or 'Missing Core file' in line]
    passed = process.returncode == 0 and 'CURRENT_RELEASE_EXPORT_PASS' in content and not errors
    result = dict(job, log=str(log), exitCode=process.returncode, passed=passed, errors=errors)
    print('EXPORT_' + ('PASS ' if passed else 'FAIL ') + Path(job['source']).name, flush=True)
    if not passed:
        print(content[-4500:], flush=True)
    return result

def inspect(package, source=None):
    with tarfile.open(package, 'r:gz') as archive:
        members = {member.name.removeprefix('./'): member for member in archive.getmembers()}
        paths = {}
        for key, member in members.items():
            if key.endswith('/pathname'):
                path = archive.extractfile(member).read().decode('utf-8-sig').strip('\0\r\n')
                paths[path] = key.rsplit('/', 1)[0]
        if not paths:
            raise RuntimeError('Empty package: ' + str(package))
        for path in paths:
            if '/Legacy/' in path or path.startswith('Assets/AdsCaller/Tests/') or path.endswith(('google-services.json', 'GoogleService-Info.plist')):
                raise RuntimeError('Unexpected project-specific asset: ' + path)
        if source:
            member = members[paths[PY_SOURCE] + '/asset']
            data = archive.extractfile(member).read()
            if data != (Path(source) / PY_SOURCE).read_bytes():
                raise RuntimeError('Mediator source mismatch: ' + str(package))
            method = data.decode('utf-8-sig').split('public void ShowRewardedAd(Action success, Action failure = null)', 1)[1].split('private void TryShowRewarded', 1)[0]
            if method.index('if (bypassRewardedAd)') > method.index('if (adsMode == EnumsJar_Salon.AdsMode.None)'):
                raise RuntimeError('Bypass fix missing: ' + str(package))
        return dict(file=str(package), bytes=package.stat().st_size, sha256=hashlib.sha256(package.read_bytes()).hexdigest(), assets=len(paths), rewardedBypassFixVerified=bool(source))

def main():
    DEST.mkdir(parents=True, exist_ok=True)
    WORK.mkdir(parents=True, exist_ok=False)
    jobs = [prepare(*args) for args in [('AdsCaller-Android', 'a', 'Main'), ('TestingAmazonAds', 'm', 'Main'),
             ('SalonAds-CrossPromo', 'c', 'CrossPromo'), ('SalonAds-CrossPromo-2022', 'c22', 'CrossPromo')]]
    results = []
    with ThreadPoolExecutor(max_workers=2) as pool:
        for future in as_completed([pool.submit(export, job) for job in jobs]):
            results.append(future.result())
            REPORT.write_text(json.dumps(dict(exports=results), indent=2))
    if not all(result['passed'] for result in results):
        raise RuntimeError('An export failed; see ' + str(REPORT))
    finalize(results)

def finalize(results):
    artifacts = [inspect(Path(result['package']), result['source']) for result in results]
    artifacts += [inspect(package) for package in sorted(DEST.glob('*-' + STAMP + '.unitypackage')) if str(package) not in {result['package'] for result in results}]
    if len(artifacts) != 8:
        raise RuntimeError('Expected four plugins and four addons, found ' + str(len(artifacts)))
    REPORT.write_text(json.dumps(dict(created=STAMP, exports=results, packages=artifacts, verified=True), indent=2))
    notes = DEST / ('AdsCaller-export-' + STAMP + '-README.txt')
    notes.write_text('Ads Caller current source exports: ' + STAMP + '\n\n' + '\n'.join(Path(a['file']).name for a in artifacts) +
                    '\n\nChoose Android or Amazon as the Online provider. Use the CrossPromo export matching Unity 6 or Unity 2022.3.\n' +
                    'Online packages include bundled MAX/EDM (Android also includes AdMob/UMP). Samples and shared Core/tools are included.\n' +
                    'Legacy CrossPromo exports require Addressables, Newtonsoft JSON and the configured input backend before import.\n' +
                    'Firebase and AppsFlyer addon packages contain Ads Caller integration adapters; install the respective external SDK separately.\n' +
                    'Analytics adapters require Ads Caller Android/Core. Project Reporter requires Ads Caller Core. Build Automator is independent.\n' +
                    'All four plugin archives were checked against the latest AdsMediator source, including Rewarded Bypass with Ads Mode None.\n')
    print('ALL_EXPORTS_VERIFIED ' + str(REPORT), flush=True)

if __name__ == '__main__':
    import sys
    if len(sys.argv) == 3 and sys.argv[1] == '--resume':
        REPORT = Path(sys.argv[2])
        STAMP = REPORT.stem.removeprefix('AdsCaller-export-')
        previous = json.loads(REPORT.read_text())['exports']
        WORK = Path(previous[0]['fixture']).parent
        for i, job in enumerate(previous):
            if not job['passed']:
                settings = Path(job['fixture']) / 'ProjectSettings/ProjectSettings.asset'
                settings.write_text(re.sub(r'ADSCALLER_(?:FIREBASE|APPSFLYER);?', '', settings.read_text()))
                previous[i] = export(job)
                REPORT.write_text(json.dumps(dict(exports=previous), indent=2))
        if not all(job['passed'] for job in previous):
            raise RuntimeError('An export still failed; see ' + str(REPORT))
        finalize(previous)
    else:
        main()
