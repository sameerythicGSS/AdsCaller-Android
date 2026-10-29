"""Right-size editor branding to its existing Unity import limit; preserve originals and GUIDs."""
from pathlib import Path
import datetime
import hashlib
import json
import re
import shutil
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
PROJECTS = ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')


def optimize():
    output = ROOT / 'Validation/CoreMediaOptimization' / datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    entries = []
    for name in PROJECTS:
        project = ROOT.parent / name
        release = project / 'Assets/AdsCaller/CoreRelease.json'
        backup = output / 'Originals' / name
        backup.mkdir(parents=True)
        shutil.copy2(release, backup / release.name)
        changed = set()
        for path in (project / 'Assets/AdsCaller/Editor/Branding').glob('*.png'):
            metadata = Path(str(path) + '.meta')
            before_meta = metadata.read_bytes()
            limit = int(re.search(r'(?m)^  maxTextureSize: (\d+)', before_meta.decode())[1])
            with Image.open(path) as original:
                before_dimensions = original.size
                if max(original.size) <= limit:
                    continue
                before_bytes = path.stat().st_size
                shutil.copy2(path, backup / path.name)
                shutil.copy2(metadata, backup / metadata.name)
                reduced = original.convert('RGBA')
                reduced.thumbnail((limit, limit), Image.Resampling.LANCZOS)
                reduced.save(path, format='PNG', optimize=True, compress_level=9)
            with Image.open(path) as result:
                result.load()
                assert result.size == reduced.size and result.mode == 'RGBA'
                assert result.tobytes() == reduced.tobytes(), 'PNG must preserve resized RGBA pixels'
                assert result.getchannel('A').getextrema()[0] == 0, 'Transparency lost'
            assert metadata.read_bytes() == before_meta, 'Importer settings and GUID must be preserved'
            assert path.stat().st_size < before_bytes
            relative = path.relative_to(project).as_posix()
            changed.add(relative)
            entries.append(dict(project=name, path=relative, originalDimensions=before_dimensions,
                                dimensions=reduced.size, beforeBytes=before_bytes,
                                afterBytes=path.stat().st_size, metadataUnchanged=True))
        manifest = json.loads(release.read_text(encoding='utf-8-sig'))
        for entry in manifest['files']:
            if entry['path'] in changed:
                entry['sha256'] = hashlib.sha256((project / entry['path']).read_bytes()).hexdigest()
        release.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    report = output / 'results.json'
    report.write_text(json.dumps(entries, indent=2) + '\n')
    print('CORE_BRANDING_OPTIMIZATION_PASS', report)
    for entry in entries:
        print(entry['project'], entry['path'], entry['beforeBytes'], '->', entry['afterBytes'])


if __name__ == '__main__':
    optimize()
