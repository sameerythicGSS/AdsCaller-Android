"""Audit final deliveries, source preservation and the latest Unity validation results."""
from pathlib import Path
import hashlib, io, json, re, shutil, tarfile, zipfile
from prepare_upm_delivery import ROOT, OUT, NAMES, SHARED

def payload(package):
    with tarfile.open(package, 'r:gz') as tar:
        names = {m.name.split('/')[0]:tar.extractfile(m).read().decode() for m in tar.getmembers() if m.name.endswith('/pathname')}
        key = next(k for k,v in names.items() if v.endswith('.bytes'))
        return zipfile.ZipFile(io.BytesIO(tar.extractfile(key + '/asset').read()))

def audit_sources():
    baseline = json.loads((OUT / 'source-baseline.json').read_text())
    differences = []
    for name, entries in baseline.items():
        project = ROOT.parent / name
        for relative, digest in entries.items():
            path = project / relative
            if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != digest: differences.append(name + '/' + relative)
    assert not differences, differences
    for relative in SHARED:
        for name in NAMES:
            assert (ROOT.parent / name / relative).read_bytes() == (ROOT / relative).read_bytes(), (name, relative)
    return dict(passed=True, protectedFiles=sum(map(len,baseline.values())), changedProtectedFiles=differences)

def audit_packages():
    results = []
    for name in NAMES:
        archive = OUT / 'Packages' / (name + '.unitypackage')
        with payload(archive) as package:
            manifests = {p:json.loads(package.read(p)) for p in package.namelist() if p.startswith('packages/') and p.count('/') == 2 and p.endswith('/package.json')}
            assert all(m['name'].startswith('com.adscaller.family.') and m['author']['name'] == 'Sameer Khan' for m in manifests.values())
            delivery = json.loads(package.read('delivery.json'))
            configurations = 0
            def policy(data):
                text = data.decode('utf-8-sig').replace('\r\n', '\n')
                return re.sub(r'guid: [a-f0-9]{32}', 'guid: ASSET_REFERENCE', text)
            for entry in delivery['assets']:
                if not entry.get('configuration'): continue
                path = entry['path']
                relative = path.removeprefix('Assets/AdsCaller/').removeprefix('Assets/')
                target = 'packages/' + entry['package'] + '/' + relative
                assert policy(package.read(target)) == policy((ROOT.parent / name / path).read_bytes()), 'Configuration defaults changed: ' + name + '/' + path
                configurations += 1
            sdk_settings = 0
            for path in ('Assets/MaxSdk/Resources/AppLovinSettings.asset', 'Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset'):
                target = 'project/' + path
                if target in package.namelist():
                    assert package.read(target) == (ROOT.parent / name / path).read_bytes()
                    sdk_settings += 1
            guids = {}
            for entry in package.namelist():
                if entry.startswith('packages/') and entry.endswith('.meta'):
                    match = re.search(rb'(?m)^guid: ([a-f0-9]{32})', package.read(entry))
                    if match:
                        value = match[1].decode()
                        assert value not in guids, (value, guids.get(value), entry)
                        guids[value] = entry
            reexport = OUT / 'Packages' / ('Reexport-' + name + '.unitypackage')
            stable = None
            if reexport.exists():
                with payload(reexport) as repack:
                    config_metas = [p for p in package.namelist() if p.startswith('packages/') and p.endswith('.asset.meta') and ('/Data/' in p or '/Database/' in p or p.endswith('/AdsConfiguration.asset.meta'))]
                    stable = all(p in repack.namelist() and package.read(p) == repack.read(p) for p in config_metas)
                    assert stable, 'Configuration template identities changed on re-export: ' + name
        results.append(dict(project=name, package=str(archive), passed=True, modules=[m['name'] for m in manifests.values()], configurationsPreserved=configurations, sdkSettingsPreserved=sdk_settings, reexportConfigurationGuidsStable=stable, sha256=hashlib.sha256(archive.read_bytes()).hexdigest()))
    return results

def main():
    source = audit_sources()
    packages = audit_packages()
    results = json.loads((OUT / 'results.json').read_text())
    latest = {r['step']:r for r in results}
    relevant = {key:value for key,value in latest.items() if not key.startswith(('android-cross-','cross-amazon-','diagnose'))}
    final = dict(sourcePreservation=source, packages=packages, unityChecks=list(relevant.values()))
    (OUT / 'final-results.json').write_text(json.dumps(final, indent=2))
    passed = [r for r in relevant.values() if r['passed']]
    failed = [r for r in relevant.values() if not r['passed']]
    # Publish only the validated installer envelopes, retaining each project's familiar filename.
    destination = ROOT / 'PackageExports/UPM-Installers'
    destination.mkdir(parents=True, exist_ok=True)
    for result in packages if not failed else []:
        file = Path(result['package'])
        shutil.copy2(file, destination / file.name)
        project_output = ROOT.parent / result['project'] / 'PackageExports/UPM-Installers'
        project_output.mkdir(parents=True, exist_ok=True)
        if project_output != destination: shutil.copy2(file, project_output / file.name)
    lines = ['# Ads Caller UPM delivery validation', '', 'Author: Sameer Khan. Package family: `com.adscaller.family.*`.', '',
             f'Source preservation: {source["protectedFiles"]} runtime/serialized/settings/package files unchanged across all four source projects.', '',
             f'Latest Unity checks: {len(passed)} passed, {len(failed)} failed.', '', '| Check | Result |', '| --- | --- |']
    lines += [f'| {r["step"]} | {"PASS" if r["passed"] else "FAIL"} |' for r in relevant.values()]
    lines += ['', 'Unity editors: 6000.0.79f1 and 2022.3.62f3. Tests run in disposable fixtures under `Validation/UP`.', '',
              'The drag-and-drop envelope installs embedded UPM packages and automatically resolves CrossPromo dependencies. Gameplay code, source scenes, prefabs, configuration and project settings are preserved.', '',
              'Limitations: no device ad-network requests, Android/iOS player builds or live ad delivery were tested. Unity Safe Mode prevents installer/editor managed code from running; unrelated project errors can delay first installation.', '',
              'Logs and structured evidence: `Validation/UpmDelivery/Logs` and `Validation/UpmDelivery/final-results.json`. Earlier failed development iterations remain in `results.json`; the table reports the latest result for each check.']
    (OUT / 'Report.md').write_text('\n'.join(lines) + '\n')
    print('SOURCE_PRESERVATION_PASS', source['protectedFiles'])
    print('DELIVERY_REPORT', len(passed), 'passed', len(failed), 'failed')
    if failed: raise SystemExit(1)

if __name__ == '__main__': main()
