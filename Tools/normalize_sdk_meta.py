"""Use the EDM upstream v2 PluginImporter format, readable by Unity 2022 and Unity 6."""
from pathlib import Path
import re, sys

def normalize(project):
    count = 0
    for path in (project / 'Assets/ExternalDependencyManager').rglob('*.dll.meta'):
        text = path.read_text()
        if '  serializedVersion: 3' not in text: continue
        match = re.search(r'(?ms)^  platformData:\n(.*?)(?=^  \w|\Z)', text)
        if not match: raise RuntimeError('Unknown plugin metadata: ' + str(path))
        entries = re.findall(r'(?ms)^    (\w+):\n(.*?)(?=^    \w|\Z)', match[1])
        platforms = {'Any': 'Any: ', 'Editor': 'Editor: Editor', 'WindowsStoreApps': 'Windows Store Apps: WindowsStoreApps'}
        if not entries or any(name not in platforms for name, _ in entries): raise RuntimeError('Unexpected EDM platform: ' + str(path))
        block = '  platformData:\n' + ''.join('  - first:\n      ' + platforms[name] + '\n    second:\n' + settings for name, settings in entries)
        text = text[:match.start()] + block + text[match.end():]
        path.write_text(text.replace('  serializedVersion: 3', '  serializedVersion: 2'), encoding='utf-8')
        count += 1
    print('Normalized', count, 'EDM plugin metadata files in', project, flush=True)

if __name__ == '__main__': normalize(Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parents[1])
