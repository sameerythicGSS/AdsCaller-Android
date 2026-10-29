"""Audit renamed assets, and upgrade disposable fixtures from the previous GSS-named release."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import hashlib, json, re, shutil
from validate_adscaller import ROOT, OUT, run
from adscaller_upm import install

RELEASE = ROOT/'PackageExports/AdsCaller-UPM/Release-20260909'

def audit():
    renamed = json.loads((OUT/'naming-changes.json').read_text())
    guid_count = 0
    for entry in renamed:
        if not entry['old'].endswith('.meta'): continue
        before = OUT/'originals'/entry['project']/entry['old']
        after = ROOT.parent/entry['project']/entry['new']
        assert after.is_file(), str(after)
        assert re.search(r'^guid: (\w+)', before.read_text(), re.M)[1] == re.search(r'^guid: (\w+)', after.read_text(), re.M)[1], str(after)
        guid_count += 1
    catalog = json.loads((RELEASE/'release.json').read_text())
    manifests = [RELEASE / item['path'] / 'package.json' for item in catalog['packages'].values()]
    assert len(manifests) == 8
    for path in manifests:
        package = json.loads(path.read_text())
        assert package['displayName'].startswith('Ads Caller '), str(path)
        assert package['name'].startswith('com.gss.adscaller.'), str(path)
    assert not [p for p in (RELEASE/'packages').rglob('*') if 'GSS' in p.name]
    result = dict(passed=True, renamedMetadataGuidsPreserved=guid_count, brandedPackages=len(manifests))
    (OUT/'branding-audit.json').write_text(json.dumps(result, indent=2))
    print(result, flush=True)

def upgrade(name):
    # These are explicitly disposable projects from the preceding migration validation.
    project = ROOT/'Validation/GSSv/131454'/name
    before = {p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in (project/'Assets').rglob('*.asset')}
    install(project, RELEASE, 'android' if 'android' in name else 'amazon', True)
    old_driver = project/'Assets/Editor/GSSValidation.cs'
    driver = (ROOT/'Tools/AdsCallerPackageValidation.cs').read_text()
    driver = driver.replace('OpenScene("Assets/AdsCallerPackageValidation/Initialization.unity"', 'OpenScene("Assets/GSSValidation/Initialization.unity"')
    # Replace, rather than duplicate, the old fixture-only test driver.
    old_driver.write_text(driver)
    unity = Path('C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Unity.exe')
    result = run(project, 'branding-upgrade-'+name, unity, 'AdsCallerPackageValidation.VerifyExisting', ADSCALLER_UPM='1')
    result['configurationBytesPreserved'] = all((project/p).is_file() and hashlib.sha256((project/p).read_bytes()).hexdigest()==digest for p,digest in before.items())
    result['passed'] = result['passed'] and result['configurationBytesPreserved']
    return result

if __name__ == '__main__':
    audit()
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(upgrade, ['combined-android6', 'combined-amazon6']))
    (OUT/'branding-upgrade-results.json').write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
