"""Mirror only Build Automator and refresh its release hashes/GUID index.

Run from any directory. --check verifies without writing. Unchanged files are skipped,
and replacements are backed up. Project settings, history and device choices are untouched.
"""
from pathlib import Path
import argparse
from datetime import datetime
import hashlib
import json
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
AMAZON_ROOT = ROOT.parent.parent / 'Projects_Amazon' / '_TestProjects'
PROJECTS = [ROOT] + [AMAZON_ROOT / name for name in (
    'AdsCaller_Amazon', 'AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022')]
FOLDER = 'Assets/Editor/BuildAutomator'


def main(check=False):
    for project in PROJECTS:
        if not (project / FOLDER / 'BuildDashboard.cs').is_file():
            raise SystemExit('Build Automator project not found: ' + str(project))
    sources = sorted(p for p in (ROOT / FOLDER).rglob('*') if p.is_file())
    assets = {p.relative_to(ROOT).as_posix(): p.read_bytes() for p in sources}
    backup = ROOT / 'Validation/BuildAutomatorSync' / datetime.now().strftime('%Y%m%d-%H%M%S-%f')
    errors = []
    for project in PROJECTS:
        changed = 0

        def write(relative, content):
            nonlocal changed
            target = project / relative
            if target.exists() and target.read_bytes() == content:
                return
            if check:
                errors.append(project.name + ': ' + relative)
                return
            if target.exists():
                saved = backup / project.name / relative
                saved.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target, saved)
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(content)
            changed += 1

        for relative, content in assets.items():
            write(relative, content)
        release_path = 'Assets/AdsCaller/CoreRelease.json'
        index_path = 'Assets/AdsCaller/AdsCallerAssetIndex.json'
        for relative, key in ((release_path, 'files'), (index_path, 'assets')):
            document = json.loads((project / relative).read_text(encoding='utf-8-sig'))
            entries = {entry['path']: entry for entry in document[key]}
            updated = False
            for name, content in assets.items():
                if key == 'files':
                    value_key, value = 'sha256', hashlib.sha256(content).hexdigest()
                else:
                    if not name.endswith('.meta'):
                        continue
                    name = name.removesuffix('.meta')
                    value_key, value = 'guid', re.search(rb'^guid: ([0-9a-f]{32})', content, re.M).group(1).decode()
                entry = entries.get(name)
                if entry is None:
                    entry = {'path': name, value_key: value}
                    document[key].append(entry)
                    updated = True
                elif entry.get(value_key) != value:
                    entry[value_key] = value
                    updated = True
            if updated:
                write(relative, (json.dumps(document, indent=2) + '\n').encode())
        print(project.name + (': verified' if check else ': ' + str(changed) + ' files updated'))
    if errors:
        raise SystemExit('Mirror verification failed:\n' + '\n'.join(errors))
    print('BUILD_AUTOMATOR_MIRRORS_PASS')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    main(parser.parse_args().check)
