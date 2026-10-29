"""Repeatable Ads Caller assembly migration. Original files are backed up before the first run.

Run only in the four Ads Caller release sources, never in a consumer project.
"""
from pathlib import Path
import hashlib, json, re, shutil, uuid

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT.parent
PROJECTS = [BASE/n for n in ('AdsCaller-Android', 'TestingAmazonAds', 'SalonAds-CrossPromo', 'SalonAds-CrossPromo-2022')]
BACKUP = ROOT/'Validation/GSS-Migration/originals'

def write(p, data):
    p.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, str): data = data.encode('utf-8')
    if not p.exists() or p.read_bytes() != data: p.write_bytes(data)

def meta(p):
    dest = Path(str(p)+'.meta')
    if not dest.exists():
        rel = next(p.relative_to(x).as_posix() for x in PROJECTS if p.is_relative_to(x))
        write(dest, 'fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL, 'gss-adscaller/'+rel).hex+'\n')

def asm(p, name, refs=(), editor=False, **extra):
    obj = dict(name=name, rootNamespace='AdsCaller', references=list(refs), autoReferenced=True)
    if editor: obj['includePlatforms']=['Editor']
    obj.update(extra)
    write(p, json.dumps(obj, indent=2)+'\n'); meta(p)

def move(project, old, new):
    src, dst = project/old, project/new
    for suffix in ('', '.meta'):
        a,b = Path(str(src)+suffix), Path(str(dst)+suffix)
        if a.exists():
            if b.exists(): raise RuntimeError('Refusing to overwrite move target: '+str(b))
            b.parent.mkdir(parents=True, exist_ok=True)
            shutil.move(a,b)

def main():
    moves={}
    for p in PROJECTS:
        if not (BACKUP/p.name/'Assets/AdsCaller').exists(): raise RuntimeError('Missing backup: '+str(p))
        marker=p/'Tools/adscaller-moves.json'
        mapping=json.loads(marker.read_text()) if marker.exists() else {}
        def relocate(old,new):
            if (p/old).exists(): move(p,old,new)
            mapping[old]=new
        online = 'Android' if p.name=='AdsCaller-Android' else 'Amazon' if p.name=='TestingAmazonAds' else None
        scripts='Assets/AdsCaller/Scripts'
        provider=f'{scripts}/Providers/{online}'
        if online:
            for f in ('AdsCaller.cs','AdsCallerConfig.cs'):
                relocate(f'{scripts}/Core/{f}',f'{provider}/{f}')
            for f in ('EnumsJar.cs','FakeLoading.cs','InAppCallbacks_AMZ.cs','InAppPurchaser_AMZ.cs'):
                if (p/f'{scripts}/Others/{f}').exists() or f'{scripts}/Others/{f}' in mapping:
                    relocate(f'{scripts}/Others/{f}',f'{provider}/{f}')
            for f in ('AdsCallerConfigEditor.cs','AdsCredentialsPopup.cs','AdsAndroidEditorIntegration.cs'):
                if (p/f'{scripts}/Editor/{f}').exists() or f'{scripts}/Editor/{f}' in mapping:
                    relocate(f'{scripts}/Editor/{f}',f'{provider}/Editor/{f}')
            if online=='Android':
                for folder in ('Network','GDPR'):
                    old=f'{scripts}/{folder}'
                    # Move individual assets so path aliases cover every file.
                    if (p/old).exists():
                        for f in sorted((p/old).rglob('*')):
                            if f.is_file() and not f.name.endswith('.meta'):
                                relocate(f.relative_to(p).as_posix(),f'{provider}/{folder}/'+f.relative_to(p/old).as_posix())
                relocate(f'{scripts}/BypassedRewardedPanel.cs',f'{provider}/BypassedRewardedPanel.cs')
                # These app-specific legacy integrations are retained in the source, outside Core.
                for old in (f'{scripts}/Firebase/FirebaseManager.cs',f'{scripts}/MMP/appsflyerController.cs',f'{scripts}/Others/AdsManager.cs'):
                    if (p/old).exists() or old in mapping:
                        relocate(old,'Assets/AdsCaller/Legacy/'+Path(old).name)
            asm(p/f'{provider}/AdsCaller.{online}.asmdef',f'AdsCaller.{online}', ['AdsCaller.Core','MaxSdk.Scripts','UnityEngine.UI'])
            asm(p/f'{provider}/Editor/AdsCaller.{online}.Editor.asmdef',f'AdsCaller.{online}.Editor', [f'AdsCaller.{online}','AdsCaller.Core','AdsCaller.Editor'],True)
        cross='Assets/AdsCaller/SalonAds/Scripts'
        if (p/f'{cross}/Core/AdsCallerSalon.cs').exists():
            for old in (f'{scripts}/Data/AdsConfiguration.cs',f'{scripts}/Others/BannerAnimator.cs'):
                if (p/old).exists() or old in mapping: relocate(old,f'{cross}/Configuration/{Path(old).name}')
            asm(p/f'{cross}/AdsCaller.CrossPromo.asmdef','AdsCaller.CrossPromo',['AdsCaller.Core','UnityEngine.UI','Unity.Addressables','Unity.ResourceManager','Unity.InputSystem'])
            asm(p/f'{cross}/Editor/AdsCaller.CrossPromo.Editor.asmdef','AdsCaller.CrossPromo.Editor',['AdsCaller.CrossPromo','AdsCaller.Editor','Unity.Addressables.Editor'],True)
        asm(p/f'{scripts}/AdsCaller.Core.asmdef','AdsCaller.Core',['UnityEngine.UI'],overrideReferences=True,precompiledReferences=[])
        asm(p/f'{scripts}/Editor/AdsCaller.Editor.asmdef','AdsCaller.Editor',[],True,overrideReferences=True,precompiledReferences=[])
        write(p/'Assets/MMPHandler/AdsCaller.Core.asmref',json.dumps({'reference':'AdsCaller.Core'},indent=2)+'\n'); meta(p/'Assets/MMPHandler/AdsCaller.Core.asmref')
        # Keep existing public Out* API identifiers for binary/serialized compatibility.
        # Only user-facing names/preferences are rebranded.
        for f in (p/'Assets/AdsCaller').rglob('*.cs'):
            s=f.read_text(encoding='utf-8-sig')
            s=s.replace('"Ads Caller/','"Ads Caller/').replace('[OutAdsSetup]', '[Ads Caller]')
            s=s.replace('"Setup Ads Caller"','"Ads Caller Setup"').replace('"Ads Caller Setup Complete"','"Ads Caller Setup Complete"')
            for a,b in mapping.items(): s=s.replace('"'+a+'"','"'+b+'"')
            write(f,s)
        # Track aliases for tools, release manifests and GUID-based asset lookup.
        write(marker,json.dumps(mapping,indent=2)+'\n')
        moves[p.name]=mapping
    print('ADSCALLER_ASSEMBLIES_MIGRATED')

if __name__=='__main__': main()
