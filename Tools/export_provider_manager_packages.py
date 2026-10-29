"""Export pristine source packages from already validated disposable source copies."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor, as_completed
import datetime, json, os, shutil, subprocess, tarfile, hashlib

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'PackageExports/AdsCaller-ProviderManager-20261012'
VALIDATION = ROOT / 'Validation/ProviderManager'

def export(result):
    name = result['project']
    project = ROOT.parent / name
    fixture = Path(result['fixture'])
    # Refresh the source tree, including changes made after the original exporter regressions.
    shutil.copytree(project / 'Assets/AdsCaller', fixture / 'Assets/AdsCaller', dirs_exist_ok=True)
    version = '2022.3.62f3' if name.endswith('2022') else '6000.0.79f1'
    unity = Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'
    package = OUT / (name + '.unitypackage')
    log = VALIDATION / 'Logs' / ('export-final-' + name + '.log')
    proc = subprocess.run([str(unity), '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture),
                           '-logFile', str(log), '-executeMethod', 'AdsCallerPackageValidation.ExportLegacy'],
                          env={**os.environ, 'ADSCALLER_EXPORT_OUTPUT': str(package)},
                          creationflags=subprocess.CREATE_NO_WINDOW, timeout=900)
    text = log.read_text(encoding='utf-8', errors='replace')
    checks = {}
    if proc.returncode == 0 and package.exists():
        with tarfile.open(package, 'r:gz') as archive:
            entries = {}
            for member in archive.getmembers():
                if member.name.endswith('/pathname'):
                    key = member.name.rsplit('/', 1)[0]
                    entries[archive.extractfile(member).read().decode().strip()] = key
            for source in (project / 'Assets/AdsCaller/Scripts/Editor/ProviderManager').glob('*.cs'):
                rel = source.relative_to(project).as_posix()
                checks[rel] = rel in entries and archive.extractfile(entries[rel] + '/asset').read() == source.read_bytes()
            rel = 'Assets/AdsCaller/Prefabs/AdsMediator.prefab'
            checks['pristineMediator'] = archive.extractfile(entries[rel] + '/asset').read() == (project / rel).read_bytes()
    passed = proc.returncode == 0 and 'ADSCALLER_LEGACY_EXPORT_PASS' in text and bool(checks) and all(checks.values()) and 'error CS' not in text
    print(name, 'FINAL_EXPORT_PASS' if passed else 'FINAL_EXPORT_FAIL', flush=True)
    return dict(project=name, passed=passed, package=str(package), log=str(log), checks=checks)

if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    source_results = json.loads((ROOT / 'Validation/ExporterFix/results.json').read_text())
    assert len(source_results) == 4 and all(r['passed'] for r in source_results)
    results = []
    with ThreadPoolExecutor(max_workers=2) as pool:
        futures = [pool.submit(export, result) for result in source_results]
        for future in as_completed(futures):
            try: results.append(future.result())
            except Exception as e: results.append(dict(passed=False, error=str(e))); print(e, flush=True)
    (VALIDATION / 'final-export-results.json').write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if len(results) == 4 and all(r['passed'] for r in results) else 1)
