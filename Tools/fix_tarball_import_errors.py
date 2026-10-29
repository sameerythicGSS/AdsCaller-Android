"""Synchronize the targeted tarball fixes and shared release checksums across source projects."""
from pathlib import Path
import datetime
import hashlib
import json
import shutil

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
SHARED = ('Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerUpmExport.cs',
          'Assets/AdsCaller/Scripts/Firebase/FbAnalytics.cs')


def sync():
    backup = ROOT / 'Validation/TarballImportFix' / datetime.datetime.now().strftime('%Y%m%d-%H%M%S') / 'backup'
    for name in NAMES:
        project = ROOT.parent / name
        paths = list(SHARED) + ['Assets/AdsCaller/CoreRelease.json', 'Assets/AdsCaller/AdsCaller-UPM-Guide.md']
        paths += [p.relative_to(project).as_posix() for p in (project / 'Assets/AdsCaller').rglob('*.cs')
                  if p.name in ('AdsCallerFirebaseAdapter.cs', 'AdsManager.cs')]
        for relative in paths:
            source = project / relative
            target = backup / name / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, target)
        for relative in SHARED:
            if project != ROOT:
                shutil.copy2(ROOT / relative, project / relative)
        # Explicitly bind internal callers so a consumer's global type cannot be selected.
        for relative in paths:
            if Path(relative).name not in ('AdsCallerFirebaseAdapter.cs', 'AdsManager.cs'):
                continue
            path = project / relative
            text = path.read_text(encoding='utf-8-sig')
            text = text.replace('FbAnalytics.', 'GSS.AdsCaller.FbAnalytics.') if 'GSS.AdsCaller.FbAnalytics.' not in text else text
            path.write_text(text, encoding='utf-8')
        guide = project / 'Assets/AdsCaller/AdsCaller-UPM-Guide.md'
        note = ('\n### Analytics type compatibility\n\n'
                'The optional Ads Caller analytics bridge is `GSS.AdsCaller.FbAnalytics`. '
                'Game-owned global `FbAnalytics` classes can coexist with the package. '
                'Existing Ads Caller prefab script GUIDs are preserved. Update custom code that intended '
                'to use the plugin bridge to its qualified name; game analytics code keeps its own type.\n')
        if '### Analytics type compatibility' not in guide.read_text(encoding='utf-8-sig'):
            with guide.open('a', encoding='utf-8') as stream:
                stream.write(note)
        release = project / 'Assets/AdsCaller/CoreRelease.json'
        data = json.loads(release.read_text(encoding='utf-8-sig'))
        for entry in data['files']:
            if entry['path'] in paths and entry['path'] != 'Assets/AdsCaller/CoreRelease.json':
                entry['sha256'] = hashlib.sha256((project / entry['path']).read_bytes()).hexdigest()
        release.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')
    print('TARBALL_FIX_SYNC_PASS backup=' + str(backup))


if __name__ == '__main__':
    sync()
