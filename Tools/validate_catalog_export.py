"""Compile all maintained sources; inspect both catalog modes in both delivery formats."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime, hashlib, io, json, os, re, shutil, subprocess, tarfile, zipfile

ROOT = Path(__file__).resolve().parents[1]
NAMES = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')
CHANGED = ('Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs',
           'Assets/AdsCaller/Scripts/Editor/Distribution/AdsCallerUpmExport.cs',
           'Assets/AdsCaller/AdsCaller-UPM-Guide.md', 'Assets/AdsCaller/CoreRelease.json')
OUT = ROOT / 'Validation/CatalogExport' / datetime.datetime.now().strftime('%Y%m%d-%H%M%S')


def fingerprint(project):
    return {p.relative_to(project).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in (project / 'Assets/AdsCaller').rglob('*') if p.is_file()}


def installer(path):
    with tarfile.open(path) as archive:
        for member in archive.getmembers():
            if member.name.endswith('/pathname') and archive.extractfile(member).read().endswith(b'.adscaller.bytes'):
                raw = archive.extractfile(member.name.removesuffix('/pathname') + '/asset').read()
                with zipfile.ZipFile(io.BytesIO(raw)) as envelope:
                    return {name: envelope.read(name) for name in envelope.namelist()}
    raise AssertionError('Installer payload missing')


def inspect(output, cross):
    without = installer(output / 'without.unitypackage')
    # Both formats must contain the same exact module bytes.
    for label in ('with', 'without') if cross else ('without',):
        payload = installer(output / (label + '.unitypackage'))
        for tgz in (output / label).glob('*.tgz'):
            with tarfile.open(tgz) as archive:
                manifest = json.load(archive.extractfile('package/package.json'))
                for member in archive.getmembers():
                    key = 'packages/' + manifest['name'] + '/' + member.name.removeprefix('package/')
                    assert archive.extractfile(member).read() == payload[key], key
        extras = output / label / 'ProjectAssets.unitypackage'
        with tarfile.open(extras) as archive:
            for member in archive.getmembers():
                if not member.name.endswith('/pathname'):
                    continue
                path = archive.extractfile(member).read().decode()
                asset = archive.extractfile(member.name.removesuffix('/pathname') + '/asset').read()
                assert asset == payload['project/' + path], path
    if not cross:
        assert not any('/com.adscaller.family.cross-promo/' in k for k in without)
        return
    with_data = installer(output / 'with.unitypackage')
    media = {k for k in with_data if '/SalonAds/Database/' in k
             and k.lower().endswith(('.png', '.psd', '.jpg', '.jpeg', '.tga', '.mp4', '.wav', '.ogg'))}
    assert media, 'Fixture must contain catalog artwork'
    assert not (media & without.keys()), 'Catalog-free export still contains game media'
    assert not any(k + '.meta' in without for k in media), 'Orphan game media metadata'
    assert without.keys() <= with_data.keys(), 'Unexpected catalog-free assets'
    removed = with_data.keys() - without.keys()
    assert all('/SalonAds/Database/' in k for k in removed), removed
    assert any('/SalonAds/Images/UI/' in k and k.endswith('.png') for k in without), 'UI graphics removed'
    removed_guids = {re.search(rb'(?m)^guid: (\w+)', with_data[k + '.meta'])[1] for k in media}
    for key, data in without.items():
        if key.endswith(('.asset', '.prefab', '.unity', '.json')):
            assert not any(g in data for g in removed_guids), ('Dangling media reference', key)
    catalog_count = url_count = override_count = 0
    for key, original in with_data.items():
        if key not in without:
            continue
        actual = without[key]
        if key.endswith(('.asset', '.prefab', '.unity')):
            text = actual.decode('utf-8-sig')
            if b'  gameEntries:' in original:
                catalog_count += 1
                assert '  gameEntries: []' in text and '    gamePackageName:' not in text, key
            if b'  sheet1CrossPromoURL:' in original:
                url_count += 1
                assert re.search(r'^  sheet1CrossPromoURL: *$', text, re.M), key
                assert re.search(r'^  sheet2GameDataURL: *$', text, re.M), key
            if b'propertyPath: sheet1CrossPromoURL' in original:
                override_count += 1
                assert not re.search(r'propertyPath: sheet[12]\w+\s*\n +value: \S', text), key
            if actual != original:
                assert (any(x in original for x in (b'  gameEntries:', b'  runtimeCatalog:', b'sheet1CrossPromoURL', b'sheet2GameDataURL'))
                        or any(g in original for g in removed_guids)), key
        elif key.endswith(('AdsCallerAssetIndex.json', 'delivery.json')):
            for guid in removed_guids:
                assert guid not in actual, key
        else:
            assert actual == original, key
    # The 2022 source has one catalog and no demo URL overrides; newer sources have both.
    assert catalog_count >= 1 and url_count >= 1, (catalog_count, url_count, override_count)
    assert all(p.stat().st_size < 2_000_000 for p in (output / 'without').glob('*cross-promo*.tgz'))


def execute(index):
    source = ROOT.parent / NAMES[index]
    before = fingerprint(source)
    fixture = ROOT / 'Validation/UP' / ('s' + str(index))
    # Keep cached fixtures aligned with current release sources, not just the exporter.
    for relative in ('Assets/AdsCaller', 'Assets/MMPHandler', 'Assets/Editor/BuildAutomator'):
        shutil.copytree(source / relative, fixture / relative, dirs_exist_ok=True)
    shutil.copy2(source / 'Assets/Editor/OutBuildAutomator.cs', fixture / 'Assets/Editor/OutBuildAutomator.cs')
    for relative in CHANGED:
        shutil.copy2(source / relative, fixture / relative)
    shutil.copy2(ROOT / 'Tools/AdsCallerCatalogExportValidation.cs', fixture / 'Assets/Editor/AdsCallerCatalogExportValidation.cs')
    output = OUT / str(index)
    log = OUT / (str(index) + '.log')
    env = {**os.environ, 'ADS_CATALOG_FIXTURE': '1', 'ADS_CATALOG_OUTPUT': str(output), 'ADS_CATALOG_CROSS': str(int(index >= 2))}
    version = '2022.3.62f3' if index == 3 else '6000.0.79f1'
    proc = subprocess.run([str(Path('C:/Program Files/Unity/Hub/Editor') / version / 'Editor/Unity.exe'),
                           '-batchmode', '-nographics', '-quit', '-projectPath', str(fixture), '-logFile', str(log),
                           '-executeMethod', 'AdsCallerCatalogExportValidation.Run'], env=env, timeout=900,
                          creationflags=subprocess.CREATE_NO_WINDOW)
    text = log.read_text(encoding='utf-8', errors='replace')
    errors = [s for s in text.splitlines() if 'error CS' in s or 'CATALOG_EXPORT_FAILED' in s]
    result = dict(project=NAMES[index], passed=False, exit=proc.returncode, log=str(log), errors=errors)
    try:
        assert proc.returncode == 0 and 'CATALOG_EXPORT_PASS' in text and not errors, text[-3000:]
        inspect(output, index >= 2)
        assert before == fingerprint(source), 'Source assets changed during export'
        result['passed'] = True
    except Exception as exc:
        result['errors'].append(str(exc))
    print(json.dumps(result), flush=True)
    return result


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(execute, range(4)))
    (OUT / 'results.json').write_text(json.dumps(results, indent=2))
    raise SystemExit(0 if all(r['passed'] for r in results) else 1)
