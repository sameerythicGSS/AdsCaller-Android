"""One-time migration with immutable originals, followed by repeatable Core sync."""
from pathlib import Path
import shutil, re, json, hashlib, uuid

BASE = Path('D:/Sam_Data/Projects_Amazon/_TestProjects')
ANDROID = BASE / 'AdsCaller-Android'
AMAZON = BASE / 'TestingAmazonAds'
PEERS = [AMAZON, BASE/'SalonAds-CrossPromo', BASE/'SalonAds-CrossPromo-2022']
BACKUP = ANDROID/'Validation/Migration/originals'

def backup(project, rel):
    src, dst = project/rel, BACKUP/project.name/rel
    if src.is_file() and not dst.exists():
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)

def put(project, rel, data):
    backup(project, rel)
    dst = project/rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(data)

def meta(project, rel):
    p = project/(rel+'.meta')
    if not p.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'adscaller-android/'+rel).hex
        p.write_text('fileFormatVersion: 2\nguid: '+guid+'\n', encoding='utf-8')

def main():
    marker = ANDROID/'Validation/Migration/bootstrap.json'
    if marker.exists():
        print('Bootstrap already complete; originals retained.'); return
    for project in [ANDROID]+PEERS:
        for folder in ['Assets/AdsCaller','Assets/Editor','Assets/MMPHandler']:
            for path in (project/folder).rglob('*'):
                if path.is_file(): backup(project, path.relative_to(project).as_posix())
    exporter = (AMAZON/'Assets/AdsCaller/Scripts/Editor/AdsCallerPackageExporter.cs').read_text()
    roots = re.findall(r'"(Assets/[^"]+)"', exporter.split('private static readonly string[] CoreAssets =')[1].split('};',1)[0])
    mapping = {}
    for rel in roots:
        src = AMAZON/rel
        paths = [src]+list(src.rglob('*')) if src.is_dir() else [src]
        if (AMAZON/(rel+'.meta')).exists(): paths.append(AMAZON/(rel+'.meta'))
        for p in paths:
            if not p.is_file(): continue
            sub = p.relative_to(AMAZON).as_posix()
            old = ANDROID/sub
            if sub.endswith('.meta') and old.exists():
                a = re.search(r'guid: (\w+)', old.read_text())
                b = re.search(r'guid: (\w+)', p.read_text())
                if a and b and a[1] != b[1]: mapping[a[1]] = b[1]
            put(ANDROID, sub, p.read_bytes())
    # SDK-facing files are Android-owned. Preserve their original GUIDs when moving.
    for old,new in [
        ('Assets/AdsCaller/Scripts/Data/AdsCallerConfig.cs','Assets/AdsCaller/Scripts/Core/AdsCallerConfig.cs'),
        ('Assets/AdsCaller/Scripts/Data/EnumsJar.cs','Assets/AdsCaller/Scripts/Others/EnumsJar.cs'),
        ('Assets/AdsCaller/AdsCallerConfig.asset','Assets/AdsCaller/Data/AdsCallerConfig.asset')]:
        for suffix in ['', '.meta']:
            src,dst=ANDROID/(old+suffix),ANDROID/(new+suffix)
            if src.exists():
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(src), str(dst))
    # Remove only the verified legacy placeholder, already backed up.
    placeholder=ANDROID/'Assets/AdsCaller/SalonAds/Scripts/Core/AdsCallerSalon.cs'
    assert 'Please import' in placeholder.read_text()
    placeholder.unlink()
    placeholder.with_suffix('.cs.meta').unlink()
    # Rewrite old Core references. The original mediator enum was None/Online/CrossPromo.
    old_mediator_guid = re.search(r'guid: (\w+)', (BACKUP/ANDROID.name/'Assets/AdsCaller/Scripts/Core/AdsMediator.cs.meta').read_text())[1]
    for p in (ANDROID/'Assets').rglob('*'):
        if p.suffix not in ['.unity','.prefab','.asset']: continue
        # Canonical shared prefab defaults already use the new enum.
        if p.relative_to(ANDROID).as_posix() in roots: continue
        txt=p.read_text(encoding='utf-8-sig', errors='replace'); out=txt
        blocks=out.split('--- !u!')
        for i,b in enumerate(blocks):
            if 'guid: '+old_mediator_guid in b:
                blocks[i]=re.sub(r'(\n  adsMode: )([012])',lambda m:m[1]+{'0':'2','1':'0','2':'1'}[m[2]],b)
        out='--- !u!'.join(blocks)
        for a,b in mapping.items(): out=out.replace(a,b)
        if out!=txt: put(ANDROID,p.relative_to(ANDROID).as_posix(),out.encode())
    marker.parent.mkdir(parents=True,exist_ok=True)
    marker.write_text(json.dumps({'coreRoots':roots,'guidRemap':mapping},indent=2))
    print('Backed up four source projects; adopted shared assets, moved Android config, removed placeholder and remapped references.')

if __name__=='__main__': main()
