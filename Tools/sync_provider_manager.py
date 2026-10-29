"""Mirror only provider-manager editor files and refresh their release identities."""
from pathlib import Path
import hashlib, json, shutil, uuid

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
PROJECTS = [ROOT.parent / name for name in NAMES]
FOLDER = 'Assets/AdsCaller/Scripts/Editor/ProviderManager'
NEW = [FOLDER] + [p.relative_to(ROOT).as_posix() for p in (ROOT / FOLDER).glob('*.cs')]
CHANGED = ['Assets/AdsCaller/Scripts/Editor/AdsCallerSetup.cs', 'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',
           'Assets/AdsCaller/AdsCaller-UPM-Guide.md']
OUT = ROOT / 'Validation/ProviderManager'
OUT.mkdir(parents=True, exist_ok=True)

baseline = OUT / 'runtime-baseline.json'
if not baseline.exists():
    baseline.write_text(json.dumps({project.name: {
        p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
        for p in (project / 'Assets').rglob('*') if p.is_file()
        and p.suffix in ('.cs', '.prefab', '.asset', '.asmdef', '.asmref')
        and '/Editor/' not in p.as_posix()}
        for project in PROJECTS}, indent=2), encoding='utf-8')

for rel in NEW:
    path = ROOT / rel
    meta = Path(str(path) + '.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid5(uuid.NAMESPACE_URL, 'adscaller/provider-manager/' + rel).hex
                        + '\n' + ('folderAsset: yes\n' if path.is_dir() else ''), encoding='utf-8')

for project in PROJECTS:
    for rel in CHANGED + ['Assets/AdsCaller/AdsCallerAssetIndex.json', 'Assets/AdsCaller/CoreRelease.json']:
        original = OUT / 'Originals' / project.name / rel
        if not original.exists():
            original.parent.mkdir(parents=True, exist_ok=True)
            origin = (PROJECTS[1] if project == ROOT and rel in CHANGED else project) / rel
            shutil.copy2(origin, original)
    for rel in NEW + CHANGED:
        source, dest = ROOT / rel, project / rel
        if source.is_dir(): dest.mkdir(parents=True, exist_ok=True)
        elif project != ROOT: shutil.copy2(source, dest)
        if project != ROOT: shutil.copy2(Path(str(source) + '.meta'), Path(str(dest) + '.meta'))
    index_path = project / 'Assets/AdsCaller/AdsCallerAssetIndex.json'
    index = json.loads(index_path.read_text(encoding='utf-8-sig'))
    for rel in NEW:
        value = Path(str(ROOT / rel) + '.meta').read_text().split('guid: ')[1].splitlines()[0]
        entry = next((e for e in index['assets'] if e['path'] == rel), None)
        if entry: entry['guid'] = value
        else: index['assets'].append(dict(path=rel, guid=value))
    index_path.write_text(json.dumps(index, indent=2) + '\n', encoding='utf-8')
    release_path = project / 'Assets/AdsCaller/CoreRelease.json'
    release = json.loads(release_path.read_text(encoding='utf-8-sig'))
    for rel in NEW + CHANGED:
        for item in (rel, rel + '.meta'):
            source = project / item
            if not source.is_file(): continue
            digest = hashlib.sha256(source.read_bytes()).hexdigest()
            entry = next((e for e in release['files'] if e['path'] == item), None)
            if entry: entry['sha256'] = digest
            else: release['files'].append(dict(path=item, sha256=digest))
    release_path.write_text(json.dumps(release, indent=2) + '\n', encoding='utf-8')
    print('SYNCED', project.name)

assert all(len({hashlib.sha256((p / rel).read_bytes()).hexdigest() for p in PROJECTS}) == 1
           for rel in NEW + CHANGED if (ROOT / rel).is_file())
print('PROVIDER_MANAGER_MIRRORS_PASS')
