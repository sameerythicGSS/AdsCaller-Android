"""Synchronize Ads Caller shared editor sources and regenerate composition/index hashes."""
from migrate_adscaller import *

def main():
    scripts='Assets/AdsCaller/Scripts'
    shared=['AdsCallerSetup.cs','AdsCallerAssets.cs','AdsCallerBootstrap.cs','AdsCallerImportGuard.cs']
    exporter=(ROOT/f'{scripts}/Editor/AdsCallerPackageExporter.cs').read_text(encoding='utf-8')
    additions=[f'{scripts}/AdsCaller.Core.asmdef',f'{scripts}/Editor/AdsCaller.Editor.asmdef',f'{scripts}/Editor/AdsCallerAssets.cs',f'{scripts}/Editor/AdsCallerBootstrap.cs','Assets/MMPHandler/AdsCaller.Core.asmref','Assets/AdsCaller/AdsCallerAssetIndex.json','Assets/AdsCaller/AdsCaller-UPM-Guide.md']
    additions += [f'{scripts}/Core/{name}' for name in ('AdNotAvailablePopup.cs', 'AdsUiInput.cs', 'link.xml')]
    additions += [f'{scripts}/Core/AdsPanelBehaviour.cs', f'{scripts}/Core/AdsButtonAction.cs', f'{scripts}/Editor/AdsCallerHierarchyMenu.cs', 'Assets/AdsCaller/Hierarchy-Menu.md']
    additions += ['Assets/AdsCaller/Resources/AdsCallerUI', 'Assets/AdsCaller/Resources/AdsCallerUI/AdNotAvailable.prefab']
    for p in PROJECTS:
        for name in shared:
            src=ROOT/f'{scripts}/Editor/{name}'
            write(p/f'{scripts}/Editor/{name}',src.read_bytes()); meta(p/f'{scripts}/Editor/{name}')
        write(p/f'{scripts}/Editor/AdsCallerPackageExporter.cs',exporter)
        # Provider inspectors are allowed to reference their runtime; bootstrap never does.
        for f in (p/f'{scripts}/Providers').rglob('*.cs') if (p/f'{scripts}/Providers').exists() else []:
            s=f.read_text(encoding='utf-8-sig')
            s=re.sub(r'AssetDatabase.LoadAssetAtPath<Texture2D>\(("Assets/AdsCaller/Editor/Branding/[^\"]+")\)',r'AdsCallerAssets.Load<Texture2D>(\1)',s)
            write(f,s)
        if (p/'Assets/AdsCaller/SalonAds/Scripts/Core/AdsCallerSalon.cs').exists():
            dest=p/'Assets/AdsCaller/SalonAds/Scripts/Editor/AdsCallerCrossPromoSetup.cs'
            write(dest,(ROOT/'Tools/AdsCallerCrossPromoSetup.cs').read_bytes()); meta(dest)
        module=p/'Assets/AdsCaller/AndroidNetworkModule.json'
        if module.exists():
            obj=json.loads(module.read_text()); moves=json.loads((p/'Tools/adscaller-moves.json').read_text())
            obj['assets']=[moves.get(a,a) for a in obj['assets'] if a not in (f'{scripts}/Network',f'{scripts}/GDPR')]
            obj['assets'] += [f'{scripts}/Providers/Android','Assets/AdsCaller/Bootstrap/Main']
            obj['assets']=sorted(set(obj['assets']))
            write(module,json.dumps(obj,indent=2)+'\n')
        moves=json.loads((p/'Tools/adscaller-moves.json').read_text())
        entries=[]
        for root in ('Assets/AdsCaller','Assets/MMPHandler'):
            for m in (p/root).rglob('*.meta'):
                guid=re.search(r'^guid: (\w+)',m.read_text(),re.M)
                if not guid: continue
                path=m.relative_to(p).as_posix()[:-5]
                if path.endswith(('AdsCallerAssetIndex.json','CoreRelease.json')): continue
                entries.append(dict(path=path,guid=guid[1]))
                for old,new in moves.items():
                    if new==path: entries.append(dict(path=old,guid=guid[1]))
        write(p/'Assets/AdsCaller/AdsCallerAssetIndex.json',json.dumps(dict(assets=entries),indent=2)+'\n'); meta(p/'Assets/AdsCaller/AdsCallerAssetIndex.json')
    # Shared hash manifest contains only genuinely shared files (not module-specific indexes).
    original=json.loads((BACKUP/'AdsCaller-Android/Assets/AdsCaller/CoreRelease.json').read_text())
    paths=[e['path'] for e in original['files']]
    paths += [x for a in additions if not a.endswith('AdsCallerAssetIndex.json') for x in (a,a+'.meta')]
    files=[]
    for rel in sorted(set(paths)):
        src=ROOT/rel
        if not src.is_file(): continue
        # Preserve independent Build Automator implementation and identity.
        for p in PROJECTS:
            if p!=ROOT: write(p/rel,src.read_bytes())
        files.append(dict(path=rel,sha256=hashlib.sha256(src.read_bytes()).hexdigest()))
    for p in PROJECTS: write(p/'Assets/AdsCaller/CoreRelease.json',json.dumps(dict(coreApi=3,files=files),indent=2)+'\n')
    print('ADSCALLER_SHARED_SYNCED')

if __name__=='__main__': main()
