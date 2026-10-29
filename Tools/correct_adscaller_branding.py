"""One-time, GUID-preserving correction of the overly broad GSS branding."""
from pathlib import Path
import json, shutil, re

ROOT = Path(__file__).resolve().parents[1]
PROJECTS = [ROOT.parent / n for n in ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')]
BACKUP = ROOT / 'Validation/AdsCaller-Branding/originals'
REPLACEMENTS = [
    ('GSS-AdsCaller-README', 'AdsCaller-README'),
    ('GSS-Migration-Results', 'AdsCaller-Migration-Results'),
    ('GSS-UPM-Guide', 'AdsCaller-UPM-Guide'),
    ('GSS.AdsCaller', 'AdsCaller'),
    ('GSSAdsAppsFlyerAdapter', 'AdsCallerAppsFlyerAdapter'),
    ('GSSAdsFirebaseAdapter', 'AdsCallerFirebaseAdapter'),
    ('GSSAdsAssets', 'AdsCallerAssets'), ('GSSAdsBootstrap', 'AdsCallerBootstrap'),
    ('GSSCrossPromoSetup', 'AdsCallerCrossPromoSetup'),
    ('GSSAssetIndex', 'AdsCallerAssetIndex'),
    ('GSSValidation', 'AdsCallerPackageValidation'),
    ('GSSBootstraps', 'AdsCallerBootstraps'),
    ('GSSAdsCaller', 'AdsCaller'),
    ('GSSPackages', 'AdsCallerPackages'), ('GSSMigrationBackups', 'AdsCallerMigrationBackups'),
    ('GSS.BuildCompatibility', 'AdsCaller.BuildCompatibility'),
    ('Build-GSS-UPM', 'Build-AdsCaller-UPM'),
    ('GSS Ads Caller', 'Ads Caller'),
    ('gss_upm', 'adscaller_upm'), ('gss-moves', 'adscaller-moves'),
    ('migrate_gss', 'migrate_adscaller'), ('sync_gss', 'sync_adscaller'),
    ('split_gss_analytics', 'split_adscaller_analytics'), ('update_gss_docs', 'update_adscaller_docs'),
    ('validate_gss', 'validate_adscaller'), ('audit_gss', 'audit_adscaller'),
    ('write_gss_report', 'write_adscaller_report'),
    ('GSS_', 'ADSCALLER_'),
    ('GSS setup', 'Ads Caller setup'), ('GSS shared', 'Ads Caller shared'),
    ('GSS assembly', 'Ads Caller assembly'), ('GSS module', 'Ads Caller module'),
    ('GSS UPM', 'Ads Caller UPM'), ('GSS installation', 'Ads Caller installation'),
    ('GSS/Ads Caller', 'Ads Caller'),
]

def transform(text):
    for old, new in REPLACEMENTS:
        text = text.replace(old, new)
    return text

def main():
    if BACKUP.exists():
        raise RuntimeError('Correction already started; do not overwrite the original naming snapshot.')
    changes = []
    for project in PROJECTS:
        files = []
        for directory in ('Assets/AdsCaller', 'Assets/MMPHandler', 'Assets/GSSValidation', 'Tools'):
            base = project / directory
            if base.exists():
                files += [p for p in base.rglob('*') if p.is_file() and '__pycache__' not in p.parts and p.name != Path(__file__).name]
        files += list(project.glob('*.md'))
        validation_meta = project / 'Assets/GSSValidation.meta'
        if validation_meta.exists(): files.append(validation_meta)
        aliases = {}
        for source in files:
            relative = source.relative_to(project).as_posix()
            target_relative = transform(relative)
            target = project / target_relative
            data = source.read_bytes()
            if source.suffix in ('.cs', '.asmdef', '.asmref', '.json', '.md', '.py', '.ps1', '.xml', '.prefab', '.meta'):
                try: updated = transform(data.decode('utf-8-sig')).encode('utf-8')
                except UnicodeDecodeError: updated = data
            else: updated = data
            if target != source or updated != data:
                snapshot = BACKUP / project.name / relative
                snapshot.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, snapshot)
                if target != source:
                    if target.exists(): raise RuntimeError('Rename collision: ' + str(target))
                    target.parent.mkdir(parents=True, exist_ok=True)
                    source.rename(target)
                    if relative.startswith('Assets/') and not relative.endswith('.meta'):
                        aliases[relative] = target_relative
                if target.read_bytes() != updated: target.write_bytes(updated)
                changes.append(dict(project=project.name, old=relative, new=target_relative))
        marker = project / 'Tools/adscaller-moves.json'
        mapping = json.loads(marker.read_text())
        mapping.update(aliases)
        marker.write_text(json.dumps(mapping, indent=2) + '\n', encoding='utf-8')
        # Empty renamed directories contain no user data. Keep their original folder GUID.
        for directory in ('Assets/GSSValidation', 'Tools/GSSBootstraps'):
            base = project / directory
            if base.exists():
                for child in sorted(base.rglob('*'), key=lambda p: len(p.parts), reverse=True):
                    if child.is_dir() and not any(child.iterdir()): child.rmdir()
                if not any(base.iterdir()): base.rmdir()
    receipt = BACKUP.parent / 'naming-changes.json'
    receipt.write_text(json.dumps(changes, indent=2) + '\n', encoding='utf-8')
    print('Corrected', len(changes), 'files across four projects; original bytes and paths backed up at', BACKUP)

if __name__ == '__main__': main()
