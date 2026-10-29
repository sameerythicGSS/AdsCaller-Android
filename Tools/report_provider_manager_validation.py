"""Collect feature evidence and confirm source runtime assets were not modified."""
from pathlib import Path
import hashlib, json, re, tarfile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Validation/ProviderManager'
PROJECTS = [ROOT.parent / name for name in ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')]
baseline = json.loads((OUT / 'runtime-baseline.json').read_text())
preserved = {}
for project in PROJECTS:
    changed = [path for path, digest in baseline[project.name].items()
               if not (project / path).exists() or hashlib.sha256((project / path).read_bytes()).hexdigest() != digest]
    preserved[project.name] = dict(checkedFiles=len(baseline[project.name]), unchanged=not changed, changed=changed)
assert all(r['unchanged'] for r in preserved.values()), preserved

matrix = json.loads((OUT / 'results-121549.json').read_text())
legacy = json.loads((OUT / 'legacy-results.json').read_text())
exports = json.loads((OUT / 'final-export-results.json').read_text())
runtime_log = (OUT / 'Logs/runtime-android.log').read_text(encoding='utf-8', errors='replace')
runtime_match = re.search(r'ADS_PLAYMODE_PASS (\d+)', runtime_log)
runtime_pass = bool(runtime_match) and 'error CS' not in runtime_log and 'Exception:' not in runtime_log

# All mirrored editor sources and metadata retain identical content/GUIDs.
mirrors = {}
for path in (ROOT / 'Assets/AdsCaller/Scripts/Editor/ProviderManager').rglob('*'):
    if not path.is_file(): continue
    rel = path.relative_to(ROOT)
    mirrors[rel.as_posix()] = len({hashlib.sha256((p / rel).read_bytes()).hexdigest() for p in PROJECTS}) == 1
assert all(mirrors.values())

release = ROOT / 'PackageExports/AdsCaller-UPM/20261012-ProviderManager'
catalog = json.loads((release / 'release.json').read_text())
package_checks = {}
for key, entry in catalog['packages'].items():
    package = release / entry['path']
    package_checks[key] = (package / 'package.json').exists()
    if entry['name'].endswith('.core'):
        for source in (ROOT / 'Assets/AdsCaller/Scripts/Editor/ProviderManager').glob('*.cs'):
            assert (package / 'Scripts/Editor/ProviderManager' / source.name).read_bytes() == source.read_bytes()
    if entry['name'].endswith('.android'):
        assert not (package / 'Resources/AdsCallerUI/AdNotAvailable.prefab').exists()
assert all(package_checks.values())

assert len(matrix) == 9 and all(r['passed'] for r in matrix)
assert len(legacy) == 2 and all(r['passed'] for r in legacy)
assert len(exports) == 4 and all(r['passed'] for r in exports)
assert runtime_pass
report = dict(status='Passed', upmCases=matrix, legacyCases=legacy, exports=exports,
              providerRuntimeSourcePreserved=preserved, sharedEditorMirrors=mirrors,
              runtimeRegression=dict(passed=runtime_pass, assertions=int(runtime_match[1]), mockedNetworks=True,
                                     log=str(OUT / 'Logs/runtime-android.log')),
              visualPreview=str(OUT / 'provider-modal.png'), upmRelease=str(release),
              limitations=['Live ad-network delivery and Android device builds were not run for this Editor-only change.',
                           'Keep Both preserves existing routing; new scene setup uses the existing hybrid defaults.'])
embedded = OUT / 'embedded-results.json'
if embedded.exists():
    data = json.loads(embedded.read_text())
    assert all(r['passed'] for r in data)
    report['embeddedCase'] = data
(OUT / 'summary.json').write_text(json.dumps(report, indent=2))
print('PROVIDER_MANAGER_VALIDATION_PASS upm=9 legacy=2 exports=4 playmode=' + runtime_match[1])
print('RUNTIME_SOURCE_UNCHANGED', sum(r['checkedFiles'] for r in preserved.values()))
