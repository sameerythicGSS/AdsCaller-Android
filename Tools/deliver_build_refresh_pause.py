"""Synchronize the validated build pause across maintained sources, with backups."""
from pathlib import Path
from datetime import datetime
import hashlib
import json
import shutil

ROOT = Path(__file__).resolve().parents[1]
BACKUP = ROOT / 'Validation/BuildRefreshPause/Delivery' / datetime.now().strftime('%Y%m%d-%H%M%S')
PROJECTS = [ROOT] + [Path('D:/Sam_Data/Projects_Amazon/_TestProjects') / name for name in
                     ('AdsCaller_Amazon', 'AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022')]
NAMES = ('BuildController.cs', 'BuildJobs.cs', 'OperationScheduler.cs', 'README.md')
assets = {'Assets/Editor/BuildAutomator/' + name: (ROOT / 'Assets/Editor/BuildAutomator' / name).read_bytes() for name in NAMES}
report = {'backup': str(BACKUP), 'projects': []}
for project in PROJECTS:
    for relative, content in assets.items():
        target = project / relative
        backup = BACKUP / project.name / relative
        backup.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(target, backup)
        if target.read_bytes() != content: target.write_bytes(content)
    path = project / 'Assets/AdsCaller/CoreRelease.json'
    backup = BACKUP / project.name / 'CoreRelease.json'
    shutil.copy2(path, backup)
    release = json.loads(path.read_text(encoding='utf-8-sig'))
    count = 0
    for entry in release['files']:
        if entry['path'] in assets:
            entry['sha256'] = hashlib.sha256(assets[entry['path']]).hexdigest()
            count += 1
    assert count == len(assets)
    path.write_text(json.dumps(release, indent=2) + '\n')
    report['projects'].append(str(project))
(BACKUP / 'receipt.json').write_text(json.dumps(report, indent=2))
print(json.dumps(report, indent=2))
