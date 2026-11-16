"""Deliver only the validated wireless fixes; preserve all unrelated package payloads."""
from datetime import datetime
from pathlib import Path
import hashlib
import io
import json
import shutil
import tarfile

ROOT = Path(__file__).resolve().parents[1]
STAMP = datetime.now().strftime('%Y%m%d-%H%M%S')
BACKUP = ROOT / 'Validation/BuildAutomatorWireless/Delivery' / STAMP
AMAZON = ROOT.parent.parent / 'Projects_Amazon/_TestProjects'
PROJECTS = [ROOT] + [AMAZON / name for name in ('AdsCaller_Amazon', 'AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022')]
NAMES = ('Adb.cs', 'MachineSettings.cs', 'BuildController.cs', 'README.md')
FOLDER = 'Assets/Editor/BuildAutomator/'
ASSETS = {FOLDER + name: (ROOT / FOLDER / name).read_bytes() for name in NAMES}
PACKAGES = Path('F:/Sam_HDD/Resources/Packages/Ads/Tarballs')
LIVE = Path('D:/Sam_Data/Projects_Amazon/Khoj/com.ama.khoj.girl.escape')


def sha(content):
    return hashlib.sha256(content).hexdigest()


def update_release(content):
    release = json.loads(content.decode('utf-8-sig'))
    count = 0
    for entry in release['files']:
        if entry['path'] in ASSETS:
            entry['sha256'] = sha(ASSETS[entry['path']])
            count += 1
    assert count == len(ASSETS), 'Release is missing tool files'
    return (json.dumps(release, indent=2) + '\n').encode()


def main():
    BACKUP.mkdir(parents=True)
    report = {'backup': str(BACKUP), 'projects': [], 'packages': []}
    for project in PROJECTS:
        for relative, content in ASSETS.items():
            target = project / relative
            if target.read_bytes() != content:
                saved = BACKUP / project.name / relative
                saved.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target, saved)
                target.write_bytes(content)
        release = project / 'Assets/AdsCaller/CoreRelease.json'
        saved = BACKUP / project.name / 'CoreRelease.json'
        saved.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(release, saved)
        release.write_bytes(update_release(release.read_bytes()))
        report['projects'].append(str(project))

    # Keep every old delivery immutable in the backup, and verify entry-for-entry
    # equality outside these four tool files and their release hashes.
    archives = sorted(PACKAGES.glob('AdsCaller-*-UPM/com.adscaller.family.core-*.tgz'))
    assert len(archives) == 4
    for archive in archives:
        saved = BACKUP / 'Tarballs' / archive.parent.name / archive.name
        saved.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(archive, saved)
        with tarfile.open(saved, 'r:gz') as source:
            members = source.getmembers()
            original = {m.name: source.extractfile(m).read() for m in members if m.isfile()}
        replacements = {'package/Editor/BuildAutomator/' + name: ASSETS[FOLDER + name] for name in NAMES}
        replacements['package/CoreRelease.json'] = update_release(original['package/CoreRelease.json'])
        assert all(name in original for name in replacements)
        temp = archive.with_suffix('.tgz.tmp')
        with tarfile.open(temp, 'w:gz', format=tarfile.PAX_FORMAT) as output:
            for member in members:
                if member.isfile():
                    content = replacements.get(member.name, original[member.name])
                    member.size = len(content)
                    output.addfile(member, io.BytesIO(content))
                else:
                    output.addfile(member)
        with tarfile.open(temp, 'r:gz') as check:
            actual = {m.name: check.extractfile(m).read() for m in check if m.isfile()}
        assert actual.keys() == original.keys()
        changed = [name for name in actual if actual[name] != original[name]]
        assert set(changed) <= replacements.keys()
        assert all(actual[name] == content for name, content in replacements.items())
        temp.replace(archive)
        report['packages'].append({'path': str(archive), 'sha256': sha(archive.read_bytes()), 'changed': changed})
        if archive.parent.name == 'AdsCaller-CrossPromo-v2.8.0-UPM':
            # Unique path avoids Unity's cached same-version LocalTarball payload.
            delivery = LIVE / 'AdsCallerPackages' / ('BuildAutomatorWireless-' + STAMP) / archive.name
            delivery.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(archive, delivery)
            report['activeProjectPackage'] = str(delivery)
    for name in ('manifest.json', 'packages-lock.json'):
        shutil.copy2(LIVE / 'Packages' / name, BACKUP / name)
    shared = Path.home() / 'AppData/Local/OutTools/BuildAutomator/settings.json'
    shutil.copy2(shared, BACKUP / 'shared-settings.json')
    local = LIVE / 'UserSettings/OutBuildAutomator.json'
    if local.exists():
        shutil.copy2(local, BACKUP / 'active-project-tool-settings.json')
    (BACKUP / 'receipt.json').write_text(json.dumps(report, indent=2))
    (ROOT / 'Validation/BuildAutomatorWireless/latest-delivery.json').write_text(json.dumps(report, indent=2))
    print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()
