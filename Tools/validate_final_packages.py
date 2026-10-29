"""Recheck final release files over the already-passing clean import matrix."""
import json, os, subprocess
from validate_matrix import P, OUT, UNITY

results = []
RESULTS_PATH = OUT / 'final-package-results.json'
def run(project, name, method, **env):
    log = OUT / 'Logs' / (name + '.log')
    args = [str(UNITY), '-batchmode', '-nographics', '-projectPath', str(project), '-logFile', str(log), '-executeMethod', method]
    if method != 'PackageValidation.Import': args.append('-quit')
    proc = subprocess.run(args, env={**os.environ, **env}, timeout=600)
    text = log.read_text(errors='replace')
    errors = [line for line in text.splitlines() if 'error CS' in line or 'VALIDATION FAILED' in line or 'Core content mismatch' in line]
    passed = proc.returncode == 0 and not errors
    results.append({'step': name, 'passed': passed, 'exitCode': proc.returncode, 'errors': errors, 'log': str(log)})
    RESULTS_PATH.write_text(json.dumps(results, indent=2))
    print(name, 'PASS' if passed else 'FAIL', flush=True)
    if not passed: raise SystemExit(1)

def main():
    root = OUT / 'CleanProjects/20260908-101556'
    android = OUT / 'AdsCaller-Android.unitypackage'
    cross = OUT / 'AdsCaller-CrossPromo.unitypackage'
    for label, packages in [('android-first', [android, cross]), ('cross-first', [cross, android])]:
        project = root / label
        if not project.exists(): raise RuntimeError('Run validate_matrix.py first; baseline project missing: ' + str(project))
        for i, package in enumerate(packages):
            run(project, label + '-final-import-' + str(i), 'PackageValidation.Import', ADS_IMPORT_PACKAGE=str(package))
            run(project, label + '-final-preserve-' + str(i), 'PackageValidation.Verify', ADS_EXPECT_NETWORK='1', ADS_EXPECT_CROSS='1', ADS_SENTINEL='check')
        run(project, label + '-final-export', 'PackageValidation.Export', ADS_COMPOSITION='Combined', ADS_PACKAGE_OUTPUT=str(OUT / (label + '-Combined.unitypackage')))
    print('FINAL_PACKAGES_PASS', flush=True)

if __name__ == '__main__': main()
