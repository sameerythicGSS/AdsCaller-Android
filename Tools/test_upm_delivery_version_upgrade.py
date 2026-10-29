"""Export a real newer release in Unity and upgrade a separate existing consumer."""
import json, shutil
from prepare_upm_delivery import ROOT, OUT, NAMES
from validate_upm_delivery import FIXTURES, import_package, verify, run

consumer = FIXTURES / 'fa'
producer = FIXTURES / 'vp'
if not producer.exists():
    for folder in ('Assets', 'Packages', 'ProjectSettings'):
        shutil.copytree(consumer / folder, producer / folder)
builder = producer / 'Packages/com.adscaller.family.core/Scripts/Editor/Distribution/AdsCallerUpmExport.cs'
text = builder.read_text(encoding='utf-8-sig')
assert 'public const string Version = "5.0.0";' in text or 'public const string Version = "5.0.2";' in text
builder.write_text(text.replace('public const string Version = "5.0.0";', 'public const string Version = "5.0.2";'), encoding='utf-8')
logger = producer / 'Packages/com.adscaller.family.core/Scripts/General/Logger.cs'
if 'UPM version upgrade validation sentinel' not in logger.read_text():
    with logger.open('a', encoding='utf-8') as stream: stream.write('\n// UPM version upgrade validation sentinel.\n')
shutil.copy2(ROOT / 'Tools/UpmDeliveryDriver.cs', producer / 'Assets/Editor/UpmDeliveryDriver.cs')
output = OUT / 'Packages/AdsCaller-VersionUpgrade.unitypackage'
assert run(producer, False, 'UpmDeliveryDriver.Export', 'new-version-export', ADS_COMPOSITION='Main', ADS_OUTPUT=str(output))['passed']
result = import_package(consumer, NAMES[0], 'new-version-upgrade', package_file=output)
assert result['passed'], result
assert all(json.loads(path.read_text())['version'] == '5.0.2' for path in (consumer / 'Packages').glob('com.adscaller.family.*/package.json'))
assert verify(consumer, False, 'new-version-scene-preservation', existing=True)['passed']
print('NEW_VERSION_UPGRADE_PASS', flush=True)
