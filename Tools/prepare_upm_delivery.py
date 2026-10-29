"""Synchronize the shared delivery implementation without changing runtime or serialized assets."""
from pathlib import Path
import datetime, hashlib, json, shutil, uuid

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
OUT = ROOT / 'Validation/UpmDelivery'
SHARED = [
    'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',
    'Assets/AdsCaller/Scripts/Editor/AdsCallerAssets.cs',
    'Assets/AdsCaller/Scripts/Editor/AdsCallerSetup.cs',
    'Assets/AdsCaller/Scripts/Editor/ProviderManager/AdsCallerProviderManager.cs',
    'Assets/AdsCaller/Scripts/Editor/ProviderManager/AdsCallerProviderRemoval.cs',
    'Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerUpmExport.cs',
    'Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerPackageInstaller.cs.txt',
]

def snapshot():
    OUT.mkdir(parents=True, exist_ok=True)
    baseline = {}
    for name in NAMES:
        project = ROOT.parent / name
        baseline[name] = {p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
                          for folder in ('Assets', 'Packages', 'ProjectSettings')
                          for p in (project / folder).rglob('*') if p.is_file()
                          and (p.suffix in ('.prefab', '.asset', '.unity', '.mat') or folder != 'Assets'
                               or (p.suffix == '.cs' and '/Editor/' not in p.as_posix()))}
    (OUT / 'source-baseline.json').write_text(json.dumps(baseline, indent=2))

def sync():
    for relative in SHARED:
        source = ROOT / relative
        meta = Path(str(source) + '.meta')
        if not meta.exists():
            meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid5(uuid.NAMESPACE_URL, 'adscaller-family/' + relative).hex + '\n')
        for name in NAMES:
            target = ROOT.parent / name / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            if target != source:
                shutil.copy2(source, target); shutil.copy2(meta, Path(str(target) + '.meta'))
    folder = 'Assets/AdsCaller/Scripts/Editor/Distribution'
    for name in NAMES:
        path = ROOT.parent / name / (folder + '.meta')
        if not path.exists(): path.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid5(uuid.NAMESPACE_URL, 'adscaller-family/' + folder).hex + '\nfolderAsset: yes\n')
    # Update only the shared changed entries in the existing release checksum manifest.
    for name in NAMES:
        project = ROOT.parent / name
        release = project / 'Assets/AdsCaller/CoreRelease.json'
        data = json.loads(release.read_text(encoding='utf-8-sig'))
        entries = {entry['path']: entry for entry in data['files']}
        for relative in SHARED + ['Assets/AdsCaller/AdsCaller-UPM-Guide.md', 'Assets/AdsCaller/Package-Composition.md']:
            for rel in (relative, relative + '.meta'):
                path = project / rel
                if path.exists(): entries[rel] = dict(path=rel, sha256=hashlib.sha256(path.read_bytes()).hexdigest())
        data['files'] = [entries[key] for key in sorted(entries)]
        release.write_text(json.dumps(data, indent=2) + '\n')
        if project != ROOT:
            (project / 'Tools').mkdir(exist_ok=True)
            shutil.copy2(ROOT / 'Tools/adscaller_upm.py', project / 'Tools/adscaller_upm.py')
    print('DELIVERY_SHARED_SYNC_PASS', flush=True)

if __name__ == '__main__':
    if not (OUT / 'source-baseline.json').exists(): snapshot()
    sync()
