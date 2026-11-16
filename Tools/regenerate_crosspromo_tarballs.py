"""Regenerate both CrossPromo deliveries from current sources and saved settings."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import hashlib
import json
import shutil
import tarfile
import reexport_current_versions as delivery

ROOT = Path(__file__).resolve().parents[1]
delivery.RUN = ROOT / 'Validation/CatalogRecovery/Delivery' / delivery.STAMP
delivery.RUN.mkdir(parents=True, exist_ok=False)

def export(index):
    source = delivery.SOURCES[index]
    fixture = ROOT / 'Validation/UP' / ('s' + str(index))
    for rel in ('Assets/AdsCaller', 'Assets/MMPHandler', 'Assets/Editor/BuildAutomator'):
        shutil.copytree(source / rel, fixture / rel, dirs_exist_ok=True)
    shutil.copy2(source / 'Assets/Editor/OutBuildAutomator.cs', fixture / 'Assets/Editor/OutBuildAutomator.cs')
    result = delivery.export(index)
    output = Path(result['output'])
    tarball = next(output.glob('com.adscaller.family.cross-promo-*.tgz'))
    with tarfile.open(tarball) as archive:
        loader = [m for m in archive.getmembers() if m.name.endswith('/CatalogLoader.cs')]
        assert len(loader) == 1
        packaged = archive.extractfile(loader[0]).read()
        source_bytes = (source / 'Assets/AdsCaller/SalonAds/Scripts/Core/CatalogLoader.cs').read_bytes()
        assert packaged == source_bytes, 'Catalog loader differs from tested source'
        assert b'CheckRemoteRecovery' in packaged and b'retryOnCompletion' in packaged
        assert b'RunCacheWork' in packaged and b'CaptureCleanupWork' in packaged
        assert b'ValidationCleanupEntered' not in packaged and b'ValidationWriteEntered' not in packaged
        result['catalogLoaderSha256'] = hashlib.sha256(packaged).hexdigest()
    return result

with ThreadPoolExecutor(max_workers=2) as pool:
    results = list(pool.map(export, (2, 3)))

dest = delivery.DEST.resolve()
backup = dest / ('PreviousVersions-' + delivery.STAMP)
for result in results:
    output = Path(result['output'])
    target = dest / result['label']
    incoming = dest / (result['label'] + '.staging-' + delivery.STAMP)
    assert target.resolve().parent == dest and incoming.resolve().parent == dest
    shutil.copytree(output, incoming)
    if target.exists():
        previous = backup / target.name
        assert previous.resolve().is_relative_to(dest) and not previous.exists()
        backup.mkdir(exist_ok=True)
        shutil.move(str(target), str(previous))
    incoming.rename(target)
    result['delivered'] = str(target)
    result['sha256'] = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in target.iterdir() if p.is_file()}
    assert result['sha256'] == {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in output.iterdir() if p.is_file()}

receipt = delivery.RUN / 'receipt.json'
receipt.write_text(json.dumps(dict(backup=str(backup), deliveries=results), indent=2))
print('CROSSPROMO_DELIVERY_PASS ' + str(receipt), flush=True)
