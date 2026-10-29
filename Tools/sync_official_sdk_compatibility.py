"""Mirror shared SDK-independent export changes and update release checksums."""
from pathlib import Path
import hashlib
import json
import shutil

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
SHARED = ('Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerUpmExport.cs',
          'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',
          'Assets/AdsCaller/AdsCaller-UPM-Guide.md', 'Tools/adscaller_upm.py')


def sync():
    for name in NAMES:
        project = ROOT.parent / name
        for relative in SHARED:
            if project != ROOT:
                shutil.copy2(ROOT / relative, project / relative)
        release = project / 'Assets/AdsCaller/CoreRelease.json'
        data = json.loads(release.read_text(encoding='utf-8-sig'))
        for entry in data['files']:
            if entry['path'] in SHARED:
                entry['sha256'] = hashlib.sha256((project / entry['path']).read_bytes()).hexdigest()
        release.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')
    print('OFFICIAL_SDK_EXPORT_SYNC_PASS', flush=True)


if __name__ == '__main__':
    sync()
