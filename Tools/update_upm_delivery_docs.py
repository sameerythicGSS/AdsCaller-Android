from pathlib import Path
from prepare_upm_delivery import ROOT, NAMES

installation = '''## Drag-and-drop installation through UPM

Export through **Ads Caller > Package Exporter** as before. Package names, output folders, Main/CrossPromo/Combined choices, demo inclusion and the network-SDK toggle retain their existing controls. The resulting `.unitypackage` is an installer envelope: drag it into the destination Unity editor and click **Import** with all installer files selected. No Python, terminal or external application is required.

An independent editor bootstrap unpacks the selected modules directly into `Packages/com.adscaller.family.*`. Each module appears in Package Manager with its own name, version, dependencies and author **Sameer Khan**. Only the small reusable installer remains at `Assets/AdsCallerInstaller/Editor`; successful installation removes its payload. Keep the embedded package folders in source control.

CrossPromo declares Addressables and Newtonsoft JSON in `package.json`. The installer asks Unity Package Manager to resolve missing public dependencies before provider scripts are imported. Internet access or an existing package cache is required. Existing direct package pins are preserved; incompatible existing versions must be resolved in Package Manager. Input System remains optional.

| Package | Role |
| --- | --- |
| `com.adscaller.family.core` | Shared Core, prefabs and independent editor tools |
| `com.adscaller.family.main.android` | Android Main provider |
| `com.adscaller.family.main.amazon` | Amazon Main provider |
| `com.adscaller.family.cross-promo` | CrossPromo provider and Addressables integration |
| `com.adscaller.family.sdk.max` | Bundled MAX SDK |
| `com.adscaller.family.sdk.admob` | Bundled Google Mobile Ads/UMP and Android native plugin |
| `com.adscaller.family.sdk.edm` | Bundled External Dependency Manager |

Core and Main are version 5.0.0. CrossPromo 5.0.0 targets Unity 2022.3 with Addressables 1.29.0; CrossPromo 5.0.1 targets Unity 6 with Addressables 3.1.0. Both require Newtonsoft JSON 3.2.2. Use the export from the matching CrossPromo source project. Android and Amazon are alternative Main providers; remove one before switching. When SDK bundling is disabled, supply compatible SDKs separately, as with the previous exporter.

Future `main.ios`, addon and proprietary SDK packages can follow the same family. These packages are bundled locally; they are not published to Unity's public registry.

The optional maintainer tool `Tools/adscaller_upm.py` still builds local folders and tarballs for automation. Normal users should use the exported `.unitypackage` files.

Installer exports preserve the source project's existing configuration values, identifiers, provider choices and optional analytics flags. Project configuration remains editable under Assets. The older maintainer tarball builder retains its separate sanitized-template policy.

'''
migration = '''## Upgrades and legacy migration

Import a newly exported installer `.unitypackage` to upgrade. Before replacing packages or archiving matching legacy files, the installer creates `AdsCallerMigrationBackups/<timestamp>/` containing the old manifest, package lock, replaced embedded packages, archived Assets and a receipt. Files are matched by GUID, including renamed legacy files. Configuration assets already in Assets keep their contents and original GUIDs; package templates have separate stable identities. Legacy UPM identifiers under `com.gss.adscaller.*` are recognized and migrated to the new family. Other installed providers remain present when importing only one module.

Scene and prefab script GUIDs are preserved. Existing setup, routing, scene loading, credentials entry and provider-choice workflows continue through the same Ads Caller menus. Demos and Addressables settings are copied into Assets only when absent; existing project files are preserved. Rebuild Addressables content for the destination application before release.

Installation errors restore replaced packages, archived files and the previous manifest. A failed payload remains available for **Ads Caller > Retry Package Installation**. For manual recovery, close Unity and restore the recorded files from the backup; consult its receipt before removing newly installed package folders.

Never import an older raw-Assets Ads Caller unitypackage over an installed UPM copy: that can introduce duplicate types and GUIDs. Use a newly exported installer instead.

'''

for name in NAMES:
    project = ROOT.parent / name
    path = project / 'Assets/AdsCaller/AdsCaller-UPM-Guide.md'
    text = path.read_text(encoding='utf-8-sig')
    start = text.index('## Installation through UPM') if '## Installation through UPM' in text else text.index('## Drag-and-drop installation through UPM')
    end = text.index('## Scene setup and writable configuration', start)
    text = text[:start] + installation + text[end:]
    start = text.index('## Legacy unitypackage migration') if '## Legacy unitypackage migration' in text else text.index('## Upgrades and legacy migration')
    end = text.index('## Source projects, optional adapters, and verification', start)
    text = text[:start] + migration + text[end:]
    text = text.replace('The company qualifier `gss` appears in technical identifiers such as `com.gss.adscaller.*`; it is not a product-name prefix.',
                        'Package identities use the `com.adscaller.family.*` reverse-domain family. UPM author: Sameer Khan.')
    text = text.replace('Production identifiers are removed from generated UPM templates; enter your own credentials in the project configuration. Android templates enable Google\'s test ads and leave optional analytics disabled.',
                        'Installer templates preserve the exporting project\'s current identifiers, test-ad policy and optional analytics flags. Review application-specific identifiers in the project configuration when targeting a different application.')
    path.write_text(text, encoding='utf-8')
    composition = project / 'Assets/AdsCaller/Package-Composition.md'
    text = composition.read_text(encoding='utf-8-sig').replace('Any older unitypackage instructions below apply only to legacy distribution.',
        'New unitypackage exports install embedded UPM packages automatically; older raw-Assets archives remain legacy distributions.')
    text = text.replace('Install Addressables and Newtonsoft JSON before importing a legacy CrossPromo unitypackage.',
        'New CrossPromo installer exports automatically resolve Addressables and Newtonsoft JSON through UPM. Older raw-Assets exports require those packages installed first.')
    composition.write_text(text, encoding='utf-8')
print('DELIVERY_DOCS_UPDATED')
