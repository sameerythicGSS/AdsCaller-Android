"""Normalize remaining product prose without rewriting historical validation artifacts."""
from migrate_adscaller import ROOT, PROJECTS, write

def main():
    replacements = {
        'New assemblies, package identifiers, menus, and setup preferences use GSS branding.':
        'Ads Caller is the product name in filenames, assemblies, menus, windows, and documentation. The company qualifier `gss` appears in technical identifiers such as `com.gss.adscaller.*`; it is not a product-name prefix.',
        'generated GSS-UPM release': 'generated AdsCaller-UPM release',
        'dependent GSS scripts': 'dependent Ads Caller scripts',
        'private GSS dependencies': 'private Ads Caller dependencies',
        'migrate to GSS preferences': 'migrate to Ads Caller preferences (including preferences from the earlier GSS-prefixed build)',
        'GSS CrossPromo': 'Ads Caller CrossPromo', 'Missing GSS prefab': 'Missing Ads Caller prefab',
        'Separate GSS Core': 'Separate Ads Caller Core', 'Private GSS packages': 'Private Ads Caller packages',
        'GSS menus': 'Ads Caller menus', 'new Ads Caller branding is GSS': 'the product name is Ads Caller; gss is the package identifier company qualifier',
        'before GSS is present': 'before Ads Caller is present',
    }
    for project in PROJECTS:
        candidates = list((project/'Assets/AdsCaller').rglob('*.md')) + list(project.glob('*.md'))
        candidates += list((project/'Tools').glob('*.py'))
        candidates += [project/'Assets/AdsCaller/Scripts/Editor/AdsCallerSetup.cs']
        for path in candidates:
            if path.name in ('correct_adscaller_branding.py', 'finish_adscaller_branding.py'): continue
            text = path.read_text(encoding='utf-8-sig')
            for old, new in replacements.items(): text = text.replace(old, new)
            write(path, text)
    # New checks use a new results directory; original validation reports stay untouched.
    print('ADS_CALLER_PROSE_CORRECTED')

if __name__ == '__main__': main()
