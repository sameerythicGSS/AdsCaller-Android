"""Synchronize only Hierarchy-menu changes across the four release sources."""
from pathlib import Path
import hashlib
import json
import uuid

ROOT = Path(__file__).resolve().parents[1]
OTHER = ROOT.parent.parent / 'Projects_Amazon/_TestProjects'
PROJECTS = [ROOT] + [OTHER / name for name in ('AdsCaller_Amazon', 'AdsCaller-CrossPromo', 'SalonAds-CrossPromo-2022')]
NEW = [
    'Assets/AdsCaller/Scripts/Core/AdsPanelBehaviour.cs',
    'Assets/AdsCaller/Scripts/Core/AdsButtonAction.cs',
    'Assets/AdsCaller/Scripts/Editor/AdsCallerHierarchyMenu.cs',
    'Assets/AdsCaller/Hierarchy-Menu.md',
]

def write(path, data):
    if isinstance(data, str):
        data = data.encode('utf-8')
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)

def deploy():
    for rel in NEW:
        meta = ROOT / (rel + '.meta')
        if not meta.exists():
            # Same deterministic identity convention as the release migration tooling.
            write(meta, 'fileFormatVersion: 2\nguid: ' + uuid.uuid5(uuid.NAMESPACE_URL, 'gss-adscaller/' + rel).hex + '\n')
    for project in PROJECTS:
        touched = []
        for rel in NEW:
            for name in (rel, rel + '.meta'):
                write(project / name, (ROOT / name).read_bytes())
                touched.append(name)
        mediator = 'Assets/AdsCaller/Scripts/Core/AdsMediator.cs'
        path = project / mediator
        text = path.read_text(encoding='utf-8-sig')
        if 'public static bool TryGetInstance(out AdsMediator mediator)' not in text:
            text = text.replace('    private static AdsMediator _instance;',
                '    private static AdsMediator _instance;\n'
                '    /// <summary>Read the live mediator without creating the fallback ghost.</summary>\n'
                '    public static bool TryGetInstance(out AdsMediator mediator) { mediator = _instance; return mediator != null; }')
            write(path, text)
        touched.append(mediator)
        asm = 'Assets/AdsCaller/Scripts/Editor/AdsCaller.Editor.asmdef'
        obj = json.loads((project / asm).read_text(encoding='utf-8-sig'))
        if 'UnityEngine.UI' not in obj['references']:
            obj['references'].append('UnityEngine.UI')
        write(project / asm, json.dumps(obj, indent=2) + '\n')
        touched.append(asm)
        exporter = 'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs'
        text = (project / exporter).read_text(encoding='utf-8-sig')
        anchor = '        "Assets/AdsCaller/Scripts/Editor/AdsCallerAssets.cs",'
        for rel in NEW:
            if '        "' + rel + '",' not in text:
                text = text.replace(anchor, anchor + '\n        "' + rel + '",')
        write(project / exporter, text)
        touched.append(exporter)
        index_path = project / 'Assets/AdsCaller/AdsCallerAssetIndex.json'
        index = json.loads(index_path.read_text(encoding='utf-8-sig'))
        for rel in NEW:
            if not any(e['path'] == rel for e in index['assets']):
                guid = (ROOT / (rel + '.meta')).read_text().split('guid: ')[1].splitlines()[0]
                index['assets'].append(dict(path=rel, guid=guid))
        write(index_path, json.dumps(index, indent=2) + '\n')
        manifest_path = project / 'Assets/AdsCaller/CoreRelease.json'
        manifest = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
        entries = {e['path']: e for e in manifest['files']}
        for rel in touched:
            entries[rel] = dict(path=rel, sha256=hashlib.sha256((project / rel).read_bytes()).hexdigest())
        manifest['files'] = [entries[key] for key in sorted(entries)]
        write(manifest_path, json.dumps(manifest, indent=2) + '\n')
        print('Hierarchy menu deployed:', project)

if __name__ == '__main__':
    deploy()
