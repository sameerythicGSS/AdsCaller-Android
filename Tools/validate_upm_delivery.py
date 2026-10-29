"""Actual Unity fresh-import/upgrade tests using unitypackage imports, not an external package installer."""
from pathlib import Path
import argparse, hashlib, json, os, shutil, subprocess, tarfile, zipfile, io, uuid
from prepare_upm_delivery import ROOT, OUT, NAMES

PYTHON = Path(os.sys.executable)
FIXTURES = ROOT / 'Validation/UP'
UNITY_ROOT = Path('C:/Program Files/Unity/Hub/Editor')
RESULTS = OUT / 'results.json'

def run(project, old, method, label, quit=True, **env):
    log = OUT / 'Logs' / (label + '.log'); log.parent.mkdir(parents=True, exist_ok=True)
    args = [str(UNITY_ROOT / ('2022.3.62f3' if old else '6000.0.79f1') / 'Editor/Unity.exe'), '-batchmode', '-nographics',
            '-projectPath', str(project), '-logFile', str(log), '-executeMethod', method]
    if quit: args.append('-quit')
    proc = subprocess.run(args, env={**os.environ, **env}, timeout=900, creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = list(dict.fromkeys(line for line in text.splitlines() if any(x in line for x in ('error CS', 'DELIVERY_IMPORT_TIMEOUT', 'ADSCALLER_VALIDATION_FAILED', 'Aborting batchmode', '[Ads Caller Installer] Recovery error', '[Ads Caller Installer] Could', 'Exception:'))))
    # Existing Unity 2022 Android tooling can race a stopped ADB process during startup.
    errors = [e for e in errors if 'Cannot process request because the process' not in e]
    markers = [line for line in text.splitlines() if any(x in line for x in ('DELIVERY_EXPORT_PASS','DELIVERY_IMPORT_PASS','ADSCALLER_VALIDATION_PASS','ADSCALLER_EXISTING_PASS','PROVIDER_MANAGER_PASS','PROVIDER_MANAGER_REMOVAL_PASS','PROVIDER_MANAGER_RELOAD_PASS','ADS_FIX_RUNTIME_PASS','EXPORTER_VALIDATION_PASS','DELIVERY_DIAGNOSE_PASS'))]
    result = dict(step=label, exit=proc.returncode, passed=proc.returncode == 0 and bool(markers) and not errors, markers=markers, errors=errors, log=str(log))
    existing = json.loads(RESULTS.read_text()) if RESULTS.exists() else []
    existing.append(result); RESULTS.write_text(json.dumps(existing, indent=2))
    print(label, 'PASS' if result['passed'] else 'FAIL', flush=True)
    if not result['passed']: print('\n'.join(errors[:12]) or text[-2200:], flush=True)
    return result

def export(name):
    source = ROOT.parent / name
    fixture = FIXTURES / ('s' + str(NAMES.index(name)))
    if not fixture.exists():
        for folder in ('Assets','Packages','ProjectSettings'): shutil.copytree(source / folder, fixture / folder)
    else:
        # Refresh just changed shared tools in a reusable isolated source fixture.
        from prepare_upm_delivery import SHARED
        for relative in SHARED + ['Assets/AdsCaller/CoreRelease.json','Assets/AdsCaller/AdsCaller-UPM-Guide.md','Assets/AdsCaller/Package-Composition.md']:
            target = fixture / relative; target.parent.mkdir(parents=True, exist_ok=True); shutil.copy2(source / relative, target)
            if Path(str(source / relative) + '.meta').exists(): shutil.copy2(Path(str(source / relative) + '.meta'), Path(str(target) + '.meta'))
    (fixture / 'Assets/Editor').mkdir(exist_ok=True)
    shutil.copy2(ROOT / 'Tools/UpmDeliveryDriver.cs', fixture / 'Assets/Editor/UpmDeliveryDriver.cs')
    package = OUT / 'Packages' / (name + '.unitypackage'); package.parent.mkdir(parents=True, exist_ok=True)
    kind = 'Main' if name in NAMES[:2] else 'CrossPromo'
    result = run(fixture, name.endswith('2022'), 'UpmDeliveryDriver.Export', 'export-' + name, ADS_COMPOSITION=kind, ADS_OUTPUT=str(package))
    if result['passed']: inspect(package)
    return result

def inspect(package):
    with tarfile.open(package, 'r:gz') as archive:
        paths = {m.name.split('/')[0]: archive.extractfile(m).read().decode() for m in archive.getmembers() if m.name.endswith('/pathname')}
        assert len(paths) == 3 and all(p.startswith('Assets/AdsCallerInstaller/') for p in paths.values()), paths
        key = next(k for k,v in paths.items() if v.endswith('.bytes'))
        with zipfile.ZipFile(io.BytesIO(archive.extractfile(key + '/asset').read())) as payload:
            manifests = [json.loads(payload.read(n)) for n in payload.namelist() if n.startswith('packages/') and n.count('/') == 2 and n.endswith('/package.json')]
            assert all(m['name'].startswith('com.adscaller.family.') and m['author']['name'] == 'Sameer Khan' for m in manifests)
            cross = next((m for m in manifests if m['name'].endswith('cross-promo')), None)
            if cross: assert 'com.unity.addressables' in cross['dependencies'] and 'com.unity.nuget.newtonsoft-json' in cross['dependencies']
    print('ENVELOPE_AUDIT_PASS', package.name, flush=True)

def prepare(name, old=False):
    project = FIXTURES / name
    if project.exists(): return project
    for folder in ('Assets/Editor','Packages','ProjectSettings'): (project / folder).mkdir(parents=True, exist_ok=True)
    (project / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: ' + ('2022.3.62f3' if old else '6000.0.79f1') + '\n')
    source = ROOT.parent / ('SalonAds-CrossPromo-2022' if old else 'AdsCaller-Android')
    deps = {k:v for k,v in json.loads((source / 'Packages/manifest.json').read_text())['dependencies'].items() if k.startswith('com.unity.modules.')}
    deps['com.unity.ugui'] = '1.0.0' if old else '2.0.0'
    (project / 'Packages/manifest.json').write_text(json.dumps({'dependencies':deps}, indent=2))
    shutil.copy2(ROOT / 'Tools/UpmDeliveryDriver.cs', project / 'Assets/Editor/UpmDeliveryDriver.cs')
    return project

def import_package(project, name, label, package_file=None, **extra):
    shutil.copy2(ROOT / 'Tools/UpmDeliveryDriver.cs', project / 'Assets/Editor/UpmDeliveryDriver.cs')
    package = package_file or OUT / 'Packages' / (name + '.unitypackage')
    snapshot = OUT / 'Inputs' / uuid.uuid4().hex[:8] / package.name
    snapshot.parent.mkdir(parents=True); shutil.copy2(package, snapshot); package = snapshot
    result = run(project, name.endswith('2022'), 'UpmDeliveryDriver.Import', label, quit=False,
               ADS_DELIVERY_IMPORT='1', ADS_DELIVERY_TOKEN=uuid.uuid4().hex, ADS_PACKAGE=str(package), **extra)
    if result['passed']:
        with tarfile.open(package, 'r:gz') as archive:
            paths = {m.name.split('/')[0]: archive.extractfile(m).read().decode() for m in archive.getmembers() if m.name.endswith('/pathname')}
            key = next(k for k,v in paths.items() if v.endswith('.bytes'))
            with zipfile.ZipFile(io.BytesIO(archive.extractfile(key + '/asset').read())) as payload:
                for entry in payload.namelist():
                    if entry.startswith('packages/') and entry.endswith('.cs'):
                        target = project / ('Packages/' + entry.removeprefix('packages/'))
                        if not target.is_file() or target.read_bytes() != payload.read(entry):
                            result['passed'] = False
                            result['errors'].append('Imported script differs from delivery: ' + entry)
        result['scriptBytesVerified'] = result['passed']
        saved = json.loads(RESULTS.read_text()); saved.append(result); RESULTS.write_text(json.dumps(saved, indent=2))
        print('INSTALLED_SCRIPT_BYTES_PASS' if result['passed'] else 'INSTALLED_SCRIPT_BYTES_FAILED', label, flush=True)
    return result

def verify(project, old, label, existing=False, **env):
    shutil.copy2(ROOT / 'Tools/AdsCallerPackageValidation.cs', project / 'Assets/Editor/AdsCallerPackageValidation.cs')
    return run(project, old, 'AdsCallerPackageValidation.' + ('VerifyExisting' if existing else 'Verify'), label, ADSCALLER_UPM='1', **env)

def fresh(name):
    short = ('fa','fm','fc','fc22')[NAMES.index(name)]
    project = prepare(short, name.endswith('2022'))
    if not import_package(project, name, 'fresh-' + name)['passed']: return
    if not verify(project, name.endswith('2022'), 'setup-' + name)['passed']: return
    if not import_package(project, name, 'upgrade-' + name)['passed']: return
    verify(project, name.endswith('2022'), 'preserve-' + name, existing=True)

def integration():
    for label, names in [('verified-android-cross', (NAMES[0], NAMES[2])), ('verified-cross-amazon', (NAMES[2], NAMES[1]))]:
        project = prepare('fac' if label == 'verified-android-cross' else 'fca')
        for index, name in enumerate(names):
            if not import_package(project, name, label + '-add-' + str(index))['passed']: break
        else:
            if not verify(project, False, label + '-setup', ADSCALLER_EXPECT_MAIN='1', ADSCALLER_EXPECT_CROSS='1')['passed']: continue
            if not import_package(project, names[0], label + '-upgrade-one')['passed']: continue
            verify(project, False, label + '-preserve', existing=True)
            run(project, False, 'UpmDeliveryDriver.Export', label + '-combined-export', ADS_COMPOSITION='Combined', ADS_OUTPUT=str(OUT / 'Packages' / (label + '-Combined.unitypackage')))
            shutil.copy2(ROOT / 'Tools/RequestedAdsFixRuntimeValidation.cs', project / 'Assets/RequestedAdsFixRuntimeValidation.cs')
            run(project, False, 'RequestedAdsFixRuntimeValidation.Run', label + '-runtime', quit=False)
            shutil.copy2(ROOT / 'Tools/ProviderManagerValidation.cs', project / 'Assets/Editor/ProviderManagerValidation.cs')
            driver = project / 'Assets/Editor/ProviderManagerValidation.cs'
            driver.write_text(driver.read_text().replace('.crosspromo', '.cross-promo').replace('com.gss.adscaller.sdk.', 'com.adscaller.family.sdk.')
                .replace('manifest.Contains("com.gss.adscaller.core")', 'Directory.Exists("Packages/com.adscaller.family.core")'))
            (project / 'Assets/GameProviderDependency.cs').write_text('// Disposable provider-removal test.\n')
            (project / 'Assets/Plugins/Android').mkdir(parents=True, exist_ok=True)
            (project / 'Assets/Plugins/Android/mainTemplate.gradle').write_text("// Disposable native dependency fixture.\ndependencies {\n    implementation 'com.applovin:applovin-sdk:13.5.1'\n    implementation 'com.other.game:unrelated-sdk:1.2.3'\n}\n")
            removal = 'cross' if label == 'verified-android-cross' else 'online'
            if run(project, False, 'ProviderManagerValidation.Verify', label + '-provider-manager', ADSCALLER_PROVIDER_FIXTURE='1', ADSCALLER_REMOVE_PROVIDER=removal)['passed']:
                if run(project, False, 'ProviderManagerValidation.Remove', label + '-remove', ADSCALLER_PROVIDER_FIXTURE='1', ADSCALLER_REMOVE_PROVIDER=removal)['passed']:
                    run(project, False, 'ProviderManagerValidation.AfterReload', label + '-remove-reload', ADSCALLER_PROVIDER_FIXTURE='1', ADSCALLER_REMOVE_PROVIDER=removal)

def legacy():
    for name in (NAMES[0], NAMES[3]):
        old = name.endswith('2022')
        project = prepare('fl22' if old else 'fl', old)
        source = ROOT.parent / name
        roots = ['AdsCaller', 'MMPHandler', 'Editor/BuildAutomator', 'MaxSdk', 'ExternalDependencyManager', 'GoogleMobileAds',
                 'Plugins/Android/googlemobileads-unity.aar', 'Plugins/Android/GoogleMobileAdsPlugin.androidlib', 'Editor/OutBuildAutomator.cs']
        if not (project / 'legacy-seeded.txt').exists():
            for root in roots:
                src = source / 'Assets' / root; dst = project / 'Assets' / root
                if not src.exists(): continue
                dst.parent.mkdir(parents=True, exist_ok=True)
                if src.is_dir(): shutil.copytree(src, dst, ignore=shutil.ignore_patterns('Tests', 'Legacy'), dirs_exist_ok=True)
                else: shutil.copy2(src, dst)
                if Path(str(src) + '.meta').exists(): shutil.copy2(Path(str(src) + '.meta'), Path(str(dst) + '.meta'))
            # CrossPromo's old Assets layout needs its dependencies before it can run its legacy setup.
            unused = (project / 'Assets/AdsCaller/Legacy').resolve()
            assert unused.is_relative_to(FIXTURES.resolve())
            if unused.exists():
                target = project / 'Library/ExcludedLegacySource'
                assert target.resolve().is_relative_to(FIXTURES.resolve())
                target.parent.mkdir(parents=True, exist_ok=True); shutil.move(unused, target)
            if old:
                path = project / 'Packages/manifest.json'; manifest = json.loads(path.read_text())
                source_manifest = json.loads((source / 'Packages/manifest.json').read_text())
                manifest['dependencies'] = {k:v for k,v in source_manifest['dependencies'].items() if k.startswith('com.unity.modules.')}
                manifest['dependencies']['com.unity.ugui'] = '1.0.0'
                manifest['dependencies'].update({'com.unity.addressables':'1.29.0','com.unity.nuget.newtonsoft-json':'3.2.2'})
                path.write_text(json.dumps(manifest, indent=2))
                (project / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 2022.3.62f3\n')
            if not verify(project, old, 'legacy-seed-' + name)['passed']: continue
            (project / 'legacy-seeded.txt').write_text('Disposable legacy fixture.\n')
        configs = {p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                   for p in (project / 'Assets/AdsCaller').rglob('*.asset') if any(part in p.parts for part in ('Data','Database')) or p.name == 'AdsConfiguration.asset'}
        if not import_package(project, name, 'legacy-upgrade-' + name)['passed']: continue
        verify(project, old, 'legacy-preserve-' + name, existing=True)
        assert all((project / rel).exists() and hashlib.sha256((project / rel).read_bytes()).hexdigest() == digest for rel,digest in configs.items()), 'Legacy configuration contents changed'
        print('LEGACY_CONFIG_BYTES_PASS', name, len(configs), flush=True)
        if import_package(project, name, 'legacy-reimport-' + name)['passed']:
            verify(project, old, 'legacy-reimport-preserve-' + name, existing=True)

def final_upgrades():
    for name, short in zip(NAMES, ('fa','fm','fc','fc22')):
        project = FIXTURES / short
        old = name.endswith('2022')
        shutil.copy2(ROOT / 'Tools/UpmDeliveryDriver.cs', project / 'Assets/Editor/UpmDeliveryDriver.cs')
        if not import_package(project, name, 'final-import-' + name)['passed']: continue
        if not verify(project, old, 'final-preserve-' + name, existing=True)['passed']: continue
        output = OUT / 'Packages' / ('Reexport-' + name + '.unitypackage')
        kind = 'Main' if name in NAMES[:2] else 'CrossPromo'
        run(project, old, 'UpmDeliveryDriver.Export', 'installed-export-' + name, ADS_COMPOSITION=kind, ADS_OUTPUT=str(output))
        if name == NAMES[0]:
            import_package(project, name, 'same-session-reimport', ADS_IMPORT_REPEAT='1')
            verify(project, old, 'same-session-preserve', existing=True)

def old_upm():
    project = prepare('fo')
    release = ROOT / 'Validation/ProviderManager/Release8'
    if not (project / 'old-upm-seeded.txt').exists():
        subprocess.run([str(PYTHON), str(release / 'adscaller_upm.py'), 'install', '--project', str(project), '--release', str(release), '--online', 'android', '--crosspromo'], check=True)
        if not verify(project, False, 'old-upm-seed')['passed']: return
        (project / 'old-upm-seeded.txt').write_text('Disposable previous UPM fixture.\n')
    for index, name in enumerate((NAMES[0], NAMES[2])):
        if not import_package(project, name, 'old-upm-upgrade-' + str(index))['passed']: return
        if not verify(project, False, 'old-upm-preserve-' + str(index), existing=True)['passed']: return
    assert 'com.gss.adscaller.' not in (project / 'Packages/manifest.json').read_text()
    assert not any(p.name.startswith('com.gss.adscaller.') for p in (project / 'Packages').iterdir())
    print('OLD_UPM_FAMILY_MIGRATION_PASS', flush=True)

if __name__ == '__main__':
    parser=argparse.ArgumentParser(); parser.add_argument('mode', choices=['export','fresh','all','integration','legacy','final','old-upm']); parser.add_argument('--project', choices=NAMES)
    args=parser.parse_args()
    selected = [args.project] if args.project else NAMES
    if args.mode == 'integration': integration(); raise SystemExit(0)
    if args.mode == 'legacy': legacy(); raise SystemExit(0)
    if args.mode == 'final': final_upgrades(); raise SystemExit(0)
    if args.mode == 'old-upm': old_upm(); raise SystemExit(0)
    for name in selected:
        if args.mode in ('export','all') and not export(name)['passed']: raise SystemExit(1)
        if args.mode in ('fresh','all'): fresh(name)
