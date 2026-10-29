"""Mirror the shared ad-call migration editor sources and identities across release projects."""
from pathlib import Path
import hashlib
import json
import shutil
import uuid

ROOT = Path(__file__).resolve().parents[1]
PROJECTS = [ROOT.parent / name for name in (
    'AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')]
NEW = [
    'Assets/AdsCaller/Scripts/Editor/AdsMigration',
    'Assets/AdsCaller/Scripts/Editor/AdsMigration/AdsMigrationRoslyn.cs',
    'Assets/AdsCaller/Scripts/Editor/AdsMigration/AdsCallMigrationEngine.cs',
    'Assets/AdsCaller/Scripts/Editor/AdsMigration/AdsCallMigrationWindow.cs',
    'Assets/AdsCaller/Ad-Call-Migration.md',
    'Assets/AdsCallerMigrationValidation',
    'Assets/AdsCallerMigrationValidation/Editor',
    'Assets/AdsCallerMigrationValidation/Editor/AdsCallMigrationRegression.cs',
    'Assets/AdsCallerMigrationValidation/Editor/AdsCaller.Editor.asmref',
]
CHANGED = ['Assets/AdsCaller/Scripts/Editor/AdsCallerSetup.cs',
           'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs']

for rel in NEW:
    path = ROOT / rel
    meta = Path(str(path) + '.meta')
    if not meta.exists():
        value = uuid.uuid5(uuid.NAMESPACE_URL, 'adscaller/ad-call-migration/' + rel).hex
        meta.write_text('fileFormatVersion: 2\nguid: ' + value + '\n' + ('folderAsset: yes\n' if path.is_dir() else ''), encoding='utf-8')

for project in PROJECTS:
    backup = project / 'Validation/AdCallMigration/Originals'
    for rel in CHANGED + ['Assets/AdsCaller/AdsCallerAssetIndex.json', 'Assets/AdsCaller/CoreRelease.json']:
        dest = backup / rel
        if not dest.exists():
            dest.parent.mkdir(parents=True, exist_ok=True)
            # The Android originals match the untouched Amazon source before first mirroring.
            origin = (PROJECTS[1] if project == ROOT and rel in CHANGED else project) / rel
            shutil.copy2(origin, dest)
    for rel in CHANGED + NEW:
        source, dest = ROOT / rel, project / rel
        if source.is_dir():
            dest.mkdir(parents=True, exist_ok=True)
        elif project != ROOT:
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, dest)
        if project != ROOT and Path(str(source) + '.meta').exists():
            shutil.copy2(Path(str(source) + '.meta'), Path(str(dest) + '.meta'))
    index_path = project / 'Assets/AdsCaller/AdsCallerAssetIndex.json'
    index = json.loads(index_path.read_text(encoding='utf-8-sig'))
    for rel in NEW:
        if not rel.startswith('Assets/AdsCaller/'): continue
        value = Path(str(ROOT / rel) + '.meta').read_text().split('guid: ')[1].splitlines()[0]
        entry = next((item for item in index['assets'] if item['path'] == rel), None)
        if entry: entry['guid'] = value
        else: index['assets'].append(dict(path=rel, guid=value))
    index_path.write_text(json.dumps(index, indent=2) + '\n', encoding='utf-8')
    # Update only this feature's baseline entries; retain unrelated project overrides.
    release_path = project / 'Assets/AdsCaller/CoreRelease.json'
    release = json.loads(release_path.read_text(encoding='utf-8-sig'))
    shared = CHANGED + [p for p in NEW if p.startswith('Assets/AdsCaller/')]
    shared_files = [p for p in shared if (project / p).is_file()] + [p + '.meta' for p in shared if Path(str(project / p) + '.meta').is_file()]
    for rel in shared_files:
        digest = hashlib.sha256((project / rel).read_bytes()).hexdigest()
        entry = next((item for item in release['files'] if item['path'] == rel), None)
        if entry: entry['sha256'] = digest
        else: release['files'].append(dict(path=rel, sha256=digest))
    release_path.write_text(json.dumps(release, indent=2) + '\n', encoding='utf-8')
    print('MIRRORED', project.name)

for rel in CHANGED + [p for p in NEW if (ROOT / p).is_file()]:
    assert len({hashlib.sha256((p / rel).read_bytes()).hexdigest() for p in PROJECTS}) == 1, rel
print('AD_CALL_MIGRATION_MIRRORS_PASS')
