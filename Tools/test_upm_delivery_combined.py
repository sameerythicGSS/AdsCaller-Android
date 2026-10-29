from prepare_upm_delivery import OUT, NAMES
from validate_upm_delivery import FIXTURES, run, import_package, prepare, verify

for label, short, name in [('verified-android-cross','fac',NAMES[2]), ('verified-cross-amazon','fca',NAMES[1])]:
    fixture = FIXTURES / short
    if not import_package(fixture, name, label + '-restore-for-export')['passed']: continue
    output = OUT / 'Packages' / (label + '-Combined.unitypackage')
    run(fixture, False, 'UpmDeliveryDriver.Export', label + '-combined-export', ADS_COMPOSITION='Combined', ADS_OUTPUT=str(output))

output = OUT / 'Packages/verified-android-cross-Combined.unitypackage'
if output.exists():
    fixture = prepare('combined')
    if import_package(fixture, NAMES[0], 'combined-fresh-import', package_file=output)['passed']:
        verify(fixture, False, 'combined-fresh-setup', ADSCALLER_EXPECT_MAIN='1', ADSCALLER_EXPECT_CROSS='1')
